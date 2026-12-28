using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TacticalArena
{
    /// <summary>
    /// DARKROOM 35mm analog film grading volume (priority 50, cleanly below NightVisionEffect's 100):
    /// adds 35mm silver-halide film grain, high-contrast silver S-curve, optical vignette and
    /// warm film halation bloom while preserving vivid crimson flares and warm tungsten beams.
    /// </summary>
    public class DarkroomEffect : MonoBehaviour
    {
        private Volume volume;
        private VolumeProfile profile;

        public static DarkroomEffect Create(Transform parent)
        {
            GameObject go = new GameObject("Darkroom35mmVolume");
            go.transform.SetParent(parent, false);
            DarkroomEffect fx = go.AddComponent<DarkroomEffect>();
            fx.Build();
            return fx;
        }

        private void Build()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Darkroom35mm (runtime)";

            ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.18f);
            ca.contrast.Override(16f);
            // Keep saturation near-neutral so red flares (#E01E28) and tungsten beams (#FFE4B5) bleed richly!
            ca.saturation.Override(-6f);

            LiftGammaGain lgg = profile.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.00f));
            lgg.gamma.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.03f));
            lgg.gain.Override(new Vector4(1.04f, 1.03f, 1.00f, 0.03f));

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.88f);
            bloom.intensity.Override(0.52f);
            bloom.scatter.Override(0.74f);

            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium2);
            grain.intensity.Override(0.22f);
            grain.response.Override(0.72f);

            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.26f);
            vig.smoothness.Override(0.45f);
            vig.color.Override(new Color(0.03f, 0.03f, 0.04f, 1f));

            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.sharedProfile = profile;
            volume.weight = 1f;
        }

        public void SetNightMode(bool night)
        {
            if (volume != null)
            {
                volume.enabled = night;
                volume.weight = night ? 1f : 0f;
            }
        }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }
}
