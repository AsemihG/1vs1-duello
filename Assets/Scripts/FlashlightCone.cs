using UnityEngine;
using UnityEngine.Rendering;

namespace TacticalArena
{
    /// <summary>
    /// Soft Fresnel-faded 3D volumetric flashlight beam cone using TacticalArena/VolumetricBeam.
    /// Gives both first-person and third-person flashlights a crisp graphic cone slicing through the dark.
    /// </summary>
    public static class FlashlightCone
    {
        private static Mesh coneMesh;

        public static GameObject Create(Transform parent, Vector3 localPos, float length, float startRadius, float endRadius, Color color, int layer = 0)
        {
            GameObject go = new GameObject("FlashlightBeamCone");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(endRadius, endRadius, length);
            go.layer = layer;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetUnitCone(startRadius / Mathf.Max(0.001f, endRadius));

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("TacticalArena/VolumetricBeam") ?? ProceduralTextures.GetSafeUnlitShader();
            Material mat = new Material(sh);
            mat.color = color;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_EdgePower")) mat.SetFloat("_EdgePower", 2.2f);
            if (mat.HasProperty("_NearFade")) mat.SetFloat("_NearFade", 0.08f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static Mesh GetUnitCone(float tipRatio)
        {
            const int seg = 40;
            Mesh m = new Mesh { name = "VolumetricBeamCone" };
            Vector3[] verts = new Vector3[(seg + 1) * 2];
            Vector3[] norms = new Vector3[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[seg * 6];

            for (int i = 0; i <= seg; i++)
            {
                float a = (float)i / seg * Mathf.PI * 2f;
                float cx = Mathf.Cos(a), sy = Mathf.Sin(a);
                int i0 = i * 2, i1 = i0 + 1;
                verts[i0] = new Vector3(cx * tipRatio, sy * tipRatio, 0f);
                verts[i1] = new Vector3(cx, sy, 1f);
                Vector3 n = new Vector3(cx, sy, -(1f - tipRatio)).normalized;
                norms[i0] = norms[i1] = n;
                uvs[i0] = new Vector2((float)i / seg, 0f);
                uvs[i1] = new Vector2((float)i / seg, 1f);
            }
            for (int i = 0; i < seg; i++)
            {
                int b = i * 6, v = i * 2;
                tris[b] = v; tris[b + 1] = v + 1; tris[b + 2] = v + 3;
                tris[b + 3] = v; tris[b + 4] = v + 3; tris[b + 5] = v + 2;
            }
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            if (Mathf.Abs(tipRatio - 0.03f) < 0.02f) coneMesh = m;
            return m;
        }
    }
}
