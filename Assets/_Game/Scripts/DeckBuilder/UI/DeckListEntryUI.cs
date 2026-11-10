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
    /// </summary>
    public class DeckListEntryUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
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

        private CardDataSO _card;

        public CardDataSO Card => _card;

        public event Action<CardDataSO> OnAddClicked;
        public event Action<CardDataSO> OnRemoveClicked;
        public event Action<CardDataSO> OnHovered;
        public event Action<CardDataSO> OnUnhovered;

        private void Awake()
        {
            if (addButton != null) addButton.onClick.AddListener(HandleAdd);
            if (removeButton != null) removeButton.onClick.AddListener(HandleRemove);
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (addButton != null) addButton.onClick.RemoveListener(HandleAdd);
            if (removeButton != null) removeButton.onClick.RemoveListener(HandleRemove);
        }

        public void Setup(CardDataSO card, int copyCount, int maxCopies, bool canAddMore)
        {
            _card = card;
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
                addButton.interactable = canAddMore;
            }
        }

        private void HandleAdd()
        {
            if (_card != null) OnAddClicked?.Invoke(_card);
        }

        private void HandleRemove()
        {
            if (_card != null) OnRemoveClicked?.Invoke(_card);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(true);
            if (_card != null) OnHovered?.Invoke(_card);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hoverHighlight != null) hoverHighlight.gameObject.SetActive(false);
            if (_card != null) OnUnhovered?.Invoke(_card);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_card == null) return;
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                OnRemoveClicked?.Invoke(_card);
            }
        }
    }
}
