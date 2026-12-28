using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TacticalArena.EditorTools
{
    /// <summary>
    /// Applies the DARKROOM 35mm silver-gelatin monochrome PBR art direction across all Arena
    /// materials while preserving real URP/Lit normals, smoothness, shadows and 2K PBR weapons.
    /// Generates Tri-X silver-gelatin monochrome BaseColor maps in Assets/Art/Textures/Arena/Darkroom/
    /// directly from the authored Arena textures so neutral lights render as velvety B&W 35mm film
    /// while active colored lights (safelight crimson flares, tungsten flashlights, NVG) bleed vivid
    /// chemical color naturally onto every surface.
    /// Batch mode: -executeMethod TacticalArena.EditorTools.Darkroom35mmBuilder.Apply
    /// </summary>
    public static class Darkroom35mmBuilder
    {
        private const string ArenaMatDir = "Assets/Art/Materials/Arena/";
        private const string CombatMatDir = "Assets/Art/Materials/Combat/";
        private const string SrcTexDir = "Assets/Art/Textures/Arena/";
        private const string DrTexDir = "Assets/Art/Textures/Arena/Darkroom/";

        private readonly struct ToneProfile
        {
            public readonly float Gamma, Contrast, Lift, Gain;
            public readonly Color Tint;
            public ToneProfile(float gamma, float contrast, float lift, float gain, float r, float g, float b)
            {
                Gamma = gamma; Contrast = contrast; Lift = lift; Gain = gain;
                Tint = new Color(r, g, b, 1f);
            }
        }

        // Penetrable wooden crates stay lighter silver-grey so they contrast cleanly against darker steel cover.
        private static readonly Dictionary<string, ToneProfile> Profiles = new Dictionary<string, ToneProfile>
        {
            ["T_Sandstone_Blocks_BaseColor.png"] = new ToneProfile(1.05f, 1.22f, -0.02f, 0.88f, 0.98f, 0.99f, 1.02f),
            ["T_Sandstone_Trim_BaseColor.png"]   = new ToneProfile(1.00f, 1.18f,  0.00f, 0.94f, 0.98f, 0.99f, 1.02f),
            ["T_Plaster_Sand_BaseColor.png"]     = new ToneProfile(1.08f, 1.20f, -0.03f, 0.82f, 0.98f, 0.99f, 1.02f),
            ["T_Ground_Dirt_BaseColor.png"]      = new ToneProfile(1.15f, 1.28f, -0.04f, 0.72f, 0.97f, 0.98f, 1.02f),
            ["T_Steel_BluePaint_BaseColor.png"]  = new ToneProfile(1.22f, 1.30f, -0.03f, 0.62f, 0.96f, 0.98f, 1.03f),
            ["T_Steel_Dark_BaseColor.png"]       = new ToneProfile(1.25f, 1.28f, -0.02f, 0.56f, 0.96f, 0.98f, 1.02f),
            ["T_Steel_Galvanized_BaseColor.png"] = new ToneProfile(1.02f, 1.24f, -0.01f, 0.86f, 0.97f, 0.99f, 1.02f),
            ["T_Rust_BaseColor.png"]             = new ToneProfile(1.12f, 1.25f, -0.02f, 0.72f, 1.00f, 0.98f, 0.96f),
            ["T_Wood_Planks_BaseColor.png"]      = new ToneProfile(0.86f, 1.24f,  0.03f, 1.14f, 1.01f, 1.00f, 0.98f),
            ["T_Wood_Frame_BaseColor.png"]       = new ToneProfile(0.90f, 1.26f,  0.01f, 1.05f, 1.01f, 1.00f, 0.98f),
            ["T_Car_PaintRust_BaseColor.png"]    = new ToneProfile(1.14f, 1.32f, -0.02f, 0.74f, 0.97f, 0.98f, 1.02f),
            ["T_Rubber_BaseColor.png"]           = new ToneProfile(1.22f, 1.20f, -0.02f, 0.62f, 0.98f, 0.98f, 1.00f),
            ["T_Grass_Dry_BaseColor.png"]        = new ToneProfile(1.10f, 1.18f, -0.02f, 0.76f, 0.98f, 0.99f, 1.00f),
            // Concrete stops bullets, so the barrier stays darker than the penetrable wood crates.
            // Poly Haven props (CC0, Art/Source/polyhaven_kit.py). Keep at the end: grain seeds follow the order.
            ["T_PH_CarCovered_BaseColor.png"]      = new ToneProfile(0.90f, 1.15f,  0.01f, 0.95f, 0.98f, 0.99f, 1.02f),
            ["T_PH_BarrierConcrete_BaseColor.png"] = new ToneProfile(1.20f, 1.25f, -0.03f, 0.55f, 0.98f, 0.99f, 1.02f),
            ["T_PH_UtilityBox_A_BaseColor.png"]    = new ToneProfile(1.10f, 1.25f, -0.02f, 0.80f, 0.97f, 0.99f, 1.02f),
            ["T_PH_UtilityBox_B_BaseColor.png"]    = new ToneProfile(1.10f, 1.25f, -0.02f, 0.80f, 0.97f, 0.99f, 1.02f),
            ["T_PH_RollerShutter_BaseColor.png"]   = new ToneProfile(1.10f, 1.22f, -0.02f, 0.80f, 0.97f, 0.99f, 1.02f),
            ["T_PH_FireEscape_A_BaseColor.png"]    = new ToneProfile(0.85f, 1.10f,  0.02f, 1.00f, 0.98f, 0.99f, 1.02f),
            ["T_PH_FireEscape_B_BaseColor.png"]    = new ToneProfile(0.85f, 1.10f,  0.02f, 1.00f, 0.98f, 0.99f, 1.02f),
        };

        [MenuItem("TacticalArena/4. Darkroom 35mm Sanat Kitini Uygula")]
        public static void Apply()
        {
            GenerateSilverGelatinTextures();
            AssetDatabase.Refresh();
            ConfigureDarkroomTextures();

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                Debug.LogError("[Darkroom35mm] 'Universal Render Pipeline/Lit' bulunamadı!");
                return;
            }

            // All Arena surfaces use velvety silver-gelatin monochrome textures under real URP/Lit PBR:
            // neutral lights read as 35mm B&W film; red flares & warm tungsten flashlights bleed vivid color!
            ApplyArenaPbr("MAT_Sandstone_Blocks.mat", "T_DR_Sandstone_Blocks_BaseColor.png", Color.white, 0.28f, 0.0f);
            ApplyArenaPbr("MAT_Sandstone_Trim.mat",   "T_DR_Sandstone_Trim_BaseColor.png",   Color.white, 0.30f, 0.0f);
            ApplyArenaPbr("MAT_Plaster_Sand.mat",     "T_DR_Plaster_Sand_BaseColor.png",     Color.white, 0.22f, 0.0f);
            // Slightly damp industrial concrete courtyard catches crimson flare & tungsten reflections.
            ApplyArenaPbr("MAT_Ground_Dirt.mat",      "T_DR_Ground_Dirt_BaseColor.png",      new Color(0.92f, 0.93f, 0.95f), 0.44f, 0.04f);

            ApplyArenaPbr("MAT_Steel_BluePaint.mat",  "T_DR_Steel_BluePaint_BaseColor.png",  new Color(0.86f, 0.88f, 0.92f), 0.50f, 0.65f);
            ApplyArenaPbr("MAT_Steel_Dark.mat",       "T_DR_Steel_Dark_BaseColor.png",       new Color(0.80f, 0.82f, 0.86f), 0.46f, 0.72f);
            ApplyArenaPbr("MAT_Steel_Galvanized.mat", "T_DR_Steel_Galvanized_BaseColor.png", Color.white, 0.58f, 0.82f);
            ApplyArenaPbr("MAT_Rust.mat",             "T_DR_Rust_BaseColor.png",             new Color(0.92f, 0.90f, 0.89f), 0.30f, 0.45f);

            // Penetrable wood crates: lighter silver-gelatin wood grain that drinks crimson flare light!
            ApplyArenaPbr("MAT_Wood_Planks.mat",      "T_DR_Wood_Planks_BaseColor.png",      Color.white, 0.28f, 0.0f);
            ApplyArenaPbr("MAT_Wood_Frame.mat",       "T_DR_Wood_Frame_BaseColor.png",       Color.white, 0.26f, 0.0f);

            ApplyArenaPbr("MAT_Car_PaintRust.mat",    "T_DR_Car_PaintRust_BaseColor.png",    new Color(0.90f, 0.91f, 0.94f), 0.56f, 0.58f);
            ApplyArenaPbr("MAT_Rubber.mat",           "T_DR_Rubber_BaseColor.png",           new Color(0.84f, 0.84f, 0.86f), 0.26f, 0.0f);
            ApplyArenaPbr("MAT_Grass_Dry.mat",        "T_DR_Grass_Dry_BaseColor.png",        new Color(0.82f, 0.83f, 0.85f), 0.16f, 0.0f);

            ApplyPolyHavenPbr();

            // Preserve authentic 2K PBR weapons & hands; give soldier sleek darkroom charcoal-silver tone.
            CombatAssetBuilder.Build();
            Material soldier = AssetDatabase.LoadAssetAtPath<Material>(CombatMatDir + "MAT_Soldier.mat");
            if (soldier != null)
            {
                soldier.SetColor("_BaseColor", new Color(0.76f, 0.77f, 0.80f));
                EditorUtility.SetDirty(soldier);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Darkroom35mm] Tüm arena materyalleri Darkroom 35mm gümüş-monokrom PBR stiline geçirildi.");
        }

        /// <summary>Tones only the Poly Haven props (MAT_PH_*); every other material stays as it is.</summary>
        public static void ApplyPolyHaven()
        {
            GenerateSilverGelatinTextures("T_PH_");
            AssetDatabase.Refresh();
            ConfigureDarkroomTextures("T_DR_PH_");
            ApplyPolyHavenPbr();
            AssetDatabase.SaveAssets();
        }

        private static void ApplyPolyHavenPbr()
        {
            // Metallic comes from the MS map; smoothness scales its alpha.
            foreach (string key in Profiles.Keys)
            {
                if (!key.StartsWith("T_PH_")) continue;
                string name = key.Substring(2, key.Length - 2 - "_BaseColor.png".Length);
                ApplyArenaPbr("MAT_" + name + ".mat", "T_DR_" + key.Substring(2), Color.white, 0.9f, 0f);
            }
        }

        private static void GenerateSilverGelatinTextures(string prefix = "T_")
        {
            Directory.CreateDirectory(DrTexDir);
            int seed = 351971;
            foreach (var kvp in Profiles)
            {
                string srcPath = Path.Combine(SrcTexDir, kvp.Key);
                if (!File.Exists(srcPath)) continue;
                if (!kvp.Key.StartsWith(prefix)) { seed++; continue; }

                byte[] bytes = File.ReadAllBytes(srcPath);
                Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(bytes)) { Object.DestroyImmediate(src); continue; }

                Color32[] pixels = src.GetPixels32();
                ToneProfile p = kvp.Value;
                var rng = new System.Random(seed++);

                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 c = pixels[i];
                    float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f;
                    // Panchromatic 35mm luminance weighting
                    float lum = r * 0.34f + g * 0.54f + b * 0.12f;
                    lum = Mathf.Pow(Mathf.Clamp01(lum), p.Gamma);
                    lum = (lum - 0.5f) * p.Contrast + 0.5f;
                    lum = lum * p.Gain + p.Lift;
                    // Subtle organic silver-halide grain
                    float grain = ((float)rng.NextDouble() - 0.5f) * 0.026f;
                    lum = Mathf.Clamp(lum + grain, 0.015f, 0.96f);

                    byte nr = (byte)Mathf.Clamp(Mathf.RoundToInt(lum * p.Tint.r * 255f), 0, 255);
                    byte ng = (byte)Mathf.Clamp(Mathf.RoundToInt(lum * p.Tint.g * 255f), 0, 255);
                    byte nb = (byte)Mathf.Clamp(Mathf.RoundToInt(lum * p.Tint.b * 255f), 0, 255);
                    pixels[i] = new Color32(nr, ng, nb, c.a);
                }

                Texture2D dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                dst.SetPixels32(pixels);
                dst.Apply();

                string dstName = "T_DR_" + kvp.Key.Substring(2);
                File.WriteAllBytes(Path.Combine(DrTexDir, dstName), dst.EncodeToPNG());
                Object.DestroyImmediate(src);
                Object.DestroyImmediate(dst);
                Debug.Log($"[Darkroom35mm] Generated {dstName}");
            }
        }

        private static void ConfigureDarkroomTextures(string prefix = "T_")
        {
            if (!Directory.Exists(DrTexDir)) return;
            foreach (string path in Directory.GetFiles(DrTexDir, prefix + "*.png"))
            {
                string assetPath = path.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
        }

        private static void ApplyArenaPbr(string matFile, string drTexFile, Color tint, float smoothness, float metallic)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(ArenaMatDir + matFile);
            if (m == null) return;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(DrTexDir + drTexFile);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.mainTexture = tex;
            }
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(m);
        }
    }
}
