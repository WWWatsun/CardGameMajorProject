using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;
using Game.Core.Interfaces;

namespace Game.Core.Cards
{
    [CreateAssetMenu(fileName = "Passive_New", menuName = "Game/Cards/Passive Skill", order = 3)]
    public class PassiveSkillSO : ScriptableObject
    {
        [BoxGroup("Identity")]
        [SerializeField] private string skillId;
        [BoxGroup("Identity")]
        [SerializeField] private string skillName;
        [BoxGroup("Identity"), ResizableTextArea]
        [SerializeField] private string description;
        [BoxGroup("Identity")]
        [ShowAssetPreview]
        [SerializeField] private Sprite icon;

        [BoxGroup("Trigger Conditions")]
        [SerializeField] private PassiveTrigger trigger = PassiveTrigger.OnCombatStart;
        [Tooltip("Trigger threshold value (e.g. 0.3 = 30% HP threshold, or 5s timer tick interval)")]
        [SerializeField] private float triggerThreshold = 0f;

        [BoxGroup("Effects")]
        [SerializeField] private List<CardEffectSO> effects = new List<CardEffectSO>();

        public string SkillId => skillId;
        public string SkillName => skillName;
        public string Description => description;
        public Sprite Icon => icon;
        public PassiveTrigger Trigger => trigger;
        public float TriggerThreshold => triggerThreshold;
        public IReadOnlyList<CardEffectSO> Effects => effects;

        /// <summary>
        /// Executes passive effects when the trigger condition is met.
        /// </summary>
        public void Execute(ICombatEntity owner, ICombatEntity target, EffectContext context)
        {
            if (effects == null || effects.Count == 0) return;

            for (int i = 0; i < effects.Count; i++)
            {
                if (effects[i] != null)
                {
                    effects[i].Execute(owner, target, context);
                }
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(skillId))
            {
                skillId = name;
            }
        }
#endif
    }
}
