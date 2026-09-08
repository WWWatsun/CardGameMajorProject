using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_CooldownModifier", menuName = "Game/Cards/Effects/Cooldown Modifier Effect", order = 17)]
    public class CooldownModifierEffectSO : CardEffectSO
    {
        [Tooltip("If true, instantly finishes the Initial Cooldown of cards in hand")]
        [SerializeField] private bool instantlyComplete = false;

        public bool InstantlyComplete => instantlyComplete;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            // Cooldown modifier is handled by player card hand / deck management systems
        }
    }
}
