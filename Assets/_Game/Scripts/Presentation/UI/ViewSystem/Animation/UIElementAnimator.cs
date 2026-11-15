using System;
using UnityEngine;
using DG.Tweening;
using NaughtyAttributes;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Component placed on individual UI elements within a view to give them
    /// PowerPoint-style transitions (In, Out, Idle/Emphasis).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public class UIElementAnimator : MonoBehaviour
    {
        [Header("Transitions")]
        [SerializeField] private UITransition inTransition = new()
        {
            enabled = true,
            playMode = UIPlayMode.Parallel
        };

        [SerializeField] private UITransition outTransition = new()
        {
            enabled = true,
            playMode = UIPlayMode.Parallel
        };

        [SerializeField] private UITransition idleTransition = new()
        {
            enabled = false,
            loops = -1,
            loopType = LoopType.Yoyo
        };

        [Header("Configuration")]
        [Tooltip("Automatically add a CanvasGroup if none exists (required for Fade transitions).")]
        [SerializeField] private bool autoEnsureCanvasGroup = true;

        [Tooltip("Automatically start the Idle transition after the In transition finishes.")]
        [SerializeField] private bool autoPlayIdleAfterIn = false;

        private RectTransform _rectTransform;
        private CanvasGroup _canvasGroup;

        // Base transform cache (for reference offsets)
        private Vector2 _basePosition;
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _baseRotation = Vector3.zero;
        private float _baseAlpha = 1f;
        private bool _isInitialized = false;

        private Sequence _activeSequence;

        public RectTransform RectTransform => _rectTransform != null ? _rectTransform : (_rectTransform = GetComponent<RectTransform>());
        public CanvasGroup CanvasGroup => _canvasGroup != null ? _canvasGroup : (_canvasGroup = GetComponent<CanvasGroup>());
        public UITransition InTransition => inTransition;
        public UITransition OutTransition => outTransition;

        private void Awake()
        {
            Initialize();
        }

        private void OnDestroy()
        {
            KillActiveSequence();
        }

        private void OnDisable()
        {
            KillActiveSequence();
        }

        public void Initialize()
        {
            if (_isInitialized) return;

            _rectTransform = GetComponent<RectTransform>();
            _canvasGroup = GetComponent<CanvasGroup>();

            if (_canvasGroup == null && autoEnsureCanvasGroup)
            {
                // Check if any transition uses Fade
                if (UsesFade())
                {
                    _canvasGroup = gameObject.AddComponent<CanvasGroup>();
                }
            }

            CacheBaseTransform();
            _isInitialized = true;
        }

        private bool UsesFade()
        {
            return CheckTransitionUsesFade(inTransition) ||
                   CheckTransitionUsesFade(outTransition) ||
                   CheckTransitionUsesFade(idleTransition);
        }

        private bool CheckTransitionUsesFade(UITransition transition)
        {
            if (transition == null || !transition.enabled) return false;
            var actions = transition.GetAllActions();
            return actions.Exists(a => a.animationType == UIAnimationType.Fade);
        }

        public void CacheBaseTransform()
        {
            if (_rectTransform == null) _rectTransform = GetComponent<RectTransform>();
            _basePosition = _rectTransform.anchoredPosition;
            _baseScale = _rectTransform.localScale;
            _baseRotation = _rectTransform.localEulerAngles;

            if (_canvasGroup != null)
            {
                _baseAlpha = _canvasGroup.alpha;
            }
        }

        /// <summary>
        /// Resets the element to its base transform and alpha.
        /// </summary>
        [Button("Reset To Default")]
        public void ResetToDefault()
        {
            KillActiveSequence();
            if (!_isInitialized) Initialize();

            if (_rectTransform != null)
            {
                _rectTransform.anchoredPosition = _basePosition;
                _rectTransform.localScale = _baseScale;
                _rectTransform.localEulerAngles = _baseRotation;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = _baseAlpha;
            }
        }

        /// <summary>
        /// Snaps the element to the initial starting values of the In transition.
        /// </summary>
        public void PrepareForInTransition()
        {
            if (!_isInitialized) Initialize();
            inTransition.ApplyInitialState(_rectTransform, _canvasGroup, _basePosition, _baseScale, _baseRotation);
        }

        /// <summary>
        /// Plays the In (Entrance) transition.
        /// </summary>
        [Button("Test Play In")]
        public Sequence PlayIn(float extraDelay = 0f, Action onComplete = null)
        {
            if (!_isInitialized) Initialize();
            KillActiveSequence();

            PrepareForInTransition();

            _activeSequence = inTransition.BuildSequence(_rectTransform, _canvasGroup, _basePosition, _baseScale, _baseRotation, extraDelay);
            if (_activeSequence == null)
            {
                ResetToDefault();
                onComplete?.Invoke();
                return null;
            }

            _activeSequence.OnComplete(() =>
            {
                onComplete?.Invoke();
                if (autoPlayIdleAfterIn && idleTransition.enabled)
                {
                    PlayIdle();
                }
            });

            return _activeSequence;
        }

        /// <summary>
        /// Plays the Out (Exit) transition.
        /// </summary>
        [Button("Test Play Out")]
        public Sequence PlayOut(float extraDelay = 0f, Action onComplete = null)
        {
            if (!_isInitialized) Initialize();
            KillActiveSequence();

            _activeSequence = outTransition.BuildSequence(_rectTransform, _canvasGroup, _basePosition, _baseScale, _baseRotation, extraDelay);
            if (_activeSequence == null)
            {
                onComplete?.Invoke();
                return null;
            }

            _activeSequence.OnComplete(() =>
            {
                onComplete?.Invoke();
            });

            return _activeSequence;
        }

        /// <summary>
        /// Plays the Idle (Emphasis/Looping) transition.
        /// </summary>
        [Button("Test Play Idle")]
        public Sequence PlayIdle(float extraDelay = 0f)
        {
            if (!_isInitialized) Initialize();
            KillActiveSequence();

            _activeSequence = idleTransition.BuildSequence(_rectTransform, _canvasGroup, _basePosition, _baseScale, _baseRotation, extraDelay);
            return _activeSequence;
        }

        public void KillActiveSequence()
        {
            if (_activeSequence != null && _activeSequence.IsActive())
            {
                _activeSequence.Kill();
                _activeSequence = null;
            }
        }
    }
}
