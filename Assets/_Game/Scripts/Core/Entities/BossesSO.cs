using System.Collections.Generic;
using Game.Core.Bosses;
using Game.Core.Cards;
using NaughtyAttributes;
using UnityEngine;

namespace Game.Core.Entites
{
    [CreateAssetMenu(fileName = "BossesSO", menuName = "Game/Bosses/BossData")]
    public class BossesSO : ScriptableObject
    {
        [BoxGroup("1. Identification")]
        [SerializeField] string bossId;
        [BoxGroup("1. Identification")]
        [SerializeField] string bossName;
        [BoxGroup("1. Identification"), ResizableTextArea]
        [SerializeField] string description;
        [BoxGroup("1. Identification")]
        [SerializeField] Sprite bossArtwork;

        [BoxGroup("2. Boss Stats")]
        [SerializeField] int bossHp;
        [BoxGroup("2. Boss Stats")]
        [SerializeField] int bossAtk;
        [BoxGroup("2. Boss Stats")]
        [SerializeField] float bossAttackIntervals;
        [BoxGroup("2. Boss Stats")]
        [SerializeField] int bossBreakGauge;
        [BoxGroup("2. Boss Stats")]
        [SerializeField] float bossBreakDuration;
        [BoxGroup("2. Boss Stats")]
        [SerializeField] float bossBreakMultiplier;
        [BoxGroup("2. Boss Stats")]
        [SerializeField] ElementType element = ElementType.Neutral;

        [BoxGroup("3. Boss Skills")]
        [Tooltip("Assign BossSkillSO assets here. Each skill will be available for the boss to use in combat.")]
        [SerializeField] private List<BossSkillSO> skills = new List<BossSkillSO>();

        [BoxGroup("4. Visuals and Sounds Effects")]
        [SerializeField] Color tintColor = Color.white;
        [BoxGroup("4. Visuals and Sounds Effects")]
        [SerializeField] float visualScale = 1.6f;
        [BoxGroup("4. Visuals and Sounds Effects")]
        [Tooltip("Assign an AnimatorOverrideController (inheriting from BaseCharacter) for this boss's animations.")]
        [SerializeField] RuntimeAnimatorController animatorController;
        [BoxGroup("4. Visuals and Sounds Effects")]
        [SerializeField] GameObject castVfxPrefab;
        [BoxGroup("4. Visuals and Sounds Effects")]
        [SerializeField] GameObject impactVfxPrefab;
        [BoxGroup("4. Visuals and Sounds Effects")]
        [SerializeField] AudioClip castSound;
        [BoxGroup("4. Visuals and Sounds Effects")]
        [SerializeField] AudioClip impactSound;

        //Public Properties
        public string BossId => bossId;
        public string BossName => bossName;
        public string Description => description;
        public Sprite BossArtwork => bossArtwork;

        public int BossHp => bossHp;
        public int BossAtk => bossAtk;
        public float BossAttackIntervals => bossAttackIntervals;
        public int BossBreakGauge => bossBreakGauge;
        public float BossBreakDuration => bossBreakDuration;
        public float BossBreakMultiplier => bossBreakMultiplier;
        public ElementType Element => element;
        public Color TintColor => tintColor.a > 0f ? tintColor : Color.white;
        public float VisualScale => visualScale > 0f ? visualScale : 1.6f;
        public RuntimeAnimatorController AnimatorController => animatorController;

        /// <summary>Read-only list of skills assigned to this boss in the Inspector.</summary>
        public IReadOnlyList<BossSkillSO> Skills => skills;
    }
}
