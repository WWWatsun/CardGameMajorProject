using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DG.Tweening;
using Game.Core.Cards;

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
        [SerializeField] private Image rarityGlowImage;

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
        private Tween _glowTween;
        private Tween _hoverTween;

        public event Action<PackOpeningCardUI> OnCardFlipped;
        public event Action<PackOpeningCardUI> OnCardInspected;

        public CardDataSO CardData => _cardData;
        public int SlotIndex => _slotIndex;
        public bool IsRevealed => _isRevealed;
        public bool IsAnimating => _isAnimating;
        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
        }

        private void OnDestroy()
        {
            KillAllTweens();
        }

        /// <summary>
        /// Configures card data and target rest position.
        /// </summary>
        public void Setup(CardDataSO cardData, int slotIndex, Vector3 restPosition, Vector3 restRotation)
        {
            _cardData = cardData;
            _slotIndex = slotIndex;
            _restPosition = restPosition;
            _restRotation = restRotation;

            KillAllTweens();

            _isRevealed = false;
            _isAnimating = false;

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

            transform.localPosition = _restPosition;
            transform.localEulerAngles = _restRotation;
            transform.localScale = Vector3.one;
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
            transform.DOKill();
        }
    }
}
