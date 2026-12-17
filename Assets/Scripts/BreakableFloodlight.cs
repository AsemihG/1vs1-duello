using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// The lamp head of a floodlight tower. Shot or slashed it goes dark like any BreakableLight;
    /// on top of that it follows the arena power (blackout) and can flicker.
    /// Lives on the LampGlass part of SM_FloodlightTower, or on the stand-in tower built by
    /// ArenaLightingController until that model exists.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BreakableFloodlight : BreakableLight
    {
        public static readonly List<BreakableFloodlight> All = new List<BreakableFloodlight>();

        private Coroutine flicker;

        protected override void Awake()
        {
            base.Awake();
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDestroy() => All.Remove(this);

        public override void ResetLight()
        {
            StopFlicker();
            base.ResetLight();
        }

        /// <summary>Flickers a few times, then ends powered or unpowered.</summary>
        public void FlickerTo(bool poweredAfter, int flickers)
        {
            StopFlicker();
            if (!isActiveAndEnabled) { SetPowered(poweredAfter); return; }
            flicker = StartCoroutine(FlickerRoutine(poweredAfter, flickers));
        }

        private void StopFlicker()
        {
            if (flicker != null) StopCoroutine(flicker);
            flicker = null;
        }

        private IEnumerator FlickerRoutine(bool poweredAfter, int flickers)
        {
            for (int i = 0; i < flickers; i++)
            {
                SetPowered(!poweredAfter);
                SetBrightness(Random.Range(0.35f, 1f));
                yield return new WaitForSeconds(Random.Range(0.07f, 0.14f));
                SetPowered(poweredAfter);
                SetBrightness(poweredAfter ? Random.Range(0.3f, 0.7f) : 1f);
                yield return new WaitForSeconds(Random.Range(0.08f, 0.2f));
            }
            SetPowered(!poweredAfter);
            yield return new WaitForSeconds(0.05f);
            SetPowered(poweredAfter);
            ApplyState();
            flicker = null;
        }
    }
}
