using System;
using System.Collections.Generic;
using UnityEngine;
using FishNet;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Managing.Scened;
using FishNet.Transporting;
using FishNet.Transporting.Tugboat;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Networking.Server.Session;
using Game.Networking.UI;
using Game.Networking.Discovery;
using Game.Networking.Shared.DTOs;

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
        public string PlayerName;
        public string[] DeckCardIds;

        public PlayerDeckSelection(ulong clientId, int leaderIndex, string leaderId, bool isReady)
            : this(clientId, leaderIndex, leaderId, isReady, null, null)
        {
        }

        public PlayerDeckSelection(ulong clientId, int leaderIndex, string leaderId, bool isReady, string playerName, string[] deckCardIds)
        {
            ClientId = clientId;
            LeaderIndex = leaderIndex;
            LeaderId = leaderId ?? "";
            IsReady = isReady;
            PlayerName = playerName ?? "";
            DeckCardIds = deckCardIds;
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
        [SerializeField] private ushort serverPort = 25303;

        [Header("Runtime State")]
        [SerializeField] private bool autoStart = false;
        [SerializeField] private NetworkRole currentRole = NetworkRole.None;
        [SerializeField] private bool isConnected = false;
        private bool _hasConnectedBefore = false;

        public NetworkRole CurrentRole => currentRole;
        public bool IsConnected => isConnected;
        public bool HasConnectedBefore => _hasConnectedBefore;
        public bool IsNetworkActive => InstanceFinder.NetworkManager != null && (InstanceFinder.NetworkManager.IsServerStarted || InstanceFinder.NetworkManager.ClientManager.Started);
        public ulong LocalClientId
        {
            get
            {
                if (IsHost) return 0;
                var nm = InstanceFinder.NetworkManager;
                if (nm != null && nm.ClientManager != null && nm.ClientManager.Connection != null && nm.ClientManager.Connection.ClientId >= 0)
                {
                    return (ulong)nm.ClientManager.Connection.ClientId;
                }
                return 0;
            }
        }
        public bool IsEffectivelyConnected => isConnected && (IsHost ? (InstanceFinder.NetworkManager != null && InstanceFinder.NetworkManager.IsServerStarted) : (InstanceFinder.NetworkManager != null && InstanceFinder.NetworkManager.IsClientStarted));
        public bool IsHost => currentRole == NetworkRole.Host;
        public bool IsClient => currentRole == NetworkRole.Client;
        public string DefaultServerIp => defaultServerIp;
        public ushort ServerPort => serverPort;
        public bool IsInCombatScene { get; private set; } = false;
        public LanRoomDiscoveryService DiscoveryService { get; private set; }
        public string RoomId { get; private set; }
        public string RoomName { get; set; } = "Card Battle Room";

        private bool _fishNetEventsHooked = false;

        public void LoadNetworkScene(string sceneName)
        {
            var nm = InstanceFinder.NetworkManager;
            if (IsHost && IsNetworkActive && nm != null && nm.SceneManager != null)
            {
                var sld = new SceneLoadData(sceneName) { ReplaceScenes = ReplaceOption.All };
                nm.SceneManager.LoadGlobalScenes(sld);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
        }

        // Quản lý lựa chọn Thủ lĩnh và bộ bài của tối đa 4 người chơi trong phòng
        private readonly Dictionary<ulong, PlayerDeckSelection> _playerSelections = new Dictionary<ulong, PlayerDeckSelection>();
        public IReadOnlyDictionary<ulong, PlayerDeckSelection> PlayerSelections => _playerSelections;

        public void SetPlayerSelection(ulong clientId, int leaderIndex, string leaderId, bool isReady, string playerName = null, string[] deckCardIds = null)
        {
            _playerSelections.TryGetValue(clientId, out var prev);
            string resolvedName = !string.IsNullOrWhiteSpace(playerName) ? playerName.Trim() : prev.PlayerName;
            string[] resolvedDeck = (deckCardIds != null && deckCardIds.Length > 0) ? deckCardIds : prev.DeckCardIds;
            _playerSelections[clientId] = new PlayerDeckSelection(clientId, leaderIndex, leaderId, isReady, resolvedName, resolvedDeck);
            if (IsHost && HostSession != null)
            {
                var sessionPlayer = HostSession.GetPlayer(clientId);
                if (sessionPlayer != null)
                {
                    sessionPlayer.LeaderIndex = leaderIndex;
                }
            }
        }

        public PlayerDeckSelection GetPlayerSelection(ulong clientId)
        {
            if (_playerSelections.TryGetValue(clientId, out var sel))
            {
                return sel;
            }
            return new PlayerDeckSelection(clientId, 0, "Valeria", false, null, null);
        }

        public string ResolvePlayerDisplayName(ulong clientId)
        {
            if (_playerSelections.TryGetValue(clientId, out var sel) && !string.IsNullOrWhiteSpace(sel.PlayerName))
            {
                return sel.PlayerName.Trim();
            }

            if (clientId == 0 && (IsHost || !IsNetworkActive))
            {
                return Game.Core.Settings.GameSettingsManager.GetPlayerName(IsParrelSyncClone());
            }

            return $"Player {clientId + 1}";
        }

        public List<CardDataSO> ResolvePlayerDeckCards(ulong clientId)
        {
            var resolved = new List<CardDataSO>();
            var selection = GetPlayerSelection(clientId);

            if (selection.DeckCardIds != null && selection.DeckCardIds.Length > 0)
            {
                for (int i = 0; i < selection.DeckCardIds.Length; i++)
                {
                    var card = HostCombatSession.ResolveCardData(selection.DeckCardIds[i], null, null);
                    if (card != null)
                    {
                        resolved.Add(card);
                    }
                }
                if (resolved.Count > 0) return resolved;
            }

            var deckData = SelectedDeckHolder.GetPrebuiltDeck(selection.LeaderIndex);
            if (deckData != null && deckData.Cards != null && deckData.Cards.Count > 0)
            {
                resolved.AddRange(deckData.Cards);
                return resolved;
            }

            if (CachedStarterCards != null && CachedStarterCards.Count > 0)
            {
                resolved.AddRange(CachedStarterCards);
                return resolved;
            }

            var defaultPrebuilt = SelectedDeckHolder.GetPrebuiltDeck(0);
            if (defaultPrebuilt != null && defaultPrebuilt.Cards != null && defaultPrebuilt.Cards.Count > 0)
            {
                resolved.AddRange(defaultPrebuilt.Cards);
                return resolved;
            }

            var db = SelectedDeckHolder.GetDatabase();
            if (db != null && db.AllCards != null && db.AllCards.Count > 0)
            {
                for (int i = 0; i < SelectedDeckHolder.RequiredDeckSize; i++)
                {
                    resolved.Add(db.AllCards[i % db.AllCards.Count]);
                }
            }

            return resolved;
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
            Application.runInBackground = true;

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
            EnsureDiscoveryService();
        }

        private void EnsureDiscoveryService()
        {
            if (DiscoveryService == null)
            {
                DiscoveryService = GetComponent<LanRoomDiscoveryService>();
                if (DiscoveryService == null)
                {
                    DiscoveryService = gameObject.AddComponent<LanRoomDiscoveryService>();
                }
            }
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
#endif
        }

        private void StartAdvertisingRoom()
        {
            EnsureDiscoveryService();
            if (DiscoveryService == null || !IsHost || serverPort == 0)
            {
                return;
            }

            if (string.IsNullOrEmpty(RoomId))
            {
                RoomId = Guid.NewGuid().ToString("N");
            }

            DiscoveryService.StartAdvertising(BuildRoomAdvertisement());
        }

        public void RefreshRoomAdvertisement()
        {
            if (!IsHost || DiscoveryService == null || string.IsNullOrEmpty(RoomId))
            {
                return;
            }

            DiscoveryService.UpdateAdvertisement(BuildRoomAdvertisement());
        }

        private RoomAdvertisementDto BuildRoomAdvertisement()
        {
            var members = GetConnectedClientIds();
            return new RoomAdvertisementDto
            {
                RoomId = RoomId,
                RoomName = string.IsNullOrEmpty(RoomName) ? "Card Battle Room" : RoomName,
                GameplayPort = serverPort,
                PlayerCount = Mathf.Clamp(members.Count, 0, 4),
                MaxPlayers = 4,
                Mode = "LAN",
                State = IsInCombatScene ? "InGame" : "Open"
            };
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
            EnsureNetworkComponentsInitialized();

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
            if (Instance != this) return;

            Disconnect();
            var netManager = InstanceFinder.NetworkManager;
            if (netManager != null && _fishNetEventsHooked)
            {
                if (netManager.ServerManager != null)
                {
                    netManager.ServerManager.OnAuthenticationResult -= HandleServerAuthenticationResult;
                    netManager.ServerManager.OnRemoteConnectionState -= HandleServerRemoteConnectionState;
                }
                if (netManager.ClientManager != null)
                {
                    netManager.ClientManager.OnAuthenticated -= HandleClientAuthenticated;
                    netManager.ClientManager.OnClientConnectionState -= HandleClientConnectionState;
                }
                _fishNetEventsHooked = false;
            }
            Instance = null;
        }

        private void OnApplicationQuit()
        {
            if (Instance != this) return;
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

            if (IsHost && IsNetworkActive)
            {
                _presencePruneTimer += Time.unscaledDeltaTime;
                if (_presencePruneTimer >= 1.0f)
                {
                    _presencePruneTimer = 0f;
                    PruneTimedOutRoomClients();
                }
            }
            else if (IsClient && IsConnected)
            {
                _presenceHeartbeatTimer += Time.unscaledDeltaTime;
                if (_presenceHeartbeatTimer >= ClientPresenceHeartbeatInterval)
                {
                    _presenceHeartbeatTimer = 0f;
                    NetworkActionDispatcher.Instance?.SubmitRoomPresence(IsLocalPlayerInRoom || IsInCombatScene);
                }
            }
        }

        public void EnsureNetworkComponentsInitialized()
        {
            var netManager = GetComponent<NetworkManager>() ?? InstanceFinder.NetworkManager;
            if (netManager == null)
            {
                var fnObj = new GameObject("[FishNet_Core]");
                fnObj.SetActive(false);
                var tugboat = fnObj.AddComponent<Tugboat>();
                tugboat.SetMaximumClients(4);
                netManager = fnObj.AddComponent<NetworkManager>();
                netManager.SpawnablePrefabs = ScriptableObject.CreateInstance<SinglePrefabObjects>();
                fnObj.SetActive(true);
            }
            else
            {
                var tugboat = netManager.GetComponent<Tugboat>() ?? netManager.gameObject.AddComponent<Tugboat>();
                tugboat.SetMaximumClients(4);
            }

            if (netManager != null && netManager.ServerManager != null && netManager.ClientManager != null && !_fishNetEventsHooked)
            {
                _fishNetEventsHooked = true;
                netManager.ServerManager.OnAuthenticationResult += HandleServerAuthenticationResult;
                netManager.ServerManager.OnRemoteConnectionState += HandleServerRemoteConnectionState;
                netManager.ClientManager.OnAuthenticated += HandleClientAuthenticated;
                netManager.ClientManager.OnClientConnectionState += HandleClientConnectionState;
            }

            if (GetComponent<NetworkCombatBridge>() == null)
            {
                gameObject.AddComponent<NetworkCombatBridge>();
            }

            var dispatcher = GetComponent<NetworkActionDispatcher>();
            if (dispatcher == null)
            {
                dispatcher = gameObject.AddComponent<NetworkActionDispatcher>();
            }
            dispatcher.EnsureBroadcastsRegistered();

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
        public static ushort ResolveAvailablePort(ushort defaultPort = 25303)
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

        public static ushort GetLastActiveHostPort(ushort fallbackPort = 25303)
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

        public static string GetLocalIpAddress()
        {
            try
            {
                string fallbackIp = null;
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up)
                        continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Tunnel)
                        continue;

                    var ipProps = ni.GetIPProperties();
                    bool hasGateway = false;
                    foreach (var gw in ipProps.GatewayAddresses)
                    {
                        if (gw.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                            !gw.Address.Equals(System.Net.IPAddress.Any) &&
                            !gw.Address.ToString().Equals("0.0.0.0"))
                        {
                            hasGateway = true;
                            break;
                        }
                    }

                    foreach (var u in ipProps.UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
                            continue;
                        if (System.Net.IPAddress.IsLoopback(u.Address))
                            continue;

                        string ipStr = u.Address.ToString();
                        if (ipStr.StartsWith("169.254."))
                            continue;

                        if (hasGateway)
                            return ipStr;

                        if (fallbackIp == null)
                            fallbackIp = ipStr;
                    }
                }

                if (!string.IsNullOrEmpty(fallbackIp))
                    return fallbackIp;

                foreach (var ip in System.Net.Dns.GetHostEntry(System.Net.Dns.GetHostName()).AddressList)
                {
                    if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                        !System.Net.IPAddress.IsLoopback(ip) &&
                        !ip.ToString().StartsWith("169.254."))
                        return ip.ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }

        public static bool TryResolveEndpoint(string rawHost, ushort defaultPort, out string resolvedIp, out ushort resolvedPort)
        {
            resolvedPort = defaultPort;
            string host = string.IsNullOrWhiteSpace(rawHost) ? "127.0.0.1" : rawHost.Trim();

            int colonIdx = host.LastIndexOf(':');
            if (colonIdx > 0 && colonIdx < host.Length - 1 && ushort.TryParse(host.Substring(colonIdx + 1), out ushort parsedPort))
            {
                host = host.Substring(0, colonIdx).Trim();
                resolvedPort = parsedPort;
            }

            if (System.Net.IPAddress.TryParse(host, out _))
            {
                resolvedIp = host;
                return true;
            }

            try
            {
                var addrs = System.Net.Dns.GetHostAddresses(host);
                foreach (var a in addrs)
                {
                    if (a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    {
                        resolvedIp = a.ToString();
                        return true;
                    }
                }
                if (addrs.Length > 0)
                {
                    resolvedIp = addrs[0].ToString();
                    return true;
                }
            }
            catch { }

            resolvedIp = host;
            return false;
        }

        /// <summary>
        /// Khởi chạy Host (vừa là Server vừa là Local Player 1).
        /// Tự động trích xuất thông số thực tế từ BossCombatEntity (500 HP) và PlayerCombatEntity trong Scene.
        /// </summary>
        public void StartHost(string bossName = null, int bossHp = -1, int bossShield = 0, ushort port = 0)
        {
            EnsureNetworkComponentsInitialized();

            if (port > 0) serverPort = port;

            var netManager = InstanceFinder.NetworkManager;
            if (netManager == null)
            {
                Debug.LogError("[NetworkConnectionManager] FishNet NetworkManager is null! Cannot start Host.");
                return;
            }

            // Tự động kiểm tra và chọn port khả dụng nếu port 7777 bị bận
            ushort selectedPort = ResolveAvailablePort(serverPort);
            serverPort = selectedPort;

            var transport = netManager.GetComponent<Tugboat>();
            if (transport != null)
            {
                transport.SetServerBindAddress("0.0.0.0", IPAddressType.IPv4);
                transport.SetPort(serverPort);
                transport.SetClientAddress("127.0.0.1");
            }

            bool serverStarted = netManager.ServerManager.StartConnection(serverPort);
            if (!serverStarted)
            {
                Debug.LogError($"<color=#ff4444><b>[NetworkConnectionManager] ServerManager.StartConnection() failed on port {serverPort}!</b></color>");
                currentRole = NetworkRole.None;
                isConnected = false;
                return;
            }

            netManager.ClientManager.StartConnection("127.0.0.1", serverPort);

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
            float curBreak = bossEntity != null ? bossEntity.CurrentBreakGauge : maxBreak;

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
            string pName = Game.Core.Settings.GameSettingsManager.GetPlayerName();
            if (string.IsNullOrWhiteSpace(pName))
            {
                pName = playerEntity != null ? playerEntity.EntityName : "Host Player";
            }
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
                dispatcher = gameObject.AddComponent<NetworkActionDispatcher>();
            }
            dispatcher.EnsureBroadcastsRegistered();
            HostSession.OnSnapshotGenerated += dispatcher.HandleServerSnapshotGenerated;

            var bossAgent = FindFirstObjectByType<Unity.Behavior.BehaviorGraphAgent>();
            if (bossAgent != null)
            {
                bossAgent.enabled = true;
            }

            Debug.Log($"<color=#33ff33><b>[NetworkConnectionManager] Host started on LAN Port {serverPort}. Bound to Boss '{resolvedBossName}' ({resolvedBossCurHp}/{resolvedBossMaxHp} HP) and Player '{pName}' ({pCurHp}/{pMaxHp} HP).</b></color>");
            StartAdvertisingRoom();
            OnRoleStarted?.Invoke(NetworkRole.Host);
        }

        /// <summary>
        /// Khởi chạy Client kết nối tới Host qua địa chỉ IP và Port.
        /// </summary>
        public void StartClient(string ipAddress = null, ushort port = 0)
        {
            EnsureNetworkComponentsInitialized();

            string rawHost = string.IsNullOrEmpty(ipAddress) ? defaultServerIp : ipAddress;
            ushort initialPort = port > 0 ? port : ((rawHost == "127.0.0.1" || rawHost == "localhost") ? GetLastActiveHostPort(serverPort) : serverPort);
            TryResolveEndpoint(rawHost, initialPort, out string targetIp, out ushort targetPort);
            serverPort = targetPort;

            var netManager = InstanceFinder.NetworkManager;
            if (netManager == null)
            {
                Debug.LogError("[NetworkConnectionManager] FishNet NetworkManager is null! Cannot start Client.");
                return;
            }

            var transport = netManager.GetComponent<Tugboat>();
            if (transport != null)
            {
                transport.SetClientAddress(targetIp);
                transport.SetPort(targetPort);
            }

            bool clientStarted = netManager.ClientManager.StartConnection(targetIp, targetPort);
            if (!clientStarted)
            {
                Debug.LogError($"<color=#ff4444><b>[NetworkConnectionManager] ClientManager.StartConnection() failed to connect to {targetIp}:{targetPort}!</b></color>");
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
            if (IsClient && !IsHost)
            {
                NetworkActionDispatcher.Instance?.SubmitRoomPresence(false);
            }

            _hasConnectedBefore = false;
            IsLocalPlayerInRoom = false;

            if (IsHost)
            {
                DiscoveryService?.StopAdvertising();
                RoomId = null;
                ClearActiveHostPort();
            }

            var netManager = InstanceFinder.NetworkManager;
            if (netManager != null)
            {
                if (netManager.ClientManager != null && netManager.ClientManager.Started)
                {
                    netManager.ClientManager.StopConnection();
                }
                if (netManager.ServerManager != null && netManager.ServerManager.Started)
                {
                    netManager.ServerManager.StopConnection(true);
                }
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
            _disconnectedClientIds.Clear();
            _clientRoomPresences.Clear();

            var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
            bridge?.ResetCombatSceneState();

            Debug.Log("[NetworkConnectionManager] Disconnected from network.");
            OnDisconnectedFromServer?.Invoke();
        }

        private void HandleServerAuthenticationResult(NetworkConnection conn, bool authenticated)
        {
            if (!authenticated || conn == null) return;
            HandleClientConnected((ulong)Mathf.Max(0, conn.ClientId));
        }

        private void HandleServerRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState == RemoteConnectionState.Stopped && conn != null)
            {
                HandleClientDisconnected((ulong)Mathf.Max(0, conn.ClientId));
            }
        }

        private void HandleClientAuthenticated()
        {
            if (IsHost) return;
            ulong myId = LocalClientId;
            isConnected = true;
            _hasConnectedBefore = true;
            IsLocalPlayerInRoom = true;
            Debug.Log($"<color=#55ff55><b>[NetworkConnectionManager] Local Client ({myId}) successfully connected to Host session!</b></color>");

            NetworkCombatBridge.Instance?.SetLocalClientId(myId);
            NetworkActionDispatcher.Instance?.SubmitRoomPresence(true);
            NetworkActionDispatcher.Instance?.SubmitLocalIdentityAndDeck(isReady: true);
            NetworkActionDispatcher.Instance?.RequestRoomMembers();
            NetworkActionDispatcher.Instance?.RequestSnapshot();
            OnClientConnected?.Invoke(myId);
        }

        private void HandleClientConnectionState(ClientConnectionStateArgs args)
        {
            if (IsHost || currentRole != NetworkRole.Client) return;
            if (args.ConnectionState == LocalConnectionState.Stopped)
            {
                HandleClientDisconnected(LocalClientId);
            }
        }

        private struct ClientRoomPresence
        {
            public bool IsInRoom;
            public float LastVerifiedUnscaledTime;
        }

        private readonly HashSet<ulong> _disconnectedClientIds = new HashSet<ulong>();
        private readonly Dictionary<ulong, ClientRoomPresence> _clientRoomPresences = new Dictionary<ulong, ClientRoomPresence>();
        private float _presenceHeartbeatTimer = 0f;
        private float _presencePruneTimer = 0f;
        private const float ClientPresenceHeartbeatInterval = 1.5f;
        private const float ClientPresenceTimeoutSeconds = 5.0f;

        /// <summary>
        /// Xác thực phía Local Client xem người chơi có đang thực sự ở trong phòng (InRoom / Combat) hay đang ở ngoài Lobby.
        /// </summary>
        public bool IsLocalPlayerInRoom { get; set; } = false;

        public bool IsClientInRoom(ulong clientId)
        {
            if (clientId == 0) return IsHost;
            if (_disconnectedClientIds.Contains(clientId)) return false;
            return _clientRoomPresences.TryGetValue(clientId, out var presence) && presence.IsInRoom;
        }

        public void UpdateClientRoomPresence(ulong clientId, bool isInRoom)
        {
            if (!IsHost || clientId == 0) return;

            if (isInRoom)
            {
                _disconnectedClientIds.Remove(clientId);
                _clientRoomPresences[clientId] = new ClientRoomPresence
                {
                    IsInRoom = true,
                    LastVerifiedUnscaledTime = Time.unscaledTime
                };
            }
            else
            {
                _clientRoomPresences[clientId] = new ClientRoomPresence
                {
                    IsInRoom = false,
                    LastVerifiedUnscaledTime = Time.unscaledTime
                };
                HandleClientDisconnected(clientId);

                var nm = InstanceFinder.NetworkManager;
                if (nm != null && nm.ServerManager != null && nm.ServerManager.Clients != null
                    && nm.ServerManager.Clients.TryGetValue((int)clientId, out var conn)
                    && conn != null && conn.IsActive)
                {
                    conn.Disconnect(false);
                }
            }
        }

        public void PruneTimedOutRoomClients()
        {
            if (!IsHost || _clientRoomPresences.Count == 0) return;

            float now = Time.unscaledTime;
            var staleIds = new List<ulong>();
            foreach (var kvp in _clientRoomPresences)
            {
                if (kvp.Key == 0 || !kvp.Value.IsInRoom) continue;
                if (now - kvp.Value.LastVerifiedUnscaledTime > ClientPresenceTimeoutSeconds)
                {
                    staleIds.Add(kvp.Key);
                }
            }

            for (int i = 0; i < staleIds.Count; i++)
            {
                Debug.LogWarning($"<color=#ffaa00>[NetworkConnectionManager] Client {staleIds[i]} timed out room presence verification (>{ClientPresenceTimeoutSeconds}s). Removing from room.</color>");
                UpdateClientRoomPresence(staleIds[i], false);
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            Debug.Log($"[NetworkConnectionManager] Client connected: {clientId}");
            _disconnectedClientIds.Remove(clientId);
            if (IsHost && clientId != 0)
            {
                _clientRoomPresences[clientId] = new ClientRoomPresence
                {
                    IsInRoom = true,
                    LastVerifiedUnscaledTime = Time.unscaledTime
                };
            }

            if (IsHost && HostSession != null && clientId != 0)
            {
                var cardsToUse = ResolvePlayerDeckCards(clientId);
                string pName = ResolvePlayerDisplayName(clientId);
                HostSession.AddPlayer(clientId, pName, cardsToUse, 100);

                if (IsInCombatScene)
                {
                    var snapshot = HostSession.GenerateSnapshot();
                    NetworkCombatBridge.Instance?.ApplySnapshot(snapshot);
                    NetworkActionDispatcher.Instance?.HandleServerSnapshotGenerated(snapshot);
                }
            }

            if (IsHost)
            {
                var connectedList = GetConnectedClientIds();
                NetworkActionDispatcher.Instance?.BroadcastRoomMembers(connectedList.ToArray());
                RefreshRoomAdvertisement();
            }

            OnClientConnected?.Invoke(clientId);
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            Debug.Log($"[NetworkConnectionManager] Client disconnected: {clientId}");
            if (IsHost)
            {
                if (clientId != 0)
                {
                    _disconnectedClientIds.Add(clientId);
                    _playerSelections.Remove(clientId);
                    _clientRoomPresences[clientId] = new ClientRoomPresence
                    {
                        IsInRoom = false,
                        LastVerifiedUnscaledTime = Time.unscaledTime
                    };
                }
                HostSession?.RemovePlayer(clientId);
                var connectedList = GetConnectedClientIds();
                NetworkActionDispatcher.Instance?.BroadcastRoomMembers(connectedList.ToArray());
                NetworkActionDispatcher.Instance?.HandleClientDisconnectedFromRoom(clientId);
                RefreshRoomAdvertisement();
                OnClientDisconnected?.Invoke(clientId);
            }
            else if (IsClient)
            {
                var netManager = InstanceFinder.NetworkManager;
                if (netManager == null || !netManager.IsClientStarted)
                {
                    if (_hasConnectedBefore)
                    {
                        Debug.LogWarning($"<color=#ff6666>[NetworkConnectionManager] Lost connection to Host during combat. Client {clientId} disconnected. Returning to Lobby...</color>");
                        _hasConnectedBefore = false;
                        IsLocalPlayerInRoom = false;
                        isConnected = false;
                        currentRole = NetworkRole.None;
                        IsInCombatScene = false;
                        _syncedRoomMembers.Clear();
                        _playerSelections.Clear();
                        _disconnectedClientIds.Clear();
                        if (netManager != null && netManager.ClientManager != null && netManager.ClientManager.Started)
                        {
                            netManager.ClientManager.StopConnection();
                        }

                        LobbyLaunchConfig.LastErrorMessage = "Mất kết nối tới chủ phòng.";
                        LobbyLaunchConfig.SetPendingPopup("MẤT KẾT NỐI", "Mất kết nối tới chủ phòng.\nĐã tự động quay về phòng chờ.", 3f);

                        if (Game.Core.Map.MapSelectionUI.Instance != null)
                        {
                            Game.Core.Map.MapSelectionUI.Instance.ResetMapSession();
                        }
                        if (MapManager.Instance != null)
                        {
                            MapManager.Instance.ResetProgress();
                        }

                        var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
                        bridge?.ResetCombatSceneState();

                        OnClientDisconnected?.Invoke(clientId);
                        OnDisconnectedFromServer?.Invoke();

                        if (Application.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby_Viet")
                        {
                            UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"<color=#ff6666>[NetworkConnectionManager] Initial connection failed. Returning to Lobby...</color>");
                        Disconnect();
                        LobbyLaunchConfig.LastErrorMessage = $"Could not connect to Host on port {serverPort}. Make sure Host is running!";
                        LobbyLaunchConfig.SetPendingPopup("MẤT KẾT NỐI", $"Không thể kết nối tới chủ phòng (port {serverPort}).", 3f);
                        OnDisconnectedFromServer?.Invoke();
                        if (Application.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby_Viet")
                        {
                            UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                        }
                    }
                }
            }
        }

        private readonly List<ulong> _syncedRoomMembers = new List<ulong>();

        /// <summary>
        /// Cập nhật danh sách room members nhận được từ Host qua Broadcast.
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
            if (IsNetworkActive)
            {
                if (IsHost)
                {
                    list.Add(0);
                    var netManager = InstanceFinder.NetworkManager;
                    if (netManager != null && netManager.ServerManager != null && netManager.ServerManager.Clients != null)
                    {
                        foreach (var kvp in netManager.ServerManager.Clients)
                        {
                            if (kvp.Value == null || !kvp.Value.IsActive || kvp.Value.Disconnecting) continue;
                            ulong cid = (ulong)Mathf.Max(0, kvp.Key);
                            if (cid != 0 && _disconnectedClientIds.Contains(cid)) continue;
                            if (cid != 0 && _clientRoomPresences.TryGetValue(cid, out var presence) && !presence.IsInRoom) continue;
                            if (!list.Contains(cid))
                            {
                                list.Add(cid);
                            }
                        }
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
                        ulong myId = LocalClientId;
                        if (isConnected && myId != 0 && !list.Contains(myId))
                        {
                            list.Add(myId);
                        }
                    }
                }
            }
            return list;
        }

        public void ResetAllCombatStateForFreshRun()
        {
            if (Game.Core.Deck.PlayerRunInventory.Instance != null)
            {
                var invGo = Game.Core.Deck.PlayerRunInventory.Instance.gameObject;
                Game.Core.Deck.PlayerRunInventory.Instance.ResetInventory();
                if (Application.isPlaying)
                {
                    Destroy(invGo);
                }
                else
                {
                    DestroyImmediate(invGo);
                }
            }

            if (MapManager.Instance != null)
            {
                MapManager.Instance.ResetProgress();
            }

            if (Game.Core.Map.MapSelectionUI.Instance != null)
            {
                Game.Core.Map.MapSelectionUI.Instance.ResetMapSession();
            }

            if (NetworkCombatBridge.Instance != null)
            {
                NetworkCombatBridge.Instance.ResetCombatSceneState();
            }

            if (NetworkActionDispatcher.Instance != null)
            {
                NetworkActionDispatcher.Instance.ClearCombatSessionState();
            }

            if (Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance != null)
            {
                Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance.ResetRewardFlowFlag();
            }
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            Debug.Log($"[NetworkConnectionManager] Scene loaded: '{scene.name}' (Mode: {mode})");
            bool isCombat = scene.name == "BossWithBT_Viet" || scene.name == "WaveCombat_Viet" || scene.name.Contains("Boss") || scene.name.Contains("Wave");
            bool isLobby = scene.name == "Lobby_Viet" || scene.name.Contains("Lobby");
            IsInCombatScene = isCombat;

            if (isLobby)
            {
                ResetAllCombatStateForFreshRun();
            }

            if (IsHost && _clientRoomPresences.Count > 0)
            {
                var keys = new List<ulong>(_clientRoomPresences.Keys);
                float now = Time.unscaledTime;
                for (int i = 0; i < keys.Count; i++)
                {
                    var p = _clientRoomPresences[keys[i]];
                    if (p.IsInRoom)
                    {
                        p.LastVerifiedUnscaledTime = now;
                        _clientRoomPresences[keys[i]] = p;
                    }
                }
            }
            else if (IsClient && (isCombat || (isConnected && (scene.name == "Lobby_Viet" || scene.name.Contains("Lobby")))))
            {
                IsLocalPlayerInRoom = true;
                NetworkActionDispatcher.Instance?.SubmitRoomPresence(true);
            }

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
                if (IsNetworkActive)
                {
                    bridge.SetLocalClientId(LocalClientId);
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

                HostSession.ResetForNewMatch();
                _serverTickTimer = 0f;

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
                    //if (Game.Gameplay.Combat.EnemyWaveManager.Instance != null && Game.Gameplay.Combat.EnemyWaveManager.Instance.ActiveEnemyCount == 0 && !Game.Gameplay.Combat.EnemyWaveManager.HasLivingEnemyInScene())
                    //{
                    //    Game.Gameplay.Combat.EnemyWaveManager.Instance.SummonEnemy(Game.Core.Entities.EnemyTier.Creep);
                    //}
                }

                // Thiết lập cấu hình 1-4 Players theo đúng Leader và bộ bài 20 lá đã chọn
                var connectedClients = GetConnectedClientIds();
                foreach (var cId in connectedClients)
                {
                    var selection = GetPlayerSelection(cId);
                    var deckData = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(selection.LeaderIndex);
                    int bonusHp = (deckData != null && deckData.LeaderCard != null) ? deckData.LeaderCard.BaseBonusHp : 100;
                    int finalMaxHp = 100 + bonusHp;
                    string pName = ResolvePlayerDisplayName(cId);

                    var existingPlayer = HostSession.GetPlayer(cId);
                    var cardsForPlayer = ResolvePlayerDeckCards(cId);
                    if (existingPlayer == null)
                    {
                        CardDeckSystem customDeck = (cId == 0 && deckController != null) ? deckController.DeckSystem : null;
                        HostSession.AddPlayer(cId, pName, cardsForPlayer, finalMaxHp, $"player_{cId}", customDeck);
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
                        else if (cardsForPlayer != null && cardsForPlayer.Count > 0)
                        {
                            existingPlayer.DeckSystem = new CardDeckSystem();
                            existingPlayer.DeckSystem.Initialize(cardsForPlayer, startingHand: 5, maxHand: 5);
                        }
                    }

                    var syncedPlayer = HostSession.GetPlayer(cId);
                    if (syncedPlayer != null)
                    {
                        syncedPlayer.LeaderIndex = selection.LeaderIndex;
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
                dispatcher?.SubmitLocalIdentityAndDeck(isReady: true);
                dispatcher?.RequestSnapshot();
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
