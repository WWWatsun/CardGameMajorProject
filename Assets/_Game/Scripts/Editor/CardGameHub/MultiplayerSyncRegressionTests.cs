using System;
using System.Collections.Generic;
using System.Reflection;
using FishNet.Serializing;
using Game.Core.Cards;
using Game.Core.Cards.Effects;
using Game.Core.Deck;
using Game.Core.Map;
using Game.Core.Settings;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Gameplay.Combat.Visuals;
using Game.Networking.Connection;
using Game.Networking.Server.Session;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;
using Game.Networking.UI;
using Game.Presentation.UI;
using Game.Presentation.UI.ViewSystem;
using Game.Presentation.UI.ViewSystem.Views;
using Game.Presentation.Visuals;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Editor.CardGameHub
{
    /// <summary>
    /// Automated regression test suite for Client-Server synchronization:
    /// - Client receiving 5-card starting hand from Host snapshot
    /// - Guarding against transient empty server snapshots
    /// - Identical player names across Host and Client views (overhead UI, remote visuals, DTOs)
    /// - ParrelSync clone PlayerPrefs name isolation
    /// - Map close clearing UIViewManager.HasActiveScreen on Clients so CardHandSplineVisual stays visible
    /// - Authoritative custom 20-card deck resolution on Host
    /// - FishNet binary roundtrip for DeckSelectionBroadcast, SyncDeckSelectionsBroadcast, and SnapshotBroadcast
    /// </summary>
    public static class MultiplayerSyncRegressionTests
    {
        [MenuItem("Tools/Card Game/Run Multiplayer Sync Regression Tests")]
        public static void RunAllTests()
        {
            var (passed, failed) = RunAllTestsWithReport();
            if (failed > 0)
            {
                Debug.LogError($"[MultiplayerSyncRegressionTests] FAILED: {failed} failed, {passed} passed.");
            }
            else
            {
                Debug.Log($"<color=#55ff66><b>[MultiplayerSyncRegressionTests] ALL {passed} REGRESSION TESTS PASSED!</b></color>");
            }
        }

        public static (int passed, int failed) RunAllTestsWithReport()
        {
            int passed = 0;
            int failed = 0;

            RunTest("1. Client Receives Initial 5-Card Hand From Snapshot", Test_ClientReceivesInitial5CardHandFromSnapshot, ref passed, ref failed);
            RunTest("2. Empty Uninitialized Snapshot Does Not Wipe Client Hand", Test_EmptyUninitializedSnapshotDoesNotWipeClientHand, ref passed, ref failed);
            RunTest("3. Player Names Identical Across Host & Client Views", Test_PlayerNamesIdenticalAcrossHostAndClientViews, ref passed, ref failed);
            RunTest("4. ParrelSync Clone PlayerPrefs Isolation", Test_ParrelSyncClonePlayerPrefsIsolation, ref passed, ref failed);
            RunTest("5. Client Map Close Clears UIViewManager.HasActiveScreen", Test_ClientMapCloseClearsUIViewManagerHasActiveScreen, ref passed, ref failed);
            RunTest("6. Client Custom Deck Resolves Authoritatively On Host", Test_ClientCustomDeckResolvesAuthoritativelyOnHost, ref passed, ref failed);
            RunTest("7. Broadcast Binary Roundtrip Preserves Names, Cards & Enemies", Test_BroadcastBinaryRoundtripPreservesNamesCardsAndEnemies, ref passed, ref failed);
            RunTest("8. Hidden MapSelectionUI Still Receives Host Reopen Broadcast", Test_HiddenMapSelectionUIStillReceivesHostReopenBroadcast, ref passed, ref failed);
            RunTest("9. Shield Syncs Identically On Local & Remote Visuals", Test_ShieldSyncsIdenticallyOnLocalAndRemoteVisuals, ref passed, ref failed);
            RunTest("10. Client PackOpening Not Covered By Host Map Broadcast", Test_ClientPackOpeningNotCoveredByHostMapBroadcast, ref passed, ref failed);
            RunTest("11. CardPlayed Broadcast Triggers Remote Cast Animation For Shield & Heal", Test_CardPlayedBroadcastTriggersRemoteCastAnimationForShieldAndHeal, ref passed, ref failed);
            RunTest("12. Host Editing Deck Keeps Map Open For Clients", Test_HostEditingDeckKeepsMapOpenForClients, ref passed, ref failed);
            RunTest("13. Client PackOpening Survives Stray Closed-Map Broadcast After Combat", Test_ClientPackOpeningSurvivesStrayClosedMapBroadcastAfterCombat, ref passed, ref failed);
            RunTest("14. Host Timeout In Background Auto-Advances Without Hanging", Test_HostTimeoutInBackgroundAutoAdvancesWithoutHanging, ref passed, ref failed);
            RunTest("15. Host Cooldown Does Not Double-Tick And Resets After Boss Rush", Test_HostCooldownDoesNotDoubleTickAndResetsAfterBossRush, ref passed, ref failed);
            RunTest("16. Client Shop Node Opens PackOpeningView", Test_ClientShopNodeOpensPackOpeningView, ref passed, ref failed);
            RunTest("17. PackOpeningView Locks Node Transition Immediately And Across DeckBuilder", Test_PackOpeningViewLocksNodeTransitionImmediatelyAndAcrossDeckBuilder, ref passed, ref failed);
            RunTest("18. Client Secret Node Rolled Shop Opens PackOpeningView", Test_ClientSecretNodeRolledShopOpensPackOpeningView, ref passed, ref failed);
            RunTest("19. All Players Dead In Snapshot Triggers Defeat Dialog", Test_AllPlayersDeadInSnapshotTriggersDefeatDialog, ref passed, ref failed);
            RunTest("20. Client Disconnect During Combat Sets Pending Lobby Popup And Resets State", Test_ClientDisconnectDuringCombatSetsPendingLobbyPopupAndResetsState, ref passed, ref failed);
            RunTest("21. Room Presence False Removes Client From Host Room And Updates Count", Test_RoomPresenceFalseRemovesClientFromHostRoomAndUpdatesCount, ref passed, ref failed);
            RunTest("22. Room Presence Timeout Evicts Ghost Client From Host Room", Test_RoomPresenceTimeoutEvictsGhostClientFromHostRoom, ref passed, ref failed);
            RunTest("23. Duplicate NetworkConnectionManager Destroy Does Not Disconnect Live Session", Test_DuplicateNetworkConnectionManagerDestroyDoesNotDisconnectLiveSession, ref passed, ref failed);
            RunTest("24. Server Broadcast Map Data Syncs Identical Map To Host And Client", Test_ServerBroadcastMapDataSyncsIdenticalMapToHostAndClient, ref passed, ref failed);
            RunTest("25. New WaveCombat Match After Reset Syncs Fresh Server Map", Test_NewWaveCombatMatchAfterResetSyncsFreshServerMap, ref passed, ref failed);
            RunTest("26. Inactive Client MapSelectionUI Still Receives Server Map On Replay", Test_InactiveClientMapSelectionUIStillReceivesServerMapOnReplay, ref passed, ref failed);
            RunTest("27. Client Map Auto-Closes When Host Enters First Node Or Combat Enemies Spawn", Test_ClientMapAutoClosesWhenHostEntersFirstNodeOrCombatEnemiesSpawn, ref passed, ref failed);
            RunTest("28. Child VisualAnimator Does Not Drift From HealthBar On Slot Assign And Hit", Test_ChildVisualAnimatorDoesNotDriftFromHealthBarOnSlotAssignAndHit, ref passed, ref failed);
            RunTest("29. Remote Player Receives Own Leader AnimatorController Not Local Clone", Test_RemotePlayerReceivesOwnLeaderAnimatorControllerNotLocalClone, ref passed, ref failed);

            return (passed, failed);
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
                Debug.LogError($"[FAIL_DETAIL] {testName} | Ex: {ex.Message} | Stack: {ex.StackTrace}");
            }
        }

        private static List<CardDataSO> CreateMockDeck(int count, string prefix = "reg_card")
        {
            var list = new List<CardDataSO>(count);
            for (int i = 0; i < count; i++)
            {
                var card = ScriptableObject.CreateInstance<CardDataSO>();
                SetPrivate(card, "cardId", $"{prefix}_{i + 1}");
                SetPrivate(card, "cardName", $"Regression Card {i + 1}");
                SetPrivate(card, "initialCooldown", 1.5f);
                list.Add(card);
            }
            return list;
        }

        private static GameObject CreateTestPlayerHierarchy(string goName, out PlayerCombatEntity entity, out EntityWorldHealthBarUI healthUI, out PlayerDeckController deckCtrl)
        {
            var go = new GameObject(goName);
            go.AddComponent<SpriteRenderer>();
            entity = go.AddComponent<PlayerCombatEntity>();
            deckCtrl = go.AddComponent<PlayerDeckController>();
            SetPrivate(deckCtrl, "autoInitializeOnStart", false);

            var uiGo = new GameObject("OverheadUI");
            uiGo.transform.SetParent(go.transform, false);
            healthUI = uiGo.AddComponent<EntityWorldHealthBarUI>();

            var nameGo = new GameObject("NameText");
            nameGo.transform.SetParent(uiGo.transform, false);
            var nameTmp = nameGo.AddComponent<TextMeshProUGUI>();
            SetPrivate(healthUI, "nameText", nameTmp);

            return go;
        }

        private static void Test_ClientReceivesInitial5CardHandFromSnapshot()
        {
            var created = new List<UnityEngine.Object>();
            NetworkCombatBridge bridge = null;
            try
            {
                var hostDeck = CreateMockDeck(20, "host_c");
                var clientDeck = CreateMockDeck(20, "client_c");
                foreach (var c in hostDeck) created.Add(c);
                foreach (var c in clientDeck) created.Add(c);

                var session = new HostCombatSession();
                session.AddPlayer(0, "Overlord_VN", hostDeck, 100);
                session.AddPlayer(1, "Overlord_Clone", clientDeck, 100);
                var snapshot = session.GenerateSnapshot();

                Assert(snapshot.Players != null && snapshot.Players.Length == 2, "Snapshot must contain 2 players.");
                Assert(snapshot.Players[1].HandCards != null && snapshot.Players[1].HandCards.Length == 5,
                    $"Host snapshot for Client 1 must contain 5 cards, got {snapshot.Players[1].HandCards?.Length ?? 0}.");

                var clientGo = CreateTestPlayerHierarchy("Test_ClientPlayer", out var clientEntity, out _, out var clientDeckCtrl);
                created.Add(clientGo);
                SetPrivate(clientDeckCtrl, "customStartingDeck", clientDeck);

                var bridgeGo = new GameObject("Test_ClientBridge");
                created.Add(bridgeGo);
                bridge = bridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(bridge, "localClientId", (ulong)1);
                SetPrivate(bridge, "localPlayerEntity", clientEntity);
                SetPrivate(bridge, "deckController", clientDeckCtrl);

                bridge.ApplySnapshot(snapshot);

                Assert(clientDeckCtrl.DeckSystem != null, "Client DeckSystem must be initialized after ApplySnapshot.");
                Assert(clientDeckCtrl.HandCount == 5, $"Client hand must have 5 cards after ApplySnapshot, got {clientDeckCtrl.HandCount}.");
                for (int i = 0; i < 5; i++)
                {
                    Assert(clientDeckCtrl.Hand[i].RuntimeInstanceId == snapshot.Players[1].HandCards[i].InstanceId,
                        $"Client hand card {i} InstanceId mismatch.");
                }
            }
            finally
            {
                CleanupBridgeRemotes(bridge);
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_EmptyUninitializedSnapshotDoesNotWipeClientHand()
        {
            var created = new List<UnityEngine.Object>();
            try
            {
                var clientDeck = CreateMockDeck(20, "keep_c");
                foreach (var c in clientDeck) created.Add(c);

                var clientGo = CreateTestPlayerHierarchy("Test_ClientKeepHand", out var clientEntity, out _, out var clientDeckCtrl);
                created.Add(clientGo);
                SetPrivate(clientDeckCtrl, "customStartingDeck", clientDeck);
                clientDeckCtrl.InitializeCombatDeck();
                Assert(clientDeckCtrl.HandCount == 5, "Precondition: Client starts with 5 cards.");

                var bridgeGo = new GameObject("Test_BridgeKeepHand");
                created.Add(bridgeGo);
                var bridge = bridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(bridge, "localClientId", (ulong)1);
                SetPrivate(bridge, "localPlayerEntity", clientEntity);
                SetPrivate(bridge, "deckController", clientDeckCtrl);

                var emptyPlayerDto = new PlayerNetworkDto(
                    1, "player_1", "Overlord_Clone", 100, 100, 0, true,
                    0, 0, 0, Array.Empty<HandCardNetworkDto>(), Array.Empty<StatusEffectNetworkDto>());
                var emptySnap = new GameSnapshotDto(1, 0.1f, new[] { emptyPlayerDto }, default, Array.Empty<CombatEventDto>(), Array.Empty<EnemyNetworkDto>());

                bridge.ApplySnapshot(emptySnap);
                Assert(clientDeckCtrl.HandCount == 5, $"Transient empty server snapshot must not wipe Client's 5-card hand, got {clientDeckCtrl.HandCount}.");
            }
            finally
            {
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_PlayerNamesIdenticalAcrossHostAndClientViews()
        {
            var created = new List<UnityEngine.Object>();
            NetworkCombatBridge hostBridge = null;
            NetworkCombatBridge clientBridge = null;
            try
            {
                var deck0 = CreateMockDeck(20, "n0");
                var deck1 = CreateMockDeck(20, "n1");
                foreach (var c in deck0) created.Add(c);
                foreach (var c in deck1) created.Add(c);

                var session = new HostCombatSession();
                session.AddPlayer(0, "Overlord_VN", deck0, 100);
                session.AddPlayer(1, "DragonKnight", deck1, 100);
                var snap = session.GenerateSnapshot();

                // Host perspective
                var hostLocalGo = CreateTestPlayerHierarchy("HostView_Local", out var hostLocalEnt, out var hostLocalUi, out var hostDeckCtrl);
                created.Add(hostLocalGo);
                var hostBridgeGo = new GameObject("HostView_Bridge");
                created.Add(hostBridgeGo);
                hostBridge = hostBridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(hostBridge, "localClientId", (ulong)0);
                SetPrivate(hostBridge, "localPlayerEntity", hostLocalEnt);
                SetPrivate(hostBridge, "deckController", hostDeckCtrl);
                hostBridge.ApplySnapshot(snap);

                // Client perspective
                var clientLocalGo = CreateTestPlayerHierarchy("ClientView_Local", out var clientLocalEnt, out var clientLocalUi, out var clientDeckCtrl);
                created.Add(clientLocalGo);
                var clientBridgeGo = new GameObject("ClientView_Bridge");
                created.Add(clientBridgeGo);
                clientBridge = clientBridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(clientBridge, "localClientId", (ulong)1);
                SetPrivate(clientBridge, "localPlayerEntity", clientLocalEnt);
                SetPrivate(clientBridge, "deckController", clientDeckCtrl);
                clientBridge.ApplySnapshot(snap);

                var hostViewRemote1 = hostBridge.RemotePlayers[1];
                var clientViewRemote0 = clientBridge.RemotePlayers[0];

                Assert(hostLocalEnt.EntityName == "Overlord_VN", $"Host local name mismatch: {hostLocalEnt.EntityName}");
                Assert(GetTmpText(hostLocalUi) == "Overlord_VN", $"Host local healthUI name mismatch: {GetTmpText(hostLocalUi)}");
                Assert(hostViewRemote1 != null && hostViewRemote1.PlayerName == "DragonKnight",
                    $"Host remote name for Client 1 mismatch: {hostViewRemote1?.PlayerName}");
                Assert(GetTmpText(hostViewRemote1.HealthBarUI) == "DragonKnight",
                    $"Host remote healthUI for Client 1 mismatch: {GetTmpText(hostViewRemote1.HealthBarUI)}");

                Assert(clientLocalEnt.EntityName == "DragonKnight", $"Client local name mismatch: {clientLocalEnt.EntityName}");
                Assert(GetTmpText(clientLocalUi) == "DragonKnight", $"Client local healthUI name mismatch: {GetTmpText(clientLocalUi)}");
                Assert(clientViewRemote0 != null && clientViewRemote0.PlayerName == "Overlord_VN",
                    $"Client remote name for Host 0 mismatch: {clientViewRemote0?.PlayerName}");
                Assert(GetTmpText(clientViewRemote0.HealthBarUI) == "Overlord_VN",
                    $"Client remote healthUI for Host 0 mismatch: {GetTmpText(clientViewRemote0.HealthBarUI)}");

                // Test dynamic name update on subsequent snapshot
                session.GetPlayer(1).PlayerName = "DragonKnight_V2";
                hostBridge.ApplySnapshot(session.GenerateSnapshot());
                Assert(hostViewRemote1.PlayerName == "DragonKnight_V2",
                    $"RemotePlayerCombatVisual.SyncName failed: {hostViewRemote1.PlayerName}");
                Assert(GetTmpText(hostViewRemote1.HealthBarUI) == "DragonKnight_V2",
                    $"Remote healthUI failed to update on SyncName: {GetTmpText(hostViewRemote1.HealthBarUI)}");
            }
            finally
            {
                CleanupBridgeRemotes(hostBridge);
                CleanupBridgeRemotes(clientBridge);
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ParrelSyncClonePlayerPrefsIsolation()
        {
            bool hadMain = PlayerPrefs.HasKey(GameSettingsManager.PlayerNamePrefsKey);
            string prevMain = PlayerPrefs.GetString(GameSettingsManager.PlayerNamePrefsKey, "");
            bool hadClone = PlayerPrefs.HasKey(GameSettingsManager.ClonePlayerNamePrefsKey);
            string prevClone = PlayerPrefs.GetString(GameSettingsManager.ClonePlayerNamePrefsKey, "");

            try
            {
                GameSettingsManager.SaveAndApply("MainHostName", 0.85f, false, 60, isClone: false);
                GameSettingsManager.SaveAndApply("CloneGuestName", 0.85f, false, 60, isClone: true);

                Assert(GameSettingsManager.GetPlayerName(false) == "MainHostName", "Main name not isolated.");
                Assert(GameSettingsManager.GetPlayerName(true) == "CloneGuestName", "Clone name not isolated.");
            }
            finally
            {
                if (hadMain) PlayerPrefs.SetString(GameSettingsManager.PlayerNamePrefsKey, prevMain);
                else PlayerPrefs.DeleteKey(GameSettingsManager.PlayerNamePrefsKey);

                if (hadClone) PlayerPrefs.SetString(GameSettingsManager.ClonePlayerNamePrefsKey, prevClone);
                else PlayerPrefs.DeleteKey(GameSettingsManager.ClonePlayerNamePrefsKey);

                PlayerPrefs.Save();
            }
        }

        private static void Test_ClientMapCloseClearsUIViewManagerHasActiveScreen()
        {
            var created = new List<UnityEngine.Object>();
            try
            {
                var mgrGo = new GameObject("Test_UIManager");
                created.Add(mgrGo);
                var uiMgr = mgrGo.AddComponent<UIViewManager>();

                var mapGo = new GameObject("Test_MapView", typeof(RectTransform), typeof(CanvasGroup));
                mapGo.transform.SetParent(mgrGo.transform, false);
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetBasePrivate(mapUi, "viewId", "MapSelectionView");
                SetBasePrivate(mapUi, "layer", UILayer.Screen);
                typeof(MapSelectionUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);

                uiMgr.RegisterView(mapUi);
                uiMgr.ShowView("MapSelectionView");
                mapUi.InstantShow();
                SetBasePrivate(uiMgr, "_currentScreenId", "MapSelectionView");
                Assert(uiMgr.HasActiveScreen, "Precondition: HasActiveScreen should be true when MapSelectionView is shown.");

                // Simulate Client closing map via MapSelectionUI.SetMapVisible(false)
                mapUi.SetMapVisible(false, 0f);
                Assert(!uiMgr.HasActiveScreen, "HasActiveScreen must be false after MapSelectionUI.SetMapVisible(false) so CardHandSplineVisual is visible!");
            }
            finally
            {
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientCustomDeckResolvesAuthoritativelyOnHost()
        {
            var created = new List<UnityEngine.Object>();
            GameObject netGo = null;
            try
            {
                var db = SelectedDeckHolder.GetDatabase();
                Assert(db != null && db.AllCards != null && db.AllCards.Count >= 5, "CardDatabaseSO must be available for deck resolution test.");

                var customIds = new string[20];
                for (int i = 0; i < 20; i++)
                {
                    var c = db.AllCards[i % db.AllCards.Count];
                    customIds[i] = !string.IsNullOrEmpty(c.CardId) ? c.CardId : c.CardName;
                }

                netGo = new GameObject("Test_NetConnMgr");
                created.Add(netGo);
                var nm = netGo.AddComponent<NetworkConnectionManager>();
                nm.SetPlayerSelection(1, 0, "Valeria", true, "CustomClient", customIds);

                var resolvedName = nm.ResolvePlayerDisplayName(1);
                var resolvedCards = nm.ResolvePlayerDeckCards(1);

                Assert(resolvedName == "CustomClient", $"Expected CustomClient, got {resolvedName}");
                Assert(resolvedCards.Count == 20, $"Expected 20 resolved cards, got {resolvedCards.Count}");

                var session = new HostCombatSession();
                var playerState = session.AddPlayer(1, resolvedName, resolvedCards, 100);
                Assert(playerState.PlayerName == "CustomClient", "HostCombatSession player name mismatch.");
                Assert(playerState.DeckSystem.HandCount == 5, $"Expected 5 starting hand cards, got {playerState.DeckSystem.HandCount}");
                Assert(playerState.DeckSystem.DrawPileCount == 15, $"Expected 15 draw pile cards, got {playerState.DeckSystem.DrawPileCount}");
            }
            finally
            {
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_BroadcastBinaryRoundtripPreservesNamesCardsAndEnemies()
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    asm.GetType("FishNet.Serializing.Generated.GeneratedWriters___Internal")
                        ?.GetMethod("InitializeOnce", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                        ?.Invoke(null, null);
                    asm.GetType("FishNet.Serializing.Generated.GeneratedReaders___Internal")
                        ?.GetMethod("InitializeOnce", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                        ?.Invoke(null, null);
                }
                catch (Exception)
                {
                    // Ignore assemblies whose generated serializers require runtime-only state
                }
            }

            var selBroadcast = new DeckSelectionBroadcast
            {
                LeaderIndex = 2,
                IsReady = true,
                PlayerName = "CloneWarrior",
                PackedDeckCardIds = string.Join(";", new[] { "card_a", "card_b", "card_c" })
            };

            var writer = WriterPool.Retrieve();
            writer.Write(selBroadcast);
            var seg = writer.GetArraySegment();
            var reader = ReaderPool.Retrieve(seg, null);
            var selOut = reader.Read<DeckSelectionBroadcast>();
            WriterPool.Store(writer);
            ReaderPool.Store(reader);

            Assert(selOut.LeaderIndex == 2 && selOut.IsReady, "DeckSelectionBroadcast LeaderIndex/IsReady mismatch.");
            Assert(selOut.PlayerName == "CloneWarrior", $"DeckSelectionBroadcast PlayerName mismatch: {selOut.PlayerName}");
            var unpackedIds = selOut.PackedDeckCardIds?.Split(';');
            Assert(unpackedIds != null && unpackedIds.Length == 3 && unpackedIds[1] == "card_b",
                $"DeckSelectionBroadcast PackedDeckCardIds roundtrip mismatch: {selOut.PackedDeckCardIds}");

            var syncBroadcast = new SyncDeckSelectionsBroadcast
            {
                ClientIds = new ulong[] { 0, 1 },
                LeaderIndices = new[] { 0, 2 },
                ReadyStates = new[] { true, true },
                PackedPlayerNames = "HostHero\nCloneWarrior"
            };

            writer = WriterPool.Retrieve();
            writer.Write(syncBroadcast);
            seg = writer.GetArraySegment();
            reader = ReaderPool.Retrieve(seg, null);
            var syncOut = reader.Read<SyncDeckSelectionsBroadcast>();
            WriterPool.Store(writer);
            ReaderPool.Store(reader);

            Assert(syncOut.ClientIds != null && syncOut.ClientIds.Length == 2 && syncOut.ClientIds[0] == 0 && syncOut.ClientIds[1] == 1,
                "SyncDeckSelectionsBroadcast ClientIds roundtrip mismatch.");
            Assert(syncOut.LeaderIndices != null && syncOut.LeaderIndices.Length == 2 && syncOut.LeaderIndices[0] == 0 && syncOut.LeaderIndices[1] == 2,
                "SyncDeckSelectionsBroadcast LeaderIndices roundtrip mismatch.");
            Assert(syncOut.ReadyStates != null && syncOut.ReadyStates.Length == 2 && syncOut.ReadyStates[0] && syncOut.ReadyStates[1],
                "SyncDeckSelectionsBroadcast ReadyStates roundtrip mismatch.");
            var unpackedNames = syncOut.PackedPlayerNames?.Split('\n');
            Assert(unpackedNames != null && unpackedNames.Length == 2 &&
                   unpackedNames[0] == "HostHero" && unpackedNames[1] == "CloneWarrior",
                $"SyncDeckSelectionsBroadcast PackedPlayerNames roundtrip mismatch: {syncOut.PackedPlayerNames}");

            var clientCards = new HandCardNetworkDto[5];
            for (int i = 0; i < 5; i++)
            {
                clientCards[i] = new HandCardNetworkDto($"inst_{i}", $"card_{i}", $"Card {i}", 1.5f, 1.5f, false);
            }

            var players = new[]
            {
                new PlayerNetworkDto(0, "player_0", "HostHero", 100, 100, 0, true, 5, 15, 0),
                new PlayerNetworkDto(1, "player_1", "CloneWarrior", 100, 100, 0, true, 5, 15, 0, clientCards)
            };
            var enemies = new[]
            {
                new EnemyNetworkDto("enemy_0", "Goblin", 0, 40, 40, true, 0, 20f, 20f, false, 3f, 3f, 4f, 1f, 1f, 1f, 1f, 1f, "creep_goblin")
            };
            var snapBroadcast = new SnapshotBroadcast
            {
                Snapshot = new GameSnapshotDto(42, 1.5f, players, default, Array.Empty<CombatEventDto>(), enemies)
            };

            writer = WriterPool.Retrieve();
            writer.Write(snapBroadcast);
            seg = writer.GetArraySegment();
            reader = ReaderPool.Retrieve(seg, null);
            var snapOut = reader.Read<SnapshotBroadcast>();
            WriterPool.Store(writer);
            ReaderPool.Store(reader);

            Assert(snapOut.Snapshot.Players != null && snapOut.Snapshot.Players.Length == 2,
                $"SnapshotBroadcast Players length mismatch: {snapOut.Snapshot.Players?.Length ?? 0}");
            Assert(snapOut.Snapshot.Players[1].PlayerName == "CloneWarrior",
                $"SnapshotBroadcast Client 1 PlayerName mismatch: {snapOut.Snapshot.Players[1].PlayerName}");
            Assert(snapOut.Snapshot.Players[1].HandCards != null && snapOut.Snapshot.Players[1].HandCards.Length == 5,
                $"SnapshotBroadcast Client 1 HandCards length mismatch: {snapOut.Snapshot.Players[1].HandCards?.Length ?? 0}");
            Assert(snapOut.Snapshot.Enemies != null && snapOut.Snapshot.Enemies.Length == 1 && snapOut.Snapshot.Enemies[0].EnemyName == "Goblin",
                "SnapshotBroadcast Enemies roundtrip mismatch.");
        }

        private static void Test_HiddenMapSelectionUIStillReceivesHostReopenBroadcast()
        {
            var created = new List<UnityEngine.Object>();
            try
            {
                var mgrGo = new GameObject("Test_UIManager_Reopen");
                created.Add(mgrGo);
                var uiMgr = mgrGo.AddComponent<UIViewManager>();

                var mapGo = new GameObject("Test_MapView_Reopen", typeof(RectTransform), typeof(CanvasGroup));
                mapGo.transform.SetParent(mgrGo.transform, false);
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetBasePrivate(mapUi, "viewId", "MapSelectionView");
                SetBasePrivate(mapUi, "layer", UILayer.Screen);
                typeof(MapSelectionUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);

                uiMgr.RegisterView(mapUi);
                uiMgr.ShowView("MapSelectionView");
                mapUi.InstantShow();
                SetBasePrivate(uiMgr, "_currentScreenId", "MapSelectionView");

                mapUi.SetMapVisible(false, 0f);
                Assert(!mapUi.gameObject.activeSelf, "MapSelectionUI GameObject must be inactive after SetMapVisible(false).");
                Assert(!uiMgr.HasActiveScreen, "HasActiveScreen must be false after SetMapVisible(false).");

                var evtField = typeof(NetworkActionDispatcher).GetField("OnMapStateUpdated", BindingFlags.Static | BindingFlags.NonPublic);
                var del = evtField?.GetValue(null) as Action<MapStateBroadcast>;
                bool isStillSubscribed = false;
                if (del != null)
                {
                    foreach (var d in del.GetInvocationList())
                    {
                        if (ReferenceEquals(d.Target, mapUi))
                        {
                            isStillSubscribed = true;
                            break;
                        }
                    }
                }
                Assert(isStillSubscribed, "Hidden MapSelectionUI must remain subscribed to NetworkActionDispatcher.OnMapStateUpdated so Host can reopen Map after Wave 1.");
            }
            finally
            {
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ShieldSyncsIdenticallyOnLocalAndRemoteVisuals()
        {
            var created = new List<UnityEngine.Object>();
            NetworkCombatBridge hostBridge = null;
            NetworkCombatBridge clientBridge = null;
            try
            {
                var deck0 = CreateMockDeck(20, "sh0");
                var deck1 = CreateMockDeck(20, "sh1");
                foreach (var c in deck0) created.Add(c);
                foreach (var c in deck1) created.Add(c);

                var session = new HostCombatSession();
                session.AddPlayer(0, "Overlord_VN", deck0, 100);
                var p1 = session.AddPlayer(1, "Overlord_Clone", deck1, 100);
                session.CombatEngine.ApplyShield(p1, 30);
                var snap = session.GenerateSnapshot();

                var hostLocalGo = CreateTestPlayerHierarchy("ShieldHost_Local", out var hostLocalEnt, out _, out var hostDeckCtrl);
                created.Add(hostLocalGo);
                var hostBridgeGo = new GameObject("ShieldHost_Bridge");
                created.Add(hostBridgeGo);
                hostBridge = hostBridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(hostBridge, "localClientId", (ulong)0);
                SetPrivate(hostBridge, "localPlayerEntity", hostLocalEnt);
                SetPrivate(hostBridge, "deckController", hostDeckCtrl);
                hostBridge.ApplySnapshot(snap);

                var clientLocalGo = CreateTestPlayerHierarchy("ShieldClient_Local", out var clientLocalEnt, out _, out var clientDeckCtrl);
                created.Add(clientLocalGo);
                var clientBridgeGo = new GameObject("ShieldClient_Bridge");
                created.Add(clientBridgeGo);
                clientBridge = clientBridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(clientBridge, "localClientId", (ulong)1);
                SetPrivate(clientBridge, "localPlayerEntity", clientLocalEnt);
                SetPrivate(clientBridge, "deckController", clientDeckCtrl);
                clientBridge.ApplySnapshot(snap);

                Assert(clientLocalEnt.CurrentShield == 30, $"Client local shield mismatch: {clientLocalEnt.CurrentShield}");
                var remote1 = hostBridge.RemotePlayers[1];
                Assert(remote1 != null && remote1.CombatEntity != null && remote1.CombatEntity.CurrentShield == 30,
                    $"Host remote shield for Client 1 mismatch: {remote1?.CombatEntity?.CurrentShield ?? -1}");
            }
            finally
            {
                CleanupBridgeRemotes(hostBridge);
                CleanupBridgeRemotes(clientBridge);
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientPackOpeningNotCoveredByHostMapBroadcast()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_ClientRole");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var bootGo = new GameObject("Test_Boot_Pack");
                created.Add(bootGo);
                var boot = bootGo.AddComponent<CombatViewSystemBootstrapper>();
                typeof(CombatViewSystemBootstrapper).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(boot, null);
                SetPrivate(boot, "_isRewardFlowActive", true);

                var mgrGo = new GameObject("Test_UIMgr_Pack");
                created.Add(mgrGo);
                var uiMgr = mgrGo.AddComponent<UIViewManager>();

                var mapGo = new GameObject("Test_MapView_Pack", typeof(RectTransform), typeof(CanvasGroup));
                mapGo.transform.SetParent(mgrGo.transform, false);
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetBasePrivate(mapUi, "viewId", "MapSelectionView");
                SetBasePrivate(mapUi, "layer", UILayer.Screen);
                typeof(MapSelectionUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);
                uiMgr.RegisterView(mapUi);

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert(handleMsg != null, "HandleClientMapStateUpdated method must exist.");

                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 0,
                        IsMapOpen = true,
                        CurrentNodeId = string.Empty,
                        CurrentFloor = 0,
                        RemainingTimer = 25f,
                        PendingNodeId = string.Empty
                    }
                });

                Assert(!mapUi.IsMapOpen, "MapSelectionUI must NOT open and cover Client while reward flow is active.");
                Assert(mapUi.HasActiveTimerSession, "MapSelectionUI must still sync HasActiveTimerSession in the background.");

                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 0,
                        IsMapOpen = false,
                        CurrentNodeId = string.Empty,
                        CurrentFloor = 1,
                        RemainingTimer = 0f,
                        PendingNodeId = string.Empty
                    }
                });

                Assert(!boot.IsRewardFlowActive, "IsRewardFlowActive must reset when Host closes map to enter next combat room.");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_CardPlayedBroadcastTriggersRemoteCastAnimationForShieldAndHeal()
        {
            var created = new List<UnityEngine.Object>();
            NetworkCombatBridge hostBridge = null;
            try
            {
                var shieldCard = ScriptableObject.CreateInstance<CardDataSO>();
                created.Add(shieldCard);
                SetPrivate(shieldCard, "cardId", "reg_shield");
                SetPrivate(shieldCard, "cardName", "Iron Wall");
                SetPrivate(shieldCard, "cardType", CardType.Skill);
                SetPrivate(shieldCard, "targetType", TargetType.Self);
                var shieldEff = ScriptableObject.CreateInstance<ShieldEffectSO>();
                created.Add(shieldEff);
                SetBasePrivate(shieldEff, "baseValue", 20f);
                SetPrivate(shieldCard, "effects", new List<CardEffectSO> { shieldEff });

                var healCard = ScriptableObject.CreateInstance<CardDataSO>();
                created.Add(healCard);
                SetPrivate(healCard, "cardId", "reg_heal");
                SetPrivate(healCard, "cardName", "Blessing");
                SetPrivate(healCard, "cardType", CardType.Skill);
                SetPrivate(healCard, "targetType", TargetType.SingleAlly);
                var healEff = ScriptableObject.CreateInstance<HealEffectSO>();
                created.Add(healEff);
                SetBasePrivate(healEff, "baseValue", 15f);
                SetPrivate(healCard, "effects", new List<CardEffectSO> { healEff });

                var deck0 = CreateMockDeck(20, "anim0");
                var deck1 = new List<CardDataSO>();
                for (int i = 0; i < 20; i++) deck1.Add(i % 2 == 0 ? shieldCard : healCard);
                foreach (var c in deck0) created.Add(c);

                var session = new HostCombatSession();
                session.StartSession();
                session.AddPlayer(0, "HostHero", deck0, 100);
                var p1 = session.AddPlayer(1, "ClientHero", deck1, 100);

                var hostLocalGo = CreateTestPlayerHierarchy("AnimHost_Local", out var hostLocalEnt, out _, out var hostDeckCtrl);
                hostLocalGo.AddComponent<EntityVisualAnimator>();
                created.Add(hostLocalGo);
                var hostBridgeGo = new GameObject("AnimHost_Bridge");
                created.Add(hostBridgeGo);
                hostBridge = hostBridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(hostBridge, "localClientId", (ulong)0);
                SetPrivate(hostBridge, "localPlayerEntity", hostLocalEnt);
                SetPrivate(hostBridge, "deckController", hostDeckCtrl);

                // First snapshot spawns RemotePlayerCombatVisual with EntityVisualAnimator
                hostBridge.ApplySnapshot(session.GenerateSnapshot());
                var remote1 = hostBridge.RemotePlayers[1];
                Assert(remote1 != null && remote1.VisualAnimator != null, "RemotePlayerCombatVisual must have EntityVisualAnimator.");

                // Execute Shield/Heal card for Client 1
                var cardToPlay = p1.DeckSystem.Hand[0];
                cardToPlay.CompleteInitialCooldown();
                bool ok = session.ProcessAction(new PlayCardAction(cardToPlay.RuntimeInstanceId, "player_1", Vector3.zero, 0, cardToPlay.Data.CardId, 0), 1, out var valRes);
                Assert(ok, $"ProcessAction for Shield/Heal card must succeed: {valRes.Reason}");

                var snap = session.GenerateSnapshot();
                bool hasCardPlayed = false;
                bool hasSupportEvent = false;
                if (snap.Events != null)
                {
                    foreach (var evt in snap.Events)
                    {
                        if (evt.EventType == CombatEventType.CardPlayed && evt.SourceEntityId == "player_1") hasCardPlayed = true;
                        if (evt.EventType == CombatEventType.ShieldApplied || evt.EventType == CombatEventType.HealApplied) hasSupportEvent = true;
                    }
                }
                Assert(hasCardPlayed, "Snapshot must emit CombatEventType.CardPlayed for Shield/Heal cards.");
                Assert(hasSupportEvent, "Snapshot must emit ShieldApplied/HealApplied event.");

                hostBridge.ApplySnapshot(snap);
                Assert(remote1.VisualAnimator.RecentlyPlayedCastAnimation(1.0f),
                    "RemotePlayerCombatVisual.VisualAnimator must trigger cast animation on CardPlayed event.");
            }
            finally
            {
                CleanupBridgeRemotes(hostBridge);
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_HostEditingDeckKeepsMapOpenForClients()
        {
            var created = new List<UnityEngine.Object>();
            try
            {
                var mapGo = new GameObject("Test_MapView_HostDeckEdit", typeof(RectTransform), typeof(CanvasGroup));
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetPrivate(mapUi, "_hasActiveTimerSession", true);
                SetPrivate(mapUi, "_isMapOpen", true);

                // Host hides local Map UI to open DeckBuilderView
                mapUi.SetMapVisible(false, 0f);
                Assert(!mapUi.IsMapOpen, "Host local Map UI should be hidden while editing deck.");
                Assert(mapUi.EffectiveBroadcastMapOpen, "EffectiveBroadcastMapOpen must remain TRUE while Host edits deck so Clients still see the Map!");

                // Host enters next combat room -> timer session ends
                SetPrivate(mapUi, "_hasActiveTimerSession", false);
                mapUi.SetMapVisible(false, 0f);
                Assert(!mapUi.EffectiveBroadcastMapOpen, "EffectiveBroadcastMapOpen must be FALSE once timer session ends and combat starts.");
            }
            finally
            {
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientPackOpeningSurvivesStrayClosedMapBroadcastAfterCombat()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_ClientRole_Stray");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var bootGo = new GameObject("Test_Boot_Pack_Stray");
                created.Add(bootGo);
                var boot = bootGo.AddComponent<CombatViewSystemBootstrapper>();
                typeof(CombatViewSystemBootstrapper).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(boot, null);
                SetPrivate(boot, "_isRewardFlowActive", true);

                var mgrGo = new GameObject("Test_UIMgr_Pack_Stray");
                created.Add(mgrGo);
                var uiMgr = mgrGo.AddComponent<UIViewManager>();

                var mapGo = new GameObject("Test_MapView_Pack_Stray", typeof(RectTransform), typeof(CanvasGroup));
                mapGo.transform.SetParent(mgrGo.transform, false);
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetBasePrivate(mapUi, "viewId", "MapSelectionView");
                SetBasePrivate(mapUi, "layer", UILayer.Screen);
                typeof(MapSelectionUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);
                uiMgr.RegisterView(mapUi);

                SetPrivate(mapUi, "_wasMapOpenFromHost", false);
                SetPrivate(mapUi, "_lastSyncedRoomNodeId", "node_1");

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert(handleMsg != null, "HandleClientMapStateUpdated method must exist.");

                // Stray closed-map broadcast for the SAME room right after combat -> must NOT cancel Client PackOpening
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 0,
                        IsMapOpen = false,
                        CurrentNodeId = "node_1",
                        CurrentFloor = 1,
                        RemainingTimer = 0f,
                        PendingNodeId = string.Empty
                    }
                });

                Assert(boot.IsRewardFlowActive, "Stray IsMapOpen=false broadcast for current room must NOT cancel Client PackOpening!");

                // Host opens map -> then closes map for next room node_2 -> must reset reward flow
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 0,
                        IsMapOpen = true,
                        CurrentNodeId = "node_1",
                        CurrentFloor = 1,
                        RemainingTimer = 25f,
                        PendingNodeId = string.Empty
                    }
                });
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 0,
                        IsMapOpen = false,
                        CurrentNodeId = "node_2",
                        CurrentFloor = 2,
                        RemainingTimer = 0f,
                        PendingNodeId = string.Empty
                    }
                });

                Assert(!boot.IsRewardFlowActive, "IsRewardFlowActive must reset when Host closes map to enter next combat room node_2.");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_HostTimeoutInBackgroundAutoAdvancesWithoutHanging()
        {
            var created = new List<UnityEngine.Object>();
            try
            {
                var mgrGo = new GameObject("Test_MapManager_Timeout");
                created.Add(mgrGo);
                var mapMgr = mgrGo.AddComponent<MapManager>();
                typeof(MapManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, mapMgr);
                mapMgr.ResetProgress();

                var genGo = new GameObject("Test_MapGen_Timeout");
                created.Add(genGo);
                var mapGen = genGo.AddComponent<MapGenerator>();
                mapGen.Seed = 12345;

                var mapGo = new GameObject("Test_MapUI_Timeout", typeof(RectTransform), typeof(CanvasGroup));
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetPrivate(mapUi, "mapGenerator", mapGen);
                mapGo.SetActive(false); // Simulate Map UI hidden while Host is in DeckBuilderView or PackOpeningView

                mapUi.StartBackgroundTimerSessionIfNotActive(30f);
                Assert(mapUi.HasActiveTimerSession, "Host background timer session must start even when Map UI is hidden.");
                Assert(mapUi.EffectiveBroadcastMapOpen, "EffectiveBroadcastMapOpen must be true so Clients see Map while Host timer ticks.");

                // Simulate 30s timeout
                SetPrivate(mapUi, "_timerDeadlineUnscaled", Time.unscaledTime - 1f);
                mapUi.TickActiveTimerInBackground();

                Assert(!mapUi.HasActiveTimerSession, "Timer session must end after auto-selecting next node on timeout.");
                Assert(mapMgr.CurrentRoom != null, "Host must automatically advance to a legal next RoomNode on timeout without hanging!");
            }
            finally
            {
                if (MapManager.Instance != null)
                {
                    MapManager.Instance.ResetProgress();
                    typeof(MapManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_HostCooldownDoesNotDoubleTickAndResetsAfterBossRush()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool prevInCombat = existingNetMgr != null && existingNetMgr.IsInCombatScene;
            HostCombatSession prevSession = existingNetMgr != null ? existingNetMgr.HostSession : null;
            bool assignedTempInstance = false;
            try
            {
                var deck0 = CreateMockDeck(20, "br0");
                foreach (var c in deck0) created.Add(c);

                var session = new HostCombatSession();
                session.StartSession();
                var p0 = session.AddPlayer(0, "HostBossRush", deck0, 100);
                session.CombatEngine.ApplyShield(p0, 25);
                session.Tick(1.0f);
                session.Tick(1.0f);
                Assert(session.CurrentTick == 2 && session.CurrentTime > 1.5f, "HostSession should advance ticks/time during Boss Rush.");

                // Transition to Wave Combat -> ResetForNewMatch must zero ticks/time/shields
                session.ResetForNewMatch();
                Assert(session.CurrentTick == 0, $"CurrentTick must reset to 0 after Boss Rush, got {session.CurrentTick}");
                Assert(Mathf.Approximately(session.CurrentTime, 0f), $"CurrentTime must reset to 0 after Boss Rush, got {session.CurrentTime}");
                Assert(p0.CurrentShield == 0, $"Player shield must reset to 0 after Boss Rush, got {p0.CurrentShield}");
                Assert(session.EnemyCount == 0, "EnemyCount must be 0 after ResetForNewMatch.");

                var playerGo = CreateTestPlayerHierarchy("Test_DoubleTickPlayer", out _, out _, out var deckCtrl);
                created.Add(playerGo);

                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Host);
                    typeof(NetworkConnectionManager).GetProperty("IsInCombatScene")?.SetValue(existingNetMgr, true);
                    typeof(NetworkConnectionManager).GetProperty("HostSession")?.SetValue(existingNetMgr, session);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_HostDoubleTick");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Host);
                    typeof(NetworkConnectionManager).GetProperty("IsInCombatScene")?.SetValue(netMgr, true);
                    typeof(NetworkConnectionManager).GetProperty("HostSession")?.SetValue(netMgr, session);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                Assert(!deckCtrl.ShouldTickLocally(), "Host PlayerDeckController must NOT double-tick locally when HostCombatSession is active in combat!");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                    typeof(NetworkConnectionManager).GetProperty("IsInCombatScene")?.SetValue(existingNetMgr, prevInCombat);
                    typeof(NetworkConnectionManager).GetProperty("HostSession")?.SetValue(existingNetMgr, prevSession);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientShopNodeOpensPackOpeningView()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_ClientShop");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var mapMgrGo = new GameObject("Test_MapMgr_Shop");
                created.Add(mapMgrGo);
                var mapMgr = mapMgrGo.AddComponent<MapManager>();
                typeof(MapManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, mapMgr);
                mapMgr.ResetProgress();

                var genGo = new GameObject("Test_MapGen_Shop");
                created.Add(genGo);
                var mapGen = genGo.AddComponent<MapGenerator>();
                mapGen.Seed = 54321;

                var uiMgrGo = new GameObject("Test_UIMgr_Shop");
                created.Add(uiMgrGo);
                var uiMgr = uiMgrGo.AddComponent<UIViewManager>();
                typeof(UIViewManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, uiMgr);

                var packGo = new GameObject("Test_PackView_Shop", typeof(RectTransform), typeof(CanvasGroup));
                packGo.transform.SetParent(uiMgrGo.transform, false);
                created.Add(packGo);
                var packView = packGo.AddComponent<PackOpeningView>();
                SetBasePrivate(packView, "viewId", "PackOpeningView");
                SetBasePrivate(packView, "layer", UILayer.Screen);
                typeof(PackOpeningView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(packView, null);
                uiMgr.RegisterView(packView);

                var mapGo = new GameObject("Test_MapUI_Shop", typeof(RectTransform), typeof(CanvasGroup));
                mapGo.transform.SetParent(uiMgrGo.transform, false);
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetPrivate(mapUi, "mapGenerator", mapGen);
                SetBasePrivate(mapUi, "viewId", "MapSelectionView");
                SetBasePrivate(mapUi, "layer", UILayer.Screen);
                typeof(MapSelectionUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);
                uiMgr.RegisterView(mapUi);

                var generatedMap = mapGen.GenerateMap();
                SetPrivate(mapUi, "map", generatedMap);
                RoomNode shopNode = generatedMap.GetLayer(0)[0];
                shopNode.roomType = RoomType.Shop;

                SetPrivate(mapUi, "_wasMapOpenFromHost", true);
                SetPrivate(mapUi, "_lastSyncedRoomNodeId", string.Empty);

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 54321,
                        IsMapOpen = false,
                        CurrentNodeId = shopNode.id,
                        CurrentFloor = 1,
                        RemainingTimer = 0f,
                        PendingNodeId = string.Empty
                    }
                });

                Assert(packView.gameObject.activeSelf && packView.IsVisible, "Client entering Shop node must open PackOpeningView!");
            }
            finally
            {
                if (MapManager.Instance != null)
                {
                    MapManager.Instance.ResetProgress();
                    typeof(MapManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientSecretNodeRolledShopOpensPackOpeningView()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_ClientSecretShop");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var mapMgrGo = new GameObject("Test_MapMgr_SecretShop");
                created.Add(mapMgrGo);
                var mapMgr = mapMgrGo.AddComponent<MapManager>();
                typeof(MapManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, mapMgr);
                mapMgr.ResetProgress();

                var genGo = new GameObject("Test_MapGen_SecretShop");
                created.Add(genGo);
                var mapGen = genGo.AddComponent<MapGenerator>();
                mapGen.Seed = 65432;

                var uiMgrGo = new GameObject("Test_UIMgr_SecretShop");
                created.Add(uiMgrGo);
                var uiMgr = uiMgrGo.AddComponent<UIViewManager>();
                typeof(UIViewManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, uiMgr);

                var packGo = new GameObject("Test_PackView_SecretShop", typeof(RectTransform), typeof(CanvasGroup));
                packGo.transform.SetParent(uiMgrGo.transform, false);
                created.Add(packGo);
                var packView = packGo.AddComponent<PackOpeningView>();
                SetBasePrivate(packView, "viewId", "PackOpeningView");
                SetBasePrivate(packView, "layer", UILayer.Screen);
                typeof(PackOpeningView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(packView, null);
                uiMgr.RegisterView(packView);

                var mapGo = new GameObject("Test_MapUI_SecretShop", typeof(RectTransform), typeof(CanvasGroup));
                mapGo.transform.SetParent(uiMgrGo.transform, false);
                created.Add(mapGo);
                var mapUi = mapGo.AddComponent<MapSelectionUI>();
                SetPrivate(mapUi, "mapGenerator", mapGen);
                SetBasePrivate(mapUi, "viewId", "MapSelectionView");
                SetBasePrivate(mapUi, "layer", UILayer.Screen);
                typeof(MapSelectionUI).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);
                uiMgr.RegisterView(mapUi);

                var generatedMap = mapGen.GenerateMap();
                SetPrivate(mapUi, "map", generatedMap);
                RoomNode secretNode = generatedMap.GetLayer(0)[0];
                secretNode.roomType = RoomType.Secret;

                SetPrivate(mapUi, "_wasMapOpenFromHost", true);
                SetPrivate(mapUi, "_lastSyncedRoomNodeId", string.Empty);

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 65432,
                        IsMapOpen = false,
                        CurrentNodeId = secretNode.id,
                        CurrentFloor = 1,
                        RemainingTimer = 0f,
                        PendingNodeId = string.Empty,
                        ResolvedRoomTypeCode = (int)RoomType.Shop + 1
                    }
                });

                Assert(packView.gameObject.activeSelf && packView.IsVisible, "Client entering Secret node rolled as Shop must open PackOpeningView!");

                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 65432,
                        IsMapOpen = true,
                        CurrentNodeId = secretNode.id,
                        CurrentFloor = 1,
                        RemainingTimer = 30f,
                        PendingNodeId = string.Empty,
                        ResolvedRoomTypeCode = (int)RoomType.Shop + 1
                    }
                });

                Assert(packView.gameObject.activeSelf && packView.IsVisible, "Client PackOpeningView from Secret->Shop must remain visible after Host timer broadcast!");
                Assert(!mapUi.IsMapOpen, "Map must not cover Client PackOpeningView during Secret->Shop pack opening!");
            }
            finally
            {
                if (MapManager.Instance != null)
                {
                    MapManager.Instance.ResetProgress();
                    typeof(MapManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_AllPlayersDeadInSnapshotTriggersDefeatDialog()
        {
            var created = new List<UnityEngine.Object>();
            NetworkCombatBridge bridge = null;
            try
            {
                var playerGo = new GameObject("Test_LocalPlayer_Defeat");
                created.Add(playerGo);
                var playerEntity = playerGo.AddComponent<PlayerCombatEntity>();
                playerEntity.SetEntityInfo("player_0", "HostHero");
                playerEntity.SetHealthDirectly(100, forceNotify: false);

                var bridgeGo = new GameObject("Test_Bridge_Defeat");
                created.Add(bridgeGo);
                bridge = bridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(bridge, "localPlayerEntity", playerEntity);
                bridge.SetLocalClientId(0);

                var partialDeadSnapshot = new GameSnapshotDto
                {
                    ServerTick = 1,
                    ServerTime = 1f,
                    Players = new[]
                    {
                        new PlayerNetworkDto { ClientId = 0, EntityId = "player_0", PlayerName = "HostHero", CurrentHp = 0, MaxHp = 100 },
                        new PlayerNetworkDto { ClientId = 1, EntityId = "player_1", PlayerName = "ClientHero", CurrentHp = 50, MaxHp = 100 }
                    }
                };
                bridge.ApplySnapshot(partialDeadSnapshot);
                Assert(!bridge.IsDefeatDialogShown, "Defeat dialog must NOT trigger while at least one player is still alive.");

                var allDeadSnapshot = new GameSnapshotDto
                {
                    ServerTick = 2,
                    ServerTime = 2f,
                    Players = new[]
                    {
                        new PlayerNetworkDto { ClientId = 0, EntityId = "player_0", PlayerName = "HostHero", CurrentHp = 0, MaxHp = 100 },
                        new PlayerNetworkDto { ClientId = 1, EntityId = "player_1", PlayerName = "ClientHero", CurrentHp = 0, MaxHp = 100 }
                    }
                };
                bridge.ApplySnapshot(allDeadSnapshot);
                Assert(bridge.IsDefeatDialogShown, "Defeat dialog MUST trigger when all players in combat snapshot reach 0 HP!");
            }
            finally
            {
                CleanupBridgeRemotes(bridge);
                if (bridge != null) bridge.ResetCombatSceneState();
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientDisconnectDuringCombatSetsPendingLobbyPopupAndResetsState()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool prevConnected = existingNetMgr != null && existingNetMgr.IsConnected;
            bool assignedTempInstance = false;
            try
            {
                NetworkConnectionManager netMgr = existingNetMgr;
                if (netMgr == null)
                {
                    var netGo = new GameObject("Test_NetMgr_Disconnect");
                    created.Add(netGo);
                    netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                SetPrivate(netMgr, "isConnected", true);
                SetPrivate(netMgr, "_hasConnectedBefore", true);
                LobbyLaunchConfig.ClearPendingPopup();
                LobbyLaunchConfig.LastErrorMessage = null;

                var handleDisc = typeof(NetworkConnectionManager).GetMethod("HandleClientDisconnected", BindingFlags.Instance | BindingFlags.NonPublic);
                handleDisc.Invoke(netMgr, new object[] { 1UL });

                Assert(LobbyLaunchConfig.PendingPopupTitle == "MẤT KẾT NỐI", $"Expected PendingPopupTitle 'MẤT KẾT NỐI', got '{LobbyLaunchConfig.PendingPopupTitle}'");
                Assert(Mathf.Approximately(LobbyLaunchConfig.PendingPopupDuration, 3f), $"Expected 3s popup duration, got {LobbyLaunchConfig.PendingPopupDuration}");
                Assert(netMgr.CurrentRole == NetworkRole.None, "Client role must reset to None after disconnect.");
                Assert(!netMgr.IsConnected, "Client IsConnected must reset to false after disconnect.");
            }
            finally
            {
                LobbyLaunchConfig.ClearPendingPopup();
                LobbyLaunchConfig.LastErrorMessage = null;
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                    SetPrivate(existingNetMgr, "isConnected", prevConnected);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_RoomPresenceFalseRemovesClientFromHostRoomAndUpdatesCount()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool prevConnected = existingNetMgr != null && existingNetMgr.IsConnected;
            bool assignedTempInstance = false;
            try
            {
                NetworkConnectionManager netMgr = existingNetMgr;
                if (netMgr == null)
                {
                    var netGo = new GameObject("Test_NetMgr_PresenceFalse");
                    created.Add(netGo);
                    netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                SetPrivate(netMgr, "currentRole", NetworkRole.Host);
                SetPrivate(netMgr, "isConnected", true);

                var handleConn = typeof(NetworkConnectionManager).GetMethod("HandleClientConnected", BindingFlags.Instance | BindingFlags.NonPublic);
                handleConn.Invoke(netMgr, new object[] { 1UL });
                Assert(netMgr.IsClientInRoom(1UL), "Client 1 must be marked IsClientInRoom=true right after connecting.");

                netMgr.UpdateClientRoomPresence(1UL, false);
                Assert(!netMgr.IsClientInRoom(1UL), "Client 1 must be marked IsClientInRoom=false after reporting out-of-room.");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                    SetPrivate(existingNetMgr, "isConnected", prevConnected);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_RoomPresenceTimeoutEvictsGhostClientFromHostRoom()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool prevConnected = existingNetMgr != null && existingNetMgr.IsConnected;
            bool assignedTempInstance = false;
            try
            {
                NetworkConnectionManager netMgr = existingNetMgr;
                if (netMgr == null)
                {
                    var netGo = new GameObject("Test_NetMgr_PresenceTimeout");
                    created.Add(netGo);
                    netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                SetPrivate(netMgr, "currentRole", NetworkRole.Host);
                SetPrivate(netMgr, "isConnected", true);

                var handleConn = typeof(NetworkConnectionManager).GetMethod("HandleClientConnected", BindingFlags.Instance | BindingFlags.NonPublic);
                handleConn.Invoke(netMgr, new object[] { 2UL });
                Assert(netMgr.IsClientInRoom(2UL), "Client 2 must be in room after connecting.");

                // Age LastVerifiedUnscaledTime past ClientPresenceTimeoutSeconds
                var dictField = typeof(NetworkConnectionManager).GetField("_clientRoomPresences", BindingFlags.Instance | BindingFlags.NonPublic);
                var dictObj = dictField.GetValue(netMgr) as System.Collections.IDictionary;
                var entryType = dictField.FieldType.GetGenericArguments()[1];
                var staleEntry = Activator.CreateInstance(entryType);
                entryType.GetField("IsInRoom").SetValue(staleEntry, true);
                entryType.GetField("LastVerifiedUnscaledTime").SetValue(staleEntry, Time.unscaledTime - 10f);
                dictObj[2UL] = staleEntry;

                netMgr.PruneTimedOutRoomClients();
                Assert(!netMgr.IsClientInRoom(2UL), "Ghost client 2 must be evicted from room after presence timeout.");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                    SetPrivate(existingNetMgr, "isConnected", prevConnected);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_DuplicateNetworkConnectionManagerDestroyDoesNotDisconnectLiveSession()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool prevConnected = existingNetMgr != null && existingNetMgr.IsConnected;
            bool prevInRoom = existingNetMgr != null && existingNetMgr.IsLocalPlayerInRoom;
            bool assignedTempInstance = false;
            try
            {
                NetworkConnectionManager liveNetMgr = existingNetMgr;
                if (liveNetMgr == null)
                {
                    var liveGo = new GameObject("Test_LiveNetMgr");
                    created.Add(liveGo);
                    liveNetMgr = liveGo.AddComponent<NetworkConnectionManager>();
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, liveNetMgr);
                    assignedTempInstance = true;
                }

                SetPrivate(liveNetMgr, "currentRole", NetworkRole.Client);
                SetPrivate(liveNetMgr, "isConnected", true);
                liveNetMgr.IsLocalPlayerInRoom = true;

                var dupGo = new GameObject("Test_DuplicateNetMgr");
                created.Add(dupGo);
                var dupMgr = dupGo.AddComponent<NetworkConnectionManager>();
                var onDestroyMethod = typeof(NetworkConnectionManager).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
                onDestroyMethod.Invoke(dupMgr, null);

                Assert(NetworkConnectionManager.Instance == liveNetMgr, "Duplicate OnDestroy must NOT clear live NetworkConnectionManager.Instance!");
                Assert(liveNetMgr.CurrentRole == NetworkRole.Client, "Duplicate OnDestroy must NOT reset live Client role!");
                Assert(liveNetMgr.IsConnected, "Duplicate OnDestroy must NOT disconnect live Client!");
                Assert(liveNetMgr.IsLocalPlayerInRoom, "Duplicate OnDestroy must NOT clear IsLocalPlayerInRoom!");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                    SetPrivate(existingNetMgr, "isConnected", prevConnected);
                    existingNetMgr.IsLocalPlayerInRoom = prevInRoom;
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void AssertMapsIdentical(GameplayMap expected, GameplayMap actual, string context)
        {
            Assert(expected != null && actual != null, $"{context}: Expected and actual maps must both be non-null.");
            Assert(expected.totalLayers == actual.totalLayers, $"{context}: totalLayers mismatch ({expected.totalLayers} vs {actual.totalLayers}).");
            for (int layer = 0; layer < expected.totalLayers; layer++)
            {
                var expNodes = expected.GetLayer(layer);
                var actNodes = actual.GetLayer(layer);
                Assert(expNodes.Count == actNodes.Count, $"{context}: Floor {layer + 1} node count mismatch ({expNodes.Count} vs {actNodes.Count}).");
                for (int i = 0; i < expNodes.Count; i++)
                {
                    var e = expNodes[i];
                    var a = actNodes[i];
                    Assert(e.id == a.id, $"{context}: Node id mismatch at F{layer + 1}[{i}] ({e.id} vs {a.id}).");
                    Assert(e.layer == a.layer && e.column == a.column, $"{context}: Node coords mismatch for {e.id}.");
                    Assert(e.roomType == a.roomType, $"{context}: RoomType mismatch for {e.id} ({e.roomType} vs {a.roomType}).");
                    Assert(e.outNodeIds.Count == a.outNodeIds.Count, $"{context}: Edge count mismatch for {e.id} ({e.outNodeIds.Count} vs {a.outNodeIds.Count}).");
                    for (int edge = 0; edge < e.outNodeIds.Count; edge++)
                    {
                        Assert(e.outNodeIds[edge] == a.outNodeIds[edge], $"{context}: Edge[{edge}] mismatch for {e.id} ({e.outNodeIds[edge]} vs {a.outNodeIds[edge]}).");
                    }
                }
            }
        }

        private static void Test_ServerBroadcastMapDataSyncsIdenticalMapToHostAndClient()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    asm.GetType("FishNet.Serializing.Generated.GeneratedWriters___Internal")?.GetMethod("InitializeOnce", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(null, null);
                    asm.GetType("FishNet.Serializing.Generated.GeneratedReaders___Internal")?.GetMethod("InitializeOnce", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(null, null);
                }

                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_MapBroadcast");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var hostGenGo = new GameObject("Test_HostMapGen");
                created.Add(hostGenGo);
                var hostGen = hostGenGo.AddComponent<MapGenerator>();
                hostGen.Seed = 777123;
                var hostMap = hostGen.GenerateMap();
                string packed = hostMap.SerializeToPackedString();
                Assert(!string.IsNullOrEmpty(packed), "Serialized PackedMapData must not be empty.");

                var outgoing = new MapStateBroadcast
                {
                    MapSeed = 777123,
                    IsMapOpen = true,
                    CurrentNodeId = string.Empty,
                    CurrentFloor = 0,
                    RemainingTimer = 30f,
                    PendingNodeId = string.Empty,
                    ResolvedRoomTypeCode = 0,
                    PackedMapData = packed
                };

                var writer = WriterPool.Retrieve();
                writer.Write(outgoing);
                var segment = writer.GetArraySegment();
                var reader = ReaderPool.Retrieve(segment, null);
                var roundtripped = reader.Read<MapStateBroadcast>();
                WriterPool.Store(writer);
                ReaderPool.Store(reader);

                Assert(roundtripped.PackedMapData == packed, "FishNet binary roundtrip must preserve PackedMapData identically.");

                // Client has NO MapGenerator (or different seed) and must still reconstruct the exact Server map
                var clientMapGo = new GameObject("Test_ClientMapUI_Broadcast", typeof(RectTransform), typeof(CanvasGroup));
                created.Add(clientMapGo);
                var clientUi = clientMapGo.AddComponent<MapSelectionUI>();
                SetPrivate(clientUi, "mapGenerator", null);

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);
                handleMsg.Invoke(clientUi, new object[] { roundtripped });

                AssertMapsIdentical(hostMap, clientUi.CurrentMap, "Server->Client PackedMapData sync");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_NewWaveCombatMatchAfterResetSyncsFreshServerMap()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_SecondMatchMap");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var hostGenGo = new GameObject("Test_HostGen_SecondMatch");
                created.Add(hostGenGo);
                var hostGen = hostGenGo.AddComponent<MapGenerator>();

                var clientGenGo = new GameObject("Test_ClientGen_SecondMatch");
                created.Add(clientGenGo);
                var clientGen = clientGenGo.AddComponent<MapGenerator>();
                clientGen.Seed = 999888; // Divergent local seed on client

                var clientMapGo = new GameObject("Test_ClientMapUI_SecondMatch", typeof(RectTransform), typeof(CanvasGroup));
                created.Add(clientMapGo);
                var clientUi = clientMapGo.AddComponent<MapSelectionUI>();
                SetPrivate(clientUi, "mapGenerator", clientGen);

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);

                // Match 1
                hostGen.Seed = 111111;
                var match1Map = hostGen.GenerateMap();
                handleMsg.Invoke(clientUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 111111,
                        IsMapOpen = true,
                        CurrentNodeId = string.Empty,
                        CurrentFloor = 0,
                        RemainingTimer = 30f,
                        PendingNodeId = string.Empty,
                        PackedMapData = match1Map.SerializeToPackedString()
                    }
                });
                AssertMapsIdentical(match1Map, clientUi.CurrentMap, "Match 1 sync");

                // Game Over -> return to Lobby -> ResetMapSession
                clientUi.ResetMapSession();
                Assert(clientUi.CurrentMap == null, "ResetMapSession must clear Client map.");

                // Enter Match 2 on Client: must NOT generate a rogue local map before Server broadcasts
                clientUi.InitializeMapForCombatScene();
                Assert(clientUi.CurrentMap == null, "Client InitializeMapForCombatScene must NOT generate a local map before Server broadcasts!");

                // Server generates Match 2 map and broadcasts it
                hostGen.Seed = 222222;
                var match2Map = hostGen.GenerateMap();
                handleMsg.Invoke(clientUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 222222,
                        IsMapOpen = true,
                        CurrentNodeId = string.Empty,
                        CurrentFloor = 0,
                        RemainingTimer = 30f,
                        PendingNodeId = string.Empty,
                        PackedMapData = match2Map.SerializeToPackedString()
                    }
                });

                AssertMapsIdentical(match2Map, clientUi.CurrentMap, "Match 2 fresh Server map sync");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_InactiveClientMapSelectionUIStillReceivesServerMapOnReplay()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            MapSelectionUI clientUi = null;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_InactiveMapReplay");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var hostGenGo = new GameObject("Test_HostGen_InactiveMapReplay");
                created.Add(hostGenGo);
                var hostGen = hostGenGo.AddComponent<MapGenerator>();
                hostGen.Seed = 333444;
                var hostMap = hostGen.GenerateMap();

                // Simulate WaveCombat_Viet scene where MapSelectionUI starts INACTIVE (Awake has NOT run!)
                var clientMapGo = new GameObject("Test_InactiveClientMapUI", typeof(RectTransform), typeof(CanvasGroup));
                clientMapGo.SetActive(false);
                created.Add(clientMapGo);
                clientUi = clientMapGo.AddComponent<MapSelectionUI>();

                // Bootstrapper calls InitializeMapForCombatScene on the inactive MapSelectionUI
                clientUi.InitializeMapForCombatScene();
                Assert(clientUi.CurrentMap == null, "Inactive Client MapSelectionUI must NOT generate a local map before Server broadcasts.");

                // Fire NetworkActionDispatcher.OnMapStateUpdated (proving inactive MapSelectionUI subscribed!)
                var evtField = typeof(NetworkActionDispatcher).GetField("OnMapStateUpdated", BindingFlags.Static | BindingFlags.NonPublic);
                var del = evtField?.GetValue(null) as Action<MapStateBroadcast>;
                Assert(del != null, "NetworkActionDispatcher.OnMapStateUpdated must have a subscriber after InitializeMapForCombatScene.");

                del.Invoke(new MapStateBroadcast
                {
                    MapSeed = 333444,
                    IsMapOpen = true,
                    CurrentNodeId = string.Empty,
                    CurrentFloor = 0,
                    RemainingTimer = 30f,
                    PendingNodeId = string.Empty,
                    PackedMapData = hostMap.SerializeToPackedString()
                });

                Assert(clientUi.gameObject.activeSelf && clientUi.IsMapOpen, "Inactive Client MapSelectionUI must activate and open when Server broadcasts MapStateBroadcast!");
                AssertMapsIdentical(hostMap, clientUi.CurrentMap, "Inactive Client Replay Map Sync");
            }
            finally
            {
                if (clientUi != null)
                {
                    typeof(MapSelectionUI).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(clientUi, null);
                }
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ClientMapAutoClosesWhenHostEntersFirstNodeOrCombatEnemiesSpawn()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            MapSelectionUI mapUi = null;
            NetworkCombatBridge bridge = null;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Client);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_AutoCloseMap");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Client);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var hostGenGo = new GameObject("Test_HostGen_AutoCloseMap");
                created.Add(hostGenGo);
                var hostGen = hostGenGo.AddComponent<MapGenerator>();
                hostGen.Seed = 555666;
                var hostMap = hostGen.GenerateMap();
                string packed = hostMap.SerializeToPackedString();
                string firstNodeId = hostMap.GetLayer(0)[0].id;

                var mapGo = new GameObject("Test_ClientMapUI_AutoClose", typeof(RectTransform), typeof(CanvasGroup));
                created.Add(mapGo);
                mapUi = mapGo.AddComponent<MapSelectionUI>();
                mapUi.EnsureInitializedAndSubscribed();

                var handleMsg = typeof(MapSelectionUI).GetMethod("HandleClientMapStateUpdated", BindingFlags.Instance | BindingFlags.NonPublic);
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 555666,
                        IsMapOpen = true,
                        CurrentNodeId = string.Empty,
                        CurrentFloor = 0,
                        RemainingTimer = 30f,
                        PackedMapData = packed
                    }
                });
                Assert(mapUi.IsMapOpen, "Client Map must be open initially.");

                // Part A: Even if _wasMapOpenFromHost was false, IsMapOpen=false while _isMapOpen==true must close Map
                SetPrivate(mapUi, "_wasMapOpenFromHost", false);
                handleMsg.Invoke(mapUi, new object[]
                {
                    new MapStateBroadcast
                    {
                        MapSeed = 555666,
                        IsMapOpen = false,
                        CurrentNodeId = firstNodeId,
                        CurrentFloor = 1,
                        RemainingTimer = 0f,
                        PackedMapData = packed
                    }
                });
                Assert(!mapUi.IsMapOpen && !mapUi.gameObject.activeSelf, "Client Map must close when Host selects first node!");

                // Part B: Even if Client missed IsMapOpen=false and Map is still open, living combat enemies in snapshot auto-close Map
                mapUi.SetMapVisible(true, 20f);
                Assert(mapUi.IsMapOpen && mapUi.gameObject.activeSelf, "Client Map reopened for self-healing test.");

                var bridgeGo = new GameObject("Test_Bridge_AutoCloseMap");
                created.Add(bridgeGo);
                bridge = bridgeGo.AddComponent<NetworkCombatBridge>();
                bridge.ApplySnapshot(new GameSnapshotDto
                {
                    ServerTick = 10,
                    ServerTime = 1f,
                    Enemies = new[]
                    {
                        new EnemyNetworkDto { EntityId = "enemy_0", EnemyName = "Goblin", CurrentHp = 40, MaxHp = 40, IsAlive = true }
                    }
                });

                Assert(!mapUi.IsMapOpen && !mapUi.gameObject.activeSelf, "Client Map must auto-close when living combat enemies appear in snapshot!");
            }
            finally
            {
                CleanupBridgeRemotes(bridge);
                if (mapUi != null)
                {
                    typeof(MapSelectionUI).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mapUi, null);
                }
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_ChildVisualAnimatorDoesNotDriftFromHealthBarOnSlotAssignAndHit()
        {
            var created = new List<UnityEngine.Object>();
            NetworkCombatBridge bridge = null;
            try
            {
                var playerGo = new GameObject("Test_PlayerRoot_NoDrift");
                created.Add(playerGo);
                var playerEntity = playerGo.AddComponent<PlayerCombatEntity>();
                playerEntity.SetEntityInfo("player_1", "ClientHero");
                playerEntity.SetHealthDirectly(100, forceNotify: false);

                var visualGo = new GameObject("Visual");
                visualGo.transform.SetParent(playerGo.transform, false);
                visualGo.transform.localPosition = Vector3.zero;
                visualGo.AddComponent<SpriteRenderer>();
                var childAnim = visualGo.AddComponent<EntityVisualAnimator>();
                typeof(EntityVisualAnimator).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(childAnim, null);

                var bridgeGo = new GameObject("Test_Bridge_NoDrift");
                created.Add(bridgeGo);
                bridge = bridgeGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(bridge, "localPlayerEntity", playerEntity);
                bridge.SetLocalClientId(1);

                bridge.ApplySnapshot(new GameSnapshotDto
                {
                    ServerTick = 1,
                    ServerTime = 1f,
                    Players = new[]
                    {
                        new PlayerNetworkDto { ClientId = 0, EntityId = "player_0", PlayerName = "HostHero", CurrentHp = 100, MaxHp = 100 },
                        new PlayerNetworkDto { ClientId = 1, EntityId = "player_1", PlayerName = "ClientHero", CurrentHp = 88, MaxHp = 100 }
                    }
                });

                Assert(Vector3.Distance(playerGo.transform.position, NetworkCombatBridge.PartySlots[1]) < 0.01f, "Player root must be positioned at PartySlots[1].");

                childAnim.PlayHitReaction();
                childAnim.ResetVisualState();

                Assert(Vector3.Distance(visualGo.transform.localPosition, Vector3.zero) < 0.01f,
                    $"Child VisualAnimator must stay at localPosition (0,0,0) relative to root/healthbar, but drifted to {visualGo.transform.localPosition}!");
            }
            finally
            {
                CleanupBridgeRemotes(bridge);
                if (bridge != null) bridge.ResetCombatSceneState();
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void Test_PackOpeningViewLocksNodeTransitionImmediatelyAndAcrossDeckBuilder()
        {
            var created = new List<UnityEngine.Object>();
            var existingNetMgr = NetworkConnectionManager.Instance;
            NetworkRole prevRole = existingNetMgr != null ? existingNetMgr.CurrentRole : NetworkRole.None;
            bool assignedTempInstance = false;
            try
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", NetworkRole.Host);
                }
                else
                {
                    var netGo = new GameObject("Test_NetMgr_PackLock");
                    created.Add(netGo);
                    var netMgr = netGo.AddComponent<NetworkConnectionManager>();
                    SetPrivate(netMgr, "currentRole", NetworkRole.Host);
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, netMgr);
                    assignedTempInstance = true;
                }

                var dispGo = new GameObject("Test_Dispatcher_PackLock");
                created.Add(dispGo);
                var disp = dispGo.AddComponent<NetworkActionDispatcher>();
                typeof(NetworkActionDispatcher).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, disp);

                var packGo = new GameObject("Test_PackView_Lock", typeof(RectTransform), typeof(CanvasGroup));
                created.Add(packGo);
                var packView = packGo.AddComponent<PackOpeningView>();
                SetBasePrivate(packView, "viewId", "PackOpeningView");

                var onBeforeShow = typeof(PackOpeningView).GetMethod("OnBeforeShow", BindingFlags.Instance | BindingFlags.NonPublic);
                var onBeforeHide = typeof(PackOpeningView).GetMethod("OnBeforeHide", BindingFlags.Instance | BindingFlags.NonPublic);

                onBeforeShow.Invoke(packView, new object[] { null });
                Assert(disp.IsAnyPlayerEditingDeck, "Node transition lock must be active immediately when PackOpeningView opens.");

                SetPrivate(packView, "_isTransitioningToDeckBuilder", true);
                onBeforeHide.Invoke(packView, null);
                Assert(disp.IsAnyPlayerEditingDeck, "Node transition lock must stay active during PackOpeningView -> DeckBuilderView transition.");

                SetPrivate(packView, "_isTransitioningToDeckBuilder", false);
                onBeforeHide.Invoke(packView, null);
                Assert(!disp.IsAnyPlayerEditingDeck, "Node transition lock must release when PackOpeningView closes without DeckBuilderView.");
            }
            finally
            {
                if (existingNetMgr != null)
                {
                    SetPrivate(existingNetMgr, "currentRole", prevRole);
                }
                else if (assignedTempInstance)
                {
                    typeof(NetworkConnectionManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)?.SetValue(null, null);
                }
                foreach (var obj in created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private static void CleanupBridgeRemotes(NetworkCombatBridge bridge)
        {
            if (bridge == null || bridge.RemotePlayers == null) return;
            foreach (var kvp in bridge.RemotePlayers)
            {
                if (kvp.Value != null && kvp.Value.gameObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(kvp.Value.gameObject);
                }
            }
        }

        private static string GetTmpText(EntityWorldHealthBarUI ui)
        {
            if (ui == null) return null;
            var field = typeof(EntityWorldHealthBarUI).GetField("nameText", BindingFlags.NonPublic | BindingFlags.Instance);
            var tmp = field?.GetValue(ui) as TextMeshProUGUI;
            return tmp != null ? tmp.text : null;
        }

        private static void SetBasePrivate(object target, string fieldName, object value)
        {
            var t = target.GetType();
            while (t != null)
            {
                var field = t.GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
                t = t.BaseType;
            }
        }

        private static void SetPrivate(object target, string fieldName, object value)
        {
            var field = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
            field?.SetValue(target, value);
        }

        /// <summary>
        /// Regression Test #29:
        /// Player 1 (Valeria, LeaderIndex=0) and Player 2 (Ignis, LeaderIndex=1) must each see
        /// the remote teammate with that teammate's own Leader AnimatorController, not a clone of
        /// the local player's AnimatorController.
        /// </summary>
        private static void Test_RemotePlayerReceivesOwnLeaderAnimatorControllerNotLocalClone()
        {
            var valeriaDeck = SelectedDeckHolder.GetPrebuiltDeck(0);
            var ignisDeck = SelectedDeckHolder.GetPrebuiltDeck(1);
            Assert(valeriaDeck != null && valeriaDeck.LeaderCard != null && valeriaDeck.LeaderCard.AnimatorController != null,
                "Expected Deck_Valeria with assigned AnimatorController.");
            Assert(ignisDeck != null && ignisDeck.LeaderCard != null && ignisDeck.LeaderCard.AnimatorController != null,
                "Expected Deck_Ignis with assigned AnimatorController.");

            var valeriaCtrl = valeriaDeck.LeaderCard.AnimatorController;
            var ignisCtrl = ignisDeck.LeaderCard.AnimatorController;
            Assert(valeriaCtrl != ignisCtrl, "Valeria and Ignis must have distinct AnimatorControllers.");

            // 1. Verify PlayerSessionState -> GameSnapshotDto carries LeaderIndex
            var session = new HostCombatSession();
            session.AddPlayer(0, "Overlord_VN", null, 200, "player_0", null);
            session.AddPlayer(1, "Overlord_Clone", null, 200, "player_1", null);
            session.GetPlayer(0).LeaderIndex = 0;
            session.GetPlayer(1).LeaderIndex = 1;

            var snap = session.GenerateSnapshot();
            Assert(snap.Players != null && snap.Players.Length == 2, "Snapshot must include both players.");
            Assert(snap.Players[0].LeaderIndex == 0 && snap.Players[1].LeaderIndex == 1,
                $"Expected LeaderIndex (0, 1) in snapshot, got ({snap.Players[0].LeaderIndex}, {snap.Players[1].LeaderIndex}).");

            // 2. Verify Host (local=Valeria) spawns Remote_Player_1 with Ignis controller
            var hostGo = new GameObject("Test_HostBridge_LeaderSync");
            var hostPlayerGo = new GameObject("Test_HostPlayer_LeaderSync");
            var hostVisualGo = new GameObject("Visual");
            hostVisualGo.transform.SetParent(hostPlayerGo.transform, false);
            try
            {
                var hostSr = hostVisualGo.AddComponent<SpriteRenderer>();
                var hostAnimComp = hostVisualGo.AddComponent<Animator>();
                hostAnimComp.runtimeAnimatorController = valeriaCtrl;
                var hostEva = hostVisualGo.AddComponent<EntityVisualAnimator>();
                SetPrivate(hostEva, "animator", hostAnimComp);
                SetPrivate(hostEva, "spriteRenderer", hostSr);

                var hostEntity = hostPlayerGo.AddComponent<PlayerCombatEntity>();
                var hostBridge = hostGo.AddComponent<NetworkCombatBridge>();
                SetPrivate(hostBridge, "localPlayerEntity", hostEntity);

                hostBridge.ApplySnapshot(snap);

                var remoteMapField = typeof(NetworkCombatBridge).GetField("_remotePlayers", BindingFlags.NonPublic | BindingFlags.Instance);
                var remoteMap = remoteMapField?.GetValue(hostBridge) as System.Collections.Generic.Dictionary<ulong, RemotePlayerCombatVisual>;
                RemotePlayerCombatVisual remoteP2 = null;
                Assert(remoteMap != null && remoteMap.TryGetValue(1, out remoteP2) && remoteP2 != null,
                    "Host bridge must spawn Remote_Player_1.");

                var remoteP2Anim = remoteP2.GetComponentInChildren<Animator>();
                Assert(remoteP2Anim != null && remoteP2Anim.runtimeAnimatorController == ignisCtrl,
                    $"Host must render Remote_Player_1 with Ignis controller ({ignisCtrl.name}), got {(remoteP2Anim?.runtimeAnimatorController?.name ?? "null")}.");

                CleanupBridgeRemotes(hostBridge);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
                UnityEngine.Object.DestroyImmediate(hostPlayerGo);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
