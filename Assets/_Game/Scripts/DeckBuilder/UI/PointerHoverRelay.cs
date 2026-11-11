using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Simple pointer hover forwarder used by non-card widgets (e.g. the active Leader badge in the header).
    /// </summary>
    public class PointerHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public event Action OnPointerEntered;
        public event Action OnPointerExited;

        public void OnPointerEnter(PointerEventData eventData) => OnPointerEntered?.Invoke();
        public void OnPointerExit(PointerEventData eventData) => OnPointerExited?.Invoke();
    }
}
