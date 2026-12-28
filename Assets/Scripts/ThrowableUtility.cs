using System;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    public enum UtilityType
    {
        Flare = 0,      // key 4: red road flare, burns 12 s
        Flashbang = 1,  // key 5: 1.5 s fuse, blinds whoever looks at it
        Decoy = 2       // key 6: fake footsteps and metal rattle for 3.5 s
    }

    /// <summary>
    /// A thrown night utility. Bounces off walls and crates, never off players. In a LAN match both
    /// computers simulate the same throw from the start position and velocity, so the effects (light,
    /// blindness, sounds) are local and need no further network traffic.
    /// Models: Resources/Weapons/SM_RoadFlare, SM_Flashbang, SM_Decoy; a simple stand-in until they exist.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class ThrowableUtility : MonoBehaviour
    {
        public const float FlareBurnTime = 12f;
        public const float FlashFuse = 1.5f;
        public const float DecoyTime = 3.5f;

        public static readonly List<ThrowableUtility> All = new List<ThrowableUtility>();

        /// <summary>Fired when a flashbang goes off (position). GameManager blinds players from here.</summary>
        public static Action<Vector3> OnFlashbangExploded;

        public UtilityType Type { get; private set; }
        public bool ThrownByLocal { get; private set; }

        private Rigidbody rb;
        private float age;
        private bool landed;
        private float landedAt = -1f;
        private Light flareLight;
        private GameObject flareInkSplash;
        private Material flareInkMat;
        private AudioSource flareLoop;
        private float smokeTimer;
        private float decoyTimer;
        private float decoyEnd = -1f;
        private int decoyStep;
        private float lastBounce = -1f;
        private bool done;

        private static PhysicsMaterial bounceMat;
        private static Texture2D smokeTex;
        private static Texture2D inkSplashTex;

        public static ThrowableUtility Spawn(UtilityType type, Vector3 pos, Vector3 velocity, bool thrownByLocal)
        {
            GameObject go = BuildBody(type);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(velocity.sqrMagnitude > 0.01f ? velocity : Vector3.forward) * Quaternion.Euler(90f, 0f, 0f);

            ThrowableUtility u = go.AddComponent<ThrowableUtility>();
            u.Type = type;
            u.ThrownByLocal = thrownByLocal;
            u.rb = go.AddComponent<Rigidbody>();
            u.rb.mass = 0.4f;
            u.rb.linearDamping = 0.05f;
            u.rb.angularDamping = 0.6f;
            u.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            u.rb.linearVelocity = velocity;
            u.rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 9f;

            // Players never stop a throw and are never pushed by one.
            Collider own = go.GetComponent<Collider>();
            foreach (CharacterController cc in FindObjectsByType<CharacterController>(FindObjectsInactive.Include))
                if (own != null) Physics.IgnoreCollision(own, cc);

            All.Add(u);
            ProceduralAudio.Instance?.PlayThrowAt(pos);
            return u;
        }

        public static void DestroyAll()
        {
            for (int i = All.Count - 1; i >= 0; i--)
                if (All[i] != null) Destroy(All[i].gameObject);
            All.Clear();
            // Belt-and-suspenders sweep in case a utility was spawned or finished burning right on round reset.
            foreach (ThrowableUtility stray in FindObjectsByType<ThrowableUtility>(FindObjectsInactive.Include))
                if (stray != null) Destroy(stray.gameObject);
        }

        /// <summary>A burning flare within <paramref name="radius"/> of this point.</summary>
        public static bool FlareNear(Vector3 pos, float radius)
        {
            foreach (ThrowableUtility u in All)
                if (u != null && u.Type == UtilityType.Flare && u.flareLight != null && u.flareLight.enabled &&
                    (u.transform.position - pos).sqrMagnitude < radius * radius) return true;
            return false;
        }

        /// <summary>How strongly a burning flare dazzles someone looking toward it (used for NVG glare, 0..0.45).</summary>
        public static float ComputeFlareGlare(Vector3 eye, Vector3 forward)
        {
            float maxGlare = 0f;
            Vector3 fwd = forward.normalized;
            for (int i = 0; i < All.Count; i++)
            {
                ThrowableUtility u = All[i];
                if (u == null || u.Type != UtilityType.Flare || u.flareLight == null || !u.flareLight.enabled) continue;
                Vector3 target = u.transform.position + Vector3.up * 0.14f;
                Vector3 to = target - eye;
                float dist = to.magnitude;
                if (dist > 18f || dist < 0.15f) continue;
                Vector3 dir = to / dist;
                float dot = Vector3.Dot(fwd, dir);
                if (dot < 0.45f) continue;
                if (HasOpaqueBlocker(eye, dir, dist - 0.2f)) continue;
                float k = Mathf.InverseLerp(18f, 2.5f, dist) * Mathf.InverseLerp(0.45f, 0.96f, dot);
                maxGlare = Mathf.Max(maxGlare, k * 0.45f);
            }
            return maxGlare;
        }

        private static bool HasOpaqueBlocker(Vector3 origin, Vector3 dir, float distance)
        {
            if (distance <= 0.05f) return false;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i].collider;
                if (c is CharacterController || c.gameObject.layer == HumanCharacter.CorpseLayer ||
                    c.gameObject.layer == WeaponSystem.ViewmodelLayer) continue;
                // Light passes through transparent car windows.
                if (c.GetComponent<BreakableGlass>() != null) continue;
                return true;
            }
            return false;
        }

        private static GameObject BuildBody(UtilityType type)
        {
            string model = type == UtilityType.Flare ? "SM_RoadFlare" : (type == UtilityType.Flashbang ? "SM_Flashbang" : "SM_Decoy");
            GameObject prefab = Resources.Load<GameObject>("Weapons/" + model);
            GameObject go;
            if (prefab != null)
            {
                go = new GameObject(model);
                GameObject vis = Instantiate(prefab, go.transform, false);
                foreach (Collider c in vis.GetComponentsInChildren<Collider>()) Destroy(c);
                // Sizes of the props_kit.py models: origin at the bottom, long axis +Z.
                if (type == UtilityType.Decoy)
                {
                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(0.08f, 0.08f, 0.072f);
                    box.center = new Vector3(0f, 0f, 0.036f);
                }
                else
                {
                    CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
                    cap.direction = 2;
                    cap.radius = type == UtilityType.Flare ? 0.015f : 0.028f;
                    cap.height = type == UtilityType.Flare ? 0.23f : 0.122f;
                    cap.center = new Vector3(0f, 0f, cap.height * 0.5f);
                }
            }
            else
            {
                go = GameObject.CreatePrimitive(type == UtilityType.Decoy ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
                go.name = model + " (stand-in)";
                Color c = type == UtilityType.Flare ? new Color(0.72f, 0.07f, 0.05f)
                        : type == UtilityType.Flashbang ? new Color(0.24f, 0.27f, 0.22f)
                        : new Color(0.36f, 0.37f, 0.38f);
                go.transform.localScale = type == UtilityType.Flare ? new Vector3(0.05f, 0.13f, 0.05f)
                                        : type == UtilityType.Flashbang ? new Vector3(0.075f, 0.065f, 0.075f)
                                        : Vector3.one * 0.09f;
                go.GetComponent<Renderer>().sharedMaterial = ProceduralTextures.CreateUrpLitMaterial(c, null, null, 0.45f, type == UtilityType.Flare ? 0f : 0.6f, Vector2.one);
            }

            if (bounceMat == null)
                bounceMat = new PhysicsMaterial("UtilityBounce") { bounciness = 0.32f, dynamicFriction = 0.55f, staticFriction = 0.7f, bounceCombine = PhysicsMaterialCombine.Average };
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.sharedMaterial = bounceMat;
            foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.layer = HumanCharacter.CorpseLayer;
            return go;
        }

        private void OnDestroy()
        {
            All.Remove(this);
            if (flareLight != null)
            {
                ArenaLightingController.UnregisterExtraLight(flareLight);
                Destroy(flareLight.gameObject);
                flareLight = null;
            }
            if (flareLoop != null)
            {
                flareLoop.Stop();
                if (flareLoop.gameObject != gameObject) Destroy(flareLoop.gameObject);
                flareLoop = null;
            }
            if (flareInkSplash != null)
            {
                Destroy(flareInkSplash);
                flareInkSplash = null;
            }
            if (flareInkMat != null)
            {
                Destroy(flareInkMat);
                flareInkMat = null;
            }
        }

        private void OnCollisionEnter(Collision col)
        {
            float speed = col.relativeVelocity.magnitude;
            if (speed > 0.8f && Time.time - lastBounce > 0.08f)
            {
                lastBounce = Time.time;
                ProceduralAudio.Instance?.PlayUtilityBounceAt(transform.position, speed / 6f);
                AcousticRipple.Spawn(transform.position, Mathf.Clamp(speed * 0.25f, 0.9f, 2.2f),
                    new Color(AcousticRipple.SonarCyan.r, AcousticRipple.SonarCyan.g, AcousticRipple.SonarCyan.b, 0.55f), 0.7f);
            }
            if (!landed && col.contactCount > 0 && col.GetContact(0).normal.y > 0.55f)
            {
                landed = true;
                landedAt = age;
            }
        }

        private void Update()
        {
            if (done) return;
            age += Time.deltaTime;
            switch (Type)
            {
                case UtilityType.Flare: TickFlare(); break;
                case UtilityType.Flashbang: TickFlashbang(); break;
                default: TickDecoy(); break;
            }
        }

        // ------------------------------------------------------------------ flare

        private void TickFlare()
        {
            if (flareLight == null && age > 0.25f) Ignite();
            if (flareLight == null) return;

            float left = FlareBurnTime - age;
            if (left <= 0f)
            {
                done = true;
                ArenaLightingController.UnregisterExtraLight(flareLight);
                Destroy(flareLight.gameObject);
                if (flareInkSplash != null) Destroy(flareInkSplash);
                if (flareLoop != null) flareLoop.Stop();
                Destroy(gameObject, 6f);
                return;
            }

            // Burning magnesium never holds still.
            float fade = Mathf.Clamp01(left / 1.2f);
            float flick = 0.78f + 0.22f * Mathf.PerlinNoise(Time.time * 11f, 0.3f) + UnityEngine.Random.Range(-0.06f, 0.06f);
            flareLight.intensity = 10f * flick * fade;
            flareLight.transform.position = transform.position + Vector3.up * 0.14f;
            if (flareInkSplash != null && flareInkMat != null)
            {
                flareInkSplash.transform.position = new Vector3(transform.position.x, 0.022f, transform.position.z);
                float spScale = (2.7f + 0.22f * flick) * (0.6f + 0.4f * fade);
                flareInkSplash.transform.localScale = Vector3.one * spScale;
                Color ic = new Color(1f, 0.14f, 0.22f, 0.82f * flick * fade);
                flareInkMat.color = ic;
                if (flareInkMat.HasProperty("_BaseColor")) flareInkMat.SetColor("_BaseColor", ic);
            }
            if (flareLoop != null) flareLoop.volume = 0.42f * fade;

            smokeTimer -= Time.deltaTime;
            if (smokeTimer <= 0f)
            {
                smokeTimer = 0.14f;
                SpawnSmoke(transform.position + Vector3.up * 0.06f, new Color(1f, 0.18f, 0.26f, 0.42f * fade));
            }
        }

        private void Ignite()
        {
            GameObject lg = new GameObject("FlareLight");
            lg.transform.position = transform.position + Vector3.up * 0.14f;
            flareLight = lg.AddComponent<Light>();
            flareLight.type = LightType.Point;
            flareLight.color = new Color(1f, 0.14f, 0.22f);   // Vermilion Ink #FF2438
            flareLight.range = 12.5f;
            flareLight.intensity = 10f;
            flareLight.shadows = LightShadows.Soft;
            flareLight.shadowStrength = 0.8f;
            ArenaLightingController.RegisterExtraLight(flareLight);

            // CARBON CHALK: vermilion graphic ink-splatter glow painted on the charcoal floor under the flare.
            flareInkSplash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(flareInkSplash.GetComponent<Collider>());
            flareInkSplash.name = "FlareInkSplash";
            flareInkSplash.transform.position = new Vector3(transform.position.x, 0.022f, transform.position.z);
            flareInkSplash.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            flareInkSplash.transform.localScale = Vector3.one * 2.8f;
            flareInkMat = CreateInkSplashMaterial(new Color(1f, 0.14f, 0.22f, 0.82f));
            Renderer sr = flareInkSplash.GetComponent<Renderer>();
            sr.sharedMaterial = flareInkMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(glow.GetComponent<Collider>());
            glow.name = "FlareGlow";
            glow.transform.SetParent(lg.transform, false);
            glow.GetComponent<Renderer>().sharedMaterial = ArenaLightingController.CreateGlowMaterial(new Color(1f, 0.20f, 0.28f, 0.95f));
            glow.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.AddComponent<FaceCamera>().Init(0.85f, null);

            ProceduralAudio.Instance?.PlayFlareIgniteAt(transform.position);
            if (ProceduralAudio.Instance != null) flareLoop = ProceduralAudio.Instance.StartFlareLoop(transform);
        }

        private static Texture2D GetInkSplashTexture()
        {
            if (inkSplashTex != null) return inkSplashTex;
            const int s = 256;
            inkSplashTex = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "VermilionInkSplash" };
            float c = (s - 1) * 0.5f;
            // Fixed deterministic ink splatter droplets around the core
            Vector3[] drops =
            {
                new Vector3(0.62f, 0.18f, 0.07f), new Vector3(-0.58f, 0.28f, 0.06f), new Vector3(0.24f, -0.64f, 0.08f),
                new Vector3(-0.42f, -0.52f, 0.065f), new Vector3(0.48f, -0.42f, 0.055f), new Vector3(-0.68f, -0.15f, 0.05f),
                new Vector3(0.12f, 0.68f, 0.06f), new Vector3(-0.22f, 0.62f, 0.05f), new Vector3(0.76f, -0.08f, 0.04f),
                new Vector3(-0.15f, -0.76f, 0.045f), new Vector3(0.55f, 0.48f, 0.045f), new Vector3(-0.55f, 0.56f, 0.04f)
            };
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float lobe = 0.44f + 0.11f * Mathf.Sin(ang * 4f + 0.4f) + 0.07f * Mathf.Cos(ang * 7f - 1.1f)
                               + 0.05f * Mathf.Sin(ang * 13f + 2.0f) + 0.03f * Mathf.Cos(ang * 21f);
                    float body = Mathf.Clamp01((lobe - r) * 14f);
                    for (int k = 0; k < drops.Length; k++)
                    {
                        float dd = Mathf.Sqrt((dx - drops[k].x) * (dx - drops[k].x) + (dy - drops[k].y) * (dy - drops[k].y));
                        body = Mathf.Max(body, Mathf.Clamp01((drops[k].z - dd) * 32f));
                    }
                    float glow = Mathf.Exp(-r * r * 5.0f) * 0.72f;
                    inkSplashTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(body * 0.88f, glow))));
                }
            }
            inkSplashTex.Apply();
            return inkSplashTex;
        }

        private static Material CreateInkSplashMaterial(Color color)
        {
            Material m = new Material(ProceduralTextures.GetSafeUnlitShader());
            Texture2D tex = GetInkSplashTexture();
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.shader.name.Contains("Universal Render Pipeline/Unlit"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);   // additive graphic vermilion wash
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            m.renderQueue = 3040;
            return m;
        }

        // ------------------------------------------------------------------ flashbang

        private void TickFlashbang()
        {
            if (age < FlashFuse) return;
            done = true;
            Vector3 p = transform.position;
            ProceduralAudio.Instance?.PlayFlashbangAt(p);

            GameObject lg = new GameObject("FlashbangLight");
            lg.transform.position = p + Vector3.up * 0.2f;
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Color.white;
            l.range = 22f;
            l.intensity = 60f;
            Destroy(lg, 0.09f);
            for (int i = 0; i < 5; i++)
                SpawnSmoke(p + UnityEngine.Random.insideUnitSphere * 0.2f, new Color(0.8f, 0.8f, 0.82f, 0.45f), 0.25f, 1.3f, 1.6f);

            OnFlashbangExploded?.Invoke(p);
            Destroy(gameObject);
        }

        /// <summary>
        /// How hard a flashbang at <paramref name="bang"/> hits someone looking along <paramref name="forward"/>
        /// from <paramref name="eye"/>: 0 = not at all (turned away or blocked by wall), 1 = full whiteout.
        /// </summary>
        public static float FlashExposure(Vector3 eye, Vector3 forward, Vector3 bang)
        {
            Vector3 to = bang - eye;
            float dist = to.magnitude;
            if (dist > 26f) return 0f;
            Vector3 dir = dist > 0.01f ? to / dist : forward.normalized;
            if (dist > 0.35f && HasOpaqueBlocker(eye, dir, dist - 0.25f)) return 0f;

            // Turning away (> ~81 deg off-axis or behind you) avoids blinding whiteout completely.
            float dot = dist > 0.01f ? Vector3.Dot(forward.normalized, dir) : 1f;
            if (dot <= 0.15f) return 0f;

            float distK = dist < 6f ? 1f : Mathf.InverseLerp(26f, 6f, dist);
            float angleK = dot >= 0.65f ? 1f : Mathf.Lerp(0.18f, 1f, (dot - 0.15f) / 0.50f);
            return Mathf.Clamp01(distK * angleK);
        }

        /// <summary>True when a flashbang has unblocked line of sight from <paramref name="eye"/> within <paramref name="maxDist"/>.</summary>
        public static bool HasClearLineOfSight(Vector3 eye, Vector3 target, float maxDist)
        {
            Vector3 to = target - eye;
            float dist = to.magnitude;
            if (dist > maxDist) return false;
            return dist <= 0.35f || !HasOpaqueBlocker(eye, to / dist, dist - 0.25f);
        }

        // ------------------------------------------------------------------ decoy

        private void TickDecoy()
        {
            if (decoyEnd < 0f)
            {
                if ((landed && age - landedAt > 0.5f) || age > 1.8f) decoyEnd = age + DecoyTime;
                return;
            }
            if (age >= decoyEnd)
            {
                done = true;
                Destroy(gameObject, 2f);
                return;
            }
            decoyTimer -= Time.deltaTime;
            if (decoyTimer > 0f) return;

            // Footsteps of someone running past, broken by a rattle every few steps.
            decoyStep++;
            Vector3 p = transform.position;
            if (decoyStep % 4 == 0)
            {
                ProceduralAudio.Instance?.PlayDecoyTickAt(p);
                NoiseBus.Emit(p, 22f, NoiseKind.Decoy, false);
                AcousticRipple.Spawn(p, 3.0f, new Color(AcousticRipple.SonarCyan.r, AcousticRipple.SonarCyan.g, AcousticRipple.SonarCyan.b, 0.85f), 1.0f);
                decoyTimer = 0.32f;
            }
            else
            {
                Vector3 step = p + new Vector3(Mathf.Sin(decoyStep * 1.3f), 0f, Mathf.Cos(decoyStep * 1.3f)) * 0.35f;
                ProceduralAudio.Instance?.PlayFootstepAt(step, DetectGroundSurface(p));
                NoiseBus.Emit(step, 17f, NoiseKind.Decoy, false);
                AcousticRipple.Spawn(step, 2.2f, new Color(AcousticRipple.SonarCyan.r, AcousticRipple.SonarCyan.g, AcousticRipple.SonarCyan.b, 0.70f), 0.95f);
                decoyTimer = UnityEngine.Random.Range(0.33f, 0.41f);
            }
        }

        private static SurfaceType DetectGroundSurface(Vector3 pos)
        {
            if (Physics.Raycast(pos + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 0.85f, ~0, QueryTriggerInteraction.Ignore))
            {
                SurfaceMaterial sm = hit.collider.GetComponent<SurfaceMaterial>() ?? hit.collider.GetComponentInParent<SurfaceMaterial>();
                if (sm != null) return sm.Surface;
            }
            return SurfaceType.Dirt;
        }

        // ------------------------------------------------------------------ smoke

        private static void SpawnSmoke(Vector3 pos, Color color, float startScale = 0.08f, float endScale = 0.55f, float life = 1.8f)
        {
            if (smokeTex == null) smokeTex = ProceduralTextures.GenerateSmokePuffTexture(64);
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(puff.GetComponent<Collider>());
            puff.name = "UtilitySmoke";
            puff.transform.position = pos;
            puff.transform.localScale = Vector3.one * startScale;

            Material mat = new Material(ProceduralTextures.GetSafeUnlitShader());
            mat.mainTexture = smokeTex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", smokeTex);
            if (mat.shader.name.Contains("Universal Render Pipeline/Unlit"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = 3000;
            puff.GetComponent<Renderer>().sharedMaterial = mat;
            puff.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            ImpactDustPuff anim = puff.AddComponent<ImpactDustPuff>();
            Vector3 drift = Vector3.up * UnityEngine.Random.Range(0.45f, 0.7f) + new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), 0f, UnityEngine.Random.Range(-0.08f, 0.08f));
            anim.Initialize(mat, color, startScale, endScale, drift, life, true, false);
        }
    }
}
