using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DG.Tweening;

namespace Game.Presentation.UI
{
    /// <summary>
    /// Visual booster pack object in the Pack Opening scene.
    /// Manages idle floating, breathing scale, shake anticipation, and burst open animations.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class PackBoosterVisualUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("UI Visual Bindings")]
        [SerializeField] private Image packFoilImage;
        [SerializeField] private Image packBorderImage;
        [SerializeField] private TextMeshProUGUI packTitleText;
        [SerializeField] private TextMeshProUGUI promptText;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;

        private Tween _floatTween;
        private Tween _scaleTween;
        private Tween _promptTween;
        private bool _isOpening = false;
        private bool _isClickable = true;
        private Vector3 _originalLocalPos;

        public event Action OnPackClicked;
        public bool IsClickable => _isClickable && !_isOpening;
        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());

        private void EnsureComponents()
        {
            if (_rectTransform == null) _rectTransform = GetComponent<RectTransform>();
            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            if (_originalLocalPos == Vector3.zero) _originalLocalPos = transform.localPosition;
        }

        private void Awake()
        {
            EnsureComponents();
        }

        private void Start()
        {
            PlayIdle();
        }

        private void OnDestroy()
        {
            KillAllTweens();
        }

        /// <summary>
        /// Plays continuous idle floating and breathing animations.
        /// </summary>
        public void PlayIdle()
        {
            EnsureComponents();
            KillAllTweens();
            _isOpening = false;
            _isClickable = true;

            transform.localPosition = _originalLocalPos;
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;
            gameObject.SetActive(true);

            // Floating bob
            _floatTween = transform.DOLocalMoveY(_originalLocalPos.y + 15f, 1.25f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine);

            // Breathing scale
            _scaleTween = transform.DOScale(Vector3.one * 1.04f, 1.1f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine);

            // Pulse click prompt
            if (promptText != null)
            {
                promptText.alpha = 1f;
                _promptTween = promptText.DOFade(0.35f, 0.75f)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetEase(Ease.InOutSine);
            }
        }

        /// <summary>
        /// Plays the anticipation shake, swell, and burst-open sequence.
        /// </summary>
        public void AnimateOpen(Action onBurstComplete)
        {
            if (_isOpening) return;
            _isOpening = true;
            _isClickable = false;

            KillAllTweens();

            Sequence seq = DOTween.Sequence();

            // Swell up slightly
            seq.Append(transform.DOScale(Vector3.one * 1.15f, 0.25f).SetEase(Ease.OutQuad));

            // Violent anticipation shake
            seq.Append(transform.DOShakePosition(0.55f, new Vector3(22f, 12f, 0f), 24, 90f));
            seq.Join(transform.DOShakeRotation(0.55f, new Vector3(0f, 0f, 10f), 20));

            // Final swell & burst away
            seq.Append(transform.DOScale(Vector3.one * 1.3f, 0.15f).SetEase(Ease.InQuad));
            seq.Append(transform.DOScale(Vector3.zero, 0.2f).SetEase(Ease.InBack));
            if (_canvasGroup != null) seq.Join(_canvasGroup.DOFade(0f, 0.18f).SetEase(Ease.InQuad));

            seq.OnComplete(() =>
            {
                gameObject.SetActive(false);
                onBurstComplete?.Invoke();
            });
        }

        /// <summary>
        /// Re-animates the booster pack back into view for opening another pack.
        /// </summary>
        public void ResetVisual(Action onComplete = null)
        {
            EnsureComponents();
            KillAllTweens();
            _isOpening = false;
            _isClickable = false;

            gameObject.SetActive(true);
            transform.localPosition = _originalLocalPos;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.zero;
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;

            Sequence seq = DOTween.Sequence();
            seq.Append(transform.DOScale(Vector3.one, 0.35f).SetEase(Ease.OutBack));
            if (_canvasGroup != null) seq.Join(_canvasGroup.DOFade(1f, 0.3f));
            seq.OnComplete(() =>
            {
                _isClickable = true;
                PlayIdle();
                onComplete?.Invoke();
            });
        }

        public void SetPackInfo(string title, Color accentColor)
        {
            if (packTitleText != null)
            {
                packTitleText.text = title;
            }

            if (packBorderImage != null)
            {
                packBorderImage.color = accentColor;
            }
        }

        #region Pointer Events

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!_isClickable || _isOpening) return;
            OnPackClicked?.Invoke();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!_isClickable || _isOpening) return;
            transform.DOScale(Vector3.one * 1.08f, 0.2f).SetEase(Ease.OutQuad);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isClickable || _isOpening) return;
            transform.DOScale(Vector3.one, 0.2f).SetEase(Ease.OutQuad);
        }

        #endregion

        public void KillAllTweens()
        {
            _floatTween?.Kill();
            _scaleTween?.Kill();
            _promptTween?.Kill();
            transform.DOKill();
            if (_canvasGroup != null) _canvasGroup.DOKill();
        }
    }
}
