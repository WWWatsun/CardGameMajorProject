using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Server.Session
{
    /// <summary>
    /// Quản lý trạng thái xác thực của Boss (HP, Shield, Break Gauge, Stun, Status Effects) trên Host-Server.
    /// </summary>
    public class BossSessionState
    {
        public string EntityId { get; set; }
        public string BossName { get; set; }
        public int FactionId { get; set; } = 1; // 1 = Enemy Team
        public int CurrentHp { get; set; }
        public int MaxHp { get; set; }
        public int CurrentShield { get; set; }
        public float CurrentBreakGauge { get; set; }
        public float MaxBreakGauge { get; set; }
        public bool IsBroken { get; set; }
        public float BreakStunRemaining { get; set; }
        public string CurrentIntentId { get; set; }
        public float AttackTimerRemaining { get; set; }
        public float AttackInterval { get; set; } = 4f;
        public Vector3 Position { get; set; }
        public bool IsAlive => CurrentHp > 0;

        private readonly Dictionary<StatusEffectType, float> _activeStatuses = new Dictionary<StatusEffectType, float>();
        public IReadOnlyDictionary<StatusEffectType, float> ActiveStatuses => _activeStatuses;

        public BossSessionState(string entityId, string bossName, int maxHp, int shield = 0, float maxBreakGauge = 100f)
        {
            EntityId = entityId ?? "boss_1";
            BossName = bossName ?? "Boss";
            MaxHp = maxHp > 0 ? maxHp : 1000;
            CurrentHp = MaxHp;
            CurrentShield = shield;
            MaxBreakGauge = maxBreakGauge > 0f ? maxBreakGauge : 100f;
            CurrentBreakGauge = MaxBreakGauge;
            IsBroken = false;
            BreakStunRemaining = 0f;
            CurrentIntentId = string.Empty;
            Position = Vector3.zero;
        }

        public bool HasStatus(StatusEffectType statusType)
        {
            return _activeStatuses.ContainsKey(statusType);
        }

        public void ApplyStatus(StatusEffectType statusType, float duration)
        {
            if (statusType == StatusEffectType.None || !IsAlive) return;

            if (_activeStatuses.ContainsKey(statusType))
            {
                _activeStatuses[statusType] = Mathf.Max(_activeStatuses[statusType], duration);
            }
            else
            {
                _activeStatuses[statusType] = duration;
            }
        }

        public void RemoveStatus(StatusEffectType statusType)
        {
            if (_activeStatuses.ContainsKey(statusType))
            {
                _activeStatuses.Remove(statusType);
            }
        }

        public void TickStatuses(float deltaTime, Action<StatusEffectType, float> onStatusTick = null)
        {
            if (deltaTime <= 0f || _activeStatuses.Count == 0) return;

            var toRemove = new List<StatusEffectType>();
            var keys = new List<StatusEffectType>(_activeStatuses.Keys);

            foreach (var key in keys)
            {
                float remaining = _activeStatuses[key] - deltaTime;
                if (remaining <= 0f)
                {
                    toRemove.Add(key);
                }
                else
                {
                    _activeStatuses[key] = remaining;
                    onStatusTick?.Invoke(key, remaining);
                }
            }

            foreach (var key in toRemove)
            {
                _activeStatuses.Remove(key);
            }
        }

        public BossNetworkDto ToDto()
        {
            var statusDtos = new StatusEffectNetworkDto[_activeStatuses.Count];
            int sIdx = 0;
            foreach (var kvp in _activeStatuses)
            {
                statusDtos[sIdx++] = new StatusEffectNetworkDto(kvp.Key, kvp.Value);
            }

            return new BossNetworkDto(
                EntityId,
                BossName,
                CurrentHp,
                MaxHp,
                CurrentShield,
                CurrentBreakGauge,
                MaxBreakGauge,
                IsBroken,
                BreakStunRemaining,
                CurrentIntentId,
                AttackTimerRemaining,
                AttackInterval,
                statusDtos
            );
        }
    }
}
