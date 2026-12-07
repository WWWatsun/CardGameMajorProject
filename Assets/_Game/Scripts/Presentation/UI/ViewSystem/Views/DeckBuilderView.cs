using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.DeckBuilder;
using Game.DeckBuilder.UI;
using Game.Networking.Connection;

namespace Game.Presentation.UI.ViewSystem.Views
{
    /// <summary>
    /// UI View implementation of the Deck Builder.
    /// Operates as a full-screen view inside the UIViewManager system.
    /// When active, broadcasts to the network that this player is editing their deck.
    /// Filters the available card pool by the local PlayerRunInventory so each player
    /// only has access to cards they own/opened during this run.
    /// </summary>
    public class DeckBuilderView : UIView
    {
        public static DeckBuilderView Instance { get; private set; }

        [Header("Deck Builder Controller Reference")]
        [SerializeField] private DeckBuilderController controller;

        [Header("Return to Map / Navigation")]
        [SerializeField] private Button returnToMapButton;
        [SerializeField] private TextMeshProUGUI returnToMapButtonText;

        private LeaderCardSO _lastSavedLeader;
        private readonly List<CardDataSO> _lastSavedCards = new List<CardDataSO>();
        private string _lastSavedDeckName;

        public DeckBuilderController Controller => controller;
        public Button ReturnToMapButton => returnToMapButton;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(ViewId))
            {
                var idField = typeof(UIView).GetField("viewId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                idField?.SetValue(this, "DeckBuilderView");
            }
            base.Awake();
            if (Instance == null) Instance = this;

            EnsureControllerReference();
            SetupReturnButton();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
        }

        private void EnsureControllerReference()
        {
            if (controller == null)
            {
                controller = GetComponentInChildren<DeckBuilderController>(true);
                if (controller == null)
                {
                    controller = FindFirstObjectByType<DeckBuilderController>(FindObjectsInactive.Include);
                }
                if (controller == null)
                {
                    controller = gameObject.AddComponent<DeckBuilderController>();
                }
            }

            if (controller != null)
            {
                controller.ConfigureForInGameBuilder();
                controller.AutoWireReferences();
            }
        }

        private void SetupReturnButton()
        {
            if (returnToMapButton == null)
            {
                // Check if an existing return button exists in children
                var allButtons = GetComponentsInChildren<Button>(true);
                foreach (var btn in allButtons)
                {
                    if (btn.name.Contains("Return") || btn.name.Contains("Back") || btn.name.Contains("Exit") || btn.name.Contains("Map"))
                    {
                        returnToMapButton = btn;
                        break;
                    }
                }
            }

            if (returnToMapButton != null)
            {
                var layout = returnToMapButton.GetComponent<LayoutElement>();
                if (layout == null) layout = returnToMapButton.gameObject.AddComponent<LayoutElement>();
                layout.preferredWidth = 230f;
                layout.preferredHeight = 44f;
                layout.minWidth = 200f;
                layout.minHeight = 40f;

                if (returnToMapButtonText == null)
                {
                    returnToMapButtonText = returnToMapButton.GetComponentInChildren<TextMeshProUGUI>(true);
                }

                returnToMapButton.onClick.RemoveListener(HandleReturnToMapClicked);
                returnToMapButton.onClick.AddListener(HandleReturnToMapClicked);
            }
        }

        protected override void OnBeforeShow(object payload)
        {
            base.OnBeforeShow(payload);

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

            var cg = GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                cg.interactable = true;
            }

            transform.SetAsLastSibling();
            gameObject.SetActive(true);

            EnsureControllerReference();

            // 1. Notify network that this player is currently editing their deck
            NetworkActionDispatcher.Instance?.SubmitDeckEditingStatus(true);

            // 2. Ensure PlayerRunInventory is initialized with starting deck
            if (PlayerRunInventory.Instance != null)
            {
                PlayerRunInventory.Instance.EnsureInitializedWithStartingDeck();
            }

            // 3. Resolve active deck from:
            // A. Active PlayerDeckController in combat scene (highest priority during run)
            LeaderCardSO currentLeader = SelectedDeckHolder.SelectedLeader;
            List<CardDataSO> currentCards = SelectedDeckHolder.GetSelectedCards();

            var combatDeckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
            if (combatDeckCtrl != null)
            {
                if (combatDeckCtrl.PlayerDeckData != null)
                {
                    if (currentLeader == null) currentLeader = combatDeckCtrl.PlayerDeckData.LeaderCard;
                    if (currentCards == null || currentCards.Count == 0)
                    {
                        currentCards = new List<CardDataSO>(combatDeckCtrl.PlayerDeckData.Cards);
                    }
                }
                else if (currentCards == null || currentCards.Count == 0)
                {
                    var combatCards = combatDeckCtrl.GetCurrentCombatCards();
                    if (combatCards != null && combatCards.Count > 0)
                    {
                        currentCards = combatCards;
                    }
                }
                if (currentLeader == null && combatDeckCtrl.LeaderCard != null)
                {
                    currentLeader = combatDeckCtrl.LeaderCard;
                }
            }

            // B. NetworkConnectionManager local player selection
            if (currentLeader == null)
            {
                var netMgr = NetworkConnectionManager.Instance != null 
                    ? NetworkConnectionManager.Instance 
                    : FindFirstObjectByType<NetworkConnectionManager>();
                if (netMgr != null)
                {
                    var sel = netMgr.GetPlayerSelection(0);
                    var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(sel.LeaderIndex);
                    if (prebuilt != null && prebuilt.LeaderCard != null)
                    {
                        currentLeader = prebuilt.LeaderCard;
                        if (currentCards == null || currentCards.Count == 0)
                        {
                            currentCards = new List<CardDataSO>(prebuilt.Cards);
                        }
                    }
                }
            }

            // C. PlayerPrefs / SelectedDeckHolder
            if ((currentCards == null || currentCards.Count == 0) || currentLeader == null)
            {
                SelectedDeckHolder.LoadFromPrefs();
                if (currentLeader == null) currentLeader = SelectedDeckHolder.SelectedLeader;
                if (currentCards == null || currentCards.Count == 0) currentCards = SelectedDeckHolder.GetSelectedCards();
            }

            // D. Prebuilt deck of chosen leader index
            if ((currentCards == null || currentCards.Count == 0) || currentLeader == null)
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
                if (chosenDeck != null)
                {
                    if (currentLeader == null) currentLeader = chosenDeck.LeaderCard;
                    if (currentCards == null || currentCards.Count == 0) currentCards = new List<CardDataSO>(chosenDeck.Cards);
                }
            }

            // Fallback if still empty
            if ((currentCards == null || currentCards.Count == 0) || currentLeader == null)
            {
                var defDeck = SelectedDeckHolder.GetPrebuiltDeck(0);
                if (defDeck != null && defDeck.Cards != null)
                {
                    if (currentCards == null || currentCards.Count == 0) currentCards = new List<CardDataSO>(defDeck.Cards);
                    var db = SelectedDeckHolder.GetDatabase();
                    if (currentLeader == null && db != null && db.AllLeaders != null && db.AllLeaders.Count > 0)
                    {
                        currentLeader = db.AllLeaders[0];
                    }
                }
            }

            // Sync back to SelectedDeckHolder so all systems stay aligned
            if (currentLeader != null)
            {
                if (currentCards != null && currentCards.Count > 0)
                {
                    SelectedDeckHolder.SetLeaderAndDeck(currentLeader, currentCards);
                }
                else
                {
                    SelectedDeckHolder.SelectedLeader = currentLeader;
                }
            }

            _lastSavedLeader = currentLeader;
            _lastSavedCards.Clear();
            if (currentCards != null) _lastSavedCards.AddRange(currentCards);
            _lastSavedDeckName = SelectedDeckHolder.SelectedDeckName;

            // 4. Ensure inventory owns at least the cards currently in the active deck
            if (PlayerRunInventory.Instance != null && currentCards != null)
            {
                PlayerRunInventory.Instance.EnsureDeckCardsOwned(currentCards);
            }

            // 5. Populate and synchronize controller model with the active combat deck
            if (controller != null)
            {
                // In-Game Deck Builder: editable with run inventory, leader locked for the run
                controller.ConfigureForInGameBuilder();

                controller.EnsureInitialized();

                var model = controller.Model;
                if (model != null)
                {
                    if (currentLeader != null && currentCards != null && currentCards.Count > 0)
                    {
                        model.LoadDeck(currentLeader, currentCards, SelectedDeckHolder.SelectedDeckName);
                    }
                    else if (currentLeader != null && model.Leader == null)
                    {
                        model.SetLeader(currentLeader);
                    }

                    model.OnDeckChanged -= UpdateReturnButtonState;
                    model.OnDeckChanged += UpdateReturnButtonState;
                    model.OnLeaderChanged -= HandleModelLeaderChanged;
                    model.OnLeaderChanged += HandleModelLeaderChanged;
                }

                controller.OnBottomBarRefreshed -= UpdateReturnButtonState;
                controller.OnBottomBarRefreshed += UpdateReturnButtonState;

                // Hide standalone buttons during a run so there are no confusing duplicate save buttons
                if (controller.SaveDeckButton != null)
                {
                    controller.SaveDeckButton.onClick.RemoveListener(HandleReturnToMapClicked);
                    controller.SaveDeckButton.onClick.AddListener(HandleReturnToMapClicked);
                    controller.SaveDeckButton.gameObject.SetActive(false);
                }
                if (controller.LoadSavedButton != null)
                {
                    controller.LoadSavedButton.gameObject.SetActive(false);
                }
                if (controller.ChangeLeaderButton != null)
                {
                    controller.ChangeLeaderButton.gameObject.SetActive(false);
                }

                controller.RefreshAllUI();
            }

            if (returnToMapButton != null)
            {
                returnToMapButton.gameObject.SetActive(true);
            }
            UpdateReturnButtonState();
        }

        protected override void OnBeforeHide()
        {
            base.OnBeforeHide();

            if (controller != null)
            {
                controller.OnBottomBarRefreshed -= UpdateReturnButtonState;
                if (controller.Model != null)
                {
                    controller.Model.OnDeckChanged -= UpdateReturnButtonState;
                    controller.Model.OnLeaderChanged -= HandleModelLeaderChanged;
                }
            }

            // Notify network that this player has finished editing their deck
            NetworkActionDispatcher.Instance?.SubmitDeckEditingStatus(false);
        }

        private void Update()
        {
            if (Game.Core.Map.MapSelectionUI.Instance != null)
            {
                Game.Core.Map.MapSelectionUI.Instance.TickActiveTimerInBackground();
            }
        }

        public void ForceCancelAndRevertToLastSavedDeck()
        {
            LeaderCardSO revertLeader = _lastSavedLeader;
            List<CardDataSO> revertCards = _lastSavedCards.Count == DeckBuilderModel.MaxDeckSize
                ? new List<CardDataSO>(_lastSavedCards)
                : null;
            string revertName = _lastSavedDeckName;

            if (revertLeader == null || revertCards == null || revertCards.Count != DeckBuilderModel.MaxDeckSize)
            {
                if (SelectedDeckHolder.LoadFromPrefs())
                {
                    revertLeader = SelectedDeckHolder.SelectedLeader;
                    revertCards = SelectedDeckHolder.GetSelectedCards();
                    revertName = SelectedDeckHolder.SelectedDeckName;
                }
            }

            if (revertLeader != null && revertCards != null && revertCards.Count > 0)
            {
                if (!string.IsNullOrEmpty(revertName))
                {
                    SelectedDeckHolder.SelectedDeckName = revertName;
                }
                SelectedDeckHolder.SetLeaderAndDeck(revertLeader, revertCards);
                SelectedDeckHolder.SaveToPrefs();

                if (controller != null && controller.Model != null)
                {
                    controller.Model.LoadDeck(revertLeader, revertCards, SelectedDeckHolder.SelectedDeckName);
                }

                var combatDeckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
                if (combatDeckCtrl != null)
                {
                    combatDeckCtrl.InitializeCombatDeck();
                }
            }

            InstantHide();
        }

        public void UpdateReturnButtonState()
        {
            if (returnToMapButton == null) return;
            var model = controller != null ? controller.Model : null;
            bool isComplete = model != null && model.IsDeckComplete;
            int cardCount = model != null ? model.CardCount : 0;
            int targetCount = DeckBuilderModel.MaxDeckSize;

            returnToMapButton.interactable = isComplete;
            if (returnToMapButtonText != null)
            {
                returnToMapButtonText.text = isComplete 
                    ? $"LƯU & VỀ BẢN ĐỒ ({cardCount}/{targetCount})" 
                    : $"CHƯA ĐỦ BÀI ({cardCount}/{targetCount})";
            }

            var img = returnToMapButton.GetComponent<Image>();
            if (img != null)
            {
                img.color = isComplete 
                    ? new Color(0.2f, 0.72f, 0.38f, 1f)
                    : new Color(0.35f, 0.38f, 0.42f, 0.8f);
            }
        }

        private void HandleModelLeaderChanged(LeaderCardSO _)
        {
            UpdateReturnButtonState();
        }

        /// <summary>
        /// Handles click on "Save & Return to Map" button.
        /// Validates deck, updates SelectedDeckHolder, refreshes PlayerDeckController,
        /// submits network editing status = false, and transitions back to the Map View.
        /// </summary>
        public void HandleReturnToMapClicked()
        {
            if (controller != null && controller.Model != null)
            {
                var model = controller.Model;
                if (!model.IsDeckComplete)
                {
                    string status = model.GetValidationStatus(out _);
                    Debug.LogWarning($"[DeckBuilderView] Cannot exit deck builder yet: {status}");
                    var showStatus = typeof(DeckBuilderController).GetMethod("ShowTemporaryStatus", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    showStatus?.Invoke(controller, new object[] { $"<color=#ff4444><b>Chưa thể lưu bộ bài:</b> {status}</color>" });
                    return;
                }

                // Save deck to SelectedDeckHolder & PlayerPrefs
                SelectedDeckHolder.SelectedDeckName = model.DeckName;
                SelectedDeckHolder.SetLeaderAndDeck(model.Leader, model.Cards);
                SelectedDeckHolder.SaveToPrefs();

                // Re-initialize active PlayerDeckController in combat scene with new cards
                var combatDeckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
                if (combatDeckCtrl != null)
                {
                    combatDeckCtrl.InitializeCombatDeck();
                }

                NetworkActionDispatcher.Instance?.SubmitLocalIdentityAndDeck(isReady: true);

                Debug.Log($"<color=#55ff88><b>[DeckBuilderView] Saved deck ({model.CardCount}/20 cards) with {model.Leader?.LeaderName}. Returning to Map...</b></color>");
            }

            // Hide DeckBuilderView and return to Map
            Hide(() =>
            {
                var uiMgr = UIViewManager.Instance != null ? UIViewManager.Instance : FindFirstObjectByType<UIViewManager>();
                if (uiMgr != null)
                {
                    uiMgr.ShowView("MapSelectionView");
                }
                else
                {
                    UIEventBus.ShowView("MapSelectionView");
                }
                Game.Core.Map.MapSelectionUI.Instance?.ResumeMapAfterDeckEdit();
            });
        }
    }
}
