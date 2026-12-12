using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Car window pane: shatters on the first hit and lets the bullet through.
    /// Added on import to Glass_* parts by ArenaAssetPostprocessor.
    /// </summary>
    public class BreakableGlass : MonoBehaviour
    {
        public bool IsBroken { get; private set; }
        private Renderer cachedRenderer;
        private Collider cachedCollider;

        private void Awake()
        {
            cachedRenderer = GetComponent<Renderer>();
            cachedCollider = GetComponent<Collider>();
        }

        public void Shatter(Vector3 hitPoint, Vector3 hitDir)
        {
            if (IsBroken) return;
            IsBroken = true;
            if (cachedRenderer != null) cachedRenderer.enabled = false;
            if (cachedCollider != null) cachedCollider.enabled = false;

            ProceduralAudio.Instance?.PlayGlassShatterAt(hitPoint);

            Material shardMat = cachedRenderer != null ? cachedRenderer.sharedMaterial : null;
            // Bounds instead of local axes: works for front, rear and side panes alike.
            Bounds pane = cachedRenderer != null ? cachedRenderer.bounds : new Bounds(transform.position, Vector3.one * 0.5f);
            for (int i = 0; i < 16; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(shard.GetComponent<Collider>());
                shard.name = "GlassShard";
                Vector3 spread = Vector3.Scale(pane.extents, new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)));
                shard.transform.position = Vector3.Lerp(pane.center + spread, hitPoint, 0.35f);
                shard.transform.rotation = Random.rotation;
                shard.transform.localScale = new Vector3(Random.Range(0.05f, 0.14f), Random.Range(0.04f, 0.12f), 0.012f);
                if (shardMat != null) shard.GetComponent<Renderer>().sharedMaterial = shardMat;

                Rigidbody rb = shard.AddComponent<Rigidbody>();
                rb.useGravity = true;
                rb.linearVelocity = hitDir * Random.Range(1.8f, 4.5f) + Random.insideUnitSphere * 1.6f + Vector3.up * Random.Range(0.4f, 1.5f);
                rb.angularVelocity = Random.insideUnitSphere * 18f;
                Object.Destroy(shard, Random.Range(1.8f, 3.2f));
            }
        }

        public void ResetGlass()
        {
            IsBroken = false;
            if (cachedRenderer != null) cachedRenderer.enabled = true;
            if (cachedCollider != null) cachedCollider.enabled = true;
        }
    }
}
