using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TacticalArena
{
    /// <summary>
    /// The whole interface. Split over several files:
    /// .Kit (colors, fonts, controls), .Menu (main menu, settings), .Hud (match, result, scoreboard, pause).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class GameUIManager : MonoBehaviour
    {
        public Action<BotDifficulty> OnStartBotMatch;
        public Action<string> OnHostLanMatch;
        public Action<string, string> OnJoinLanMatch;
        public Action OnResumeGame;
        public Action OnReturnToMainMenu;
        public Action OnQuitGame;

        // Saved crosshair sizes were made for a 1600 pixel wide canvas; this keeps them looking the same.
        private const float CrosshairScale = 1.2f;
        // How much larger the settings photo is than the same view in a match.
        private const float PreviewZoom = 1.39f;
        private static CultureInfo Turkish => CultureInfo.GetCultureInfo("tr-TR");

        private GameSettingsData settings;

        private class CrosshairWidget
        {
            public RectTransform Root;
            public Image Top, Bottom, Left, Right, Dot, Ring;
        }

        public void Initialize(GameSettingsData cfg)
        {
            settings = cfg;
            LoadKit();
            EnsureEventSystem();

            Canvas canvas = CreateCanvas();
            BuildHud(canvas.transform);
            BuildMenu(canvas.transform);
            ApplyCrosshairVisuals(0f);
            ProceduralAudio.Instance?.ApplyAudioSettings(settings);
        }

        public void ShowMenu()
        {
            hudRoot.SetActive(false);
            menuOverlay.SetActive(true);
            settingsPage.SetActive(false);
            mainPage.SetActive(true);
        }

        private void Update()
        {
            if (settings == null) return;
            bool wasListening = !string.IsNullOrEmpty(listeningKeyAction);
            ListenForKey();
            if (settingsDirty && (Mouse.current == null || !Mouse.current.leftButton.isPressed)) SaveSettingsIfDirty();
            if (!wasListening && !settingsFromMatch && settingsPage.activeInHierarchy && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                CloseSettings();
            UpdateHudEffects();
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private Canvas CreateCanvas()
        {
            GameObject cGo = new GameObject("GameUI_Canvas");
            cGo.transform.SetParent(transform, false);
            Canvas canvas = cGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = cGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // nothing is cut off on 4:3 or ultrawide

            cGo.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        // --- Crosshair --------------------------------------------------------------------------

        public void ApplyCrosshairVisuals(float extraGap)
        {
            float gap = settings.CrosshairGap;
            DrawCrosshair(hudCrosshair, settings.CrosshairShape, settings.GetCrosshairColor(), settings.CrosshairLength, settings.CrosshairThickness, gap + (settings.CrosshairDynamic ? extraGap : 0f), settings.CrosshairDot);
            DrawCrosshair(previewCrosshair, settings.CrosshairShape, settings.GetCrosshairColor(), settings.CrosshairLength, settings.CrosshairThickness, gap, settings.CrosshairDot);
        }

        private static void DrawCrosshair(CrosshairWidget w, CrosshairShape shape, Color col, float len, float thk, float gap, bool dot)
        {
            if (w == null) return;
            bool showLines = shape != CrosshairShape.Dot && shape != CrosshairShape.Circle;
            bool showTop = showLines && shape != CrosshairShape.TShape;
            bool showRing = shape == CrosshairShape.Circle || shape == CrosshairShape.CirclePlus;
            bool showDot = dot || shape == CrosshairShape.Dot;

            w.Root.localRotation = shape == CrosshairShape.X ? Quaternion.Euler(0, 0, 45f) : Quaternion.identity;

            void SetBar(Image img, bool active, Vector2 pos, Vector2 size)
            {
                img.gameObject.SetActive(active);
                img.color = col;
                img.rectTransform.anchoredPosition = pos;
                img.rectTransform.sizeDelta = size;
            }

            SetBar(w.Top, showTop, new Vector2(0, gap + len * 0.5f), new Vector2(thk, len));
            SetBar(w.Bottom, showLines, new Vector2(0, -(gap + len * 0.5f)), new Vector2(thk, len));
            SetBar(w.Left, showLines, new Vector2(-(gap + len * 0.5f), 0), new Vector2(len, thk));
            SetBar(w.Right, showLines, new Vector2(gap + len * 0.5f, 0), new Vector2(len, thk));

            w.Ring.gameObject.SetActive(showRing);
            w.Ring.color = col;
            float rSize = Mathf.Max(16f, (len + gap) * 2.1f);
            w.Ring.rectTransform.sizeDelta = new Vector2(rSize, rSize);

            w.Dot.gameObject.SetActive(showDot);
            w.Dot.color = col;
            float dSize = Mathf.Max(2f, thk + (shape == CrosshairShape.Dot ? 2f : 1f));
            w.Dot.rectTransform.sizeDelta = new Vector2(dSize, dSize);
        }

        private CrosshairWidget CreateCrosshairWidget(Transform parent)
        {
            GameObject r = new GameObject("CrosshairWidget");
            r.transform.SetParent(parent, false);
            RectTransform rt = r.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            Image MakeImg(string n, Sprite spr = null)
            {
                GameObject g = new GameObject(n);
                g.transform.SetParent(r.transform, false);
                Image img = g.AddComponent<Image>();
                img.raycastTarget = false;
                if (spr != null) img.sprite = spr;
                return img;
            }

            return new CrosshairWidget
            {
                Root = rt,
                Top = MakeImg("Top"),
                Bottom = MakeImg("Bottom"),
                Left = MakeImg("Left"),
                Right = MakeImg("Right"),
                Ring = MakeImg("Ring", ringSprite),
                Dot = MakeImg("Dot")
            };
        }

        // --- Key bindings -----------------------------------------------------------------------

        private Key GetKeyForAction(string id)
        {
            switch (id)
            {
                case "Forward": return settings.Forward;
                case "Backward": return settings.Backward;
                case "Left": return settings.Left;
                case "Right": return settings.Right;
                case "SlowWalk": return settings.SlowWalk;
                case "Crouch": return settings.Crouch;
                case "Jump": return settings.Jump;
                case "Reload": return settings.Reload;
                case "Inspect": return settings.Inspect;
                case "Weapon1": return settings.Weapon1;
                case "Weapon2": return settings.Weapon2;
                case "Weapon3": return settings.Weapon3;
                case "Flashlight": return settings.Flashlight;
                case "Flare": return settings.Flare;
                case "Flashbang": return settings.Flashbang;
                case "Decoy": return settings.Decoy;
                case "NightVision": return settings.NightVision;
                default: return Key.None;
            }
        }

        private void SetKeyForAction(string id, Key k)
        {
            switch (id)
            {
                case "Forward": settings.Forward = k; break;
                case "Backward": settings.Backward = k; break;
                case "Left": settings.Left = k; break;
                case "Right": settings.Right = k; break;
                case "SlowWalk": settings.SlowWalk = k; break;
                case "Crouch": settings.Crouch = k; break;
                case "Jump": settings.Jump = k; break;
                case "Reload": settings.Reload = k; break;
                case "Inspect": settings.Inspect = k; break;
                case "Weapon1": settings.Weapon1 = k; break;
                case "Weapon2": settings.Weapon2 = k; break;
                case "Weapon3": settings.Weapon3 = k; break;
                case "Flashlight": settings.Flashlight = k; break;
                case "Flare": settings.Flare = k; break;
                case "Flashbang": settings.Flashbang = k; break;
                case "Decoy": settings.Decoy = k; break;
                case "NightVision": settings.NightVision = k; break;
            }
        }
    }
}
