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

        public static Texture2D GenerateDirtGrassAlbedo(int size = 512)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)size;
                    float ny = y / (float)size;

                    float n1 = Mathf.PerlinNoise(nx * 5f + 1.3f, ny * 5f + 2.7f);
                    float n2 = Mathf.PerlinNoise(nx * 18f + 7.1f, ny * 18f + 4.2f);
                    float n3 = Mathf.PerlinNoise(nx * 48f, ny * 48f);

                    Color dirtDark = new Color(0.28f, 0.22f, 0.16f);
                    Color dirtLight = new Color(0.46f, 0.38f, 0.28f);
                    Color grass = new Color(0.22f, 0.36f, 0.14f);
                    Color grassDry = new Color(0.34f, 0.42f, 0.18f);

                    Color c = Color.Lerp(dirtDark, dirtLight, n2 * 0.7f + n3 * 0.3f);
                    float grassMask = Mathf.SmoothStep(0.50f, 0.72f, n1 * 0.75f + n2 * 0.25f);
                    Color gCol = Color.Lerp(grass, grassDry, n3);
                    c = Color.Lerp(c, gCol, grassMask);

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            return tex;
        }

        public static Texture2D GenerateSandstoneWallAlbedo(int size = 512)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)size;
                    float ny = y / (float)size;
                    float plaster = Mathf.PerlinNoise(nx * 10f + 2f, ny * 10f + 5f);
                    float grit = Mathf.PerlinNoise(nx * 42f, ny * 42f);

                    Color baseCol = Color.Lerp(new Color(0.72f, 0.64f, 0.52f), new Color(0.84f, 0.76f, 0.64f), plaster * 0.7f + grit * 0.3f);

                    // Subtle weathered brick/block seams
                    int row = (y / 64);
                    int offset = (row % 2) * 64;
                    bool seamY = (y % 64) < 3;
                    bool seamX = ((x + offset) % 128) < 3;
                    if (seamY || seamX) baseCol *= 0.80f;

                    // Bottom dirt grime
                    if (ny < 0.18f)
                    {
                        float grime = 1f - (ny / 0.18f);
                        baseCol = Color.Lerp(baseCol, new Color(0.32f, 0.27f, 0.20f), grime * 0.55f);
                    }

                    pixels[y * size + x] = baseCol;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        public static Texture2D GenerateWoodCrateAlbedo(int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float grain = Mathf.PerlinNoise(x * 0.04f, y * 0.22f);
                    Color woodA = new Color(0.66f, 0.40f, 0.18f);
                    Color woodB = new Color(0.48f, 0.27f, 0.11f);
                    Color c = Color.Lerp(woodB, woodA, grain);

                    bool border = x < 18 || x > size - 19 || y < 18 || y > size - 19;
                    bool diag = Mathf.Abs(x - y) < 12 || Mathf.Abs((size - 1 - x) - y) < 12;
                    bool plankGap = (y % 42) < 2;

                    if (border || diag) c *= 0.78f;
                    else if (plankGap) c *= 0.55f;

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D GenerateSteelContainerAlbedo(int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float rib = Mathf.Sin((x / (float)size) * Mathf.PI * 16f) * 0.5f + 0.5f;
                    float wear = Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    Color steelDark = new Color(0.10f, 0.22f, 0.44f);
                    Color steelLight = new Color(0.20f, 0.38f, 0.68f);
                    Color c = Color.Lerp(steelDark, steelLight, rib * 0.65f + wear * 0.35f);

                    if (x < 14 || x > size - 15 || y < 14 || y > size - 15)
                        c = Color.Lerp(c, new Color(0.32f, 0.52f, 0.85f), 0.45f);

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        public static Texture2D GenerateNormalFromAlbedo(Texture2D source, float strength = 2.2f)
        {
            int w = source.width;
            int h = source.height;
            Texture2D norm = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            Color[] src = source.GetPixels();
            Color[] dst = new Color[src.Length];

            for (int y = 0; y < h; y++)
            {
                int ym = (y - 1 + h) % h;
                int yp = (y + 1) % h;
                for (int x = 0; x < w; x++)
                {
                    int xm = (x - 1 + w) % w;
                    int xp = (x + 1) % w;

                    float hL = src[y * w + xm].grayscale;
                    float hR = src[y * w + xp].grayscale;
                    float hD = src[ym * w + x].grayscale;
                    float hU = src[yp * w + x].grayscale;

                    Vector3 n = new Vector3((hL - hR) * strength, (hD - hU) * strength, 1f).normalized;
                    dst[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            norm.SetPixels(dst);
            norm.Apply(true);
            norm.wrapMode = source.wrapMode;
            return norm;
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

        public static Texture2D GenerateGrassBladeTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color[] clear = new Color[size * size];
            tex.SetPixels(clear);

            // Draw 9 curved tapered grass blades with dark roots and sun-warmed tips
            float[] roots = { 0.14f, 0.24f, 0.33f, 0.42f, 0.50f, 0.59f, 0.68f, 0.77f, 0.86f };
            float[] heights = { 0.62f, 0.82f, 0.72f, 0.94f, 0.88f, 0.96f, 0.76f, 0.84f, 0.60f };
            float[] bends = { -0.14f, -0.09f, 0.06f, -0.05f, 0.04f, 0.11f, -0.07f, 0.12f, 0.15f };

            for (int y = 0; y < size; y++)
            {
                float ny = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    Color best = new Color(0f, 0f, 0f, 0f);
                    for (int b = 0; b < roots.Length; b++)
                    {
                        if (ny > heights[b]) continue;
                        float hFrac = ny / heights[b];
                        float center = roots[b] + bends[b] * hFrac * hFrac;
                        float halfW = Mathf.Lerp(0.042f, 0.004f, hFrac);
                        float d = Mathf.Abs(nx - center);
                        if (d < halfW)
                        {
                            float edge = Mathf.Clamp01((halfW - d) / 0.012f);
                            Color rootCol = new Color(0.14f, 0.24f, 0.08f, edge);
                            Color midCol = new Color(0.26f, 0.40f, 0.14f, edge);
                            Color tipCol = new Color(0.46f, 0.48f, 0.20f, edge);
                            Color col = hFrac < 0.55f ? Color.Lerp(rootCol, midCol, hFrac / 0.55f) : Color.Lerp(midCol, tipCol, (hFrac - 0.55f) / 0.45f);
                            if (col.a > best.a) best = col;
                        }
                    }
                    if (best.a > 0.01f) tex.SetPixel(x, y, best);
                }
            }
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }
    }
}
