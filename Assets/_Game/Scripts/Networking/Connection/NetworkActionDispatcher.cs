using System;
using UnityEngine;
using FishNet;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Transporting;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Connection
{
    public struct RegisterHandBroadcast : IBroadcast
    {
        public string[] CardIds;
        public string[] InstanceIds;
        public float[] Cooldowns;
    }

    public struct PlayCardBroadcast : IBroadcast
    {
        public PlayCardAction Action;
    }

    public struct ActionRejectedBroadcast : IBroadcast
    {
        public string Reason;
    }

    public struct SnapshotBroadcast : IBroadcast
    {
        public GameSnapshotDto Snapshot;
    }

    public struct RoomMembersBroadcast : IBroadcast
    {
        public ulong[] ClientIds;
    }

    public struct DeckSelectionBroadcast : IBroadcast
    {
        public int LeaderIndex;
        public bool IsReady;
        public string PlayerName;
        public string PackedDeckCardIds;
    }

    public struct SyncDeckSelectionsBroadcast : IBroadcast
    {
        public ulong[] ClientIds;
        public int[] LeaderIndices;
        public bool[] ReadyStates;
        public string PackedPlayerNames;
    }

    public struct RequestStateBroadcast : IBroadcast
    {
        public byte RequestType; // 0 = RoomMembers, 1 = DeckSelections, 2 = SummonEnemy, 3 = MapState, 4 = Snapshot
        public int IntParam;
    }

    public struct MapStateBroadcast : IBroadcast
    {
        public int MapSeed;
        public bool IsMapOpen;
        public string CurrentNodeId;
        public int CurrentFloor;
        public float RemainingTimer;
        public string PendingNodeId;
        public int ResolvedRoomTypeCode; // 0 = unset (use node.roomType), > 0 = (RoomType)(ResolvedRoomTypeCode - 1)
        public string PackedMapData;
    }

    public struct DeckEditingStatusBroadcast : IBroadcast
    {
        public ulong ClientId;
        public bool IsEditing;
    }

    public struct SyncDeckEditingStatusBroadcast : IBroadcast
    {
        public ulong[] EditingClientIds;
    }

    public struct RoomPresenceBroadcast : IBroadcast
    {
        public ulong ClientId;
        public bool IsInRoom;
    }

    /// <summary>
    /// Quản lý giao tiếp mạng giữa Client và Host bằng FishNet IBroadcast (Auto-Serialized Binary).
    /// </summary>
    public class NetworkActionDispatcher : MonoBehaviour
    {
        public static NetworkActionDispatcher Instance { get; private set; }

        [SerializeField] private NetworkCombatBridge combatBridge;

        public static event Action<ulong[]> OnRoomMembersUpdated;
        public static event Action<ulong[], int[], bool[]> OnDeckSelectionsUpdated;
        public static event Action<MapStateBroadcast> OnMapStateUpdated;
        public static event Action OnMapStateRequested;
        public static event Action<ulong[]> OnDeckEditingStatusChanged;

        private readonly System.Collections.Generic.HashSet<ulong> _serverEditingPlayerIds = new System.Collections.Generic.HashSet<ulong>();
        private readonly System.Collections.Generic.HashSet<ulong> _activeEditingPlayerIds = new System.Collections.Generic.HashSet<ulong>();
        private bool _hasCachedMapState = false;
        private MapStateBroadcast _latestMapState;

        public System.Collections.Generic.IReadOnlyCollection<ulong> ActiveEditingPlayerIds => _activeEditingPlayerIds;
        public bool IsAnyPlayerEditingDeck => _activeEditingPlayerIds.Count > 0;
        public bool HasCachedMapState => _hasCachedMapState;
        public MapStateBroadcast LatestMapState => _latestMapState;

        private bool _broadcastsRegistered = false;

        private bool IsHost => NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsHost;
        public bool IsReady => NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsNetworkActive;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(gameObject);
                }
            }
            else if (Instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }
                else
                {
                    DestroyImmediate(gameObject);
                }
                return;
            }

            if (combatBridge == null)
            {
                combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            }

            EnsureBroadcastsRegistered();
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsureBroadcastsRegistered();
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Start()
        {
            if (combatBridge == null)
            {
                combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            }
            EnsureBroadcastsRegistered();
        }

        public void EnsureBroadcastsRegistered()
        {
            if (_broadcastsRegistered) return;
            var nm = InstanceFinder.NetworkManager;
            if (nm == null || !nm.Initialized) return;

            _broadcastsRegistered = true;

            nm.ServerManager.RegisterBroadcast<RegisterHandBroadcast>(OnServerRegisterHand, false);
            nm.ServerManager.RegisterBroadcast<PlayCardBroadcast>(OnServerPlayCard, false);
            nm.ServerManager.RegisterBroadcast<DeckSelectionBroadcast>(OnServerDeckSelection, false);
            nm.ServerManager.RegisterBroadcast<RequestStateBroadcast>(OnServerRequestState, false);
            nm.ServerManager.RegisterBroadcast<DeckEditingStatusBroadcast>(OnServerDeckEditingStatus, false);
            nm.ServerManager.RegisterBroadcast<RoomPresenceBroadcast>(OnServerRoomPresence, false);

            nm.ClientManager.RegisterBroadcast<SnapshotBroadcast>(OnClientSnapshot);
            nm.ClientManager.RegisterBroadcast<ActionRejectedBroadcast>(OnClientActionRejected);
            nm.ClientManager.RegisterBroadcast<RoomMembersBroadcast>(OnClientRoomMembers);
            nm.ClientManager.RegisterBroadcast<SyncDeckSelectionsBroadcast>(OnClientSyncDeckSelections);
            nm.ClientManager.RegisterBroadcast<MapStateBroadcast>(OnClientMapState);
            nm.ClientManager.RegisterBroadcast<SyncDeckEditingStatusBroadcast>(OnClientSyncDeckEditingStatus);
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (combatBridge == null)
            {
                combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            }
            var manager = NetworkConnectionManager.Instance;
            if (combatBridge != null && manager != null && manager.IsNetworkActive)
            {
                combatBridge.SetLocalClientId(manager.LocalClientId);
            }
            if (!IsHost && IsReady)
            {
                RequestSnapshot();
            }
        }

        public void RegisterClientHandToServer()
        {
            if (IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();

            var deckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
            if (deckCtrl != null && deckCtrl.DeckSystem != null && deckCtrl.DeckSystem.Hand != null && deckCtrl.DeckSystem.Hand.Count > 0)
            {
                var hand = deckCtrl.DeckSystem.Hand;
                var cardIds = new string[hand.Count];
                var instanceIds = new string[hand.Count];
                var cooldowns = new float[hand.Count];
                for (int i = 0; i < hand.Count; i++)
                {
                    cardIds[i] = hand[i]?.Data != null ? (!string.IsNullOrEmpty(hand[i].Data.CardId) ? hand[i].Data.CardId : hand[i].Data.CardName) : string.Empty;
                    instanceIds[i] = hand[i]?.RuntimeInstanceId ?? string.Empty;
                    cooldowns[i] = hand[i] != null ? hand[i].CurrentInitialCooldown : 0f;
                }

                InstanceFinder.ClientManager?.Broadcast(new RegisterHandBroadcast
                {
                    CardIds = cardIds,
                    InstanceIds = instanceIds,
                    Cooldowns = cooldowns
                });
            }
        }

        private void OnServerRegisterHand(NetworkConnection sender, RegisterHandBroadcast msg, Channel channel)
        {
            ulong senderClientId = (ulong)Mathf.Max(0, sender.ClientId);
            var hostSession = NetworkConnectionManager.Instance?.HostSession;
            if (hostSession != null)
            {
                string[] cardIds = msg.CardIds ?? Array.Empty<string>();
                string[] instanceIds = msg.InstanceIds ?? Array.Empty<string>();
                hostSession.RegisterClientHand(senderClientId, cardIds, instanceIds, msg.Cooldowns);
                Debug.Log($"<color=#55ff55>[NetworkActionDispatcher] Host registered {cardIds.Length} cards for Client {senderClientId}.</color>");

                var snapshot = hostSession.GenerateSnapshot();
                HandleServerSnapshotGenerated(snapshot);
            }
        }

        public void RequestRoomMembers()
        {
            EnsureBroadcastsRegistered();
            if (IsHost)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    BroadcastRoomMembers(manager.GetConnectedClientIds().ToArray());
                }
            }
            else if (IsReady)
            {
                InstanceFinder.ClientManager?.Broadcast(new RequestStateBroadcast { RequestType = 0 });
            }
        }

        public void RequestSummonEnemy(int tier)
        {
            EnsureBroadcastsRegistered();
            if (IsHost)
            {
                Game.Gameplay.Combat.EnemyWaveManager.Instance?.RequestSummon((Game.Core.Entities.EnemyTier)tier);
            }
            else if (IsReady)
            {
                InstanceFinder.ClientManager?.Broadcast(new RequestStateBroadcast { RequestType = 2, IntParam = tier });
            }
        }

        private void OnServerRequestState(NetworkConnection sender, RequestStateBroadcast msg, Channel channel)
        {
            if (msg.RequestType == 0)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    BroadcastRoomMembers(manager.GetConnectedClientIds().ToArray());
                }
            }
            else if (msg.RequestType == 1)
            {
                BroadcastCurrentDeckSelections();
            }
            else if (msg.RequestType == 2)
            {
                Game.Gameplay.Combat.EnemyWaveManager.Instance?.RequestSummon((Game.Core.Entities.EnemyTier)msg.IntParam);
            }
            else if (msg.RequestType == 3)
            {
                OnMapStateRequested?.Invoke();
            }
            else if (msg.RequestType == 4)
            {
                var hostSession = NetworkConnectionManager.Instance?.HostSession;
                if (hostSession != null)
                {
                    var snapshot = hostSession.GenerateSnapshot();
                    HandleServerSnapshotGenerated(snapshot);
                }
            }
        }

        public void RequestSnapshot()
        {
            EnsureBroadcastsRegistered();
            if (!IsHost && IsReady)
            {
                InstanceFinder.ClientManager?.Broadcast(new RequestStateBroadcast { RequestType = 4 });
            }
        }

        public void RequestMapState()
        {
            EnsureBroadcastsRegistered();
            if (!IsHost && IsReady)
            {
                InstanceFinder.ClientManager?.Broadcast(new RequestStateBroadcast { RequestType = 3 });
            }
        }

        public void BroadcastMapState(int mapSeed, bool isMapOpen, string currentNodeId, int currentFloor, float remainingTimer, string pendingNodeId = "", int resolvedRoomTypeCode = 0, string packedMapData = "")
        {
            if (!IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();
            InstanceFinder.ServerManager?.Broadcast(new MapStateBroadcast
            {
                MapSeed = mapSeed,
                IsMapOpen = isMapOpen,
                CurrentNodeId = currentNodeId ?? string.Empty,
                CurrentFloor = currentFloor,
                RemainingTimer = remainingTimer,
                PendingNodeId = pendingNodeId ?? string.Empty,
                ResolvedRoomTypeCode = resolvedRoomTypeCode,
                PackedMapData = packedMapData ?? string.Empty
            }, false);
        }

        private void OnClientMapState(MapStateBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            _latestMapState = msg;
            _hasCachedMapState = true;
            OnMapStateUpdated?.Invoke(msg);
        }

        public void ClearCombatSessionState()
        {
            _hasCachedMapState = false;
            _latestMapState = default;
            ClearAllDeckEditingStatuses();
        }

        public void SendPlayCardAction(PlayCardAction action)
        {
            EnsureBroadcastsRegistered();
            if (IsHost)
            {
                ProcessActionOnHost(action, 0, null);
            }
            else if (IsReady)
            {
                InstanceFinder.ClientManager?.Broadcast(new PlayCardBroadcast { Action = action });
            }
        }

        private void OnServerPlayCard(NetworkConnection sender, PlayCardBroadcast msg, Channel channel)
        {
            ulong senderClientId = (ulong)Mathf.Max(0, sender.ClientId);
            ProcessActionOnHost(msg.Action, senderClientId, sender);
        }

        private void ProcessActionOnHost(IGameAction action, ulong clientId, NetworkConnection senderConn)
        {
            var hostSession = NetworkConnectionManager.Instance?.HostSession;
            if (hostSession == null) return;

            bool success = hostSession.ProcessAction(action, clientId, out var valResult);
            if (!success)
            {
                Debug.LogWarning($"[NetworkActionDispatcher] Action from Client {clientId} REJECTED: {valResult.Reason}");
                if (senderConn != null && clientId != 0)
                {
                    InstanceFinder.ServerManager?.Broadcast(senderConn, new ActionRejectedBroadcast { Reason = valResult.Reason }, false);
                }
                else
                {
                    if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
                    combatBridge?.NotifyActionRejected(valResult.Reason);
                }
            }
        }

        private void OnClientActionRejected(ActionRejectedBroadcast msg, Channel channel)
        {
            if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            combatBridge?.NotifyActionRejected(msg.Reason);
        }

        public void HandleServerSnapshotGenerated(GameSnapshotDto snapshot)
        {
            if (!IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();
            InstanceFinder.ServerManager?.Broadcast(new SnapshotBroadcast { Snapshot = snapshot }, false);
        }

        private void OnClientSnapshot(SnapshotBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            combatBridge?.ApplySnapshot(msg.Snapshot);
        }

        public void BroadcastRoomMembers(ulong[] clientIds)
        {
            if (!IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();
            NetworkConnectionManager.Instance?.SetSyncedRoomMembers(clientIds);
            OnRoomMembersUpdated?.Invoke(clientIds);
            InstanceFinder.ServerManager?.Broadcast(new RoomMembersBroadcast { ClientIds = clientIds }, false);
        }

        private void OnClientRoomMembers(RoomMembersBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            NetworkConnectionManager.Instance?.SetSyncedRoomMembers(msg.ClientIds);
            OnRoomMembersUpdated?.Invoke(msg.ClientIds);
        }

        public void SubmitLocalIdentityAndDeck(bool isReady = true)
        {
            var manager = NetworkConnectionManager.Instance;
            ulong myId = manager != null ? manager.LocalClientId : 0;
            int leaderIndex = UnityEngine.PlayerPrefs.GetInt("Lobby_SelectedLeaderIndex", 0);

            if (Game.Core.Deck.SelectedDeckHolder.SelectedLeader != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    var prebuilt = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(i);
                    if (prebuilt != null && prebuilt.LeaderCard == Game.Core.Deck.SelectedDeckHolder.SelectedLeader)
                    {
                        leaderIndex = i;
                        break;
                    }
                }
            }

            string playerName = Game.Core.Settings.GameSettingsManager.GetPlayerName(NetworkConnectionManager.IsParrelSyncClone());
            string[] cardIds = ExtractSelectedDeckCardIds(leaderIndex);
            SubmitDeckSelection(myId, leaderIndex, isReady, playerName, cardIds);
        }

        private static string[] ExtractSelectedDeckCardIds(int leaderIndex)
        {
            var sourceCards = Game.Core.Deck.SelectedDeckHolder.SelectedCards;
            if (sourceCards == null || sourceCards.Count == 0)
            {
                var prebuilt = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(leaderIndex);
                sourceCards = prebuilt != null ? prebuilt.Cards : null;
            }

            if (sourceCards == null || sourceCards.Count == 0)
            {
                return Array.Empty<string>();
            }

            var ids = new System.Collections.Generic.List<string>(sourceCards.Count);
            for (int i = 0; i < sourceCards.Count; i++)
            {
                var c = sourceCards[i];
                if (c != null)
                {
                    ids.Add(!string.IsNullOrEmpty(c.CardId) ? c.CardId : c.CardName);
                }
            }
            return ids.ToArray();
        }

        public void SubmitDeckSelection(ulong clientId, int leaderIndex, bool isReady, string playerName = null, string[] deckCardIds = null)
        {
            EnsureBroadcastsRegistered();
            string resolvedName = !string.IsNullOrWhiteSpace(playerName)
                ? playerName.Trim()
                : Game.Core.Settings.GameSettingsManager.GetPlayerName(NetworkConnectionManager.IsParrelSyncClone());
            string[] resolvedDeckIds = (deckCardIds != null && deckCardIds.Length > 0)
                ? deckCardIds
                : ExtractSelectedDeckCardIds(leaderIndex);

            if (IsHost)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(leaderIndex);
                    manager.SetPlayerSelection(clientId, leaderIndex, lId, isReady, resolvedName, resolvedDeckIds);
                    ApplySelectionToHostSession(clientId);
                    BroadcastCurrentDeckSelections();
                }
            }
            else if (IsReady)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(leaderIndex);
                    manager.SetPlayerSelection(clientId, leaderIndex, lId, isReady, resolvedName, resolvedDeckIds);
                }

                InstanceFinder.ClientManager?.Broadcast(new DeckSelectionBroadcast
                {
                    LeaderIndex = leaderIndex,
                    IsReady = isReady,
                    PlayerName = resolvedName,
                    PackedDeckCardIds = resolvedDeckIds != null ? string.Join(";", resolvedDeckIds) : string.Empty
                });
            }
        }

        private void OnServerDeckSelection(NetworkConnection sender, DeckSelectionBroadcast msg, Channel channel)
        {
            ulong senderId = (ulong)Mathf.Max(0, sender.ClientId);
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(msg.LeaderIndex);
                string[] deckIds = string.IsNullOrEmpty(msg.PackedDeckCardIds)
                    ? Array.Empty<string>()
                    : msg.PackedDeckCardIds.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                manager.SetPlayerSelection(senderId, msg.LeaderIndex, lId, msg.IsReady, msg.PlayerName, deckIds);
                ApplySelectionToHostSession(senderId);
                BroadcastCurrentDeckSelections();
            }
        }

        private void ApplySelectionToHostSession(ulong clientId)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager == null || manager.HostSession == null) return;

            var sessionPlayer = manager.HostSession.GetPlayer(clientId);
            if (sessionPlayer == null) return;

            sessionPlayer.PlayerName = manager.ResolvePlayerDisplayName(clientId);

            if (clientId != 0)
            {
                var cards = manager.ResolvePlayerDeckCards(clientId);
                if (cards != null && cards.Count > 0 && (sessionPlayer.DeckSystem == null || sessionPlayer.DeckSystem.HandCount == 0 || !manager.IsInCombatScene))
                {
                    if (sessionPlayer.DeckSystem == null)
                    {
                        sessionPlayer.DeckSystem = new Game.Core.Deck.CardDeckSystem();
                    }
                    sessionPlayer.DeckSystem.Initialize(cards, startingHand: 5, maxHand: 5);
                }
            }

            if (manager.IsInCombatScene)
            {
                var snapshot = manager.HostSession.GenerateSnapshot();
                HandleServerSnapshotGenerated(snapshot);
            }
        }

        public void RequestDeckSelections()
        {
            EnsureBroadcastsRegistered();
            if (IsHost)
            {
                BroadcastCurrentDeckSelections();
            }
            else if (IsReady)
            {
                InstanceFinder.ClientManager?.Broadcast(new RequestStateBroadcast { RequestType = 1 });
            }
        }

        private void BroadcastCurrentDeckSelections()
        {
            if (!IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();

            var manager = NetworkConnectionManager.Instance;
            if (manager == null) return;

            var selections = manager.PlayerSelections;
            var connected = manager.GetConnectedClientIds();

            var cIds = new ulong[connected.Count];
            var lIndices = new int[connected.Count];
            var rStates = new bool[connected.Count];
            var pNames = new string[connected.Count];

            for (int i = 0; i < connected.Count; i++)
            {
                ulong id = connected[i];
                cIds[i] = id;
                if (selections.TryGetValue(id, out var sel))
                {
                    lIndices[i] = sel.LeaderIndex;
                    rStates[i] = sel.IsReady;
                    pNames[i] = manager.ResolvePlayerDisplayName(id);
                }
                else
                {
                    lIndices[i] = 0;
                    rStates[i] = false;
                    pNames[i] = manager.ResolvePlayerDisplayName(id);
                }
            }

            OnDeckSelectionsUpdated?.Invoke(cIds, lIndices, rStates);
            InstanceFinder.ServerManager?.Broadcast(new SyncDeckSelectionsBroadcast
            {
                ClientIds = cIds,
                LeaderIndices = lIndices,
                ReadyStates = rStates,
                PackedPlayerNames = string.Join("\n", pNames)
            }, false);
        }

        private void OnClientSyncDeckSelections(SyncDeckSelectionsBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && msg.ClientIds != null && msg.LeaderIndices != null && msg.ReadyStates != null)
            {
                string[] names = string.IsNullOrEmpty(msg.PackedPlayerNames)
                    ? Array.Empty<string>()
                    : msg.PackedPlayerNames.Split('\n');
                manager.SetSyncedRoomMembers(msg.ClientIds);
                for (int i = 0; i < msg.ClientIds.Length; i++)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(msg.LeaderIndices[i]);
                    string pName = i < names.Length ? names[i] : null;
                    manager.SetPlayerSelection(msg.ClientIds[i], msg.LeaderIndices[i], lId, msg.ReadyStates[i], pName);
                }
            }
            OnDeckSelectionsUpdated?.Invoke(msg.ClientIds, msg.LeaderIndices, msg.ReadyStates);
        }

        // =========================================================================
        // Deck Editing Status Sync (Multiplayer)
        // =========================================================================
        public void SubmitDeckEditingStatus(bool isEditing)
        {
            var manager = NetworkConnectionManager.Instance;
            ulong myId = manager != null ? manager.LocalClientId : 0;

            if (manager == null || !manager.IsNetworkActive)
            {
                // Solo / Offline mode
                _activeEditingPlayerIds.Clear();
                if (isEditing) _activeEditingPlayerIds.Add(0);
                ulong[] soloArray = isEditing ? new ulong[] { 0 } : System.Array.Empty<ulong>();
                OnDeckEditingStatusChanged?.Invoke(soloArray);
                return;
            }

            if (IsHost)
            {
                UpdateServerEditingPlayer(myId, isEditing);
            }
            else
            {
                InstanceFinder.ClientManager?.Broadcast(new DeckEditingStatusBroadcast
                {
                    ClientId = myId,
                    IsEditing = isEditing
                }, Channel.Reliable);
            }
        }

        private void OnServerDeckEditingStatus(NetworkConnection conn, DeckEditingStatusBroadcast msg, Channel channel)
        {
            ulong clientId = conn != null ? (ulong)conn.ClientId : msg.ClientId;
            UpdateServerEditingPlayer(clientId, msg.IsEditing);
        }

        private void UpdateServerEditingPlayer(ulong clientId, bool isEditing)
        {
            if (isEditing)
            {
                _serverEditingPlayerIds.Add(clientId);
            }
            else
            {
                _serverEditingPlayerIds.Remove(clientId);
            }

            ulong[] array = new ulong[_serverEditingPlayerIds.Count];
            _serverEditingPlayerIds.CopyTo(array);

            _activeEditingPlayerIds.Clear();
            foreach (var id in array) _activeEditingPlayerIds.Add(id);

            OnDeckEditingStatusChanged?.Invoke(array);

            InstanceFinder.ServerManager?.Broadcast(new SyncDeckEditingStatusBroadcast
            {
                EditingClientIds = array
            }, false);
        }

        private void OnClientSyncDeckEditingStatus(SyncDeckEditingStatusBroadcast msg, Channel channel)
        {
            _activeEditingPlayerIds.Clear();
            if (msg.EditingClientIds != null)
            {
                foreach (var id in msg.EditingClientIds)
                {
                    _activeEditingPlayerIds.Add(id);
                }
            }
            OnDeckEditingStatusChanged?.Invoke(msg.EditingClientIds ?? System.Array.Empty<ulong>());
        }

        public void HandleClientDisconnectedFromRoom(ulong clientId)
        {
            if (IsHost && _serverEditingPlayerIds.Contains(clientId))
            {
                UpdateServerEditingPlayer(clientId, false);
            }
        }

        public void ClearAllDeckEditingStatuses()
        {
            _serverEditingPlayerIds.Clear();
            _activeEditingPlayerIds.Clear();

            var empty = System.Array.Empty<ulong>();
            OnDeckEditingStatusChanged?.Invoke(empty);

            if (IsHost && IsReady)
            {
                InstanceFinder.ServerManager?.Broadcast(new SyncDeckEditingStatusBroadcast
                {
                    EditingClientIds = empty
                }, false);
            }
        }

        public void SubmitRoomPresence(bool isInRoom)
        {
            if (IsHost) return;
            EnsureBroadcastsRegistered();
            var clientMgr = InstanceFinder.ClientManager;
            if (clientMgr == null || !clientMgr.Started) return;

            var manager = NetworkConnectionManager.Instance;
            ulong myId = manager != null ? manager.LocalClientId : 0;
            clientMgr.Broadcast(new RoomPresenceBroadcast
            {
                ClientId = myId,
                IsInRoom = isInRoom
            }, Channel.Reliable);
        }

        private void OnServerRoomPresence(NetworkConnection conn, RoomPresenceBroadcast msg, Channel channel)
        {
            ulong clientId = conn != null ? (ulong)Mathf.Max(0, conn.ClientId) : msg.ClientId;
            NetworkConnectionManager.Instance?.UpdateClientRoomPresence(clientId, msg.IsInRoom);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;

            if (_broadcastsRegistered)
            {
                var nm = InstanceFinder.NetworkManager;
                if (nm != null && nm.Initialized)
                {
                    nm.ServerManager?.UnregisterBroadcast<RegisterHandBroadcast>(OnServerRegisterHand);
                    nm.ServerManager?.UnregisterBroadcast<PlayCardBroadcast>(OnServerPlayCard);
                    nm.ServerManager?.UnregisterBroadcast<DeckSelectionBroadcast>(OnServerDeckSelection);
                    nm.ServerManager?.UnregisterBroadcast<RequestStateBroadcast>(OnServerRequestState);
                    nm.ServerManager?.UnregisterBroadcast<DeckEditingStatusBroadcast>(OnServerDeckEditingStatus);
                    nm.ServerManager?.UnregisterBroadcast<RoomPresenceBroadcast>(OnServerRoomPresence);

                    nm.ClientManager?.UnregisterBroadcast<SnapshotBroadcast>(OnClientSnapshot);
                    nm.ClientManager?.UnregisterBroadcast<ActionRejectedBroadcast>(OnClientActionRejected);
                    nm.ClientManager?.UnregisterBroadcast<RoomMembersBroadcast>(OnClientRoomMembers);
                    nm.ClientManager?.UnregisterBroadcast<SyncDeckSelectionsBroadcast>(OnClientSyncDeckSelections);
                    nm.ClientManager?.UnregisterBroadcast<MapStateBroadcast>(OnClientMapState);
                    nm.ClientManager?.UnregisterBroadcast<SyncDeckEditingStatusBroadcast>(OnClientSyncDeckEditingStatus);
                }
                _broadcastsRegistered = false;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
