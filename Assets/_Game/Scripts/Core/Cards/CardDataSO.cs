using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;
using Game.Core.Interfaces;

namespace Game.Core.Cards
{
    [CreateAssetMenu(fileName = "Card_New", menuName = "Game/Cards/Card Data", order = 0)]
    public class CardDataSO : ScriptableObject
    {
        [BoxGroup("1. Identification")]
        [SerializeField] private string cardId;
        [BoxGroup("1. Identification")]
        [SerializeField] private string cardName;
        [BoxGroup("1. Identification"), ResizableTextArea]
        [SerializeField] private string description;
        [BoxGroup("1. Identification")]
        [ShowAssetPreview]
        [SerializeField] private Sprite cardArtwork;
        [BoxGroup("1. Identification")]
        [SerializeField] private CardRarity rarity = CardRarity.Common;
        [BoxGroup("1. Identification")]
        [SerializeField] private ElementType element = ElementType.Neutral;
        [BoxGroup("1. Identification")]
        [SerializeField] private CardType cardType = CardType.Attack;

        [BoxGroup("2. Real-Time Resource & Timers")]
        [Tooltip("Energy / Mana consumed when playing this card")]
        [SerializeField] private int energyCost = 1;

        [BoxGroup("2. Real-Time Resource & Timers")]
        [Tooltip("Lockout duration immediately after being drawn into hand before it can be played (Draw Cooldown)")]
        [SerializeField] private float initialDrawCooldown = 1.0f;

        [BoxGroup("2. Real-Time Resource & Timers")]
        [Tooltip("Windup / channel time before card effects trigger (0 = instant cast)")]
        [SerializeField] private float castTime = 0.0f;

        [BoxGroup("2. Real-Time Resource & Timers")]
        [Tooltip("Cooldown period of this specific card after execution")]
        [SerializeField] private float cardCooldown = 2.0f;

        [BoxGroup("3. Targeting & Range")]
        [SerializeField] private TargetType targetType = TargetType.SingleEnemy;
        [BoxGroup("3. Targeting & Range")]
        [SerializeField] private float castRange = 10f;
        [BoxGroup("3. Targeting & Range")]
        [ShowIf("IsAoETarget")]
        [SerializeField] private float effectRadius = 3f;

        [BoxGroup("4. Card Effects")]
        [Tooltip("Sequential list of effects executed when this card is cast")]
        [SerializeField] private List<CardEffectSO> effects = new List<CardEffectSO>();

        [BoxGroup("5. Audio & Visuals")]
        [SerializeField] private GameObject castVfxPrefab;
        [SerializeField] private GameObject impactVfxPrefab;
        [SerializeField] private AudioClip castSound;
        [SerializeField] private AudioClip impactSound;
        [SerializeField] private string animationTriggerName = "CastSpell";

        [BoxGroup("6. AI Utility Evaluation (For Co-op Bots)")]
        [Tooltip("Primary strategic intent for AI decision trees")]
        [SerializeField] private AIIntentTag primaryAIIntent = AIIntentTag.DirectDamage;
        [Tooltip("Baseline utility score weighting (0 - 100)")]
        [SerializeField, Range(0, 100)] private int baseUtilityWeight = 50;
        [Tooltip("Emergency condition threshold (e.g. Ally HP below 30% for emergency heal priority)")]
        [SerializeField, Range(0f, 1f)] private float emergencyThreshold = 0.3f;

        // Public Properties
        public string CardId => cardId;
        public string CardName => cardName;
        public string Description => description;
        public Sprite CardArtwork => cardArtwork;
        public CardRarity Rarity => rarity;
        public ElementType Element => element;
        public CardType Type => cardType;

        public int EnergyCost => energyCost;
        public float InitialDrawCooldown => initialDrawCooldown;
        public float CastTime => castTime;
        public float CardCooldown => cardCooldown;

        public TargetType TargetType => targetType;
        public float CastRange => castRange;
        public float EffectRadius => effectRadius;
        public IReadOnlyList<CardEffectSO> Effects => effects;

        public GameObject CastVfxPrefab => castVfxPrefab;
        public GameObject ImpactVfxPrefab => impactVfxPrefab;
        public AudioClip CastSound => castSound;
        public AudioClip ImpactSound => impactSound;
        public string AnimationTriggerName => animationTriggerName;

        public AIIntentTag PrimaryAIIntent => primaryAIIntent;
        public int BaseUtilityWeight => baseUtilityWeight;
        public float EmergencyThreshold => emergencyThreshold;

        private bool IsAoETarget => targetType == TargetType.GroundArea ||
                                    targetType == TargetType.AllEnemies ||
                                    targetType == TargetType.AllAllies;

        /// <summary>
        /// Validates whether the given target matches the card's targeting criteria.
        /// </summary>
        public bool IsValidTarget(ICombatEntity caster, ICombatEntity target)
        {
            if (caster == null) return false;

            switch (targetType)
            {
                case TargetType.Self:
                    return target == caster;

                case TargetType.SingleEnemy:
                case TargetType.RandomEnemy:
                    return target != null && target.IsAlive && target.FactionId != caster.FactionId;

                case TargetType.SingleAlly:
                case TargetType.LowestHpAlly:
                    return target != null && target.IsAlive && target.FactionId == caster.FactionId;

                case TargetType.AllEnemies:
                case TargetType.AllAllies:
                case TargetType.GroundArea:
                case TargetType.DirectionalLine:
                    return true;

                default:
                    return false;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(cardId))
            {
                cardId = name;
            }
        }
#endif
    }
}
