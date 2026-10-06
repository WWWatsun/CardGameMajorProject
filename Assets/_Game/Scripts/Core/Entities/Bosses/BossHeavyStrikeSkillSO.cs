using UnityEngine;
using NaughtyAttributes;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Interfaces;
using Game.Gameplay.Combat.Entities;

namespace Game.Core.Bosses
{
    /// <summary>
    /// Boss Skill: Heavy Strike
    /// Deals a burst of heavy physical damage to the player, with a configurable
    /// damage multiplier on top of the boss's base attack and a large break-gauge hit.
    /// </summary>
    [CreateAssetMenu(fileName = "BossSkill_HeavyStrike", menuName = "Game/Bosses/Skills/Heavy Strike")]
    public class BossHeavyStrikeSkillSO : BossSkillSO
    {
        [BoxGroup("Heavy Strike Settings")]
        [Tooltip("Flat bonus damage dealt on top of the boss's normal attack value.")]
        [Min(0)]
        [SerializeField] private int bonusFlatDamage = 40;

        [BoxGroup("Heavy Strike Settings")]
        [Tooltip("Multiplier applied to the total damage (e.g. 2 = double damage).")]
        [Min(1f)]
        [SerializeField] private float damageMultiplier = 1.0f;

        [BoxGroup("Heavy Strike Settings")]
        [Tooltip("Element type for this hit.")]
        [SerializeField] private ElementType element = ElementType.Neutral;

        [BoxGroup("Heavy Strike Settings")]
        [Tooltip("Break gauge damage dealt to the player's Stagger / Break bar.")]
        [Min(0f)]
        [SerializeField] private float breakGaugeDamage = 30f;

        [BoxGroup("Heavy Strike Settings")]
        [Tooltip("If checked the hit is always treated as a Critical Strike.")]
        [SerializeField] private bool alwaysCritical = false;

        // ── Public Properties ─────────────────────────────────────────────────
        public int   BonusFlatDamage  => bonusFlatDamage;
        public float DamageMultiplier => damageMultiplier;
        public ElementType Element    => element;
        public float BreakGaugeDamage => breakGaugeDamage;
        public bool  AlwaysCritical   => alwaysCritical;

        // ── Execute ───────────────────────────────────────────────────────────
        public override void Execute(ICombatEntity boss, ICombatEntity target)
        {
            if (TargetType == BossSkillTargetType.TargetPlayer)
            {
                if (target == null || !target.IsAlive) return;

                // The boss itself doesn't expose its attack stat through ICombatEntity,
                // so Heavy Strike uses its own configurable bonusFlatDamage as the base.
                int rawDamage = Mathf.RoundToInt(bonusFlatDamage * damageMultiplier);
                DamageInfo info = new DamageInfo(boss, rawDamage, element, alwaysCritical, breakGaugeDamage);

                target.TakeDamage(info);

                Debug.Log($"<color=red>[BossSkill] Heavy Strike hit {target.EntityName} for {rawDamage} {element} damage " +
                          $"(crit={alwaysCritical}, breakDmg={breakGaugeDamage}).</color>");
            }

            if (TargetType == BossSkillTargetType.TargetAoEPlayer)
            {
                PlayerCombatEntity[] targets = Object.FindObjectsByType<PlayerCombatEntity>(FindObjectsSortMode.None);
                foreach (PlayerCombatEntity t in targets)
                {
                    if (t == null || !t.IsAlive) continue;
                    int rawDamage = Mathf.RoundToInt(bonusFlatDamage * damageMultiplier);
                    DamageInfo info = new DamageInfo(boss, rawDamage, element, alwaysCritical, breakGaugeDamage);
                    t.TakeDamage(info);

                    Debug.Log($"<color=red>[BossSkill] AOE Strike hit {t.EntityName} for {rawDamage} {element} damage " +
                      $"(crit={alwaysCritical}, breakDmg={breakGaugeDamage}).</color>");
                }
            }
        }
    }
}

