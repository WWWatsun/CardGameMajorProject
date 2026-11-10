using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.DeckBuilder.UI;

namespace Game.DeckBuilder
{
    /// <summary>
    /// Scene orchestrator for the standalone Deck Builder scene.
    /// When no leader is selected, the Card Database panel displays only Leader cards.
    /// Once a leader is selected, the Card Database panel displays only cards matching that leader's 2 colors (+ Neutral).
    /// </summary>
    public class DeckBuilderController : MonoBehaviour
    {
        [Header("Data")]
        [SerializeField] private CardDatabaseSO cardDatabase;

        [Header("Panels")]
        [SerializeField] private CardPoolPanelUI cardPoolPanel;
        [SerializeField] private DeckListPanelUI deckListPanel;
        [SerializeField] private CardInspectorPanelUI cardInspectorPanel;

        [Header("Header Controls")]
        [SerializeField] private TMP_InputField deckNameInput;
        [SerializeField] private TextMeshProUGUI headerLeaderNameText;
        [SerializeField] private Image headerPrimaryColorBadge;
        [SerializeField] private TextMeshProUGUI headerPrimaryColorText;
        [SerializeField] private Image headerSecondaryColorBadge;
        [SerializeField] private TextMeshProUGUI headerSecondaryColorText;
        [SerializeField] private PointerHoverRelay headerLeaderHoverRelay;
        [SerializeField] private Button changeLeaderButton;
        [SerializeField] private TextMeshProUGUI headerDeckCountText;

        [Header("Bottom Bar Controls")]
        [SerializeField] private TextMeshProUGUI statusMessageText;
        [SerializeField] private Button loadSavedButton;
        [SerializeField] private Button clearDeckButton;
        [SerializeField] private Button saveDeckButton;

        [Header("Confirmation Modal")]
        [SerializeField] private GameObject confirmModal;
        [SerializeField] private TextMeshProUGUI confirmTitleText;
        [SerializeField] private TextMeshProUGUI confirmMessageText;
        [SerializeField] private Button confirmYesButton;
        [SerializeField] private Button confirmNoButton;

        private DeckBuilderModel _model;
        private Action _pendingConfirmAction;
        private Coroutine _statusResetCoroutine;

        public DeckBuilderModel Model => _model;

        private void Awake()
        {
            _model = new DeckBuilderModel();
            BindEvents();
        }

        private void Start()
        {
            EnsureDatabaseLoaded();

            cardPoolPanel?.Initialize(cardDatabase, _model);
            deckListPanel?.Initialize(_model);
            cardInspectorPanel?.Clear(null);

            if (confirmModal != null)
            {
                confirmModal.SetActive(false);
            }

            if (deckNameInput != null)
            {
                deckNameInput.SetTextWithoutNotify(_model.DeckName);
            }

            RefreshAllUI();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void EnsureDatabaseLoaded()
        {
            if (cardDatabase == null)
            {
                cardDatabase = SelectedDeckHolder.GetDatabase();
            }

            if (cardDatabase != null)
            {
                cardDatabase.Initialize();
                SelectedDeckHolder.Database = cardDatabase;
            }
            else
            {
                Debug.LogError("[DeckBuilderController] CardDatabaseSO is not assigned and could not be auto-loaded!");
            }
        }

        private void BindEvents()
        {
            _model.OnLeaderChanged += HandleModelLeaderChanged;
            _model.OnDeckChanged += HandleModelDeckChanged;

            if (cardPoolPanel != null)
            {
                cardPoolPanel.OnLeaderSelected += HandleLeaderPicked;
                cardPoolPanel.OnLeaderHovered += HandleLeaderHovered;
                cardPoolPanel.OnLeaderUnhovered += HandleHoverExited;

                cardPoolPanel.OnCardAddRequested += HandleAddCardRequested;
                cardPoolPanel.OnCardRemoveRequested += HandleRemoveCardRequested;
                cardPoolPanel.OnCardHovered += HandleCardHovered;
                cardPoolPanel.OnCardUnhovered += HandleCardUnhovered;
            }

            if (deckListPanel != null)
            {
                deckListPanel.OnAddCopyRequested += HandleAddCardRequested;
                deckListPanel.OnRemoveCopyRequested += HandleRemoveCardRequested;
                deckListPanel.OnCardHovered += HandleCardHovered;
                deckListPanel.OnCardUnhovered += HandleCardUnhovered;
            }

            if (headerLeaderHoverRelay != null)
            {
                headerLeaderHoverRelay.OnPointerEntered += HandleHeaderLeaderHovered;
                headerLeaderHoverRelay.OnPointerExited += HandleHoverExited;
            }

            if (deckNameInput != null)
            {
                deckNameInput.onValueChanged.AddListener(val => _model.DeckName = string.IsNullOrWhiteSpace(val) ? "Custom Deck" : val.Trim());
            }

            if (changeLeaderButton != null) changeLeaderButton.onClick.AddListener(HandleChangeLeaderButtonClicked);
            if (loadSavedButton != null) loadSavedButton.onClick.AddListener(HandleLoadSavedDeckRequested);
            if (clearDeckButton != null) clearDeckButton.onClick.AddListener(HandleClearDeckButtonClicked);
            if (saveDeckButton != null) saveDeckButton.onClick.AddListener(HandleSaveDeckButtonClicked);

            if (confirmYesButton != null) confirmYesButton.onClick.AddListener(HandleConfirmYes);
            if (confirmNoButton != null) confirmNoButton.onClick.AddListener(CloseConfirmModal);
        }

        private void UnbindEvents()
        {
            if (_model != null)
            {
                _model.OnLeaderChanged -= HandleModelLeaderChanged;
                _model.OnDeckChanged -= HandleModelDeckChanged;
            }

            if (cardPoolPanel != null)
            {
                cardPoolPanel.OnLeaderSelected -= HandleLeaderPicked;
                cardPoolPanel.OnLeaderHovered -= HandleLeaderHovered;
                cardPoolPanel.OnLeaderUnhovered -= HandleHoverExited;

                cardPoolPanel.OnCardAddRequested -= HandleAddCardRequested;
                cardPoolPanel.OnCardRemoveRequested -= HandleRemoveCardRequested;
                cardPoolPanel.OnCardHovered -= HandleCardHovered;
                cardPoolPanel.OnCardUnhovered -= HandleCardUnhovered;
            }

            if (deckListPanel != null)
            {
                deckListPanel.OnAddCopyRequested -= HandleAddCardRequested;
                deckListPanel.OnRemoveCopyRequested -= HandleRemoveCardRequested;
                deckListPanel.OnCardHovered -= HandleCardHovered;
                deckListPanel.OnCardUnhovered -= HandleCardUnhovered;
            }

            if (headerLeaderHoverRelay != null)
            {
                headerLeaderHoverRelay.OnPointerEntered -= HandleHeaderLeaderHovered;
                headerLeaderHoverRelay.OnPointerExited -= HandleHoverExited;
            }
        }

        private bool HasSavedDeckInPrefs()
        {
            return PlayerPrefs.HasKey("PlayerSelectedDeck_LeaderId") && PlayerPrefs.HasKey("PlayerSelectedDeck_CardIds");
        }

        private void HandleLeaderPicked(LeaderCardSO leader)
        {
            if (leader == null) return;

            _model.SetLeader(leader);
            cardPoolPanel?.ResetFiltersToDefault();
            cardInspectorPanel?.Clear(leader);

            string pName = CardColorUtility.GetElementDisplayName(leader.PrimaryElement);
            string sName = CardColorUtility.GetElementDisplayName(leader.SecondaryElement);
            ShowTemporaryStatus($"<color=#55FF88>Leader selected: <b>{leader.LeaderName}</b> ({pName} + {sName}). Add 25 cards to finish your deck.</color>");
        }

        private void HandleLoadSavedDeckRequested()
        {
            if (SelectedDeckHolder.LoadFromPrefs(cardDatabase) && SelectedDeckHolder.SelectedLeader != null)
            {
                _model.LoadDeck(SelectedDeckHolder.SelectedLeader, SelectedDeckHolder.SelectedCards, SelectedDeckHolder.SelectedDeckName);
                if (deckNameInput != null)
                {
                    deckNameInput.SetTextWithoutNotify(_model.DeckName);
                }
                cardPoolPanel?.ResetFiltersToDefault();
                cardInspectorPanel?.Clear(_model.Leader);
                ShowTemporaryStatus($"<color=#55FF88>Loaded saved deck <b>{_model.DeckName}</b> ({_model.CardCount}/{DeckBuilderModel.MaxDeckSize} cards).</color>");
            }
            else
            {
                ShowTemporaryStatus("<color=#FF6666>Could not load a valid 25-card saved deck.</color>");
            }
        }

        private void HandleAddCardRequested(CardDataSO card)
        {
            if (_model.AddCard(card, out string failureReason))
            {
                int copies = _model.GetCopyCount(card);
                ShowTemporaryStatus($"<color=#88FFAA>Added <b>{card.CardName}</b> ({copies}/{DeckBuilderModel.MaxCopiesPerCard}) — Deck: {_model.CardCount}/{DeckBuilderModel.MaxDeckSize}</color>");
            }
            else
            {
                ShowTemporaryStatus($"<color=#FF6B6B>{failureReason}</color>");
            }
        }

        private void HandleRemoveCardRequested(CardDataSO card)
        {
            if (_model.RemoveCard(card))
            {
                int copies = _model.GetCopyCount(card);
                ShowTemporaryStatus($"<color=#FFD166>Removed <b>{card.CardName}</b> ({copies}/{DeckBuilderModel.MaxCopiesPerCard}) — Deck: {_model.CardCount}/{DeckBuilderModel.MaxDeckSize}</color>");
            }
        }

        private void HandleLeaderHovered(LeaderCardSO leader)
        {
            if (leader != null)
            {
                cardInspectorPanel?.ShowLeader(leader);
            }
        }

        private void HandleCardHovered(CardDataSO card)
        {
            cardInspectorPanel?.ShowCard(card, _model);
        }

        private void HandleCardUnhovered(CardDataSO _)
        {
            cardInspectorPanel?.Clear(_model.Leader);
        }

        private void HandleHeaderLeaderHovered()
        {
            if (_model.Leader != null)
            {
                cardInspectorPanel?.ShowLeader(_model.Leader);
            }
        }

        private void HandleHoverExited()
        {
            cardInspectorPanel?.Clear(_model.Leader);
        }

        private void HandleChangeLeaderButtonClicked()
        {
            if (!_model.HasLeader) return;

            if (_model.CardCount == 0)
            {
                ReturnToLeaderSelection();
                return;
            }

            ShowConfirmModal(
                "Change Leader?",
                $"Returning to Leader selection will clear all {_model.CardCount} card(s) currently in your deck. Do you want to continue?",
                ReturnToLeaderSelection);
        }

        private void ReturnToLeaderSelection()
        {
            _model.ClearDeck(keepLeader: false);
            cardPoolPanel?.ResetFiltersToDefault();
            cardInspectorPanel?.Clear(null);
            ShowTemporaryStatus("<color=#FFD166>Pick a new Leader card from the database window.</color>");
        }

        private void HandleClearDeckButtonClicked()
        {
            if (_model.CardCount == 0)
            {
                ShowTemporaryStatus("<color=#AABBCC>Deck is already empty.</color>");
                return;
            }

            ShowConfirmModal(
                "Clear Current Deck?",
                $"Remove all {_model.CardCount} card(s) from your current deck?",
                () =>
                {
                    _model.ClearDeck(keepLeader: true);
                    ShowTemporaryStatus("<color=#FFD166>Deck cleared. Add 25 cards to complete your deck.</color>");
                });
        }

        private void HandleSaveDeckButtonClicked()
        {
            if (!_model.IsDeckComplete)
            {
                string msg = _model.GetValidationStatus(out _);
                ShowTemporaryStatus($"<color=#FF6B6B>Cannot save yet — {msg}</color>");
                return;
            }

            string finalName = deckNameInput != null && !string.IsNullOrWhiteSpace(deckNameInput.text)
                ? deckNameInput.text.Trim()
                : _model.DeckName;

            _model.DeckName = finalName;

            SelectedDeckHolder.SelectedDeckName = finalName;
            SelectedDeckHolder.SetLeaderAndDeck(_model.Leader, _model.Cards);
            SelectedDeckHolder.SaveToPrefs();

            RefreshBottomBar();
            ShowTemporaryStatus($"<color=#55FF88><b>SAVED '{finalName}'</b> ({_model.CardCount}/{DeckBuilderModel.MaxDeckSize} cards with {_model.Leader.LeaderName})!</color>");
        }

        private void HandleModelLeaderChanged(LeaderCardSO leader)
        {
            RefreshAllUI();
        }

        private void HandleModelDeckChanged()
        {
            RefreshAllUI();
        }

        private void RefreshAllUI()
        {
            RefreshHeader();
            cardPoolPanel?.RefreshView();
            deckListPanel?.RefreshView();
            cardInspectorPanel?.RefreshIfShowingCurrentCard();
            RefreshBottomBar();
        }

        private void RefreshHeader()
        {
            var leader = _model.Leader;
            bool hasLeader = leader != null;

            if (headerLeaderNameText != null)
            {
                headerLeaderNameText.text = hasLeader ? leader.LeaderName : "No Leader Selected";
            }

            if (changeLeaderButton != null)
            {
                changeLeaderButton.gameObject.SetActive(hasLeader);
            }

            if (hasLeader)
            {
                SetHeaderElementBadge(headerPrimaryColorBadge, headerPrimaryColorText, leader.PrimaryElement, true);
                SetHeaderElementBadge(headerSecondaryColorBadge, headerSecondaryColorText, leader.SecondaryElement, true);
            }
            else
            {
                SetHeaderElementBadge(headerPrimaryColorBadge, headerPrimaryColorText, ElementType.Neutral, false);
                SetHeaderElementBadge(headerSecondaryColorBadge, headerSecondaryColorText, ElementType.Neutral, false);
            }

            if (headerDeckCountText != null)
            {
                string colorHex = _model.IsDeckComplete ? "#55FF88" : "#FFD166";
                headerDeckCountText.text = $"<color={colorHex}><b>{_model.CardCount} / {DeckBuilderModel.MaxDeckSize}</b></color>";
            }
        }

        private void RefreshBottomBar()
        {
            bool complete;
            string validationMsg = _model.GetValidationStatus(out complete);

            if (loadSavedButton != null)
            {
                loadSavedButton.gameObject.SetActive(HasSavedDeckInPrefs());
            }

            if (saveDeckButton != null)
            {
                saveDeckButton.interactable = complete;
            }

            if (clearDeckButton != null)
            {
                clearDeckButton.interactable = _model.CardCount > 0;
            }

            if (_statusResetCoroutine == null && statusMessageText != null)
            {
                statusMessageText.text = complete
                    ? $"<color=#55FF88><b>{validationMsg}</b></color>"
                    : $"<color=#FFD166>{validationMsg}</color>";
            }
        }

        private void ShowTemporaryStatus(string message)
        {
            if (statusMessageText == null) return;
            statusMessageText.text = message;

            if (_statusResetCoroutine != null)
            {
                StopCoroutine(_statusResetCoroutine);
            }
            _statusResetCoroutine = StartCoroutine(ResetStatusAfterDelay(3.5f));
        }

        private IEnumerator ResetStatusAfterDelay(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            _statusResetCoroutine = null;
            RefreshBottomBar();
        }

        private void ShowConfirmModal(string title, string message, Action onConfirm)
        {
            _pendingConfirmAction = onConfirm;
            if (confirmTitleText != null) confirmTitleText.text = title;
            if (confirmMessageText != null) confirmMessageText.text = message;
            if (confirmModal != null) confirmModal.SetActive(true);
        }

        private void HandleConfirmYes()
        {
            Action action = _pendingConfirmAction;
            CloseConfirmModal();
            action?.Invoke();
        }

        private void CloseConfirmModal()
        {
            _pendingConfirmAction = null;
            if (confirmModal != null) confirmModal.SetActive(false);
        }

        private static void SetHeaderElementBadge(Image badge, TextMeshProUGUI label, ElementType element, bool active)
        {
            if (badge != null)
            {
                badge.gameObject.SetActive(active);
                if (active) badge.color = CardColorUtility.GetElementColor(element);
            }

            if (label != null && active)
            {
                Color c = CardColorUtility.GetElementColor(element);
                label.text = CardColorUtility.GetElementDisplayName(element).ToUpperInvariant();
                float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                label.color = lum > 0.62f ? new Color(0.08f, 0.09f, 0.12f, 1f) : Color.white;
            }
        }
    }
}
