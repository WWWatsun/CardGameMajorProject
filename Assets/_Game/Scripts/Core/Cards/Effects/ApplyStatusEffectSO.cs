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
            if (target == null || !target.IsAlive || statusEffect == null) return;

            // baseValue here acts as flat intensity (e.g. 30% slow magnitude, or 50% reflect ratio)
            target.ApplyStatus(statusEffect, duration, baseValue);
        }
    }
}
