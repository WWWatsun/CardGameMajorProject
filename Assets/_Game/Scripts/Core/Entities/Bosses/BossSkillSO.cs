using UnityEngine;
using NaughtyAttributes;
using Game.Core.Interfaces;

namespace Game.Core.Bosses
{
    /// <summary>
    /// Abstract base ScriptableObject template for all Boss Skills.
    /// Create a concrete subclass for each unique skill type (damage, heal, buff, debuff, etc.).
    /// </summary>
    public abstract class BossSkillSO : ScriptableObject
    {
        // ── Identity ──────────────────────────────────────────────────────────
        [BoxGroup("1. Identity")]
        [SerializeField] private string skillId;
        [BoxGroup("1. Identity")]
        [SerializeField] private string skillName;
        [BoxGroup("1. Identity"), ResizableTextArea]
        [SerializeField] private string description;
        [BoxGroup("1. Identity")]
        [ShowAssetPreview]
        [SerializeField] private Sprite icon;

        // ── Timing ────────────────────────────────────────────────────────────
        [BoxGroup("2. Timing")]
        [Tooltip("Seconds between successive uses of this skill. 0 = no cooldown.")]
        [Min(0f)]
        [SerializeField] private float cooldown = 8f;

        [BoxGroup("2. Timing")]
        [Tooltip("Delay (seconds) between the skill being triggered and its effect landing. Use for telegraphing.")]
        [Min(0f)]
        [SerializeField] private float castTime = 0.5f;

        // ── Targeting ─────────────────────────────────────────────────────────
        [BoxGroup("3. Targeting")]
        [Tooltip("Who should this skill affect?")]
        [SerializeField] private BossSkillTargetType targetType = BossSkillTargetType.TargetPlayer;

        // ── Visuals / SFX ─────────────────────────────────────────────────────
        [BoxGroup("4. Visuals & SFX")]
        [SerializeField] private GameObject castVfxPrefab;
        [BoxGroup("4. Visuals & SFX")]
        [SerializeField] private GameObject impactVfxPrefab;
        [BoxGroup("4. Visuals & SFX")]
        [SerializeField] private AudioClip castSound;
        [BoxGroup("4. Visuals & SFX")]
        [SerializeField] private AudioClip impactSound;

        // ── Public Properties ─────────────────────────────────────────────────
        public string SkillId          => skillId;
        public string SkillName        => skillName;
        public string Description      => description;
        public Sprite Icon             => icon;
        public float  Cooldown         => cooldown;
        public float  CastTime         => castTime;
        public BossSkillTargetType TargetType => targetType;
        public GameObject CastVfxPrefab    => castVfxPrefab;
        public GameObject ImpactVfxPrefab  => impactVfxPrefab;
        public AudioClip  CastSound        => castSound;
        public AudioClip  ImpactSound      => impactSound;

        // ── Abstract API ──────────────────────────────────────────────────────
        /// <summary>
        /// Execute the skill. Called by BossCombatEntity once cooldown is ready and cast-time has elapsed.
        /// </summary>
        /// <param name="boss">The boss that owns and casts this skill.</param>
        /// <param name="target">The resolved ICombatEntity target (player or self).</param>
        public abstract void Execute(ICombatEntity boss, ICombatEntity target);

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(skillId))
                skillId = name;
        }
#endif
    }

    /// <summary>Who the skill resolves its target as.</summary>
    public enum BossSkillTargetType
    {
        /// <summary>Affects one player.</summary>
        TargetPlayer,
        ///<summary>Affects all the players</summary>
        TargetAoEPlayer,
        /// <summary>Affects the boss itself (self-buff, self-heal, etc.).</summary>
        TargetSelf,
    }
}

