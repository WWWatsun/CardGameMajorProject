using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Compact row representing a grouped card entry inside the Current Deck window.
    /// Supports +/- buttons, right-click removal, and dragging out of the deck panel to remove 1 copy.
    /// </summary>
    public class DeckListEntryUI : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerClickHandler,
        IInitializePotentialDragHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler
    {
        [Header("Bindings")]
        [SerializeField] private Image rowBackground;
        [SerializeField] private Image elementBar;
        [SerializeField] private Image hoverHighlight;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI metaText;
        [SerializeField] private TextMeshProUGUI copyCountText;
        [SerializeField] private Button addButton;
        [SerializeField] private Button removeButton;

        private readonly ScrollRectDragForwarder _scrollForwarder = new ScrollRectDragForwarder();
        private CanvasGroup _canvasGroup;
        private ScrollRect _parentScrollRect;
        private CardDataSO _card;
        private bool _startedOnActionButton;
        private bool _suppressNextClick;
        private bool _isReadOnly;

        public CardDataSO Card => _card;

        public event Action<CardDataSO> OnAddClicked;
        public event Action<CardDataSO> OnRemoveClicked;
        public event Action<CardDataSO> OnHovered;
        public event Action<CardDataSO> OnUnhovered;
        public event Action<DeckListEntryUI, PointerEventData> OnDragStarted;
        public event Action<DeckListEntryUI, PointerEventData> OnDragging;
        public event Action<DeckListEntryUI, PointerEventData> OnDragEnded;

        private void Awake()
        {
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            if (addButton != null) addButton.onClick.AddListener(HandleAdd);
            if (removeButton != null) removeButton.onClick.AddListener(HandleRemove);
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_scrollForwarder.IsDraggingItem)
            {
                _scrollForwarder.Reset();
                SetDragSourceActive(false);
                OnDragEnded?.Invoke(this, null);
            }
            else
            {
                _scrollForwarder.Reset();
                SetDragSourceActive(false);
            }
            _startedOnActionButton = false;
        }

        private void OnTransformParentChanged()
        {
            _parentScrollRect = null;
        }

        private void OnDestroy()
        {
            if (addButton != null) addButton.onClick.RemoveListener(HandleAdd);
            if (removeButton != null) removeButton.onClick.RemoveListener(HandleRemove);
        }

        public void Setup(CardDataSO card, int copyCount, int maxCopies, bool canAddMore, bool isReadOnly = false)
        {
            _card = card;
            _isReadOnly = isReadOnly;
            if (_card == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);

            Color elementColor = CardColorUtility.GetElementColor(_card.Element);
            string typeHex = "#" + ColorUtility.ToHtmlStringRGB(CardColorUtility.GetCardTypeColor(_card.Type));

            if (elementBar != null)
            {
                elementBar.color = elementColor;
            }

            if (rowBackground != null)
            {
                rowBackground.color = CardColorUtility.GetElementDarkBackground(_card.Element);
            }

            if (nameText != null)
            {
                nameText.text = _card.CardName;
            }

            if (metaText != null)
            {
                string elName = CardColorUtility.GetElementDisplayName(_card.Element);
                metaText.text = $"<color={typeHex}>[{_card.Type}]</color> {elName} · {_card.InitialCooldown:0.#}s";
            }

            if (copyCountText != null)
            {
                copyCountText.text = $"×{copyCount}";
                copyCountText.color = copyCount >= maxCopies
                    ? new Color(1f, 0.82f, 0.30f, 1f)
                    : Color.white;
            }

            if (addButton != null)
            {
                addButton.gameObject.SetActive(!_isReadOnly);
                addButton.interactable = !_isReadOnly && canAddMore;
            }

            if (removeButton != null)
            {
                removeButton.gameObject.SetActive(!_isReadOnly);
                removeButton.interactable = !_isReadOnly;
            }
        }

        private void HandleAdd()
        {
            if (!_isReadOnly && _card != null) OnAddClicked?.Invoke(_card);
        }

        private void HandleRemove()
        {
            if (!_isReadOnly && _card != null) OnRemoveClicked?.Invoke(_card);
        }

        public void SetDragSourceActive(bool active)
        {
            if (active && hoverHighlight != null)
            {
                hoverHighlight.gameObject.SetActive(false);
            }
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = active ? 0.55f : 1f;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_scrollForwarder.IsDraggingItem || (eventData != null && eventData.pointerDrag != null)) return;
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(true);
            if (_card != null) OnHovered?.Invoke(_card);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
            if (_scrollForwarder.IsDraggingItem || (eventData != null && eventData.pointerDrag != null)) return;
            if (_card != null) OnUnhovered?.Invoke(_card);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _suppressNextClick = false;
            _startedOnActionButton = IsPointerOnActionButton(eventData);
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            _startedOnActionButton = IsPointerOnActionButton(eventData);
            _scrollForwarder.OnInitializePotentialDrag(eventData, GetParentScrollRect());
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_card == null) return;

            bool allowDrag = !_isReadOnly && !_startedOnActionButton && !IsPointerOnActionButton(eventData);
            if (_scrollForwarder.TryBeginDrag(eventData, GetParentScrollRect(), allowDrag))
            {
                _suppressNextClick = true;
                SetDragSourceActive(true);
                OnDragStarted?.Invoke(this, eventData);
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (_scrollForwarder.ContinueDrag(eventData, GetParentScrollRect()))
            {
                OnDragging?.Invoke(this, eventData);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            _startedOnActionButton = false;
            if (_scrollForwarder.EndDrag(eventData, GetParentScrollRect()))
            {
                SetDragSourceActive(false);
                OnDragEnded?.Invoke(this, eventData);
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_card == null) return;
            if (_suppressNextClick || _scrollForwarder.IsDraggingItem || eventData.dragging)
            {
                _suppressNextClick = false;
                return;
            }

            if (!_isReadOnly && eventData.button == PointerEventData.InputButton.Right)
            {
                OnRemoveClicked?.Invoke(_card);
            }
        }

        private bool IsPointerOnActionButton(PointerEventData eventData)
        {
            if (eventData == null) return false;

            GameObject hit = eventData.pointerPressRaycast.gameObject;
            if (hit == null) hit = eventData.pointerCurrentRaycast.gameObject;
            if (hit == null) return false;

            Transform hitTr = hit.transform;
            if (addButton != null && hitTr.IsChildOf(addButton.transform)) return true;
            if (removeButton != null && hitTr.IsChildOf(removeButton.transform)) return true;
            return false;
        }

        private ScrollRect GetParentScrollRect()
        {
            if (_parentScrollRect == null)
            {
                _parentScrollRect = GetComponentInParent<ScrollRect>();
            }
            return _parentScrollRect;
        }
    }
}
