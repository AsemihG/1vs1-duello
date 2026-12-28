using System;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Sounds of the night mode (Gölge Düellosu): flashlight, utilities, blackout, sonar, round clock.
    /// Generated like the rest; a recorded clip in Resources/Audio with the same key replaces each one
    /// (flashlight, flare, flare_ignite, flashbang, ear_ring, decoy_tick, sonar, beep, beep_go,
    /// generator_down, generator_up, glass_crunch, throw, utility_bounce).
    /// </summary>
    public partial class ProceduralAudio
    {
        private AudioClip flashlightClip;
        private AudioClip flareLoopClip;
        private AudioClip flareIgniteClip;
        private AudioClip flashbangClip;
        private AudioClip earRingClip;
        private AudioClip decoyTickClip;
        private AudioClip sonarClip;
        private AudioClip beepClip;
        private AudioClip beepGoClip;
        private AudioClip generatorDownClip;
        private AudioClip generatorUpClip;
        private AudioClip glassCrunchClip;
        private AudioClip throwClip;
        private AudioClip utilityBounceClip;

        private float ambienceDuck = 1f;
        private AudioSource earRingVoice;
        private float earRingLevel;

        private void BuildNightClips()
        {
            flashlightClip = GenerateFlashlightClick("Flashlight_Click");
            flareLoopClip = GenerateFlareLoop("Flare_Loop");
            flareIgniteClip = GenerateFlareIgnite("Flare_Ignite");
            flashbangClip = GenerateFlashbang("Flashbang_Bang");
            earRingClip = GenerateEarRing("Ear_Ring");
            decoyTickClip = GenerateDecoyTick("Decoy_Tick");
            sonarClip = GenerateSonar("Sonar_Ping");
            beepClip = GenerateBeep("Countdown_Beep", 880f, 0.12f);
            beepGoClip = GenerateBeep("Countdown_Go", 1320f, 0.26f);
            generatorDownClip = GenerateGenerator("Generator_Down", false);
            generatorUpClip = GenerateGenerator("Generator_Up", true);
            glassCrunchClip = GenerateGlassCrunch("Glass_Crunch");
            throwClip = GenerateThrow("Utility_Throw");
            utilityBounceClip = GenerateUtilityBounce("Utility_Bounce");

            earRingVoice = gameObject.AddComponent<AudioSource>();
            earRingVoice.spatialBlend = 0f;
            earRingVoice.loop = true;
            earRingVoice.playOnAwake = false;
            earRingVoice.clip = earRingClip;
        }

        private void Update()
        {
            // Ear ringing after a flashbang fades out on its own.
            if (earRingVoice == null) return;
            if (earRingLevel > 0f)
            {
                earRingLevel = Mathf.Max(0f, earRingLevel - Time.deltaTime * 0.22f);
                earRingVoice.volume = earRingLevel * 0.5f * weaponVol;
                if (!earRingVoice.isPlaying) earRingVoice.Play();
            }
            else if (earRingVoice.isPlaying) earRingVoice.Stop();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Wind volume factor: drops during the blackout's silence.</summary>
        public void SetAmbienceDuck(float k)
        {
            ambienceDuck = Mathf.Clamp01(k);
            if (ambienceSource != null) ambienceSource.volume = ambienceVol * 0.22f * ambienceDuck;
        }

        public void PlayFlashlightToggle() => Play("flashlight", flashlightClip, 0.55f * envVol, 0.96f, 1.06f);
        public void PlayFlashlightToggleAt(Vector3 pos) => Play3DAt(Recorded("flashlight", flashlightClip), pos, 0.62f * envVol, 1.2f, 14f, 0.96f, 1.06f);

        public void PlayThrow() => Play("throw", throwClip, 0.5f * weaponVol, 0.94f, 1.08f);
        public void PlayThrowAt(Vector3 pos) => Play3DAt(Recorded("throw", throwClip), pos, 0.55f * weaponVol, 1.5f, 16f, 0.94f, 1.08f);
        public void PlayUtilityBounceAt(Vector3 pos, float strength) => Play3DAt(Recorded("utility_bounce", utilityBounceClip), pos, Mathf.Clamp01(strength) * 0.6f * envVol, 1.5f, 20f, 0.9f, 1.12f);

        public void PlayFlareIgniteAt(Vector3 pos) => Play3DAt(Recorded("flare_ignite", flareIgniteClip), pos, 0.7f * envVol, 2f, 24f, 0.95f, 1.05f);

        /// <summary>The flare's burning hiss: a looping 3D source on the flare itself.</summary>
        public AudioSource StartFlareLoop(Transform flare)
        {
            AudioSource src = flare.gameObject.AddComponent<AudioSource>();
            src.clip = Recorded("flare", flareLoopClip);
            src.loop = true;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.4f;
            src.maxDistance = 18f;
            src.dopplerLevel = 0f;
            src.volume = 0.42f * envVol;
            src.Play();
            return src;
        }

        public void PlayFlashbangAt(Vector3 pos) => Play3DAt(Recorded("flashbang", flashbangClip), pos, 1.0f * weaponVol, 6f, 70f, 0.97f, 1.03f, allowOcclusion: true);

        /// <summary>Ringing in the ears, 0..1. Overlapping bangs keep the louder one.</summary>
        public void PlayEarRing(float strength)
        {
            earRingLevel = Mathf.Max(earRingLevel, Mathf.Clamp01(strength));
        }

        /// <summary>Clears any flashbang ear ringing immediately (round reset or leaving match).</summary>
        public void StopEarRing()
        {
            earRingLevel = 0f;
            if (earRingVoice != null && earRingVoice.isPlaying) earRingVoice.Stop();
        }

        public void PlayDecoyTickAt(Vector3 pos) => Play3DAt(Recorded("decoy_tick", decoyTickClip), pos, 0.7f * envVol, 2f, 26f, 0.9f, 1.1f);
        public void PlaySonarPing() => Play("sonar", sonarClip, 0.5f * envVol, 1f, 1f);
        public void PlayCountdown(bool go) => Play(go ? "beep_go" : "beep", go ? beepGoClip : beepClip, 0.45f * envVol, 1f, 1f);
        public void PlayGeneratorDown() => Play("generator_down", generatorDownClip, 0.75f * envVol, 1f, 1f);
        public void PlayGeneratorUp() => Play("generator_up", generatorUpClip, 0.7f * envVol, 1f, 1f);
        public void PlayGlassCrunch() => Play("glass_crunch", glassCrunchClip, 0.62f * envVol, 0.9f, 1.12f);
        public void PlayGlassCrunchAt(Vector3 pos) => Play3DAt(Recorded("glass_crunch", glassCrunchClip), pos, 0.85f * envVol, 2.2f, 26f, 0.9f, 1.12f);

        // ------------------------------------------------------------------ generators

        private static AudioClip MakeClip(string name, float[] data, int sr)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);

        private AudioClip GenerateFlashlightClick(string name)
        {
            // Two sharp metallic clicks: the switch going down and springing back.
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.11f);
            float[] d = new float[len];
            System.Random rng = new System.Random(911);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float s = 0f;
                foreach (float at in new[] { 0f, 0.045f })
                {
                    float ct = t - at;
                    if (ct < 0f) continue;
                    s += (Mathf.Sin(2f * Mathf.PI * 3100f * ct) * 0.5f + Mathf.Sin(2f * Mathf.PI * 5600f * ct) * 0.3f + Noise(rng) * 0.35f)
                         * Mathf.Exp(-ct * 190f) * (at > 0f ? 0.7f : 1f);
                }
                d[i] = Mathf.Clamp(s, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateFlareLoop(string name)
        {
            // Crackling magnesium hiss; loops seamlessly.
            const int sr = 22050;
            const float dur = 2f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] d = new float[len];
            System.Random rng = new System.Random(4040);
            float hp = 0f, prev = 0f, lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = Noise(rng);
                hp = 0.82f * (hp + n - prev);
                prev = n;
                lp += (hp - lp) * 0.55f;
                float wobble = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t * 3f / dur) * Mathf.Sin(2f * Mathf.PI * t * 7f / dur);
                float crackle = rng.NextDouble() < 0.0016 ? Noise(rng) * 0.9f : 0f;
                d[i] = Mathf.Clamp(lp * 0.55f * wobble + crackle, -0.9f, 0.9f);
            }
            int fade = sr / 5;
            for (int i = 0; i < fade; i++) d[i] = Mathf.Lerp(d[len - fade + i], d[i], i / (float)fade);
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateFlareIgnite(string name)
        {
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.6f);
            float[] d = new float[len];
            System.Random rng = new System.Random(4141);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = Noise(rng);
                lp += (n - lp) * Mathf.Lerp(0.2f, 0.7f, Mathf.Clamp01(t / 0.15f));
                float pop = Mathf.Sin(2f * Mathf.PI * 160f * t) * Mathf.Exp(-t * 40f) * 0.6f;
                float burst = lp * Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 3.5f);
                d[i] = Mathf.Clamp(pop + burst, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateFlashbang(string name)
        {
            // A very loud, very short crack with a long outdoor tail.
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 1.6f);
            float[] d = new float[len];
            System.Random rng = new System.Random(5150);
            float lp = 0f;
            int echo = Mathf.FloorToInt(sr * 0.11f);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = Noise(rng);
                lp += (n - lp) * Mathf.Lerp(0.95f, 0.05f, Mathf.Clamp01(t / 0.4f));
                float crack = SoftClip(n * Mathf.Exp(-t * 60f) * 3f, 3f) * 0.8f;
                float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 35f, Mathf.Clamp01(t / 0.3f)) * t) * Mathf.Exp(-t * 7f) * 0.7f;
                float tail = lp * Mathf.Exp(-t * 2.6f) * 0.6f;
                float e = i >= echo ? d[i - echo] * 0.3f : 0f;
                d[i] = Mathf.Clamp(crack + boom + tail + e, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateEarRing(string name)
        {
            // Steady high tone with a slow beat; looped while the ringing lasts.
            const int sr = 22050;
            const float dur = 2f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                d[i] = (Mathf.Sin(2f * Mathf.PI * 3500f * t) * 0.32f + Mathf.Sin(2f * Mathf.PI * 3502f * t) * 0.18f) * (0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * t / dur));
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateDecoyTick(string name)
        {
            // Metallic rattle, like a magazine being tapped against a rifle.
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.16f);
            float[] d = new float[len];
            System.Random rng = new System.Random(6006);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float s = 0f;
                foreach (float at in new[] { 0f, 0.05f, 0.085f })
                {
                    float ct = t - at;
                    if (ct < 0f) continue;
                    s += (Mathf.Sin(2f * Mathf.PI * 2400f * ct) * 0.4f + Mathf.Sin(2f * Mathf.PI * 4100f * ct) * 0.3f + Noise(rng) * 0.3f) * Mathf.Exp(-ct * 95f);
                }
                d[i] = Mathf.Clamp(s, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateSonar(string name)
        {
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 1.1f);
            float[] d = new float[len];
            int echo = Mathf.FloorToInt(sr * 0.22f);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Exp(-t * 5.5f);
                float ping = (Mathf.Sin(2f * Mathf.PI * 1250f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2500f * t) * 0.12f) * env;
                float e = i >= echo ? d[i - echo] * 0.35f : 0f;
                d[i] = Mathf.Clamp(ping + e, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateBeep(string name, float freq, float dur)
        {
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * dur);
            float[] d = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.005f) * Mathf.Clamp01((dur - t) / 0.03f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.45f + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.08f) * env;
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateGenerator(string name, bool startingUp)
        {
            // Diesel hum sliding down to silence (or up from it) with a relay clunk.
            const int sr = 22050;
            float dur = startingUp ? 1.4f : 2.2f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] d = new float[len];
            System.Random rng = new System.Random(startingUp ? 77 : 78);
            float phase = 0f, lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float speed = startingUp ? Mathf.SmoothStep(0.2f, 1f, u) : Mathf.SmoothStep(1f, 0f, u);
                phase += 2f * Mathf.PI * Mathf.Lerp(18f, 52f, speed) / sr;
                float hum = (Mathf.Sin(phase) + 0.5f * Mathf.Sin(phase * 2f) + 0.3f * Mathf.Sin(phase * 3f)) * 0.3f;
                lp += (Noise(rng) - lp) * 0.08f;
                float vol = startingUp ? Mathf.Clamp01(u * 3f) * 0.9f : (1f - u);
                float clunkT = startingUp ? t : t - 0.02f;
                float clunk = clunkT >= 0f ? Mathf.Sin(2f * Mathf.PI * 70f * clunkT) * Mathf.Exp(-clunkT * 30f) * 0.6f : 0f;
                d[i] = Mathf.Clamp((hum + lp * 0.5f) * vol * speed + clunk, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateGlassCrunch(string name)
        {
            // Many tiny glass ticks under a boot.
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.32f);
            float[] d = new float[len];
            System.Random rng = new System.Random(3131);
            float[] ticks = new float[14];
            for (int k = 0; k < ticks.Length; k++) ticks[k] = (float)rng.NextDouble() * 0.24f;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float s = 0f;
                for (int k = 0; k < ticks.Length; k++)
                {
                    float ct = t - ticks[k];
                    if (ct < 0f || ct > 0.03f) continue;
                    s += Mathf.Sin(2f * Mathf.PI * (4200f + k * 310f) * ct) * Mathf.Exp(-ct * 260f) * 0.32f;
                }
                lp += (Noise(rng) - lp) * 0.3f;
                s += lp * Mathf.Exp(-t * 9f) * 0.25f;
                d[i] = Mathf.Clamp(s, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateThrow(string name)
        {
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.28f);
            float[] d = new float[len];
            System.Random rng = new System.Random(2828);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                lp += (Noise(rng) - lp) * Mathf.Lerp(0.05f, 0.4f, Mathf.Sin(Mathf.Clamp01(t / 0.28f) * Mathf.PI));
                d[i] = Mathf.Clamp(lp * Mathf.Sin(Mathf.Clamp01(t / 0.28f) * Mathf.PI) * 1.2f, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }

        private AudioClip GenerateUtilityBounce(string name)
        {
            const int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.14f);
            float[] d = new float[len];
            System.Random rng = new System.Random(1414);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float knock = Mathf.Sin(2f * Mathf.PI * 620f * t) * Mathf.Exp(-t * 45f) * 0.5f;
                float ring = Mathf.Sin(2f * Mathf.PI * 2900f * t) * Mathf.Exp(-t * 38f) * 0.25f;
                d[i] = Mathf.Clamp(knock + ring + Noise(rng) * Mathf.Exp(-t * 160f) * 0.3f, -1f, 1f);
            }
            return MakeClip(name, d, sr);
        }
    }
}
