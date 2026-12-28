using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TacticalArena
{
    /// <summary>
    /// Phosphor-green night vision picture: a global URP post-processing volume built at runtime
    /// that amplifies low light, maps luminance to tactical P43 green via ChannelMixer (instead of
    /// desaturating after colorFilter), adds film grain + goggle vignette, and drives a local
    /// short-range IR illuminator on the player camera so blackout silhouettes stay readable.
    /// </summary>
    public class NightVisionEffect : MonoBehaviour
    {
        private Volume volume;
        private VolumeProfile profile;
        private Light irLight;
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
            ca.postExposure.Override(2.3f);
            ca.contrast.Override(26f);
            // Do NOT set saturation = -100 here: in URP saturation runs after colorFilter and
            // turns the picture grey. ChannelMixer below converts luminance to phosphor green.

            ChannelMixer mix = profile.Add<ChannelMixer>(true);
            mix.redOutRedIn.Override(3f);
            mix.redOutGreenIn.Override(9f);
            mix.redOutBlueIn.Override(2f);
            mix.greenOutRedIn.Override(32f);
            mix.greenOutGreenIn.Override(76f);
            mix.greenOutBlueIn.Override(14f);
            mix.blueOutRedIn.Override(4f);
            mix.blueOutGreenIn.Override(11f);
            mix.blueOutBlueIn.Override(4f);

            LiftGammaGain lgg = profile.Add<LiftGammaGain>(true);
            // Keep blacks dark (no milky grey/green fog); lift midtones slightly for silhouette clarity.
            lgg.lift.Override(new Vector4(1f, 1f, 1f, 0f));
            lgg.gamma.Override(new Vector4(0.98f, 1.06f, 0.98f, 0.06f));

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.68f);

            FilmGrain grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(0.36f);
            grain.response.Override(0.55f);

            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.48f);
            vig.smoothness.Override(0.42f);
            vig.color.Override(Color.black);

            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = profile;
            volume.weight = 0f;

            // Local IR spotlight: reveals courtyard cover & silhouettes during near-pitch-black blackouts
            // without blasting the close-up viewmodel weapon.
            GameObject irGo = new GameObject("NightVisionIR");
            irGo.transform.SetParent(transform, false);
            irLight = irGo.AddComponent<Light>();
            irLight.type = LightType.Spot;
            irLight.color = new Color(0.75f, 1f, 0.80f);
            irLight.range = 36f;
            irLight.spotAngle = 86f;
            irLight.innerSpotAngle = 48f;
            irLight.intensity = 0f;
            irLight.shadows = LightShadows.None;
            irLight.cullingMask = ~(1 << WeaponSystem.ViewmodelLayer);
            irLight.enabled = false;
        }

        public void SetActive(bool on) => target = on ? 1f : 0f;

        private void Update()
        {
            if (volume == null) return;
            volume.weight = Mathf.MoveTowards(volume.weight, target, Time.deltaTime * 5f);
            bool active = volume.weight > 0.001f;
            volume.enabled = active;

            if (irLight != null)
            {
                irLight.enabled = active;
                if (active)
                {
                    Camera cam = Camera.main;
                    if (cam != null) irLight.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                    irLight.intensity = volume.weight * 58f;
                }
            }
        }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }
}
