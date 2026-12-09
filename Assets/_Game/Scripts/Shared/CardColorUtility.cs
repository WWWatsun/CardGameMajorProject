using System.Text;
using UnityEngine;
using Game.Core.Cards.Effects;

namespace Game.Core.Cards
{
    /// <summary>
    /// Shared color palette and rich-text formatting helpers for cards, elements, and effects.
    /// </summary>
    public static class CardColorUtility
    {
        public static Color GetElementColor(ElementType element)
        {
            return element switch
            {
                ElementType.Fire => new Color32(0xE5, 0x00, 0x00, 0xFF),    // #E50000
                ElementType.Light => new Color32(0xFF, 0xD1, 0x1A, 0xFF),   // #FFD11A
                ElementType.Earth => new Color32(0xFF, 0x7B, 0x1A, 0xFF),   // #FF7B1A
                ElementType.Water => new Color32(0x00, 0x4C, 0xE5, 0xFF),   // #004CE5
                ElementType.Air => new Color32(0x1A, 0xFF, 0xA3, 0xFF),     // #1AFFA3
                ElementType.Dark => new Color32(0x8D, 0x00, 0xE5, 0xFF),    // #8D00E5
                _ => new Color(0.70f, 0.75f, 0.80f, 1f)                     // Neutral Silver
            };
        }

        public static Color GetElementDarkBackground(ElementType element)
        {
            Color c = GetElementColor(element);
            return new Color(
                Mathf.Lerp(0.08f, c.r, 0.25f),
                Mathf.Lerp(0.09f, c.g, 0.25f),
                Mathf.Lerp(0.13f, c.b, 0.25f),
                1f);
        }

        public static string GetElementHex(ElementType element)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(GetElementColor(element));
        }

        public static string GetElementDisplayName(ElementType element)
        {
            return element switch
            {
                ElementType.Fire => "Fire",
                ElementType.Light => "Light",
                ElementType.Earth => "Earth",
                ElementType.Water => "Water",
                ElementType.Air => "Air",
                ElementType.Dark => "Dark",
                _ => "Neutral"
            };
        }

        public static Color GetRarityColor(CardRarity rarity)
        {
            return rarity switch
            {
                CardRarity.Common => new Color(0.75f, 0.75f, 0.75f, 1f),
                CardRarity.Uncommon => new Color(0.30f, 0.85f, 0.40f, 1f),
                CardRarity.Rare => new Color(0.20f, 0.65f, 1.00f, 1f),
                CardRarity.Epic => new Color(0.75f, 0.35f, 0.95f, 1f),
                CardRarity.Legendary => new Color(1.00f, 0.72f, 0.10f, 1f),
                _ => Color.white
            };
        }

        public static string GetRarityHex(CardRarity rarity)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(GetRarityColor(rarity));
        }

        public static Color GetCardTypeColor(CardType type)
        {
            return type switch
            {
                CardType.Attack => new Color(1.00f, 0.42f, 0.42f, 1f),
                CardType.Skill => new Color(0.40f, 0.75f, 1.00f, 1f),
                CardType.Power => new Color(1.00f, 0.80f, 0.25f, 1f),
                CardType.Summon => new Color(0.80f, 0.52f, 1.00f, 1f),
                CardType.Status => new Color(0.65f, 0.65f, 0.65f, 1f),
                _ => Color.white
            };
        }

        public static string FormatTargetType(TargetType targetType)
        {
            return targetType switch
            {
                TargetType.Self => "Self",
                TargetType.SingleEnemy => "Single Enemy",
                TargetType.AllEnemies => "All Enemies",
                TargetType.SingleAlly => "Single Ally",
                TargetType.AllAllies => "All Allies",
                TargetType.LowestHpAlly => "Lowest HP Ally",
                TargetType.GroundArea => "Ground Area (AoE)",
                TargetType.DirectionalLine => "Directional Line",
                TargetType.RandomEnemy => "Random Enemy",
                _ => targetType.ToString()
            };
        }

        /// <summary>
        /// Builds a readable multi-line rich-text summary of every CardEffectSO attached to a card.
        /// </summary>
        public static string FormatCardEffects(CardDataSO card)
        {
            if (card == null || card.Effects == null || card.Effects.Count == 0)
            {
                return "<color=#99AABB>No mechanical effect entries configured.</color>";
            }

            var sb = new StringBuilder();
            for (int i = 0; i < card.Effects.Count; i++)
            {
                var effect = card.Effects[i];
                if (effect == null) continue;

                if (sb.Length > 0) sb.AppendLine();
                sb.Append("• ");
                sb.Append(FormatSingleEffect(effect));
            }

            return sb.Length > 0 ? sb.ToString() : "<color=#99AABB>No mechanical effect entries configured.</color>";
        }

        private static string FormatSingleEffect(CardEffectSO effect)
        {
            if (effect is ShieldBashEffectSO bash)
            {
                string capStr = bash.MaxShieldCap > 0 ? $" (cap {bash.MaxShieldCap})" : " (uncapped)";
                string breakStr = bash.BreakGaugeDamage > 0 ? $" <color=#FFD166>[Break +{bash.BreakGaugeDamage:0}]</color>" : "";
                return $"<b>Shield Bash:</b> Deal damage equal to Shield{capStr}, min <b>{bash.BaseValue:0}</b>.{breakStr}";
            }

            if (effect is DamageEffectSO dmg)
            {
                string elHex = GetElementHex(dmg.Element);
                string elName = GetElementDisplayName(dmg.Element);
                string breakStr = dmg.BreakGaugeDamage > 0 ? $" <color=#FFD166>[Break +{dmg.BreakGaugeDamage:0}]</color>" : "";
                return $"<b>Damage:</b> Deal <b><color={elHex}>{dmg.BaseValue:0} {elName}</color></b> damage.{breakStr}";
            }

            if (effect is HealEffectSO heal)
            {
                string amt = heal.IsPercentOfMaxHp ? $"{heal.BaseValue:0}% Max HP" : $"{heal.BaseValue:0} HP";
                return $"<b>Heal:</b> Restore <color=#55FF88><b>{amt}</b></color>.";
            }

            if (effect is ShieldEffectSO shield)
            {
                string dur = shield.Duration > 0f ? $" for {shield.Duration:0.#}s" : " (permanent)";
                return $"<b>Shield:</b> Grant <color=#70D6FF><b>{shield.BaseValue:0} Shield</b></color>{dur}.";
            }

            if (effect is ApplyStatusEffectSO statusEff)
            {
                if (statusEff.StatusEffect == null)
                {
                    return $"<b>Status:</b> Apply status for {statusEff.Duration:0.#}s.";
                }

                string sName = string.IsNullOrEmpty(statusEff.StatusEffect.StatusName)
                    ? statusEff.StatusEffect.StatusType.ToString()
                    : statusEff.StatusEffect.StatusName;
                string colorHex = statusEff.StatusEffect.IsHarmful ? "#FF8A80" : "#80FFDB";
                string valPart = statusEff.BaseValue > 0f ? $" (Power {statusEff.BaseValue:0.#})" : "";
                string descPart = !string.IsNullOrEmpty(statusEff.StatusEffect.Description)
                    ? $"\n   <color=#AABBCC><i>{statusEff.StatusEffect.Description}</i></color>"
                    : "";
                return $"<b>Status:</b> Apply <color={colorHex}><b>{sName}</b></color>{valPart} for <b>{statusEff.Duration:0.#}s</b>.{descPart}";
            }

            if (effect is BreakGaugeEffectSO breakEff)
            {
                return $"<b>Break:</b> Deal <color=#FFD166><b>{breakEff.BaseValue:0}</b></color> Break gauge damage.";
            }

            if (effect is CleanseEffectSO cleanse)
            {
                string targetStatus = cleanse.SpecificStatusToCleanse == StatusEffectType.None
                    ? "all standard debuffs"
                    : cleanse.SpecificStatusToCleanse.ToString();
                return $"<b>Cleanse:</b> Remove <color=#80FFDB><b>{targetStatus}</b></color>.";
            }

            if (effect is CooldownModifierEffectSO cd)
            {
                if (cd.InstantlyComplete)
                {
                    return "<b>Cooldown:</b> <color=#66EEFF><b>Instantly complete</b></color> hand card cooldowns.";
                }

                return cd.BaseValue > 0f
                    ? $"<b>Cooldown:</b> Reduce hand cooldowns by <color=#66EEFF><b>{cd.BaseValue:0.#}s</b></color>."
                    : "<b>Cycle / Cooldown:</b> Cycles cards in hand.";
            }

            if (effect is SummonEffectSO summon)
            {
                string dur = summon.Duration > 0f ? $" for <b>{summon.Duration:0.#}s</b>" : "";
                return $"<b>Summon:</b> Summon allied unit{dur}.";
            }

            return $"<b>{effect.GetType().Name}:</b> Value {effect.BaseValue:0.#}";
        }
    }
}
