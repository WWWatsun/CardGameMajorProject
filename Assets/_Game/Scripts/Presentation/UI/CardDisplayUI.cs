using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Game.Core.Cards;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Reusable static UI presentation for a card in menus (Pack Opening, Inspector, Deck Builder).
    /// Decoupled from combat-specific RuntimeCard, cooldown overlays, and player combat entities.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class CardDisplayUI : MonoBehaviour
    {
        [Header("UI Visual Bindings")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image frameBorderImage;
        [SerializeField] private Image artworkImage;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI typeBadgeText;
        [SerializeField] private Image typeBadgeBackground;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI cooldownBadgeText;

        [Header("Rarity Accent")]
        [SerializeField] private Image rarityGlowImage;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private CardDataSO _cardData;

        public CardDataSO CardData => _cardData;
        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());
        public CanvasGroup CanvasGroup => _canvasGroup != null ? _canvasGroup : (_canvasGroup = GetComponent<CanvasGroup>());

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
        }

        /// <summary>
        /// Populates all visual elements with the provided CardDataSO.
        /// </summary>
        public void SetCardData(CardDataSO data)
        {
            _cardData = data;

            if (_cardData == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            // Set Title
            if (titleText != null)
            {
                titleText.text = _cardData.CardName;
            }

            // Set Description
            if (descriptionText != null)
            {
                descriptionText.text = _cardData.Description;
            }

            // Set Type / Element badge
            if (typeBadgeText != null)
            {
                typeBadgeText.text = $"{_cardData.Element} {_cardData.Type}";
            }

            // Set Cooldown badge if present
            if (cooldownBadgeText != null)
            {
                cooldownBadgeText.text = $"{_cardData.InitialCooldown:F1}s";
            }

            // Theme colors based on Element and Rarity
            Color elementColor = GetElementColor(_cardData.Element);
            Color rarityColor = GetRarityColor(_cardData.Rarity);

            // Set Artwork with procedural fallback if sprite is null
            if (artworkImage != null)
            {
                if (_cardData.CardArtwork != null)
                {
                    artworkImage.sprite = _cardData.CardArtwork;
                    artworkImage.color = Color.white;
                    artworkImage.enabled = true;
                }
                else
                {
                    artworkImage.sprite = null;
                    artworkImage.color = elementColor;
                    artworkImage.enabled = true;
                }
            }

            if (frameBorderImage != null)
            {
                frameBorderImage.color = rarityColor;
            }

            if (typeBadgeBackground != null)
            {
                typeBadgeBackground.color = elementColor;
            }

            if (rarityGlowImage != null)
            {
                rarityGlowImage.color = rarityColor;
            }
        }

        public static Color GetElementColor(ElementType element)
        {
            return element switch
            {
                ElementType.Fire => new Color(1f, 0.35f, 0.15f, 1f),
                ElementType.Water => new Color(0.15f, 0.65f, 1f, 1f),
                ElementType.Earth => new Color(0.35f, 0.75f, 0.35f, 1f),
                ElementType.Wind => new Color(0.2f, 0.85f, 0.75f, 1f),
                ElementType.Light => new Color(1f, 0.88f, 0.3f, 1f),
                ElementType.Dark => new Color(0.6f, 0.3f, 0.9f, 1f),
                _ => new Color(0.7f, 0.75f, 0.8f, 1f)
            };
        }

        public static Color GetRarityColor(CardRarity rarity)
        {
            return rarity switch
            {
                CardRarity.Common => new Color(0.75f, 0.75f, 0.75f, 1f),
                CardRarity.Uncommon => new Color(0.3f, 0.85f, 0.4f, 1f),
                CardRarity.Rare => new Color(0.2f, 0.65f, 1f, 1f),
                CardRarity.Epic => new Color(0.75f, 0.35f, 0.95f, 1f),
                CardRarity.Legendary => new Color(1f, 0.72f, 0.1f, 1f),
                _ => Color.white
            };
        }
    }
}
