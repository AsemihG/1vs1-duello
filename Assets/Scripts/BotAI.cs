using System;
using UnityEngine;

namespace TacticalArena
{
    public enum BotDifficulty
    {
        Easy,
        Medium,
        Hard
    }

    [RequireComponent(typeof(CharacterController))]
    public class BotAI : MonoBehaviour
    {
        public HumanCharacter Character;
        public WeaponSystem WeaponFX;

        public float Health { get; set; } = 100f;
        public bool IsAlive { get; set; } = true;
        public bool HasLineOfSight { get; private set; }
        public bool IsAirborne => cc != null && !cc.isGrounded;
        public int ActiveWeapon => weaponIdx;
        public Action<Vector3> OnBotFired;
        public BotDifficulty Difficulty { get; private set; } = BotDifficulty.Medium;

        private CharacterController cc;
        private float reactionTime;
        private float spreadDeg;
        private float fireCooldown;
        private float moveSpeed;
        private float crouchChance;
        private float jumpChance;
        private bool wallbangCover;

        private float verticalVel;
        private float decisionTimer;
        private float crouchTimer;
        private float seenTimer;
        private float fireTimer;
        private float strafeDir = 1f;
        private float walkPhase;
        private float stepTimer;
        private int weaponIdx;
        private int botAmmo;
        private float botReloadTimer;
        private float tagTimer;
        private float tagSpeedMult = 1f;
        private bool wasGrounded = true;
        private bool isCrouching;
        private Vector3 waypoint;

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.radius = 0.34f;
            cc.height = 1.80f;
            cc.center = new Vector3(0f, 0.90f, 0f);
            cc.stepOffset = 0.35f;
        }

        public void SetDifficulty(BotDifficulty diff)
        {
            Difficulty = diff;
            switch (diff)
            {
                case BotDifficulty.Easy:
                    reactionTime = 0.78f; spreadDeg = 7.5f; fireCooldown = 0.45f;
                    moveSpeed = 2.8f; crouchChance = 0.10f; jumpChance = 0.05f; wallbangCover = false;
                    break;
                case BotDifficulty.Medium:
                    reactionTime = 0.40f; spreadDeg = 3.5f; fireCooldown = 0.25f;
                    moveSpeed = 3.6f; crouchChance = 0.34f; jumpChance = 0.14f; wallbangCover = true;
                    break;
                case BotDifficulty.Hard:
                    reactionTime = 0.17f; spreadDeg = 1.2f; fireCooldown = 0.15f;
                    moveSpeed = 4.3f; crouchChance = 0.56f; jumpChance = 0.24f; wallbangCover = true;
                    break;
            }
        }

        public string GetLabel()
        {
            switch (Difficulty)
            {
                case BotDifficulty.Easy: return "kolay";
                case BotDifficulty.Hard: return "zor";
                default: return "orta";
            }
        }

        public void ResetAt(Vector3 pos, float yawDeg)
        {
            cc.enabled = false;
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            cc.enabled = true;

            Health = 100f;
            IsAlive = true;
            HasLineOfSight = false;
            verticalVel = 0f;
            stepTimer = 0f;
            seenTimer = 0f;
            fireTimer = 0.5f;
            decisionTimer = 0.2f;
            crouchTimer = 0f;
            isCrouching = false;
            wasGrounded = true;
            tagTimer = 0f;
            tagSpeedMult = 1f;
            botReloadTimer = 0f;
            weaponIdx = UnityEngine.Random.value < 0.35f ? 1 : 0;
            botAmmo = weaponIdx == 1 ? 7 : 30;
            Character.gameObject.SetActive(true);
            PickWaypoint(null);
        }

        public void ApplyTagging(float duration = 0.32f, float speedMult = 0.52f)
        {
            tagTimer = Mathf.Max(tagTimer, duration);
            tagSpeedMult = Mathf.Min(tagSpeedMult, speedMult);
        }

        private void PickWaypoint(Transform playerTf)
        {
            float px = UnityEngine.Random.Range(-13f, 13f);
            float pz = playerTf != null && UnityEngine.Random.value < 0.5f
                ? Mathf.Clamp(-playerTf.position.z * 0.5f + UnityEngine.Random.Range(-4f, 4f), -10f, 10f)
                : UnityEngine.Random.Range(-10f, 10f);
            waypoint = new Vector3(px, 0f, pz);
        }

        public void Tick(float dt, PlayerController player)
        {
            if (!IsAlive || player == null) return;

            Vector3 eyePos = transform.position + Vector3.up * (isCrouching ? 1.04f : 1.62f);
            Vector3 targetHead = player.transform.position + Vector3.up * (player.IsCrouching ? 1.02f : 1.62f);
            Vector3 toPlayer = targetHead - eyePos;
            float dist = toPlayer.magnitude;

            Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
            if (flat.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(flat);
                float turnSpeed = Difficulty == BotDifficulty.Hard ? 12f : (Difficulty == BotDifficulty.Medium ? 7.5f : 4.5f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * turnSpeed);
            }
            float pitchDeg = -Mathf.Asin(Mathf.Clamp(toPlayer.y / Mathf.Max(0.01f, dist), -0.9f, 0.9f)) * Mathf.Rad2Deg;

            // LOS check (checks penetrable orange crates!)
            bool hasLOS = false;
            bool blockedByPenetrable = false;
            if (player.IsAlive && dist > 0.3f)
            {
                Vector3 dir = toPlayer / dist;
                RaycastHit[] hits = Physics.RaycastAll(eyePos, dir, dist, ~0, QueryTriggerInteraction.Collide);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                bool blockedSolid = false;
                for (int i = 0; i < hits.Length; i++)
                {
                    if (hits[i].collider is CharacterController) continue;
                    HitboxZone hz = hits[i].collider.GetComponent<HitboxZone>();
                    if (hz != null)
                    {
                        if (hz.OwnerId == "enemy") continue;
                        if (hz.OwnerId == "local") break;
                    }
                    if (hits[i].collider.isTrigger) continue;
                    if (hits[i].collider.GetComponent<PenetrableCrate>() != null)
                    {
                        blockedByPenetrable = true;
                        continue;
                    }
                    blockedSolid = true;
                    break;
                }
                if (!blockedSolid && !blockedByPenetrable) hasLOS = true;
            }
            HasLineOfSight = hasLOS;

            decisionTimer -= dt;
            if (decisionTimer <= 0f)
            {
                decisionTimer = UnityEngine.Random.Range(0.55f, 1.4f);
                strafeDir = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                if (!hasLOS || UnityEngine.Random.value < 0.35f) PickWaypoint(player.transform);
                if (hasLOS && UnityEngine.Random.value < crouchChance) crouchTimer = UnityEngine.Random.Range(0.45f, 1.0f);
                if (cc.isGrounded && UnityEngine.Random.value < jumpChance) verticalVel = 5.4f;
            }

            if (crouchTimer > 0f) { crouchTimer -= dt; isCrouching = true; }
            else isCrouching = false;

            cc.height = isCrouching ? 1.15f : 1.80f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);

            Vector3 move = Vector3.zero;
            if (hasLOS)
            {
                move += transform.right * strafeDir;
                if (dist > 14f) move += transform.forward * 0.5f;
                else if (dist < 5f) move -= transform.forward * 0.5f;
            }
            else
            {
                Vector3 toWp = waypoint - transform.position;
                toWp.y = 0f;
                if (toWp.sqrMagnitude < 0.8f) PickWaypoint(player.transform);
                else move = toWp;
            }

            if (tagTimer > 0f)
            {
                tagTimer = Mathf.Max(0f, tagTimer - dt);
                if (tagTimer <= 0f) tagSpeedMult = 1f;
            }

            float moveAmt = 0f;
            float spd = isCrouching ? moveSpeed * 0.55f : moveSpeed;
            if (tagTimer > 0f)
                spd *= Mathf.Lerp(1f, tagSpeedMult, Mathf.Clamp01(tagTimer / 0.32f));
            if (move.sqrMagnitude > 0.001f)
            {
                move.Normalize();
                walkPhase += dt * (isCrouching ? 6f : 10f);
                moveAmt = 1f;

                if (cc.isGrounded && !isCrouching)
                {
                    stepTimer -= dt;
                    if (stepTimer <= 0f)
                    {
                        stepTimer = 0.40f;
                        ProceduralAudio.Instance?.PlayFootstepAt(transform.position, DetectGroundSurface());
                    }
                }
            }

            if (!wasGrounded && cc.isGrounded && verticalVel < -3.2f)
                ProceduralAudio.Instance?.PlayLandingAt(transform.position, DetectGroundSurface());
            wasGrounded = cc.isGrounded;

            if (cc.isGrounded && verticalVel < 0f) verticalVel = -2f;
            verticalVel += -18f * dt;
            cc.Move((move * spd + Vector3.up * verticalVel) * dt);

            Character.UpdatePose(isCrouching, walkPhase, moveAmt, weaponIdx, pitchDeg, 0f);

            // Reload & Shoot
            if (botReloadTimer > 0f)
            {
                botReloadTimer -= dt;
                if (botReloadTimer <= 0f)
                    botAmmo = weaponIdx == 1 ? 7 : 30;
            }

            fireTimer = Mathf.Max(0f, fireTimer - dt);
            if (botReloadTimer <= 0f && (hasLOS || (wallbangCover && blockedByPenetrable && UnityEngine.Random.value < 0.35f)))
            {
                seenTimer += dt;
                if (seenTimer >= reactionTime && fireTimer <= 0f && player.IsAlive)
                {
                    float cd = weaponIdx == 1 ? fireCooldown * 1.45f : fireCooldown;
                    fireTimer = cd + UnityEngine.Random.Range(0f, 0.12f);

                    float sp = spreadDeg * (isCrouching ? 0.78f : 1f);
                    Quaternion spreadRot = Quaternion.Euler(
                        UnityEngine.Random.Range(-sp, sp),
                        UnityEngine.Random.Range(-sp, sp),
                        0f
                    );
                    Vector3 shotDir = spreadRot * (toPlayer / Mathf.Max(0.01f, dist));
                    FireAtPlayer(eyePos, shotDir);
                    botAmmo--;
                    if (botAmmo <= 0)
                    {
                        botReloadTimer = weaponIdx == 1 ? 1.1f : 1.4f;
                        ProceduralAudio.Instance?.PlayReloadAt(weaponIdx, transform.position + Vector3.up * 1.3f);
                    }
                }
            }
            else
            {
                seenTimer = Mathf.Max(0f, seenTimer - dt * 1.5f);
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

        private void FireAtPlayer(Vector3 origin, Vector3 dir)
        {
            ProceduralAudio.Instance?.PlayWeaponShotAt(weaponIdx, origin);
            WeaponFX?.SpawnWorldShellCasing(origin + transform.right * 0.22f + transform.forward * 0.35f - Vector3.up * 0.18f, transform.right, Vector3.up, weaponIdx == 1);
            OnBotFired?.Invoke(transform.position);

            RaycastHit[] hits = Physics.RaycastAll(origin, dir, 95f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Vector3 endPoint = origin + dir * 55f;
            float dmgMult = 1f;
            bool wallbanged = false;
            bool hitLocalPlayer = false;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider is CharacterController) continue;

                HitboxZone hz = hit.collider.GetComponent<HitboxZone>();
                if (hz != null)
                {
                    if (hz.OwnerId == "enemy") continue;
                    endPoint = hit.point;
                    hitLocalPlayer = true;
                    float dmg = HitboxZone.GetBaseDamage(hz.Zone) * dmgMult;
                    hz.OnZoneHit?.Invoke(dmg, hz.Zone, wallbanged);
                    break;
                }
                if (hit.collider.isTrigger) continue;

                BreakableGlass glass = hit.collider.GetComponent<BreakableGlass>();
                if (glass != null)
                {
                    glass.Shatter(hit.point, dir);
                    continue;
                }

                PenetrableCrate pen = hit.collider.GetComponent<PenetrableCrate>();
                if (pen != null)
                {
                    WeaponFX?.SpawnBulletHole(hit.point, hit.normal);
                    WeaponFX?.SpawnSurfaceImpactFX(hit.point, hit.normal, SurfaceType.Wood);
                    ProceduralAudio.Instance?.PlaySurfaceHitAt(SurfaceType.Wood, hit.point, 0.7f);
                    dmgMult = pen.DamageMultiplier;
                    wallbanged = true;
                    continue;
                }

                WeaponFX?.SpawnBulletHole(hit.point, hit.normal);
                SurfaceMaterial sm = hit.collider.GetComponent<SurfaceMaterial>() ?? hit.collider.GetComponentInParent<SurfaceMaterial>();
                SurfaceType surf = sm != null ? sm.Surface : SurfaceType.Stone;
                WeaponFX?.SpawnSurfaceImpactFX(hit.point, hit.normal, surf);
                ProceduralAudio.Instance?.PlaySurfaceHitAt(surf, hit.point, 0.65f);
                endPoint = hit.point;
                break;
            }

            WeaponFX?.SpawnTracer(origin + dir * 0.5f, endPoint, new Color(1f, 0.35f, 0.35f));
            if (!hitLocalPlayer && Camera.main != null)
                GameManager.TryPlayBulletWhiz(origin, endPoint, Camera.main.transform.position);
        }
    }
}
