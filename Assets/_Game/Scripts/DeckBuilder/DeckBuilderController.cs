using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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
        [SerializeField] private DeckBuilderDragController dragController;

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
        private bool _isInitialized = false;
        private bool _canChangeLeader = true;
        private bool _detachedForMainMenuViewer = false;

        public DeckBuilderModel Model => _model;

        internal CardDatabaseSO CardDatabase => cardDatabase;
        internal CardPoolPanelUI CardPoolPanel => cardPoolPanel;
        internal DeckListPanelUI DeckListPanel => deckListPanel;
        internal CardInspectorPanelUI CardInspectorPanel => cardInspectorPanel;
        internal TMP_InputField DeckNameInput => deckNameInput;
        internal TextMeshProUGUI HeaderLeaderNameText => headerLeaderNameText;
        internal Image HeaderPrimaryColorBadge => headerPrimaryColorBadge;
        internal TextMeshProUGUI HeaderPrimaryColorText => headerPrimaryColorText;
        internal Image HeaderSecondaryColorBadge => headerSecondaryColorBadge;
        internal TextMeshProUGUI HeaderSecondaryColorText => headerSecondaryColorText;
        internal PointerHoverRelay HeaderLeaderHoverRelay => headerLeaderHoverRelay;
        internal TextMeshProUGUI HeaderDeckCountText => headerDeckCountText;
        internal TextMeshProUGUI StatusMessageText => statusMessageText;
        internal GameObject ConfirmModal => confirmModal;

        public bool CanChangeLeader
        {
            get => _canChangeLeader;
            set
            {
                _canChangeLeader = value;
                if (cardPoolPanel != null)
                {
                    cardPoolPanel.CanSelectLeader = value;
                }
                if (changeLeaderButton != null)
                {
                    changeLeaderButton.gameObject.SetActive(_model != null && _model.HasLeader && _canChangeLeader);
                }
            }
        }

        public Button SaveDeckButton => saveDeckButton;
        public Button LoadSavedButton => loadSavedButton;
        public Button ClearDeckButton => clearDeckButton;
        public Button ChangeLeaderButton => changeLeaderButton;

        public event Action OnBottomBarRefreshed;
        public event Action OnDeckSaved;

        /// <summary>
        /// Detaches this In-Game Deck Builder component when the panel is owned by <see cref="MainMenuDeckViewerController"/>.
        /// Prevents duplicate event bindings or in-game editing logic from running in the Main Menu.
        /// </summary>
        public void DetachForMainMenuViewer()
        {
            _detachedForMainMenuViewer = true;
            UnbindEvents();
            dragController?.CancelActiveDrag();
            enabled = false;
        }

        private void Awake()
        {
            if (_detachedForMainMenuViewer || GetComponent<MainMenuDeckViewerController>() != null)
            {
                DetachForMainMenuViewer();
                return;
            }
            if (_model == null) _model = new DeckBuilderModel();
            EnsureDragController();
            BindEvents();
        }

        private void Start()
        {
            if (_detachedForMainMenuViewer || GetComponent<MainMenuDeckViewerController>() != null)
            {
                DetachForMainMenuViewer();
                return;
            }
            EnsureInitialized();
        }

        public void AutoWireReferences()
        {
            Transform searchRoot = transform;
            if (searchRoot.Find("HeaderBar") == null)
            {
                var canvas = GetComponentInParent<Canvas>(true);
                if (canvas != null) searchRoot = canvas.transform;
            }

            if (cardPoolPanel == null) cardPoolPanel = searchRoot.GetComponentInChildren<CardPoolPanelUI>(true);
            if (cardPoolPanel != null) cardPoolPanel.CanSelectLeader = _canChangeLeader;
            if (deckListPanel == null) deckListPanel = searchRoot.GetComponentInChildren<DeckListPanelUI>(true);
            if (cardInspectorPanel == null) cardInspectorPanel = searchRoot.GetComponentInChildren<CardInspectorPanelUI>(true);
            EnsureDragController();
            EnsureDatabaseLoaded();

            // Header controls
            var headerBar = searchRoot.Find("HeaderBar");
            if (headerBar != null)
            {
                if (deckNameInput == null) deckNameInput = headerBar.GetComponentInChildren<TMP_InputField>(true);
                var pill = headerBar.Find("LeaderPill");
                if (pill != null)
                {
                    if (headerLeaderHoverRelay == null) headerLeaderHoverRelay = pill.GetComponent<PointerHoverRelay>();
                    if (headerLeaderNameText == null) headerLeaderNameText = pill.Find("LeaderNameText")?.GetComponent<TextMeshProUGUI>();

                    var pBadge = pill.Find("PrimaryBadge");
                    if (pBadge != null)
                    {
                        if (headerPrimaryColorBadge == null) headerPrimaryColorBadge = pBadge.GetComponent<Image>();
                        if (headerPrimaryColorText == null) headerPrimaryColorText = pBadge.GetComponentInChildren<TextMeshProUGUI>(true);
                    }

                    var sBadge = pill.Find("SecondaryBadge");
                    if (sBadge != null)
                    {
                        if (headerSecondaryColorBadge == null) headerSecondaryColorBadge = sBadge.GetComponent<Image>();
                        if (headerSecondaryColorText == null) headerSecondaryColorText = sBadge.GetComponentInChildren<TextMeshProUGUI>(true);
                    }
                }

                if (changeLeaderButton == null)
                {
                    var clTf = headerBar.Find("ChangeLeaderButton");
                    if (clTf != null) changeLeaderButton = clTf.GetComponent<Button>();
                }
                if (headerDeckCountText == null)
                {
                    var dcTf = headerBar.Find("HeaderDeckCount");
                    if (dcTf != null) headerDeckCountText = dcTf.GetComponent<TextMeshProUGUI>();
                }
            }

            // Bottom bar controls
            var bottomBar = searchRoot.Find("BottomBar");
            if (bottomBar != null)
            {
                if (statusMessageText == null)
                {
                    statusMessageText = bottomBar.Find("StatusMessage")?.GetComponent<TextMeshProUGUI>()
                                     ?? bottomBar.Find("StatusText")?.GetComponent<TextMeshProUGUI>();
                }
                if (loadSavedButton == null)
                {
                    loadSavedButton = bottomBar.Find("LoadSavedButton")?.GetComponent<Button>();
                }
                if (clearDeckButton == null)
                {
                    clearDeckButton = bottomBar.Find("ClearDeckButton")?.GetComponent<Button>()
                                   ?? bottomBar.Find("ClearButton")?.GetComponent<Button>();
                }
                if (saveDeckButton == null)
                {
                    saveDeckButton = bottomBar.Find("SaveDeckButton")?.GetComponent<Button>()
                                  ?? bottomBar.Find("SaveButton")?.GetComponent<Button>();
                }
            }

            // Confirm modal
            var cModal = searchRoot.Find("ConfirmModal");
            if (cModal != null)
            {
                if (confirmModal == null) confirmModal = cModal.gameObject;
                Transform dialog = cModal.Find("Dialog") ?? cModal.Find("DialogBox");
                if (dialog != null)
                {
                    if (confirmTitleText == null)
                        confirmTitleText = dialog.Find("Title")?.GetComponent<TextMeshProUGUI>()
                                        ?? dialog.Find("TitleText")?.GetComponent<TextMeshProUGUI>();
                    if (confirmMessageText == null)
                        confirmMessageText = dialog.Find("Message")?.GetComponent<TextMeshProUGUI>()
                                          ?? dialog.Find("MessageText")?.GetComponent<TextMeshProUGUI>();

                    Transform btnRow = dialog.Find("Buttons") ?? dialog.Find("ButtonRow");
                    if (btnRow != null)
                    {
                        if (confirmYesButton == null) confirmYesButton = btnRow.Find("YesButton")?.GetComponent<Button>();
                        if (confirmNoButton == null) confirmNoButton = btnRow.Find("NoButton")?.GetComponent<Button>();
                    }
                }
                else
                {
                    if (confirmTitleText == null) confirmTitleText = cModal.Find("DialogBox/TitleText")?.GetComponent<TextMeshProUGUI>();
                    if (confirmMessageText == null) confirmMessageText = cModal.Find("DialogBox/MessageText")?.GetComponent<TextMeshProUGUI>();
                    if (confirmYesButton == null) confirmYesButton = cModal.Find("DialogBox/ButtonRow/YesButton")?.GetComponent<Button>();
                    if (confirmNoButton == null) confirmNoButton = cModal.Find("DialogBox/ButtonRow/NoButton")?.GetComponent<Button>();
                }
            }
        }

        public void EnsureInitialized()
        {
            if (_isInitialized) return;
            AutoWireReferences();
            if (_model == null) _model = new DeckBuilderModel();
            EnsureDragController();
            BindEvents();
            EnsureDatabaseLoaded();

            // Auto-load player's current deck / starter deck if model has no leader
            if (_model.Leader == null)
            {
                bool loaded = false;
                if (SelectedDeckHolder.HasValidDeck && SelectedDeckHolder.SelectedLeader != null)
                {
                    _model.LoadDeck(SelectedDeckHolder.SelectedLeader, SelectedDeckHolder.SelectedCards, SelectedDeckHolder.SelectedDeckName);
                    loaded = true;
                }
                else if (SelectedDeckHolder.LoadFromPrefs(cardDatabase) && SelectedDeckHolder.SelectedLeader != null)
                {
                    _model.LoadDeck(SelectedDeckHolder.SelectedLeader, SelectedDeckHolder.SelectedCards, SelectedDeckHolder.SelectedDeckName);
                    loaded = true;
                }

                if (!loaded)
                {
                    int leaderIdx = PlayerPrefs.GetInt("Lobby_SelectedLeaderIndex", 0);
                    string savedLeaderId = PlayerPrefs.GetString("PlayerSelectedDeck_LeaderId", string.Empty);
                    PlayerDeckDataSO chosenDeck = null;
                    if (!string.IsNullOrEmpty(savedLeaderId))
                    {
                        chosenDeck = SelectedDeckHolder.GetPrebuiltDeckForLeaderId(savedLeaderId);
                    }
                    if (chosenDeck == null)
                    {
                        chosenDeck = SelectedDeckHolder.GetPrebuiltDeck(leaderIdx);
                    }
                    if (chosenDeck != null && chosenDeck.LeaderCard != null && chosenDeck.Cards != null && chosenDeck.Cards.Count > 0)
                    {
                        _model.LoadDeck(chosenDeck.LeaderCard, chosenDeck.Cards, chosenDeck.DeckName);
                        SelectedDeckHolder.SetLeaderAndDeck(chosenDeck.LeaderCard, chosenDeck.Cards, chosenDeck);
                        SelectedDeckHolder.SaveToPrefs();
                    }
                }
            }

            if (PlayerRunInventory.Instance != null && PlayerRunInventory.Instance.IsActive && _model.Cards != null)
            {
                PlayerRunInventory.Instance.EnsureDeckCardsOwned(_model.Cards);
            }

            cardPoolPanel?.Initialize(cardDatabase, _model);
            deckListPanel?.Initialize(_model);
            dragController?.Initialize(_model, deckListPanel, cardInspectorPanel, cardPoolPanel != null ? cardPoolPanel.CardThumbnailPrefab : null);
            cardInspectorPanel?.Clear(_model != null ? _model.Leader : null);

            if (confirmModal != null)
            {
                confirmModal.SetActive(false);
            }

            if (deckNameInput != null)
            {
                deckNameInput.SetTextWithoutNotify(_model.DeckName);
            }

            RefreshAllUI();
            _isInitialized = true;
        }

        private void OnDisable()
        {
            dragController?.CancelActiveDrag();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        private void EnsureDragController()
        {
            if (dragController == null)
            {
                dragController = GetComponent<DeckBuilderDragController>();
            }
            if (dragController == null)
            {
                dragController = FindFirstObjectByType<DeckBuilderDragController>();
            }
            if (dragController == null)
            {
                dragController = gameObject.AddComponent<DeckBuilderDragController>();
            }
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
            UnbindEvents();
            if (_model != null)
            {
                _model.OnLeaderChanged += HandleModelLeaderChanged;
                _model.OnDeckChanged += HandleModelDeckChanged;
            }

            if (cardPoolPanel != null)
            {
                cardPoolPanel.OnLeaderSelected += HandleLeaderPicked;
                cardPoolPanel.OnLeaderHovered += HandleLeaderHovered;
                cardPoolPanel.OnLeaderUnhovered += HandleHoverExited;

                cardPoolPanel.OnCardAddRequested += HandlePanelAddCardRequested;
                cardPoolPanel.OnCardRemoveRequested += HandlePanelRemoveCardRequested;
                cardPoolPanel.OnCardHovered += HandleCardHovered;
                cardPoolPanel.OnCardUnhovered += HandleCardUnhovered;
                cardPoolPanel.OnCardDragStarted += HandlePoolCardDragStarted;
                cardPoolPanel.OnCardDragging += HandleCardDragging;
                cardPoolPanel.OnCardDragEnded += HandleCardDragEnded;
            }

            if (deckListPanel != null)
            {
                deckListPanel.OnAddCopyRequested += HandlePanelAddCardRequested;
                deckListPanel.OnRemoveCopyRequested += HandlePanelRemoveCardRequested;
                deckListPanel.OnCardHovered += HandleCardHovered;
                deckListPanel.OnCardUnhovered += HandleCardUnhovered;
                deckListPanel.OnEntryDragStarted += HandleDeckEntryDragStarted;
                deckListPanel.OnEntryDragging += HandleEntryDragging;
                deckListPanel.OnEntryDragEnded += HandleEntryDragEnded;
            }

            if (dragController != null)
            {
                dragController.OnCardDroppedToAdd += HandleAddCardRequested;
                dragController.OnCardDroppedToRemove += HandleRemoveCardRequested;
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

            if (changeLeaderButton != null)
            {
                changeLeaderButton.onClick.RemoveListener(HandleChangeLeaderButtonClicked);
                changeLeaderButton.onClick.AddListener(HandleChangeLeaderButtonClicked);
            }
            if (loadSavedButton != null)
            {
                loadSavedButton.onClick.RemoveListener(HandleLoadSavedDeckRequested);
                loadSavedButton.onClick.AddListener(HandleLoadSavedDeckRequested);
            }
            if (clearDeckButton != null)
            {
                clearDeckButton.onClick.RemoveListener(HandleClearDeckButtonClicked);
                clearDeckButton.onClick.AddListener(HandleClearDeckButtonClicked);
            }
            if (saveDeckButton != null)
            {
                saveDeckButton.onClick.RemoveListener(HandleSaveDeckButtonClicked);
                saveDeckButton.onClick.AddListener(HandleSaveDeckButtonClicked);
            }

            if (confirmYesButton != null)
            {
                confirmYesButton.onClick.RemoveListener(HandleConfirmYes);
                confirmYesButton.onClick.AddListener(HandleConfirmYes);
            }
            if (confirmNoButton != null)
            {
                confirmNoButton.onClick.RemoveListener(CloseConfirmModal);
                confirmNoButton.onClick.AddListener(CloseConfirmModal);
            }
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

                cardPoolPanel.OnCardAddRequested -= HandlePanelAddCardRequested;
                cardPoolPanel.OnCardRemoveRequested -= HandlePanelRemoveCardRequested;
                cardPoolPanel.OnCardHovered -= HandleCardHovered;
                cardPoolPanel.OnCardUnhovered -= HandleCardUnhovered;
                cardPoolPanel.OnCardDragStarted -= HandlePoolCardDragStarted;
                cardPoolPanel.OnCardDragging -= HandleCardDragging;
                cardPoolPanel.OnCardDragEnded -= HandleCardDragEnded;
            }

            if (deckListPanel != null)
            {
                deckListPanel.OnAddCopyRequested -= HandlePanelAddCardRequested;
                deckListPanel.OnRemoveCopyRequested -= HandlePanelRemoveCardRequested;
                deckListPanel.OnCardHovered -= HandleCardHovered;
                deckListPanel.OnCardUnhovered -= HandleCardUnhovered;
                deckListPanel.OnEntryDragStarted -= HandleDeckEntryDragStarted;
                deckListPanel.OnEntryDragging -= HandleEntryDragging;
                deckListPanel.OnEntryDragEnded -= HandleEntryDragEnded;
            }

            if (dragController != null)
            {
                dragController.OnCardDroppedToAdd -= HandleAddCardRequested;
                dragController.OnCardDroppedToRemove -= HandleRemoveCardRequested;
            }

            if (headerLeaderHoverRelay != null)
            {
                headerLeaderHoverRelay.OnPointerEntered -= HandleHeaderLeaderHovered;
                headerLeaderHoverRelay.OnPointerExited -= HandleHoverExited;
            }

            if (changeLeaderButton != null) changeLeaderButton.onClick.RemoveListener(HandleChangeLeaderButtonClicked);
            if (loadSavedButton != null) loadSavedButton.onClick.RemoveListener(HandleLoadSavedDeckRequested);
            if (clearDeckButton != null) clearDeckButton.onClick.RemoveListener(HandleClearDeckButtonClicked);
            if (saveDeckButton != null) saveDeckButton.onClick.RemoveListener(HandleSaveDeckButtonClicked);
            if (confirmYesButton != null) confirmYesButton.onClick.RemoveListener(HandleConfirmYes);
            if (confirmNoButton != null) confirmNoButton.onClick.RemoveListener(CloseConfirmModal);
        }

        private bool HasSavedDeckInPrefs()
        {
            return PlayerPrefs.HasKey("PlayerSelectedDeck_LeaderId") && PlayerPrefs.HasKey("PlayerSelectedDeck_CardIds");
        }

        private void HandleLeaderPicked(LeaderCardSO leader)
        {
            if (leader == null) return;

            var prebuilt = SelectedDeckHolder.GetPrebuiltDeckForLeader(leader);
            if (prebuilt != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
                if (PlayerRunInventory.Instance != null && PlayerRunInventory.Instance.IsActive)
                {
                    PlayerRunInventory.Instance.EnsureDeckCardsOwned(prebuilt.Cards);
                }
                _model.LoadDeck(leader, prebuilt.Cards, prebuilt.DeckName);
            }
            else
            {
                _model.SetLeader(leader);
            }

            cardPoolPanel?.ResetFiltersToDefault();
            cardInspectorPanel?.Clear(leader);

            if (deckNameInput != null)
            {
                deckNameInput.SetTextWithoutNotify(_model.DeckName);
                deckNameInput.interactable = true;
            }

            string pName = CardColorUtility.GetElementDisplayName(leader.PrimaryElement);
            string sName = CardColorUtility.GetElementDisplayName(leader.SecondaryElement);
            ShowTemporaryStatus($"<color=#55FF88>Đã chọn Thủ lĩnh: <b>{leader.LeaderName}</b> ({pName} + {sName}) & nạp bộ bài khởi đầu {_model.CardCount} lá!</color>");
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
                ShowTemporaryStatus($"<color=#FF6666>Could not load a valid {DeckBuilderModel.MaxDeckSize}-card saved deck.</color>");
            }
        }

        private void HandlePanelAddCardRequested(CardDataSO card)
        {
            if (dragController != null && dragController.ShouldSuppressClicks) return;
            HandleAddCardRequested(card);
        }

        private void HandlePanelRemoveCardRequested(CardDataSO card)
        {
            if (dragController != null && dragController.ShouldSuppressClicks) return;
            HandleRemoveCardRequested(card);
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

        private void HandlePoolCardDragStarted(DeckBuilderCardThumbnailUI thumb, PointerEventData eventData)
        {
            if (thumb == null) return;
            StartCardDrag(thumb.Card, DragSourceType.CardPool, eventData, () => thumb.SetDragSourceActive(false));
        }

        private void HandleDeckEntryDragStarted(DeckListEntryUI entry, PointerEventData eventData)
        {
            if (entry == null) return;
            StartCardDrag(entry.Card, DragSourceType.DeckList, eventData, () => entry.SetDragSourceActive(false));
        }

        private void StartCardDrag(CardDataSO card, DragSourceType source, PointerEventData eventData, Action onEnded)
        {
            if (card == null || dragController == null) return;
            SetPanelsHoverSuppressed(true);
            dragController.BeginDrag(card, source, eventData, () =>
            {
                SetPanelsHoverSuppressed(false);
                onEnded?.Invoke();
            });
        }

        private void HandleCardDragging(DeckBuilderCardThumbnailUI _, PointerEventData eventData)
        {
            dragController?.UpdateDrag(eventData);
        }

        private void HandleCardDragEnded(DeckBuilderCardThumbnailUI _, PointerEventData eventData)
        {
            dragController?.EndDrag(eventData);
        }

        private void HandleEntryDragging(DeckListEntryUI _, PointerEventData eventData)
        {
            dragController?.UpdateDrag(eventData);
        }

        private void HandleEntryDragEnded(DeckListEntryUI _, PointerEventData eventData)
        {
            dragController?.EndDrag(eventData);
        }

        private void SetPanelsHoverSuppressed(bool suppressed)
        {
            if (cardPoolPanel != null) cardPoolPanel.SuppressHover = suppressed;
            if (deckListPanel != null) deckListPanel.SuppressHover = suppressed;
        }

        private void HandleLeaderHovered(LeaderCardSO leader)
        {
            if (dragController != null && dragController.IsDragging) return;
            if (leader != null)
            {
                cardInspectorPanel?.ShowLeader(leader);
            }
        }

        private void HandleCardHovered(CardDataSO card)
        {
            if (dragController != null && dragController.IsDragging) return;
            cardInspectorPanel?.ShowCard(card, _model);
        }

        private void HandleCardUnhovered(CardDataSO _)
        {
            if (dragController != null && dragController.IsDragging) return;
            cardInspectorPanel?.Clear(_model.Leader);
        }

        private void HandleHeaderLeaderHovered()
        {
            if (dragController != null && dragController.IsDragging) return;
            if (_model.Leader != null)
            {
                cardInspectorPanel?.ShowLeader(_model.Leader);
            }
        }

        private void HandleHoverExited()
        {
            if (dragController != null && dragController.IsDragging) return;
            cardInspectorPanel?.Clear(_model.Leader);
        }

        private void HandleChangeLeaderButtonClicked()
        {
            if (!CanChangeLeader) return;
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
            if (!CanChangeLeader) return;
            dragController?.CancelActiveDrag();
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

            string leaderName = _model.Leader != null ? _model.Leader.LeaderName : "Selected Leader";
            ShowConfirmModal(
                "Clear Current Deck?",
                $"Remove all {_model.CardCount} card(s) from your current deck?\n(Leader <b>{leaderName}</b> will be kept)",
                () =>
                {
                    _model.ClearDeck(keepLeader: true);
                    ShowTemporaryStatus($"<color=#FFD166>Deck cleared ({leaderName} kept). Add {DeckBuilderModel.MaxDeckSize} cards to complete your deck.</color>");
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

            var combatDeckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
            if (combatDeckCtrl != null)
            {
                combatDeckCtrl.InitializeCombatDeck();
            }

            RefreshBottomBar();
            ShowTemporaryStatus($"<color=#55FF88><b>SAVED '{finalName}'</b> ({_model.CardCount}/{DeckBuilderModel.MaxDeckSize} cards with {_model.Leader.LeaderName})!</color>");
            OnDeckSaved?.Invoke();
        }

        /// <summary>
        /// Explicitly configures this controller as the editable In-Game Deck Builder (during a run).
        /// </summary>
        public void ConfigureForInGameBuilder()
        {
            CanChangeLeader = false;
            EnsureInitialized();

            if (_model != null)
            {
                _model.UseRunInventoryLimits = true;
            }

            if (cardPoolPanel != null)
            {
                cardPoolPanel.UseRunInventoryLimits = true;
                cardPoolPanel.CanSelectLeader = false;
                cardPoolPanel.ShowOnlyOwnedLeaders = false;
            }

            if (deckListPanel != null)
            {
                deckListPanel.IsReadOnly = false;
            }

            if (deckNameInput != null)
            {
                deckNameInput.interactable = true;
            }

            if (clearDeckButton != null)
            {
                clearDeckButton.gameObject.SetActive(true);
            }
        }

        public void SyncFromSelectedDeckHolder()
        {
            EnsureInitialized();
            if (_model == null) return;

            if (SelectedDeckHolder.SelectedLeader != null && SelectedDeckHolder.SelectedCards != null && SelectedDeckHolder.SelectedCards.Count > 0)
            {
                _model.LoadDeck(SelectedDeckHolder.SelectedLeader, SelectedDeckHolder.SelectedCards, SelectedDeckHolder.SelectedDeckName);
            }
            else if (SelectedDeckHolder.LoadFromPrefs(cardDatabase) && SelectedDeckHolder.SelectedLeader != null)
            {
                _model.LoadDeck(SelectedDeckHolder.SelectedLeader, SelectedDeckHolder.SelectedCards, SelectedDeckHolder.SelectedDeckName);
            }

            if (deckNameInput != null)
            {
                deckNameInput.SetTextWithoutNotify(_model.DeckName);
            }

            cardPoolPanel?.ResetFiltersToDefault();
            cardInspectorPanel?.Clear(_model.Leader);
            RefreshAllUI();
        }

        private void HandleModelLeaderChanged(LeaderCardSO leader)
        {
            RefreshAllUI();
        }

        private void HandleModelDeckChanged()
        {
            RefreshAllUI();
        }

        public void RefreshAllUI()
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
                changeLeaderButton.gameObject.SetActive(hasLeader && CanChangeLeader);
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
                loadSavedButton.gameObject.SetActive(HasSavedDeckInPrefs() && CanChangeLeader);
            }

            if (saveDeckButton != null)
            {
                saveDeckButton.interactable = complete;
                if (!CanChangeLeader)
                {
                    saveDeckButton.gameObject.SetActive(false);
                }
            }

            if (clearDeckButton != null)
            {
                clearDeckButton.gameObject.SetActive(true);
                clearDeckButton.interactable = _model.CardCount > 0;
            }

            if (_statusResetCoroutine == null && statusMessageText != null)
            {
                if (!CanChangeLeader && !_model.HasLeader)
                {
                    statusMessageText.text = "<color=#FFD166>Thủ lĩnh đã được cố định cho lượt chạy này.</color>";
                }
                else
                {
                    statusMessageText.text = complete
                        ? $"<color=#55FF88><b>{validationMsg}</b></color>"
                        : $"<color=#FFD166>{validationMsg}</color>";
                }
            }

            OnBottomBarRefreshed?.Invoke();
        }

        private void ShowTemporaryStatus(string message)
        {
            if (statusMessageText == null) return;
            statusMessageText.text = message;

            if (!gameObject.activeInHierarchy) return;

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
            dragController?.CancelActiveDrag();
            _pendingConfirmAction = onConfirm;
            if (confirmModal != null)
            {
                if (confirmTitleText != null) confirmTitleText.text = title;
                if (confirmMessageText != null) confirmMessageText.text = message;
                confirmModal.SetActive(true);
            }
            else
            {
                HandleConfirmYes();
            }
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
