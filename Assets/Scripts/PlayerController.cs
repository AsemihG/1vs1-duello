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

        private CharacterController cc;
        private float verticalVel;
        private float eyeHeight = 1.62f;
        private bool crouchToggled;
        private float stepTimer;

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
            verticalVel = 0f;
            Health = 100f;
            IsAlive = true;
            IsCrouching = false;
            crouchToggled = false;
            eyeHeight = 1.62f;
            if (Weapons != null) Weapons.ResetRound();
        }

        public void Tick(float dt, bool canControl)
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

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f && Weapons != null)
                {
                    int dir = scroll < 0 ? 1 : -1;
                    Weapons.SwitchWeapon((Weapons.ActiveWeapon + dir + 3) % 3);
                }
            }

            bool IsKeyHeld(Key k) => kb != null && k != Key.None && kb[k].isPressed;
            bool IsKeyPressed(Key k) => kb != null && k != Key.None && kb[k].wasPressedThisFrame;

            bool holdCrouch = IsKeyHeld(Settings.Crouch);
            if (canControl && Settings.CrouchToggle && IsKeyPressed(Settings.Crouch))
                crouchToggled = !crouchToggled;

            IsCrouching = canControl && IsAlive && (Settings.CrouchToggle ? crouchToggled : holdCrouch);
            IsSlowWalking = canControl && IsAlive && IsKeyHeld(Settings.SlowWalk);

            float targetEye = IsCrouching ? 1.02f : 1.62f;
            eyeHeight = Mathf.Lerp(eyeHeight, targetEye, dt * 14f);
            cc.height = IsCrouching ? 1.15f : 1.80f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);

            // Sync local hitboxes to crouch/stand stance
            if (headColTf != null) headColTf.localPosition = new Vector3(0f, eyeHeight, 0f);
            if (bodyColTf != null) bodyColTf.localPosition = new Vector3(0f, IsCrouching ? 0.72f : 1.14f, 0f);
            if (legsColTf != null) legsColTf.localPosition = new Vector3(0f, IsCrouching ? 0.24f : 0.42f, 0f);

            // Movement
            MoveFwdInput = 0f;
            MoveRightInput = 0f;
            if (canControl && IsAlive)
            {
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
                }
            }

            Vector3 fwd = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
            Vector3 moveDir = (fwd * MoveFwdInput + right * MoveRightInput);

            float speed = 0f;
            if (moveDir.sqrMagnitude > 0.001f)
            {
                moveDir.Normalize();
                speed = (Weapons != null && Weapons.ActiveWeapon == 2) ? 5.0f : 4.4f;
                if (IsCrouching) speed = 2.2f;
                else if (IsSlowWalking) speed = 2.1f;

                if (cc.isGrounded && !IsSlowWalking && !IsCrouching)
                {
                    stepTimer -= dt;
                    if (stepTimer <= 0f)
                    {
                        stepTimer = 0.38f;
                        ProceduralAudio.Instance?.PlayFootstep();
                    }
                }
            }
            CurrentMoveSpeed = speed;

            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel += -18f * dt;

            Vector3 velocity = moveDir * speed + Vector3.up * verticalVel;
            cc.Move(velocity * dt);

            // Camera rotation includes deterministic visual recoil
            float recP = Weapons != null ? Weapons.VisualRecoilPitch : 0f;
            float recY = Weapons != null ? Weapons.VisualRecoilYaw : 0f;
            PlayerCamera.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            PlayerCamera.transform.rotation = Quaternion.Euler(Mathf.Clamp(Pitch - recP, -85f, 85f), Yaw + recY, 0f);

            if (Weapons != null)
                Weapons.Tick(dt, this, canControl && IsAlive);
        }
    }
}
