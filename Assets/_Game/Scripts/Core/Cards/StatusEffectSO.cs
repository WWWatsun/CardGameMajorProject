using UnityEngine;
using NaughtyAttributes;

namespace Game.Core.Cards
{
    [CreateAssetMenu(fileName = "Status_New", menuName = "Game/Cards/Status Effect", order = 2)]
    public class StatusEffectSO : ScriptableObject
    {
        [BoxGroup("Identity")]
        [SerializeField] private string statusId;
        [BoxGroup("Identity")]
        [SerializeField] private string statusName;
        [BoxGroup("Identity"), ResizableTextArea]
        [SerializeField] private string description;
        [BoxGroup("Identity")]
        [ShowAssetPreview]
        [SerializeField] private Sprite icon;

        [BoxGroup("Classification")]
        [SerializeField] private StatusEffectType statusType = StatusEffectType.Stun;
        [SerializeField] private bool isHarmful = true;
        [SerializeField] private StatusStackType stackType = StatusStackType.OverwriteDuration;
        [SerializeField] private int maxStacks = 1;

        [BoxGroup("Tick Mechanics (For DOT / HOT)")]
        [Tooltip("Interval between effect ticks in seconds (0 = non-periodic)")]
        [SerializeField] private float tickInterval = 0f;

        [BoxGroup("Visuals")]
        [SerializeField] private GameObject statusVfxPrefab;

        public string StatusId => statusId;
        public string StatusName => statusName;
        public string Description => description;
        public Sprite Icon => icon;
        public StatusEffectType StatusType => statusType;
        public bool IsHarmful => isHarmful;
        public StatusStackType StackType => stackType;
        public int MaxStacks => maxStacks;
        public float TickInterval => tickInterval;
        public GameObject StatusVfxPrefab => statusVfxPrefab;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (string.IsNullOrEmpty(statusId))
            {
                statusId = name;
            }
        }
#endif
    }
}
