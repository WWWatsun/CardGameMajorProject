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

        private float _breakTimer = 0f;
        private float _attackTimer = 0f;
        private bool _isBroken = false;

        public float MaxBreakGauge => maxBreakGauge;
        public float CurrentBreakGauge => currentBreakGauge;
        public float BreakDuration => breakDuration;
        public bool IsBroken => _isBroken;
        public float BreakTimer => _breakTimer;
        public float AttackInterval => attackInterval;
        public float CurrentAttackTimer => _attackTimer;

        // Events for UI and Animation
        public event Action<float, float> OnBreakGaugeChanged; // current, max
        public event Action OnBreakStarted;
        public event Action OnBreakRecovered;
        public event Action<float, float> OnAttackTimerUpdated; // current, interval
        public event Action<ICombatEntity> OnAttackTriggered;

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
                behaviorGraphAgent.SetVariableValue<GameObject>("player_entity", targetPlayer.gameObject);
                behaviorGraphAgent.SetVariableValue<float>("attack_interval", attackInterval);
                behaviorGraphAgent.SetVariableValue<int>("attack_damage", attackDamage);
            }
        }

        private void Update()
        {
            /*
            if (!IsAlive) return;

            if (_isBroken)
            {
                // Break countdown
                _breakTimer -= Time.deltaTime;
                if (_breakTimer <= 0f)
                {
                    //RecoverFromBreak();
                }
            }
            else
            {
                // Attack countdown
                _attackTimer -= Time.deltaTime;
                OnAttackTimerUpdated?.Invoke(_attackTimer, attackInterval);

                if (_attackTimer <= 0f)
                {
                    //PerformPeriodicAttack();
                    _attackTimer = attackInterval;
                }
            }
            */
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
        }

        public override void ApplyBreakDamage(float breakDamage)
        {
            if (!IsAlive || _isBroken || breakDamage <= 0f) return;

            currentBreakGauge = Mathf.Max(0f, currentBreakGauge - breakDamage);
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);

            if (currentBreakGauge <= 0f)
            {
                //TriggerBreakState();
            }
        }

        /// <summary>
        /// Đồng bộ trực tiếp thanh Break Gauge và trạng thái Broken từ Authoritative Server Snapshot.
        /// </summary>
        public void SetBreakGaugeDirectly(float newBreak, bool isBrokenState)
        {
            currentBreakGauge = Mathf.Clamp(newBreak, 0f, maxBreakGauge);
            bool stateChanged = (_isBroken != isBrokenState);
            _isBroken = isBrokenState;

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

        private void PerformPeriodicAttack()
        {
            if (targetPlayer == null || !targetPlayer.IsAlive)
            {
                targetPlayer = FindFirstObjectByType<PlayerCombatEntity>();
            }

            if (targetPlayer != null && targetPlayer.IsAlive)
            {
                OnAttackTriggered?.Invoke(targetPlayer);

                DamageInfo bossDamage = new DamageInfo(this, attackDamage, ElementType.Neutral);
                targetPlayer.TakeDamage(bossDamage);

                Debug.Log($"<color=orange>[BossCombatEntity] Boss attacked {targetPlayer.EntityName} for {attackDamage} damage!</color>");
            }
        }

        /// <summary>
        /// Call functions from BT to handle Boss moves and state flows
        /// </summary>
        /// <param name="target"></param>

        public void PerformAttackFromBT(PlayerCombatEntity target)
        {
            if (target == null || !target.IsAlive) return;

            OnAttackTriggered?.Invoke(target);
            DamageInfo bossDamage = new DamageInfo(this, attackDamage, ElementType.Neutral);
            targetPlayer.TakeDamage(bossDamage);

            Debug.Log($"<color=orange>[BossCombatEntity] Boss attacked {targetPlayer.EntityName} for {attackDamage} damage!</color>");
        }

        public void ApplyBreakFromBT()
        {
            _isBroken = true;
            OnBreakStarted?.Invoke();
        }

        public void RemoveBreakFromBT()
        {
            _isBroken = false;
            currentBreakGauge = maxBreakGauge;
            OnBreakRecovered?.Invoke();
            OnBreakGaugeChanged?.Invoke(currentBreakGauge, maxBreakGauge);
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

        public void UseSpecialFromBT(int index)
        {
            IReadOnlyList<BossSkillSO> skillList = bossData.Skills;
            if (skillList.Count == 0 || index >= skillList.Count) return;
            BossSkillSO skill = skillList[index];
            skill.Execute(this, targetPlayer);
        }
    }
}
