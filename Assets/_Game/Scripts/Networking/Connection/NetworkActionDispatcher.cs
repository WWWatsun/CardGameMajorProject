using System;
using UnityEngine;
using Unity.Netcode;
using Game.Networking.Server.Session;
using Game.Networking.Server.Validation;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Connection
{
    /// <summary>
    /// NetworkBehaviour quản lý giao tiếp RPC giữa Client và Host bằng Unity Netcode for GameObjects (NGO).
    /// - Nhận Action từ Client qua ServerRpc và chuyển tiếp tới HostCombatSession.
    /// - Phát sóng Snapshot và Combat Events từ Host về Client qua ClientRpc.
    /// </summary>
    public class NetworkActionDispatcher : NetworkBehaviour
    {
        public static NetworkActionDispatcher Instance { get; private set; }

        [SerializeField] private NetworkCombatBridge combatBridge;

        public static event Action<ulong[]> OnRoomMembersUpdated;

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
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (combatBridge == null)
            {
                combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            }
            if (combatBridge != null && NetworkManager.Singleton != null)
            {
                combatBridge.SetLocalClientId(NetworkManager.Singleton.LocalClientId);
            }
            if (!IsServer && IsSpawned)
            {
                RegisterClientHandToServer();
            }
        }

        private void Start()
        {
            if (combatBridge == null)
            {
                combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            }
        }

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (combatBridge == null)
            {
                combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            }

            if (IsServer)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null && manager.HostSession != null)
                {
                    manager.HostSession.OnSnapshotGenerated += HandleServerSnapshotGenerated;
                }
            }

            if (combatBridge != null && NetworkManager.Singleton != null)
            {
                combatBridge.SetLocalClientId(NetworkManager.Singleton.LocalClientId);
            }

            if (!IsServer && NetworkManager.Singleton != null)
            {
                RegisterClientHandToServer();
                // Request danh sách phòng hiện tại từ server cho client mới join
                RequestRoomMembersServerRpc();
            }
        }

        public void RegisterClientHandToServer()
        {
            if (IsServer) return;

            if (!IsSpawned)
            {
                StopCoroutine(nameof(WaitAndRegisterHandCoroutine));
                StartCoroutine(nameof(WaitAndRegisterHandCoroutine));
                return;
            }

            var deckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
            if (deckCtrl != null && deckCtrl.DeckSystem != null && deckCtrl.DeckSystem.Hand != null && deckCtrl.DeckSystem.Hand.Count > 0)
            {
                var hand = deckCtrl.DeckSystem.Hand;
                var cardIds = new string[hand.Count];
                var instanceIds = new string[hand.Count];
                var cooldowns = new string[hand.Count];
                for (int i = 0; i < hand.Count; i++)
                {
                    cardIds[i] = hand[i]?.Data != null ? (!string.IsNullOrEmpty(hand[i].Data.CardId) ? hand[i].Data.CardId : hand[i].Data.CardName) : string.Empty;
                    instanceIds[i] = hand[i]?.RuntimeInstanceId ?? string.Empty;
                    cooldowns[i] = (hand[i] != null ? hand[i].CurrentInitialCooldown : 0f).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                }
                string joinedCardIds = string.Join(";", cardIds);
                string joinedInstanceIds = string.Join(";", instanceIds);
                string joinedCooldowns = string.Join(";", cooldowns);
                RegisterClientHandServerRpc(joinedCardIds, joinedInstanceIds, joinedCooldowns);
            }
        }

        private System.Collections.IEnumerator WaitAndRegisterHandCoroutine()
        {
            float timeout = 5f;
            while (!IsSpawned && timeout > 0f)
            {
                timeout -= 0.1f;
                yield return new WaitForSeconds(0.1f);
            }

            if (IsSpawned && !IsServer)
            {
                RegisterClientHandToServer();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void RegisterClientHandServerRpc(string joinedCardIds, string joinedInstanceIds, string joinedCooldowns, ServerRpcParams rpcParams = default)
        {
            ulong senderClientId = rpcParams.Receive.SenderClientId;
            var hostSession = NetworkConnectionManager.Instance?.HostSession;
            if (hostSession != null)
            {
                string[] cardIds = !string.IsNullOrEmpty(joinedCardIds) ? joinedCardIds.Split(';') : Array.Empty<string>();
                string[] instanceIds = !string.IsNullOrEmpty(joinedInstanceIds) ? joinedInstanceIds.Split(';') : Array.Empty<string>();
                float[] cooldowns = null;
                if (!string.IsNullOrEmpty(joinedCooldowns))
                {
                    var cdStrs = joinedCooldowns.Split(';');
                    cooldowns = new float[cdStrs.Length];
                    for (int i = 0; i < cdStrs.Length; i++)
                    {
                        float.TryParse(cdStrs[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cooldowns[i]);
                    }
                }
                hostSession.RegisterClientHand(senderClientId, cardIds, instanceIds, cooldowns);
                Debug.Log($"<color=#55ff55>[NetworkActionDispatcher] Host successfully registered {cardIds.Length} cards for Client {senderClientId}.</color>");

                // Broadcast snapshot mới để tất cả client thấy player vừa join
                var snapshot = hostSession.GenerateSnapshot();
                HandleServerSnapshotGenerated(snapshot);
            }
        }

        /// <summary>
        /// Yêu cầu Host phát sóng danh sách thành viên trong phòng.
        /// </summary>
        public void RequestRoomMembers()
        {
            if (IsServer)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    var connectedList = manager.GetConnectedClientIds();
                    BroadcastRoomMembers(connectedList.ToArray());
                }
            }
            else if (IsSpawned)
            {
                RequestRoomMembersServerRpc();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestRoomMembersServerRpc(ServerRpcParams rpcParams = default)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                var connectedList = manager.GetConnectedClientIds();
                BroadcastRoomMembers(connectedList.ToArray());
            }
        }

        public void RequestSummonEnemy(int tier)
        {
            if (IsServer)
            {
                if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null)
                {
                    Game.Gameplay.Combat.EnemyWaveManager.Instance.SummonEnemy((Game.Core.Entities.EnemyTier)tier);
                }
            }
            else if (IsSpawned)
            {
                RequestSummonEnemyServerRpc(tier);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSummonEnemyServerRpc(int tier, ServerRpcParams rpcParams = default)
        {
            Debug.Log($"[NetworkActionDispatcher] Client {rpcParams.Receive.SenderClientId} requested summon enemy tier {tier}");
            if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null)
            {
                Game.Gameplay.Combat.EnemyWaveManager.Instance.SummonEnemy((Game.Core.Entities.EnemyTier)tier);
            }
        }

        public override void OnNetworkDespawn()
        {
            base.OnNetworkDespawn();

            if (IsServer)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null && manager.HostSession != null)
                {
                    manager.HostSession.OnSnapshotGenerated -= HandleServerSnapshotGenerated;
                }
            }
        }

        /// <summary>
        /// Được gọi bởi Client để gửi PlayCardAction lên Server.
        /// </summary>
        public void SendPlayCardAction(PlayCardAction action)
        {
            if (IsServer)
            {
                // Nếu đang là Server (Host), xử lý trực tiếp không cần qua mạng RPC
                ulong localId = NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClientId : 0;
                ProcessActionOnHost(action, localId);
            }
            else
            {
                if (!IsSpawned)
                {
                    Debug.LogWarning("[NetworkActionDispatcher] Cannot send PlayCardAction: NetworkObject not spawned!");
                    return;
                }
                // Gửi ServerRpc lên Host
                string json = JsonUtility.ToJson(action);
                SubmitPlayCardServerRpc(json);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void SubmitPlayCardServerRpc(string actionJson, ServerRpcParams rpcParams = default)
        {
            ulong senderClientId = rpcParams.Receive.SenderClientId;
            try
            {
                var action = JsonUtility.FromJson<PlayCardAction>(actionJson);
                ProcessActionOnHost(action, senderClientId);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NetworkActionDispatcher] Failed to deserialize PlayCardAction from Client {senderClientId}: {ex.Message}");
            }
        }

        private void ProcessActionOnHost(IGameAction action, ulong clientId)
        {
            var hostSession = NetworkConnectionManager.Instance?.HostSession;
            if (hostSession == null) return;

            bool success = hostSession.ProcessAction(action, clientId, out var valResult);
            if (!success)
            {
                Debug.LogWarning($"[NetworkActionDispatcher] Action from Client {clientId} REJECTED: {valResult.Reason}");
                NotifyActionRejectedClientRpc(valResult.Reason, new ClientRpcParams
                {
                    Send = new ClientRpcSendParams { TargetClientIds = new[] { clientId } }
                });
            }
        }

        [ClientRpc]
        private void NotifyActionRejectedClientRpc(string reason, ClientRpcParams clientRpcParams = default)
        {
            if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            if (combatBridge != null)
            {
                combatBridge.NotifyActionRejected(reason);
            }
        }

        public void HandleServerSnapshotGenerated(GameSnapshotDto snapshot)
        {
            if (!IsServer || !IsSpawned || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

            // Broadcast snapshot tới toàn bộ client
            string snapshotJson = JsonUtility.ToJson(snapshot);
            BroadcastSnapshotClientRpc(snapshotJson);
        }

        [ClientRpc]
        private void BroadcastSnapshotClientRpc(string snapshotJson)
        {
            if (combatBridge == null) combatBridge = FindFirstObjectByType<NetworkCombatBridge>();
            if (combatBridge == null) return;

            try
            {
                var snapshot = JsonUtility.FromJson<GameSnapshotDto>(snapshotJson);
                combatBridge.ApplySnapshot(snapshot);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NetworkActionDispatcher] Failed to parse GameSnapshotDto: {ex.Message}");
            }
        }

        /// <summary>
        /// Host phát sóng danh sách người chơi trong phòng cho toàn bộ Client ở Lobby.
        /// </summary>
        public void BroadcastRoomMembers(ulong[] clientIds)
        {
            if (!IsServer || !IsSpawned || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;
            SyncRoomMembersClientRpc(clientIds);
        }

        [ClientRpc]
        private void SyncRoomMembersClientRpc(ulong[] clientIds)
        {
            NetworkConnectionManager.Instance?.SetSyncedRoomMembers(clientIds);
            OnRoomMembersUpdated?.Invoke(clientIds);
        }

        public static event Action<ulong[], int[], bool[]> OnDeckSelectionsUpdated;

        /// <summary>
        /// Người chơi (Host hoặc Client) gửi lựa chọn Thủ lĩnh và trạng thái Ready lên Host.
        /// </summary>
        public void SubmitDeckSelection(ulong clientId, int leaderIndex, bool isReady)
        {
            if (IsServer)
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(leaderIndex);
                    manager.SetPlayerSelection(clientId, leaderIndex, lId, isReady);
                    BroadcastCurrentDeckSelections();
                }
            }
            else if (IsSpawned)
            {
                SubmitDeckSelectionServerRpc(clientId, leaderIndex, isReady);
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void SubmitDeckSelectionServerRpc(ulong clientId, int leaderIndex, bool isReady, ServerRpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(leaderIndex);
                manager.SetPlayerSelection(sender, leaderIndex, lId, isReady);
                BroadcastCurrentDeckSelections();
            }
        }

        public void RequestDeckSelections()
        {
            if (IsServer)
            {
                BroadcastCurrentDeckSelections();
            }
            else if (IsSpawned)
            {
                RequestDeckSelectionsServerRpc();
            }
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestDeckSelectionsServerRpc(ServerRpcParams rpcParams = default)
        {
            BroadcastCurrentDeckSelections();
        }

        private void BroadcastCurrentDeckSelections()
        {
            if (!IsServer || !IsSpawned || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return;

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

            SyncDeckSelectionsClientRpc(cIds, lIndices, rStates);
        }

        [ClientRpc]
        private void SyncDeckSelectionsClientRpc(ulong[] clientIds, int[] leaderIndices, bool[] readyStates)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && clientIds != null && leaderIndices != null && readyStates != null)
            {
                manager.SetSyncedRoomMembers(clientIds);
                for (int i = 0; i < clientIds.Length; i++)
                {
                    string lId = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(leaderIndices[i]);
                    manager.SetPlayerSelection(clientIds[i], leaderIndices[i], lId, readyStates[i]);
                }
            }
            OnDeckSelectionsUpdated?.Invoke(clientIds, leaderIndices, readyStates);
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
