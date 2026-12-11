using UnityEngine;

namespace TacticalArena
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class ProceduralTextures
    {
        private static Shader cachedUrpLitShader;
        private static Shader cachedUnlitShader;

        public static Shader GetSafeLitShader()
        {
            if (cachedUrpLitShader != null) return cachedUrpLitShader;
            cachedUrpLitShader = Shader.Find("Universal Render Pipeline/Lit");
            if (cachedUrpLitShader == null)
            {
                Material resMat = Resources.Load<Material>("TacticalLitMat");
                if (resMat != null) cachedUrpLitShader = resMat.shader;
            }
            if (cachedUrpLitShader == null)
            {
                GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Renderer r = tmp.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null) cachedUrpLitShader = r.sharedMaterial.shader;
                Object.DestroyImmediate(tmp);
            }
            if (cachedUrpLitShader == null) cachedUrpLitShader = Shader.Find("Standard");
            return cachedUrpLitShader;
        }

        public static Shader GetSafeUnlitShader()
        {
            if (cachedUnlitShader != null) return cachedUnlitShader;
            cachedUnlitShader = Shader.Find("Sprites/Default");
            if (cachedUnlitShader == null) cachedUnlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (cachedUnlitShader == null)
            {
                Material resMat = Resources.Load<Material>("TacticalUnlitMat");
                if (resMat != null) cachedUnlitShader = resMat.shader;
            }
            if (cachedUnlitShader == null) cachedUnlitShader = Shader.Find("Unlit/Color");
            if (cachedUnlitShader == null) cachedUnlitShader = GetSafeLitShader();
            return cachedUnlitShader;
        }

        public static Material CreateUrpLitMaterial(Color baseTint, Texture2D albedo, Texture2D normalMap, float smoothness, float metallic, Vector2 tiling)
        {
            Shader shader = GetSafeLitShader();
            Material mat = new Material(shader);
            mat.color = baseTint;

            if (albedo != null)
            {
                mat.mainTexture = albedo;
                mat.mainTextureScale = tiling;
            }
            if (normalMap != null)
            {
                mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.SetTextureScale("_BumpMap", tiling);
            }

            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        public static Texture2D GenerateBulletHoleTexture(int size = 64)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float noise = Mathf.PerlinNoise(x * 0.35f, y * 0.35f) * 0.18f;
                    float d = dist + noise;

                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (d < 0.28f)
                        c = new Color(0.03f, 0.03f, 0.03f, 0.96f);
                    else if (d < 0.55f)
                        c = new Color(0.14f, 0.12f, 0.10f, Mathf.Lerp(0.85f, 0.25f, (d - 0.28f) / 0.27f));
                    else if (d < 0.85f)
                        c = new Color(0.24f, 0.20f, 0.16f, Mathf.Lerp(0.25f, 0f, (d - 0.55f) / 0.30f));

                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D GenerateKnifeSlashTexture(int size = 64)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    // Tapered curved blade gash across horizontal axis
                    float curve = Mathf.Sin(nx * 1.4f) * 0.14f;
                    float distY = Mathf.Abs(ny - curve);
                    float taper = Mathf.Clamp01(1f - nx * nx);
                    float width = 0.16f * taper;
                    float noise = Mathf.PerlinNoise(x * 0.25f, y * 0.25f) * 0.05f;

                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (taper > 0.02f)
                    {
                        if (distY < width * 0.45f)
                            c = new Color(0.04f, 0.04f, 0.05f, 0.95f * taper);
                        else if (distY < width + noise)
                        {
                            float edge = 1f - Mathf.Clamp01((distY - width * 0.45f) / Mathf.Max(0.01f, width * 0.55f + noise));
                            c = new Color(0.28f, 0.25f, 0.22f, edge * 0.65f * taper);
                        }
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
