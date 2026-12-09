using UnityEngine;
using Game.Core.Cards;

namespace Game.Core.Entities
{
    public enum EnemyTier
    {
        Creep = 0,
        EliteCreep = 1,
        Boss = 2
    }

    [CreateAssetMenu(fileName = "EnemyDataSO", menuName = "Game/Enemies/EnemyData")]
    public class EnemyDataSO : ScriptableObject
    {
        [Header("1. Identification")]
        [SerializeField] private string enemyId = "creep_goblin";
        [SerializeField] private string enemyName = "Goblin";
        [SerializeField] private EnemyTier enemyTier = EnemyTier.Creep;
        [SerializeField, TextArea] private string description = "";
        [SerializeField] private Sprite enemyArtwork;

        [Header("2. Stats")]
        [SerializeField] private int maxHp = 50;
        [SerializeField] private int attackDamage = 8;
        [SerializeField] private float attackInterval = 3.5f;
        [SerializeField] private float breakGauge = 10f;
        [SerializeField] private float breakDuration = 3f;
        [SerializeField] private float breakMultiplier = 1.5f;
        [SerializeField] private ElementType element = ElementType.Neutral;

        [Header("3. Visuals")]
        [SerializeField] private Color tintColor = Color.green;
        [SerializeField] private float visualScale = 1.0f;
        [Tooltip("Assign an AnimatorOverrideController (inheriting from BaseCharacter) for this enemy's animations.")]
        [SerializeField] private RuntimeAnimatorController animatorController;

        public string EnemyId => enemyId;
        public string EnemyName => enemyName;
        public EnemyTier EnemyTier => enemyTier;
        public string Description => description;
        public Sprite EnemyArtwork => enemyArtwork;

        public int MaxHp => maxHp;
        public int AttackDamage => attackDamage;
        public float AttackInterval => attackInterval;
        public float BreakGauge => breakGauge;
        public float BreakDuration => breakDuration;
        public float BreakMultiplier => breakMultiplier;
        public ElementType Element => element;

        public Color TintColor => tintColor;
        public float VisualScale => visualScale;
        public RuntimeAnimatorController AnimatorController => animatorController;
    }
}
