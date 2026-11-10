using System;

namespace Game.Networking.Shared.DTOs
{
    /// <summary>
    /// DTO đồng bộ trạng thái kẻ địch (Creep, Elite, Boss động) qua mạng từ Host tới Client.
    /// </summary>
    [Serializable]
    public struct EnemyNetworkDto
    {
        public string EntityId;
        public string DataId;
        public string EnemyName;
        public int Tier; // 0 = Creep, 1 = EliteCreep, 2 = Boss
        public int CurrentHp;
        public int MaxHp;
        public bool IsAlive;
        public int CurrentShield;
        public float CurrentBreakGauge;
        public float MaxBreakGauge;
        public bool IsBroken;
        public float AttackTimerRemaining;
        public float AttackInterval;
        public float PosX;
        public float PosY;
        public float ColorR;
        public float ColorG;
        public float ColorB;
        public float Scale;

        public EnemyNetworkDto(
            string entityId,
            string enemyName,
            int tier,
            int currentHp,
            int maxHp,
            bool isAlive,
            int currentShield,
            float currentBreakGauge,
            float maxBreakGauge,
            bool isBroken,
            float attackTimerRemaining,
            float attackInterval,
            float posX,
            float posY,
            float colorR,
            float colorG,
            float colorB,
            float scale,
            string dataId = "")
        {
            EntityId = entityId ?? string.Empty;
            DataId = dataId ?? string.Empty;
            EnemyName = enemyName ?? string.Empty;
            Tier = tier;
            CurrentHp = currentHp;
            MaxHp = maxHp;
            IsAlive = isAlive;
            CurrentShield = currentShield;
            CurrentBreakGauge = currentBreakGauge;
            MaxBreakGauge = maxBreakGauge;
            IsBroken = isBroken;
            AttackTimerRemaining = attackTimerRemaining;
            AttackInterval = attackInterval;
            PosX = posX;
            PosY = posY;
            ColorR = colorR;
            ColorG = colorG;
            ColorB = colorB;
            Scale = scale;
        }
    }
}
