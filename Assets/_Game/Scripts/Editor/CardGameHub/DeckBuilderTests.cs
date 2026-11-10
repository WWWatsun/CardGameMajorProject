using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.DeckBuilder;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Headless unit tests for the Deck Builder rules:
    /// - Leader must be picked first
    /// - Dual-color leader affinity + Neutral allowance
    /// - Exact element color mapping (Fire=Red, Light=Yellow, Earth=Orange, Water=Blue, Air=Green, Dark=Purple)
    /// - Max 3 copies per card
    /// - 25-card deck completion and SelectedDeckHolder PlayerPrefs roundtrip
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
            RunTest("5. 25-Card Deck Size Limit & Completion", Test_TwentyFiveCardDeckCompletion, ref passed, ref failed);
            RunTest("6. Changing Leader Clears Incompatible Cards", Test_ChangingLeaderClearsDeck, ref passed, ref failed);
            RunTest("7. Element Color Mapping Verification", Test_ElementColors, ref passed, ref failed);
            RunTest("8. SelectedDeckHolder 25-Card Save/Load Roundtrip", Test_SelectedDeckHolder25CardPrefsRoundtrip, ref passed, ref failed);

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

        private static void Test_TwentyFiveCardDeckCompletion()
        {
            var model = new DeckBuilderModel();
            model.SetLeader(CreateMockLeader("ldr_zephyr", ElementType.Air, ElementType.Water));

            // Create 9 distinct Air/Water cards -> up to 27 slots available
            var pool = new List<CardDataSO>();
            for (int i = 0; i < 9; i++)
            {
                var el = (i % 2 == 0) ? ElementType.Air : ElementType.Water;
                pool.Add(CreateMockCard($"c_{i}", el));
            }

            int idx = 0;
            while (model.CardCount < 25)
            {
                var card = pool[idx / 3];
                Assert(model.AddCard(card, out string err), $"Card #{model.CardCount + 1} failed to add: {err}");
                idx++;
            }

            Assert(model.CardCount == 25, "Deck must contain exactly 25 cards.");
            Assert(model.IsDeckFull, "IsDeckFull must be true at 25 cards.");
            Assert(model.IsDeckComplete, "IsDeckComplete must be true at 25 cards with leader.");

            // Try adding 26th card
            var extraCard = pool[8];
            Assert(!model.AddCard(extraCard, out _), "26th card must be rejected when deck is full.");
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
            Assert(air.g > 0.7f && air.r < 0.4f && air.b < 0.5f, "Air must be Green.");
            Assert(dark.r > 0.4f && dark.b > 0.7f && dark.g < 0.4f, "Dark must be Purple.");
        }

        private static void Test_SelectedDeckHolder25CardPrefsRoundtrip()
        {
            var db = AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
            Assert(db != null, "CardDatabase.asset must exist.");
            db.Initialize();
            Assert(db.AllLeaders.Count >= 1, "Database must contain leaders.");

            var leader = db.AllLeaders[0];
            var compatibleCards = db.GetCardsForLeader(leader);
            Assert(compatibleCards.Count >= 9, $"Leader {leader.LeaderName} should have at least 9 compatible cards, got {compatibleCards.Count}.");

            var model = new DeckBuilderModel();
            model.SetLeader(leader);
            for (int i = 0; i < compatibleCards.Count && model.CardCount < 25; i++)
            {
                for (int copy = 0; copy < 3 && model.CardCount < 25; copy++)
                {
                    model.AddCard(compatibleCards[i], out _);
                }
            }

            Assert(model.IsDeckComplete, $"Expected 25-card complete deck, got {model.CardCount}.");

            SelectedDeckHolder.SelectedDeckName = "Test_25_Deck";
            SelectedDeckHolder.SetLeaderAndDeck(model.Leader, model.Cards);
            SelectedDeckHolder.SaveToPrefs();

            // Clear in-memory state and reload from PlayerPrefs
            SelectedDeckHolder.SetLeaderAndDeck(null, null);
            bool loaded = SelectedDeckHolder.LoadFromPrefs(db);
            Assert(loaded, "LoadFromPrefs should succeed for a 25-card deck.");
            Assert(SelectedDeckHolder.SelectedLeader == leader, "Loaded leader must match.");
            Assert(SelectedDeckHolder.SelectedCards.Count == 25, $"Loaded card count must be 25, got {SelectedDeckHolder.SelectedCards.Count}.");
            Assert(SelectedDeckHolder.SelectedDeckName == "Test_25_Deck", "Loaded deck name must match.");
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
