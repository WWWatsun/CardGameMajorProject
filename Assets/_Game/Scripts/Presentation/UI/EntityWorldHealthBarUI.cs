using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Game.Gameplay.Combat.Entities;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Overhead floating World-Space Health Bar for combat entities (e.g. Player).
    /// </summary>
    public class EntityWorldHealthBarUI : MonoBehaviour
    {
        [Header("Target Entity")]
        [SerializeField] private CombatEntityBase combatEntity;

        [Header("UI Bindings")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TextMeshProUGUI healthText;
        [SerializeField] private TextMeshProUGUI nameText;

        [Header("Shield UI Bindings")]
        [SerializeField] private GameObject shieldContainer;
        [SerializeField] private Image shieldFillImage;
        [SerializeField] private TextMeshProUGUI shieldText;

        [Header("Settings")]
        [SerializeField] private float tweenDuration = 0.25f;

        [Header("Faction Colors")]
        [SerializeField] private Color allyHealthColor = new Color(0.25f, 0.85f, 0.4f, 1f); // Green for Player / Allies
        [SerializeField] private Color enemyHealthColor = new Color(0.92f, 0.25f, 0.25f, 1f); // Red for Enemies / Bosses

        private Tween _fillTween;
        private Tween _shieldTween;

        private void Awake()
        {
            if (combatEntity == null)
            {
                combatEntity = GetComponentInParent<CombatEntityBase>();
            }
        }

        private void Start()
        {
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged += HandleHealthChanged;
                combatEntity.OnShieldChanged += HandleShieldChanged;

                if (nameText != null)
                {
                    nameText.text = combatEntity.EntityName;
                }

                UpdateFactionVisuals();
                UpdateHealth(combatEntity.CurrentHp, combatEntity.MaxHp, immediate: true);
                UpdateShield(combatEntity.CurrentShield, combatEntity.MaxHp, immediate: true);
            }
        }

        private void OnDestroy()
        {
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged -= HandleHealthChanged;
                combatEntity.OnShieldChanged -= HandleShieldChanged;
            }
            _fillTween?.Kill();
            _shieldTween?.Kill();
        }

        private void HandleHealthChanged(int current, int max)
        {
            UpdateHealth(current, max, immediate: false);
        }

        private void HandleShieldChanged(int currentShield)
        {
            int maxHp = combatEntity != null ? combatEntity.MaxHp : 0;
            UpdateShield(currentShield, maxHp, immediate: false);
        }

        public void UpdateHealth(int current, int max, bool immediate = false)
        {
            float targetRatio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

            if (healthFillImage != null)
            {
                _fillTween?.Kill();
                if (immediate)
                {
                    healthFillImage.fillAmount = targetRatio;
                }
                else
                {
                    _fillTween = healthFillImage.DOFillAmount(targetRatio, tweenDuration).SetEase(Ease.OutQuad);
                }
            }

            if (healthText != null)
            {
                healthText.text = $"{current} / {max}";
            }
        }

        public void UpdateShield(int currentShield, int maxHp, bool immediate = false)
        {
            if (shieldContainer == null && shieldFillImage == null && shieldText == null) return;

            int clampedShield = Mathf.Max(0, currentShield);
            if (shieldContainer != null)
            {
                shieldContainer.SetActive(clampedShield > 0);
            }

            float targetRatio = maxHp > 0 ? Mathf.Clamp01((float)clampedShield / maxHp) : 0f;

            if (shieldFillImage != null)
            {
                _shieldTween?.Kill();
                if (immediate)
                {
                    shieldFillImage.fillAmount = targetRatio;
                }
                else
                {
                    _shieldTween = shieldFillImage.DOFillAmount(targetRatio, tweenDuration).SetEase(Ease.OutQuad);
                }
            }

            if (shieldText != null)
            {
                shieldText.text = clampedShield.ToString();
            }
        }

        public void SetEntityName(string newName)
        {
            if (nameText != null)
            {
                nameText.text = newName;
            }
        }

        public void UpdateFactionVisuals()
        {
            if (healthFillImage == null) return;
            if (combatEntity != null)
            {
                bool isEnemy = combatEntity.FactionId == 1 || (combatEntity is EnemyCombatEntity) || (combatEntity is BossCombatEntity);
                healthFillImage.color = isEnemy ? enemyHealthColor : allyHealthColor;
            }
        }

        public void SetHealthFillColor(Color color)
        {
            if (healthFillImage != null)
            {
                healthFillImage.color = color;
            }
        }

        public void BindCombatEntity(CombatEntityBase entity)
        {
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged -= HandleHealthChanged;
                combatEntity.OnShieldChanged -= HandleShieldChanged;
            }
            combatEntity = entity;
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged += HandleHealthChanged;
                combatEntity.OnShieldChanged += HandleShieldChanged;
                if (nameText != null)
                {
                    nameText.text = combatEntity.EntityName;
                }
                UpdateFactionVisuals();
                UpdateHealth(combatEntity.CurrentHp, combatEntity.MaxHp, immediate: true);
                UpdateShield(combatEntity.CurrentShield, combatEntity.MaxHp, immediate: true);
            }
        }
    }
}
