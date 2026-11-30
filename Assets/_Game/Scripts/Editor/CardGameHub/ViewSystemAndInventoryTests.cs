using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.Map;
using Game.DeckBuilder;
using Game.DeckBuilder.UI;
using Game.Networking.Connection;
using Game.Presentation.UI;
using Game.Presentation.UI.ViewSystem;
using Game.Presentation.UI.ViewSystem.Views;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Headless unit tests for the UI View System, PlayerRunInventory,
    /// Pack Opening, Shop flow, and Deck-editing multiplayer lock.
    /// </summary>
    public static class ViewSystemAndInventoryTests
    {
        [MenuItem("Tools/Card Game/Run View System & Inventory Unit Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            Debug.Log("<color=#33ccff><b>===== STARTING VIEW SYSTEM & RUN INVENTORY TESTS =====</b></color>");

            RunTest("1. PlayerRunInventory Starting Deck Initialization", Test_InventoryInitialization, ref passed, ref failed);
            RunTest("2. PlayerRunInventory Pack Rewards Tracking", Test_InventoryPackRewards, ref passed, ref failed);
            RunTest("3. DeckBuilderModel Respects PlayerRunInventory Limits", Test_DeckBuilderModelRespectsInventory, ref passed, ref failed);
            RunTest("4. NetworkActionDispatcher Deck Editing State Tracking", Test_NetworkActionDispatcherDeckEditingStatus, ref passed, ref failed);
            RunTest("5. MapSelectionUI Blocks Progression While Deck Is Being Edited", Test_MapSelectionBlocksWhenEditing, ref passed, ref failed);
            RunTest("6. Shop Node Routes To Pack Opener Flow", Test_ShopNodeTriggersPackOpener, ref passed, ref failed);
            RunTest("7. NodeSelectionView Alias & ViewSystem Registration", Test_NodeSelectionViewAliasAndRegistration, ref passed, ref failed);
            RunTest("8. Defeated Enemies Reward Flow Safe When Map Inactive", Test_EnemiesDefeatedFlowTriggersRewardPackEvenWhenMapInactive, ref passed, ref failed);
            RunTest("9. PackOpeningView Navigation Buttons To DeckBuilder And Map", Test_PackOpeningViewNavigationButtons, ref passed, ref failed);
            RunTest("10. Deck Builder Sync With Player Run Inventory And Opened Pack Cards", Test_DeckBuilderSyncWithRunInventoryAndOpenedPacks, ref passed, ref failed);
            RunTest("11. Chosen Leader Loads Matching Starter Deck Across Combat And Inventory", Test_ChosenLeaderLoadsMatchingStarterDeck, ref passed, ref failed);
            RunTest("12. Pack Opening Session New And More Copies Tracking (Only Latest Session)", Test_PackOpeningSessionNewAndMoreCopiesTracking_OnlyLatestSession, ref passed, ref failed);
            RunTest("13. Deck Builder And Pack Opening Badges Visual", Test_DeckBuilderAndPackOpeningBadgesVisual, ref passed, ref failed);

            CleanupAllTestObjects();

            if (failed == 0)
            {
                Debug.Log($"<color=green><b>[ViewSystemAndInventoryTests] ALL {passed} TESTS PASSED!</b></color>");
            }
            else
            {
                Debug.LogError($"<color=red><b>[ViewSystemAndInventoryTests] TEST FAILED: {failed} failed, {passed} passed.</b></color>");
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
                var fullEx = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                if (fullEx.InnerException != null) fullEx = fullEx.InnerException;
                Debug.LogError($"<color=#ff4444><b>[FAIL]</b></color> {name}\n{fullEx.Message}\n{fullEx.StackTrace}");
            }
            finally
            {
                CleanupAllTestObjects();
            }
        }

        private static void CleanupAllTestObjects()
        {
            var gos = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var go in gos)
            {
                if (go != null && go.name.StartsWith("Test_Runner_"))
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            // Clear static singletons that might retain destroyed references (using private setter accessor)
            typeof(MapSelectionUI).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetSetMethod(true)?.Invoke(null, new object[] { null });
            typeof(CombatViewSystemBootstrapper).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetSetMethod(true)?.Invoke(null, new object[] { null });
            typeof(UIViewManager).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetSetMethod(true)?.Invoke(null, new object[] { null });
            typeof(PlayerRunInventory).GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)?.GetSetMethod(true)?.Invoke(null, new object[] { null });
        }

        private static T CreateComponentWithAwake<T>(string name) where T : MonoBehaviour
        {
            var go = new GameObject("Test_Runner_" + name, typeof(RectTransform));
            var comp = go.AddComponent<T>();
            var method = comp.GetType().GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
            method?.Invoke(comp, null);
            return comp;
        }

        private static CardDataSO CreateMockCard(string id, ElementType element, CardType type = CardType.Attack)
        {
            var card = ScriptableObject.CreateInstance<CardDataSO>();
            SetPrivate(card, "cardId", id);
            SetPrivate(card, "cardName", id);
            SetPrivate(card, "element", element);
            SetPrivate(card, "cardType", type);
            SetPrivate(card, "initialCooldown", 1.5f);
            return card;
        }

        private static LeaderCardSO CreateMockLeader(string id, ElementType primary, ElementType secondary)
        {
            var leader = ScriptableObject.CreateInstance<LeaderCardSO>();
            SetPrivate(leader, "leaderId", id);
            SetPrivate(leader, "leaderName", id);
            SetPrivate(leader, "primaryElement", primary);
            SetPrivate(leader, "secondaryElement", secondary);
            return leader;
        }

        private static void SetPrivate(object target, string fieldName, object value)
        {
            var type = target.GetType();
            System.Reflection.FieldInfo f = null;
            while (type != null && f == null)
            {
                f = type.GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                type = type.BaseType;
            }
            f?.SetValue(target, value);
        }

        private static void SetStaticPrivate(Type type, string fieldName, object value)
        {
            var f = type.GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            f?.SetValue(null, value);
        }

        private static void Test_InventoryInitialization()
        {
            var inventory = CreateComponentWithAwake<PlayerRunInventory>("RunInventory_1");

            var cardA = CreateMockCard("card_a", ElementType.Fire);
            var cardB = CreateMockCard("card_b", ElementType.Water);

            var startingDeck = new List<CardDataSO> { cardA, cardA, cardB };
            inventory.InitializeWithDeck(startingDeck);

            if (!inventory.IsActive)
                throw new Exception("Inventory should be active after initialization.");

            if (inventory.GetOwnedCount("card_a") != 2)
                throw new Exception($"Expected 2 copies of card_a, got {inventory.GetOwnedCount("card_a")}.");

            if (inventory.GetOwnedCount("card_b") != 1)
                throw new Exception($"Expected 1 copy of card_b, got {inventory.GetOwnedCount("card_b")}.");

            if (inventory.GetOwnedCount("card_c") != 0)
                throw new Exception("Expected 0 copies for unowned card_c.");
        }

        private static void Test_InventoryPackRewards()
        {
            var inventory = CreateComponentWithAwake<PlayerRunInventory>("RunInventory_2");

            var cardA = CreateMockCard("card_a", ElementType.Fire);
            inventory.InitializeWithDeck(new List<CardDataSO> { cardA });

            if (inventory.GetOwnedCount("card_a") != 1)
                throw new Exception("Should have 1 card_a initially.");

            // Simulate opening a booster pack with cardA and cardB
            var cardB = CreateMockCard("card_b", ElementType.Air);
            inventory.AddCards(new List<CardDataSO> { cardA, cardB });

            if (inventory.GetOwnedCount("card_a") != 2)
                throw new Exception($"Expected 2 card_a after pack, got {inventory.GetOwnedCount("card_a")}.");

            if (inventory.GetOwnedCount("card_b") != 1)
                throw new Exception($"Expected 1 card_b after pack, got {inventory.GetOwnedCount("card_b")}.");
        }

        private static void Test_DeckBuilderModelRespectsInventory()
        {
            var inventory = CreateComponentWithAwake<PlayerRunInventory>("RunInventory_3");

            var leader = CreateMockLeader("leader_fire_water", ElementType.Fire, ElementType.Water);
            var cardFire = CreateMockCard("card_fire_limited", ElementType.Fire);

            // Player only owns 1 copy of cardFire
            inventory.InitializeWithDeck(new List<CardDataSO> { cardFire });

            var model = new DeckBuilderModel();
            model.SetLeader(leader);

            // Adding 1st copy must succeed
            if (!model.CanAddCard(cardFire, out var reason1))
                throw new Exception($"Failed to add 1st copy of owned card: {reason1}");
            model.AddCard(cardFire, out _);

            // Adding 2nd copy must be REJECTED because inventory only owns 1
            if (model.CanAddCard(cardFire, out var reason2))
                throw new Exception("Model allowed adding a 2nd copy when player only owns 1 in inventory!");

            // Now simulate opening a pack that contains another copy of cardFire
            inventory.AddCard(cardFire);

            // Adding 2nd copy should now SUCCEED
            if (!model.CanAddCard(cardFire, out var reason3))
                throw new Exception($"Should allow 2nd copy now that player owns 2: {reason3}");
            model.AddCard(cardFire, out _);

            // Adding 3rd copy must be REJECTED because player only owns 2
            if (model.CanAddCard(cardFire, out var reason4))
                throw new Exception("Model allowed adding a 3rd copy when player only owns 2 in inventory!");
        }

        private static void Test_NetworkActionDispatcherDeckEditingStatus()
        {
            var dispatcher = CreateComponentWithAwake<NetworkActionDispatcher>("Dispatcher_4");

            if (dispatcher.IsAnyPlayerEditingDeck)
                throw new Exception("Initially no player should be editing deck.");

            // Use reflection to simulate server-side broadcast arrival or client status change
            var activeSetField = typeof(NetworkActionDispatcher).GetField("_activeEditingPlayerIds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var activeSet = (HashSet<ulong>)activeSetField.GetValue(dispatcher);

            activeSet.Add(1);
            if (!dispatcher.IsAnyPlayerEditingDeck)
                throw new Exception("Expected IsAnyPlayerEditingDeck to be true when player 1 is editing.");

            activeSet.Add(2);
            if (dispatcher.ActiveEditingPlayerIds.Count != 2)
                throw new Exception($"Expected 2 editing players, got {dispatcher.ActiveEditingPlayerIds.Count}.");

            activeSet.Remove(1);
            activeSet.Remove(2);
            if (dispatcher.IsAnyPlayerEditingDeck)
                throw new Exception("Expected IsAnyPlayerEditingDeck to be false after removing all editing players.");
        }

        private static void Test_MapSelectionBlocksWhenEditing()
        {
            var dispatcher = CreateComponentWithAwake<NetworkActionDispatcher>("Dispatcher_5");
            var mapUI = CreateComponentWithAwake<MapSelectionUI>("MapSelectionUI_5");

            // Mark a player as editing deck
            var activeSetField = typeof(NetworkActionDispatcher).GetField("_activeEditingPlayerIds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var activeSet = (HashSet<ulong>)activeSetField.GetValue(dispatcher);
            activeSet.Add(99);

            // MapSelectionUI.CanSelectNode should detect IsAnyPlayerEditingDeck and refuse selection
            bool canSelect = mapUI.CanSelectNode(out var failureReason);
            if (canSelect)
            {
                throw new Exception("CanSelectNode should return false when any player is editing their deck!");
            }

            if (string.IsNullOrEmpty(failureReason))
            {
                throw new Exception("CanSelectNode should return a meaningful failure reason when blocked.");
            }
        }

        private static void Test_ShopNodeTriggersPackOpener()
        {
            var mapManager = CreateComponentWithAwake<MapManager>("MapManager_6");

            var shopNode = new RoomNode
            {
                id = "shop_node_1",
                layer = 2,
                column = 1,
                roomType = RoomType.Shop
            };

            // Setup mock leader (Fire / Earth) and inventory
            var leader = ScriptableObject.CreateInstance<LeaderCardSO>();
            var pElemField = typeof(LeaderCardSO).GetField("primaryElement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            pElemField?.SetValue(leader, ElementType.Fire);
            var sElemField = typeof(LeaderCardSO).GetField("secondaryElement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            sElemField?.SetValue(leader, ElementType.Earth);

            var startingDeck = new List<CardDataSO>();
            for (int i = 0; i < 20; i++)
            {
                startingDeck.Add(CreateMockCard($"Card_Fire_Start_{i}", ElementType.Fire));
            }
            SelectedDeckHolder.SetLeaderAndDeck(leader, startingDeck);

            var inv = CreateComponentWithAwake<PlayerRunInventory>("RunInventory_6");
            inv.EnsureInitializedWithStartingDeck();
            int startingCount = inv.TotalOwnedCount;

            // Setup UI View system with PackOpeningView
            var canvas = new GameObject("Test_Runner_Canvas_Shop", typeof(Canvas));
            var packObj = new GameObject("Test_Runner_PackOpeningView_Shop", typeof(RectTransform), typeof(CanvasGroup), typeof(PackOpeningView));
            packObj.transform.SetParent(canvas.transform, false);
            var packView = packObj.GetComponent<PackOpeningView>();
            SetPrivate(packView, "viewId", "PackOpeningView");

            // Verify shop node selection routes to pack opener flow with IsShop = true
            bool shopPayloadReceived = false;
            Action<string, object> onShowHandler = (id, payload) =>
            {
                if (id == "PackOpeningView" && payload is PackOpeningPayload pop && pop.IsShop)
                {
                    shopPayloadReceived = true;
                }
            };
            UIEventBus.OnShowViewRequested += onShowHandler;

            try
            {
                mapManager.HandleNodeSelection(shopNode);
                if (!shopPayloadReceived)
                {
                    throw new Exception("Expected HandleNodeSelection on Shop node to request PackOpeningView with IsShop = true!");
                }

                // Show PackOpeningView with shop payload
                var onBeforeShow = typeof(PackOpeningView).GetMethod("OnBeforeShow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                onBeforeShow?.Invoke(packView, new object[] { new PackOpeningPayload { IsShop = true, Title = "CỬA HÀNG THẺ BÀI: MỞ GÓI BÀI!" } });

                // Open pack
                var shopCard1 = CreateMockCard("Shop_Card_Fire_1", ElementType.Fire);
                var shopCard2 = CreateMockCard("Shop_Card_Earth_1", ElementType.Earth);
                var rolledList = new List<CardDataSO> { shopCard1, shopCard2 };
                SetPrivate(packView, "_currentRolledCards", rolledList);

                // Complete opening
                var completeMethod = typeof(PackOpeningView).GetMethod("CompleteOpening", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                completeMethod?.Invoke(packView, null);

                // Verify openAgainButton is NOT active in shop mode
                var openAgainField = typeof(PackOpeningView).GetField("openAgainButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var openAgainBtn = openAgainField?.GetValue(packView) as UnityEngine.UI.Button;
                if (openAgainBtn != null && openAgainBtn.gameObject.activeSelf)
                {
                    throw new Exception("openAgainButton MUST be inactive in shop mode!");
                }

                // Verify shop cards are added to PlayerRunInventory
                if (inv.TotalOwnedCount != startingCount + 2)
                {
                    throw new Exception($"Expected PlayerRunInventory to have {startingCount + 2} cards after shop pack, got {inv.TotalOwnedCount}");
                }
                if (inv.GetOwnedCount(shopCard1) != 1 || inv.GetOwnedCount(shopCard2) != 1)
                {
                    throw new Exception("Expected shop cards to be owned in PlayerRunInventory!");
                }
            }
            finally
            {
                UIEventBus.OnShowViewRequested -= onShowHandler;
            }
        }

        private static void Test_NodeSelectionViewAliasAndRegistration()
        {
            var uiMgr = CreateComponentWithAwake<UIViewManager>("UIViewManager_7");
            var mapUI = CreateComponentWithAwake<MapSelectionUI>("MapSelectionUI_7");

            // Verify view registration and aliases
            uiMgr.RegisterView(mapUI);

            string norm = uiMgr.NormalizeViewId("NodeSelectionView");
            if (norm != "MapSelectionView" && norm != "NodeSelectionView")
            {
                throw new Exception($"Expected normalized id to be MapSelectionView or NodeSelectionView, got '{norm}'.");
            }

            // Verify mapUI is configured as a Screen UIView with viewId
            if (mapUI.ViewId != "MapSelectionView")
            {
                throw new Exception($"Expected MapSelectionUI ViewId to be 'MapSelectionView', got '{mapUI.ViewId}'.");
            }

            if (mapUI.Layer != UILayer.Screen)
            {
                throw new Exception($"Expected MapSelectionUI Layer to be UILayer.Screen, got {mapUI.Layer}.");
            }
        }

        private static void Test_EnemiesDefeatedFlowTriggersRewardPackEvenWhenMapInactive()
        {
            SetStaticPrivate(typeof(MapSelectionUI), "_instance", null);
            SetStaticPrivate(typeof(CombatViewSystemBootstrapper), "_instance", null);

            var bootstrapper = CreateComponentWithAwake<CombatViewSystemBootstrapper>("Bootstrapper_8");
            var mapUI = CreateComponentWithAwake<MapSelectionUI>("MapSelectionUI_8");

            // Deactivate MapSelectionUI as occurs during active combat
            mapUI.gameObject.SetActive(false);

            if (mapUI.gameObject.activeSelf)
            {
                throw new Exception("MapSelectionUI should be inactive to simulate combat state.");
            }

            // Calling HandleAllEnemiesDefeated on the inactive mapUI must NOT throw "Coroutine couldn't be started"
            mapUI.HandleAllEnemiesDefeated();

            // Calling TriggerRewardPackFlow on bootstrapper must execute cleanly
            bootstrapper.TriggerRewardPackFlow();
        }

        private static void Test_PackOpeningViewNavigationButtons()
        {
            var canvas = new GameObject("Test_Runner_Canvas_9", typeof(Canvas));

            var mgrObj = new GameObject("Test_Runner_[UI_View_Manager]_9", typeof(RectTransform), typeof(UIViewManager));
            mgrObj.transform.SetParent(canvas.transform, false);
            var uiMgr = mgrObj.GetComponent<UIViewManager>();

            var screenLayer = new GameObject("ScreenLayer", typeof(RectTransform)).GetComponent<RectTransform>();
            screenLayer.SetParent(mgrObj.transform, false);
            var mgrSo = new SerializedObject(uiMgr);
            mgrSo.FindProperty("screenLayer").objectReferenceValue = screenLayer;
            mgrSo.ApplyModifiedProperties();

            var packObj = new GameObject("Test_Runner_PackOpeningView_9", typeof(RectTransform), typeof(CanvasGroup), typeof(Game.Presentation.UI.ViewSystem.Views.PackOpeningView));
            packObj.transform.SetParent(screenLayer, false);
            var packView = packObj.GetComponent<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>();
            SetPrivate(packView, "viewId", "PackOpeningView");

            var deckObj = new GameObject("Test_Runner_DeckBuilderView_9", typeof(RectTransform), typeof(CanvasGroup), typeof(Game.Presentation.UI.ViewSystem.Views.DeckBuilderView));
            deckObj.transform.SetParent(screenLayer, false);
            var deckView = deckObj.GetComponent<Game.Presentation.UI.ViewSystem.Views.DeckBuilderView>();
            SetPrivate(deckView, "viewId", "DeckBuilderView");

            var mapObj = new GameObject("Test_Runner_MapSelectionUI_9", typeof(RectTransform), typeof(CanvasGroup), typeof(MapSelectionUI));
            mapObj.transform.SetParent(screenLayer, false);
            var mapUI = mapObj.GetComponent<MapSelectionUI>();
            SetPrivate(mapUI, "viewId", "MapSelectionView");

            uiMgr.RegisterView(packView);
            uiMgr.RegisterView(deckView);
            uiMgr.RegisterView(mapUI);

            // 1. Show PackOpeningView
            uiMgr.ShowView("PackOpeningView");
            if (uiMgr.CurrentScreenId != "PackOpeningView")
            {
                throw new Exception($"Expected CurrentScreenId to be PackOpeningView, got {uiMgr.CurrentScreenId}");
            }

            // Verify that Edit Deck and Continue buttons are INACTIVE before pack has been opened
            var editBtnField = typeof(PackOpeningView).GetField("editDeckButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var editBtn = editBtnField?.GetValue(packView) as UnityEngine.UI.Button;
            var contBtnField = typeof(PackOpeningView).GetField("continueButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var contBtn = contBtnField?.GetValue(packView) as UnityEngine.UI.Button;

            if (editBtn != null && editBtn.gameObject.activeSelf)
            {
                throw new Exception("editDeckButton should NOT be visible before the pack is opened!");
            }
            if (contBtn != null && contBtn.gameObject.activeSelf)
            {
                throw new Exception("continueButton should NOT be visible before the pack is opened!");
            }

            // Simulate completing the pack opening
            var completeMethod = typeof(PackOpeningView).GetMethod("CompleteOpening", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            completeMethod?.Invoke(packView, null);

            if (editBtn != null && !editBtn.gameObject.activeSelf)
            {
                throw new Exception("editDeckButton should be visible after the pack is opened!");
            }
            if (contBtn != null && !contBtn.gameObject.activeSelf)
            {
                throw new Exception("continueButton should be visible after the pack is opened!");
            }

            // 2. Click Edit Deck button -> Must navigate to DeckBuilderView
            packView.HandleEditDeckClicked();
            if (uiMgr.CurrentScreenId != "DeckBuilderView")
            {
                throw new Exception($"Expected navigation to DeckBuilderView, got {uiMgr.CurrentScreenId}");
            }

            // 3. Return to PackOpeningView and click Map button -> Must navigate to MapSelectionView
            uiMgr.ShowView("PackOpeningView");
            packView.HandleContinueClicked();
            if (uiMgr.CurrentScreenId != "MapSelectionView")
            {
                throw new Exception($"Expected navigation to MapSelectionView, got {uiMgr.CurrentScreenId}");
            }
            if (packView.gameObject.activeSelf)
            {
                throw new Exception("Expected PackOpeningView to be inactive after navigating to MapSelectionView!");
            }

            // 4. Hide MapSelectionView -> uiMgr.CurrentScreenId must be cleared to null, HasActiveScreen false
            uiMgr.HideView("MapSelectionView");
            if (uiMgr.CurrentScreenId != null)
            {
                throw new Exception($"Expected CurrentScreenId to be null after HideView, got {uiMgr.CurrentScreenId}");
            }
            if (uiMgr.HasActiveScreen)
            {
                throw new Exception("Expected HasActiveScreen to be false after hiding all screens.");
            }
        }

        private static void Test_DeckBuilderSyncWithRunInventoryAndOpenedPacks()
        {
            // 1. Setup Inventory
            var invObj = new GameObject("Test_Runner_Inventory_10");
            var inv = invObj.AddComponent<PlayerRunInventory>();

            // Mock Leader (Fire / Earth)
            var leader = ScriptableObject.CreateInstance<LeaderCardSO>();
            var pElemField = typeof(LeaderCardSO).GetField("primaryElement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            pElemField?.SetValue(leader, ElementType.Fire);
            var sElemField = typeof(LeaderCardSO).GetField("secondaryElement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            sElemField?.SetValue(leader, ElementType.Earth);

            // Starting deck: 20 cards (including 2x "Card_Fire_0")
            var startingDeck = new List<CardDataSO>();
            var fireCard0 = CreateMockCard("Card_Fire_0", ElementType.Fire);
            startingDeck.Add(fireCard0);
            startingDeck.Add(fireCard0); // 2 copies

            for (int i = 1; i <= 18; i++)
            {
                startingDeck.Add(CreateMockCard($"Card_Fire_{i}", ElementType.Fire));
            }

            SelectedDeckHolder.SetLeaderAndDeck(leader, startingDeck);
            inv.EnsureDeckCardsOwned(startingDeck);

            if (inv.GetOwnedCount(fireCard0) != 2)
            {
                throw new Exception($"Expected 2 owned copies of Card_Fire_0, got {inv.GetOwnedCount(fireCard0)}");
            }

            // 2. Open a pack: rolls a 3rd Card_Fire_0 and a new Card_Earth_New
            var earthNewCard = CreateMockCard("Card_Earth_New", ElementType.Earth);
            inv.AddCards(new CardDataSO[] { fireCard0, earthNewCard });

            if (inv.GetOwnedCount(fireCard0) != 3)
            {
                throw new Exception($"Expected 3 owned copies of Card_Fire_0 after pack, got {inv.GetOwnedCount(fireCard0)}");
            }
            if (inv.GetOwnedCount(earthNewCard) != 1)
            {
                throw new Exception($"Expected 1 owned copy of Card_Earth_New after pack, got {inv.GetOwnedCount(earthNewCard)}");
            }

            // 3. Open DeckBuilderView -> Must sync with player's active deck and inventory
            var canvas = new GameObject("Test_Runner_Canvas_10", typeof(Canvas));
            var viewObj = new GameObject("Test_Runner_DeckBuilderView_10", typeof(RectTransform), typeof(CanvasGroup), typeof(Game.Presentation.UI.ViewSystem.Views.DeckBuilderView));
            viewObj.transform.SetParent(canvas.transform, false);
            var deckView = viewObj.GetComponent<Game.Presentation.UI.ViewSystem.Views.DeckBuilderView>();

            // Trigger OnBeforeShow on DeckBuilderView (which auto-wires controller and syncs active deck)
            var onBeforeShowMethod = typeof(Game.Presentation.UI.ViewSystem.Views.DeckBuilderView).GetMethod("OnBeforeShow", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            onBeforeShowMethod?.Invoke(deckView, new object[] { null });

            var ctrl = deckView.Controller;
            if (ctrl == null)
            {
                throw new Exception("Expected DeckBuilderView to auto-wire DeckBuilderController when unassigned.");
            }

            if (ctrl.CanChangeLeader)
            {
                throw new Exception("Expected CanChangeLeader to be false during run mode in DeckBuilderView.");
            }

            var model = ctrl.Model;
            if (model.Leader != leader)
            {
                throw new Exception($"Expected model leader to match {leader.LeaderName}, got {model.Leader?.LeaderName}");
            }
            if (model.CardCount != 20)
            {
                throw new Exception($"Expected model to have 20 cards synced from active deck, got {model.CardCount}");
            }

            if (deckView.ReturnToMapButton != null && !deckView.ReturnToMapButton.interactable)
            {
                throw new Exception("Expected ReturnToMapButton to be interactable when deck has 20 cards.");
            }

            // Verify owned limits in model:
            // Deck is currently at 20 cards. Remove 1 card to make room for testing adding fireCard0's 3rd copy
            model.RemoveCard(startingDeck[2]); // Now 19 cards

            // fireCard0 currently has 2 copies in deck, and player owns 3. Can add 1 more:
            if (!model.CanAddCard(fireCard0, out string fireCanAddFail))
            {
                throw new Exception($"Expected to be able to add 3rd copy of Card_Fire_0 since player owns 3: {fireCanAddFail}");
            }
            model.AddCard(fireCard0, out _); // Now 3 in deck (deck count = 20)

            // Now 3 in deck = MaxCopiesPerCard (3). Adding a 4th must fail!
            if (model.CanAddCard(fireCard0, out _))
            {
                throw new Exception("Expected adding 4th copy to fail, but it succeeded!");
            }

            // Remove 1 card to bring count down to 19 so we can test adding earthNewCard
            model.RemoveCard(startingDeck[3]); // Now 19 cards

            // earthNewCard: player owns 1 copy. It's not in deck yet. Add it (now 20 cards):
            if (!model.AddCard(earthNewCard, out string addEarthFail))
            {
                throw new Exception($"Failed to add opened pack card to deck: {addEarthFail}");
            }

            // Now player has 1 copy of earthNewCard in deck and owns 1 copy. Adding a 2nd copy must FAIL!
            if (model.CanAddCard(earthNewCard, out _))
            {
                throw new Exception("Expected adding 2nd copy of Card_Earth_New to fail because player only owns 1 copy!");
            }

            // 4. Save and return to map -> SelectedDeckHolder must contain the updated deck with earthNewCard
            deckView.HandleReturnToMapClicked();

            var savedDeck = SelectedDeckHolder.GetSelectedCards();
            if (savedDeck.Count != 20)
            {
                throw new Exception($"Expected saved deck size to be 20, got {savedDeck.Count}");
            }

            bool containsEarthNew = savedDeck.Exists(c => c != null && c.CardId == "Card_Earth_New");
            if (!containsEarthNew)
            {
                throw new Exception("Expected saved deck to contain newly added pack card 'Card_Earth_New'!");
            }
        }

        private static void Test_ChosenLeaderLoadsMatchingStarterDeck()
        {
            // Reset state
            SelectedDeckHolder.SetLeaderAndDeck(null, null);
            PlayerPrefs.DeleteKey("PlayerSelectedDeck_CardIds");
            PlayerPrefs.DeleteKey("PlayerSelectedDeck_LeaderId");
            PlayerPrefs.DeleteKey("Lobby_SelectedLeaderIndex");

            // 1. Test Leader 1 (Ignis)
            PlayerPrefs.SetInt("Lobby_SelectedLeaderIndex", 1);
            PlayerPrefs.SetString("PlayerSelectedDeck_LeaderId", "Ignis");
            PlayerPrefs.Save();

            var deckObj = new GameObject("Test_Runner_CombatDeck_Ignis", typeof(Game.Gameplay.Combat.PlayerDeckController));
            var deckCtrl = deckObj.GetComponent<Game.Gameplay.Combat.PlayerDeckController>();

            var resolvedCards = deckCtrl.ResolveDeckCards();
            if (resolvedCards == null || resolvedCards.Count != 20)
            {
                throw new Exception($"Expected 20 cards resolved for Ignis starter deck, got {resolvedCards?.Count ?? 0}");
            }

            if (SelectedDeckHolder.SelectedLeader == null || SelectedDeckHolder.SelectedLeader.LeaderName.IndexOf("Ignis", StringComparison.OrdinalIgnoreCase) < 0)
            {
                throw new Exception($"Expected SelectedLeader to be Ignis, got '{SelectedDeckHolder.SelectedLeader?.LeaderName}'");
            }

            // Verify PlayerRunInventory initializes with this exact starter deck
            var invObj = new GameObject("Test_Runner_Inventory_Ignis", typeof(PlayerRunInventory));
            var inv = invObj.GetComponent<PlayerRunInventory>();
            inv.EnsureInitializedWithStartingDeck();

            if (inv.TotalOwnedCount != 20)
            {
                throw new Exception($"Expected PlayerRunInventory to initialize with 20 cards for Ignis, got {inv.TotalOwnedCount}");
            }

            // 2. Test Leader 0 (Valeria)
            SelectedDeckHolder.SetLeaderAndDeck(null, null);
            PlayerPrefs.DeleteKey("PlayerSelectedDeck_CardIds");
            PlayerPrefs.SetInt("Lobby_SelectedLeaderIndex", 0);
            PlayerPrefs.SetString("PlayerSelectedDeck_LeaderId", "Valeria");
            PlayerPrefs.Save();

            var valeriaCards = deckCtrl.ResolveDeckCards();
            if (valeriaCards == null || valeriaCards.Count != 20)
            {
                throw new Exception($"Expected 20 cards resolved for Valeria starter deck, got {valeriaCards?.Count ?? 0}");
            }

            if (SelectedDeckHolder.SelectedLeader == null || SelectedDeckHolder.SelectedLeader.LeaderName.IndexOf("Valeria", StringComparison.OrdinalIgnoreCase) < 0)
            {
                throw new Exception($"Expected SelectedLeader to be Valeria, got '{SelectedDeckHolder.SelectedLeader?.LeaderName}'");
            }

            // 3. Test all 4 prebuilt decks exist and have 20 cards each
            for (int i = 0; i < 4; i++)
            {
                var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(i);
                if (prebuilt == null)
                {
                    throw new Exception($"Prebuilt deck at index {i} is null!");
                }
                if (prebuilt.Cards == null || prebuilt.Cards.Count != 20)
                {
                    throw new Exception($"Prebuilt deck '{prebuilt.DeckName}' (index {i}) must contain 20 cards, got {prebuilt.Cards?.Count ?? 0}");
                }
                if (prebuilt.LeaderCard == null)
                {
                    throw new Exception($"Prebuilt deck '{prebuilt.DeckName}' (index {i}) missing LeaderCard!");
                }
            }
        }

        private static void Test_PackOpeningSessionNewAndMoreCopiesTracking_OnlyLatestSession()
        {
            var inventory = CreateComponentWithAwake<PlayerRunInventory>("RunInventory_AcquisitionTest");

            var cardA = CreateMockCard("card_a", ElementType.Fire);
            var cardB = CreateMockCard("card_b", ElementType.Water);
            var cardC = CreateMockCard("card_c", ElementType.Air);
            var cardD = CreateMockCard("card_d", ElementType.Earth);
            var cardE = CreateMockCard("card_e", ElementType.Light);

            // Starting deck has 1 copy of cardA
            inventory.InitializeWithDeck(new List<CardDataSO> { cardA });

            if (inventory.LastPackSession != null)
                throw new Exception("LastPackSession should be null before opening any pack.");

            // 1. Pack 1 rolls: cardA, cardB, cardB, cardC, cardD
            var pack1 = new List<CardDataSO> { cardA, cardB, cardB, cardC, cardD };
            var session1 = inventory.CreatePackOpeningSession(pack1);

            // Verify session 1 slot statuses
            if (session1.SlotStatuses[0] != CardPackAcquisitionStatus.MoreCopies)
                throw new Exception($"Slot 0 (cardA) should be MoreCopies, got {session1.SlotStatuses[0]}");
            if (session1.SlotStatuses[1] != CardPackAcquisitionStatus.New)
                throw new Exception($"Slot 1 (first cardB) should be New, got {session1.SlotStatuses[1]}");
            if (session1.SlotStatuses[2] != CardPackAcquisitionStatus.MoreCopies)
                throw new Exception($"Slot 2 (second cardB) should be MoreCopies, got {session1.SlotStatuses[2]}");
            if (session1.SlotStatuses[3] != CardPackAcquisitionStatus.New)
                throw new Exception($"Slot 3 (cardC) should be New, got {session1.SlotStatuses[3]}");
            if (session1.SlotStatuses[4] != CardPackAcquisitionStatus.New)
                throw new Exception($"Slot 4 (cardD) should be New, got {session1.SlotStatuses[4]}");

            // Commit session 1
            inventory.CommitPackOpeningSession(session1, pack1);

            // Verify LastPackSession after commit
            if (inventory.GetLastSessionCardStatus(cardA) != CardPackAcquisitionStatus.MoreCopies)
                throw new Exception("cardA should be MoreCopies in session 1");
            if (inventory.GetLastSessionCardStatus(cardB) != CardPackAcquisitionStatus.New)
                throw new Exception("cardB should be New in session 1");
            if (inventory.GetLastSessionCopiesGained(cardB) != 2)
                throw new Exception($"cardB should have 2 copies gained in session 1, got {inventory.GetLastSessionCopiesGained(cardB)}");
            if (inventory.GetLastSessionCardStatus(cardC) != CardPackAcquisitionStatus.New)
                throw new Exception("cardC should be New in session 1");

            // 2. Open Pack 2: cardE (only cardE). This is a NEW session!
            var pack2 = new List<CardDataSO> { cardE };
            var session2 = inventory.CreatePackOpeningSession(pack2);
            inventory.CommitPackOpeningSession(session2, pack2);

            // CRUCIAL: Pack 1 cards must NO LONGER be flagged as New or MoreCopies!
            if (inventory.GetLastSessionCardStatus(cardA) != CardPackAcquisitionStatus.None)
                throw new Exception($"cardA from previous session must be None, got {inventory.GetLastSessionCardStatus(cardA)}");
            if (inventory.GetLastSessionCardStatus(cardB) != CardPackAcquisitionStatus.None)
                throw new Exception($"cardB from previous session must be None, got {inventory.GetLastSessionCardStatus(cardB)}");
            if (inventory.GetLastSessionCardStatus(cardC) != CardPackAcquisitionStatus.None)
                throw new Exception($"cardC from previous session must be None, got {inventory.GetLastSessionCardStatus(cardC)}");

            // Only Pack 2 cardE must be flagged!
            if (inventory.GetLastSessionCardStatus(cardE) != CardPackAcquisitionStatus.New)
                throw new Exception($"cardE from last session should be New, got {inventory.GetLastSessionCardStatus(cardE)}");
        }

        private static void Test_DeckBuilderAndPackOpeningBadgesVisual()
        {
            // Test DeckBuilderCardThumbnailUI acquisition badge
            var thumbGo = new GameObject("Test_Thumb", typeof(RectTransform), typeof(DeckBuilderCardThumbnailUI));
            var thumb = thumbGo.GetComponent<DeckBuilderCardThumbnailUI>();
            var card = CreateMockCard("card_badge_test", ElementType.Fire);
            thumb.Setup(card);

            thumb.SetAcquisitionStatus(CardPackAcquisitionStatus.New);
            var badgeTf = thumbGo.transform.Find("Background/AcquisitionBadge") ?? thumbGo.transform.Find("AcquisitionBadge");
            if (badgeTf == null || !badgeTf.gameObject.activeSelf)
                throw new Exception("Thumbnail acquisition badge should be active for New card.");

            var txt = badgeTf.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (txt == null || txt.text != "NEW")
                throw new Exception($"Expected badge text 'NEW', got '{txt?.text}'");

            thumb.SetAcquisitionStatus(CardPackAcquisitionStatus.MoreCopies, 3);
            if (txt.text != "+3")
                throw new Exception($"Expected badge text '+3', got '{txt.text}'");

            thumb.SetAcquisitionStatus(CardPackAcquisitionStatus.MoreCopies, 1);
            if (txt.text != "+1")
                throw new Exception($"Expected badge text '+1', got '{txt.text}'");

            thumb.SetAcquisitionStatus(CardPackAcquisitionStatus.None);
            if (badgeTf.gameObject.activeSelf)
                throw new Exception("Badge should be inactive for None status.");

            // Test PackOpeningCardUI acquisition badge
            var slotGo = new GameObject("Test_Slot", typeof(RectTransform), typeof(PackOpeningCardUI));
            var slot = slotGo.GetComponent<PackOpeningCardUI>();
            slot.Setup(card, 0, Vector3.zero, Vector3.zero, CardPackAcquisitionStatus.New);

            // Before reveal/flip, slot badge should be inactive
            var slotBadgeTf = slotGo.transform.Find("AcquisitionBadge");
            if (slotBadgeTf != null && slotBadgeTf.gameObject.activeSelf)
                throw new Exception("Slot badge should be inactive before flip.");

            slot.RevealImmediate();
            slotBadgeTf = slotGo.transform.Find("AcquisitionBadge");
            if (slotBadgeTf == null || !slotBadgeTf.gameObject.activeSelf)
                throw new Exception("Slot badge should be active after reveal.");

            var slotTxt = slotBadgeTf.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (slotTxt == null || slotTxt.text != "★ NEW")
                throw new Exception($"Expected slot badge text '★ NEW', got '{slotTxt?.text}'");

            slot.SetAcquisitionStatus(CardPackAcquisitionStatus.MoreCopies, 1);
            if (slotTxt.text != "+1")
                throw new Exception($"Expected slot badge text '+1', got '{slotTxt.text}'");

            slot.SetAcquisitionStatus(CardPackAcquisitionStatus.MoreCopies, 2);
            if (slotTxt.text != "+2")
                throw new Exception($"Expected slot badge text '+2', got '{slotTxt.text}'");

            slot.SetAcquisitionStatus(CardPackAcquisitionStatus.None);
            if (slotBadgeTf.gameObject.activeSelf)
                throw new Exception("Slot badge should be inactive for None status.");

            UnityEngine.Object.DestroyImmediate(thumbGo);
            UnityEngine.Object.DestroyImmediate(slotGo);
        }
    }
}
