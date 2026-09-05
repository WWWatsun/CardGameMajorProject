using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_Heal", menuName = "Game/Cards/Effects/Heal Effect", order = 11)]
    public class HealEffectSO : CardEffectSO
    {
        [Tooltip("If checked, baseValue is treated as a percentage of Target Max HP (e.g. 25 = 25% Max HP). If unchecked, baseValue is flat HP.")]
        [SerializeField] private bool isPercentOfMaxHp = false;

        public bool IsPercentOfMaxHp => isPercentOfMaxHp;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (target == null || !target.IsAlive) return;

            int healAmount;
            if (isPercentOfMaxHp)
            {
                healAmount = Mathf.RoundToInt(target.MaxHp * (baseValue / 100f));
            }
            else
            {
                healAmount = Mathf.RoundToInt(baseValue);
            }

            if (healAmount > 0)
            {
                target.RestoreHealth(healAmount);
            }
        }
    }
}
