using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Combat;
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
    /// Kế thừa CombatEntityBase, hỗ trợ Break Gauge, tự động tấn công trên Host và nhận đòn từ Player.
    /// </summary>
    public class EnemyCombatEntity : CombatEntityBase
    {
        [Header("Enemy Data")]
        [SerializeField] private EnemyDataSO enemyData;
        [SerializeField] private EnemyTier enemyTier = EnemyTier.Creep;

        [Header("Combat Stats")]
        [SerializeField] private int attackDamage = 5;
        [SerializeField] private float attackInterval = 3.5f;
        [SerializeField] private float maxBreakGauge = 10f;
        [SerializeField] private float currentBreakGauge = 0f;
        [SerializeField] private bool isBroken = false;
        [SerializeField] private float breakDuration = 3.5f;

        [Header("Components")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private EntityVisualAnimator visualAnimator;
        [SerializeField] private EntityWorldHealthBarUI healthBarUI;

        private float _attackTimer = 0f;
        private float _breakTimer = 0f;

        public EnemyTier EnemyTier => enemyTier;
        public EnemyDataSO EnemyData => enemyData;
        public float AttackInterval => attackInterval;
        public int AttackDamage => attackDamage;
        public float MaxBreakGauge => maxBreakGauge;
        public float CurrentBreakGauge => currentBreakGauge;
        public bool IsBroken => isBroken;
        public float AttackTimerRemaining => _attackTimer;

        public event Action<float, float> OnBreakGaugeChanged;
        public event Action OnBreakStarted;
        public event Action OnBreakRecovered;
        public event Action<ICombatEntity> OnAttackTriggered;

        public void Initialize(EnemyDataSO data, string id, Vector3 spawnPosition)
        {
            enemyData = data;
            entityId = id;
            factionId = 1; // Enemy Team

            if (data != null)
            {
                entityName = data.EnemyName;
                enemyTier = data.EnemyTier;
                maxHp = data.MaxHp;
                currentHp = data.MaxHp;
                attackDamage = data.AttackDamage;
                attackInterval = data.AttackInterval;
                maxBreakGauge = data.BreakGauge;
                currentBreakGauge = 0f;
                isBroken = false;
                breakDuration = data.BreakDuration;
            }
            else
            {
                entityName = "Enemy";
                maxHp = 50;
                currentHp = 50;
            }

            transform.position = spawnPosition;
            _attackTimer = attackInterval;

            EnsureComponents();

            if (data != null)
            {
                transform.localScale = Vector3.one * data.VisualScale;
                if (data.EnemyArtwork != null && spriteRenderer != null)
                {
                    spriteRenderer.sprite = data.EnemyArtwork;
                }
                if (visualAnimator != null)
                {
                    visualAnimator.SetBaseColor(data.TintColor);
                }
                else if (spriteRenderer != null)
                {
                    spriteRenderer.color = data.TintColor;
                }
            }

            if (healthBarUI != null)
            {
                healthBarUI.BindCombatEntity(this);
                healthBarUI.SetEntityName(entityName);
                healthBarUI.UpdateFactionVisuals();
            }

            gameObject.SetActive(true);
            SetHealthDirectly(currentHp, forceNotify: true);
        }

        private void EnsureComponents()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visualAnimator == null) visualAnimator = GetComponent<EntityVisualAnimator>();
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
            // Chỉ Host chạy logic đếm timer tấn công và break stun
            if (!IsAlive) return;

            bool isHost = NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsHost;
            if (!isHost) return;

            if (isBroken)
            {
                _breakTimer -= Time.deltaTime;
                if (_breakTimer <= 0f)
                {
                    RecoverFromBreak();
                }
                return;
            }

            _attackTimer -= Time.deltaTime;
            if (_attackTimer <= 0f)
            {
                _attackTimer = attackInterval;
                PerformHostAttack();
            }
        }

        private void PerformHostAttack()
        {
            if (!IsAlive || isBroken) return;

            // Tìm một player ngẫu nhiên còn sống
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

            // Visual attack animation
            if (visualAnimator != null)
            {
                visualAnimator.PlayBossAttackAnimation(targetPlayer);
            }
            OnAttackTriggered?.Invoke(targetPlayer);

            // Gây sát thương lên player
            DamageInfo dmg = new DamageInfo(this, attackDamage, ElementType.Neutral, false, 0f);
            targetPlayer.TakeDamage(dmg);

            // Đồng bộ sang HostCombatSession để snapshot cập nhật máu player
            SyncDamageToHostSession(targetPlayer);
        }

        private void SyncDamageToHostSession(PlayerCombatEntity target)
        {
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
                            $"{entityName} attacked {target.EntityName}"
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
            Debug.Log($"<color=yellow>[EnemyCombatEntity] {entityName} ({entityId}) is STAGGERED!</color>");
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
