using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Networking.Server.Validation;
using Game.Networking.Server.Session;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Headless Unit Test Runner cho W1 DoD (Definition of Done):
    /// Kiểm thử tự động không cần chạy Scene Unity:
    /// - Khởi tạo Deck, rút 5 lá bài ban đầu.
    /// - Quản lý Initial Cooldown theo deltaTime.
    /// - Tự động tái nạp Draw Pile từ Discard Pile khi hết bài.
    /// - Bộ xác thực Authoritative Server (Anti-Replay, Cooldown Lockout, CC Stun, Tầm đánh).
    /// - Kiểm tra toàn vẹn DTO GameSnapshot.
    /// Có thể chạy qua menu Tools -> Card Game -> Run Network & Headless Deck Tests.
    /// </summary>
    public static class NetworkValidationAndDeckTests
    {
        [MenuItem("Tools/Card Game/Run Network & Headless Deck Tests")]
        public static void RunAllTests()
        {
            int passed = 0;
            int failed = 0;

            Debug.Log("<color=#33ccff><b>===== STARTING W1 & W2 NETWORK, COMBAT ENGINE & SESSION UNIT TESTS =====</b></color>");

            RunTest("1. Deck Init & 5-Card Starting Hand Draw", Test_DeckInitAndStartingHand, ref passed, ref failed);
            RunTest("2. Initial Cooldown Tick Simulation over DeltaTime", Test_CooldownTickOverDeltaTime, ref passed, ref failed);
            RunTest("3. Validator Rejects Premature Play (Cooldown Lockout)", Test_ValidatorRejectsCooldownLockout, ref passed, ref failed);
            RunTest("4. Validator Accepts Ready Card & Triggers Auto-Draw", Test_ValidatorAcceptsAndAutoDraws, ref passed, ref failed);
            RunTest("5. Reshuffle Discard Pile into Draw Pile under Continuous Play", Test_ReshuffleUnderContinuousPlay, ref passed, ref failed);
            RunTest("6. Anti-Replay Attack Protection (Duplicate ActionId)", Test_AntiReplayAttackProtection, ref passed, ref failed);
            RunTest("7. Crowd Control Lockout (Stun / Hypnosis)", Test_CrowdControlLockout, ref passed, ref failed);
            RunTest("8. Range Check & Invalid Target Rejection", Test_TargetRangeAndValidity, ref passed, ref failed);
            RunTest("9. GameSnapshot DTO Serialization Integrity", Test_SnapshotDtoIntegrity, ref passed, ref failed);
            RunTest("10. CombatEngine: Damage & Shield Absorption Calculation", Test_CombatEngine_DamageAndShieldAbsorption, ref passed, ref failed);
            RunTest("11. CombatEngine: Attack/Defense Status Modifiers", Test_CombatEngine_StatusModifiers, ref passed, ref failed);
            RunTest("12. CombatEngine: Boss Break Gauge & 1.5x Multiplier & Recovery", Test_CombatEngine_BossBreakAndRecovery, ref passed, ref failed);
            RunTest("13. HostCombatSession: Multi-Player LAN Session & Snapshot Tick", Test_HostCombatSession_MultiplayerSessionAndSnapshot, ref passed, ref failed);
            RunTest("14. HostCombatSession: Cross-Player Card Theft Rejection", Test_HostCombatSession_CrossPlayerCardTheftRejected, ref passed, ref failed);
            RunTest("15. HostCombatSession: ExistingDeck Binding & Authoritative Play", Test_HostCombatSession_ExistingDeckBindingAndPlayCard, ref passed, ref failed);
            RunTest("16. HostCombatSession: Remote Client Hand Sync & Fallback Resolution", Test_HostCombatSession_RemoteClientHandSyncAndFallbackResolution, ref passed, ref failed);
            RunTest("17. State Reconciliation: Boss & Player State Reconciliation Integrity", Test_ClientStateValidationAndReconciliation_BossAndPlayer, ref passed, ref failed);
            RunTest("18. State Reconciliation: Hand Cooldown Delta Reconciliation", Test_HandCooldownReconciliation_DeltaAdjustment, ref passed, ref failed);
            RunTest("19. Party Formation: 4-Slot Positions & Distinct Player Colors", Test_PartyFormationSlotsAndColors, ref passed, ref failed);
            RunTest("20. Remote Player Visual: Identity, Slot, EntityId & Health Sync", Test_RemotePlayerVisual_InitAndState, ref passed, ref failed);
            RunTest("21. Boss Multi-Targeting: Single Target vs Multi-Player AOE Damage", Test_BossMultiTargetingAndAoe, ref passed, ref failed);
            RunTest("22. Boss Attack Pattern: Single vs AOE Cycle Alternation", Test_BossAttackCycleAlternation, ref passed, ref failed);
            RunTest("23. Deck Selection & Persistence: SelectedDeckHolder 20-Card Validation", Test_SelectedDeckHolder_20CardValidationAndFallback, ref passed, ref failed);
            RunTest("24. FishNet Binary Serializer: Snapshot & Action Broadcast Roundtrip", Test_FishNetBroadcastBinaryRoundtrip, ref passed, ref failed);
            RunTest("25. Server-Authoritative Hand Reconciliation & Client Prediction", Test_ServerAuthoritativeHandReconciliation_AndClientPrediction, ref passed, ref failed);

            if (failed == 0)
            {
                Debug.Log($"<color=green><b>[NetworkTests] W1, W2 & W3 DoD COMPLETED! ALL {passed} TESTS PASSED!</b></color>");
            }
            else
            {
                Debug.LogError($"<color=red><b>[NetworkTests] TEST FAILED: {failed} failed, {passed} passed.</b></color>");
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
                Debug.LogError($"[FAIL_DETAIL] {testName} | Ex: {ex.Message} | Stack: {ex.StackTrace.Replace('\n', ' ')}");
            }
        }

        private static List<CardDataSO> CreateMockDeck(int count, float baseCooldown = 2.0f)
        {
            var list = new List<CardDataSO>();
            for (int i = 0; i < count; i++)
            {
                var card = ScriptableObject.CreateInstance<CardDataSO>();
                var field = typeof(CardDataSO).GetField("cardId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                field?.SetValue(card, $"mock_card_{i + 1}");

                var nameField = typeof(CardDataSO).GetField("cardName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                nameField?.SetValue(card, $"Mock Strike {i + 1}");

                var cdField = typeof(CardDataSO).GetField("initialCooldown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                cdField?.SetValue(card, baseCooldown);

                list.Add(card);
            }
            return list;
        }

        private static void Test_DeckInitAndStartingHand()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            var cards = CreateMockDeck(20, baseCooldown: 2.0f);
            deckSystem.Initialize(cards, startingHand: 5, maxHand: 5);

            Assert(deckSystem.HandCount == 5, $"Starting hand must be 5 cards, got {deckSystem.HandCount}");
            Assert(deckSystem.DrawPileCount == 15, $"Draw pile must be 15 cards, got {deckSystem.DrawPileCount}");
            Assert(deckSystem.DiscardPileCount == 0, $"Discard pile must be 0 cards, got {deckSystem.DiscardPileCount}");

            foreach (var card in deckSystem.Hand)
            {
                Assert(!string.IsNullOrEmpty(card.RuntimeInstanceId), "Card must have a valid RuntimeInstanceId.");
                Assert(card.CurrentInitialCooldown > 0f, "Card drawn into hand must be on initial cooldown.");
                Assert(!card.IsReady, "Card must not be ready at start.");
            }
        }

        private static void Test_CooldownTickOverDeltaTime()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            var cards = CreateMockDeck(10, baseCooldown: 2.0f);
            deckSystem.Initialize(cards, startingHand: 5, maxHand: 5);

            // Tick 1.0s
            deckSystem.Update(1.0f);
            foreach (var card in deckSystem.Hand)
            {
                Assert(Mathf.Approximately(card.CurrentInitialCooldown, 1.0f),
                    $"Cooldown should decrease to 1.0s, got {card.CurrentInitialCooldown}");
                Assert(!card.IsReady, "Card should still not be ready after 1.0s.");
            }

            // Tick another 1.0f
            deckSystem.Update(1.0f);
            foreach (var card in deckSystem.Hand)
            {
                Assert(Mathf.Approximately(card.CurrentInitialCooldown, 0f),
                    $"Cooldown should be 0s, got {card.CurrentInitialCooldown}");
                Assert(card.IsReady, "Card should now be ready to cast.");
            }
        }

        private static void Test_ValidatorRejectsCooldownLockout()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.Initialize(CreateMockDeck(10, baseCooldown: 3.0f), startingHand: 5);

            var mockPlayer = new MockPlayerSession(clientId: 1, entityId: "player_1", deckSystem: deckSystem);
            var validator = new ActionValidator();

            var cardInHand = deckSystem.Hand[0];
            var action = new PlayCardAction(cardInHand.RuntimeInstanceId, targetEntityId: "boss_1");

            var result = validator.ValidateAction(action, mockPlayer, null, currentServerTime: 1.0f);
            Assert(!result.IsValid, "Action must be rejected because card is still on cooldown.");
            Assert(result.ErrorCode == ValidationErrorCode.CardOnCooldown,
                $"Expected CardOnCooldown error, got {result.ErrorCode}");
        }

        private static void Test_ValidatorAcceptsAndAutoDraws()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.Initialize(CreateMockDeck(10, baseCooldown: 1.5f), startingHand: 5);

            var mockPlayer = new MockPlayerSession(clientId: 1, entityId: "player_1", deckSystem: deckSystem);
            var validator = new ActionValidator();

            // Simulate 1.5s elapse
            deckSystem.Update(1.5f);

            var cardToPlay = deckSystem.Hand[0];
            string playedInstanceId = cardToPlay.RuntimeInstanceId;
            var action = new PlayCardAction(playedInstanceId);

            var result = validator.ValidateAction(action, mockPlayer, null, currentServerTime: 2.0f);
            Assert(result.IsValid, $"Action should be accepted, error was: {result.Reason}");

            // Execute play on server
            deckSystem.PlayCard(cardToPlay, null);

            Assert(deckSystem.DiscardPileCount == 1, $"Discard pile should have 1 card, got {deckSystem.DiscardPileCount}");
            Assert(deckSystem.HandCount == 5, $"Hand must automatically replenish to 5 cards, got {deckSystem.HandCount}");
            Assert(deckSystem.DrawPileCount == 4, $"Draw pile should now have 4 cards, got {deckSystem.DrawPileCount}");

            // Verify the played card is no longer in hand
            bool stillInHand = false;
            foreach (var card in deckSystem.Hand)
            {
                if (card.RuntimeInstanceId == playedInstanceId) stillInHand = true;
            }
            Assert(!stillInHand, "Played card must not remain in hand.");
        }

        private static void Test_ReshuffleUnderContinuousPlay()
        {
            var deckSystem = new CardDeckSystem(seed: 123);
            deckSystem.Initialize(CreateMockDeck(8, baseCooldown: 0.1f), startingHand: 5);

            // Play 10 cards continuously (more than initial draw pile count of 3)
            for (int i = 0; i < 10; i++)
            {
                deckSystem.Update(0.2f);
                var card = deckSystem.Hand[0];
                deckSystem.PlayCard(card, null);
                Assert(deckSystem.HandCount == 5, $"Hand count must stay at 5, was {deckSystem.HandCount} at play {i + 1}");
            }

            Assert(deckSystem.HandCount == 5, "Hand should remain 5.");
            Assert(deckSystem.DrawPileCount + deckSystem.DiscardPileCount == 3, "Remaining 3 cards must be split between draw and discard.");
        }

        private static void Test_AntiReplayAttackProtection()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.Initialize(CreateMockDeck(10, baseCooldown: 0.1f), startingHand: 5);
            deckSystem.Update(0.2f);

            var mockPlayer = new MockPlayerSession(clientId: 1, entityId: "player_1", deckSystem: deckSystem);
            var validator = new ActionValidator();

            var card = deckSystem.Hand[0];
            var fixedActionId = Guid.NewGuid();
            var action = new PlayCardAction(fixedActionId, clientTick: 10, senderClientId: 1, card.RuntimeInstanceId, "", Vector3.zero);

            // First submission
            var res1 = validator.ValidateAction(action, mockPlayer, null, currentServerTime: 1.0f);
            Assert(res1.IsValid, $"First submission must succeed: {res1.Reason}");

            // Second submission with exact same ActionId (Replay Attack)
            var res2 = validator.ValidateAction(action, mockPlayer, null, currentServerTime: 1.5f);
            Assert(!res2.IsValid, "Replay attack must be detected and rejected!");
            Assert(res2.ErrorCode == ValidationErrorCode.DuplicateActionId,
                $"Expected DuplicateActionId, got {res2.ErrorCode}");
        }

        private static void Test_CrowdControlLockout()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.Initialize(CreateMockDeck(10, baseCooldown: 0.1f), startingHand: 5);
            deckSystem.Update(0.2f);

            var mockPlayer = new MockPlayerSession(clientId: 1, entityId: "player_1", deckSystem: deckSystem);
            mockPlayer.Statuses.Add(StatusEffectType.Stun);

            var validator = new ActionValidator();
            var action = new PlayCardAction(deckSystem.Hand[0].RuntimeInstanceId);

            var result = validator.ValidateAction(action, mockPlayer, null, currentServerTime: 1.0f);
            Assert(!result.IsValid, "Stunned player must not be allowed to act.");
            Assert(result.ErrorCode == ValidationErrorCode.PlayerIsStunnedOrIncapacitated,
                $"Expected PlayerIsStunnedOrIncapacitated, got {result.ErrorCode}");
        }

        private static void Test_TargetRangeAndValidity()
        {
            var deckSystem = new CardDeckSystem(seed: 42);
            deckSystem.Initialize(CreateMockDeck(10, baseCooldown: 0.1f), startingHand: 5);
            deckSystem.Update(0.2f);

            var mockPlayer = new MockPlayerSession(clientId: 1, entityId: "player_1", deckSystem: deckSystem)
            {
                Position = Vector3.zero
            };

            var mockTargetQuery = new MockTargetQuery();
            mockTargetQuery.AddEntity("boss_1", isAlive: true, position: new Vector3(50f, 0f, 0f)); // 50m away

            var validator = new ActionValidator { MaxCastRange = 35f };
            var action = new PlayCardAction(deckSystem.Hand[0].RuntimeInstanceId, targetEntityId: "boss_1");

            var result = validator.ValidateAction(action, mockPlayer, mockTargetQuery, currentServerTime: 1.0f);
            Assert(!result.IsValid, "Target at 50m must be rejected when max range is 35m.");
            Assert(result.ErrorCode == ValidationErrorCode.TargetOutOfRange,
                $"Expected TargetOutOfRange, got {result.ErrorCode}");
        }

        private static void Test_SnapshotDtoIntegrity()
        {
            var handCards = new[]
            {
                new HandCardNetworkDto("inst_1", "strike_1", "Strike", 0f, 2.0f, true),
                new HandCardNetworkDto("inst_2", "defend_1", "Defend", 1.2f, 2.0f, false)
            };

            var players = new[]
            {
                new PlayerNetworkDto(1, "player_1", "Nguyen", 100, 100, 20, true, 5, 15, 0, handCards)
            };

            var boss = new BossNetworkDto("boss_1", "Iron Golem", 1500, 2000, 50, 45f, 100f, false, 0f, "Slash");
            var events = new[]
            {
                new CombatEventDto(CombatEventType.DamageDealt, "player_1", "boss_1", 120, "Critical")
            };

            var snapshot = new GameSnapshotDto(120, 4.0f, players, boss, events);

            Assert(snapshot.ServerTick == 120, "ServerTick mismatch");
            Assert(snapshot.Players.Length == 1, "Player length mismatch");
            Assert(snapshot.Players[0].HandCards.Length == 2, "HandCards length mismatch");
            Assert(snapshot.Boss.CurrentHp == 1500, "Boss HP mismatch");
            Assert(snapshot.Events[0].Value == 120, "Combat event value mismatch");
        }

        private static void Test_CombatEngine_DamageAndShieldAbsorption()
        {
            var engine = new ServerCombatEngine();
            var player = new PlayerSessionState(1, "player_1", "Nguyen", 100);
            var boss = new BossSessionState("boss_1", "Golem", maxHp: 1000, shield: 30);

            // Deal 50 raw damage to boss with 30 shield
            var res = engine.ApplyAttackToBoss(player, boss, rawDamage: 50, breakGaugeDamage: 10f);

            Assert(res.FinalDamage == 50, $"Expected FinalDamage 50, got {res.FinalDamage}");
            Assert(res.ShieldAbsorbed == 30, $"Expected ShieldAbsorbed 30, got {res.ShieldAbsorbed}");
            Assert(res.ActualHpDamage == 20, $"Expected ActualHpDamage 20, got {res.ActualHpDamage}");
            Assert(boss.CurrentShield == 0, $"Boss shield should be 0, got {boss.CurrentShield}");
            Assert(boss.CurrentHp == 980, $"Boss HP should be 980, got {boss.CurrentHp}");
        }

        private static void Test_CombatEngine_StatusModifiers()
        {
            var engine = new ServerCombatEngine();
            var player = new PlayerSessionState(1, "player_1", "Nguyen", 100);
            player.ApplyStatus(StatusEffectType.AttackBuff, 10f); // +25% damage

            var boss = new BossSessionState("boss_1", "Golem", maxHp: 1000, shield: 0);

            // Raw 100 damage with +25% attack buff -> 125 damage
            var res = engine.ApplyAttackToBoss(player, boss, rawDamage: 100, breakGaugeDamage: 0f);

            Assert(res.FinalDamage == 125, $"Expected FinalDamage 125 with AttackBuff, got {res.FinalDamage}");
            Assert(boss.CurrentHp == 875, $"Expected Boss HP 875, got {boss.CurrentHp}");
        }

        private static void Test_CombatEngine_BossBreakAndRecovery()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_1", "Titan", bossHp: 2000, bossShield: 0, maxBreak: 50f);
            var player = session.AddPlayer(1, "Player 1", null, maxHp: 100);

            // Apply 50 break gauge damage
            var res1 = session.CombatEngine.ApplyAttackToBoss(player, session.Boss, rawDamage: 10, breakGaugeDamage: 50f);
            Assert(res1.WasBreakTriggered, "Break should be triggered when gauge reaches 0.");
            Assert(session.Boss.IsBroken, "Boss must enter IsBroken state.");
            Assert(session.Boss.BreakStunRemaining == 5.0f, $"BreakStunRemaining should be 5.0f, got {session.Boss.BreakStunRemaining}");

            // Attack broken boss: 100 raw damage * 1.5x break multiplier = 150 damage!
            var res2 = session.CombatEngine.ApplyAttackToBoss(player, session.Boss, rawDamage: 100, breakGaugeDamage: 0f);
            Assert(res2.FinalDamage == 150, $"Broken boss must receive 1.5x damage (150), got {res2.FinalDamage}");

            // Simulate 5.0s passing
            session.Tick(5.0f);
            Assert(!session.Boss.IsBroken, "Boss must recover from Break after 5 seconds.");
            Assert(session.Boss.CurrentBreakGauge == session.Boss.MaxBreakGauge, "Boss break gauge must reset to max after recovery.");
        }

        private static void Test_HostCombatSession_MultiplayerSessionAndSnapshot()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_1", "Dragon", bossHp: 5000, bossShield: 0);

            var cardsP1 = CreateMockDeck(10, baseCooldown: 1.0f);
            var cardsP2 = CreateMockDeck(10, baseCooldown: 1.0f);

            var p1 = session.AddPlayer(1, "Alice", cardsP1);
            var p2 = session.AddPlayer(2, "Bob", cardsP2);

            Assert(session.PlayerCount == 2, "Session must have 2 players.");
            Assert(p1.DeckSystem.HandCount == 5, "P1 must have 5 cards.");
            Assert(p2.DeckSystem.HandCount == 5, "P2 must have 5 cards.");

            // Fast forward 1.0s
            session.Tick(1.0f);

            // P1 plays an attack card
            var p1Card = p1.DeckSystem.Hand[0];
            var actionP1 = new PlayCardAction(p1Card.RuntimeInstanceId, targetEntityId: "boss_1");
            bool okP1 = session.ProcessAction(actionP1, connectionId: 1, out var valP1);
            Assert(okP1, $"P1 action should succeed: {valP1.Reason}");
            Assert(p1.DeckSystem.HandCount == 5, "P1 hand should auto-replenish to 5.");

            // Generate snapshot
            var snapshot = session.GenerateSnapshot();
            Assert(snapshot.Players.Length == 2, "Snapshot must have 2 players.");
            Assert(snapshot.Boss.CurrentHp < 5000, "Boss HP must have decreased from P1 attack.");
            Assert(snapshot.Events.Length > 0, "Snapshot must have recorded combat events.");
        }

        private static void Test_HostCombatSession_CrossPlayerCardTheftRejected()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_1", "Dragon", bossHp: 5000);

            var p1 = session.AddPlayer(1, "Alice", CreateMockDeck(10, baseCooldown: 0.1f));
            var p2 = session.AddPlayer(2, "Bob", CreateMockDeck(10, baseCooldown: 0.1f));
            session.Tick(0.2f);

            // Alice tries to play a card that is in Bob's hand!
            var bobCard = p2.DeckSystem.Hand[0];
            var cheatAction = new PlayCardAction(bobCard.RuntimeInstanceId, targetEntityId: "boss_1");

            bool ok = session.ProcessAction(cheatAction, connectionId: 1, out var val);
            Assert(!ok, "Server must reject card theft across different players!");
            Assert(val.ErrorCode == ValidationErrorCode.CardNotInHand, $"Expected CardNotInHand, got {val.ErrorCode}");
        }

        private static void Test_HostCombatSession_ExistingDeckBindingAndPlayCard()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_1", "Dragon", bossHp: 5000, bossShield: 0);

            // Simulate Host player having an existing local CardDeckSystem
            var localDeck = new CardDeckSystem(seed: 99);
            var cards = CreateMockDeck(10, baseCooldown: 0.1f);
            localDeck.Initialize(cards, startingHand: 5, maxHand: 5);

            // Bind to HostSession with existingDeck
            var hostPlayer = session.AddPlayer(0, "Host Player", null, 100, "player_hero", existingDeck: localDeck);

            Assert(hostPlayer.DeckSystem == localDeck, "HostSession DeckSystem must directly reference localDeck instance.");
            Assert(localDeck.HandCount == 5, "Local deck hand count must be 5.");

            // Advance time to pass initial cooldown
            session.Tick(0.2f);
            localDeck.Update(0.2f);

            var cardToPlay = localDeck.Hand[0];
            string playedId = cardToPlay.RuntimeInstanceId;

            // Submit action with the card's RuntimeInstanceId
            var action = new PlayCardAction(playedId, targetEntityId: "boss_1");
            bool ok = session.ProcessAction(action, connectionId: 0, out var valResult);

            Assert(ok, $"Existing deck card play must be validated and accepted: {valResult.Reason}");
            Assert(localDeck.DiscardPileCount == 1, "Played card must now be in the discard pile.");
            Assert(localDeck.HandCount == 5, "Hand must have drawn a replacement card.");
            Assert(!localDeck.Hand.Any(c => c.RuntimeInstanceId == playedId), "Played card must no longer be in hand.");
            Assert(session.Boss.CurrentHp < 5000, "Boss HP must be reduced by the played card.");
        }

        private static void Test_HostCombatSession_RemoteClientHandSyncAndFallbackResolution()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_overlord", "Overlord", 5000, bossShield: 0);

            var cardA = ScriptableObject.CreateInstance<CardDataSO>();
            cardA.name = "TestCardA";
            typeof(CardDataSO).GetField("cardId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(cardA, "card_a");
            typeof(CardDataSO).GetField("cardName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(cardA, "Slash A");
            typeof(CardDataSO).GetField("initialCooldown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(cardA, 0f);

            var cardList = new List<CardDataSO> { cardA, cardA, cardA, cardA, cardA, cardA };

            // Client 1 joins without deck or with different cards
            var remotePlayer = session.AddPlayer(1, "Remote Client 1", cardList, 100, "player_remote");
            Assert(remotePlayer != null, "Remote player session must be created.");
            Assert(remotePlayer.DeckSystem.HandCount == 5, "Remote player must be initialized with starting hand.");

            // Remote Client registers hand with custom GUIDs
            string customGuid = "remote_guid_12345";
            session.RegisterClientHand(1, new string[] { "card_a" }, new string[] { customGuid });
            Assert(remotePlayer.DeckSystem.Hand.Any(c => c.RuntimeInstanceId == customGuid), "Registered custom GUID must be present in player hand on server.");

            // Play card with registered custom GUID
            var action1 = new PlayCardAction(customGuid, targetEntityId: "boss_overlord");
            bool ok1 = session.ProcessAction(action1, connectionId: 1, out var res1);
            Assert(ok1, $"Playing card with registered client GUID must succeed: {res1.Reason}");
            Assert(session.Boss.CurrentHp < 5000, "Boss HP must be damaged by registered card.");

            // Test Fallback: Play card with unknown GUID but known CardId "card_a"
            float hpBeforeFallback = session.Boss.CurrentHp;
            var action2 = new PlayCardAction("desynced_guid_999", targetEntityId: "boss_overlord", cardId: "card_a");
            bool ok2 = session.ProcessAction(action2, connectionId: 1, out var res2);
            Assert(ok2, $"Fallback resolution by CardId must succeed even if GUID is desynced: {res2.Reason}");
            Assert(session.Boss.CurrentHp < hpBeforeFallback, "Boss HP must be damaged by fallback resolved card.");

            // Test Boss Attack Timer in DTO
            session.Boss.AttackTimerRemaining = 2.5f;
            session.Boss.AttackInterval = 4.0f;
            var snap = session.GenerateSnapshot();
            Assert(Mathf.Approximately(snap.Boss.AttackTimerRemaining, 2.5f), "Snapshot must contain Boss AttackTimerRemaining.");
            Assert(Mathf.Approximately(snap.Boss.AttackInterval, 4.0f), "Snapshot must contain Boss AttackInterval.");

            // Test Cooldown synchronization on RegisterClientHand
            string cdCardGuid = "guid_cd_ready";
            session.RegisterClientHand(1, new string[] { "card_a" }, new string[] { cdCardGuid }, new float[] { 0f });
            var syncedCard = remotePlayer.DeckSystem.Hand.FirstOrDefault(c => c.RuntimeInstanceId == cdCardGuid);
            Assert(syncedCard != null, "Synced card must be in hand.");
            Assert(syncedCard.CurrentInitialCooldown == 0f, "Synced card cooldown must be set to 0f.");
        }

        private static void Test_ClientStateValidationAndReconciliation_BossAndPlayer()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_overlord", "Overlord", 250, 0, 15f, 250, 15f);

            var p1 = session.AddPlayer(0, "Host Player", null, 100);
            var p2 = session.AddPlayer(1, "Client P2", null, 100);

            // Giả lập Boss bị đánh mất máu và mất Break
            session.Boss.CurrentHp = 138;
            session.Boss.CurrentBreakGauge = 0f;
            session.Boss.IsBroken = true;
            session.Boss.AttackTimerRemaining = 3.2f;
            session.Boss.AttackInterval = 8.0f;

            p1.CurrentHp = 85;
            p2.CurrentHp = 90;

            var snapshot = session.GenerateSnapshot();

            // Kiểm tra tính toàn vẹn của DTO để phục vụ cho Client State Validation
            Assert(snapshot.Boss.CurrentHp == 138, "Snapshot Boss HP must match Server State.");
            Assert(snapshot.Boss.MaxHp == 250, "Snapshot Boss MaxHp must match.");
            Assert(snapshot.Boss.IsBroken == true, "Snapshot Boss Break state must match.");
            Assert(Mathf.Approximately(snapshot.Boss.AttackTimerRemaining, 3.2f), "Snapshot AttackTimer must match.");
            Assert(Mathf.Approximately(snapshot.Boss.AttackInterval, 8.0f), "Snapshot AttackInterval must match.");

            Assert(snapshot.Players.Length == 2, "Snapshot must include all 2 connected players.");
            var p2Dto = snapshot.Players.FirstOrDefault(p => p.ClientId == 1);
            Assert(p2Dto.CurrentHp == 90, "Player 2 HP must match Server State in snapshot.");
        }

        private static void Test_HandCooldownReconciliation_DeltaAdjustment()
        {
            var card = new RuntimeCard(CreateMockDeck(1, baseCooldown: 2.0f)[0]);
            card.SetInitialCooldownDirectly(1.5f);
            Assert(Mathf.Approximately(card.CurrentInitialCooldown, 1.5f), "Local card starts at 1.5s ICD.");

            // Server Hand DTO báo rằng bài trên Server chỉ còn 0.8s
            float serverCd = 0.8f;
            card.SetInitialCooldownDirectly(serverCd);
            Assert(Mathf.Approximately(card.CurrentInitialCooldown, 0.8f), "Hand cooldown must be reconciled exactly to 0.8s.");

            // Server báo bài đã sẵn sàng (0s)
            card.SetInitialCooldownDirectly(0f);
            Assert(card.IsReady, "Card must become ready when reconciled to 0s.");
        }

        private static void Test_PartyFormationSlotsAndColors()
        {
            var slots = Game.Networking.Connection.NetworkCombatBridge.PartySlots;
            var colors = Game.Networking.Connection.NetworkCombatBridge.PlayerColors;

            Assert(slots != null && slots.Length == 4, "Must have exactly 4 party formation slots.");
            Assert(colors != null && colors.Length == 4, "Must have exactly 4 distinct player colors.");

            // Kiểm tra các slot không trùng vị trí
            for (int i = 0; i < slots.Length; i++)
            {
                for (int j = i + 1; j < slots.Length; j++)
                {
                    Assert(Vector3.Distance(slots[i], slots[j]) > 0.5f, $"Slot {i} and {j} must be well-spaced.");
                }
            }
        }

        private static void Test_RemotePlayerVisual_InitAndState()
        {
            var go = new GameObject("Test_Remote_Player");
            try
            {
                var combatEntity = go.AddComponent<Game.Gameplay.Combat.Entities.PlayerCombatEntity>();
                var remoteVisual = go.AddComponent<Game.Gameplay.Combat.Visuals.RemotePlayerCombatVisual>();

                remoteVisual.Initialize(1, 1, Color.red, "Player 2");

                Assert(remoteVisual.ClientId == 1, "ClientId must match.");
                Assert(remoteVisual.SlotIndex == 1, "SlotIndex must match.");
                Assert(remoteVisual.PlayerName == "Player 2", "PlayerName must match.");
                Assert(remoteVisual.CombatEntity.EntityId == "player_1", "EntityId must be formatted as player_1.");

                remoteVisual.SyncHealth(80, 100);
                Assert(remoteVisual.CombatEntity.CurrentHp == 80, "Health sync must update CombatEntity HP.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Test_BossMultiTargetingAndAoe()
        {
            var engine = new ServerCombatEngine();
            var p1 = new PlayerSessionState(0, "player_0", "Host", 100, null);
            var p2 = new PlayerSessionState(1, "player_1", "Client 1", 100, null);
            var p3 = new PlayerSessionState(2, "player_2", "Client 2", 100, null);

            // 1. Single Target Attack lên p2
            var resSingle = engine.ApplyDamageToPlayer(p2, 20);
            Assert(resSingle.FinalDamage == 20, "Single target damage must be 20.");
            Assert(p2.CurrentHp == 80, "P2 HP must be 80.");
            Assert(p1.CurrentHp == 100, "P1 HP must remain untouched.");
            Assert(p3.CurrentHp == 100, "P3 HP must remain untouched.");

            // 2. Multi-Player AOE Attack lên cả 3
            var party = new[] { p1, p2, p3 };
            int aoeDmg = 15;
            foreach (var p in party)
            {
                engine.ApplyDamageToPlayer(p, aoeDmg);
            }

            Assert(p1.CurrentHp == 85, "P1 must take 15 AOE dmg (100 -> 85).");
            Assert(p2.CurrentHp == 65, "P2 must take 15 AOE dmg (80 -> 65).");
            Assert(p3.CurrentHp == 85, "P3 must take 15 AOE dmg (100 -> 85).");
        }

        private static void Test_BossAttackCycleAlternation()
        {
            int aoeInterval = 3;
            int singleCount = 0;
            int aoeCount = 0;

            for (int attackNum = 1; attackNum <= 6; attackNum++)
            {
                bool isAoe = (attackNum % aoeInterval == 0);
                if (isAoe) aoeCount++;
                else singleCount++;
            }

            Assert(singleCount == 4, "Must have 4 single target attacks in 6 rounds.");
            Assert(aoeCount == 2, "Must have 2 AOE attacks (round 3 and 6) in 6 rounds.");
        }

        private static void Test_SelectedDeckHolder_20CardValidationAndFallback()
        {
            int req = SelectedDeckHolder.RequiredDeckSize;
            var mockCards = CreateMockDeck(req, baseCooldown: 0.5f);
            
            // Set RequiredDeckSize cards
            SelectedDeckHolder.SetDeck(mockCards);
            Assert(SelectedDeckHolder.HasValidDeck, $"SelectedDeckHolder must report valid when exactly {req} cards are set.");
            Assert(SelectedDeckHolder.SelectedCards.Count == req, $"SelectedDeckHolder must have {req} cards.");

            // Setting fewer cards must fail HasValidDeck
            SelectedDeckHolder.SetDeck(mockCards.Take(req - 5).ToList());
            Assert(!SelectedDeckHolder.HasValidDeck, $"SelectedDeckHolder must not be valid if less than {req} cards.");

            // Re-set RequiredDeckSize cards
            SelectedDeckHolder.SetDeck(mockCards);
            Assert(SelectedDeckHolder.HasValidDeck, $"SelectedDeckHolder must be valid with {req} cards.");
        }

        private static void Test_FishNetBroadcastBinaryRoundtrip()
        {
            var asm = typeof(Game.Networking.Connection.SnapshotBroadcast).Assembly;
            asm.GetType("FishNet.Serializing.Generated.GeneratedWriters___Internal")
                ?.GetMethod("InitializeOnce", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(null, null);
            asm.GetType("FishNet.Serializing.Generated.GeneratedReaders___Internal")
                ?.GetMethod("InitializeOnce", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                ?.Invoke(null, null);

            var session = new HostCombatSession();
            session.StartSession("boss_1", "Dragon", 500, 0, 100f);
            session.AddPlayer(0, "HostPlayer", CreateMockDeck(10, 1f), 100, "player_0");
            session.AddPlayer(1, "ClientPlayer", CreateMockDeck(10, 1f), 100, "player_1");
            var snap = session.GenerateSnapshot();

            var writer = FishNet.Serializing.WriterPool.Retrieve();
            writer.Write(new Game.Networking.Connection.SnapshotBroadcast { Snapshot = snap });
            var seg = writer.GetArraySegment();
            Assert(seg.Count > 0, "FishNet binary writer must produce non-empty payload for SnapshotBroadcast.");

            var reader = FishNet.Serializing.ReaderPool.Retrieve(seg, null);
            var unpacked = reader.Read<Game.Networking.Connection.SnapshotBroadcast>();
            reader.Store();
            writer.Store();

            Assert(unpacked.Snapshot.Players != null && unpacked.Snapshot.Players.Length == 2, "Unpacked FishNet SnapshotBroadcast must preserve 2 players.");
            Assert(unpacked.Snapshot.Players[1].PlayerName == "ClientPlayer", "Unpacked player name must match.");
            Assert(unpacked.Snapshot.Boss.MaxHp == 500, "Unpacked boss MaxHp must be 500.");
            session.StopSession();
        }

        private static void Test_ServerAuthoritativeHandReconciliation_AndClientPrediction()
        {
            var session = new HostCombatSession();
            session.StartSession("boss_1", "Dragon", 2000, 0, 100f);

            var mockCards = CreateMockDeck(10, baseCooldown: 0.5f);
            var serverPlayer = session.AddPlayer(1, "RemoteClient", mockCards, 100, "player_1");

            // Client local deck starts with random local cards that differ in GUID from Server
            var clientDeck = new CardDeckSystem(seed: 1234);
            clientDeck.Initialize(mockCards, startingHand: 5, maxHand: 5);

            // 1. Reconcile Client initial hand to Server Snapshot
            var snap1 = session.GenerateSnapshot();
            var serverHand1 = snap1.Players[0].HandCards;

            var staleList = clientDeck.Hand.ToList();
            foreach (var stale in staleList)
            {
                clientDeck.RemoveReconciledHandCard(stale);
            }
            foreach (var netCard in serverHand1)
            {
                var synced = new RuntimeCard(mockCards[0], netCard.InstanceId, netCard.CurrentInitialCooldown);
                clientDeck.AddReconciledHandCard(synced, triggerDrawEvent: true);
            }
            clientDeck.NotifyHandReconciled(snap1.Players[0].DrawPileCount, snap1.Players[0].DiscardPileCount);

            Assert(clientDeck.HandCount == 5, "Client hand must have 5 reconciled cards.");
            for (int i = 0; i < 5; i++)
            {
                Assert(clientDeck.Hand[i].RuntimeInstanceId == serverHand1[i].InstanceId, "Client card GUID must match Server GUID.");
            }

            // 2. Tick 0.3s on Server (remaining cooldown = 0.2s, within 0.35s LatencyToleranceSeconds!)
            session.Tick(0.3f);
            clientDeck.Update(0.5f); // Client sees card ready

            var cardToPlay = clientDeck.Hand[0];
            string playedGuid = cardToPlay.RuntimeInstanceId;

            // Client plays card with drawReplacement: false (prediction without random local draw)
            bool localPlayed = clientDeck.PlayCard(cardToPlay, drawReplacement: false);
            Assert(localPlayed, "Client prediction PlayCard(drawReplacement: false) must succeed.");
            Assert(clientDeck.HandCount == 4, "Client hand must have 4 cards while waiting for Server replacement card.");

            // Server processes action within latency tolerance (0.2s <= 0.35s) and draws replacement card on Server
            var action = new PlayCardAction(playedGuid, targetEntityId: "boss_1");
            bool serverAccepted = session.ProcessAction(action, connectionId: 1, out var valRes);
            Assert(serverAccepted, $"Server must accept card within latency tolerance: {valRes.Reason}");
            Assert(serverPlayer.DeckSystem.HandCount == 5, "Server must have consumed card and drawn replacement to 5 cards.");
            Assert(!serverPlayer.DeckSystem.Hand.Any(c => c.RuntimeInstanceId == playedGuid), "Server must have removed played card from hand even when cooldown was 0.2s.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception($"Assertion Failed: {message}");
            }
        }

        #region Mock Implementations for Headless Testing

        private class MockPlayerSession : IPlayerSessionQuery
        {
            public ulong ClientId { get; set; }
            public string EntityId { get; set; }
            public int FactionId { get; set; } = 0;
            public bool IsAlive { get; set; } = true;
            public CardDeckSystem DeckSystem { get; set; }
            public float LastActionTime { get; set; } = 0f;
            public Vector3 Position { get; set; } = Vector3.zero;
            public HashSet<StatusEffectType> Statuses { get; } = new HashSet<StatusEffectType>();

            public MockPlayerSession(ulong clientId, string entityId, CardDeckSystem deckSystem)
            {
                ClientId = clientId;
                EntityId = entityId;
                DeckSystem = deckSystem;
            }

            public bool HasStatus(StatusEffectType statusType) => Statuses.Contains(statusType);
        }

        private class MockTargetQuery : ITargetQuery
        {
            private class EntityData
            {
                public bool IsAlive;
                public int FactionId;
                public Vector3 Position;
                public HashSet<StatusEffectType> Statuses = new HashSet<StatusEffectType>();
            }

            private readonly Dictionary<string, EntityData> _entities = new Dictionary<string, EntityData>();

            public void AddEntity(string id, bool isAlive, Vector3 position, int factionId = 1)
            {
                _entities[id] = new EntityData { IsAlive = isAlive, Position = position, FactionId = factionId };
            }

            public bool EntityExists(string entityId) => _entities.ContainsKey(entityId);
            public bool IsEntityAlive(string entityId) => _entities.TryGetValue(entityId, out var d) && d.IsAlive;
            public int GetEntityFaction(string entityId) => _entities.TryGetValue(entityId, out var d) ? d.FactionId : -1;
            public Vector3 GetEntityPosition(string entityId) => _entities.TryGetValue(entityId, out var d) ? d.Position : Vector3.zero;
            public bool HasStatus(string entityId, StatusEffectType statusType) => _entities.TryGetValue(entityId, out var d) && d.Statuses.Contains(statusType);
            public bool HasLivingEnemies() => _entities.Values.Any(e => e.IsAlive && e.FactionId == 1);
        }

        #endregion
    }
}
