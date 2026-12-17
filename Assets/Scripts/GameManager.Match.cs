using System.Collections;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Gölge Düellosu match flow: 3 s freeze, 45 s rounds, blackout at 25 s, sonar in the last 15 s,
    /// first to 7 wins (sides swap after round 6), match end screen. Also the night effects that act
    /// on the local player: flashbang whiteout, flashlight glare and night vision.
    /// </summary>
    public partial class GameManager
    {
        public const float FreezeTime = 3f;
        public const float RoundTime = 45f;
        /// <summary>The power goes out every this many seconds of a round (10, 20, 30, 40 s)...</summary>
        public const float BlackoutEvery = 10f;
        /// <summary>...and stays out this long, flickers included.</summary>
        public const float BlackoutDuration = 5f;
        public const float SonarFrom = 15f;
        public const float SonarEvery = 5f;
        public const int WinScore = 7;
        public const int SideSwitchAfter = 6;

        private enum RoundPhase { Freeze, Live, Over }

        private ArenaLightingController lighting;
        private DarkroomEffect darkroom;
        private NightVisionEffect nightVision;
        private Texture2D negativeFlashTex;
        private RenderTexture negativeFlashRT;
        private RoundPhase phase = RoundPhase.Over;
        private float phaseTimer;
        private float roundElapsed;
        private int lastFreezeShown;
        private float nextBlackoutAt;
        private bool blackoutAnnounced;
        private float nextSonarAt;
        private bool sonarAnnounced;
        private float clockSyncTimer;
        private bool matchOver;
        private bool lanNight = true;

        private int p1HsKills, p2HsKills;
        private float matchDmgDealt, matchDmgTaken;

        // Local player's eyes
        private float blindHold, blindFade, blindPeak;
        private float glare;
        private float enemyLightToggleCooldown;

        private bool ClockRuns => currentMode == GameMode.Bot || (currentMode == GameMode.Lan && net.IsConnected);
        private bool Frozen => ClockRuns && phase == RoundPhase.Freeze;
        private bool DesiredNight => matchActive && currentMode == GameMode.Lan && net.IsConnected && !net.IsHost ? lanNight : settings.NightMode;

        private void SetupNight()
        {
            lighting = ArenaLightingController.Ensure(gameObject);
            lighting.ApplyMode(settings.NightMode);
            darkroom = DarkroomEffect.Create(transform);
            darkroom.SetNightMode(lighting.IsNight);
            nightVision = NightVisionEffect.Create(transform);
            bot.NightMode = lighting.IsNight;
            ThrowableUtility.OnFlashbangExploded = OnFlashbang;
            ui.OnRematch = RequestRematch;

            weapons.OnLocalBreak = pos =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "break", sx = pos.x, sy = pos.y, sz = pos.z });
            };
            weapons.OnLocalUtilityThrown = (type, pos, vel) =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "utility", weapon = (int)type, sx = pos.x, sy = pos.y, sz = pos.z, vx = vel.x, vy = vel.y, vz = vel.z });
            };
            weapons.OnLocalWeaponDropped = (wIdx, ammo, pos, vel) =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "drop", weapon = wIdx, zone = ammo, sx = pos.x, sy = pos.y, sz = pos.z, vx = vel.x, vy = vel.y, vz = vel.z });
            };
            weapons.OnLocalWeaponPickedUp = pos =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "pickup", sx = pos.x, sy = pos.y, sz = pos.z });
            };
            weapons.OnLocalKnifeSwing = (heavy, hitSurf, pos, normal, surf) =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket
                    {
                        type = "knife",
                        wallbang = heavy,
                        airborne = hitSurf,
                        zone = (int)surf,
                        sx = pos.x, sy = pos.y, sz = pos.z,
                        ex = normal.x, ey = normal.y, ez = normal.z
                    });
            };
        }

        /// <summary>Keeps the arena in the mode chosen in the settings (or by the LAN host).</summary>
        private void SyncNightMode()
        {
            bool want = DesiredNight;
            if (lighting == null || lighting.IsNight == want) return;
            lighting.ApplyMode(want);
            darkroom?.SetNightMode(want);
            bot.NightMode = want;
            if (currentMode == GameMode.Lan && net.IsHost && net.IsConnected)
                net.Send(new NetPacket { type = "mode", night = want });
        }

        private void ResetMatchNight()
        {
            p1HsKills = 0; p2HsKills = 0;
            matchDmgDealt = 0f; matchDmgTaken = 0f;
            matchOver = false;
            ui.HideMatchEnd();
        }

        /// <summary>Called from StartRound.</summary>
        private void StartRoundNight()
        {
            ThrowableUtility.DestroyAll();
            NoiseBus.Clear();
            lighting?.StopBlackout(true);
            audioSys?.StopEarRing();
            phase = RoundPhase.Freeze;
            phaseTimer = FreezeTime;
            roundElapsed = 0f;
            lastFreezeShown = 0;
            nextBlackoutAt = BlackoutEvery;
            blackoutAnnounced = false;
            nextSonarAt = SonarFrom;
            sonarAnnounced = false;
            clockSyncTimer = 0f;
            blindHold = blindFade = blindPeak = glare = 0f;
            ui.SetBlindness(0f);
            ui.SetNegativeFlashBurn(0f);
            ui.ShowFreeze(0);
            if (enemyCharacter != null) enemyCharacter.SetFlashlight(false);
            if (roundNum == SideSwitchAfter + 1 && ClockRuns)
                ui.ShowBanner("Taraf değişimi", 3f);
        }

        /// <summary>True when this round is played from the other end of the arena.</summary>
        private bool SidesSwapped => roundNum > SideSwitchAfter;

        private void TickMatch(float dt)
        {
            if (!ClockRuns || matchOver)
            {
                ui.SetRoundClock(0f, false);
                ui.ShowFreeze(0);
                bot.Frozen = false;
                return;
            }

            bool clockPaused = paused && currentMode == GameMode.Bot;
            if (!clockPaused)
            {
                if (phase == RoundPhase.Freeze)
                {
                    phaseTimer -= dt;
                    int n = Mathf.CeilToInt(phaseTimer);
                    if (n != lastFreezeShown && n > 0)
                    {
                        lastFreezeShown = n;
                        audioSys.PlayCountdown(false);
                    }
                    ui.ShowFreeze(Mathf.Max(0, n));
                    if (phaseTimer <= 0f)
                    {
                        phase = RoundPhase.Live;
                        ui.ShowFreeze(0);
                        audioSys.PlayCountdown(true);
                    }
                }
                else if (phase == RoundPhase.Live && !roundOver)
                {
                    roundElapsed += dt;
                    float left = RoundTime - roundElapsed;
                    bool drivesEvents = currentMode == GameMode.Bot || (currentMode == GameMode.Lan && net.IsHost);

                    if (drivesEvents && roundElapsed >= nextBlackoutAt && left > 1f)
                    {
                        nextBlackoutAt += BlackoutEvery;
                        if (lighting != null && lighting.IsNight)
                        {
                            TriggerBlackout(BlackoutDuration);
                            if (currentMode == GameMode.Lan && net.IsConnected)
                                net.Send(new NetPacket { type = "blackout", damage = BlackoutDuration });
                        }
                    }

                    if (drivesEvents && left <= nextSonarAt && nextSonarAt > 0f)
                    {
                        nextSonarAt -= SonarEvery;
                        SonarPing();
                        if (currentMode == GameMode.Lan && net.IsConnected)
                            net.Send(new NetPacket { type = "sonar" });
                    }

                    if (left <= 0f) RoundTimedOut();
                }

                // Keep LAN client's round clock & freeze phase locked to the host.
                if (currentMode == GameMode.Lan && net.IsHost && net.IsConnected && !roundOver)
                {
                    clockSyncTimer -= dt;
                    if (clockSyncTimer <= 0f)
                    {
                        clockSyncTimer = 0.8f;
                        net.Send(new NetPacket { type = "clock", zone = (int)phase, x = phaseTimer, y = roundElapsed });
                    }
                }
            }

            bot.Frozen = phase == RoundPhase.Freeze;
            float shown = phase == RoundPhase.Freeze ? RoundTime : RoundTime - roundElapsed;
            ui.SetRoundClock(shown, true);
        }

        private void TriggerBlackout(float duration)
        {
            if (lighting == null || !lighting.IsNight) return;
            lighting.StartBlackout(duration);
            if (!blackoutAnnounced) ui.ShowBanner("Elektrik kesildi", 2f, true);
            blackoutAnnounced = true;
        }

        private void SonarPing()
        {
            if (!sonarAnnounced)
            {
                ui.ShowBanner("Sonar taraması: konumlar radarda", 2.2f);
                sonarAnnounced = true;
            }
            audioSys.PlaySonarPing();
            bool enemyAlive = currentMode == GameMode.Bot ? bot.IsAlive : lanPeerAlive;
            if (enemyAlive && enemyCharacter != null) ui.ShowSonar(enemyCharacter.transform.position);
            if (currentMode == GameMode.Bot && player.IsAlive) bot.HearSonar(player.transform.position);
        }

        /// <summary>
        /// True when the local player is actually looking toward the enemy with clear line of sight
        /// (and enough light at night). Used for the radar so enemies behind your back never light up.
        /// </summary>
        private bool CanPlayerSpotEnemy(bool enemyAlive, bool enemyFlashlightOn)
        {
            if (!enemyAlive || player == null || !player.IsAlive || player.PlayerCamera == null || enemyCharacter == null)
                return false;
            Transform cam = player.PlayerCamera.transform;
            Vector3 eye = cam.position;
            Vector3 enemyPos = enemyCharacter.transform.position;
            Vector3 enemyChest = enemyPos + Vector3.up * 1.25f;
            Vector3 to = enemyChest - eye;
            float dist = to.magnitude;
            if (dist < 0.1f) return true;
            Vector3 dir = to / dist;
            if (Vector3.Dot(cam.forward, dir) < 0.42f) return false;   // outside ~65 deg front cone

            if (lighting != null && lighting.IsNight)
            {
                bool lit = enemyFlashlightOn
                    || lighting.IsLitAt(enemyChest)
                    || ThrowableUtility.FlareNear(enemyPos, 8f)
                    || (player.NightVisionOn && dist < 24f)
                    || dist < (lighting.IsBlackout ? 4.5f : 9.5f);
                if (!lit) return false;
            }

            return ThrowableUtility.HasClearLineOfSight(eye, enemyChest, dist + 0.1f);
        }

        /// <summary>The clock ran out: whoever has more health takes the round, equal health is a draw.</summary>
        private void RoundTimedOut()
        {
            phase = RoundPhase.Over;
            if (currentMode == GameMode.Lan && !net.IsHost) return;   // the host decides and tells us

            float mine = player.IsAlive ? player.Health : 0f;
            float theirs = currentMode == GameMode.Bot ? (bot.IsAlive ? bot.Health : 0f) : Mathf.Max(0f, 100f - roundDmgDealt);
            int outcome = mine > theirs + 0.01f ? 1 : (theirs > mine + 0.01f ? -1 : 0);
            if (currentMode == GameMode.Lan)
                net.Send(new NetPacket { type = "timeout", zone = outcome == 1 ? 0 : (outcome == -1 ? 1 : 2) });
            ApplyTimeout(outcome);
        }

        /// <param name="outcome">1 = this player wins the round, -1 = loses, 0 = draw.</param>
        private void ApplyTimeout(int outcome)
        {
            if (roundOver) return;
            phase = RoundPhase.Over;
            if (outcome > 0) scores[0]++;
            else if (outcome < 0) scores[1]++;
            roundOver = true;
            UpdateMatchHeader();
            string dmgReport = $"{FormatDamageSide("Verilen", roundDmgDealt, roundHitsDealt, roundHeadshotsDealt)}  •  {FormatDamageSide("Alınan", roundDmgTaken, roundHitsTaken, roundHeadshotsTaken)}";
            ui.ShowRoundTimeout(outcome, dmgReport);
            AfterRoundEnded(outcome > 0);
        }

        /// <summary>Next round, or the match end screen once someone has 7.</summary>
        private void AfterRoundEnded(bool localWonLast)
        {
            if (scores[0] >= WinScore || scores[1] >= WinScore)
            {
                matchOver = true;
                StartCoroutine(ShowMatchEndSoon(scores[0] >= WinScore));
                return;
            }
            if (currentMode == GameMode.Bot || (currentMode == GameMode.Lan && net.IsHost))
                StartCoroutine(DelayedRoundReset());
        }

        private IEnumerator ShowMatchEndSoon(bool won)
        {
            yield return new WaitForSeconds(2.2f);
            MatchStats me = new MatchStats { Kills = p1Kills, Deaths = p1Deaths, HeadshotKills = p1HsKills, Damage = matchDmgDealt };
            MatchStats them = new MatchStats { Kills = p2Kills, Deaths = p2Deaths, HeadshotKills = p2HsKills, Damage = matchDmgTaken };
            ui.ShowMatchEnd(won, localName, enemyName, scores[0], scores[1], me, them);
            paused = false;
            UnlockCursor();
        }

        private void RequestRematch()
        {
            if (currentMode == GameMode.Lan && net.IsConnected)
                net.Send(new NetPacket { type = "rematch" });
            DoRematch();
        }

        private void DoRematch()
        {
            StopAllCoroutines();
            ResetMatchStats();
            paused = false;
            ui.ShowHud();
            StartRound(false);
            LockCursor();
        }

        // ------------------------------------------------------------------ the local player's eyes

        private void OnFlashbang(Vector3 pos)
        {
            if (player != null && player.IsAlive && player.PlayerCamera != null)
            {
                Transform cam = player.PlayerCamera.transform;
                float e = ThrowableUtility.FlashExposure(cam.position, cam.forward, pos);
                if (e > 0.02f)
                {
                    // DARKROOM 35mm: capture the live frame at flash detonation for the inverted 35mm negative burn!
                    CaptureNegativeFlashFrame();
                    // Amplify only when the flash actually hits our field of view (looking away stays clear).
                    if (player.NightVisionOn) e = Mathf.Clamp01(e * 1.55f + 0.12f);
                    blindPeak = Mathf.Max(blindPeak * (blindHold > 0f ? 1f : 0f), e);
                    blindHold = Mathf.Max(blindHold, e * 1.7f);
                    blindFade = 0.6f + e * 2.2f;
                    audioSys.PlayEarRing(e);
                }
                else if (ThrowableUtility.HasClearLineOfSight(cam.position, pos, 4.5f))
                {
                    // Close detonation behind your back: brief muffled ring, zero whiteout.
                    audioSys.PlayEarRing(0.22f);
                }
            }
            if (currentMode == GameMode.Bot && bot.IsAlive)
            {
                Vector3 eye = bot.transform.position + Vector3.up * 1.6f;
                bot.ApplyFlash(ThrowableUtility.FlashExposure(eye, bot.transform.forward, pos));
            }
        }

        /// <summary>How much the opponent's flashlight shines straight into our eyes (0..1).</summary>
        private float ComputeGlare()
        {
            if (enemyCharacter == null || !enemyCharacter.gameObject.activeInHierarchy || !enemyCharacter.FlashlightOn) return 0f;
            if (player == null || !player.IsAlive || player.PlayerCamera == null) return 0f;
            Transform beam = enemyCharacter.FlashlightTransform;
            Vector3 eye = player.PlayerCamera.transform.position;
            Vector3 to = eye - beam.position;
            float d = to.magnitude;
            if (d > WeaponSystem.FlashlightRange + 2f || d < 0.05f) return 0f;
            float angle = Vector3.Angle(beam.forward, to);
            if (angle > 16f) return 0f;
            // We must also be looking roughly at the light to be dazzled.
            float look = Vector3.Dot(player.PlayerCamera.transform.forward, -to / d);
            if (look < 0.3f) return 0f;
            foreach (RaycastHit h in Physics.RaycastAll(beam.position, to / d, d - 0.3f, ~0, QueryTriggerInteraction.Ignore))
            {
                Collider c = h.collider;
                if (c is CharacterController || c.gameObject.layer == HumanCharacter.CorpseLayer) continue;
                return 0f;
            }
            float k = Mathf.Pow(1f - angle / 16f, 1.5f) * Mathf.InverseLerp(WeaponSystem.FlashlightRange + 2f, 3f, d) * Mathf.InverseLerp(0.3f, 0.9f, look);
            return Mathf.Clamp01(k * 0.55f);
        }

        private void TickEyes(float dt)
        {
            bool nv = player != null && player.NightVisionOn;
            nightVision?.SetActive(nv);

            float targetGlare = ComputeGlare() * (nv ? 2.4f : 1f);
            if (nv && player != null && player.IsAlive && player.PlayerCamera != null)
            {
                Transform cam = player.PlayerCamera.transform;
                float flareGlare = ThrowableUtility.ComputeFlareGlare(cam.position, cam.forward) * 1.9f;
                targetGlare = Mathf.Max(targetGlare, Mathf.Clamp01(flareGlare));
            }
            glare = Mathf.MoveTowards(glare, targetGlare, dt * 3f);

            float flash = 0f;
            if (blindHold > 0f)
            {
                blindHold -= dt;
                flash = blindPeak;
            }
            else if (blindFade > 0f && blindPeak > 0f)
            {
                blindPeak = Mathf.MoveTowards(blindPeak, 0f, dt / Mathf.Max(0.1f, blindFade));
                flash = blindPeak;
            }
            ui.SetNegativeFlashBurn(flash);
            ui.SetBlindness(glare);
        }

        private void CaptureNegativeFlashFrame()
        {
            Camera main = Camera.main;
            if (main == null || ui == null) return;
            const int w = 640, h = 360;
            if (negativeFlashRT == null)
                negativeFlashRT = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "DarkroomNegativeRT" };
            if (negativeFlashTex == null)
                negativeFlashTex = new Texture2D(w, h, TextureFormat.RGB24, false) { name = "DarkroomNegativeSnap" };

            RenderTexture prevMain = main.targetTexture;
            main.targetTexture = negativeFlashRT;
            main.Render();
            main.targetTexture = prevMain;

            foreach (Camera c in FindObjectsByType<Camera>())
            {
                if (c.name != "ViewmodelCamera" || !c.enabled) continue;
                RenderTexture prevVm = c.targetTexture;
                c.targetTexture = negativeFlashRT;
                c.Render();
                c.targetTexture = prevVm;
                break;
            }

            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = negativeFlashRT;
            negativeFlashTex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            negativeFlashTex.Apply();
            RenderTexture.active = prevActive;
            ui.SetNegativeFlashTexture(negativeFlashTex);
        }

        // ------------------------------------------------------------------ LAN night packets

        private bool HandleNightPacket(NetPacket pkt)
        {
            switch (pkt.type)
            {
                case "mode":
                    lanNight = pkt.night;
                    SyncNightMode();
                    return true;
                case "utility":
                    ThrowableUtility.Spawn((UtilityType)Mathf.Clamp(pkt.weapon, 0, 2), new Vector3(pkt.sx, pkt.sy, pkt.sz), new Vector3(pkt.vx, pkt.vy, pkt.vz), false);
                    return true;
                case "break":
                    BreakNear(new Vector3(pkt.sx, pkt.sy, pkt.sz));
                    return true;
                case "timeout":
                    // zone: 0 host won, 1 joiner won, 2 draw. We are the joiner here.
                    ApplyTimeout(pkt.zone == 2 ? 0 : (pkt.zone == 1 ? 1 : -1));
                    return true;
                case "rematch":
                    DoRematch();
                    return true;
                case "clock":
                    if (currentMode == GameMode.Lan && !net.IsHost && !roundOver)
                    {
                        RoundPhase hostPhase = (RoundPhase)Mathf.Clamp(pkt.zone, 0, 2);
                        if (hostPhase != phase)
                        {
                            phase = hostPhase;
                            if (phase == RoundPhase.Live) ui.ShowFreeze(0);
                        }
                        if (Mathf.Abs(phaseTimer - pkt.x) > 0.25f) phaseTimer = pkt.x;
                        if (Mathf.Abs(roundElapsed - pkt.y) > 0.25f) roundElapsed = pkt.y;
                    }
                    return true;
                case "blackout":
                    if (currentMode == GameMode.Lan && !net.IsHost)
                        TriggerBlackout(pkt.damage > 0f ? pkt.damage : BlackoutDuration);
                    return true;
                case "sonar":
                    if (currentMode == GameMode.Lan && !net.IsHost)
                        SonarPing();
                    return true;
                case "drop":
                    weapons.SpawnRemoteDroppedWeapon(pkt.weapon, pkt.zone, new Vector3(pkt.sx, pkt.sy, pkt.sz), new Vector3(pkt.vx, pkt.vy, pkt.vz));
                    return true;
                case "pickup":
                    weapons.RemoveDroppedWeaponNear(new Vector3(pkt.sx, pkt.sy, pkt.sz));
                    return true;
                case "knife":
                    weapons.ReplayRemoteKnifeSlash(pkt.wallbang, pkt.airborne, new Vector3(pkt.sx, pkt.sy, pkt.sz), new Vector3(pkt.ex, pkt.ey, pkt.ez), (SurfaceType)pkt.zone);
                    return true;
            }
            return false;
        }

        /// <summary>The other player broke a lamp, window or tire near this point.</summary>
        private static void BreakNear(Vector3 p)
        {
            BreakableLight bestLamp = null;
            float bestL = 0.8f;
            foreach (BreakableLight l in FindObjectsByType<BreakableLight>())
            {
                if (l.IsBroken) continue;
                Collider c = l.GetComponent<Collider>();
                float d = c != null ? Vector3.Distance(c.ClosestPoint(p), p) : Vector3.Distance(l.transform.position, p);
                if (d < bestL) { bestL = d; bestLamp = l; }
            }
            BreakableGlass bestGlass = null;
            float bestG = 0.8f;
            foreach (BreakableGlass g in FindObjectsByType<BreakableGlass>())
            {
                if (g.IsBroken) continue;
                Collider c = g.GetComponent<Collider>();
                float d = c != null ? Vector3.Distance(c.ClosestPoint(p), p) : Vector3.Distance(g.transform.position, p);
                if (d < bestG) { bestG = d; bestGlass = g; }
            }
            PoppableTire bestTire = null;
            float bestT = 0.8f;
            foreach (PoppableTire t in FindObjectsByType<PoppableTire>())
            {
                if (t.IsPopped) continue;
                Collider c = t.GetComponent<Collider>();
                float d = c != null ? Vector3.Distance(c.ClosestPoint(p), p) : Vector3.Distance(t.transform.position, p);
                if (d < bestT) { bestT = d; bestTire = t; }
            }
            if (bestLamp != null && bestL <= bestG && bestL <= bestT) bestLamp.Break(p, Vector3.up);
            else if (bestGlass != null && bestG <= bestT) bestGlass.Shatter(p, Vector3.down);
            else if (bestTire != null) bestTire.Pop(p, Vector3.up);
        }

        /// <summary>The LAN opponent's light, glass steps; called every frame while connected.</summary>
        private void TickLanNight(float dt, bool remoteFlashlight, bool moving)
        {
            enemyLightToggleCooldown = Mathf.Max(0f, enemyLightToggleCooldown - dt);
            if (enemyCharacter.FlashlightOn != remoteFlashlight)
            {
                enemyCharacter.SetFlashlight(remoteFlashlight);
                if (enemyLightToggleCooldown <= 0f)
                {
                    audioSys.PlayFlashlightToggleAt(enemyCharacter.transform.position + Vector3.up * 1.4f);
                    enemyLightToggleCooldown = 0.1f;
                }
            }
            if (moving && BreakableGlass.IsDebrisAt(enemyCharacter.transform.position))
            {
                lanGlassTimer -= dt;
                if (lanGlassTimer <= 0f)
                {
                    lanGlassTimer = 0.4f;
                    audioSys.PlayGlassCrunchAt(enemyCharacter.transform.position);
                }
            }
        }

        private float lanGlassTimer;
    }
}
