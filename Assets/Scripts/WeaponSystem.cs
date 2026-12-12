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
        public int[] Ammo { get; private set; } = { 30, 7, 0 };
        public readonly int[] MagSizes = { 30, 7, 0 };
        public bool IsReloading { get; private set; }
        public float VisualRecoilPitch { get; private set; }
        public float VisualRecoilYaw { get; private set; }

        public Action<HitZoneType, float, bool> OnLocalHitEnemy;
        public Action<Vector3, Vector3, bool, List<Vector3>, List<Vector3>> OnLocalShotFired;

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

        private Transform viewmodelRoot;
        private GameObject akRig, deagleRig, karambitRig;
        private Transform akMag, akBolt, akLeftHand;
        private Transform deagleSlide, deagleMag, deagleHammer, deagleLeftHand;
        private Transform karambitPivot, karambitHand;
        private GameObject flashGroup;
        private Light flashLight;

        private float fireCooldown;
        private float dryFireCooldown;
        private float reloadTimer;
        private float reloadDuration = 1.4f;
        private int sprayIdx;
        private float sprayResetTimer;
        private float recoilPos;
        private float recoilVel;
        private float recoilRoll;
        private float blowback;
        private float flashTimer;
        private float knifeSwingTimer;
        private bool knifeSwingAlt;
        public float InspectTimer { get; private set; }

        private Material bulletHoleMat;
        private Material knifeSlashMat;
        private Material bloodMat;
        private Material sparkMat;
        private Material woodChipMat;
        private Material dirtPuffMat;
        private Material stoneDustMat;
        private readonly Queue<GameObject> bulletHoles = new Queue<GameObject>();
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
            bloodMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.55f, 0.03f, 0.03f), null, null, 0.65f, 0.05f, Vector2.one);
            sparkMat = new Material(safeUnlit) { color = new Color(1f, 0.82f, 0.25f) };
            woodChipMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.58f, 0.34f, 0.14f), null, null, 0.15f, 0f, Vector2.one);
            dirtPuffMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.36f, 0.28f, 0.18f), null, null, 0.08f, 0f, Vector2.one);
            stoneDustMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.76f, 0.70f, 0.60f), null, null, 0.10f, 0f, Vector2.one);

            tracerMat = new Material(safeUnlit);
            tracerMat.color = new Color(1f, 0.90f, 0.45f, 0.9f);

            brassMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.92f, 0.72f, 0.22f), null, null, 0.85f, 0.9f, Vector2.one);
        }

        public void InitializeViewmodel(Camera cam)
        {
            PlayerCamera = cam;
            if (viewmodelRoot != null) Destroy(viewmodelRoot.gameObject);

            viewmodelRoot = new GameObject("ViewmodelRoot").transform;
            viewmodelRoot.SetParent(cam.transform, false);

            // 0: AK-47 + two human hands
            akRig = new GameObject("AK_Rig");
            akRig.transform.SetParent(viewmodelRoot, false);
            akRig.transform.localPosition = new Vector3(0.27f, -0.24f, 0.44f);
            GameObject akModel = HumanCharacter.BuildAk47(1f, out akMag, out akBolt);
            akModel.transform.SetParent(akRig.transform, false);
            Transform akRight = BuildFpHand(false);
            akRight.SetParent(akRig.transform, false);
            akRight.localPosition = new Vector3(0f, -0.075f, -0.085f);
            akRight.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            akLeftHand = BuildFpHand(true);
            akLeftHand.SetParent(akRig.transform, false);
            akLeftHand.localPosition = new Vector3(-0.02f, -0.025f, 0.22f);
            akLeftHand.localRotation = Quaternion.Euler(-5f, 18f, -25f);

            // 1: Desert Eagle + two-handed grip
            deagleRig = new GameObject("Deagle_Rig");
            deagleRig.transform.SetParent(viewmodelRoot, false);
            deagleRig.transform.localPosition = new Vector3(0.25f, -0.24f, 0.46f);
            GameObject dModel = HumanCharacter.BuildDeagle(1.05f, out deagleSlide, out deagleMag, out deagleHammer);
            dModel.transform.SetParent(deagleRig.transform, false);
            Transform dRight = BuildFpHand(false);
            dRight.SetParent(deagleRig.transform, false);
            dRight.localPosition = new Vector3(0f, -0.095f, -0.085f);
            dRight.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            deagleLeftHand = BuildFpHand(true);
            deagleLeftHand.SetParent(deagleRig.transform, false);
            deagleLeftHand.localPosition = new Vector3(-0.025f, -0.11f, -0.065f);
            deagleLeftHand.localRotation = Quaternion.Euler(-10f, 14f, -20f);
            deagleRig.SetActive(false);

            // 2: Karambit + right hand (pivot centered on finger ring for authentic CS2 ring-spin!)
            karambitRig = new GameObject("Karambit_Rig");
            karambitRig.transform.SetParent(viewmodelRoot, false);
            karambitRig.transform.localPosition = new Vector3(0.28f, -0.22f, 0.42f);
            karambitPivot = new GameObject("KarambitPivot").transform;
            karambitPivot.SetParent(karambitRig.transform, false);
            karambitPivot.localPosition = new Vector3(0f, 0f, -0.02f);
            GameObject kModel = HumanCharacter.BuildKarambit(1.05f);
            kModel.transform.SetParent(karambitPivot, false);
            kModel.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            karambitHand = BuildFpHand(false);
            karambitHand.SetParent(karambitRig.transform, false);
            karambitHand.localPosition = new Vector3(0f, -0.01f, 0.055f);
            karambitRig.SetActive(false);

            // Starburst muzzle flash + point light
            flashGroup = new GameObject("MuzzleFlash");
            flashGroup.transform.SetParent(viewmodelRoot, false);
            Material fMat = new Material(ProceduralTextures.GetSafeUnlitShader()) { color = new Color(1f, 0.92f, 0.42f) };
            for (int i = 0; i < 2; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Quad);
                DestroyImmediate(p.GetComponent<Collider>());
                p.transform.SetParent(flashGroup.transform, false);
                p.transform.localScale = new Vector3(0.22f, 0.22f, 1f);
                p.transform.localRotation = Quaternion.Euler(0, 0, i * 45f);
                p.GetComponent<Renderer>().sharedMaterial = fMat;
            }
            flashLight = flashGroup.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1f, 0.78f, 0.25f);
            flashLight.range = 6f;
            flashLight.intensity = 3.2f;
            flashLight.cullingMask = ~0;
            flashGroup.SetActive(false);

            SetLayerRecursive(viewmodelRoot.gameObject, ViewmodelLayer);
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursive(child.gameObject, layer);
        }

        private Transform BuildFpHand(bool isLeft)
        {
            GameObject g = new GameObject(isLeft ? "LeftHand" : "RightHand");
            Material sleeve = ProceduralTextures.CreateUrpLitMaterial(new Color(0.14f, 0.24f, 0.36f), null, null, 0.2f, 0f, Vector2.one);
            Material skin = ProceduralTextures.CreateUrpLitMaterial(new Color(0.86f, 0.67f, 0.52f), null, null, 0.25f, 0f, Vector2.one);
            Material glove = ProceduralTextures.CreateUrpLitMaterial(new Color(0.10f, 0.12f, 0.15f), null, null, 0.25f, 0.08f, Vector2.one);

            void Part(PrimitiveType pt, Vector3 pos, Vector3 sc, Material m)
            {
                GameObject go = GameObject.CreatePrimitive(pt);
                DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(g.transform, false);
                go.transform.localPosition = pos;
                go.transform.localScale = sc;
                if (pt == PrimitiveType.Cylinder) go.transform.localRotation = Quaternion.Euler(90f, 0, 0);
                go.GetComponent<Renderer>().sharedMaterial = m;
            }

            Part(PrimitiveType.Cylinder, new Vector3(isLeft ? -0.04f : 0.04f, -0.03f, -0.24f), new Vector3(0.095f, 0.21f, 0.095f), sleeve);
            Part(PrimitiveType.Cylinder, new Vector3(0, -0.005f, -0.05f), new Vector3(0.072f, 0.025f, 0.072f), skin);
            Part(PrimitiveType.Cube, new Vector3(0, 0, 0.005f), new Vector3(0.072f, 0.058f, 0.082f), glove);
            Part(PrimitiveType.Cube, new Vector3(isLeft ? 0.018f : -0.018f, 0.01f, 0.044f), new Vector3(0.066f, 0.050f, 0.044f), glove);
            return g.transform;
        }

        public void ResetRound()
        {
            Ammo[0] = 30;
            Ammo[1] = 7;
            IsReloading = false;
            sprayIdx = 0;
            sprayResetTimer = 0f;
            VisualRecoilPitch = 0f;
            VisualRecoilYaw = 0f;
            flashTimer = 0f;
            if (flashGroup != null) flashGroup.SetActive(false);
            ClearBulletHoles();
        }

        public void SwitchWeapon(int idx)
        {
            if (ActiveWeapon == idx) return;
            ActiveWeapon = idx;
            IsReloading = false;
            reloadTimer = 0f;
            sprayIdx = 0;
            sprayResetTimer = 0f;
            flashTimer = 0f;
            if (flashGroup != null) flashGroup.SetActive(false);

            if (akRig != null) akRig.SetActive(idx == 0);
            if (deagleRig != null) deagleRig.SetActive(idx == 1);
            if (karambitRig != null) karambitRig.SetActive(idx == 2);

            if (idx == 2)
            {
                InspectTimer = 0.75f;
                ProceduralAudio.Instance?.PlayKarambit(false);
            }
        }

        public void StartReload()
        {
            int maxMag = MagSizes[ActiveWeapon];
            if (maxMag == 0 || IsReloading || Ammo[ActiveWeapon] == maxMag) return;
            IsReloading = true;
            reloadDuration = ActiveWeapon == 1 ? 1.1f : 1.4f;
            reloadTimer = reloadDuration;
            sprayIdx = 0;
            ProceduralAudio.Instance?.PlayReload(ActiveWeapon);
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
            InspectTimer = Mathf.Max(0f, InspectTimer - dt);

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

            if (canControl && Mouse.current != null)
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
            else if (player.CurrentMoveSpeed > 0.2f)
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

            TriggerViewmodelRecoil(ActiveWeapon == 0 ? 0.55f : 0.95f);
            SpawnShellCasing();
            ProceduralAudio.Instance?.PlayWeaponShot(ActiveWeapon);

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
                        SpawnBloodSplash(hit.point, hit.normal, hz.Zone == HitZoneType.Head);

                    if (hz.Zone == HitZoneType.Head) ProceduralAudio.Instance?.PlayHeadshot();
                    else ProceduralAudio.Instance?.PlayBodyHit();
                    break;
                }
                if (hit.collider.isTrigger) continue;

                BreakableGlass glass = hit.collider.GetComponent<BreakableGlass>();
                if (glass != null)
                {
                    glass.Shatter(hit.point, dir);
                    continue; // Bullet shatters glass and keeps going!
                }

                PoppableTire tire = hit.collider.GetComponent<PoppableTire>();
                if (tire != null && !tire.IsPopped)
                {
                    tire.Pop(hit.point, hit.normal);
                    endPoint = hit.point;
                    break;
                }

                BreakableLight lamp = hit.collider.GetComponent<BreakableLight>();
                if (lamp != null && !lamp.IsBroken)
                {
                    lamp.Break(hit.point, hit.normal);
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
                    ProceduralAudio.Instance?.PlaySurfaceHit(surf);
                    dmgMult = pen.DamageMultiplier; // 0.25f (%25)
                    wallbanged = true;
                    continue; // Bullet penetrates!
                }

                // Solid obstacle (wall, blue crate, car, tires, ground)
                SpawnBulletHole(hit.point, hit.normal);
                SpawnSurfaceImpactFX(hit.point, hit.normal, surf);
                ProceduralAudio.Instance?.PlaySurfaceHit(surf);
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

                    float dmg = heavy || hz.Zone == HitZoneType.Head ? 100f : 50f;
                    hz.OnZoneHit?.Invoke(dmg, hz.Zone, false);
                    OnLocalHitEnemy?.Invoke(hz.Zone, dmg, false);
                    HumanCharacter hc = hit.collider.GetComponentInParent<HumanCharacter>();
                    if (hc != null) hc.TriggerHitFlinch(hz.Zone);
                    if (Settings == null || Settings.BloodEffects)
                        SpawnBloodSplash(hit.point, hit.normal, dmg >= 100f);

                    if (dmg >= 100f) ProceduralAudio.Instance?.PlayHeadshot();
                    else ProceduralAudio.Instance?.PlayBodyHit();
                    return;
                }
                if (hit.collider.isTrigger) continue;
                BreakableGlass glass = hit.collider.GetComponent<BreakableGlass>();
                if (glass != null)
                {
                    glass.Shatter(hit.point, dir);
                    return;
                }
                PoppableTire tire = hit.collider.GetComponent<PoppableTire>();
                if (tire != null && !tire.IsPopped)
                {
                    tire.Pop(hit.point, hit.normal);
                    return;
                }
                BreakableLight lamp = hit.collider.GetComponent<BreakableLight>();
                if (lamp != null && !lamp.IsBroken)
                {
                    lamp.Break(hit.point, hit.normal);
                    return;
                }
                // Hit a solid wall/crate/ground -> leave a knife slash mark & play matching surface sound!
                SurfaceType surf = GetSurfaceType(hit.collider);
                SpawnKnifeSlash(hit.point, hit.normal, heavy);
                SpawnSurfaceImpactFX(hit.point, hit.normal, surf);
                ProceduralAudio.Instance?.PlaySurfaceHit(surf);
                return;
            }
        }

        private void TriggerViewmodelRecoil(float amount)
        {
            recoilVel += amount * 14f;
            recoilPos = Mathf.Min(1.2f, recoilPos + amount * 0.55f);
            recoilRoll = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * amount * 4.5f;
            blowback = 1f;
            flashTimer = 0.045f;

            if (flashGroup != null)
            {
                flashGroup.transform.localPosition = new Vector3(ActiveWeapon == 0 ? 0.27f : 0.25f, ActiveWeapon == 0 ? -0.22f : -0.21f, ActiveWeapon == 0 ? 1.10f : 0.68f);
                flashGroup.transform.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 180f));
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

            float bobX = Mathf.Cos(time * 8f) * 0.010f * speedRatio;
            float bobY = Mathf.Abs(Mathf.Sin(time * 8f)) * 0.012f * speedRatio;
            float rp = IsReloading ? 1f - (reloadTimer / reloadDuration) : 0f;

            if (ActiveWeapon == 0 && akRig != null)
            {
                if (akBolt != null) akBolt.localPosition = new Vector3(0, 0, -blowback * 0.075f);
                if (IsReloading)
                {
                    float magDrop = rp < 0.28f ? -0.26f * (rp / 0.28f) : (rp < 0.62f ? -0.26f * (1f - (rp - 0.28f) / 0.34f) : 0f);
                    if (akMag != null) akMag.localPosition = new Vector3(0, magDrop, 0);
                    akRig.transform.localPosition = new Vector3(0.24f + bobX, -0.28f - bobY, 0.42f);
                    akRig.transform.localRotation = Quaternion.Euler(-12f * Mathf.Sin(rp * Mathf.PI), -16f * Mathf.Sin(rp * Mathf.PI), -24f * Mathf.Sin(rp * Mathf.PI));
                }
                else
                {
                    if (akMag != null) akMag.localPosition = Vector3.zero;
                    akRig.transform.localPosition = new Vector3(0.27f + bobX, -0.24f - bobY + recoilPos * 0.022f, 0.44f - recoilPos * 0.11f);
                    akRig.transform.localRotation = Quaternion.Euler(-recoilPos * 11f, 0f, recoilRoll);
                }
            }
            else if (ActiveWeapon == 1 && deagleRig != null)
            {
                if (deagleSlide != null) deagleSlide.localPosition = new Vector3(0, 0, -blowback * 0.065f);
                if (deagleHammer != null) deagleHammer.localRotation = Quaternion.Euler(-22f - blowback * 38f, 0f, 0f);

                if (IsReloading)
                {
                    float magDrop = rp < 0.35f ? -0.28f * (rp / 0.35f) : (rp < 0.72f ? -0.28f * (1f - (rp - 0.35f) / 0.37f) : 0f);
                    if (deagleMag != null) deagleMag.localPosition = new Vector3(0, magDrop, 0);
                    deagleRig.transform.localPosition = new Vector3(0.24f + bobX, -0.26f - bobY, 0.45f);
                    deagleRig.transform.localRotation = Quaternion.Euler(-16f * Mathf.Sin(rp * Mathf.PI), 15f * Mathf.Sin(rp * Mathf.PI), 20f * Mathf.Sin(rp * Mathf.PI));
                }
                else
                {
                    if (deagleMag != null) deagleMag.localPosition = Vector3.zero;
                    deagleRig.transform.localPosition = new Vector3(0.25f + bobX, -0.24f - bobY + recoilPos * 0.035f, 0.46f - recoilPos * 0.12f);
                    deagleRig.transform.localRotation = Quaternion.Euler(-recoilPos * 25f, 0f, recoilRoll * 1.3f);
                }
            }
            else if (ActiveWeapon == 2 && karambitRig != null)
            {
                float swing = knifeSwingTimer > 0f ? Mathf.Sin((knifeSwingTimer / (knifeSwingAlt ? 0.36f : 0.32f)) * Mathf.PI) : 0f;
                Vector3 basePos = new Vector3(0.28f + bobX, -0.22f - bobY, 0.42f);
                Vector3 baseRot = Vector3.zero;

                if (swing > 0.001f)
                {
                    karambitRig.transform.localPosition = basePos + new Vector3(
                        -swing * (knifeSwingAlt ? 0.14f : 0.24f),
                        swing * 0.06f,
                        swing * 0.16f
                    );
                    karambitRig.transform.localRotation = Quaternion.Euler(
                        swing * (knifeSwingAlt ? 48f : -36f),
                        swing * (knifeSwingAlt ? -32f : -52f),
                        swing * 28f
                    );
                    karambitPivot.localRotation = Quaternion.identity;
                }
                else if (InspectTimer > 0f)
                {
                    // CS2-style Karambit inspect: raise inward, rapid ring-finger twirl, blade sheen tilt, smooth settle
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
                        tiltYaw = -22f * lift;
                        tiltRoll = 26f * lift;
                    }
                    else if (p < 0.82f)
                    {
                        float u = (p - 0.55f) / 0.27f;
                        lift = 1f;
                        spinDeg = -720f + Mathf.Sin(u * Mathf.PI) * 18f;
                        tiltYaw = -22f + Mathf.Sin(u * Mathf.PI * 2f) * 14f;
                        tiltRoll = 26f + Mathf.Sin(u * Mathf.PI) * 14f;
                    }
                    else
                    {
                        float u = (p - 0.82f) / 0.18f;
                        lift = Mathf.SmoothStep(1f, 0f, u);
                        spinDeg = -720f;
                        tiltYaw = -22f * lift;
                        tiltRoll = 26f * lift;
                    }

                    karambitRig.transform.localPosition = basePos + new Vector3(-0.11f * lift, 0.075f * lift, 0.06f * lift);
                    karambitRig.transform.localRotation = Quaternion.Euler(10f * lift, tiltYaw, tiltRoll);
                    karambitPivot.localRotation = Quaternion.Euler(spinDeg, 0f, 0f);
                }
                else
                {
                    karambitRig.transform.localPosition = basePos;
                    karambitRig.transform.localRotation = Quaternion.Euler(baseRot);
                    karambitPivot.localRotation = Quaternion.identity;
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
            hole.transform.localScale = new Vector3(0.11f, 0.11f, 1f);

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

        public void SpawnBloodSplash(Vector3 point, Vector3 normal, bool headshot)
        {
            int count = headshot ? 12 : 7;
            for (int i = 0; i < count; i++)
            {
                GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(drop.GetComponent<Collider>());
                drop.name = "BloodDrop";
                float s = UnityEngine.Random.Range(0.022f, headshot ? 0.048f : 0.036f);
                drop.transform.localScale = Vector3.one * s;
                drop.transform.position = point + normal * 0.03f;
                drop.GetComponent<Renderer>().sharedMaterial = bloodMat;

                Rigidbody rb = drop.AddComponent<Rigidbody>();
                rb.useGravity = true;
                Vector3 burst = normal * UnityEngine.Random.Range(1.2f, 3.0f) + UnityEngine.Random.insideUnitSphere * (headshot ? 1.8f : 1.2f) + Vector3.up * UnityEngine.Random.Range(0.4f, 1.4f);
                rb.linearVelocity = burst;
                Destroy(drop, UnityEngine.Random.Range(0.35f, 0.60f));
            }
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
            Material m;
            int count;
            float speed;
            switch (surf)
            {
                case SurfaceType.Metal: m = sparkMat; count = 6; speed = 4.2f; break;
                case SurfaceType.Wood: m = woodChipMat; count = 5; speed = 2.4f; break;
                case SurfaceType.Dirt: m = dirtPuffMat; count = 5; speed = 2.0f; break;
                case SurfaceType.Rubber: m = dirtPuffMat; count = 3; speed = 1.6f; break;
                case SurfaceType.Glass: m = sparkMat; count = 6; speed = 3.0f; break;
                default: m = stoneDustMat; count = 4; speed = 2.2f; break;
            }

            for (int i = 0; i < count; i++)
            {
                GameObject p = GameObject.CreatePrimitive(surf == SurfaceType.Metal ? PrimitiveType.Cube : PrimitiveType.Sphere);
                DestroyImmediate(p.GetComponent<Collider>());
                p.name = "ImpactFX";
                float s = surf == SurfaceType.Metal ? UnityEngine.Random.Range(0.012f, 0.024f) : UnityEngine.Random.Range(0.022f, 0.042f);
                p.transform.localScale = surf == SurfaceType.Metal ? new Vector3(s * 0.6f, s * 0.6f, s * 2.2f) : Vector3.one * s;
                p.transform.position = point + normal * 0.02f;
                p.GetComponent<Renderer>().sharedMaterial = m;

                Rigidbody rb = p.AddComponent<Rigidbody>();
                rb.useGravity = true;
                rb.linearVelocity = normal * UnityEngine.Random.Range(speed * 0.5f, speed) + UnityEngine.Random.insideUnitSphere * (speed * 0.45f) + Vector3.up * 0.6f;
                Destroy(p, UnityEngine.Random.Range(0.18f, 0.36f));
            }
        }

        public void ClearBulletHoles()
        {
            while (bulletHoles.Count > 0)
            {
                GameObject h = bulletHoles.Dequeue();
                if (h != null) Destroy(h);
            }
        }

        public void SpawnTracer(Vector3 start, Vector3 end, Color color)
        {
            GameObject go = new GameObject("Tracer");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = 0.018f;
            lr.endWidth = 0.008f;
            lr.material = tracerMat;
            lr.startColor = color;
            lr.endColor = color;
            Destroy(go, 0.075f);
        }

        private void SpawnShellCasing()
        {
            if (PlayerCamera == null) return;
            GameObject shell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(shell.GetComponent<Collider>());
            shell.name = "Shell";
            shell.transform.localScale = new Vector3(0.016f, 0.018f, 0.016f);
            shell.transform.position = PlayerCamera.transform.position + PlayerCamera.transform.right * 0.28f + PlayerCamera.transform.forward * 0.42f - Vector3.up * 0.16f;
            shell.GetComponent<Renderer>().sharedMaterial = brassMat;
            Rigidbody rb = shell.AddComponent<Rigidbody>();
            rb.useGravity = true;
            rb.linearVelocity = PlayerCamera.transform.right * UnityEngine.Random.Range(2.2f, 3.0f) + Vector3.up * 2.0f;
            rb.angularVelocity = UnityEngine.Random.insideUnitSphere * 15f;
            Destroy(shell, 1.0f);
            StartCoroutine(PlayShellDropDelayed());
        }

        private IEnumerator PlayShellDropDelayed()
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(0.36f, 0.46f));
            ProceduralAudio.Instance?.PlayShellDrop();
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
}
