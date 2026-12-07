using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.DeckBuilder;
using Game.DeckBuilder.UI;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Unit tests for the standalone Main Menu Deck Viewer's Change Leader flow:
    /// 1. Clicking Change Leader clears the Card Database view and opens the owned leader picker immediately (even when SelectedDeckHolder.SelectedLeader is populated).
    /// 2. Only leaders owned by the player are displayed in the picker.
    /// 3. Selecting an owned leader loads and displays that leader's Starter Deck in read-only mode.
    /// 4. Attempting to select an unowned leader is rejected.
    /// 5. Legacy DeckBuilderController on the same panel is cleanly detached so it cannot interfere with MainMenuDeckViewerController.
    /// </summary>
    public static class MainMenuDeckViewerTests
    {
        [MenuItem("Tools/Card Game/Run Main Menu Deck Viewer Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            Debug.Log("<color=#33ccff><b>===== STARTING MAIN MENU DECK VIEWER TESTS =====</b></color>");

            RunTest("1. Change Leader Button Clears Card Database & Opens Owned Leader Picker Immediately", Test_ChangeLeaderButton_OpensOwnedLeaderPickerWithoutModal, ref passed, ref failed);
            RunTest("2. Owned Leader Picker Shows Only Leaders Player Has", Test_OwnedLeaderPicker_ShowsOnlyOwnedLeaders, ref passed, ref failed);
            RunTest("3. Choosing Owned Leader Shows That Leader's Starter Deck (Read-Only)", Test_SelectingOwnedLeader_LoadsStarterDeckReadOnly, ref passed, ref failed);
            RunTest("4. Unowned Leader Cannot Be Selected In Main Menu Viewer", Test_SelectingUnownedLeader_IsRejected, ref passed, ref failed);
            RunTest("5. Legacy In-Game DeckBuilderController Is Detached On Main Menu Panel", Test_LegacyDeckBuilderController_DetachedWithoutInterference, ref passed, ref failed);

            if (failed == 0)
            {
                Debug.Log($"<color=green><b>[MainMenuDeckViewerTests] ALL {passed} TESTS PASSED!</b></color>");
            }
            else
            {
                Debug.LogError($"<color=red><b>[MainMenuDeckViewerTests] TEST FAILED: {failed} failed, {passed} passed.</b></color>");
            }
        }

        private static void RunTest(string name, Action action, ref int passed, ref int failed)
        {
            try
            {
                action.Invoke();
                passed++;
                Debug.Log($"<color=#55ff66><b>[PASS]</b></color> {name}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"<color=#ff4444><b>[FAIL]</b></color> {name}\n{ex.Message}\n{ex.StackTrace}");
            }
        }

        private struct TestHarness : IDisposable
        {
            public GameObject Root;
            public MainMenuDeckViewerController Viewer;
            public DeckBuilderController LegacyBuilder;
            public CardPoolPanelUI PoolPanel;
            public DeckListPanelUI DeckPanel;
            public GameObject LeadersScrollView;
            public GameObject CardsScrollView;
            public GameObject ConfirmModal;
            public Button ChangeLeaderButton;
            public CardDatabaseSO Database;
            public LeaderCardSO[] Leaders;
            public PlayerDeckDataSO[] PrebuiltDecks;
            public PlayerDeckDataSO[] PreviousPrebuiltDecks;
            public CardDatabaseSO PreviousDatabase;
            public LeaderCardSO PreviousSelectedLeader;
            public List<CardDataSO> PreviousSelectedCards;

            public void Dispose()
            {
                SelectedDeckHolder.SetPrebuiltDecks(PreviousPrebuiltDecks);
                SelectedDeckHolder.Database = PreviousDatabase;
                SelectedDeckHolder.SetLeaderAndDeck(PreviousSelectedLeader, PreviousSelectedCards);
                if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            }
        }

        private static TestHarness CreateHarness(HashSet<string> ownedLeaderIds, bool includeLegacyDeckBuilder = false)
        {
            var h = new TestHarness
            {
                PreviousPrebuiltDecks = SelectedDeckHolder.GetPrebuiltDecks(),
                PreviousDatabase = SelectedDeckHolder.Database,
                PreviousSelectedLeader = SelectedDeckHolder.SelectedLeader,
                PreviousSelectedCards = SelectedDeckHolder.GetSelectedCards()
            };

            // Create 4 mock leaders + 4 distinct 20-card starter decks
            var valeria = CreateLeader("leader_valeria", "Valeria", ElementType.Earth, ElementType.Light);
            var ignis = CreateLeader("leader_ignis", "Ignis", ElementType.Fire, ElementType.Dark);
            var lyra = CreateLeader("leader_lyra", "Lyra", ElementType.Light, ElementType.Water);
            var zephyr = CreateLeader("leader_zephyr", "Zephyr", ElementType.Air, ElementType.Water);
            h.Leaders = new[] { valeria, ignis, lyra, zephyr };

            var valeriaCard = CreateCard("card_iron_wall", "Iron Wall", ElementType.Earth);
            var ignisCard = CreateCard("card_ignite", "Ignite", ElementType.Fire);
            var lyraCard = CreateCard("card_first_aid", "First Aid", ElementType.Light);
            var zephyrCard = CreateCard("card_static_field", "Static Field", ElementType.Air);

            h.PrebuiltDecks = new[]
            {
                CreateStarterDeck("Deck_Valeria", valeria, valeriaCard),
                CreateStarterDeck("Deck_Ignis", ignis, ignisCard),
                CreateStarterDeck("Deck_Lyra", lyra, lyraCard),
                CreateStarterDeck("Deck_Zephyr", zephyr, zephyrCard)
            };

            h.Database = ScriptableObject.CreateInstance<CardDatabaseSO>();
            SetPrivate(h.Database, "allLeaders", new List<LeaderCardSO>(h.Leaders));
            SetPrivate(h.Database, "allCards", new List<CardDataSO> { valeriaCard, ignisCard, lyraCard, zephyrCard });

            SelectedDeckHolder.Database = h.Database;
            SelectedDeckHolder.SetPrebuiltDecks(h.PrebuiltDecks);
            // Simulate real Lobby runtime state where SelectedDeckHolder already has the current leader set
            SelectedDeckHolder.SetLeaderAndDeck(valeria, h.PrebuiltDecks[0].Cards, h.PrebuiltDecks[0]);

            // Build minimal UI hierarchy
            h.Root = new GameObject("Test_MainMenuDeckViewerRoot", typeof(RectTransform));

            var poolObj = new GameObject("CardPoolPanel", typeof(RectTransform));
            poolObj.transform.SetParent(h.Root.transform, false);
            h.PoolPanel = poolObj.AddComponent<CardPoolPanelUI>();

            h.LeadersScrollView = new GameObject("LeadersScrollView", typeof(RectTransform));
            h.LeadersScrollView.transform.SetParent(poolObj.transform, false);
            var leadersGrid = new GameObject("LeadersGrid", typeof(RectTransform));
            leadersGrid.transform.SetParent(h.LeadersScrollView.transform, false);

            h.CardsScrollView = new GameObject("CardsScrollView", typeof(RectTransform));
            h.CardsScrollView.transform.SetParent(poolObj.transform, false);
            var cardsGrid = new GameObject("CardsGrid", typeof(RectTransform));
            cardsGrid.transform.SetParent(h.CardsScrollView.transform, false);

            var leaderPrefabObj = new GameObject("LeaderCardPrefab", typeof(RectTransform), typeof(CanvasGroup));
            leaderPrefabObj.transform.SetParent(h.Root.transform, false);
            leaderPrefabObj.SetActive(false);
            var leaderPrefab = leaderPrefabObj.AddComponent<LeaderPickerCardUI>();

            SetPrivate(h.PoolPanel, "leadersScrollView", h.LeadersScrollView);
            SetPrivate(h.PoolPanel, "leadersGridContainer", leadersGrid.transform);
            SetPrivate(h.PoolPanel, "leaderCardPrefab", leaderPrefab);
            SetPrivate(h.PoolPanel, "cardsScrollView", h.CardsScrollView);
            SetPrivate(h.PoolPanel, "cardsGridContainer", cardsGrid.transform);

            var deckObj = new GameObject("DeckListPanel", typeof(RectTransform));
            deckObj.transform.SetParent(h.Root.transform, false);
            h.DeckPanel = deckObj.AddComponent<DeckListPanelUI>();

            var btnObj = new GameObject("ChangeLeaderButton", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(h.Root.transform, false);
            h.ChangeLeaderButton = btnObj.GetComponent<Button>();

            h.ConfirmModal = new GameObject("ConfirmModal", typeof(RectTransform));
            h.ConfirmModal.transform.SetParent(h.Root.transform, false);
            h.ConfirmModal.SetActive(false);

            if (includeLegacyDeckBuilder)
            {
                h.LegacyBuilder = h.Root.AddComponent<DeckBuilderController>();
                SetPrivate(h.LegacyBuilder, "cardDatabase", h.Database);
                SetPrivate(h.LegacyBuilder, "cardPoolPanel", h.PoolPanel);
                SetPrivate(h.LegacyBuilder, "deckListPanel", h.DeckPanel);
                SetPrivate(h.LegacyBuilder, "changeLeaderButton", h.ChangeLeaderButton);
                SetPrivate(h.LegacyBuilder, "confirmModal", h.ConfirmModal);

                h.Viewer = h.Root.AddComponent<MainMenuDeckViewerController>();
            }
            else
            {
                h.Viewer = h.Root.AddComponent<MainMenuDeckViewerController>();
                SetPrivate(h.Viewer, "cardDatabase", h.Database);
                SetPrivate(h.Viewer, "cardPoolPanel", h.PoolPanel);
                SetPrivate(h.Viewer, "deckListPanel", h.DeckPanel);
                SetPrivate(h.Viewer, "changeLeaderButton", h.ChangeLeaderButton);
                SetPrivate(h.Viewer, "confirmModal", h.ConfirmModal);
            }

            // Inject deterministic ownership predicate for testing
            h.PoolPanel.LeaderOwnershipPredicate = leader => leader != null && ownedLeaderIds.Contains(leader.LeaderId);

            h.Viewer.OpenViewer(0, null);
            return h;
        }

        private static void Test_ChangeLeaderButton_OpensOwnedLeaderPickerWithoutModal()
        {
            var owned = new HashSet<string> { "leader_valeria", "leader_ignis" };
            using var h = CreateHarness(owned);

            Assert(h.Viewer.Model.HasLeader, "Viewer should start with Valeria loaded.");
            Assert(!h.LeadersScrollView.activeSelf, "Leader picker should be hidden while viewing a starter deck.");
            Assert(h.CardsScrollView.activeSelf, "Card database view should be visible while viewing a starter deck.");

            h.ChangeLeaderButton.onClick.Invoke();

            Assert(!h.ConfirmModal.activeSelf, "Clicking Change Leader in Main Menu Viewer must NOT show a clear-deck confirm modal.");
            Assert(!h.Viewer.Model.HasLeader, "Clicking Change Leader should clear active leader (must not snap back to SelectedDeckHolder.SelectedLeader).");
            Assert(h.Viewer.IsInLeaderPickerMode, "Viewer must report IsInLeaderPickerMode == true.");
            Assert(!h.CardsScrollView.activeSelf, "Card database view must be cleared/hidden when picking a leader.");
            Assert(h.LeadersScrollView.activeSelf, "Leader picker scroll view must become visible.");
            Assert(h.PoolPanel.ShowOnlyOwnedLeaders, "CardPoolPanelUI must filter to ShowOnlyOwnedLeaders in Main Menu Viewer.");
        }

        private static void Test_OwnedLeaderPicker_ShowsOnlyOwnedLeaders()
        {
            var owned = new HashSet<string> { "leader_valeria", "leader_ignis" };
            using var h = CreateHarness(owned);

            h.ChangeLeaderButton.onClick.Invoke();

            List<LeaderCardSO> visible = h.PoolPanel.GetVisibleLeaders();
            Assert(visible.Count == 2, $"Expected exactly 2 owned leaders visible, got {visible.Count}.");
            Assert(visible.Exists(l => l.LeaderId == "leader_valeria"), "Owned leader Valeria must be visible.");
            Assert(visible.Exists(l => l.LeaderId == "leader_ignis"), "Owned leader Ignis must be visible.");
            Assert(!visible.Exists(l => l.LeaderId == "leader_lyra"), "Unowned leader Lyra must NOT be visible.");
            Assert(!visible.Exists(l => l.LeaderId == "leader_zephyr"), "Unowned leader Zephyr must NOT be visible.");
        }

        private static void Test_SelectingOwnedLeader_LoadsStarterDeckReadOnly()
        {
            var owned = new HashSet<string> { "leader_valeria", "leader_ignis" };
            using var h = CreateHarness(owned);

            h.ChangeLeaderButton.onClick.Invoke();
            Assert(!h.Viewer.Model.HasLeader, "Should be in leader-picker state.");

            // Simulate clicking owned leader Ignis in the picker
            InvokePrivate(h.Viewer, "HandleLeaderPicked", h.Leaders[1]);

            Assert(h.Viewer.Model.Leader == h.Leaders[1], "Selected leader should now be Ignis.");
            Assert(h.Viewer.Model.CardCount == 20, $"Ignis starter deck should have 20 cards, got {h.Viewer.Model.CardCount}.");
            Assert(h.Viewer.Model.Cards[0].CardId == "card_ignite", "Loaded cards must match Ignis's official starter deck.");
            Assert(!h.LeadersScrollView.activeSelf, "Leader picker should close after choosing a leader.");
            Assert(h.CardsScrollView.activeSelf, "Card/Deck view should be active after choosing a leader.");
            Assert(h.DeckPanel.IsReadOnly, "Deck list panel must remain strictly read-only.");

            // Clicking a card in read-only mode must not mutate the starter deck
            InvokePrivate(h.Viewer, "HandleCardClickedReadOnly", h.Viewer.Model.Cards[0]);
            Assert(h.Viewer.Model.CardCount == 20, "Starter deck must remain immutable (still 20 cards).");
        }

        private static void Test_SelectingUnownedLeader_IsRejected()
        {
            var owned = new HashSet<string> { "leader_valeria" };
            using var h = CreateHarness(owned);

            h.ChangeLeaderButton.onClick.Invoke();

            // Attempt to pick unowned leader Zephyr
            InvokePrivate(h.Viewer, "HandleLeaderPicked", h.Leaders[3]);

            Assert(h.Viewer.Model.Leader != h.Leaders[3], "Unowned leader Zephyr must not be selectable in Main Menu Viewer.");
            Assert(!h.Viewer.Model.HasLeader, "Viewer should remain on the owned leader picker.");
        }

        private static void Test_LegacyDeckBuilderController_DetachedWithoutInterference()
        {
            var owned = new HashSet<string> { "leader_valeria", "leader_ignis" };
            using var h = CreateHarness(owned, includeLegacyDeckBuilder: true);

            Assert(h.LegacyBuilder != null && !h.LegacyBuilder.enabled, "Legacy DeckBuilderController must be disabled when MainMenuDeckViewerController owns the panel.");

            h.ChangeLeaderButton.onClick.Invoke();

            Assert(!h.ConfirmModal.activeSelf, "Legacy DeckBuilderController must NOT trigger a confirm modal on Change Leader click.");
            Assert(!h.Viewer.Model.HasLeader, "Change Leader must enter leader picker cleanly.");
            Assert(!h.CardsScrollView.activeSelf, "Card database must be hidden.");
            Assert(h.LeadersScrollView.activeSelf, "Owned leader picker must be visible.");
        }

        private static LeaderCardSO CreateLeader(string id, string name, ElementType primary, ElementType secondary)
        {
            var l = ScriptableObject.CreateInstance<LeaderCardSO>();
            SetPrivate(l, "leaderId", id);
            SetPrivate(l, "leaderName", name);
            SetPrivate(l, "primaryElement", primary);
            SetPrivate(l, "secondaryElement", secondary);
            return l;
        }

        private static CardDataSO CreateCard(string id, string name, ElementType element)
        {
            var c = ScriptableObject.CreateInstance<CardDataSO>();
            SetPrivate(c, "cardId", id);
            SetPrivate(c, "cardName", name);
            SetPrivate(c, "element", element);
            SetPrivate(c, "rarity", CardRarity.Common);
            SetPrivate(c, "initialCooldown", 2f);
            return c;
        }

        private static PlayerDeckDataSO CreateStarterDeck(string deckName, LeaderCardSO leader, CardDataSO fillerCard)
        {
            var d = ScriptableObject.CreateInstance<PlayerDeckDataSO>();
            d.name = deckName;
            d.DeckName = deckName;
            d.LeaderCard = leader;
            var list = new List<CardDataSO>(20);
            for (int i = 0; i < 20; i++) list.Add(fillerCard);
            d.SetCards(list);
            return d;
        }

        private static void SetPrivate(object target, string fieldName, object value)
        {
            var f = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            f?.SetValue(target, value);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            var m = target.GetType().GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
            Assert(m != null, $"Method '{methodName}' not found on {target.GetType().Name}.");
            m.Invoke(target, args);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
