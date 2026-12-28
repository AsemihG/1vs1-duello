using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TacticalArena.EditorTools
{
    /// <summary>
    /// One-shot authoring tool: turns the Blender arena kit + Assets/Art/Data/arena_layout.json
    /// into a saved scene (Assets/Scenes/Arena.unity). After it runs, the arena is ordinary
    /// scene content: move, add or delete objects in the editor and save the scene.
    /// Running it again rebuilds the scene from the layout file and discards manual edits.
    /// </summary>
    public static class ArenaSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Arena.unity";
        private const string LayoutPath = "Assets/Art/Data/arena_layout.json";
        private const string MaterialDir = "Assets/Art/Materials/Arena/";
        private const string VolumeProfilePath = "Assets/Art/Data/ArenaVolumeProfile.asset";
        private const string SkyMaterialPath = MaterialDir + "SKY_GoldenHour.mat";

        [Serializable]
        private class LayoutItem
        {
            public string name;
            public string prefab;
            public float[] position;
            public float[] rotation;
        }

        [Serializable]
        private class Layout
        {
            public LayoutItem[] items;
        }

        [MenuItem("TacticalArena/1. Arena Sahnesini Kur (Blender kitinden)")]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Arena sahnesini yeniden kur",
                    ScenePath + " zaten var. Layout dosyasından yeniden kurulursa sahnede elle yaptığın değişiklikler kaybolur.",
                    "Yeniden kur", "Vazgeç"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        [MenuItem("TacticalArena/3. Yeni Parçaları Sahneye Ekle (layout'ta olup sahnede olmayanlar)")]
        public static void AddMissingFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddMissing();
        }

        /// <summary>
        /// Places layout items that the saved scene does not have yet (new kit pieces such as the night
        /// floodlight towers) without rebuilding the scene, so manual edits and baked lighting stay.
        /// The new pieces are not lightmapped; they get light probes instead.
        /// Batch mode: -executeMethod TacticalArena.EditorTools.ArenaSceneBuilder.AddMissing
        /// </summary>
        public static void AddMissing()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameObject rootGo = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "ArenaRoot");
            if (rootGo == null) throw new InvalidOperationException("ArenaRoot yok; önce sahneyi kur.");
            Transform root = rootGo.transform;
            var present = new HashSet<string>(root.GetComponentsInChildren<Transform>(true).Select(t => t.name));

            Layout layout = JsonUtility.FromJson<Layout>(AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath).text);
            var todo = layout.items.Where(it => !present.Contains(it.name)).ToList();
            foreach (string prefab in todo.Select(it => it.prefab).Distinct())
            {
                var mi = AssetImporter.GetAtPath(ArenaAssetPostprocessor.ModelDir + prefab + ".fbx") as ModelImporter;
                if (mi == null) continue;
                mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                mi.SaveAndReimport();
            }

            Transform Group(string n)
            {
                Transform g = root.Find(n);
                if (g == null)
                {
                    g = new GameObject(n).transform;
                    g.SetParent(root, false);
                }
                return g;
            }
            int added = 0;
            foreach (LayoutItem it in todo)
                if (PlaceItem(it, Group, StaticEditorFlags.BatchingStatic)) added++;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TacticalArena] Sahneye {added} yeni parça eklendi.");
        }

        /// <summary>Entry point for batch mode: -executeMethod TacticalArena.EditorTools.ArenaSceneBuilder.Build</summary>
        public static void Build()
        {
            CreateMaterials();
            RemapModelMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetupEnvironment();
            PlaceLayout();
            SetupCameraAndGame();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            BakeLighting();
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterInBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[TacticalArena] Arena sahnesi kuruldu: " + ScenePath);
        }

        // ------------------------------------------------------------------ materials

        /// <summary>
        /// Poly Haven props (CC0, Art/Source/polyhaven_kit.py): materials, darkroom tone, then scene placement.
        /// Batch mode: -executeMethod TacticalArena.EditorTools.ArenaSceneBuilder.InstallPolyHaven
        /// </summary>
        [MenuItem("TacticalArena/5. Poly Haven Parçalarını Kur")]
        public static void InstallPolyHaven()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateTexturedMaterials("T_PH_");
            AssetDatabase.SaveAssets();
            Darkroom35mmBuilder.ApplyPolyHaven();
            AddMissing();
        }

        private static void CreateMaterials()
        {
            Directory.CreateDirectory(MaterialDir);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new InvalidOperationException("URP Lit shader bulunamadı.");
            CreateTexturedMaterials("T_");

            Material glass = LoadOrCreateMaterial("MAT_Glass_Dirty", lit);
            glass.SetColor("_BaseColor", new Color(0.25f, 0.32f, 0.34f, 0.35f));
            glass.SetFloat("_Smoothness", 0.85f);
            glass.SetFloat("_Metallic", 0f);
            glass.SetFloat("_Surface", 1f);                        // transparent, alpha blended
            glass.SetFloat("_Blend", 0f);
            BaseShaderGUI.SetupMaterialBlendMode(glass);
            EditorUtility.SetDirty(glass);

            Material head = LoadOrCreateMaterial("MAT_Headlight", lit);
            head.SetColor("_BaseColor", new Color(0.88f, 0.86f, 0.78f));
            head.SetFloat("_Smoothness", 0.85f);
            EditorUtility.SetDirty(head);

            Material tail = LoadOrCreateMaterial("MAT_Taillight", lit);
            tail.SetColor("_BaseColor", new Color(0.74f, 0.14f, 0.12f));
            tail.SetFloat("_Smoothness", 0.8f);
            EditorUtility.SetDirty(tail);

            Material window = LoadOrCreateMaterial("MAT_Window_Dark", lit);
            window.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f));
            window.SetFloat("_Smoothness", 0.4f);
            window.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(window);

            AssetDatabase.SaveAssets();
        }

        /// <summary>One URP Lit material per T_*_BaseColor texture whose file name starts with the prefix.</summary>
        private static void CreateTexturedMaterials(string texturePrefix)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new InvalidOperationException("URP Lit shader bulunamadı.");

            string[] baseMaps = AssetDatabase.FindAssets("t:Texture2D", new[] { ArenaAssetPostprocessor.TextureDir.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("_BaseColor.png") && Path.GetFileName(p).StartsWith(texturePrefix))
                .ToArray();

            foreach (string basePath in baseMaps)
            {
                string file = Path.GetFileNameWithoutExtension(basePath);          // T_Wood_Planks_BaseColor
                string shortName = file.Substring(2, file.Length - 2 - "_BaseColor".Length);
                string prefix = ArenaAssetPostprocessor.TextureDir + "T_" + shortName;

                Material m = LoadOrCreateMaterial("MAT_" + shortName, lit);
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
                m.SetColor("_BaseColor", Color.white);

                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_Normal.png");
                if (normal != null)
                {
                    m.SetTexture("_BumpMap", normal);
                    m.SetFloat("_BumpScale", 1f);
                    m.EnableKeyword("_NORMALMAP");
                }

                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_MS.png");
                if (ms != null)
                {
                    m.SetTexture("_MetallicGlossMap", ms);
                    m.SetFloat("_Smoothness", 1f);                 // scales the map's alpha
                    m.SetFloat("_SmoothnessTextureChannel", 0f);   // alpha of the metallic map
                    m.EnableKeyword("_METALLICSPECGLOSSMAP");
                }

                if (shortName.StartsWith("Grass"))
                    m.SetFloat("_Cull", (float)CullMode.Off);      // single-plane blades, show both sides

                EditorUtility.SetDirty(m);
            }
        }

        private static Material LoadOrCreateMaterial(string name, Shader shader)
        {
            string path = MaterialDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            m.enableInstancing = true;
            return m;
        }

        private static void RemapModelMaterials()
        {
            foreach (string path in ModelPaths())
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                mi.SaveAndReimport();
            }
        }

        private static IEnumerable<string> ModelPaths()
        {
            return AssetDatabase.FindAssets("t:Model", new[] { ArenaAssetPostprocessor.ModelDir.TrimEnd('/') })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase));
        }

        // ------------------------------------------------------------------ scene content

        private static void PlaceLayout()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (json == null) throw new FileNotFoundException("Layout yok: " + LayoutPath);
            Layout layout = JsonUtility.FromJson<Layout>(json.text);

            var root = new GameObject("ArenaRoot").transform;
            var groups = new Dictionary<string, Transform>();
            Transform Group(string n)
            {
                if (!groups.TryGetValue(n, out Transform g))
                {
                    g = new GameObject(n).transform;
                    g.SetParent(root, false);
                    groups[n] = g;
                }
                return g;
            }

            foreach (LayoutItem it in layout.items)
                PlaceItem(it, Group, null);

            if (groups.TryGetValue("Grass", out Transform grass))
                grass.gameObject.AddComponent<GrassWindSway>();
        }

        /// <param name="forceFlags">Static flags for every piece instead of the per-group ones.</param>
        private static bool PlaceItem(LayoutItem it, Func<string, Transform> group, StaticEditorFlags? forceFlags)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArenaAssetPostprocessor.ModelDir + it.prefab + ".fbx");
            if (prefab == null)
            {
                Debug.LogWarning("[TacticalArena] Model bulunamadı: " + ArenaAssetPostprocessor.ModelDir + it.prefab + ".fbx");
                return false;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = it.name;
            string groupName = GroupOf(it.prefab);
            go.transform.SetParent(group(groupName), false);
            go.transform.localPosition = new Vector3(it.position[0], it.position[1], it.position[2]);
            go.transform.localRotation = Quaternion.Euler(it.rotation[0], it.rotation[1], it.rotation[2]);

            StaticEditorFlags flags = forceFlags ?? (groupName == "Grass" ? 0
                : groupName == "Details" ? StaticEditorFlags.BatchingStatic
                : StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI |
                  StaticEditorFlags.ReflectionProbeStatic);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, MovesAtRuntime(t) ? 0 : flags);
            return true;
        }

        /// <summary>Tires go flat and glass or lights change when shot; static batching would freeze them.</summary>
        private static bool MovesAtRuntime(Transform t)
        {
            return t.name.StartsWith("Wheel_") || t.name.StartsWith("Rim_") ||
                   t.name.StartsWith("Glass_") || t.name.StartsWith("Lamp_") ||
                   t.name.StartsWith("LampGlass") || t.name.StartsWith("StatusLamp") ||
                   t.name.StartsWith("WallLampGlass") || t.name.StartsWith("WarningLamp");
        }

        private static string GroupOf(string prefab)
        {
            if (prefab.StartsWith("SM_Crate") || prefab.StartsWith("SM_Barrier")) return "Cover";
            if (prefab.StartsWith("SM_Building") || prefab.StartsWith("SM_FireEscape")) return "Background";
            if (prefab.StartsWith("SM_Grass")) return "Grass";
            if (prefab.StartsWith("SM_DirtMound")) return "Details";
            if (prefab.StartsWith("SM_Car") || prefab.StartsWith("SM_Tire") ||
                prefab.StartsWith("SM_Generator") || prefab.StartsWith("SM_UtilityBox") || prefab.StartsWith("SM_MetalBarrel")) return "Props";
            if (prefab.StartsWith("SM_Floodlight") || prefab.StartsWith("SM_WallLamp") ||
                prefab.StartsWith("SM_WarningBeacon")) return "Lights";
            return "Structure";
        }

        // ------------------------------------------------------------------ lighting & post

        private static void SetupEnvironment()
        {
            var sunGo = new GameObject("Sun");
            sunGo.transform.rotation = Quaternion.Euler(44f, -35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.91f, 0.78f);
            sun.intensity = 2.0f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;

            Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find("Skybox/Procedural")) { name = "SKY_GoldenHour" };
                AssetDatabase.CreateAsset(sky, SkyMaterialPath);
            }
            sky.SetFloat("_SunSize", 0.045f);
            sky.SetFloat("_AtmosphereThickness", 0.9f);
            sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
            sky.SetColor("_GroundColor", new Color(0.38f, 0.33f, 0.27f));
            sky.SetFloat("_Exposure", 2.0f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
            // Explicit fill colours instead of the sky probe: keeps players readable in shadow.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.69f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.60f, 0.56f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.36f, 0.29f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.72f, 0.64f);
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 110f;

            // Metals need something to reflect; baked together with the ambient probe in BakeLighting.
            var probeGo = new GameObject("ArenaReflectionProbe");
            probeGo.transform.position = new Vector3(0f, 2.5f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.size = new Vector3(ArenaInfo.ArenaWidth + 2f, 14f, ArenaInfo.ArenaDepth + 2f);
            probe.center = new Vector3(0f, 4f, 0f);
            probe.boxProjection = true;
            probe.resolution = 256;

            var volGo = new GameObject("PostProcess");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = CreateVolumeProfile();
        }

        /// <summary>
        /// Bakes only the environment and reflection probe (no lightmaps). Without this the
        /// saved scene has no reflections and metals render black.
        /// </summary>
        private static void BakeLighting()
        {
            const string settingsPath = "Assets/Art/Data/ArenaLighting.lighting";
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
            if (settings == null)
            {
                settings = new LightingSettings { name = "ArenaLighting" };
                AssetDatabase.CreateAsset(settings, settingsPath);
            }
            settings.bakedGI = false;
            Lightmapping.lightingSettings = settings;
            if (!Lightmapping.Bake())
                Debug.LogWarning("[TacticalArena] Işık bake edilemedi; Window > Rendering > Lighting'den Generate Lighting çalıştır.");
        }

        private static VolumeProfile CreateVolumeProfile()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null)
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            T Add<T>() where T : VolumeComponent
            {
                T c = profile.Add<T>(true);
                c.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(c, profile);
                return c;
            }

            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            Bloom bloom = Add<Bloom>();
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);
            ColorAdjustments ca = Add<ColorAdjustments>();
            ca.postExposure.Override(0.35f);
            ca.contrast.Override(8f);
            ca.saturation.Override(6f);
            Vignette vig = Add<Vignette>();
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void SetupCameraAndGame()
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = ArenaInfo.PlayerSpawn + Vector3.up * 1.62f;
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.04f;
            cam.farClipPlane = 300f;
            cam.fieldOfView = 75f;
            camGo.AddComponent<AudioListener>();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            new GameObject("GameManager").AddComponent<GameManager>();
        }

        private static void RegisterInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
