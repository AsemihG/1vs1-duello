using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Gameplay constants of the arena. The arena itself is authored content in
    /// Assets/Scenes/Arena.unity (built from Blender assets, see Art/Source).
    /// </summary>
    public static class ArenaInfo
    {
        public static readonly Vector3 PlayerSpawn = new Vector3(0f, 0.1f, -11.5f);
        public static readonly Vector3 EnemySpawn = new Vector3(0f, 0.1f, 11.5f);

        public const float ArenaWidth = 36f;
        public const float ArenaDepth = 28f;
    }
}
