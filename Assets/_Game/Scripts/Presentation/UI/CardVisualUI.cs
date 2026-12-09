using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;
using Game.Core.Cards;
using Game.Gameplay.Combat.Entities;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Visual component representing a single card in the player's hand.
    /// Manages card visuals, real-time cooldown lockout, ready glow, and pointer interactions.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class CardVisualUI : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IPointerClickHandler
    {
        [Header("UI Visual Bindings")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image frameBorderImage;
        [SerializeField] private Image artworkImage;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI typeBadgeText;
        [SerializeField] private Image typeBadgeBackground;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI initialCooldownBadgeText;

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

        [Header("Cooldown & Ready States")]
        [SerializeField] private GameObject cooldownOverlay;
        [SerializeField] private Image cooldownFillImage;
        [SerializeField] private TextMeshProUGUI cooldownTimerText;
        [SerializeField] private GameObject readyGlowObject;
        [SerializeField] private Image readyGlowImage;

        [Header("Interaction Settings")]
        [SerializeField] private bool allowClickToPlay = true;

        // References & State
        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;
        private CardHandSplineVisual _handVisual;
        private RuntimeCard _runtimeCard;

        private Tween _moveTween;
        private Tween _rotateTween;
        private Tween _scaleTween;
        private Tween _glowTween;

        private bool _isHovered = false;
        private bool _isDragging = false;
        private bool _wasReady = false;
        private bool _wasPlayerDead = false;
        private Color _defaultCooldownFillColor = new Color(0f, 0f, 0f, 0.75f);

        public RuntimeCard RuntimeCard => _runtimeCard;
        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());
        public CanvasGroup CanvasGroup => _canvasGroup != null ? _canvasGroup : (_canvasGroup = GetComponent<CanvasGroup>());
        public bool IsHovered => _isHovered;
        public bool IsDragging => _isDragging;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();
            if (cooldownFillImage != null)
            {
                _defaultCooldownFillColor = cooldownFillImage.color;
            }
        }

        private void Start()
        {
            // Prevent combat hand pointer handlers from intercepting events when CardVisual.prefab
            // is used statically (e.g. Pack Opening or Deck Builder).
            if (_runtimeCard == null && _handVisual == null)
            {
                enabled = false;
            }
        }

        private void OnDestroy()
        {
            KillAllTweens();
        }

        /// <summary>
        /// Initializes the card view with its runtime data and parent hand visual.
        /// </summary>
        public void Initialize(RuntimeCard runtimeCard, CardHandSplineVisual handVisual)
        {
            _runtimeCard = runtimeCard;
            _handVisual = handVisual;

            if (_runtimeCard == null || _runtimeCard.Data == null)
            {
                gameObject.SetActive(false);
                return;
            }

            enabled = true;
            var data = _runtimeCard.Data;

            if (TryGetComponent<CardDisplayUI>(out var displayUI))
            {
                displayUI.SetCardData(data);
            }
            else
            {
                // Fallback when CardVisualUI is used standalone without CardDisplayUI
                if (titleText != null)
                {
                    titleText.text = data.CardName;
                }

                if (descriptionText != null)
                {
                    descriptionText.text = data.Description;
                }

                if (typeBadgeText != null)
                {
                    typeBadgeText.text = $"{data.Element} {data.Type}";
                }

                if (initialCooldownBadgeText != null)
                {
                    initialCooldownBadgeText.text = $"{data.InitialCooldown:F1}";
                }

                if (artworkImage != null)
                {
                    if (data.CardArtwork != null)
                    {
                        artworkImage.sprite = data.CardArtwork;
                        artworkImage.color = Color.white;
                        artworkImage.enabled = true;
                    }
                    else
                    {
                        artworkImage.sprite = null;
                        artworkImage.color = GetElementColor(data.Element);
                        artworkImage.enabled = true;
                    }
                }

                Color elementColor = GetElementColor(data.Element);
                Color rarityColor = GetRarityColor(data.Rarity);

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

                UpdateCardSymbols(data);
            }

            _wasReady = _runtimeCard.IsReady;
            UpdateVisualState(forceUpdate: true);
        }

        private void Update()
        {
            if (_runtimeCard != null)
            {
                UpdateVisualState();
            }
        }

        /// <summary>
        /// Updates the real-time cooldown fill, timer text, and ready glow states.
        /// </summary>
        public void UpdateVisualState(bool forceUpdate = false)
        {
            if (_runtimeCard == null) return;

            bool isPlayerDead = IsPlayerDead();
            if (isPlayerDead)
            {
                if (!_wasPlayerDead || forceUpdate)
                {
                    _wasPlayerDead = true;
                    _wasReady = false;
                    StopReadyGlow();
                    if (cooldownOverlay != null)
                    {
                        cooldownOverlay.SetActive(true);
                    }
                    if (cooldownFillImage != null)
                    {
                        cooldownFillImage.fillAmount = 1f;
                        cooldownFillImage.color = _defaultCooldownFillColor;
                    }
                    if (cooldownTimerText != null)
                    {
                        cooldownTimerText.text = "";
                    }
                    if (_canvasGroup != null)
                    {
                        _canvasGroup.alpha = 1f;
                    }
                }
                return;
            }
            else if (_wasPlayerDead)
            {
                _wasPlayerDead = false;
                if (cooldownFillImage != null)
                {
                    cooldownFillImage.color = _defaultCooldownFillColor;
                }
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                }
            }

            bool isReady = _runtimeCard.IsReady;

            // Check if card just turned ready this frame
            if (!_wasReady && isReady)
            {
                _wasReady = true;
                PlayReadyFeedback();
            }
            else if (!isReady)
            {
                _wasReady = false;
            }

            // Update Cooldown Overlay
            if (cooldownOverlay != null)
            {
                cooldownOverlay.SetActive(!isReady);
            }

            if (!isReady)
            {
                float remaining = _runtimeCard.CurrentInitialCooldown;
                float progress = _runtimeCard.CooldownProgress;

                if (initialCooldownBadgeText != null)
                {
                    initialCooldownBadgeText.text = $"{Mathf.Max(0f, remaining):F1}";
                }

                if (cooldownFillImage != null)
                {
                    cooldownFillImage.fillAmount = 1f - progress;
                }

                if (cooldownTimerText != null)
                {
                    cooldownTimerText.text = "";
                }

                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                }

                StopReadyGlow();
            }
            else
            {
                if (initialCooldownBadgeText != null)
                {
                    initialCooldownBadgeText.text = "0.0";
                }

                if (cooldownFillImage != null)
                {
                    cooldownFillImage.fillAmount = 0f;
                }

                if (cooldownTimerText != null)
                {
                    cooldownTimerText.text = "";
                }

                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                }

                StartReadyGlow();
            }
        }

        public bool IsPlayerDead()
        {
            if (_handVisual != null)
            {
                return !_handVisual.CanPlayerAct();
            }

            var player = FindFirstObjectByType<PlayerCombatEntity>();
            return player != null && !player.IsAlive;
        }

        private void StartReadyGlow()
        {
            if (readyGlowObject != null)
            {
                readyGlowObject.SetActive(true);
            }

            if (readyGlowImage != null && (_glowTween == null || !_glowTween.IsActive()))
            {
                readyGlowImage.color = new Color(0.3f, 1f, 0.5f, 0.4f);
                _glowTween = readyGlowImage.DOFade(0.9f, 0.8f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine);
            }
        }

        private void StopReadyGlow()
        {
            if (_glowTween != null)
            {
                _glowTween.Kill();
                _glowTween = null;
            }

            if (readyGlowObject != null)
            {
                readyGlowObject.SetActive(false);
            }
        }

        private void PlayReadyFeedback()
        {
            // Subtle punch scale when card becomes ready to play
            transform.DOKill(true);
            transform.DOPunchScale(new Vector3(0.12f, 0.12f, 0f), 0.35f, 10, 1f);
        }

        #region Pointer & Interaction Events

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_isDragging) return;
            _isHovered = true;
            _handVisual?.OnCardPointerEnter(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isDragging) return;
            _isHovered = false;
            _handVisual?.OnCardPointerExit(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            // Block dragging if card is still in cooldown
            if (_runtimeCard == null || !_runtimeCard.IsReady)
            {
                eventData.pointerDrag = null;
                PlayCooldownLockShake();
                return;
            }

            // Block dragging if player is dead
            if (IsPlayerDead())
            {
                eventData.pointerDrag = null;
                PlayCooldownLockShake();
                _handVisual?.NotifyPlayerDefeated();
                return;
            }

            _isDragging = true;
            _isHovered = false;
            CanvasGroup.blocksRaycasts = false;
            _handVisual?.OnCardBeginDrag(this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_isDragging) return;
            _handVisual?.OnCardDrag(this, eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_isDragging) return;
            _isDragging = false;
            CanvasGroup.blocksRaycasts = true;
            _handVisual?.OnCardEndDrag(this, eventData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_isDragging) return;

            // Block clicking if card is still in cooldown
            if (_runtimeCard == null || !_runtimeCard.IsReady)
            {
                PlayCooldownLockShake();
                return;
            }

            // Block clicking if player is dead
            if (IsPlayerDead())
            {
                PlayCooldownLockShake();
                _handVisual?.NotifyPlayerDefeated();
                return;
            }

            if (allowClickToPlay && eventData.button == PointerEventData.InputButton.Left)
            {
                _handVisual?.OnCardClicked(this);
            }
        }

        /// <summary>
        /// Subtle horizontal wobble/shake feedback when attempting to interact with a locked card.
        /// </summary>
        public void PlayCooldownLockShake()
        {
            transform.DOKill(true);
            transform.DOShakePosition(0.22f, new Vector3(10f, 0f, 0f), 18, 90f);
        }

        #endregion

        #region Animation Helpers

        /// <summary>
        /// Animates card transform smoothly to target local position, rotation, and scale.
        /// </summary>
        public void AnimateTo(Vector3 targetLocalPos, Quaternion targetLocalRot, Vector3 targetScale, float duration, Ease ease)
        {
            KillTransformTweens();

            _moveTween = transform.DOLocalMove(targetLocalPos, duration).SetEase(ease);
            _rotateTween = transform.DOLocalRotateQuaternion(targetLocalRot, duration).SetEase(ease);
            _scaleTween = transform.DOScale(targetScale, duration).SetEase(ease);
        }

        /// <summary>
        /// Animates card being cast: zooms slightly, flies toward playfield, and fades out.
        /// </summary>
        public void AnimatePlay(Vector3 targetLocalPos, float duration, Action onComplete)
        {
            KillAllTweens();

            Sequence seq = DOTween.Sequence();
            seq.Append(transform.DOLocalMove(targetLocalPos, duration).SetEase(Ease.OutQuad));
            seq.Join(transform.DOScale(Vector3.one * 1.3f, duration * 0.5f).SetEase(Ease.OutQuad));
            seq.Join(transform.DOLocalRotate(Vector3.zero, duration));
            seq.Append(CanvasGroup.DOFade(0f, duration * 0.5f).SetEase(Ease.InQuad));
            seq.OnComplete(() => onComplete?.Invoke());
        }

        /// <summary>
        /// Animates card being discarded: shrinks and flies towards discard pile anchor.
        /// </summary>
        public void AnimateDiscard(Vector3 targetLocalPos, float duration, Action onComplete)
        {
            KillAllTweens();

            Sequence seq = DOTween.Sequence();
            seq.Append(transform.DOLocalMove(targetLocalPos, duration).SetEase(Ease.InBack));
            seq.Join(transform.DOScale(Vector3.one * 0.4f, duration).SetEase(Ease.InQuad));
            seq.Join(CanvasGroup.DOFade(0f, duration).SetEase(Ease.InQuad));
            seq.OnComplete(() => onComplete?.Invoke());
        }

        public void KillTransformTweens()
        {
            _moveTween?.Kill();
            _rotateTween?.Kill();
            _scaleTween?.Kill();
        }

        public void KillAllTweens()
        {
            KillTransformTweens();
            _glowTween?.Kill();
            transform.DOKill();
            if (_canvasGroup != null) _canvasGroup.DOKill();
        }

        #endregion

        #region Color Themes

        private void UpdateCardSymbols(CardDataSO data)
        {
            if (cardTypeSymbolImage != null)
            {
                Sprite typeSprite = data.Type == CardType.Attack ? attackSymbolSprite : defendSymbolSprite;
                cardTypeSymbolImage.sprite = typeSprite;
                cardTypeSymbolImage.enabled = typeSprite != null;
            }

            if (elementSymbolImage != null)
            {
                Sprite elemSprite = data.Element switch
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

        #endregion
    }
}
