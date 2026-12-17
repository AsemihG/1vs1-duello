using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Head/tail light: goes dark with sparks on the first hit.
    /// Added on import to Lamp_* parts by ArenaAssetPostprocessor.
    /// At night the lamp also drives real lights (see ArenaLightingController): they go out with it.
    /// </summary>
    public class BreakableLight : MonoBehaviour
    {
        public bool IsBroken { get; private set; }
        /// <summary>False while the arena power is cut (blackout). Only floodlights use it.</summary>
        public bool IsPowered { get; private set; } = true;
        /// <summary>True when the lamp is whole, has power and its lights are switched on.</summary>
        public bool IsLit => !IsBroken && IsPowered && lightsEnabled && linkedLights.Count > 0;

        protected Renderer cachedRenderer;
        protected Material intactMat;
        private Material brokenMat;
        private Material unpoweredMat;
        private readonly List<Light> linkedLights = new List<Light>();
        private readonly List<float> linkedIntensity = new List<float>();
        private bool lightsEnabled = true;

        public IReadOnlyList<Light> LinkedLights => linkedLights;

        protected virtual void Awake()
        {
            cachedRenderer = GetComponent<Renderer>();
            if (cachedRenderer != null) intactMat = cachedRenderer.sharedMaterial;
        }

        /// <summary>A light that goes out when this lamp breaks or loses power.</summary>
        public void LinkLight(Light light)
        {
            if (light == null || linkedLights.Contains(light)) return;
            linkedLights.Add(light);
            linkedIntensity.Add(light.intensity);
            ApplyState();
        }

        public void UnlinkAll()
        {
            foreach (Light l in linkedLights)
                if (l != null) Destroy(l.gameObject);
            linkedLights.Clear();
            linkedIntensity.Clear();
        }

        /// <summary>Switches the linked lights on or off without breaking the lamp (day mode).</summary>
        public void SetLightsEnabled(bool on)
        {
            lightsEnabled = on;
            ApplyState();
        }

        public void SetPowered(bool powered)
        {
            if (IsPowered == powered) return;
            IsPowered = powered;
            ApplyState();
        }

        /// <summary>0..1 brightness on top of the on/off state, used by flicker.</summary>
        protected void SetBrightness(float k)
        {
            for (int i = 0; i < linkedLights.Count; i++)
                if (linkedLights[i] != null) linkedLights[i].intensity = linkedIntensity[i] * k;
        }

        public void Break(Vector3 hitPoint, Vector3 hitNormal)
        {
            if (IsBroken) return;
            IsBroken = true;
            ProceduralAudio.Instance?.PlaySurfaceHitAt(SurfaceType.Glass, hitPoint, 1.15f);
            if (linkedLights.Count > 0) ProceduralAudio.Instance?.PlayGlassShatterAt(hitPoint);
            ApplyState();

            Material sparkMat = new Material(ProceduralTextures.GetSafeUnlitShader()) { color = new Color(1f, 0.88f, 0.35f) };
            int count = linkedLights.Count > 0 ? 18 : 10;
            for (int i = 0; i < count; i++)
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
                Object.Destroy(sp, Random.Range(0.22f, linkedLights.Count > 0 ? 0.9f : 0.45f));
            }
            Object.Destroy(sparkMat, 1.0f);
        }

        public virtual void ResetLight()
        {
            IsBroken = false;
            IsPowered = true;
            ApplyState();
        }

        protected virtual void ApplyState()
        {
            bool on = IsLit;
            for (int i = 0; i < linkedLights.Count; i++)
            {
                if (linkedLights[i] == null) continue;
                linkedLights[i].enabled = on;
                linkedLights[i].intensity = linkedIntensity[i];
            }
            if (cachedRenderer == null) return;

            if (IsBroken)
            {
                if (brokenMat == null)
                    brokenMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.06f, 0.06f, 0.07f), null, null, 0.15f, 0.1f, Vector2.one);
                cachedRenderer.sharedMaterial = brokenMat;
            }
            else if (linkedLights.Count > 0 && (!IsPowered || !lightsEnabled))
            {
                // Whole but dark: the glass without its glow.
                if (unpoweredMat == null)
                    unpoweredMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.32f, 0.33f, 0.34f), null, null, 0.8f, 0f, Vector2.one);
                cachedRenderer.sharedMaterial = unpoweredMat;
            }
            else if (intactMat != null)
            {
                cachedRenderer.sharedMaterial = intactMat;
            }
        }

        /// <summary>The intact look, normally the material the lamp was built with.</summary>
        public void SetIntactMaterial(Material m)
        {
            intactMat = m;
            ApplyState();
        }
    }
}
