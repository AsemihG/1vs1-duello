using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TacticalArena
{
    public class WeaponSystem : MonoBehaviour
    {
        public const int ViewmodelLayer = 30;
        public Camera PlayerCamera;
        public GameSettingsData Settings;
        public int ActiveWeapon { get; private set; } = 0; // 0=AK47, 1=Deagle, 2=Karambit
        public bool[] HasWeapon { get; private set; } = { true, true, true };
        public int[] Ammo { get; private set; } = { 30, 7, 0 };
        public readonly int[] MagSizes = { 30, 7, 0 };
        public bool IsReloading { get; private set; }
        public bool IsEquipping => equipTimer > 0f;
        public float ReloadProgress => IsReloading ? 1f - reloadTimer / reloadDuration : 0f;
        public float VisualRecoilPitch { get; private set; }
        public float VisualRecoilYaw { get; private set; }
        public DroppedWeaponPickup NearbyPickup { get; private set; }

        public Action<HitZoneType, float, bool> OnLocalHitEnemy;
        public Action<Vector3, Vector3, bool, List<Vector3>, List<Vector3>> OnLocalShotFired;
        public Action<int> OnLocalWeaponSwitched;
        public Action<int> OnLocalReloadStarted;
        /// <summary>The local player broke a lamp, window or tire here (sent to the other computer).</summary>
        public Action<Vector3> OnLocalBreak;
        public Action<UtilityType, Vector3, Vector3> OnLocalUtilityThrown;
        public Action<int, int, Vector3, Vector3> OnLocalWeaponDropped;
        public Action<Vector3> OnLocalWeaponPickedUp;
        public Action<bool, bool, Vector3, Vector3, SurfaceType> OnLocalKnifeSwing;

        // --- Night: flashlight and utilities ---
        public const float FlashlightRange = 24f;
        public const float FlashlightAngle = 46f;
        /// <summary>Flashlight switch position; it only shines while a gun is held ready (not knife/throwing).</summary>
        public bool FlashlightOn { get; private set; }
        public bool FlashlightActive => FlashlightOn && ActiveWeapon != 2 && OwnerAlive && !IsEquipping;
        public bool OwnerAlive { get; set; } = true;
        public readonly int[] UtilityCount = { 1, 1, 1 };
        private Light flashlightBeam;
        private GameObject flashlightCone;
        private float throwCooldown;
        private float swayX, swayY, strafeTilt, landingDip;
        private bool wasOwnerGrounded = true;
        private float lastCamYaw, lastCamPitch;

        // Deterministic learnable AK-47 spray pattern: (pitchUpDeg, yawSideDeg)
        private static readonly Vector2[] AkPattern =
        {
            new Vector2(0.00f,  0.00f), new Vector2(0.50f, -0.10f), new Vector2(1.15f, -0.22f), new Vector2(1.88f,  0.18f), new Vector2(2.65f,  0.35f),
            new Vector2(3.40f,  0.12f), new Vector2(4.10f, -0.35f), new Vector2(4.65f, -0.80f), new Vector2(5.05f, -1.45f), new Vector2(5.30f, -2.15f),
            new Vector2(5.45f, -2.60f), new Vector2(5.50f, -2.35f), new Vector2(5.50f, -1.45f), new Vector2(5.45f, -0.20f), new Vector2(5.45f,  1.05f),
            new Vector2(5.50f,  2.05f), new Vector2(5.60f,  2.75f), new Vector2(5.65f,  2.95f), new Vector2(5.65f,  2.50f), new Vector2(5.60f,  1.45f),
            new Vector2(5.55f,  0.35f), new Vector2(5.55f, -0.90f), new Vector2(5.60f, -1.95f), new Vector2(5.65f, -2.50f), new Vector2(5.70f, -2.05f),
            new Vector2(5.70f, -1.00f), new Vector2(5.65f,  0.30f), new Vector2(5.65f,  1.40f), new Vector2(5.70f,  1.95f), new Vector2(5.70f,  1.15f)
        };

        private static readonly Vector2[] DeaglePattern =
        {
            new Vector2(0.00f,  0.00f),
            new Vector2(1.45f, -0.22f),
            new Vector2(2.90f,  0.34f),
            new Vector2(4.15f, -0.45f),
            new Vector2(5.15f,  0.55f),
            new Vector2(5.95f, -0.55f),
            new Vector2(6.50f,  0.45f)
        };

        // First-person rest positions & tactical angles of the weapons, relative to the camera.
        private static readonly Vector3 AkHip = new Vector3(0.178f, -0.174f, 0.385f);
        private static readonly Vector3 AkBaseRot = new Vector3(0.2f, -2.0f, -1.0f);
        private static readonly Vector3 DeagleHip = new Vector3(0.148f, -0.114f, 0.405f);
        private static readonly Vector3 DeagleBaseRot = new Vector3(0.5f, -3.5f, 0.4f);
        private static readonly Vector3 KarambitHip = new Vector3(0.205f, -0.172f, 0.375f);
        private static readonly Vector3 KarambitBaseRot = new Vector3(-3f, -9f, 3.5f);
        // Knife and right hand inside the rig: back of the hand to the camera, ring left, blade right and up
        private static readonly Vector3 KarambitGripPos = new Vector3(-0.065f, 0.065f, 0f);
        private static readonly Vector3 KarambitGripRot = new Vector3(-18.8f, 68f, -163.8f);

        private Transform viewmodelRoot;
        private GameObject akRig, deagleRig, karambitRig;
        private Transform akMag, akBolt, akLeftHand;
        private Transform deagleSlide, deagleMag, deagleHammer, deagleLeftHand;
        private Transform karambitPivot, karambitHand, karambitLeftHand;
        // While the knife spins the hand slides back to the finger ring.
        private static readonly Vector3 RingHold = new Vector3(-0.036f, -0.012f, 0f);
        private GameObject flashGroup;
        private Light flashLight;

        private float fireCooldown;
        private float dryFireCooldown;
        private float reloadTimer;
        private float reloadDuration = 1.4f;
        private float equipTimer;
        private float equipDuration = 0.85f;
        private int sprayIdx;
        private float sprayResetTimer;
        private float recoilPos;
        private float recoilVel;
        private float recoilRoll;
        private float blowback;
        private float flashTimer;
        private float barrelHeat;
        private float barrelSmokeTimer;
        private float knifeSwingTimer;
        private bool knifeSwingAlt;
        public float InspectTimer { get; private set; }

        private Material bulletHoleMat;
        private Material knifeSlashMat;
        private Material bloodMat;
        private Texture2D bloodSplatterTex;
        private Texture2D smokePuffTex;
        private Material sparkMat;
        private Material woodChipMat;
        private Material dirtPuffMat;
        private Material stoneDustMat;
        private Material glassShardMat;
        private Material rubberChipMat;
        private PhysicsMaterial shellPhysMat;
        private readonly Queue<GameObject> bulletHoles = new Queue<GameObject>();
        private readonly Queue<GameObject> activeShells = new Queue<GameObject>();
        private Material tracerMat;
        private Material brassMat;

        private static Material CreateTransparentDecalMaterial(Shader shader, Texture2D tex)
        {
            Material mat = new Material(shader);
            mat.mainTexture = tex;
            mat.color = Color.white;
            if (shader != null && shader.name.Contains("Universal Render Pipeline/Unlit"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.renderQueue = 3000;
            return mat;
        }

        private void Awake()
        {
            Shader safeUnlit = ProceduralTextures.GetSafeUnlitShader();
            bulletHoleMat = CreateTransparentDecalMaterial(safeUnlit, ProceduralTextures.GenerateBulletHoleTexture(64));
            knifeSlashMat = CreateTransparentDecalMaterial(safeUnlit, ProceduralTextures.GenerateKnifeSlashTexture(64));
            bloodSplatterTex = ProceduralTextures.GenerateBloodSplatterTexture(128);
            smokePuffTex = ProceduralTextures.GenerateSmokePuffTexture(64);
            bloodMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.44f, 0.015f, 0.015f), null, null, 0.65f, 0.05f, Vector2.one);
            sparkMat = new Material(safeUnlit) { color = new Color(1f, 0.84f, 0.28f) };
            woodChipMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.62f, 0.38f, 0.16f), null, null, 0.12f, 0f, Vector2.one);
            dirtPuffMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.42f, 0.33f, 0.22f), null, null, 0.05f, 0f, Vector2.one);
            stoneDustMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.76f, 0.72f, 0.65f), null, null, 0.08f, 0f, Vector2.one);
            glassShardMat = new Material(safeUnlit) { color = new Color(0.78f, 0.92f, 1.0f, 0.92f) };
            rubberChipMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.10f, 0.10f, 0.11f), null, null, 0.22f, 0f, Vector2.one);

            shellPhysMat = new PhysicsMaterial("BrassShellBounce")
            {
                bounciness = 0.44f,
                dynamicFriction = 0.45f,
                staticFriction = 0.55f,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };

            tracerMat = CreateTransparentDecalMaterial(safeUnlit, null);
            tracerMat.color = Color.white;

            brassMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.92f, 0.72f, 0.22f), null, null, 0.85f, 0.9f, Vector2.one);
        }

        public void InitializeViewmodel(Camera cam)
        {
            PlayerCamera = cam;
            if (viewmodelRoot != null) Destroy(viewmodelRoot.gameObject);

            viewmodelRoot = new GameObject("ViewmodelRoot").transform;
            viewmodelRoot.SetParent(cam.transform, false);

            // 0: AK-47 (own PBR material: wood, steel and bakelite) + two human hands
            akRig = new GameObject("AK_Rig");
            akRig.transform.SetParent(viewmodelRoot, false);
            akRig.transform.localPosition = AkHip;
            akRig.transform.localRotation = Quaternion.Euler(AkBaseRot);
            GameObject akModel = HumanCharacter.BuildAk47(1f, out akMag, out akBolt);
            akModel.transform.SetParent(akRig.transform, false);
            HumanCharacter.BuildFpArm("AK_R", 1f).SetParent(akRig.transform, false);
            akLeftHand = HumanCharacter.BuildFpArm("AK_L", 1f);
            akLeftHand.SetParent(akRig.transform, false);

            // 1: Desert Eagle (uses its 2K PBR MAT_Deagle material) + two-handed grip
            deagleRig = new GameObject("Deagle_Rig");
            deagleRig.transform.SetParent(viewmodelRoot, false);
            deagleRig.transform.localPosition = DeagleHip;
            deagleRig.transform.localRotation = Quaternion.Euler(DeagleBaseRot);
            GameObject dModel = HumanCharacter.BuildDeagle(1.05f, out deagleSlide, out deagleMag, out deagleHammer);
            dModel.transform.SetParent(deagleRig.transform, false);
            HumanCharacter.BuildFpArm("DG_R", 1.05f).SetParent(deagleRig.transform, false);
            deagleLeftHand = HumanCharacter.BuildFpArm("DG_L", 1.05f);
            deagleLeftHand.SetParent(deagleRig.transform, false);
            deagleRig.SetActive(false);

            // 2: Karambit (uses its 2K PBR MAT_Karambit material) + clean right-hand reverse-grip stance
            karambitRig = new GameObject("Karambit_Rig");
            karambitRig.transform.SetParent(viewmodelRoot, false);
            karambitRig.transform.localPosition = KarambitHip;
            karambitRig.transform.localRotation = Quaternion.Euler(KarambitBaseRot);
            Transform karambitGrip = new GameObject("KarambitGrip").transform;
            karambitGrip.SetParent(karambitRig.transform, false);
            karambitGrip.localPosition = KarambitGripPos;
            karambitGrip.localRotation = Quaternion.Euler(KarambitGripRot);
            karambitPivot = new GameObject("KarambitPivot").transform;
            karambitPivot.SetParent(karambitGrip, false);
            karambitPivot.localPosition = new Vector3(0f, 0f, -0.02f);
            GameObject kModel = HumanCharacter.BuildKarambit(1.08f);
            kModel.transform.SetParent(karambitPivot, false);
            kModel.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            karambitHand = HumanCharacter.BuildFpArm("KN_R", 1.05f);
            karambitHand.SetParent(karambitGrip, false);
            karambitRig.SetActive(false);

            // Free left hand: outside the rig, so slashes and inspect do not swing it around
            karambitLeftHand = HumanCharacter.BuildFpArm("KN_L", 1.05f);
            karambitLeftHand.SetParent(viewmodelRoot, false);
            karambitLeftHand.localRotation = Quaternion.Euler(KarambitBaseRot);
            karambitLeftHand.gameObject.SetActive(false);

            // Soft transparent starburst muzzle flash + subtle point light (no solid square!)
            flashGroup = new GameObject("MuzzleFlash");
            flashGroup.transform.SetParent(viewmodelRoot, false);
            Material fMat = CreateTransparentDecalMaterial(ProceduralTextures.GetSafeUnlitShader(), ProceduralTextures.GenerateMuzzleFlashTexture(128));
            for (int i = 0; i < 2; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Quad);
                DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(flashGroup.transform, false);
                p.transform.localScale = new Vector3(0.15f, 0.15f, 1f);
                p.transform.localRotation = Quaternion.Euler(0, 0, i * 38f);
                p.GetComponent<Renderer>().sharedMaterial = fMat;
            }
            flashLight = flashGroup.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.80f, 0.40f);
            flashLight.range = 4.2f;
            flashLight.intensity = 1.55f;
            flashLight.cullingMask = ~0;
            flashGroup.SetActive(false);

            SetLayerRecursive(viewmodelRoot.gameObject, ViewmodelLayer);

            // Weapon light. A world light on the camera, placed just past the barrel so it does not
            // flood the first-person gun itself. Shadows make the beam read as a real torch.
            if (flashlightBeam != null) Destroy(flashlightBeam.gameObject);
            GameObject beamGo = new GameObject("FlashlightBeam");
            beamGo.transform.SetParent(cam.transform, false);
            beamGo.transform.localPosition = new Vector3(0.12f, -0.08f, 0.78f);
            beamGo.transform.localRotation = Quaternion.identity;
            flashlightBeam = beamGo.AddComponent<Light>();
            flashlightBeam.type = LightType.Spot;
            flashlightBeam.color = new Color(1f, 0.97f, 0.92f);
            flashlightBeam.range = FlashlightRange + 4f;
            flashlightBeam.spotAngle = FlashlightAngle + 2f;
            flashlightBeam.innerSpotAngle = 18f;
            flashlightBeam.intensity = 78f;
            flashlightBeam.shadows = LightShadows.Soft;
            flashlightBeam.shadowStrength = 0.9f;
            // Don't light our own gun: the front sight would glow white right in front of the eye.
            flashlightBeam.cullingMask = ~(1 << ViewmodelLayer);
            flashlightBeam.enabled = false;

            // CARBON CHALK: sleek narrow chalk-white beam cone starting cleanly past the barrel.
            flashlightCone = FlashlightCone.Create(beamGo.transform, new Vector3(0.03f, -0.02f, 0.35f), 6.2f, 0.024f, 0.72f,
                new Color(0.95f, 0.94f, 0.91f, 0.042f), 0);
            flashlightCone.SetActive(false);
        }

        public void ToggleFlashlight()
        {
            FlashlightOn = !FlashlightOn;
            ProceduralAudio.Instance?.PlayFlashlightToggle();
            if (PlayerCamera != null) NoiseBus.Emit(PlayerCamera.transform.position, 6f, NoiseKind.Gear);
        }

        /// <summary>Throws a flare, flashbang or decoy if one is left this round.</summary>
        public bool ThrowUtility(UtilityType type, Vector3 carrierVel = default)
        {
            int i = (int)type;
            if (PlayerCamera == null || UtilityCount[i] <= 0 || throwCooldown > 0f || IsReloading) return false;
            UtilityCount[i]--;
            throwCooldown = 0.7f;
            Transform cam = PlayerCamera.transform;
            // Prevent spawning inside a wall or crate when pressed right up against cover.
            float spawnDist = 0.45f;
            if (Physics.Raycast(cam.position, cam.forward, out RaycastHit wallHit, 0.52f, ~0, QueryTriggerInteraction.Ignore) &&
                !(wallHit.collider is CharacterController) &&
                wallHit.collider.gameObject.layer != HumanCharacter.CorpseLayer &&
                wallHit.collider.gameObject.layer != ViewmodelLayer)
            {
                spawnDist = Mathf.Clamp(wallHit.distance - 0.14f, 0.08f, 0.45f);
            }
            Vector3 pos = cam.position + cam.forward * spawnDist + cam.right * (spawnDist > 0.25f ? 0.08f : 0f) - cam.up * 0.08f;
            Vector3 vel = cam.forward * 14.5f + Vector3.up * 2.3f + carrierVel * 0.45f;
            ThrowableUtility.Spawn(type, pos, vel, true);
            OnLocalUtilityThrown?.Invoke(type, pos, vel);
            // The gun dips out of the way and comes back up, like after a weapon switch.
            equipDuration = 0.5f;
            equipTimer = equipDuration;
            return true;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        /// <summary>Left hand leaves its grip, pulls the magazine down, brings it back and returns.</summary>
        private static Vector3 ReloadHandOffset(float rp, float magInAt, float magDrop, Vector3 toMag)
        {
            float onMag = Mathf.SmoothStep(0f, 1f, rp / 0.10f) * (1f - Mathf.SmoothStep(0f, 1f, (rp - magInAt - 0.04f) / 0.16f));
            return toMag * onMag + new Vector3(0f, magDrop, 0f);
        }

        public void ResetRound()
        {
            HasWeapon[0] = true;
            HasWeapon[1] = true;
            HasWeapon[2] = true;
            Ammo[0] = 30;
            Ammo[1] = 7;
            IsReloading = false;
            equipTimer = 0f;
            ActiveWeapon = 0;
            if (akRig != null) akRig.SetActive(true);
            if (deagleRig != null) deagleRig.SetActive(false);
            if (karambitRig != null) karambitRig.SetActive(false);
            sprayIdx = 0;
            sprayResetTimer = 0f;
            VisualRecoilPitch = 0f;
            VisualRecoilYaw = 0f;
            flashTimer = 0f;
            barrelHeat = 0f;
            barrelSmokeTimer = 0f;
            NearbyPickup = null;
            if (flashGroup != null) flashGroup.SetActive(false);
            FlashlightOn = false;
            OwnerAlive = true;
            throwCooldown = 0f;
            for (int i = 0; i < UtilityCount.Length; i++) UtilityCount[i] = 1;
            ClearBulletHoles();
            DroppedWeaponPickup.DestroyAll();
        }

        public void SwitchWeapon(int idx)
        {
            if (idx < 0 || idx > 2 || !HasWeapon[idx] || ActiveWeapon == idx) return;
            ForceSelectWeapon(idx, true);
        }

        private void ForceSelectWeapon(int idx, bool playEquip)
        {
            ActiveWeapon = idx;
            if (IsReloading) ProceduralAudio.Instance?.StopReload();
            IsReloading = false;
            reloadTimer = 0f;
            sprayIdx = 0;
            sprayResetTimer = 0f;
            flashTimer = 0f;
            InspectTimer = 0f;
            if (flashGroup != null) flashGroup.SetActive(false);

            if (akRig != null) akRig.SetActive(idx == 0);
            if (deagleRig != null) deagleRig.SetActive(idx == 1);
            if (karambitRig != null) karambitRig.SetActive(idx == 2);

            if (playEquip)
            {
                equipDuration = idx == 0 ? 0.85f : (idx == 1 ? 0.72f : 0.55f);
                equipTimer = equipDuration;
                ProceduralAudio.Instance?.PlayWeaponSwitch(idx);
                OnLocalWeaponSwitched?.Invoke(idx);
                if (PlayerCamera != null) NoiseBus.Emit(PlayerCamera.transform.position, 6f, NoiseKind.Gear);
            }
        }

        public void DropActiveWeapon()
        {
            if (ActiveWeapon == 2 || !HasWeapon[ActiveWeapon] || PlayerCamera == null) return;
            int droppedIdx = ActiveWeapon;
            int droppedAmmo = Ammo[droppedIdx];
            HasWeapon[droppedIdx] = false;
            Vector3 pos = PlayerCamera.transform.position + PlayerCamera.transform.forward * 0.65f - Vector3.up * 0.12f;
            Vector3 vel = PlayerCamera.transform.forward * 4.2f + Vector3.up * 1.4f;
            SpawnDroppedWeapon(droppedIdx, droppedAmmo, pos, vel);
            OnLocalWeaponDropped?.Invoke(droppedIdx, droppedAmmo, pos, vel);

            int next = HasWeapon[0] ? 0 : (HasWeapon[1] ? 1 : 2);
            ForceSelectWeapon(next, true);
        }

        public void TryPickupWeapon()
        {
            if (NearbyPickup == null || PlayerCamera == null) return;
            DroppedWeaponPickup pick = NearbyPickup;
            int idx = pick.WeaponIdx;
            int ammo = pick.Ammo;
            Vector3 pickPos = pick.transform.position;

            if (HasWeapon[idx])
            {
                Vector3 dropPos = PlayerCamera.transform.position + PlayerCamera.transform.forward * 0.55f - Vector3.up * 0.15f;
                Vector3 dropVel = PlayerCamera.transform.forward * 3.0f + Vector3.up * 1.1f;
                SpawnDroppedWeapon(idx, Ammo[idx], dropPos, dropVel);
                OnLocalWeaponDropped?.Invoke(idx, Ammo[idx], dropPos, dropVel);
            }

            HasWeapon[idx] = true;
            Ammo[idx] = Mathf.Clamp(ammo, 0, MagSizes[idx]);
            Destroy(pick.gameObject);
            NearbyPickup = null;
            OnLocalWeaponPickedUp?.Invoke(pickPos);
            ForceSelectWeapon(idx, true);
        }

        /// <summary>Spawns a dropped weapon thrown by the remote LAN player.</summary>
        public void SpawnRemoteDroppedWeapon(int weaponIdx, int ammo, Vector3 pos, Vector3 vel)
        {
            if (weaponIdx != 0 && weaponIdx != 1) return;
            SpawnDroppedWeapon(weaponIdx, ammo, pos, vel);
        }

        /// <summary>Removes the dropped weapon picked up by the remote LAN player.</summary>
        public void RemoveDroppedWeaponNear(Vector3 pos)
        {
            DroppedWeaponPickup best = null;
            float bestDist = 2.0f;
            for (int i = DroppedWeaponPickup.All.Count - 1; i >= 0; i--)
            {
                DroppedWeaponPickup p = DroppedWeaponPickup.All[i];
                if (p == null) { DroppedWeaponPickup.All.RemoveAt(i); continue; }
                float d = Vector3.Distance(p.transform.position, pos);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            if (best != null)
            {
                if (NearbyPickup == best) NearbyPickup = null;
                Destroy(best.gameObject);
            }
        }

        private void SpawnDroppedWeapon(int weaponIdx, int ammo, Vector3 pos, Vector3 vel)
        {
            GameObject go;
            if (weaponIdx == 0) go = HumanCharacter.BuildAk47(1f, out _, out _);
            else go = HumanCharacter.BuildDeagle(1.05f, out _, out _, out _);

            go.name = weaponIdx == 0 ? "Dropped_AK47" : "Dropped_Deagle";
            go.transform.position = pos;
            go.transform.rotation = PlayerCamera != null ? Quaternion.Euler(0f, PlayerCamera.transform.eulerAngles.y + 90f, 0f) : Quaternion.identity;
            SetLayerRecursive(go, HumanCharacter.CorpseLayer);

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = weaponIdx == 0 ? new Vector3(0.12f, 0.22f, 0.85f) : new Vector3(0.08f, 0.16f, 0.32f);

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = weaponIdx == 0 ? 3.5f : 1.8f;
            rb.linearVelocity = vel;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 3.5f;

            CharacterController[] ccs = FindObjectsByType<CharacterController>(FindObjectsInactive.Include);
            foreach (CharacterController cc in ccs)
                Physics.IgnoreCollision(bc, cc);

            DroppedWeaponPickup pickup = go.AddComponent<DroppedWeaponPickup>();
            pickup.Initialize(weaponIdx, ammo);
        }

        private DroppedWeaponPickup FindBestPickup()
        {
            if (PlayerCamera == null) return null;
            Vector3 eye = PlayerCamera.transform.position;
            Vector3 fwd = PlayerCamera.transform.forward;
            DroppedWeaponPickup best = null;
            float bestScore = float.MaxValue;
            for (int i = DroppedWeaponPickup.All.Count - 1; i >= 0; i--)
            {
                DroppedWeaponPickup p = DroppedWeaponPickup.All[i];
                if (p == null) { DroppedWeaponPickup.All.RemoveAt(i); continue; }
                Vector3 to = p.transform.position - eye;
                float dist = to.magnitude;
                if (dist > 2.8f || dist < 0.1f) continue;
                float dot = Vector3.Dot(fwd, to / dist);
                if (dot < 0.55f) continue;
                float score = dist * (1.5f - dot);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        public void StartReload()
        {
            if (IsEquipping) return;
            int maxMag = MagSizes[ActiveWeapon];
            if (maxMag == 0 || IsReloading || Ammo[ActiveWeapon] == maxMag) return;
            IsReloading = true;
            reloadDuration = ActiveWeapon == 1 ? 1.1f : 1.4f;
            reloadTimer = reloadDuration;
            sprayIdx = 0;
            ProceduralAudio.Instance?.PlayReload(ActiveWeapon, reloadDuration);
            OnLocalReloadStarted?.Invoke(ActiveWeapon);
            if (PlayerCamera != null) NoiseBus.Emit(PlayerCamera.transform.position, 11f, NoiseKind.Reload);
        }

        public void TriggerInspect()
        {
            if (ActiveWeapon == 2)
            {
                InspectTimer = 1.65f;
                ProceduralAudio.Instance?.PlayKarambit(true);
            }
        }

        public void Tick(float dt, PlayerController player, bool canControl)
        {
            fireCooldown = Mathf.Max(0f, fireCooldown - dt);
            dryFireCooldown = Mathf.Max(0f, dryFireCooldown - dt);
            equipTimer = Mathf.Max(0f, equipTimer - dt);
            throwCooldown = Mathf.Max(0f, throwCooldown - dt);
            InspectTimer = Mathf.Max(0f, InspectTimer - dt);
            if (viewmodelRoot != null && viewmodelRoot.gameObject.activeSelf != OwnerAlive)
                viewmodelRoot.gameObject.SetActive(OwnerAlive);
            if (flashlightBeam != null && flashlightBeam.enabled != FlashlightActive)
            {
                flashlightBeam.enabled = FlashlightActive;
                if (flashlightCone != null) flashlightCone.SetActive(FlashlightActive);
            }
            // Weapon-only tactile weight & mouse sway (camera stays 100% rock-steady per AGENTS.md!).
            if (PlayerCamera != null)
            {
                float dYaw = Mathf.DeltaAngle(lastCamYaw, player.Yaw);
                float dPitch = player.Pitch - lastCamPitch;
                lastCamYaw = player.Yaw;
                lastCamPitch = player.Pitch;
                swayX = Mathf.Lerp(swayX, Mathf.Clamp(-dYaw * 0.0042f, -0.022f, 0.022f), dt * 11f);
                swayY = Mathf.Lerp(swayY, Mathf.Clamp(dPitch * 0.0034f, -0.018f, 0.018f), dt * 11f);
            }
            strafeTilt = Mathf.Lerp(strafeTilt, -player.MoveRightInput * 2.4f, dt * 10f);
            if (!wasOwnerGrounded && player.IsGrounded) landingDip = -0.032f;
            wasOwnerGrounded = player.IsGrounded;
            landingDip = Mathf.Lerp(landingDip, 0f, dt * 11f);
            barrelHeat = Mathf.Max(0f, barrelHeat - dt * 0.28f);
            if (ActiveWeapon == 0 && !IsReloading && !IsEquipping && barrelHeat > 0.42f && fireCooldown <= 0f && akRig != null && viewmodelRoot != null)
            {
                barrelSmokeTimer -= dt;
                if (barrelSmokeTimer <= 0f)
                {
                    barrelSmokeTimer = UnityEngine.Random.Range(0.11f, 0.17f);
                    SpawnBarrelSmokeWisp();
                }
            }
            NearbyPickup = canControl ? FindBestPickup() : null;

            if (sprayResetTimer > 0f)
            {
                sprayResetTimer -= dt;
                if (sprayResetTimer <= 0f) sprayIdx = 0;
            }

            VisualRecoilPitch = Mathf.Lerp(VisualRecoilPitch, 0f, dt * 10f);
            VisualRecoilYaw = Mathf.Lerp(VisualRecoilYaw, 0f, dt * 10f);

            if (IsReloading)
            {
                reloadTimer -= dt;
                if (reloadTimer <= 0f)
                {
                    IsReloading = false;
                    Ammo[ActiveWeapon] = MagSizes[ActiveWeapon];
                }
            }

            if (canControl && !IsEquipping && Mouse.current != null)
            {
                bool held = Mouse.current.leftButton.isPressed;
                bool pressed = Mouse.current.leftButton.wasPressedThisFrame;
                bool rightPressed = Mouse.current.rightButton.wasPressedThisFrame;

                if (ActiveWeapon == 2)
                {
                    if (pressed && fireCooldown <= 0f)
                    {
                        knifeSwingTimer = 0.32f;
                        knifeSwingAlt = false;
                        fireCooldown = 0.42f;
                        ProceduralAudio.Instance?.PlayKarambit(false);
                        TryKnifeAttack(false);
                    }
                    else if (rightPressed && fireCooldown <= 0f)
                    {
                        knifeSwingTimer = 0.36f;
                        knifeSwingAlt = true;
                        fireCooldown = 0.68f;
                        ProceduralAudio.Instance?.PlayKarambit(true);
                        TryKnifeAttack(true);
                    }
                }
                else
                {
                    bool wantsFire = ActiveWeapon == 0 ? held : pressed;
                    if (wantsFire) TryFire(player);
                }
            }

            UpdateViewmodelAnimation(dt, player.CurrentSpeedRatio, Time.time);
        }

        private Vector2 ComputeDeterministicRecoil(PlayerController player)
        {
            Vector2[] pattern = ActiveWeapon == 0 ? AkPattern : DeaglePattern;
            int idx = Mathf.Min(sprayIdx, pattern.Length - 1);
            Vector2 pat = pattern[idx];

            float recPitch = pat.x;
            float recYaw = pat.y;

            if (player.IsCrouching && player.IsGrounded)
            {
                recPitch *= 0.85f;
                recYaw *= 0.85f;
            }

            // Deterministic movement / airborne recoil (moving shots NEVER go straight!)
            if (!player.IsGrounded)
            {
                recPitch += 4.8f + (idx % 3) * 0.8f;
                recYaw += -player.MoveRightInput * 2.8f + (idx % 2 == 0 ? 1.4f : -1.4f);
            }
            else if (player.CurrentMoveSpeed > 0.35f)
            {
                if (player.IsSlowWalking || player.IsCrouching)
                {
                    recPitch += 0.45f;
                    recYaw += -player.MoveRightInput * 0.35f - player.MoveFwdInput * 0.12f;
                }
                else
                {
                    recPitch += 2.2f + (idx % 4) * 0.5f;
                    recYaw += -player.MoveRightInput * 1.95f - player.MoveFwdInput * 0.65f + (idx % 2 == 0 ? 0.8f : -0.8f);
                }
            }

            return new Vector2(recPitch, recYaw);
        }

        private void TryFire(PlayerController player)
        {
            if (IsReloading)
            {
                if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && dryFireCooldown <= 0f)
                {
                    dryFireCooldown = 0.25f;
                    ProceduralAudio.Instance?.PlayDryFire();
                }
                return;
            }
            if (fireCooldown > 0f) return;
            if (Ammo[ActiveWeapon] <= 0)
            {
                if (dryFireCooldown <= 0f)
                {
                    dryFireCooldown = 0.30f;
                    ProceduralAudio.Instance?.PlayDryFire();
                }
                StartReload();
                return;
            }

            Ammo[ActiveWeapon]--;
            fireCooldown = ActiveWeapon == 0 ? 0.105f : 0.28f;

            Vector2 rec = ComputeDeterministicRecoil(player);
            sprayIdx++;
            sprayResetTimer = ActiveWeapon == 0 ? 0.44f : 0.52f;

            VisualRecoilPitch = rec.x * 0.65f + (ActiveWeapon == 1 ? 1.25f : 0.45f);
            VisualRecoilYaw = rec.y * 0.65f;

            TriggerViewmodelRecoil(ActiveWeapon == 0 ? 0.38f : 0.95f);
            if (ActiveWeapon == 0) barrelHeat = Mathf.Min(1.35f, barrelHeat + 0.19f);
            SpawnShellCasing();
            ProceduralAudio.Instance?.PlayWeaponShot(ActiveWeapon);
            NoiseBus.Emit(PlayerCamera.transform.position, 60f, NoiseKind.Gunshot);

            // Apply deterministic recoil rotation (pitch up = negative X rotation in Unity)
            Quaternion shotRot = PlayerCamera.transform.rotation * Quaternion.Euler(-rec.x, rec.y, 0f);
            Vector3 origin = PlayerCamera.transform.position;
            Vector3 dir = shotRot * Vector3.forward;

            RaycastHit[] hits = Physics.RaycastAll(origin, dir, 95f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Vector3 muzzleStart = origin + PlayerCamera.transform.right * 0.16f - PlayerCamera.transform.up * 0.10f + dir * 0.65f;
            Vector3 endPoint = origin + dir * 60f;
            float dmgMult = 1f;
            bool wallbanged = false;
            List<Vector3> holePts = new List<Vector3>();
            List<Vector3> holeNorms = new List<Vector3>();

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider is CharacterController) continue;

                HitboxZone hz = hit.collider.GetComponent<HitboxZone>();
                if (hz != null)
                {
                    if (hz.OwnerId == "local") continue; // Ignore local collider

                    endPoint = hit.point;
                    float dmg = HitboxZone.GetBaseDamage(hz.Zone) * dmgMult;
                    hz.OnZoneHit?.Invoke(dmg, hz.Zone, wallbanged);
                    OnLocalHitEnemy?.Invoke(hz.Zone, dmg, wallbanged);
                    HumanCharacter hc = hit.collider.GetComponentInParent<HumanCharacter>();
                    if (hc != null) hc.TriggerHitFlinch(hz.Zone);
                    if (Settings == null || Settings.BloodEffects)
                        SpawnBloodSplash(hit.point, hit.normal, hz.Zone == HitZoneType.Head, dir);

                    if (hz.Zone == HitZoneType.Head) ProceduralAudio.Instance?.PlayHeadshot();
                    else ProceduralAudio.Instance?.PlayBodyHit();
                    break;
                }
                if (hit.collider.isTrigger || hit.collider.gameObject.layer == HumanCharacter.CorpseLayer) continue;

                BreakableGlass glass = hit.collider.GetComponent<BreakableGlass>();
                if (glass != null)
                {
                    if (!glass.IsBroken) OnLocalBreak?.Invoke(hit.point);
                    glass.Shatter(hit.point, dir);
                    continue; // Bullet shatters glass and keeps going!
                }

                PoppableTire tire = hit.collider.GetComponent<PoppableTire>();
                if (tire != null && !tire.IsPopped)
                {
                    tire.Pop(hit.point, hit.normal);
                    OnLocalBreak?.Invoke(hit.point);
                    endPoint = hit.point;
                    break;
                }

                BreakableLight lamp = hit.collider.GetComponent<BreakableLight>();
                if (lamp != null && !lamp.IsBroken)
                {
                    lamp.Break(hit.point, hit.normal);
                    OnLocalBreak?.Invoke(hit.point);
                    endPoint = hit.point;
                    break;
                }

                SurfaceType surf = GetSurfaceType(hit.collider);
                PenetrableCrate pen = hit.collider.GetComponent<PenetrableCrate>();
                if (pen != null)
                {
                    SpawnBulletHole(hit.point, hit.normal);
                    SpawnSurfaceImpactFX(hit.point, hit.normal, surf);
                    holePts.Add(hit.point);
                    holeNorms.Add(hit.normal);
                    ProceduralAudio.Instance?.PlaySurfaceHitAt(surf, hit.point);
                    dmgMult = pen.DamageMultiplier; // 0.25f (%25)
                    wallbanged = true;
                    continue; // Bullet penetrates!
                }

                // Solid obstacle (wall, blue crate, car, tires, ground)
                SpawnBulletHole(hit.point, hit.normal);
                SpawnSurfaceImpactFX(hit.point, hit.normal, surf);
                ProceduralAudio.Instance?.PlaySurfaceHitAt(surf, hit.point);
                holePts.Add(hit.point);
                holeNorms.Add(hit.normal);
                endPoint = hit.point;
                break;
            }

            SpawnTracer(muzzleStart, endPoint, wallbanged ? new Color(1f, 0.55f, 0.15f) : new Color(1f, 0.90f, 0.45f));
            OnLocalShotFired?.Invoke(muzzleStart, endPoint, wallbanged, holePts, holeNorms);

            if (Ammo[ActiveWeapon] == 0) StartReload();
        }

        private void TryKnifeAttack(bool heavy)
        {
            if (PlayerCamera == null) return;
            Vector3 origin = PlayerCamera.transform.position;
            Vector3 dir = PlayerCamera.transform.forward;

            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.24f, dir, 2.3f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider is CharacterController) continue;

                HitboxZone hz = hit.collider.GetComponent<HitboxZone>();
                if (hz != null)
                {
                    if (hz.OwnerId == "local") continue;

                    HumanCharacter hc = hit.collider.GetComponentInParent<HumanCharacter>();
                    bool isBackstab = false;
                    if (hc != null)
                    {
                        Vector3 atkFwd = new Vector3(dir.x, 0f, dir.z);
                        Vector3 enemyFwd = new Vector3(hc.transform.forward.x, 0f, hc.transform.forward.z);
                        if (atkFwd.sqrMagnitude > 0.001f && enemyFwd.sqrMagnitude > 0.001f)
                            isBackstab = Vector3.Dot(atkFwd.normalized, enemyFwd.normalized) > 0.35f;
                    }

                    // CS2 knife balance: right-click backstab = 100 (instant kill), front right-click = 65; left-click = 40 (55 backstab)
                    float dmg = heavy ? (isBackstab ? 100f : 65f) : (isBackstab ? 55f : 40f);
                    hz.OnZoneHit?.Invoke(dmg, hz.Zone, false);
                    OnLocalHitEnemy?.Invoke(hz.Zone, dmg, false);
                    if (hc != null) hc.TriggerHitFlinch(hz.Zone);
                    if (Settings == null || Settings.BloodEffects)
                        SpawnBloodSplash(hit.point, hit.normal, dmg >= 100f, dir);

                    if (dmg >= 100f) ProceduralAudio.Instance?.PlayHeadshot();
                    else ProceduralAudio.Instance?.PlayBodyHit();
                    return;
                }
                if (hit.collider.isTrigger || hit.collider.gameObject.layer == HumanCharacter.CorpseLayer) continue;
                BreakableGlass glass = hit.collider.GetComponent<BreakableGlass>();
                if (glass != null)
                {
                    if (!glass.IsBroken) OnLocalBreak?.Invoke(hit.point);
                    glass.Shatter(hit.point, dir);
                    return;
                }
                PoppableTire tire = hit.collider.GetComponent<PoppableTire>();
                if (tire != null && !tire.IsPopped)
                {
                    tire.Pop(hit.point, hit.normal);
                    OnLocalBreak?.Invoke(hit.point);
                    return;
                }
                BreakableLight lamp = hit.collider.GetComponent<BreakableLight>();
                if (lamp != null && !lamp.IsBroken)
                {
                    lamp.Break(hit.point, hit.normal);
                    OnLocalBreak?.Invoke(hit.point);
                    return;
                }
                // Hit a solid wall/crate/ground -> leave a knife slash mark & play matching surface sound!
                SurfaceType surf = GetSurfaceType(hit.collider);
                SpawnKnifeSlash(hit.point, hit.normal, heavy);
                SpawnSurfaceImpactFX(hit.point, hit.normal, surf);
                ProceduralAudio.Instance?.PlaySurfaceHitAt(surf, hit.point);
                OnLocalKnifeSwing?.Invoke(heavy, true, hit.point, hit.normal, surf);
                return;
            }
            OnLocalKnifeSwing?.Invoke(heavy, false, origin, dir, SurfaceType.Stone);
        }

        /// <summary>Replays a remote LAN player's knife swing / wall slash.</summary>
        public void ReplayRemoteKnifeSlash(bool heavy, bool hitSurface, Vector3 pos, Vector3 normal, SurfaceType surf)
        {
            if (hitSurface)
            {
                SpawnKnifeSlash(pos, normal, heavy);
                SpawnSurfaceImpactFX(pos, normal, surf);
                ProceduralAudio.Instance?.PlaySurfaceHitAt(surf, pos, 0.7f);
            }
            else
            {
                ProceduralAudio.Instance?.PlayWeaponShotAt(2, pos);
            }
        }

        private void TriggerViewmodelRecoil(float amount)
        {
            recoilVel += amount * 14f;
            recoilPos = Mathf.Min(1.2f, recoilPos + amount * 0.55f);
            recoilRoll = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * amount * 4.5f;
            blowback = 1f;
            flashTimer = 0.032f;

            if (flashGroup != null)
            {
                Transform rig = ActiveWeapon == 0 ? (akRig != null ? akRig.transform : viewmodelRoot) : (deagleRig != null ? deagleRig.transform : viewmodelRoot);
                flashGroup.transform.SetParent(rig, false);
                // Placed cleanly past each barrel's measured max.z (AK: 0.67 -> 0.73, Deagle: 0.19 -> 0.245)
                flashGroup.transform.localPosition = ActiveWeapon == 0 ? new Vector3(0f, 0.018f, 0.73f) : new Vector3(0f, 0.028f, 0.245f);
                flashGroup.transform.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));
                float fScale = UnityEngine.Random.Range(0.85f, 1.15f);
                flashGroup.transform.localScale = Vector3.one * fScale;
                if (flashLight != null)
                {
                    // At night the shot lights up the surroundings and gives the shooter away.
                    bool night = ArenaLightingController.Instance != null && ArenaLightingController.Instance.IsNight;
                    flashLight.range = night ? 11f : 4.2f;
                    flashLight.intensity = night ? 9f : 1.55f;
                }
                flashGroup.SetActive(true);
            }
        }

        private void UpdateViewmodelAnimation(float dt, float speedRatio, float time)
        {
            float springForce = -recoilPos * 140f - recoilVel * 18f;
            recoilVel += springForce * dt;
            recoilPos = Mathf.Clamp(recoilPos + recoilVel * dt, -0.05f, 1.25f);
            recoilRoll = Mathf.Lerp(recoilRoll, 0f, dt * 16f);
            blowback = Mathf.Max(0f, blowback - dt * 13f);

            knifeSwingTimer = Mathf.Max(0f, knifeSwingTimer - dt);
            flashTimer = Mathf.Max(0f, flashTimer - dt);
            if (flashGroup != null) flashGroup.SetActive(flashTimer > 0f && ActiveWeapon != 2);

            float bobX = Mathf.Cos(time * 8f) * 0.010f * speedRatio + swayX;
            float bobY = Mathf.Abs(Mathf.Sin(time * 8f)) * 0.012f * speedRatio - swayY - landingDip + Mathf.Sin(time * 1.9f) * 0.0022f;
            float rp = IsReloading ? 1f - (reloadTimer / reloadDuration) : 0f;
            float ep = IsEquipping ? 1f - (equipTimer / Mathf.Max(0.01f, equipDuration)) : 1f;

            if (karambitLeftHand != null)
            {
                bool knifeOut = karambitRig != null && karambitRig.activeSelf;
                if (karambitLeftHand.gameObject.activeSelf != knifeOut) karambitLeftHand.gameObject.SetActive(knifeOut);
                float lower = IsEquipping ? 1f - Mathf.SmoothStep(0f, 1f, ep) : 0f;
                float slash = knifeSwingTimer > 0f ? Mathf.Sin(knifeSwingTimer / (knifeSwingAlt ? 0.36f : 0.32f) * Mathf.PI) : 0f;
                karambitLeftHand.localPosition = KarambitHip + new Vector3(
                    -bobX * 0.6f - slash * 0.03f,
                    -bobY - 0.20f * lower - slash * 0.025f,
                    -0.04f * lower - slash * 0.03f);
            }

            if (ActiveWeapon == 0 && akRig != null)
            {
                if (IsEquipping)
                {
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ep / 0.55f));
                    float boltRack = (ep > 0.42f && ep < 0.85f) ? Mathf.Sin(((ep - 0.42f) / 0.43f) * Mathf.PI) : 0f;
                    if (akBolt != null) akBolt.localPosition = new Vector3(0, 0, -boltRack * 0.075f);
                    if (akMag != null) akMag.localPosition = Vector3.zero;
                    if (akLeftHand != null) akLeftHand.localPosition = Vector3.zero;
                    akRig.transform.localPosition = AkHip + new Vector3(bobX, -bobY - 0.24f * (1f - lift), -0.08f * (1f - lift));
                    akRig.transform.localRotation = Quaternion.Euler(AkBaseRot + new Vector3(26f * (1f - lift), -16f * (1f - lift), -18f * (1f - lift) - boltRack * 6f));
                }
                else
                {
                    if (akBolt != null) akBolt.localPosition = new Vector3(0, 0, -blowback * 0.075f);
                    if (IsReloading)
                    {
                        float magDrop = rp < 0.28f ? -0.26f * (rp / 0.28f) : (rp < 0.62f ? -0.26f * (1f - (rp - 0.28f) / 0.34f) : 0f);
                        if (akMag != null) akMag.localPosition = new Vector3(0, magDrop, 0);
                        if (akLeftHand != null) akLeftHand.localPosition = ReloadHandOffset(rp, 0.62f, magDrop, new Vector3(-0.005f, -0.105f, -0.145f));
                        // Gun comes up and rolls so the magazine is in view.
                        float show = Mathf.SmoothStep(0f, 1f, Mathf.Min(rp, 1f - rp) / 0.16f);
                        akRig.transform.localPosition = AkHip + new Vector3(bobX - 0.035f * show, -bobY + 0.075f * show, 0.03f * show);
                        akRig.transform.localRotation = Quaternion.Euler(AkBaseRot + new Vector3(-17f * show, -14f * show, -26f * show));
                    }
                    else
                    {
                        if (akMag != null) akMag.localPosition = Vector3.zero;
                        if (akLeftHand != null) akLeftHand.localPosition = Vector3.zero;
                        akRig.transform.localPosition = AkHip + new Vector3(bobX, -bobY + recoilPos * 0.015f, -recoilPos * 0.075f);
                        akRig.transform.localRotation = Quaternion.Euler(AkBaseRot + new Vector3(-recoilPos * 7.2f, 0f, recoilRoll * 0.70f + strafeTilt));
                    }
                }
            }
            else if (ActiveWeapon == 1 && deagleRig != null)
            {
                if (IsEquipping)
                {
                    float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ep / 0.68f));
                    float seat = (ep > 0.48f && ep < 0.90f) ? Mathf.Sin(((ep - 0.48f) / 0.42f) * Mathf.PI) : 0f;
                    if (deagleSlide != null) deagleSlide.localPosition = new Vector3(0, 0, -seat * 0.045f);
                    if (deagleHammer != null) deagleHammer.localRotation = Quaternion.Euler(-22f, 0f, 0f);
                    if (deagleMag != null) deagleMag.localPosition = Vector3.zero;
                    if (deagleLeftHand != null) deagleLeftHand.localPosition = Vector3.zero;
                    deagleRig.transform.localPosition = DeagleHip + new Vector3(bobX, -bobY - 0.22f * (1f - lift), -0.06f * (1f - lift));
                    deagleRig.transform.localRotation = Quaternion.Euler(DeagleBaseRot + new Vector3(34f * (1f - lift), -12f * (1f - lift), 24f * (1f - lift)));
                }
                else
                {
                    if (deagleSlide != null) deagleSlide.localPosition = new Vector3(0, 0, -blowback * 0.065f);
                    if (deagleHammer != null) deagleHammer.localRotation = Quaternion.Euler(-22f - blowback * 38f, 0f, 0f);

                    if (IsReloading)
                    {
                        float magDrop = rp < 0.35f ? -0.28f * (rp / 0.35f) : (rp < 0.72f ? -0.28f * (1f - (rp - 0.35f) / 0.37f) : 0f);
                        if (deagleMag != null) deagleMag.localPosition = new Vector3(0, magDrop, 0);
                        if (deagleLeftHand != null) deagleLeftHand.localPosition = ReloadHandOffset(rp, 0.72f, magDrop, new Vector3(-0.01f, -0.075f, -0.02f));
                        float show = Mathf.SmoothStep(0f, 1f, Mathf.Min(rp, 1f - rp) / 0.16f);
                        deagleRig.transform.localPosition = DeagleHip + new Vector3(bobX - 0.045f * show, -bobY + 0.075f * show, 0f);
                        deagleRig.transform.localRotation = Quaternion.Euler(DeagleBaseRot + new Vector3(-20f * show, -16f * show, -22f * show));
                    }
                    else
                    {
                        if (deagleMag != null) deagleMag.localPosition = Vector3.zero;
                        if (deagleLeftHand != null) deagleLeftHand.localPosition = Vector3.zero;
                        deagleRig.transform.localPosition = DeagleHip + new Vector3(bobX, -bobY + recoilPos * 0.035f, -recoilPos * 0.12f);
                        deagleRig.transform.localRotation = Quaternion.Euler(DeagleBaseRot + new Vector3(-recoilPos * 25f, 0f, recoilRoll * 1.3f + strafeTilt));
                    }
                }
            }
            else if (ActiveWeapon == 2 && karambitRig != null)
            {
                float swing = knifeSwingTimer > 0f ? Mathf.Sin((knifeSwingTimer / (knifeSwingAlt ? 0.36f : 0.32f)) * Mathf.PI) : 0f;
                Vector3 basePos = KarambitHip + new Vector3(bobX, -bobY, 0f);
                Vector3 baseRot = KarambitBaseRot;

                if (IsEquipping)
                {
                    float lift = Mathf.SmoothStep(0f, 1f, ep);
                    karambitRig.transform.localPosition = basePos + new Vector3(0.05f * (1f - lift), -0.20f * (1f - lift), -0.04f * (1f - lift));
                    karambitRig.transform.localRotation = Quaternion.Euler(baseRot + new Vector3(22f * (1f - lift), -16f * (1f - lift), 18f * (1f - lift)));
                    karambitPivot.localRotation = Quaternion.Euler(-360f * lift, 0f, 0f);
                    if (karambitHand != null) karambitHand.localPosition = RingHold * Mathf.Sin(ep * Mathf.PI);
                }
                else if (swing > 0.001f)
                {
                    karambitRig.transform.localPosition = basePos + new Vector3(
                        -swing * (knifeSwingAlt ? 0.14f : 0.22f),
                        swing * 0.05f,
                        swing * 0.15f
                    );
                    karambitRig.transform.localRotation = Quaternion.Euler(baseRot + new Vector3(
                        swing * (knifeSwingAlt ? 44f : -32f),
                        swing * (knifeSwingAlt ? -28f : -46f),
                        swing * 24f
                    ));
                    karambitPivot.localRotation = Quaternion.identity;
                    if (karambitHand != null) karambitHand.localPosition = Vector3.zero;
                }
                else if (InspectTimer > 0f)
                {
                    // Karambit inspect: raise inward, rapid ring-finger twirl, blade sheen tilt, smooth settle
                    float totalDur = 1.65f;
                    float p = Mathf.Clamp01(1f - (InspectTimer / totalDur));
                    float lift;
                    float spinDeg;
                    float tiltYaw;
                    float tiltRoll;

                    if (p < 0.55f)
                    {
                        float u = p / 0.55f;
                        lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u * 2.4f));
                        float easeOut = 1f - Mathf.Pow(1f - u, 3f);
                        spinDeg = -720f * easeOut; // 2 snappy revolutions around finger ring
                        tiltYaw = -12f * lift;
                        tiltRoll = 16f * lift;
                    }
                    else if (p < 0.82f)
                    {
                        float u = (p - 0.55f) / 0.27f;
                        lift = 1f;
                        spinDeg = -720f + Mathf.Sin(u * Mathf.PI) * 18f;
                        tiltYaw = -12f + Mathf.Sin(u * Mathf.PI * 2f) * 14f;
                        tiltRoll = 16f + Mathf.Sin(u * Mathf.PI) * 14f;
                    }
                    else
                    {
                        float u = (p - 0.82f) / 0.18f;
                        lift = Mathf.SmoothStep(1f, 0f, u);
                        spinDeg = -720f;
                        tiltYaw = -12f * lift;
                        tiltRoll = 16f * lift;
                    }

                    karambitRig.transform.localPosition = basePos + new Vector3(-0.08f * lift, 0.06f * lift, 0.05f * lift);
                    karambitRig.transform.localRotation = Quaternion.Euler(baseRot + new Vector3(6f * lift, tiltYaw, tiltRoll));
                    karambitPivot.localRotation = Quaternion.Euler(spinDeg, 0f, 0f);
                    if (karambitHand != null) karambitHand.localPosition = RingHold * lift;
                }
                else
                {
                    karambitRig.transform.localPosition = basePos;
                    karambitRig.transform.localRotation = Quaternion.Euler(baseRot);
                    karambitPivot.localRotation = Quaternion.identity;
                    if (karambitHand != null) karambitHand.localPosition = Vector3.zero;
                }
            }
        }

        public void SpawnBulletHole(Vector3 point, Vector3 normal)
        {
            GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(hole.GetComponent<Collider>());
            hole.name = "BulletHole";
            hole.transform.position = point + normal * 0.005f;
            hole.transform.rotation = Quaternion.LookRotation(-normal);
            hole.transform.Rotate(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            float hScale = UnityEngine.Random.Range(0.046f, 0.060f);
            hole.transform.localScale = new Vector3(hScale, hScale, 1f);

            Material instMat = new Material(bulletHoleMat);
            hole.GetComponent<Renderer>().sharedMaterial = instMat;

            BulletHoleDecal decal = hole.AddComponent<BulletHoleDecal>();
            decal.Initialize(instMat, 15f, 2.5f);

            while (bulletHoles.Count > 0 && bulletHoles.Peek() == null)
                bulletHoles.Dequeue();

            bulletHoles.Enqueue(hole);
            while (bulletHoles.Count > 150)
            {
                GameObject old = bulletHoles.Dequeue();
                if (old != null) Destroy(old);
            }
        }

        public void SpawnKnifeSlash(Vector3 point, Vector3 normal, bool heavy)
        {
            GameObject slash = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(slash.GetComponent<Collider>());
            slash.name = "KnifeSlash";
            slash.transform.position = point + normal * 0.005f;
            slash.transform.rotation = Quaternion.LookRotation(-normal);
            slash.transform.Rotate(0f, 0f, heavy ? -14f : 34f);
            slash.transform.localScale = heavy ? new Vector3(0.50f, 0.17f, 1f) : new Vector3(0.42f, 0.13f, 1f);

            Material instMat = new Material(knifeSlashMat);
            slash.GetComponent<Renderer>().sharedMaterial = instMat;

            BulletHoleDecal decal = slash.AddComponent<BulletHoleDecal>();
            decal.Initialize(instMat, 15f, 2.5f);

            while (bulletHoles.Count > 0 && bulletHoles.Peek() == null)
                bulletHoles.Dequeue();

            bulletHoles.Enqueue(slash);
            while (bulletHoles.Count > 150)
            {
                GameObject old = bulletHoles.Dequeue();
                if (old != null) Destroy(old);
            }
        }

        public void SpawnBloodSplash(Vector3 point, Vector3 normal, bool headshot, Vector3 shotDir = default)
        {
            // 1. Elongated crimson blood streaks (no round spheres!)
            int count = headshot ? 20 : 12;
            for (int i = 0; i < count; i++)
            {
                GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(drop.GetComponent<Collider>());
                drop.name = "BloodStreak";
                float thick = UnityEngine.Random.Range(0.008f, headshot ? 0.018f : 0.014f);
                float len = thick * UnityEngine.Random.Range(2.4f, 4.6f);
                drop.transform.localScale = new Vector3(thick, thick, len);
                drop.transform.position = point + normal * 0.035f + UnityEngine.Random.insideUnitSphere * 0.04f;
                drop.GetComponent<Renderer>().sharedMaterial = bloodMat;

                Rigidbody rb = drop.AddComponent<Rigidbody>();
                rb.useGravity = true;
                Vector3 burst = normal * UnityEngine.Random.Range(1.8f, 4.4f)
                    + UnityEngine.Random.insideUnitSphere * (headshot ? 2.5f : 1.7f)
                    + Vector3.up * UnityEngine.Random.Range(0.4f, 1.8f);
                rb.linearVelocity = burst;
                if (burst.sqrMagnitude > 0.01f) drop.transform.rotation = Quaternion.LookRotation(burst);
                Destroy(drop, UnityEngine.Random.Range(0.35f, 0.62f));
            }

            // 2. Organic jagged blood splatter billboards (replaces round red balls!)
            int puffs = headshot ? 3 : 2;
            for (int i = 0; i < puffs; i++)
            {
                Vector3 offset = UnityEngine.Random.insideUnitSphere * (headshot ? 0.09f : 0.05f);
                SpawnTexturedBillboard(
                    point + offset,
                    bloodSplatterTex,
                    new Color(1f, 1f, 1f, headshot ? 0.92f : 0.80f),
                    headshot ? 0.18f : 0.14f,
                    headshot ? 0.72f : 0.52f,
                    normal * 0.35f + Vector3.up * 0.12f,
                    headshot ? 0.36f : 0.28f
                );
            }

            // 3. Headshot helmet dink sparks!
            if (headshot)
            {
                for (int i = 0; i < 6; i++)
                {
                    GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    DestroyImmediate(sp.GetComponent<Collider>());
                    sp.name = "HelmetSpark";
                    float w = UnityEngine.Random.Range(0.008f, 0.015f);
                    sp.transform.localScale = new Vector3(w, w, w * 4.2f);
                    sp.transform.position = point + normal * 0.03f;
                    sp.GetComponent<Renderer>().sharedMaterial = sparkMat;

                    Rigidbody rb = sp.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    Vector3 vel = normal * UnityEngine.Random.Range(3.2f, 6.2f)
                        + UnityEngine.Random.insideUnitSphere * 2.6f
                        + Vector3.up * UnityEngine.Random.Range(0.8f, 2.2f);
                    rb.linearVelocity = vel;
                    if (vel.sqrMagnitude > 0.01f) sp.transform.rotation = Quaternion.LookRotation(vel);
                    Destroy(sp, UnityEngine.Random.Range(0.14f, 0.26f));
                }
            }

            // 4. Exit blood splatter decal on wall/crate behind the enemy
            if (shotDir.sqrMagnitude > 0.01f)
            {
                RaycastHit[] behind = Physics.RaycastAll(point + shotDir.normalized * 0.25f, shotDir.normalized, 3.2f, ~0, QueryTriggerInteraction.Ignore);
                Array.Sort(behind, (a, b) => a.distance.CompareTo(b.distance));
                for (int i = 0; i < behind.Length; i++)
                {
                    Collider col = behind[i].collider;
                    if (col == null || col is CharacterController || col.gameObject.layer == HumanCharacter.CorpseLayer) continue;
                    if (col.GetComponent<HitboxZone>() != null) continue;
                    SpawnBloodDecal(behind[i].point, behind[i].normal, headshot);
                    break;
                }
            }
        }

        private void SpawnBloodDecal(Vector3 point, Vector3 normal, bool headshot)
        {
            GameObject decalGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(decalGo.GetComponent<Collider>());
            decalGo.name = "BloodDecal";
            decalGo.transform.position = point + normal * 0.007f;
            decalGo.transform.rotation = Quaternion.LookRotation(-normal);
            decalGo.transform.Rotate(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            float sz = UnityEngine.Random.Range(headshot ? 0.44f : 0.30f, headshot ? 0.64f : 0.46f);
            decalGo.transform.localScale = new Vector3(sz, sz * UnityEngine.Random.Range(0.82f, 1.18f), 1f);

            Material instMat = CreateTransparentDecalMaterial(ProceduralTextures.GetSafeUnlitShader(), bloodSplatterTex);
            instMat.color = new Color(0.95f, 0.95f, 0.95f, 0.88f);
            decalGo.GetComponent<Renderer>().sharedMaterial = instMat;

            BulletHoleDecal decal = decalGo.AddComponent<BulletHoleDecal>();
            decal.Initialize(instMat, 15f, 3.0f);

            while (bulletHoles.Count > 0 && bulletHoles.Peek() == null) bulletHoles.Dequeue();
            bulletHoles.Enqueue(decalGo);
        }

        public void SpawnLandingDust(Vector3 feetPos, SurfaceType surf)
        {
            if (surf != SurfaceType.Dirt && surf != SurfaceType.Stone) return;
            Color col = surf == SurfaceType.Dirt
                ? new Color(0.56f, 0.47f, 0.34f, 0.42f)
                : new Color(0.76f, 0.74f, 0.68f, 0.36f);
            for (int i = 0; i < 4; i++)
            {
                float ang = (i / 4f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.35f, 0.35f);
                Vector3 outDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                SpawnTexturedBillboard(
                    feetPos + outDir * 0.22f + Vector3.up * 0.08f,
                    smokePuffTex,
                    col,
                    0.16f,
                    0.62f,
                    outDir * 0.85f + Vector3.up * 0.32f,
                    0.52f
                );
            }
        }

        private void SpawnBarrelSmokeWisp()
        {
            if (akRig == null || viewmodelRoot == null) return;
            Vector3 worldTip = akRig.transform.TransformPoint(new Vector3(0f, 0.022f, 0.72f));
            Vector3 localTip = viewmodelRoot.InverseTransformPoint(worldTip);

            GameObject wisp = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(wisp.GetComponent<Collider>());
            wisp.name = "BarrelSmoke";
            wisp.layer = ViewmodelLayer;
            wisp.transform.SetParent(viewmodelRoot, false);
            wisp.transform.localPosition = localTip + new Vector3(UnityEngine.Random.Range(-0.006f, 0.006f), 0f, 0f);
            wisp.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            wisp.transform.localScale = Vector3.one * 0.032f;

            float heatAlpha = Mathf.Clamp01((barrelHeat - 0.40f) / 0.70f) * 0.36f;
            Color col = new Color(0.84f, 0.84f, 0.86f, heatAlpha);
            Material mat = CreateTransparentDecalMaterial(ProceduralTextures.GetSafeUnlitShader(), smokePuffTex);
            mat.color = col;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            wisp.GetComponent<Renderer>().sharedMaterial = mat;

            ImpactDustPuff anim = wisp.AddComponent<ImpactDustPuff>();
            Vector3 localDrift = new Vector3(UnityEngine.Random.Range(-0.04f, 0.04f), UnityEngine.Random.Range(0.14f, 0.22f), UnityEngine.Random.Range(-0.02f, 0.03f));
            anim.Initialize(mat, col, 0.032f, 0.14f, localDrift, UnityEngine.Random.Range(0.75f, 1.15f), false, true);
        }

        private static SurfaceType GetSurfaceType(Collider col)
        {
            if (col == null) return SurfaceType.Stone;
            SurfaceMaterial sm = col.GetComponent<SurfaceMaterial>();
            if (sm != null) return sm.Surface;
            sm = col.GetComponentInParent<SurfaceMaterial>();
            if (sm != null) return sm.Surface;
            if (col.GetComponent<PenetrableCrate>() != null) return SurfaceType.Wood;
            return SurfaceType.Stone;
        }

        public void SpawnSurfaceImpactFX(Vector3 point, Vector3 normal, SurfaceType surf)
        {
            if (surf == SurfaceType.Metal)
            {
                // Bright spark burst + brief hot flash
                for (int i = 0; i < 9; i++)
                {
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.name = "MetalSpark";
                    float s = UnityEngine.Random.Range(0.010f, 0.020f);
                    p.transform.localScale = new Vector3(s * 0.55f, s * 0.55f, s * 3.2f);
                    p.transform.position = point + normal * 0.02f;
                    p.GetComponent<Renderer>().sharedMaterial = sparkMat;

                    Rigidbody rb = p.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    Vector3 vel = normal * UnityEngine.Random.Range(3.2f, 6.2f) + UnityEngine.Random.insideUnitSphere * 2.4f + Vector3.up * UnityEngine.Random.Range(0.4f, 1.8f);
                    rb.linearVelocity = vel;
                    p.transform.rotation = Quaternion.LookRotation(vel.sqrMagnitude > 0.01f ? vel : normal);
                    Destroy(p, UnityEngine.Random.Range(0.14f, 0.28f));
                }
                SpawnImpactDustPuff(point, normal, new Color(1f, 0.85f, 0.35f, 0.75f), 0.06f, 0.18f, 0.08f);
            }
            else if (surf == SurfaceType.Wood)
            {
                // Flying wood splinters + warm sawdust puff
                for (int i = 0; i < 8; i++)
                {
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.name = "WoodSplinter";
                    p.transform.localScale = new Vector3(UnityEngine.Random.Range(0.010f, 0.020f), UnityEngine.Random.Range(0.008f, 0.016f), UnityEngine.Random.Range(0.045f, 0.095f));
                    p.transform.position = point + normal * 0.025f;
                    p.transform.rotation = UnityEngine.Random.rotation;
                    p.GetComponent<Renderer>().sharedMaterial = woodChipMat;

                    Rigidbody rb = p.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    rb.linearVelocity = normal * UnityEngine.Random.Range(1.8f, 3.6f) + UnityEngine.Random.insideUnitSphere * 1.6f + Vector3.up * UnityEngine.Random.Range(0.5f, 1.4f);
                    rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 18f;
                    Destroy(p, UnityEngine.Random.Range(0.30f, 0.55f));
                }
                SpawnImpactDustPuff(point, normal, new Color(0.68f, 0.52f, 0.32f, 0.52f), 0.08f, 0.34f, 0.36f);
            }
            else if (surf == SurfaceType.Dirt)
            {
                // Rising earth dust clouds + dark soil clumps
                for (int i = 0; i < 6; i++)
                {
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.name = "DirtClump";
                    p.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.020f, 0.044f);
                    p.transform.position = point + normal * 0.025f;
                    p.GetComponent<Renderer>().sharedMaterial = dirtPuffMat;

                    Rigidbody rb = p.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    rb.linearVelocity = normal * UnityEngine.Random.Range(1.4f, 3.0f) + UnityEngine.Random.insideUnitSphere * 1.4f + Vector3.up * UnityEngine.Random.Range(0.8f, 2.0f);
                    Destroy(p, UnityEngine.Random.Range(0.28f, 0.50f));
                }
                for (int i = 0; i < 2; i++)
                    SpawnImpactDustPuff(point + UnityEngine.Random.insideUnitSphere * 0.05f, normal, new Color(0.52f, 0.43f, 0.30f, 0.55f), 0.10f, 0.46f, 0.48f);
            }
            else if (surf == SurfaceType.Glass)
            {
                // Tumbling bright glass shards
                for (int i = 0; i < 9; i++)
                {
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.name = "GlassShard";
                    p.transform.localScale = new Vector3(UnityEngine.Random.Range(0.022f, 0.052f), UnityEngine.Random.Range(0.020f, 0.046f), 0.006f);
                    p.transform.position = point + normal * 0.02f;
                    p.transform.rotation = UnityEngine.Random.rotation;
                    p.GetComponent<Renderer>().sharedMaterial = glassShardMat;

                    Rigidbody rb = p.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    rb.linearVelocity = normal * UnityEngine.Random.Range(2.0f, 4.2f) + UnityEngine.Random.insideUnitSphere * 1.8f + Vector3.up * UnityEngine.Random.Range(0.4f, 1.4f);
                    rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 22f;
                    Destroy(p, UnityEngine.Random.Range(0.32f, 0.60f));
                }
            }
            else if (surf == SurfaceType.Rubber)
            {
                // Dark rubber flecks
                for (int i = 0; i < 5; i++)
                {
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.name = "RubberFleck";
                    p.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.016f, 0.032f);
                    p.transform.position = point + normal * 0.02f;
                    p.GetComponent<Renderer>().sharedMaterial = rubberChipMat;

                    Rigidbody rb = p.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    rb.linearVelocity = normal * UnityEngine.Random.Range(1.8f, 3.2f) + UnityEngine.Random.insideUnitSphere * 1.2f + Vector3.up * 0.6f;
                    Destroy(p, UnityEngine.Random.Range(0.22f, 0.42f));
                }
            }
            else
            {
                // Stone / concrete dust + chips
                for (int i = 0; i < 6; i++)
                {
                    GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.name = "StoneChip";
                    p.transform.localScale = Vector3.one * UnityEngine.Random.Range(0.014f, 0.030f);
                    p.transform.position = point + normal * 0.02f;
                    p.transform.rotation = UnityEngine.Random.rotation;
                    p.GetComponent<Renderer>().sharedMaterial = stoneDustMat;

                    Rigidbody rb = p.AddComponent<Rigidbody>();
                    rb.useGravity = true;
                    rb.linearVelocity = normal * UnityEngine.Random.Range(1.8f, 3.5f) + UnityEngine.Random.insideUnitSphere * 1.5f + Vector3.up * 0.7f;
                    rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 16f;
                    Destroy(p, UnityEngine.Random.Range(0.24f, 0.44f));
                }
                SpawnImpactDustPuff(point, normal, new Color(0.80f, 0.76f, 0.68f, 0.50f), 0.09f, 0.40f, 0.42f);
            }
        }

        private void SpawnImpactDustPuff(Vector3 point, Vector3 normal, Color color, float startScale, float endScale, float duration)
        {
            SpawnTexturedBillboard(point + normal * 0.04f, smokePuffTex, color, startScale, endScale, normal * 0.45f + Vector3.up * 0.35f, duration);
        }

        private void SpawnTexturedBillboard(Vector3 pos, Texture2D tex, Color color, float startScale, float endScale, Vector3 drift, float duration)
        {
            GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Quad);
            DestroyImmediate(puff.GetComponent<Collider>());
            puff.name = "ImpactBillboard";
            puff.transform.position = pos;
            puff.transform.localScale = Vector3.one * startScale;

            Material mat = CreateTransparentDecalMaterial(ProceduralTextures.GetSafeUnlitShader(), tex);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            puff.GetComponent<Renderer>().sharedMaterial = mat;

            ImpactDustPuff anim = puff.AddComponent<ImpactDustPuff>();
            anim.Initialize(mat, color, startScale, endScale, drift, duration, true, false);
        }

        public void ClearBulletHoles()
        {
            while (bulletHoles.Count > 0)
            {
                GameObject h = bulletHoles.Dequeue();
                if (h != null) Destroy(h);
            }
            while (activeShells.Count > 0)
            {
                GameObject s = activeShells.Dequeue();
                if (s != null) Destroy(s);
            }
        }

        public void SpawnTracer(Vector3 start, Vector3 end, Color color)
        {
            Vector3 delta = end - start;
            float totalDist = delta.magnitude;
            if (totalDist < 2.2f) return;

            GameObject go = new GameObject("Tracer");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = 0.0035f;
            lr.endWidth = 0.0095f;
            lr.material = tracerMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            // Subtle, semi-transparent CS2-style flying bullet streak (tail fades out to 0 alpha)
            Color tailCol = new Color(color.r, color.g, color.b, 0f);
            Color headCol = new Color(Mathf.Lerp(color.r, 1f, 0.45f), Mathf.Lerp(color.g, 0.96f, 0.45f), Mathf.Lerp(color.b, 0.80f, 0.45f), 0.58f);
            lr.startColor = tailCol;
            lr.endColor = headCol;

            BulletTracerAnim anim = go.AddComponent<BulletTracerAnim>();
            anim.Initialize(lr, start, end, 175f, 4.2f);
        }

        private void SpawnShellCasing()
        {
            if (PlayerCamera == null) return;
            Vector3 ejectPos = PlayerCamera.transform.position
                + PlayerCamera.transform.right * 0.25f
                + PlayerCamera.transform.forward * 0.36f
                - PlayerCamera.transform.up * 0.14f;
            SpawnWorldShellCasing(ejectPos, PlayerCamera.transform.right, PlayerCamera.transform.up, ActiveWeapon == 1);
        }

        public void SpawnWorldShellCasing(Vector3 origin, Vector3 right, Vector3 up, bool isPistol)
        {
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shell.name = "ShellCasing";
            shell.layer = HumanCharacter.CorpseLayer;
            // Rifle casing is slightly longer than pistol casing
            shell.transform.localScale = isPistol ? new Vector3(0.013f, 0.014f, 0.013f) : new Vector3(0.012f, 0.022f, 0.012f);
            shell.transform.position = origin;
            shell.transform.rotation = Quaternion.LookRotation(right) * Quaternion.Euler(90f, 0f, 0f);
            shell.GetComponent<Renderer>().sharedMaterial = brassMat;

            Collider col = shell.GetComponent<Collider>();
            if (col != null) col.sharedMaterial = shellPhysMat;

            Rigidbody rb = shell.AddComponent<Rigidbody>();
            rb.mass = 0.015f;
            rb.useGravity = true;
            rb.linearDamping = 0.25f;
            rb.angularDamping = 0.35f;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearVelocity = right * UnityEngine.Random.Range(1.8f, 2.9f)
                + up * UnityEngine.Random.Range(1.1f, 2.0f)
                + UnityEngine.Random.insideUnitSphere * 0.35f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 24f;

            ShellCasing casing = shell.AddComponent<ShellCasing>();
            casing.Initialize(10f);

            while (activeShells.Count > 0 && activeShells.Peek() == null)
                activeShells.Dequeue();
            activeShells.Enqueue(shell);
            while (activeShells.Count > 60)
            {
                GameObject old = activeShells.Dequeue();
                if (old != null) Destroy(old);
            }
        }
    }

    public class ShellCasing : MonoBehaviour
    {
        private float lifetime = 10f;
        private float elapsed;
        private float lastBounceTime = -1f;
        private int bounceCount;
        private Vector3 initialScale;

        public void Initialize(float lifeSeconds)
        {
            lifetime = Mathf.Max(2f, lifeSeconds);
            initialScale = transform.localScale;
        }

        private void OnCollisionEnter(Collision col)
        {
            if (bounceCount >= 3 || Time.time - lastBounceTime < 0.075f) return;
            float speed = col.relativeVelocity.magnitude;
            if (speed < 0.35f) return;

            lastBounceTime = Time.time;
            bounceCount++;

            SurfaceType surf = SurfaceType.Dirt;
            if (col.collider != null)
            {
                SurfaceMaterial sm = col.collider.GetComponent<SurfaceMaterial>();
                if (sm == null) sm = col.collider.GetComponentInParent<SurfaceMaterial>();
                if (sm != null) surf = sm.Surface;
                else if (col.collider.GetComponent<PenetrableCrate>() != null) surf = SurfaceType.Wood;
            }
            Vector3 hitPos = col.contactCount > 0 ? col.GetContact(0).point : transform.position;
            ProceduralAudio.Instance?.PlayShellBounceAt(surf, hitPos, speed);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
                return;
            }
            float fadeStart = lifetime - 0.45f;
            if (elapsed > fadeStart)
            {
                float t = 1f - (elapsed - fadeStart) / 0.45f;
                transform.localScale = initialScale * Mathf.Clamp01(t);
            }
        }
    }

    public class ImpactDustPuff : MonoBehaviour
    {
        private Material mat;
        private Color baseColor;
        private float startScale;
        private float endScale;
        private Vector3 drift;
        private float duration;
        private float elapsed;
        private bool faceCamera;
        private bool useLocalSpace;
        private float spinAngle;

        public void Initialize(Material m, Color col, float s0, float s1, Vector3 vel, float dur, bool billboard = false, bool localSpace = false)
        {
            mat = m;
            baseColor = col;
            startScale = s0;
            endScale = s1;
            drift = vel;
            duration = Mathf.Max(0.05f, dur);
            faceCamera = billboard;
            useLocalSpace = localSpace;
            spinAngle = UnityEngine.Random.Range(0f, 360f);
            if (faceCamera && Camera.main != null)
                transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, spinAngle);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            if (useLocalSpace)
                transform.localPosition += drift * Time.deltaTime * (1f - t * 0.5f);
            else
                transform.position += drift * Time.deltaTime * (1f - t);

            if (faceCamera && Camera.main != null)
                transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(0f, 0f, spinAngle);

            float s = Mathf.Lerp(startScale, endScale, 1f - (1f - t) * (1f - t));
            transform.localScale = Vector3.one * s;
            if (mat != null)
            {
                Color c = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * (1f - t));
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            }
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    public class BulletHoleDecal : MonoBehaviour
    {
        private Material mat;
        private float holdDuration = 15f;
        private float fadeDuration = 2.5f;
        private float elapsed;

        public void Initialize(Material materialInstance, float holdSec, float fadeSec)
        {
            mat = materialInstance;
            holdDuration = holdSec;
            fadeDuration = Mathf.Max(0.1f, fadeSec);
            elapsed = 0f;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed < holdDuration) return;

            float t = (elapsed - holdDuration) / fadeDuration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            if (mat != null)
            {
                float alpha = 1f - t;
                Color c = new Color(1f, 1f, 1f, alpha);
                mat.color = c;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            }
        }

        private void OnDestroy()
        {
            if (mat != null) Destroy(mat);
        }
    }

    public class BulletTracerAnim : MonoBehaviour
    {
        private LineRenderer lr;
        private Vector3 origin;
        private Vector3 dir;
        private float totalDist;
        private float speed;
        private float streakLen;
        private float traveled;

        public void Initialize(LineRenderer line, Vector3 start, Vector3 end, float moveSpeed, float length)
        {
            lr = line;
            origin = start;
            Vector3 delta = end - start;
            totalDist = delta.magnitude;
            dir = delta / Mathf.Max(0.001f, totalDist);
            speed = moveSpeed;
            streakLen = length;
            traveled = Mathf.Min(1.5f, totalDist * 0.25f);
            UpdatePositions();
        }

        private void Update()
        {
            traveled += speed * Time.deltaTime;
            float tailDist = traveled - streakLen;
            if (tailDist >= totalDist)
            {
                Destroy(gameObject);
                return;
            }
            UpdatePositions();
        }

        private void UpdatePositions()
        {
            if (lr == null) return;
            float head = Mathf.Min(traveled, totalDist);
            float tail = Mathf.Clamp(traveled - streakLen, 0f, head);
            lr.SetPosition(0, origin + dir * tail);
            lr.SetPosition(1, origin + dir * head);
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class DroppedWeaponPickup : MonoBehaviour
    {
        public static readonly List<DroppedWeaponPickup> All = new List<DroppedWeaponPickup>();
        public int WeaponIdx { get; private set; }
        public int Ammo { get; private set; }

        public string DisplayName => WeaponIdx == 0 ? "AK-47" : "Desert Eagle";
        public int MaxMag => WeaponIdx == 0 ? 30 : 7;

        public void Initialize(int weaponIdx, int ammo)
        {
            WeaponIdx = weaponIdx;
            Ammo = ammo;
            if (!All.Contains(this)) All.Add(this);
        }

        private void OnDestroy()
        {
            All.Remove(this);
        }

        public static void DestroyAll()
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                if (All[i] != null) Destroy(All[i].gameObject);
            }
            All.Clear();
        }
    }
}
