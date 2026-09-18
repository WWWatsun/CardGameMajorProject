using UnityEngine;
using NaughtyAttributes;
using Game.Core.Interfaces;

namespace Game.Core.Bosses
{
    /// <summary>
    /// Boss Skill: Regeneration
    /// The boss restores a portion of its own HP, either as a flat amount or as a
    /// percentage of its Maximum HP. Designed as a self-target skill
    /// (TargetType = BossSkillTargetType.TargetSelf).
    /// </summary>
    [CreateAssetMenu(fileName = "BossSkill_Regeneration", menuName = "Game/Bosses/Skills/Regeneration")]
    public class BossRegenerationSkillSO : BossSkillSO
    {
        [BoxGroup("Regeneration Settings")]
        [Tooltip("If checked, healAmount is treated as % of boss Max HP (e.g. 20 = 20%). " +
                 "If unchecked, healAmount is a flat HP value.")]
        [SerializeField] private bool isPercentOfMaxHp = true;

        [BoxGroup("Regeneration Settings")]
        [Tooltip("Amount to heal. Flat HP when isPercentOfMaxHp is false, percentage when true.")]
        [Min(0f)]
        [SerializeField] private float healAmount = 20f;

        // ── Public Properties ─────────────────────────────────────────────────
        public bool  IsPercentOfMaxHp => isPercentOfMaxHp;
        public float HealAmount       => healAmount;

        // ── Execute ───────────────────────────────────────────────────────────
        public override void Execute(ICombatEntity boss, ICombatEntity target)
        {
            // target here is the boss itself (TargetType = TargetSelf).
            if (target == null || !target.IsAlive) return;

            int amount;
            if (isPercentOfMaxHp)
            {
                amount = Mathf.RoundToInt(target.MaxHp * (healAmount / 100f));
            }
            else
            {
                amount = Mathf.RoundToInt(healAmount);
            }

            if (amount <= 0) return;

            boss.RestoreHealth(amount);

            Debug.Log($"<color=green>[BossSkill] Regeneration restored {amount} HP to {boss.EntityName} " +
                      $"({(isPercentOfMaxHp ? $"{healAmount}% MaxHP" : $"{healAmount} flat")}).</color>");
        }
    }
}

