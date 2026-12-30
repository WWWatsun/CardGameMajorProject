using System;

namespace Game.Networking.Shared.DTOs
{
    /// <summary>
    /// DTO đồng bộ trạng thái của một người chơi trong phiên đấu (1–4 players).
    /// </summary>
    [Serializable]
    public struct PlayerNetworkDto
    {
        public ulong ClientId;
        public string EntityId;
        public string PlayerName;
        public int CurrentHp;
        public int MaxHp;
        public int CurrentShield;
        public bool IsAlive;
        public int HandCount;
        public int DrawPileCount;
        public int DiscardPileCount;
        public HandCardNetworkDto[] HandCards;
        public StatusEffectNetworkDto[] ActiveStatuses;
        public int LeaderIndex;

        public PlayerNetworkDto(
            ulong clientId,
            string entityId,
            string playerName,
            int currentHp,
            int maxHp,
            int currentShield,
            bool isAlive,
            int handCount,
            int drawPileCount,
            int discardPileCount,
            HandCardNetworkDto[] handCards = null,
            StatusEffectNetworkDto[] activeStatuses = null,
            int leaderIndex = -1)
        {
            ClientId = clientId;
            EntityId = entityId ?? string.Empty;
            PlayerName = playerName ?? string.Empty;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            CurrentShield = currentShield;
            IsAlive = isAlive;
            HandCount = handCount;
            DrawPileCount = drawPileCount;
            DiscardPileCount = discardPileCount;
            HandCards = handCards ?? Array.Empty<HandCardNetworkDto>();
            ActiveStatuses = activeStatuses ?? Array.Empty<StatusEffectNetworkDto>();
            LeaderIndex = leaderIndex;
        }
    }
}
