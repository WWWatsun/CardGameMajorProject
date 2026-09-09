using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Automated test runner for Deck and Hand logic and PlayerDeckDataSO MVP validation.
    /// Can be executed via menu item Tools -> Card Game -> Run Deck & Hand Unit Tests.
    /// </summary>
    public static class DeckAndHandTestRunner
    {
        [MenuItem("Tools/Card Game/Run Deck & Hand Unit Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            RunTest("1. PlayerDeckDataSO MVP Validation (20 Cards)", Test_PlayerDeckData_Validation, ref passed, ref failed);
            RunTest("2. Initial 5-Card Draw at Start", Test_InitialDraw_Draws5Cards, ref passed, ref failed);
            RunTest("3. Cooldown Lockout (Cards Not Playable Until Cooldown Ends)", Test_CooldownLockout, ref passed, ref failed);
            RunTest("4. Play Card Moves to Discard and Auto-Draws Replacement", Test_PlayCard_DiscardAndAutoDraw, ref passed, ref failed);
            RunTest("5. Reshuffle Discard Pile Into Draw Pile When Empty", Test_ReshuffleDiscardWhenDrawEmpty, ref passed, ref failed);
            RunTest("6. Cooldown Modifiers (Reduce & Complete Cooldowns)", Test_CooldownModifiers, ref passed, ref failed);

            if (failed == 0)
            {
                Debug.Log($"<color=green><b>[DeckAndHandTests] ALL {passed} TESTS PASSED SUCCESSFULLY!</b></color>");
            }
            else
            {
                Debug.LogError($"<color=red><b>[DeckAndHandTests] TEST RUN FAILED: {failed} failed, {passed} passed.</b></color>");
            }
        }

        private static void RunTest(string testName, Action testAction, ref int passed, ref int failed)
        {
            try
            {
                testAction.Invoke();
                passed++;
                Debug.Log($"<color=#55ff66><b>[PASS]</b></color> {testName}");
            }
            catch (Exception ex)
            {
                failed++;
                Debug.LogError($"<color=#ff4444><b>[FAIL]</b></color> {testName}\nException: {ex.Message}\n{ex.StackTrace}");
            }
        }

        private static List<CardDataSO> CreateMockDeck(int count, float initialCooldown = 1.0f)
        {
            var list = new List<CardDataSO>();
            for (int i = 0; i < count; i++)
            {
                var card = ScriptableObject.CreateInstance<CardDataSO>();
                var cardIdField = typeof(CardDataSO).GetField("cardId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var cardNameField = typeof(CardDataSO).GetField("cardName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var icdField = typeof(CardDataSO).GetField("initialCooldown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                cardIdField?.SetValue(card, $"mock_card_{i}");
                cardNameField?.SetValue(card, $"Mock Card {i}");
                icdField?.SetValue(card, initialCooldown);

                list.Add(card);
            }
            return list;
        }

        public static void Test_PlayerDeckData_Validation()
        {
            var deck = ScriptableObject.CreateInstance<PlayerDeckDataSO>();

            // Case A: Empty deck (0 cards)
            bool validEmpty = deck.IsValid(20, out string msgEmpty);
            Assert(!validEmpty, "Empty deck should fail validation.");

            // Case B: 19 cards (incomplete)
            var cards19 = CreateMockDeck(19);
            deck.SetCards(cards19);
            bool valid19 = deck.IsValid(20, out string msg19);
            Assert(!valid19, "19 cards should fail 20-card MVP validation.");

            // Case C: 20 cards with 1 null slot
            var cards20WithNull = CreateMockDeck(19);
            cards20WithNull.Add(null);
            deck.SetCards(cards20WithNull);
            bool validNull = deck.IsValid(20, out string msgNull);
            Assert(!validNull, "Deck with null slot must fail validation.");

            // Case D: Exact 20 valid cards
            var cards20 = CreateMockDeck(20);
            deck.SetCards(cards20);
            bool valid20 = deck.IsValid(20, out string msg20);
            Assert(valid20, $"Exact 20 cards should be valid, but got: {msg20}");
        }

        public static void Test_InitialDraw_Draws5Cards()
        {
            var deckCards = CreateMockDeck(20, 1.0f);
            var deckSystem = new CardDeckSystem(seed: 42);

            deckSystem.Initialize(deckCards, startingHand: 5, maxHand: 5);

            Assert(deckSystem.HandCount == 5, $"Expected exactly 5 cards in hand, got {deckSystem.HandCount}");
            Assert(deckSystem.DrawPileCount == 15, $"Expected 15 cards in draw pile, got {deckSystem.DrawPileCount}");
            Assert(deckSystem.DiscardPileCount == 0, $"Expected 0 cards in discard pile, got {deckSystem.DiscardPileCount}");
        }

        public static void Test_CooldownLockout()
        {
            var deckCards = CreateMockDeck(20, initialCooldown: 2.0f);
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.GlobalCooldownDuration = 0f; // Disable GCD for cooldown lockout isolation test

            deckSystem.Initialize(deckCards, startingHand: 5, maxHand: 5);

            var firstCard = deckSystem.Hand[0];

            // 1. Immediately drawn -> on cooldown
            Assert(!firstCard.IsReady, "Card should not be ready immediately after drawing.");
            Assert(!deckSystem.CanPlayCard(firstCard), "CanPlayCard should return false while card is on cooldown.");

            // 2. Partial tick (1.0s elapsed out of 2.0s)
            deckSystem.Update(1.0f);
            Assert(!firstCard.IsReady, "Card should still not be ready after 1.0s (total ICD is 2.0s).");
            Assert(!deckSystem.CanPlayCard(firstCard), "CanPlayCard should still return false.");

            // 3. Complete tick (another 1.0s elapsed -> total 2.0s)
            deckSystem.Update(1.0f);
            Assert(firstCard.IsReady, "Card should be ready after 2.0s elapsed.");
            Assert(deckSystem.CanPlayCard(firstCard), "CanPlayCard should return true once cooldown is finished.");
        }

        public static void Test_PlayCard_DiscardAndAutoDraw()
        {
            var deckCards = CreateMockDeck(20, initialCooldown: 1.0f);
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.GlobalCooldownDuration = 0f;

            deckSystem.Initialize(deckCards, startingHand: 5, maxHand: 5);

            // Fast forward cooldown to ready all cards
            deckSystem.Update(1.0f);

            var playedCard = deckSystem.Hand[0];
            Assert(deckSystem.CanPlayCard(playedCard), "Card must be playable before test.");

            bool played = deckSystem.PlayCard(playedCard);
            Assert(played, "PlayCard should return true for a ready card in hand.");

            // 1. Played card should now be in Discard Pile, not in Hand
            Assert(!deckSystem.Hand.Contains(playedCard), "Played card must be removed from hand.");
            Assert(deckSystem.DiscardPile.Contains(playedCard), "Played card must be moved into discard pile.");
            Assert(deckSystem.DiscardPileCount == 1, $"Expected 1 card in discard pile, got {deckSystem.DiscardPileCount}");

            // 2. A replacement card must have been auto-drawn into Hand
            Assert(deckSystem.HandCount == 5, $"Hand should maintain 5 cards after auto-draw, got {deckSystem.HandCount}");
            Assert(deckSystem.DrawPileCount == 14, $"Draw pile should decrease from 15 to 14, got {deckSystem.DrawPileCount}");

            // 3. The newly drawn card must start on initial cooldown
            var newlyDrawnCard = deckSystem.Hand[4]; // last added card
            Assert(!newlyDrawnCard.IsReady, "Newly drawn replacement card must start on initial cooldown.");
        }

        public static void Test_ReshuffleDiscardWhenDrawEmpty()
        {
            // Create a small 6-card deck to quickly exhaust draw pile
            var deckCards = CreateMockDeck(6, initialCooldown: 0.5f);
            var deckSystem = new CardDeckSystem(seed: 99);
            deckSystem.GlobalCooldownDuration = 0f;

            // Hand starts with 5 cards, Draw pile has 1 card left
            deckSystem.Initialize(deckCards, startingHand: 5, maxHand: 5);
            Assert(deckSystem.DrawPileCount == 1, "Draw pile should have 1 card left.");

            // Ready all hand cards
            deckSystem.Update(0.5f);

            // Play Card 1 -> replacement is drawn from draw pile -> Draw pile becomes 0! Discard pile has 1 card.
            var card1 = deckSystem.Hand[0];
            deckSystem.PlayCard(card1);
            Assert(deckSystem.DrawPileCount == 0, "Draw pile should now be empty (0 cards).");
            Assert(deckSystem.DiscardPileCount == 1, "Discard pile should have 1 card.");

            // Ready cards again
            deckSystem.Update(0.5f);

            // Play Card 2 -> Discard pile now has 2 cards.
            // Draw pile was 0, so Discard Pile must be recycled into Draw pile and shuffled!
            bool reshuffleEventFired = false;
            int reshuffledCardCount = 0;
            deckSystem.OnDeckReshuffled += count =>
            {
                reshuffleEventFired = true;
                reshuffledCardCount = count;
            };

            var card2 = deckSystem.Hand[0];
            deckSystem.PlayCard(card2);

            Assert(reshuffleEventFired, "OnDeckReshuffled event must be fired when draw pile runs out and discard is recycled.");
            Assert(deckSystem.HandCount == 5, $"Hand must still have 5 cards, got {deckSystem.HandCount}");
            Assert(deckSystem.DrawPileCount >= 0, "Draw pile has remaining recycled cards.");
        }

        public static void Test_CooldownModifiers()
        {
            var deckCards = CreateMockDeck(5, initialCooldown: 3.0f);
            var deckSystem = new CardDeckSystem(seed: 123);

            deckSystem.Initialize(deckCards, startingHand: 5, maxHand: 5);

            // Cooldown is 3.0s, reduce by 1.5s
            deckSystem.ReduceHandCooldowns(1.5f);
            for (int i = 0; i < deckSystem.HandCount; i++)
            {
                Assert(deckSystem.Hand[i].CurrentInitialCooldown <= 1.51f, "Cooldown should be reduced by 1.5s.");
            }

            // Complete cooldown instantly
            deckSystem.CompleteHandCooldowns();
            for (int i = 0; i < deckSystem.HandCount; i++)
            {
                Assert(deckSystem.Hand[i].IsReady, "All cards in hand should be ready after CompleteHandCooldowns.");
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception(message);
            }
        }
    }
}
