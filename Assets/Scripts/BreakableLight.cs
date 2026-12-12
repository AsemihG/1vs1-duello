using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Head/tail light: goes dark with sparks on the first hit.
    /// Added on import to Lamp_* parts by ArenaAssetPostprocessor.
    /// </summary>
    public class BreakableLight : MonoBehaviour
    {
        public bool IsBroken { get; private set; }
        private Renderer cachedRenderer;
        private Material intactMat;
        private Material brokenMat;

        private void Awake()
        {
            cachedRenderer = GetComponent<Renderer>();
            if (cachedRenderer != null) intactMat = cachedRenderer.sharedMaterial;
        }

        public void Break(Vector3 hitPoint, Vector3 hitNormal)
        {
            if (IsBroken) return;
            IsBroken = true;
            ProceduralAudio.Instance?.PlaySurfaceHitAt(SurfaceType.Glass, hitPoint, 1.15f);

            if (brokenMat == null)
                brokenMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.06f, 0.06f, 0.07f), null, null, 0.15f, 0.1f, Vector2.one);
            if (cachedRenderer != null) cachedRenderer.sharedMaterial = brokenMat;

            Material sparkMat = new Material(ProceduralTextures.GetSafeUnlitShader()) { color = new Color(1f, 0.88f, 0.35f) };
            for (int i = 0; i < 10; i++)
            {
                GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(sp.GetComponent<Collider>());
                sp.name = "LampSpark";
                sp.transform.position = hitPoint + hitNormal * 0.02f;
                sp.transform.localScale = new Vector3(0.015f, 0.015f, 0.045f);
                sp.GetComponent<Renderer>().sharedMaterial = sparkMat;
                Rigidbody rb = sp.AddComponent<Rigidbody>();
                rb.useGravity = true;
                rb.linearVelocity = hitNormal * Random.Range(1.5f, 3.6f) + Random.insideUnitSphere * 1.4f + Vector3.up * 0.8f;
                Object.Destroy(sp, Random.Range(0.22f, 0.45f));
            }
            Object.Destroy(sparkMat, 0.6f);
        }

        public void ResetLight()
        {
            IsBroken = false;
            if (cachedRenderer != null && intactMat != null)
                cachedRenderer.sharedMaterial = intactMat;
        }
    }
}
