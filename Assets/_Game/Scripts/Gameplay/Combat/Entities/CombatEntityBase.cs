using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Interfaces;

namespace Game.Gameplay.Combat.Entities
{
    /// <summary>
    /// Base MonoBehaviour implementing ICombatEntity for combat units (Player, Boss, Minions).
    /// </summary>
    public abstract class CombatEntityBase : MonoBehaviour, ICombatEntity
    {
        [Header("Entity Info")]
        [SerializeField] protected string entityId = "entity_id";
        [SerializeField] protected string entityName = "Combat Entity";
        [SerializeField] protected int factionId = 0; // 0 = Player Team, 1 = Enemy Team

        [Header("Health & Stats")]
        [SerializeField] protected int maxHp = 100;
        [SerializeField] protected int currentHp = 100;

        protected readonly Dictionary<StatusEffectType, float> _activeStatuses = new Dictionary<StatusEffectType, float>();

        public string EntityId => entityId;
        public string EntityName => entityName;
        public bool IsAlive => currentHp > 0;
        public int CurrentHp => currentHp;
        public int MaxHp => maxHp;
        public int FactionId => factionId;
        public Vector3 Position => (this != null && gameObject != null) ? transform.position : Vector3.zero;
        public Transform Transform => (this != null && gameObject != null) ? transform : null;

        // Events
        public event Action<int, int> OnHealthChanged; // currentHp, maxHp
        public event Action<DamageInfo> OnDamageTaken;
        public event Action<int> OnHealed;
        public event Action OnDeath;

        public void SetEntityInfo(string id, string name)
        {
            if (!string.IsNullOrEmpty(id)) entityId = id;
            if (!string.IsNullOrEmpty(name)) entityName = name;
        }

        protected virtual void Awake()
        {
            if (currentHp <= 0 || currentHp > maxHp)
            {
                currentHp = maxHp;
            }
        }

        protected virtual void Start()
        {
            OnHealthChanged?.Invoke(currentHp, maxHp);
        }

        public virtual void TakeDamage(DamageInfo damageInfo)
        {
            if (!IsAlive) return;

            int damage = Mathf.Max(0, damageInfo.Amount);
            currentHp = Mathf.Max(0, currentHp - damage);

            OnDamageTaken?.Invoke(damageInfo);
            OnHealthChanged?.Invoke(currentHp, maxHp);

            if (damageInfo.BreakGaugeDamage > 0f)
            {
                ApplyBreakDamage(damageInfo.BreakGaugeDamage);
            }

            if (currentHp <= 0)
            {
                Die();
            }
        }

        public virtual void RestoreHealth(int amount)
        {
            if (!IsAlive || amount <= 0) return;

            int actualHeal = Mathf.Min(amount, maxHp - currentHp);
            currentHp += actualHeal;

            OnHealed?.Invoke(actualHeal);
            OnHealthChanged?.Invoke(currentHp, maxHp);
        }

        /// <summary>
        /// Đồng bộ trực tiếp HP từ Authoritative Server Snapshot (không gây sai lệch hay vòng lặp).
        /// </summary>
        public virtual void SetHealthDirectly(int newHp, bool forceNotify = false)
        {
            newHp = Mathf.Clamp(newHp, 0, maxHp);
            int damageTaken = currentHp - newHp;
            bool hpChanged = (currentHp != newHp);
            bool wasDead = !IsAlive;

            currentHp = newHp;

            if (newHp > 0 && wasDead)
            {
                Revive(newHp);
                return;
            }

            if (damageTaken > 0 && !wasDead)
            {
                OnDamageTaken?.Invoke(new DamageInfo(null, damageTaken, ElementType.Neutral));
            }

            if (hpChanged || forceNotify)
            {
                OnHealthChanged?.Invoke(currentHp, maxHp);
            }

            if (currentHp <= 0 && !wasDead)
            {
                Die();
            }
        }

        public virtual void Revive(int health = -1)
        {
            currentHp = health > 0 ? Mathf.Min(health, maxHp) : maxHp;
            _activeStatuses.Clear();
            gameObject.SetActive(true);

            var visualAnim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
            if (visualAnim != null)
            {
                visualAnim.ResetVisualState(forceRevive: true);
            }

            OnHealthChanged?.Invoke(currentHp, maxHp);
        }

        public virtual void ApplyBreakDamage(float breakDamage)
        {
            // Default entities might not have break gauges, overridden in Boss
        }

        public virtual void ApplyStatus(StatusEffectSO statusEffect, float duration, float flatValue)
        {
            if (statusEffect == null || !IsAlive) return;

            _activeStatuses[statusEffect.StatusType] = duration;
        }

        public virtual void RemoveStatus(StatusEffectType statusType)
        {
            if (_activeStatuses.ContainsKey(statusType))
            {
                _activeStatuses.Remove(statusType);
            }
        }

        public virtual bool HasStatus(StatusEffectType statusType)
        {
            return _activeStatuses.ContainsKey(statusType);
        }

        protected virtual void Die()
        {
            OnDeath?.Invoke();
            Debug.Log($"[{EntityName}] has been defeated.");
        }
    }
}
