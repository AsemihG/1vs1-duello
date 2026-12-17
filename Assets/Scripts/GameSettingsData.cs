using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TacticalArena
{
    public enum CrosshairShape
    {
        Plus,
        TShape,
        Circle,
        CirclePlus,
        X,
        Dot
    }

    [Serializable]
    public class GameSettingsData
    {
        public const string DefaultPlayerName = "Oyuncu";
        public string PlayerName = DefaultPlayerName;
        public float Sensitivity = 1.0f;
        public bool CrouchToggle = false;
        public int MasterVolume = 100;
        public int WeaponVolume = 100;
        public int EnvironmentVolume = 100;
        public int AmbienceVolume = 40;
        public bool BloodEffects = true;
        public bool HitmarkerEnabled = true;
        public bool HitTextEnabled = true;
        /// <summary>Gölge Düellosu: night arena. Off = the old daylight arena.</summary>
        public bool NightMode = true;

        public Key Forward = Key.W;
        public Key Backward = Key.S;
        public Key Left = Key.A;
        public Key Right = Key.D;
        public Key SlowWalk = Key.LeftShift;
        public Key Crouch = Key.LeftCtrl;
        public Key Jump = Key.Space;
        public Key Reload = Key.R;
        public Key Inspect = Key.F;
        public Key Weapon1 = Key.Digit1;
        public Key Weapon2 = Key.Digit2;
        public Key Weapon3 = Key.Digit3;
        public Key Flashlight = Key.T;
        public Key Flare = Key.Digit4;
        public Key Flashbang = Key.Digit5;
        public Key Decoy = Key.Digit6;
        public Key NightVision = Key.N;

        public CrosshairShape CrosshairShape = CrosshairShape.Plus;
        public string CrosshairColorHex = "#34D399";
        public int CrosshairLength = 10;
        public int CrosshairThickness = 2;
        public int CrosshairGap = 5;
        public int CrosshairOpacity = 100;
        public bool CrosshairDot = true;
        public bool CrosshairDynamic = true;
        public bool FollowRecoil = false;

        private const string PrefKey = "TacticalArena_Settings_V1";

        public static GameSettingsData Load()
        {
            string raw = PlayerPrefs.GetString(PrefKey, "");
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    GameSettingsData loaded = JsonUtility.FromJson<GameSettingsData>(raw);
                    if (loaded != null) return loaded;
                }
                catch { }
            }
            return new GameSettingsData();
        }

        public void Save()
        {
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public Color GetCrosshairColor()
        {
            if (ColorUtility.TryParseHtmlString(CrosshairColorHex, out Color c))
            {
                c.a = CrosshairOpacity / 100f;
                return c;
            }
            return new Color(0.2f, 0.85f, 0.6f, CrosshairOpacity / 100f);
        }
    }
}
