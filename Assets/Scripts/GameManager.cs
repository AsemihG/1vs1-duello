using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace TacticalArena
{
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (FindAnyObjectByType<GameManager>() == null)
            {
                GameObject gm = new GameObject("GameManager");
                gm.AddComponent<GameManager>();
            }
        }

        private GameSettingsData settings;
        private ProceduralAudio audioSys;
        private LanNetworkManager net;
        private GameUIManager ui;
        private PlayerController player;
        private WeaponSystem weapons;
        private BotAI bot;
        private HumanCharacter enemyCharacter;

        private enum GameMode { None, Bot, Lan }
        private GameMode currentMode = GameMode.None;

        private bool matchActive;
        private bool paused;
        private bool roundOver;
        private int roundNum = 1;
        private int[] scores = { 0, 0 };
        private int p1Kills, p1Deaths;
        private int p2Kills, p2Deaths;
        private float roundDmgDealt, roundDmgTaken;
        private int roundHitsDealt, roundHeadshotsDealt;
        private int roundHitsTaken, roundHeadshotsTaken;
        private string localName = GameSettingsData.DefaultPlayerName;
        private string enemyName = "Bot";

        // LAN remote interpolation state
        private Vector3 lanTargetPos;
        private float lanYaw, lanPitch, lanInspect, lanWalkPhase;
        private bool lanCrouch, lanPeerAlive = true, lanFlashlight;
        private int lanWeapon;
        private float lastLanSend;
        private float lanStepTimer;
        private bool lastLanHitAirborne;
        private float lastEnemyShotTime = -99f;

        private void Start()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            settings = GameSettingsData.Load();
            audioSys = gameObject.AddComponent<ProceduralAudio>();
            net = gameObject.AddComponent<LanNetworkManager>();
            ui = gameObject.AddComponent<GameUIManager>();

            SetupPlayer();
            SetupEnemy();
            SetupCallbacks();
            SetupNight();

            ui.Initialize(settings);
            UnlockCursor();
        }

        private void SetupPlayer()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.nearClipPlane = 0.04f;
            cam.fieldOfView = 75f;
            cam.cullingMask &= ~(1 << WeaponSystem.ViewmodelLayer);

            GameObject pGo = new GameObject("Player");
            pGo.transform.position = ArenaInfo.PlayerSpawn;
            player = pGo.AddComponent<PlayerController>();
            player.Settings = settings;

            cam.transform.SetParent(pGo.transform, false);
            cam.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            cam.transform.localRotation = Quaternion.identity;

            // URP Overlay Camera for first-person weapon & hands (prevents weapon clipping into crates/walls!)
            GameObject vmCamGo = new GameObject("ViewmodelCamera");
            vmCamGo.transform.SetParent(cam.transform, false);
            Camera vmCam = vmCamGo.AddComponent<Camera>();
            vmCam.cullingMask = 1 << WeaponSystem.ViewmodelLayer;
            vmCam.fieldOfView = 62f;
            vmCam.nearClipPlane = 0.01f;
            vmCam.farClipPlane = 8f;
            vmCam.clearFlags = CameraClearFlags.Depth;
            UniversalAdditionalCameraData vmData = vmCam.GetUniversalAdditionalCameraData();
            vmData.renderType = CameraRenderType.Overlay;
            vmData.renderPostProcessing = true;
            vmData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            UniversalAdditionalCameraData baseData = cam.GetUniversalAdditionalCameraData();
            baseData.renderType = CameraRenderType.Base;
            // Run post-processing once on the top overlay camera so ACES, Bloom and Night Vision
            // grade world + viewmodel together without double tonemapping.
            baseData.renderPostProcessing = false;
            if (!baseData.cameraStack.Contains(vmCam))
                baseData.cameraStack.Add(vmCam);

            weapons = pGo.AddComponent<WeaponSystem>();
            weapons.Settings = settings;
            weapons.InitializeViewmodel(cam);
            player.PlayerCamera = cam;
            player.Weapons = weapons;
        }

        private void SetupEnemy()
        {
            GameObject eGo = new GameObject("EnemyCharacter");
            eGo.transform.position = ArenaInfo.EnemySpawn;

            enemyCharacter = eGo.AddComponent<HumanCharacter>();
            enemyCharacter.Build(new Color(0.72f, 0.14f, 0.14f), "enemy", OnEnemyZoneHit);

            bot = eGo.AddComponent<BotAI>();
            bot.Character = enemyCharacter;
            bot.WeaponFX = weapons;

            eGo.SetActive(false);
        }

        private void SetupCallbacks()
        {
            ui.OnStartBotMatch = StartBotMatch;
            ui.OnHostLanMatch = HostLanMatch;
            ui.OnJoinLanMatch = JoinLanMatch;
            ui.OnResumeGame = () => { paused = false; ui.ShowHud(); LockCursor(); };
            ui.OnReturnToMainMenu = ReturnToMainMenu;
            ui.OnQuitGame = QuitGame;

            player.OnPlayerDamaged = OnLocalPlayerHit;
            player.OnPlayerLanded = (surf) =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "land", zone = (int)surf });
            };
            bot.OnBotFired = (_) => lastEnemyShotTime = Time.time;

            weapons.OnLocalWeaponSwitched = (wIdx) =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "equip", weapon = wIdx });
            };

            weapons.OnLocalReloadStarted = (wIdx) =>
            {
                if (currentMode == GameMode.Lan && net.IsConnected)
                    net.Send(new NetPacket { type = "reload", weapon = wIdx });
            };

            weapons.OnLocalHitEnemy = (zone, dmg, wb) =>
            {
                roundDmgDealt += dmg;
                matchDmgDealt += dmg;
                roundHitsDealt++;
                if (zone == HitZoneType.Head) roundHeadshotsDealt++;
                ui.ShowHitFeedback(zone, dmg, wb);
                if (currentMode == GameMode.Lan)
                {
                    net.Send(new NetPacket { type = "hit", damage = dmg, zone = (int)zone, wallbang = wb, airborne = !player.IsGrounded });
                }
            };

            weapons.OnLocalShotFired = (start, end, wb, holePts, holeNorms) =>
            {
                if (currentMode != GameMode.Lan || !net.IsConnected) return;
                float[] pts = new float[holePts.Count * 3];
                float[] nrms = new float[holeNorms.Count * 3];
                for (int i = 0; i < holePts.Count; i++)
                {
                    pts[i * 3] = holePts[i].x; pts[i * 3 + 1] = holePts[i].y; pts[i * 3 + 2] = holePts[i].z;
                    nrms[i * 3] = holeNorms[i].x; nrms[i * 3 + 1] = holeNorms[i].y; nrms[i * 3 + 2] = holeNorms[i].z;
                }
                net.Send(new NetPacket
                {
                    type = "shot",
                    weapon = weapons.ActiveWeapon,
                    sx = start.x, sy = start.y, sz = start.z,
                    ex = end.x, ey = end.y, ez = end.z,
                    wallbang = wb,
                    hPts = pts,
                    hNorms = nrms
                });
            };

            net.OnPeerJoined = (peerName) =>
            {
                enemyName = peerName;
                lanPeerAlive = true;
                enemyCharacter.gameObject.SetActive(true);
                ui.AddKillfeed($"{peerName} odaya katıldı");
                // The host's arena mode is the match's mode.
                if (net.IsHost) net.Send(new NetPacket { type = "mode", night = settings.NightMode });
                ResetMatchStats();
                StartRound(false);
            };

            net.OnPeerDisconnected = () =>
            {
                if (currentMode != GameMode.Lan) return;
                enemyName = "Bekleniyor";
                enemyCharacter.gameObject.SetActive(false);
                ui.AddKillfeed("Rakip odadan ayrıldı");
                UpdateMatchHeader();
            };

            net.OnPacketReceived = HandleLanPacket;
        }

        private void ResetMatchStats()
        {
            scores[0] = 0; scores[1] = 0;
            p1Kills = 0; p1Deaths = 0;
            p2Kills = 0; p2Deaths = 0;
            roundNum = 1;
            ResetMatchNight();
        }

        private void StartBotMatch(BotDifficulty diff)
        {
            net.StopNetwork();
            currentMode = GameMode.Bot;
            localName = settings.PlayerName;
            bot.SetDifficulty(diff);
            enemyName = "Bot, " + bot.GetLabel();
            ResetMatchStats();
            matchActive = true;
            paused = false;

            enemyCharacter.gameObject.SetActive(true);
            ui.ShowHud();
            StartRound(false);
            LockCursor();
        }

        private void HostLanMatch(string myName)
        {
            localName = string.IsNullOrEmpty(myName) ? "Host" : myName.Trim();
            if (!net.StartHost(localName))
            {
                ui.SetLanStatus("Oda açılamadı. Bu bilgisayarda başka bir oda açık olabilir.", false);
                return;
            }
            currentMode = GameMode.Lan;
            enemyName = "Bekleniyor";
            ResetMatchStats();
            matchActive = true;
            paused = false;

            enemyCharacter.gameObject.SetActive(false);
            ui.ShowHud();
            ui.AddKillfeed("Oda açık. Arkadaşın gelene kadar alıştırma yapabilirsin");
            StartRound(false);
            LockCursor();
        }

        private void JoinLanMatch(string ip, string myName)
        {
            localName = string.IsNullOrEmpty(myName) ? "Oyuncu" : myName.Trim();
            if (!net.JoinHost(ip, localName))
            {
                ui.SetLanStatus($"Bağlanamadı: {ip}. Oda açık mı, aynı ağda mısınız?", true);
                return;
            }
            currentMode = GameMode.Lan;
            enemyName = "Rakip";
            ResetMatchStats();
            matchActive = true;
            paused = false;

            enemyCharacter.gameObject.SetActive(true);
            ui.ShowHud();
            StartRound(false);
            LockCursor();
        }

        private void StartRound(bool increment)
        {
            StopAllCoroutines();
            roundOver = false;
            roundDmgDealt = 0f; roundDmgTaken = 0f;
            roundHitsDealt = 0; roundHeadshotsDealt = 0;
            roundHitsTaken = 0; roundHeadshotsTaken = 0;
            if (increment) roundNum++;

            bool isP1Side = currentMode != GameMode.Lan || net.IsHost;
            if (SidesSwapped) isP1Side = !isP1Side;
            Vector3 pSpawn = isP1Side ? ArenaInfo.PlayerSpawn : ArenaInfo.EnemySpawn;
            float pYaw = isP1Side ? 0f : 180f;
            Vector3 eSpawn = isP1Side ? ArenaInfo.EnemySpawn : ArenaInfo.PlayerSpawn;
            float eYaw = isP1Side ? 180f : 0f;

            player.ResetAt(pSpawn, pYaw);
            ArenaInfo.ResetBreakables();
            lastEnemyShotTime = -99f;

            if (currentMode == GameMode.Bot)
            {
                bot.enabled = true;
                bot.ResetAt(eSpawn, eYaw);
            }
            else if (currentMode == GameMode.Lan)
            {
                bot.enabled = false;
                lanTargetPos = eSpawn;
                lanYaw = eYaw;
                lanPeerAlive = net.IsConnected;
                enemyCharacter.transform.position = eSpawn;
                enemyCharacter.transform.rotation = Quaternion.Euler(0, eYaw, 0);
                enemyCharacter.gameObject.SetActive(net.IsConnected);
            }

            StartRoundNight();
            ui.HideRoundResult();
            UpdateMatchHeader();
        }

        private void UpdateMatchHeader()
        {
            ui.UpdateMatchInfo(localName, enemyName, scores[0], scores[1], roundNum, currentMode == GameMode.Lan);
            ui.UpdateScoreboard(p1Kills, p1Deaths, p2Kills, p2Deaths);
        }

        private void OnEnemyZoneHit(float dmg, HitZoneType zone, bool wallbang)
        {
            if (currentMode != GameMode.Bot || !bot.IsAlive || roundOver) return;
            bot.Health = Mathf.Max(0f, bot.Health - dmg);
            bot.ApplyTagging(0.32f, zone == HitZoneType.Legs ? 0.44f : 0.54f);
            if (bot.Health <= 0f)
            {
                bot.IsAlive = false;
                bool hs = zone == HitZoneType.Head;
                DropEnemy(zone);
                audioSys.PlayKillConfirm(hs);
                ui.ShowKillBadge(hs, enemyName);
                scores[0]++;
                p1Kills++;
                p2Deaths++;
                if (hs) p1HsKills++;
                bool airborneKill = player != null && !player.IsGrounded;
                ui.AddKill(localName, enemyName, weapons.ActiveWeapon, true, zone, wallbang, airborneKill);
                EndRound(true, hs && !wallbang);
            }
        }

        private void DropEnemy(HitZoneType zone)
        {
            Vector3 away = enemyCharacter.transform.position - player.transform.position;
            away.y = 0f;
            enemyCharacter.SpawnCorpse(away.normalized * (zone == HitZoneType.Head ? 2.6f : 1.8f));
            enemyCharacter.gameObject.SetActive(false);
        }

        private void OnLocalPlayerHit(float dmg, HitZoneType zone, bool wallbang)
        {
            if (!player.IsAlive || roundOver) return;
            roundDmgTaken += dmg;
            matchDmgTaken += dmg;
            roundHitsTaken++;
            if (zone == HitZoneType.Head) roundHeadshotsTaken++;
            player.Health = Mathf.Max(0f, player.Health - dmg);
            player.ApplyTagging(0.32f, zone == HitZoneType.Legs ? 0.44f : 0.54f);
            player.ApplyAimPunch(zone);
            ui.TriggerDamageFlash();
            if (enemyCharacter != null && player.PlayerCamera != null)
            {
                Vector3 fwd = player.PlayerCamera.transform.forward;
                fwd.y = 0f;
                Vector3 toAttacker = enemyCharacter.transform.position - player.transform.position;
                toAttacker.y = 0f;
                if (fwd.sqrMagnitude > 0.001f && toAttacker.sqrMagnitude > 0.001f)
                {
                    float angle = Vector3.SignedAngle(fwd.normalized, toAttacker.normalized, Vector3.up);
                    ui.ShowDamageDirection(angle);
                }
            }
            if (zone == HitZoneType.Head) audioSys.PlayHeadshot();
            else audioSys.PlayBodyHit();

            if (player.Health <= 0f)
            {
                player.IsAlive = false;
                scores[1]++;
                p2Kills++;
                p1Deaths++;
                if (zone == HitZoneType.Head) p2HsKills++;
                int killerWep = currentMode == GameMode.Lan ? lanWeapon : (bot != null ? bot.ActiveWeapon : 0);
                bool killerAirborne = currentMode == GameMode.Lan ? lastLanHitAirborne : (bot != null && bot.IsAirborne);
                ui.AddKill(enemyName, localName, killerWep, false, zone, wallbang, killerAirborne);
                if (currentMode == GameMode.Lan)
                    net.Send(new NetPacket { type = "killed", zone = (int)zone, wallbang = wallbang, airborne = lastLanHitAirborne });
                EndRound(false, zone == HitZoneType.Head && !wallbang);
            }
        }

        private void HandleLanPacket(NetPacket pkt)
        {
            if (pkt.type == "state")
            {
                lanTargetPos = new Vector3(pkt.x, pkt.y, pkt.z);
                lanYaw = pkt.yaw;
                lanPitch = pkt.pitch;
                lanCrouch = pkt.crouch;
                lanWeapon = pkt.weapon;
                lanInspect = pkt.inspect;
                lanFlashlight = pkt.flashlight;
            }
            else if (pkt.type == "shot")
            {
                lastEnemyShotTime = Time.time;
                Vector3 shotPos = new Vector3(pkt.sx, pkt.sy, pkt.sz);
                Vector3 endPos = new Vector3(pkt.ex, pkt.ey, pkt.ez);
                audioSys.PlayWeaponShotAt(pkt.weapon, shotPos);
                if (pkt.weapon != 2 && enemyCharacter != null)
                {
                    ArenaLightingController.SpawnMuzzleLight(enemyCharacter.GetMuzzlePosition());
                    enemyCharacter.TriggerShotKick();
                    if (lighting != null && lighting.IsNight)
                        AcousticRipple.Spawn(enemyCharacter.transform.position, 3.4f, new Color(AcousticRipple.AlertCrimson.r, AcousticRipple.AlertCrimson.g, AcousticRipple.AlertCrimson.b, 0.72f), 0.75f);
                }
                if (pkt.weapon != 2) NoiseBus.Emit(shotPos, 60f, NoiseKind.Gunshot, false);
                if (pkt.weapon != 2 && enemyCharacter != null)
                    weapons.SpawnWorldShellCasing(shotPos, enemyCharacter.transform.right, Vector3.up, pkt.weapon == 1);
                weapons.SpawnTracer(shotPos, endPos, pkt.wallbang ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.35f, 0.35f));
                if (pkt.weapon != 2 && player != null && player.PlayerCamera != null)
                    TryPlayBulletWhiz(shotPos, endPos, player.PlayerCamera.transform.position);
                if (pkt.hPts != null && pkt.hNorms != null)
                {
                    int cnt = Mathf.Min(pkt.hPts.Length, pkt.hNorms.Length) / 3;
                    for (int i = 0; i < cnt; i++)
                    {
                        Vector3 pt = new Vector3(pkt.hPts[i * 3], pkt.hPts[i * 3 + 1], pkt.hPts[i * 3 + 2]);
                        Vector3 nm = new Vector3(pkt.hNorms[i * 3], pkt.hNorms[i * 3 + 1], pkt.hNorms[i * 3 + 2]);
                        weapons.SpawnBulletHole(pt, nm);
                    }
                }
            }
            else if (pkt.type == "hit")
            {
                lastLanHitAirborne = pkt.airborne;
                OnLocalPlayerHit(pkt.damage, (HitZoneType)pkt.zone, pkt.wallbang);
            }
            else if (pkt.type == "killed")
            {
                if (roundOver) return;
                lanPeerAlive = false;
                HitZoneType z = (HitZoneType)pkt.zone;
                bool hs = z == HitZoneType.Head;
                DropEnemy(z);
                audioSys.PlayKillConfirm(hs);
                ui.ShowKillBadge(hs, enemyName);
                scores[0]++;
                p1Kills++;
                p2Deaths++;
                if (hs) p1HsKills++;
                ui.AddKill(localName, enemyName, weapons.ActiveWeapon, true, z, pkt.wallbang, pkt.airborne);
                EndRound(true, hs && !pkt.wallbang);
            }
            else if (pkt.type == "reload")
            {
                if (enemyCharacter != null)
                    audioSys.PlayReloadAt(pkt.weapon, enemyCharacter.transform.position + Vector3.up * 1.3f);
            }
            else if (pkt.type == "equip")
            {
                if (enemyCharacter != null)
                    audioSys.PlayWeaponSwitchAt(pkt.weapon, enemyCharacter.transform.position + Vector3.up * 1.3f);
            }
            else if (pkt.type == "land")
            {
                if (enemyCharacter != null)
                    audioSys.PlayLandingAt(enemyCharacter.transform.position, (SurfaceType)pkt.zone);
            }
            else if (pkt.type == "round_reset")
            {
                StartRound(true);
            }
            else HandleNightPacket(pkt);
        }

        public static void TryPlayBulletWhiz(Vector3 start, Vector3 end, Vector3 listenerPos)
        {
            Vector3 ab = end - start;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 4.0f) return;
            float t = Mathf.Clamp01(Vector3.Dot(listenerPos - start, ab) / lenSq);
            if (t < 0.08f) return; // Don't whiz right at shooter's muzzle
            Vector3 closest = start + ab * t;
            float dist = Vector3.Distance(closest, listenerPos);
            if (dist >= 0.25f && dist <= 2.75f)
                ProceduralAudio.Instance?.PlayBulletWhizAt(closest, dist);
        }

        private static string FormatDamageSide(string label, float dmg, int hits, int hs)
        {
            int d = Mathf.RoundToInt(dmg);
            if (hits <= 0) return $"{label}: 0";
            string detail = hs > 0 && hs == hits
                ? $"{hs} kafa"
                : (hs > 0 ? $"{hits} isabet, {hs} kafa" : $"{hits} isabet");
            return $"{label}: {d} ({detail})";
        }

        private void EndRound(bool won, bool headshot)
        {
            roundOver = true;
            UpdateMatchHeader();
            string dmgReport = $"{FormatDamageSide("Verilen", roundDmgDealt, roundHitsDealt, roundHeadshotsDealt)}  •  {FormatDamageSide("Alınan", roundDmgTaken, roundHitsTaken, roundHeadshotsTaken)}";
            ui.ShowRoundResult(won, headshot, dmgReport);
            phase = RoundPhase.Over;
            AfterRoundEnded(won);
        }

        private IEnumerator DelayedRoundReset()
        {
            yield return new WaitForSeconds(2.2f);
            if (currentMode == GameMode.Lan && net.IsConnected)
                net.Send(new NetPacket { type = "round_reset" });
            StartRound(true);
        }

        private void Update()
        {
            SyncNightMode();
            if (!matchActive) return;

            if (matchOver)
            {
                // Keep flash fade smooth until the match end card actually opens.
                if (ui.MatchEndVisible)
                {
                    ui.SetBlindness(0f);
                    nightVision?.SetActive(false);
                }
                else
                {
                    TickEyes(Time.deltaTime);
                }
                player.Tick(Time.deltaTime, false, false);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                paused = !paused;
                if (paused)
                {
                    ui.SetPaused(true);
                    UnlockCursor();
                }
                else
                {
                    ui.ShowHud();
                    LockCursor();
                }
            }

            // Re-lock cursor automatically on click if focus was lost (e.g. Alt+Tab)
            if (!paused && Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                LockCursor();
            }

            bool showTab = !paused && Keyboard.current != null && Keyboard.current.tabKey.isPressed;
            ui.SetScoreboardVisible(showTab);

            float dt = Time.deltaTime;
            bool canControl = !paused && Cursor.lockState == CursorLockMode.Locked;
            TickMatch(dt);
            player.Tick(dt, canControl, !Frozen && !roundOver);
            ui.UpdatePlayerHud(player, weapons);
            ui.UpdateNightHud(player, weapons, lighting != null && lighting.IsNight);
            TickEyes(dt);

            if (currentMode == GameMode.Bot)
            {
                bot.RoundOver = roundOver;
                if (!paused) bot.Tick(dt, player);
                bool inSight = CanPlayerSpotEnemy(bot.IsAlive, bot.FlashlightOn);
                ui.UpdateRadar(player.transform.position, player.Yaw, enemyCharacter.transform.position, bot.IsAlive, inSight, Time.time - lastEnemyShotTime);
            }
            else if (currentMode == GameMode.Lan && net.IsConnected)
            {
                if (lanPeerAlive)
                {
                    float dist = Vector3.Distance(enemyCharacter.transform.position, lanTargetPos);
                    enemyCharacter.transform.position = Vector3.Lerp(enemyCharacter.transform.position, lanTargetPos, dt * 16f);
                    enemyCharacter.transform.rotation = Quaternion.Slerp(enemyCharacter.transform.rotation, Quaternion.Euler(0, lanYaw, 0), dt * 16f);
                    bool moving = dist > 0.03f;
                    if (moving)
                    {
                        lanWalkPhase += dt * 9f;
                        if (!lanCrouch)
                        {
                            lanStepTimer -= dt;
                            if (lanStepTimer <= 0f)
                            {
                                lanStepTimer = 0.40f;
                                audioSys.PlayFootstepAt(enemyCharacter.transform.position, SurfaceType.Dirt);
                                if (lighting != null && lighting.IsNight)
                                    AcousticRipple.Spawn(enemyCharacter.transform.position, 1.85f, new Color(AcousticRipple.SonarCyan.r, AcousticRipple.SonarCyan.g, AcousticRipple.SonarCyan.b, 0.48f), 0.85f);
                            }
                        }
                    }
                    enemyCharacter.UpdatePose(lanCrouch, lanWalkPhase, moving ? 1f : 0f, lanWeapon, lanPitch, lanInspect);
                    TickLanNight(dt, lanFlashlight, moving);
                }
                bool inSight = CanPlayerSpotEnemy(lanPeerAlive, lanFlashlight);
                ui.UpdateRadar(player.transform.position, player.Yaw, enemyCharacter.transform.position, lanPeerAlive, inSight, Time.time - lastEnemyShotTime);

                if (Time.time - lastLanSend > 0.033f)
                {
                    lastLanSend = Time.time;
                    net.Send(new NetPacket
                    {
                        type = "state",
                        x = player.transform.position.x,
                        y = player.transform.position.y,
                        z = player.transform.position.z,
                        yaw = player.Yaw,
                        pitch = player.Pitch,
                        crouch = player.IsCrouching,
                        weapon = weapons.ActiveWeapon,
                        inspect = weapons.InspectTimer,
                        flashlight = weapons.FlashlightActive
                    });
                }
            }
        }

        private void ReturnToMainMenu()
        {
            StopAllCoroutines();
            net.StopNetwork();
            ThrowableUtility.DestroyAll();
            lighting?.StopBlackout(true);
            nightVision?.SetActive(false);
            audioSys?.StopEarRing();
            ui.SetBlindness(0f);
            ui.SetRoundClock(0f, false);
            ui.ShowFreeze(0);
            matchOver = false;
            lanNight = true;
            matchActive = false;
            paused = false;
            roundOver = false;
            currentMode = GameMode.None;
            if (enemyCharacter != null) enemyCharacter.gameObject.SetActive(false);
            if (weapons != null) weapons.ClearBulletHoles();
            UnlockCursor();
        }

        private void QuitGame()
        {
            net.StopNetwork();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
