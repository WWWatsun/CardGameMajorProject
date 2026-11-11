using System;
using UnityEngine;
using Game.Networking.CustomTransport;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Connection
{
    [Serializable]
    public struct RegisterHandBroadcast
    {
        public string[] CardIds;
        public string[] InstanceIds;
        public float[] Cooldowns;
    }

    [Serializable]
    public struct PlayCardBroadcast
    {
        public PlayCardAction Action;
    }

    [Serializable]
    public struct ActionRejectedBroadcast
    {
        public string Reason;
    }

    [Serializable]
    public struct SnapshotBroadcast
    {
        public GameSnapshotDto Snapshot;
    }

    [Serializable]
    public struct RoomMembersBroadcast
    {
        public ulong[] ClientIds;
    }

    [Serializable]
    public struct DeckSelectionBroadcast
    {
        public int LeaderIndex;
        public bool IsReady;
    }

    [Serializable]
    public struct SyncDeckSelectionsBroadcast
    {
        public ulong[] ClientIds;
        public int[] LeaderIndices;
        public bool[] ReadyStates;
    }

    [Serializable]
    public struct RequestStateBroadcast
    {
        public byte RequestType; // 0 = RoomMembers, 1 = DeckSelections, 2 = SummonEnemy, 3 = MapState, 4 = Snapshot
        public int IntParam;
    }

    [Serializable]
    public struct MapStateBroadcast
    {
        public int MapSeed;
        public bool IsMapOpen;
        public string CurrentNodeId;
        public int CurrentFloor;
        public float RemainingTimer;
    }

    /// <summary>
    /// Quản lý giao tiếp mạng giữa Client và Host qua Custom TCP Socket Transport.
    /// Giữ nguyên toàn bộ interface và event public để bảo toàn 100% flow của Game và UI.
    /// </summary>
    public class NetworkActionDispatcher : MonoBehaviour
    {
        public static NetworkActionDispatcher Instance { get; private set; }

        [SerializeField] private NetworkCombatBridge combatBridge;

        public static event Action<ulong[]> OnRoomMembersUpdated;
        public static event Action<ulong[], int[], bool[]> OnDeckSelectionsUpdated;
        public static event Action<MapStateBroadcast> OnMapStateUpdated;
        public static event Action OnMapStateRequested;

        private bool _transportHooked = false;

        private bool IsHost => NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsHost;
        public bool IsReady => NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsNetworkActive;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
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
            if (_transportHooked) return;
            var transport = CustomNetworkTransport.Instance;
            if (transport == null) return;

            _transportHooked = true;
            transport.OnServerPacketReceived += HandleServerPacket;
            transport.OnClientPacketReceived += HandleClientPacket;
        }

        private void HandleServerPacket(ulong senderClientId, PacketType type, string json)
        {
            try
            {
                switch (type)
                {
                    case PacketType.RegisterHand:
                        var handMsg = JsonUtility.FromJson<RegisterHandBroadcast>(json);
                        OnServerRegisterHand(senderClientId, handMsg);
                        break;
                    case PacketType.PlayCard:
                        var playMsg = JsonUtility.FromJson<PlayCardBroadcast>(json);
                        OnServerPlayCard(senderClientId, playMsg);
                        break;
                    case PacketType.DeckSelection:
                        var deckMsg = JsonUtility.FromJson<DeckSelectionBroadcast>(json);
                        OnServerDeckSelection(senderClientId, deckMsg);
                        break;
                    case PacketType.RequestState:
                        var reqMsg = JsonUtility.FromJson<RequestStateBroadcast>(json);
                        OnServerRequestState(senderClientId, reqMsg);
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NetworkActionDispatcher] Server packet handle error: {ex.Message}");
            }
        }

        private void HandleClientPacket(PacketType type, string json)
        {
            try
            {
                switch (type)
                {
                    case PacketType.Snapshot:
                        var snapMsg = JsonUtility.FromJson<SnapshotBroadcast>(json);
                        OnClientSnapshot(snapMsg);
                        break;
                    case PacketType.ActionRejected:
                        var rejMsg = JsonUtility.FromJson<ActionRejectedBroadcast>(json);
                        OnClientActionRejected(rejMsg);
                        break;
                    case PacketType.RoomMembers:
                        var roomMsg = JsonUtility.FromJson<RoomMembersBroadcast>(json);
                        OnClientRoomMembers(roomMsg);
                        break;
                    case PacketType.SyncDeckSelections:
                        var syncMsg = JsonUtility.FromJson<SyncDeckSelectionsBroadcast>(json);
                        OnClientSyncDeckSelections(syncMsg);
                        break;
                    case PacketType.MapState:
                        var mapMsg = JsonUtility.FromJson<MapStateBroadcast>(json);
                        OnClientMapState(mapMsg);
                        break;
                    case PacketType.SceneChange:
                        if (!string.IsNullOrEmpty(json))
                        {
                            UnityEngine.SceneManagement.SceneManager.LoadScene(json);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NetworkActionDispatcher] Client packet handle error: {ex.Message}");
            }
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

                var msg = new RegisterHandBroadcast
                {
                    CardIds = cardIds,
                    InstanceIds = instanceIds,
                    Cooldowns = cooldowns
                };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.RegisterHand, JsonUtility.ToJson(msg));
            }
        }

        private void OnServerRegisterHand(ulong senderClientId, RegisterHandBroadcast msg)
        {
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
                var msg = new RequestStateBroadcast { RequestType = 0 };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.RequestState, JsonUtility.ToJson(msg));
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
                var msg = new RequestStateBroadcast { RequestType = 2, IntParam = tier };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.RequestState, JsonUtility.ToJson(msg));
            }
        }

        private void OnServerRequestState(ulong senderClientId, RequestStateBroadcast msg)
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
                var msg = new RequestStateBroadcast { RequestType = 4 };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.RequestState, JsonUtility.ToJson(msg));
            }
        }

        public void RequestMapState()
        {
            EnsureBroadcastsRegistered();
            if (!IsHost && IsReady)
            {
                var msg = new RequestStateBroadcast { RequestType = 3 };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.RequestState, JsonUtility.ToJson(msg));
            }
        }

        public void BroadcastMapState(int mapSeed, bool isMapOpen, string currentNodeId, int currentFloor, float remainingTimer)
        {
            if (!IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();
            var msg = new MapStateBroadcast
            {
                MapSeed = mapSeed,
                IsMapOpen = isMapOpen,
                CurrentNodeId = currentNodeId ?? string.Empty,
                CurrentFloor = currentFloor,
                RemainingTimer = remainingTimer
            };
            CustomNetworkTransport.Instance?.ServerBroadcast(PacketType.MapState, JsonUtility.ToJson(msg));
        }

        private void OnClientMapState(MapStateBroadcast msg)
        {
            if (IsHost) return;
            OnMapStateUpdated?.Invoke(msg);
        }

        public void SendPlayCardAction(PlayCardAction action)
        {
            EnsureBroadcastsRegistered();
            if (IsHost)
            {
                ProcessActionOnHost(action, 0);
            }
            else if (IsReady)
            {
                var msg = new PlayCardBroadcast { Action = action };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.PlayCard, JsonUtility.ToJson(msg));
            }
        }

        private void OnServerPlayCard(ulong senderClientId, PlayCardBroadcast msg)
        {
            ProcessActionOnHost(msg.Action, senderClientId);
        }

        private void ProcessActionOnHost(IGameAction action, ulong clientId)
        {
            var hostSession = NetworkConnectionManager.Instance?.HostSession;
            if (hostSession == null) return;

            bool success = hostSession.ProcessAction(action, clientId, out var valResult);
            if (!success)
            {
                Debug.LogWarning($"[NetworkActionDispatcher] Action from Client {clientId} REJECTED: {valResult.Reason}");
                if (clientId != 0)
                {
                    var rej = new ActionRejectedBroadcast { Reason = valResult.Reason };
                    CustomNetworkTransport.Instance?.ServerSend(clientId, PacketType.ActionRejected, JsonUtility.ToJson(rej));
                }
                else
                {
                    if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
                    combatBridge?.NotifyActionRejected(valResult.Reason);
                }
            }
        }

        private void OnClientActionRejected(ActionRejectedBroadcast msg)
        {
            if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            combatBridge?.NotifyActionRejected(msg.Reason);
        }

        public void HandleServerSnapshotGenerated(GameSnapshotDto snapshot)
        {
            if (!IsHost || !IsReady) return;
            EnsureBroadcastsRegistered();
            var msg = new SnapshotBroadcast { Snapshot = snapshot };
            CustomNetworkTransport.Instance?.ServerBroadcast(PacketType.Snapshot, JsonUtility.ToJson(msg));
        }

        private void OnClientSnapshot(SnapshotBroadcast msg)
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

            var msg = new RoomMembersBroadcast { ClientIds = clientIds };
            CustomNetworkTransport.Instance?.ServerBroadcast(PacketType.RoomMembers, JsonUtility.ToJson(msg));
        }

        private void OnClientRoomMembers(RoomMembersBroadcast msg)
        {
            if (IsHost) return;
            NetworkConnectionManager.Instance?.SetSyncedRoomMembers(msg.ClientIds);
            OnRoomMembersUpdated?.Invoke(msg.ClientIds);
        }

        public void SubmitDeckSelection(ulong clientId, int leaderIndex, bool isReady)
        {
            EnsureBroadcastsRegistered();
            if (IsHost)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(leaderIndex);
                    manager.SetPlayerSelection(clientId, leaderIndex, lId, isReady);
                    BroadcastCurrentDeckSelections();
                }
            }
            else if (IsReady)
            {
                var msg = new DeckSelectionBroadcast { LeaderIndex = leaderIndex, IsReady = isReady };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.DeckSelection, JsonUtility.ToJson(msg));
            }
        }

        private void OnServerDeckSelection(ulong senderClientId, DeckSelectionBroadcast msg)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(msg.LeaderIndex);
                manager.SetPlayerSelection(senderClientId, msg.LeaderIndex, lId, msg.IsReady);
                BroadcastCurrentDeckSelections();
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
                var msg = new RequestStateBroadcast { RequestType = 1 };
                CustomNetworkTransport.Instance?.ClientSend(PacketType.RequestState, JsonUtility.ToJson(msg));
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

            for (int i = 0; i < connected.Count; i++)
            {
                ulong id = connected[i];
                cIds[i] = id;
                if (selections.TryGetValue(id, out var sel))
                {
                    lIndices[i] = sel.LeaderIndex;
                    rStates[i] = sel.IsReady;
                }
                else
                {
                    lIndices[i] = 0;
                    rStates[i] = false;
                }
            }

            OnDeckSelectionsUpdated?.Invoke(cIds, lIndices, rStates);
            var syncMsg = new SyncDeckSelectionsBroadcast
            {
                ClientIds = cIds,
                LeaderIndices = lIndices,
                ReadyStates = rStates
            };
            CustomNetworkTransport.Instance?.ServerBroadcast(PacketType.SyncDeckSelections, JsonUtility.ToJson(syncMsg));
        }

        private void OnClientSyncDeckSelections(SyncDeckSelectionsBroadcast msg)
        {
            if (IsHost) return;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && msg.ClientIds != null && msg.LeaderIndices != null && msg.ReadyStates != null)
            {
                manager.SetSyncedRoomMembers(msg.ClientIds);
                for (int i = 0; i < msg.ClientIds.Length; i++)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(msg.LeaderIndices[i]);
                    manager.SetPlayerSelection(msg.ClientIds[i], msg.LeaderIndices[i], lId, msg.ReadyStates[i]);
                }
            }
            OnDeckSelectionsUpdated?.Invoke(msg.ClientIds, msg.LeaderIndices, msg.ReadyStates);
        }

        private void OnDestroy()
        {
            if (_transportHooked && CustomNetworkTransport.Instance != null)
            {
                CustomNetworkTransport.Instance.OnServerPacketReceived -= HandleServerPacket;
                CustomNetworkTransport.Instance.OnClientPacketReceived -= HandleClientPacket;
                _transportHooked = false;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
