using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TacticalArena.EditorTools
{
    /// <summary>
    /// Applies the CARBON CHALK graphic-ink & chalk art direction across all Arena and Combat
    /// materials using TacticalArena/CarbonChalk shader and the hand-inked textures in
    /// Assets/Art/Textures/Arena/Chalk/.
    /// Batch mode: -executeMethod TacticalArena.EditorTools.CarbonChalkBuilder.Apply
    /// </summary>
    public static class CarbonChalkBuilder
    {
        private const string ArenaMatDir = "Assets/Art/Materials/Arena/";
        private const string CombatMatDir = "Assets/Art/Materials/Combat/";
        private const string ChalkTexDir = "Assets/Art/Textures/Arena/Chalk/";
        private const string ArenaTexDir = "Assets/Art/Textures/Arena/";

        private static readonly Color ObsidianInk = new Color32(0x0D, 0x0E, 0x12, 255);
        private static readonly Color ChalkWhite = new Color32(0xF2, 0xEF, 0xE9, 255);
        private static readonly Color KraftOchre = new Color32(0xE8, 0x94, 0x36, 255);
        private static readonly Color VermilionInk = new Color32(0xFF, 0x24, 0x38, 255);

        [MenuItem("TacticalArena/4. Carbon Chalk Sanat Kitini Uygula")]
        public static void Apply()
        {
            AssetDatabase.Refresh();
            ConfigureChalkTextures();

            Shader chalkShader = Shader.Find("TacticalArena/CarbonChalk");
            if (chalkShader == null)
            {
                Debug.LogError("[CarbonChalk] Shader 'TacticalArena/CarbonChalk' bulunamadı!");
                return;
            }

            Texture2D texWall = LoadTex(ChalkTexDir + "T_Chalk_ObsidianWall_BaseColor.png");
            Texture2D texFloor = LoadTex(ChalkTexDir + "T_Chalk_Floor_BaseColor.png");
            Texture2D texSteel = LoadTex(ChalkTexDir + "T_Chalk_SteelCover_BaseColor.png");
            Texture2D texKraft = LoadTex(ChalkTexDir + "T_Chalk_KraftWood_BaseColor.png");
            Texture2D texKraftFrame = LoadTex(ChalkTexDir + "T_Chalk_KraftFrame_BaseColor.png");
            Texture2D texCar = LoadTex(ChalkTexDir + "T_Chalk_Car_BaseColor.png");

            // --- Arena Materials ---
            ApplyObsidian(ArenaMatDir + "MAT_Sandstone_Blocks.mat", chalkShader, texWall, ArenaTexDir + "T_Sandstone_Blocks_Normal.png",
                baseTint: new Color(0.85f, 0.87f, 0.92f), ambientFloor: 0.22f, edgeStr: 0.72f, outlineW: 0.008f, hatch: 0.35f);
            ApplyObsidian(ArenaMatDir + "MAT_Sandstone_Trim.mat", chalkShader, texWall, ArenaTexDir + "T_Sandstone_Trim_Normal.png",
                baseTint: new Color(0.95f, 0.96f, 1.0f), ambientFloor: 0.24f, edgeStr: 0.88f, outlineW: 0.009f, hatch: 0.28f);
            ApplyObsidian(ArenaMatDir + "MAT_Plaster_Sand.mat", chalkShader, texWall, ArenaTexDir + "T_Plaster_Sand_Normal.png",
                baseTint: new Color(0.70f, 0.72f, 0.78f), ambientFloor: 0.18f, edgeStr: 0.65f, outlineW: 0.009f, hatch: 0.40f);

            ApplyObsidian(ArenaMatDir + "MAT_Ground_Dirt.mat", chalkShader, texFloor, ArenaTexDir + "T_Ground_Dirt_Normal.png",
                baseTint: new Color(0.92f, 0.94f, 0.98f), ambientFloor: 0.20f, edgeStr: 0.14f, outlineW: 0.0f, hatch: 0.18f, rimStr: 0.06f);

            ApplyObsidian(ArenaMatDir + "MAT_Steel_BluePaint.mat", chalkShader, texSteel, ArenaTexDir + "T_Steel_BluePaint_Normal.png",
                baseTint: new Color(0.88f, 0.92f, 1.0f), ambientFloor: 0.22f, edgeStr: 0.95f, outlineW: 0.011f, hatch: 0.32f, rimStr: 0.42f);
            ApplyObsidian(ArenaMatDir + "MAT_Steel_Dark.mat", chalkShader, texSteel, ArenaTexDir + "T_Steel_Dark_Normal.png",
                baseTint: new Color(0.76f, 0.78f, 0.84f), ambientFloor: 0.20f, edgeStr: 0.92f, outlineW: 0.010f, hatch: 0.34f, rimStr: 0.45f);
            ApplyObsidian(ArenaMatDir + "MAT_Steel_Galvanized.mat", chalkShader, texSteel, ArenaTexDir + "T_Steel_Galvanized_Normal.png",
                baseTint: new Color(1.0f, 1.0f, 1.02f), ambientFloor: 0.24f, edgeStr: 0.95f, outlineW: 0.009f, hatch: 0.25f, rimStr: 0.50f);
            ApplyObsidian(ArenaMatDir + "MAT_Rust.mat", chalkShader, texSteel, ArenaTexDir + "T_Rust_Normal.png",
                baseTint: new Color(0.75f, 0.68f, 0.68f), ambientFloor: 0.20f, edgeStr: 0.78f, outlineW: 0.008f, hatch: 0.38f);

            // Penetrable wood crates: iconic Kraft-Paper Ochre (#E08A2E) with BOLD BLACK INK outlines & hatching!
            ApplyKraft(ArenaMatDir + "MAT_Wood_Planks.mat", chalkShader, texKraft, ArenaTexDir + "T_Wood_Planks_Normal.png",
                baseTint: Color.white, outlineW: 0.012f);
            ApplyKraft(ArenaMatDir + "MAT_Wood_Frame.mat", chalkShader, texKraftFrame, ArenaTexDir + "T_Wood_Frame_Normal.png",
                baseTint: Color.white, outlineW: 0.012f);

            ApplyObsidian(ArenaMatDir + "MAT_Car_PaintRust.mat", chalkShader, texCar, ArenaTexDir + "T_Car_PaintRust_Normal.png",
                baseTint: new Color(0.95f, 0.92f, 0.94f), ambientFloor: 0.22f, edgeStr: 0.88f, outlineW: 0.009f, hatch: 0.30f, rimStr: 0.48f);
            ApplyObsidian(ArenaMatDir + "MAT_Rubber.mat", chalkShader, texSteel, ArenaTexDir + "T_Rubber_Normal.png",
                baseTint: new Color(0.65f, 0.66f, 0.70f), ambientFloor: 0.18f, edgeStr: 0.70f, outlineW: 0.008f, hatch: 0.35f, rimStr: 0.38f);
            ApplyObsidian(ArenaMatDir + "MAT_Window_Dark.mat", chalkShader, null, null,
                baseTint: new Color(0.04f, 0.045f, 0.06f), ambientFloor: 0.14f, edgeStr: 0.55f, outlineW: 0.0f, hatch: 0.10f);

            // --- Combat Materials (preserve freshly baked Carbon Chalk 2K textures & normals!) ---
            CombatAssetBuilder.Build();
            ApplySoldierMaterial(CombatMatDir + "MAT_Soldier.mat", chalkShader);
            ApplyWeaponChalkMaterial(CombatMatDir + "MAT_AK47.mat", chalkShader, Color.white, 0.0034f, redGlow: 0f, blackoutDim: 0.88f, edgeStr: 0.90f, edgeThresh: 0.28f);
            ApplyWeaponChalkMaterial(CombatMatDir + "MAT_Deagle.mat", chalkShader, Color.white, 0.0030f, redGlow: 0f, blackoutDim: 0.88f, edgeStr: 0.88f, edgeThresh: 0.28f);
            ApplyWeaponChalkMaterial(CombatMatDir + "MAT_Karambit.mat", chalkShader, Color.white, 0.0028f, redGlow: 0f, blackoutDim: 0.88f, edgeStr: 0.95f, edgeThresh: 0.24f);
            ApplyWeaponChalkMaterial(CombatMatDir + "MAT_FPHands.mat", chalkShader, Color.white, 0.0030f, redGlow: 0f, blackoutDim: 0.55f, edgeStr: 0.55f, edgeThresh: 0.38f);
            ApplyUtilityMaterial(CombatMatDir + "MAT_RoadFlare.mat", chalkShader, VermilionInk, ObsidianInk, 0.004f);
            ApplyUtilityMaterial(CombatMatDir + "MAT_Flashbang.mat", chalkShader, new Color(0.28f, 0.30f, 0.34f), ChalkWhite, 0.004f);
            ApplyUtilityMaterial(CombatMatDir + "MAT_Decoy.mat", chalkShader, new Color(0.24f, 0.26f, 0.30f), ChalkWhite, 0.004f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[CarbonChalk] Tüm arena, silah ve asker materyalleri Carbon Chalk sanat kitine geçirildi.");
        }

        private static void ConfigureChalkTextures()
        {
            if (!Directory.Exists(ChalkTexDir)) return;
            foreach (string path in Directory.GetFiles(ChalkTexDir, "*.png"))
            {
                string assetPath = path.Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
        }

        private static Texture2D LoadTex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        private static void ApplyObsidian(string matPath, Shader shader, Texture2D baseMap, string normalPath,
            Color baseTint, float ambientFloor, float edgeStr, float outlineW, float hatch, float rimStr = 0.34f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) return;
            m.shader = shader;
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", baseTint);
            SetNormal(m, normalPath, 0.85f);
            m.SetColor("_ShadowColor", new Color(0.03f, 0.035f, 0.048f));
            m.SetFloat("_AmbientFloor", ambientFloor);
            m.SetFloat("_CelSteps", 0.13f);
            m.SetFloat("_CelMid", 0.26f);
            m.SetFloat("_HatchStrength", hatch);
            m.SetFloat("_HatchScale", 18f);
            m.SetFloat("_SpecStrength", 0.22f);
            m.SetColor("_EdgeColor", ChalkWhite);
            m.SetFloat("_EdgeStrength", edgeStr);
            m.SetFloat("_EdgeThreshold", 0.44f);
            m.SetFloat("_EdgeSharpness", 2.2f);
            m.SetColor("_RimColor", ChalkWhite);
            m.SetFloat("_RimStrength", rimStr);
            m.SetFloat("_RimPower", 3.4f);
            m.SetFloat("_EdgeDimInBlackout", 1.0f);
            m.SetColor("_OutlineColor", ChalkWhite);
            m.SetFloat("_OutlineWidth", outlineW);
            m.SetFloat("_OutlineDimInBlackout", 1.0f);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_RedGlowBoost", 0f);
            EditorUtility.SetDirty(m);
        }

        private static void ApplyKraft(string matPath, Shader shader, Texture2D baseMap, string normalPath,
            Color baseTint, float outlineW)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) return;
            m.shader = shader;
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            m.SetColor("_BaseColor", baseTint);
            SetNormal(m, normalPath, 0.7f);
            m.SetColor("_ShadowColor", new Color(0.20f, 0.09f, 0.025f));
            m.SetFloat("_AmbientFloor", 0.36f);
            m.SetFloat("_CelSteps", 0.14f);
            m.SetFloat("_CelMid", 0.24f);
            m.SetFloat("_HatchStrength", 0.34f);
            m.SetFloat("_HatchScale", 22f);
            m.SetFloat("_SpecStrength", 0.08f);
            m.SetColor("_EdgeColor", ObsidianInk);
            m.SetFloat("_EdgeStrength", 0.88f);
            m.SetFloat("_EdgeThreshold", 0.36f);
            m.SetFloat("_EdgeSharpness", 2.6f);
            m.SetColor("_RimColor", KraftOchre);
            m.SetFloat("_RimStrength", 0.12f);
            m.SetFloat("_RimPower", 4.0f);
            m.SetFloat("_EdgeDimInBlackout", 1.0f);
            m.SetColor("_OutlineColor", ObsidianInk);
            m.SetFloat("_OutlineWidth", outlineW);
            m.SetFloat("_OutlineDimInBlackout", 1.0f);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_RedGlowBoost", 0f);
            EditorUtility.SetDirty(m);
        }

        private static void ApplySoldierMaterial(string matPath, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) return;
            Texture baseMap = m.GetTexture("_BaseMap");
            Texture bumpMap = m.GetTexture("_BumpMap");
            m.shader = shader;
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            if (bumpMap != null) { m.SetTexture("_BumpMap", bumpMap); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_BumpScale", 1.0f);
            m.SetColor("_BaseColor", new Color(1.0f, 0.99f, 0.97f));
            m.SetColor("_ShadowColor", new Color(0.10f, 0.11f, 0.14f));
            m.SetFloat("_AmbientFloor", 0.26f);
            m.SetFloat("_CelSteps", 0.12f);
            m.SetFloat("_CelMid", 0.25f);
            m.SetFloat("_HatchStrength", 0.26f);
            m.SetFloat("_HatchScale", 34f);
            m.SetFloat("_SpecStrength", 0.12f);
            m.SetColor("_EdgeColor", ObsidianInk);
            m.SetFloat("_EdgeStrength", 0.58f);
            m.SetFloat("_EdgeThreshold", 0.28f);
            m.SetFloat("_EdgeSharpness", 2.4f);
            m.SetColor("_RimColor", ChalkWhite);
            m.SetFloat("_RimStrength", 0.28f);
            m.SetFloat("_RimPower", 3.2f);
            m.SetFloat("_EdgeDimInBlackout", 1.0f);
            m.SetColor("_OutlineColor", ObsidianInk);
            m.SetFloat("_OutlineWidth", 0.011f);
            m.SetFloat("_OutlineDimInBlackout", 1.0f);
            m.SetColor("_EmissionColor", Color.black);
            // Red visor glow is driven cleanly by the recessed VisorGlowL/R slits on HumanCharacter.
            m.SetFloat("_RedGlowBoost", 0f);
            EditorUtility.SetDirty(m);
        }

        private static void ApplyWeaponChalkMaterial(string matPath, Shader shader, Color inkTint, float outlineW,
            float redGlow = 0f, float blackoutDim = 0.88f, float edgeStr = 0.82f, float edgeThresh = 0.30f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) return;
            Texture baseMap = m.GetTexture("_BaseMap");
            Texture bumpMap = m.GetTexture("_BumpMap");
            m.shader = shader;
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            if (bumpMap != null) { m.SetTexture("_BumpMap", bumpMap); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_BumpScale", 1.0f);
            m.SetColor("_BaseColor", inkTint);
            m.SetColor("_ShadowColor", new Color(0.08f, 0.085f, 0.105f));
            m.SetFloat("_AmbientFloor", 0.52f);
            m.SetFloat("_CelSteps", 0.11f);
            m.SetFloat("_CelMid", 0.22f);
            m.SetFloat("_HatchStrength", 0.20f);
            m.SetFloat("_HatchScale", 58f);
            m.SetFloat("_SpecStrength", 0.72f);
            m.SetColor("_EdgeColor", ChalkWhite);
            m.SetFloat("_EdgeStrength", edgeStr);
            m.SetFloat("_EdgeThreshold", edgeThresh);
            m.SetFloat("_EdgeSharpness", 2.8f);
            m.SetColor("_RimColor", ChalkWhite);
            m.SetFloat("_RimStrength", 0.48f);
            m.SetFloat("_RimPower", 2.8f);
            m.SetFloat("_EdgeDimInBlackout", blackoutDim);
            m.SetColor("_OutlineColor", ChalkWhite);
            m.SetFloat("_OutlineWidth", outlineW);
            m.SetFloat("_OutlineDimInBlackout", blackoutDim);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_RedGlowBoost", redGlow);
            EditorUtility.SetDirty(m);
        }

        private static void ApplyUtilityMaterial(string matPath, Shader shader, Color tint, Color outlineCol, float outlineW)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) return;
            Texture baseMap = m.GetTexture("_BaseMap");
            Texture bumpMap = m.GetTexture("_BumpMap");
            m.shader = shader;
            if (baseMap != null) m.SetTexture("_BaseMap", baseMap);
            if (bumpMap != null) { m.SetTexture("_BumpMap", bumpMap); m.EnableKeyword("_NORMALMAP"); }
            m.SetColor("_BaseColor", tint);
            m.SetColor("_ShadowColor", new Color(0.05f, 0.05f, 0.07f));
            m.SetFloat("_AmbientFloor", 0.30f);
            m.SetColor("_EdgeColor", outlineCol);
            m.SetFloat("_EdgeStrength", 0.75f);
            m.SetColor("_OutlineColor", outlineCol);
            m.SetFloat("_OutlineWidth", outlineW);
            m.SetFloat("_EdgeDimInBlackout", 1.0f);
            m.SetFloat("_OutlineDimInBlackout", 1.0f);
            EditorUtility.SetDirty(m);
        }

        private static void SetNormal(Material m, string path, float scale)
        {
            if (string.IsNullOrEmpty(path)) return;
            Texture2D n = LoadTex(path);
            if (n == null) return;
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", scale);
            m.EnableKeyword("_NORMALMAP");
        }
    }
}
