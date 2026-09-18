using System;
using UnityEngine;

namespace Game.Networking.Shared.DTOs
{
    public enum CombatEventType : byte
    {
        DamageDealt = 1,
        HealApplied = 2,
        ShieldApplied = 3,
        StatusApplied = 4,
        StatusRemoved = 5,
        CardPlayed = 6,
        BossBreakTriggered = 7,
        BossBreakRecovered = 8,
        EntityDied = 9
    }

    /// <summary>
    /// DTO đại diện cho các sự kiện chiến đấu diễn ra trong một server tick.
    /// Dùng để Client kích hoạt VFX/SFX, floating combat text và camera shake.
    /// </summary>
    [Serializable]
    public struct CombatEventDto
    {
        public CombatEventType EventType;
        public string SourceEntityId;
        public string TargetEntityId;
        public int Value;
        public string MetaData;
        public Vector3 Position;

        public CombatEventDto(CombatEventType eventType, string sourceEntityId, string targetEntityId, int value = 0, string metaData = "", Vector3 position = default)
        {
            EventType = eventType;
            SourceEntityId = sourceEntityId ?? string.Empty;
            TargetEntityId = targetEntityId ?? string.Empty;
            Value = value;
            MetaData = metaData ?? string.Empty;
            Position = position;
        }
    }
}
