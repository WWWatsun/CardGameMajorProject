using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using DG.Tweening;
using NaughtyAttributes;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Base class for all UI View prefabs (screens, popups, modals, overlays).
    /// Orchestrates child element animations like a PowerPoint slide and responds to game events.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(CanvasGroup))]
    public class UIView : MonoBehaviour
    {
        [Header("Identity & Layer")]
        [Tooltip("Unique ID for this view prefab (e.g. 'DeckBuilder', 'CardInspector', 'Settings').")]
        [SerializeField] private string viewId;

        [Tooltip("The UI layer this view belongs to.")]
        [SerializeField] private UILayer layer = UILayer.Screen;

        [Header("Settings")]
        [Tooltip("Whether to hide this view on Awake/Start.")]
        [SerializeField] private bool hideOnAwake = true;

        [Tooltip("Blocks user clicks/raycasts while transitions are running.")]
        [SerializeField] private bool blockRaycastsDuringTransition = true;

        [Tooltip("If true, automatically gathers all UIElementAnimator and UIStaggerGroup components.")]
        [SerializeField] private bool autoCollectAnimators = true;

        [Header("Game Event Triggers")]
        [Tooltip("String signals that will show this view when triggered via UIEventBus.")]
        [SerializeField] private List<string> showEventIds = new();

        [Tooltip("String signals that will hide this view when triggered via UIEventBus.")]
        [SerializeField] private List<string> hideEventIds = new();

        [Tooltip("ScriptableObject game events that will show this view.")]
        [SerializeField] private List<GameEventSO> showEventChannels = new();

        [Tooltip("ScriptableObject game events that will hide this view.")]
        [SerializeField] private List<GameEventSO> hideEventChannels = new();

        [Header("Child Element Animators")]
        [SerializeField] private UIElementAnimator viewRootAnimator;
        [SerializeField] private List<UIElementAnimator> childAnimators = new();
        [SerializeField] private List<UIStaggerGroup> staggerGroups = new();

        [Header("Events")]
        public UnityEvent onShowStarted;
        public UnityEvent onShowCompleted;
        public UnityEvent onHideStarted;
        public UnityEvent onHideCompleted;

        private CanvasGroup _canvasGroup;
        private RectTransform _rectTransform;
        private ViewState _currentState = ViewState.Visible;
        private Sequence _masterSequence;

        public string ViewId => viewId;
        public UILayer Layer => layer;
        public ViewState CurrentState => _currentState;
        public bool IsVisible => _currentState == ViewState.Visible || _currentState == ViewState.Showing;

        protected virtual void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            _rectTransform = GetComponent<RectTransform>();

            if (autoCollectAnimators)
            {
                CollectAnimators();
            }

            if (UIViewManager.Instance != null && !string.IsNullOrEmpty(viewId))
            {
                UIViewManager.Instance.RegisterView(this);
            }

            if (hideOnAwake)
            {
                InstantHide();
            }
        }

        protected virtual void OnEnable()
        {
            RegisterEventListeners();
            if (UIViewManager.Instance != null && !string.IsNullOrEmpty(viewId))
            {
                UIViewManager.Instance.RegisterView(this);
            }
        }

        protected virtual void OnDisable()
        {
            UnregisterEventListeners();
            KillMasterSequence();
        }

        protected virtual void OnDestroy()
        {
            KillMasterSequence();
        }

        [Button("Collect Child Animators")]
        public void CollectAnimators()
        {
            childAnimators.Clear();
            staggerGroups.Clear();

            viewRootAnimator = GetComponent<UIElementAnimator>();

            var allAnimators = GetComponentsInChildren<UIElementAnimator>(true);
            foreach (var anim in allAnimators)
            {
                if (anim.gameObject != gameObject)
                {
                    childAnimators.Add(anim);
                }
            }

            var allStaggers = GetComponentsInChildren<UIStaggerGroup>(true);
            staggerGroups.AddRange(allStaggers);
        }

        private void RegisterEventListeners()
        {
            // Register string signal events
            foreach (var evt in showEventIds)
            {
                if (!string.IsNullOrEmpty(evt))
                    UIEventBus.RegisterSignalListener(evt, OnShowSignalReceived);
            }

            foreach (var evt in hideEventIds)
            {
                if (!string.IsNullOrEmpty(evt))
                    UIEventBus.RegisterSignalListener(evt, OnHideSignalReceived);
            }

            // Register ScriptableObject event channels
            foreach (var channel in showEventChannels)
            {
                if (channel != null)
                    channel.RegisterListener(OnShowSignalReceived);
            }

            foreach (var channel in hideEventChannels)
            {
                if (channel != null)
                    channel.RegisterListener(OnHideSignalReceived);
            }
        }

        private void UnregisterEventListeners()
        {
            foreach (var evt in showEventIds)
            {
                if (!string.IsNullOrEmpty(evt))
                    UIEventBus.UnregisterSignalListener(evt, OnShowSignalReceived);
            }

            foreach (var evt in hideEventIds)
            {
                if (!string.IsNullOrEmpty(evt))
                    UIEventBus.UnregisterSignalListener(evt, OnHideSignalReceived);
            }

            foreach (var channel in showEventChannels)
            {
                if (channel != null)
                    channel.UnregisterListener(OnShowSignalReceived);
            }

            foreach (var channel in hideEventChannels)
            {
                if (channel != null)
                    channel.UnregisterListener(OnHideSignalReceived);
            }
        }

        private void OnShowSignalReceived(object payload) => Show(payload);
        private void OnHideSignalReceived(object payload) => Hide();

        /// <summary>
        /// Show this view with PowerPoint-style animations across all child elements.
        /// </summary>
        [Button("Show View")]
        public virtual void Show(object payload = null, Action onComplete = null)
        {
            KillMasterSequence();
            gameObject.SetActive(true);
            _currentState = ViewState.Showing;

            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }

            transform.SetAsLastSibling();

            OnBeforeShow(payload);
            onShowStarted?.Invoke();

            if (blockRaycastsDuringTransition && _canvasGroup != null)
            {
                _canvasGroup.blocksRaycasts = false;
            }

            _masterSequence = DOTween.Sequence();

            // 1. Play Root Animator if present
            if (viewRootAnimator != null && viewRootAnimator.InTransition.enabled)
            {
                var rootSeq = viewRootAnimator.PlayIn();
                if (rootSeq != null) _masterSequence.Join(rootSeq);
            }

            // 2. Play Stagger Groups
            foreach (var group in staggerGroups)
            {
                if (group != null)
                {
                    var groupSeq = group.PlayIn();
                    if (groupSeq != null) _masterSequence.Join(groupSeq);
                }
            }

            // 3. Play individual child elements (that are not part of stagger groups)
            foreach (var el in childAnimators)
            {
                if (el == null) continue;
                if (IsPartOfStaggerGroup(el)) continue;

                var elSeq = el.PlayIn();
                if (elSeq != null)
                {
                    _masterSequence.Join(elSeq);
                }
            }

            if (_masterSequence == null || _masterSequence.Duration() <= 0.001f)
            {
                KillMasterSequence();
                _currentState = ViewState.Visible;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                    _canvasGroup.blocksRaycasts = true;
                    _canvasGroup.interactable = true;
                }

                OnShowCompleted();
                onShowCompleted?.Invoke();
                onComplete?.Invoke();
                return;
            }

            _masterSequence.OnComplete(() =>
            {
                _currentState = ViewState.Visible;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                    _canvasGroup.blocksRaycasts = true;
                    _canvasGroup.interactable = true;
                }

                OnShowCompleted();
                onShowCompleted?.Invoke();
                onComplete?.Invoke();
            });
        }

        /// <summary>
        /// Hide this view with exit transitions.
        /// </summary>
        [Button("Hide View")]
        public virtual void Hide(Action onComplete = null)
        {
            if (_currentState == ViewState.Hidden)
            {
                onComplete?.Invoke();
                return;
            }

            KillMasterSequence();
            _currentState = ViewState.Hiding;

            OnBeforeHide();
            onHideStarted?.Invoke();

            if (blockRaycastsDuringTransition && _canvasGroup != null)
            {
                _canvasGroup.blocksRaycasts = false;
            }

            _masterSequence = DOTween.Sequence();

            // 1. Play Stagger Groups Out
            foreach (var group in staggerGroups)
            {
                if (group != null)
                {
                    var groupSeq = group.PlayOut(true);
                    if (groupSeq != null) _masterSequence.Join(groupSeq);
                }
            }

            // 2. Play individual child animators Out
            foreach (var el in childAnimators)
            {
                if (el == null) continue;
                if (IsPartOfStaggerGroup(el)) continue;

                var elSeq = el.PlayOut();
                if (elSeq != null)
                {
                    _masterSequence.Join(elSeq);
                }
            }

            // 3. Play Root Animator Out
            if (viewRootAnimator != null && viewRootAnimator.OutTransition.enabled)
            {
                var rootSeq = viewRootAnimator.PlayOut();
                if (rootSeq != null) _masterSequence.Join(rootSeq);
            }

            if (_masterSequence == null || _masterSequence.Duration() <= 0.001f)
            {
                KillMasterSequence();
                _currentState = ViewState.Hidden;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                    _canvasGroup.blocksRaycasts = false;
                    _canvasGroup.interactable = false;
                }
                gameObject.SetActive(false);

                if (layer == UILayer.Screen && UIViewManager.Instance != null)
                {
                    UIViewManager.Instance.ClearCurrentScreen(this);
                }

                OnHideCompleted();
                onHideCompleted?.Invoke();
                onComplete?.Invoke();
                return;
            }

            _masterSequence.OnComplete(() =>
            {
                _currentState = ViewState.Hidden;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                    _canvasGroup.blocksRaycasts = false;
                    _canvasGroup.interactable = false;
                }
                gameObject.SetActive(false);

                if (layer == UILayer.Screen && UIViewManager.Instance != null)
                {
                    UIViewManager.Instance.ClearCurrentScreen(this);
                }

                OnHideCompleted();
                onHideCompleted?.Invoke();
                onComplete?.Invoke();
            });
        }

        /// <summary>
        /// Instantly hides this view without playing animations.
        /// </summary>
        [Button("Instant Hide")]
        public virtual void InstantHide()
        {
            KillMasterSequence();
            _currentState = ViewState.Hidden;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.blocksRaycasts = false;
                _canvasGroup.interactable = false;
            }

            if (layer == UILayer.Screen && UIViewManager.Instance != null)
            {
                UIViewManager.Instance.ClearCurrentScreen(this);
            }

            gameObject.SetActive(false);
        }

        /// <summary>
        /// Instantly shows this view and skips all transition animations.
        /// </summary>
        [Button("Instant Show")]
        public virtual void InstantShow()
        {
            KillMasterSequence();
            gameObject.SetActive(true);
            _currentState = ViewState.Visible;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f;
                _canvasGroup.blocksRaycasts = true;
                _canvasGroup.interactable = true;
            }

            foreach (var el in childAnimators)
            {
                if (el != null) el.ResetToDefault();
            }
        }

        private bool IsPartOfStaggerGroup(UIElementAnimator element)
        {
            for (int i = 0; i < staggerGroups.Count; i++)
            {
                if (staggerGroups[i] != null && staggerGroups[i].Elements.Contains(element))
                {
                    return true;
                }
            }
            return false;
        }

        private void KillMasterSequence()
        {
            if (_masterSequence != null && _masterSequence.IsActive())
            {
                _masterSequence.Kill();
                _masterSequence = null;
            }
        }

        // Virtual lifecycle hooks for derived view classes
        protected virtual void OnBeforeShow(object payload) { }
        protected virtual void OnShowCompleted() { }
        protected virtual void OnBeforeHide() { }
        protected virtual void OnHideCompleted() { }
    }
}
