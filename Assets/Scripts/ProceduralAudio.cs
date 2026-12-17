using System;
using UnityEngine;

namespace TacticalArena
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class ProceduralAudio : MonoBehaviour
    {
        public static ProceduralAudio Instance { get; private set; }

        private AudioSource ambienceSource;
        private float weaponVol = 1f;
        private float envVol = 1f;
        private float ambienceVol = 0.4f;

        private AudioClip akShotClip;
        private AudioClip deagleShotClip;
        private AudioClip karambitClip;
        private AudioClip akReloadClip;
        private AudioClip deagleReloadClip;
        private AudioClip dryFireClip;
        private AudioClip shellDropClip;
        private AudioClip shellMetalClip;
        private AudioClip shellDirtClip;
        private AudioClip shellWoodClip;
        private AudioClip weaponSwitchClip;
        private AudioClip bulletWhizClip;
        private AudioClip clothRustleClip;
        private AudioClip headshotClip;
        private AudioClip bodyHitClip;
        private AudioClip killConfirmClip;
        private AudioClip headshotKillClip;
        private AudioClip woodHitClip;
        private AudioClip metalHitClip;
        private AudioClip dirtHitClip;
        private AudioClip stoneHitClip;
        private AudioClip rubberHitClip;
        private AudioClip glassHitClip;
        private AudioClip glassShatterClip;
        private AudioClip tireHissClip;
        private AudioClip stepDirtClip;
        private AudioClip stepWoodClip;
        private AudioClip stepMetalClip;
        private AudioClip stepStoneClip;
        private AudioClip landClip;
        private AudioClip windAmbienceClip;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            ambienceSource = gameObject.AddComponent<AudioSource>();
            ambienceSource.spatialBlend = 0f;
            ambienceSource.loop = true;
            ambienceSource.playOnAwake = false;

            BuildClips();
            LoadRecordedClips();

            ambienceSource.clip = Recorded("wind", windAmbienceClip);
            ambienceSource.volume = ambienceVol * 0.22f;
            ambienceSource.Play();
        }

        public void ApplyAudioSettings(GameSettingsData cfg)
        {
            if (cfg == null) return;
            AudioListener.volume = Mathf.Clamp01(cfg.MasterVolume / 100f);
            weaponVol = Mathf.Clamp01(cfg.WeaponVolume / 100f);
            envVol = Mathf.Clamp01(cfg.EnvironmentVolume / 100f);
            ambienceVol = Mathf.Clamp01(cfg.AmbienceVolume / 100f);
            if (ambienceSource != null)
                ambienceSource.volume = ambienceVol * 0.22f * ambienceDuck;
        }

        private void BuildClips()
        {
            akShotClip = GenerateGunshot("AK47_Shot", 0.36f, 130f, 32f, 10f, 0.25f, 3.2f);
            deagleShotClip = GenerateGunshot("Deagle_Shot", 0.50f, 175f, 26f, 7f, 0.38f, 4.2f);
            karambitClip = GenerateKarambit("Karambit_Whoosh");
            akReloadClip = GenerateReload("AK_Reload", 1.35f, false);
            deagleReloadClip = GenerateReload("Deagle_Reload", 1.08f, true);
            dryFireClip = GenerateDryFireClick("DryFire_Click");
            shellDropClip = GenerateShellDrop("Shell_Drop");
            shellMetalClip = GenerateShellSurface("Shell_Metal", SurfaceType.Metal);
            shellDirtClip = GenerateShellSurface("Shell_Dirt", SurfaceType.Dirt);
            shellWoodClip = GenerateShellSurface("Shell_Wood", SurfaceType.Wood);
            weaponSwitchClip = GenerateWeaponSwitch("Weapon_Switch");
            bulletWhizClip = GenerateBulletWhiz("Bullet_Whiz");
            clothRustleClip = GenerateClothRustle("Cloth_Rustle");
            headshotClip = GenerateHeadshot("Headshot_Crit");
            bodyHitClip = GenerateFleshHit("Body_FleshHit");
            killConfirmClip = GenerateKillConfirm("Kill_Confirm", false);
            headshotKillClip = GenerateKillConfirm("Kill_Headshot", true);
            woodHitClip = GenerateWoodHit("Surface_Wood");
            metalHitClip = GenerateMetalHit("Surface_Metal");
            dirtHitClip = GenerateDirtHit("Surface_Dirt");
            stoneHitClip = GenerateStoneHit("Surface_Stone");
            rubberHitClip = GenerateRubberHit("Surface_Rubber");
            glassHitClip = GenerateGlassHit("Surface_Glass");
            glassShatterClip = GenerateGlassShatter("Glass_Shatter");
            tireHissClip = GenerateTireHiss("Tire_Hiss");
            stepDirtClip = GenerateFootstep("Step_Dirt", SurfaceType.Dirt);
            stepWoodClip = GenerateFootstep("Step_Wood", SurfaceType.Wood);
            stepMetalClip = GenerateFootstep("Step_Metal", SurfaceType.Metal);
            stepStoneClip = GenerateFootstep("Step_Stone", SurfaceType.Stone);
            landClip = GenerateLanding("Step_Land");
            windAmbienceClip = GenerateWindAmbience("Wind_Ambience");
            BuildNightClips();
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
            int len = Mathf.FloorToInt(sr * 0.22f);
            float[] data = new float[len];
            System.Random rng = new System.Random(999);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.18f;
                float softThud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 55f, Mathf.Min(1f, t / 0.05f)) * t) * Mathf.Exp(-t * 32f) * 0.55f;
                float cloth = lp * Mathf.Exp(-t * 28f) * 0.35f;
                // Subtle tactical helmet confirmation tick
                float tick = Mathf.Sin(2f * Mathf.PI * 1120f * t) * Mathf.Exp(-t * 26f) * 0.28f;
                data[i] = Mathf.Clamp(softThud + cloth + tick, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateFleshHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.14f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float lp1 = 0f;
            float lp2 = 0f;
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Soft low-end muffled thump (sweeps 95Hz -> 42Hz, no hard ringing tone)
                float freq = Mathf.Lerp(95f, 42f, Mathf.Min(1f, t / 0.06f));
                phase += (2f * Mathf.PI * freq) / sr;
                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 24f) * 0.70f;

                // Double low-passed noise for soft fabric/flesh absorption
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += (white - lp1) * 0.10f;
                lp2 += (lp1 - lp2) * 0.10f;
                float softMuffle = lp2 * Mathf.Exp(-t * 22f) * 1.4f;

                float attack = Mathf.Clamp01(t / 0.004f); // Gentle 4ms attack removes harsh click
                data[i] = Mathf.Clamp((thud + softMuffle) * attack, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateWoodHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.19f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Layered hollow crate resonance + sharp wood fiber splinter
                float knock1 = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(260f, 165f, Mathf.Min(1f, t / 0.04f)) * t) * Mathf.Exp(-t * 28f) * 0.55f;
                float knock2 = Mathf.Sin(2f * Mathf.PI * 440f * t) * Mathf.Exp(-t * 44f) * 0.28f;
                float cavity = Mathf.Sin(2f * Mathf.PI * 125f * t) * Mathf.Exp(-t * 22f) * 0.25f;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.38f;
                float splinter = lp * Mathf.Exp(-t * 36f) * 0.48f;
                // Secondary micro-crack at 18ms
                float crack2 = t > 0.018f ? n * Mathf.Exp(-(t - 0.018f) * 85f) * 0.24f : 0f;
                data[i] = Mathf.Clamp(SoftClip(knock1 + knock2 + cavity + splinter + crack2, 1.35f), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateMetalHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.34f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Sharp steel impact + rich inharmonic plate resonances + subtle ricochet ping
                float clang = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 110f) * 0.60f;
                float plateLow = Mathf.Sin(2f * Mathf.PI * 310f * t) * Mathf.Exp(-t * 24f) * 0.30f;
                float m1 = Mathf.Sin(2f * Mathf.PI * 865f * t) * Mathf.Exp(-t * 11f) * 0.34f;
                float m2 = Mathf.Sin(2f * Mathf.PI * 1540f * t) * Mathf.Exp(-t * 15f) * 0.26f;
                float m3 = Mathf.Sin(2f * Mathf.PI * 2480f * t) * Mathf.Exp(-t * 20f) * 0.20f;
                float m4 = Mathf.Sin(2f * Mathf.PI * 3890f * t) * Mathf.Exp(-t * 28f) * 0.14f;
                float ping = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(2100f, 1650f, Mathf.Min(1f, t / 0.12f)) * t) * Mathf.Exp(-t * 18f) * 0.18f;
                data[i] = Mathf.Clamp(SoftClip(clang + plateLow + m1 + m2 + m3 + m4 + ping, 1.45f), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateDirtHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.22f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            float grit = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                // Deep earthy punch + loose dirt/gravel cascade
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 36f, Mathf.Min(1f, t / 0.055f)) * t) * Mathf.Exp(-t * 26f) * 0.58f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.20f;
                grit = grit * 0.62f + (white - lp) * 0.38f;
                float spray = (lp * 0.52f + grit * 0.48f) * Mathf.Exp(-t * 14f) * 0.72f;
                // Small pebble scatter tail
                float pebbles = t > 0.04f ? Mathf.Sin(t * 240f) * grit * Mathf.Exp(-(t - 0.04f) * 18f) * 0.28f : 0f;
                data[i] = Mathf.Clamp(thud + spray + pebbles, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateStoneHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.19f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float hp = 0f;
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp = 0.72f * (hp + white - prev);
                prev = white;
                float crack = hp * Mathf.Exp(-t * 58f) * 0.70f;
                float chip = Mathf.Sin(2f * Mathf.PI * 560f * t) * Mathf.Exp(-t * 44f) * 0.28f;
                float debris = white * Mathf.Exp(-t * 19f) * 0.26f;
                data[i] = Mathf.Clamp(crack + chip + debris, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateRubberHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.14f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float bounce = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 54f, Mathf.Min(1f, t / 0.06f)) * t) * Mathf.Exp(-t * 25f) * 0.68f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.14f;
                data[i] = Mathf.Clamp(bounce + lp * Mathf.Exp(-t * 34f) * 0.34f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateGlassHit(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.26f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float tinkle =
                    Mathf.Sin(2f * Mathf.PI * 2950f * t) * Mathf.Exp(-t * 15f) * 0.28f +
                    Mathf.Sin(2f * Mathf.PI * 4120f * t) * Mathf.Exp(-t * 19f) * 0.22f +
                    Mathf.Sin(2f * Mathf.PI * 5380f * t) * Mathf.Exp(-t * 24f) * 0.16f;
                float burst = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 48f) * 0.35f;
                data[i] = Mathf.Clamp(tinkle + burst, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateGlassShatter(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.65f);
            float[] data = new float[len];
            System.Random rng = new System.Random(777);
            // Initial pane rupture + cascading crystalline shard chimes
            float[] freqs = { 2450f, 3180f, 3920f, 4710f, 5640f, 6420f, 2890f, 4380f, 5120f };
            float[] delays = { 0f, 0.015f, 0.032f, 0.055f, 0.085f, 0.12f, 0.17f, 0.23f, 0.31f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float burst = white * Mathf.Exp(-t * 24f) * 0.52f;
                float shards = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    if (t >= delays[k])
                    {
                        float dt = t - delays[k];
                        shards += Mathf.Sin(2f * Mathf.PI * freqs[k] * dt) * Mathf.Exp(-dt * 14f) * 0.15f;
                    }
                }
                data[i] = Mathf.Clamp(SoftClip(burst + shards, 1.3f), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateFootstep(string name, SurfaceType surf)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.13f);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float attack = Mathf.Clamp01(t / 0.006f);
                if (surf == SurfaceType.Wood)
                {
                    lp += (n - lp) * 0.22f;
                    float board = Mathf.Sin(2f * Mathf.PI * 165f * t) * Mathf.Exp(-t * 32f) * 0.55f;
                    data[i] = Mathf.Clamp((board + lp * Mathf.Exp(-t * 28f) * 0.40f) * attack, -1f, 1f);
                }
                else if (surf == SurfaceType.Metal)
                {
                    float tap = Mathf.Sin(2f * Mathf.PI * 640f * t) * Mathf.Exp(-t * 30f) * 0.35f
                              + Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-t * 38f) * 0.20f;
                    data[i] = Mathf.Clamp((tap + n * Mathf.Exp(-t * 60f) * 0.32f) * attack, -1f, 1f);
                }
                else if (surf == SurfaceType.Stone)
                {
                    lp += (n - lp) * 0.40f;
                    float heel = Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 48f) * 0.45f;
                    data[i] = Mathf.Clamp((heel + lp * Mathf.Exp(-t * 38f) * 0.45f) * attack, -1f, 1f);
                }
                else // Dirt / grass
                {
                    lp += (n - lp) * 0.18f;
                    float heel = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(95f, 45f, Mathf.Min(1f, t / 0.05f)) * t) * Mathf.Exp(-t * 30f) * 0.45f;
                    float crunch = (n - lp) * Mathf.Exp(-t * 22f) * 0.35f + lp * Mathf.Exp(-t * 20f) * 0.45f;
                    data[i] = Mathf.Clamp((heel + crunch) * attack, -1f, 1f);
                }
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateLanding(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.20f);
            float[] data = new float[len];
            System.Random rng = new System.Random(321);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.14f;
                float thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(110f, 35f, Mathf.Min(1f, t / 0.08f)) * t) * Mathf.Exp(-t * 20f) * 0.72f;
                float scuff = lp * Mathf.Exp(-t * 16f) * 0.60f;
                data[i] = Mathf.Clamp(thump + scuff, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateDryFireClick(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.08f);
            float[] data = new float[len];
            System.Random rng = new System.Random(404);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                float click1 = Mathf.Sin(2f * Mathf.PI * 1850f * t) * Mathf.Exp(-t * 140f) * 0.55f + n * Mathf.Exp(-t * 160f) * 0.45f;
                float click2 = t > 0.018f ? Mathf.Sin(2f * Mathf.PI * 1120f * (t - 0.018f)) * Mathf.Exp(-(t - 0.018f) * 120f) * 0.38f : 0f;
                data[i] = Mathf.Clamp(click1 + click2, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateShellDrop(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.34f);
            float[] data = new float[len];
            // Two delicate brass casing bounces ("tink... tink")
            float[] hits = { 0f, 0.12f, 0.21f };
            float[] amps = { 0.42f, 0.24f, 0.12f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float s = 0f;
                for (int k = 0; k < hits.Length; k++)
                {
                    if (t >= hits[k])
                    {
                        float dt = t - hits[k];
                        s += (Mathf.Sin(2f * Mathf.PI * 4280f * dt) * 0.55f
                            + Mathf.Sin(2f * Mathf.PI * 6840f * dt) * 0.35f) * Mathf.Exp(-dt * 42f) * amps[k];
                    }
                }
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateTireHiss(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 1.15f);
            float[] data = new float[len];
            System.Random rng = new System.Random(512);
            float lp = 0f;
            float hp = 0f;
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Initial rubber pop + pressurized air hiss tapering down
                float pop = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 52f, Mathf.Min(1f, t / 0.04f)) * t) * Mathf.Exp(-t * 36f) * 0.65f;
                hp = 0.78f * (hp + white - prev);
                prev = white;
                lp += (hp - lp) * 0.45f;
                float hissEnv = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 2.4f);
                float hiss = lp * hissEnv * 0.85f;
                data[i] = Mathf.Clamp(pop + hiss, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateWindAmbience(string name)
        {
            int sr = 22050;
            float dur = 4.0f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(888);
            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Smooth gentle gust modulation (periodic over 4.0s for seamless loop)
                float gust = 0.60f + 0.35f * Mathf.Sin(2f * Mathf.PI * t / dur) + 0.15f * Mathf.Sin(4f * Mathf.PI * t / dur);
                float cutoff = Mathf.Lerp(0.025f, 0.065f, gust);
                lp1 += (white - lp1) * cutoff;
                lp2 += (lp1 - lp2) * 0.08f;
                data[i] = Mathf.Clamp(lp2 * gust * 1.8f, -0.6f, 0.6f);
            }
            // Seamless crossfade at loop boundary
            int fade = sr / 4;
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                data[i] = Mathf.Lerp(data[len - fade + i], data[i], w);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateKillConfirm(string name, bool headshot)
        {
            int sr = 44100;
            float dur = headshot ? 0.52f : 0.38f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            // Valorant/CS2-inspired crisp harmonic kill confirmation chord
            float f1 = headshot ? 587.33f : 440.00f;   // D5 or A4
            float f2 = headshot ? 880.00f : 659.25f;   // A5 or E5
            float f3 = headshot ? 1174.66f : 880.00f;  // D6 or A5
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env1 = Mathf.Clamp01(t / 0.006f) * Mathf.Exp(-t * (headshot ? 7.5f : 10f));
                float env2 = t > 0.035f ? Mathf.Clamp01((t - 0.035f) / 0.008f) * Mathf.Exp(-(t - 0.035f) * 6.5f) : 0f;
                float sub = Mathf.Sin(2f * Mathf.PI * 130f * t) * Mathf.Exp(-t * 22f) * 0.35f;
                float tone1 = (Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.42f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.30f) * env1;
                float tone2 = (Mathf.Sin(2f * Mathf.PI * f3 * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * f2 * t) * 0.20f) * env2;
                data[i] = Mathf.Clamp(sub + tone1 + tone2, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateShellSurface(string name, SurfaceType surf)
        {
            int sr = 44100;
            float dur = surf == SurfaceType.Metal ? 0.24f : (surf == SurfaceType.Wood ? 0.14f : 0.10f);
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                if (surf == SurfaceType.Metal)
                {
                    float ring = (Mathf.Sin(2f * Mathf.PI * 5200f * t) * 0.42f +
                                  Mathf.Sin(2f * Mathf.PI * 7650f * t) * 0.30f +
                                  Mathf.Sin(2f * Mathf.PI * 3420f * t) * 0.28f) * Mathf.Exp(-t * 24f);
                    float ping = n * Mathf.Exp(-t * 140f) * 0.35f;
                    data[i] = Mathf.Clamp(ring + ping, -1f, 1f);
                }
                else if (surf == SurfaceType.Wood)
                {
                    float tap = Mathf.Sin(2f * Mathf.PI * 1480f * t) * Mathf.Exp(-t * 58f) * 0.45f;
                    float brass = Mathf.Sin(2f * Mathf.PI * 4850f * t) * Mathf.Exp(-t * 46f) * 0.28f;
                    float body = Mathf.Sin(2f * Mathf.PI * 420f * t) * Mathf.Exp(-t * 42f) * 0.35f;
                    data[i] = Mathf.Clamp(tap + brass + body, -1f, 1f);
                }
                else
                {
                    // Dirt / soft ground: muted grit thump + faint high brass tick
                    lp += (n - lp) * 0.22f;
                    float grit = lp * Mathf.Exp(-t * 52f) * 0.65f;
                    float tick = Mathf.Sin(2f * Mathf.PI * 4600f * t) * Mathf.Exp(-t * 95f) * 0.18f;
                    data[i] = Mathf.Clamp(grit + tick, -1f, 1f);
                }
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateWeaponSwitch(string name)
        {
            int sr = 44100;
            int len = Mathf.FloorToInt(sr * 0.22f);
            float[] data = new float[len];
            System.Random rng = new System.Random(7331);
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (n - lp) * 0.28f;
                // Cloth sling rustle + metallic bolt/safety click at 0.09s
                float cloth = lp * Mathf.Sin(Mathf.Min(1f, t / 0.16f) * Mathf.PI) * 0.32f;
                float click = 0f;
                if (t >= 0.085f)
                {
                    float ct = t - 0.085f;
                    click = (Mathf.Sin(2f * Mathf.PI * 1950f * ct) * 0.40f +
                             Mathf.Sin(2f * Mathf.PI * 820f * ct) * 0.35f +
                             n * 0.30f) * Mathf.Exp(-ct * 68f);
                }
                data[i] = Mathf.Clamp(cloth + click, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateBulletWhiz(string name)
        {
            int sr = 44100;
            float dur = 0.20f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(4242);
            float bp = 0f;
            float lp = 0f;
            float phase = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Sharp supersonic snap at 0.015s + Doppler pitch-drop air whoosh
                float crack = 0f;
                if (t >= 0.012f && t < 0.048f)
                {
                    float ct = t - 0.012f;
                    crack = SoftClip(n * Mathf.Exp(-ct * 135f) * 1.6f, 2.2f);
                }
                float whizFreq = Mathf.Lerp(3200f, 520f, Mathf.Clamp01(t / dur));
                phase += (2f * Mathf.PI * whizFreq) / sr;
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                bp = bp * 0.72f + n * 0.28f;
                lp += (bp - lp) * 0.35f;
                float whiz = (lp * 0.55f + Mathf.Sin(phase) * 0.18f) * env;
                data[i] = Mathf.Clamp(crack * 0.75f + whiz * 0.70f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private AudioClip GenerateClothRustle(string name)
        {
            int sr = 44100;
            float dur = 0.24f;
            int len = Mathf.FloorToInt(sr * dur);
            float[] data = new float[len];
            System.Random rng = new System.Random(6123);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                // Soft band-limited fabric/gear brush
                lp1 += (n - lp1) * 0.16f;
                lp2 += (lp1 - lp2) * 0.18f;
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                float mod = 0.72f + 0.28f * Mathf.Sin(t * 36f);
                data[i] = Mathf.Clamp((lp1 - lp2 * 0.65f) * env * mod * 1.45f, -0.7f, 0.7f);
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void Play3DAt(AudioClip clip, Vector3 pos, float vol, float minDist, float maxDist, float pitchMin = 0.92f, float pitchMax = 1.08f, bool allowOcclusion = true)
        {
            if (clip == null || vol <= 0.001f) return;

            int blockers = allowOcclusion ? CountAudioOccluders(pos) : 0;
            if (blockers > 0)
                vol *= blockers >= 2 ? 0.58f : 0.74f;

            GameObject go = new GameObject("Audio3D");
            go.transform.position = pos;
            AudioSource src = go.AddComponent<AudioSource>();
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.playOnAwake = false;

            if (blockers > 0)
            {
                AudioLowPassFilter lpf = go.AddComponent<AudioLowPassFilter>();
                lpf.cutoffFrequency = blockers >= 2 ? 780f : 1320f;
                lpf.lowpassResonanceQ = 1.0f;
            }

            float pitch = UnityEngine.Random.Range(pitchMin, pitchMax);
            src.pitch = pitch;
            src.PlayOneShot(clip, vol);
            Destroy(go, (clip.length / Mathf.Max(0.5f, pitch)) + 0.12f);
        }

        private static int CountAudioOccluders(Vector3 soundPos)
        {
            Camera cam = Camera.main;
            if (cam == null) return 0;
            Vector3 listenerPos = cam.transform.position;
            Vector3 delta = soundPos - listenerPos;
            float dist = delta.magnitude;
            if (dist < 1.0f) return 0;

            Vector3 dir = delta / dist;
            RaycastHit[] hits = Physics.RaycastAll(listenerPos + dir * 0.35f, dir, dist - 0.70f, ~0, QueryTriggerInteraction.Ignore);
            int blockers = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider col = hits[i].collider;
                if (col == null || col.isTrigger || col is CharacterController) continue;
                int layer = col.gameObject.layer;
                if (layer == WeaponSystem.ViewmodelLayer || layer == HumanCharacter.CorpseLayer) continue;
                if (col.GetComponent<HitboxZone>() != null) continue;
                blockers++;
                if (blockers >= 2) break;
            }
            return blockers;
        }
        public void PlayWeaponShot(int weaponIdx)
        {
            if (weaponIdx == 0) Play("ak_shot", akShotClip, 0.85f * weaponVol, 0.96f, 1.04f);
            else if (weaponIdx == 1) Play("deagle_shot", deagleShotClip, 0.92f * weaponVol, 0.96f, 1.04f);
            else Play("knife_swing", karambitClip, 0.6f * weaponVol, 0.96f, 1.04f);
        }

        public void PlayKarambit(bool inspect) => Play(inspect ? "knife_inspect" : "knife_swing", karambitClip, (inspect ? 0.65f : 0.55f) * weaponVol, 0.95f, 1.06f);
        public void PlayWeaponSwitch(int weaponIdx)
        {
            if (weaponIdx == 2) PlayKarambit(false);
            else Play("weapon_switch", weaponSwitchClip, 0.45f * weaponVol, 0.94f, 1.08f);
        }
        public void PlayDryFire() => Play("dry_fire", dryFireClip, 0.62f * weaponVol, 0.96f, 1.04f);
        public void PlayCrouchRustle(bool crouchingDown) => Play("cloth_rustle", clothRustleClip, 0.24f * envVol, crouchingDown ? 0.86f : 1.02f, crouchingDown ? 0.96f : 1.14f);
        public void PlayShellDrop() => Play("shell_drop", shellDropClip, 0.28f * weaponVol, 0.90f, 1.12f);
        public void PlayHeadshot() => Play("headshot", headshotClip, 0.75f * weaponVol, 0.96f, 1.05f);
        public void PlayBodyHit() => Play("body_hit", bodyHitClip, 0.65f * weaponVol, 0.90f, 1.10f);
        public void PlayKillConfirm(bool headshot) => Play(headshot ? "kill_headshot" : "kill_confirm", headshot ? headshotKillClip : killConfirmClip, 0.72f * weaponVol, 0.98f, 1.03f);
        public void PlayCrateHit() => Play("hit_wood", woodHitClip, 0.68f * envVol, 0.92f, 1.08f);
        public void PlayGlassShatter() => Play("glass_shatter", glassShatterClip, 0.82f * envVol, 0.94f, 1.06f);
        public void PlayTireHiss() => Play("tire_hiss", tireHissClip, 0.78f * envVol, 0.94f, 1.06f);

        // --- 3D SPATIAL AUDIO (USES RECORDED CLIPS WHEN AVAILABLE + STEREO PANNING) ---
        public void PlayWeaponShotAt(int weaponIdx, Vector3 pos)
        {
            string key = weaponIdx == 0 ? "ak_shot" : (weaponIdx == 1 ? "deagle_shot" : "knife_swing");
            AudioClip fallback = weaponIdx == 0 ? akShotClip : (weaponIdx == 1 ? deagleShotClip : karambitClip);
            float vol = (weaponIdx == 1 ? 0.95f : (weaponIdx == 0 ? 0.90f : 0.60f)) * weaponVol;
            Play3DAt(Recorded(key, fallback), pos, vol, 3.5f, 48f, 0.95f, 1.05f);
        }

        public void PlayFootstepAt(Vector3 pos, SurfaceType surface = SurfaceType.Dirt)
        {
            string key;
            AudioClip fallback;
            switch (surface)
            {
                case SurfaceType.Wood: key = "step_wood"; fallback = stepWoodClip; break;
                case SurfaceType.Metal: key = "step_metal"; fallback = stepMetalClip; break;
                case SurfaceType.Stone: key = "step_stone"; fallback = stepStoneClip; break;
                default: key = "step_dirt"; fallback = stepDirtClip; break;
            }
            Play3DAt(Recorded(key, fallback), pos, 0.58f * envVol, 2.0f, 24f, 0.88f, 1.14f);
        }

        public void PlaySurfaceHitAt(SurfaceType surface, Vector3 pos, float volumeScale = 1f)
        {
            AudioClip fallback;
            float baseVol;
            switch (surface)
            {
                case SurfaceType.Wood: fallback = woodHitClip; baseVol = 0.82f; break;
                case SurfaceType.Metal: fallback = metalHitClip; baseVol = 0.80f; break;
                case SurfaceType.Dirt: fallback = dirtHitClip; baseVol = 0.76f; break;
                case SurfaceType.Rubber: fallback = rubberHitClip; baseVol = 0.70f; break;
                case SurfaceType.Glass: fallback = glassHitClip; baseVol = 0.76f; break;
                default: fallback = stoneHitClip; baseVol = 0.72f; break;
            }
            string key = "hit_" + surface.ToString().ToLowerInvariant();
            Play3DAt(Recorded(key, fallback), pos, baseVol * volumeScale * envVol, 2.5f, 38f, 0.90f, 1.12f);
        }

        public void PlayGlassShatterAt(Vector3 pos) => Play3DAt(Recorded("glass_shatter", glassShatterClip), pos, 0.90f * envVol, 3.0f, 40f, 0.94f, 1.06f);
        public void PlayTireHissAt(Vector3 pos) => Play3DAt(Recorded("tire_hiss", tireHissClip), pos, 0.86f * envVol, 2.5f, 34f, 0.94f, 1.06f);

        public void PlayReloadAt(int weaponIdx, Vector3 pos)
        {
            string key = weaponIdx == 1 ? "deagle_reload" : "ak_reload";
            AudioClip fallback = weaponIdx == 1 ? deagleReloadClip : akReloadClip;
            Play3DAt(Recorded(key, fallback), pos, 0.72f * weaponVol, 2.2f, 22f, 0.96f, 1.04f);
        }

        public void PlayWeaponSwitchAt(int weaponIdx, Vector3 pos)
        {
            if (weaponIdx == 2)
                Play3DAt(Recorded("knife_swing", karambitClip), pos, 0.52f * weaponVol, 1.8f, 16f, 0.94f, 1.06f);
            else
                Play3DAt(Recorded("weapon_switch", weaponSwitchClip), pos, 0.54f * weaponVol, 1.8f, 18f, 0.92f, 1.08f);
        }

        public void PlayLandingAt(Vector3 pos, SurfaceType surface = SurfaceType.Dirt)
        {
            Play3DAt(Recorded("land", landClip), pos, 0.68f * envVol, 2.2f, 24f, 0.88f, 1.08f);
        }

        public void PlayBulletWhizAt(Vector3 closestPoint, float distToListener)
        {
            float proximity = Mathf.Clamp01(1f - distToListener / 2.8f);
            float vol = Mathf.Lerp(0.28f, 0.85f, proximity) * weaponVol;
            Play3DAt(Recorded("bullet_whiz", bulletWhizClip), closestPoint, vol, 1.5f, 10f, 0.88f, 1.16f, allowOcclusion: false);
        }

        public void PlayShellBounceAt(SurfaceType surface, Vector3 pos, float impactSpeed)
        {
            float strength = Mathf.Clamp(impactSpeed / 3.2f, 0.25f, 1.0f);
            AudioClip clip;
            float baseVol;
            switch (surface)
            {
                case SurfaceType.Metal:
                case SurfaceType.Glass:
                    clip = Recorded("shell_metal", shellMetalClip);
                    baseVol = 0.42f;
                    break;
                case SurfaceType.Stone:
                    clip = Recorded("shell_drop", shellDropClip);
                    baseVol = 0.36f;
                    break;
                case SurfaceType.Wood:
                    clip = Recorded("shell_wood", shellWoodClip);
                    baseVol = 0.34f;
                    break;
                default:
                    clip = Recorded("shell_dirt", shellDirtClip);
                    baseVol = 0.30f;
                    break;
            }
            Play3DAt(clip, pos, baseVol * strength * envVol, 1.2f, 12f, 0.88f, 1.18f);
        }

        public void PlayFootstep(SurfaceType surface = SurfaceType.Dirt, bool isLanding = false)
        {
            if (isLanding)
            {
                Play("land", landClip, 0.52f * envVol, 0.90f, 1.08f);
                return;
            }
            switch (surface)
            {
                case SurfaceType.Wood: Play("step_wood", stepWoodClip, 0.34f * envVol, 0.88f, 1.14f); break;
                case SurfaceType.Metal: Play("step_metal", stepMetalClip, 0.34f * envVol, 0.88f, 1.14f); break;
                case SurfaceType.Stone: Play("step_stone", stepStoneClip, 0.34f * envVol, 0.88f, 1.14f); break;
                default: Play("step_dirt", stepDirtClip, 0.34f * envVol, 0.88f, 1.14f); break;
            }
        }

        public void PlaySurfaceHit(SurfaceType surface, float volumeScale = 1f)
        {
            AudioClip clip;
            float baseVol;
            switch (surface)
            {
                case SurfaceType.Wood: clip = woodHitClip; baseVol = 0.74f; break;
                case SurfaceType.Metal: clip = metalHitClip; baseVol = 0.72f; break;
                case SurfaceType.Dirt: clip = dirtHitClip; baseVol = 0.70f; break;
                case SurfaceType.Rubber: clip = rubberHitClip; baseVol = 0.64f; break;
                case SurfaceType.Glass: clip = glassHitClip; baseVol = 0.70f; break;
                default: clip = stoneHitClip; baseVol = 0.64f; break;
            }
            Play("hit_" + surface.ToString().ToLowerInvariant(), clip, baseVol * volumeScale * envVol, 0.90f, 1.12f);
        }
    }
}
