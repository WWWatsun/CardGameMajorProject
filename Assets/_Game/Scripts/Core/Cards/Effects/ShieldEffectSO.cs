using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards.Effects
{
    [CreateAssetMenu(fileName = "Effect_Shield", menuName = "Game/Cards/Effects/Shield Effect", order = 16)]
    public class ShieldEffectSO : CardEffectSO
    {
        [Tooltip("Optional status effect asset to represent this shield in the entity status bar")]
        [SerializeField] private StatusEffectSO shieldStatus;
        [Tooltip("Duration of the shield in seconds (0 = permanent until broken or combat ends)")]
        [SerializeField] private float duration = 10f;

        public StatusEffectSO ShieldStatus => shieldStatus;
        public float Duration => duration;

        public override void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context)
        {
            if (target == null || !target.IsAlive) return;

            if (shieldStatus != null)
            {
                target.ApplyStatus(shieldStatus, duration, baseValue);
            }
        }
    }
}
