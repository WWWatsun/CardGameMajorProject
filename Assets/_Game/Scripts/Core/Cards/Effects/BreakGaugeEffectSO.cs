using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_BreakGauge", menuName = "Game/Cards/Effects/Break Gauge Effect", order = 13)]
    public class BreakGaugeEffectSO : CardEffectSO
    {
        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (target == null || !target.IsAlive) return;

            // Gây điểm làm vỡ thế trận / Break Boss trực tiếp
            target.ApplyBreakDamage(baseValue);
        }
    }
}
