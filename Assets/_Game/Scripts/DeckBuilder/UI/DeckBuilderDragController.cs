using System;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;

namespace Game.DeckBuilder.UI
{
    public enum DragSourceType
    {
        CardPool = 0,
        DeckList = 1
    }

    /// <summary>
    /// Coordinates card drag-and-drop across the Deck Builder scene:
    /// - Manages the non-raycast-blocking floating ghost inside a top-level DragLayer.
    /// - Converts pointer screen positions accurately for ScreenSpaceCamera / Overlay canvases.
    /// - Drives DeckListPanelUI drop-zone highlights and dispatches add/remove drop events.
    /// </summary>
    public class DeckBuilderDragController : MonoBehaviour
    {
        [Header("Scene Bindings (Optional Auto-Fallback)")]
        [SerializeField] private Canvas rootCanvas;
        [SerializeField] private RectTransform dragLayer;
        [SerializeField] private DeckBuilderCardThumbnailUI cardThumbnailPrefab;
        [SerializeField] private DeckListPanelUI deckListPanel;
        [SerializeField] private CardInspectorPanelUI cardInspectorPanel;
        [SerializeField] private TMP_FontAsset badgeFont;

        private DeckBuilderModel _model;
        private CardDragGhostUI _ghost;
        private Action _activeEndCallback;
        private bool _suppressRightClick;
        private float _suppressRightClickUntil;
        private bool _initialized;

        public bool IsDragging { get; private set; }
        public CardDataSO DraggedCard { get; private set; }
        public DragSourceType Source { get; private set; }
        public bool ShouldSuppressClicks => IsDragging || (_suppressRightClick && Time.unscaledTime <= _suppressRightClickUntil);

        public event Action<CardDataSO> OnCardDroppedToAdd;
        public event Action<CardDataSO> OnCardDroppedToRemove;

        public void Initialize(
            DeckBuilderModel model,
            DeckListPanelUI deckList,
            CardInspectorPanelUI inspector,
            DeckBuilderCardThumbnailUI thumbnailPrefab = null)
        {
            _model = model;
            if (deckList != null) deckListPanel = deckList;
            if (inspector != null) cardInspectorPanel = inspector;
            if (thumbnailPrefab != null) cardThumbnailPrefab = thumbnailPrefab;

            EnsureCanvasAndDragLayer();
            EnsureGhostCreated();
            _initialized = true;
        }

        private void Update()
        {
            if (_suppressRightClick && (IsRightMouseReleasedThisFrame() || Time.unscaledTime > _suppressRightClickUntil))
            {
                _suppressRightClick = false;
            }

            if (!IsDragging) return;

            if (WasEscapePressedThisFrame())
            {
                CancelActiveDrag();
                return;
            }

            if (WasRightMousePressedThisFrame())
            {
                _suppressRightClick = true;
                _suppressRightClickUntil = Time.unscaledTime + 0.35f;
                CancelActiveDrag();
            }
        }

        private void OnDisable()
        {
            CancelActiveDrag();
        }

        public void BeginDrag(
            CardDataSO card,
            DragSourceType source,
            PointerEventData eventData,
            Action onEndedCallback = null)
        {
            if (card == null || _model == null) return;

            if (!_initialized)
            {
                Initialize(_model, deckListPanel, cardInspectorPanel, cardThumbnailPrefab);
            }

            if (IsDragging)
            {
                CancelActiveDrag();
            }

            IsDragging = true;
            DraggedCard = card;
            Source = source;
            _activeEndCallback = onEndedCallback;

            EnsureGhostCreated();

            if (cardInspectorPanel != null)
            {
                cardInspectorPanel.ShowCard(card, _model);
            }

            if (_ghost != null)
            {
                int copies = _model.GetCopyCount(card);
                bool allowed = _model.IsCardElementAllowed(card);
                _ghost.Show(card, copies, DeckBuilderModel.MaxCopiesPerCard, allowed, _model.IsDeckFull);
            }

            if (eventData != null)
            {
                UpdateDrag(eventData);
            }
        }

        public void UpdateDrag(PointerEventData eventData)
        {
            if (!IsDragging || eventData == null || DraggedCard == null) return;

            Camera uiCamera = GetCanvasCamera(eventData);

            if (_ghost != null && dragLayer != null)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    dragLayer,
                    eventData.position,
                    uiCamera,
                    out Vector2 localPos))
                {
                    _ghost.SetAnchoredPosition(localPos);
                }
            }

            bool overDeck = deckListPanel != null && deckListPanel.IsScreenPointInsideDropArea(eventData.position, uiCamera);
            UpdateVisualFeedback(overDeck);
        }

        public void EndDrag(PointerEventData eventData)
        {
            if (!IsDragging) return;
            if (eventData == null)
            {
                CancelActiveDrag();
                return;
            }

            CardDataSO droppedCard = DraggedCard;
            DragSourceType source = Source;
            Camera uiCamera = GetCanvasCamera(eventData);
            bool overDeck = deckListPanel != null && deckListPanel.IsScreenPointInsideDropArea(eventData.position, uiCamera);

            CleanupDragState(clearInspector: false);

            if (droppedCard == null) return;

            if (source == DragSourceType.CardPool && overDeck)
            {
                OnCardDroppedToAdd?.Invoke(droppedCard);
                cardInspectorPanel?.RefreshIfShowingCurrentCard();
            }
            else if (source == DragSourceType.DeckList && !overDeck)
            {
                OnCardDroppedToRemove?.Invoke(droppedCard);
                cardInspectorPanel?.RefreshIfShowingCurrentCard();
            }
            else
            {
                cardInspectorPanel?.Clear(_model?.Leader);
            }
        }

        public void CancelActiveDrag()
        {
            if (!IsDragging) return;
            CleanupDragState(clearInspector: true);
        }

        private void CleanupDragState(bool clearInspector)
        {
            var endCallback = _activeEndCallback;
            _activeEndCallback = null;

            IsDragging = false;
            DraggedCard = null;

            if (_ghost != null)
            {
                _ghost.Hide();
            }

            if (deckListPanel != null)
            {
                deckListPanel.SetDropZoneVisual(DropZoneVisualState.Hidden);
            }

            endCallback?.Invoke();

            if (clearInspector && cardInspectorPanel != null)
            {
                cardInspectorPanel.Clear(_model?.Leader);
            }
        }

        private void UpdateVisualFeedback(bool overDeck)
        {
            if (Source == DragSourceType.CardPool)
            {
                if (overDeck)
                {
                    bool canAdd = _model.CanAddCard(DraggedCard, out _);
                    if (canAdd)
                    {
                        _ghost?.SetActionState(GhostActionState.AddValid, "+ ADD TO DECK");
                        deckListPanel?.SetDropZoneVisual(DropZoneVisualState.AddValid, "DROP TO ADD (+1)");
                    }
                    else
                    {
                        string shortReason = GetShortAddFailureLabel(DraggedCard, _model);
                        _ghost?.SetActionState(GhostActionState.AddInvalid, shortReason);
                        deckListPanel?.SetDropZoneVisual(DropZoneVisualState.AddInvalid, shortReason);
                    }
                }
                else
                {
                    _ghost?.SetActionState(GhostActionState.NeutralPool, "Drag to Deck");
                    deckListPanel?.SetDropZoneVisual(DropZoneVisualState.ReadyForAdd, "DROP CARD HERE");
                }
            }
            else
            {
                if (overDeck)
                {
                    _ghost?.SetActionState(GhostActionState.NeutralDeck, "Drag out to remove");
                    deckListPanel?.SetDropZoneVisual(DropZoneVisualState.Hidden);
                }
                else
                {
                    _ghost?.SetActionState(GhostActionState.RemoveValid, "- REMOVE COPY");
                    deckListPanel?.SetDropZoneVisual(DropZoneVisualState.RemovePending, "RELEASE TO REMOVE (-1)");
                }
            }
        }

        public static string GetShortAddFailureLabel(CardDataSO card, DeckBuilderModel model)
        {
            if (model == null || !model.HasLeader) return "PICK LEADER FIRST";
            if (card == null) return "INVALID CARD";
            if (!model.IsCardElementAllowed(card)) return "WRONG COLOR";
            if (model.IsDeckFull) return $"DECK FULL ({DeckBuilderModel.MaxDeckSize}/{DeckBuilderModel.MaxDeckSize})";
            if (model.GetCopyCount(card) >= DeckBuilderModel.MaxCopiesPerCard) return $"MAX {DeckBuilderModel.MaxCopiesPerCard}/{DeckBuilderModel.MaxCopiesPerCard}";
            return "CANNOT ADD";
        }

        private void EnsureCanvasAndDragLayer()
        {
            if (rootCanvas == null)
            {
                rootCanvas = GetComponentInParent<Canvas>();
                if (rootCanvas == null && deckListPanel != null)
                {
                    rootCanvas = deckListPanel.GetComponentInParent<Canvas>();
                }
                if (rootCanvas == null)
                {
                    rootCanvas = FindFirstObjectByType<Canvas>();
                }
            }

            if (rootCanvas == null) return;

            if (dragLayer == null)
            {
                Transform existing = rootCanvas.transform.Find("DragLayer");
                if (existing != null)
                {
                    dragLayer = existing as RectTransform;
                }
                else
                {
                    var layerObj = new GameObject("DragLayer", typeof(RectTransform));
                    layerObj.transform.SetParent(rootCanvas.transform, false);
                    dragLayer = layerObj.GetComponent<RectTransform>();
                    dragLayer.anchorMin = Vector2.zero;
                    dragLayer.anchorMax = Vector2.one;
                    dragLayer.offsetMin = Vector2.zero;
                    dragLayer.offsetMax = Vector2.zero;

                    var cg = layerObj.AddComponent<CanvasGroup>();
                    cg.blocksRaycasts = false;
                    cg.interactable = false;

                    // Keep ConfirmModal above DragLayer if it exists
                    Transform confirmModal = rootCanvas.transform.Find("ConfirmModal");
                    if (confirmModal != null)
                    {
                        dragLayer.SetSiblingIndex(confirmModal.GetSiblingIndex());
                    }
                    else
                    {
                        dragLayer.SetAsLastSibling();
                    }
                }
            }
        }

        private void EnsureGhostCreated()
        {
            if (_ghost != null || dragLayer == null) return;

            var existingGhost = dragLayer.GetComponentInChildren<CardDragGhostUI>(true);
            if (existingGhost != null)
            {
                _ghost = existingGhost;
                _ghost.Initialize(cardThumbnailPrefab, badgeFont);
                return;
            }

            var ghostObj = new GameObject("CardDragGhost", typeof(RectTransform), typeof(CanvasGroup));
            ghostObj.transform.SetParent(dragLayer, false);
            _ghost = ghostObj.AddComponent<CardDragGhostUI>();
            _ghost.Initialize(cardThumbnailPrefab, badgeFont);
        }

        private Camera GetCanvasCamera(PointerEventData eventData)
        {
            if (rootCanvas != null)
            {
                if (rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
                if (rootCanvas.worldCamera != null) return rootCanvas.worldCamera;
            }

            if (eventData != null && eventData.pressEventCamera != null)
            {
                return eventData.pressEventCamera;
            }

            return Camera.main;
        }

        private static bool WasEscapePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Keyboard.current != null &&
                   UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }

        private static bool WasRightMousePressedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Mouse.current != null &&
                   UnityEngine.InputSystem.Mouse.current.rightButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(1);
#else
            return false;
#endif
        }

        private static bool IsRightMouseReleasedThisFrame()
        {
#if ENABLE_INPUT_SYSTEM
            return UnityEngine.InputSystem.Mouse.current == null ||
                   !UnityEngine.InputSystem.Mouse.current.rightButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return !Input.GetMouseButton(1);
#else
            return true;
#endif
        }
    }
}
