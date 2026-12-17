using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    public enum NoiseKind
    {
        Footstep,
        Gunshot,
        Reload,
        Gear,       // weapon switch, flashlight click
        Glass,      // broken glass crunching underfoot
        Decoy
    }

    /// <summary>
    /// Sounds the night bot can hear. The local player, the bot's own decoys and thrown utilities
    /// report here; BotAI reads what is new since its last look. Positions are where the sound is,
    /// radius is how far it carries.
    /// </summary>
    public static class NoiseBus
    {
        public struct Noise
        {
            public int Id;
            public Vector3 Pos;
            public float Radius;
            public NoiseKind Kind;
            public bool FromLocalPlayer;
            public float Time;
        }

        private static readonly List<Noise> recent = new List<Noise>();
        private static int nextId = 1;

        public static int LatestId => nextId - 1;

        public static void Emit(Vector3 pos, float radius, NoiseKind kind, bool fromLocalPlayer = true)
        {
            recent.Add(new Noise { Id = nextId++, Pos = pos, Radius = radius, Kind = kind, FromLocalPlayer = fromLocalPlayer, Time = UnityEngine.Time.time });
            // Two seconds of history is plenty: the bot reads every frame.
            while (recent.Count > 0 && UnityEngine.Time.time - recent[0].Time > 2f)
                recent.RemoveAt(0);
        }

        /// <summary>Noises with an id above <paramref name="afterId"/>, oldest first.</summary>
        public static IEnumerable<Noise> Since(int afterId)
        {
            for (int i = 0; i < recent.Count; i++)
                if (recent[i].Id > afterId) yield return recent[i];
        }

        public static void Clear() => recent.Clear();
    }
}
