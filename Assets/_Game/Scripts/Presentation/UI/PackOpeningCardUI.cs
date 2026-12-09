using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;
using Game.Core.Cards;
using Game.Core.Deck;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Controls a single card slot in the 5-card Pack Opening scene.
    /// Handles dealing trajectory, interactive 3D Y-axis flip reveal, hover flair, and inspection click.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class PackOpeningCardUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [Header("Card Faces")]
        [SerializeField] private GameObject cardBack;
        [SerializeField] private CardDisplayUI cardFront;
        [SerializeField] private CardDisplayUI cardFrontPrefab;
        [SerializeField] private Image rarityGlowImage;

        [Header("Acquisition Status")]
        [SerializeField] private GameObject acquisitionBadge;
        [SerializeField] private Image acquisitionBadgeBg;
        [SerializeField] private TextMeshProUGUI acquisitionBadgeText;

        [Header("Settings")]
        [SerializeField] private float hoverLiftY = 30f;
        [SerializeField] private float hoverScale = 1.08f;

        private RectTransform _rectTransform;
        private CardDataSO _cardData;
        private int _slotIndex;
        private bool _isRevealed = false;
        private bool _isAnimating = false;
        private Vector3 _restPosition;
        private Vector3 _restRotation;
        private CardPackAcquisitionStatus _acquisitionStatus = CardPackAcquisitionStatus.None;
        private int _copiesGained = 1;
        private Tween _glowTween;
        private Tween _hoverTween;
        private Tween _badgePopTween;

        public event Action<PackOpeningCardUI> OnCardFlipped;
        public event Action<PackOpeningCardUI> OnCardInspected;

        public CardDataSO CardData => _cardData;
        public int SlotIndex => _slotIndex;
        public bool IsRevealed => _isRevealed;
        public bool IsAnimating => _isAnimating;
        public CardPackAcquisitionStatus AcquisitionStatus => _acquisitionStatus;
        public int CopiesGained => _copiesGained;
        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            EnsureCardFront();
        }

        private void OnDestroy()
        {
            KillAllTweens();
        }

        /// <summary>
        /// Configures card data and target rest position.
        /// </summary>
        public void Setup(CardDataSO cardData, int slotIndex, Vector3 restPosition, Vector3 restRotation, CardPackAcquisitionStatus acquisitionStatus = CardPackAcquisitionStatus.None, int copiesGained = 1)
        {
            _cardData = cardData;
            _slotIndex = slotIndex;
            _restPosition = restPosition;
            _restRotation = restRotation;
            _acquisitionStatus = acquisitionStatus;
            _copiesGained = copiesGained;

            KillAllTweens();

            _isRevealed = false;
            _isAnimating = false;

            EnsureCardFront();
            if (cardFront != null)
            {
                cardFront.SetCardData(_cardData);
                cardFront.gameObject.SetActive(false);
            }

            if (cardBack != null)
            {
                cardBack.SetActive(true);
            }

            if (rarityGlowImage != null)
            {
                rarityGlowImage.gameObject.SetActive(false);
            }

            EnsureAcquisitionBadge();
            if (acquisitionBadge != null)
            {
                acquisitionBadge.SetActive(false);
            }

            transform.localPosition = _restPosition;
            transform.localEulerAngles = _restRotation;
            transform.localScale = Vector3.one;
        }

        public void SetAcquisitionStatus(CardPackAcquisitionStatus status, int copiesGained = 1)
        {
            _acquisitionStatus = status;
            _copiesGained = copiesGained;
            if (_isRevealed)
            {
                UpdateAcquisitionBadgeVisual(animate: false);
            }
        }

        /// <summary>
        /// Animates card dealing in from the pack origin to its rest slot.
        /// </summary>
        public void AnimateDealIn(Vector3 packOrigin, float delay, Action onComplete = null)
        {
            KillAllTweens();

            transform.localPosition = packOrigin;
            transform.localEulerAngles = Vector3.zero;
            transform.localScale = Vector3.one * 0.2f;

            Sequence seq = DOTween.Sequence();
            seq.SetDelay(delay);
            seq.Append(transform.DOLocalMove(_restPosition, 0.45f).SetEase(Ease.OutCubic));
            seq.Join(transform.DOScale(Vector3.one, 0.45f).SetEase(Ease.OutBack));
            seq.Join(transform.DOLocalRotate(_restRotation, 0.45f).SetEase(Ease.OutCubic));
            seq.OnComplete(() => onComplete?.Invoke());
        }

        /// <summary>
        /// Instantly reveals card front and triggers visual badge/rarity updates without animation.
        /// </summary>
        public void RevealImmediate()
        {
            if (_isRevealed) return;
            KillAllTweens();

            if (cardBack != null) cardBack.SetActive(false);
            if (cardFront != null) cardFront.gameObject.SetActive(true);
            _isRevealed = true;

            UpdateAcquisitionBadgeVisual(animate: false);
            PlayRarityRevealFlair();
            OnCardFlipped?.Invoke(this);
        }

        /// <summary>
        /// Plays 3D flip reveal animation with DOTween.
        /// </summary>
        public void FlipCard(Action onComplete = null)
        {
            if (_isRevealed || _isAnimating) return;

            _isAnimating = true;
            KillAllTweens();

            Sequence seq = DOTween.Sequence();

            // Epic or Legendary anticipation pulse
            bool isHighRarity = _cardData != null && (_cardData.Rarity == CardRarity.Epic || _cardData.Rarity == CardRarity.Legendary);
            if (isHighRarity)
            {
                seq.Append(transform.DOPunchScale(Vector3.one * 0.12f, 0.2f, 6, 1f));
            }

            // Phase 1: Rotate to edge (0 -> 90 degrees)
            seq.Append(transform.DOLocalRotate(new Vector3(0f, 90f, _restRotation.z), 0.16f).SetEase(Ease.InQuad));

            // Halfway: Swap back for front
            seq.AppendCallback(() =>
            {
                if (cardBack != null) cardBack.SetActive(false);
                if (cardFront != null) cardFront.gameObject.SetActive(true);
                _isRevealed = true;
                UpdateAcquisitionBadgeVisual(animate: true);
            });

            // Phase 2: Rotate back from edge (90 -> 0 degrees)
            seq.Append(transform.DOLocalRotate(_restRotation, 0.22f).SetEase(Ease.OutBack));

            // Punch scale and rarity flair
            seq.AppendCallback(() =>
            {
                PlayRarityRevealFlair();
                OnCardFlipped?.Invoke(this);
            });

            float punchAmount = isHighRarity ? 0.25f : 0.12f;
            seq.Append(transform.DOPunchScale(Vector3.one * punchAmount, 0.28f, 7, 1f));

            seq.OnComplete(() =>
            {
                _isAnimating = false;
                onComplete?.Invoke();
            });
        }

        private void UpdateAcquisitionBadgeVisual(bool animate)
        {
            EnsureAcquisitionBadge();
            if (acquisitionBadge == null) return;

            if (_acquisitionStatus == CardPackAcquisitionStatus.None)
            {
                acquisitionBadge.SetActive(false);
                return;
            }

            acquisitionBadge.SetActive(true);
            if (_acquisitionStatus == CardPackAcquisitionStatus.New)
            {
                if (acquisitionBadgeBg != null)
                {
                    acquisitionBadgeBg.color = new Color(0.96f, 0.76f, 0.15f, 1f);
                }
                if (acquisitionBadgeText != null)
                {
                    acquisitionBadgeText.text = "★ NEW";
                    acquisitionBadgeText.color = new Color(0.10f, 0.11f, 0.15f, 1f);
                }
            }
            else if (_acquisitionStatus == CardPackAcquisitionStatus.MoreCopies)
            {
                if (acquisitionBadgeBg != null)
                {
                    acquisitionBadgeBg.color = new Color(0.12f, 0.72f, 0.42f, 1f);
                }
                if (acquisitionBadgeText != null)
                {
                    acquisitionBadgeText.text = $"+{Mathf.Max(1, _copiesGained)}";
                    acquisitionBadgeText.color = Color.white;
                }
            }

            if (animate)
            {
                _badgePopTween?.Kill();
                acquisitionBadge.transform.localScale = Vector3.zero;
                _badgePopTween = acquisitionBadge.transform.DOScale(Vector3.one, 0.35f).SetEase(Ease.OutBack).SetDelay(0.05f);
            }
            else
            {
                acquisitionBadge.transform.localScale = Vector3.one;
            }
        }

        private void EnsureCardFront()
        {
            if (cardFront == null)
            {
                cardFront = GetComponentInChildren<CardDisplayUI>(true);
            }

            if (cardFront == null && cardFrontPrefab != null)
            {
                cardFront = Instantiate(cardFrontPrefab, transform);
                cardFront.name = "CardFront";
                var frontRt = cardFront.RectTransform;
                frontRt.anchorMin = Vector2.zero;
                frontRt.anchorMax = Vector2.one;
                frontRt.offsetMin = Vector2.zero;
                frontRt.offsetMax = Vector2.zero;
                frontRt.localScale = Vector3.one;
                cardFront.gameObject.SetActive(false);
            }

            if (cardFront != null && cardFront.TryGetComponent<CardVisualUI>(out var combatVisual))
            {
                combatVisual.enabled = false;
            }
        }

        private void EnsureAcquisitionBadge()
        {
            if (acquisitionBadge != null) return;

            Transform targetParent = cardFront != null ? cardFront.transform : transform;
            var existing = targetParent.Find("AcquisitionBadge");
            if (existing != null)
            {
                acquisitionBadge = existing.gameObject;
                acquisitionBadgeBg = existing.GetComponent<Image>();
                acquisitionBadgeText = existing.GetComponentInChildren<TextMeshProUGUI>(true);
                return;
            }

            var badgeObj = new GameObject("AcquisitionBadge", typeof(RectTransform), typeof(Image));
            badgeObj.transform.SetParent(targetParent, false);
            var rt = badgeObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 8f);
            rt.sizeDelta = new Vector2(78f, 26f);

            acquisitionBadgeBg = badgeObj.GetComponent<Image>();
            acquisitionBadgeBg.raycastTarget = false;

            var txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(badgeObj.transform, false);
            var txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            acquisitionBadgeText = txtObj.GetComponent<TextMeshProUGUI>();
            acquisitionBadgeText.fontSize = 12;
            acquisitionBadgeText.fontStyle = FontStyles.Bold;
            acquisitionBadgeText.alignment = TextAlignmentOptions.Center;
            acquisitionBadgeText.raycastTarget = false;

            acquisitionBadge = badgeObj;
            acquisitionBadge.SetActive(false);
        }

        private void PlayRarityRevealFlair()
        {
            if (_cardData == null || rarityGlowImage == null) return;

            Color rarityColor = CardDisplayUI.GetRarityColor(_cardData.Rarity);
            rarityGlowImage.color = rarityColor;
            rarityGlowImage.gameObject.SetActive(true);

            if (_cardData.Rarity >= CardRarity.Rare)
            {
                _glowTween = rarityGlowImage.DOFade(0.9f, 0.7f)
                    .From(0.3f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine);
            }
        }

        #region Pointer Events

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_isAnimating) return;

            _hoverTween?.Kill();
            Vector3 targetPos = _restPosition + new Vector3(0f, _isRevealed ? hoverLiftY : hoverLiftY * 0.4f, 0f);
            float targetScale = _isRevealed ? hoverScale : 1.04f;

            _hoverTween = DOTween.Sequence()
                .Append(transform.DOLocalMove(targetPos, 0.2f).SetEase(Ease.OutQuad))
                .Join(transform.DOScale(Vector3.one * targetScale, 0.2f).SetEase(Ease.OutQuad));
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isAnimating) return;

            _hoverTween?.Kill();
            _hoverTween = DOTween.Sequence()
                .Append(transform.DOLocalMove(_restPosition, 0.2f).SetEase(Ease.OutQuad))
                .Join(transform.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutQuad));
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_isAnimating) return;

            if (!_isRevealed)
            {
                FlipCard();
            }
            else
            {
                OnCardInspected?.Invoke(this);
            }
        }

        #endregion

        public void KillAllTweens()
        {
            _hoverTween?.Kill();
            _glowTween?.Kill();
            _badgePopTween?.Kill();
            transform.DOKill();
        }
    }
}
