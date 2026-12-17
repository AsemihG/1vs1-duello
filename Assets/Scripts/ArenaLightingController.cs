using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TacticalArena
{
    /// <summary>
    /// Day and night (Gölge Düellosu) look of the arena, the floodlight towers, the car lights and
    /// the blackout. The arena scene is authored in daylight; this captures that look on start and
    /// switches between it and the night settings at runtime, so the scene file never changes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class ArenaLightingController : MonoBehaviour
    {
        public static ArenaLightingController Instance { get; private set; }

        // CARBON CHALK night palette: deep obsidian void, crisp chalk moonlight & vermilion alerts.
        public static readonly Color MoonColor = new Color32(0xD8, 0xE2, 0xF0, 255);
        public static readonly Color NightFog = new Color32(0x09, 0x0A, 0x0E, 255);
        private static readonly Color FloodColor = new Color(0.96f, 0.95f, 0.91f);
        private static readonly Color WallLampColor = new Color(0.95f, 0.62f, 0.24f);
        private static readonly Color HeadlightColor = new Color(0.96f, 0.95f, 0.91f);
        private static readonly Color TaillightColor = new Color(1f, 0.14f, 0.22f);

        public const float FloodRange = 38f;
        public const float FloodIntensity = 150f;
        public const float FloodAngle = 84f;

        public bool IsNight { get; private set; }
        public bool IsBlackout { get; private set; }

        private struct DayLook
        {
            public AmbientMode AmbientMode;
            public Color AmbSky, AmbEquator, AmbGround, AmbLight;
            public bool Fog;
            public FogMode FogMode;
            public Color FogColor;
            public float FogStart, FogEnd, FogDensity;
            public Material Skybox;
            public float ReflectionIntensity;
            public Color SunColor;
            public float SunIntensity, SunShadowStrength;
            public Quaternion SunRotation;
        }

        private DayLook day;
        private bool captured;
        private Light sun;
        private Material nightSky;
        private ReflectionProbe[] probes = new ReflectionProbe[0];
        private bool built;

        private readonly List<Light> gameplayLights = new List<Light>();
        private readonly List<(BreakableLight lamp, Material dayMat, Material nightMat)> carLamps = new List<(BreakableLight, Material, Material)>();
        private readonly List<GameObject> glows = new List<GameObject>();
        // Authored floodlight glass (SM_FloodlightTower): glows at night, plain by day.
        private readonly List<(BreakableLight lamp, Material dayMat, Material nightMat)> floodGlass = new List<(BreakableLight, Material, Material)>();
        // Generator status lamp: steady green at night, blinking red in a blackout.
        private readonly List<(Light light, Material mat)> statusLamps = new List<(Light, Material)>();
        // Industrial red warning beacons (SM_WarningBeacon): slow pulse at night, brisk flash in a blackout.
        private readonly List<(Light light, Material mat, GameObject glow, float phase)> warningBeacons =
            new List<(Light, Material, GameObject, float)>();
        private static readonly Color StatusGreen = new Color(0.25f, 1f, 0.35f);
        private static readonly Color StatusRed = new Color(1f, 0.1f, 0.06f);
        private Coroutine blackoutRoutine;

        // Blackout darkness: 0 = normal night, 1 = power cut (pitch-black void; flashlight/NVG/flare required).
        private float darkness, darknessTarget;
        private const float NightMoon = 0.22f, BlackoutMoon = 0.004f;
        private const float NightSkyExposure = 0.055f, BlackoutSkyExposure = 0.003f;
        private const float NightReflection = 0.08f, BlackoutReflection = 0.0f;
        private const float BlackoutAmbient = 0.012f;
        private static readonly Color NightAmbSky = new Color(0.085f, 0.098f, 0.130f);
        private static readonly Color NightAmbEquator = new Color(0.052f, 0.060f, 0.082f);
        private static readonly Color NightAmbGround = new Color(0.025f, 0.028f, 0.038f);
        private static readonly int ChalkEdgeScaleId = Shader.PropertyToID("_CarbonChalkEdgeScale");
        private static readonly int ChalkBlackoutId = Shader.PropertyToID("_CarbonChalkBlackout");

        private static Texture2D glowTex;
        private static List<Light> extraLights = new List<Light>();

        /// <summary>Called by GameManager once the arena scene is loaded.</summary>
        public static ArenaLightingController Ensure(GameObject host)
        {
            if (Instance != null) return Instance;
            Instance = host.AddComponent<ArenaLightingController>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (nightSky != null) Destroy(nightSky);
        }

        // ------------------------------------------------------------------ modes

        public void ApplyMode(bool night)
        {
            CaptureDay();
            BuildLights();
            IsNight = night;
            StopBlackout(false);
            darkness = darknessTarget = 0f;

            if (night)
            {
                Shader.SetGlobalFloat(ChalkEdgeScaleId, 1f);
                Shader.SetGlobalFloat(ChalkBlackoutId, 0f);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                // Dark but never pitch black: silhouettes must stay readable against the sky.
                RenderSettings.ambientSkyColor = NightAmbSky;
                RenderSettings.ambientEquatorColor = NightAmbEquator;
                RenderSettings.ambientGroundColor = NightAmbGround;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = NightFog;
                RenderSettings.fogStartDistance = 7f;
                RenderSettings.fogEndDistance = 62f;
                RenderSettings.reflectionIntensity = NightReflection;

                if (day.Skybox != null)
                {
                    if (nightSky == null)
                    {
                        nightSky = new Material(day.Skybox) { name = "SKY_Night (runtime)" };
                        if (nightSky.HasProperty("_Exposure")) nightSky.SetFloat("_Exposure", NightSkyExposure);
                        if (nightSky.HasProperty("_SkyTint")) nightSky.SetColor("_SkyTint", new Color(0.22f, 0.3f, 0.52f));
                        if (nightSky.HasProperty("_AtmosphereThickness")) nightSky.SetFloat("_AtmosphereThickness", 0.55f);
                        if (nightSky.HasProperty("_GroundColor")) nightSky.SetColor("_GroundColor", new Color(0.04f, 0.045f, 0.06f));
                        if (nightSky.HasProperty("_SunSize")) nightSky.SetFloat("_SunSize", 0.03f);
                    }
                    RenderSettings.skybox = nightSky;
                }

                if (sun != null)
                {
                    sun.color = MoonColor;
                    sun.intensity = NightMoon;
                    sun.shadowStrength = 0.6f;
                    sun.transform.rotation = Quaternion.Euler(36f, 152f, 0f);
                }
            }
            else
            {
                Shader.SetGlobalFloat(ChalkEdgeScaleId, 1f);
                Shader.SetGlobalFloat(ChalkBlackoutId, 0f);
                RenderSettings.ambientMode = day.AmbientMode;
                RenderSettings.ambientSkyColor = day.AmbSky;
                RenderSettings.ambientEquatorColor = day.AmbEquator;
                RenderSettings.ambientGroundColor = day.AmbGround;
                RenderSettings.ambientLight = day.AmbLight;
                RenderSettings.fog = day.Fog;
                RenderSettings.fogMode = day.FogMode;
                RenderSettings.fogColor = day.FogColor;
                RenderSettings.fogStartDistance = day.FogStart;
                RenderSettings.fogEndDistance = day.FogEnd;
                RenderSettings.fogDensity = day.FogDensity;
                RenderSettings.reflectionIntensity = day.ReflectionIntensity;
                RenderSettings.skybox = day.Skybox;
                if (sun != null)
                {
                    sun.color = day.SunColor;
                    sun.intensity = day.SunIntensity;
                    sun.shadowStrength = day.SunShadowStrength;
                    sun.transform.rotation = day.SunRotation;
                }
            }

            // The probe was baked in daylight: at night metals would mirror a sunny sky.
            foreach (ReflectionProbe p in probes)
                if (p != null) p.enabled = !night;

            foreach (BreakableFloodlight f in BreakableFloodlight.All)
                f.SetLightsEnabled(night);
            foreach (var c in carLamps)
            {
                c.lamp.SetIntactMaterial(night ? c.nightMat : c.dayMat);
                c.lamp.SetLightsEnabled(night);
            }
            foreach (var c in floodGlass)
                c.lamp.SetIntactMaterial(night ? c.nightMat : c.dayMat);
            foreach (var s in statusLamps)
                if (s.light != null) s.light.enabled = night;
            UpdateStatusLamps();
            UpdateWarningBeacons();
            foreach (GameObject g in glows)
                if (g != null) g.SetActive(night);
            DynamicGI.UpdateEnvironment();
        }

        private void CaptureDay()
        {
            if (captured) return;
            captured = true;
            sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (Light l in FindObjectsByType<Light>())
                    if (l.type == LightType.Directional) { sun = l; break; }
            }
            day = new DayLook
            {
                AmbientMode = RenderSettings.ambientMode,
                AmbSky = RenderSettings.ambientSkyColor,
                AmbEquator = RenderSettings.ambientEquatorColor,
                AmbGround = RenderSettings.ambientGroundColor,
                AmbLight = RenderSettings.ambientLight,
                Fog = RenderSettings.fog,
                FogMode = RenderSettings.fogMode,
                FogColor = RenderSettings.fogColor,
                FogStart = RenderSettings.fogStartDistance,
                FogEnd = RenderSettings.fogEndDistance,
                FogDensity = RenderSettings.fogDensity,
                Skybox = RenderSettings.skybox,
                ReflectionIntensity = RenderSettings.reflectionIntensity,
                SunColor = sun != null ? sun.color : Color.white,
                SunIntensity = sun != null ? sun.intensity : 1f,
                SunShadowStrength = sun != null ? sun.shadowStrength : 1f,
                SunRotation = sun != null ? sun.transform.rotation : Quaternion.identity
            };
            probes = FindObjectsByType<ReflectionProbe>();
        }

        // ------------------------------------------------------------------ building the lights

        private void BuildLights()
        {
            if (built) return;
            built = true;

            // Floodlights: the authored SM_FloodlightTower (LampGlass parts) when it is in the scene,
            // otherwise four clean stand-in towers in the corners.
            if (FindObjectsByType<BreakableFloodlight>().Length == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                    BuildStandInTower(new Vector3(sx * 16.75f, 0f, sz * 12.75f), "FloodlightTower_" + i);
                }
            }
            foreach (BreakableFloodlight f in FindObjectsByType<BreakableFloodlight>())
            {
                if (f.LinkedLights.Count == 0) AddFloodLight(f);
            }

            foreach (Transform t in FindObjectsByType<Transform>())
            {
                if (!t.name.StartsWith("StatusLamp")) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Material m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " (status)" };
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                r.sharedMaterial = m;
                GameObject lg = new GameObject("StatusGlow");
                lg.transform.SetParent(t, false);
                lg.transform.localPosition = Vector3.zero;
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 2.4f;
                l.intensity = 1.2f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                statusLamps.Add((l, m));
            }

            // Red industrial warning beacons (SM_WarningBeacon -> WarningLamp).
            int beaconIdx = 0;
            foreach (Transform t in FindObjectsByType<Transform>())
            {
                if (!t.name.StartsWith("WarningLamp")) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Material m = new Material(r.sharedMaterial) { name = r.sharedMaterial.name + " (warning)" };
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                GameObject lg = new GameObject("WarningGlowLight");
                lg.transform.SetParent(t, false);
                lg.transform.localPosition = Vector3.zero;
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = StatusRed;
                l.range = 5.2f;
                l.intensity = 2.8f;
                l.shadows = LightShadows.None;
                l.enabled = false;
                GameObject glow = CreateGlow(t.position, StatusRed, 0.55f, null);
                glow.SetActive(false);
                warningBeacons.Add((l, m, glow, beaconIdx++ * 0.65f));
            }

            // Car lights (Lamp_*) and perimeter wall sconces (WallLampGlass): get real lights at night.
            foreach (BreakableLight lamp in FindObjectsByType<BreakableLight>())
            {
                if (lamp is BreakableFloodlight) continue;
                Renderer r = lamp.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null) continue;

                if (lamp.name.StartsWith("WallLampGlass"))
                {
                    Vector3 outwardWall = lamp.transform.parent != null ? lamp.transform.parent.forward : lamp.transform.forward;
                    outwardWall.y = 0f;
                    outwardWall = outwardWall.sqrMagnitude > 0.001f ? outwardWall.normalized : Vector3.forward;

                    GameObject wlg = new GameObject("WallLampPoint");
                    wlg.transform.SetParent(lamp.transform, true);
                    wlg.transform.position = lamp.transform.position + outwardWall * 0.22f + Vector3.down * 0.14f;
                    Light wl = wlg.AddComponent<Light>();
                    wl.type = LightType.Point;
                    wl.color = WallLampColor;
                    wl.range = 9.5f;
                    wl.intensity = 14f;
                    wl.shadows = LightShadows.None;
                    lamp.LinkLight(wl);
                    gameplayLights.Add(wl);
                    glows.Add(CreateGlow(lamp.transform.position + outwardWall * 0.08f, WallLampColor, 0.72f, lamp));

                    Material dayW = r.sharedMaterial;
                    Material nightW = new Material(dayW) { name = dayW.name + " (wall night)" };
                    nightW.EnableKeyword("_EMISSION");
                    nightW.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                    nightW.SetColor("_EmissionColor", WallLampColor * 3.0f);
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    carLamps.Add((lamp, dayW, nightW));
                    continue;
                }

                string matName = r.sharedMaterial.name;
                bool head = matName.Contains("Headlight");
                bool tail = matName.Contains("Taillight");
                if (!head && !tail) continue;

                Vector3 carCenter = CarCenter(lamp.transform);
                Vector3 outward = lamp.transform.position - carCenter;
                outward.y = 0f;
                outward = outward.sqrMagnitude > 0.001f ? outward.normalized : lamp.transform.forward;

                GameObject lg = new GameObject(head ? "HeadlightBeam" : "TaillightGlow");
                lg.transform.SetParent(lamp.transform, false);
                lg.transform.position = lamp.transform.position + outward * 0.06f;
                Light l = lg.AddComponent<Light>();
                if (head)
                {
                    lg.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(9f, Vector3.Cross(Vector3.up, outward)) * outward);
                    l.type = LightType.Spot;
                    l.color = HeadlightColor;
                    l.range = 17f;
                    l.spotAngle = 58f;
                    l.innerSpotAngle = 24f;
                    l.intensity = 32f;
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.85f;
                }
                else
                {
                    l.type = LightType.Point;
                    l.color = TaillightColor;
                    l.range = 2.6f;
                    l.intensity = 1.4f;
                    l.shadows = LightShadows.None;
                }
                lamp.LinkLight(l);
                gameplayLights.Add(l);
                glows.Add(CreateGlow(lamp.transform.position + outward * 0.05f, head ? HeadlightColor : TaillightColor, head ? 0.55f : 0.32f, lamp));

                Material dayMat = r.sharedMaterial;
                Material nightMat = new Material(dayMat) { name = dayMat.name + " (night)" };
                nightMat.EnableKeyword("_EMISSION");
                nightMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                nightMat.SetColor("_EmissionColor", (head ? HeadlightColor * 3.2f : TaillightColor * 1.6f));
                carLamps.Add((lamp, dayMat, nightMat));
            }
        }

        private static Vector3 CarCenter(Transform lamp)
        {
            Transform root = lamp.parent != null ? lamp.parent : lamp;
            Bounds b = new Bounds(root.position, Vector3.zero);
            bool any = false;
            foreach (Renderer rr in root.GetComponentsInChildren<Renderer>())
            {
                if (rr.GetComponent<BreakableLight>() != null) continue;
                if (!any) { b = rr.bounds; any = true; }
                else b.Encapsulate(rr.bounds);
            }
            return b.center;
        }

        private void BuildStandInTower(Vector3 basePos, string name)
        {
            Material steel = ProceduralTextures.CreateUrpLitMaterial(new Color(0.2f, 0.21f, 0.23f), null, null, 0.45f, 0.85f, Vector2.one);
            Material housing = ProceduralTextures.CreateUrpLitMaterial(new Color(0.08f, 0.085f, 0.09f), null, null, 0.35f, 0.7f, Vector2.one);

            Vector3 toCenter = -basePos;
            toCenter.y = 0f;
            GameObject root = new GameObject(name);
            root.transform.SetPositionAndRotation(basePos, Quaternion.LookRotation(toCenter.normalized));
            root.AddComponent<SurfaceMaterial>().Surface = SurfaceType.Metal;

            GameObject Part(PrimitiveType type, string partName, Vector3 localPos, Vector3 scale, Quaternion rot, Material m)
            {
                GameObject p = GameObject.CreatePrimitive(type);
                p.name = partName;
                p.transform.SetParent(root.transform, false);
                p.transform.localPosition = localPos;
                p.transform.localRotation = rot;
                p.transform.localScale = scale;
                p.GetComponent<Renderer>().sharedMaterial = m;
                p.AddComponent<SurfaceMaterial>().Surface = SurfaceType.Metal;
                return p;
            }

            const float h = 7.4f;
            Part(PrimitiveType.Cylinder, "Pole", new Vector3(0f, h * 0.5f, 0f), new Vector3(0.24f, h * 0.5f, 0.24f), Quaternion.identity, steel);
            Part(PrimitiveType.Cylinder, "Footing", new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 0.15f, 0.6f), Quaternion.identity, steel);
            Part(PrimitiveType.Cube, "Crossbar", new Vector3(0f, h + 0.05f, 0.05f), new Vector3(1.9f, 0.12f, 0.12f), Quaternion.identity, steel);

            // The lamp head tilts down toward the middle of the arena.
            Quaternion tilt = Quaternion.Euler(32f, 0f, 0f);
            Vector3 headPos = new Vector3(0f, h + 0.35f, 0.32f);
            Part(PrimitiveType.Cube, "LampHousing", headPos, new Vector3(1.7f, 0.72f, 0.36f), tilt, housing);

            Material glassMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.95f, 0.93f, 0.86f), null, null, 0.9f, 0f, Vector2.one);
            glassMat.EnableKeyword("_EMISSION");
            glassMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            glassMat.SetColor("_EmissionColor", FloodColor * 4f);

            GameObject glass = Part(PrimitiveType.Cube, "LampGlass", headPos + tilt * new Vector3(0f, 0f, 0.19f), new Vector3(1.5f, 0.56f, 0.05f), tilt, glassMat);
            glass.GetComponent<SurfaceMaterial>().Surface = SurfaceType.Glass;
            glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            glass.AddComponent<BreakableFloodlight>();
        }

        private void AddFloodLight(BreakableFloodlight f)
        {
            Vector3 aimAt = new Vector3(f.transform.position.x * 0.28f, 0f, f.transform.position.z * 0.28f);
            Vector3 dir = (aimAt - f.transform.position).normalized;

            GameObject lg = new GameObject("FloodBeam");
            lg.transform.SetParent(f.transform, true);
            lg.transform.position = f.transform.position + dir * 0.15f;
            lg.transform.rotation = Quaternion.LookRotation(dir);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = FloodColor;
            l.range = FloodRange;
            l.spotAngle = FloodAngle;
            l.innerSpotAngle = 40f;
            l.intensity = FloodIntensity;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.9f;
            f.LinkLight(l);
            gameplayLights.Add(l);
            glows.Add(CreateGlow(f.transform.position + dir * 0.2f, FloodColor, 2.4f, f));

            Renderer r = f.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null && !r.sharedMaterial.IsKeywordEnabled("_EMISSION"))
            {
                Material dayMat = r.sharedMaterial;
                Material nightMat = new Material(dayMat) { name = dayMat.name + " (flood night)" };
                nightMat.EnableKeyword("_EMISSION");
                nightMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                nightMat.SetColor("_EmissionColor", FloodColor * 4f);
                r.shadowCastingMode = ShadowCastingMode.Off;
                floodGlass.Add((f, dayMat, nightMat));
            }
        }

        // ------------------------------------------------------------------ blackout

        /// <summary>The power cut: intact floodlights flicker twice and go out for <paramref name="seconds"/>.</summary>
        public void StartBlackout(float seconds)
        {
            if (!IsNight) return;
            StopBlackout(false);
            blackoutRoutine = StartCoroutine(Blackout(seconds));
        }

        /// <summary>Ends a blackout early (new round). The lights come back without the generator sound.</summary>
        public void StopBlackout(bool restorePower = true)
        {
            if (blackoutRoutine != null) StopCoroutine(blackoutRoutine);
            blackoutRoutine = null;
            darknessTarget = 0f;
            if (!IsBlackout) { SetDarkness(0f); return; }
            IsBlackout = false;
            SetDarkness(0f);
            ProceduralAudio.Instance?.SetAmbienceDuck(1f);
            SetCarLampsPowered(true);
            if (restorePower)
                foreach (BreakableFloodlight f in BreakableFloodlight.All) f.SetPowered(true);
        }

        private void SetCarLampsPowered(bool on)
        {
            foreach (var c in carLamps)
                if (c.lamp != null) c.lamp.SetPowered(on);
        }

        private void UpdateStatusLamps()
        {
            if (statusLamps.Count == 0) return;
            bool on = IsNight;
            Color c = IsBlackout ? StatusRed : StatusGreen;
            float k = !on ? 0f : IsBlackout ? (Mathf.Repeat(Time.time, 0.8f) < 0.4f ? 1f : 0.05f) : 0.3f;
            foreach (var s in statusLamps)
            {
                if (s.light != null)
                {
                    s.light.enabled = on && k > 0.1f;
                    s.light.color = c;
                    s.light.intensity = 1.6f * k;
                }
                if (s.mat != null) s.mat.SetColor("_EmissionColor", c * (2.5f * k));
            }
        }

        private void UpdateWarningBeacons()
        {
            if (warningBeacons.Count == 0) return;
            bool on = IsNight;
            for (int i = 0; i < warningBeacons.Count; i++)
            {
                var b = warningBeacons[i];
                float k = 0f;
                if (on)
                {
                    if (IsBlackout)
                        k = Mathf.Repeat(Time.time + b.phase, 0.7f) < 0.30f ? 1.3f : 0.08f;
                    else
                        k = 0.22f + 0.78f * (0.5f + 0.5f * Mathf.Sin((Time.time + b.phase) * 2.6f));
                }
                if (b.light != null)
                {
                    b.light.enabled = on && k > 0.1f;
                    b.light.intensity = 2.8f * k;
                }
                if (b.mat != null) b.mat.SetColor("_EmissionColor", StatusRed * (3.2f * k));
                if (b.glow != null) b.glow.SetActive(on && k > 0.25f);
            }
        }

        private void Update()
        {
            UpdateStatusLamps();
            UpdateWarningBeacons();
            if (Mathf.Approximately(darkness, darknessTarget)) return;
            // Falls fast with the lights, comes back a little slower.
            float speed = darknessTarget > darkness ? 3f : 1.6f;
            SetDarkness(Mathf.MoveTowards(darkness, darknessTarget, Time.deltaTime * speed));
        }

        private void SetDarkness(float k)
        {
            darkness = k;
            if (!IsNight) return;
            Shader.SetGlobalFloat(ChalkEdgeScaleId, Mathf.Lerp(1f, 0f, k));
            Shader.SetGlobalFloat(ChalkBlackoutId, k);
            float amb = Mathf.Lerp(1f, BlackoutAmbient, k);
            RenderSettings.ambientSkyColor = NightAmbSky * amb;
            RenderSettings.ambientEquatorColor = NightAmbEquator * amb;
            RenderSettings.ambientGroundColor = NightAmbGround * amb;
            RenderSettings.fogColor = Color.Lerp(NightFog, new Color(0.008f, 0.009f, 0.014f), k);
            RenderSettings.fogStartDistance = Mathf.Lerp(7f, 4f, k);
            RenderSettings.fogEndDistance = Mathf.Lerp(62f, 44f, k);
            RenderSettings.reflectionIntensity = Mathf.Lerp(NightReflection, BlackoutReflection, k);
            if (nightSky != null && nightSky.HasProperty("_Exposure"))
                nightSky.SetFloat("_Exposure", Mathf.Lerp(NightSkyExposure, BlackoutSkyExposure, k));
            if (sun != null) sun.intensity = Mathf.Lerp(NightMoon, BlackoutMoon, k);
        }

        private IEnumerator Blackout(float seconds)
        {
            IsBlackout = true;
            ProceduralAudio.Instance?.PlayGeneratorDown();
            foreach (BreakableFloodlight f in BreakableFloodlight.All) f.FlickerTo(false, 2);
            yield return new WaitForSeconds(0.5f);
            SetCarLampsPowered(false);
            darknessTarget = 1f;
            // Deep silence: the wind drops away while the lights are out.
            ProceduralAudio.Instance?.SetAmbienceDuck(0.3f);
            yield return new WaitForSeconds(Mathf.Max(0f, seconds - 1.6f));
            ProceduralAudio.Instance?.PlayGeneratorUp();
            yield return new WaitForSeconds(1.1f);
            darknessTarget = 0f;
            SetCarLampsPowered(true);
            foreach (BreakableFloodlight f in BreakableFloodlight.All) f.FlickerTo(true, 1);
            ProceduralAudio.Instance?.SetAmbienceDuck(1f);
            IsBlackout = false;
            blackoutRoutine = null;
        }

        // ------------------------------------------------------------------ queries & effects

        /// <summary>Lights that are not part of the arena (flares) and can light a player up.</summary>
        public static void RegisterExtraLight(Light l) { if (l != null && !extraLights.Contains(l)) extraLights.Add(l); }
        public static void UnregisterExtraLight(Light l) => extraLights.Remove(l);

        /// <summary>
        /// True when something lights this point: a working floodlight or car beam pointing at it,
        /// or a burning flare close by. Walls are ignored; callers check line of sight themselves.
        /// </summary>
        public bool IsLitAt(Vector3 pos)
        {
            if (!IsNight) return true;
            for (int i = 0; i < gameplayLights.Count; i++)
                if (Lights(gameplayLights[i], pos, 0.72f)) return true;
            for (int i = extraLights.Count - 1; i >= 0; i--)
            {
                if (extraLights[i] == null) { extraLights.RemoveAt(i); continue; }
                if (Lights(extraLights[i], pos, 0.8f)) return true;
            }
            return false;
        }

        private static bool Lights(Light l, Vector3 pos, float reach)
        {
            if (l == null || !l.enabled || !l.gameObject.activeInHierarchy || l.intensity <= 0.01f) return false;
            Vector3 to = pos - l.transform.position;
            float d = to.magnitude;
            if (d > l.range * reach) return false;
            if (l.type != LightType.Spot) return true;
            return Vector3.Angle(l.transform.forward, to) < l.spotAngle * 0.5f;
        }

        /// <summary>A short flash of light where a gun is fired; far stronger at night.</summary>
        public static void SpawnMuzzleLight(Vector3 pos)
        {
            bool night = Instance != null && Instance.IsNight;
            GameObject go = new GameObject("MuzzleLight");
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.36f);
            l.range = night ? 11f : 5f;
            l.intensity = night ? 9f : 2.5f;
            l.shadows = LightShadows.None;
            Destroy(go, 0.055f);
        }

        // ------------------------------------------------------------------ glow sprites

        public static Texture2D GlowTexture
        {
            get
            {
                if (glowTex != null) return glowTex;
                const int s = 64;
                glowTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Glow" };
                float c = (s - 1) * 0.5f;
                for (int y = 0; y < s; y++)
                    for (int x = 0; x < s; x++)
                    {
                        float dx = (x - c) / c, dy = (y - c) / c;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float core = Mathf.Exp(-r * r * 14f);
                        float halo = Mathf.Clamp01(1f - r) * Mathf.Clamp01(1f - r) * 0.45f;
                        float streak = Mathf.Exp(-dy * dy * 900f) * Mathf.Clamp01(1f - Mathf.Abs(dx)) * 0.5f;
                        glowTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo + streak)));
                    }
                glowTex.Apply();
                return glowTex;
            }
        }

        /// <summary>Additive, unlit, camera-facing material for lamp and lens glows.</summary>
        public static Material CreateGlowMaterial(Color color)
        {
            Material m = new Material(ProceduralTextures.GetSafeUnlitShader());
            m.mainTexture = GlowTexture;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", GlowTexture);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.shader.name.Contains("Universal Render Pipeline/Unlit"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);   // additive
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            m.renderQueue = 3100;
            return m;
        }

        private static GameObject CreateGlow(Vector3 worldPos, Color color, float size, BreakableLight owner)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "LampGlow";
            // Not parented: lamp parts are often non-uniformly scaled, which would shear the sprite.
            q.transform.position = worldPos;
            Renderer r = q.GetComponent<Renderer>();
            r.sharedMaterial = CreateGlowMaterial(new Color(color.r, color.g, color.b, 0.85f));
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            q.AddComponent<FaceCamera>().Init(size, owner);
            return q;
        }
    }

    /// <summary>Turns a quad toward the main camera; hides it while its lamp is dark.</summary>
    public class FaceCamera : MonoBehaviour
    {
        private BreakableLight owner;
        private Renderer rend;
        private float size = 1f;

        /// <summary>World size of the sprite; works under any parent scale.</summary>
        public float Size
        {
            get => size;
            set { size = value; SetWorldScale(); }
        }

        public void Init(float worldSize, BreakableLight lamp)
        {
            owner = lamp;
            rend = GetComponent<Renderer>();
            Size = worldSize;
        }

        private void SetWorldScale()
        {
            Vector3 p = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(size / Mathf.Max(0.0001f, p.x), size / Mathf.Max(0.0001f, p.y), 1f);
        }

        private void LateUpdate()
        {
            if (rend != null && owner != null) rend.enabled = owner.IsLit;
            Camera cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
