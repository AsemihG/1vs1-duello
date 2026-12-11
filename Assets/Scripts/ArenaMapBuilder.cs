using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TacticalArena
{
    public class PenetrableCrate : MonoBehaviour
    {
        public float DamageMultiplier = 0.25f;
    }

    public static class ArenaMapBuilder
    {
        public static readonly Vector3 PlayerSpawn = new Vector3(0f, 0.1f, -11.5f);
        public static readonly Vector3 EnemySpawn = new Vector3(0f, 0.1f, 11.5f);

        public const float ArenaWidth = 36f;
        public const float ArenaDepth = 28f;

        public static GameObject BuildArena()
        {
            GameObject existing = GameObject.Find("ArenaRoot");
            if (existing != null) Object.DestroyImmediate(existing);

            GameObject root = new GameObject("ArenaRoot");

            SetupLightingAndAtmosphere(root);

            // Generate PBR textures + normal maps
            Texture2D dirtTex = ProceduralTextures.GenerateDirtGrassAlbedo(512);
            Texture2D dirtNorm = ProceduralTextures.GenerateNormalFromAlbedo(dirtTex, 2.0f);
            Material groundMat = ProceduralTextures.CreateUrpLitMaterial(Color.white, dirtTex, dirtNorm, 0.12f, 0f, new Vector2(6f, 5f));

            Texture2D wallTex = ProceduralTextures.GenerateSandstoneWallAlbedo(512);
            Texture2D wallNorm = ProceduralTextures.GenerateNormalFromAlbedo(wallTex, 2.6f);
            Material wallMat = ProceduralTextures.CreateUrpLitMaterial(Color.white, wallTex, wallNorm, 0.18f, 0f, new Vector2(6f, 1.5f));
            Material trimMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.55f, 0.48f, 0.38f), null, null, 0.25f, 0f, Vector2.one);

            Texture2D woodTex = ProceduralTextures.GenerateWoodCrateAlbedo(256);
            Texture2D woodNorm = ProceduralTextures.GenerateNormalFromAlbedo(woodTex, 3.0f);
            Material penetrableCrateMat = ProceduralTextures.CreateUrpLitMaterial(Color.white, woodTex, woodNorm, 0.22f, 0.02f, Vector2.one);

            Texture2D steelTex = ProceduralTextures.GenerateSteelContainerAlbedo(256);
            Texture2D steelNorm = ProceduralTextures.GenerateNormalFromAlbedo(steelTex, 3.2f);
            Material solidCrateMat = ProceduralTextures.CreateUrpLitMaterial(Color.white, steelTex, steelNorm, 0.55f, 0.65f, Vector2.one);

            // Ground
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Ground";
            floor.transform.SetParent(root.transform);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(ArenaWidth, 1f, ArenaDepth);
            floor.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Perimeter walls + pillars
            BuildWalls(root.transform, wallMat, trimMat);

            // Tactical Boxes: Blue = Solid (mermi geçirmez), Orange = Penetrable (mermi geçirir, %25 hasar)
            CreateBox(root.transform, "BlueCover_SpawnS", new Vector3(-3.3f, 0.625f, -7.8f), new Vector3(2.2f, 1.25f, 1.2f), solidCrateMat, false);
            CreateBox(root.transform, "OrangePen_SpawnS", new Vector3(3.3f, 0.625f, -7.8f), new Vector3(2.2f, 1.25f, 1.2f), penetrableCrateMat, true);
            CreateBox(root.transform, "OrangePen_SpawnN", new Vector3(-3.3f, 0.625f, 7.8f), new Vector3(2.2f, 1.25f, 1.2f), penetrableCrateMat, true);
            CreateBox(root.transform, "BlueCover_SpawnN", new Vector3(3.3f, 0.625f, 7.8f), new Vector3(2.2f, 1.25f, 1.2f), solidCrateMat, false);

            CreateBox(root.transform, "BlueCover_Mid", new Vector3(0f, 1.1f, 0f), new Vector3(2.3f, 2.2f, 2.1f), solidCrateMat, false);
            CreateBox(root.transform, "OrangePen_MidW", new Vector3(-5.8f, 1.05f, 0.2f), new Vector3(2.0f, 2.1f, 1.8f), penetrableCrateMat, true);
            CreateBox(root.transform, "OrangePen_MidE", new Vector3(5.8f, 1.05f, -0.2f), new Vector3(2.0f, 2.1f, 1.8f), penetrableCrateMat, true);

            CreateBox(root.transform, "BlueCover_FlankW", new Vector3(-12.2f, 0.9f, -5.0f), new Vector3(2.2f, 1.8f, 1.6f), solidCrateMat, false);
            CreateBox(root.transform, "BlueCover_FlankE", new Vector3(12.2f, 0.9f, 5.0f), new Vector3(2.2f, 1.8f, 1.6f), solidCrateMat, false);
            CreateBox(root.transform, "OrangePen_FlankNW", new Vector3(-12.2f, 0.65f, 5.0f), new Vector3(2.0f, 1.3f, 1.6f), penetrableCrateMat, true);
            CreateBox(root.transform, "OrangePen_FlankSE", new Vector3(12.2f, 0.65f, -5.0f), new Vector3(2.0f, 1.3f, 1.6f), penetrableCrateMat, true);

            CreateBox(root.transform, "OrangeStep_W", new Vector3(-2.0f, 0.38f, 0f), new Vector3(1.3f, 0.76f, 1.3f), penetrableCrateMat, true);
            CreateBox(root.transform, "OrangeStep_E", new Vector3(2.0f, 0.38f, 0f), new Vector3(1.3f, 0.76f, 1.3f), penetrableCrateMat, true);

            CreateBox(root.transform, "OrangeAngle_SW", new Vector3(-5.0f, 0.675f, -4.5f), new Vector3(1.8f, 1.35f, 1.1f), penetrableCrateMat, true);
            CreateBox(root.transform, "OrangeAngle_NE", new Vector3(5.0f, 0.675f, 4.5f), new Vector3(1.8f, 1.35f, 1.1f), penetrableCrateMat, true);

            // Wrecked car, tire stacks, grass & dirt mounds, distant skyline
            BuildDamagedCar(root.transform, new Vector3(9.0f, 0f, -0.3f));
            BuildTireStacks(root.transform);
            BuildGrassAndDirt(root.transform);
            BuildDistantSkyline(root.transform, wallMat);

            return root;
        }

        private static void SetupLightingAndAtmosphere(GameObject root)
        {
            Material skyAsset = Resources.Load<Material>("TacticalSkyMat");
            Shader skyShader = skyAsset != null ? skyAsset.shader : Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                Material skyMat = skyAsset != null ? new Material(skyAsset) : new Material(skyShader);
                skyMat.SetFloat("_SunSize", 0.045f);
                skyMat.SetFloat("_AtmosphereThickness", 1.15f);
                skyMat.SetColor("_SkyTint", new Color(0.55f, 0.72f, 0.90f));
                skyMat.SetColor("_GroundColor", new Color(0.38f, 0.33f, 0.27f));
                skyMat.SetFloat("_Exposure", 1.15f);
                RenderSettings.skybox = skyMat;
                RenderSettings.ambientMode = AmbientMode.Skybox;
                DynamicGI.UpdateEnvironment();
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.74f, 0.68f);
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 95f;

            // Warm golden-hour Directional Light
            Light[] existingLights = Object.FindObjectsByType<Light>();
            Light sun = null;
            foreach (Light l in existingLights)
            {
                if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("SunLight");
                sunGo.transform.SetParent(root.transform);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(44f, -35f, 0f);
            sun.color = new Color(1.0f, 0.94f, 0.82f);
            sun.intensity = 2.1f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;

            // URP Volume Post-Processing (ACES Tonemapping + Bloom + Vignette)
            Volume vol = Object.FindAnyObjectByType<Volume>();
            if (vol == null)
            {
                GameObject vGo = new GameObject("GlobalPostVolume");
                vGo.transform.SetParent(root.transform);
                vol = vGo.AddComponent<Volume>();
                vol.isGlobal = true;
            }
            VolumeProfile prof = Application.isPlaying ? vol.profile : vol.sharedProfile;
            if (prof == null)
            {
                prof = ScriptableObject.CreateInstance<VolumeProfile>();
                vol.sharedProfile = prof;
            }
            if (!prof.Has<Tonemapping>())
            {
                Tonemapping tm = prof.Add<Tonemapping>(true);
                tm.mode.Override(TonemappingMode.ACES);
            }
            if (!prof.Has<Bloom>())
            {
                Bloom bl = prof.Add<Bloom>(true);
                bl.threshold.Override(1.05f);
                bl.intensity.Override(0.45f);
            }
            if (!prof.Has<ColorAdjustments>())
            {
                ColorAdjustments ca = prof.Add<ColorAdjustments>(true);
                ca.contrast.Override(12f);
                ca.saturation.Override(8f);
            }
            if (!prof.Has<Vignette>())
            {
                Vignette vig = prof.Add<Vignette>(true);
                vig.intensity.Override(0.18f);
                vig.smoothness.Override(0.45f);
            }
        }

        private static void BuildWalls(Transform parent, Material wallMat, Material trimMat)
        {
            float h = 5.2f;
            CreateWall(parent, "Wall_N", new Vector3(0, h / 2f, ArenaDepth / 2f + 0.5f), new Vector3(ArenaWidth + 2f, h, 1f), wallMat, trimMat);
            CreateWall(parent, "Wall_S", new Vector3(0, h / 2f, -ArenaDepth / 2f - 0.5f), new Vector3(ArenaWidth + 2f, h, 1f), wallMat, trimMat);
            CreateWall(parent, "Wall_W", new Vector3(-ArenaWidth / 2f - 0.5f, h / 2f, 0), new Vector3(1f, h, ArenaDepth), wallMat, trimMat);
            CreateWall(parent, "Wall_E", new Vector3(ArenaWidth / 2f + 0.5f, h / 2f, 0), new Vector3(1f, h, ArenaDepth), wallMat, trimMat);

            // Corner pillars
            float[] px = { -ArenaWidth / 2f, 0f, ArenaWidth / 2f };
            float[] pz = { -ArenaDepth / 2f, ArenaDepth / 2f };
            foreach (float x in px)
            {
                foreach (float z in pz)
                {
                    GameObject pil = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    pil.name = "Pillar";
                    pil.transform.SetParent(parent);
                    pil.transform.position = new Vector3(x, (h + 0.4f) / 2f, z);
                    pil.transform.localScale = new Vector3(1.5f, h + 0.4f, 1.5f);
                    pil.GetComponent<Renderer>().sharedMaterial = trimMat;
                }
            }
        }

        private static void CreateWall(Transform parent, string name, Vector3 pos, Vector3 scale, Material wallMat, Material trimMat)
        {
            GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = name;
            w.transform.SetParent(parent);
            w.transform.position = pos;
            w.transform.localScale = scale;
            w.GetComponent<Renderer>().sharedMaterial = wallMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name = name + "_Cap";
            cap.transform.SetParent(parent);
            cap.transform.position = new Vector3(pos.x, scale.y + 0.15f, pos.z);
            cap.transform.localScale = new Vector3(scale.x + 0.25f, 0.3f, scale.z + 0.25f);
            cap.GetComponent<Renderer>().sharedMaterial = trimMat;

            // Grounded stone plinth along wall base
            GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(plinth.GetComponent<Collider>());
            plinth.name = name + "_Base";
            plinth.transform.SetParent(parent);
            plinth.transform.position = new Vector3(pos.x, 0.28f, pos.z);
            plinth.transform.localScale = new Vector3(scale.x + 0.16f, 0.56f, scale.z + 0.16f);
            plinth.GetComponent<Renderer>().sharedMaterial = trimMat;
        }

        private static void CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool penetrable)
        {
            // Core solid collider + inner body
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent);
            box.transform.position = pos;
            box.transform.localScale = scale;
            box.GetComponent<Renderer>().sharedMaterial = mat;

            if (penetrable)
            {
                box.AddComponent<PenetrableCrate>();
                AddWoodCrateDetails(parent, pos, scale);
            }
            else
            {
                AddSteelContainerDetails(parent, pos, scale);
            }
        }

        private static void AddWoodCrateDetails(Transform parent, Vector3 pos, Vector3 s)
        {
            GameObject det = new GameObject("WoodCrateTrim");
            det.transform.SetParent(parent, false);
            det.transform.position = pos;

            Material frameWood = ProceduralTextures.CreateUrpLitMaterial(new Color(0.42f, 0.24f, 0.10f), null, null, 0.18f, 0.02f, Vector2.one);
            Material bracketSteel = ProceduralTextures.CreateUrpLitMaterial(new Color(0.14f, 0.16f, 0.18f), null, null, 0.55f, 0.80f, Vector2.one);

            void Trim(Vector3 lp, Vector3 ls, Material m)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(det.transform, false);
                g.transform.localPosition = lp;
                g.transform.localScale = ls;
                g.GetComponent<Renderer>().sharedMaterial = m;
            }

            float t = 0.09f;
            float hx = s.x * 0.5f;
            float hy = s.y * 0.5f;
            float hz = s.z * 0.5f;

            // 4 vertical corner posts + dark steel corner brackets
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Trim(new Vector3(sx * (hx - t * 0.35f), 0f, sz * (hz - t * 0.35f)), new Vector3(t, s.y + 0.02f, t), frameWood);
                    Trim(new Vector3(sx * (hx - 0.02f), hy - 0.06f, sz * (hz - 0.02f)), new Vector3(0.12f, 0.12f, 0.12f), bracketSteel);
                    Trim(new Vector3(sx * (hx - 0.02f), -hy + 0.06f, sz * (hz - 0.02f)), new Vector3(0.12f, 0.12f, 0.12f), bracketSteel);
                }
            }

            // Top & bottom perimeter frame rails
            for (int sy = -1; sy <= 1; sy += 2)
            {
                float y = sy * (hy - t * 0.35f);
                Trim(new Vector3(0f, y, hz - t * 0.35f), new Vector3(s.x + 0.02f, t, t), frameWood);
                Trim(new Vector3(0f, y, -hz + t * 0.35f), new Vector3(s.x + 0.02f, t, t), frameWood);
                Trim(new Vector3(hx - t * 0.35f, y, 0f), new Vector3(t, t, s.z + 0.02f), frameWood);
                Trim(new Vector3(-hx + t * 0.35f, y, 0f), new Vector3(t, t, s.z + 0.02f), frameWood);
            }

            // Center horizontal reinforcement band
            Trim(new Vector3(0f, 0f, 0f), new Vector3(s.x + 0.03f, 0.07f, s.z + 0.03f), frameWood);
        }

        private static void AddSteelContainerDetails(Transform parent, Vector3 pos, Vector3 s)
        {
            GameObject det = new GameObject("SteelContainerTrim");
            det.transform.SetParent(parent, false);
            det.transform.position = pos;

            Material heavySteel = ProceduralTextures.CreateUrpLitMaterial(new Color(0.08f, 0.17f, 0.34f), null, null, 0.58f, 0.78f, Vector2.one);
            Material lockBarMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.45f, 0.48f, 0.52f), null, null, 0.78f, 0.90f, Vector2.one);

            void Trim(Vector3 lp, Vector3 ls, Material m)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(det.transform, false);
                g.transform.localPosition = lp;
                g.transform.localScale = ls;
                g.GetComponent<Renderer>().sharedMaterial = m;
            }

            float hx = s.x * 0.5f;
            float hy = s.y * 0.5f;
            float hz = s.z * 0.5f;

            // Heavy corner structural beams & top/bottom frame
            Trim(new Vector3(0f, hy - 0.05f, 0f), new Vector3(s.x + 0.06f, 0.11f, s.z + 0.06f), heavySteel);
            Trim(new Vector3(0f, -hy + 0.05f, 0f), new Vector3(s.x + 0.06f, 0.11f, s.z + 0.06f), heavySteel);

            // 3D vertical corrugated steel ribs along front/back faces
            int ribCount = Mathf.Max(3, Mathf.FloorToInt(s.x / 0.36f));
            for (int i = 0; i < ribCount; i++)
            {
                float rx = Mathf.Lerp(-hx + 0.22f, hx - 0.22f, ribCount > 1 ? i / (float)(ribCount - 1) : 0.5f);
                Trim(new Vector3(rx, 0f, 0f), new Vector3(0.09f, s.y - 0.12f, s.z + 0.05f), heavySteel);
            }

            // Double-door steel lock bars on side ends
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Trim(new Vector3(sx * (hx + 0.03f), 0f, -0.20f), new Vector3(0.035f, s.y - 0.20f, 0.035f), lockBarMat);
                Trim(new Vector3(sx * (hx + 0.03f), 0f, 0.20f), new Vector3(0.035f, s.y - 0.20f, 0.035f), lockBarMat);
            }
        }

        private static void BuildDamagedCar(Transform parent, Vector3 pos)
        {
            GameObject car = new GameObject("DamagedCar");
            car.transform.SetParent(parent);
            car.transform.position = pos;
            car.transform.rotation = Quaternion.Euler(0f, -15f, -3.5f);

            Material paint = ProceduralTextures.CreateUrpLitMaterial(new Color(0.48f, 0.12f, 0.10f), null, null, 0.42f, 0.55f, Vector2.one);
            Material rust = ProceduralTextures.CreateUrpLitMaterial(new Color(0.32f, 0.20f, 0.11f), null, null, 0.12f, 0.25f, Vector2.one);
            Material darkMetal = ProceduralTextures.CreateUrpLitMaterial(new Color(0.14f, 0.16f, 0.18f), null, null, 0.45f, 0.7f, Vector2.one);
            Material rubber = ProceduralTextures.CreateUrpLitMaterial(new Color(0.08f, 0.08f, 0.09f), null, null, 0.18f, 0.05f, Vector2.one);
            Material glass = ProceduralTextures.CreateUrpLitMaterial(new Color(0.45f, 0.58f, 0.65f, 0.55f), null, null, 0.85f, 0.1f, Vector2.one);

            void Part(PrimitiveType type, string n, Vector3 p, Vector3 s, Vector3 rot, Material m)
            {
                GameObject go = GameObject.CreatePrimitive(type);
                go.name = n;
                go.transform.SetParent(car.transform, false);
                go.transform.localPosition = p;
                go.transform.localScale = s;
                go.transform.localRotation = Quaternion.Euler(rot);
                go.GetComponent<Renderer>().sharedMaterial = m;
            }

            Part(PrimitiveType.Cube, "Chassis", new Vector3(0, 0.58f, 0), new Vector3(1.8f, 0.62f, 4.1f), Vector3.zero, paint);
            Part(PrimitiveType.Cube, "Cabin", new Vector3(0, 1.15f, 0.15f), new Vector3(1.6f, 0.56f, 1.85f), Vector3.zero, paint);
            Part(PrimitiveType.Cube, "Windshield", new Vector3(0, 1.12f, -0.78f), new Vector3(1.44f, 0.44f, 0.06f), new Vector3(-22f, 0, 0), glass);
            Part(PrimitiveType.Cube, "PoppedHood", new Vector3(-0.04f, 0.98f, -1.42f), new Vector3(1.68f, 0.08f, 1.18f), new Vector3(18f, 0, 4f), rust);
            Part(PrimitiveType.Cube, "EngineBlock", new Vector3(0, 0.78f, -1.45f), new Vector3(0.85f, 0.34f, 0.7f), Vector3.zero, darkMetal);
            Part(PrimitiveType.Cube, "FrontBumper", new Vector3(0.05f, 0.34f, -2.12f), new Vector3(1.84f, 0.22f, 0.18f), new Vector3(0, 0, -8f), darkMetal);
            Part(PrimitiveType.Cube, "RearBumper", new Vector3(0, 0.38f, 2.1f), new Vector3(1.8f, 0.22f, 0.16f), Vector3.zero, darkMetal);

            // 3 wheels (missing front-right!)
            Vector3[] wPos = { new Vector3(-0.9f, 0.35f, -1.25f), new Vector3(-0.9f, 0.35f, 1.25f), new Vector3(0.9f, 0.35f, 1.25f) };
            for (int i = 0; i < wPos.Length; i++)
            {
                Part(PrimitiveType.Cylinder, "Wheel_" + i, wPos[i], new Vector3(0.7f, 0.14f, 0.7f), new Vector3(0, 0, 90f), rubber);
            }
        }

        private static void BuildTireStacks(Transform parent)
        {
            Material rubber = ProceduralTextures.CreateUrpLitMaterial(new Color(0.08f, 0.08f, 0.09f), null, null, 0.2f, 0.05f, Vector2.one);
            Material rim = ProceduralTextures.CreateUrpLitMaterial(new Color(0.45f, 0.48f, 0.52f), null, null, 0.65f, 0.8f, Vector2.one);

            (Vector3 pos, int count)[] stacks =
            {
                (new Vector3(10.2f, 0f, 2.4f), 2),
                (new Vector3(11.1f, 0f, 3.1f), 1),
                (new Vector3(-9.5f, 0f, 2.6f), 2),
                (new Vector3(-10.3f, 0f, -2.0f), 3),
                (new Vector3(7.4f, 0f, -8.4f), 2),
                (new Vector3(-7.4f, 0f, 8.4f), 2),
                (new Vector3(14.5f, 0f, 0f), 2),
                (new Vector3(-14.5f, 0f, 0f), 2)
            };

            foreach (var st in stacks)
            {
                for (int i = 0; i < st.count; i++)
                {
                    GameObject tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    tire.name = "Tire";
                    tire.transform.SetParent(parent);
                    tire.transform.position = new Vector3(st.pos.x + (i > 0 ? 0.04f * (i % 2 == 0 ? 1 : -1) : 0), 0.14f + i * 0.28f, st.pos.z);
                    tire.transform.localScale = new Vector3(0.84f, 0.14f, 0.84f);
                    tire.GetComponent<Renderer>().sharedMaterial = rubber;
                }

                GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                hub.name = "TireRim";
                hub.transform.SetParent(parent);
                hub.transform.position = new Vector3(st.pos.x, st.count * 0.28f, st.pos.z);
                hub.transform.localScale = new Vector3(0.42f, 0.02f, 0.42f);
                hub.GetComponent<Renderer>().sharedMaterial = rim;
            }
        }

        private static void BuildGrassAndDirt(Transform parent)
        {
            Material grassMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.24f, 0.39f, 0.14f), null, null, 0.1f, 0f, Vector2.one);
            Material dirtMoundMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.32f, 0.24f, 0.16f), null, null, 0.08f, 0f, Vector2.one);

            Random.InitState(42);
            for (int i = 0; i < 70; i++)
            {
                float gx = Random.Range(-ArenaWidth / 2f + 1.8f, ArenaWidth / 2f - 1.8f);
                float gz = Random.Range(-ArenaDepth / 2f + 1.8f, ArenaDepth / 2f - 1.8f);
                float h = Random.Range(0.18f, 0.34f);

                GameObject tuft = new GameObject("GrassTuft");
                tuft.transform.SetParent(parent);
                tuft.transform.position = new Vector3(gx, h * 0.45f, gz);
                tuft.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 180f), 0);

                for (int b = 0; b < 2; b++)
                {
                    GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(blade.GetComponent<Collider>());
                    blade.transform.SetParent(tuft.transform, false);
                    blade.transform.localScale = new Vector3(0.32f, h, 1f);
                    blade.transform.localRotation = Quaternion.Euler(0, b * 90f, 0);
                    blade.GetComponent<Renderer>().sharedMaterial = grassMat;
                }
            }

            Vector3[] mounds =
            {
                new Vector3(-15.5f, 0f, -9.8f),
                new Vector3(15.5f, 0f, 9.8f),
                new Vector3(-15.8f, 0f, 7.2f),
                new Vector3(15.2f, 0f, -8.5f)
            };
            foreach (Vector3 mp in mounds)
            {
                GameObject m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                m.name = "DirtMound";
                m.transform.SetParent(parent);
                m.transform.position = mp;
                m.transform.localScale = new Vector3(2.8f, 0.65f, 2.4f);
                m.GetComponent<Renderer>().sharedMaterial = dirtMoundMat;
            }
        }

        private static void BuildDistantSkyline(Transform parent, Material buildingMat)
        {
            // Surrounding Dust2-like distant structures outside courtyard walls
            (Vector3 pos, Vector3 scale)[] buildings =
            {
                (new Vector3(-28f, 6f, 22f), new Vector3(10f, 12f, 10f)),
                (new Vector3(-12f, 4.5f, 26f), new Vector3(12f, 9f, 8f)),
                (new Vector3(14f, 7f, 25f), new Vector3(11f, 14f, 9f)),
                (new Vector3(28f, 5f, -20f), new Vector3(10f, 10f, 12f)),
                (new Vector3(-27f, 5.5f, -18f), new Vector3(9f, 11f, 11f)),
                (new Vector3(4f, 4f, -25f), new Vector3(14f, 8f, 8f))
            };
            foreach (var b in buildings)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name = "DistantBuilding";
                go.transform.SetParent(parent);
                go.transform.position = b.pos;
                go.transform.localScale = b.scale;
                go.GetComponent<Renderer>().sharedMaterial = buildingMat;
            }
        }
    }
}
