using UnityEngine;
using UnityEngine.Rendering;

namespace TacticalArena
{
    /// <summary>
    /// Occlusion-clipped atmospheric flashlight haze using TacticalArena/VolumetricBeam.
    /// Every frame while enabled, 24 radial raycasts trim each slice of the beam strictly at
    /// solid crates, walls and floors so the volumetric mist never pierces behind cover.
    /// </summary>
    public class FlashlightCone : MonoBehaviour
    {
        private const int Segments = 24;

        private float maxLength;
        private float startRadius;
        private float endRadius;
        private Mesh mesh;
        private Material mat;
        private Vector3[] verts;
        private Vector3[] norms;
        private Vector2[] uvs;
        private readonly RaycastHit[] hitBuffer = new RaycastHit[12];
        private static readonly float[] CosTable = new float[Segments + 1];
        private static readonly float[] SinTable = new float[Segments + 1];
        private static bool trigReady;

        private static void EnsureTrig()
        {
            if (trigReady) return;
            trigReady = true;
            for (int i = 0; i <= Segments; i++)
            {
                float a = (float)i / Segments * Mathf.PI * 2f;
                CosTable[i] = Mathf.Cos(a);
                SinTable[i] = Mathf.Sin(a);
            }
        }

        public static GameObject Create(Transform parent, Vector3 localPos, float length, float startRadius, float endRadius, Color color, int layer = 0)
        {
            GameObject go = new GameObject("FlashlightBeamHaze");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.layer = layer;

            FlashlightCone cone = go.AddComponent<FlashlightCone>();
            cone.Init(length, startRadius, endRadius, color);
            return go;
        }

        private void Init(float length, float rStart, float rEnd, Color color)
        {
            EnsureTrig();
            maxLength = Mathf.Max(0.25f, length);
            startRadius = Mathf.Max(0.005f, rStart);
            endRadius = Mathf.Max(startRadius + 0.01f, rEnd);

            verts = new Vector3[(Segments + 1) * 2];
            norms = new Vector3[verts.Length];
            uvs = new Vector2[verts.Length];
            int[] tris = new int[Segments * 6];

            for (int i = 0; i < Segments; i++)
            {
                int b = i * 6, v = i * 2;
                tris[b] = v; tris[b + 1] = v + 1; tris[b + 2] = v + 3;
                tris[b + 3] = v; tris[b + 4] = v + 3; tris[b + 5] = v + 2;
            }

            mesh = new Mesh { name = "OccludedFlashlightHaze" };
            mesh.MarkDynamic();
            UpdateBeamGeometry(false);
            mesh.triangles = tris;
            mesh.RecalculateBounds();

            MeshFilter mf = gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("TacticalArena/VolumetricBeam") ?? ProceduralTextures.GetSafeUnlitShader();
            mat = new Material(sh);
            mat.color = color;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_EdgePower")) mat.SetFloat("_EdgePower", 3.2f);
            if (mat.HasProperty("_NearFade")) mat.SetFloat("_NearFade", 0.10f);
            if (mat.HasProperty("_SoftDepth")) mat.SetFloat("_SoftDepth", 0.55f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void OnEnable()
        {
            if (mesh != null) UpdateBeamGeometry(true);
        }

        private void LateUpdate()
        {
            if (mesh != null) UpdateBeamGeometry(true);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (mat != null) Destroy(mat);
        }

        /// <summary>Current clipped reach along the beam center (used by tests/diagnostics).</summary>
        public float LastCenterReach { get; private set; }

        private void UpdateBeamGeometry(bool raycast)
        {
            Vector3 originWS = transform.position;
            Vector3 fwdWS = transform.forward;
            Vector3 rightWS = transform.right;
            Vector3 upWS = transform.up;

            float slope = (endRadius - startRadius) / maxLength;
            float centerHit = raycast ? CastOpaque(originWS, fwdWS, maxLength) : maxLength;
            LastCenterReach = centerHit;

            for (int i = 0; i <= Segments; i++)
            {
                float cx = CosTable[i];
                float sy = SinTable[i];

                float sliceDist = maxLength;
                if (raycast)
                {
                    if (i < Segments)
                    {
                        Vector3 radialWS = rightWS * cx + upWS * sy;
                        // Ray along the actual outer cone ray (slightly inset 0.85x so corners clip cleanly)
                        Vector3 rayStart = originWS + radialWS * startRadius;
                        Vector3 rayEnd = originWS + fwdWS * maxLength + radialWS * (endRadius * 0.85f);
                        Vector3 rayDir = (rayEnd - rayStart).normalized;
                        float rayMax = (rayEnd - rayStart).magnitude;
                        float hit = CastOpaque(rayStart, rayDir, rayMax);
                        float alongZ = hit * Vector3.Dot(rayDir, fwdWS);
                        // Also respect tight center blockers slightly further back so thin crates don't poke through
                        sliceDist = Mathf.Clamp(alongZ - 0.04f, 0.06f, maxLength);
                    }
                    else
                    {
                        // Seam vertex matches slice 0 exactly
                        sliceDist = verts[1].z;
                    }
                }

                float t = Mathf.Clamp01(sliceDist / maxLength);
                float rFar = Mathf.Lerp(startRadius, endRadius, t);
                int i0 = i * 2, i1 = i0 + 1;

                verts[i0] = new Vector3(cx * startRadius, sy * startRadius, 0f);
                verts[i1] = new Vector3(cx * rFar, sy * rFar, sliceDist);

                Vector3 n = new Vector3(cx, sy, -slope).normalized;
                norms[i0] = norms[i1] = n;
                uvs[i0] = new Vector2((float)i / Segments, 0f);
                uvs[i1] = new Vector2((float)i / Segments, t);
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.bounds = new Bounds(new Vector3(0f, 0f, maxLength * 0.5f), new Vector3(endRadius * 2f, endRadius * 2f, maxLength));
        }

        private float CastOpaque(Vector3 origin, Vector3 dir, float dist)
        {
            int count = Physics.RaycastNonAlloc(origin, dir, hitBuffer, dist, ~0, QueryTriggerInteraction.Ignore);
            float nearest = dist;
            for (int i = 0; i < count; i++)
            {
                Collider c = hitBuffer[i].collider;
                if (c == null || c is CharacterController) continue;
                int layer = c.gameObject.layer;
                if (layer == HumanCharacter.CorpseLayer || layer == WeaponSystem.ViewmodelLayer) continue;
                // Light passes through transparent car windows.
                if (c.GetComponent<BreakableGlass>() != null) continue;
                if (hitBuffer[i].distance < nearest) nearest = hitBuffer[i].distance;
            }
            return nearest;
        }
    }
}
