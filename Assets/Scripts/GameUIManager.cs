using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace TacticalArena
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class GameUIManager : MonoBehaviour
    {
        public Action<BotDifficulty> OnStartBotMatch;
        public Action<string> OnHostLanMatch;
        public Action<string, string> OnJoinLanMatch;
        public Action OnResumeGame;
        public Action OnReturnToMainMenu;
        public Action OnQuitGame;

        private Font uiFont;
        private GameSettingsData settings;

        private GameObject menuOverlay;
        private GameObject resumeFromMenuBtn;
        private GameObject tabPlayPage, tabSettingsPage, tabAudioKeysPage;
        private GameObject hudRoot;
        private GameObject pausePanel;
        private GameObject scoreboardPanel;
        private GameObject bannerObj;
        private GameObject hitmarkerRoot;
        private readonly Image[] hitmarkerBars = new Image[4];
        private Text bannerTitle, bannerSub;
        private Text sbHeaderSub;
        private Text sbP1Name, sbP1K, sbP1D, sbP1A, sbP1Kd;
        private Text sbP2Name, sbP2K, sbP2D, sbP2A, sbP2Kd;

        private Text scoreP1Text, scoreP2Text, nameP1Text, nameP2Text, roundText, modeBadgeText;
        private Text hpText, stanceText, ammoText, weaponSubText, hitFeedbackText, lanStatusText;
        private Image damageVignette;
        private readonly Image[] slotBg = new Image[3];

        private InputField lanNameInput, lanIpInput;
        private BotDifficulty selectedDiff = BotDifficulty.Medium;
        private readonly Button[] diffButtons = new Button[3];

        // Crosshair UI elements (HUD + Preview)
        private CrosshairWidget hudCrosshair;
        private CrosshairWidget previewCrosshair;
        private Text chLenVal, chThkVal, chGapVal, chOpaVal, sensVal, volVal, wepVolVal, envVolVal, ambVolVal, crouchToggleText, chDotText, chDynText, bloodToggleText, hitmarkerToggleText, hitTextToggleText;

        // Keybind rebind state
        private string listeningKeyAction;
        private readonly Dictionary<string, Text> keyButtonTexts = new Dictionary<string, Text>();

        private float hitFeedbackTimer;
        private float damageFlashTimer;
        private readonly List<(GameObject go, float expire)> killfeedItems = new List<(GameObject, float)>();
        private Transform killfeedContainer;

        private class CrosshairWidget
        {
            public RectTransform Root;
            public Image Top, Bottom, Left, Right, Dot, Ring;
        }

        private static Sprite circleSprite;

        public void Initialize(GameSettingsData cfg)
        {
            settings = cfg;
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            EnsureEventSystem();
            EnsureCircleSprite();

            Canvas canvas = CreateCanvas();
            BuildHud(canvas.transform);
            BuildMenu(canvas.transform);
            ApplyCrosshairVisuals(0f);
            ProceduralAudio.Instance?.ApplyAudioSettings(settings);
            RefreshSettingsLabels();
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private static void EnsureCircleSprite()
        {
            if (circleSprite != null) return;
            int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = (r >= 0.78f && r <= 0.96f) ? 1f : 0f;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            circleSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f));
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
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;

            cGo.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        private void BuildHud(Transform root)
        {
            hudRoot = CreatePanel(root, "HUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            hudRoot.SetActive(false);

            // Damage vignette
            GameObject vigGo = CreatePanel(hudRoot.transform, "DamageVignette", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.08f, 0.08f, 0f));
            damageVignette = vigGo.GetComponent<Image>();
            damageVignette.raycastTarget = false;

            // Top Scoreboard
            GameObject topBar = CreatePanel(hudRoot.transform, "TopBar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-240, -76), new Vector2(240, -14), new Color(0.05f, 0.08f, 0.14f, 0.82f));
            nameP1Text = CreateText(topBar.transform, "SEN", 14, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.35f, 1), new Vector2(14, 0), new Vector2(0, 0), Color.white);
            scoreP1Text = CreateText(topBar.transform, "0", 28, TextAnchor.MiddleRight, new Vector2(0.20f, 0), new Vector2(0.38f, 1), Vector2.zero, Vector2.zero, new Color(0.22f, 0.74f, 0.97f));
            modeBadgeText = CreateText(topBar.transform, "BOT • ORTA", 11, TextAnchor.UpperCenter, new Vector2(0.38f, 0.45f), new Vector2(0.62f, 1), new Vector2(0, -6), Vector2.zero, new Color(0.98f, 0.75f, 0.14f));
            roundText = CreateText(topBar.transform, "ROUND 1", 15, TextAnchor.LowerCenter, new Vector2(0.38f, 0), new Vector2(0.62f, 0.6f), new Vector2(0, 6), Vector2.zero, Color.white);
            scoreP2Text = CreateText(topBar.transform, "0", 28, TextAnchor.MiddleLeft, new Vector2(0.62f, 0), new Vector2(0.80f, 1), Vector2.zero, Vector2.zero, new Color(0.97f, 0.44f, 0.44f));
            nameP2Text = CreateText(topBar.transform, "BOT", 14, TextAnchor.MiddleRight, new Vector2(0.65f, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-14, 0), Color.white);
            CreateText(hudRoot.transform, "[TAB] Skor Tablosu  •  [ESC] Menü", 11, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-160, -96), new Vector2(160, -78), new Color(0.75f, 0.82f, 0.90f, 0.72f));

            // Crosshair + X Hitmarker
            hudCrosshair = CreateCrosshairWidget(hudRoot.transform, Vector2.zero);
            BuildHitmarker(hudRoot.transform);

            hitFeedbackText = CreateText(hudRoot.transform, "", 16, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-160, -70), new Vector2(160, -36), Color.red);
            hitFeedbackText.fontStyle = FontStyle.Bold;

            // Killfeed
            GameObject kfGo = CreatePanel(hudRoot.transform, "Killfeed", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-340, -300), new Vector2(-16, -90), Color.clear);
            VerticalLayoutGroup vlg = kfGo.AddComponent<VerticalLayoutGroup>();
            vlg.childAlignment = TextAnchor.UpperRight;
            vlg.spacing = 6;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;
            killfeedContainer = kfGo.transform;

            // Center Round Banner
            bannerObj = CreatePanel(hudRoot.transform, "RoundBanner", new Vector2(0.5f, 0.65f), new Vector2(0.5f, 0.65f), new Vector2(-240, -52), new Vector2(240, 52), new Color(0.05f, 0.08f, 0.14f, 0.90f));
            bannerTitle = CreateText(bannerObj.transform, "KAFA VURUŞU!", 26, TextAnchor.MiddleCenter, new Vector2(0, 0.4f), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.98f, 0.75f, 0.14f));
            bannerSub = CreateText(bannerObj.transform, "Yeni round başlıyor...", 14, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0.45f), Vector2.zero, Vector2.zero, Color.white);
            bannerObj.SetActive(false);

            // Bottom Status / Weapons / Ammo
            GameObject statusBox = CreatePanel(hudRoot.transform, "StatusBox", new Vector2(0, 0), new Vector2(0, 0), new Vector2(22, 22), new Vector2(260, 102), new Color(0.05f, 0.08f, 0.14f, 0.82f));
            CreateText(statusBox.transform, "CAN", 12, TextAnchor.UpperLeft, new Vector2(0, 0.5f), new Vector2(0.35f, 1), new Vector2(14, -10), Vector2.zero, new Color(0.6f, 0.68f, 0.78f));
            hpText = CreateText(statusBox.transform, "100", 30, TextAnchor.MiddleLeft, new Vector2(0.28f, 0.38f), new Vector2(0.95f, 1), Vector2.zero, Vector2.zero, new Color(0.20f, 0.83f, 0.60f));
            stanceText = CreateText(statusBox.transform, "AYAKTA • KAFA 100 / GÖVDE 25 / AYAK 15", 11, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(14, 10), Vector2.zero, new Color(0.22f, 0.74f, 0.97f));

            string[] wNames = { "1 • AK-47", "2 • DESERT EAGLE", "3 • KARAMBİT" };
            for (int i = 0; i < 3; i++)
            {
                float xMin = 0.5f + (i - 1.5f) * 0.12f;
                GameObject s = CreatePanel(hudRoot.transform, "Slot_" + i, new Vector2(xMin, 0), new Vector2(xMin + 0.115f, 0), new Vector2(0, 22), new Vector2(0, 66), new Color(0.05f, 0.08f, 0.14f, 0.75f));
                slotBg[i] = s.GetComponent<Image>();
                CreateText(s.transform, wNames[i], 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white);
            }

            GameObject ammoBox = CreatePanel(hudRoot.transform, "AmmoBox", new Vector2(1, 0), new Vector2(1, 0), new Vector2(-240, 22), new Vector2(-22, 102), new Color(0.05f, 0.08f, 0.14f, 0.82f));
            ammoText = CreateText(ammoBox.transform, "30 / 30", 28, TextAnchor.UpperRight, new Vector2(0, 0.38f), new Vector2(1, 1), Vector2.zero, new Vector2(-14, -8), Color.white);
            weaponSubText = CreateText(ammoBox.transform, "TEK ATAR (KAFA)", 11, TextAnchor.LowerRight, new Vector2(0, 0), new Vector2(1, 0.45f), Vector2.zero, new Vector2(-14, 10), new Color(0.98f, 0.75f, 0.14f));

            // TAB Scoreboard Overlay (K / D / A)
            scoreboardPanel = CreatePanel(hudRoot.transform, "ScoreboardPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -125), new Vector2(330, 125), new Color(0.04f, 0.07f, 0.13f, 0.93f));
            GameObject sbHeader = CreatePanel(scoreboardPanel.transform, "SBHeader", new Vector2(0, 0.78f), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.07f, 0.12f, 0.21f, 0.96f));
            CreateText(sbHeader.transform, "SKOR TABLOSU (TAB)", 16, TextAnchor.MiddleLeft, new Vector2(0.04f, 0), new Vector2(0.55f, 1), Vector2.zero, Vector2.zero, new Color(0.22f, 0.74f, 0.97f)).fontStyle = FontStyle.Bold;
            sbHeaderSub = CreateText(sbHeader.transform, "ROUND 1", 12, TextAnchor.MiddleRight, new Vector2(0.55f, 0), new Vector2(0.96f, 1), Vector2.zero, Vector2.zero, new Color(0.98f, 0.75f, 0.14f));

            GameObject sbCols = CreatePanel(scoreboardPanel.transform, "SBCols", new Vector2(0.03f, 0.58f), new Vector2(0.97f, 0.74f), Vector2.zero, Vector2.zero, new Color(0.09f, 0.13f, 0.20f, 0.80f));
            CreateText(sbCols.transform, "OYUNCU", 12, TextAnchor.MiddleLeft, new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero, new Color(0.70f, 0.78f, 0.88f)).fontStyle = FontStyle.Bold;
            CreateText(sbCols.transform, "K", 12, TextAnchor.MiddleCenter, new Vector2(0.46f, 0), new Vector2(0.58f, 1), Vector2.zero, Vector2.zero, new Color(0.70f, 0.78f, 0.88f)).fontStyle = FontStyle.Bold;
            CreateText(sbCols.transform, "D", 12, TextAnchor.MiddleCenter, new Vector2(0.58f, 0), new Vector2(0.70f, 1), Vector2.zero, Vector2.zero, new Color(0.70f, 0.78f, 0.88f)).fontStyle = FontStyle.Bold;
            CreateText(sbCols.transform, "A", 12, TextAnchor.MiddleCenter, new Vector2(0.70f, 0), new Vector2(0.82f, 1), Vector2.zero, Vector2.zero, new Color(0.70f, 0.78f, 0.88f)).fontStyle = FontStyle.Bold;
            CreateText(sbCols.transform, "K/D", 12, TextAnchor.MiddleCenter, new Vector2(0.82f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero, new Color(0.70f, 0.78f, 0.88f)).fontStyle = FontStyle.Bold;

            GameObject sbRow1 = CreatePanel(scoreboardPanel.transform, "SBRow1", new Vector2(0.03f, 0.32f), new Vector2(0.97f, 0.54f), Vector2.zero, Vector2.zero, new Color(0.07f, 0.20f, 0.32f, 0.88f));
            sbP1Name = CreateText(sbRow1.transform, "SEN", 15, TextAnchor.MiddleLeft, new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero, new Color(0.40f, 0.85f, 1f));
            sbP1Name.fontStyle = FontStyle.Bold;
            sbP1K = CreateText(sbRow1.transform, "0", 15, TextAnchor.MiddleCenter, new Vector2(0.46f, 0), new Vector2(0.58f, 1), Vector2.zero, Vector2.zero, Color.white);
            sbP1D = CreateText(sbRow1.transform, "0", 15, TextAnchor.MiddleCenter, new Vector2(0.58f, 0), new Vector2(0.70f, 1), Vector2.zero, Vector2.zero, Color.white);
            sbP1A = CreateText(sbRow1.transform, "0", 15, TextAnchor.MiddleCenter, new Vector2(0.70f, 0), new Vector2(0.82f, 1), Vector2.zero, Vector2.zero, Color.white);
            sbP1Kd = CreateText(sbRow1.transform, "0.00", 14, TextAnchor.MiddleCenter, new Vector2(0.82f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero, new Color(0.20f, 0.83f, 0.60f));

            GameObject sbRow2 = CreatePanel(scoreboardPanel.transform, "SBRow2", new Vector2(0.03f, 0.06f), new Vector2(0.97f, 0.28f), Vector2.zero, Vector2.zero, new Color(0.28f, 0.10f, 0.14f, 0.88f));
            sbP2Name = CreateText(sbRow2.transform, "BOT", 15, TextAnchor.MiddleLeft, new Vector2(0.03f, 0), new Vector2(0.45f, 1), Vector2.zero, Vector2.zero, new Color(1f, 0.55f, 0.55f));
            sbP2Name.fontStyle = FontStyle.Bold;
            sbP2K = CreateText(sbRow2.transform, "0", 15, TextAnchor.MiddleCenter, new Vector2(0.46f, 0), new Vector2(0.58f, 1), Vector2.zero, Vector2.zero, Color.white);
            sbP2D = CreateText(sbRow2.transform, "0", 15, TextAnchor.MiddleCenter, new Vector2(0.58f, 0), new Vector2(0.70f, 1), Vector2.zero, Vector2.zero, Color.white);
            sbP2A = CreateText(sbRow2.transform, "0", 15, TextAnchor.MiddleCenter, new Vector2(0.70f, 0), new Vector2(0.82f, 1), Vector2.zero, Vector2.zero, Color.white);
            sbP2Kd = CreateText(sbRow2.transform, "0.00", 14, TextAnchor.MiddleCenter, new Vector2(0.82f, 0), new Vector2(0.98f, 1), Vector2.zero, Vector2.zero, new Color(0.98f, 0.75f, 0.14f));
            scoreboardPanel.SetActive(false);

            // Pause Overlay (on ESC)
            pausePanel = CreatePanel(hudRoot.transform, "PausePanel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.05f, 0.09f, 0.72f));
            GameObject pCard = CreatePanel(pausePanel.transform, "PauseCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-210, -165), new Vector2(210, 165), new Color(0.08f, 0.12f, 0.20f, 0.96f));
            CreateText(pCard.transform, "OYUN DURAKLATILDI", 22, TextAnchor.UpperCenter, new Vector2(0, 0.78f), new Vector2(1, 1), new Vector2(0, -16), Vector2.zero, new Color(0.22f, 0.74f, 0.97f));
            CreateButton(pCard.transform, "OYUNA DÖN", new Vector2(0.1f, 0.59f), new Vector2(0.9f, 0.75f), new Color(0.05f, 0.48f, 0.85f), () => { pausePanel.SetActive(false); OnResumeGame?.Invoke(); });
            CreateButton(pCard.transform, "NİŞANGAH & TUŞ AYARLARI", new Vector2(0.1f, 0.40f), new Vector2(0.9f, 0.56f), new Color(0.06f, 0.58f, 0.45f), () => { pausePanel.SetActive(false); ShowMenu(true, true); });
            CreateButton(pCard.transform, "ANA MENÜ", new Vector2(0.1f, 0.21f), new Vector2(0.9f, 0.37f), new Color(0.28f, 0.34f, 0.42f), () => { pausePanel.SetActive(false); OnReturnToMainMenu?.Invoke(); ShowMenu(false, false); });
            CreateButton(pCard.transform, "OYUNDAN ÇIK", new Vector2(0.1f, 0.04f), new Vector2(0.9f, 0.18f), new Color(0.68f, 0.16f, 0.16f), () => OnQuitGame?.Invoke());
            pausePanel.SetActive(false);
        }

        private void BuildHitmarker(Transform parent)
        {
            hitmarkerRoot = new GameObject("Hitmarker");
            hitmarkerRoot.transform.SetParent(parent, false);
            RectTransform rt = hitmarkerRoot.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;

            Vector2[] dirs =
            {
                new Vector2(1f, 1f), new Vector2(-1f, 1f),
                new Vector2(1f, -1f), new Vector2(-1f, -1f)
            };
            float[] angles = { 45f, -45f, -45f, 45f };
            for (int i = 0; i < 4; i++)
            {
                GameObject bar = new GameObject("HM_" + i);
                bar.transform.SetParent(hitmarkerRoot.transform, false);
                Image img = bar.AddComponent<Image>();
                img.raycastTarget = false;
                img.color = Color.white;
                img.rectTransform.anchoredPosition = dirs[i] * 8f;
                img.rectTransform.sizeDelta = new Vector2(9f, 2.2f);
                img.rectTransform.localRotation = Quaternion.Euler(0, 0, angles[i]);
                hitmarkerBars[i] = img;
            }
            hitmarkerRoot.SetActive(false);
        }

        private void BuildMenu(Transform root)
        {
            menuOverlay = CreatePanel(root, "MenuOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.10f, 0.94f));
            GameObject card = CreatePanel(menuOverlay.transform, "MenuCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500, -340), new Vector2(500, 340), new Color(0.08f, 0.12f, 0.19f, 0.98f));

            CreateText(card.transform, "TACTICAL ARENA — UNITY URP", 28, TextAnchor.UpperCenter, new Vector2(0, 0.88f), new Vector2(1, 1), new Vector2(0, -14), Vector2.zero, Color.white);
            resumeFromMenuBtn = CreateButton(card.transform, "MAÇA DÖN", new Vector2(0.04f, 0.90f), new Vector2(0.17f, 0.965f), new Color(0.05f, 0.48f, 0.85f), () => { ShowHud(); OnResumeGame?.Invoke(); }).gameObject;
            resumeFromMenuBtn.SetActive(false);
            CreateButton(card.transform, "OYUNDAN ÇIK", new Vector2(0.83f, 0.90f), new Vector2(0.96f, 0.965f), new Color(0.68f, 0.16f, 0.16f), () => OnQuitGame?.Invoke());
            CreateText(card.transform, "Kafa: 1 Mermi (100)  •  Gövde: 4 Mermi (25)  •  Ayak: 7 Mermi (15)  •  Turuncu Kutu: %25 Delme", 13, TextAnchor.UpperCenter, new Vector2(0, 0.82f), new Vector2(1, 0.90f), Vector2.zero, Vector2.zero, new Color(0.98f, 0.75f, 0.14f));

            // 3 Spacious Menu Tabs
            CreateButton(card.transform, "OYNA (BOT & LAN)", new Vector2(0.04f, 0.74f), new Vector2(0.34f, 0.81f), new Color(0.08f, 0.45f, 0.78f), () => SwitchMenuTab(0));
            CreateButton(card.transform, "NİŞANGAH & OYNANIŞ", new Vector2(0.35f, 0.74f), new Vector2(0.65f, 0.81f), new Color(0.07f, 0.56f, 0.48f), () => SwitchMenuTab(1));
            CreateButton(card.transform, "SES & TUŞ AYARLARI", new Vector2(0.66f, 0.74f), new Vector2(0.96f, 0.81f), new Color(0.45f, 0.30f, 0.72f), () => SwitchMenuTab(2));

            // TAB 1: PLAY
            tabPlayPage = CreatePanel(card.transform, "TabPlay", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.72f), Vector2.zero, Vector2.zero, Color.clear);

            // Bot panel
            GameObject botBox = CreatePanel(tabPlayPage.transform, "BotBox", new Vector2(0, 0), new Vector2(0.48f, 1), Vector2.zero, Vector2.zero, new Color(0.12f, 0.17f, 0.25f, 0.85f));
            CreateText(botBox.transform, "BOTLARA KARŞI OYNA", 18, TextAnchor.UpperLeft, new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.96f), Vector2.zero, Vector2.zero, Color.white);
            string[] dLabels = { "KOLAY — Yavaş tepki, düşük isabet", "ORTA — Siper alır, dengeli nişan", "ZOR — Eğilip kaçar, keskin atış" };
            BotDifficulty[] diffs = { BotDifficulty.Easy, BotDifficulty.Medium, BotDifficulty.Hard };
            for (int i = 0; i < 3; i++)
            {
                BotDifficulty d = diffs[i];
                int idx = i;
                diffButtons[i] = CreateButton(botBox.transform, dLabels[i], new Vector2(0.06f, 0.64f - i * 0.15f), new Vector2(0.94f, 0.77f - i * 0.15f), new Color(0.14f, 0.20f, 0.30f), () => SelectDiff(d, idx));
            }
            SelectDiff(BotDifficulty.Medium, 1);
            CreateButton(botBox.transform, "BOT MAÇINI BAŞLAT", new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.20f), new Color(0.02f, 0.52f, 0.88f), () => OnStartBotMatch?.Invoke(selectedDiff));

            // LAN panel
            GameObject lanBox = CreatePanel(tabPlayPage.transform, "LanBox", new Vector2(0.52f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.12f, 0.17f, 0.25f, 0.85f));
            CreateText(lanBox.transform, "AYNI LAN ÜZERİNDEN OYNA", 18, TextAnchor.UpperLeft, new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.96f), Vector2.zero, Vector2.zero, Color.white);
            CreateText(lanBox.transform, "Oyuncu Adı:", 12, TextAnchor.MiddleLeft, new Vector2(0.06f, 0.74f), new Vector2(0.4f, 0.82f), Vector2.zero, Vector2.zero, new Color(0.8f, 0.86f, 0.94f));
            lanNameInput = CreateInputField(lanBox.transform, "Oyuncu", new Vector2(0.06f, 0.64f), new Vector2(0.94f, 0.73f));

            List<string> ips = LanNetworkManager.GetLocalIPv4Addresses();
            string ipHint = ips.Count > 0 ? $"Bu PC LAN IP: {string.Join(", ", ips)} (Port {LanNetworkManager.DefaultPort})" : "LAN IP bulunamadı (127.0.0.1 ile test edebilirsin)";
            lanStatusText = CreateText(lanBox.transform, ipHint, 12, TextAnchor.MiddleLeft, new Vector2(0.06f, 0.48f), new Vector2(0.94f, 0.62f), Vector2.zero, Vector2.zero, new Color(0.20f, 0.83f, 0.60f));

            CreateButton(lanBox.transform, "LAN ODASI KUR (HOST)", new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.46f), new Color(0.04f, 0.58f, 0.48f), () => OnHostLanMatch?.Invoke(lanNameInput.text));
            CreateText(lanBox.transform, "Arkadaşının IP Adresi:", 12, TextAnchor.MiddleLeft, new Vector2(0.06f, 0.25f), new Vector2(0.94f, 0.32f), Vector2.zero, Vector2.zero, new Color(0.8f, 0.86f, 0.94f));
            lanIpInput = CreateInputField(lanBox.transform, "127.0.0.1", new Vector2(0.06f, 0.16f), new Vector2(0.94f, 0.25f));
            CreateButton(lanBox.transform, "LAN MAÇINA KATIL (JOIN)", new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.14f), new Color(0.15f, 0.45f, 0.82f), () => OnJoinLanMatch?.Invoke(lanIpInput.text, lanNameInput.text));

            // TAB 2: CROSSHAIR & GAMEPLAY
            tabSettingsPage = CreatePanel(card.transform, "TabSettings", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.72f), Vector2.zero, Vector2.zero, Color.clear);
            BuildSettingsTab(tabSettingsPage.transform);
            tabSettingsPage.SetActive(false);

            // TAB 3: AUDIO MIXER & KEYBINDS
            tabAudioKeysPage = CreatePanel(card.transform, "TabAudioKeys", new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.72f), Vector2.zero, Vector2.zero, Color.clear);
            BuildAudioKeysTab(tabAudioKeysPage.transform);
            tabAudioKeysPage.SetActive(false);
        }

        private void BuildSettingsTab(Transform parent)
        {
            // Left: Crosshair Visual Customizer
            GameObject chBox = CreatePanel(parent, "CrosshairBox", new Vector2(0, 0), new Vector2(0.48f, 1), Vector2.zero, Vector2.zero, new Color(0.12f, 0.17f, 0.25f, 0.85f));
            CreateText(chBox.transform, "NİŞANGAH GÖRSELİ", 16, TextAnchor.UpperLeft, new Vector2(0.05f, 0.89f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero, Color.white);

            GameObject previewStage = CreatePanel(chBox.transform, "PreviewStage", new Vector2(0.05f, 0.68f), new Vector2(0.95f, 0.88f), Vector2.zero, Vector2.zero, new Color(0.28f, 0.34f, 0.42f));
            previewCrosshair = CreateCrosshairWidget(previewStage.transform, Vector2.zero);

            CrosshairShape[] shapes = { CrosshairShape.Plus, CrosshairShape.TShape, CrosshairShape.Circle, CrosshairShape.CirclePlus, CrosshairShape.X, CrosshairShape.Dot };
            string[] sNames = { "+ Artı", "⊤ T", "◯ Halka", "⊕ Kafa", "✕ X", "• Nokta" };
            for (int i = 0; i < shapes.Length; i++)
            {
                CrosshairShape sh = shapes[i];
                float x0 = 0.05f + i * 0.15f;
                CreateButton(chBox.transform, sNames[i], new Vector2(x0, 0.58f), new Vector2(x0 + 0.14f, 0.66f), new Color(0.16f, 0.24f, 0.36f), () => { settings.CrosshairShape = sh; SaveAndApplySettings(); });
            }

            string[] colors = { "#34D399", "#38BDF8", "#EF4444", "#FACC15", "#FFFFFF", "#C084FC" };
            for (int i = 0; i < colors.Length; i++)
            {
                string hex = colors[i];
                ColorUtility.TryParseHtmlString(hex, out Color col);
                float x0 = 0.05f + i * 0.15f;
                CreateButton(chBox.transform, "", new Vector2(x0, 0.49f), new Vector2(x0 + 0.12f, 0.56f), col, () => { settings.CrosshairColorHex = hex; SaveAndApplySettings(); });
            }

            chLenVal = BuildStepperRow(chBox.transform, "Uzunluk", 0.40f, () => { settings.CrosshairLength = Mathf.Max(2, settings.CrosshairLength - 1); SaveAndApplySettings(); }, () => { settings.CrosshairLength = Mathf.Min(20, settings.CrosshairLength + 1); SaveAndApplySettings(); });
            chThkVal = BuildStepperRow(chBox.transform, "Kalınlık", 0.32f, () => { settings.CrosshairThickness = Mathf.Max(1, settings.CrosshairThickness - 1); SaveAndApplySettings(); }, () => { settings.CrosshairThickness = Mathf.Min(6, settings.CrosshairThickness + 1); SaveAndApplySettings(); });
            chGapVal = BuildStepperRow(chBox.transform, "Boşluk", 0.24f, () => { settings.CrosshairGap = Mathf.Max(0, settings.CrosshairGap - 1); SaveAndApplySettings(); }, () => { settings.CrosshairGap = Mathf.Min(14, settings.CrosshairGap + 1); SaveAndApplySettings(); });
            chOpaVal = BuildStepperRow(chBox.transform, "Opaklık %", 0.16f, () => { settings.CrosshairOpacity = Mathf.Max(25, settings.CrosshairOpacity - 10); SaveAndApplySettings(); }, () => { settings.CrosshairOpacity = Mathf.Min(100, settings.CrosshairOpacity + 10); SaveAndApplySettings(); });

            Button dotBtn = CreateButton(chBox.transform, "Merkez Nokta: AÇIK", new Vector2(0.05f, 0.04f), new Vector2(0.48f, 0.13f), new Color(0.16f, 0.24f, 0.36f), () => { settings.CrosshairDot = !settings.CrosshairDot; SaveAndApplySettings(); });
            chDotText = dotBtn.GetComponentInChildren<Text>();
            Button dynBtn = CreateButton(chBox.transform, "Dinamik Sekme: AÇIK", new Vector2(0.52f, 0.04f), new Vector2(0.95f, 0.13f), new Color(0.16f, 0.24f, 0.36f), () => { settings.CrosshairDynamic = !settings.CrosshairDynamic; SaveAndApplySettings(); });
            chDynText = dynBtn.GetComponentInChildren<Text>();

            // Right: Gameplay, Hit Feedback & Sensitivity
            GameObject gpBox = CreatePanel(parent, "GameplayBox", new Vector2(0.52f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.12f, 0.17f, 0.25f, 0.85f));
            CreateText(gpBox.transform, "OYNANIŞ & VURUŞ GÖSTERGELERİ", 16, TextAnchor.UpperLeft, new Vector2(0.05f, 0.89f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero, Color.white);

            sensVal = BuildStepperRow(gpBox.transform, "Fare Hassasiyeti", 0.76f, () => { settings.Sensitivity = Mathf.Max(0.2f, settings.Sensitivity - 0.1f); SaveAndApplySettings(); }, () => { settings.Sensitivity = Mathf.Min(2.5f, settings.Sensitivity + 0.1f); SaveAndApplySettings(); });

            Button hmBtn = CreateButton(gpBox.transform, "Nişangah Vuruş İşareti (X): AÇIK", new Vector2(0.05f, 0.61f), new Vector2(0.95f, 0.71f), new Color(0.16f, 0.24f, 0.36f), () => { settings.HitmarkerEnabled = !settings.HitmarkerEnabled; SaveAndApplySettings(); });
            hitmarkerToggleText = hmBtn.GetComponentInChildren<Text>();

            Button htBtn = CreateButton(gpBox.transform, "Hasar Yazısı (KAFA/GÖVDE): AÇIK", new Vector2(0.05f, 0.48f), new Vector2(0.95f, 0.58f), new Color(0.16f, 0.24f, 0.36f), () => { settings.HitTextEnabled = !settings.HitTextEnabled; SaveAndApplySettings(); });
            hitTextToggleText = htBtn.GetComponentInChildren<Text>();

            Button bloodBtn = CreateButton(gpBox.transform, "Kan Efekti: AÇIK", new Vector2(0.05f, 0.35f), new Vector2(0.95f, 0.45f), new Color(0.16f, 0.24f, 0.36f), () => { settings.BloodEffects = !settings.BloodEffects; SaveAndApplySettings(); });
            bloodToggleText = bloodBtn.GetComponentInChildren<Text>();

            Button ctBtn = CreateButton(gpBox.transform, "Eğilme Modu: BASILI TUT", new Vector2(0.05f, 0.22f), new Vector2(0.95f, 0.32f), new Color(0.16f, 0.24f, 0.36f), () => { settings.CrouchToggle = !settings.CrouchToggle; SaveAndApplySettings(); });
            crouchToggleText = ctBtn.GetComponentInChildren<Text>();

            CreateButton(gpBox.transform, "TÜM AYARLARI SIFIRLA", new Vector2(0.05f, 0.04f), new Vector2(0.95f, 0.14f), new Color(0.48f, 0.18f, 0.18f), ResetDefaultSettings);
        }

        private void BuildAudioKeysTab(Transform parent)
        {
            // Left: Full Audio Mixer
            GameObject audBox = CreatePanel(parent, "AudioBox", new Vector2(0, 0), new Vector2(0.48f, 1), Vector2.zero, Vector2.zero, new Color(0.12f, 0.17f, 0.25f, 0.85f));
            CreateText(audBox.transform, "SES MİKSERİ & EFEKT AYARLARI", 16, TextAnchor.UpperLeft, new Vector2(0.05f, 0.89f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero, Color.white);

            volVal = BuildStepperRow(audBox.transform, "Genel Ses", 0.76f, () => { settings.MasterVolume = Mathf.Max(0, settings.MasterVolume - 10); SaveAndApplySettings(); }, () => { settings.MasterVolume = Mathf.Min(100, settings.MasterVolume + 10); SaveAndApplySettings(); });
            wepVolVal = BuildStepperRow(audBox.transform, "Silah & Kovan", 0.63f, () => { settings.WeaponVolume = Mathf.Max(0, settings.WeaponVolume - 10); SaveAndApplySettings(); }, () => { settings.WeaponVolume = Mathf.Min(100, settings.WeaponVolume + 10); SaveAndApplySettings(); });
            envVolVal = BuildStepperRow(audBox.transform, "Çevre & Yüzey", 0.50f, () => { settings.EnvironmentVolume = Mathf.Max(0, settings.EnvironmentVolume - 10); SaveAndApplySettings(); }, () => { settings.EnvironmentVolume = Mathf.Min(100, settings.EnvironmentVolume + 10); SaveAndApplySettings(); });
            ambVolVal = BuildStepperRow(audBox.transform, "Rüzgar Ambiyansı", 0.37f, () => { settings.AmbienceVolume = Mathf.Max(0, settings.AmbienceVolume - 10); SaveAndApplySettings(); }, () => { settings.AmbienceVolume = Mathf.Min(100, settings.AmbienceVolume + 10); SaveAndApplySettings(); });

            CreateText(audBox.transform, "CANLI SES TESTİ:", 12, TextAnchor.MiddleLeft, new Vector2(0.05f, 0.26f), new Vector2(0.95f, 0.33f), Vector2.zero, Vector2.zero, new Color(0.98f, 0.75f, 0.14f));
            CreateButton(audBox.transform, "AK-47", new Vector2(0.05f, 0.15f), new Vector2(0.48f, 0.24f), new Color(0.16f, 0.26f, 0.38f), () => ProceduralAudio.Instance?.PlayWeaponShot(0));
            CreateButton(audBox.transform, "BOŞ TIK / KOVAN", new Vector2(0.52f, 0.15f), new Vector2(0.95f, 0.24f), new Color(0.16f, 0.26f, 0.38f), () => { ProceduralAudio.Instance?.PlayDryFire(); ProceduralAudio.Instance?.PlayShellDrop(); });
            CreateButton(audBox.transform, "TAHTA / DEMİR", new Vector2(0.05f, 0.04f), new Vector2(0.48f, 0.13f), new Color(0.16f, 0.26f, 0.38f), () => ProceduralAudio.Instance?.PlaySurfaceHit(SurfaceType.Metal));
            CreateButton(audBox.transform, "LASTİK / CAM", new Vector2(0.52f, 0.04f), new Vector2(0.95f, 0.13f), new Color(0.16f, 0.26f, 0.38f), () => ProceduralAudio.Instance?.PlayTireHiss());

            // Right: Keybinds
            GameObject kbBox = CreatePanel(parent, "KeybindBox", new Vector2(0.52f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero, new Color(0.12f, 0.17f, 0.25f, 0.85f));
            CreateText(kbBox.transform, "TUŞ ATAMALARI", 16, TextAnchor.UpperLeft, new Vector2(0.05f, 0.89f), new Vector2(0.95f, 0.97f), Vector2.zero, Vector2.zero, Color.white);

            (string id, string label)[] actions =
            {
                ("Forward", "İleri"), ("Backward", "Geri"), ("Left", "Sola"), ("Right", "Sağa"),
                ("SlowWalk", "Yavaş Yürü"), ("Crouch", "Eğil"), ("Jump", "Zıpla"), ("Reload", "Doldur"),
                ("Inspect", "Karambit Çevir"), ("Weapon1", "AK-47"), ("Weapon2", "Deagle"), ("Weapon3", "Karambit")
            };

            for (int i = 0; i < actions.Length; i++)
            {
                string actId = actions[i].id;
                int colIdx = i % 2;
                int rowIdx = i / 2;
                float x0 = 0.04f + colIdx * 0.48f;
                float y1 = 0.85f - rowIdx * 0.13f;
                CreateText(kbBox.transform, actions[i].label, 12, TextAnchor.MiddleLeft, new Vector2(x0, y1 - 0.10f), new Vector2(x0 + 0.24f, y1), Vector2.zero, Vector2.zero, new Color(0.85f, 0.90f, 0.95f));
                Button b = CreateButton(kbBox.transform, GetKeyForAction(actId).ToString(), new Vector2(x0 + 0.24f, y1 - 0.10f), new Vector2(x0 + 0.44f, y1), new Color(0.14f, 0.26f, 0.40f), () => StartKeyListen(actId));
                keyButtonTexts[actId] = b.GetComponentInChildren<Text>();
            }
        }

        private Text BuildStepperRow(Transform parent, string label, float y0, Action onMinus, Action onPlus)
        {
            CreateText(parent, label, 12, TextAnchor.MiddleLeft, new Vector2(0.05f, y0), new Vector2(0.45f, y0 + 0.07f), Vector2.zero, Vector2.zero, new Color(0.85f, 0.90f, 0.95f));
            CreateButton(parent, "-", new Vector2(0.46f, y0), new Vector2(0.58f, y0 + 0.07f), new Color(0.18f, 0.25f, 0.36f), onMinus);
            Text val = CreateText(parent, "0", 13, TextAnchor.MiddleCenter, new Vector2(0.58f, y0), new Vector2(0.82f, y0 + 0.07f), Vector2.zero, Vector2.zero, Color.white);
            CreateButton(parent, "+", new Vector2(0.82f, y0), new Vector2(0.95f, y0 + 0.07f), new Color(0.18f, 0.25f, 0.36f), onPlus);
            return val;
        }

        private void StartKeyListen(string actionId)
        {
            listeningKeyAction = actionId;
            if (keyButtonTexts.TryGetValue(actionId, out Text t)) t.text = "Tuşa bas...";
        }

        private void Update()
        {
            if (!string.IsNullOrEmpty(listeningKeyAction) && Keyboard.current != null)
            {
                foreach (var kc in Keyboard.current.allKeys)
                {
                    if (kc != null && kc.wasPressedThisFrame)
                    {
                        Key k = kc.keyCode;
                        if (k != Key.Escape && k != Key.None)
                        {
                            SetKeyForAction(listeningKeyAction, k);
                            settings.Save();
                        }
                        listeningKeyAction = null;
                        RefreshSettingsLabels();
                        break;
                    }
                }
            }

            if (hitFeedbackTimer > 0f)
            {
                hitFeedbackTimer -= Time.deltaTime;
                if (hitmarkerRoot != null)
                {
                    bool hmActive = settings != null && settings.HitmarkerEnabled && hitFeedbackTimer > 0.24f;
                    if (hitmarkerRoot.activeSelf != hmActive) hitmarkerRoot.SetActive(hmActive);
                }
                if (hitFeedbackTimer <= 0f && hitFeedbackText != null) hitFeedbackText.text = "";
            }

            if (damageFlashTimer > 0f && damageVignette != null)
            {
                damageFlashTimer -= Time.deltaTime;
                Color c = damageVignette.color;
                c.a = Mathf.Clamp01(damageFlashTimer / 0.25f) * 0.55f;
                damageVignette.color = c;
            }

            for (int i = killfeedItems.Count - 1; i >= 0; i--)
            {
                if (Time.time >= killfeedItems[i].expire)
                {
                    if (killfeedItems[i].go != null) Destroy(killfeedItems[i].go);
                    killfeedItems.RemoveAt(i);
                }
            }
        }

        private void SaveAndApplySettings()
        {
            settings.Save();
            ProceduralAudio.Instance?.ApplyAudioSettings(settings);
            ApplyCrosshairVisuals(0f);
            RefreshSettingsLabels();
        }

        private void ResetDefaultSettings()
        {
            GameSettingsData def = new GameSettingsData();
            settings.Sensitivity = def.Sensitivity;
            settings.CrouchToggle = def.CrouchToggle;
            settings.MasterVolume = def.MasterVolume;
            settings.WeaponVolume = def.WeaponVolume;
            settings.EnvironmentVolume = def.EnvironmentVolume;
            settings.AmbienceVolume = def.AmbienceVolume;
            settings.BloodEffects = def.BloodEffects;
            settings.HitmarkerEnabled = def.HitmarkerEnabled;
            settings.HitTextEnabled = def.HitTextEnabled;
            settings.Forward = def.Forward; settings.Backward = def.Backward; settings.Left = def.Left; settings.Right = def.Right;
            settings.SlowWalk = def.SlowWalk; settings.Crouch = def.Crouch; settings.Jump = def.Jump;
            settings.Reload = def.Reload; settings.Inspect = def.Inspect;
            settings.Weapon1 = def.Weapon1; settings.Weapon2 = def.Weapon2; settings.Weapon3 = def.Weapon3;
            settings.CrosshairShape = def.CrosshairShape; settings.CrosshairColorHex = def.CrosshairColorHex;
            settings.CrosshairLength = def.CrosshairLength; settings.CrosshairThickness = def.CrosshairThickness;
            settings.CrosshairGap = def.CrosshairGap; settings.CrosshairOpacity = def.CrosshairOpacity;
            settings.CrosshairDot = def.CrosshairDot; settings.CrosshairDynamic = def.CrosshairDynamic;
            SaveAndApplySettings();
        }

        private void RefreshSettingsLabels()
        {
            if (chLenVal != null) chLenVal.text = settings.CrosshairLength.ToString();
            if (chThkVal != null) chThkVal.text = settings.CrosshairThickness.ToString();
            if (chGapVal != null) chGapVal.text = settings.CrosshairGap.ToString();
            if (chOpaVal != null) chOpaVal.text = settings.CrosshairOpacity + "%";
            if (sensVal != null) sensVal.text = settings.Sensitivity.ToString("0.0");
            if (volVal != null) volVal.text = settings.MasterVolume + "%";
            if (wepVolVal != null) wepVolVal.text = settings.WeaponVolume + "%";
            if (envVolVal != null) envVolVal.text = settings.EnvironmentVolume + "%";
            if (ambVolVal != null) ambVolVal.text = settings.AmbienceVolume + "%";
            if (chDotText != null) chDotText.text = "Merkez Nokta: " + (settings.CrosshairDot ? "AÇIK" : "KAPALI");
            if (chDynText != null) chDynText.text = "Dinamik Sekme: " + (settings.CrosshairDynamic ? "AÇIK" : "KAPALI");
            if (bloodToggleText != null) bloodToggleText.text = "Kan Efekti: " + (settings.BloodEffects ? "AÇIK" : "KAPALI");
            if (hitmarkerToggleText != null) hitmarkerToggleText.text = "Nişangah Vuruş İşareti (X): " + (settings.HitmarkerEnabled ? "AÇIK" : "KAPALI");
            if (hitTextToggleText != null) hitTextToggleText.text = "Hasar Yazısı (KAFA/GÖVDE): " + (settings.HitTextEnabled ? "AÇIK" : "KAPALI");
            if (crouchToggleText != null) crouchToggleText.text = "Eğilme Modu: " + (settings.CrouchToggle ? "AÇ-KAPA" : "BASILI TUT");

            foreach (var kv in keyButtonTexts)
                kv.Value.text = GetKeyForAction(kv.Key).ToString();
        }

        public void ApplyCrosshairVisuals(float extraGap)
        {
            ApplyWidget(hudCrosshair, extraGap);
            ApplyWidget(previewCrosshair, 0f);
        }

        private void ApplyWidget(CrosshairWidget w, float extraGap)
        {
            if (w == null) return;
            Color col = settings.GetCrosshairColor();
            float len = settings.CrosshairLength;
            float thk = settings.CrosshairThickness;
            float gap = settings.CrosshairGap + (settings.CrosshairDynamic ? extraGap : 0f);

            bool showLines = settings.CrosshairShape != CrosshairShape.Dot && settings.CrosshairShape != CrosshairShape.Circle;
            bool showTop = showLines && settings.CrosshairShape != CrosshairShape.TShape;
            bool showRing = settings.CrosshairShape == CrosshairShape.Circle || settings.CrosshairShape == CrosshairShape.CirclePlus;
            bool showDot = settings.CrosshairDot || settings.CrosshairShape == CrosshairShape.Dot;

            w.Root.localRotation = settings.CrosshairShape == CrosshairShape.X ? Quaternion.Euler(0, 0, 45f) : Quaternion.identity;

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
            float dSize = Mathf.Max(2f, thk + (settings.CrosshairShape == CrosshairShape.Dot ? 2f : 1f));
            w.Dot.rectTransform.sizeDelta = new Vector2(dSize, dSize);
        }

        private CrosshairWidget CreateCrosshairWidget(Transform parent, Vector2 anchoredPos)
        {
            GameObject r = new GameObject("CrosshairWidget");
            r.transform.SetParent(parent, false);
            RectTransform rt = r.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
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
                Ring = MakeImg("Ring", circleSprite),
                Dot = MakeImg("Dot")
            };
        }

        public void ShowMenu(bool openSettingsTab, bool canResumeMatch = false)
        {
            menuOverlay.SetActive(true);
            hudRoot.SetActive(false);
            if (scoreboardPanel != null) scoreboardPanel.SetActive(false);
            if (resumeFromMenuBtn != null) resumeFromMenuBtn.SetActive(canResumeMatch);
            SwitchMenuTab(openSettingsTab ? 1 : 0);
        }

        public void ShowHud()
        {
            menuOverlay.SetActive(false);
            hudRoot.SetActive(true);
            pausePanel.SetActive(false);
            if (scoreboardPanel != null) scoreboardPanel.SetActive(false);
        }

        public void SetPaused(bool paused)
        {
            if (pausePanel != null) pausePanel.SetActive(paused);
            if (paused && scoreboardPanel != null) scoreboardPanel.SetActive(false);
        }

        public void SetScoreboardVisible(bool visible)
        {
            if (scoreboardPanel != null && scoreboardPanel.activeSelf != visible)
                scoreboardPanel.SetActive(visible);
        }

        public void UpdateScoreboard(string subHeader, string p1Name, int p1K, int p1D, int p1A, string p2Name, int p2K, int p2D, int p2A)
        {
            if (sbHeaderSub != null) sbHeaderSub.text = subHeader;
            if (sbP1Name != null) sbP1Name.text = p1Name;
            if (sbP1K != null) sbP1K.text = p1K.ToString();
            if (sbP1D != null) sbP1D.text = p1D.ToString();
            if (sbP1A != null) sbP1A.text = p1A.ToString();
            if (sbP1Kd != null) sbP1Kd.text = (p1D == 0 ? (float)p1K : (float)p1K / p1D).ToString("0.00");

            if (sbP2Name != null) sbP2Name.text = p2Name;
            if (sbP2K != null) sbP2K.text = p2K.ToString();
            if (sbP2D != null) sbP2D.text = p2D.ToString();
            if (sbP2A != null) sbP2A.text = p2A.ToString();
            if (sbP2Kd != null) sbP2Kd.text = (p2D == 0 ? (float)p2K : (float)p2K / p2D).ToString("0.00");
        }

        private void SwitchMenuTab(int tabIdx)
        {
            if (tabPlayPage != null) tabPlayPage.SetActive(tabIdx == 0);
            if (tabSettingsPage != null) tabSettingsPage.SetActive(tabIdx == 1);
            if (tabAudioKeysPage != null) tabAudioKeysPage.SetActive(tabIdx == 2);
        }

        private void SelectDiff(BotDifficulty d, int idx)
        {
            selectedDiff = d;
            for (int i = 0; i < 3; i++)
            {
                if (diffButtons[i] != null)
                    diffButtons[i].GetComponent<Image>().color = (i == idx) ? new Color(0.08f, 0.42f, 0.72f) : new Color(0.14f, 0.20f, 0.30f);
            }
        }

        public void UpdateMatchInfo(string p1Name, string p2Name, string badge, int s1, int s2, int round)
        {
            nameP1Text.text = p1Name;
            nameP2Text.text = p2Name;
            modeBadgeText.text = badge;
            scoreP1Text.text = s1.ToString();
            scoreP2Text.text = s2.ToString();
            roundText.text = "ROUND " + round;
        }

        public void UpdatePlayerHud(PlayerController player, WeaponSystem weapons)
        {
            int hp = Mathf.CeilToInt(player.Health);
            hpText.text = hp.ToString();
            hpText.color = hp <= 30 ? new Color(0.95f, 0.28f, 0.28f) : (hp <= 60 ? new Color(0.98f, 0.75f, 0.14f) : new Color(0.20f, 0.83f, 0.60f));

            string stance = player.IsCrouching ? "EĞİLİK" : (player.IsSlowWalking ? "YAVAŞ YÜRÜME" : (!player.IsGrounded ? "HAVADA" : "AYAKTA"));
            stanceText.text = stance + " • KAFA 100 / GÖVDE 25 / AYAK 15";

            for (int i = 0; i < 3; i++)
                slotBg[i].color = (weapons.ActiveWeapon == i) ? new Color(0.08f, 0.45f, 0.76f, 0.90f) : new Color(0.05f, 0.08f, 0.14f, 0.75f);

            if (weapons.ActiveWeapon == 2)
            {
                ammoText.text = "∞";
                ammoText.color = Color.white;
                weaponSubText.text = "SOL: 50  SAĞ: 100  •  F ÇEVİR";
            }
            else
            {
                int cur = weapons.Ammo[weapons.ActiveWeapon];
                int max = weapons.MagSizes[weapons.ActiveWeapon];
                ammoText.text = weapons.IsReloading ? "..." : $"{cur} / {max}";
                ammoText.color = (weapons.IsReloading || cur <= Mathf.Max(2, max / 5)) ? new Color(0.97f, 0.35f, 0.35f) : Color.white;
                weaponSubText.text = weapons.IsReloading ? "DOLDURULUYOR..." : "KAFA: 1  GÖVDE: 4  AYAK: 7";
            }

            float dynGap = (!player.IsGrounded ? 10f : (player.CurrentMoveSpeed > 0.2f ? (player.IsSlowWalking || player.IsCrouching ? 2f : 6f) : 0f)) + weapons.VisualRecoilPitch * 2.5f;
            ApplyCrosshairVisuals(dynGap);
        }

        public void ShowHitFeedback(HitZoneType zone, float dmg, bool wallbang)
        {
            if (settings == null || settings.HitTextEnabled)
            {
                string z = zone == HitZoneType.Head ? "KAFA" : (zone == HitZoneType.Legs ? "AYAK" : "GÖVDE");
                string wb = wallbang ? "KUTUDAN " : "";
                string dmgStr = Mathf.Approximately(dmg % 1f, 0f) ? ((int)dmg).ToString() : dmg.ToString("0.0");
                hitFeedbackText.text = $"{wb}{z} -{dmgStr}";
                Color feedbackCol = zone == HitZoneType.Head ? new Color(0.98f, 0.25f, 0.25f) : (zone == HitZoneType.Body ? new Color(0.98f, 0.85f, 0.25f) : new Color(0.98f, 0.55f, 0.20f));
                hitFeedbackText.color = feedbackCol;
            }
            else if (hitFeedbackText != null)
            {
                hitFeedbackText.text = "";
            }
            hitFeedbackTimer = 0.45f;

            if (hitmarkerRoot != null)
            {
                if (settings != null && settings.HitmarkerEnabled)
                {
                    Color hmCol = (zone == HitZoneType.Head || dmg >= 100f) ? new Color(1f, 0.22f, 0.22f) : Color.white;
                    for (int i = 0; i < hitmarkerBars.Length; i++)
                        if (hitmarkerBars[i] != null) hitmarkerBars[i].color = hmCol;
                    hitmarkerRoot.SetActive(true);
                }
                else
                {
                    hitmarkerRoot.SetActive(false);
                }
            }
        }

        public void TriggerDamageFlash() => damageFlashTimer = 0.25f;

        public void SetLanStatus(string msg)
        {
            if (lanStatusText != null) lanStatusText.text = msg;
        }

        public void AddKillfeed(string msg)
        {
            GameObject item = CreatePanel(killfeedContainer, "KF", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(320, 26), new Color(0.06f, 0.09f, 0.15f, 0.85f));
            CreateText(item.transform, msg, 12, TextAnchor.MiddleRight, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, 0), Color.white);
            killfeedItems.Add((item, Time.time + 4.0f));
        }

        public void ShowBanner(string title, string sub)
        {
            bannerTitle.text = title;
            bannerSub.text = sub;
            bannerObj.SetActive(true);
        }

        public void HideBanner() => bannerObj.SetActive(false);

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
            }
        }

        // --- UI FACTORY HELPERS ---
        private GameObject CreatePanel(Transform p, string n, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(p, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            Image img = go.AddComponent<Image>();
            img.color = col;
            img.raycastTarget = col.a > 0.01f;
            return go;
        }

        private Text CreateText(Transform p, string content, int size, TextAnchor align, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(p, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = oMin; rt.offsetMax = oMax;
            Text t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = content;
            t.fontSize = size;
            t.alignment = align;
            t.color = col;
            t.raycastTarget = false;
            return t;
        }

        private Button CreateButton(Transform p, string label, Vector2 aMin, Vector2 aMax, Color bg, Action onClick)
        {
            GameObject go = CreatePanel(p, "Btn", aMin, aMax, Vector2.zero, Vector2.zero, bg);
            Button btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            CreateText(go.transform, label, 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(4, 2), new Vector2(-4, -2), Color.white).fontStyle = FontStyle.Bold;
            return btn;
        }

        private InputField CreateInputField(Transform p, string initialText, Vector2 aMin, Vector2 aMax)
        {
            GameObject go = CreatePanel(p, "Input", aMin, aMax, Vector2.zero, Vector2.zero, new Color(0.05f, 0.08f, 0.14f, 0.95f));
            Text txt = CreateText(go.transform, initialText, 14, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-10, 0), Color.white);
            txt.supportRichText = false;
            InputField field = go.AddComponent<InputField>();
            field.textComponent = txt;
            field.text = initialText;
            return field;
        }
    }
}
