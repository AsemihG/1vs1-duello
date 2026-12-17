using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TacticalArena
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Camera PlayerCamera;
        public WeaponSystem Weapons;
        public GameSettingsData Settings;

        public float Health { get; set; } = 100f;
        public bool IsAlive { get; set; } = true;
        public bool IsGrounded => cc != null && cc.isGrounded;
        public bool IsCrouching { get; private set; }
        public bool IsSlowWalking { get; private set; }
        public float CurrentMoveSpeed { get; private set; }
        public float CurrentSpeedRatio => Mathf.Clamp01(CurrentMoveSpeed / 4.4f);
        public float MoveFwdInput { get; private set; }
        public float MoveRightInput { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }

        public Action<float, HitZoneType, bool> OnPlayerDamaged;
        public Action<SurfaceType> OnPlayerLanded;

        // Short-battery night vision (N): 4 s of use, slow recharge.
        public const float NightVisionSeconds = 4f;
        public const float NightVisionRechargeSeconds = 12f;
        public bool NightVisionOn { get; private set; }
        public float NightVisionBattery { get; private set; } = 1f;
        public Vector3 Velocity => planarVel + Vector3.up * verticalVel;
        private float glassStepTimer;

        private CharacterController cc;
        private Vector3 planarVel;
        private float verticalVel;
        private float eyeHeight = 1.62f;
        private bool crouchToggled;
        private float stepTimer;
        private bool wasGrounded = true;
        private bool wasCrouching;
        private float tagTimer;
        private float tagSpeedMult = 1f;
        private float aimPunchPitch;
        private float aimPunchYaw;

        private Transform headColTf, bodyColTf, legsColTf;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.radius = 0.34f;
            cc.height = 1.80f;
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.stepOffset = 0.35f;

            CreateLocalHitboxes();
        }

        private void CreateLocalHitboxes()
        {
            GameObject MakeHitCol(string n, Vector3 pos, Vector3 scale, bool isSphere, HitZoneType zone)
            {
                GameObject go = new GameObject(n);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = pos;
                if (isSphere)
                {
                    SphereCollider sc = go.AddComponent<SphereCollider>();
                    sc.radius = scale.x;
                    sc.isTrigger = true;
                }
                else
                {
                    CapsuleCollider cap = go.AddComponent<CapsuleCollider>();
                    cap.radius = scale.x;
                    cap.height = scale.y;
                    cap.isTrigger = true;
                }
                HitboxZone hz = go.AddComponent<HitboxZone>();
                hz.Zone = zone;
                hz.OwnerId = "local";
                hz.OnZoneHit = (dmg, z, wb) => OnPlayerDamaged?.Invoke(dmg, z, wb);
                return go;
            }

            headColTf = MakeHitCol("LocalHit_Head", new Vector3(0, 1.62f, 0), new Vector3(0.20f, 0, 0), true, HitZoneType.Head).transform;
            bodyColTf = MakeHitCol("LocalHit_Body", new Vector3(0, 1.14f, 0), new Vector3(0.24f, 0.66f, 0), false, HitZoneType.Body).transform;
            legsColTf = MakeHitCol("LocalHit_Legs", new Vector3(0, 0.42f, 0), new Vector3(0.20f, 0.84f, 0), false, HitZoneType.Legs).transform;
        }

        public void ResetAt(Vector3 pos, float yawDeg)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;

            Yaw = yawDeg;
            Pitch = 0f;
            planarVel = Vector3.zero;
            verticalVel = 0f;
            stepTimer = 0f;
            wasGrounded = true;
            wasCrouching = false;
            tagTimer = 0f;
            tagSpeedMult = 1f;
            aimPunchPitch = 0f;
            aimPunchYaw = 0f;
            Health = 100f;
            IsAlive = true;
            IsCrouching = false;
            NightVisionOn = false;
            NightVisionBattery = 1f;
            glassStepTimer = 0f;
            crouchToggled = false;
            eyeHeight = 1.62f;
            if (Weapons != null) Weapons.ResetRound();
        }

        public void ApplyTagging(float duration = 0.32f, float speedMult = 0.52f)
        {
            tagTimer = Mathf.Max(tagTimer, duration);
            tagSpeedMult = Mathf.Min(tagSpeedMult, speedMult);
            planarVel *= Mathf.Clamp(speedMult + 0.12f, 0.45f, 0.85f);
        }

        public void ApplyAimPunch(HitZoneType zone)
        {
            float strength = zone == HitZoneType.Head ? 2.6f : (zone == HitZoneType.Body ? 1.15f : 0.65f);
            aimPunchPitch = Mathf.Clamp(aimPunchPitch + strength, -6f, 6f);
            aimPunchYaw = Mathf.Clamp(aimPunchYaw + UnityEngine.Random.Range(-strength * 0.55f, strength * 0.55f), -4f, 4f);
        }

        /// <param name="canMove">False during the freeze time: the player may look around but not move or shoot.</param>
        public void Tick(float dt, bool canControl, bool canMove = true)
        {
            if (Settings == null || PlayerCamera == null) return;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (canControl && IsAlive && mouse != null)
            {
                Vector2 delta = mouse.delta.ReadValue();
                float sens = 0.12f * Settings.Sensitivity;
                Yaw += delta.x * sens;
                Pitch = Mathf.Clamp(Pitch - delta.y * sens, -85f, 85f);
            }

            bool IsKeyHeld(Key k) => kb != null && k != Key.None && kb[k].isPressed;
            bool IsKeyPressed(Key k) => kb != null && k != Key.None && kb[k].wasPressedThisFrame;

            bool holdCrouch = IsKeyHeld(Settings.Crouch);
            if (canControl && Settings.CrouchToggle && IsKeyPressed(Settings.Crouch))
                crouchToggled = !crouchToggled;

            IsCrouching = canControl && IsAlive && (Settings.CrouchToggle ? crouchToggled : holdCrouch);
            if (IsCrouching != wasCrouching && IsAlive && cc.isGrounded)
                ProceduralAudio.Instance?.PlayCrouchRustle(IsCrouching);
            wasCrouching = IsCrouching;
            IsSlowWalking = canControl && IsAlive && IsKeyHeld(Settings.SlowWalk);

            float targetEye = !IsAlive ? 0.38f : (IsCrouching ? 1.02f : 1.62f);
            eyeHeight = Mathf.Lerp(eyeHeight, targetEye, dt * (!IsAlive ? 8f : 14f));
            cc.height = IsCrouching ? 1.15f : 1.80f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);

            // Sync local hitboxes to crouch/stand stance
            if (headColTf != null) headColTf.localPosition = new Vector3(0f, eyeHeight, 0f);
            if (bodyColTf != null) bodyColTf.localPosition = new Vector3(0f, IsCrouching ? 0.72f : 1.14f, 0f);
            if (legsColTf != null) legsColTf.localPosition = new Vector3(0f, IsCrouching ? 0.24f : 0.42f, 0f);

            // Movement
            MoveFwdInput = 0f;
            MoveRightInput = 0f;
            bool canAct = canControl && canMove && IsAlive;
            if (canAct)
            {
                if (mouse != null && Weapons != null)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.1f)
                    {
                        int dir = scroll < 0 ? 1 : -1;
                        for (int step = 1; step <= 3; step++)
                        {
                            int next = (Weapons.ActiveWeapon + dir * step + 3) % 3;
                            if (Weapons.HasWeapon[next])
                            {
                                Weapons.SwitchWeapon(next);
                                break;
                            }
                        }
                    }
                }

                if (IsKeyHeld(Settings.Forward)) MoveFwdInput += 1f;
                if (IsKeyHeld(Settings.Backward)) MoveFwdInput -= 1f;
                if (IsKeyHeld(Settings.Right)) MoveRightInput += 1f;
                if (IsKeyHeld(Settings.Left)) MoveRightInput -= 1f;

                if (IsKeyPressed(Settings.Jump) && cc.isGrounded)
                    verticalVel = 5.4f; // Balanced jump height (~0.81m)

                if (Weapons != null)
                {
                    if (IsKeyPressed(Settings.Weapon1)) Weapons.SwitchWeapon(0);
                    if (IsKeyPressed(Settings.Weapon2)) Weapons.SwitchWeapon(1);
                    if (IsKeyPressed(Settings.Weapon3)) Weapons.SwitchWeapon(2);
                    if (IsKeyPressed(Settings.Reload)) Weapons.StartReload();
                    if (IsKeyPressed(Settings.Inspect)) Weapons.TriggerInspect();
                    if (kb != null && kb.gKey.wasPressedThisFrame) Weapons.DropActiveWeapon();
                    if (kb != null && kb.eKey.wasPressedThisFrame) Weapons.TryPickupWeapon();
                    if (IsKeyPressed(Settings.Flare)) Weapons.ThrowUtility(UtilityType.Flare, planarVel);
                    if (IsKeyPressed(Settings.Flashbang)) Weapons.ThrowUtility(UtilityType.Flashbang, planarVel);
                    if (IsKeyPressed(Settings.Decoy)) Weapons.ThrowUtility(UtilityType.Decoy, planarVel);
                }
            }

            // Flashlight and night vision also work in the freeze time (NVG only in night mode).
            bool isNight = ArenaLightingController.Instance != null && ArenaLightingController.Instance.IsNight;
            if (!isNight) NightVisionOn = false;
            if (canControl && IsAlive)
            {
                if (Weapons != null && IsKeyPressed(Settings.Flashlight)) Weapons.ToggleFlashlight();
                if (isNight && IsKeyPressed(Settings.NightVision))
                {
                    bool prev = NightVisionOn;
                    if (NightVisionOn) NightVisionOn = false;
                    else if (NightVisionBattery > 0.12f) NightVisionOn = true;
                    if (NightVisionOn != prev) ProceduralAudio.Instance?.PlayFlashlightToggle();
                }
            }
            if (NightVisionOn)
            {
                NightVisionBattery = Mathf.Max(0f, NightVisionBattery - dt / NightVisionSeconds);
                if (NightVisionBattery <= 0f || !IsAlive) NightVisionOn = false;
            }
            else
            {
                NightVisionBattery = Mathf.Min(1f, NightVisionBattery + dt / NightVisionRechargeSeconds);
            }

            Vector3 fwd = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
            Vector3 moveDir = (fwd * MoveFwdInput + right * MoveRightInput);

            if (tagTimer > 0f)
            {
                tagTimer = Mathf.Max(0f, tagTimer - dt);
                if (tagTimer <= 0f) tagSpeedMult = 1f;
            }

            float targetSpeed = 0f;
            Vector3 desiredVel = Vector3.zero;
            if (moveDir.sqrMagnitude > 0.001f)
            {
                moveDir.Normalize();
                // CS2-style weapon movement weights: AK-47 slowest, Deagle medium, Karambit fastest
                int wIdx = Weapons != null ? Weapons.ActiveWeapon : 0;
                targetSpeed = wIdx == 2 ? 5.05f : (wIdx == 1 ? 4.55f : 4.15f);
                if (IsCrouching) targetSpeed = 2.15f;
                else if (IsSlowWalking) targetSpeed = 2.05f;
                if (tagTimer > 0f)
                    targetSpeed *= Mathf.Lerp(1f, tagSpeedMult, Mathf.Clamp01(tagTimer / 0.32f));
                desiredVel = moveDir * targetSpeed;
            }

            // Crisp CS2 tactical acceleration + counter-strafe braking on ground, Source-style air-strafe in mid-air
            if (cc.isGrounded)
            {
                bool counterStrafing = desiredVel.sqrMagnitude > 0.01f && Vector3.Dot(planarVel, desiredVel) < -0.1f;
                float accelRate = counterStrafing ? 28f : (desiredVel.sqrMagnitude > 0.01f ? 18f : 16f);
                planarVel = Vector3.MoveTowards(planarVel, desiredVel, accelRate * 4.5f * dt);
            }
            else if (moveDir.sqrMagnitude > 0.001f)
            {
                // Source/CS2 AirAccelerate: holding A/D while smoothly turning mouse curves cleanly around corners
                float wishSpeed = Mathf.Min(targetSpeed, 1.35f);
                float currentSpeed = Vector3.Dot(planarVel, moveDir);
                float addSpeed = wishSpeed - currentSpeed;
                if (addSpeed > 0f)
                {
                    float accelSpeed = Mathf.Min(16f * targetSpeed * dt, addSpeed);
                    planarVel += moveDir * accelSpeed;
                    float maxAirSpeed = 5.6f;
                    if (planarVel.magnitude > maxAirSpeed)
                        planarVel = planarVel.normalized * maxAirSpeed;
                }
            }
            CurrentMoveSpeed = planarVel.magnitude;

            bool landedThisFrame = !wasGrounded && cc.isGrounded;
            if (landedThisFrame && verticalVel < -3.2f)
            {
                SurfaceType landSurf = DetectGroundSurface();
                ProceduralAudio.Instance?.PlayFootstep(landSurf, true);
                NoiseBus.Emit(transform.position, 15f, NoiseKind.Footstep);
                Weapons?.SpawnLandingDust(transform.position, landSurf);
                OnPlayerLanded?.Invoke(landSurf);
            }
            wasGrounded = cc.isGrounded;

            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel += -18f * dt;

            Vector3 velocity = planarVel + Vector3.up * verticalVel;
            cc.Move(velocity * dt);

            // Surface-aware footsteps (rock-steady competitive FPS camera — zero walk bob or shake!)
            if (cc.isGrounded && CurrentMoveSpeed > 0.35f && !IsSlowWalking && !IsCrouching)
            {
                stepTimer -= dt * Mathf.Clamp(CurrentMoveSpeed / 4.2f, 0.65f, 1.25f);
                if (stepTimer <= 0f)
                {
                    stepTimer = 0.38f;
                    ProceduralAudio.Instance?.PlayFootstep(DetectGroundSurface(), false);
                    NoiseBus.Emit(transform.position, 17f, NoiseKind.Footstep);
                }
            }
            else
            {
                stepTimer = Mathf.Min(stepTimer, 0.12f);
            }

            // Glass trap: shards of a broken window crunch loudly, even when walking slowly or crouched.
            if (cc.isGrounded && CurrentMoveSpeed > 0.3f && BreakableGlass.IsDebrisAt(transform.position))
            {
                glassStepTimer -= dt;
                if (glassStepTimer <= 0f)
                {
                    glassStepTimer = IsSlowWalking || IsCrouching ? 0.55f : 0.36f;
                    ProceduralAudio.Instance?.PlayGlassCrunch();
                    NoiseBus.Emit(transform.position, 20f, NoiseKind.Glass);
                }
            }
            else glassStepTimer = 0f;

            // Camera rotation includes deterministic visual recoil & brief hit aim-punch (zero walking bob!)
            aimPunchPitch = Mathf.Lerp(aimPunchPitch, 0f, dt * 13f);
            aimPunchYaw = Mathf.Lerp(aimPunchYaw, 0f, dt * 13f);
            float recP = (Weapons != null ? Weapons.VisualRecoilPitch : 0f) + aimPunchPitch;
            float recY = (Weapons != null ? Weapons.VisualRecoilYaw : 0f) + aimPunchYaw;
            PlayerCamera.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            PlayerCamera.transform.rotation = Quaternion.Euler(Mathf.Clamp(Pitch - recP, -85f, 85f), Yaw + recY, 0f);

            if (Weapons != null)
            {
                Weapons.OwnerAlive = IsAlive;
                Weapons.Tick(dt, this, canAct);
            }
        }

        private SurfaceType DetectGroundSurface()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.25f, Vector3.down, out RaycastHit hit, 0.65f, ~0, QueryTriggerInteraction.Ignore))
            {
                SurfaceMaterial sm = hit.collider.GetComponent<SurfaceMaterial>();
                if (sm != null) return sm.Surface;
                sm = hit.collider.GetComponentInParent<SurfaceMaterial>();
                if (sm != null) return sm.Surface;
            }
            return SurfaceType.Dirt;
        }
    }
}
