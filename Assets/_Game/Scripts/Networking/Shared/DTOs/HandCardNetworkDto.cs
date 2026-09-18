using System;

namespace Game.Networking.Shared.DTOs
{
    /// <summary>
    /// DTO đồng bộ thông tin của từng thẻ bài trên tay người chơi qua mạng.
    /// Mang dữ liệu quan trọng về thời gian hồi ban đầu (Initial Cooldown).
    /// </summary>
    [Serializable]
    public struct HandCardNetworkDto
    {
        public string InstanceId;
        public string CardId;
        public string CardName;
        public float CurrentInitialCooldown;
        public float TotalInitialCooldown;
        public bool IsReady;

        public HandCardNetworkDto(string instanceId, string cardId, string cardName, float currentCooldown, float totalCooldown, bool isReady)
        {
            InstanceId = instanceId ?? string.Empty;
            CardId = cardId ?? string.Empty;
            CardName = cardName ?? string.Empty;
            CurrentInitialCooldown = currentCooldown;
            TotalInitialCooldown = totalCooldown;
            IsReady = isReady;
        }
    }
}
