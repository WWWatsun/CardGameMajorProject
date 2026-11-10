using UnityEngine;
using Game.Core.Cards;
using Game.Core.Combat;

namespace Game.Core.Interfaces
{
    public interface ICombatEntity
    {
        string EntityId { get; }
        string EntityName { get; }
        bool IsAlive { get; }
        int CurrentHp { get; }
        int MaxHp { get; }
        int CurrentShield { get; }
        int FactionId { get; } // 0 = Player Team, 1 = Enemy Team, etc.
        Vector3 Position { get; }
        Transform Transform { get; }

        void TakeDamage(DamageInfo damageInfo);
        void RestoreHealth(int amount);
        void ApplyBreakDamage(float breakDamage);
        void ApplyStatus(StatusEffectSO statusEffect, float duration, float flatValue);
        void RemoveStatus(StatusEffectType statusType);
        bool HasStatus(StatusEffectType statusType);
    }
}
