using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TacticalArena
{
    /// <summary>
    /// The green night vision picture: a global post-processing volume built at runtime that
    /// brightens the image a lot, turns it monochrome green and adds grain. Fades in and out.
    /// </summary>
    public class NightVisionEffect : MonoBehaviour
    {
        private Volume volume;
        private VolumeProfile profile;
        private float target;

        public static NightVisionEffect Create(Transform parent)
        {
            GameObject go = new GameObject("NightVisionVolume");
            go.transform.SetParent(parent, false);
            NightVisionEffect fx = go.AddComponent<NightVisionEffect>();
            fx.Build();
            return fx;
        }

        private void Build()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "NightVision (runtime)";

            ColorAdjustments ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(3.4f);
            ca.saturation.Override(-100f);
            ca.contrast.Override(18f);
            ca.colorFilter.Override(new Color(0.42f, 1f, 0.5f));

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(1.4f);
            bloom.scatter.Override(0.75f);

            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.65f);
            grain.response.Override(0.4f);

            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.48f);
            vig.smoothness.Override(0.55f);
            vig.color.Override(Color.black);

            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = profile;
            volume.weight = 0f;
        }

        public void SetActive(bool on) => target = on ? 1f : 0f;

        private void Update()
        {
            if (volume == null) return;
            volume.weight = Mathf.MoveTowards(volume.weight, target, Time.deltaTime * 5f);
            volume.enabled = volume.weight > 0.001f;
        }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }
}
