using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using NaughtyAttributes;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Central manager for UI view prefabs, layer stacking, navigation history, and transitions.
    /// Listens to UIEventBus requests to show/hide views cleanly across the game.
    /// </summary>
    [DisallowMultipleComponent]
    public class UIViewManager : MonoBehaviour
    {
        public static UIViewManager Instance { get; private set; }

        [Header("Layer Roots")]
        [SerializeField] private RectTransform backgroundLayer;
        [SerializeField] private RectTransform screenLayer;
        [SerializeField] private RectTransform hudLayer;
        [SerializeField] private RectTransform popupLayer;
        [SerializeField] private RectTransform overlayLayer;
        [SerializeField] private RectTransform toastLayer;

        [Header("Modal Dimmer (Optional)")]
        [SerializeField] private CanvasGroup popupDimmer;
        [SerializeField] private float dimmerFadeDuration = 0.25f;

        [Header("View Prefabs / Scene Views")]
        [Tooltip("Pre-registered view prefabs or scene instances.")]
        [SerializeField] private List<UIView> registeredViews = new();

        // Runtime dictionary of views by viewId
        private readonly Dictionary<string, UIView> _viewsById = new();
        
        // Navigation stack for Screens (Back button support)
        private readonly Stack<string> _screenHistory = new();
        
        // Active popups stack
        private readonly List<UIView> _activePopups = new();

        private string _currentScreenId;
        public string CurrentScreenId => _currentScreenId;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _currentScreenId = null;
            _screenHistory.Clear();
            _activePopups.Clear();
            _viewsById.Clear();

            EnsureLayers();
            RegisterInitialViews();
            EnsureDimmerState();
        }

        public void EnsureLayers()
        {
            var rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.sizeDelta = Vector2.zero;
                rt.localScale = Vector3.one;
            }

            if (screenLayer == null) screenLayer = CreateLayer("ScreenLayer", 1);
            if (popupLayer == null) popupLayer = CreateLayer("PopupLayer", 2);
            if (overlayLayer == null) overlayLayer = CreateLayer("OverlayLayer", 3);
        }

        private RectTransform CreateLayer(string layerName, int siblingIndex)
        {
            var child = transform.Find(layerName);
            if (child != null) return child as RectTransform;

            var go = new GameObject(layerName, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var layerRt = go.GetComponent<RectTransform>();
            layerRt.anchorMin = Vector2.zero;
            layerRt.anchorMax = Vector2.one;
            layerRt.offsetMin = Vector2.zero;
            layerRt.offsetMax = Vector2.zero;
            layerRt.sizeDelta = Vector2.zero;
            layerRt.localScale = Vector3.one;
            go.transform.SetSiblingIndex(siblingIndex);
            return layerRt;
        }

        private void OnEnable()
        {
            UIEventBus.OnShowViewRequested += OnShowRequested;
            UIEventBus.OnHideViewRequested += OnHideRequested;
            UIEventBus.OnToggleViewRequested += OnToggleRequested;
        }

        private void OnDisable()
        {
            UIEventBus.OnShowViewRequested -= OnShowRequested;
            UIEventBus.OnHideViewRequested -= OnHideRequested;
            UIEventBus.OnToggleViewRequested -= OnToggleRequested;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void RegisterInitialViews()
        {
            foreach (var view in registeredViews)
            {
                if (view != null && !string.IsNullOrEmpty(view.ViewId))
                {
                    RegisterView(view);
                }
            }
        }

        public void RegisterView(UIView view)
        {
            if (view == null || string.IsNullOrEmpty(view.ViewId)) return;

            if (_viewsById.ContainsKey(view.ViewId))
            {
                _viewsById[view.ViewId] = view;
            }
            else
            {
                _viewsById.Add(view.ViewId, view);
            }

            // Register interchangeable aliases (MapSelectionView <-> NodeSelectionView)
            if (string.Equals(view.ViewId, "MapSelectionView", StringComparison.OrdinalIgnoreCase) && !_viewsById.ContainsKey("NodeSelectionView"))
            {
                _viewsById["NodeSelectionView"] = view;
            }
            else if (string.Equals(view.ViewId, "NodeSelectionView", StringComparison.OrdinalIgnoreCase) && !_viewsById.ContainsKey("MapSelectionView"))
            {
                _viewsById["MapSelectionView"] = view;
            }

            // Assign to appropriate layer if parent is null or default
            RectTransform targetLayer = GetLayerTransform(view.Layer);
            if (targetLayer != null && view.transform.parent != targetLayer)
            {
                view.transform.SetParent(targetLayer, false);
            }
        }

        public string NormalizeViewId(string viewId)
        {
            if (string.IsNullOrEmpty(viewId)) return viewId;
            if (string.Equals(viewId, "NodeSelectionView", StringComparison.OrdinalIgnoreCase) && !_viewsById.ContainsKey("NodeSelectionView") && _viewsById.ContainsKey("MapSelectionView"))
            {
                return "MapSelectionView";
            }
            if (string.Equals(viewId, "MapSelectionView", StringComparison.OrdinalIgnoreCase) && !_viewsById.ContainsKey("MapSelectionView") && _viewsById.ContainsKey("NodeSelectionView"))
            {
                return "NodeSelectionView";
            }
            return viewId;
        }

        public RectTransform GetLayerTransform(UILayer layer)
        {
            var fallback = transform as RectTransform;
            return layer switch
            {
                UILayer.Background => backgroundLayer != null ? backgroundLayer : fallback,
                UILayer.Screen => screenLayer != null ? screenLayer : fallback,
                UILayer.HUD => hudLayer != null ? hudLayer : fallback,
                UILayer.Popup => popupLayer != null ? popupLayer : fallback,
                UILayer.Overlay => overlayLayer != null ? overlayLayer : fallback,
                UILayer.Toast => toastLayer != null ? toastLayer : fallback,
                _ => screenLayer != null ? screenLayer : fallback
            };
        }

        private void OnShowRequested(string viewId, object payload) => ShowView(viewId, payload);
        private void OnHideRequested(string viewId) => HideView(viewId);
        private void OnToggleRequested(string viewId) => ToggleView(viewId);

        /// <summary>
        /// Shows a view by viewId. Handles Screen switching and Popup layering automatically.
        /// </summary>
        public void ShowView(string viewId, object payload = null, Action onComplete = null)
        {
            viewId = NormalizeViewId(viewId);
            if (!_viewsById.TryGetValue(viewId, out var view))
            {
                var allViews = FindObjectsByType<UIView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var v in allViews)
                {
                    if (v != null && v.ViewId == viewId)
                    {
                        RegisterView(v);
                        view = v;
                        break;
                    }
                }
            }

            if (view == null)
            {
                Debug.LogWarning($"[UIViewManager] View with ID '{viewId}' is not registered.");
                return;
            }

            if (view.Layer == UILayer.Screen)
            {
                ShowScreenInternal(view, payload, onComplete);
            }
            else if (view.Layer == UILayer.Popup)
            {
                ShowPopupInternal(view, payload, onComplete);
            }
            else
            {
                view.Show(payload, onComplete);
            }
        }

        private void ShowScreenInternal(UIView nextScreen, object payload, Action onComplete)
        {
            if (!string.IsNullOrEmpty(_currentScreenId) && _viewsById.TryGetValue(_currentScreenId, out var currentScreen))
            {
                if (currentScreen.ViewId != nextScreen.ViewId)
                {
                    _screenHistory.Push(_currentScreenId);
                    currentScreen.Hide();
                }
            }

            // Guarantee that any other active screen views are hidden so full screens never overlap
            foreach (var kvp in _viewsById)
            {
                var otherView = kvp.Value;
                if (otherView != null && otherView != nextScreen && otherView.Layer == UILayer.Screen && otherView.gameObject.activeSelf)
                {
                    otherView.Hide();
                }
            }

            _currentScreenId = nextScreen.ViewId;
            nextScreen.transform.SetAsLastSibling();
            nextScreen.Show(payload, onComplete);
        }

        private void ShowPopupInternal(UIView popup, object payload, Action onComplete)
        {
            if (!_activePopups.Contains(popup))
            {
                _activePopups.Add(popup);
            }

            UpdateDimmer(true);
            popup.transform.SetAsLastSibling();
            popup.Show(payload, onComplete);
        }

        public UIView GetView(string viewId)
        {
            if (string.IsNullOrEmpty(viewId)) return null;
            viewId = NormalizeViewId(viewId);
            _viewsById.TryGetValue(viewId, out var view);
            return view;
        }

        public bool HasActiveScreen
        {
            get
            {
                if (string.IsNullOrEmpty(_currentScreenId)) return false;
                if (_viewsById.TryGetValue(_currentScreenId, out var view) && view != null)
                {
                    return view.IsVisible && view.gameObject.activeInHierarchy;
                }
                return false;
            }
        }

        public void ClearCurrentScreen(UIView view)
        {
            if (view != null && string.Equals(_currentScreenId, view.ViewId, StringComparison.OrdinalIgnoreCase))
            {
                _currentScreenId = null;
            }
        }

        /// <summary>
        /// Hides a view by viewId.
        /// </summary>
        public void HideView(string viewId, Action onComplete = null)
        {
            viewId = NormalizeViewId(viewId);
            if (!_viewsById.TryGetValue(viewId, out var view))
            {
                return;
            }

            if (view.Layer == UILayer.Popup)
            {
                _activePopups.Remove(view);
                UpdateDimmer(_activePopups.Count > 0);
            }
            else if (view.Layer == UILayer.Screen)
            {
                if (string.Equals(_currentScreenId, view.ViewId, StringComparison.OrdinalIgnoreCase))
                {
                    _currentScreenId = null;
                }
            }

            view.Hide(onComplete);
        }

        /// <summary>
        /// Toggles a view between Show and Hide.
        /// </summary>
        public void ToggleView(string viewId, object payload = null)
        {
            viewId = NormalizeViewId(viewId);
            if (!_viewsById.TryGetValue(viewId, out var view)) return;

            if (view.IsVisible)
            {
                HideView(viewId);
            }
            else
            {
                ShowView(viewId, payload);
            }
        }

        /// <summary>
        /// Goes back to the previous screen or closes the top popup.
        /// </summary>
        [Button("Navigate Back")]
        public bool Back()
        {
            // 1. Close top popup first if any are open
            if (_activePopups.Count > 0)
            {
                var topPopup = _activePopups[_activePopups.Count - 1];
                HideView(topPopup.ViewId);
                return true;
            }

            // 2. Otherwise navigate to previous screen in history
            if (_screenHistory.Count > 0)
            {
                string previousScreenId = _screenHistory.Pop();
                if (!string.IsNullOrEmpty(_currentScreenId) && _viewsById.TryGetValue(_currentScreenId, out var current))
                {
                    current.Hide();
                }

                _currentScreenId = previousScreenId;
                if (_viewsById.TryGetValue(previousScreenId, out var prev))
                {
                    prev.Show();
                    return true;
                }
            }

            return false;
        }

        private void UpdateDimmer(bool show)
        {
            if (popupDimmer == null) return;

            popupDimmer.DOKill();
            if (show)
            {
                popupDimmer.gameObject.SetActive(true);
                popupDimmer.blocksRaycasts = true;
                popupDimmer.DOFade(1f, dimmerFadeDuration);
            }
            else
            {
                popupDimmer.blocksRaycasts = false;
                popupDimmer.DOFade(0f, dimmerFadeDuration).OnComplete(() =>
                {
                    popupDimmer.gameObject.SetActive(false);
                });
            }
        }

        private void EnsureDimmerState()
        {
            if (popupDimmer != null)
            {
                popupDimmer.alpha = 0f;
                popupDimmer.blocksRaycasts = false;
                popupDimmer.gameObject.SetActive(false);
            }
        }
    }
}
