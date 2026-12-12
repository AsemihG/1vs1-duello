using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Sways its direct children in the wind. Sits on ArenaRoot/Grass in the scene.
    /// </summary>
    public class GrassWindSway : MonoBehaviour
    {
        private Transform[] tufts;
        private Quaternion[] baseRots;
        private float[] phases;

        public void Initialize(Transform[] grassTufts)
        {
            tufts = grassTufts;
            baseRots = new Quaternion[tufts.Length];
            phases = new float[tufts.Length];
            for (int i = 0; i < tufts.Length; i++)
            {
                baseRots[i] = tufts[i].localRotation;
                Vector3 p = tufts[i].position;
                phases[i] = p.x * 0.35f + p.z * 0.28f;
            }
        }

        // In the authored scene every direct child is one grass clump.
        private void Start()
        {
            if (tufts != null) return;
            var children = new Transform[transform.childCount];
            for (int i = 0; i < children.Length; i++) children[i] = transform.GetChild(i);
            Initialize(children);
        }

        private void Update()
        {
            if (tufts == null) return;
            float t = Time.time * 1.85f;
            for (int i = 0; i < tufts.Length; i++)
            {
                if (tufts[i] == null) continue;
                float sway = Mathf.Sin(t + phases[i]) * 5.5f + Mathf.Sin(t * 2.1f + phases[i] * 1.7f) * 2.0f;
                tufts[i].localRotation = baseRots[i] * Quaternion.Euler(sway, 0f, sway * 0.45f);
            }
        }
    }
}
