using System;
using UnityEngine;

namespace TacticalArena
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class ProceduralAudio : MonoBehaviour
    {
        public static ProceduralAudio Instance { get; private set; }

        private AudioSource oneShotSource;
        private AudioClip akShotClip;
        private AudioClip deagleShotClip;
        private AudioClip karambitClip;
        private AudioClip akReloadClip;
        private AudioClip deagleReloadClip;
        private AudioClip headshotClip;
        private AudioClip bodyHitClip;
        private AudioClip crateHitClip;
        private AudioClip stepClip;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            oneShotSource = gameObject.AddComponent<AudioSource>();
            oneShotSource.spatialBlend = 0f;
            oneShotSource.playOnAwake = false;

            BuildClips();
        }

        private void BuildClips()
        {
            akShotClip = GenerateGunshot("AK47_Shot", 0.36f, 130f, 32f, 10f, 0.25f, 3.2f);
            deagleShotClip = GenerateGunshot("Deagle_Shot", 0.50f, 175f, 26f, 7f, 0.38f, 4.2f);
            karambitClip = GenerateKarambit("Karambit_Whoosh");
            akReloadClip = GenerateReload("AK_Reload", 1.35f, false);
            deagleReloadClip = GenerateReload("Deagle_Reload", 1.08f, true);
            headshotClip = GenerateHeadshot("Headshot_Crit");
            bodyHitClip = GenerateImpact("Body_Hit", 210f, 0.10f);
            crateHitClip = GenerateImpact("Crate_Pen", 150f, 0.12f);
            stepClip = GenerateImpact("Footstep", 95f, 0.06f);
        }

        private static float SoftClip(float x, float drive)
        {
            return (float)Math.Tanh(x * drive);
        }

        private AudioClip GenerateGunshot(string name, float dur, float fStart, float fEnd, float decay, float revAmount, float drive)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());

            float phase = 0f;
            float lp = 0f;
            int delay1 = Mathf.FloorToInt(sr * 0.042f);
            int delay2 = Mathf.FloorToInt(sr * 0.088f);

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * decay);
                float freq = Mathf.Lerp(fStart, fEnd, Mathf.Min(1f, t / 0.08f));
                phase += (2f * Mathf.PI * freq) / sr;

                float punch = Mathf.Sin(phase) * Mathf.Exp(-t * 24f) * 0.9f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);

                // Ballistic low-pass sweep
                float cutoff = Mathf.Lerp(0.85f, 0.08f, Mathf.Min(1f, t / 0.22f));
                lp += (white - lp) * cutoff;

                float raw = punch + lp * env * 1.15f;
                float sat = SoftClip(raw, drive);

                // Early outdoor slapback echo
                float echo = 0f;
                if (i >= delay1) echo += data[i - delay1] * revAmount;
                if (i >= delay2) echo += data[i - delay2] * (revAmount * 0.5f);

                data[i] = Mathf.Clamp((sat * 0.72f + echo * 0.45f) * Mathf.Clamp01(1f - t / dur), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateKarambit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.22f);
            float[] data = new float[len];
            System.Random rng = new System.Random(123);
            float bp = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.22f) * Mathf.PI);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                bp = bp * 0.75f + noise * 0.25f;
                float ring = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(2800f, 1600f, t / 0.22f) * t) * 0.15f;
                data[i] = Mathf.Clamp((bp * 0.4f + ring) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateReload(string name, float dur, bool isPistol)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());

            float[] times = isPistol ? new[] { 0.05f, 0.48f, 0.80f, 0.92f } : new[] { 0.06f, 0.20f, 0.65f, 0.98f, 1.14f };
            float[] freqs = isPistol ? new[] { 650f, 220f, 920f, 540f } : new[] { 560f, 320f, 210f, 1050f, 700f };

            for (int k = 0; k < times.Length; k++)
            {
                int startIdx = Mathf.FloorToInt(times[k] * sr);
                int clickLen = Mathf.FloorToInt(0.065f * sr);
                for (int j = 0; j < clickLen && startIdx + j < len; j++)
                {
                    float t = j / (float)sr;
                    float env = Mathf.Exp(-t * 45f);
                    float tone = Mathf.Sin(2f * Mathf.PI * freqs[k] * (1f - t * 3f) * t);
                    float n = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
                    data[startIdx + j] = Mathf.Clamp(data[startIdx + j] + (tone * 0.45f + n * 0.35f) * env, -1f, 1f);
                }
            }

            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateHeadshot(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.26f);
            float[] data = new float[len];
            System.Random rng = new System.Random(999);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float crunch = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 35f) * 0.5f;
                float d1 = Mathf.Sin(2f * Mathf.PI * 960f * t) * Mathf.Exp(-t * 14f) * 0.4f;
                float d2 = Mathf.Sin(2f * Mathf.PI * 1480f * Mathf.Max(0f, t - 0.03f)) * (t > 0.03f ? Mathf.Exp(-(t - 0.03f) * 14f) : 0f) * 0.4f;
                data[i] = Mathf.Clamp(crunch + d1 + d2, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateImpact(string name, float freq, float dur)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * (4f / dur));
                float tone = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.4f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.35f;
                data[i] = Mathf.Clamp((tone + n) * env, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        public void PlayWeaponShot(int weaponIdx)
        {
            if (weaponIdx == 0) oneShotSource.PlayOneShot(akShotClip, 0.85f);
            else if (weaponIdx == 1) oneShotSource.PlayOneShot(deagleShotClip, 0.92f);
            else oneShotSource.PlayOneShot(karambitClip, 0.6f);
        }

        public void PlayKarambit(bool inspect) => oneShotSource.PlayOneShot(karambitClip, inspect ? 0.65f : 0.55f);
        public void PlayReload(int weaponIdx) => oneShotSource.PlayOneShot(weaponIdx == 1 ? deagleReloadClip : akReloadClip, 0.8f);
        public void PlayHeadshot() => oneShotSource.PlayOneShot(headshotClip, 0.85f);
        public void PlayBodyHit() => oneShotSource.PlayOneShot(bodyHitClip, 0.55f);
        public void PlayCrateHit() => oneShotSource.PlayOneShot(crateHitClip, 0.5f);
        public void PlayFootstep() => oneShotSource.PlayOneShot(stepClip, 0.3f);
    }
}
