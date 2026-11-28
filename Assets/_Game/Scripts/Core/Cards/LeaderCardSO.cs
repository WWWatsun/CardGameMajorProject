using UnityEngine;
using UnityEngine.Serialization;
using NaughtyAttributes;

namespace Game.Core.Cards
{
    [CreateAssetMenu(fileName = "Leader_New", menuName = "Game/Cards/Leader Card Data", order = 1)]
    public class LeaderCardSO : ScriptableObject
    {
        [BoxGroup("1. Leader Identity")]
        [SerializeField] private string leaderId;
        [BoxGroup("1. Leader Identity")]
        [SerializeField] private string leaderName;
        [BoxGroup("1. Leader Identity")]
        [ShowAssetPreview]
        [SerializeField] private Sprite leaderPortrait;
        [BoxGroup("1. Leader Identity")]
        [Tooltip("Assign an AnimatorOverrideController (inheriting from BaseCharacter) for this leader's combat animations.")]
        [SerializeField] private RuntimeAnimatorController animatorController;
        [BoxGroup("1. Leader Identity"), ResizableTextArea]
        [SerializeField] private string characterLore;

        [BoxGroup("2. Base Stats Bonus")]
        [Tooltip("Bonus maximum health granted to the character when selecting this leader")]
        [SerializeField] private int baseBonusHp = 100;
        [Tooltip("Multiplier for how fast initial card cooldowns tick down (1.0 = normal speed, 1.2 = 20% faster)")]
        [FormerlySerializedAs("baseEnergyRegenRate")]
        [SerializeField] private float cooldownRecoveryRate = 1.0f;
        [Tooltip("Primary affinity element")]
        [SerializeField] private ElementType primaryElement = ElementType.Neutral;
        [Tooltip("Secondary affinity element")]
        [SerializeField] private ElementType secondaryElement = ElementType.Neutral;

        [BoxGroup("3. Leader Passive")]
        [Tooltip("Inherent passive ability active during combat")]
        [SerializeField] private PassiveSkillSO passiveSkill;

        [BoxGroup("4. Leader Ultimate Skill")]
        [Tooltip("Ultimate ability card for this leader (Revive, Team Buff, High Damage, etc.)")]
        [SerializeField] private CardDataSO ultimateAbilityCard;

        [BoxGroup("4. Leader Ultimate Skill")]
        [Tooltip("Ultimate charge points required to activate the ultimate ability")]
        [SerializeField] private float ultimateChargeRequired = 100f;

        // Public Properties
        public string LeaderId => leaderId;
        public string LeaderName => leaderName;
        public Sprite LeaderPortrait => leaderPortrait;
        public RuntimeAnimatorController AnimatorController => animatorController;
        public string CharacterLore => characterLore;

        public int BaseBonusHp => baseBonusHp;
        public float CooldownRecoveryRate => cooldownRecoveryRate;
        public float BaseEnergyRegenRate => cooldownRecoveryRate; // Backwards compatibility alias
        public ElementType PrimaryElement => primaryElement;
        public ElementType SecondaryElement => secondaryElement;

        /// <summary>
        /// Returns true if the given element is Neutral or matches either of this leader's two colors.
        /// </summary>
        public bool SupportsElement(ElementType element)
        {
            if (element == ElementType.Neutral) return true;
            return element == primaryElement || element == secondaryElement;
        }

        public PassiveSkillSO PassiveSkill => passiveSkill;
        public CardDataSO UltimateAbilityCard => ultimateAbilityCard;
        public float UltimateChargeRequired => ultimateChargeRequired;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(leaderId))
            {
                leaderId = name;
            }
        }
#endif
    }
}
