using System;

namespace Game.Networking.Shared.DTOs
{
    /// <summary>
    /// DTO trạng thái toàn cục của trận đấu (World State Snapshot) được Host-Server đóng gói và phát thanh (broadcast) theo chu kỳ.
    /// Đảm bảo tính nhất quán (Authoritative State) trên tất cả các Client.
    /// </summary>
    [Serializable]
    public struct GameSnapshotDto
    {
        public ulong ServerTick;
        public float ServerTime;
        public PlayerNetworkDto[] Players;
        public BossNetworkDto Boss;
        public EnemyNetworkDto[] Enemies;
        public CombatEventDto[] Events;

        public GameSnapshotDto(ulong serverTick, float serverTime, PlayerNetworkDto[] players, BossNetworkDto boss, CombatEventDto[] events = null, EnemyNetworkDto[] enemies = null)
        {
            ServerTick = serverTick;
            ServerTime = serverTime;
            Players = players ?? Array.Empty<PlayerNetworkDto>();
            Boss = boss;
            Events = events ?? Array.Empty<CombatEventDto>();
            Enemies = enemies ?? Array.Empty<EnemyNetworkDto>();
        }
    }
}
