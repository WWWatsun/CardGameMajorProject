using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Networking.Server.Session;
using Game.Networking.UI;

namespace Game.Networking.Connection
{
    public enum NetworkRole
    {
        None,
        Host,
        Client,
        Server
    }

    [Serializable]
    public struct PlayerDeckSelection
    {
        public ulong ClientId;
        public int LeaderIndex;
        public string LeaderId;
        public bool IsReady;

        public PlayerDeckSelection(ulong clientId, int leaderIndex, string leaderId, bool isReady)
        {
            ClientId = clientId;
            LeaderIndex = leaderIndex;
            LeaderId = leaderId ?? "";
            IsReady = isReady;
        }
    }

    /// <summary>
    /// Quản lý kết nối mạng LAN / Direct IP tích hợp với Unity Netcode for GameObjects (NGO).
    /// Đóng vai trò là điểm khởi chạy cho Host (kèm HostCombatSession) và Client.
    /// Tự động khởi tạo (bootstrap) NetworkManager, UnityTransport và Bridge nếu chưa có.
    /// </summary>
    public class NetworkConnectionManager : MonoBehaviour
    {
        public static NetworkConnectionManager Instance { get; private set; }

        [Header("LAN Configuration")]
        [SerializeField] private string defaultServerIp = "127.0.0.1";
        [SerializeField] private ushort serverPort = 7777;
        [SerializeField] private int maxPlayers = 4;

        [Header("Runtime State")]
        [SerializeField] private bool autoStart = false;
        [SerializeField] private NetworkRole currentRole = NetworkRole.None;
        [SerializeField] private bool isConnected = false;
        private bool _hasConnectedBefore = false;

        public NetworkRole CurrentRole => currentRole;
        public bool IsConnected => isConnected;
        public bool HasConnectedBefore => _hasConnectedBefore;
        public bool IsEffectivelyConnected => isConnected && (IsHost ? (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer) : (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient));
        public bool IsHost => currentRole == NetworkRole.Host;
        public bool IsClient => currentRole == NetworkRole.Client;
        public string DefaultServerIp => defaultServerIp;
        public ushort ServerPort => serverPort;
        public bool IsInCombatScene { get; private set; } = false;

        // Quản lý lựa chọn Thủ lĩnh và bộ bài của tối đa 4 người chơi trong phòng
        private readonly Dictionary<ulong, PlayerDeckSelection> _playerSelections = new Dictionary<ulong, PlayerDeckSelection>();
        public IReadOnlyDictionary<ulong, PlayerDeckSelection> PlayerSelections => _playerSelections;

        public void SetPlayerSelection(ulong clientId, int leaderIndex, string leaderId, bool isReady)
        {
            _playerSelections[clientId] = new PlayerDeckSelection(clientId, leaderIndex, leaderId, isReady);
        }

        public PlayerDeckSelection GetPlayerSelection(ulong clientId)
        {
            if (_playerSelections.TryGetValue(clientId, out var sel))
            {
                return sel;
            }
            return new PlayerDeckSelection(clientId, 0, "Valeria", false);
        }

        // Authoritative Host Session (chỉ hoạt động khi role == Host hoặc Server)
        public HostCombatSession HostSession { get; private set; }

        public List<CardDataSO> CachedStarterCards { get; private set; }

        // Connection Events
        public event Action<NetworkRole> OnRoleStarted;
        public event Action<ulong> OnClientConnected;
        public event Action<ulong> OnClientDisconnected;
        public event Action OnDisconnectedFromServer;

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

            EnsureNetworkComponentsInitialized();
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
#endif
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= HandlePlayModeStateChanged;
#endif
        }

#if UNITY_EDITOR
        private void HandlePlayModeStateChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
            {
                Disconnect();
            }
        }
#endif

        private void Start()
        {
            var netManager = NetworkManager.Singleton;
            if (netManager != null)
            {
                netManager.OnClientConnectedCallback += HandleClientConnected;
                netManager.OnClientDisconnectCallback += HandleClientDisconnected;
            }

            // 1. Kiểm tra cấu hình chuyển từ Lobby (nếu người chơi xuất phát từ màn hình Lobby)
            if (LobbyLaunchConfig.HasConfig)
            {
                var role = LobbyLaunchConfig.DesiredRole;
                string targetIp = LobbyLaunchConfig.TargetIp;
                ushort targetPort = LobbyLaunchConfig.TargetPort;
                LobbyLaunchConfig.Reset();

                if (role == NetworkRole.Host)
                {
                    Debug.Log("<color=#55ff55><b>[NetworkConnectionManager] Starting as Host from Lobby selection...</b></color>");
                    StartHost();
                }
                else if (role == NetworkRole.Client)
                {
                    Debug.Log($"<color=#33ccff><b>[NetworkConnectionManager] Connecting as Client to {targetIp}:{targetPort} from Lobby selection...</b></color>");
                    StartClient(targetIp, targetPort);
                }
            }
            // 2. Nếu không qua Lobby: chỉ tự động khởi chạy khi autoStart được bật trong Inspector
            else if (autoStart && !isConnected)
            {
                if (IsParrelSyncClone())
                {
                    ushort clonePort = GetLastActiveHostPort(serverPort);
                    Debug.Log($"<color=#33ccff><b>[NetworkConnectionManager] ParrelSync Clone detected! Auto-joining Host at 127.0.0.1:{clonePort}...</b></color>");
                    StartClient("127.0.0.1", clonePort);
                }
                else
                {
                    Debug.Log("<color=#55ff55><b>[NetworkConnectionManager] Auto-starting as Authoritative LAN Host...</b></color>");
                    StartHost();
                }
            }

            // Tự động nhận diện nếu Scene khởi chạy ban đầu đã là Combat Scene (khi Play trực tiếp từ Editor)
            var currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            bool isCurrentCombat = currentScene.name == "BossWithBT_Viet" || currentScene.name == "WaveCombat_Viet" || currentScene.name.Contains("Boss") || currentScene.name.Contains("Wave");
            IsInCombatScene = isCurrentCombat;
            if (isCurrentCombat)
            {
                BindCombatSceneEntities();
            }
        }

        private void OnDestroy()
        {
            Disconnect();
            var netManager = NetworkManager.Singleton;
            if (netManager != null)
            {
                netManager.OnClientConnectedCallback -= HandleClientConnected;
                netManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        private void OnApplicationQuit()
        {
            Disconnect();
        }

        private float _serverTickTimer = 0f;
        private const float ServerTickInterval = 1f / 30f; // 30Hz simulation rate

        private void Update()
        {
            // Chỉ tick simulation khi đang trong Scene chiến đấu thực sự (WaveCombat / Boss)
            if (IsHost && HostSession != null && HostSession.IsSessionActive && IsInCombatScene)
            {
                _serverTickTimer += Time.deltaTime;
                if (_serverTickTimer >= ServerTickInterval)
                {
                    HostSession.Tick(_serverTickTimer);
                    _serverTickTimer = 0f;
                }
            }
        }

        public void EnsureNetworkComponentsInitialized()
        {
            var existingTransport = GetComponent<UnityTransport>() ?? FindFirstObjectByType<UnityTransport>();
            if (existingTransport != null)
            {
                existingTransport.MaxPacketQueueSize = 512;
            }

            var netManager = GetComponent<NetworkManager>() ?? NetworkManager.Singleton;
            if (netManager == null)
            {
                netManager = gameObject.AddComponent<NetworkManager>();
            }

            if (netManager.NetworkConfig == null)
            {
                netManager.NetworkConfig = new NetworkConfig();
            }

            var transport = GetComponent<UnityTransport>();
            if (transport == null)
            {
                transport = gameObject.AddComponent<UnityTransport>();
            }
            transport.MaxPacketQueueSize = 512;
            transport.MaxPayloadSize = 8192;

            netManager.NetworkConfig.NetworkTransport = transport;
            netManager.NetworkConfig.TickRate = 30;
            netManager.NetworkConfig.EnableSceneManagement = true;

            // Đăng ký Network Prefab [Network_Dispatcher] vào NetworkManager để NGO có thể spawn qua mạng
            var dispatcherPrefab = Resources.Load<GameObject>("Networking/Network_Dispatcher");
            if (dispatcherPrefab != null && netManager.NetworkConfig != null && netManager.NetworkConfig.Prefabs != null)
            {
                if (!netManager.NetworkConfig.Prefabs.Contains(dispatcherPrefab))
                {
                    netManager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = dispatcherPrefab });
                }
            }

            if (GetComponent<NetworkCombatBridge>() == null)
            {
                gameObject.AddComponent<NetworkCombatBridge>();
            }

            if (GetComponent<Game.Networking.UI.NetworkHUD>() == null)
            {
                gameObject.AddComponent<Game.Networking.UI.NetworkHUD>();
            }
        }

        /// <summary>
        /// Kiểm tra xem cổng UDP cục bộ có đang khả dụng để bind hay không.
        /// </summary>
        public static bool IsPortAvailable(ushort port)
        {
            try
            {
                using (var udp = new System.Net.Sockets.UdpClient(port))
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Tìm cổng khả dụng gần nhất bắt đầu từ defaultPort (tối đa thử 20 cổng liên tiếp).
        /// </summary>
        public static ushort ResolveAvailablePort(ushort defaultPort = 7777)
        {
            if (IsPortAvailable(defaultPort)) return defaultPort;

            Debug.LogWarning($"<color=yellow>[NetworkConnectionManager] Port {defaultPort} is in use (socket busy). Searching for alternative available port...</color>");
            for (ushort p = (ushort)(defaultPort + 1); p <= (ushort)(defaultPort + 20); p++)
            {
                if (IsPortAvailable(p))
                {
                    Debug.Log($"<color=#55ff55>[NetworkConnectionManager] Found available LAN port: {p}</color>");
                    return p;
                }
            }
            return defaultPort;
        }

        private static string GetActivePortFilePath()
        {
            return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "CardGame_LAN_ActivePort.txt");
        }

        public static void SaveActiveHostPort(ushort port)
        {
            try
            {
                string path = GetActivePortFilePath();
                int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                System.IO.File.WriteAllText(path, $"{port}:{pid}");
                Debug.Log($"<color=#55ff55>[NetworkConnectionManager] Saved Active Host Port {port} (PID: {pid}) to {path}</color>");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NetworkConnectionManager] Failed to save active host port: {ex.Message}");
            }
        }

        public static ushort GetLastActiveHostPort(ushort fallbackPort = 7777)
        {
            try
            {
                string path = GetActivePortFilePath();
                if (System.IO.File.Exists(path))
                {
                    string text = System.IO.File.ReadAllText(path).Trim();
                    string[] parts = text.Split(':');
                    if (ushort.TryParse(parts[0], out ushort savedPort))
                    {
                        if (parts.Length > 1 && int.TryParse(parts[1], out int pid))
                        {
                            try
                            {
                                var proc = System.Diagnostics.Process.GetProcessById(pid);
                                if (!proc.HasExited)
                                {
                                    return savedPort;
                                }
                            }
                            catch
                            {
                                // Host process no longer alive
                                return fallbackPort;
                            }
                        }
                        return savedPort;
                    }
                }
            }
            catch { }
            return fallbackPort;
        }

        public static void ClearActiveHostPort()
        {
            try
            {
                string path = GetActivePortFilePath();
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }
            catch { }
        }

        /// <summary>
        /// Khởi chạy Host (vừa là Server vừa là Local Player 1).
        /// Tự động trích xuất thông số thực tế từ BossCombatEntity (500 HP) và PlayerCombatEntity trong Scene.
        /// </summary>
        public void StartHost(string bossName = null, int bossHp = -1, int bossShield = 0)
        {
            EnsureNetworkComponentsInitialized();

            var netManager = NetworkManager.Singleton;
            if (netManager == null)
            {
                Debug.LogError("[NetworkConnectionManager] NetworkManager.Singleton is null! Cannot start Host.");
                return;
            }

            // Tự động kiểm tra và chọn port khả dụng nếu port 7777 bị bận
            ushort selectedPort = ResolveAvailablePort(serverPort);
            serverPort = selectedPort;

            var transport = netManager.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.SetConnectionData("127.0.0.1", serverPort, "0.0.0.0");
            }

            bool hostStarted = netManager.StartHost();
            if (!hostStarted)
            {
                Debug.LogError($"<color=#ff4444><b>[NetworkConnectionManager] NetworkManager.StartHost() failed on port {serverPort}!</b></color>");
                currentRole = NetworkRole.None;
                isConnected = false;
                return;
            }

            SaveActiveHostPort(serverPort);

            currentRole = NetworkRole.Host;
            isConnected = true;

            // 1. Tìm thực thể Boss trong Scene để lấy thông số thực tế (ví dụ 500 HP, 100 Break)
            var bossEntity = FindFirstObjectByType<BossCombatEntity>();
            string resolvedBossId = bossEntity != null ? bossEntity.EntityId : "boss_overlord";
            string resolvedBossName = !string.IsNullOrEmpty(bossName) ? bossName : (bossEntity != null ? bossEntity.EntityName : "Boss");
            int resolvedBossMaxHp = (bossHp > 0) ? bossHp : (bossEntity != null ? bossEntity.MaxHp : 500);
            int resolvedBossCurHp = bossEntity != null ? bossEntity.CurrentHp : resolvedBossMaxHp;
            float maxBreak = bossEntity != null ? bossEntity.MaxBreakGauge : 100f;
            float curBreak = bossEntity != null ? bossEntity.CurrentBreakGauge : 0f;

            HostSession = new HostCombatSession();
            HostSession.StartSession(
                bossId: resolvedBossId,
                bossName: resolvedBossName,
                bossHp: resolvedBossMaxHp,
                bossShield: bossShield,
                maxBreak: maxBreak,
                currentHp: resolvedBossCurHp,
                currentBreak: curBreak
            );

            // 2. Tìm thực thể Player và DeckController trong Scene
            var playerEntity = FindFirstObjectByType<PlayerCombatEntity>();
            var deckController = FindFirstObjectByType<PlayerDeckController>();

            string pId = "player_0"; // Luôn dùng format chuẩn "player_{clientId}" để khớp với NetworkCombatBridge
            string pName = playerEntity != null ? playerEntity.EntityName : "Host Player";
            int pMaxHp = playerEntity != null ? playerEntity.MaxHp : 100;
            int pCurHp = playerEntity != null ? playerEntity.CurrentHp : pMaxHp;

            // Đồng bộ EntityId trên scene entity ngay lập tức
            if (playerEntity != null)
            {
                playerEntity.SetEntityInfo("player_0", pName);
            }

            if (deckController != null && (deckController.DeckSystem == null || deckController.DeckSystem.HandCount == 0))
            {
                deckController.InitializeCombatDeck();
            }

            CachedStarterCards = deckController != null ? deckController.ResolveDeckCards() : null;

            var playerState = HostSession.AddPlayer(0, pName, null, pMaxHp, pId, deckController?.DeckSystem);
            if (playerState != null && pCurHp != pMaxHp)
            {
                playerState.CurrentHp = pCurHp;
            }

            // 3. Kết nối trực tiếp Snapshot vào NetworkCombatBridge (cho Host Scene View) và NetworkActionDispatcher (cho Clients)
            var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
            if (bridge != null)
            {
                bridge.FindSceneReferencesIfMissing();
                HostSession.OnSnapshotGenerated += bridge.ApplySnapshot;
            }

            var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
            if (dispatcher == null)
            {
                var dispatcherPrefab = Resources.Load<GameObject>("Networking/Network_Dispatcher");
                if (dispatcherPrefab != null)
                {
                    var dispatcherObj = Instantiate(dispatcherPrefab);
                    dispatcher = dispatcherObj.GetComponent<NetworkActionDispatcher>();
                }
            }

            if (dispatcher != null)
            {
                HostSession.OnSnapshotGenerated += dispatcher.HandleServerSnapshotGenerated;
                var netObj = dispatcher.GetComponent<NetworkObject>();
                if (netObj != null && !netObj.IsSpawned && netManager != null && netManager.IsServer)
                {
                    netObj.Spawn(destroyWithScene: false);
                }
            }

            var bossAgent = FindFirstObjectByType<Unity.Behavior.BehaviorGraphAgent>();
            if (bossAgent != null)
            {
                bossAgent.enabled = true;
            }

            Debug.Log($"<color=#33ff33><b>[NetworkConnectionManager] Host started on LAN Port {serverPort}. Bound to Boss '{resolvedBossName}' ({resolvedBossCurHp}/{resolvedBossMaxHp} HP) and Player '{pName}' ({pCurHp}/{pMaxHp} HP).</b></color>");
            OnRoleStarted?.Invoke(NetworkRole.Host);
        }

        /// <summary>
        /// Khởi chạy Client kết nối tới Host qua địa chỉ IP và Port.
        /// </summary>
        public void StartClient(string ipAddress = null, ushort port = 0)
        {
            EnsureNetworkComponentsInitialized();

            string targetIp = string.IsNullOrEmpty(ipAddress) ? defaultServerIp : ipAddress;
            ushort targetPort = port > 0 ? port : ((targetIp == "127.0.0.1" || targetIp == "localhost") ? GetLastActiveHostPort(serverPort) : serverPort);
            serverPort = targetPort;

            var netManager = NetworkManager.Singleton;
            if (netManager == null)
            {
                Debug.LogError("[NetworkConnectionManager] NetworkManager.Singleton is null! Cannot start Client.");
                return;
            }

            var transport = netManager.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.SetConnectionData(targetIp, targetPort);
            }

            bool clientStarted = netManager.StartClient();
            if (!clientStarted)
            {
                Debug.LogError($"<color=#ff4444><b>[NetworkConnectionManager] NetworkManager.StartClient() failed to connect to {targetIp}:{targetPort}!</b></color>");
                currentRole = NetworkRole.None;
                isConnected = false;
                _hasConnectedBefore = false;
                LobbyLaunchConfig.LastErrorMessage = $"Failed to start client for {targetIp}:{targetPort}.";
                UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                return;
            }

            var bossAgent = FindFirstObjectByType<Unity.Behavior.BehaviorGraphAgent>();
            if (bossAgent != null)
            {
                bossAgent.enabled = false;
                Debug.Log("<color=#33ccff><b>[NetworkConnectionManager] Boss BehaviorGraphAgent disabled on Client (Host Authority only).</b></color>");
            }

            currentRole = NetworkRole.Client;
            isConnected = false; // Chỉ mới bắt đầu handshake, CHƯA kết nối thành công!
            _hasConnectedBefore = false;

            Debug.Log($"<color=#33ccff><b>[NetworkConnectionManager] Connecting to LAN Host at {targetIp}:{targetPort}...</b></color>");
            OnRoleStarted?.Invoke(NetworkRole.Client);
        }

        /// <summary>
        /// Ngắt kết nối và giải phóng phiên đấu.
        /// </summary>
        public void Disconnect()
        {
            _hasConnectedBefore = false;

            if (IsHost)
            {
                ClearActiveHostPort();
            }

            var netManager = NetworkManager.Singleton;
            if (netManager != null && netManager.IsListening)
            {
                netManager.Shutdown();
            }

            if (HostSession != null)
            {
                HostSession.StopSession();
                HostSession = null;
            }

            currentRole = NetworkRole.None;
            isConnected = false;
            IsInCombatScene = false;
            _syncedRoomMembers.Clear();
            _playerSelections.Clear();

            var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
            bridge?.ResetCombatSceneState();

            Debug.Log("[NetworkConnectionManager] Disconnected from network.");
            OnDisconnectedFromServer?.Invoke();
        }

        private void HandleClientConnected(ulong clientId)
        {
            Debug.Log($"[NetworkConnectionManager] Client connected: {clientId}");
            var netManager = NetworkManager.Singleton;
            if (netManager != null && clientId == netManager.LocalClientId)
            {
                isConnected = true;
                _hasConnectedBefore = true;
                Debug.Log("<color=#55ff55><b>[NetworkConnectionManager] Local Client successfully connected to Host session!</b></color>");
            }

            if (IsHost && HostSession != null && clientId != (netManager != null ? netManager.LocalClientId : 0))
            {
                HostSession.AddPlayer(clientId, $"Player {clientId}", CachedStarterCards, 100);
            }

            if (IsHost)
            {
                var connectedList = GetConnectedClientIds();
                NetworkActionDispatcher.Instance?.BroadcastRoomMembers(connectedList.ToArray());
            }

            OnClientConnected?.Invoke(clientId);
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            Debug.Log($"[NetworkConnectionManager] Client disconnected: {clientId}");
            if (IsHost && HostSession != null)
            {
                HostSession.RemovePlayer(clientId);
                var connectedList = GetConnectedClientIds();
                NetworkActionDispatcher.Instance?.BroadcastRoomMembers(connectedList.ToArray());
                OnClientDisconnected?.Invoke(clientId);
            }
            else
            {
                // Nếu đang là Client và nhận được sự kiện ngắt kết nối (từ Host hoặc chính local client)
                var netManager = NetworkManager.Singleton;
                ulong localId = netManager != null ? netManager.LocalClientId : 0;
                bool isServerDisconnect = (clientId == NetworkManager.ServerClientId);
                bool isMyDisconnect = (clientId == localId);

                // Chỉ xử lý ngắt kết nối nếu chính Client này bị disconnect hoặc Host bị shutdown VÀ netManager đã không còn connected
                if ((isMyDisconnect || isServerDisconnect) && (netManager == null || !netManager.IsConnectedClient))
                {
                    if (_hasConnectedBefore)
                    {
                        // ĐÃ TỪNG KẾT NỐI TRONG TRẬN THẬT SỰ -> BỊ MẤT KẾT NỐI KHI ĐANG TRẬN
                        Debug.LogWarning($"<color=#ff6666>[NetworkConnectionManager] Lost connection to Host during combat. Client {clientId} disconnected.</color>");
                        isConnected = true; // Giữ để NetworkHUD nhận diện tình trạng Lost Connection trong trận
                        currentRole = NetworkRole.None;

                        var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
                        bridge?.ResetCombatSceneState();

                        OnClientDisconnected?.Invoke(clientId);
                        OnDisconnectedFromServer?.Invoke();
                    }
                    else
                    {
                        // CHƯA TỪNG KẾT NỐI ĐƯỢC (Handshake timeout / không có Host) -> QUAY LẠI LOBBY, KHÔNG VÔ GAME!
                        Debug.LogWarning($"<color=#ff6666>[NetworkConnectionManager] Initial connection failed. Returning to Lobby...</color>");
                        Disconnect();
                        LobbyLaunchConfig.LastErrorMessage = $"Could not connect to Host on port {serverPort}. Make sure Host is running!";
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                    }
                }
            }
        }

        private readonly List<ulong> _syncedRoomMembers = new List<ulong>();

        /// <summary>
        /// Cập nhật danh sách room members nhận được từ Host qua RPC.
        /// </summary>
        public void SetSyncedRoomMembers(ulong[] clientIds)
        {
            _syncedRoomMembers.Clear();
            if (clientIds != null)
            {
                _syncedRoomMembers.AddRange(clientIds);
            }
        }

        /// <summary>
        /// Lấy danh sách Client IDs hiện đang kết nối trong phòng.
        /// </summary>
        public List<ulong> GetConnectedClientIds()
        {
            var list = new List<ulong>();
            var netManager = NetworkManager.Singleton;
            if (netManager != null && netManager.IsListening)
            {
                if (IsHost && netManager.ConnectedClientsIds != null)
                {
                    foreach (var id in netManager.ConnectedClientsIds)
                    {
                        list.Add(id);
                    }
                }
                else if (IsClient)
                {
                    if (_syncedRoomMembers.Count > 0)
                    {
                        list.AddRange(_syncedRoomMembers);
                    }
                    else
                    {
                        list.Add(0); // Host luôn hiện diện
                        if (isConnected && netManager.LocalClientId != 0 && !list.Contains(netManager.LocalClientId))
                        {
                            list.Add(netManager.LocalClientId);
                        }
                    }
                }
            }
            return list;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            Debug.Log($"[NetworkConnectionManager] Scene loaded: '{scene.name}' (Mode: {mode})");
            bool isCombat = scene.name == "BossWithBT_Viet" || scene.name == "WaveCombat_Viet" || scene.name.Contains("Boss") || scene.name.Contains("Wave");
            IsInCombatScene = isCombat;
            if (isCombat)
            {
                BindCombatSceneEntities();
            }
        }

        /// <summary>
        /// Tự động liên kết các thực thể trong Scene chiến đấu mới tải vào HostSession và Bridge.
        /// </summary>
        public void BindCombatSceneEntities()
        {
            var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
            if (bridge != null)
            {
                bridge.FindSceneReferencesIfMissing();
                bridge.HookSceneEvents();
                var netManager = NetworkManager.Singleton;
                if (netManager != null && netManager.IsListening)
                {
                    bridge.SetLocalClientId(netManager.LocalClientId);
                }
            }

            var bossAgent = FindFirstObjectByType<Unity.Behavior.BehaviorGraphAgent>();

            if (IsHost)
            {
                var bossEntity = FindFirstObjectByType<BossCombatEntity>();
                var playerEntity = FindFirstObjectByType<PlayerCombatEntity>();
                var deckController = FindFirstObjectByType<PlayerDeckController>();

                if (deckController != null && (deckController.DeckSystem == null || deckController.DeckSystem.HandCount == 0))
                {
                    deckController.InitializeCombatDeck();
                }

                CachedStarterCards = deckController != null ? deckController.ResolveDeckCards() : null;

                if (HostSession == null)
                {
                    StartHost();
                    return;
                }

                if (bossEntity != null && HostSession.Boss != null)
                {
                    HostSession.Boss.EntityId = bossEntity.EntityId;
                    HostSession.Boss.BossName = bossEntity.EntityName;
                    HostSession.Boss.CurrentHp = bossEntity.CurrentHp;
                    HostSession.Boss.MaxHp = bossEntity.MaxHp;
                    HostSession.Boss.CurrentBreakGauge = bossEntity.CurrentBreakGauge;
                    HostSession.Boss.MaxBreakGauge = bossEntity.MaxBreakGauge;
                }
                else if (bossEntity == null && HostSession != null)
                {
                    // Chế độ Wave Combat: Vô hiệu hóa phantom boss trong HostSession
                    HostSession.SetWaveCombatMode();

                    // Host tự động triệu hồi quái đầu tiên nếu scene chưa có quái
                    if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null && Game.Gameplay.Combat.EnemyWaveManager.Instance.ActiveEnemyCount == 0 && !Game.Gameplay.Combat.EnemyWaveManager.HasLivingEnemyInScene())
                    {
                        Game.Gameplay.Combat.EnemyWaveManager.Instance.SummonEnemy(Game.Core.Entities.EnemyTier.Creep);
                    }
                }

                // Thiết lập cấu hình 1-4 Players theo đúng Leader và bộ bài 20 lá đã chọn
                var connectedClients = GetConnectedClientIds();
                foreach (var cId in connectedClients)
                {
                    var selection = GetPlayerSelection(cId);
                    var deckData = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(selection.LeaderIndex);
                    int bonusHp = (deckData != null && deckData.LeaderCard != null) ? deckData.LeaderCard.BaseBonusHp : 100;
                    int finalMaxHp = 100 + bonusHp;
                    string leaderName = deckData != null && deckData.LeaderCard != null ? deckData.LeaderCard.LeaderName : "Leader";
                    string pName = (cId == 0) ? $"Host ({leaderName})" : $"Player {cId} ({leaderName})";

                    var existingPlayer = HostSession.GetPlayer(cId);
                    if (existingPlayer == null)
                    {
                        CardDeckSystem customDeck = (cId == 0 && deckController != null) ? deckController.DeckSystem : null;
                        HostSession.AddPlayer(cId, pName, deckData?.Cards, finalMaxHp, $"player_{cId}", customDeck);
                    }
                    else
                    {
                        existingPlayer.PlayerName = pName;
                        existingPlayer.MaxHp = finalMaxHp;
                        existingPlayer.CurrentHp = finalMaxHp;
                        if (cId == 0 && deckController != null && deckController.DeckSystem != null)
                        {
                            existingPlayer.DeckSystem = deckController.DeckSystem;
                        }
                        else if (deckData != null && deckData.Cards != null && deckData.Cards.Count > 0)
                        {
                            existingPlayer.DeckSystem = new CardDeckSystem();
                            existingPlayer.DeckSystem.Initialize(deckData.Cards, startingHand: 5, maxHand: 5);
                        }
                    }

                    if (cId == 0 && playerEntity != null)
                    {
                        playerEntity.SetEntityInfo("player_0", pName);
                        playerEntity.SetHealthDirectly(finalMaxHp);
                    }
                }

                if (bossAgent != null)
                {
                    bossAgent.enabled = true;
                }

                if (bridge != null && HostSession != null)
                {
                    HostSession.OnSnapshotGenerated -= bridge.ApplySnapshot;
                    HostSession.OnSnapshotGenerated += bridge.ApplySnapshot;
                }

                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                if (dispatcher != null && HostSession != null)
                {
                    HostSession.OnSnapshotGenerated -= dispatcher.HandleServerSnapshotGenerated;
                    HostSession.OnSnapshotGenerated += dispatcher.HandleServerSnapshotGenerated;
                }

                // Gửi initial snapshot để tất cả client thấy nhau ngay khi vào combat
                if (HostSession != null)
                {
                    var initialSnapshot = HostSession.GenerateSnapshot();
                    bridge?.ApplySnapshot(initialSnapshot);
                    dispatcher?.HandleServerSnapshotGenerated(initialSnapshot);
                    Debug.Log($"<color=#33ff33><b>[NetworkConnectionManager] Sent initial snapshot with {initialSnapshot.Players?.Length ?? 0} players.</b></color>");
                }
            }
            else if (IsClient)
            {
                if (bossAgent != null)
                {
                    bossAgent.enabled = false;
                }

                var deckCtrl = FindFirstObjectByType<PlayerDeckController>();
                if (deckCtrl != null && (deckCtrl.DeckSystem == null || deckCtrl.DeckSystem.HandCount == 0))
                {
                    deckCtrl.InitializeCombatDeck();
                }

                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                dispatcher?.RegisterClientHandToServer();
            }
        }

        /// <summary>
        /// Kiểm tra xem instance hiện tại có phải là ParrelSync Clone hay không.
        /// </summary>
        public static bool IsParrelSyncClone()
        {
#if UNITY_EDITOR
            try
            {
                var type = System.Type.GetType("ParrelSync.ClonesManager, ParrelSync");
                if (type != null)
                {
                    var method = type.GetMethod("IsClone", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (method != null)
                    {
                        return (bool)method.Invoke(null, null);
                    }
                }
            }
            catch (Exception) { }
#endif
            string cmdLine = System.Environment.CommandLine;
            return cmdLine.Contains("-client") || cmdLine.Contains("-clone");
        }
    }
}
