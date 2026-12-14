using System.Collections.Generic;
using RETURN72.Audio;
using RETURN72.Core;
using RETURN72.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace RETURN72.Gameplay
{
    public enum CombatFaction
    {
        Ally = 0,
        Enemy = 1
    }

    public enum EnemyUnitKind
    {
        Infantry = 0,
        Armor = 1
    }

    /// <summary>
    /// Đơn vị chiến đấu quy mô lớn năm 1972 (tích hợp Combat1972Tactics + lựu đạn 3D + ngã gục thực tế cho cả Quân ta và Quân địch):
    /// - Quân ta (bodoi1..3.glb, bodoinu1..2.glb): cơ động theo tổ xung kích & giữ chốt, có thanh máu xanh, bắn điểm xạ, ném lựu đạn 3D.
    /// - Quân địch (linhdich.glb, xetang.glb, thietgiap.glb): tìm chỗ nấp, bọc sườn, bắn trả, ném lựu đạn 3D, có thanh máu đỏ.
    /// - Cả quân ta lẫn quân địch khi hết máu (HP = 0) đều ngã gục xuống mặt đất chiến trường trước khi lực lượng tiếp viện cơ động từ tuyến sau lên thay thế.
    /// </summary>
    [DisallowMultipleComponent]
    public class CombatUnit1972 : MonoBehaviour
    {
        public static readonly List<CombatUnit1972> ActiveUnits = new List<CombatUnit1972>();

        [SerializeField] private CombatFaction faction = CombatFaction.Enemy;
        [SerializeField] private EnemyUnitKind unitKind = EnemyUnitKind.Infantry;
        [SerializeField] private string displayName = "Lính địch";
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float moveSpeed = 2.15f;
        [SerializeField] private float engageRange = 36f;
        [SerializeField] private float preferredFireRange = 14f;
        [SerializeField] private float fireInterval = 1.55f;
        [SerializeField] private float damagePerShot = 7.5f;
        [SerializeField] private float healthBarHeight = 2.05f;
        [SerializeField] private bool canMove = true;

        public CombatFaction Faction => faction;
        public EnemyUnitKind UnitKind => unitKind;
        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public float HealthRatio => Mathf.Clamp01(CurrentHealth / Mathf.Max(1f, maxHealth));
        public float DisplayedDrainRatio { get; private set; } = 1f;
        public float RecentHitTimer { get; private set; }
        public bool IsDead { get; private set; }
        public float HealthBarHeight => healthBarHeight;

        private Vector3 spawnPosition;
        private Vector3 reinforcementOrigin;
        private bool hasCustomReinforcementOrigin;
        private Vector3 assaultWaypoint;
        private bool hasAssaultWaypoint;
        private float lastArmorWarningTime = -99f;
        private bool escortPlayer;
        private Vector3 escortLocalOffset;

        private float fireCooldown;
        private int burstShotsRemaining;
        private float burstShotTimer;
        private float grenadeCooldown;

        private float respawnTimer;
        private bool corpseHidden;
        private float fallProgress;
        private Quaternion uprightRot;
        private Quaternion fallenRot;
        private Vector3 fallenGroundPos;
        private static float lastAllySacrificeNoticeTime = -99f;

        private float hitFlashTimer;
        private Renderer[] cachedRenderers;
        private MaterialPropertyBlock mpb;
        private Animation legacyAnim;
        private string currentAnimClip = "";

        // ---- Hướng 2 · AI chiến thuật (Combat1972Tactics) ----
        private enum Tactic { Advance, Cover, Flank, Retreat }
        private Tactic tactic = Tactic.Advance;
        public Vector3 TacticalGoal { get; private set; }
        private bool goalIsCover, reachedReported, peeking = true, flanker;
        private float thinkTimer, tacticTimer, suppressedTimer, peekTimer, flankCooldown = 6f;
        private float duck, groundY;
        private static int flankerCounter;
        public bool IsSuppressed => suppressedTimer > 0f;
        public string TacticName => tactic.ToString();
        public bool InCover => goalIsCover && reachedReported;
        public float ExposedHeight => unitKind == EnemyUnitKind.Armor ? 1.1f : Mathf.Lerp(1.05f, 0.5f, duck);
        private bool Smart => unitKind == EnemyUnitKind.Infantry && faction == CombatFaction.Enemy && canMove;

        public void Suppress(float seconds)
        {
            if (suppressedTimer <= 0f) Combat1972Tactics.Stats.Suppressions++;
            suppressedTimer = Mathf.Max(suppressedTimer, seconds);
        }

        public CombatUnit1972 Configure(
            CombatFaction unitFaction,
            EnemyUnitKind kind,
            string title,
            float hp,
            float speed,
            float engageDist,
            float fireDist,
            float fireRateSec,
            float shotDamage,
            float barHeight,
            bool allowMove)
        {
            faction = unitFaction;
            unitKind = kind;
            displayName = title;
            maxHealth = Mathf.Max(10f, hp);
            CurrentHealth = maxHealth;
            DisplayedDrainRatio = 1f;
            moveSpeed = speed;
            engageRange = engageDist;
            preferredFireRange = fireDist;
            fireInterval = fireRateSec;
            damagePerShot = shotDamage;
            healthBarHeight = barHeight;
            canMove = allowMove;
            spawnPosition = transform.position;
            groundY = transform.position.y;
            TacticalGoal = transform.position;
            grenadeCooldown = Random.Range(8f, 19f);
            if (faction == CombatFaction.Enemy && kind == EnemyUnitKind.Infantry && allowMove) flanker = (flankerCounter++ % 3) == 1;
            return this;
        }

        public CombatUnit1972 SetReinforcementOrigin(Vector3 rearOrigin)
        {
            reinforcementOrigin = rearOrigin;
            hasCustomReinforcementOrigin = true;
            return this;
        }

        public CombatUnit1972 SetAssaultWaypoint(Vector3 waypoint)
        {
            assaultWaypoint = waypoint;
            hasAssaultWaypoint = true;
            return this;
        }

        public CombatUnit1972 ConfigureAsPlayerSquadmate(Vector3 localFormationOffset)
        {
            escortPlayer = true;
            escortLocalOffset = localFormationOffset;
            canMove = true;
            return this;
        }

        private void Awake()
        {
            CurrentHealth = maxHealth;
            DisplayedDrainRatio = 1f;
            spawnPosition = transform.position;
            fireCooldown = Random.Range(0.4f, 1.5f);
            grenadeCooldown = Random.Range(8f, 19f);
            groundY = transform.position.y;
            TacticalGoal = transform.position;
            mpb = new MaterialPropertyBlock();
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private void OnEnable()
        {
            if (!ActiveUnits.Contains(this)) ActiveUnits.Add(this);
        }

        private void OnDisable()
        {
            ActiveUnits.Remove(this);
        }

        public void TakeDamage(float amount, bool fromPlayer = false)
        {
            if (IsDead || amount <= 0f) return;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            RecentHitTimer = 2.8f;
            hitFlashTimer = 0.14f;
            SetVisualTint(new Color(1.42f, 0.72f, 0.62f, 1f));

            if (fromPlayer && faction == CombatFaction.Enemy)
            {
                BattlefieldCombat1972.RegisterPlayerHit(CurrentHealth <= 0f);
            }

            if (CurrentHealth <= 0f)
            {
                BeginFallAndDeath(fromPlayer);
            }
        }

        private void BeginFallAndDeath(bool fromPlayer)
        {
            IsDead = true;
            burstShotsRemaining = 0;
            corpseHidden = false;
            fallProgress = 0f;

            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            if (legacyAnim == null) legacyAnim = GetComponentInChildren<Animation>(true);
            if (legacyAnim != null) legacyAnim.Stop();
            currentAnimClip = "";

            if (unitKind == EnemyUnitKind.Infantry)
            {
                respawnTimer = faction == CombatFaction.Ally ? 14.5f : 15.5f;
                uprightRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                float pitchDir = Random.value > 0.42f ? 87f : -85f;
                float sideRoll = Random.Range(-24f, 24f);
                fallenRot = uprightRot * Quaternion.Euler(pitchDir, 0f, sideRoll);
                fallenGroundPos = new Vector3(transform.position.x, groundY + 0.12f, transform.position.z);

                BattlefieldCombat1972.SpawnImpactBurst(
                    transform.position + Vector3.up * 0.95f,
                    new Color(0.88f, 0.50f, 0.22f, 0.88f),
                    0.78f);

                if (faction == CombatFaction.Enemy && fromPlayer)
                {
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice($"Đã hạ gục {displayName}!");
                }
                else if (faction == CombatFaction.Ally)
                {
                    var pc = Combat1972Tactics.Player;
                    if (pc != null && Vector3.Distance(pc.transform.position, transform.position) <= 34f &&
                        Time.time - lastAllySacrificeNoticeTime > 6.5f)
                    {
                        lastAllySacrificeNoticeTime = Time.time;
                        MobileCombatSkillHUD.Instance?.ShowSubtleNotice(
                            $"Đồng chí {displayName} đã anh dũng ngã xuống! Lực lượng tiếp viện đang cơ động lên chốt!");
                    }
                }
            }
            else
            {
                respawnTimer = 38f;
                BattlefieldCombat1972.SpawnExplosionEffect(transform.position + Vector3.up * 1.2f, 3.6f);
                BattlefieldCombat1972.PlayExplosionSfx(transform.position, heavyBomb: false);
                SetVisualTint(new Color(0.24f, 0.22f, 0.21f, 1f));
                if (fromPlayer)
                {
                    MobileCombatSkillHUD.Instance?.ShowSubtleNotice($"Đã bắn cháy {displayName}!");
                }
            }
        }

        private void RespawnAsReinforcement()
        {
            IsDead = false;
            corpseHidden = false;
            fallProgress = 0f;
            CurrentHealth = maxHealth;
            DisplayedDrainRatio = 1f;
            RecentHitTimer = 0f;
            duck = 0f;
            suppressedTimer = 0f;
            lastArmorWarningTime = -99f;
            reachedReported = false;
            tactic = Tactic.Advance;

            if (unitKind == EnemyUnitKind.Infantry)
            {
                Vector3 entryPos = hasCustomReinforcementOrigin ? reinforcementOrigin : spawnPosition;
                if (escortPlayer)
                {
                    var pc = Combat1972Tactics.Player;
                    if (pc != null)
                    {
                        entryPos = pc.transform.position - pc.transform.forward * 8.5f + new Vector3(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
                        entryPos.y = pc.transform.position.y;
                    }
                }
                else
                {
                    entryPos += new Vector3(Random.Range(-1.8f, 1.8f), 0f, Random.Range(-1.8f, 1.8f));
                }
                // Độ lệch ngẫu nhiên có thể rơi vào lan can/tường (lính mọc ra kẹt trong vật cản): thử vài chỗ khác, cuối cùng về điểm gốc.
                if (!Combat1972Tactics.Free(entryPos))
                {
                    Vector3 basePos = hasCustomReinforcementOrigin ? reinforcementOrigin : spawnPosition;
                    if (escortPlayer && Combat1972Tactics.Player != null) basePos = entryPos;
                    bool found = false;
                    for (int k = 0; k < 12 && !found; k++)
                    {
                        Vector3 cand = basePos + new Vector3(Random.Range(-2.4f, 2.4f), 0f, Random.Range(-2.4f, 2.4f));
                        if (Combat1972Tactics.Free(cand)) { entryPos = cand; found = true; }
                    }
                    if (!found) entryPos = basePos;
                }
                transform.position = entryPos;
                groundY = entryPos.y;
                TacticalGoal = spawnPosition;
                transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
            else
            {
                transform.position = spawnPosition;
                TacticalGoal = spawnPosition;
            }

            var col = GetComponent<Collider>();
            if (col != null) col.enabled = true;
            SetRenderersVisible(true);
            SetVisualTint(Color.white);
            fireCooldown = Random.Range(0.4f, 1.2f);
            grenadeCooldown = Random.Range(8f, 18f);
        }

        private void Update()
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.CurrentEra != TimelineEra.War1972 ||
                GameManager.Instance.IsAct4MinimalHud ||
                GameManager.Instance.State != GameState.Playing ||
                RETURN72.UI.SalyGuideUI.IsOpen ||
                BattlefieldCombat1972.CombatGraceTimer > 0f)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (RecentHitTimer > 0f) RecentHitTimer -= dt;
            float targetRatio = HealthRatio;
            if (DisplayedDrainRatio > targetRatio)
            {
                if (RecentHitTimer < 2.58f)
                {
                    DisplayedDrainRatio = Mathf.MoveTowards(DisplayedDrainRatio, targetRatio, dt * 0.75f);
                }
            }
            else
            {
                DisplayedDrainRatio = targetRatio;
            }

            if (hitFlashTimer > 0f)
            {
                hitFlashTimer -= dt;
                if (hitFlashTimer <= 0f)
                {
                    SetVisualTint(IsDead ? new Color(0.45f, 0.42f, 0.39f, 1f) : Color.white);
                }
            }

            if (IsDead)
            {
                if (unitKind == EnemyUnitKind.Infantry && fallProgress < 1f)
                {
                    fallProgress = Mathf.Min(1f, fallProgress + dt * 2.55f);
                    float curve = fallProgress * fallProgress;
                    transform.rotation = Quaternion.Slerp(uprightRot, fallenRot, curve);
                    transform.position = Vector3.Lerp(transform.position, fallenGroundPos, dt * 6f);
                }

                respawnTimer -= dt;
                if (!corpseHidden && respawnTimer <= (faction == CombatFaction.Ally ? 6.0f : 7.0f) && unitKind == EnemyUnitKind.Infantry)
                {
                    corpseHidden = true;
                    SetRenderersVisible(false);
                }

                if (respawnTimer <= 0f)
                {
                    RespawnAsReinforcement();
                }
                return;
            }

            Vector3 targetPos;
            CombatUnit1972 targetUnit;
            PlayerSurvivalStats playerStatsTarget;
            bool hasTarget = FindNearestTarget(out targetPos, out targetUnit, out playerStatsTarget);

            if (!hasTarget)
            {
                UpdateOutOfCombatMovement(dt);
                return;
            }

            Vector3 flatDelta = targetPos - transform.position;
            flatDelta.y = 0f;
            float dist = flatDelta.magnitude;

            bool moving = false;
            if (Smart)
            {
                moving = RunTactics(targetPos, dist, playerStatsTarget != null);
            }
            else if (canMove && unitKind == EnemyUnitKind.Infantry)
            {
                if (escortPlayer)
                {
                    var pc = Combat1972Tactics.Player;
                    if (pc != null)
                    {
                        Vector3 anchor = pc.transform.position + pc.transform.TransformDirection(escortLocalOffset);
                        anchor.y = groundY;
                        Vector3 toAnchor = anchor - transform.position;
                        toAnchor.y = 0f;
                        if (toAnchor.magnitude > 3.2f)
                        {
                            moving = Combat1972Tactics.StepToward(transform, anchor, moveSpeed * 1.15f * dt);
                            groundY = pc.transform.position.y;
                        }
                    }
                }
                else if (dist > preferredFireRange && dist <= engageRange)
                {
                    moving = Combat1972Tactics.StepToward(transform, targetPos, moveSpeed * dt);
                }
                PlayUnitClip(moving ? "Walk" : "Idle", moving ? 1.12f : 1.0f);
            }
            else if (canMove && unitKind == EnemyUnitKind.Armor)
            {
                Vector3 armorGoal = targetPos;
                bool shouldAdvance = false;
                if (hasAssaultWaypoint)
                {
                    Vector3 toWp = assaultWaypoint - transform.position;
                    toWp.y = 0f;
                    if (toWp.magnitude > 2.2f && dist > preferredFireRange * 0.8f)
                    {
                        armorGoal = assaultWaypoint;
                        shouldAdvance = true;
                    }
                }
                else if (dist > preferredFireRange && dist <= engageRange)
                {
                    shouldAdvance = true;
                }

                if (shouldAdvance)
                {
                    moving = Combat1972Tactics.StepToward(transform, armorGoal, moveSpeed * dt);
                    MaybeTriggerArmorWarning();
                }
            }
            else
            {
                PlayUnitClip("Idle", 1.0f);
            }

            if (unitKind == EnemyUnitKind.Infantry)
            {
                if (!Smart)
                {
                    suppressedTimer -= dt;
                    duck = Mathf.MoveTowards(duck, IsSuppressed ? 1f : 0f, dt * 3f);
                }
                var tp = transform.position;
                transform.position = new Vector3(tp.x, groundY - duck * 0.38f, tp.z);
            }

            Vector3 faceDir = flatDelta;
            if (Smart && moving)
            {
                faceDir = TacticalGoal - transform.position;
                faceDir.y = 0f;
                if (faceDir.sqrMagnitude < 0.04f) faceDir = flatDelta;
            }
            if (faceDir.sqrMagnitude > 0.04f)
            {
                Quaternion lookRot = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                float turnSpeed = unitKind == EnemyUnitKind.Armor ? 1.8f : 6.5f;
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, dt * turnSpeed);
            }

            // Chiến sĩ hai bên chủ động ném lựu đạn 3D (luudan_1972.glb) ở cự ly trung-gần!
            if (unitKind == EnemyUnitKind.Infantry)
            {
                grenadeCooldown -= dt;
                if (grenadeCooldown <= 0f && dist >= 7.5f && dist <= 21f && duck < 0.45f)
                {
                    grenadeCooldown = Random.Range(14f, 25f);
                    Vector3 handPos = transform.position + Vector3.up * 1.48f + transform.forward * 0.38f;
                    Vector3 aimLand = targetPos + new Vector3(Random.Range(-1.4f, 1.4f), 0f, Random.Range(-1.4f, 1.4f));
                    BattlefieldCombat1972.Launch3DGrenade(handPos, aimLand, faction, fromPlayer: false);
                }
            }

            // Điểm xạ 2–3 viên AK-47 / M16 hoặc đại liên M48/M113
            fireCooldown -= dt;
            if (fireCooldown <= 0f && dist <= engageRange && duck < 0.5f && burstShotsRemaining <= 0)
            {
                Vector3 muzzleChk = transform.position + Vector3.up * (unitKind == EnemyUnitKind.Armor ? 1.55f : 1.32f) + transform.forward * (unitKind == EnemyUnitKind.Armor ? 2.1f : 0.45f);
                float targetHChk = targetUnit != null ? targetUnit.ExposedHeight + 0.15f : 1.15f;
                Vector3 aimChk = targetPos + Vector3.up * targetHChk;
                if (Smart && Combat1972Tactics.Blocked(muzzleChk, aimChk, 0.5f))
                {
                    Combat1972Tactics.Stats.ShotsHeldNoLos++;
                    fireCooldown = 0.6f;
                    if (reachedReported) thinkTimer = Mathf.Min(thinkTimer, 0.2f);
                    return;
                }

                burstShotsRemaining = unitKind == EnemyUnitKind.Armor ? 1 : Random.Range(2, 4);
                burstShotTimer = 0f;
                fireCooldown = fireInterval + Random.Range(-0.22f, 0.35f);
            }

            if (burstShotsRemaining > 0)
            {
                burstShotTimer -= dt;
                if (burstShotTimer <= 0f)
                {
                    burstShotsRemaining--;
                    burstShotTimer = 0.11f;
                    FireSingleWeaponRound(targetPos, targetUnit, playerStatsTarget, moving);
                }
            }
        }

        private void UpdateOutOfCombatMovement(float dt)
        {
            if (canMove && unitKind == EnemyUnitKind.Armor && hasAssaultWaypoint)
            {
                var pc = Combat1972Tactics.Player;
                if (pc != null && Vector3.Distance(pc.transform.position, transform.position) <= 78f)
                {
                    Vector3 toWp = assaultWaypoint - transform.position;
                    toWp.y = 0f;
                    if (toWp.magnitude > 2.2f)
                    {
                        Combat1972Tactics.StepToward(transform, assaultWaypoint, moveSpeed * dt);
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toWp.normalized, Vector3.up), dt * 2.2f);
                        MaybeTriggerArmorWarning();
                    }
                }
                return;
            }

            if (!canMove || unitKind != EnemyUnitKind.Infantry)
            {
                PlayUnitClip("Idle", 1.0f);
                return;
            }

            Vector3 goal = spawnPosition;
            if (escortPlayer)
            {
                var pc = Combat1972Tactics.Player;
                if (pc != null)
                {
                    goal = pc.transform.position + pc.transform.TransformDirection(escortLocalOffset);
                    groundY = pc.transform.position.y;
                }
            }

            Vector3 toGoal = goal - transform.position;
            toGoal.y = 0f;
            if (toGoal.magnitude > 1.35f)
            {
                Vector3 dir = toGoal.normalized;
                Combat1972Tactics.StepToward(transform, goal, moveSpeed * dt);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 6f);
                PlayUnitClip("Walk", 1.08f);
            }
            else
            {
                PlayUnitClip("Idle", 1.0f);
            }
        }

        private void FireSingleWeaponRound(Vector3 targetPos, CombatUnit1972 targetUnit, PlayerSurvivalStats playerStatsTarget, bool moving)
        {
            Vector3 muzzle = transform.position
                + Vector3.up * (unitKind == EnemyUnitKind.Armor ? 1.58f : 1.34f)
                + transform.forward * (unitKind == EnemyUnitKind.Armor ? 2.25f : 0.48f);

            float targetH = targetUnit != null ? targetUnit.ExposedHeight + 0.15f : 1.15f;
            Vector3 aimPoint = targetPos
                + Vector3.up * targetH
                + new Vector3(Random.Range(-0.34f, 0.34f), Random.Range(-0.18f, 0.24f), Random.Range(-0.34f, 0.34f));

            Color tracerCol = faction == CombatFaction.Enemy
                ? new Color(1.0f, 0.34f, 0.16f, 0.96f)
                : new Color(0.98f, 0.88f, 0.34f, 0.96f);

            BattlefieldCombat1972.SpawnMuzzleFlash(muzzle, tracerCol, unitKind == EnemyUnitKind.Armor ? 0.65f : 0.19f);
            BattlefieldCombat1972.SpawnTracer(muzzle, aimPoint, tracerCol, unitKind == EnemyUnitKind.Armor ? 0.10f : 0.036f);

            if (unitKind == EnemyUnitKind.Armor && faction == CombatFaction.Enemy)
            {
                MaybeTriggerArmorWarning();
                if (displayName != null && (displayName.Contains("Xe tăng") || displayName.Contains("M48")))
                {
                    BattlefieldCombat1972.SpawnImpactBurst(aimPoint, new Color(1.0f, 0.56f, 0.18f, 0.92f), 1.45f);
                    BattlefieldCombat1972.PlayExplosionSfx(aimPoint, heavyBomb: false);
                }
            }

            float hitChance = unitKind == EnemyUnitKind.Armor ? 0.48f : (faction == CombatFaction.Ally ? 0.44f : 0.36f);
            if (IsSuppressed) hitChance *= 0.45f;
            if (moving) hitChance *= 0.65f;
            if (targetUnit != null && targetUnit.InCover) hitChance *= 0.5f;

            if (faction == CombatFaction.Ally && Random.value < 0.5f)
            {
                Combat1972Tactics.NotifyShot(muzzle, aimPoint, CombatFaction.Enemy, 1.6f, 1.2f);
            }

            if (playerStatsTarget != null)
            {
                var pc = playerStatsTarget.GetComponent<PlayerController>();
                if (pc != null && pc.IsCrouching) hitChance *= 0.42f;
                if (Random.value <= hitChance)
                {
                    playerStatsTarget.TakeDamage(damagePerShot * 0.55f);
                }
            }
            else if (targetUnit != null && !targetUnit.IsDead && Random.value <= hitChance)
            {
                float perBulletDmg = unitKind == EnemyUnitKind.Armor ? damagePerShot : damagePerShot * 0.62f;
                targetUnit.TakeDamage(perBulletDmg);
                BattlefieldCombat1972.SpawnImpactBurst(aimPoint, new Color(1.0f, 0.72f, 0.32f, 0.85f), 0.24f);
            }
        }

        private bool RunTactics(Vector3 targetPos, float dist, bool targetIsPlayer)
        {
            float dt = Time.deltaTime;
            suppressedTimer -= dt; tacticTimer -= dt; thinkTimer -= dt; flankCooldown -= dt; peekTimer -= dt;

            if (tactic == Tactic.Retreat)
            {
                CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + 2.2f * dt);
                if (tacticTimer <= 0f || HealthRatio >= 0.68f) { tactic = Tactic.Cover; thinkTimer = 0f; }
            }
            else if (HealthRatio < 0.28f && tactic != Tactic.Retreat && Random.value < 0.35f)
            {
                tactic = Tactic.Retreat;
                tacticTimer = 6f;
                Combat1972Tactics.Stats.Retreats++;
                Vector3 awayDir = transform.position - targetPos; awayDir.y = 0f;
                Vector3 away = transform.position + awayDir.normalized * 7f; away.y = groundY;
                TacticalGoal = Combat1972Tactics.FindCover(this, away, targetPos, 6f, engageRange * 0.75f, engageRange * 1.3f, out goalIsCover);
                reachedReported = false;
                if (targetIsPlayer && Combat1972Tactics.AllyNearPlayer(30f))
                    Combat1972Tactics.Callout("Đồng đội hô: Nó lùi rồi! Dồn hỏa lực áp chế!");
            }

            if (thinkTimer <= 0f && tactic != Tactic.Retreat)
            {
                thinkTimer = Random.Range(0.8f, 1.4f);
                Think(targetPos, dist, targetIsPlayer);
            }

            Vector3 to = TacticalGoal - transform.position; to.y = 0f;
            bool atGoal = to.magnitude < 0.6f;
            bool moving = false;
            bool pinned = IsSuppressed && tactic != Tactic.Retreat;
            if (!atGoal && !pinned)
            {
                bool fast = tactic == Tactic.Flank || tactic == Tactic.Retreat;
                float sp = moveSpeed * (fast ? 1.35f : 1f);
                moving = Combat1972Tactics.StepToward(transform, TacticalGoal, sp * dt);
                if (!moving) { TacticalGoal = transform.position; thinkTimer = 0f; }
                PlayUnitClip(moving ? "Walk" : "Idle", fast ? 1.45f : 1.05f);
            }
            else PlayUnitClip("Idle", 1.0f);

            if (atGoal && !reachedReported)
            {
                reachedReported = true;
                if (goalIsCover) Combat1972Tactics.Stats.CoverReached++;
                if (tactic == Tactic.Flank) tactic = Tactic.Cover;
            }

            bool wantDuck;
            if (!atGoal) wantDuck = false;
            else if (pinned || tactic == Tactic.Retreat) wantDuck = goalIsCover;
            else if (goalIsCover)
            {
                if (peekTimer <= 0f) { peeking = !peeking; peekTimer = peeking ? Random.Range(1.6f, 2.8f) : Random.Range(1.0f, 1.8f); }
                wantDuck = !peeking;
            }
            else wantDuck = false;
            duck = Mathf.MoveTowards(duck, wantDuck ? 1f : 0f, dt * 3f);
            return moving;
        }

        private void Think(Vector3 targetPos, float dist, bool targetIsPlayer)
        {
            Vector3 pos = transform.position; pos.y = groundY;
            if (dist > engageRange)
            {
                tactic = Tactic.Advance;
                Vector3 g = Vector3.MoveTowards(pos, new Vector3(targetPos.x, groundY, targetPos.z), 6f);
                if (!Combat1972Tactics.Free(g)) g = pos;
                TacticalGoal = g; goalIsCover = false; reachedReported = false;
                return;
            }

            if (flanker && flankCooldown <= 0f && tactic != Tactic.Flank)
            {
                Vector3 fromT = pos - targetPos; fromT.y = 0f;
                float side = Random.value < 0.5f ? 1f : -1f;
                Vector3 around = targetPos + Quaternion.Euler(0f, 70f * side, 0f) * fromT.normalized * preferredFireRange;
                around.y = groundY;
                TacticalGoal = Combat1972Tactics.FindCover(this, around, targetPos, 5f, preferredFireRange * 0.6f, engageRange * 0.9f, out goalIsCover);
                tactic = Tactic.Flank;
                flankCooldown = Random.Range(14f, 20f);
                reachedReported = false;
                Combat1972Tactics.Stats.Flanks++;
                if (targetIsPlayer && Combat1972Tactics.AllyNearPlayer(30f))
                    Combat1972Tactics.Callout($"Đồng đội hô: Địch vòng sang {Combat1972Tactics.SideOf(TacticalGoal)}!");
                return;
            }
            if (tactic == Tactic.Flank && !reachedReported) return;

            Vector3 gl = TacticalGoal; gl.y = groundY;
            Vector3 fg = gl - targetPos; fg.y = 0f;
            bool valid = goalIsCover && fg.magnitude >= preferredFireRange * 0.6f && fg.magnitude <= engageRange * 0.95f
                         && Combat1972Tactics.Blocked(gl + Vector3.up * 0.7f, targetPos + Vector3.up * 0.75f, 0.6f);
            bool cannotSee = reachedReported && duck < 0.2f && Combat1972Tactics.Blocked(pos + Vector3.up * 1.5f, targetPos + Vector3.up * 1.3f, 0.6f);
            if (!valid || cannotSee)
            {
                Vector3 around = dist > engageRange * 0.85f ? Vector3.MoveTowards(pos, new Vector3(targetPos.x, groundY, targetPos.z), 5f) : pos;
                TacticalGoal = Combat1972Tactics.FindCover(this, around, targetPos, 7f, preferredFireRange * 0.7f, engageRange * 0.9f, out goalIsCover);
                tactic = Tactic.Cover;
                reachedReported = false;
            }
        }

        private void MaybeTriggerArmorWarning()
        {
            if (faction != CombatFaction.Enemy || unitKind != EnemyUnitKind.Armor) return;
            if (Time.time - lastArmorWarningTime < 18f) return;

            var pc = Combat1972Tactics.Player;
            if (pc == null) return;
            float distToPlayer = Vector3.Distance(pc.transform.position, transform.position);
            if (distToPlayer > 68f) return;

            lastArmorWarningTime = Time.time;
            BattlefieldCombat1972.TriggerArmorWarning(
                $"⚠ {displayName.ToUpperInvariant()} ĐANG TIẾN VÀO BẮN PHÁ — DÙNG LỰU ĐẠN [G] HOẶC B40!",
                4.4f);
        }

        private bool FindNearestTarget(out Vector3 targetPos, out CombatUnit1972 unitTarget, out PlayerSurvivalStats playerTarget)
        {
            targetPos = Vector3.zero;
            unitTarget = null;
            playerTarget = null;

            float bestScore = engageRange * engageRange;

            for (int i = 0; i < ActiveUnits.Count; i++)
            {
                var other = ActiveUnits[i];
                if (other == null || other == this || other.IsDead || other.faction == faction) continue;
                float dSq = (other.transform.position - transform.position).sqrMagnitude;
                if (dSq > engageRange * engageRange) continue;

                float weighted = dSq;
                if (faction == CombatFaction.Ally)
                {
                    var pcA = Combat1972Tactics.Player;
                    float bonus = 0f;
                    if (pcA != null && (other.transform.position - pcA.transform.position).sqrMagnitude < 18f * 18f) bonus += 8f;
                    if (other.tactic == Tactic.Flank) bonus += 6f;
                    float d = Mathf.Max(0.5f, Mathf.Sqrt(dSq) - bonus);
                    weighted = d * d;
                }
                else
                {
                    // Địch chạm trán ưu tiên bắn bộ binh quân ta trước rồi mới bắn Hải
                    weighted = dSq * 0.92f;
                }

                if (weighted < bestScore)
                {
                    bestScore = weighted;
                    targetPos = other.transform.position;
                    unitTarget = other;
                    playerTarget = null;
                }
            }

            if (faction == CombatFaction.Enemy)
            {
                var pc = Combat1972Tactics.Player;
                if (pc != null)
                {
                    float dSq = (pc.transform.position - transform.position).sqrMagnitude;
                    if (dSq < bestScore)
                    {
                        targetPos = pc.transform.position;
                        unitTarget = null;
                        playerTarget = pc.GetComponent<PlayerSurvivalStats>();
                    }
                }
            }

            return unitTarget != null || playerTarget != null;
        }

        private void PlayUnitClip(string clipName, float speed)
        {
            if (unitKind != EnemyUnitKind.Infantry) return;
            if (legacyAnim == null)
            {
                legacyAnim = GetComponentInChildren<Animation>(true);
                if (legacyAnim != null) legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;
            }
            if (legacyAnim == null || legacyAnim.GetClip(clipName) == null) return;
            var st = legacyAnim[clipName];
            if (st != null)
            {
                st.wrapMode = WrapMode.Loop;
                st.speed = speed;
            }
            if (currentAnimClip != clipName || !legacyAnim.isPlaying)
            {
                legacyAnim.CrossFade(clipName, 0.14f);
                currentAnimClip = clipName;
            }
        }

        private void SetRenderersVisible(bool visible)
        {
            if (cachedRenderers == null) return;
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                if (cachedRenderers[i] != null) cachedRenderers[i].enabled = visible;
            }
        }

        private void SetVisualTint(Color tint)
        {
            if (cachedRenderers == null || mpb == null) return;
            for (int i = 0; i < cachedRenderers.Length; i++)
            {
                var r = cachedRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", tint);
                mpb.SetColor("_Color", tint);
                r.SetPropertyBlock(mpb);
            }
        }
    }

    public class ThrownGrenade3D : MonoBehaviour
    {
        private Vector3 velocity;
        private float groundY;
        private float fuseRemaining;
        private CombatFaction ownerFaction;
        private bool thrownByPlayer;
        private bool hasBounced;
        private Transform warningRing;

        public void Initialize(Vector3 initialVelocity, float floorY, float fuseSec, CombatFaction faction, bool fromPlayer, Vector3 predictedLand)
        {
            velocity = initialVelocity;
            groundY = floorY;
            fuseRemaining = fuseSec;
            ownerFaction = faction;
            thrownByPlayer = fromPlayer;

            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "GrenadeDangerRing1972";
            var col = ringGo.GetComponent<Collider>();
            if (col != null) Destroy(col);
            ringGo.transform.position = new Vector3(predictedLand.x, floorY + 0.04f, predictedLand.z);
            ringGo.transform.localScale = new Vector3(2.2f, 0.015f, 2.2f);
            Color rCol = faction == CombatFaction.Enemy
                ? new Color(1.0f, 0.25f, 0.16f, 0.34f)
                : new Color(1.0f, 0.84f, 0.28f, 0.28f);
            var mr = ringGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_GrenadeRing1972", rCol);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            warningRing = ringGo.transform;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            fuseRemaining -= dt;
            velocity.y -= 15.5f * dt;
            transform.position += velocity * dt;
            transform.Rotate(340f * dt, 220f * dt, 180f * dt, Space.Self);

            if (transform.position.y <= groundY + 0.08f)
            {
                Vector3 p = transform.position;
                p.y = groundY + 0.08f;
                transform.position = p;
                if (!hasBounced)
                {
                    hasBounced = true;
                    velocity.y = Mathf.Abs(velocity.y) * 0.30f;
                    velocity.x *= 0.42f;
                    velocity.z *= 0.42f;
                }
                else
                {
                    velocity = Vector3.Lerp(velocity, Vector3.zero, dt * 8f);
                }
            }

            if (warningRing != null)
            {
                warningRing.position = new Vector3(transform.position.x, groundY + 0.04f, transform.position.z);
                float pulse = 1.8f + Mathf.Sin(Time.time * 18f) * 0.35f;
                warningRing.localScale = new Vector3(pulse, 0.015f, pulse);
            }

            if (fuseRemaining <= 0f) Detonate();
        }

        private void Detonate()
        {
            Vector3 blastPos = transform.position;
            if (warningRing != null) Destroy(warningRing.gameObject);

            BattlefieldCombat1972.SpawnExplosionEffect(blastPos, 3.2f);
            BattlefieldCombat1972.PlayExplosionSfx(blastPos, heavyBomb: false);
            BattlefieldCombat1972.ApplyAreaBlastDamage(
                blastPos,
                radius: 7.8f,
                maxDamage: thrownByPlayer ? 175f : 95f,
                sourceFaction: ownerFaction,
                fromPlayer: thrownByPlayer,
                isAerialBomb: false);

            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (warningRing != null) Destroy(warningRing.gameObject);
        }
    }

    public class AerialBomb3D : MonoBehaviour
    {
        private Vector3 velocity;
        private float groundY;
        private Transform impactRing;

        public void Initialize(Vector3 initialVelocity, float floorY, Vector3 predictedGroundHit)
        {
            velocity = initialVelocity;
            groundY = floorY;

            var ringGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringGo.name = "AirstrikeBombZone1972";
            var col = ringGo.GetComponent<Collider>();
            if (col != null) Destroy(col);
            ringGo.transform.position = new Vector3(predictedGroundHit.x, floorY + 0.05f, predictedGroundHit.z);
            ringGo.transform.localScale = new Vector3(8.5f, 0.018f, 8.5f);
            var mr = ringGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Return72MobileGraphics.CreateUnlitTransparentMaterial(
                "M_BombDangerZone1972",
                new Color(0.96f, 0.18f, 0.12f, 0.30f));
            mr.shadowCastingMode = ShadowCastingMode.Off;
            impactRing = ringGo.transform;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            velocity.y -= 16.5f * dt;
            transform.position += velocity * dt;

            if (velocity.sqrMagnitude > 0.2f)
            {
                transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
            }

            if (impactRing != null)
            {
                float hRatio = Mathf.Clamp01((transform.position.y - groundY) / 28f);
                float ringSize = Mathf.Lerp(10.8f, 5.2f, hRatio) + Mathf.Sin(Time.time * 16f) * 0.45f;
                impactRing.localScale = new Vector3(ringSize, 0.018f, ringSize);
            }

            if (transform.position.y <= groundY + 0.15f) DetonateBomb();
        }

        private void DetonateBomb()
        {
            Vector3 hitPos = new Vector3(transform.position.x, groundY + 0.12f, transform.position.z);
            if (impactRing != null) Destroy(impactRing.gameObject);

            BattlefieldCombat1972.SpawnExplosionEffect(hitPos, 5.8f);
            BattlefieldCombat1972.PlayExplosionSfx(hitPos, heavyBomb: true);
            War1972WorldHooks.NotifyBombImpactIfPresent(hitPos);

            BattlefieldCombat1972.ApplyAreaBlastDamage(
                hitPos,
                radius: 11.5f,
                maxDamage: 118f,
                sourceFaction: CombatFaction.Enemy,
                fromPlayer: false,
                isAerialBomb: true);

            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (impactRing != null) Destroy(impactRing.gameObject);
        }
    }

    internal static class War1972WorldHooks
    {
        public static void NotifyBombImpactIfPresent(Vector3 hitPos)
        {
            RETURN72.World.War1972BunkerShakeZone.NotifyShellImpact(hitPos);
        }
    }

    public class War1972AircraftPatrol : MonoBehaviour
    {
        private enum FlightPhase
        {
            Patrol = 0,
            Approach = 1,
            DiveBomb = 2,
            PullUp = 3
        }

        private Vector3 orbitCenter = new Vector3(0f, 26f, 48f);
        private float orbitRadius = 52f;
        private float orbitSpeed = 0.28f;
        private float angleRad;

        private FlightPhase phase = FlightPhase.Patrol;
        private float strafeTimer = 9f;
        private float bombingRunTimer = 11f;
        private int bombsLeftInStick;
        private int stickTotalBombs = 3;
        private float stickDropInterval;
        private Vector3 stickTargetBase;
        private Vector3 stickRunDirection = Vector3.forward;
        private Vector3 approachPoint;
        private Vector3 diveExitPoint;
        private float phaseTimer;

        private Transform propellerHub;
        private bool searchedPropeller;

        public void Configure(Vector3 center, float radius, float speed, float startAngleRad)
        {
            orbitCenter = center;
            orbitRadius = radius;
            orbitSpeed = speed;
            angleRad = startAngleRad;
            strafeTimer = Random.Range(6f, 12f);
            bombingRunTimer = Random.Range(7f, 15f);
        }

        private void Update()
        {
            if (GameManager.Instance == null ||
                GameManager.Instance.CurrentEra != TimelineEra.War1972 ||
                GameManager.Instance.State != GameState.Playing ||
                RETURN72.UI.SalyGuideUI.IsOpen)
            {
                return;
            }

            float dt = Time.deltaTime;

            if (!searchedPropeller)
            {
                searchedPropeller = true;
                var children = GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    if (children[i] != null && children[i].name.Contains("Propeller"))
                    {
                        propellerHub = children[i];
                        break;
                    }
                }
            }
            if (propellerHub != null)
            {
                propellerHub.Rotate(0f, 1650f * dt, 0f, Space.Self);
            }

            bool combatActive = !GameManager.Instance.IsAct4MinimalHud && BattlefieldCombat1972.CombatGraceTimer <= 0f;
            if (!combatActive && phase != FlightPhase.Patrol)
            {
                phase = FlightPhase.Patrol;
                bombsLeftInStick = 0;
            }

            if (phase == FlightPhase.Patrol)
            {
                angleRad += orbitSpeed * dt;
                Vector3 nextPos = orbitCenter + new Vector3(
                    Mathf.Cos(angleRad) * orbitRadius,
                    Mathf.Sin(angleRad * 2f) * 1.8f,
                    Mathf.Sin(angleRad) * orbitRadius);

                Vector3 tangent = nextPos - transform.position;
                transform.position = Vector3.MoveTowards(transform.position, nextPos, 32f * dt);
                if (tangent.sqrMagnitude > 0.0004f)
                {
                    float bank = orbitSpeed >= 0f ? -18f : 18f;
                    Quaternion targetRot = Quaternion.LookRotation(tangent.normalized, Vector3.up) * Quaternion.Euler(2f, 0f, bank);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 4.5f);
                }

                if (!combatActive) return;

                strafeTimer -= dt;
                if (strafeTimer <= 0f)
                {
                    strafeTimer = Random.Range(11f, 17f);
                    PerformWingCannonStrafe();
                }

                bombingRunTimer -= dt;
                if (bombingRunTimer <= 0f)
                {
                    bombingRunTimer = Random.Range(15f, 23f);
                    BeginApproachForDiveBomb();
                }
            }
            else if (phase == FlightPhase.Approach)
            {
                phaseTimer += dt;
                Vector3 toEntry = approachPoint - transform.position;
                float dist = toEntry.magnitude;
                Vector3 moveDir = dist > 0.1f ? toEntry / dist : stickRunDirection;
                transform.position += moveDir * (28f * dt);
                if (moveDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up) * Quaternion.Euler(4f, 0f, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 5.2f);
                }

                if (dist <= 6.5f || phaseTimer >= 3.2f)
                {
                    phase = FlightPhase.DiveBomb;
                    phaseTimer = 0f;
                    stickDropInterval = 0.22f;
                    PerformWingCannonStrafe(stickTargetBase + stickRunDirection * 4f);
                }
            }
            else if (phase == FlightPhase.DiveBomb)
            {
                phaseTimer += dt;
                Vector3 toExit = diveExitPoint - transform.position;
                float dist = toExit.magnitude;
                Vector3 moveDir = dist > 0.1f ? toExit / dist : stickRunDirection;
                transform.position += moveDir * (30f * dt);
                if (moveDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up) * Quaternion.Euler(14f, 0f, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 6.0f);
                }

                if (bombsLeftInStick > 0)
                {
                    stickDropInterval -= dt;
                    if (stickDropInterval <= 0f)
                    {
                        int idx = stickTotalBombs - bombsLeftInStick;
                        bombsLeftInStick--;
                        stickDropInterval = 0.28f;

                        Vector3 bombTarget = stickTargetBase + stickRunDirection * (idx * 6.5f);
                        bombTarget.y = 0.16f;
                        Vector3 wingPylonPos = transform.position + Vector3.down * 0.85f + transform.right * ((idx % 2 == 0) ? -1.8f : 1.8f);
                        BattlefieldCombat1972.Drop3DAerialBomb(wingPylonPos, bombTarget, moveDir * 24f);
                    }
                }

                if ((bombsLeftInStick <= 0 && dist <= 5.5f) || phaseTimer >= 3.4f)
                {
                    phase = FlightPhase.PullUp;
                    phaseTimer = 0f;
                }
            }
            else if (phase == FlightPhase.PullUp)
            {
                phaseTimer += dt;
                Vector3 climbGoal = new Vector3(
                    transform.position.x + stickRunDirection.x * 26f,
                    orbitCenter.y + 2f,
                    transform.position.z + stickRunDirection.z * 26f);
                Vector3 toClimb = climbGoal - transform.position;
                Vector3 moveDir = toClimb.sqrMagnitude > 0.1f ? toClimb.normalized : (stickRunDirection + Vector3.up * 0.45f).normalized;
                transform.position += moveDir * (26f * dt);
                Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up) * Quaternion.Euler(-14f, 0f, 0f);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 4.5f);

                if (transform.position.y >= orbitCenter.y - 1.5f || phaseTimer >= 2.2f)
                {
                    Vector3 rel = transform.position - orbitCenter;
                    angleRad = Mathf.Atan2(rel.z, rel.x);
                    phase = FlightPhase.Patrol;
                    phaseTimer = 0f;
                }
            }
        }

        private void PerformWingCannonStrafe(Vector3? explicitTarget = null)
        {
            Vector3 target = explicitTarget ?? PickBattlefieldTarget();
            Vector3 leftGun = transform.position - transform.right * 2.4f;
            Vector3 rightGun = transform.position + transform.right * 2.4f;
            Color strafeCol = new Color(1.0f, 0.46f, 0.18f, 0.92f);

            BattlefieldCombat1972.SpawnTracer(leftGun, target + new Vector3(-0.8f, 0.15f, 0f), strafeCol, 0.10f);
            BattlefieldCombat1972.SpawnTracer(rightGun, target + new Vector3(0.8f, 0.15f, 0.6f), strafeCol, 0.10f);
            BattlefieldCombat1972.SpawnImpactBurst(target + Vector3.up * 0.2f, new Color(1f, 0.52f, 0.18f, 0.9f), 1.6f);
        }

        private void BeginApproachForDiveBomb()
        {
            stickTotalBombs = Random.Range(2, 4);
            bombsLeftInStick = stickTotalBombs;
            stickTargetBase = PickBattlefieldTarget();

            Vector3 dirToTarget = stickTargetBase - transform.position;
            dirToTarget.y = 0f;
            if (dirToTarget.sqrMagnitude < 4f) dirToTarget = transform.forward;
            dirToTarget.y = 0f;
            stickRunDirection = dirToTarget.sqrMagnitude > 0.01f ? dirToTarget.normalized : Vector3.forward;

            // Bay vào điểm tiếp cận phía sau mục tiêu rồi bổ nhào sượt thấp ngay trên đầu mục tiêu
            float baseGroundY = stickTargetBase.y;
            approachPoint = stickTargetBase - stickRunDirection * 34f + Vector3.up * (baseGroundY + 23f);
            diveExitPoint = stickTargetBase + stickRunDirection * 24f + Vector3.up * (baseGroundY + 12.5f);

            phase = FlightPhase.Approach;
            phaseTimer = 0f;
            BattlefieldCombat1972.TriggerAirstrikeWarning(5.2f);
        }

        private Vector3 PickBattlefieldTarget()
        {
            var pc = Combat1972Tactics.Player;
            if (pc != null && Random.value < 0.68f)
            {
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(4.5f, 13.5f);
                return new Vector3(pc.transform.position.x + offset.x, pc.transform.position.y, pc.transform.position.z + offset.y);
            }

            for (int tries = 0; tries < 6; tries++)
            {
                if (CombatUnit1972.ActiveUnits.Count == 0) break;
                var u = CombatUnit1972.ActiveUnits[Random.Range(0, CombatUnit1972.ActiveUnits.Count)];
                if (u != null && !u.IsDead && u.Faction == CombatFaction.Ally)
                {
                    return u.transform.position + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                }
            }
            return new Vector3(Random.Range(-24f, 34f), 0.16f, Random.Range(16f, 58f));
        }
    }

    public static class BattlefieldCombat1972
    {
        public static float CombatGraceTimer { get; set; }
        public static float AirstrikeWarningTimer { get; private set; }
        public static float ArmorWarningTimer { get; private set; }
        public static string ArmorWarningText { get; private set; } = "";
        public static float HitMarkerTimer { get; private set; }
        public static bool HitMarkerWasKill { get; private set; }

        public static void TickTimers(float dt)
        {
            if (AirstrikeWarningTimer > 0f) AirstrikeWarningTimer = Mathf.Max(0f, AirstrikeWarningTimer - dt);
            if (ArmorWarningTimer > 0f) ArmorWarningTimer = Mathf.Max(0f, ArmorWarningTimer - dt);
            if (HitMarkerTimer > 0f) HitMarkerTimer = Mathf.Max(0f, HitMarkerTimer - dt);
        }

        public static void TriggerAirstrikeWarning(float duration)
        {
            AirstrikeWarningTimer = Mathf.Max(AirstrikeWarningTimer, duration);
        }

        public static void TriggerArmorWarning(string text, float duration)
        {
            if (string.IsNullOrEmpty(text)) return;
            ArmorWarningText = text;
            ArmorWarningTimer = Mathf.Max(ArmorWarningTimer, duration);
        }

        public static void RegisterPlayerHit(bool killed)
        {
            HitMarkerTimer = killed ? 0.34f : 0.18f;
            HitMarkerWasKill = killed;
        }

        public static void GetLiveForceCounts(out int alliesAlive, out int enemiesAlive)
        {
            alliesAlive = 0;
            enemiesAlive = 0;
            for (int i = 0; i < CombatUnit1972.ActiveUnits.Count; i++)
            {
                var u = CombatUnit1972.ActiveUnits[i];
                if (u == null || u.IsDead) continue;
                if (u.Faction == CombatFaction.Ally) alliesAlive++;
                else enemiesAlive++;
            }
        }

        public static void FirePlayerRifle(Transform playerTransform, Camera cam)
        {
            if (playerTransform == null) return;
            var stats = playerTransform.GetComponent<PlayerSurvivalStats>();
            if (stats == null || !stats.TryConsumeRifleRound())
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Hết đạn! Tiến gần hòm đạn hoặc đồng đội để tiếp tế.");
                return;
            }

            Vector3 muzzle = playerTransform.position + Vector3.up * 1.38f + playerTransform.forward * 0.45f;
            Vector3 aimDir = cam != null ? cam.transform.forward : playerTransform.forward;
            aimDir.y = Mathf.Clamp(aimDir.y, -0.28f, 0.35f);
            if (aimDir.sqrMagnitude < 0.01f) aimDir = playerTransform.forward;
            aimDir.Normalize();

            var pose = playerTransform.GetComponent<PlayerWeaponPose>();
            if (pose != null && pose.IsBound)
            {
                pose.OnRifleFired(aimDir);
                if (pose.TryGetMuzzle(aimDir, out Vector3 m)) muzzle = m;
            }

            SpawnMuzzleFlash(muzzle, new Color(1.0f, 0.84f, 0.36f, 0.96f), 0.24f);
            PlayRifleSfx(muzzle, 0.42f);

            int marksmanLv = SaveService.Instance?.Data != null ? SaveService.Instance.Data.skillMarksmanLevel : 0;
            float dmgMul = 1f + 0.25f * marksmanLv;

            CombatUnit1972 autoTarget = FindAimAssistEnemy(muzzle, aimDir, 44f, 0.85f, requireLos: true);
            Vector3 hitPoint = muzzle + aimDir * 45f;
            if (autoTarget != null)
            {
                Vector3 targetCenter = autoTarget.transform.position + Vector3.up * autoTarget.ExposedHeight;
                hitPoint = targetCenter;
                float dmg = (autoTarget.UnitKind == EnemyUnitKind.Armor ? 18f : 36f) * dmgMul;
                autoTarget.TakeDamage(dmg, fromPlayer: true);
                SpawnImpactBurst(hitPoint, new Color(1.0f, 0.72f, 0.28f, 0.95f), 0.44f);
            }
            else if (Physics.Raycast(muzzle, aimDir, out RaycastHit hit, 48f))
            {
                hitPoint = hit.point;
                var enemy = hit.collider.GetComponentInParent<CombatUnit1972>();
                if (enemy != null && enemy.Faction == CombatFaction.Enemy && !enemy.IsDead)
                {
                    float dmg = (enemy.UnitKind == EnemyUnitKind.Armor ? 18f : 36f) * dmgMul;
                    enemy.TakeDamage(dmg, fromPlayer: true);
                }
                SpawnImpactBurst(hitPoint, new Color(0.95f, 0.80f, 0.48f, 0.85f), 0.30f);
            }

            SpawnTracer(muzzle, hitPoint, new Color(1.0f, 0.90f, 0.42f, 0.98f), 0.042f);
            Combat1972Tactics.NotifyShot(muzzle, muzzle + aimDir * 40f, CombatFaction.Enemy, 2.6f);
        }

        public static void ThrowPlayerGrenade(Transform playerTransform, Camera cam)
        {
            if (playerTransform == null) return;
            var stats = playerTransform.GetComponent<PlayerSurvivalStats>();
            if (stats == null || !stats.TryConsumeGrenade())
            {
                MobileCombatSkillHUD.Instance?.ShowSubtleNotice("Đã hết lựu đạn! Ghé hòm đạn / tổ hỏa lực B40 để nhận thêm.");
                return;
            }

            Vector3 throwDir = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : playerTransform.forward;
            if (throwDir.sqrMagnitude < 0.01f) throwDir = playerTransform.forward;

            Vector3 landTarget = playerTransform.position + throwDir * 12.5f;
            landTarget.y = playerTransform.position.y;

            CombatUnit1972 nearest = FindAimAssistEnemy(playerTransform.position + Vector3.up, throwDir, 20f, 0.72f);
            if (nearest != null) landTarget = nearest.transform.position;

            Vector3 handPos = playerTransform.position + Vector3.up * 1.48f + throwDir * 0.42f;
            Launch3DGrenade(handPos, landTarget, CombatFaction.Ally, fromPlayer: true);
        }

        /// <summary>Lựu đạn của người chơi nổ tại điểm rơi (hỗ trợ chế độ ngắm đường bay của PlayerWeaponPose).</summary>
        public static int ExplodePlayerGrenadeAt(Vector3 blastCenter, Transform playerTransform)
        {
            SpawnExplosionEffect(blastCenter, 3.4f);
            PlayExplosionSfx(blastCenter, heavyBomb: false);

            var stats = playerTransform != null ? playerTransform.GetComponent<PlayerSurvivalStats>() : null;
            if (stats != null)
            {
                float dPlayer = Vector3.Distance(playerTransform.position, blastCenter);
                stats.TriggerSolemnShock(dPlayer < 6f ? 0.6f : 0.35f);
            }
            Combat1972Tactics.NotifyShot(blastCenter + Vector3.up, blastCenter + Vector3.up * 1.1f, CombatFaction.Enemy, PlayerWeaponPose.GrenadeBlastRadius + 3f, 3f);

            int hits = 0;
            var snapshot = new List<CombatUnit1972>(CombatUnit1972.ActiveUnits);
            for (int i = 0; i < snapshot.Count; i++)
            {
                var u = snapshot[i];
                if (u == null || u.IsDead || u.Faction != CombatFaction.Enemy) continue;
                float d = Vector3.Distance(u.transform.position, blastCenter);
                if (d <= PlayerWeaponPose.GrenadeBlastRadius)
                {
                    bool shielded = Combat1972Tactics.Blocked(blastCenter + Vector3.up * 0.5f, u.transform.position + Vector3.up * 0.9f, 0.4f);
                    u.TakeDamage(shielded ? 55f : 175f, fromPlayer: true);
                    hits++;
                }
            }
            return hits;
        }

        public static async void Launch3DGrenade(Vector3 startPos, Vector3 targetPos, CombatFaction faction, bool fromPlayer)
        {
            var go = new GameObject(fromPlayer ? "PlayerGrenade3D_1972" : $"SquadGrenade3D_{faction}");
            go.transform.position = startPos;

            float flightT = 0.95f;
            float g = 15.5f;
            Vector3 delta = targetPos - startPos;
            Vector3 v0 = new Vector3(
                delta.x / flightT,
                (delta.y + 0.5f * g * flightT * flightT) / flightT,
                delta.z / flightT);

            var gren = go.AddComponent<ThrownGrenade3D>();
            gren.Initialize(v0, targetPos.y, fuseSec: 1.38f, faction: faction, fromPlayer: fromPlayer, predictedLand: targetPos);

            string glbPath = Return72ModelPaths.Resolve("luudan_1972.glb");
            if (Return72ModelPaths.Exists(glbPath))
            {
                var visual = new GameObject("Mesh_LuuDan1972");
                visual.transform.SetParent(go.transform, false);
                bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(glbPath, visual.transform);
                if (ok && visual != null)
                {
                    ScaleVisualToMaxDim(visual.transform, 0.22f);
                    return;
                }
            }

            if (go != null)
            {
                var fb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fb.transform.SetParent(go.transform, false);
                fb.transform.localScale = new Vector3(0.14f, 0.18f, 0.14f);
                if (fb.GetComponent<Collider>() != null) Object.Destroy(fb.GetComponent<Collider>());
                fb.GetComponent<MeshRenderer>().sharedMaterial =
                    Return72MobileGraphics.CreateLitMaterial("M_GrenadeFallback", new Color(0.22f, 0.28f, 0.17f, 1f), 0.3f);
            }
        }

        public static async void Drop3DAerialBomb(Vector3 releasePos, Vector3 targetGroundPos, Vector3 planeVelocity)
        {
            var go = new GameObject("AircraftBomb3D_Mk82");
            go.transform.position = releasePos;

            float floorY = targetGroundPos.y;
            float h = Mathf.Max(4f, releasePos.y - floorY);
            float g = 16.5f;
            float vy0 = -3.2f;
            // Giải phương trình 0.5*g*t^2 + (-vy0)*t - h = 0 để bom rơi trúng tâm vòng đỏ
            float disc = vy0 * vy0 + 2f * g * h;
            float tFall = Mathf.Max(0.35f, (vy0 + Mathf.Sqrt(disc)) / g);

            Vector3 horizDelta = targetGroundPos - releasePos;
            horizDelta.y = 0f;
            Vector3 v0 = new Vector3(horizDelta.x / tFall, vy0, horizDelta.z / tFall);
            if (v0.sqrMagnitude < 1f) v0 = planeVelocity * 0.5f + Vector3.down * 4f;

            var bomb = go.AddComponent<AerialBomb3D>();
            bomb.Initialize(v0, floorY, targetGroundPos);

            // Đèn/đuôi lửa nhỏ giúp người chơi nhìn rõ quả bom đang lao xuống từ máy bay
            var tailGlow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            tailGlow.name = "BombTailGlow";
            tailGlow.transform.SetParent(go.transform, false);
            tailGlow.transform.localPosition = new Vector3(0f, 0f, -0.55f);
            tailGlow.transform.localScale = new Vector3(0.36f, 0.36f, 0.65f);
            if (tailGlow.GetComponent<Collider>() != null) Object.Destroy(tailGlow.GetComponent<Collider>());
            tailGlow.GetComponent<MeshRenderer>().sharedMaterial =
                Return72MobileGraphics.CreateUnlitMaterial("M_BombTailGlow", new Color(1.0f, 0.45f, 0.14f, 1f));

            string glbPath = Return72ModelPaths.Resolve("dan.glb");
            if (Return72ModelPaths.Exists(glbPath))
            {
                var visual = new GameObject("Mesh_BombMk82");
                visual.transform.SetParent(go.transform, false);
                bool ok = await Return72RuntimeGltfCache.InstantiateIntoAsync(glbPath, visual.transform);
                if (ok && visual != null)
                {
                    ScaleVisualToMaxDim(visual.transform, 1.55f);
                    return;
                }
            }

            if (go != null)
            {
                var fb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fb.transform.SetParent(go.transform, false);
                fb.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                fb.transform.localScale = new Vector3(0.38f, 0.78f, 0.38f);
                if (fb.GetComponent<Collider>() != null) Object.Destroy(fb.GetComponent<Collider>());
            }
        }

        private static void ScaleVisualToMaxDim(Transform holder, float targetDim)
        {
            var renderers = holder.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float maxD = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (maxD > 0.005f) holder.localScale = Vector3.one * (targetDim / maxD);
        }

        public static void ApplyAreaBlastDamage(
            Vector3 blastCenter,
            float radius,
            float maxDamage,
            CombatFaction sourceFaction,
            bool fromPlayer,
            bool isAerialBomb)
        {
            Combat1972Tactics.NotifyShot(blastCenter + Vector3.up, blastCenter + Vector3.up * 1.1f, CombatFaction.Enemy, radius + 3f, 2.5f);

            var snapshot = new List<CombatUnit1972>(CombatUnit1972.ActiveUnits);
            for (int i = 0; i < snapshot.Count; i++)
            {
                var u = snapshot[i];
                if (u == null || u.IsDead) continue;
                if (!isAerialBomb && u.Faction == sourceFaction) continue;

                float d = Vector3.Distance(u.transform.position, blastCenter);
                if (d > radius) continue;

                bool shielded = Combat1972Tactics.Blocked(blastCenter + Vector3.up * 0.5f, u.transform.position + Vector3.up * 0.9f, 0.4f);
                float falloff = Mathf.Clamp01(1f - (d / radius) * 0.78f);
                float dmg = maxDamage * falloff * (shielded ? 0.38f : 1f);
                if (isAerialBomb && u.Faction == CombatFaction.Enemy) dmg *= 0.25f;
                u.TakeDamage(dmg, fromPlayer: fromPlayer);
            }

            var pc = Combat1972Tactics.Player;
            if (pc != null)
            {
                var pStats = pc.GetComponent<PlayerSurvivalStats>();
                float pDist = Vector3.Distance(pc.transform.position, blastCenter);
                if (pStats != null)
                {
                    if (pDist <= radius * 2.2f)
                    {
                        float shake = Mathf.Clamp01((1f - pDist / (radius * 2.2f)) * (isAerialBomb ? 0.92f : 0.55f));
                        pStats.TriggerSolemnShock(shake);
                    }
                    if (sourceFaction == CombatFaction.Enemy && pDist <= radius)
                    {
                        bool playerShielded = Combat1972Tactics.Blocked(blastCenter + Vector3.up * 0.5f, pc.transform.position + Vector3.up * 0.9f, 0.4f);
                        float falloff = Mathf.Clamp01(1f - pDist / radius);
                        float rawPlayerDmg = (isAerialBomb ? 44f : 28f) * falloff;
                        if (pc.IsCrouching) rawPlayerDmg *= 0.32f;
                        if (playerShielded) rawPlayerDmg *= 0.35f;
                        pStats.TakeDamage(rawPlayerDmg);
                    }
                }
            }
        }

        private static CombatUnit1972 FindAimAssistEnemy(Vector3 origin, Vector3 dir, float maxDist, float minDot, bool requireLos = false)
        {
            CombatUnit1972 best = null;
            float bestScore = -1f;
            for (int i = 0; i < CombatUnit1972.ActiveUnits.Count; i++)
            {
                var u = CombatUnit1972.ActiveUnits[i];
                if (u == null || u.IsDead || u.Faction != CombatFaction.Enemy) continue;
                Vector3 aimAt = u.transform.position + Vector3.up * u.ExposedHeight;
                Vector3 toEnemy = aimAt - origin;
                float dist = toEnemy.magnitude;
                if (dist > maxDist || dist < 0.5f) continue;
                float dot = Vector3.Dot(dir, toEnemy / dist);
                float score = dot - (dist / maxDist) * 0.14f;
                if (dot >= minDot && score > bestScore)
                {
                    if (requireLos && Combat1972Tactics.Blocked(origin, aimAt, 0.5f)) continue;
                    bestScore = score;
                    best = u;
                }
            }
            return best;
        }

        public static void SpawnMuzzleFlash(Vector3 pos, Color color, float scale)
        {
            var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sp.name = "MuzzleFlash1972";
            sp.transform.position = pos;
            sp.transform.localScale = Vector3.one * scale;
            var col = sp.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            sp.GetComponent<MeshRenderer>().sharedMaterial =
                Return72MobileGraphics.CreateUnlitTransparentMaterial("M_MuzzleFlash1972", color);
            Object.Destroy(sp, 0.055f);
        }

        public static void SpawnExplosionEffect(Vector3 pos, float scale)
        {
            var root = new GameObject("CinematicExplosion1972");
            root.transform.position = pos;
            root.AddComponent<AnimatedExplosion1972FX>().Initialize(scale);

            int sparks = scale > 4f ? 12 : 7;
            for (int i = 0; i < sparks; i++)
            {
                Vector3 dir = (Random.onUnitSphere + Vector3.up * 0.9f).normalized;
                SpawnTracer(pos + Vector3.up * 0.25f, pos + dir * (scale * Random.Range(0.95f, 1.75f)),
                    new Color(1.6f, 0.95f, 0.32f, 0.95f), 0.06f);
            }
        }

        public static void SpawnTracer(Vector3 start, Vector3 end, Color color, float width)
        {
            var go = new GameObject("Tracer1972");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = width;
            lr.endWidth = width * 0.45f;
            lr.material = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_Tracer1972", color);
            lr.startColor = color;
            lr.endColor = new Color(color.r, color.g, color.b, 0.15f);
            Object.Destroy(go, 0.09f);
        }

        private static AudioClip cachedRifleShotClip;
        private static AudioClip cachedGrenadeBoomClip;
        private static AudioClip cachedBombBoomClip;
        private static float lastSfxTime;

        public static void PlayRifleSfx(Vector3 pos, float volume = 0.35f)
        {
            if (Time.unscaledTime - lastSfxTime < 0.045f) return;
            lastSfxTime = Time.unscaledTime;
            if (cachedRifleShotClip == null)
            {
                const int sr = 22050;
                int len = Mathf.RoundToInt(sr * 0.16f);
                var data = new float[len];
                var rng = new System.Random(197201);
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp = lp * 0.62f + noise * 0.38f;
                    float punch = Mathf.Sin(2f * Mathf.PI * (185f - t * 650f) * t) * Mathf.Exp(-t * 36f);
                    float crack = lp * Mathf.Exp(-t * 24f);
                    data[i] = Mathf.Clamp(punch * 0.55f + crack * 0.75f, -1f, 1f);
                }
                cachedRifleShotClip = AudioClip.Create("R72_AK47_Shot", len, 1, sr, false);
                cachedRifleShotClip.SetData(data, 0);
            }
            float sfxVol = GameManager.Instance != null ? GameManager.Instance.SfxVolume : 0.85f;
            AudioSource.PlayClipAtPoint(cachedRifleShotClip, pos, volume * sfxVol);
        }

        public static void PlayExplosionSfx(Vector3 pos, bool heavyBomb)
        {
            const int sr = 22050;
            if (heavyBomb && cachedBombBoomClip == null)
            {
                int len = Mathf.RoundToInt(sr * 1.45f);
                var data = new float[len];
                var rng = new System.Random(197282);
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp = lp * 0.90f + noise * 0.10f;
                    float sub = Mathf.Sin(2f * Mathf.PI * (64f - t * 22f) * t) * Mathf.Exp(-t * 3.2f);
                    float rumble = lp * Mathf.Exp(-t * 2.4f) * 1.55f;
                    data[i] = Mathf.Clamp(sub * 0.65f + rumble * 0.75f, -1f, 1f);
                }
                cachedBombBoomClip = AudioClip.Create("R72_Mk82_BombBoom", len, 1, sr, false);
                cachedBombBoomClip.SetData(data, 0);
            }
            else if (!heavyBomb && cachedGrenadeBoomClip == null)
            {
                int len = Mathf.RoundToInt(sr * 0.85f);
                var data = new float[len];
                var rng = new System.Random(197251);
                float lp = 0f;
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp = lp * 0.82f + noise * 0.18f;
                    float thump = Mathf.Sin(2f * Mathf.PI * (96f - t * 48f) * t) * Mathf.Exp(-t * 6.0f);
                    float crack = lp * Mathf.Exp(-t * 4.4f) * 1.35f;
                    data[i] = Mathf.Clamp(thump * 0.55f + crack * 0.72f, -1f, 1f);
                }
                cachedGrenadeBoomClip = AudioClip.Create("R72_GrenadeBoom", len, 1, sr, false);
                cachedGrenadeBoomClip.SetData(data, 0);
            }

            float sfxVol = GameManager.Instance != null ? GameManager.Instance.SfxVolume : 0.85f;
            AudioClip clip = heavyBomb ? cachedBombBoomClip : cachedGrenadeBoomClip;
            if (clip != null)
            {
                AudioSource.PlayClipAtPoint(clip, pos, (heavyBomb ? 0.92f : 0.74f) * sfxVol);
            }
        }

        public static void SpawnImpactBurst(Vector3 pos, Color color, float scale)
        {
            var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sp.name = "ImpactBurst1972";
            sp.transform.position = pos;
            sp.transform.localScale = Vector3.one * scale;
            var col = sp.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            sp.GetComponent<MeshRenderer>().sharedMaterial =
                Return72MobileGraphics.CreateUnlitTransparentMaterial("M_Burst1972", color);
            Object.Destroy(sp, 0.18f);
        }
    }

    /// <summary>
    /// Hiệu ứng nổ 3D đa lớp chân thực (chớp sáng PointLight chiếu thật lên tường/nhân vật + cụm quầng lửa cam đỏ mềm + khói đen cuộn bốc lên + tia lửa văng)
    /// dùng texture đám mây mềm hướng về camera thay cho khối cầu sắc cạnh.
    /// </summary>
    public class AnimatedExplosion1972FX : MonoBehaviour
    {
        private static Texture2D cachedSoftCloudTex;
        private static Texture2D cachedSoftGlowTex;

        private float baseScale = 3f;
        private float elapsed;
        private const float Duration = 1.55f;

        private Light blastLight;
        private Transform hotFlashQuad;
        private Material hotFlashMat;

        private readonly List<Transform> fireQuads = new List<Transform>();
        private readonly List<Vector3> fireVel = new List<Vector3>();
        private readonly List<float> fireSpin = new List<float>();
        private Material fireMat;

        private readonly List<Transform> smokeQuads = new List<Transform>();
        private readonly List<Vector3> smokeVel = new List<Vector3>();
        private readonly List<float> smokeSpin = new List<float>();
        private Material smokeMat;

        private readonly List<Transform> sparkObjs = new List<Transform>();
        private readonly List<Vector3> sparkVel = new List<Vector3>();
        private Material sparkMat;

        private static Texture2D GetSoftCloudTexture()
        {
            if (cachedSoftCloudTex != null) return cachedSoftCloudTex;
            const int sz = 64;
            cachedSoftCloudTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "Tex_R72_ExplosionCloud",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float n1 = Mathf.PerlinNoise(nx * 2.4f + 3.1f, ny * 2.4f + 7.3f);
                    float n2 = Mathf.PerlinNoise(nx * 4.8f + 11.7f, ny * 4.8f + 1.9f);
                    float warpedR = r + (n1 * 0.24f + n2 * 0.12f - 0.18f);
                    float a = Mathf.Clamp01(1f - warpedR);
                    a = a * a * (3f - 2f * a);
                    if (r > 0.96f) a = 0f;
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            cachedSoftCloudTex.SetPixels(px);
            cachedSoftCloudTex.Apply(false, true);
            return cachedSoftCloudTex;
        }

        private static Texture2D GetSoftGlowTexture()
        {
            if (cachedSoftGlowTex != null) return cachedSoftGlowTex;
            const int sz = 64;
            cachedSoftGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "Tex_R72_ExplosionGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    float r = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
                    float a = Mathf.Pow(1f - r, 2.4f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
            }
            cachedSoftGlowTex.SetPixels(px);
            cachedSoftGlowTex.Apply(false, true);
            return cachedSoftGlowTex;
        }

        public void Initialize(float scale)
        {
            baseScale = Mathf.Max(1.4f, scale);
            Texture2D cloudTex = GetSoftCloudTexture();
            Texture2D glowTex = GetSoftGlowTexture();

            var lgo = new GameObject("BlastLight");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = Vector3.up * 1.1f;
            blastLight = lgo.AddComponent<Light>();
            blastLight.type = LightType.Point;
            blastLight.color = new Color(1.0f, 0.52f, 0.16f, 1f);
            blastLight.range = baseScale * 6.0f;
            blastLight.intensity = baseScale * 3.2f;
            blastLight.shadows = LightShadows.None;

            // 1. Tâm chớp lửa trắng vàng cam mềm (mờ viền tự nhiên, không sắc cạnh)
            var hgo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            hgo.name = "HotFlashGlow";
            hgo.transform.SetParent(transform, false);
            hgo.transform.localPosition = Vector3.up * (baseScale * 0.24f);
            hgo.transform.localScale = Vector3.one * (baseScale * 1.35f);
            if (hgo.GetComponent<Collider>() != null) Destroy(hgo.GetComponent<Collider>());
            hotFlashMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_ExpHotGlow", new Color(1.0f, 0.84f, 0.42f, 0.95f), glowTex);
            var hmr = hgo.GetComponent<MeshRenderer>();
            hmr.sharedMaterial = hotFlashMat;
            hmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hotFlashQuad = hgo.transform;

            // 2. Cụm quầng lửa cam đỏ cuộn nở
            fireMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_ExpFireCloud", new Color(1.0f, 0.44f, 0.08f, 0.92f), cloudTex);
            int fireCount = 5;
            for (int i = 0; i < fireCount; i++)
            {
                var fq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                fq.name = "FireCloud_" + i;
                fq.transform.SetParent(transform, false);
                float ang = (i / (float)fireCount) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                fq.transform.localPosition = new Vector3(Mathf.Cos(ang) * 0.16f, 0.18f + i * 0.06f, Mathf.Sin(ang) * 0.16f) * baseScale;
                fq.transform.localScale = Vector3.one * (baseScale * Random.Range(0.45f, 0.68f));
                if (fq.GetComponent<Collider>() != null) Destroy(fq.GetComponent<Collider>());
                var fmr = fq.GetComponent<MeshRenderer>();
                fmr.sharedMaterial = fireMat;
                fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fireQuads.Add(fq.transform);
                fireVel.Add(new Vector3(Mathf.Cos(ang) * 1.1f, Random.Range(1.2f, 2.4f), Mathf.Sin(ang) * 1.1f) * (baseScale * 0.26f));
                fireSpin.Add(Random.Range(-75f, 75f));
            }

            // 3. Cụm khói thuốc nổ đen xám cuộn bốc lên
            smokeMat = Return72MobileGraphics.CreateUnlitTransparentMaterial("M_ExpSmokeCloud", new Color(0.14f, 0.13f, 0.12f, 0.80f), cloudTex);
            int puffCount = baseScale > 4.2f ? 8 : 6;
            for (int i = 0; i < puffCount; i++)
            {
                var sq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                sq.name = "SmokeCloud_" + i;
                sq.transform.SetParent(transform, false);
                float ang = (i / (float)puffCount) * Mathf.PI * 2f;
                Vector3 offset = new Vector3(Mathf.Cos(ang) * 0.26f, Random.Range(0.16f, 0.42f), Mathf.Sin(ang) * 0.26f) * baseScale;
                sq.transform.localPosition = offset;
                sq.transform.localScale = Vector3.one * (baseScale * Random.Range(0.55f, 0.85f));
                if (sq.GetComponent<Collider>() != null) Destroy(sq.GetComponent<Collider>());
                var smr = sq.GetComponent<MeshRenderer>();
                smr.sharedMaterial = smokeMat;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smokeQuads.Add(sq.transform);
                smokeVel.Add(new Vector3(Mathf.Cos(ang) * 1.25f, Random.Range(1.9f, 3.4f), Mathf.Sin(ang) * 1.25f) * (baseScale * 0.28f));
                smokeSpin.Add(Random.Range(-42f, 42f));
            }

            // 4. Mảnh tàn lửa đỏ cam văng theo quỹ đạo trọng trường
            sparkMat = Return72MobileGraphics.CreateUnlitMaterial("M_ExpEmberSpark", new Color(1.0f, 0.62f, 0.16f, 1f));
            int sparkCount = baseScale > 4.2f ? 10 : 6;
            for (int i = 0; i < sparkCount; i++)
            {
                var sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sp.name = "EmberSpark_" + i;
                sp.transform.SetParent(transform, false);
                sp.transform.localPosition = Vector3.up * 0.25f;
                sp.transform.localScale = new Vector3(0.07f, 0.07f, 0.22f) * Mathf.Clamp(baseScale * 0.32f, 0.8f, 1.8f);
                if (sp.GetComponent<Collider>() != null) Destroy(sp.GetComponent<Collider>());
                var spMr = sp.GetComponent<MeshRenderer>();
                spMr.sharedMaterial = sparkMat;
                spMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sparkObjs.Add(sp.transform);
                float ang = Random.Range(0f, Mathf.PI * 2f);
                float spd = Random.Range(4.5f, 9.5f) * Mathf.Clamp(baseScale * 0.30f, 0.8f, 1.9f);
                sparkVel.Add(new Vector3(Mathf.Cos(ang) * spd, Random.Range(4.2f, 8.8f), Mathf.Sin(ang) * spd));
            }

            FaceBillboardsToCamera(0f);
        }

        private void FaceBillboardsToCamera(float dt)
        {
            var cam = Camera.main;
            if (cam == null) return;
            Quaternion camRot = cam.transform.rotation;

            if (hotFlashQuad != null && hotFlashQuad.gameObject.activeSelf)
            {
                hotFlashQuad.rotation = camRot;
            }
            for (int i = 0; i < fireQuads.Count; i++)
            {
                var fq = fireQuads[i];
                if (fq != null && fq.gameObject.activeSelf)
                {
                    fq.rotation = camRot * Quaternion.Euler(0f, 0f, elapsed * fireSpin[i] + i * 52f);
                }
            }
            for (int i = 0; i < smokeQuads.Count; i++)
            {
                var sq = smokeQuads[i];
                if (sq != null)
                {
                    sq.rotation = camRot * Quaternion.Euler(0f, 0f, elapsed * smokeSpin[i] + i * 37f);
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / Duration);

            if (blastLight != null)
            {
                blastLight.intensity = Mathf.Lerp(baseScale * 3.2f, 0f, Mathf.Clamp01(elapsed / 0.40f));
            }

            if (hotFlashQuad != null)
            {
                float flashT = Mathf.Clamp01(elapsed / 0.22f);
                if (flashT >= 1f)
                {
                    hotFlashQuad.gameObject.SetActive(false);
                }
                else
                {
                    float sz = Mathf.Lerp(0.75f, 1.85f, Mathf.Sqrt(flashT)) * baseScale;
                    hotFlashQuad.localScale = Vector3.one * sz;
                    Return72MobileGraphics.ApplyColor(hotFlashMat, new Color(1.0f, 0.85f, 0.45f, (1f - flashT) * 0.95f));
                }
            }

            float fireT = Mathf.Clamp01(elapsed / 0.52f);
            if (fireMat != null)
            {
                Color fc = Color.Lerp(new Color(1.0f, 0.48f, 0.10f, 0.92f), new Color(0.72f, 0.16f, 0.03f, 0f), fireT * fireT);
                Return72MobileGraphics.ApplyColor(fireMat, fc);
            }
            for (int i = 0; i < fireQuads.Count; i++)
            {
                var fq = fireQuads[i];
                if (fq == null) continue;
                if (fireT >= 1f)
                {
                    if (fq.gameObject.activeSelf) fq.gameObject.SetActive(false);
                }
                else
                {
                    fq.localPosition += fireVel[i] * (dt * (1f - fireT * 0.5f));
                    fq.localScale += Vector3.one * (dt * baseScale * 1.15f);
                }
            }

            if (smokeMat != null)
            {
                float alpha = (1f - t * t) * 0.78f;
                Return72MobileGraphics.ApplyColor(smokeMat, new Color(0.14f, 0.13f, 0.12f, alpha));
            }
            for (int i = 0; i < smokeQuads.Count; i++)
            {
                var p = smokeQuads[i];
                if (p == null) continue;
                p.localPosition += smokeVel[i] * (dt * (1f - t * 0.55f));
                p.localScale += Vector3.one * (dt * baseScale * 0.75f);
            }

            for (int i = 0; i < sparkObjs.Count; i++)
            {
                var sp = sparkObjs[i];
                if (sp == null) continue;
                if (elapsed > 0.75f)
                {
                    if (sp.gameObject.activeSelf) sp.gameObject.SetActive(false);
                    continue;
                }
                Vector3 v = sparkVel[i];
                v.y -= 13.5f * dt;
                sparkVel[i] = v;
                sp.localPosition += v * dt;
                if (v.sqrMagnitude > 0.01f) sp.rotation = Quaternion.LookRotation(v.normalized);
            }

            FaceBillboardsToCamera(dt);

            if (elapsed >= Duration)
            {
                if (hotFlashMat != null) Destroy(hotFlashMat);
                if (fireMat != null) Destroy(fireMat);
                if (smokeMat != null) Destroy(smokeMat);
                if (sparkMat != null) Destroy(sparkMat);
                Destroy(gameObject);
            }
        }
    }
}
