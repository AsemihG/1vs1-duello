using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TacticalArena
{
    /// <summary>What you see during a match: HUD, round result, scoreboard and pause.</summary>
    public partial class GameUIManager
    {
        private const int LowHealth = 30;
        private const float VignetteLow = 0.45f, VignetteHit = 0.75f;

        private GameObject hudRoot, hudLive, resultObj, scoreboardPanel, pausePanel;
        private CrosshairWidget hudCrosshair;

        private Text nameP1, nameP2, scoreP1, scoreP2, roundText;
        private Text hpText, ammoText, magText, ammoNote, hitText;
        private RectTransform hpFill, reloadFill;
        private GameObject reloadGroup;
        private Image hpFillImage;
        private RawImage vignette;
        private bool lowHealth;
        private float damageFlashTimer;

        private readonly RectTransform[] weaponRows = new RectTransform[3];
        private readonly RawImage[] weaponImages = new RawImage[3];
        private readonly Text[] weaponKeys = new Text[3];
        private int shownWeapon = -1;

        private GameObject hitmarkerRoot;
        private readonly Image[] hitmarkerBars = new Image[4];
        private float hitFeedbackTimer;

        private RectTransform damageDirPivot;
        private Image damageDirBar;
        private float damageDirTimer;
        private GameObject killBadgeObj;
        private Image killBadgeBg;
        private Text killBadgeText;
        private float killBadgeTimer;
        private RectTransform radarEnemyDot;
        private Image radarEnemyImg;
        private Text pickupPrompt;

        private RectTransform killfeed;
        private readonly List<(GameObject go, float expire)> killfeedItems = new List<(GameObject, float)>();
        private Texture2D headshotIconTex, airborneIconTex, wallbangIconTex;

        private Image resultBand;
        private Text resultTitle, resultNote, resultDamage, resultScore;
        private float resultOpen;

        private Text sbName1, sbName2, sbScore1, sbScore2, sbRound;
        private readonly Text[,] sbCells = new Text[3, 2];
        private Text pauseTitle, pauseName1, pauseName2, pauseScore;

        private void BuildHud(Transform root)
        {
            RectTransform hud = Fill(root, "HUD");
            hudRoot = hud.gameObject;
            vignette = Picture(Fill(hud, "Vignette"), vignetteTexture, new Color(Red.r, Red.g, Red.b, 0f));

            RectTransform live = Fill(hud, "Live");
            hudLive = live.gameObject;
            hudCrosshair = CreateCrosshairWidget(live);
            hudCrosshair.Root.localScale = Vector3.one * CrosshairScale;
            BuildHitFeedback(live);
            BuildDamageDirection(live);
            BuildKillBadge(live);
            BuildRadar(live);
            pickupPrompt = OnScene(Body(At(live, "PickupPrompt", BottomCenter, 0, 112, 520, 42), "", 24, TextAnchor.MiddleCenter));
            BuildHealth(live);
            BuildWeapons(live);

            BuildTopBar(live);
            BuildNightHud(live);
            killfeed = At(live, "Killfeed", TopRight, 48, 24, 760, 320);
            headshotIconTex = ProceduralTextures.GenerateHeadshotIconTexture(64);
            airborneIconTex = ProceduralTextures.GenerateAirborneIconTexture(64);
            wallbangIconTex = ProceduralTextures.GenerateWallbangIconTexture(64);
            BuildResult(hud);
            BuildScoreboard(hud);
            BuildPause(hud);
            BuildMatchEnd(hud);
            hudRoot.SetActive(false);
        }

        private void BuildTopBar(RectTransform hud)
        {
            // DARKROOM 35mm: sleek smoked film-strip score header with hairline silver viewfinder border.
            RectTransform bar = At(hud, "TopBar", TopCenter, 0, 14, 660, 56);
            Paint(bar, new Color(Ink.r, Ink.g, Ink.b, 0.84f));
            Frame(bar, Rule, 1.5f);

            RectTransform p1 = At(bar, "P1", TopLeft, 0, 0, 286, 56);
            Paint(Stretch(p1, "Accent", BottomLeft, BottomRight, 0, 0, 0, -2), FilmSilver);
            nameP1 = ShrinkToFit(Body(At(p1, "Name", TopLeft, 18, 0, 180, 56), "", 21, TextAnchor.MiddleRight));
            nameP1.color = FilmSilver;
            scoreP1 = Heading(At(p1, "Score", TopRight, 10, 0, 74, 56), "0", 42, TextAnchor.MiddleCenter);
            scoreP1.color = FilmSilver;

            RectTransform mid = At(bar, "Round", TopCenter, 0, 0, 88, 56);
            Paint(mid, new Color(0.06f, 0.06f, 0.07f, 0.94f));
            Text lbl = Body(At(mid, "Label", TopCenter, 0, 4, 88, 18), "RAUNT", 13, TextAnchor.MiddleCenter);
            lbl.color = FilmGrey;
            roundText = Heading(At(mid, "Number", TopCenter, 0, 20, 88, 34), "1", 24, TextAnchor.MiddleCenter);
            roundText.color = FilmSilver;

            RectTransform p2 = At(bar, "P2", TopRight, 0, 0, 286, 56);
            Paint(Stretch(p2, "Accent", BottomLeft, BottomRight, 0, 0, 0, -2), Red);
            scoreP2 = Heading(At(p2, "Score", TopLeft, 10, 0, 74, 56), "0", 42, TextAnchor.MiddleCenter);
            scoreP2.color = Red;
            nameP2 = ShrinkToFit(Body(At(p2, "Name", TopRight, 18, 0, 180, 56), "", 21));
            nameP2.color = FilmSilver;
        }

        private void BuildHealth(RectTransform hud)
        {
            // Minimalist 35mm film-spec health frame
            RectTransform box = At(hud, "Health", BottomLeft, 56, 44, 248, 108);
            Paint(box, new Color(Ink.r, Ink.g, Ink.b, 0.78f));
            Frame(box, Rule, 1.5f);
            Paint(Stretch(box, "LeftTick", BottomLeft, TopLeft, 0, 0, -3, 0), FilmSilver);
            hpText = Heading(At(box, "Value", BottomLeft, 18, 14, 212, 88), "100", 78);
            hpText.color = FilmSilver;
            RectTransform bar = At(box, "Bar", BottomLeft, 16, 10, 216, 5);
            Paint(bar, new Color(1f, 1f, 1f, 0.14f));
            hpFill = Fill(bar, "Fill");
            hpFillImage = Paint(hpFill, FilmSilver);
        }

        private void BuildWeapons(RectTransform hud)
        {
            // Minimalist 35mm SLR frame-counter ammo box + clean weapon strip
            RectTransform box = At(hud, "Weapons", BottomRight, 56, 44, 420, 326);
            for (int i = 0; i < 3; i++)
            {
                RectTransform row = weaponRows[i] = At(box, "Weapon" + i, BottomRight, 0, 0, 300, 48);
                weaponImages[i] = OnScene(Icon(row, i, new Vector2(1, 0.5f), 44, 0, 82));
                weaponKeys[i] = OnScene(Body(At(row, "Key", new Vector2(1, 0.5f), 0, 0, 34, 38), "", 19, TextAnchor.MiddleRight));
            }
            RectTransform ammoCard = At(box, "AmmoFrame", BottomRight, 0, 0, 260, 108);
            Paint(ammoCard, new Color(Ink.r, Ink.g, Ink.b, 0.78f));
            Frame(ammoCard, Rule, 1.5f);
            Paint(Stretch(ammoCard, "RightTick", BottomRight, TopRight, -3, 0, 0, 0), Tungsten);

            ammoText = Heading(At(ammoCard, "Ammo", BottomRight, 94, 12, 152, 88), "30", 78, TextAnchor.MiddleRight);
            ammoText.color = FilmSilver;
            magText = Heading(At(ammoCard, "Mag", BottomRight, 16, 18, 76, 54), "/ 30", 34, TextAnchor.MiddleRight);
            magText.color = FilmGrey;
            ammoNote = Body(At(ammoCard, "Note", BottomRight, 16, 30, 228, 38), "", 21, TextAnchor.MiddleRight);
            ammoNote.color = FilmSilver;
            RectTransform bar = At(ammoCard, "Reload", BottomRight, 16, 10, 228, 5);
            Paint(bar, new Color(1f, 1f, 1f, 0.14f));
            Paint(reloadFill = Fill(bar, "Fill"), Tungsten);
            reloadGroup = bar.gameObject;
        }

        private void BuildHitFeedback(RectTransform hud)
        {
            RectTransform rt = At(hud, "Hitmarker", Center, 0, 0, 0, 0);
            rt.localScale = Vector3.one * CrosshairScale;
            hitmarkerRoot = rt.gameObject;
            for (int i = 0; i < 4; i++)
            {
                float dx = i % 2 == 0 ? 1f : -1f, dy = i < 2 ? 1f : -1f;
                RectTransform bar = At(rt, "Bar" + i, Center, dx * 14f, dy * 14f, 11f, 2.5f);
                bar.localRotation = Quaternion.Euler(0, 0, dx * dy * 45f);
                hitmarkerBars[i] = OnScene(Paint(bar, Color.white));
            }
            hitmarkerRoot.SetActive(false);
            RectTransform label = At(hud, "HitText", Center, 0, 0, 400, 44);
            label.pivot = new Vector2(0, 0.5f);
            label.anchoredPosition = new Vector2(44, -40);
            hitText = OnScene(Heading(label, "", 30));
        }

        private void BuildDamageDirection(RectTransform hud)
        {
            damageDirPivot = At(hud, "DamageDirPivot", Center, 0, 0, 0, 0);
            RectTransform bar = At(damageDirPivot, "DamageDirBar", Center, 0, 118, 66, 9);
            damageDirBar = Paint(bar, new Color(1f, 0.16f, 0.14f, 0f));
        }

        private void BuildKillBadge(RectTransform hud)
        {
            RectTransform rt = At(hud, "KillBadge", BottomCenter, 0, 168, 360, 44);
            killBadgeBg = Paint(rt, new Color(Blue.r, Blue.g, Blue.b, 0.92f));
            killBadgeText = Heading(Fill(rt, "Label"), "", 24, TextAnchor.MiddleCenter);
            killBadgeObj = rt.gameObject;
            killBadgeObj.SetActive(false);
        }

        private void BuildRadar(RectTransform hud)
        {
            RectTransform box = At(hud, "Radar", TopLeft, 36, 24, 164, 164);
            Paint(box, new Color(Ink.r, Ink.g, Ink.b, 0.72f));
            Paint(At(box, "LineH", Center, 0, 0, 164, 1), new Color(1f, 1f, 1f, 0.12f));
            Paint(At(box, "LineV", Center, 0, 0, 1, 164), new Color(1f, 1f, 1f, 0.12f));
            Paint(At(box, "Self", Center, 0, 0, 9, 9), new Color(0.32f, 0.80f, 1f, 1f));
            Paint(At(box, "Fwd", Center, 0, 9, 3, 8), new Color(0.32f, 0.80f, 1f, 0.85f));
            radarEnemyDot = At(box, "Enemy", Center, 0, 0, 11, 11);
            radarEnemyImg = Paint(radarEnemyDot, new Color(1f, 0.25f, 0.25f, 0f));
        }

        private void BuildResult(RectTransform hud)
        {
            RectTransform band = Row(hud, "RoundResult", 300, 250);
            band.pivot = new Vector2(0.5f, 0.5f);
            band.anchoredPosition = new Vector2(0, -425);
            resultBand = Paint(band, Blue);
            resultObj = band.gameObject;
            HorizontalLayoutGroup h = band.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.spacing = 90;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            VerticalLayoutGroup v = NewRect(band, "Text").gameObject.AddComponent<VerticalLayoutGroup>();
            v.childForceExpandWidth = v.childForceExpandHeight = false;
            resultTitle = Heading(NewRect(v.transform, "Title"), "", 112);
            resultNote = Body(NewRect(v.transform, "Note"), "", 28);
            resultDamage = Body(NewRect(v.transform, "DamageReport"), "", 24);
            resultDamage.color = new Color(1f, 0.96f, 0.78f, 0.96f);
            resultScore = Heading(NewRect(band, "Score"), "", 136);
            resultObj.SetActive(false);
        }

        private void BuildScoreboard(RectTransform hud)
        {
            RectTransform shade = Fill(hud, "Scoreboard");
            Paint(shade, new Color(0.04f, 0.06f, 0.09f, 0.65f));
            scoreboardPanel = shade.gameObject;
            RectTransform card = At(shade, "Card", Center, 0, 0, 1200, 620);
            Paint(Stretch(card, "Left", Vector2.zero, new Vector2(0.5f, 1f)), Blue);
            Paint(Stretch(card, "Right", new Vector2(0.5f, 0f), Vector2.one), Red);
            Paint(At(card, "Middle", BottomCenter, 0, 0, 360, 370), Ink);
            sbName1 = ShrinkToFit(Heading(At(card, "Name1", TopLeft, 70, 55, 370, 140), "", 72));
            sbName2 = ShrinkToFit(Heading(At(card, "Name2", TopRight, 70, 55, 370, 140), "", 72, TextAnchor.MiddleRight));
            sbScore1 = Heading(At(card, "Score1", TopCenter, -72, 30, 140, 190), "0", 136, TextAnchor.MiddleCenter);
            sbScore2 = Heading(At(card, "Score2", TopCenter, 72, 30, 140, 190), "0", 136, TextAnchor.MiddleCenter);
            string[] labels = { "Öldürme", "Ölme", "Öldürme / ölme" };
            for (int i = 0; i < 3; i++)
            {
                RectTransform row = Row(card, "Row" + i, 250 + i * 104, 104);
                Line(row);
                Body(Fill(row, "Label"), labels[i], 23, TextAnchor.MiddleCenter);
                sbCells[i, 0] = Heading(At(row, "P1", new Vector2(0, 0.5f), 70, 0, 280, 90), "0", 56, TextAnchor.MiddleRight);
                sbCells[i, 1] = Heading(At(row, "P2", new Vector2(1, 0.5f), 70, 0, 280, 90), "0", 56);
            }
            sbRound = Body(At(card, "Round", BottomCenter, 0, 8, 360, 42), "", 22, TextAnchor.MiddleCenter);
            scoreboardPanel.SetActive(false);
        }

        private void BuildPause(RectTransform hud)
        {
            RectTransform page = Fill(hud, "Pause");
            Paint(page, new Color(0, 0, 0, 0.12f), true);
            pausePanel = page.gameObject;
            RectTransform side = Stretch(page, "Side", Vector2.zero, new Vector2(0, 1), 0, 0, -720, 0);
            Paint(side, Blue);
            pauseTitle = Heading(At(side, "Title", TopLeft, 70, 110, 620, 150), "", 100);
            SolidButton(At(side, "Resume", TopLeft, 70, 290, 580, 104), "Maça dön", 52, false, () => OnResumeGame?.Invoke());
            (string label, Action act)[] items =
            {
                ("Ayarlar", () => OpenSettings(true)),
                ("Ana menü", () => { OnReturnToMainMenu?.Invoke(); ShowMenu(); }),
                ("Oyundan çık", () => OnQuitGame?.Invoke())
            };
            for (int i = 0; i < items.Length; i++)
            {
                RectTransform rt = At(side, "Item" + i, TopLeft, 70, 420 + i * 94, 420, 88);
                TextButton(Heading(Fill(rt, "Label"), items[i].label, 60), items[i].act);
            }
            RectTransform foot = At(side, "Score", BottomLeft, 70, 50, 580, 80);
            HorizontalLayoutGroup h = foot.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft;
            h.spacing = 22;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            pauseName1 = Body(NewRect(foot, "Name1"), "", 24);
            pauseScore = Heading(NewRect(foot, "Value"), "", 52);
            pauseName2 = Body(NewRect(foot, "Name2"), "", 24);
            pausePanel.SetActive(false);
        }

        // --- Called by GameManager --------------------------------------------------------------

        public void ShowHud()
        {
            listeningKeyAction = null;
            SaveSettingsIfDirty();
            menuOverlay.SetActive(false);
            hudRoot.SetActive(true);
            hudLive.SetActive(true);
            pausePanel.SetActive(false);
            scoreboardPanel.SetActive(false);
            HideMatchEnd();
            shownWeapon = -1;   // key labels may have changed in the settings
        }

        public void SetPaused(bool paused)
        {
            pausePanel.SetActive(paused);
            hudLive.SetActive(!paused);
            if (paused) scoreboardPanel.SetActive(false);
        }

        public void SetScoreboardVisible(bool visible)
        {
            if (scoreboardPanel.activeSelf == visible) return;
            scoreboardPanel.SetActive(visible);
            hudLive.SetActive(!visible && !pausePanel.activeSelf);
        }

        /// <param name="live">True when the match goes on while this player is in the pause menu (LAN).</param>
        public void UpdateMatchInfo(string p1Name, string p2Name, int s1, int s2, int round, bool live)
        {
            nameP1.text = sbName1.text = pauseName1.text = ShortName(p1Name);
            nameP2.text = sbName2.text = pauseName2.text = ShortName(p2Name);
            scoreP1.text = sbScore1.text = s1.ToString();
            scoreP2.text = sbScore2.text = s2.ToString();
            pauseScore.text = resultScore.text = s1 + " : " + s2;
            roundText.text = round.ToString();
            sbRound.text = "Raunt " + round;
            pauseTitle.text = live ? "Maç sürüyor" : "Duraklatıldı";
        }

        /// <summary>The opponent's computer may send a name of any length.</summary>
        private static string ShortName(string name) => name.Length <= 14 ? name : name.Substring(0, 13).TrimEnd() + "…";

        public void UpdateScoreboard(int p1K, int p1D, int p2K, int p2D)
        {
            void Column(int c, int k, int d)
            {
                sbCells[0, c].text = k.ToString();
                sbCells[1, c].text = d.ToString();
                sbCells[2, c].text = ((float)k / Mathf.Max(1, d)).ToString("0.00", Turkish);
            }
            Column(0, p1K, p1D);
            Column(1, p2K, p2D);
        }

        public void UpdatePlayerHud(PlayerController player, WeaponSystem weapons)
        {
            int hp = Mathf.CeilToInt(player.Health);
            lowHealth = hp <= LowHealth;
            hpText.text = hp.ToString();
            hpText.color = hpFillImage.color = lowHealth ? Danger : Color.white;
            hpFill.anchorMax = new Vector2(Mathf.Clamp01(player.Health / 100f), 1f);

            int active = weapons.ActiveWeapon;
            if (active != shownWeapon) ArrangeWeapons(active);
            for (int i = 0; i < 3; i++)
                if (weaponRows[i] != null) weaponRows[i].gameObject.SetActive(weapons.HasWeapon[i]);

            if (pickupPrompt != null)
            {
                if (weapons.NearbyPickup != null)
                    pickupPrompt.text = $"[E] {weapons.NearbyPickup.DisplayName} al ({weapons.NearbyPickup.Ammo}/{weapons.NearbyPickup.MaxMag})";
                else
                    pickupPrompt.text = "";
            }

            bool knife = active == 2, reloading = weapons.IsReloading;
            ammoText.enabled = magText.enabled = !knife && !reloading;
            reloadGroup.SetActive(reloading);
            ammoNote.enabled = knife || reloading;
            if (reloading)
            {
                ammoNote.text = "Dolduruluyor";
                reloadFill.anchorMax = new Vector2(Mathf.Clamp01(weapons.ReloadProgress), 1f);
            }
            else if (knife)
            {
                ammoNote.text = "Sol 40 • Sağ 65 (arkadan 100)";
            }
            else
            {
                int cur = weapons.Ammo[active], max = weapons.MagSizes[active];
                ammoText.text = cur.ToString();
                magText.text = "/ " + max;
                ammoText.rectTransform.anchoredPosition = new Vector2(-magText.preferredWidth - 14, 4);
                ammoText.color = cur <= Mathf.Max(2, max / 5) ? Danger : Color.white;
            }

            float dynGap = (!player.IsGrounded ? 10f : (player.CurrentMoveSpeed > 0.35f ? (player.IsSlowWalking || player.IsCrouching ? 2f : 6f) : 0f)) + weapons.VisualRecoilPitch * 2.5f;
            ApplyCrosshairVisuals(dynGap);
            if (hudCrosshair != null)
            {
                hudCrosshair.Root.anchoredPosition = settings.FollowRecoil
                    ? new Vector2(weapons.VisualRecoilYaw * 15f, weapons.VisualRecoilPitch * 15f)
                    : Vector2.zero;
            }
        }

        /// <summary>The weapon in hand is large and next to the ammo, the other two are small above it.</summary>
        private void ArrangeWeapons(int active)
        {
            shownWeapon = active;
            Key[] keys = { settings.Weapon1, settings.Weapon2, settings.Weapon3 };
            float y = 244;
            for (int i = 0; i < 3; i++)
            {
                bool on = i == active;
                weaponRows[i].anchoredPosition = new Vector2(0, on ? 158 : y);
                if (!on) y += 46;
                weaponImages[i].rectTransform.sizeDelta = on ? new Vector2(164, 82) : new Vector2(84, 42);
                weaponImages[i].color = new Color(1, 1, 1, on ? 1f : 0.72f);
                weaponKeys[i].color = new Color(1, 1, 1, on ? 1f : 0.8f);
                weaponKeys[i].text = KeyName(keys[i]);
                float keyWidth = Mathf.Max(20f, weaponKeys[i].preferredWidth);
                weaponKeys[i].rectTransform.sizeDelta = new Vector2(keyWidth, 40);
                weaponImages[i].rectTransform.anchoredPosition = new Vector2(-keyWidth - 14, 0);
            }
        }

        public void ShowHitFeedback(HitZoneType zone, float dmg, bool wallbang)
        {
            Color col = zone == HitZoneType.Head || dmg >= 100f ? Danger : Color.white;
            if (settings.HitTextEnabled)
            {
                string z = zone == HitZoneType.Head ? "Kafa" : (zone == HitZoneType.Legs ? "Bacak" : "Gövde");
                hitText.text = $"{z} {dmg.ToString("0.##", Turkish)}{(wallbang ? " kutudan" : "")}";
                hitText.color = col;
            }
            else hitText.text = "";
            hitFeedbackTimer = 0.45f;

            foreach (Image bar in hitmarkerBars) bar.color = col;
            hitmarkerRoot.SetActive(settings.HitmarkerEnabled);
        }

        public void TriggerDamageFlash() => damageFlashTimer = 0.25f;

        public void ShowDamageDirection(float signedAngleDeg)
        {
            if (damageDirPivot == null || damageDirBar == null) return;
            damageDirPivot.localRotation = Quaternion.Euler(0f, 0f, -signedAngleDeg);
            damageDirTimer = 0.90f;
            damageDirBar.color = new Color(1f, 0.16f, 0.14f, 0.92f);
        }

        public void ShowKillBadge(bool headshot, string victimName)
        {
            if (killBadgeObj == null || killBadgeText == null || killBadgeBg == null) return;
            killBadgeText.text = headshot ? $"★ KAFA VURUŞU • {ShortName(victimName)}" : $"✕ ELENDİ • {ShortName(victimName)}";
            killBadgeText.color = headshot ? new Color(1f, 0.86f, 0.28f) : Color.white;
            killBadgeBg.color = headshot ? new Color(Red.r, Red.g, Red.b, 0.94f) : new Color(Blue.r, Blue.g, Blue.b, 0.92f);
            killBadgeTimer = 1.65f;
            killBadgeObj.SetActive(true);
        }

        public void UpdateRadar(Vector3 playerPos, float playerYaw, Vector3 enemyPos, bool enemyAlive, bool inSight, float timeSinceEnemyShot)
        {
            if (radarEnemyDot == null || radarEnemyImg == null) return;
            UpdateSonarDot(playerPos, playerYaw);
            float alpha = 0f;
            if (enemyAlive)
            {
                if (inSight) alpha = 1f;
                else if (timeSinceEnemyShot < 1.6f) alpha = Mathf.Clamp01(1f - timeSinceEnemyShot / 1.6f);
            }
            radarEnemyImg.color = new Color(1f, 0.25f, 0.25f, alpha);
            if (alpha <= 0.01f) return;

            Vector3 delta = enemyPos - playerPos;
            float rad = -playerYaw * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            float rx = delta.x * cos - delta.z * sin;
            float ry = delta.x * sin + delta.z * cos;

            Vector2 pos = new Vector2(rx, ry) * 3.1f;
            if (pos.magnitude > 72f) pos = pos.normalized * 72f;
            radarEnemyDot.anchoredPosition = pos;
        }

        public void SetLanStatus(string msg, bool joining)
        {
            (joining ? joinStatus : hostStatus).text = msg;
        }

        /// <summary>Plain notice, for example when the other player joins or leaves.</summary>
        public void AddKillfeed(string msg) => FeedRow(row => FeedText(row, msg, Color.white));

        public void AddKill(string killer, string victim, int weapon, bool byLocal, HitZoneType zone, bool wallbang, bool airborne = false)
        {
            // Vibrant CS2-style team contrast: killer vs victim clearly separated in color
            Color localCol = new Color32(0x4C, 0xC3, 0xFF, 255);  // Bright CT sky-blue
            Color enemyCol = new Color32(0xFF, 0x6B, 0x4A, 255);  // Bright T coral-orange/red
            FeedRow(row =>
            {
                RectTransform pill = NewRect(row, "Pill");
                Paint(pill, byLocal ? new Color(0.05f, 0.08f, 0.13f, 0.84f) : new Color(0.13f, 0.05f, 0.06f, 0.84f));
                HorizontalLayoutGroup ph = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
                ph.childAlignment = TextAnchor.MiddleRight;
                ph.spacing = 10;
                ph.padding = new RectOffset(14, 14, 4, 4);
                ph.childForceExpandWidth = ph.childForceExpandHeight = false;
                ContentSizeFitter csf = pill.gameObject.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                FeedText(pill, ShortName(killer), byLocal ? localCol : enemyCol);
                FeedIcon(pill, weaponIcons[Mathf.Clamp(weapon, 0, 2)], Color.white, 86, 40);
                if (airborne) FeedIcon(pill, airborneIconTex, new Color32(0x7C, 0xE8, 0xFF, 255), 30, 30);
                if (wallbang) FeedIcon(pill, wallbangIconTex, new Color32(0xFF, 0xB3, 0x47, 255), 30, 30);
                if (zone == HitZoneType.Head) FeedIcon(pill, headshotIconTex, new Color32(0xFF, 0x3B, 0x3B, 255), 30, 30);
                FeedText(pill, ShortName(victim), byLocal ? enemyCol : localCol);
            });
        }

        private void FeedIcon(RectTransform parent, Texture tex, Color color, float w, float h)
        {
            RectTransform icon = NewRect(parent, "Icon");
            OnScene(Picture(icon, tex, color));
            LayoutElement size = icon.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = w;
            size.preferredHeight = h;
        }

        private void FeedRow(Action<RectTransform> fill)
        {
            RectTransform row = Row(killfeed, "Entry", killfeedItems.Count * 54, 48);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleRight;
            h.spacing = 12;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            fill(row);
            killfeedItems.Add((row.gameObject, Time.time + 5.0f));
        }

        private void FeedText(RectTransform row, string text, Color color)
        {
            OnScene(Body(NewRect(row, "Text"), text, 23)).color = color;
        }

        public void ShowRoundResult(bool won, bool headshot, string damageReport = "")
        {
            resultBand.color = won ? Blue : Red;
            resultTitle.text = won ? "Raunt senin" : "Raunt rakibin";
            string how = won ? (headshot ? "Kafadan vurdun." : "Rakibi indirdin.") : (headshot ? "Kafadan vuruldun." : "Vuruldun.");
            resultNote.text = how + " Yeni raunt başlıyor.";
            if (resultDamage != null) resultDamage.text = damageReport ?? "";
            resultOpen = 0f;
            resultObj.transform.localScale = new Vector3(1, 0, 1);
            resultObj.SetActive(true);
        }

        public void HideRoundResult() => resultObj.SetActive(false);

        // --- Per frame --------------------------------------------------------------------------

        private void UpdateHudEffects()
        {
            UpdateNightHudEffects();
            if (hitFeedbackTimer > 0f)
            {
                hitFeedbackTimer -= Time.deltaTime;
                if (hitFeedbackTimer <= 0.24f) hitmarkerRoot.SetActive(false);
                if (hitFeedbackTimer <= 0f) hitText.text = "";
            }

            damageFlashTimer = Mathf.Max(0f, damageFlashTimer - Time.deltaTime);
            float alpha = Mathf.Max(lowHealth ? VignetteLow : 0f, damageFlashTimer / 0.25f * VignetteHit);
            if (!Mathf.Approximately(vignette.color.a, alpha)) vignette.color = new Color(Red.r, Red.g, Red.b, alpha);

            if (damageDirTimer > 0f && damageDirBar != null)
            {
                damageDirTimer = Mathf.Max(0f, damageDirTimer - Time.deltaTime);
                damageDirBar.color = new Color(1f, 0.16f, 0.14f, (damageDirTimer / 0.90f) * 0.92f);
            }

            if (killBadgeTimer > 0f)
            {
                killBadgeTimer -= Time.deltaTime;
                if (killBadgeTimer <= 0f && killBadgeObj != null) killBadgeObj.SetActive(false);
            }

            if (resultObj.activeSelf && resultOpen < 1f)
            {
                resultOpen = Mathf.Min(1f, resultOpen + Time.deltaTime / 0.14f);
                resultObj.transform.localScale = new Vector3(1, 1f - (1f - resultOpen) * (1f - resultOpen), 1);
            }

            bool removed = false;
            for (int i = killfeedItems.Count - 1; i >= 0; i--)
            {
                if (Time.time < killfeedItems[i].expire) continue;
                Destroy(killfeedItems[i].go);
                killfeedItems.RemoveAt(i);
                removed = true;
            }
            if (!removed) return;
            for (int i = 0; i < killfeedItems.Count; i++)
                ((RectTransform)killfeedItems[i].go.transform).anchoredPosition = new Vector2(0, -i * 48 - 23);
        }
    }
}
