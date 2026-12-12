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

        /// <summary>Restores glass, tires and lights at the start of a round.</summary>
        public static void ResetBreakables()
        {
            BreakableGlass[] panes = Object.FindObjectsByType<BreakableGlass>();
            for (int i = 0; i < panes.Length; i++)
                panes[i].ResetGlass();

            PoppableTire[] tires = Object.FindObjectsByType<PoppableTire>();
            for (int i = 0; i < tires.Length; i++)
                tires[i].ResetTire();

            BreakableLight[] lights = Object.FindObjectsByType<BreakableLight>();
            for (int i = 0; i < lights.Length; i++)
                lights[i].ResetLight();
        }
    }
}
