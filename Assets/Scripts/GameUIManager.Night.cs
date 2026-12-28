using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TacticalArena
{
    /// <summary>Per-player numbers shown on the match end screen.</summary>
    public struct MatchStats
    {
        public int Kills, Deaths, HeadshotKills;
        public float Damage;
    }

    /// <summary>
    /// Gölge Düellosu additions to the HUD: round clock, freeze countdown, banners, flashlight /
    /// utility / night vision status, flashbang whiteout, sonar on the radar and the match end screen.
    /// </summary>
    public partial class GameUIManager
    {
        public Action OnRematch;

        private GameObject clockBox;
        private Text clockText, freezeText, bannerText;
        private Image bannerBg, bannerAccent;
        private float bannerTimer;
        private Text lightStatus, nvgLabel;
        private readonly Text[] utilityItems = new Text[3];
        private RectTransform nvgBar, nvgFill;
        private Image nvgFillImg;
        private GameObject nvgGroup;
        private RectTransform exposureMeterRoot, exposureNeedle;
        private Image exposureNeedleImg;
        private RawImage blindOverlay;
        private RawImage negativeBurnOverlay;
        private Material negativeBurnMat;
        private Image nvgTint;
        private RectTransform radarSonarDot;
        private Image radarSonarImg;
        private Vector3 sonarWorldPos;
        private float sonarTimer;

        private GameObject matchEndPanel;
        private Image matchEndAccent;
        private Text matchEndTitle, matchEndScore, matchEndName1, matchEndName2;
        private readonly Text[,] matchEndCells = new Text[5, 2];

        /// <summary>Built inside the live HUD, so it hides with it under the pause menu and scoreboard.</summary>
        private void BuildNightHud(RectTransform live)
        {
            // Night vision tint, inverted 35mm negative flash burn, and glare wash lie under every HUD element.
            RectTransform tint = Fill(live, "NightVisionTint");
            tint.SetAsFirstSibling();
            nvgTint = Paint(tint, new Color(0.08f, 0.55f, 0.18f, 0f));

            RectTransform negRt = Fill(live, "NegativeFlashBurn");
            negRt.SetSiblingIndex(1);
            negativeBurnOverlay = Picture(negRt, Texture2D.whiteTexture, new Color(1f, 1f, 1f, 0f));
            Shader negShader = Shader.Find("TacticalArena/DarkroomNegativeBurn");
            if (negShader != null)
            {
                negativeBurnMat = new Material(negShader);
                negativeBurnMat.SetFloat("_BurnAmount", 0f);
                negativeBurnOverlay.material = negativeBurnMat;
            }
            negativeBurnOverlay.gameObject.SetActive(false);

            RectTransform blind = Fill(live, "FlashlightGlare");
            blind.SetSiblingIndex(2);
            blindOverlay = Picture(blind, Texture2D.whiteTexture, new Color(Tungsten.r, Tungsten.g, Tungsten.b, 0f));

            // DARKROOM 35mm: delicate SLR camera viewfinder corner crop brackets around the frame.
            BuildViewfinderCorners(live);

            // Top-center circular 35mm shutter-dial round clock (0:45) below the minimalist top score bar.
            RectTransform clockRt = At(live, "RoundClock", TopCenter, 0, 78, 86, 86);
            Picture(clockRt, GenerateShutterDialTexture(128), Color.white);
            clockBox = clockRt.gameObject;
            clockText = Heading(Fill(clockRt, "Value"), "0:45", 26, TextAnchor.MiddleCenter);
            clockText.color = FilmSilver;
            freezeText = OnScene(Heading(At(live, "FreezeCountdown", Center, 0, 150, 400, 200), "", 150, TextAnchor.MiddleCenter));

            RectTransform banner = At(live, "Banner", TopCenter, 0, 174, 620, 44);
            bannerBg = Paint(banner, new Color(Ink.r, Ink.g, Ink.b, 0.88f));
            Frame(banner, Rule, 1.5f);
            bannerAccent = Paint(Stretch(banner, "Accent", BottomLeft, BottomRight, 0, 0, 0, -2.5f), Tungsten);
            bannerText = Body(Fill(banner, "Label"), "", 22, TextAnchor.MiddleCenter);
            bannerText.color = FilmSilver;
            banner.gameObject.SetActive(false);

            // Left-edge analog SLR light-meter / exposure needle showing NVG battery!
            BuildExposureMeter(live);

            lightStatus = OnScene(Body(At(live, "LightStatus", BottomLeft, 56, 166, 480, 30), "", 20));
            nvgGroup = At(live, "NightVision", BottomLeft, 56, 198, 520, 30).gameObject;
            nvgLabel = OnScene(Body(At(nvgGroup.transform, "Label", new Vector2(0, 0.5f), 0, 0, 260, 30), "", 20));
            nvgBar = At(nvgGroup.transform, "Bar", new Vector2(0, 0.5f), 200, 0, 130, 6);
            Paint(nvgBar, new Color(0, 0, 0, 0.65f));
            nvgFill = Fill(nvgBar, "Fill");
            nvgFillImg = Paint(nvgFill, ChemGreen);

            RectTransform utilRow = At(live, "Utilities", BottomRight, 56, 376, 620, 34);
            HorizontalLayoutGroup uh = utilRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            uh.childAlignment = TextAnchor.MiddleRight;
            uh.spacing = 24;
            uh.childControlWidth = true;
            uh.childControlHeight = true;
            uh.childForceExpandWidth = false;
            uh.childForceExpandHeight = false;
            for (int i = 0; i < 3; i++)
                utilityItems[i] = OnScene(Body(NewRect(utilRow, "Utility" + i), "", 20, TextAnchor.MiddleRight));

            RectTransform radar = (RectTransform)radarEnemyDot.parent;
            radarSonarDot = At(radar, "Sonar", Center, 0, 0, 22, 22);
            radarSonarImg = Paint(radarSonarDot, new Color(Tungsten.r, Tungsten.g, Tungsten.b, 0f));
            radarSonarImg.sprite = ringSprite;
        }

        private static void BuildViewfinderCorners(RectTransform live)
        {
            const float inset = 24f, len = 84f, t = 2f;
            Color c = new Color(FilmSilver.r, FilmSilver.g, FilmSilver.b, 0.34f);
            RectTransform root = Fill(live, "ViewfinderFrame");
            root.SetSiblingIndex(3);

            void Corner(string name, Vector2 anchor, float sx, float sy)
            {
                RectTransform h = At(root, name + "H", anchor, inset, inset, len, t);
                Paint(h, c);
                RectTransform v = At(root, name + "V", anchor, inset, inset, t, len);
                Paint(v, c);
            }
            Corner("TL", TopLeft, 1, -1);
            Corner("TR", TopRight, -1, -1);
            Corner("BL", BottomLeft, 1, 1);
            Corner("BR", BottomRight, -1, 1);
        }

        private void BuildExposureMeter(RectTransform live)
        {
            // Analog 35mm SLR exposure needle along the mid-left edge (tracks NVG battery).
            exposureMeterRoot = At(live, "ExposureMeter", new Vector2(0f, 0.5f), 26, 0, 64, 180);
            Picture(At(exposureMeterRoot, "Scale", Center, 0, 0, 64, 180), GenerateExposureScaleTexture(64, 180), Color.white);

            // Pivot sits off to the left so the needle sweeps cleanly across the curved right-side ticks.
            RectTransform pivot = At(exposureMeterRoot, "NeedlePivot", new Vector2(0f, 0.5f), -12, 0, 4, 4);
            exposureNeedle = pivot;
            RectTransform arm = At(pivot, "Needle", new Vector2(0f, 0.5f), 0, 0, 46, 3);
            exposureNeedleImg = Paint(arm, FilmSilver);
            RectTransform tip = At(arm, "RedTip", new Vector2(1f, 0.5f), 0, 0, 10, 3.5f);
            Paint(tip, Red);
        }

        private static Texture2D GenerateShutterDialTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (size - 1) * 0.5f;
            float outerR = size * 0.47f, ringR = size * 0.44f, tickIn = size * 0.37f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col = new Color(0, 0, 0, 0);
                    if (r <= outerR)
                    {
                        float bgA = Mathf.Clamp01((outerR - r) * 1.4f) * 0.78f;
                        col = new Color(Ink.r, Ink.g, Ink.b, bgA);
                        // Crisp thin silver rim
                        float rim = Mathf.Clamp01(1.3f - Mathf.Abs(r - ringR));
                        // 24 radial SLR shutter-dial ticks
                        float ang = Mathf.Atan2(dy, dx);
                        float sector = Mathf.Abs(Mathf.Sin(ang * 12f));
                        float tick = (r >= tickIn && r <= ringR) ? Mathf.Clamp01((0.12f - sector) * 18f) * 0.55f : 0f;
                        float inkMix = Mathf.Clamp01(rim * 0.65f + tick);
                        col = Color.Lerp(col, new Color(FilmSilver.r, FilmSilver.g, FilmSilver.b, Mathf.Max(bgA, inkMix)), inkMix);
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D GenerateExposureScaleTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            Color clear = new Color(0, 0, 0, 0);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, clear);

            float cx = -12f, cy = h * 0.5f, arcR = 54f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (Mathf.Abs(deg) > 48f) continue;

                    // Subtle curved arc hairline
                    float arc = Mathf.Clamp01(1.1f - Mathf.Abs(r - arcR)) * 0.42f;
                    // 9 tick marks from -45 deg (empty/red) to +45 deg (full)
                    float step = Mathf.Abs(Mathf.Repeat(deg + 45f + 5.625f, 11.25f) - 5.625f);
                    bool major = Mathf.Abs(Mathf.Repeat(deg + 45f + 11.25f, 22.5f) - 11.25f) < 1.2f;
                    float tickIn = major ? arcR - 11f : arcR - 6f;
                    float tick = (r >= tickIn && r <= arcR && step < 1.15f) ? (major ? 0.85f : 0.55f) : 0f;
                    float a = Mathf.Max(arc, tick);
                    if (a > 0.01f)
                    {
                        Color baseC = deg < -20f ? Red : FilmSilver;
                        tex.SetPixel(x, y, new Color(baseC.r, baseC.g, baseC.b, a));
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private void BuildMatchEnd(RectTransform hud)
        {
            RectTransform shade = Fill(hud, "MatchEnd");
            Paint(shade, new Color(0.03f, 0.05f, 0.08f, 0.88f), true);
            matchEndPanel = shade.gameObject;
            RectTransform card = At(shade, "Card", Center, 0, 0, 1200, 780);
            Paint(Stretch(card, "Left", Vector2.zero, new Vector2(0.5f, 1f)), Blue);
            Paint(Stretch(card, "Right", new Vector2(0.5f, 0f), Vector2.one), Red);
            Paint(At(card, "Middle", BottomCenter, 0, 0, 360, 780), Ink);

            // Full-width dark header band so the title never straddles the Blue / Ink / Red seams.
            RectTransform header = Row(card, "Header", 0, 120);
            Paint(header, Ink);
            matchEndAccent = Paint(Stretch(header, "Accent", BottomLeft, BottomRight, 0, 0, 0, -4), Blue);
            matchEndTitle = Heading(Fill(header, "Title"), "", 78, TextAnchor.MiddleCenter);

            matchEndName1 = ShrinkToFit(Heading(At(card, "Name1", TopLeft, 48, 146, 324, 78), "", 48));
            matchEndName2 = ShrinkToFit(Heading(At(card, "Name2", TopRight, 48, 146, 324, 78), "", 48, TextAnchor.MiddleRight));
            matchEndScore = Heading(At(card, "Score", TopCenter, 0, 138, 340, 96), "", 82, TextAnchor.MiddleCenter);

            string[] labels = { "Öldürme", "Ölme", "Öldürme / ölme", "Kafadan öldürme", "Toplam hasar" };
            for (int i = 0; i < labels.Length; i++)
            {
                RectTransform row = Row(card, "Row" + i, 254 + i * 74, 74);
                Line(row);
                Body(Fill(row, "Label"), labels[i], 23, TextAnchor.MiddleCenter);
                matchEndCells[i, 0] = Heading(At(row, "P1", new Vector2(0, 0.5f), 48, 0, 324, 70), "0", 46, TextAnchor.MiddleRight);
                matchEndCells[i, 1] = Heading(At(row, "P2", new Vector2(1, 0.5f), 48, 0, 324, 70), "0", 46);
            }

            // Symmetrical solid buttons bounded cleanly inside the 420 px Blue and Red side bands.
            SolidButton(At(card, "Rematch", BottomLeft, 48, 36, 324, 86), "Tekrar oyna", 42, false, () => OnRematch?.Invoke());
            SolidButton(At(card, "Menu", BottomRight, 48, 36, 324, 86), "Ana menü", 42, true, () => { OnReturnToMainMenu?.Invoke(); ShowMenu(); });
            matchEndPanel.SetActive(false);
        }

        // --- Called by GameManager --------------------------------------------------------------

        public void SetRoundClock(float secondsLeft, bool visible)
        {
            if (clockText == null) return;
            if (clockBox != null) clockBox.SetActive(visible);
            clockText.enabled = visible;
            if (!visible) return;
            int s = Mathf.Max(0, Mathf.CeilToInt(secondsLeft));
            clockText.text = $"{s / 60}:{s % 60:00}";
            clockText.color = s <= 15 ? Danger : Color.white;
        }

        /// <summary>Freeze time number in the middle of the screen; 0 or less hides it.</summary>
        public void ShowFreeze(int n)
        {
            if (freezeText == null) return;
            freezeText.text = n > 0 ? n.ToString() : "";
        }

        public void ShowBanner(string text, float seconds, bool alert = false)
        {
            if (bannerText == null) return;
            bannerText.text = text;
            bannerBg.color = alert ? new Color(Red.r, Red.g, Red.b, 0.90f) : new Color(Ink.r, Ink.g, Ink.b, 0.84f);
            if (bannerAccent != null)
                bannerAccent.color = alert ? new Color(1f, 0.72f, 0.35f, 0.95f) : new Color(0.35f, 1f, 0.95f, 0.9f);
            bannerTimer = seconds;
            bannerBg.gameObject.SetActive(true);
        }

        public void UpdateNightHud(PlayerController player, WeaponSystem weapons, bool night)
        {
            if (lightStatus == null || settings == null) return;
            string lightKey = KeyName(settings.Flashlight);
            lightStatus.text = weapons.FlashlightOn
                ? (weapons.ActiveWeapon == 2 ? $"[{lightKey}] Fener açık (bıçakta söner)" : $"[{lightKey}] Fener açık")
                : $"[{lightKey}] Fener kapalı";
            lightStatus.color = weapons.FlashlightActive ? new Color(1f, 0.95f, 0.7f) : new Color(1f, 1f, 1f, 0.75f);

            nvgGroup.SetActive(night);
            if (exposureMeterRoot != null) exposureMeterRoot.gameObject.SetActive(night);
            bool nvgOn = player.NightVisionOn;
            float bat = Mathf.Clamp01(player.NightVisionBattery);
            if (exposureNeedle != null)
            {
                float angle = Mathf.Lerp(-44f, 44f, bat);
                exposureNeedle.localRotation = Quaternion.Euler(0f, 0f, angle);
                if (exposureNeedleImg != null)
                    exposureNeedleImg.color = bat < 0.25f ? Red : (nvgOn ? ChemGreen : FilmSilver);
            }
            nvgLabel.text = $"[{KeyName(settings.NightVision)}] Gece görüşü";
            nvgLabel.color = nvgOn ? ChemGreen : new Color(FilmSilver.r, FilmSilver.g, FilmSilver.b, 0.85f);
            if (nvgBar != null)
                nvgBar.anchoredPosition = new Vector2(Mathf.Ceil(nvgLabel.preferredWidth) + 24f, 0f);
            nvgFill.anchorMax = new Vector2(bat, 1f);
            if (nvgFillImg != null)
                nvgFillImg.color = bat < 0.25f ? Danger : (nvgOn ? ChemGreen : new Color(ChemGreen.r, ChemGreen.g, ChemGreen.b, 0.72f));

            int[] c = weapons.UtilityCount;
            string[] labels =
            {
                $"[{KeyName(settings.Flare)}] Fişek {c[0]}",
                $"[{KeyName(settings.Flashbang)}] Flaş {c[1]}",
                $"[{KeyName(settings.Decoy)}] Sahte ses {c[2]}"
            };
            for (int i = 0; i < 3; i++)
            {
                if (utilityItems[i] == null) continue;
                utilityItems[i].text = labels[i];
                utilityItems[i].color = c[i] > 0 ? Color.white : new Color(1f, 1f, 1f, 0.36f);
            }

            float nvTarget = nvgOn ? 0.02f : 0f;
            Color nc = nvgTint.color;
            nc.a = Mathf.MoveTowards(nc.a, nvTarget, Time.deltaTime * 1.5f);
            nvgTint.color = nc;
        }

        /// <summary>0 = clear view, 1 = strong warm tungsten flashlight / flare glare wash.</summary>
        public void SetBlindness(float white)
        {
            if (blindOverlay == null) return;
            float a = Mathf.Clamp01(white);
            if (!Mathf.Approximately(blindOverlay.color.a, a))
                blindOverlay.color = new Color(Tungsten.r, Tungsten.g, Tungsten.b, a);
        }

        /// <summary>Sets the captured live frame used by the DARKROOM 35mm inverted film negative flashbang burn.</summary>
        public void SetNegativeFlashTexture(Texture tex)
        {
            if (negativeBurnOverlay != null && tex != null)
                negativeBurnOverlay.texture = tex;
        }

        /// <summary>Drives the 35mm inverted photographic negative flashbang burn (0 = off, 1 = peak scorched burn).</summary>
        public void SetNegativeFlashBurn(float amount)
        {
            if (negativeBurnOverlay == null) return;
            float a = Mathf.Clamp01(amount);
            bool show = a > 0.004f;
            if (negativeBurnOverlay.gameObject.activeSelf != show)
                negativeBurnOverlay.gameObject.SetActive(show);
            if (!show) return;
            if (negativeBurnMat != null)
                negativeBurnMat.SetFloat("_BurnAmount", a);
            negativeBurnOverlay.color = new Color(1f, 1f, 1f, 1f);
        }

        /// <summary>Sonar sweep: the opponent's position shows on the radar for 1.5 s.</summary>
        public void ShowSonar(Vector3 enemyWorldPos)
        {
            sonarWorldPos = enemyWorldPos;
            sonarTimer = 1.5f;
        }

        private void UpdateSonarDot(Vector3 playerPos, float playerYaw)
        {
            if (radarSonarImg == null) return;
            sonarTimer = Mathf.Max(0f, sonarTimer - Time.deltaTime);
            float a = sonarTimer > 0f ? Mathf.Clamp01(sonarTimer / 0.5f) : 0f;
            radarSonarImg.color = new Color(0.35f, 1f, 0.95f, a);
            if (a <= 0f) return;
            radarSonarDot.anchoredPosition = RadarPoint(sonarWorldPos - playerPos, playerYaw);
            float pulse = 1f + (1.5f - sonarTimer) * 0.6f;
            radarSonarDot.localScale = Vector3.one * pulse;
        }

        private static Vector2 RadarPoint(Vector3 delta, float playerYaw)
        {
            float rad = -playerYaw * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            Vector2 pos = new Vector2(delta.x * cos - delta.z * sin, delta.x * sin + delta.z * cos) * 3.1f;
            if (pos.magnitude > 72f) pos = pos.normalized * 72f;
            return pos;
        }

        public void ShowMatchEnd(bool won, string p1Name, string p2Name, int s1, int s2, MatchStats a, MatchStats b)
        {
            matchEndTitle.text = won ? "Maç senin" : "Maç rakibin";
            if (matchEndAccent != null) matchEndAccent.color = won ? Blue : Red;
            matchEndName1.text = ShortName(p1Name);
            matchEndName2.text = ShortName(p2Name);
            matchEndScore.text = s1 + " : " + s2;
            void Column(int c, MatchStats m)
            {
                matchEndCells[0, c].text = m.Kills.ToString();
                matchEndCells[1, c].text = m.Deaths.ToString();
                matchEndCells[2, c].text = ((float)m.Kills / Mathf.Max(1, m.Deaths)).ToString("0.00", Turkish);
                matchEndCells[3, c].text = m.Kills > 0 ? "%" + Mathf.RoundToInt(100f * m.HeadshotKills / m.Kills) : "%0";
                matchEndCells[4, c].text = Mathf.RoundToInt(m.Damage).ToString();
            }
            Column(0, a);
            Column(1, b);
            resultObj.SetActive(false);
            scoreboardPanel.SetActive(false);
            pausePanel.SetActive(false);
            hudLive.SetActive(false);
            matchEndPanel.SetActive(true);
        }

        /// <summary>Round result when the clock ran out. outcome: 1 won, -1 lost, 0 draw.</summary>
        public void ShowRoundTimeout(int outcome, string damageReport)
        {
            resultBand.color = outcome > 0 ? Blue : (outcome < 0 ? Red : Ink);
            resultTitle.text = outcome > 0 ? "Raunt senin" : (outcome < 0 ? "Raunt rakibin" : "Berabere");
            resultNote.text = outcome > 0 ? "Süre doldu, canın daha fazlaydı."
                            : outcome < 0 ? "Süre doldu, rakibin canı daha fazlaydı."
                            : "Süre doldu, canlar eşit. Puan yok.";
            if (resultDamage != null) resultDamage.text = damageReport ?? "";
            resultOpen = 0f;
            resultObj.transform.localScale = new Vector3(1, 0, 1);
            resultObj.SetActive(true);
        }

        public void HideMatchEnd()
        {
            if (matchEndPanel != null) matchEndPanel.SetActive(false);
        }

        public bool MatchEndVisible => matchEndPanel != null && matchEndPanel.activeSelf;

        private void UpdateNightHudEffects()
        {
            if (bannerTimer > 0f)
            {
                bannerTimer -= Time.deltaTime;
                if (bannerTimer <= 0f && bannerBg != null) bannerBg.gameObject.SetActive(false);
            }
        }
    }
}
