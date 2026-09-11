using Game.Core.Cards;
using Game.Core.Cards.Effects;
using Game.Core.Interfaces;

namespace Game.Gameplay.Combat
{
    /// <summary>
    /// Static validation rules for card targeting.
    /// Enforces:
    /// 1. Cannot damage a teammate or ally.
    /// 2. Cannot apply buffs, heals, or shields to an enemy / boss.
    /// 3. Self-only cards cannot be targeted onto others.
    /// </summary>
    public static class TargetValidationHelper
    {
        public struct ValidationResult
        {
            public bool IsValid;
            public string FailureReason;

            public static ValidationResult Success() => new ValidationResult { IsValid = true, FailureReason = string.Empty };
            public static ValidationResult Fail(string reason) => new ValidationResult { IsValid = false, FailureReason = reason };
        }

        public static ValidationResult Validate(CardDataSO card, ICombatEntity caster, ICombatEntity target)
        {
            if (card == null)
            {
                return ValidationResult.Fail("No card selected.");
            }

            if (caster != null && !caster.IsAlive)
            {
                return ValidationResult.Fail("You are defeated! Cannot play cards.");
            }

            if (target == null)
            {
                return ValidationResult.Fail("No target selected.");
            }

            if (!target.IsAlive)
            {
                return ValidationResult.Fail("Target is already defeated!");
            }

            bool isSameTeam = caster != null && target.FactionId == caster.FactionId;

            // Determine if the card is offensive (attacks, break gauge)
            bool isOffensive = (card.Type == CardType.Attack) || (card.TargetType == TargetType.SingleEnemy);
            if (!isOffensive && card.Effects != null)
            {
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    var eff = card.Effects[i];
                    if (eff is DamageEffectSO || eff is BreakGaugeEffectSO)
                    {
                        isOffensive = true;
                        break;
                    }
                }
            }

            // Rule 1: Cannot damage a teammate
            if (isOffensive && isSameTeam)
            {
                return ValidationResult.Fail("Cannot attack an ally!");
            }

            // Determine if the card is helpful (heal, shield, ally buffs)
            bool isHelpful = (card.TargetType == TargetType.SingleAlly) || (card.TargetType == TargetType.Self);
            if (!isHelpful && card.Effects != null)
            {
                for (int i = 0; i < card.Effects.Count; i++)
                {
                    var eff = card.Effects[i];
                    if (eff is HealEffectSO || eff is ShieldEffectSO)
                    {
                        isHelpful = true;
                        break;
                    }
                }
            }

            // Rule 2: Cannot apply buffs or heals to enemy/boss
            if (isHelpful && !isSameTeam)
            {
                return ValidationResult.Fail("Cannot apply buffs or healing to an enemy!");
            }

            // Rule 3: Self-only card restriction
            if (card.TargetType == TargetType.Self && target != caster)
            {
                return ValidationResult.Fail("This card can only target yourself!");
            }

            return ValidationResult.Success();
        }
    }
}
