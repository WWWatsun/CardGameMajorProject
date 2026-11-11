using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Helper that disambiguates item drag-and-drop from parent vertical ScrollRect drag-scrolling.
    /// Steeply vertical gestures on a scrollable list forward to the ScrollRect; horizontal or
    /// diagonal gestures claim the drag for the card item.
    /// </summary>
    public sealed class ScrollRectDragForwarder
    {
        public const float DefaultVerticalSlopeRatio = 1.75f;

        private Vector2 _pointerDownPosition;
        private bool _hasPointerDownPosition;
        private bool _routingToScrollRect;
        private bool _isDraggingItem;

        public bool IsRoutingToScrollRect => _routingToScrollRect;
        public bool IsDraggingItem => _isDraggingItem;

        public void OnInitializePotentialDrag(PointerEventData eventData, ScrollRect parentScrollRect)
        {
            _pointerDownPosition = eventData != null ? eventData.position : Vector2.zero;
            _hasPointerDownPosition = eventData != null;
            _routingToScrollRect = false;
            _isDraggingItem = false;

            if (parentScrollRect != null && eventData != null)
            {
                ExecuteEvents.Execute(parentScrollRect.gameObject, eventData, ExecuteEvents.initializePotentialDrag);
            }
        }

        /// <summary>
        /// Evaluates drag intent when dragging begins. Returns true if the item owns the drag,
        /// or false if the gesture was forwarded to the ScrollRect or ignored.
        /// </summary>
        public bool TryBeginDrag(
            PointerEventData eventData,
            ScrollRect parentScrollRect,
            bool allowItemDrag,
            float verticalSlopeRatio = DefaultVerticalSlopeRatio)
        {
            _routingToScrollRect = false;
            _isDraggingItem = false;

            if (eventData == null || eventData.button != PointerEventData.InputButton.Left)
            {
                return false;
            }

            if (!allowItemDrag)
            {
                return false;
            }

            Vector2 origin = _hasPointerDownPosition ? _pointerDownPosition : eventData.pressPosition;
            Vector2 delta = eventData.position - origin;

            if (CanScrollVertically(parentScrollRect) && ShouldForwardToVerticalScroll(delta, true, verticalSlopeRatio))
            {
                _routingToScrollRect = true;
                ExecuteEvents.Execute(parentScrollRect.gameObject, eventData, ExecuteEvents.beginDragHandler);
                return false;
            }

            _isDraggingItem = true;
            return true;
        }

        /// <summary>
        /// Continues an active drag. Returns true if the item owns the drag.
        /// </summary>
        public bool ContinueDrag(PointerEventData eventData, ScrollRect parentScrollRect)
        {
            if (_routingToScrollRect)
            {
                if (parentScrollRect != null && eventData != null)
                {
                    ExecuteEvents.Execute(parentScrollRect.gameObject, eventData, ExecuteEvents.dragHandler);
                }
                return false;
            }

            return _isDraggingItem;
        }

        /// <summary>
        /// Finishes an active drag. Returns true if the item owned the drag.
        /// </summary>
        public bool EndDrag(PointerEventData eventData, ScrollRect parentScrollRect)
        {
            if (_routingToScrollRect)
            {
                if (parentScrollRect != null && eventData != null)
                {
                    ExecuteEvents.Execute(parentScrollRect.gameObject, eventData, ExecuteEvents.endDragHandler);
                }
                _routingToScrollRect = false;
                _hasPointerDownPosition = false;
                return false;
            }

            bool wasDraggingItem = _isDraggingItem;
            _isDraggingItem = false;
            _hasPointerDownPosition = false;
            return wasDraggingItem;
        }

        public void Reset()
        {
            _routingToScrollRect = false;
            _isDraggingItem = false;
            _hasPointerDownPosition = false;
        }

        public static bool CanScrollVertically(ScrollRect scrollRect)
        {
            if (scrollRect == null || !scrollRect.enabled || !scrollRect.vertical)
            {
                return false;
            }

            if (scrollRect.content == null || scrollRect.viewport == null)
            {
                return false;
            }

            return scrollRect.content.rect.height > scrollRect.viewport.rect.height + 1f;
        }

        public static bool ShouldForwardToVerticalScroll(
            Vector2 dragDelta,
            bool canScrollVertically,
            float verticalSlopeRatio = DefaultVerticalSlopeRatio)
        {
            if (!canScrollVertically)
            {
                return false;
            }

            float absX = Mathf.Abs(dragDelta.x);
            float absY = Mathf.Abs(dragDelta.y);
            return absY > 0.01f && absY > absX * verticalSlopeRatio;
        }
    }
}
