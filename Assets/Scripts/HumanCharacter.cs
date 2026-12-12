using System;
using UnityEngine;

namespace TacticalArena
{
    public class HumanCharacter : MonoBehaviour
    {
        public string OwnerId = "enemy";
        public Action<float, HitZoneType, bool> OnHitReceived;

        private Transform torsoGroup;
        private Transform headPivot;
        private Transform leftLegPivot;
        private Transform rightLegPivot;
        private Transform leftKneePivot;
        private Transform rightKneePivot;
        private Transform leftArmPivot;
        private Transform rightArmPivot;

        private GameObject akMesh;
        private GameObject deagleMesh;
        private GameObject karambitMesh;

        private bool built;
        private float hitFlinch;
        private float headFlinch;
        private float flinchSide;

        public void Build(Color uniformColor, string ownerId, Action<float, HitZoneType, bool> onHit)
        {
            if (built) return;
            built = true;
            OwnerId = ownerId;
            OnHitReceived = onHit;

            Material uniformMat = ProceduralTextures.CreateUrpLitMaterial(uniformColor, null, null, 0.22f, 0.05f, Vector2.one);
            Material vestMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.12f, 0.14f, 0.17f), null, null, 0.28f, 0.12f, Vector2.one);
            Material pantsMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.20f, 0.24f, 0.28f), null, null, 0.18f, 0.02f, Vector2.one);
            Material bootMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.07f, 0.07f, 0.08f), null, null, 0.25f, 0.05f, Vector2.one);
            Material skinMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.86f, 0.67f, 0.52f), null, null, 0.25f, 0f, Vector2.one);
            Material helmetMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.22f, 0.28f, 0.20f), null, null, 0.35f, 0.25f, Vector2.one);
            Material visorMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.06f, 0.08f, 0.11f), null, null, 0.85f, 0.3f, Vector2.one);
            Material gloveMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.09f, 0.10f, 0.12f), null, null, 0.22f, 0.05f, Vector2.one);

            GameObject MakeVisual(PrimitiveType pType, string n, Transform parent, Vector3 pos, Vector3 scale, Material mat)
            {
                GameObject go = GameObject.CreatePrimitive(pType);
                DestroyImmediate(go.GetComponent<Collider>());
                go.name = n;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                return go;
            }

            void AddHitboxSphere(string n, Transform parent, Vector3 center, float radius, HitZoneType zone)
            {
                GameObject go = new GameObject(n);
                go.transform.SetParent(parent, false);
                SphereCollider sc = go.AddComponent<SphereCollider>();
                sc.center = center;
                sc.radius = radius;
                sc.isTrigger = true;
                HitboxZone hz = go.AddComponent<HitboxZone>();
                hz.Zone = zone;
                hz.OwnerId = OwnerId;
                hz.OnZoneHit = (dmg, z, wb) => OnHitReceived?.Invoke(dmg, z, wb);
            }

            void AddHitboxBox(string n, Transform parent, Vector3 center, Vector3 size, HitZoneType zone)
            {
                GameObject go = new GameObject(n);
                go.transform.SetParent(parent, false);
                BoxCollider bc = go.AddComponent<BoxCollider>();
                bc.center = center;
                bc.size = size;
                bc.isTrigger = true;
                HitboxZone hz = go.AddComponent<HitboxZone>();
                hz.Zone = zone;
                hz.OwnerId = OwnerId;
                hz.OnZoneHit = (dmg, z, wb) => OnHitReceived?.Invoke(dmg, z, wb);
            }

            void AddHitboxCapsule(string n, Transform parent, Vector3 center, float radius, float height, HitZoneType zone)
            {
                GameObject go = new GameObject(n);
                go.transform.SetParent(parent, false);
                CapsuleCollider cc = go.AddComponent<CapsuleCollider>();
                cc.center = center;
                cc.radius = radius;
                cc.height = height;
                cc.isTrigger = true;
                HitboxZone hz = go.AddComponent<HitboxZone>();
                hz.Zone = zone;
                hz.OwnerId = OwnerId;
                hz.OnZoneHit = (dmg, z, wb) => OnHitReceived?.Invoke(dmg, z, wb);
            }

            torsoGroup = new GameObject("TorsoGroup").transform;
            torsoGroup.SetParent(transform, false);
            torsoGroup.localPosition = new Vector3(0f, 0.86f, 0f);

            // LEGS (7 shots -> 15 dmg) with articulated knee pivots for realistic walking stride
            Transform BuildLeg(float sideX, string prefix, out Transform kneePivot)
            {
                Transform pivot = new GameObject(prefix + "LegPivot").transform;
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(sideX, 0.86f, 0f);

                MakeVisual(PrimitiveType.Cylinder, prefix + "Thigh", pivot, new Vector3(0, -0.21f, 0), new Vector3(0.16f, 0.22f, 0.16f), pantsMat);

                kneePivot = new GameObject(prefix + "KneePivot").transform;
                kneePivot.SetParent(pivot, false);
                kneePivot.localPosition = new Vector3(0f, -0.43f, 0f);
                MakeVisual(PrimitiveType.Cube, prefix + "KneePad", kneePivot, new Vector3(0, 0f, 0.02f), new Vector3(0.14f, 0.11f, 0.15f), vestMat);
                MakeVisual(PrimitiveType.Cylinder, prefix + "Shin", kneePivot, new Vector3(0, -0.18f, 0), new Vector3(0.13f, 0.18f, 0.13f), pantsMat);
                MakeVisual(PrimitiveType.Cube, prefix + "Boot", kneePivot, new Vector3(0, -0.36f, 0.045f), new Vector3(0.13f, 0.12f, 0.25f), bootMat);

                AddHitboxCapsule(prefix + "LegHitbox", pivot, new Vector3(0f, -0.43f, 0.01f), 0.115f, 0.88f, HitZoneType.Legs);
                return pivot;
            }

            leftLegPivot = BuildLeg(-0.125f, "Left", out leftKneePivot);
            rightLegPivot = BuildLeg(0.125f, "Right", out rightKneePivot);

            // BODY / TORSO / ARMS (4 shots -> 25 dmg)
            MakeVisual(PrimitiveType.Cube, "Pelvis", torsoGroup, new Vector3(0, 0.04f, 0), new Vector3(0.36f, 0.16f, 0.22f), pantsMat);
            MakeVisual(PrimitiveType.Cube, "Belt", torsoGroup, new Vector3(0, 0.13f, 0), new Vector3(0.38f, 0.06f, 0.24f), bootMat);
            MakeVisual(PrimitiveType.Cube, "Chest", torsoGroup, new Vector3(0, 0.38f, 0), new Vector3(0.42f, 0.46f, 0.24f), uniformMat);
            MakeVisual(PrimitiveType.Cube, "TacticalVest", torsoGroup, new Vector3(0, 0.37f, 0), new Vector3(0.45f, 0.36f, 0.27f), vestMat);
            MakeVisual(PrimitiveType.Cube, "Pouches", torsoGroup, new Vector3(0, 0.31f, 0.15f), new Vector3(0.30f, 0.12f, 0.06f), bootMat);
            MakeVisual(PrimitiveType.Sphere, "LShoulder", torsoGroup, new Vector3(-0.24f, 0.56f, 0), new Vector3(0.16f, 0.16f, 0.16f), uniformMat);
            MakeVisual(PrimitiveType.Sphere, "RShoulder", torsoGroup, new Vector3(0.24f, 0.56f, 0), new Vector3(0.16f, 0.16f, 0.16f), uniformMat);
            AddHitboxBox("TorsoHitbox", torsoGroup, new Vector3(0f, 0.33f, 0f), new Vector3(0.52f, 0.68f, 0.34f), HitZoneType.Body);

            Transform BuildArm(float sideX, string prefix)
            {
                Transform pivot = new GameObject(prefix + "ArmPivot").transform;
                pivot.SetParent(torsoGroup, false);
                pivot.localPosition = new Vector3(sideX, 0.56f, 0);

                MakeVisual(PrimitiveType.Cylinder, prefix + "UpperArm", pivot, new Vector3(0, -0.14f, 0), new Vector3(0.12f, 0.14f, 0.12f), uniformMat);
                MakeVisual(PrimitiveType.Cylinder, prefix + "Forearm", pivot, new Vector3(0, -0.39f, 0), new Vector3(0.10f, 0.13f, 0.10f), skinMat);
                MakeVisual(PrimitiveType.Cube, prefix + "Hand", pivot, new Vector3(0, -0.53f, 0), new Vector3(0.08f, 0.09f, 0.08f), gloveMat);
                AddHitboxCapsule(prefix + "ArmHitbox", pivot, new Vector3(0f, -0.28f, 0f), 0.095f, 0.64f, HitZoneType.Body);
                return pivot;
            }

            leftArmPivot = BuildArm(-0.25f, "Left");
            rightArmPivot = BuildArm(0.25f, "Right");

            // HEAD (1 shot -> 100 dmg)
            headPivot = new GameObject("HeadPivot").transform;
            headPivot.SetParent(torsoGroup, false);
            headPivot.localPosition = new Vector3(0, 0.80f, 0);

            MakeVisual(PrimitiveType.Cylinder, "Neck", headPivot, new Vector3(0, -0.13f, 0), new Vector3(0.12f, 0.06f, 0.12f), skinMat);
            MakeVisual(PrimitiveType.Sphere, "Cranium", headPivot, new Vector3(0, 0.02f, 0), new Vector3(0.28f, 0.32f, 0.30f), skinMat);
            MakeVisual(PrimitiveType.Cube, "Jaw", headPivot, new Vector3(0, -0.06f, 0.02f), new Vector3(0.18f, 0.13f, 0.19f), skinMat);
            MakeVisual(PrimitiveType.Cube, "Nose", headPivot, new Vector3(0, -0.02f, 0.16f), new Vector3(0.035f, 0.06f, 0.05f), skinMat);
            MakeVisual(PrimitiveType.Sphere, "Helmet", headPivot, new Vector3(0, 0.07f, -0.01f), new Vector3(0.32f, 0.24f, 0.34f), helmetMat);
            MakeVisual(PrimitiveType.Cube, "Goggles", headPivot, new Vector3(0, 0.025f, 0.145f), new Vector3(0.22f, 0.055f, 0.06f), visorMat);
            AddHitboxSphere("HeadHitbox", headPivot, new Vector3(0f, 0.01f, 0f), 0.20f, HitZoneType.Head);

            // Held weapons (+Z forward in Unity; compensate rightArmPivot's -85 deg X tilt so gun aims straight ahead)
            Transform weaponHolder = new GameObject("WeaponHolder").transform;
            weaponHolder.SetParent(rightArmPivot, false);
            weaponHolder.localPosition = new Vector3(-0.04f, -0.52f, 0.06f);
            weaponHolder.localRotation = Quaternion.Euler(85f, 0f, 0f);

            akMesh = BuildAk47(0.84f, out _, out _);
            akMesh.transform.SetParent(weaponHolder, false);

            deagleMesh = BuildDeagle(0.86f, out _, out _, out _);
            deagleMesh.transform.SetParent(weaponHolder, false);
            deagleMesh.SetActive(false);

            karambitMesh = BuildKarambit(0.86f);
            karambitMesh.transform.SetParent(weaponHolder, false);
            karambitMesh.SetActive(false);

            rightArmPivot.localRotation = Quaternion.Euler(-82f, 0f, 0f);
            leftArmPivot.localRotation = Quaternion.Euler(-76f, 0f, 18f);
        }

        public void TriggerHitFlinch(HitZoneType zone)
        {
            hitFlinch = Mathf.Min(1f, hitFlinch + (zone == HitZoneType.Legs ? 0.45f : 0.85f));
            if (zone == HitZoneType.Head) headFlinch = 1f;
            flinchSide = UnityEngine.Random.Range(-1f, 1f);
        }

        public void UpdatePose(bool crouch, float walkPhase, float moveAmt, int weaponIdx, float pitchDeg, float inspectT)
        {
            if (!built) return;

            hitFlinch = Mathf.Lerp(hitFlinch, 0f, Time.deltaTime * 12f);
            headFlinch = Mathf.Lerp(headFlinch, 0f, Time.deltaTime * 14f);

            float strideBounce = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.05f * moveAmt * (crouch ? 0.45f : 1f);
            float strideSwayX = Mathf.Cos(walkPhase) * 0.025f * moveAmt;
            float strideTwist = Mathf.Sin(walkPhase) * 5.5f * moveAmt;

            float targetHipY = (crouch ? 0.46f : 0.86f) + strideBounce;
            Vector3 tp = torsoGroup.localPosition;
            tp.y = Mathf.Lerp(tp.y, targetHipY, Time.deltaTime * 14f);
            tp.x = Mathf.Lerp(tp.x, strideSwayX, Time.deltaTime * 12f);
            torsoGroup.localPosition = tp;
            torsoGroup.localRotation = Quaternion.Euler(
                (crouch ? 10f : 4f * moveAmt) - hitFlinch * 14f,
                strideTwist + flinchSide * hitFlinch * 10f,
                -strideSwayX * 80f + flinchSide * hitFlinch * 6f
            );

            leftLegPivot.localPosition = new Vector3(-0.125f, tp.y, 0f);
            rightLegPivot.localPosition = new Vector3(0.125f, tp.y, 0f);

            float crouchBend = crouch ? -44f : 0f;
            float legSin = Mathf.Sin(walkPhase) * moveAmt;
            float legSwing = legSin * 34f;
            leftLegPivot.localRotation = Quaternion.Euler(crouchBend + legSwing, 0f, 0f);
            rightLegPivot.localRotation = Quaternion.Euler(crouchBend - legSwing, 0f, 0f);

            // Natural knee bend during backswing & crouch
            if (leftKneePivot != null)
            {
                float lKnee = (crouch ? 72f : 6f) + Mathf.Max(0f, legSin) * 42f;
                leftKneePivot.localRotation = Quaternion.Euler(lKnee, 0f, 0f);
            }
            if (rightKneePivot != null)
            {
                float rKnee = (crouch ? 72f : 6f) + Mathf.Max(0f, -legSin) * 42f;
                rightKneePivot.localRotation = Quaternion.Euler(rKnee, 0f, 0f);
            }

            headPivot.localRotation = Quaternion.Euler(pitchDeg * 0.65f - headFlinch * 26f, flinchSide * headFlinch * 15f, 0f);
            rightArmPivot.localRotation = Quaternion.Euler(-85f + pitchDeg * 0.55f, 0f, 0f);
            leftArmPivot.localRotation = Quaternion.Euler(-75f + pitchDeg * 0.5f, 0f, 18f);

            akMesh.SetActive(weaponIdx == 0);
            deagleMesh.SetActive(weaponIdx == 1);
            karambitMesh.SetActive(weaponIdx == 2);

            if (weaponIdx == 2 && inspectT > 0f)
                karambitMesh.transform.localRotation = Quaternion.Euler(inspectT * 720f, 0f, 0f);
            else
                karambitMesh.transform.localRotation = Quaternion.identity;
        }

        public Vector3 GetHeadPosition()
        {
            return headPivot != null ? headPivot.position : transform.position + Vector3.up * 1.62f;
        }

        // --- SHARED DETAILED PBR WEAPON BUILDERS (+Z forward) ---

        public static GameObject BuildAk47(float scale, out Transform magGroup, out Transform boltGroup)
        {
            GameObject root = new GameObject("AK47_Model");
            Material wood = ProceduralTextures.CreateUrpLitMaterial(new Color(0.50f, 0.25f, 0.08f), null, null, 0.32f, 0.05f, Vector2.one);
            Material woodDark = ProceduralTextures.CreateUrpLitMaterial(new Color(0.38f, 0.18f, 0.05f), null, null, 0.28f, 0.05f, Vector2.one);
            Material steel = ProceduralTextures.CreateUrpLitMaterial(new Color(0.12f, 0.14f, 0.17f), null, null, 0.62f, 0.82f, Vector2.one);
            Material steelLight = ProceduralTextures.CreateUrpLitMaterial(new Color(0.28f, 0.32f, 0.38f), null, null, 0.72f, 0.88f, Vector2.one);
            Material magMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.58f, 0.20f, 0.06f), null, null, 0.38f, 0.10f, Vector2.one);

            void Part(PrimitiveType t, Transform p, Vector3 pos, Vector3 sc, Vector3 rot, Material m)
            {
                GameObject go = GameObject.CreatePrimitive(t);
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(p, false);
                go.transform.localPosition = pos;
                go.transform.localScale = sc;
                go.transform.localRotation = Quaternion.Euler(rot);
                go.GetComponent<Renderer>().sharedMaterial = m;
            }

            Part(PrimitiveType.Cube, root.transform, new Vector3(0, -0.025f, -0.23f), new Vector3(0.045f, 0.095f, 0.24f), new Vector3(8f, 0, 0), wood);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0, -0.04f, -0.35f), new Vector3(0.048f, 0.11f, 0.02f), Vector3.zero, steel);
            Part(PrimitiveType.Cube, root.transform, Vector3.zero, new Vector3(0.056f, 0.085f, 0.26f), Vector3.zero, steel);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.042f, 0), new Vector3(0.052f, 0.12f, 0.052f), new Vector3(90f, 0, 0), steelLight);

            boltGroup = new GameObject("BoltGroup").transform;
            boltGroup.SetParent(root.transform, false);
            Part(PrimitiveType.Cube, boltGroup, new Vector3(0.032f, 0.018f, 0.02f), new Vector3(0.014f, 0.026f, 0.095f), Vector3.zero, steelLight);
            Part(PrimitiveType.Cube, boltGroup, new Vector3(0.042f, 0.018f, 0.055f), new Vector3(0.026f, 0.016f, 0.018f), Vector3.zero, steelLight);

            Part(PrimitiveType.Cube, root.transform, new Vector3(0, -0.085f, -0.075f), new Vector3(0.04f, 0.12f, 0.055f), new Vector3(18f, 0, 0), woodDark);

            magGroup = new GameObject("MagGroup").transform;
            magGroup.SetParent(root.transform, false);
            Part(PrimitiveType.Cube, magGroup, new Vector3(0, -0.075f, 0.04f), new Vector3(0.036f, 0.085f, 0.068f), new Vector3(-7f, 0, 0), magMat);
            Part(PrimitiveType.Cube, magGroup, new Vector3(0, -0.145f, 0.062f), new Vector3(0.035f, 0.085f, 0.064f), new Vector3(-22f, 0, 0), magMat);
            Part(PrimitiveType.Cube, magGroup, new Vector3(0, -0.205f, 0.098f), new Vector3(0.034f, 0.075f, 0.06f), new Vector3(-36f, 0, 0), magMat);

            Part(PrimitiveType.Cube, root.transform, new Vector3(0, 0.005f, 0.22f), new Vector3(0.052f, 0.06f, 0.20f), Vector3.zero, wood);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.044f, 0.22f), new Vector3(0.04f, 0.09f, 0.04f), new Vector3(90f, 0, 0), woodDark);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.042f, 0.34f), new Vector3(0.024f, 0.07f, 0.024f), new Vector3(90f, 0, 0), steel);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.014f, 0.46f), new Vector3(0.026f, 0.17f, 0.026f), new Vector3(90f, 0, 0), steel);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0, 0.045f, 0.56f), new Vector3(0.02f, 0.055f, 0.028f), Vector3.zero, steel);
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.014f, 0.635f), new Vector3(0.036f, 0.025f, 0.036f), new Vector3(90f, 0, 0), steelLight);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0, 0.065f, 0.10f), new Vector3(0.03f, 0.025f, 0.04f), Vector3.zero, steel);

            root.transform.localScale = Vector3.one * scale;
            return root;
        }

        public static GameObject BuildDeagle(float scale, out Transform slideGroup, out Transform magGroup, out Transform hammer)
        {
            GameObject root = new GameObject("Deagle_Model");
            Material chrome = ProceduralTextures.CreateUrpLitMaterial(new Color(0.82f, 0.85f, 0.88f), null, null, 0.82f, 0.92f, Vector2.one);
            Material chromeDark = ProceduralTextures.CreateUrpLitMaterial(new Color(0.55f, 0.58f, 0.62f), null, null, 0.72f, 0.85f, Vector2.one);
            Material gripBlack = ProceduralTextures.CreateUrpLitMaterial(new Color(0.08f, 0.09f, 0.11f), null, null, 0.22f, 0.08f, Vector2.one);

            GameObject Part(PrimitiveType t, Transform p, Vector3 pos, Vector3 sc, Vector3 rot, Material m)
            {
                GameObject go = GameObject.CreatePrimitive(t);
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(p, false);
                go.transform.localPosition = pos;
                go.transform.localScale = sc;
                go.transform.localRotation = Quaternion.Euler(rot);
                go.GetComponent<Renderer>().sharedMaterial = m;
                return go;
            }

            slideGroup = new GameObject("SlideGroup").transform;
            slideGroup.SetParent(root.transform, false);
            Part(PrimitiveType.Cube, slideGroup, new Vector3(0, 0.022f, 0.05f), new Vector3(0.052f, 0.068f, 0.26f), Vector3.zero, chrome);
            Part(PrimitiveType.Cube, slideGroup, new Vector3(0, 0.062f, 0.055f), new Vector3(0.034f, 0.022f, 0.27f), Vector3.zero, chromeDark);
            Part(PrimitiveType.Cube, slideGroup, new Vector3(0, 0.078f, 0.17f), new Vector3(0.012f, 0.02f, 0.022f), Vector3.zero, gripBlack);
            Part(PrimitiveType.Cube, slideGroup, new Vector3(0, 0.076f, -0.06f), new Vector3(0.034f, 0.018f, 0.018f), Vector3.zero, gripBlack);

            Part(PrimitiveType.Cube, root.transform, new Vector3(0, -0.022f, 0.055f), new Vector3(0.046f, 0.036f, 0.27f), Vector3.zero, chromeDark);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0, -0.052f, -0.015f), new Vector3(0.024f, 0.035f, 0.065f), Vector3.zero, chromeDark);
            Part(PrimitiveType.Cube, root.transform, new Vector3(0, -0.095f, -0.078f), new Vector3(0.048f, 0.145f, 0.072f), new Vector3(14f, 0, 0), gripBlack);

            magGroup = new GameObject("MagGroup").transform;
            magGroup.SetParent(root.transform, false);
            Part(PrimitiveType.Cube, magGroup, new Vector3(0, -0.105f, -0.082f), new Vector3(0.036f, 0.12f, 0.052f), new Vector3(14f, 0, 0), chromeDark);
            Part(PrimitiveType.Cube, magGroup, new Vector3(0, -0.165f, -0.096f), new Vector3(0.052f, 0.02f, 0.076f), new Vector3(14f, 0, 0), chromeDark);

            hammer = Part(PrimitiveType.Cube, root.transform, new Vector3(0, 0.02f, -0.092f), new Vector3(0.018f, 0.03f, 0.025f), new Vector3(-22f, 0, 0), gripBlack).transform;
            Part(PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.022f, 0.185f), new Vector3(0.026f, 0.008f, 0.026f), new Vector3(90f, 0, 0), gripBlack);

            root.transform.localScale = Vector3.one * scale;
            return root;
        }

        public static GameObject BuildKarambit(float scale)
        {
            GameObject root = new GameObject("Karambit_Model");
            Material handle = ProceduralTextures.CreateUrpLitMaterial(new Color(0.09f, 0.09f, 0.11f), null, null, 0.25f, 0.1f, Vector2.one);
            Material ringMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.95f, 0.65f, 0.10f), null, null, 0.85f, 0.90f, Vector2.one);
            Material bladeMat = ProceduralTextures.CreateUrpLitMaterial(new Color(0.22f, 0.75f, 0.96f), null, null, 0.90f, 0.92f, Vector2.one);

            void Part(PrimitiveType t, Vector3 pos, Vector3 sc, Vector3 rot, Material m)
            {
                GameObject go = GameObject.CreatePrimitive(t);
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = pos;
                go.transform.localScale = sc;
                go.transform.localRotation = Quaternion.Euler(rot);
                go.GetComponent<Renderer>().sharedMaterial = m;
            }

            Part(PrimitiveType.Cylinder, new Vector3(0, 0, -0.02f), new Vector3(0.062f, 0.012f, 0.062f), new Vector3(0, 0, 90f), ringMat);
            Part(PrimitiveType.Cube, new Vector3(0, 0.01f, 0.045f), new Vector3(0.024f, 0.038f, 0.085f), new Vector3(-10f, 0, 0), handle);
            Part(PrimitiveType.Cube, new Vector3(0, 0.018f, 0.11f), new Vector3(0.024f, 0.040f, 0.075f), new Vector3(5f, 0, 0), handle);
            Part(PrimitiveType.Cube, new Vector3(0, 0.002f, 0.185f), new Vector3(0.009f, 0.042f, 0.085f), new Vector3(20f, 0, 0), bladeMat);
            Part(PrimitiveType.Cube, new Vector3(0, -0.038f, 0.245f), new Vector3(0.008f, 0.032f, 0.085f), new Vector3(45f, 0, 0), bladeMat);
            Part(PrimitiveType.Cube, new Vector3(0, -0.088f, 0.285f), new Vector3(0.007f, 0.020f, 0.070f), new Vector3(68f, 0, 0), bladeMat);

            root.transform.localScale = Vector3.one * scale;
            return root;
        }
    }
}
