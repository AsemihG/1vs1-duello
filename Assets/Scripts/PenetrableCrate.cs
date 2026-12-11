using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Marks cover that bullets pass through (wood crates). Added automatically to
    /// SM_CrateWood_* models on import by ArenaAssetPostprocessor.
    /// </summary>
    public class PenetrableCrate : MonoBehaviour
    {
        public float DamageMultiplier = 0.25f;
    }
}
