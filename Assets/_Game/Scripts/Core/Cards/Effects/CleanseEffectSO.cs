using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_Cleanse", menuName = "Game/Cards/Effects/Cleanse Effect", order = 14)]
    public class CleanseEffectSO : CardEffectSO
    {
        [Tooltip("If None, cleanses all standard harmful debuffs")]
        [SerializeField] private StatusEffectType specificStatusToCleanse = StatusEffectType.None;

        public StatusEffectType SpecificStatusToCleanse => specificStatusToCleanse;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (target == null || !target.IsAlive) return;

            if (specificStatusToCleanse != StatusEffectType.None)
            {
                target.RemoveStatus(specificStatusToCleanse);
            }
            else
            {
                // Cleanse standard crowd controls and damage-over-time debuffs
                target.RemoveStatus(StatusEffectType.Stun);
                target.RemoveStatus(StatusEffectType.Slow);
                target.RemoveStatus(StatusEffectType.Hypnosis);
                target.RemoveStatus(StatusEffectType.Burn);
                target.RemoveStatus(StatusEffectType.Bleed);
            }
        }
    }
}
