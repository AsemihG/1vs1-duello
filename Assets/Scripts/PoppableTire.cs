using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Car wheel: goes flat on the first hit. The object must not be batching-static.
    /// Added on import to Wheel_* parts by ArenaAssetPostprocessor.
    /// </summary>
    public class PoppableTire : MonoBehaviour
    {
        public bool IsPopped { get; private set; }
        public Transform LinkedRim;
        /// <summary>Scale of the flat tire in local axes (X = axle, Y = height, Z = length).</summary>
        public Vector3 FlatScale = new Vector3(1.12f, 0.72f, 1.06f);
        private Vector3 origPos;
        private Vector3 origScale;
        private Vector3 origRimPos;
        private bool recorded;

        private void Awake() => RecordInitial();

        private void RecordInitial()
        {
            if (recorded) return;
            recorded = true;
            origPos = transform.localPosition;
            origScale = transform.localScale;
            if (LinkedRim != null) origRimPos = LinkedRim.localPosition;
        }

        public void Pop(Vector3 hitPoint, Vector3 hitNormal)
        {
            if (IsPopped) return;
            RecordInitial();
            IsPopped = true;
            ProceduralAudio.Instance?.PlayTireHissAt(hitPoint);

            // Deflate & flatten tire visually
            transform.localScale = Vector3.Scale(origScale, FlatScale);
            transform.localPosition = origPos + new Vector3(0f, -0.09f, 0f);
            if (LinkedRim != null) LinkedRim.localPosition = origRimPos + new Vector3(0f, -0.09f, 0f);

            // Air & dust puff burst
            Material puffMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.82f, 0.80f, 0.76f), null, null, 0.05f, 0f, Vector2.one);
            for (int i = 0; i < 8; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(p.GetComponent<Collider>());
                p.name = "TireAirPuff";
                p.transform.position = hitPoint + hitNormal * 0.03f;
                p.transform.localScale = Vector3.one * Random.Range(0.05f, 0.11f);
                p.GetComponent<Renderer>().sharedMaterial = puffMat;
                Rigidbody rb = p.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.linearDamping = 2.5f;
                rb.linearVelocity = hitNormal * Random.Range(1.8f, 3.8f) + Random.insideUnitSphere * 0.9f;
                Object.Destroy(p, Random.Range(0.35f, 0.65f));
            }
            Object.Destroy(puffMat, 0.8f);
        }

        public void ResetTire()
        {
            if (!recorded) return;
            IsPopped = false;
            transform.localPosition = origPos;
            transform.localScale = origScale;
            if (LinkedRim != null) LinkedRim.localPosition = origRimPos;
        }
    }
}
