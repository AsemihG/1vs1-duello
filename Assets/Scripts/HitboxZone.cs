using System;
using UnityEngine;

namespace TacticalArena
{
    public enum HitZoneType
    {
        Head,
        Body,
        Legs
    }

    public class HitboxZone : MonoBehaviour
    {
        public HitZoneType Zone = HitZoneType.Body;
        public string OwnerId = "enemy";
        public Action<float, HitZoneType, bool> OnZoneHit;

        public static float GetBaseDamage(HitZoneType zone)
        {
            switch (zone)
            {
                case HitZoneType.Head: return 100f; // 1 bullet kill
                case HitZoneType.Body: return 25f;  // 4 bullets kill
                case HitZoneType.Legs: return 15f;  // 7 bullets kill (6*15=90, 7*15=105)
                default: return 25f;
            }
        }
    }
}
