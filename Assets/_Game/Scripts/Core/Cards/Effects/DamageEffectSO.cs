using UnityEngine;
using Game.Core.Combat;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_Damage", menuName = "Game/Cards/Effects/Damage Effect", order = 10)]
    public class DamageEffectSO : CardEffectSO
    {
        [SerializeField] private ElementType element = ElementType.Neutral;
        [Tooltip("Points applied towards breaking/staggering boss defense (Break / Weakness gauge)")]
        [SerializeField] private float breakGaugeDamage = 5f;

        public ElementType Element => element;
        public float BreakGaugeDamage => breakGaugeDamage;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (target == null || !target.IsAlive) return;

            // Flat damage calculation with no stat scaling
            int finalDamage = Mathf.RoundToInt(baseValue);
            DamageInfo damageInfo = new DamageInfo(caster, finalDamage, element, false, breakGaugeDamage);
            target.TakeDamage(damageInfo);
        }
    }
}
