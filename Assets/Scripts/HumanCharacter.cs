using System;
using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// Rigged soldier (Resources/Characters/SM_Soldier, made in Art/Source/soldier_kit.py).
    ///
    /// The pose is computed every frame in character space: spine from stance and aim, the weapon from
    /// the aim, then two-bone IK puts the hands on the weapon and the feet on the ground. Hitboxes are
    /// children of the bones, so they always match what the shooter sees.
    /// </summary>
    public class HumanCharacter : MonoBehaviour
    {
        /// <summary>Layer of the ragdoll left behind on death. Stops no bullets, takes no damage.</summary>
        public const int CorpseLayer = 31;

        public string OwnerId = "enemy";
        public Action<float, HitZoneType, bool> OnHitReceived;

        private class Bone
        {
            public Transform T;
            public Quaternion Rest;     // rotation relative to the character root
            public Vector3 RestPos;     // position relative to the character root
        }

        private readonly Dictionary<string, Bone> bones = new Dictionary<string, Bone>();
        private Transform model;
        private Transform weaponHolder;
        private GameObject akMesh, deagleMesh, karambitMesh;
        private GameObject corpse;

        // Weapon light of this character (bot or LAN opponent): a real spot light plus a lens glow
        // that flares up when the beam points at the viewer.
        private Light flashlight;
        private FaceCamera lensGlow;
        private Renderer lensRenderer;
        private int heldWeapon;
        public bool FlashlightOn { get; private set; }
        /// <summary>The beam's origin and direction; valid while <see cref="FlashlightOn"/>.</summary>
        public Transform FlashlightTransform => flashlight != null ? flashlight.transform : transform;

        private bool built;
        private bool snapPose = true;
        private float hitFlinch, headFlinch, flinchSide, shotKick;
        private float crouchAmt, strideAmt;
        private GameObject flashlightCone;
        private Material visorGlowMat;
        private Vector3 lastPos;
        private Vector3 strideDir = Vector3.forward;

        // Wrist frames on the weapons, refined for natural shoulder-welded 3rd-person tactical grips
        // (wrist position, finger direction F, thumb direction T; weapon space).
        private struct Grip
        {
            public Vector3 Wrist, F, T;
            public Grip(Vector3 w, Vector3 f, Vector3 t) { Wrist = w; F = f; T = t; }
        }

        private static readonly Grip AkRight = new Grip(new Vector3(0.036f, -0.078f, -0.132f), new Vector3(-0.24f, -0.26f, 0.93f), new Vector3(0.06f, 0.96f, 0.27f));
        private static readonly Grip AkLeft = new Grip(new Vector3(-0.044f, -0.044f, 0.158f), new Vector3(0.64f, 0.14f, 0.75f), new Vector3(-0.56f, 0.52f, 0.64f));
        private static readonly Grip DeagleRight = new Grip(new Vector3(0.038f, -0.076f, -0.122f), new Vector3(-0.24f, -0.20f, 0.95f), new Vector3(0.04f, 0.97f, 0.22f));
        private static readonly Grip DeagleLeft = new Grip(new Vector3(-0.048f, -0.084f, -0.096f), new Vector3(0.32f, -0.22f, 0.92f), new Vector3(-0.04f, 0.96f, 0.28f));
        private static readonly Grip KnifeRight = new Grip(new Vector3(0.058f, 0.022f, 0.014f), new Vector3(-0.68f, -0.34f, 0.65f), new Vector3(0.32f, 0.16f, 0.93f));

        private const float AkScale = 0.92f, DeagleScale = 0.95f, KnifeScale = 0.95f;

        public void Build(Color uniformColor, string ownerId, Action<float, HitZoneType, bool> onHit)
        {
            if (built) return;
            OwnerId = ownerId;
            OnHitReceived = onHit;

            model = LoadModel("Characters/SM_Soldier", "Soldier").transform;
            model.SetParent(transform, false);
            foreach (Animator a in model.GetComponentsInChildren<Animator>())
                Destroy(a);
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
                smr.updateWhenOffscreen = true;     // bones are posed by code, import bounds do not follow

            foreach (Transform t in model.GetComponentsInChildren<Transform>())
                bones[t.name] = new Bone { T = t, Rest = Quaternion.Inverse(transform.rotation) * t.rotation, RestPos = transform.InverseTransformPoint(t.position) };
            if (!bones.ContainsKey("Hips")) return;
            built = true;

            BuildHitboxes();
            BuildVisorGlow();

            weaponHolder = new GameObject("WeaponHolder").transform;
            weaponHolder.SetParent(transform, false);
            akMesh = BuildAk47(AkScale, out _, out _);
            akMesh.transform.SetParent(weaponHolder, false);
            deagleMesh = BuildDeagle(DeagleScale, out _, out _, out _);
            deagleMesh.transform.SetParent(weaponHolder, false);
            karambitMesh = BuildKarambit(KnifeScale);
            karambitMesh.transform.SetParent(weaponHolder, false);

            GameObject fl = new GameObject("Flashlight");
            fl.transform.SetParent(weaponHolder, false);
            flashlight = fl.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.color = new Color(1f, 0.97f, 0.9f);
            flashlight.range = WeaponSystem.FlashlightRange;
            flashlight.spotAngle = WeaponSystem.FlashlightAngle;
            flashlight.innerSpotAngle = 16f;
            flashlight.intensity = 60f;
            flashlight.shadows = LightShadows.Soft;
            flashlight.enabled = false;
            GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(glow.GetComponent<Collider>());
            glow.name = "LensGlow";
            glow.transform.SetParent(fl.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            lensRenderer = glow.GetComponent<Renderer>();
            lensRenderer.sharedMaterial = ArenaLightingController.CreateGlowMaterial(new Color(1f, 0.98f, 0.92f, 0.95f));
            lensRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lensGlow = glow.AddComponent<FaceCamera>();
            lensGlow.Init(0.2f, null);
            glow.SetActive(false);

            // CARBON CHALK: sleek bone-white volumetric beam cone slicing cleanly out of the under-barrel torch.
            flashlightCone = FlashlightCone.Create(fl.transform, new Vector3(0f, 0f, 0.05f), 11.0f, 0.032f, 2.20f,
                new Color(0.95f, 0.94f, 0.91f, 0.14f), 0);
            flashlightCone.SetActive(false);

            lastPos = transform.position;
            UpdatePose(false, 0f, 0f, 0, 0f, 0f);
            snapPose = true;
        }

        /// <summary>Switches the weapon light; it only shines while a gun is out.</summary>
        public void SetFlashlight(bool on)
        {
            FlashlightOn = on;
            ApplyFlashlight();
        }

        private void ApplyFlashlight()
        {
            if (flashlight == null) return;
            bool shine = FlashlightOn && heldWeapon != 2;
            flashlight.enabled = shine;
            lensGlow.gameObject.SetActive(shine);
            if (flashlightCone != null) flashlightCone.SetActive(shine);
        }

        /// <summary>World position of the muzzle of the weapon in hand.</summary>
        public Vector3 GetMuzzlePosition()
        {
            if (weaponHolder == null) return transform.position + Vector3.up * 1.45f;
            return weaponHolder.TransformPoint(MuzzleOffset(heldWeapon));
        }

        private static Vector3 MuzzleOffset(int weaponIdx)
        {
            if (weaponIdx == 0) return new Vector3(0f, 0.02f, 0.70f * AkScale);
            if (weaponIdx == 1) return new Vector3(0f, 0.03f, 0.22f * DeagleScale);
            return new Vector3(0f, 0f, 0.2f);
        }

        private void OnEnable()
        {
            // New round: the body of the last one disappears and the pose must not blend from it.
            if (corpse != null) Destroy(corpse);
            snapPose = true;
            lastPos = transform.position;
        }

        private void OnDestroy()
        {
            if (corpse != null) Destroy(corpse);
        }

        // --- HITBOXES ---

        private void BuildVisorGlow()
        {
            if (!bones.TryGetValue("Head", out Bone head)) return;
            visorGlowMat = new Material(ProceduralTextures.GetSafeUnlitShader());
            Color crimson = new Color(0.88f, 0.04f, 0.07f, 1f);
            visorGlowMat.color = crimson;
            if (visorGlowMat.HasProperty("_BaseColor")) visorGlowMat.SetColor("_BaseColor", crimson);

            // Narrow, predatory angled crimson goggle slits recessed tightly inside the black gas-mask sockets.
            foreach (float sx in new[] { -0.036f, 0.036f })
            {
                GameObject lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(lens.GetComponent<Collider>());
                lens.name = sx < 0 ? "VisorGlowL" : "VisorGlowR";
                lens.transform.position = transform.TransformPoint(new Vector3(sx, 1.668f, 0.102f));
                lens.transform.rotation = transform.rotation * Quaternion.Euler(4f, sx < 0 ? -12f : 12f, sx < 0 ? -10f : 10f);
                lens.transform.localScale = new Vector3(0.034f, 0.015f, 0.012f);
                lens.transform.SetParent(head.T, true);
                Renderer r = lens.GetComponent<Renderer>();
                r.sharedMaterial = visorGlowMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        private void BuildHitboxes()
        {
            // Head: helmet + face. The neck counts as head, like with the old oversized sphere.
            Capsule("Head", new Vector3(0f, 1.715f, -0.035f), new Vector3(0f, 1.715f, 0.030f), 0.118f, HitZoneType.Head);
            Capsule("Head", new Vector3(0f, 1.610f, 0.028f), new Vector3(0f, 1.660f, 0.030f), 0.080f, HitZoneType.Head);
            Capsule("Neck", new Vector3(0f, 1.530f, 0f), new Vector3(0f, 1.580f, 0f), 0.075f, HitZoneType.Head);

            Box("Chest", new Vector3(0f, 1.330f, -0.004f), new Vector3(0.370f, 0.260f, 0.320f), HitZoneType.Body);
            Capsule("Chest", new Vector3(-0.120f, 1.435f, -0.018f), new Vector3(0.120f, 1.435f, -0.018f), 0.072f, HitZoneType.Body);
            Box("Spine", new Vector3(0f, 1.140f, 0.004f), new Vector3(0.360f, 0.170f, 0.300f), HitZoneType.Body);
            Box("Hips", new Vector3(0f, 0.950f, 0f), new Vector3(0.360f, 0.230f, 0.260f), HitZoneType.Body);

            foreach (string s in new[] { "L", "R" })
            {
                Vector3 sh = bones["UpperArm" + s].RestPos, el = bones["Forearm" + s].RestPos, wr = bones["Hand" + s].RestPos;
                Vector3 fwd = (wr - el).normalized;
                Capsule("UpperArm" + s, sh, el, 0.074f, HitZoneType.Body);
                Capsule("Forearm" + s, el, wr, 0.050f, HitZoneType.Body);
                Capsule("Hand" + s, wr + fwd * 0.030f, wr + fwd * 0.085f, 0.048f, HitZoneType.Body);

                Vector3 hip = bones["Thigh" + s].RestPos, kn = bones["Shin" + s].RestPos, an = bones["Foot" + s].RestPos;
                Capsule("Thigh" + s, Vector3.Lerp(hip, kn, 0.12f), kn, 0.088f, HitZoneType.Legs);
                Capsule("Shin" + s, kn, an, 0.068f, HitZoneType.Legs);
                Capsule("Foot" + s, new Vector3(an.x, 0.055f, -0.055f), new Vector3(an.x * 1.06f, 0.050f, 0.115f), 0.050f, HitZoneType.Legs);
            }
        }

        private GameObject Hitbox(string bone, Vector3 center, Quaternion rot, HitZoneType zone)
        {
            GameObject go = new GameObject("Hit_" + bone);
            go.transform.SetPositionAndRotation(transform.TransformPoint(center), transform.rotation * rot);
            go.transform.SetParent(bones[bone].T, true);
            HitboxZone hz = go.AddComponent<HitboxZone>();
            hz.Zone = zone;
            hz.OwnerId = OwnerId;
            hz.OnZoneHit = (dmg, z, wb) => OnHitReceived?.Invoke(dmg, z, wb);
            return go;
        }

        private void Capsule(string bone, Vector3 a, Vector3 b, float radius, HitZoneType zone)
        {
            CapsuleCollider c = Hitbox(bone, (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, b - a), zone).AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = (b - a).magnitude + radius * 2f;
            c.isTrigger = true;
        }

        private void Box(string bone, Vector3 center, Vector3 size, HitZoneType zone)
        {
            BoxCollider c = Hitbox(bone, center, Quaternion.identity, zone).AddComponent<BoxCollider>();
            c.size = size;
            c.isTrigger = true;
        }

        public void TriggerHitFlinch(HitZoneType zone)
        {
            hitFlinch = Mathf.Min(1f, hitFlinch + (zone == HitZoneType.Legs ? 0.45f : 0.85f));
            if (zone == HitZoneType.Head) headFlinch = 1f;
            flinchSide = UnityEngine.Random.Range(-1f, 1f);
        }

        /// <summary>Visible 3rd-person weapon recoil kick when the opponent fires.</summary>
        public void TriggerShotKick()
        {
            shotKick = Mathf.Min(1f, shotKick + 0.85f);
        }

        // --- POSE ---

        public void UpdatePose(bool crouch, float walkPhase, float moveAmt, int weaponIdx, float pitchDeg, float inspectT)
        {
            if (!built) return;
            float dt = Time.deltaTime;
            float blend = snapPose ? 1f : 1f - Mathf.Exp(-12f * dt);
            snapPose = false;

            hitFlinch = Mathf.Lerp(hitFlinch, 0f, dt * 12f);
            headFlinch = Mathf.Lerp(headFlinch, 0f, dt * 14f);
            shotKick = Mathf.Lerp(shotKick, 0f, dt * 16f);
            crouchAmt = Mathf.Lerp(crouchAmt, crouch ? 1f : 0f, blend);
            strideAmt = Mathf.Lerp(strideAmt, moveAmt, blend);

            // Step in the direction the character really moves (strafing, backing up).
            Vector3 moved = transform.InverseTransformDirection(transform.position - lastPos);
            lastPos = transform.position;
            moved.y = 0f;
            if (moved.sqrMagnitude > 1e-7f)
                strideDir = Vector3.Slerp(strideDir, moved.normalized, blend).normalized;

            bool rifle = weaponIdx == 0, knife = weaponIdx == 2;
            float stand = 1f - crouchAmt;
            float pitch = Mathf.Clamp(pitchDeg, -70f, 70f);

            // Hips and spine. Balanced tactical stance: subtle rifle blade, natural forward poise.
            float bladeYaw = rifle ? 22f : (knife ? 16f : 4f);
            float bounce = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.024f * strideAmt * (1f - 0.5f * crouchAmt);
            Vector3 hipShift = new Vector3(Mathf.Cos(walkPhase) * 0.012f * strideAmt,
                -0.035f * stand - 0.420f * crouchAmt - 0.018f * strideAmt * stand + bounce, -0.02f * crouchAmt);
            float lean = 7f * stand + 12f * crouchAmt + 3.5f * strideAmt - hitFlinch * 12f;
            float twist = flinchSide * hitFlinch * 10f;

            Bone hips = bones["Hips"];
            hips.T.position = transform.TransformPoint(hips.RestPos + hipShift);
            Turn("Hips", Quaternion.Euler(lean * 0.3f, bladeYaw * 0.35f + Mathf.Sin(walkPhase) * 4f * strideAmt, 0f));
            Turn("Spine", Quaternion.Euler(lean * 0.7f + pitch * 0.12f, bladeYaw * 0.7f + twist * 0.5f, 0f));
            Turn("Chest", Quaternion.Euler(lean + pitch * 0.25f, bladeYaw + twist, flinchSide * hitFlinch * 5f));
            Turn("Neck", Quaternion.Euler(lean * 0.55f + pitch * 0.45f, bladeYaw * 0.35f, 0f));
            Turn("Head", Quaternion.Euler(pitch * 0.85f + 2f - headFlinch * 24f, flinchSide * headFlinch * 15f, rifle ? -5f : 0f));
            Turn("ClavicleR", Quaternion.Euler(lean + pitch * 0.25f, bladeYaw - 6f, 0f));
            Turn("ClavicleL", Quaternion.Euler(lean + pitch * 0.25f, bladeYaw + (rifle ? 12f : 4f), 0f));

            // Weapon: shoulder-welded AK, clean chest/eye-line Deagle, tight CQC Karambit.
            akMesh.SetActive(rifle);
            deagleMesh.SetActive(weaponIdx == 1);
            karambitMesh.SetActive(knife);
            if (heldWeapon != weaponIdx)
            {
                heldWeapon = weaponIdx;
                ApplyFlashlight();
            }
            Quaternion aim = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 neck = Local(bones["Neck"].T.position);
            Vector3 hold = rifle
                ? new Vector3(0.115f, -0.095f, 0.300f)
                : (knife ? new Vector3(0.185f, -0.175f, 0.340f) : new Vector3(0.032f, -0.055f, 0.455f));
            Vector3 gunPos = neck + aim * (hold + new Vector3(0f, shotKick * 0.014f, -shotKick * 0.048f))
                + new Vector3(0f, Mathf.Sin(walkPhase * 2f) * 0.007f * strideAmt, 0f);
            Quaternion gunRot = aim * Quaternion.Euler(-hitFlinch * 6f - shotKick * 8f, knife ? -24f : (rifle ? -2f : 0f), knife ? 12f : 0f);
            weaponHolder.localPosition = gunPos;
            weaponHolder.localRotation = gunRot;
            UpdateFlashlightPose();
            UpdateVisorBlackout();

            // Knife inspect: spin around the finger ring, not around the model origin.
            Quaternion spin = knife && inspectT > 0f ? Quaternion.Euler(inspectT * 720f, 0f, 0f) : Quaternion.identity;
            Vector3 fingerRing = new Vector3(0f, 0f, -0.02f * KnifeScale);
            karambitMesh.transform.localRotation = spin;
            karambitMesh.transform.localPosition = fingerRing - spin * fingerRing;

            Vector3 elbowR = rifle ? new Vector3(0.48f, -0.92f, -0.28f) : new Vector3(0.42f, -0.92f, -0.22f);
            Vector3 elbowL = rifle ? new Vector3(-0.32f, -0.95f, -0.08f) : new Vector3(-0.42f, -0.92f, -0.22f);
            if (rifle)
            {
                Hold("R", AkRight, AkScale, gunPos, gunRot, elbowR);
                Hold("L", AkLeft, AkScale, gunPos, gunRot, elbowL);
            }
            else if (knife)
            {
                Hold("R", KnifeRight, KnifeScale, gunPos, gunRot, elbowR);
                // The free hand guards naturally in front of the chest.
                Grip guard = new Grip(Vector3.zero, new Vector3(0.55f, 0.65f, 0.50f), new Vector3(-0.25f, 0.55f, -0.80f));
                Hold("L", guard, 1f, neck + new Vector3(-0.145f, -0.145f, 0.295f), Quaternion.identity, elbowL);
            }
            else
            {
                Hold("R", DeagleRight, DeagleScale, gunPos, gunRot, elbowR);
                Hold("L", DeagleLeft, DeagleScale, gunPos, gunRot, elbowL);
            }

            Leg("L", -1f, walkPhase);
            Leg("R", 1f, walkPhase + Mathf.PI);
        }

        private void UpdateVisorBlackout()
        {
            if (visorGlowMat == null) return;
            bool blackout = ArenaLightingController.Instance != null && ArenaLightingController.Instance.IsBlackout;
            // In blackout, dim the visor eyes unless lit or close so the enemy stays genuinely hidden in darkness.
            float intensity = 1f;
            if (blackout)
            {
                bool lit = FlashlightOn || (ArenaLightingController.Instance != null && ArenaLightingController.Instance.IsLitAt(transform.position + Vector3.up * 1.4f));
                float dist = Camera.main != null ? Vector3.Distance(Camera.main.transform.position, transform.position) : 20f;
                intensity = lit ? 0.95f : Mathf.Lerp(0.42f, 0.06f, Mathf.InverseLerp(4f, 14f, dist));
            }
            Color c = new Color(0.88f, 0.04f, 0.07f, 1f) * intensity;
            c.a = 1f;
            visorGlowMat.color = c;
            if (visorGlowMat.HasProperty("_BaseColor")) visorGlowMat.SetColor("_BaseColor", c);
        }

        private void UpdateFlashlightPose()
        {
            if (flashlight == null) return;
            // Anchor under the front handguard / dust-cover rail instead of floating past the barrel tip.
            Vector3 mount = heldWeapon == 0
                ? new Vector3(0.015f, -0.022f, 0.44f * AkScale)
                : new Vector3(0f, -0.022f, 0.17f * DeagleScale);
            flashlight.transform.localPosition = mount;
            flashlight.transform.localRotation = Quaternion.identity;
            if (!flashlight.enabled || lensGlow == null) return;

            // Crisp tactical pinpoint from the side (never hiding the weapon barrel), flaring bright when aimed at you.
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 toCam = cam.transform.position - flashlight.transform.position;
            float facing = Mathf.Max(0f, Vector3.Dot(flashlight.transform.forward, toCam.normalized));
            float k = Mathf.Pow(facing, 7f);
            lensGlow.Size = Mathf.Lerp(0.055f, 0.85f, k);
            Color c = new Color(1f, 0.98f, 0.92f, Mathf.Lerp(0.45f, 0.95f, k));
            lensRenderer.sharedMaterial.color = c;
            if (lensRenderer.sharedMaterial.HasProperty("_BaseColor")) lensRenderer.sharedMaterial.SetColor("_BaseColor", c);
        }

        private Vector3 Local(Vector3 world) => transform.InverseTransformPoint(world);

        /// <summary>Rotates a bone by a character-space rotation relative to its rest pose.</summary>
        private void Turn(string bone, Quaternion delta)
        {
            Bone b = bones[bone];
            b.T.rotation = transform.rotation * delta * b.Rest;
        }

        private void Hold(string side, Grip g, float scale, Vector3 gunPos, Quaternion gunRot, Vector3 elbowPole)
        {
            Vector3 wrist = gunPos + gunRot * (g.Wrist * scale);
            SolveLimb("UpperArm" + side, "Forearm" + side, "Hand" + side, wrist, elbowPole, Vector3.back);
            Vector3 restF = bones["Hand" + side].RestPos - bones["Forearm" + side].RestPos;
            Turn("Hand" + side, gunRot * Quaternion.LookRotation(g.F, g.T) * Quaternion.Inverse(Quaternion.LookRotation(restF, Vector3.forward)));
        }

        private void Leg(string side, float s, float phase)
        {
            Vector3 rest = bones["Foot" + side].RestPos;
            float stand = 1f - crouchAmt, still = 1f - strideAmt;

            // Grounded athletic stance: tighter base, slight lead foot forward.
            Vector3 foot = rest;
            foot.x += s * (0.008f * stand + 0.012f * crouchAmt);
            foot.z += -s * (0.095f * stand * still + (s < 0f ? 0.19f : 0.23f) * crouchAmt * (0.35f + 0.65f * still));
            float heel = s > 0f ? 48f * crouchAmt * still : 0f;

            float reach = Mathf.Lerp(0.30f, 0.17f, crouchAmt) * strideAmt;
            float lift = Mathf.Max(0f, Mathf.Cos(phase)) * Mathf.Lerp(0.13f, 0.07f, crouchAmt) * strideAmt;
            foot += strideDir * (Mathf.Sin(phase) * reach);
            foot.y += lift + heel * 0.0016f;
            float toe = heel + (Mathf.Max(0f, -Mathf.Sin(phase)) * 26f - Mathf.Max(0f, Mathf.Sin(phase)) * 10f) * strideAmt * Mathf.Max(0.2f, strideDir.z);

            SolveLimb("Thigh" + side, "Shin" + side, "Foot" + side, foot, new Vector3(s * 0.16f, 0f, 1f), Vector3.forward);
            Turn("Foot" + side, Quaternion.Euler(toe, s * 9f + (s > 0f ? 12f * stand * still : 0f), 0f));
        }

        /// <summary>Two-bone IK in character space. restPole: direction the joint points to in the bind pose.</summary>
        private void SolveLimb(string upper, string lower, string end, Vector3 target, Vector3 pole, Vector3 restPole)
        {
            Bone u = bones[upper], l = bones[lower], e = bones[end];
            Vector3 restU = l.RestPos - u.RestPos, restL = e.RestPos - l.RestPos;
            float a = restU.magnitude, b = restL.magnitude;
            Vector3 start = Local(u.T.position);
            Vector3 to = target - start;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.998f);
            Vector3 dir = to.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            Vector3 joint = start + dir * (a * cos) + bend * (a * Mathf.Sqrt(1f - cos * cos));
            Vector3 hit = start + dir * d;
            Turn(upper, Quaternion.LookRotation(joint - start, bend) * Quaternion.Inverse(Quaternion.LookRotation(restU, restPole)));
            Turn(lower, Quaternion.LookRotation(hit - joint, bend) * Quaternion.Inverse(Quaternion.LookRotation(restL, restPole)));
        }

        public Vector3 GetHeadPosition()
        {
            return built ? bones["Head"].T.position + transform.up * 0.10f : transform.position + Vector3.up * 1.62f;
        }

        // --- DEATH ---

        /// <summary>
        /// Leaves a ragdoll copy in the current pose. Call right before hiding the character.
        /// Purely visual: no HitboxZone, collides with the level but not with the players.
        /// </summary>
        public void SpawnCorpse(Vector3 push)
        {
            if (!built || !gameObject.activeInHierarchy) return;
            if (corpse != null) Destroy(corpse);

            corpse = new GameObject(name + "_Corpse");
            GameObject body = Instantiate(model.gameObject, model.position, model.rotation, corpse.transform);
            foreach (HitboxZone hz in body.GetComponentsInChildren<HitboxZone>())
                DestroyImmediate(hz.gameObject);

            var rag = new Dictionary<string, Transform>();
            foreach (Transform t in body.GetComponentsInChildren<Transform>()) rag[t.name] = t;

            Rigidbody Solid(string bone, Vector3 tip, float radius, float mass, string parent, float bendLimit)
            {
                Transform t = rag[bone];
                Vector3 to = tip - t.position;
                GameObject c = new GameObject("Col");
                c.transform.SetPositionAndRotation(t.position + to * 0.5f, Quaternion.FromToRotation(Vector3.up, to));
                c.transform.SetParent(t, true);
                CapsuleCollider cc = c.AddComponent<CapsuleCollider>();
                cc.radius = radius;
                cc.height = Mathf.Max(radius * 2f, to.magnitude + radius * 0.6f);
                Rigidbody rb = t.gameObject.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.angularDamping = 1.2f;
                rb.linearDamping = 0.1f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                if (parent != null)
                {
                    CharacterJoint j = t.gameObject.AddComponent<CharacterJoint>();
                    j.connectedBody = rag[parent].GetComponent<Rigidbody>();
                    Vector3 along = to.normalized;
                    Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? transform.forward : Vector3.up).normalized;
                    j.axis = t.InverseTransformDirection(side);
                    j.swingAxis = t.InverseTransformDirection(along);
                    j.lowTwistLimit = new SoftJointLimit { limit = -bendLimit };
                    j.highTwistLimit = new SoftJointLimit { limit = bendLimit };
                    j.swing1Limit = new SoftJointLimit { limit = bendLimit * 0.5f };
                    j.swing2Limit = new SoftJointLimit { limit = bendLimit * 0.5f };
                    j.enableProjection = true;
                }
                return rb;
            }

            Vector3 At(string bone) => rag[bone].position;
            Solid("Hips", At("Spine"), 0.135f, 14f, null, 0f);
            Rigidbody chest = Solid("Chest", At("Neck"), 0.140f, 22f, "Hips", 18f);
            Rigidbody head = Solid("Head", At("Head") + (At("Head") - At("Neck")).normalized * 0.18f, 0.105f, 5f, "Chest", 30f);
            foreach (string s in new[] { "L", "R" })
            {
                Solid("UpperArm" + s, At("Forearm" + s), 0.050f, 2.5f, "Chest", 60f);
                Solid("Forearm" + s, At("Hand" + s), 0.042f, 2f, "UpperArm" + s, 45f);
                Solid("Thigh" + s, At("Shin" + s), 0.075f, 8f, "Hips", 45f);
                Solid("Shin" + s, At("Foot" + s), 0.058f, 5f, "Thigh" + s, 40f);
            }

            foreach (GameObject held in new[] { akMesh, deagleMesh, karambitMesh })
                if (held.activeSelf) DropWeapon(held, push);

            foreach (Transform t in corpse.GetComponentsInChildren<Transform>()) t.gameObject.layer = CorpseLayer;
            Collider[] own = corpse.GetComponentsInChildren<Collider>();
            foreach (CharacterController cc in FindObjectsByType<CharacterController>(FindObjectsInactive.Include))
                foreach (Collider c in own) Physics.IgnoreCollision(c, cc);

            chest.AddForce(push, ForceMode.VelocityChange);
            head.AddForce(push * 1.3f, ForceMode.VelocityChange);
            Destroy(corpse, 20f);
        }

        private void DropWeapon(GameObject held, Vector3 push)
        {
            GameObject drop = Instantiate(held, held.transform.position, held.transform.rotation, corpse.transform);
            Bounds box = new Bounds();
            bool any = false;
            foreach (MeshFilter mf in drop.GetComponentsInChildren<MeshFilter>())
            {
                Bounds m = mf.sharedMesh.bounds;
                foreach (Vector3 corner in new[] { m.min, m.max })
                {
                    Vector3 p = drop.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (any) box.Encapsulate(p);
                    else { box = new Bounds(p, Vector3.zero); any = true; }
                }
            }
            BoxCollider bc = drop.AddComponent<BoxCollider>();
            bc.center = box.center;
            bc.size = Vector3.Max(box.size, Vector3.one * 0.02f);
            Rigidbody rb = drop.AddComponent<Rigidbody>();
            rb.mass = 3f;
            rb.linearVelocity = push * 0.3f + Vector3.up * 0.6f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 2f;

            if (held == akMesh || held == deagleMesh)
            {
                int wIdx = held == akMesh ? 0 : 1;
                DroppedWeaponPickup pickup = drop.AddComponent<DroppedWeaponPickup>();
                pickup.Initialize(wIdx, wIdx == 0 ? 30 : 7);
            }
        }

        // --- MODELS (shared with the first-person view) ---

        private static GameObject LoadModel(string path, string instanceName)
        {
            GameObject prefab = Resources.Load<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError($"Model bulunamadı: Resources/{path}");
                return new GameObject(instanceName);
            }
            GameObject go = Instantiate(prefab);
            go.name = instanceName;
            return go;
        }

        private static GameObject LoadWeapon(string model, string instanceName, float scale)
        {
            // The wrapper keeps the model's own import transform out of the game code's way.
            GameObject root = new GameObject(instanceName);
            LoadModel("Weapons/" + model, model).transform.SetParent(root.transform, false);
            root.transform.localScale = Vector3.one * scale;
            return root;
        }

        private static Transform Part(GameObject root, string partName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == partName) return t;
            return null;
        }

        public static GameObject BuildAk47(float scale, out Transform magGroup, out Transform boltGroup)
        {
            GameObject root = LoadWeapon("SM_AK47", "AK47_Model", scale);
            magGroup = Part(root, "MagGroup");
            boltGroup = Part(root, "BoltGroup");
            return root;
        }

        public static GameObject BuildDeagle(float scale, out Transform slideGroup, out Transform magGroup, out Transform hammer)
        {
            GameObject root = LoadWeapon("SM_Deagle", "Deagle_Model", scale);
            slideGroup = Part(root, "SlideGroup");
            magGroup = Part(root, "MagGroup");
            hammer = Part(root, "Hammer");
            return root;
        }

        public static GameObject BuildKarambit(float scale)
        {
            return LoadWeapon("SM_Karambit", "Karambit_Model", scale);
        }

        /// <summary>First-person arm modelled for one grip (Art/Source/fp_hands_kit.py), origin = weapon origin.</summary>
        public static Transform BuildFpArm(string grip, float scale)
        {
            return LoadWeapon("SM_FP_" + grip, "Arm_" + grip, scale).transform;
        }
    }
}
