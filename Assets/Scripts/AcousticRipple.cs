using UnityEngine;
using UnityEngine.Rendering;

namespace TacticalArena
{
    /// <summary>
    /// CARBON CHALK signature effect: expanding hand-drawn concentric chalk-cyan acoustic rings
    /// painted flat on the arena floor when footsteps, broken glass, decoys, gunshots or sonar occur.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class AcousticRipple : MonoBehaviour
    {
        public static readonly Color SonarCyan = new Color32(0x7C, 0xE8, 0xFF, 255);
        public static readonly Color AlertCrimson = new Color32(0xFF, 0x24, 0x38, 255);

        private static Texture2D rippleTex;
        private Material mat;
        private Color baseColor;
        private float startScale, endScale, duration, age;

        public static void Spawn(Vector3 worldPos, float maxRadius, Color color, float life = 0.95f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "AcousticRipple";
            go.transform.position = new Vector3(worldPos.x, 0.028f, worldPos.z);
            go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);

            Renderer r = go.GetComponent<Renderer>();
            Material m = CreateRippleMaterial(color);
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;

            AcousticRipple rip = go.AddComponent<AcousticRipple>();
            rip.mat = m;
            rip.baseColor = color;
            rip.startScale = Mathf.Max(0.35f, maxRadius * 0.22f);
            rip.endScale = maxRadius * 2f;
            rip.duration = life;
            go.transform.localScale = Vector3.one * rip.startScale;
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = age / Mathf.Max(0.05f, duration);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            // Fast initial expansion, smooth ease-out settle like chalk sonar waves.
            float ease = 1f - (1f - t) * (1f - t);
            float scale = Mathf.Lerp(startScale, endScale, ease);
            transform.localScale = Vector3.one * scale;
            float alpha = baseColor.a * (1f - t) * (1f - t * 0.4f);
            Color c = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            mat.color = c;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }

        private static Texture2D GetRippleTexture()
        {
            if (rippleTex != null) return rippleTex;
            const int s = 256;
            rippleTex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                name = "ChalkAcousticRipples"
            };
            float c = (s - 1) * 0.5f;
            float[] radii = { 0.34f, 0.62f, 0.88f };
            float[] weights = { 0.45f, 0.72f, 1.0f };
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - c) / c, dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    // Subtle hand-drawn chalk wobble + chalk tooth
                    float wob = Mathf.Sin(ang * 5f) * 0.008f + Mathf.Cos(ang * 11f) * 0.004f;
                    float a = 0f;
                    for (int k = 0; k < radii.Length; k++)
                    {
                        float d = Mathf.Abs((r + wob) - radii[k]);
                        float ring = Mathf.Clamp01(1f - d / 0.022f);
                        float grain = 0.78f + 0.22f * Mathf.Sin(ang * 37f + k * 2.1f);
                        a = Mathf.Max(a, ring * weights[k] * grain);
                    }
                    rippleTex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                }
            }
            rippleTex.Apply();
            return rippleTex;
        }

        private static Material CreateRippleMaterial(Color color)
        {
            Material m = new Material(ProceduralTextures.GetSafeUnlitShader());
            Texture2D tex = GetRippleTexture();
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.shader.name.Contains("Universal Render Pipeline/Unlit"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 2f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.One);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            m.renderQueue = 3050;
            return m;
        }
    }
}
