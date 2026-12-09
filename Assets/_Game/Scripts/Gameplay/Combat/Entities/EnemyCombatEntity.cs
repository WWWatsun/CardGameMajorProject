using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Bosses;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Entites;
using Game.Core.Entities;
using Game.Core.Interfaces;
using Game.Presentation.UI;
using Game.Presentation.Visuals;
using Game.Networking.Connection;
using Game.Networking.Server.Session;
using Game.Networking.Shared.DTOs;

namespace Game.Gameplay.Combat.Entities
{
    /// <summary>
    /// Thực thể chiến đấu đại diện cho quái (Creep, Elite, Boss động) trong trận đấu.
    /// Hỗ trợ khởi tạo từ cả EnemyDataSO (Creep/Elite) lẫn BossesSO (Boss có Skills & Break).
    /// </summary>
    public class EnemyCombatEntity : CombatEntityBase
    {
        [Header("Enemy / Boss Data")]
        [SerializeField] private EnemyDataSO enemyData;
        [SerializeField] private BossesSO bossData;
        [SerializeField] private EnemyTier enemyTier = EnemyTier.Creep;

        [Header("Combat Stats")]
        [SerializeField] private int attackDamage = 5;
        [SerializeField] private float attackInterval = 3.5f;
        [SerializeField] private float maxBreakGauge = 10f;
        [SerializeField] private float currentBreakGauge = 0f;
        [SerializeField] private bool isBroken = false;
        [SerializeField] private float breakDuration = 3.5f;
        [SerializeField] private float breakMultiplier = 1.5f;

        [Header("Components")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private EntityVisualAnimator visualAnimator;
        [SerializeField] private EntityWorldHealthBarUI healthBarUI;

        private float _attackTimer = 0f;
        private float _breakTimer = 0f;
        private float[] _skillCooldowns;

        public EnemyTier EnemyTier => enemyTier;
        public EnemyDataSO EnemyData => enemyData;
        public BossesSO BossData => bossData;
        public string DataId => bossData != null ? bossData.BossId : (enemyData != null ? enemyData.EnemyId : string.Empty);
        public float AttackInterval => attackInterval;
        public int AttackDamage => attackDamage;
        public float MaxBreakGauge => maxBreakGauge;
        public float CurrentBreakGauge => currentBreakGauge;
        public float BreakDuration => breakDuration;
        public float BreakMultiplier => breakMultiplier;
        public bool IsBroken => isBroken;
        public float BreakTimer => _breakTimer;
        public float CurrentAttackTimer => _attackTimer;
        public float AttackTimerRemaining => _attackTimer;

        public event Action<float, float> OnBreakGaugeChanged;
        public event Action OnBreakStarted;
        public event Action OnBreakRecovered;
        public event Action<float, float> OnAttackTimerUpdated;
        public event Action<ICombatEntity> OnAttackTriggered;

        public void Initialize(EnemyDataSO data, string id, Vector3 spawnPosition)
        {
            enemyData = data;
            bossData = null;
            _skillCooldowns = null;
            entityId = id;
            factionId = 1; // Enemy Team

            if (data != null)
            {
                entityName = data.EnemyName;
                enemyTier = data.EnemyTier;
                maxHp = data.MaxHp > 0 ? data.MaxHp : 50;
                currentHp = maxHp;
                attackDamage = data.AttackDamage;
                attackInterval = data.AttackInterval > 0f ? data.AttackInterval : 3.5f;
                maxBreakGauge = data.BreakGauge > 0f ? data.BreakGauge : 10f;
                currentBreakGauge = 0f;
                isBroken = false;
                breakDuration = data.BreakDuration > 0f ? data.BreakDuration : 3.5f;
                breakMultiplier = data.BreakMultiplier > 0f ? data.BreakMultiplier : 1.5f;
            }
            else
            {
                entityName = "Enemy";
                maxHp = 50;
                currentHp = 50;
            }

            FinishInitialization(
                spawnPosition,
                data != null ? data.EnemyArtwork : null,
                data != null ? data.TintColor : Color.white,
                data != null ? data.VisualScale : 1f,
                data != null ? data.AnimatorController : null);
        }

        public void Initialize(BossesSO data, string id, Vector3 spawnPosition)
        {
            bossData = data;
            enemyData = null;
            entityId = id;
            factionId = 1; // Enemy Team
            enemyTier = EnemyTier.Boss;

            if (data != null)
            {
                entityName = !string.IsNullOrEmpty(data.BossName) ? data.BossName : "Boss";
                maxHp = data.BossHp > 0 ? data.BossHp : 300;
                currentHp = maxHp;
                attackDamage = data.BossAtk > 0 ? data.BossAtk : 15;
                attackInterval = data.BossAttackIntervals > 0f ? data.BossAttackIntervals : 4.5f;
                maxBreakGauge = data.BossBreakGauge > 0 ? data.BossBreakGauge : 40f;
                currentBreakGauge = 0f;
                isBroken = false;
                breakDuration = data.BossBreakDuration > 0f ? data.BossBreakDuration : 4f;
                breakMultiplier = data.BossBreakMultiplier > 0f ? data.BossBreakMultiplier : 1.5f;

                int skillCount = data.Skills != null ? data.Skills.Count : 0;
                _skillCooldowns = skillCount > 0 ? new float[skillCount] : null;
            }
            else
            {
                entityName = "Boss";
                maxHp = 300;
                currentHp = 300;
                _skillCooldowns = null;
            }

            FinishInitialization(
                spawnPosition,
                data != null ? data.BossArtwork : null,
                data != null ? data.TintColor : Color.white,
                data != null ? data.VisualScale : 1.6f,
                data != null ? data.AnimatorController : null);
        }

        private void FinishInitialization(
            Vector3 spawnPosition,
            Sprite artwork,
            Color tint,
            float scale,
            RuntimeAnimatorController animatorController = null)
        {
            transform.position = spawnPosition;
            _attackTimer = attackInterval;

            EnsureComponents();

            transform.localScale = Vector3.one * (scale > 0f ? scale : 1f);
            if (artwork != null && spriteRenderer != null)
            {
                spriteRenderer.sprite = artwork;
            }
            if (visualAnimator != null)
            {
                visualAnimator.SetBaseColor(tint);
                if (animatorController != null)
                {
                    visualAnimator.SetAnimatorController(animatorController);
                }
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.color = tint;
            }

            if (healthBarUI != null)
            {
                var bossUI = GetComponentInChildren<BossWorldUIController>(true);
                if (bossUI != null)
                {
                    healthBarUI.gameObject.SetActive(false);
                    bossUI.BindEntity(this);
                }
                else
                {
                    healthBarUI.BindCombatEntity(this);
                    healthBarUI.SetEntityName(entityName);
                    healthBarUI.UpdateFactionVisuals();
                }
            }

            gameObject.SetActive(true);
            SetHealthDirectly(currentHp, forceNotify: true);
        }

        private void EnsureComponents()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visualAnimator == null) visualAnimator = GetComponentInChildren<EntityVisualAnimator>();
            if (visualAnimator != null) visualAnimator.BindCombatEntity(this);
            if (healthBarUI == null) healthBarUI = GetComponentInChildren<EntityWorldHealthBarUI>();
        }

        protected override void Awake()
        {
            factionId = 1; // Luôn đảm bảo quái là Enemy Team (Faction 1)
            base.Awake();
            EnsureComponents();
            _attackTimer = attackInterval;
        }

        private void Update()
        {
            // Chỉ Host chạy logic đếm timer tấn công, skill cooldown và break stun
            if (!IsAlive) return;

            bool isHost = NetworkConnectionManager.Instance == null || NetworkConnectionManager.Instance.IsHost;
            if (!isHost) return;

            if (isBroken)
            {
                _breakTimer -= Time.deltaTime;
                OnAttackTimerUpdated?.Invoke(_breakTimer, breakDuration);
                if (_breakTimer <= 0f)
                {
                    RecoverFromBreak();
                }
                return;
            }

            if (_skillCooldowns != null)
            {
                for (int i = 0; i < _skillCooldowns.Length; i++)
                {
                    if (_skillCooldowns[i] > 0f)
                        _skillCooldowns[i] -= Time.deltaTime;
                }
            }

            _attackTimer -= Time.deltaTime;
            OnAttackTimerUpdated?.Invoke(_attackTimer, attackInterval);
            if (_attackTimer <= 0f)
            {
                _attackTimer = attackInterval;
                PerformHostAttack();
            }
        }

        public override void TakeDamage(DamageInfo damageInfo)
        {
            if (!IsAlive) return;

            int finalDamage = damageInfo.Amount;
            if (isBroken)
            {
                float mult = breakMultiplier > 0f ? breakMultiplier : 1.5f;
                finalDamage = Mathf.RoundToInt(finalDamage * mult);
            }

            base.TakeDamage(new DamageInfo(
                damageInfo.Source,
                finalDamage,
                damageInfo.Element,
                damageInfo.IsCritical,
                damageInfo.BreakGaugeDamage));

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var enemyState = manager.HostSession.FindEnemyByEntityId(entityId);
                if (enemyState != null)
                {
                    enemyState.CurrentHp = currentHp;
                    enemyState.CurrentShield = CurrentShield;
                }
            }
        }

        private void PerformHostAttack()
        {
            if (!IsAlive || isBroken) return;

            var players = FindObjectsByType<PlayerCombatEntity>(FindObjectsSortMode.None);
            var livingPlayers = new List<PlayerCombatEntity>();
            foreach (var p in players)
            {
                if (p != null && p.IsAlive)
                {
                    livingPlayers.Add(p);
                }
            }

            if (livingPlayers.Count == 0) return;

            var targetPlayer = livingPlayers[UnityEngine.Random.Range(0, livingPlayers.Count)];

            // Nếu là Boss có BossSkillSO đã hồi chiêu -> ưu tiên tung Skill
            if (TryExecuteBossSkill(targetPlayer, livingPlayers))
            {
                return;
            }

            if (visualAnimator != null)
            {
                visualAnimator.PlayBossAttackAnimation(targetPlayer);
            }
            OnAttackTriggered?.Invoke(targetPlayer);

            DamageInfo dmg = new DamageInfo(this, attackDamage, ElementType.Neutral, false, 0f);
            targetPlayer.TakeDamage(dmg);

            SyncDamageToHostSession(targetPlayer, $"{entityName} attacked {targetPlayer.EntityName}");
        }

        private bool TryExecuteBossSkill(PlayerCombatEntity primaryTarget, List<PlayerCombatEntity> livingPlayers)
        {
            if (bossData == null || bossData.Skills == null || _skillCooldowns == null) return false;

            for (int i = 0; i < bossData.Skills.Count && i < _skillCooldowns.Length; i++)
            {
                var skill = bossData.Skills[i];
                if (skill == null || _skillCooldowns[i] > 0f) continue;

                _skillCooldowns[i] = Mathf.Max(0.5f, skill.Cooldown);

                ICombatEntity resolvedTarget = skill.TargetType == BossSkillTargetType.TargetSelf ? (ICombatEntity)this : primaryTarget;
                if (visualAnimator != null && primaryTarget != null)
                {
                    visualAnimator.PlayBossAttackAnimation(primaryTarget);
                }
                OnAttackTriggered?.Invoke(resolvedTarget);

                int hpBefore = currentHp;
                skill.Execute(this, resolvedTarget);

                if (skill.TargetType == BossSkillTargetType.TargetSelf)
                {
                    SyncSelfHpToHostSession(currentHp - hpBefore, skill.SkillName);
                }
                else if (skill.TargetType == BossSkillTargetType.TargetAoEPlayer)
                {
                    foreach (var p in livingPlayers)
                    {
                        SyncDamageToHostSession(p, $"{entityName} used {skill.SkillName} on {p.EntityName}");
                    }
                }
                else if (primaryTarget != null)
                {
                    SyncDamageToHostSession(primaryTarget, $"{entityName} used {skill.SkillName} on {primaryTarget.EntityName}");
                }

                return true;
            }

            return false;
        }

        private void SyncSelfHpToHostSession(int healDelta, string skillName)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var enemyState = manager.HostSession.FindEnemyByEntityId(entityId);
                if (enemyState != null)
                {
                    enemyState.CurrentHp = currentHp;
                    manager.HostSession.EmitEvent(new CombatEventDto(
                        CombatEventType.HealApplied,
                        entityId,
                        entityId,
                        Mathf.Max(0, healDelta),
                        $"{entityName} cast {skillName}"
                    ));
                }
            }
        }

        private void SyncDamageToHostSession(PlayerCombatEntity target, string description)
        {
            if (target == null) return;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                foreach (var kvp in manager.HostSession.Players)
                {
                    if (kvp.Value.EntityId == target.EntityId)
                    {
                        kvp.Value.CurrentHp = target.CurrentHp;
                        manager.HostSession.EmitEvent(new CombatEventDto(
                            CombatEventType.DamageDealt,
                            entityId,
                            target.EntityId,
                            attackDamage,
                            description
                        ));
                        break;
                    }
                }
            }
        }

        public override void ApplyBreakDamage(float breakDamage)
        {
            if (!IsAlive || isBroken || breakDamage <= 0f) return;

            currentBreakGauge = Mathf.Min(maxBreakGauge, currentBreakGauge + breakDamage);
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);

            if (currentBreakGauge >= maxBreakGauge)
            {
                TriggerBreak();
            }
        }

        public void TriggerBreak()
        {
            isBroken = true;
            _breakTimer = breakDuration > 0f ? breakDuration : 3.5f;
            currentBreakGauge = maxBreakGauge;
            OnBreakStarted?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            Debug.Log($"<color=yellow>[EnemyCombatEntity] {entityName} ({entityId}) is STAGGERED! (x{breakMultiplier:F1} dmg for {_breakTimer:F1}s)</color>");
        }

        public void RecoverFromBreak()
        {
            isBroken = false;
            currentBreakGauge = 0f;
            _breakTimer = 0f;
            OnBreakRecovered?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
        }

        public void SetBreakGaugeDirectly(float gauge, bool broken)
        {
            currentBreakGauge = gauge;
            bool wasBroken = isBroken;
            isBroken = broken;
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);

            if (!wasBroken && isBroken) OnBreakStarted?.Invoke();
            else if (wasBroken && !isBroken) OnBreakRecovered?.Invoke();
        }

        public void UpdateAttackTimerFromSnapshot(float currentTimer, float interval)
        {
            _attackTimer = currentTimer;
            if (interval > 0f) attackInterval = interval;
            OnAttackTimerUpdated?.Invoke(_attackTimer, attackInterval);
        }

        protected override void Die()
        {
            base.Die();
            Debug.Log($"<color=red>[EnemyCombatEntity] {entityName} ({entityId}) was slain!</color>");
            if (EnemyWaveManager.Instance != null)
            {
                EnemyWaveManager.Instance.HandleEnemyDied(this);
            }
        }
    }
}
