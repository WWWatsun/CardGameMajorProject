using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_ApplyStatus", menuName = "Game/Cards/Effects/Apply Status Effect", order = 12)]
    public class ApplyStatusEffectSO : CardEffectSO
    {
        [SerializeField] private StatusEffectSO statusEffect;
        [Tooltip("Duration of the status effect in seconds")]
        [SerializeField] private float duration = 3f;

        public StatusEffectSO StatusEffect => statusEffect;
        public float Duration => duration;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (statusEffect == null) return;

            // 1. Non-harmful / Beneficial effects block (deferred for future implementation)
            if (!statusEffect.IsHarmful)
            {
                // [EMPTY BLOCK]
                return;
            }

            // 2. Deliver negative effect to target(s)
            if (context?.Targets != null && context.Targets.Count > 0)
            {
                for (int i = 0; i < context.Targets.Count; i++)
                {
                    ApplyTo(context.Targets[i]);
                }
            }
            else
            {
                ApplyTo(target);
            }
        }

        private void ApplyTo(ICombatEntity entity)
        {
            if (entity != null && entity.IsAlive)
            {
                entity.ApplyStatus(statusEffect, duration, baseValue);
            }
        }
    }
}
