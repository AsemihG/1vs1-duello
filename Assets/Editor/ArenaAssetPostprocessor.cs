using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TacticalArena.EditorTools
{
    /// <summary>
    /// Import rules for the Blender arena kit (Art/Source -> Assets/Art).
    ///
    /// Textures  T_*_Normal -> normal map, T_*_MS -> linear (metallic R / smoothness A).
    /// Models    UCX_* children -> convex MeshColliders (renderer removed).
    ///           Without UCX: structure and cover get a BoxCollider fitted to the mesh.
    ///           SM_CrateWood_* also get PenetrableCrate (bullets pass, 25% damage).
    /// </summary>
    public class ArenaAssetPostprocessor : AssetPostprocessor
    {
        public const string ModelDir = "Assets/Art/Models/Arena/";
        public const string TextureDir = "Assets/Art/Textures/Arena/";

        // Bump when the rules below change so Unity reimports existing assets.
        public override uint GetVersion() => 2;

        private static readonly string[] BoxColliderPrefixes =
        {
            "SM_Ground", "SM_Wall_", "SM_Pillar", "SM_CrateWood_", "SM_CrateSteel_"
        };

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureDir)) return;
            var ti = (TextureImporter)assetImporter;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.maxTextureSize = 2048;

            if (assetPath.EndsWith("_Normal.png"))
            {
                ti.textureType = TextureImporterType.NormalMap;
            }
            else if (assetPath.EndsWith("_MS.png"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = false;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.generateSecondaryUV = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            string asset = System.IO.Path.GetFileNameWithoutExtension(assetPath);

            var ucx = new List<Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("UCX_")) ucx.Add(t);

            foreach (Transform t in ucx)
            {
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null) continue;
                var mc = t.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null) Object.DestroyImmediate(mr);
                Object.DestroyImmediate(mf);
            }

            MeshFilter visual = null;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.StartsWith("UCX_")) { visual = mf; break; }
            }
            if (visual == null) return;
            GameObject visualGo = visual.gameObject;

            if (ucx.Count == 0)
            {
                if (StartsWithAny(asset, BoxColliderPrefixes))
                {
                    Bounds b = visual.sharedMesh.bounds;
                    var bc = visualGo.AddComponent<BoxCollider>();
                    bc.center = b.center;
                    bc.size = b.size;
                }
                else if (asset.StartsWith("SM_DirtMound"))
                {
                    var mc = visualGo.AddComponent<MeshCollider>();
                    mc.sharedMesh = visual.sharedMesh;
                }
            }

            if (asset.StartsWith("SM_CrateWood_"))
                visualGo.AddComponent<PenetrableCrate>();

            if (asset.StartsWith("SM_GrassClump"))
            {
                var mr = visualGo.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static bool StartsWithAny(string s, string[] prefixes)
        {
            foreach (string p in prefixes)
                if (s.StartsWith(p)) return true;
            return false;
        }
    }
}
