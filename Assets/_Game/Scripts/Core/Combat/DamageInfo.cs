using Game.Core.Cards;
using Game.Core.Interfaces;

namespace Game.Core.Combat
{
    public struct DamageInfo
    {
        public ICombatEntity Source { get; }
        public int Amount { get; }
        public ElementType Element { get; }
        public bool IsCritical { get; }
        public float BreakGaugeDamage { get; }

        public DamageInfo(ICombatEntity source, int amount, ElementType element = ElementType.Neutral, bool isCritical = false, float breakGaugeDamage = 0f)
        {
            Source = source;
            Amount = amount;
            Element = element;
            IsCritical = isCritical;
            BreakGaugeDamage = breakGaugeDamage;
        }
    }
}
