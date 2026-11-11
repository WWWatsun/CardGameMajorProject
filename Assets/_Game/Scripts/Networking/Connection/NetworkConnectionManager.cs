using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Networking.CustomTransport;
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

        public PlayerDeckSelection(ulong clientId, int leaderIndex, string leaderId, bool isReady)
        {
            ClientId = clientId;
            LeaderIndex = leaderIndex;
            LeaderId = leaderId ?? "";
            IsReady = isReady;
        }
    }

    /// <summary>
    /// Quản lý kết nối mạng LAN / Direct IP sử dụng Custom TCP Socket Transport.
    /// Đóng vai trò là điểm khởi chạy cho Host (kèm HostCombatSession) và Client.
    /// Hoàn toàn độc lập, không phụ thuộc vào framework bên ngoài như FishNet.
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
        public bool IsNetworkActive => CustomNetworkTransport.Instance != null && CustomNetworkTransport.Instance.IsActive;
        public ulong LocalClientId => IsHost ? 0 : (CustomNetworkTransport.Instance != null ? CustomNetworkTransport.Instance.LocalClientId : 0);
        public bool IsEffectivelyConnected => isConnected && (CustomNetworkTransport.Instance != null && (IsHost ? CustomNetworkTransport.Instance.IsServerStarted : CustomNetworkTransport.Instance.IsClientStarted));
        public bool IsHost => currentRole == NetworkRole.Host;
        public bool IsClient => currentRole == NetworkRole.Client;
        public string DefaultServerIp => defaultServerIp;
        public ushort ServerPort => serverPort;
        public bool IsInCombatScene { get; private set; } = false;
        public LanRoomDiscoveryService DiscoveryService { get; private set; }
        public string RoomId { get; private set; }
        public string RoomName { get; set; } = "Card Battle Room";

        private bool _transportEventsHooked = false;

        public void LoadNetworkScene(string sceneName)
        {
            if (IsHost && IsNetworkActive)
            {
                CustomNetworkTransport.Instance?.ServerBroadcast(PacketType.SceneChange, sceneName);
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
        }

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
            return new PlayerDeckSelection(clientId, 0, Game.Core.Deck.SelectedDeckHolder.GetLeaderName(0), false);
        }

        // Host Authority Session
        public HostCombatSession HostSession { get; private set; }

        // Cache danh sách lá bài bộ bài của Host khi bắt đầu chiến đấu
        public IReadOnlyList<CardDataSO> CachedStarterCards { get; private set; }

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

            if (LobbyLaunchConfig.HasConfig)
            {
                NetworkRole desiredRole = LobbyLaunchConfig.DesiredRole;
                string targetIp = LobbyLaunchConfig.TargetIp;
                ushort targetPort = LobbyLaunchConfig.TargetPort;
                LobbyLaunchConfig.Reset();

                if (desiredRole == NetworkRole.Host)
                {
                    StartHost(port: targetPort);
                    return;
                }
                else if (desiredRole == NetworkRole.Client)
                {
                    StartClient(targetIp, targetPort);
                    return;
                }
            }

            if (autoStart)
            {
                if (currentRole == NetworkRole.Host)
                {
                    StartHost();
                }
                else if (currentRole == NetworkRole.Client)
                {
                    StartClient();
                }
            }

            bool isCombat = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "BossWithBT_Viet" ||
                            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "WaveCombat_Viet";
            if (isCombat)
            {
                BindCombatSceneEntities();
            }
        }

        private void OnDestroy()
        {
            Disconnect();
            var transport = GetComponent<CustomNetworkTransport>();
            if (transport != null && _transportEventsHooked)
            {
                transport.OnClientConnected -= HandleClientConnected;
                transport.OnClientDisconnected -= HandleClientDisconnected;
                transport.OnDisconnectedFromServer -= HandleDisconnectedFromServer;
                _transportEventsHooked = false;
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
            var transport = GetComponent<CustomNetworkTransport>();
            if (transport == null)
            {
                transport = gameObject.AddComponent<CustomNetworkTransport>();
            }

            if (!_transportEventsHooked)
            {
                _transportEventsHooked = true;
                transport.OnClientConnected += HandleClientConnected;
                transport.OnClientDisconnected += HandleClientDisconnected;
                transport.OnDisconnectedFromServer += HandleDisconnectedFromServer;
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

            EnsureDiscoveryService();
        }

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
                    string content = System.IO.File.ReadAllText(path).Trim();
                    string[] parts = content.Split(':');
                    if (parts.Length >= 1 && ushort.TryParse(parts[0], out ushort savedPort))
                    {
                        if (parts.Length >= 2 && int.TryParse(parts[1], out int pid))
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

        public void StartHost(string bossName = null, int bossHp = -1, int bossShield = 0, ushort port = 0)
        {
            EnsureNetworkComponentsInitialized();

            if (port > 0) serverPort = port;

            ushort selectedPort = ResolveAvailablePort(serverPort);
            serverPort = selectedPort;

            var transport = CustomNetworkTransport.Instance;
            if (transport == null)
            {
                transport = gameObject.AddComponent<CustomNetworkTransport>();
            }

            bool serverStarted = transport.StartServer(serverPort);
            if (!serverStarted)
            {
                Debug.LogError($"<color=#ff4444><b>[NetworkConnectionManager] Failed to start Server on port {serverPort}!</b></color>");
                currentRole = NetworkRole.None;
                isConnected = false;
                return;
            }

            SaveActiveHostPort(serverPort);

            currentRole = NetworkRole.Host;
            isConnected = true;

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

            var playerEntity = FindFirstObjectByType<PlayerCombatEntity>();
            var deckController = FindFirstObjectByType<PlayerDeckController>();

            string pId = "player_0";
            string pName = playerEntity != null ? playerEntity.EntityName : "Host Player";
            int pMaxHp = playerEntity != null ? playerEntity.MaxHp : 100;
            int pCurHp = playerEntity != null ? playerEntity.CurrentHp : pMaxHp;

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

            Debug.Log($"<color=#33ff33><b>[NetworkConnectionManager] Host started on TCP Port {serverPort}. Bound to Boss '{resolvedBossName}' ({resolvedBossCurHp}/{resolvedBossMaxHp} HP) and Player '{pName}' ({pCurHp}/{pMaxHp} HP).</b></color>");
            StartAdvertisingRoom();
            OnRoleStarted?.Invoke(NetworkRole.Host);
        }

        public void StartClient(string ipAddress = null, ushort port = 0)
        {
            EnsureNetworkComponentsInitialized();

            string rawHost = string.IsNullOrEmpty(ipAddress) ? defaultServerIp : ipAddress;
            ushort initialPort = port > 0 ? port : ((rawHost == "127.0.0.1" || rawHost == "localhost") ? GetLastActiveHostPort(serverPort) : serverPort);
            TryResolveEndpoint(rawHost, initialPort, out string targetIp, out ushort targetPort);
            serverPort = targetPort;

            var transport = CustomNetworkTransport.Instance;
            if (transport == null)
            {
                transport = gameObject.AddComponent<CustomNetworkTransport>();
            }

            bool clientStarted = transport.StartClient(targetIp, targetPort);
            if (!clientStarted)
            {
                Debug.LogError($"<color=#ff4444><b>[NetworkConnectionManager] Failed to connect to {targetIp}:{targetPort}!</b></color>");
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
            }

            currentRole = NetworkRole.Client;
            isConnected = false;
            _hasConnectedBefore = false;

            Debug.Log($"<color=#33ccff><b>[NetworkConnectionManager] Connecting to Host at {targetIp}:{targetPort}...</b></color>");
            OnRoleStarted?.Invoke(NetworkRole.Client);
        }

        public void Disconnect()
        {
            _hasConnectedBefore = false;

            if (IsHost)
            {
                DiscoveryService?.StopAdvertising();
                RoomId = null;
                ClearActiveHostPort();
            }

            var transport = CustomNetworkTransport.Instance;
            if (transport != null)
            {
                transport.StopAll();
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

            var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
            bridge?.ResetCombatSceneState();

            Debug.Log("[NetworkConnectionManager] Disconnected from network.");
            OnDisconnectedFromServer?.Invoke();
        }

        private readonly HashSet<ulong> _disconnectedClientIds = new HashSet<ulong>();

        private void HandleClientConnected(ulong clientId)
        {
            if (IsClient)
            {
                ulong myId = LocalClientId;
                isConnected = true;
                _hasConnectedBefore = true;
                Debug.Log($"<color=#55ff55><b>[NetworkConnectionManager] Local Client ({myId}) successfully connected to Host session!</b></color>");

                NetworkCombatBridge.Instance?.SetLocalClientId(myId);
                NetworkActionDispatcher.Instance?.RequestRoomMembers();
                NetworkActionDispatcher.Instance?.RequestSnapshot();
                OnClientConnected?.Invoke(myId);
                return;
            }

            Debug.Log($"[NetworkConnectionManager] Client connected: {clientId}");
            _disconnectedClientIds.Remove(clientId);

            if (IsHost && HostSession != null && clientId != 0)
            {
                var selection = GetPlayerSelection(clientId);
                var deckData = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(selection.LeaderIndex);
                var cardsToUse = (deckData != null && deckData.Cards != null && deckData.Cards.Count > 0)
                    ? deckData.Cards
                    : CachedStarterCards;
                HostSession.AddPlayer(clientId, $"Player {clientId}", cardsToUse, 100);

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
                }
                HostSession?.RemovePlayer(clientId);
                var connectedList = GetConnectedClientIds();
                NetworkActionDispatcher.Instance?.BroadcastRoomMembers(connectedList.ToArray());
                RefreshRoomAdvertisement();
                OnClientDisconnected?.Invoke(clientId);
            }
            else if (IsClient)
            {
                if (_hasConnectedBefore)
                {
                    Debug.LogWarning($"<color=#ff6666>[NetworkConnectionManager] Lost connection to Host during combat. Client {clientId} disconnected.</color>");
                    isConnected = true;
                    currentRole = NetworkRole.None;

                    var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
                    bridge?.ResetCombatSceneState();

                    OnClientDisconnected?.Invoke(clientId);
                    OnDisconnectedFromServer?.Invoke();
                }
                else
                {
                    Disconnect();
                    LobbyLaunchConfig.LastErrorMessage = $"Could not connect to Host on port {serverPort}. Make sure Host is running!";
                    OnDisconnectedFromServer?.Invoke();
                    if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lobby_Viet")
                    {
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                    }
                }
            }
        }

        private void HandleDisconnectedFromServer()
        {
            HandleClientDisconnected(LocalClientId);
        }

        private readonly List<ulong> _syncedRoomMembers = new List<ulong>();

        public void SetSyncedRoomMembers(ulong[] clientIds)
        {
            _syncedRoomMembers.Clear();
            if (clientIds != null)
            {
                _syncedRoomMembers.AddRange(clientIds);
            }
        }

        public List<ulong> GetConnectedClientIds()
        {
            var list = new List<ulong>();
            if (IsNetworkActive)
            {
                if (IsHost)
                {
                    var transport = CustomNetworkTransport.Instance;
                    if (transport != null)
                    {
                        var connected = transport.GetConnectedClientIds();
                        foreach (var cid in connected)
                        {
                            if (cid != 0 && _disconnectedClientIds.Contains(cid)) continue;
                            if (!list.Contains(cid)) list.Add(cid);
                        }
                    }
                    else
                    {
                        list.Add(0);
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
                        list.Add(0);
                        ulong myId = LocalClientId;
                        if (isConnected && myId != 0 && !list.Contains(myId))
                        {
                            list.Add(myId);
                        }
                    }
                }
            }
            else
            {
                list.Add(0);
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
                    HostSession.SetWaveCombatMode();
                }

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
                    var cardsForPlayer = (deckData != null && deckData.Cards != null && deckData.Cards.Count > 0)
                        ? deckData.Cards
                        : CachedStarterCards;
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
                dispatcher?.RequestSnapshot();
            }
        }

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
