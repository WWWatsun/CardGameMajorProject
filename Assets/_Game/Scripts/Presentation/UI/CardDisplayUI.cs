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

        [Header("Card Frame Symbols")]
        [SerializeField] private Image cardTypeSymbolImage;
        [SerializeField] private Sprite attackSymbolSprite;
        [SerializeField] private Sprite defendSymbolSprite;
        [SerializeField] private Image elementSymbolImage;
        [SerializeField] private Sprite fireSymbolSprite;
        [SerializeField] private Sprite waterSymbolSprite;
        [SerializeField] private Sprite earthSymbolSprite;
        [SerializeField] private Sprite airSymbolSprite;
        [SerializeField] private Sprite lightSymbolSprite;
        [SerializeField] private Sprite darkSymbolSprite;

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

            // When used as a static card display (Deck Builder, Pack Opening, Inspector),
            // disable combat-hand pointer/cooldown behaviour if CardVisualUI shares the prefab.
            if (TryGetComponent<CardVisualUI>(out var combatVisual) && combatVisual.RuntimeCard == null)
            {
                combatVisual.enabled = false;
                Transform cdOverlay = transform.Find("ArtMask/CooldownOverlay") ?? transform.Find("CooldownOverlay");
                if (cdOverlay != null)
                {
                    cdOverlay.gameObject.SetActive(false);
                }
            }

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
                cooldownBadgeText.text = $"{_cardData.InitialCooldown:F1}";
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

            if (backgroundImage != null)
            {
                backgroundImage.color = elementColor;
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

            if (cardTypeSymbolImage != null)
            {
                Sprite typeSprite = _cardData.Type == CardType.Attack ? attackSymbolSprite : defendSymbolSprite;
                cardTypeSymbolImage.sprite = typeSprite;
                cardTypeSymbolImage.enabled = typeSprite != null;
            }

            if (elementSymbolImage != null)
            {
                Sprite elemSprite = _cardData.Element switch
                {
                    ElementType.Fire => fireSymbolSprite,
                    ElementType.Water => waterSymbolSprite,
                    ElementType.Earth => earthSymbolSprite,
                    ElementType.Air => airSymbolSprite,
                    ElementType.Light => lightSymbolSprite,
                    ElementType.Dark => darkSymbolSprite,
                    _ => null
                };
                elementSymbolImage.sprite = elemSprite;
                elementSymbolImage.enabled = elemSprite != null;
            }
        }

        public static Color GetElementColor(ElementType element)
        {
            return CardColorUtility.GetElementColor(element);
        }

        public static Color GetRarityColor(CardRarity rarity)
        {
            return CardColorUtility.GetRarityColor(rarity);
        }
    }
}
