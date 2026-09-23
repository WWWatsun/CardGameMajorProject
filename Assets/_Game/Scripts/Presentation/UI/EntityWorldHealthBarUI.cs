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

        [Header("Settings")]
        [SerializeField] private float tweenDuration = 0.25f;

        private Tween _fillTween;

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

                if (nameText != null)
                {
                    nameText.text = combatEntity.EntityName;
                }

                UpdateHealth(combatEntity.CurrentHp, combatEntity.MaxHp, immediate: true);
            }
        }

        private void OnDestroy()
        {
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged -= HandleHealthChanged;
            }
            _fillTween?.Kill();
        }

        private void HandleHealthChanged(int current, int max)
        {
            UpdateHealth(current, max, immediate: false);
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

        public void SetEntityName(string newName)
        {
            if (nameText != null)
            {
                nameText.text = newName;
            }
        }

        public void BindCombatEntity(CombatEntityBase entity)
        {
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged -= HandleHealthChanged;
            }
            combatEntity = entity;
            if (combatEntity != null)
            {
                combatEntity.OnHealthChanged += HandleHealthChanged;
                if (nameText != null)
                {
                    nameText.text = combatEntity.EntityName;
                }
                UpdateHealth(combatEntity.CurrentHp, combatEntity.MaxHp, immediate: true);
            }
        }
    }
}
