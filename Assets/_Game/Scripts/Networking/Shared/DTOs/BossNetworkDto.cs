using System;

namespace Game.Networking.Shared.DTOs
{
    /// <summary>
    /// DTO đồng bộ trạng thái Boss (HP, Shield, Break Gauge, Intent, Status Effects) qua mạng.
    /// </summary>
    [Serializable]
    public struct BossNetworkDto
    {
        public string EntityId;
        public string BossName;
        public int CurrentHp;
        public int MaxHp;
        public int CurrentShield;
        public float CurrentBreakGauge;
        public float MaxBreakGauge;
        public bool IsBroken;
        public float BreakStunRemaining;
        public string CurrentIntentId;
        public float AttackTimerRemaining;
        public float AttackInterval;
        public StatusEffectNetworkDto[] ActiveStatuses;

        public BossNetworkDto(
            string entityId,
            string bossName,
            int currentHp,
            int maxHp,
            int currentShield,
            float currentBreakGauge,
            float maxBreakGauge,
            bool isBroken,
            float breakStunRemaining,
            string currentIntentId = "",
            float attackTimerRemaining = 0f,
            float attackInterval = 4f,
            StatusEffectNetworkDto[] activeStatuses = null)
        {
            EntityId = entityId ?? string.Empty;
            BossName = bossName ?? string.Empty;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            CurrentShield = currentShield;
            CurrentBreakGauge = currentBreakGauge;
            MaxBreakGauge = maxBreakGauge;
            IsBroken = isBroken;
            BreakStunRemaining = breakStunRemaining;
            CurrentIntentId = currentIntentId ?? string.Empty;
            AttackTimerRemaining = attackTimerRemaining;
            AttackInterval = attackInterval;
            ActiveStatuses = activeStatuses ?? Array.Empty<StatusEffectNetworkDto>();
        }
    }
}
