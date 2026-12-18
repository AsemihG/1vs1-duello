using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TacticalArena.EditorTools
{
    /// <summary>Import rules for weapons, first-person arms and the soldier (Art/Source -> Assets).</summary>
    public class CombatAssetPostprocessor : AssetPostprocessor
    {
        public static readonly string[] ModelDirs = { "Assets/Resources/Weapons", "Assets/Resources/Characters" };
        public static readonly string[] TextureDirs = { "Assets/Art/Textures/Weapons", "Assets/Art/Textures/Characters" };

        public override uint GetVersion() => 3;

        private void OnPreprocessTexture()
        {
            if (!TextureDirs.Any(d => assetPath.StartsWith(d + "/"))) return;
            var ti = (TextureImporter)assetImporter;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 2048;
            if (assetPath.EndsWith("_Normal.png"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (assetPath.EndsWith("_MS.png"))
            {
                // R metallic, G ambient occlusion, A smoothness
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
            }
        }

        private void OnPreprocessModel()
        {
            if (!ModelDirs.Any(d => assetPath.StartsWith(d + "/"))) return;
            var mi = (ModelImporter)assetImporter;
            bool rigged = assetPath.StartsWith(ModelDirs[1]);
            bool arm = Path.GetFileName(assetPath).StartsWith("SM_FP_");     // finger bones and clips, sampled by FirstPersonArm
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importAnimation = arm;
            if (arm) mi.animationCompression = ModelImporterAnimationCompression.Off;
            mi.animationType = arm ? ModelImporterAnimationType.Legacy : rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (rigged) mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            mi.optimizeGameObjects = false;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.generateSecondaryUV = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }

    /// <summary>Creates one URP Lit material per baked texture set and binds the models to it.</summary>
    public static class CombatAssetBuilder
    {
        private const string MaterialDir = "Assets/Art/Materials/Combat/";

        [MenuItem("TacticalArena/Build Combat Materials")]
        public static void Build()
        {
            Directory.CreateDirectory(MaterialDir);
            AssetDatabase.Refresh();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");

            foreach (string basePath in AssetDatabase.FindAssets("t:Texture2D", CombatAssetPostprocessor.TextureDirs)
                         .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith("_BaseColor.png")))
            {
                string prefix = basePath.Substring(0, basePath.Length - "_BaseColor.png".Length);
                string path = MaterialDir + "MAT_" + Path.GetFileName(prefix).Substring(2) + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(lit);
                    AssetDatabase.CreateAsset(m, path);
                }
                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_MS.png");
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "_Normal.png"));
                m.SetTexture("_MetallicGlossMap", ms);
                m.SetTexture("_OcclusionMap", ms);
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_NORMALMAP");
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();

            foreach (string path in AssetDatabase.FindAssets("t:Model", CombatAssetPostprocessor.ModelDirs)
                         .Select(AssetDatabase.GUIDToAssetPath).Distinct())
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Everywhere);
                mi.SaveAndReimport();
            }
            Debug.Log("[TacticalArena] Silah ve karakter materyalleri hazır.");
        }
    }
}
