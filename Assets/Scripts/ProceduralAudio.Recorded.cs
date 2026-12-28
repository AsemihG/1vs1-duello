using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Recorded sounds. Any clip in Assets/Resources/Audio replaces the generated one with the same key;
    /// add variations with a number: step_dirt_01, step_dirt_02 ... Missing keys keep the generated sound.
    ///
    /// Keys: ak_shot, deagle_shot, knife_swing, knife_inspect, ak_magout, ak_magin, ak_bolt, dg_magout,
    /// dg_magin, dg_slide, dry_fire, shell_drop, headshot, body_hit, hit_wood|metal|dirt|stone|rubber|glass,
    /// glass_shatter, tire_hiss, step_dirt|wood|metal|stone, land, wind (loop).
    /// </summary>
    public partial class ProceduralAudio
    {
        private const int VoiceCount = 14;

        private readonly Dictionary<string, List<AudioClip>> recorded = new Dictionary<string, List<AudioClip>>();
        private readonly Dictionary<string, AudioClip> lastPlayed = new Dictionary<string, AudioClip>();
        private AudioSource[] voices;
        private int nextVoice;
        private AudioSource reloadVoice;
        private Coroutine reloadRoutine;

        private void LoadRecordedClips()
        {
            // One source per sound: a shared source would bend the pitch of sounds still ringing.
            voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++) voices[i] = NewVoice();
            reloadVoice = NewVoice();

            foreach (AudioClip clip in Resources.LoadAll<AudioClip>("Audio"))
            {
                string key = clip.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_');
                if (!recorded.TryGetValue(key, out List<AudioClip> list)) recorded[key] = list = new List<AudioClip>();
                list.Add(clip);
            }
        }

        private AudioSource NewVoice()
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            return s;
        }

        /// <summary>A recorded variation (never the same twice in a row) or the generated fallback.</summary>
        private AudioClip Recorded(string key, AudioClip fallback)
        {
            if (!recorded.TryGetValue(key, out List<AudioClip> list)) return fallback;
            AudioClip pick = list[Random.Range(0, list.Count)];
            if (list.Count > 1 && lastPlayed.TryGetValue(key, out AudioClip last) && pick == last)
                pick = list[(list.IndexOf(pick) + 1) % list.Count];
            lastPlayed[key] = pick;
            return pick;
        }

        private void Play(string key, AudioClip fallback, float vol, float pitchMin, float pitchMax)
        {
            AudioClip clip = Recorded(key, fallback);
            if (clip == null || voices == null || vol <= 0.001f) return;

            // First free voice, otherwise the oldest one.
            int pick = nextVoice;
            for (int i = 0; i < voices.Length; i++)
            {
                int k = (nextVoice + i) % voices.Length;
                if (voices[k].isPlaying) continue;
                pick = k;
                break;
            }
            nextVoice = (pick + 1) % voices.Length;

            AudioSource voice = voices[pick];
            voice.clip = clip;
            voice.pitch = Random.Range(pitchMin, pitchMax);
            voice.volume = vol;
            voice.Play();
        }

        /// <param name="chamber">Reload from an empty gun: the slide or bolt is heard at the end.</param>
        public void PlayReload(int weaponIdx, float duration, bool chamber = true)
        {
            if (weaponVol <= 0.001f) return;
            StopReload();
            bool pistol = weaponIdx == 1;
            string p = pistol ? "dg_" : "ak_";
            string last = pistol ? "dg_slide" : "ak_bolt";
            if (!recorded.ContainsKey(p + "magout") || !recorded.ContainsKey(p + "magin") || !recorded.ContainsKey(last))
            {
                reloadVoice.clip = pistol ? deagleReloadClip : akReloadClip;
                reloadVoice.volume = 0.8f * weaponVol;
                reloadVoice.Play();
                return;
            }
            // Times follow the reload clips in Art/Source/fp_anims.py.
            var steps = new List<(string, float)>
            {
                (p + "magout", (pistol ? 0.05f : 0.12f) * duration),
                (p + "magin", (pistol ? 0.64f : 0.55f) * duration),
            };
            if (chamber) steps.Add((last, (pistol ? 0.81f : 0.78f) * duration));
            reloadRoutine = StartCoroutine(ReloadSequence(steps.ToArray()));
        }

        /// <summary>Weapon switched in the middle of a reload.</summary>
        public void StopReload()
        {
            if (reloadRoutine != null) StopCoroutine(reloadRoutine);
            reloadRoutine = null;
            if (reloadVoice != null) reloadVoice.Stop();
        }

        private IEnumerator ReloadSequence(params (string key, float at)[] steps)
        {
            float t = 0f;
            foreach ((string key, float at) in steps)
            {
                yield return new WaitForSeconds(Mathf.Max(0f, at - t));
                t = at;
                Play(key, null, 0.8f * weaponVol, 0.98f, 1.02f);
            }
            reloadRoutine = null;
        }
    }
}
