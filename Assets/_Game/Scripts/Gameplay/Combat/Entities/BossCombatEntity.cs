using System;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Interfaces;
using Game.Core.Entites;
using Game.Core.Bosses;
using NUnit.Framework;
using System.Collections.Generic;

namespace Game.Gameplay.Combat.Entities
{
    /// <summary>
    /// Boss combat entity in World Space.
    /// Features:
    /// 1. Real-time HP bar and damage reactions.
    /// 2. Break Gauge (stagger system): takes break damage, gets broken for X seconds, taking bonus damage while paused.
    /// 3. Periodic attack loop: attacks the player every few seconds when not staggered.
    /// </summary>
    public class BossCombatEntity : CombatEntityBase
    {
        [Header("Boss Identity")]
        [SerializeField] private BossesSO bossData;

        [Header("Break Gauge (Stagger System)")]
        [SerializeField] private float maxBreakGauge = 100f;
        [SerializeField] private float currentBreakGauge = 100f;
        [SerializeField] private float breakDuration = 4.0f;
        [SerializeField] private float breakVulnerabilityMultiplier = 1.5f;

        [Header("Attack Settings")]
        [SerializeField] private float attackInterval = 4.0f;
        [SerializeField] private int attackDamage = 15;
        [SerializeField] private CombatEntityBase targetPlayer;

        [SerializeField] private float _breakTimer = 0f;
        [SerializeField] private float _attackTimer = 0f;
        [SerializeField] private bool _isBroken = false;

        public float MaxBreakGauge => maxBreakGauge;
        public float CurrentBreakGauge => currentBreakGauge;
        public float BreakDuration => breakDuration;
        public bool IsBroken => _isBroken;
        public float BreakTimer => _breakTimer;
        public float AttackInterval => attackInterval;
        public float CurrentAttackTimer => _attackTimer;
        public string DataId => bossData != null ? bossData.BossId : entityId;
        public BossesSO BossData => bossData;

        // Events for UI and Animation
        public event Action<float, float> OnBreakGaugeChanged; // current, max
        public event Action OnBreakStarted;
        public event Action OnBreakRecovered;
        public event Action<float, float> OnAttackTimerUpdated; // current, interval
        public event Action<ICombatEntity> OnAttackTriggered;
        public event Action<int> OnAoeAttackTriggered;

        [Header("Party Combat & AOE")]
        [SerializeField] private int aoeAttackIntervalCount = 3; // Cứ mỗi 3 đòn thì 1 đòn AOE
        private int _attackCounter = 0;

        protected override void Awake()
        {
            //Add Boss Data into the statline via ScriptableObject
            entityId = "boss_overlord";
            entityName = "Boss";
            factionId = 1; // Enemy Team

            if (bossData != null)
            {
                entityId = string.IsNullOrEmpty(bossData.BossId) ? "boss_overlord" : bossData.BossId;
                entityName = string.IsNullOrEmpty(bossData.BossName) ? "Boss" : bossData.BossName;
                maxHp = bossData.BossHp;
                attackDamage = bossData.BossAtk;
                attackInterval = bossData.BossAttackIntervals;

                maxBreakGauge = bossData.BossBreakGauge;
                breakDuration = bossData.BossBreakDuration;
                breakVulnerabilityMultiplier = bossData.BossBreakMultiplier;
            }
            else
            {
                if (maxHp <= 0) maxHp = 250;
            }

            currentHp = maxHp;
            currentBreakGauge = maxBreakGauge;
            _attackTimer = attackInterval;

            base.Awake();

            if (bossData != null && bossData.AnimatorController != null)
            {
                var anim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
                if (anim != null) anim.SetAnimatorController(bossData.AnimatorController);
            }
        }

        protected override void Start()
        {
            base.Start();

            if (targetPlayer == null)
            {
                targetPlayer = FindFirstObjectByType<PlayerCombatEntity>();
            }

            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            OnAttackTimerUpdated?.Invoke(_attackTimer, attackInterval);

            //Setup for Behavior Tree
            Unity.Behavior.BehaviorGraphAgent behaviorGraphAgent = GetComponent<Unity.Behavior.BehaviorGraphAgent>();
            if (behaviorGraphAgent != null)
            {
                behaviorGraphAgent.SetVariableValue<GameObject>("player_entity", targetPlayer != null ? targetPlayer.gameObject : null);
                behaviorGraphAgent.SetVariableValue<float>("attack_interval", attackInterval);
                behaviorGraphAgent.SetVariableValue<int>("attack_damage", attackDamage);
            }
        }

        public void Initialize(BossesSO data, string id = null, Vector3? spawnPos = null)
        {
            if (data != null)
            {
                bossData = data;
                entityId = !string.IsNullOrEmpty(id) ? id : (string.IsNullOrEmpty(data.BossId) ? "boss_overlord" : data.BossId);
                entityName = !string.IsNullOrEmpty(data.BossName) ? data.BossName : "Boss";
                maxHp = data.BossHp > 0 ? data.BossHp : 500;
                attackDamage = data.BossAtk > 0 ? data.BossAtk : 20;
                attackInterval = data.BossAttackIntervals > 0f ? data.BossAttackIntervals : 4f;

                maxBreakGauge = data.BossBreakGauge > 0f ? data.BossBreakGauge : 40f;
                breakDuration = data.BossBreakDuration > 0f ? data.BossBreakDuration : 4f;
                breakVulnerabilityMultiplier = data.BossBreakMultiplier > 0f ? data.BossBreakMultiplier : 1.5f;

                if (data.VisualScale > 0.05f)
                {
                    transform.localScale = new Vector3(data.VisualScale, data.VisualScale, 1f);
                }

                if (data.TintColor != default && data.TintColor.a > 0.01f)
                {
                    var anim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
                    if (anim != null) anim.SetBaseColor(data.TintColor);
                    else
                    {
                        var sr = GetComponentInChildren<SpriteRenderer>();
                        if (sr != null) sr.color = data.TintColor;
                    }
                }

                if (data.AnimatorController != null)
                {
                    var anim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
                    if (anim != null) anim.SetAnimatorController(data.AnimatorController);
                }
            }

            if (spawnPos.HasValue)
            {
                transform.position = spawnPos.Value;
            }

            currentHp = maxHp;
            currentBreakGauge = maxBreakGauge;
            _attackTimer = attackInterval;
            _isBroken = false;

            if (targetPlayer == null)
            {
                targetPlayer = FindFirstObjectByType<PlayerCombatEntity>();
            }

            var behaviorGraphAgent = GetComponent<Unity.Behavior.BehaviorGraphAgent>();
            if (behaviorGraphAgent != null)
            {
                if (targetPlayer != null)
                {
                    behaviorGraphAgent.SetVariableValue<GameObject>("player_entity", targetPlayer.gameObject);
                }
                behaviorGraphAgent.SetVariableValue<float>("attack_interval", attackInterval);
                behaviorGraphAgent.SetVariableValue<int>("attack_damage", attackDamage);
            }

            SetHealthDirectly(maxHp, forceNotify: true);
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            OnAttackTimerUpdated?.Invoke(_attackTimer, attackInterval);
        }

        protected override void Die()
        {
            base.Die();
            var anim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
            if (anim != null)
            {
                anim.PlayDeathAnimation();
            }
            if (EnemyWaveManager.Instance != null)
            {
                EnemyWaveManager.Instance.HandleBossDied(this);
            }
        }

        public override void TakeDamage(DamageInfo damageInfo)
        {
            if (!IsAlive) return;

            int finalDamage = damageInfo.Amount;
            if (_isBroken)
            {
                finalDamage = Mathf.RoundToInt(finalDamage * breakVulnerabilityMultiplier);
            }

            DamageInfo modifiedDamage = new DamageInfo(
                damageInfo.Source,
                finalDamage,
                damageInfo.Element,
                damageInfo.IsCritical,
                damageInfo.BreakGaugeDamage);

            base.TakeDamage(modifiedDamage);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.CurrentHp = currentHp;
                manager.HostSession.Boss.CurrentShield = CurrentShield;
            }
        }

        public override void ApplyBreakDamage(float breakDamage)
        {
            if (!IsAlive || _isBroken || breakDamage <= 0f) return;

            currentBreakGauge = Mathf.Max(0f, currentBreakGauge - breakDamage);
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.CurrentBreakGauge = currentBreakGauge;
                if (currentBreakGauge <= 0f)
                {
                    manager.HostSession.Boss.IsBroken = true;
                    manager.HostSession.Boss.BreakStunRemaining = breakDuration;
                }
            }

            if (currentBreakGauge <= 0f)
            {
                //TriggerBreakState();
            }
        }

        /// <summary>
        /// Đồng bộ trực tiếp thanh Break Gauge và trạng thái Broken từ Authoritative Server Snapshot.
        /// </summary>
        public void SetBreakGaugeDirectly(float newBreak, bool isBrokenState, float breakStunRemaining = 0f)
        {
            currentBreakGauge = Mathf.Clamp(newBreak, 0f, maxBreakGauge);
            bool stateChanged = (_isBroken != isBrokenState);
            _isBroken = isBrokenState;
            if (isBrokenState)
            {
                if (breakStunRemaining > 0f)
                {
                    _breakTimer = breakStunRemaining;
                }
                else if (_breakTimer <= 0f)
                {
                    _breakTimer = breakDuration;
                }
            }
            else
            {
                _breakTimer = 0f;
            }

            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            if (stateChanged)
            {
                if (_isBroken) OnBreakStarted?.Invoke();
                else OnBreakRecovered?.Invoke();
            }
        }

        private void TriggerBreakState()
        {
            _isBroken = true;
            //_breakTimer = breakDuration;
            currentBreakGauge = 0f;

            OnBreakStarted?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            Debug.Log("<color=yellow>[BossCombatEntity] BOSS IS BROKEN! Attacks paused, 1.5x damage taken!</color>");
        }

        private void RecoverFromBreak()
        {
            _isBroken = false;
            _breakTimer = 0f;
            currentBreakGauge = maxBreakGauge;

            OnBreakRecovered?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            Debug.Log("[BossCombatEntity] Boss has recovered from break state!");
        }

        /// <summary>
        /// Lấy danh sách tất cả người chơi (Local và Remote) còn sống trên sàn đấu.
        /// </summary>
        public System.Collections.Generic.List<PlayerCombatEntity> GetAllLivingPlayers()
        {
            var list = new System.Collections.Generic.List<PlayerCombatEntity>();
            var allPlayers = FindObjectsByType<PlayerCombatEntity>(FindObjectsSortMode.None);
            foreach (var p in allPlayers)
            {
                if (p != null && p.IsAlive)
                {
                    list.Add(p);
                }
            }
            return list;
        }

        /// <summary>
        /// Chọn ngẫu nhiên một người chơi còn sống làm mục tiêu tấn công đơn.
        /// </summary>
        public PlayerCombatEntity SelectRandomTarget()
        {
            var living = GetAllLivingPlayers();
            if (living.Count == 0) return null;
            int randomIndex = UnityEngine.Random.Range(0, living.Count);
            return living[randomIndex];
        }


        /// <summary>
        /// Thực thi lượt tấn công của Boss: Tự động luân phiên giữa Đơn mục tiêu (Single Target ngẫu nhiên) và Quét toàn đội (AOE).
        /// </summary>
        public void PerformNextBossAttack(PlayerCombatEntity specifiedTarget = null)
        {
            _attackCounter++;
            if (_attackCounter % aoeAttackIntervalCount == 0)
            {
                PerformAoeAttack();
            }
            else
            {
                PerformAttackFromBT(specifiedTarget);
            }
        }

        /// <summary>
        /// Đòn tấn công đơn mục tiêu (Single Target): Chọn ngẫu nhiên người chơi còn sống nếu chưa có target.
        /// </summary>
        public void PerformAttackFromBT(PlayerCombatEntity target)
        {
            if (target == null || !target.IsAlive)
            {
                target = SelectRandomTarget();
            }

            if (target == null || !target.IsAlive) return;

            targetPlayer = target;
            OnAttackTriggered?.Invoke(target);

            DamageInfo bossDamage = new DamageInfo(this, attackDamage, ElementType.Neutral);
            target.TakeDamage(bossDamage);

            SyncDamageToHostSession(target, bossDamage.Amount);

            Debug.Log($"<color=orange>[BossCombatEntity] Boss attacked {target.EntityName} for {attackDamage} damage!</color>");
        }

        /// <summary>
        /// Đòn tấn công diện rộng toàn đội (AOE): Gây sát thương và hiệu ứng chấn động lên toàn bộ người chơi còn sống.
        /// </summary>
        public void PerformAoeAttack(int aoeDamage = -1)
        {
            if (!IsAlive) return;

            int dmg = aoeDamage > 0 ? aoeDamage : Mathf.RoundToInt(attackDamage * 0.75f);
            var livingPlayers = GetAllLivingPlayers();
            if (livingPlayers.Count == 0) return;

            OnAoeAttackTriggered?.Invoke(dmg);

            if (livingPlayers.Count > 0)
            {
                OnAttackTriggered?.Invoke(livingPlayers[0]);
            }

            DamageInfo bossDamage = new DamageInfo(this, dmg, ElementType.Neutral);
            foreach (var p in livingPlayers)
            {
                p.TakeDamage(bossDamage);
                SyncDamageToHostSession(p, dmg);
            }

            Debug.Log($"<color=#ff3333><b>[BossCombatEntity] *** BOSS CAST AOE SLAM! *** Dealt {dmg} damage to ALL {livingPlayers.Count} players!</b></color>");
        }

        private void SyncDamageToHostSession(PlayerCombatEntity target, int amount)
        {
            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                foreach (var kvp in manager.HostSession.Players)
                {
                    if (kvp.Value.EntityId == target.EntityId)
                    {
                        kvp.Value.CurrentHp = target.CurrentHp;
                        break;
                    }
                }
            }
        }

        public void ApplyBreakFromBT()
        {
            _isBroken = true;
            _breakTimer = breakDuration;
            currentBreakGauge = 0f;
            OnBreakStarted?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.IsBroken = true;
                manager.HostSession.Boss.BreakStunRemaining = breakDuration;
                manager.HostSession.Boss.CurrentBreakGauge = 0f;
            }
        }

        public void RemoveBreakFromBT()
        {
            _isBroken = false;
            _breakTimer = 0f;
            currentBreakGauge = maxBreakGauge;
            OnBreakRecovered?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
            OnAttackTimerUpdated?.Invoke(attackInterval, attackInterval);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.IsBroken = false;
                manager.HostSession.Boss.BreakStunRemaining = 0f;
                manager.HostSession.Boss.CurrentBreakGauge = manager.HostSession.Boss.MaxBreakGauge;
            }
        }

        public void UpdateBreakTimerFromBT(float remaining)
        {
            _breakTimer = remaining;
            OnAttackTimerUpdated?.Invoke(remaining, breakDuration);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.BreakStunRemaining = remaining;
            }
        }

        public void UpdateAttackUIFromBT(float current, float interval)
        {
            _attackTimer = current;
            if (interval > 0f) attackInterval = interval;
            OnAttackTimerUpdated?.Invoke(current, interval);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.AttackTimerRemaining = current;
                manager.HostSession.Boss.AttackInterval = interval;
            }
        }

        public void UseSpecialFromBT(int index, PlayerCombatEntity target)
        {
            IReadOnlyList<BossSkillSO> skillList = bossData != null ? bossData.Skills : null;
            if (skillList == null || skillList.Count == 0 || index >= skillList.Count) return;
            BossSkillSO skill = skillList[index];
            skill.Execute(this, target);
            //Sync Damage if boss attacks players
            if (skill.TargetType == BossSkillTargetType.TargetPlayer) SyncDamageToHostSession(target, 0);
            else if (skill.TargetType == BossSkillTargetType.TargetAoEPlayer)
            {
                PlayerCombatEntity[] players = FindObjectsByType<PlayerCombatEntity>(FindObjectsSortMode.None);
                foreach (PlayerCombatEntity player in players)
                {
                    SyncDamageToHostSession(player, 0);
                }
            }
        }
    }
}
