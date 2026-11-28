using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Presentation.UI;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Individual card thumbnail displayed inside the Card Database browser grid.
    /// Left-click or drag onto Current Deck adds 1 copy; right-click removes 1 copy;
    /// hovering shows full detail in the inspector.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class DeckBuilderCardThumbnailUI : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerClickHandler,
        IInitializePotentialDragHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [Header("Shared Card Display")]
        [SerializeField] private CardDisplayUI cardDisplay;
        [SerializeField] private CardDisplayUI cardVisualPrefab;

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
        [SerializeField] private GameObject newBadge;

        [Header("Acquisition Status Badge")]
        [SerializeField] private GameObject acquisitionBadge;
        [SerializeField] private Image acquisitionBadgeBg;
        [SerializeField] private TextMeshProUGUI acquisitionBadgeText;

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

        private readonly ScrollRectDragForwarder _scrollForwarder = new ScrollRectDragForwarder();
        private CanvasGroup _canvasGroup;
        private ScrollRect _parentScrollRect;
        private CardDataSO _card;
        private float _restAlpha = 1f;
        private bool _isDragSource;
        private bool _suppressNextClick;

        public CardDataSO Card => _card;

        public event Action<CardDataSO> OnLeftClicked;
        public event Action<CardDataSO> OnRightClicked;
        public event Action<CardDataSO> OnHovered;
        public event Action<CardDataSO> OnUnhovered;
        public event Action<DeckBuilderCardThumbnailUI, PointerEventData> OnDragStarted;
        public event Action<DeckBuilderCardThumbnailUI, PointerEventData> OnDragging;
        public event Action<DeckBuilderCardThumbnailUI, PointerEventData> OnDragEnded;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            EnsureCardDisplay();
            if (hoverHighlight != null)
            {
                hoverHighlight.gameObject.SetActive(false);
            }
            if (newBadge != null)
            {
                newBadge.SetActive(false);
            }
        }

        private void OnDisable()
        {
            if (_scrollForwarder.IsDraggingItem)
            {
                _scrollForwarder.Reset();
                SetDragSourceActive(false);
                OnDragEnded?.Invoke(this, null);
            }
            else
            {
                _scrollForwarder.Reset();
                SetDragSourceActive(false);
            }
        }

        private void OnTransformParentChanged()
        {
            _parentScrollRect = null;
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

            EnsureCardDisplay();
            if (cardDisplay != null)
            {
                cardDisplay.SetCardData(_card);
                return;
            }

            Color elementColor = CardColorUtility.GetElementColor(_card.Element);
            Color rarityColor = CardColorUtility.GetRarityColor(_card.Rarity);
            Color typeColor = CardColorUtility.GetCardTypeColor(_card.Type);

            if (nameText != null)
            {
                nameText.text = _card.CardName;
            }

            if (backgroundImage != null)
            {
                backgroundImage.color = elementColor;
            }

            if (frameBorderImage != null)
            {
                frameBorderImage.color = rarityColor;
            }

            if (cardTypeSymbolImage != null)
            {
                Sprite typeSprite = _card.Type == CardType.Attack ? attackSymbolSprite : defendSymbolSprite;
                cardTypeSymbolImage.sprite = typeSprite;
                cardTypeSymbolImage.enabled = typeSprite != null;
            }

            if (elementSymbolImage != null)
            {
                Sprite elemSprite = _card.Element switch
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
                cooldownBadgeText.text = $"{_card.InitialCooldown:F1}";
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
                targetAlpha = 0.6f;
            }
            else if (copyCount >= maxCopies)
            {
                showOverlay = true;
                overlayMsg = "MAX 3/3";
                targetAlpha = 1f;
            }
            else if (isDeckFull)
            {
                showOverlay = true;
                overlayMsg = "DECK FULL";
                targetAlpha = 1f;
            }

            if (statusOverlay != null)
            {
                statusOverlay.SetActive(showOverlay);
            }

            if (statusOverlayText != null && showOverlay)
            {
                statusOverlayText.text = overlayMsg;
            }

            _restAlpha = targetAlpha;
            ApplyCanvasAlpha();
        }

        /// <summary>
        /// Shows or hides the top-left "NEW" corner badge for cards recently unpacked.
        /// </summary>
        public void SetNewBadgeVisible(bool isNew)
        {
            if (isNew && newBadge == null)
            {
                EnsureNewBadge();
            }

            if (newBadge != null)
            {
                newBadge.SetActive(isNew);
                if (isNew)
                {
                    newBadge.transform.SetAsLastSibling();
                }
            }
        }

        private void EnsureNewBadge()
        {
            var badgeGO = new GameObject("NewBadge", typeof(RectTransform), typeof(Image), typeof(Outline));
            badgeGO.transform.SetParent(transform, false);

            var rt = badgeGO.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(6f, -6f);
            rt.sizeDelta = new Vector2(48f, 22f);

            var bg = badgeGO.GetComponent<Image>();
            bg.color = new Color(0.92f, 0.24f, 0.20f, 0.98f);
            bg.raycastTarget = false;

            var outline = badgeGO.GetComponent<Outline>();
            outline.effectColor = new Color(1f, 0.85f, 0.30f, 1f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            var txtGO = new GameObject("NewBadgeText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGO.transform.SetParent(badgeGO.transform, false);

            var txtRt = txtGO.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;

            var tmp = txtGO.GetComponent<TextMeshProUGUI>();
            tmp.text = "NEW";
            tmp.fontSize = 11f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            if (nameText != null && nameText.font != null)
            {
                tmp.font = nameText.font;
            }

            newBadge = badgeGO;
        }

        public void SetDragSourceActive(bool active)
        {
            _isDragSource = active;
            if (active && hoverHighlight != null)
            {
                hoverHighlight.gameObject.SetActive(false);
            }
            ApplyCanvasAlpha();
        }

        public void SetAcquisitionStatus(CardPackAcquisitionStatus status, int copiesGained = 1)
        {
            EnsureAcquisitionBadge();
            if (acquisitionBadge == null) return;

            if (status == CardPackAcquisitionStatus.None)
            {
                acquisitionBadge.SetActive(false);
                return;
            }

            acquisitionBadge.SetActive(true);
            if (status == CardPackAcquisitionStatus.New)
            {
                if (acquisitionBadgeBg != null)
                {
                    acquisitionBadgeBg.color = new Color(0.96f, 0.74f, 0.15f, 0.98f);
                }
                if (acquisitionBadgeText != null)
                {
                    acquisitionBadgeText.text = "NEW";
                    acquisitionBadgeText.color = new Color(0.10f, 0.11f, 0.15f, 1f);
                }
            }
            else if (status == CardPackAcquisitionStatus.MoreCopies)
            {
                if (acquisitionBadgeBg != null)
                {
                    acquisitionBadgeBg.color = new Color(0.15f, 0.68f, 0.38f, 0.98f);
                }
                if (acquisitionBadgeText != null)
                {
                    acquisitionBadgeText.text = $"+{Mathf.Max(1, copiesGained)}";
                    acquisitionBadgeText.color = Color.white;
                }
            }
        }

        private void EnsureAcquisitionBadge()
        {
            if (acquisitionBadge != null) return;

            Transform parentTf = transform;
            var existing = parentTf.Find("AcquisitionBadge");
            if (existing != null)
            {
                acquisitionBadge = existing.gameObject;
                acquisitionBadgeBg = existing.GetComponent<Image>();
                acquisitionBadgeText = existing.GetComponentInChildren<TextMeshProUGUI>(true);
                return;
            }

            var badgeObj = new GameObject("AcquisitionBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(parentTf, false);
            var rt = badgeObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-6f, -6f);
            rt.sizeDelta = new Vector2(56f, 20f);

            acquisitionBadgeBg = badgeObj.GetComponent<Image>();
            acquisitionBadgeBg.raycastTarget = false;

            var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(badgeObj.transform, false);
            var txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            acquisitionBadgeText = txtObj.GetComponent<TextMeshProUGUI>();
            acquisitionBadgeText.fontSize = 11;
            acquisitionBadgeText.fontStyle = FontStyles.Bold;
            acquisitionBadgeText.alignment = TextAlignmentOptions.Center;
            acquisitionBadgeText.raycastTarget = false;

            acquisitionBadge = badgeObj;
            acquisitionBadge.SetActive(false);
        }

        private void EnsureCardDisplay()
        {
            if (cardDisplay == null)
            {
                cardDisplay = GetComponentInChildren<CardDisplayUI>(true);
            }

            if (cardDisplay == null && cardVisualPrefab != null)
            {
                cardDisplay = Instantiate(cardVisualPrefab, transform);
                cardDisplay.name = "CardVisual";
                var rt = cardDisplay.RectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
            }

            if (cardDisplay != null && cardDisplay.TryGetComponent<CardVisualUI>(out var combatVisual))
            {
                combatVisual.enabled = false;
            }
        }

        private void ApplyCanvasAlpha()
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = _isDragSource ? _restAlpha * 0.55f : _restAlpha;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_scrollForwarder.IsDraggingItem || (eventData != null && eventData.pointerDrag != null)) return;
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(true);
            if (_card != null) OnHovered?.Invoke(_card);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
            if (_scrollForwarder.IsDraggingItem || (eventData != null && eventData.pointerDrag != null)) return;
            if (_card != null) OnUnhovered?.Invoke(_card);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _suppressNextClick = false;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            _scrollForwarder.OnInitializePotentialDrag(eventData, GetParentScrollRect());
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_card == null) return;

            if (_scrollForwarder.TryBeginDrag(eventData, GetParentScrollRect(), allowItemDrag: true))
            {
                _suppressNextClick = true;
                SetDragSourceActive(true);
                OnDragStarted?.Invoke(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_scrollForwarder.ContinueDrag(eventData, GetParentScrollRect()))
            {
                OnDragging?.Invoke(this, eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_scrollForwarder.EndDrag(eventData, GetParentScrollRect()))
            {
                SetDragSourceActive(false);
                OnDragEnded?.Invoke(this, eventData);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_card == null) return;
            if (_suppressNextClick || _scrollForwarder.IsDraggingItem || eventData.dragging)
            {
                _suppressNextClick = false;
                return;
            }

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                OnLeftClicked?.Invoke(_card);
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                OnRightClicked?.Invoke(_card);
            }
        }

        private ScrollRect GetParentScrollRect()
        {
            if (_parentScrollRect == null)
            {
                _parentScrollRect = GetComponentInParent<ScrollRect>();
            }
            return _parentScrollRect;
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
