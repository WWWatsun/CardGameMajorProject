using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.DeckBuilder;
using Game.DeckBuilder.UI;
using Game.Shared;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Headless unit tests for the Deck Builder rules:
    /// - Leader must be picked first
    /// - Dual-color leader affinity + Neutral allowance
    /// - Exact element color mapping (Fire=Red, Light=Yellow, Earth=Orange, Water=Blue, Air=Green, Dark=Purple)
    /// - Max 3 copies per card
    /// - 20-card deck completion and SelectedDeckHolder PlayerPrefs roundtrip
    /// </summary>
    public static class DeckBuilderTests
    {
        [MenuItem("Tools/Card Game/Run Deck Builder Unit Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            Debug.Log("<color=#33ccff><b>===== STARTING DECK BUILDER UNIT TESTS =====</b></color>");

            RunTest("1. Leader Must Be Picked Before Adding Cards", Test_LeaderRequiredFirst, ref passed, ref failed);
            RunTest("2. Dual-Color Leader Element Filtering (+ Neutral)", Test_DualColorFiltering, ref passed, ref failed);
            RunTest("3. CardDatabaseSO.GetCardsByElements Filtering", Test_DatabaseElementQuery, ref passed, ref failed);
            RunTest("4. Max 3 Copies Per Card Enforcement", Test_ThreeCopyLimit, ref passed, ref failed);
            RunTest("5. 20-Card Deck Size Limit & Completion", Test_TwentyCardDeckCompletion, ref passed, ref failed);
            RunTest("6. Changing Leader Clears Incompatible Cards", Test_ChangingLeaderClearsDeck, ref passed, ref failed);
            RunTest("7. Element Color Mapping Verification", Test_ElementColors, ref passed, ref failed);
            RunTest("8. SelectedDeckHolder 20-Card Save/Load Roundtrip", Test_SelectedDeckHolder20CardPrefsRoundtrip, ref passed, ref failed);
            RunTest("9. ScrollRect vs Card Drag Angle Disambiguation", Test_ScrollRectDragDisambiguation, ref passed, ref failed);
            RunTest("10. Drag Controller Validation & Drop Routing", Test_DragControllerDropAndValidation, ref passed, ref failed);
            RunTest("11. Starter & Test Deck Assets Rule Compliance", Test_StarterAndTestDecksCompliance, ref passed, ref failed);
            RunTest("12. Card Drag Sway Tilt & Return To Upright", Test_CardDragSwayTiltAndReturnToUpright, ref passed, ref failed);

            if (failed == 0)
            {
                Debug.Log($"<color=green><b>[DeckBuilderTests] ALL {passed} TESTS PASSED!</b></color>");
            }
            else
            {
                Debug.LogError($"<color=red><b>[DeckBuilderTests] TEST FAILED: {failed} failed, {passed} passed.</b></color>");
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

        private static LeaderCardSO CreateMockLeader(string id, ElementType primary, ElementType secondary)
        {
            var leader = ScriptableObject.CreateInstance<LeaderCardSO>();
            SetPrivate(leader, "leaderId", id);
            SetPrivate(leader, "leaderName", id);
            SetPrivate(leader, "primaryElement", primary);
            SetPrivate(leader, "secondaryElement", secondary);
            return leader;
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

        private static void SetPrivate(object target, string fieldName, object value)
        {
            var f = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            f?.SetValue(target, value);
        }

        private static void Test_LeaderRequiredFirst()
        {
            var model = new DeckBuilderModel();
            var fireCard = CreateMockCard("c_fire", ElementType.Fire);
            var neutralCard = CreateMockCard("c_neutral", ElementType.Neutral);

            Assert(!model.HasLeader, "Model should start without a leader.");
            Assert(!model.AddCard(fireCard, out string reason1), "Adding a card before picking a leader must fail.");
            Assert(!string.IsNullOrEmpty(reason1), "Failure reason must be provided.");
            Assert(!model.AddCard(neutralCard, out _), "Adding even a Neutral card before picking a leader must fail.");
            Assert(model.CardCount == 0, "Deck count must remain 0.");
        }

        private static void Test_DualColorFiltering()
        {
            var model = new DeckBuilderModel();
            var leader = CreateMockLeader("ldr_valeria", ElementType.Earth, ElementType.Light);
            model.SetLeader(leader);

            var earthCard = CreateMockCard("c_earth", ElementType.Earth);
            var lightCard = CreateMockCard("c_light", ElementType.Light);
            var neutralCard = CreateMockCard("c_neutral", ElementType.Neutral);
            var fireCard = CreateMockCard("c_fire", ElementType.Fire);
            var waterCard = CreateMockCard("c_water", ElementType.Water);
            var airCard = CreateMockCard("c_air", ElementType.Air);
            var darkCard = CreateMockCard("c_dark", ElementType.Dark);

            Assert(model.AddCard(earthCard, out _), "Primary element card must be allowed.");
            Assert(model.AddCard(lightCard, out _), "Secondary element card must be allowed.");
            Assert(model.AddCard(neutralCard, out _), "Neutral card must be allowed.");
            Assert(!model.AddCard(fireCard, out _), "Fire card must be rejected for Earth+Light leader.");
            Assert(!model.AddCard(waterCard, out _), "Water card must be rejected for Earth+Light leader.");
            Assert(!model.AddCard(airCard, out _), "Air card must be rejected for Earth+Light leader.");
            Assert(!model.AddCard(darkCard, out _), "Dark card must be rejected for Earth+Light leader.");
            Assert(model.CardCount == 3, $"Deck should have 3 valid cards, got {model.CardCount}.");
        }

        private static void Test_DatabaseElementQuery()
        {
            var db = ScriptableObject.CreateInstance<CardDatabaseSO>();
            var cards = new List<CardDataSO>
            {
                CreateMockCard("c_n", ElementType.Neutral),
                CreateMockCard("c_f", ElementType.Fire),
                CreateMockCard("c_w", ElementType.Water),
                CreateMockCard("c_e", ElementType.Earth),
                CreateMockCard("c_a", ElementType.Air),
                CreateMockCard("c_l", ElementType.Light),
                CreateMockCard("c_d", ElementType.Dark),
            };
            SetPrivate(db, "allCards", cards);

            var result = db.GetCardsByElements(ElementType.Fire, ElementType.Dark);
            Assert(result.Count == 3, $"Expected 3 cards (Neutral, Fire, Dark), got {result.Count}.");
            Assert(result.Exists(c => c.CardId == "c_n"), "Neutral should be included.");
            Assert(result.Exists(c => c.CardId == "c_f"), "Fire should be included.");
            Assert(result.Exists(c => c.CardId == "c_d"), "Dark should be included.");
        }

        private static void Test_ThreeCopyLimit()
        {
            var model = new DeckBuilderModel();
            model.SetLeader(CreateMockLeader("ldr_ignis", ElementType.Fire, ElementType.Dark));
            var fireCard = CreateMockCard("c_ignite", ElementType.Fire);

            Assert(model.AddCard(fireCard, out _), "Copy 1 must succeed.");
            Assert(model.AddCard(fireCard, out _), "Copy 2 must succeed.");
            Assert(model.AddCard(fireCard, out _), "Copy 3 must succeed.");
            Assert(!model.AddCard(fireCard, out string reason), "Copy 4 must be rejected.");
            Assert(reason.Contains("3"), "Failure reason should mention copy limit.");
            Assert(model.GetCopyCount(fireCard) == 3, "Copy count must stay at 3.");

            Assert(model.RemoveCard(fireCard), "Removing 1 copy must succeed.");
            Assert(model.GetCopyCount(fireCard) == 2, "Copy count must drop to 2.");
            Assert(model.AddCard(fireCard, out _), "Re-adding 3rd copy must succeed.");
        }

        private static void Test_TwentyCardDeckCompletion()
        {
            var model = new DeckBuilderModel();
            model.SetLeader(CreateMockLeader("ldr_zephyr", ElementType.Air, ElementType.Water));

            // Create 7 distinct Air/Water cards -> up to 21 slots available
            var pool = new List<CardDataSO>();
            for (int i = 0; i < 7; i++)
            {
                var el = (i % 2 == 0) ? ElementType.Air : ElementType.Water;
                pool.Add(CreateMockCard($"c_{i}", el));
            }

            int idx = 0;
            while (model.CardCount < 20)
            {
                var card = pool[idx / 3];
                Assert(model.AddCard(card, out string err), $"Card #{model.CardCount + 1} failed to add: {err}");
                idx++;
            }

            Assert(model.CardCount == 20, "Deck must contain exactly 20 cards.");
            Assert(model.IsDeckFull, "IsDeckFull must be true at 20 cards.");
            Assert(model.IsDeckComplete, "IsDeckComplete must be true at 20 cards with leader.");

            // Try adding 21st card
            var extraCard = pool[6];
            Assert(!model.AddCard(extraCard, out _), "21st card must be rejected when deck is full.");
        }

        private static void Test_ChangingLeaderClearsDeck()
        {
            var model = new DeckBuilderModel();
            var l1 = CreateMockLeader("l1", ElementType.Fire, ElementType.Dark);
            var l2 = CreateMockLeader("l2", ElementType.Water, ElementType.Air);

            model.SetLeader(l1);
            model.AddCard(CreateMockCard("c_fire", ElementType.Fire), out _);
            Assert(model.CardCount == 1, "Should have 1 card under leader 1.");

            model.SetLeader(l2);
            Assert(model.Leader == l2, "Leader should update to leader 2.");
            Assert(model.CardCount == 0, "Changing leader must clear the previous deck.");
        }

        private static void Test_ElementColors()
        {
            Color fire = CardColorUtility.GetElementColor(ElementType.Fire);
            Color light = CardColorUtility.GetElementColor(ElementType.Light);
            Color earth = CardColorUtility.GetElementColor(ElementType.Earth);
            Color water = CardColorUtility.GetElementColor(ElementType.Water);
            Color air = CardColorUtility.GetElementColor(ElementType.Air);
            Color dark = CardColorUtility.GetElementColor(ElementType.Dark);

            Assert(fire.r > 0.8f && fire.g < 0.35f && fire.b < 0.35f, "Fire must be Red.");
            Assert(light.r > 0.8f && light.g > 0.75f && light.b < 0.35f, "Light must be Yellow.");
            Assert(earth.r > 0.8f && earth.g > 0.35f && earth.g < 0.65f && earth.b < 0.25f, "Earth must be Orange.");
            Assert(water.b > 0.8f && water.r < 0.35f, "Water must be Blue.");
            Assert(air.g > 0.7f && air.r < 0.4f && air.b < 0.7f && air.g > air.b, "Air must be Green.");
            Assert(dark.r > 0.4f && dark.b > 0.7f && dark.g < 0.4f, "Dark must be Purple.");
        }

        private static void Test_SelectedDeckHolder20CardPrefsRoundtrip()
        {
            var db = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
            Assert(db != null, "CardDatabase.asset must exist.");
            db.Initialize();
            Assert(db.AllLeaders.Count >= 1, "Database must contain leaders.");

            var leader = db.AllLeaders[0];
            var compatibleCards = db.GetCardsForLeader(leader);
            Assert(compatibleCards.Count >= 7, $"Leader {leader.LeaderName} should have at least 7 compatible cards, got {compatibleCards.Count}.");

            var model = new DeckBuilderModel();
            model.SetLeader(leader);
            for (int i = 0; i < compatibleCards.Count && model.CardCount < 20; i++)
            {
                for (int copy = 0; copy < 3 && model.CardCount < 20; copy++)
                {
                    model.AddCard(compatibleCards[i], out _);
                }
            }

            Assert(model.IsDeckComplete, $"Expected 20-card complete deck, got {model.CardCount}.");

            SelectedDeckHolder.SelectedDeckName = "Test_20_Deck";
            SelectedDeckHolder.SetLeaderAndDeck(model.Leader, model.Cards);
            SelectedDeckHolder.SaveToPrefs();

            // Clear in-memory state and reload from PlayerPrefs
            SelectedDeckHolder.SetLeaderAndDeck(null, null);
            bool loaded = SelectedDeckHolder.LoadFromPrefs(db);
            Assert(loaded, "LoadFromPrefs should succeed for a 20-card deck.");
            Assert(SelectedDeckHolder.SelectedLeader == leader, "Loaded leader must match.");
            Assert(SelectedDeckHolder.SelectedCards.Count == 20, $"Loaded card count must be 20, got {SelectedDeckHolder.SelectedCards.Count}.");
            Assert(SelectedDeckHolder.SelectedDeckName == "Test_20_Deck", "Loaded deck name must match.");
        }

        private static void Test_ScrollRectDragDisambiguation()
        {
            Assert(
                ScrollRectDragForwarder.ShouldForwardToVerticalScroll(new Vector2(2f, 30f), canScrollVertically: true),
                "Steep upward drag on scrollable list should forward to ScrollRect.");
            Assert(
                ScrollRectDragForwarder.ShouldForwardToVerticalScroll(new Vector2(-3f, -25f), canScrollVertically: true),
                "Steep downward drag on scrollable list should forward to ScrollRect.");
            Assert(
                !ScrollRectDragForwarder.ShouldForwardToVerticalScroll(new Vector2(25f, 8f), canScrollVertically: true),
                "Horizontal drag toward deck should pick up card.");
            Assert(
                !ScrollRectDragForwarder.ShouldForwardToVerticalScroll(new Vector2(20f, 20f), canScrollVertically: true),
                "Diagonal drag should pick up card instead of scrolling.");
            Assert(
                !ScrollRectDragForwarder.ShouldForwardToVerticalScroll(new Vector2(0f, 40f), canScrollVertically: false),
                "Non-scrollable list should always allow card drag.");
        }

        private static void Test_DragControllerDropAndValidation()
        {
            var model = new DeckBuilderModel();
            var fireCard = CreateMockCard("c_fire_drag", ElementType.Fire);
            var waterCard = CreateMockCard("c_water_drag", ElementType.Water);

            Assert(
                DeckBuilderDragController.GetShortAddFailureLabel(fireCard, model) == "PICK LEADER FIRST",
                "Failure label should require leader first.");

            var leader = CreateMockLeader("ldr_drag", ElementType.Fire, ElementType.Light);
            model.SetLeader(leader);

            Assert(
                DeckBuilderDragController.GetShortAddFailureLabel(waterCard, model) == "WRONG COLOR",
                "Wrong element card should report WRONG COLOR.");

            model.AddCard(fireCard, out _);
            model.AddCard(fireCard, out _);
            model.AddCard(fireCard, out _);
            Assert(
                DeckBuilderDragController.GetShortAddFailureLabel(fireCard, model) == "MAX 3/3",
                "Fourth copy should report MAX 3/3.");

            GameObject canvasObj = new GameObject("TestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = canvasObj.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvasObj.GetComponent<RectTransform>().position = Vector3.zero;

                var deckPanelObj = new GameObject("DeckListPanel", typeof(RectTransform), typeof(DeckListPanelUI));
                deckPanelObj.transform.SetParent(canvasObj.transform, false);
                var deckRt = deckPanelObj.GetComponent<RectTransform>();
                deckRt.anchorMin = new Vector2(0.5f, 0.5f);
                deckRt.anchorMax = new Vector2(0.5f, 0.5f);
                deckRt.pivot = new Vector2(0.5f, 0.5f);
                deckRt.position = new Vector3(500f, 500f, 0f);
                deckRt.sizeDelta = new Vector2(200f, 200f);

                var deckPanel = deckPanelObj.GetComponent<DeckListPanelUI>();
                deckPanel.Initialize(model);

                var dragCtrlObj = new GameObject("DragController", typeof(DeckBuilderDragController));
                dragCtrlObj.transform.SetParent(canvasObj.transform, false);
                var dragCtrl = dragCtrlObj.GetComponent<DeckBuilderDragController>();
                dragCtrl.Initialize(model, deckPanel, null, null);

                CardDataSO addedCard = null;
                CardDataSO removedCard = null;
                dragCtrl.OnCardDroppedToAdd += c => addedCard = c;
                dragCtrl.OnCardDroppedToRemove += c => removedCard = c;

                var lightCard = CreateMockCard("c_light_drag", ElementType.Light);
                var insideEvent = new PointerEventData(null) { position = new Vector2(500f, 500f) };
                var outsideEvent = new PointerEventData(null) { position = new Vector2(100f, 100f) };

                // Pool -> inside deck triggers Add
                dragCtrl.BeginDrag(lightCard, DragSourceType.CardPool, outsideEvent);
                Assert(dragCtrl.IsDragging, "Drag should be active after BeginDrag.");
                dragCtrl.EndDrag(insideEvent);
                Assert(!dragCtrl.IsDragging, "Drag should finish after EndDrag.");
                Assert(addedCard == lightCard, "Dropping Pool card inside deck bounds must trigger OnCardDroppedToAdd.");

                // Pool -> outside deck cancels
                addedCard = null;
                dragCtrl.BeginDrag(lightCard, DragSourceType.CardPool, insideEvent);
                dragCtrl.EndDrag(outsideEvent);
                Assert(addedCard == null, "Dropping Pool card outside deck bounds must cancel.");

                // Deck -> outside deck triggers Remove
                dragCtrl.BeginDrag(fireCard, DragSourceType.DeckList, insideEvent);
                dragCtrl.EndDrag(outsideEvent);
                Assert(removedCard == fireCard, "Dropping Deck entry outside deck bounds must trigger OnCardDroppedToRemove.");

                // Deck -> back inside deck cancels
                removedCard = null;
                dragCtrl.BeginDrag(fireCard, DragSourceType.DeckList, insideEvent);
                dragCtrl.EndDrag(insideEvent);
                Assert(removedCard == null, "Dropping Deck entry back inside deck bounds must cancel.");

                // Escape/explicit cancel prevents drop
                dragCtrl.BeginDrag(lightCard, DragSourceType.CardPool, outsideEvent);
                dragCtrl.CancelActiveDrag();
                dragCtrl.EndDrag(insideEvent);
                Assert(addedCard == null, "Cancelled drag must not emit OnCardDroppedToAdd on EndDrag.");

                // Null eventData (e.g. OnDisable mid-drag) must cancel instead of removing
                removedCard = null;
                dragCtrl.BeginDrag(fireCard, DragSourceType.DeckList, insideEvent);
                dragCtrl.EndDrag(null);
                Assert(removedCard == null, "Aborted drag with null PointerEventData must cancel without removing.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasObj);
            }
        }

        private static void Test_StarterAndTestDecksCompliance()
        {
            var db = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
            Assert(db != null, "CardDatabase.asset must exist.");
            db.Initialize();

            var expectedDecks = new (string Path, string ExpectedLeaderId)[]
            {
                ("Assets/_Game/ScriptableObjects/Decks/Deck_Valeria.asset", "leader_valeria"),
                ("Assets/_Game/ScriptableObjects/Decks/Deck_Ignis.asset", "leader_ignis"),
                ("Assets/_Game/ScriptableObjects/Decks/Deck_Lyra.asset", "leader_lyra"),
                ("Assets/_Game/ScriptableObjects/Decks/Deck_Zephyr.asset", "leader_zephyr"),
                ("Assets/_Game/ScriptableObjects/TestPlayerDeck.asset", null)
            };

            foreach (var entry in expectedDecks)
            {
                var deck = AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>(entry.Path);
                Assert(deck != null, $"Deck asset missing at {entry.Path}");
                Assert(deck.LeaderCard != null, $"Deck {deck.name} has no LeaderCard.");
                if (!string.IsNullOrEmpty(entry.ExpectedLeaderId))
                {
                    Assert(deck.LeaderCard.LeaderId == entry.ExpectedLeaderId,
                        $"Deck {deck.name} should have leader '{entry.ExpectedLeaderId}', got '{deck.LeaderCard.LeaderId}'.");
                }
                Assert(deck.IsValid(20, 3, true, out string msg), $"Deck {deck.name} failed validation: {msg}");

                foreach (var card in deck.Cards)
                {
                    Assert(db.TryGetCard(card.CardId, out _), $"Card '{card.CardName}' ({card.CardId}) in {deck.name} is not registered in CardDatabase.");
                }

                var model = new DeckBuilderModel();
                int skipped = model.LoadDeck(deck.LeaderCard, deck.Cards, deck.DeckName);
                Assert(skipped == 0, $"Deck {deck.name} had {skipped} invalid/skipped cards when loaded into DeckBuilderModel.");
                Assert(model.IsDeckComplete, $"Deck {deck.name} is not complete in DeckBuilderModel ({model.CardCount}/20).");
            }
        }

        private static void Test_CardDragSwayTiltAndReturnToUpright()
        {
            var sway = new CardDragSway();
            sway.Begin(Vector2.zero, 0f);

            // Dragging right produces a negative Z tilt
            float posX = 0f;
            float angleRight = 0f;
            for (int i = 0; i < 6; i++)
            {
                posX += 15f;
                angleRight = sway.Step(new Vector2(posX, 0f), 0.016f);
            }
            Assert(angleRight < -1f, $"Dragging right should tilt clockwise (negative Z), got {angleRight}.");

            // Stopping movement springs back toward upright (0 deg)
            float settledAngle = angleRight;
            for (int i = 0; i < 60; i++)
            {
                settledAngle = sway.Step(new Vector2(posX, 0f), 0.016f);
            }
            Assert(Mathf.Abs(settledAngle) < 0.5f, $"Stopping drag should return toward upright, got {settledAngle}.");

            // Dragging left tilts counter-clockwise (positive Z)
            float angleLeft = 0f;
            for (int i = 0; i < 6; i++)
            {
                posX -= 15f;
                angleLeft = sway.Step(new Vector2(posX, 0f), 0.016f);
            }
            Assert(angleLeft > 1f, $"Dragging left should tilt counter-clockwise (positive Z), got {angleLeft}.");

            // Starting from a fanned hand angle (e.g. +18 deg or 342 deg) animates smoothly toward upright
            sway.Begin(new Vector2(100f, 100f), 342f);
            float firstStep = sway.Step(new Vector2(100f, 100f), 0.016f);
            Assert(firstStep < 0f && firstStep > -18.5f, $"Should start near -18 deg and move toward 0, got {firstStep}.");
            for (int i = 0; i < 60; i++)
            {
                firstStep = sway.Step(new Vector2(100f, 100f), 0.016f);
            }
            Assert(Mathf.Abs(firstStep) < 0.5f, $"Stationary drag from fanned angle should settle upright, got {firstStep}.");

            // SyncPosition prevents a velocity spike from a prior drag position
            sway.Reset(0f);
            sway.SyncPosition(new Vector2(800f, 400f));
            float afterSync = sway.Step(new Vector2(800f, 400f), 0.016f);
            Assert(Mathf.Abs(afterSync) < 0.01f, $"SyncPosition should not trigger a tilt spike, got {afterSync}.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"Assertion Failed: {message}");
            }
        }
    }
}
