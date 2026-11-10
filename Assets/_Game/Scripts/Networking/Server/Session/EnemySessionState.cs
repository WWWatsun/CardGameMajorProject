using System;
using UnityEngine;
using Game.Core.Entities;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Server.Session
{
    /// <summary>
    /// Quản lý trạng thái server của từng kẻ địch (Creep, Elite, Boss động) trên Host.
    /// </summary>
    public class EnemySessionState
    {
        public string EntityId { get; set; }
        public string DataId { get; set; }
        public string EnemyName { get; set; }
        public EnemyTier Tier { get; set; }
        public int FactionId { get; set; } = 1;
        public int CurrentHp { get; set; }
        public int MaxHp { get; set; }
        public int CurrentShield { get; set; }
        public float CurrentBreakGauge { get; set; }
        public float MaxBreakGauge { get; set; }
        public float BreakDuration { get; set; } = 3.5f;
        public float BreakMultiplier { get; set; } = 1.5f;
        public bool IsBroken { get; set; }
        public float BreakStunRemaining { get; set; }
        public float AttackTimerRemaining { get; set; }
        public float AttackInterval { get; set; } = 3.5f;
        public int AttackDamage { get; set; } = 8;
        public Vector3 Position { get; set; }
        public Color TintColor { get; set; } = Color.white;
        public float Scale { get; set; } = 1f;

        public bool IsAlive => CurrentHp > 0;

        public EnemySessionState(
            string entityId,
            string enemyName,
            EnemyTier tier,
            int maxHp,
            int attackDamage,
            float attackInterval,
            float maxBreakGauge,
            Vector3 position,
            Color tintColor,
            float scale,
            string dataId = "",
            float breakDuration = 3.5f,
            float breakMultiplier = 1.5f)
        {
            EntityId = entityId ?? "enemy_0";
            DataId = dataId ?? string.Empty;
            EnemyName = enemyName ?? "Enemy";
            Tier = tier;
            MaxHp = maxHp > 0 ? maxHp : 50;
            CurrentHp = MaxHp;
            CurrentShield = 0;
            AttackDamage = attackDamage > 0 ? attackDamage : 5;
            AttackInterval = attackInterval > 0 ? attackInterval : 3f;
            AttackTimerRemaining = AttackInterval;
            MaxBreakGauge = maxBreakGauge > 0 ? maxBreakGauge : 10f;
            BreakDuration = breakDuration > 0f ? breakDuration : 3.5f;
            BreakMultiplier = breakMultiplier > 0f ? breakMultiplier : 1.5f;
            CurrentBreakGauge = 0f;
            IsBroken = false;
            BreakStunRemaining = 0f;
            Position = position;
            TintColor = tintColor;
            Scale = scale > 0 ? scale : 1f;
        }

        public EnemyNetworkDto ToDto()
        {
            return new EnemyNetworkDto(
                EntityId,
                EnemyName,
                (int)Tier,
                CurrentHp,
                MaxHp,
                IsAlive,
                CurrentShield,
                CurrentBreakGauge,
                MaxBreakGauge,
                IsBroken,
                AttackTimerRemaining,
                AttackInterval,
                Position.x,
                Position.y,
                TintColor.r,
                TintColor.g,
                TintColor.b,
                Scale,
                DataId
            );
        }
    }
}
