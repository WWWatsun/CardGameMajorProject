using System;
using System.Collections;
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
        protected readonly Dictionary<StatusEffectType, Coroutine> _activeDotCoroutines = new Dictionary<StatusEffectType, Coroutine>();

        public string EntityId => entityId;
        public string EntityName => entityName;
        public bool IsAlive => currentHp > 0;
        public int CurrentHp => currentHp;
        public int MaxHp => maxHp;
        public virtual int CurrentShield => _activeStatuses.TryGetValue(StatusEffectType.Shield, out float val) ? Mathf.Max(0, Mathf.RoundToInt(val)) : 0;
        public int FactionId => factionId;
        public Vector3 Position => (this != null && gameObject != null) ? transform.position : Vector3.zero;
        public Transform Transform => (this != null && gameObject != null) ? transform : null;
        public IReadOnlyDictionary<StatusEffectType, float> ActiveStatuses => _activeStatuses;
        public IReadOnlyDictionary<StatusEffectType, float> StatusValues => _activeStatuses;

        // Events
        public event Action<int, int> OnHealthChanged; // currentHp, maxHp
        public event Action<int> OnShieldChanged; // currentShield
        public event Action<StatusEffectType, float> OnStatusChanged; // statusType, value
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

            // Khấu trừ vào Shield nếu có trước khi trừ vào HP
            if (damage > 0 && CurrentShield > 0)
            {
                int absorbed = Mathf.Min(CurrentShield, damage);
                int remainingShield = CurrentShield - absorbed;
                damage -= absorbed;

                if (remainingShield > 0)
                {
                    _activeStatuses[StatusEffectType.Shield] = remainingShield;
                }
                else
                {
                    _activeStatuses.Remove(StatusEffectType.Shield);
                }
                OnShieldChanged?.Invoke(remainingShield);
                OnStatusChanged?.Invoke(StatusEffectType.Shield, remainingShield);
            }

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

        /// <summary>
        /// Đồng bộ trực tiếp giá trị Shield (khiên chắn) và cập nhật status dictionary.
        /// </summary>
        public virtual void SetShieldDirectly(int newShield)
        {
            newShield = Mathf.Clamp(newShield, 0, Mathf.Max(0, maxHp));
            if (newShield > 0)
            {
                _activeStatuses[StatusEffectType.Shield] = newShield;
            }
            else
            {
                _activeStatuses.Remove(StatusEffectType.Shield);
            }
            OnShieldChanged?.Invoke(newShield);
            OnStatusChanged?.Invoke(StatusEffectType.Shield, newShield);
        }

        public virtual void Revive(int health = -1)
        {
            currentHp = health > 0 ? Mathf.Min(health, maxHp) : maxHp;
            StopAllDots();
            _activeStatuses.Clear();
            gameObject.SetActive(true);

            var visualAnim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
            if (visualAnim != null)
            {
                visualAnim.ResetVisualState(forceRevive: true);
            }

            OnHealthChanged?.Invoke(currentHp, maxHp);
            OnShieldChanged?.Invoke(0);
        }

        public virtual void ApplyBreakDamage(float breakDamage)
        {
            // Default entities might not have break gauges, overridden in Boss
        }

        public virtual void ApplyStatus(StatusEffectSO statusEffect, float duration, float flatValue)
        {
            if (statusEffect == null || !IsAlive) return;

            float val = flatValue > 0f ? flatValue : duration;
            if (statusEffect.StatusType == StatusEffectType.Shield)
            {
                float curShield = _activeStatuses.TryGetValue(StatusEffectType.Shield, out float existingShield) ? existingShield : 0f;
                float clampedShield = Mathf.Clamp(curShield + (flatValue > 0f ? flatValue : 0f), 0f, Mathf.Max(0, maxHp));
                _activeStatuses[StatusEffectType.Shield] = clampedShield;
            }
            else
            {
                _activeStatuses[statusEffect.StatusType] = val;
            }

            OnStatusChanged?.Invoke(statusEffect.StatusType, _activeStatuses[statusEffect.StatusType]);
            if (statusEffect.StatusType == StatusEffectType.Shield)
            {
                OnShieldChanged?.Invoke(CurrentShield);
            }

            // Handle the 3 DoT effects: Burn, Poison, Bleed
            if (IsDotStatus(statusEffect.StatusType))
            {
                StartDot(statusEffect, duration, flatValue);
            }
        }

        public virtual void RemoveStatus(StatusEffectType statusType)
        {
            if (_activeDotCoroutines.TryGetValue(statusType, out var routine) && routine != null)
            {
                StopCoroutine(routine);
                _activeDotCoroutines.Remove(statusType);
            }

            if (_activeStatuses.ContainsKey(statusType))
            {
                _activeStatuses.Remove(statusType);
                OnStatusChanged?.Invoke(statusType, 0f);
                if (statusType == StatusEffectType.Shield)
                {
                    OnShieldChanged?.Invoke(0);
                }
            }
        }

        public virtual bool HasStatus(StatusEffectType statusType)
        {
            return _activeStatuses.ContainsKey(statusType);
        }

        #region Damage Over Time (DoT) System

        private void StartDot(StatusEffectSO statusEffect, float duration, float flatValue)
        {
            if (!gameObject.activeInHierarchy) return;

            StatusEffectType type = statusEffect.StatusType;

            // If already ticking, stop the previous routine so the duration refreshes
            if (_activeDotCoroutines.TryGetValue(type, out var existing) && existing != null)
            {
                StopCoroutine(existing);
            }

            _activeDotCoroutines[type] = StartCoroutine(DotRoutine(statusEffect, duration, flatValue));
        }

        private IEnumerator DotRoutine(StatusEffectSO statusEffect, float duration, float flatValue)
        {
            float elapsed = 0f;
            float interval = statusEffect.TickInterval > 0f ? statusEffect.TickInterval : 1f;
            int tickDamage = Mathf.Max(1, Mathf.RoundToInt(flatValue > 0f ? flatValue : 5f));
            ElementType element = GetDotElement(statusEffect.StatusType);

            while (elapsed < duration && IsAlive)
            {
                yield return new WaitForSeconds(interval);
                elapsed += interval;

                if (!IsAlive) break;

                // Deal periodic DoT damage directly to this entity
                TakeDamage(new DamageInfo(null, tickDamage, element, false, 0f));
                Debug.Log($"<color=#ff4444>[DoT Tick] {EntityName} took {tickDamage} {element} dmg from {statusEffect.StatusType} ({elapsed:F1}/{duration:F1}s)</color>");
            }

            _activeDotCoroutines.Remove(statusEffect.StatusType);
            RemoveStatus(statusEffect.StatusType);
        }

        protected virtual void StopAllDots()
        {
            foreach (var routine in _activeDotCoroutines.Values)
            {
                if (routine != null) StopCoroutine(routine);
            }
            _activeDotCoroutines.Clear();
        }

        private static bool IsDotStatus(StatusEffectType type)
        {
            return type == StatusEffectType.Burn ||
                   type == StatusEffectType.Poison ||
                   type == StatusEffectType.Bleed;
        }

        private static ElementType GetDotElement(StatusEffectType type)
        {
            switch (type)
            {
                case StatusEffectType.Burn: return ElementType.Fire;
                case StatusEffectType.Poison: return ElementType.Earth;
                default: return ElementType.Neutral; // Bleed / Physical
            }
        }

        #endregion

        protected virtual void Die()
        {
            StopAllDots();
            OnDeath?.Invoke();
            Debug.Log($"[{EntityName}] has been defeated.");
        }
    }
}
