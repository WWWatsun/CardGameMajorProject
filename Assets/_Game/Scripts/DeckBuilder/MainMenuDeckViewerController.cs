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
    /// Standalone Main Menu / Lobby Starter Deck Viewer.
    /// Completely separated from the editable In-Game Deck Builder (<see cref="DeckBuilderController"/> / <see cref="Game.Presentation.UI.ViewSystem.Views.DeckBuilderView"/>).
    /// - Strictly read-only: players cannot add, remove, drag, clear, or rename cards in Starter Decks.
    /// - Clicking "Change Leader" immediately clears the Card Database view and displays ONLY owned Leader cards.
    /// - Choosing an owned Leader loads and displays that Leader's official Starter Deck.
    /// </summary>
    public class MainMenuDeckViewerController : MonoBehaviour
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
        [SerializeField] private Button confirmLeaderButton;
        [SerializeField] private Button backButton;
        [SerializeField] private GameObject confirmModal;

        private DeckBuilderModel _model;
        private Coroutine _statusResetCoroutine;
        private bool _isInitialized;

        public DeckBuilderModel Model => _model;
        public LeaderCardSO SelectedLeader => _model != null ? _model.Leader : null;
        public bool IsInLeaderPickerMode => _model == null || !_model.HasLeader;
        public CardPoolPanelUI CardPoolPanel => cardPoolPanel;
        public DeckListPanelUI DeckListPanel => deckListPanel;
        public Button ChangeLeaderButton => changeLeaderButton;
        public Button ConfirmLeaderButton => confirmLeaderButton;
        public Button BackButton => backButton;

        /// <summary>
        /// Fired when the player confirms a Leader and their locked Starter Deck in the Main Menu viewer.
        /// </summary>
        public event Action<LeaderCardSO> OnLeaderConfirmed;

        private void Awake()
        {
            if (_model == null)
            {
                _model = new DeckBuilderModel { UseRunInventoryLimits = false };
            }
            DetachLegacyInGameBuilderIfPresent();
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }

        /// <summary>
        /// Adopts UI bindings from a legacy <see cref="DeckBuilderController"/> if present on the same panel
        /// (e.g., Lobby_Viet scene) and detaches/disables it so the In-Game Deck Builder never interferes with the Main Menu viewer.
        /// </summary>
        public void DetachLegacyInGameBuilderIfPresent()
        {
            var legacyBuilder = GetComponent<DeckBuilderController>() ?? GetComponentInChildren<DeckBuilderController>(true);
            if (legacyBuilder != null)
            {
                AdoptBindingsFromLegacyBuilder(legacyBuilder);
                legacyBuilder.DetachForMainMenuViewer();
            }

            var dragCtrl = GetComponent<DeckBuilderDragController>() ?? GetComponentInChildren<DeckBuilderDragController>(true);
            if (dragCtrl != null)
            {
                dragCtrl.CancelActiveDrag();
                dragCtrl.enabled = false;
            }
        }

        private void AdoptBindingsFromLegacyBuilder(DeckBuilderController legacy)
        {
            if (legacy == null) return;
            if (cardDatabase == null) cardDatabase = legacy.CardDatabase;
            if (cardPoolPanel == null) cardPoolPanel = legacy.CardPoolPanel;
            if (deckListPanel == null) deckListPanel = legacy.DeckListPanel;
            if (cardInspectorPanel == null) cardInspectorPanel = legacy.CardInspectorPanel;
            if (deckNameInput == null) deckNameInput = legacy.DeckNameInput;
            if (headerLeaderNameText == null) headerLeaderNameText = legacy.HeaderLeaderNameText;
            if (headerPrimaryColorBadge == null) headerPrimaryColorBadge = legacy.HeaderPrimaryColorBadge;
            if (headerPrimaryColorText == null) headerPrimaryColorText = legacy.HeaderPrimaryColorText;
            if (headerSecondaryColorBadge == null) headerSecondaryColorBadge = legacy.HeaderSecondaryColorBadge;
            if (headerSecondaryColorText == null) headerSecondaryColorText = legacy.HeaderSecondaryColorText;
            if (headerLeaderHoverRelay == null) headerLeaderHoverRelay = legacy.HeaderLeaderHoverRelay;
            if (changeLeaderButton == null) changeLeaderButton = legacy.ChangeLeaderButton;
            if (headerDeckCountText == null) headerDeckCountText = legacy.HeaderDeckCountText;
            if (statusMessageText == null) statusMessageText = legacy.StatusMessageText;
            if (loadSavedButton == null) loadSavedButton = legacy.LoadSavedButton;
            if (clearDeckButton == null) clearDeckButton = legacy.ClearDeckButton;
            if (confirmLeaderButton == null) confirmLeaderButton = legacy.SaveDeckButton;
            if (confirmModal == null) confirmModal = legacy.ConfirmModal;
        }

        public void AutoWireReferences()
        {
            DetachLegacyInGameBuilderIfPresent();

            Transform searchRoot = transform;
            if (searchRoot.Find("HeaderBar") == null)
            {
                var canvas = GetComponentInParent<Canvas>(true);
                if (canvas != null) searchRoot = canvas.transform;
            }

            if (cardPoolPanel == null) cardPoolPanel = searchRoot.GetComponentInChildren<CardPoolPanelUI>(true);
            if (deckListPanel == null) deckListPanel = searchRoot.GetComponentInChildren<DeckListPanelUI>(true);
            if (cardInspectorPanel == null) cardInspectorPanel = searchRoot.GetComponentInChildren<CardInspectorPanelUI>(true);
            EnsureDatabaseLoaded();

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
                    changeLeaderButton = headerBar.Find("ChangeLeaderButton")?.GetComponent<Button>();
                }
                if (headerDeckCountText == null)
                {
                    headerDeckCountText = headerBar.Find("HeaderDeckCount")?.GetComponent<TextMeshProUGUI>();
                }
            }

            var bottomBar = searchRoot.Find("BottomBar");
            if (bottomBar != null)
            {
                if (statusMessageText == null)
                {
                    statusMessageText = bottomBar.Find("StatusMessage")?.GetComponent<TextMeshProUGUI>()
                                     ?? bottomBar.Find("StatusText")?.GetComponent<TextMeshProUGUI>();
                }
                if (loadSavedButton == null) loadSavedButton = bottomBar.Find("LoadSavedButton")?.GetComponent<Button>();
                if (clearDeckButton == null)
                {
                    clearDeckButton = bottomBar.Find("ClearDeckButton")?.GetComponent<Button>()
                                   ?? bottomBar.Find("ClearButton")?.GetComponent<Button>();
                }
                if (confirmLeaderButton == null)
                {
                    confirmLeaderButton = bottomBar.Find("SaveDeckButton")?.GetComponent<Button>()
                                       ?? bottomBar.Find("SaveButton")?.GetComponent<Button>();
                }
                if (backButton == null)
                {
                    backButton = bottomBar.Find("Btn_ReturnToMap")?.GetComponent<Button>();
                }
            }

            if (confirmModal == null)
            {
                confirmModal = searchRoot.Find("ConfirmModal")?.gameObject;
            }
        }

        public void EnsureInitialized()
        {
            if (_isInitialized) return;

            AutoWireReferences();
            if (_model == null)
            {
                _model = new DeckBuilderModel { UseRunInventoryLimits = false };
            }
            else
            {
                _model.UseRunInventoryLimits = false;
            }

            EnsureDatabaseLoaded();

            if (cardPoolPanel != null)
            {
                cardPoolPanel.UseRunInventoryLimits = false;
                cardPoolPanel.CanSelectLeader = true;
                cardPoolPanel.ShowOnlyOwnedLeaders = true;
                cardPoolPanel.Initialize(cardDatabase, _model);
            }

            if (deckListPanel != null)
            {
                deckListPanel.IsReadOnly = true;
                deckListPanel.Initialize(_model);
            }

            if (confirmModal != null)
            {
                confirmModal.SetActive(false);
            }

            BindEvents();
            _isInitialized = true;
        }

        /// <summary>
        /// Opens the Main Menu Deck Viewer in strictly read-only mode and displays
        /// the official Starter Deck for <paramref name="selectedLeaderIndex"/>.
        /// </summary>
        public void OpenViewer(int selectedLeaderIndex, Action onBackClicked)
        {
            EnsureInitialized();
            ConfigureViewerControls(onBackClicked);
            LoadStarterDeckForLeaderIndex(selectedLeaderIndex);
        }

        /// <summary>
        /// Clears the Card Database view and switches to the owned-leader picker so the player
        /// can choose one owned Leader and inspect their official Starter Deck.
        /// </summary>
        public void OpenOwnedLeaderPicker()
        {
            EnsureInitialized();

            if (_model == null) return;

            if (confirmModal != null)
            {
                confirmModal.SetActive(false);
            }

            if (cardPoolPanel != null)
            {
                cardPoolPanel.UseRunInventoryLimits = false;
                cardPoolPanel.CanSelectLeader = true;
                cardPoolPanel.ShowOnlyOwnedLeaders = true;
            }

            // Clear active leader and deck so CardPoolPanelUI hides the Card Database view
            // and displays ONLY owned Leader cards.
            _model.ClearDeck(keepLeader: false);
            cardPoolPanel?.ResetFiltersToDefault();
            cardInspectorPanel?.Clear(null);

            if (deckNameInput != null)
            {
                deckNameInput.SetTextWithoutNotify(string.Empty);
                deckNameInput.interactable = false;
            }

            RefreshAllUI();
            ShowTemporaryStatus("<color=#88CCFF>Chọn một Thủ lĩnh bạn sở hữu để xem Bộ bài khởi đầu.</color>");
        }

        /// <summary>
        /// Loads and displays the official read-only Starter Deck for the given leader index.
        /// </summary>
        public void LoadStarterDeckForLeaderIndex(int leaderIndex)
        {
            EnsureInitialized();
            if (_model == null) return;

            PlayerDeckDataSO prebuilt = SelectedDeckHolder.GetPrebuiltDeck(leaderIndex);
            if (prebuilt != null && prebuilt.LeaderCard != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
                _model.LoadDeck(prebuilt.LeaderCard, prebuilt.Cards, prebuilt.DeckName);
            }
            else if (SelectedDeckHolder.SelectedLeader != null)
            {
                PlayerDeckDataSO fallback = SelectedDeckHolder.GetPrebuiltDeckForLeader(SelectedDeckHolder.SelectedLeader);
                if (fallback != null && fallback.LeaderCard != null && fallback.Cards != null && fallback.Cards.Count > 0)
                {
                    _model.LoadDeck(fallback.LeaderCard, fallback.Cards, fallback.DeckName);
                }
            }

            if (deckNameInput != null)
            {
                deckNameInput.SetTextWithoutNotify(_model.DeckName);
                deckNameInput.interactable = false;
            }

            cardPoolPanel?.ResetFiltersToDefault();
            cardInspectorPanel?.Clear(_model.Leader);
            RefreshAllUI();
        }

        private void ConfigureViewerControls(Action onBackClicked)
        {
            if (cardPoolPanel != null)
            {
                cardPoolPanel.UseRunInventoryLimits = false;
                cardPoolPanel.CanSelectLeader = true;
                cardPoolPanel.ShowOnlyOwnedLeaders = true;
            }

            if (deckListPanel != null)
            {
                deckListPanel.IsReadOnly = true;
            }

            if (deckNameInput != null)
            {
                deckNameInput.interactable = false;
            }

            if (clearDeckButton != null) clearDeckButton.gameObject.SetActive(false);
            if (loadSavedButton != null) loadSavedButton.gameObject.SetActive(false);
            if (confirmModal != null) confirmModal.SetActive(false);

            if (confirmLeaderButton != null)
            {
                confirmLeaderButton.gameObject.SetActive(true);
                var confirmTxt = confirmLeaderButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (confirmTxt != null) confirmTxt.text = "CHỌN THỦ LĨNH";
            }

            if (backButton != null)
            {
                backButton.gameObject.SetActive(true);
                backButton.interactable = true;
                backButton.onClick.RemoveAllListeners();
                if (onBackClicked != null)
                {
                    backButton.onClick.AddListener(() => onBackClicked());
                }
                var backTxt = backButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (backTxt != null) backTxt.text = "QUAY LẠI";
                if (backButton.TryGetComponent<Image>(out var backImg))
                {
                    backImg.color = new Color(0.22f, 0.26f, 0.34f, 1f);
                }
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
                Debug.LogError("[MainMenuDeckViewerController] CardDatabaseSO is not assigned and could not be auto-loaded!");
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

                cardPoolPanel.OnCardAddRequested += HandleCardClickedReadOnly;
                cardPoolPanel.OnCardRemoveRequested += HandleCardClickedReadOnly;
                cardPoolPanel.OnCardHovered += HandleCardHovered;
                cardPoolPanel.OnCardUnhovered += HandleCardUnhovered;
            }

            if (deckListPanel != null)
            {
                deckListPanel.OnCardHovered += HandleCardHovered;
                deckListPanel.OnCardUnhovered += HandleCardUnhovered;
            }

            if (headerLeaderHoverRelay != null)
            {
                headerLeaderHoverRelay.OnPointerEntered += HandleHeaderLeaderHovered;
                headerLeaderHoverRelay.OnPointerExited += HandleHoverExited;
            }

            if (changeLeaderButton != null)
            {
                changeLeaderButton.onClick.RemoveListener(HandleChangeLeaderClicked);
                changeLeaderButton.onClick.AddListener(HandleChangeLeaderClicked);
            }

            if (confirmLeaderButton != null)
            {
                confirmLeaderButton.onClick.RemoveListener(HandleConfirmLeaderClicked);
                confirmLeaderButton.onClick.AddListener(HandleConfirmLeaderClicked);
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

                cardPoolPanel.OnCardAddRequested -= HandleCardClickedReadOnly;
                cardPoolPanel.OnCardRemoveRequested -= HandleCardClickedReadOnly;
                cardPoolPanel.OnCardHovered -= HandleCardHovered;
                cardPoolPanel.OnCardUnhovered -= HandleCardUnhovered;
            }

            if (deckListPanel != null)
            {
                deckListPanel.OnCardHovered -= HandleCardHovered;
                deckListPanel.OnCardUnhovered -= HandleCardUnhovered;
            }

            if (headerLeaderHoverRelay != null)
            {
                headerLeaderHoverRelay.OnPointerEntered -= HandleHeaderLeaderHovered;
                headerLeaderHoverRelay.OnPointerExited -= HandleHoverExited;
            }

            if (changeLeaderButton != null)
            {
                changeLeaderButton.onClick.RemoveListener(HandleChangeLeaderClicked);
            }

            if (confirmLeaderButton != null)
            {
                confirmLeaderButton.onClick.RemoveListener(HandleConfirmLeaderClicked);
            }
        }

        private void HandleChangeLeaderClicked()
        {
            OpenOwnedLeaderPicker();
        }

        private void HandleLeaderPicked(LeaderCardSO leader)
        {
            if (leader == null) return;

            if (cardPoolPanel != null && !cardPoolPanel.IsLeaderOwned(leader))
            {
                ShowTemporaryStatus("<color=#FF6B6B>Bạn chưa sở hữu Thủ lĩnh này!</color>");
                return;
            }

            PlayerDeckDataSO prebuilt = SelectedDeckHolder.GetPrebuiltDeckForLeader(leader);
            if (prebuilt != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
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
                deckNameInput.interactable = false;
            }

            RefreshAllUI();

            string pName = CardColorUtility.GetElementDisplayName(leader.PrimaryElement);
            string sName = CardColorUtility.GetElementDisplayName(leader.SecondaryElement);
            ShowTemporaryStatus($"<color=#88CCFF>Đang xem Bộ bài khởi đầu của <b>{leader.LeaderName}</b> ({pName} + {sName}, {_model.CardCount} lá — Chỉ xem)</color>");
        }

        private void HandleCardClickedReadOnly(CardDataSO card)
        {
            if (card != null)
            {
                cardInspectorPanel?.ShowCard(card, _model);
            }
            ShowTemporaryStatus("<color=#FFD166>Bộ bài khởi đầu chỉ xem ở Menu Chính — Bạn có thể chỉnh sửa bộ bài trong trận đấu!</color>");
        }

        private void HandleConfirmLeaderClicked()
        {
            if (_model == null || !_model.HasLeader)
            {
                ShowTemporaryStatus("<color=#FFD166>Hãy chọn một Thủ lĩnh để xem bộ bài khởi đầu!</color>");
                return;
            }

            PlayerDeckDataSO prebuilt = SelectedDeckHolder.GetPrebuiltDeckForLeader(_model.Leader);
            if (prebuilt != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
                _model.LoadDeck(_model.Leader, prebuilt.Cards, prebuilt.DeckName);
                SelectedDeckHolder.SelectedDeckName = prebuilt.DeckName;
                SelectedDeckHolder.SetLeaderAndDeck(_model.Leader, prebuilt.Cards, prebuilt);
            }
            else
            {
                SelectedDeckHolder.SetLeaderAndDeck(_model.Leader, _model.Cards);
            }

            SelectedDeckHolder.SaveToPrefs();
            RefreshBottomBar();
            ShowTemporaryStatus($"<color=#55FF88>Đã chọn Thủ lĩnh <b>{_model.Leader.LeaderName}</b> với Bộ bài khởi đầu!</color>");
            OnLeaderConfirmed?.Invoke(_model.Leader);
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
            cardInspectorPanel?.Clear(_model != null ? _model.Leader : null);
        }

        private void HandleHeaderLeaderHovered()
        {
            if (_model != null && _model.Leader != null)
            {
                cardInspectorPanel?.ShowLeader(_model.Leader);
            }
        }

        private void HandleHoverExited()
        {
            cardInspectorPanel?.Clear(_model != null ? _model.Leader : null);
        }

        private void HandleModelLeaderChanged(LeaderCardSO _)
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
            LeaderCardSO leader = _model != null ? _model.Leader : null;
            bool hasLeader = leader != null;

            if (headerLeaderNameText != null)
            {
                headerLeaderNameText.text = hasLeader ? leader.LeaderName : "Chọn Thủ lĩnh";
            }

            if (changeLeaderButton != null)
            {
                changeLeaderButton.gameObject.SetActive(hasLeader);
                changeLeaderButton.interactable = hasLeader;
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

            if (headerDeckCountText != null && _model != null)
            {
                string colorHex = _model.IsDeckComplete ? "#55FF88" : "#FFD166";
                headerDeckCountText.text = $"<color={colorHex}><b>{_model.CardCount} / {DeckBuilderModel.MaxDeckSize}</b></color>";
            }
        }

        private void RefreshBottomBar()
        {
            bool hasLeader = _model != null && _model.HasLeader;

            if (loadSavedButton != null) loadSavedButton.gameObject.SetActive(false);
            if (clearDeckButton != null) clearDeckButton.gameObject.SetActive(false);
            if (deckNameInput != null) deckNameInput.interactable = false;

            if (confirmLeaderButton != null)
            {
                confirmLeaderButton.gameObject.SetActive(hasLeader);
                confirmLeaderButton.interactable = hasLeader;
                var saveTxt = confirmLeaderButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (saveTxt != null) saveTxt.text = "CHỌN THỦ LĨNH";
            }

            if (_statusResetCoroutine == null && statusMessageText != null)
            {
                statusMessageText.text = hasLeader
                    ? "<color=#88CCFF><b>Xem Bộ Bài Khởi Đầu</b> (Chỉ xem — Chỉnh sửa bộ bài trong trận đấu)</color>"
                    : "<color=#FFD166>Chọn một Thủ lĩnh bạn sở hữu để xem Bộ bài khởi đầu.</color>";
            }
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
