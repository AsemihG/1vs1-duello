using UnityEngine;

namespace TacticalArena
{
    public enum SurfaceType
    {
        Dirt,
        Wood,
        Metal,
        Stone,
        Rubber,
        Glass
    }

    public class SurfaceMaterial : MonoBehaviour
    {
        public SurfaceType Surface = SurfaceType.Stone;
    }
}
