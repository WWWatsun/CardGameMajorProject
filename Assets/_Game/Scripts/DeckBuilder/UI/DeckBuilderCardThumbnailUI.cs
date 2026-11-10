using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Individual card thumbnail displayed inside the Card Database browser grid.
    /// Left-click adds 1 copy; right-click removes 1 copy; hovering shows full detail in the inspector.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class DeckBuilderCardThumbnailUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [Header("Visual Bindings")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image frameBorderImage;
        [SerializeField] private Image elementStripImage;
        [SerializeField] private Image artworkImage;
        [SerializeField] private Image artworkFallbackBg;
        [SerializeField] private TextMeshProUGUI artworkFallbackText;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private Image elementBadgeImage;
        [SerializeField] private TextMeshProUGUI elementBadgeText;
        [SerializeField] private TextMeshProUGUI typeText;
        [SerializeField] private TextMeshProUGUI cooldownBadgeText;
        [SerializeField] private Image copyCountBadgeBg;
        [SerializeField] private TextMeshProUGUI copyCountText;
        [SerializeField] private GameObject statusOverlay;
        [SerializeField] private TextMeshProUGUI statusOverlayText;
        [SerializeField] private Image hoverHighlight;

        private CanvasGroup _canvasGroup;
        private CardDataSO _card;

        public CardDataSO Card => _card;

        public event Action<CardDataSO> OnLeftClicked;
        public event Action<CardDataSO> OnRightClicked;
        public event Action<CardDataSO> OnHovered;
        public event Action<CardDataSO> OnUnhovered;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            if (hoverHighlight != null)
            {
                hoverHighlight.gameObject.SetActive(false);
            }
        }

        public void Setup(CardDataSO card)
        {
            _card = card;
            if (_card == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            Color elementColor = CardColorUtility.GetElementColor(_card.Element);
            Color rarityColor = CardColorUtility.GetRarityColor(_card.Rarity);
            Color typeColor = CardColorUtility.GetCardTypeColor(_card.Type);

            if (nameText != null)
            {
                nameText.text = _card.CardName;
            }

            if (frameBorderImage != null)
            {
                frameBorderImage.color = rarityColor;
            }

            if (elementStripImage != null)
            {
                elementStripImage.color = elementColor;
            }

            if (elementBadgeImage != null)
            {
                elementBadgeImage.color = elementColor;
            }

            if (elementBadgeText != null)
            {
                elementBadgeText.text = CardColorUtility.GetElementDisplayName(_card.Element).ToUpperInvariant();
                elementBadgeText.color = IsBrightColor(elementColor) ? new Color(0.08f, 0.09f, 0.12f, 1f) : Color.white;
            }

            if (typeText != null)
            {
                typeText.text = _card.Type.ToString();
                typeText.color = typeColor;
            }

            if (cooldownBadgeText != null)
            {
                cooldownBadgeText.text = $"{_card.InitialCooldown:0.#}s";
            }

            if (artworkImage != null)
            {
                if (_card.CardArtwork != null)
                {
                    artworkImage.sprite = _card.CardArtwork;
                    artworkImage.color = Color.white;
                    artworkImage.enabled = true;
                    if (artworkFallbackText != null) artworkFallbackText.gameObject.SetActive(false);
                }
                else
                {
                    artworkImage.enabled = false;
                    if (artworkFallbackBg != null)
                    {
                        artworkFallbackBg.color = CardColorUtility.GetElementDarkBackground(_card.Element);
                    }
                    if (artworkFallbackText != null)
                    {
                        artworkFallbackText.gameObject.SetActive(true);
                        artworkFallbackText.text = GetShortTypeSymbol(_card.Type);
                        artworkFallbackText.color = new Color(elementColor.r, elementColor.g, elementColor.b, 0.85f);
                    }
                }
            }
        }

        public void RefreshState(int copyCount, int maxCopies, bool isElementAllowed, bool isDeckFull)
        {
            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();

            if (copyCountText != null)
            {
                copyCountText.text = $"{copyCount}/{maxCopies}";
            }

            if (copyCountBadgeBg != null)
            {
                if (copyCount >= maxCopies)
                {
                    copyCountBadgeBg.color = new Color(0.88f, 0.62f, 0.15f, 1f);
                }
                else if (copyCount > 0)
                {
                    copyCountBadgeBg.color = new Color(0.20f, 0.65f, 0.38f, 1f);
                }
                else
                {
                    copyCountBadgeBg.color = new Color(0.18f, 0.21f, 0.28f, 0.95f);
                }
            }

            bool showOverlay = false;
            string overlayMsg = string.Empty;
            float targetAlpha = 1f;

            if (!isElementAllowed)
            {
                showOverlay = true;
                overlayMsg = "WRONG COLOR";
                targetAlpha = 0.45f;
            }
            else if (copyCount >= maxCopies)
            {
                showOverlay = true;
                overlayMsg = "MAX 3/3";
                targetAlpha = 0.68f;
            }
            else if (isDeckFull)
            {
                showOverlay = true;
                overlayMsg = "DECK FULL";
                targetAlpha = 0.68f;
            }

            if (statusOverlay != null)
            {
                statusOverlay.SetActive(showOverlay);
            }

            if (statusOverlayText != null && showOverlay)
            {
                statusOverlayText.text = overlayMsg;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = targetAlpha;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(true);
            if (_card != null) OnHovered?.Invoke(_card);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
            if (_card != null) OnUnhovered?.Invoke(_card);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_card == null) return;

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                OnLeftClicked?.Invoke(_card);
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                OnRightClicked?.Invoke(_card);
            }
        }

        private static string GetShortTypeSymbol(CardType type)
        {
            return type switch
            {
                CardType.Attack => "ATK",
                CardType.Skill => "SKL",
                CardType.Power => "PWR",
                CardType.Summon => "SMN",
                CardType.Status => "STS",
                _ => "CRD"
            };
        }

        private static bool IsBrightColor(Color c)
        {
            return (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) > 0.62f;
        }
    }
}
