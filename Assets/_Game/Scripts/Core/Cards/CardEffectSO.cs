using UnityEngine;
using Game.Core.Interfaces;

namespace Game.Core.Cards
{
    /// <summary>
    /// Base class for all card effects.
    /// Note: Card effects do NOT have stat scaling (they use flat baseValue only).
    /// </summary>
    public abstract class CardEffectSO : ScriptableObject
    {
        [Tooltip("Flat base value for this effect (Damage, Heal, Duration, or Percentage)")]
        [SerializeField] protected float baseValue = 10f;

        public float BaseValue => baseValue;

        /// <summary>
        /// Executes effect logic on the given target entity on the authoritative server.
        /// </summary>
        public abstract void Execute(ICombatEntity caster, ICombatEntity target, EffectContext context);
    }
}
