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

        public static Texture2D GenerateMuzzleFlashTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float angle = Mathf.Atan2(dy, dx);
                    // 5 organic tapered flame spikes + subtle secondary rays
                    float spikes = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2.5f + 0.3f)), 3.2f);
                    float subSpikes = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * 4.0f - 0.5f)), 4.5f) * 0.45f;
                    float noise = Mathf.PerlinNoise(x * 0.14f + 3.1f, y * 0.14f + 7.4f) * 0.18f;
                    float maxR = Mathf.Clamp(0.28f + spikes * 0.56f + subSpikes * 0.24f + noise, 0.18f, 0.96f);

                    float core = Mathf.Exp(-r * r * 14f);
                    float flame = Mathf.Clamp01(1f - r / maxR);
                    flame = flame * flame;
                    float edgeFade = Mathf.Clamp01((1f - r) * 3.5f);

                    float alpha = Mathf.Clamp01((core * 0.95f + flame * 0.72f) * edgeFade);
                    // Hot white-yellow core fading into warm orange flame tips
                    Color col = Color.Lerp(new Color(1f, 0.52f, 0.12f, alpha), new Color(1f, 0.97f, 0.82f, alpha), Mathf.Clamp01(core * 1.3f + flame * 0.35f));
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D GenerateKarambitFadeTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color darkGrip = new Color(0.11f, 0.12f, 0.15f);
            Color deepBlue = new Color(0.24f, 0.30f, 0.92f);
            Color violet = new Color(0.68f, 0.22f, 0.86f);
            Color hotPink = new Color(0.98f, 0.26f, 0.66f);
            Color goldTip = new Color(1.00f, 0.72f, 0.42f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float t = Mathf.Clamp01(u * 0.72f + v * 0.28f);
                    float sheen = Mathf.PerlinNoise(u * 6f, v * 6f) * 0.08f;
                    Color c;
                    if (t < 0.22f)
                        c = Color.Lerp(darkGrip, deepBlue, t / 0.22f);
                    else if (t < 0.50f)
                        c = Color.Lerp(deepBlue, violet, (t - 0.22f) / 0.28f);
                    else if (t < 0.82f)
                        c = Color.Lerp(violet, hotPink, (t - 0.50f) / 0.32f);
                    else
                        c = Color.Lerp(hotPink, goldTip, (t - 0.82f) / 0.18f);
                    c.r = Mathf.Clamp01(c.r + sheen);
                    c.g = Mathf.Clamp01(c.g + sheen * 0.5f);
                    c.b = Mathf.Clamp01(c.b + sheen);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D GenerateDeagleMintTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            Color mintLight = new Color(0.60f, 0.89f, 0.86f);
            Color mintMid = new Color(0.36f, 0.74f, 0.72f);
            Color tealDeep = new Color(0.18f, 0.48f, 0.52f);
            Color goldAccent = new Color(0.86f, 0.68f, 0.28f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float n1 = Mathf.PerlinNoise(u * 5.5f + 1.2f, v * 5.5f + 2.7f);
                    float n2 = Mathf.PerlinNoise(u * 14f, v * 14f);
                    Color c = Color.Lerp(tealDeep, mintLight, Mathf.Clamp01(n1 * 0.85f + n2 * 0.25f));
                    if (Mathf.Abs(v - 0.12f) < 0.03f || Mathf.Abs(v - 0.88f) < 0.025f)
                        c = Color.Lerp(c, goldAccent, 0.65f);
                    else if (n1 > 0.68f)
                        c = Color.Lerp(c, mintMid, 0.35f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D GenerateBloodSplatterTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) { tex.SetPixel(x, y, Color.clear); continue; }

                    float angle = Mathf.Atan2(dy, dx);
                    // Organic asymmetric splatter lobes + fine radial streaks (zero circular ball look!)
                    float lobe1 = Mathf.Sin(angle * 3f + 0.8f) * 0.16f + Mathf.Cos(angle * 5f - 1.2f) * 0.12f;
                    float streak = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * 7f + 0.4f)), 4f) * 0.24f;
                    float n1 = Mathf.PerlinNoise(x * 0.11f + 4.2f, y * 0.11f + 1.9f);
                    float n2 = Mathf.PerlinNoise(x * 0.26f + 11.7f, y * 0.26f + 8.3f);
                    float maxR = Mathf.Clamp(0.40f + lobe1 + streak + (n1 - 0.5f) * 0.34f, 0.14f, 0.94f);

                    float alpha = 0f;
                    if (r < maxR)
                    {
                        float edge = Mathf.Clamp01((maxR - r) / 0.12f);
                        // Break up interior with subtle spray noise so it reads like mist/splatter
                        alpha = edge * Mathf.Clamp01(0.65f + n2 * 0.45f) * Mathf.Clamp01((1f - r) * 2.2f);
                    }
                    else if (r < 0.92f && n2 > 0.74f && n1 > 0.56f)
                    {
                        // Tiny outer satellite droplets
                        alpha = Mathf.Clamp01((n2 - 0.74f) * 5.5f) * (1f - r);
                    }

                    // Deep dark arterial crimson core -> richer red edges
                    Color col = Color.Lerp(new Color(0.46f, 0.015f, 0.015f, alpha), new Color(0.24f, 0.005f, 0.008f, alpha), Mathf.Clamp01(1f - r * 1.4f));
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        public static Texture2D GenerateSmokePuffTexture(int size = 64)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f) { tex.SetPixel(x, y, Color.clear); continue; }

                    float n = Mathf.PerlinNoise(x * 0.14f + 2.3f, y * 0.14f + 6.1f);
                    float falloff = Mathf.Clamp01(1f - r);
                    falloff = falloff * falloff;
                    float alpha = Mathf.Clamp01(falloff * (0.48f + n * 0.65f));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
