using System;
using Game.Core.Cards;

namespace Game.Networking.Shared.DTOs
{
    /// <summary>
    /// DTO đồng bộ trạng thái hiệu ứng (Buff / Debuff) của thực thể chiến đấu qua mạng.
    /// </summary>
    [Serializable]
    public struct StatusEffectNetworkDto
    {
        public StatusEffectType StatusType;
        public float RemainingDuration;
        public int Stacks;
        public float Value;

        public StatusEffectNetworkDto(StatusEffectType statusType, float remainingDuration, int stacks = 1, float value = 0f)
        {
            StatusType = statusType;
            RemainingDuration = remainingDuration;
            Stacks = stacks;
            Value = value;
        }
    }
}
