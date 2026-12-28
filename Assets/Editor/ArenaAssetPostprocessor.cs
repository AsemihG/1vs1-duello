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
    ///           Without UCX: structure and cover get a BoxCollider with the exact gameplay size.
    ///           SM_CrateWood_* also get PenetrableCrate (bullets pass, 25% damage).
    ///           Every model gets a SurfaceMaterial (bullet sound, impact effect, footsteps).
    /// Parts     Glass_* -> BreakableGlass, Lamp_* -> BreakableLight, LampGlass* -> BreakableFloodlight,
    ///           Wheel_XX -> PoppableTire + Rim_XX.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class ArenaAssetPostprocessor : AssetPostprocessor
    {
        public const string ModelDir = "Assets/Art/Models/Arena/";
        public const string TextureDir = "Assets/Art/Textures/Arena/";

        // Bump when the rules below change so Unity reimports existing assets.
        public override uint GetVersion() => 6;

        // Gameplay sizes (width, height, depth; pivot at bottom center). Deliberately not the
        // mesh bounds: lock bars, plinths and caps may stick out without changing cover.
        private static readonly Dictionary<string, Vector3> BoxColliderSizes = new Dictionary<string, Vector3>
        {
            { "SM_Wall_4m", new Vector3(4f, 5.94f, 1f) },
            { "SM_Wall_2m", new Vector3(2f, 5.94f, 1f) },
            { "SM_Pillar", new Vector3(1.5f, 5.6f, 1.5f) },
            { "SM_CrateWood_A", new Vector3(2.2f, 1.25f, 1.2f) },
            { "SM_CrateWood_B", new Vector3(2.0f, 2.1f, 1.8f) },
            { "SM_CrateWood_C", new Vector3(2.0f, 1.3f, 1.6f) },
            { "SM_CrateWood_D", new Vector3(1.3f, 0.76f, 1.3f) },
            { "SM_CrateWood_E", new Vector3(1.8f, 1.35f, 1.1f) },
            { "SM_CrateSteel_A", new Vector3(2.2f, 1.25f, 1.2f) },
            { "SM_CrateSteel_B", new Vector3(2.3f, 2.2f, 2.1f) },
            { "SM_CrateSteel_C", new Vector3(2.2f, 1.8f, 1.6f) },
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
                if (BoxColliderSizes.TryGetValue(asset, out Vector3 size))
                {
                    var bc = visualGo.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, size.y * 0.5f, 0f);
                    bc.size = size;
                }
                else if (asset == "SM_Ground" || asset.StartsWith("SM_Wall_") || asset.StartsWith("SM_Crate"))
                {
                    // New variant without an explicit gameplay size: fall back to the mesh bounds.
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

            if (!asset.StartsWith("SM_Grass"))
                root.AddComponent<SurfaceMaterial>().Surface = SurfaceOf(asset);
            SetupBreakableParts(root);

            if (asset.StartsWith("SM_GrassClump"))
            {
                var mr = visualGo.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static SurfaceType SurfaceOf(string asset)
        {
            if (asset.StartsWith("SM_CrateWood")) return SurfaceType.Wood;
            if (asset.StartsWith("SM_CrateSteel") || asset.StartsWith("SM_Car") ||
                asset.StartsWith("SM_Floodlight") || asset.StartsWith("SM_Generator") ||
                asset.StartsWith("SM_UtilityBox") || asset.StartsWith("SM_RollerShutter") ||
                asset.StartsWith("SM_FireEscape") || asset.StartsWith("SM_MetalBarrel") || asset.StartsWith("SM_WallLamp") ||
                asset.StartsWith("SM_WarningBeacon")) return SurfaceType.Metal;
            if (asset.StartsWith("SM_Tire")) return SurfaceType.Rubber;
            if (asset.StartsWith("SM_Ground") || asset.StartsWith("SM_Dirt")) return SurfaceType.Dirt;
            return SurfaceType.Stone;
        }

        private static void SetupBreakableParts(GameObject root)
        {
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                GameObject go = mf.gameObject;
                SurfaceType surface;
                if (go.name.StartsWith("Glass_"))
                {
                    go.AddComponent<BreakableGlass>();
                    go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    surface = SurfaceType.Glass;
                }
                else if (go.name.StartsWith("LampGlass"))
                {
                    // SM_FloodlightTower: the lamp head that can be shot out (and goes dark in a blackout).
                    go.AddComponent<BreakableFloodlight>();
                    surface = SurfaceType.Glass;
                }
                else if (go.name.StartsWith("Lamp_") || go.name.StartsWith("WallLampGlass"))
                {
                    go.AddComponent<BreakableLight>();
                    surface = SurfaceType.Glass;
                }
                else if (go.name.StartsWith("Wheel_"))
                {
                    go.AddComponent<PoppableTire>().LinkedRim =
                        go.transform.parent.Find("Rim_" + go.name.Substring("Wheel_".Length));
                    surface = SurfaceType.Rubber;
                }
                else continue;

                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                go.AddComponent<SurfaceMaterial>().Surface = surface;
            }
        }
    }
}
