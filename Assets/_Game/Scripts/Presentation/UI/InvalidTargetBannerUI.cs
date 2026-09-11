using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Top-of-screen animated notification banner.
    /// Displays warning feedback when the player attempts to play a card on an invalid target
    /// (e.g. "Cannot attack an ally!" or "Cannot apply buffs to an enemy!").
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    [RequireComponent(typeof(RectTransform))]
    public class InvalidTargetBannerUI : MonoBehaviour
    {
        public static InvalidTargetBannerUI Instance { get; private set; }

        [Header("UI Bindings")]
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private Image bannerBackground;

        [Header("Animation Settings")]
        [SerializeField] private float showYPosition = -60f;
        [SerializeField] private float hiddenYPosition = 80f;
        [SerializeField] private float slideDuration = 0.28f;
        [SerializeField] private float defaultDuration = 1.3f;

        private CanvasGroup _canvasGroup;
        private RectTransform _rectTransform;
        private Sequence _displaySequence;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _canvasGroup = GetComponent<CanvasGroup>();
            _rectTransform = GetComponent<RectTransform>();

            // Hide initially
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _rectTransform.anchoredPosition = new Vector2(0f, hiddenYPosition);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            _displaySequence?.Kill();
        }

        /// <summary>
        /// Displays the invalid target banner with a custom message.
        /// </summary>
        public void Show(string message, float duration = -1f)
        {
            if (duration <= 0f) duration = defaultDuration;

            if (messageText != null)
            {
                messageText.text = $"<color=#FF5555>[!] INVALID TARGET:</color> {message}";
            }

            _displaySequence?.Kill();
            _rectTransform.DOKill();

            _canvasGroup.alpha = 0f;
            _rectTransform.anchoredPosition = new Vector2(0f, hiddenYPosition);

            _displaySequence = DOTween.Sequence();

            // 1. Slide down from top + fade in
            _displaySequence.Append(_rectTransform.DOAnchorPosY(showYPosition, slideDuration).SetEase(Ease.OutBack));
            _displaySequence.Join(_canvasGroup.DOFade(1f, slideDuration * 0.7f));

            // 2. Subtle horizontal wobble shake to catch player's attention
            _displaySequence.Append(_rectTransform.DOShakePosition(0.2f, new Vector3(10f, 0f, 0f), 15, 90f));

            // 3. Hold on screen
            _displaySequence.AppendInterval(duration);

            // 4. Slide back up + fade out
            _displaySequence.Append(_rectTransform.DOAnchorPosY(hiddenYPosition, slideDuration * 0.8f).SetEase(Ease.InQuad));
            _displaySequence.Join(_canvasGroup.DOFade(0f, slideDuration * 0.8f));
        }
    }
}
