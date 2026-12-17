using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Car window pane: shatters on the first hit and lets the bullet through.
    /// Added on import to Glass_* parts by ArenaAssetPostprocessor.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BreakableGlass : MonoBehaviour
    {
        /// <summary>Broken panes: their shards lie on the ground and crunch underfoot (glass trap).</summary>
        private static readonly List<BreakableGlass> broken = new List<BreakableGlass>();

        public bool IsBroken { get; private set; }
        private Vector3 debrisCenter;
        private float debrisRadius;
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
            RegisterDebris();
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

        private void RegisterDebris()
        {
            Bounds b = cachedRenderer != null ? cachedRenderer.bounds : new Bounds(transform.position, Vector3.one * 0.5f);
            // The shards end up on the arena floor around the car, not on the seats.
            debrisCenter = new Vector3(b.center.x, 0f, b.center.z);
            debrisRadius = Mathf.Max(b.extents.x, b.extents.z) + 0.75f;
            if (!broken.Contains(this)) broken.Add(this);
        }

        /// <summary>True when feet at this point stand on the shards of a broken pane.</summary>
        public static bool IsDebrisAt(Vector3 feet)
        {
            for (int i = broken.Count - 1; i >= 0; i--)
            {
                BreakableGlass g = broken[i];
                if (g == null || !g.IsBroken) { broken.RemoveAt(i); continue; }
                Vector3 d = feet - g.debrisCenter;
                if (Mathf.Abs(d.y) > 0.6f) continue;
                d.y = 0f;
                if (d.sqrMagnitude < g.debrisRadius * g.debrisRadius) return true;
            }
            return false;
        }

        public void ResetGlass()
        {
            IsBroken = false;
            broken.Remove(this);
            if (cachedRenderer != null) cachedRenderer.enabled = true;
            if (cachedCollider != null) cachedCollider.enabled = true;
        }
    }
}
