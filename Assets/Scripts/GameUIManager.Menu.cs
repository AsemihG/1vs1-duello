using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TacticalArena
{
    /// <summary>Main menu (you against your opponent) and the settings pages.</summary>
    public partial class GameUIManager
    {
        private GameObject menuOverlay, mainPage, settingsPage;
        private GameObject botPanel, friendPanel;
        private Text botHead, friendHead, hostStatus, joinStatus;
        private InputField nameInput, ipInput;
        private BotDifficulty selectedDiff = BotDifficulty.Medium;
        private readonly Button[] diffButtons = new Button[3];
        private readonly Text[] diffNames = new Text[3], diffNotes = new Text[3];

        private static readonly string[] TabNames = { "Nişangâh", "Oynanış", "Ses", "Tuşlar" };
        private readonly GameObject[] tabPages = new GameObject[4];
        private readonly Button[] tabButtons = new Button[4];
        private readonly Text[] tabLabels = new Text[4];
        private int activeTab;
        private bool settingsFromMatch, settingsDirty;
        private CrosshairWidget previewCrosshair;

        private readonly List<Action> settingViews = new List<Action>();
        private readonly Dictionary<string, (Button button, Text label)> keyButtons = new Dictionary<string, (Button, Text)>();
        private string listeningKeyAction;

        private void BuildMenu(Transform root)
        {
            RectTransform menu = Fill(root, "Menu");
            Paint(menu, Ink, true);
            menuOverlay = menu.gameObject;
            BuildMainPage(Fill(menu, "MainPage"));
            BuildSettingsPage(Fill(menu, "SettingsPage"));
            ShowOpponentTab(false);
            SelectDiff(BotDifficulty.Medium);
            settingsPage.SetActive(false);
        }

        // --- Main page --------------------------------------------------------------------------

        private void BuildMainPage(RectTransform page)
        {
            mainPage = page.gameObject;
            RectTransform you = Stretch(page, "You", Vector2.zero, new Vector2(0.5f, 1f));
            Paint(you, Blue);
            Cover(you, "UI/MenuHero");
            Picture(Stretch(you, "FadeBottom", BottomLeft, BottomRight, 0, 0, 0, -460), fadeTexture, Blue);
            RectTransform fadeTop = Stretch(you, "FadeTop", TopLeft, TopRight, 0, -170, 0, 0);
            Picture(fadeTop, fadeTexture, Blue).uvRect = new Rect(0, 1, 1, -1);

            ShrinkToFit(Heading(At(you, "Title", TopLeft, 70, 40, 236, 60), "Gölge Düellosu", 36));
            RectTransform nav = At(you, "NavSettings", TopLeft, 320, 40, 110, 60);
            TextButton(Body(Fill(nav, "Label"), "Ayarlar", 24, TextAnchor.MiddleCenter), () => OpenSettings(false));
            RectTransform quit = At(you, "NavQuit", TopLeft, 440, 40, 90, 60);
            TextButton(Body(Fill(quit, "Label"), "Çıkış", 24, TextAnchor.MiddleCenter), () => OnQuitGame?.Invoke());

            Body(At(you, "NameLabel", BottomLeft, 70, 222, 500, 32), "Adın, değiştirmek için tıkla", 22);
            nameInput = Field(At(you, "NameInput", BottomLeft, 58, 56, 780, 164), displayFont, 116, settings.PlayerName, Color.white, Clear, new Color(0f, 0f, 0f, 0.18f));
            nameInput.characterLimit = 12;
            nameInput.onEndEdit.AddListener(v =>
            {
                settings.PlayerName = string.IsNullOrWhiteSpace(v) ? GameSettingsData.DefaultPlayerName : v.Trim();
                nameInput.SetTextWithoutNotify(settings.PlayerName);
                settings.Save();
            });

            RectTransform rival = Stretch(page, "Rival", new Vector2(0.5f, 0f), Vector2.one);
            Paint(rival, Red);
            RectTransform col = Stretch(rival, "Column", Vector2.zero, Vector2.one, 90, 0, 90, 0);
            Body(At(col, "Hint", TopLeft, 0, 108, 400, 32), "Rakibini seç", 22);
            RectTransform botTab = At(col, "TabBot", TopLeft, 0, 140, 160, 150);
            TextButton(botHead = Heading(Fill(botTab, "Label"), "Bot", 104), () => ShowOpponentTab(false));
            RectTransform friendTab = At(col, "TabFriend", TopLeft, 196, 140, 380, 150);
            TextButton(friendHead = Heading(Fill(friendTab, "Label"), "Arkadaş", 104), () => ShowOpponentTab(true));

            BuildBotPanel(Stretch(col, "BotPanel", Vector2.zero, Vector2.one, 0, 0, 0, 312));
            BuildFriendPanel(Stretch(col, "FriendPanel", Vector2.zero, Vector2.one, 0, 0, 0, 312));

            RectTransform badge = At(page, "Badge", BottomCenter, 0, 0, 150, 150);
            Paint(badge, Ink);
            Heading(Fill(badge, "Label"), "1v1", 72, TextAnchor.MiddleCenter);
        }

        private void BuildBotPanel(RectTransform p)
        {
            botPanel = p.gameObject;
            string[] names = { "Kolay", "Orta", "Zor" };
            string[] notes = { "Yavaş tepki, düşük isabet", "Siper alır, dengeli nişan", "Eğilip kaçar, keskin atış" };
            for (int i = 0; i < 3; i++)
            {
                BotDifficulty d = (BotDifficulty)i;
                RectTransform row = Row(p, "Diff" + i, i * 98, 98);
                Line(row);
                RectTransform hit = Stretch(row, "Button", Vector2.zero, Vector2.one, -28, 0, -28, 0);
                diffButtons[i] = Clickable(Paint(hit, Color.white), Clear, Rule, () => SelectDiff(d));
                diffNames[i] = Heading(At(hit, "Name", new Vector2(0, 0.5f), 28, 0, 170, 80), names[i], 46);
                diffNotes[i] = Body(At(hit, "Note", new Vector2(0, 0.5f), 224, 0, 520, 60), notes[i], 24);
            }
            SolidButton(Stretch(p, "Start", BottomLeft, BottomRight, 0, 190, 0, -306), "Düelloya başla", 56, true, () => OnStartBotMatch?.Invoke(selectedDiff));
        }

        private void BuildFriendPanel(RectTransform p)
        {
            friendPanel = p.gameObject;
            List<string> ips = LanNetworkManager.GetLocalIPv4Addresses().Distinct().OrderBy(LanRank).ToList();
            string best = ips.Count > 0 ? ips[0] : "127.0.0.1";

            RectTransform host = Row(p, "Host", 0, 330);
            Line(host);
            Heading(At(host, "Head", TopLeft, 0, 20, 500, 62), "Oda kur", 46);
            Body(At(host, "Note", TopLeft, 0, 86, 780, 34), "Arkadaşına bu adresi söyle. İkiniz de aynı ağda olmalısınız.", 23);
            RectTransform ipBox = Stretch(host, "IpBox", TopLeft, TopRight, 0, -202, 170, 132);
            Paint(ipBox, Well);
            Heading(Stretch(ipBox, "Ip", Vector2.zero, Vector2.one, 20, 0, 20, 0), best, 40);
            RectTransform copy = At(host, "Copy", TopRight, 0, 132, 150, 70);
            Text copyLabel = Body(Fill(copy, "Label"), "Kopyala", 23, TextAnchor.MiddleCenter);
            TextButton(copyLabel, () => { GUIUtility.systemCopyBuffer = best; copyLabel.text = "Kopyalandı"; });
            SolidButton(Stretch(host, "Open", TopLeft, TopRight, 0, -296, 0, 216), "Odayı aç", 40, true, () => OnHostLanMatch?.Invoke(settings.PlayerName));
            hostStatus = Body(Stretch(host, "Status", TopLeft, TopRight, 0, -334, 0, 302), ips.Count > 1 ? "Bağlanamazsa diğer adresler: " + string.Join(", ", ips.Skip(1)) : "", 20);
            ShrinkToFit(hostStatus);

            RectTransform join = Row(p, "Join", 352, 300);
            Line(join);
            Heading(At(join, "Head", TopLeft, 0, 20, 500, 62), "Odaya katıl", 46);
            Body(At(join, "Note", TopLeft, 0, 86, 780, 34), "Arkadaşının söylediği adresi yaz.", 23);
            ipInput = Field(Stretch(join, "IpInput", TopLeft, TopRight, 0, -202, 226, 132), displayFont, 40, "127.0.0.1", Ink, Color.white, PaperHover);
            ipInput.characterLimit = 45;
            SolidButton(At(join, "JoinButton", TopRight, 0, 132, 210, 70), "Katıl", 40, true, () =>
            {
                joinStatus.text = "";
                OnJoinLanMatch?.Invoke(ipInput.text.Trim(), settings.PlayerName);
            });
            joinStatus = ShrinkToFit(Body(Stretch(join, "Status", TopLeft, TopRight, 0, -252, 0, 214), "", 22));
        }

        /// <summary>Home routers first; virtual machine and VPN adapters last.</summary>
        private static int LanRank(string ip)
        {
            if (ip.StartsWith("192.168.56.")) return 3;
            if (ip.StartsWith("192.168.")) return 0;
            return ip.StartsWith("10.") ? 1 : 2;
        }

        private InputField Field(RectTransform rt, Font font, int size, string text, Color ink, Color bg, Color hover)
        {
            Image img = Paint(rt, Color.white, true);
            RectTransform area = Stretch(rt, "Area", Vector2.zero, Vector2.one, 12, 0, 12, 0);
            area.gameObject.AddComponent<RectMask2D>();
            Text t = Label(Fill(area, "Text"), font, text, size, TextAnchor.MiddleLeft, ink);
            InputField f = rt.gameObject.AddComponent<InputField>();
            f.targetGraphic = img;
            f.navigation = new Navigation { mode = Navigation.Mode.None };
            Tint(f, bg, hover);
            f.textComponent = t;
            f.customCaretColor = true;
            f.caretColor = ink;
            f.caretWidth = 3;
            f.selectionColor = new Color(0.45f, 0.65f, 0.9f, 0.6f);
            f.text = text;
            return f;
        }

        private void ShowOpponentTab(bool friend)
        {
            botPanel.SetActive(!friend);
            friendPanel.SetActive(friend);
            Color off = new Color(1f, 1f, 1f, 0.45f), over = new Color(1f, 1f, 1f, 0.8f);
            Tint(botHead.GetComponent<Button>(), friend ? off : Color.white, friend ? over : Color.white);
            Tint(friendHead.GetComponent<Button>(), friend ? Color.white : off, friend ? Color.white : over);
        }

        private void SelectDiff(BotDifficulty d)
        {
            selectedDiff = d;
            for (int i = 0; i < 3; i++)
            {
                bool on = i == (int)d;
                Tint(diffButtons[i], on ? Color.white : Clear, on ? Color.white : Rule);
                diffNames[i].color = diffNotes[i].color = on ? Ink : Color.white;
            }
        }

        // --- Settings ---------------------------------------------------------------------------

        private void BuildSettingsPage(RectTransform page)
        {
            settingsPage = page.gameObject;
            RectTransform preview = Stretch(page, "Preview", new Vector2(0.5f, 0f), Vector2.one);
            Cover(preview, "UI/SettingsPreview");
            previewCrosshair = CreateCrosshairWidget(preview);
            // The photo is enlarged; the crosshair grows with it so that it covers the soldier as in a match.
            previewCrosshair.Root.localScale = Vector3.one * (CrosshairScale * PreviewZoom);

            RectTransform side = Stretch(page, "Side", Vector2.zero, new Vector2(0.5f, 1f));
            Paint(side, Blue, true);
            RectTransform col = Stretch(side, "Column", Vector2.zero, Vector2.one, 70, 0, 70, 0);
            Heading(At(col, "Title", TopLeft, 0, 44, 600, 120), "Ayarlar", 92);

            float[] widths = { 150, 138, 82, 112 };
            float x = 0;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                RectTransform tab = At(col, "Tab" + i, TopLeft, x, 180, widths[i], 48);
                tabButtons[i] = Clickable(Paint(tab, Color.white), Clear, Rule, () => ShowTab(idx));
                tabLabels[i] = Body(Fill(tab, "Label"), TabNames[i], 25, TextAnchor.MiddleCenter);
                x += widths[i] + 8;
                RectTransform body = Stretch(col, "Page" + i, Vector2.zero, Vector2.one, 0, 0, 0, 256);
                tabPages[i] = body.gameObject;
            }
            BuildCrosshairTab(tabPages[0].transform);
            BuildGameplayTab(tabPages[1].transform);
            BuildAudioTab(tabPages[2].transform);
            BuildKeysTab(tabPages[3].transform);

            SolidButton(At(col, "Done", TopLeft, 0, 954, 280, 84), "Tamam", 40, false, CloseSettings);
            RectTransform reset = At(col, "Reset", TopLeft, 300, 954, 230, 84);
            TextButton(Body(Fill(reset, "Label"), "Varsayılana dön", 23, TextAnchor.MiddleCenter), () => ResetTab(activeTab));
        }

        private RectTransform SettingRow(Transform page, string label, ref float y, float height = 68, string note = null)
        {
            RectTransform row = Row(page, label, y, height);
            y += height;
            Line(row);
            Body(At(row, "Label", new Vector2(0, 0.5f), 0, note == null ? 0 : 14, 400, 34), label, 23);
            if (note != null) Body(At(row, "Note", new Vector2(0, 0.5f), 0, -18, 560, 28), note, 19).color = new Color(1f, 1f, 1f, 0.85f);
            return row;
        }

        private void SliderRow(Transform page, string label, ref float y, float min, float max, bool whole, Func<float> get, Action<float> set, Func<float, string> show, Action listen = null, float height = 68)
        {
            RectTransform row = SettingRow(page, label, ref y, height);
            Text val = Body(At(row, "Value", new Vector2(1, 0.5f), 0, 0, 80, 40), "", 23, TextAnchor.MiddleRight);
            Slider s = SliderControl(row, min, max, whole, 100, v => { set(v); val.text = show(v); SettingChanged(); });
            if (listen != null)
            {
                RectTransform b = At(row, "Listen", new Vector2(1, 0.5f), 406, 0, 90, 48);
                TextButton(Body(Fill(b, "Label"), "Dinle", 23, TextAnchor.MiddleCenter), listen);
            }
            settingViews.Add(() => { s.SetValueWithoutNotify(get()); val.text = show(get()); });
        }

        private void SwitchRow(Transform page, string label, ref float y, Func<bool> get, Action<bool> set, string note = null)
        {
            RectTransform row = SettingRow(page, label, ref y, note == null ? 68 : 92, note);
            RectTransform rt = At(row, "Switch", new Vector2(1, 0.5f), 0, 0, 84, 40);
            Button b = Clickable(Paint(rt, Color.white), Well, Well, () => { set(!get()); SettingChanged(); RefreshSettings(); });
            RectTransform knob = At(rt, "Knob", new Vector2(0, 0.5f), 5, 0, 34, 30);
            Image k = Paint(knob, Color.white);
            settingViews.Add(() =>
            {
                bool on = get();
                Tint(b, on ? Color.white : Well, on ? PaperHover : new Color(0, 0, 0, 0.42f));
                knob.anchoredPosition = new Vector2(on ? 45 : 5, 0);
                k.color = on ? Blue : new Color(1f, 1f, 1f, 0.6f);
            });
        }

        private void BuildCrosshairTab(Transform p)
        {
            float y = 0;
            RectTransform shapes = SettingRow(p, "Şekil", ref y);
            for (int i = 0; i < 6; i++)
            {
                CrosshairShape shape = (CrosshairShape)i;
                RectTransform b = At(shapes, "Shape" + i, new Vector2(1, 0.5f), (5 - i) * 68, 0, 60, 48);
                Button btn = Clickable(Paint(b, Color.white), Well, Well, () => { settings.CrosshairShape = shape; SettingChanged(); RefreshSettings(); });
                CrosshairWidget mini = CreateCrosshairWidget(b);
                settingViews.Add(() =>
                {
                    bool on = settings.CrosshairShape == shape;
                    Tint(btn, on ? Color.white : Well, on ? Color.white : new Color(0, 0, 0, 0.42f));
                    DrawCrosshair(mini, shape, on ? Ink : Color.white, 8, 2.5f, 3, false);
                });
            }

            RectTransform colors = SettingRow(p, "Renk", ref y);
            string[] hexes = { "#34D399", "#38BDF8", "#EF4444", "#FACC15", "#FFFFFF", "#C084FC" };
            for (int i = 0; i < hexes.Length; i++)
            {
                string hex = hexes[i];
                ColorUtility.TryParseHtmlString(hex, out Color c);
                RectTransform b = At(colors, "Color" + i, new Vector2(1, 0.5f), (5 - i) * 68, 0, 60, 40);
                Clickable(Paint(b, Color.white), Ink, Ink, () => { settings.CrosshairColorHex = hex; SettingChanged(); RefreshSettings(); });
                RectTransform fill = Fill(b, "Fill");
                Paint(fill, c);
                settingViews.Add(() =>
                {
                    float inset = string.Equals(settings.CrosshairColorHex, hex, StringComparison.OrdinalIgnoreCase) ? 5 : 0;
                    fill.offsetMin = Vector2.one * inset; fill.offsetMax = -Vector2.one * inset;
                });
            }

            SliderRow(p, "Uzunluk", ref y, 2, 20, true, () => settings.CrosshairLength, v => settings.CrosshairLength = (int)v, v => v.ToString("0"));
            SliderRow(p, "Kalınlık", ref y, 1, 6, true, () => settings.CrosshairThickness, v => settings.CrosshairThickness = (int)v, v => v.ToString("0"));
            SliderRow(p, "Boşluk", ref y, 0, 14, true, () => settings.CrosshairGap, v => settings.CrosshairGap = (int)v, v => v.ToString("0"));
            SliderRow(p, "Opaklık", ref y, 25, 100, true, () => settings.CrosshairOpacity, v => settings.CrosshairOpacity = (int)v, Percent);
            SwitchRow(p, "Merkez nokta", ref y, () => settings.CrosshairDot, v => settings.CrosshairDot = v);
            SwitchRow(p, "Hareket ederken açılsın", ref y, () => settings.CrosshairDynamic, v => settings.CrosshairDynamic = v);
            SwitchRow(p, "Geri tepmeyi takip et", ref y, () => settings.FollowRecoil, v => settings.FollowRecoil = v);
        }

        private void BuildGameplayTab(Transform p)
        {
            float y = 0;
            SliderRow(p, "Fare hassasiyeti", ref y, 2, 25, true, () => Mathf.Round(settings.Sensitivity * 10f), v => settings.Sensitivity = v / 10f, v => (v / 10f).ToString("0.0", Turkish));
            SwitchRow(p, "Vuruş işareti", ref y, () => settings.HitmarkerEnabled, v => settings.HitmarkerEnabled = v, "İsabet edince nişangâhta çarpı görünür");
            SwitchRow(p, "Hasar yazısı", ref y, () => settings.HitTextEnabled, v => settings.HitTextEnabled = v, "Vurduğun bölge ve hasar");
            SwitchRow(p, "Kan efekti", ref y, () => settings.BloodEffects, v => settings.BloodEffects = v);
            SwitchRow(p, "Gece (Gölge Düellosu)", ref y, () => settings.NightMode, v => settings.NightMode = v, "Kapalıysa arena gündüz. LAN'da odayı kuranın seçimi geçerli");

            RectTransform row = SettingRow(p, "Eğilme tuşu", ref y);
            for (int i = 0; i < 2; i++)
            {
                bool toggle = i == 1;
                RectTransform b = At(row, "Crouch" + i, new Vector2(1, 0.5f), toggle ? 0 : 140, 0, 140, 46);
                Button btn = Clickable(Paint(b, Color.white), Well, Well, () => { settings.CrouchToggle = toggle; SettingChanged(); RefreshSettings(); });
                Text t = Body(Fill(b, "Label"), toggle ? "Aç / kapat" : "Basılı tut", 22, TextAnchor.MiddleCenter);
                settingViews.Add(() =>
                {
                    bool on = settings.CrouchToggle == toggle;
                    Tint(btn, on ? Color.white : Well, on ? Color.white : new Color(0, 0, 0, 0.42f));
                    t.color = on ? Ink : Color.white;
                });
            }
        }

        private void BuildAudioTab(Transform p)
        {
            float y = 0;
            SliderRow(p, "Genel ses", ref y, 0, 100, true, () => settings.MasterVolume, v => settings.MasterVolume = (int)v, Percent, null, 80);
            SliderRow(p, "Silahlar", ref y, 0, 100, true, () => settings.WeaponVolume, v => settings.WeaponVolume = (int)v, Percent, () => ProceduralAudio.Instance?.PlayWeaponShot(0), 80);
            SliderRow(p, "Çevre ve yüzeyler", ref y, 0, 100, true, () => settings.EnvironmentVolume, v => settings.EnvironmentVolume = (int)v, Percent, () => ProceduralAudio.Instance?.PlaySurfaceHit(SurfaceType.Metal), 80);
            SliderRow(p, "Rüzgâr", ref y, 0, 100, true, () => settings.AmbienceVolume, v => settings.AmbienceVolume = (int)v, Percent, null, 80);
        }

        private void BuildKeysTab(Transform p)
        {
            (string id, string label)[] actions =
            {
                ("Forward", "İleri"), ("Backward", "Geri"), ("Left", "Sola"), ("Right", "Sağa"),
                ("SlowWalk", "Yavaş yürü"), ("Crouch", "Eğil"), ("Jump", "Zıpla"), ("Reload", "Şarjör değiştir"),
                ("Inspect", "Bıçağı çevir"), ("Weapon1", "AK-47"), ("Weapon2", "Desert Eagle"), ("Weapon3", "Karambit"),
                ("Flashlight", "Fener"), ("Flare", "İşaret fişeği"), ("Flashbang", "Flaş bombası"), ("Decoy", "Sahte ses"),
                ("NightVision", "Gece görüşü")
            };
            float y = 0;
            foreach ((string id, string label) in actions)
            {
                RectTransform row = SettingRow(p, label, ref y, 40);
                RectTransform b = At(row, "Key" + id, new Vector2(1, 0.5f), 0, 0, 160, 34);
                Button btn = Clickable(Paint(b, Color.white), Color.white, PaperHover, () => StartKeyListen(id));
                Text t = Body(Fill(b, "Label"), "", 21, TextAnchor.MiddleCenter);
                keyButtons[id] = (btn, t);
                settingViews.Add(() =>
                {
                    bool listening = listeningKeyAction == id;
                    Tint(btn, listening ? Ink : Color.white, listening ? Ink : PaperHover);
                    t.color = listening ? Color.white : Ink;
                    t.text = listening ? "Bir tuşa bas" : KeyName(GetKeyForAction(id));
                });
            }
        }

        private static string Percent(float v) => "%" + v.ToString("0");

        private void OpenSettings(bool fromMatch)
        {
            settingsFromMatch = fromMatch;
            menuOverlay.SetActive(true);
            mainPage.SetActive(false);
            settingsPage.SetActive(true);
            ShowTab(activeTab);
        }

        private void CloseSettings()
        {
            listeningKeyAction = null;
            SaveSettingsIfDirty();
            if (settingsFromMatch)
            {
                ShowHud();
                SetPaused(true);
            }
            else
            {
                settingsPage.SetActive(false);
                mainPage.SetActive(true);
            }
        }

        private void ShowTab(int idx)
        {
            activeTab = idx;
            listeningKeyAction = null;
            for (int i = 0; i < 4; i++)
            {
                tabPages[i].SetActive(i == idx);
                Tint(tabButtons[i], i == idx ? Color.white : Clear, i == idx ? Color.white : Rule);
                tabLabels[i].color = i == idx ? Ink : Color.white;
            }
            RefreshSettings();
        }

        private void RefreshSettings()
        {
            foreach (Action view in settingViews) view();
        }

        private void SettingChanged()
        {
            settingsDirty = true;   // written to disk once the mouse is released, not on every slider step
            ProceduralAudio.Instance?.ApplyAudioSettings(settings);
            ApplyCrosshairVisuals(0f);
        }

        private void SaveSettingsIfDirty()
        {
            if (!settingsDirty) return;
            settingsDirty = false;
            settings.Save();
        }

        private void ResetTab(int tab)
        {
            GameSettingsData def = new GameSettingsData();
            switch (tab)
            {
                case 0:
                    settings.CrosshairShape = def.CrosshairShape; settings.CrosshairColorHex = def.CrosshairColorHex;
                    settings.CrosshairLength = def.CrosshairLength; settings.CrosshairThickness = def.CrosshairThickness;
                    settings.CrosshairGap = def.CrosshairGap; settings.CrosshairOpacity = def.CrosshairOpacity;
                    settings.CrosshairDot = def.CrosshairDot; settings.CrosshairDynamic = def.CrosshairDynamic;
                    break;
                case 1:
                    settings.NightMode = def.NightMode;
                    settings.Sensitivity = def.Sensitivity; settings.CrouchToggle = def.CrouchToggle;
                    settings.BloodEffects = def.BloodEffects; settings.HitmarkerEnabled = def.HitmarkerEnabled; settings.HitTextEnabled = def.HitTextEnabled;
                    break;
                case 2:
                    settings.MasterVolume = def.MasterVolume; settings.WeaponVolume = def.WeaponVolume;
                    settings.EnvironmentVolume = def.EnvironmentVolume; settings.AmbienceVolume = def.AmbienceVolume;
                    break;
                default:
                    settings.Forward = def.Forward; settings.Backward = def.Backward; settings.Left = def.Left; settings.Right = def.Right;
                    settings.SlowWalk = def.SlowWalk; settings.Crouch = def.Crouch; settings.Jump = def.Jump;
                    settings.Reload = def.Reload; settings.Inspect = def.Inspect;
                    settings.Weapon1 = def.Weapon1; settings.Weapon2 = def.Weapon2; settings.Weapon3 = def.Weapon3;
                    settings.Flashlight = def.Flashlight; settings.Flare = def.Flare; settings.Flashbang = def.Flashbang;
                    settings.Decoy = def.Decoy; settings.NightVision = def.NightVision;
                    listeningKeyAction = null;
                    break;
            }
            SettingChanged();
            RefreshSettings();
        }

        // --- Key bindings -----------------------------------------------------------------------

        private void StartKeyListen(string actionId)
        {
            listeningKeyAction = actionId;
            RefreshSettings();
        }

        private void ListenForKey()
        {
            if (string.IsNullOrEmpty(listeningKeyAction) || Keyboard.current == null) return;
            foreach (var kc in Keyboard.current.allKeys)
            {
                if (kc == null || !kc.wasPressedThisFrame) continue;
                if (kc.keyCode != Key.Escape && kc.keyCode != Key.None) BindKey(listeningKeyAction, kc.keyCode);
                listeningKeyAction = null;
                RefreshSettings();
                return;
            }
        }

        /// <summary>A key already used elsewhere swaps places, so no two actions share one key.</summary>
        private void BindKey(string action, Key key)
        {
            Key old = GetKeyForAction(action);
            foreach (string other in keyButtons.Keys)
                if (other != action && GetKeyForAction(other) == key) SetKeyForAction(other, old);
            SetKeyForAction(action, key);
            SettingChanged();
        }

        private static string KeyName(Key k)
        {
            if (k >= Key.Digit1 && k <= Key.Digit9) return ((int)(k - Key.Digit1) + 1).ToString();
            switch (k)
            {
                case Key.Digit0: return "0";
                case Key.Space: return "Boşluk";
                case Key.LeftShift: return "Sol Shift";
                case Key.RightShift: return "Sağ Shift";
                case Key.LeftCtrl: return "Sol Ctrl";
                case Key.RightCtrl: return "Sağ Ctrl";
                case Key.LeftAlt: return "Sol Alt";
                case Key.RightAlt: return "Sağ Alt";
                case Key.UpArrow: return "Yukarı ok";
                case Key.DownArrow: return "Aşağı ok";
                case Key.LeftArrow: return "Sol ok";
                case Key.RightArrow: return "Sağ ok";
            }
            // The name printed on the user's own keyboard layout.
            string shown = Keyboard.current != null && k != Key.None ? Keyboard.current[k].displayName : null;
            return string.IsNullOrEmpty(shown) ? k.ToString() : shown;
        }
    }
}
