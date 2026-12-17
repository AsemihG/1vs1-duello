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
        private NightVisionEffect nightVision;
        private RoundPhase phase = RoundPhase.Over;
        private float phaseTimer;
        private float roundElapsed;
        private int lastFreezeShown;
        private float nextBlackoutAt;
        private bool blackoutAnnounced;
        private float nextSonarAt;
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
        }

        /// <summary>Keeps the arena in the mode chosen in the settings (or by the LAN host).</summary>
        private void SyncNightMode()
        {
            bool want = DesiredNight;
            if (lighting == null || lighting.IsNight == want) return;
            lighting.ApplyMode(want);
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
            phase = RoundPhase.Freeze;
            phaseTimer = FreezeTime;
            roundElapsed = 0f;
            lastFreezeShown = 0;
            nextBlackoutAt = BlackoutEvery;
            blackoutAnnounced = false;
            nextSonarAt = SonarFrom;
            blindHold = blindFade = blindPeak = glare = 0f;
            ui.SetBlindness(0f);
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

                    if (roundElapsed >= nextBlackoutAt && left > 1f)
                    {
                        nextBlackoutAt += BlackoutEvery;
                        if (lighting != null && lighting.IsNight)
                        {
                            lighting.StartBlackout(BlackoutDuration);
                            // Full banner the first time; after that the flicker says enough.
                            if (!blackoutAnnounced) ui.ShowBanner("Elektrik kesildi", 2f, true);
                            blackoutAnnounced = true;
                        }
                    }

                    if (left <= nextSonarAt && nextSonarAt > 0f)
                    {
                        if (Mathf.Approximately(nextSonarAt, SonarFrom)) ui.ShowBanner("Sonar taraması: konumlar radarda", 2.2f);
                        nextSonarAt -= SonarEvery;
                        SonarPing();
                    }

                    if (left <= 0f) RoundTimedOut();
                }
            }

            bot.Frozen = phase == RoundPhase.Freeze;
            float shown = phase == RoundPhase.Freeze ? RoundTime : RoundTime - roundElapsed;
            ui.SetRoundClock(shown, true);
        }

        private void SonarPing()
        {
            audioSys.PlaySonarPing();
            bool enemyAlive = currentMode == GameMode.Bot ? bot.IsAlive : lanPeerAlive;
            if (enemyAlive && enemyCharacter != null) ui.ShowSonar(enemyCharacter.transform.position);
            if (currentMode == GameMode.Bot && player.IsAlive) bot.HearSonar(player.transform.position);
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
                if (player.NightVisionOn) e = Mathf.Clamp01(e * 1.6f + 0.15f);   // amplified light burns in
                if (e > 0.02f)
                {
                    blindPeak = Mathf.Max(blindPeak * (blindHold > 0f ? 1f : 0f), e);
                    blindHold = Mathf.Max(blindHold, e * 1.7f);
                    blindFade = 0.6f + e * 2.2f;
                    audioSys.PlayEarRing(e);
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

            glare = Mathf.MoveTowards(glare, ComputeGlare() * (nv ? 2.4f : 1f), dt * 3f);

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
            ui.SetBlindness(Mathf.Max(flash, glare));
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
            }
            return false;
        }

        /// <summary>The other player broke a lamp or a window near this point.</summary>
        private static void BreakNear(Vector3 p)
        {
            BreakableLight bestLamp = null;
            float best = 0.8f;
            foreach (BreakableLight l in FindObjectsByType<BreakableLight>())
            {
                if (l.IsBroken) continue;
                Collider c = l.GetComponent<Collider>();
                float d = c != null ? Vector3.Distance(c.ClosestPoint(p), p) : Vector3.Distance(l.transform.position, p);
                if (d < best) { best = d; bestLamp = l; }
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
            if (bestLamp != null && best <= bestG) bestLamp.Break(p, Vector3.up);
            else if (bestGlass != null) bestGlass.Shatter(p, Vector3.down);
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
