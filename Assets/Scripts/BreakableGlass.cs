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
        private readonly List<GameObject> floorShards = new List<GameObject>();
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
            SpawnFloorDebrisVisuals(shardMat);
        }

        /// <summary>Persistent flat glass shards on the ground so the glass trap stays readable all round.</summary>
        private void SpawnFloorDebrisVisuals(Material shardMat)
        {
            ClearFloorDebrisVisuals();
            for (int i = 0; i < 12; i++)
            {
                Vector2 rnd = Random.insideUnitCircle * (debrisRadius * 0.85f);
                Vector3 p = new Vector3(debrisCenter.x + rnd.x, 0.012f, debrisCenter.z + rnd.y);
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(s.GetComponent<Collider>());
                s.name = "GlassFloorShard";
                s.transform.position = p;
                s.transform.rotation = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-6f, 6f));
                s.transform.localScale = new Vector3(Random.Range(0.06f, 0.15f), 0.008f, Random.Range(0.05f, 0.13f));
                Renderer r = s.GetComponent<Renderer>();
                if (shardMat != null) r.sharedMaterial = shardMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                floorShards.Add(s);
            }
        }

        private void ClearFloorDebrisVisuals()
        {
            for (int i = floorShards.Count - 1; i >= 0; i--)
            {
                if (floorShards[i] == null) continue;
                floorShards[i].SetActive(false);
                Destroy(floorShards[i]);
            }
            floorShards.Clear();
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
            ClearFloorDebrisVisuals();
            if (cachedRenderer != null) cachedRenderer.enabled = true;
            if (cachedCollider != null) cachedCollider.enabled = true;
        }

        private void OnDestroy() => ClearFloorDebrisVisuals();
    }
}
