using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Networking.Connection;
using Game.Networking.Discovery;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.UI
{
    public enum LobbyState
    {
        MainMenu,
        Connecting,
        InRoom
    }

    /// <summary>
    /// Lưu trữ thông số khởi chạy được chọn từ màn hình Lobby trước khi chuyển sang Scene chiến đấu.
    /// </summary>
    public static class LobbyLaunchConfig
    {
        public static bool HasConfig { get; set; } = false;
        public static NetworkRole DesiredRole { get; set; } = NetworkRole.None;
        public static string TargetIp { get; set; } = "127.0.0.1";
        public static ushort TargetPort { get; set; } = 7777;
        public static string LastErrorMessage { get; set; } = null;

        public static void Reset()
        {
            HasConfig = false;
            DesiredRole = NetworkRole.None;
            TargetIp = "127.0.0.1";
            TargetPort = 7777;
        }
    }

    /// <summary>
    /// Điều khiển giao diện màn hình Lobby (Lobby_Viet.unity).
    /// Cung cấp 2 màn hình:
    /// 1. MainMenu: Chọn Host hoặc Join theo IP/Port.
    /// 2. InRoom: Phòng chờ 1-4 người chơi, hiển thị danh sách người tham gia, nút Start Game (Host only) và Leave Room.
    /// </summary>
    public class LobbyNetworkController : MonoBehaviour
    {
        [Header("Scene Configuration")]
        [SerializeField] private string deckSelectionSceneName = "DeckSelection_Viet";
        [SerializeField] private string combatSceneName = "WaveCombat_Viet";

        [Header("Default Connection Settings")]
        [SerializeField] private string targetIp = "127.0.0.1";
        [SerializeField] private ushort targetPort = 7777;

        private LobbyState _currentState = LobbyState.MainMenu;
        private string _portInput = "7777";
        private string _statusMessage = "Select an option to start:";
        private bool _isClone = false;
        private float _connectionTimeoutAt;
        private const float ConnectionTimeoutSeconds = 12f;

        private LanRoomDiscoveryService _discoveryService;
        private readonly Dictionary<string, RoomAdvertisementDto> _discoveredRooms =
            new Dictionary<string, RoomAdvertisementDto>();
        private readonly List<RoomAdvertisementDto> _roomDisplayBuffer =
            new List<RoomAdvertisementDto>();

        private readonly List<ulong> _roomMembers = new List<ulong>();

        private void Start()
        {
            _isClone = NetworkConnectionManager.IsParrelSyncClone();

            // Tự động phát hiện port của Host nếu Host đang chạy trên máy này
            ushort detectedPort = NetworkConnectionManager.GetLastActiveHostPort(targetPort);
            targetPort = detectedPort;
            _portInput = targetPort.ToString();

            // Đảm bảo Network Manager đã sẵn sàng trong Scene Lobby
            EnsureNetworkManagerReady();

            HookNetworkEvents();
            StartRoomDiscovery();

            if (!string.IsNullOrEmpty(LobbyLaunchConfig.LastErrorMessage))
            {
                _statusMessage = $"<color=#ff4444><b>[!] {LobbyLaunchConfig.LastErrorMessage}</b></color>";
                LobbyLaunchConfig.LastErrorMessage = null;
            }
            else if (_isClone)
            {
                _statusMessage = "<color=#33ccff>ParrelSync Clone detected. Ready to join Host!</color>";
            }
            else
            {
                _statusMessage = "<color=#55ff55>Ready to Host or Join game.</color>";
            }
        }

        private void OnDestroy()
        {
            StopRoomDiscovery();
            UnhookNetworkEvents();
        }

        private void StartRoomDiscovery()
        {
            if (_discoveryService != null) return;

            var manager = NetworkConnectionManager.Instance;
            _discoveryService = manager != null ? manager.DiscoveryService : null;
            if (_discoveryService == null)
            {
                _statusMessage = "<color=#ffcc66>LAN room browser unavailable. Manual connection is still available.</color>";
                return;
            }

            _discoveryService.RoomAdvertised += HandleRoomAdvertised;
            _discoveryService.RoomRemoved += HandleRoomRemoved;
            _discoveryService.StartBrowsing();
        }

        private void StopRoomDiscovery()
        {
            if (_discoveryService != null)
            {
                _discoveryService.RoomAdvertised -= HandleRoomAdvertised;
                _discoveryService.RoomRemoved -= HandleRoomRemoved;
                _discoveryService.StopBrowsing();
            }

            _discoveryService = null;
            _discoveredRooms.Clear();
        }

        private void HandleRoomAdvertised(RoomAdvertisementDto room)
        {
            if (room == null || string.IsNullOrEmpty(room.RoomId)) return;
            _discoveredRooms[room.RoomId] = room.Clone();
        }

        private void HandleRoomRemoved(string roomId)
        {
            if (!string.IsNullOrEmpty(roomId)) _discoveredRooms.Remove(roomId);
        }

        private void JoinDiscoveredRoom(RoomAdvertisementDto room)
        {
            if (room == null || !room.IsJoinable) return;
            targetIp = room.HostAddress;
            targetPort = room.GameplayPort;
            _portInput = targetPort.ToString();
            ConnectToServer();
        }

        private void EnsureNetworkManagerReady()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager == null)
            {
                var netObj = new GameObject("[Network_Manager]");
                manager = netObj.AddComponent<NetworkConnectionManager>();
                manager.EnsureNetworkComponentsInitialized();
            }
            else
            {
                manager.EnsureNetworkComponentsInitialized();
            }
        }

        private void HookNetworkEvents()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                manager.OnClientConnected += HandlePlayerConnected;
                manager.OnClientDisconnected += HandlePlayerDisconnected;
                manager.OnDisconnectedFromServer += HandleDisconnectedFromServer;
            }

            NetworkActionDispatcher.OnRoomMembersUpdated += HandleRoomMembersUpdated;
        }

        private void UnhookNetworkEvents()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                manager.OnClientConnected -= HandlePlayerConnected;
                manager.OnClientDisconnected -= HandlePlayerDisconnected;
                manager.OnDisconnectedFromServer -= HandleDisconnectedFromServer;
            }

            NetworkActionDispatcher.OnRoomMembersUpdated -= HandleRoomMembersUpdated;
        }

        private void HandlePlayerConnected(ulong clientId)
        {
            if (_currentState == LobbyState.Connecting)
            {
                _currentState = LobbyState.InRoom;
                _connectionTimeoutAt = 0f;
                _statusMessage = "<color=#55ff55>Connected to room.</color>";
                StopRoomDiscovery();
            }
            RefreshRoomMembers();
        }

        private void HandlePlayerDisconnected(ulong clientId)
        {
            RefreshRoomMembers();
        }

        private void HandleDisconnectedFromServer()
        {
            _currentState = LobbyState.MainMenu;
            _connectionTimeoutAt = 0f;
            _statusMessage = "<color=#ff5555>Disconnected from Room / Host.</color>";
            _roomMembers.Clear();
            StartRoomDiscovery();
        }

        private float _nextRoomSyncTime = 0f;
        private float _nextHostCheckTime = 0f;
        private bool _activeHostDetected = false;
        private ushort _detectedHostPort = 7777;

        private void Update()
        {
            if (_currentState == LobbyState.MainMenu)
            {
                if (Time.time >= _nextHostCheckTime)
                {
                    _nextHostCheckTime = Time.time + 1.0f;
                    ushort hostPort = NetworkConnectionManager.GetLastActiveHostPort(0);
                    if (hostPort > 0)
                    {
                        _activeHostDetected = true;
                        _detectedHostPort = hostPort;
                        if (_isClone || targetIp == "127.0.0.1" || targetIp == "localhost")
                        {
                            targetPort = hostPort;
                            _portInput = hostPort.ToString();
                        }
                    }
                    else
                    {
                        _activeHostDetected = false;
                    }
                }
            }
            else if (_currentState == LobbyState.Connecting)
            {
                if (_connectionTimeoutAt > 0f && Time.unscaledTime >= _connectionTimeoutAt)
                {
                    var manager = NetworkConnectionManager.Instance;
                    if (manager != null && manager.IsClient)
                    {
                        manager.Disconnect();
                    }

                    _connectionTimeoutAt = 0f;
                    _currentState = LobbyState.MainMenu;
                    _statusMessage = "<color=#ff5555>Connection timed out. Select another room or try again.</color>";
                    StartRoomDiscovery();
                }
            }
            else if (_currentState == LobbyState.InRoom)
            {
                if (Time.time >= _nextRoomSyncTime)
                {
                    _nextRoomSyncTime = Time.time + 1.0f;
                    var dispatcher = NetworkActionDispatcher.Instance;
                    if (dispatcher != null && dispatcher.IsReady)
                    {
                        var manager = NetworkConnectionManager.Instance;
                        if (manager != null && manager.IsHost)
                        {
                            dispatcher.BroadcastRoomMembers(manager.GetConnectedClientIds().ToArray());
                        }
                        else
                        {
                            dispatcher.RequestRoomMembers();
                        }
                    }
                }
            }
        }

        private void HandleRoomMembersUpdated(ulong[] clientIds)
        {
            _roomMembers.Clear();
            if (clientIds != null)
            {
                _roomMembers.AddRange(clientIds);
                Debug.Log($"<color=#55ff55>[LobbyNetworkController] Synced {clientIds.Length} room members: {string.Join(", ", clientIds)}</color>");
            }
        }

        private void RefreshRoomMembers()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                if (manager.IsHost)
                {
                    _roomMembers.Clear();
                    _roomMembers.AddRange(manager.GetConnectedClientIds());
                }
                else
                {
                    var ids = manager.GetConnectedClientIds();
                    if (ids != null && ids.Count > 0)
                    {
                        _roomMembers.Clear();
                        _roomMembers.AddRange(ids);
                    }
                }
            }
        }

        public void HostGame()
        {
            if (_currentState != LobbyState.MainMenu) return;

            if (ushort.TryParse(_portInput, out ushort parsedPort))
            {
                targetPort = parsedPort;
            }

            EnsureNetworkManagerReady();
            var manager = NetworkConnectionManager.Instance;
            if (manager == null)
            {
                _statusMessage = "<color=#ff4444>NetworkConnectionManager missing!</color>";
                return;
            }

            _statusMessage = $"<color=#55ff55>Starting Authoritative LAN Host on port {targetPort}...</color>";
            Debug.Log($"[LobbyNetworkController] Starting Host on port {targetPort}...");

            manager.StartHost();

            if (manager.IsHost)
            {
                _currentState = LobbyState.InRoom;
                _connectionTimeoutAt = 0f;
                StopRoomDiscovery();
                RefreshRoomMembers();
            }
            else
            {
                _statusMessage = "<color=#ff4444>Failed to start Host!</color>";
            }
        }

        public void ConnectToServer()
        {
            if (_currentState == LobbyState.Connecting || _currentState == LobbyState.InRoom) return;

            if (ushort.TryParse(_portInput, out ushort parsedPort))
            {
                targetPort = parsedPort;
            }

            string resolvedIp = string.IsNullOrEmpty(targetIp) ? "127.0.0.1" : targetIp.Trim();

            // Tự động đồng bộ port nếu kết nối localhost / ParrelSync
            if (resolvedIp == "127.0.0.1" || resolvedIp == "localhost")
            {
                ushort activePort = NetworkConnectionManager.GetLastActiveHostPort(0);
                if (activePort > 0 && targetPort != activePort)
                {
                    Debug.Log($"<color=#55ff55>[LobbyNetworkController] Auto-syncing port from {targetPort} to active host port {activePort}</color>");
                    targetPort = activePort;
                    _portInput = activePort.ToString();
                }
            }

            EnsureNetworkManagerReady();
            var manager = NetworkConnectionManager.Instance;
            if (manager == null)
            {
                _statusMessage = "<color=#ff4444>NetworkConnectionManager missing!</color>";
                return;
            }

            targetIp = resolvedIp;
            _currentState = LobbyState.Connecting;
            _connectionTimeoutAt = Time.unscaledTime + ConnectionTimeoutSeconds;
            _statusMessage = $"<color=#33ccff>Connecting to {resolvedIp}:{targetPort}...</color>";
            StopRoomDiscovery();
            Debug.Log($"[LobbyNetworkController] Connecting as Client to {resolvedIp}:{targetPort}...");

            manager.StartClient(resolvedIp, targetPort);
        }

        public void LeaveRoom()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                manager.Disconnect();
            }

            _currentState = LobbyState.MainMenu;
            _connectionTimeoutAt = 0f;
            _roomMembers.Clear();
            _statusMessage = "<color=#cccccc>Left room. Ready to Host or Join.</color>";
            StartRoomDiscovery();
        }

        public void StartGameFromRoom()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager == null || !manager.IsHost)
            {
                Debug.LogWarning("[LobbyNetworkController] Only Host can start the game!");
                return;
            }

            string targetScene = !string.IsNullOrEmpty(deckSelectionSceneName) ? deckSelectionSceneName : combatSceneName;
            Debug.Log($"<color=#55ff55><b>[LobbyNetworkController] Host started the game! Transitioning to '{targetScene}' for Deck Selection...</b></color>");

            manager.LoadNetworkScene(targetScene);
        }

        private void OnGUI()
        {
            if (_currentState == LobbyState.MainMenu)
            {
                DrawMainMenu();
            }
            else
            {
                DrawRoomView();
            }
        }

        private void DrawMainMenu()
        {
            float boxWidth = 460f;
            float boxHeight = 440f;
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none);

            GUILayout.BeginArea(new Rect(xPos + 25f, yPos + 20f, boxWidth - 50f, boxHeight - 40f));

            // Title
            GUILayout.Space(10);
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label("<color=#ffcc00>CARD BATTLE OVERLORD</color>", titleStyle);

            var subtitleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label("<color=#cccccc>Authoritative LAN Co-op Combat</color>", subtitleStyle);

            GUILayout.Space(15);
            var statusStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label(_statusMessage, statusStyle);

            if (_isClone)
            {
                GUILayout.Label("<color=#33ffff><b>[ParrelSync Clone Instance]</b></color>", statusStyle);
            }

            GUILayout.Space(15);

            // LAN room browser
            GUILayout.Label("<b>Available LAN Rooms:</b>");
            _roomDisplayBuffer.Clear();
            _roomDisplayBuffer.AddRange(_discoveredRooms.Values);
            _roomDisplayBuffer.Sort((left, right) =>
            {
                int stateCompare = string.Compare(left.State, right.State, StringComparison.OrdinalIgnoreCase);
                if (stateCompare != 0) return stateCompare;
                return string.Compare(left.RoomName, right.RoomName, StringComparison.OrdinalIgnoreCase);
            });

            if (_roomDisplayBuffer.Count == 0)
            {
                GUILayout.Label("No room found... for now");
            }
            else
            {
                foreach (RoomAdvertisementDto room in _roomDisplayBuffer)
                {
                    GUILayout.BeginHorizontal("box");
                    GUILayout.BeginVertical();
                    GUILayout.Label($"<b>{room.RoomName}</b>");
                    GUILayout.Label($"{room.HostAddress}:{room.GameplayPort}  |  {room.PlayerCount}/{room.MaxPlayers} players  |  {room.Mode}  |  {room.State}");
                    GUILayout.EndVertical();

                    bool canJoin = room.IsJoinable;
                    GUI.enabled = canJoin;
                    if (GUILayout.Button(canJoin ? "Join" : "Unavailable", GUILayout.Width(90f), GUILayout.Height(36f)))
                    {
                        JoinDiscoveredRoom(room);
                    }
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(12);

            // Nút 1: Host Game (Tạo phòng)
            var hostButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };

            GUI.backgroundColor = new Color(0.2f, 0.8f, 0.3f, 1f);
            if (GUILayout.Button("1. HOST GAME (Create Room)", hostButtonStyle, GUILayout.Height(50)))
            {
                HostGame();
            }

            GUI.backgroundColor = Color.white;
            GUILayout.Space(15);

            // Cấu hình kết nối cho Client
            GUILayout.Label("<b>Join Existing Game (Client):</b>");
            if (_activeHostDetected)
            {
                GUILayout.Label($"<color=#55ff55>🟢 <b>Phát hiện LAN Host sẵn sàng tại Cổng: {_detectedHostPort}</b></color>");
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:", GUILayout.Width(35));
            targetIp = GUILayout.TextField(targetIp, GUILayout.Width(180));
            GUILayout.Label("Port:", GUILayout.Width(35));
            _portInput = GUILayout.TextField(_portInput, GUILayout.Width(70));
            if (ushort.TryParse(_portInput, out ushort p)) targetPort = p;

            if (GUILayout.Button("Auto", GUILayout.Width(45)))
            {
                ushort detected = NetworkConnectionManager.GetLastActiveHostPort(7777);
                targetPort = detected;
                _portInput = detected.ToString();
                targetIp = "127.0.0.1";
                _statusMessage = $"<color=#55ff55>Detected active host port: {detected}</color>";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);

            // Nút 2: Connect to Server (Vào phòng)
            var joinButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };

            GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f, 1f);
            string joinLabel = _activeHostDetected ? $"2. CONNECT TO SERVER (Port {targetPort})" : "2. CONNECT TO SERVER (Join Room)";
            if (GUILayout.Button(joinLabel, joinButtonStyle, GUILayout.Height(50)))
            {
                ConnectToServer();
            }

            GUI.backgroundColor = Color.white;

            GUILayout.Space(15);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Quit Game", GUILayout.Height(28)))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawRoomView()
        {
            float boxWidth = 560f;
            float boxHeight = 520f;
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none);

            GUILayout.BeginArea(new Rect(xPos + 25f, yPos + 15f, boxWidth - 50f, boxHeight - 30f));

            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager != null && manager.IsHost;

            // Room Title
            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            GUILayout.Label("<color=#ffcc00>PARTY ROOM LOBBY</color>", titleStyle);

            var infoStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };

            string hostInfo = isHost ? $"Host Port: {targetPort} (You are Host)" : $"Connected to: {targetIp}:{targetPort}";
            GUILayout.Label($"<color=#aaaaaa>{hostInfo}</color>", infoStyle);

            RefreshRoomMembers();
            int currentCount = Mathf.Clamp(_roomMembers.Count > 0 ? _roomMembers.Count : (isHost ? 1 : 2), 1, 4);
            GUILayout.Label($"<color=#55ff55>Players Connected: {currentCount} / 4</color>", infoStyle);

            GUILayout.Space(15);

            // 4 Player Slots
            Color[] slotColors = new Color[]
            {
                new Color(0.3f, 0.65f, 1.0f, 1f), // P1 Xanh dương
                new Color(1.0f, 0.52f, 0.2f, 1f), // P2 Đỏ cam
                new Color(0.8f, 0.4f, 1.0f, 1f),  // P3 Tím
                new Color(0.2f, 0.85f, 0.4f, 1f)  // P4 Xanh lục
            };

            for (int i = 0; i < 4; i++)
            {
                bool isOccupied = i < _roomMembers.Count || (i == 0 && isHost);
                ulong memberId = (i < _roomMembers.Count) ? _roomMembers[i] : (ulong)i;

                GUILayout.BeginHorizontal("box");

                // Avatar / Color Tag
                string colorHex = ColorUtility.ToHtmlStringRGB(slotColors[i]);
                string roleTag = (i == 0) ? "<color=#ffcc00>[HOST]</color>" : "<color=#88ccff>[MEMBER]</color>";

                if (isOccupied)
                {
                    string playerName = (i == 0) ? "Player 1 (Host)" : $"Player {i + 1} (Client {memberId})";
                    GUILayout.Label($"<color=#{colorHex}>■</color> <b>{playerName}</b> {roleTag}", GUILayout.Width(340));
                    GUILayout.Label("<color=#55ff55><b>READY</b></color>", GUILayout.Width(90));
                }
                else
                {
                    GUILayout.Label($"<color=#666666>□ Slot {i + 1}: Empty (Waiting for player...)</color>", GUILayout.Width(340));
                    GUILayout.Label("<color=#888888>OPEN</color>", GUILayout.Width(90));
                }

                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            GUILayout.Space(15);

            // Host: Nút START GAME
            if (isHost)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("<b>Chế độ chơi:</b>", GUILayout.Width(100));
                bool isWave = combatSceneName == "WaveCombat_Viet";
                bool newWave = GUILayout.Toggle(isWave, "Wave Combat (Summon Quái)", "Toggle");
                bool isBoss = combatSceneName == "BossWithBT_Viet";
                bool newBoss = GUILayout.Toggle(isBoss, "Boss Raid (Behavior Tree)", "Toggle");

                if (newWave && !isWave)
                {
                    combatSceneName = "WaveCombat_Viet";
                    Game.Core.Deck.SelectedDeckHolder.TargetCombatScene = combatSceneName;
                }
                else if (newBoss && !isBoss)
                {
                    combatSceneName = "BossWithBT_Viet";
                    Game.Core.Deck.SelectedDeckHolder.TargetCombatScene = combatSceneName;
                }
                else
                {
                    Game.Core.Deck.SelectedDeckHolder.TargetCombatScene = combatSceneName;
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(8);

                var startBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold
                };
                GUI.backgroundColor = new Color(0.2f, 0.85f, 0.3f, 1f);
                string btnLabel = "🃏 VÀO TRẬN (CHỌN DECK 20 LÁ)";
                if (GUILayout.Button(btnLabel, startBtnStyle, GUILayout.Height(50)))
                {
                    StartGameFromRoom();
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                // Client: Trạng thái chờ
                var waitStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                GUILayout.Label("<color=#ffff00>Waiting for Host to start the battle...</color>", waitStyle);
            }

            GUILayout.Space(12);

            // Nút Leave Room
            if (GUILayout.Button("Leave Room (Back to Menu)", GUILayout.Height(32)))
            {
                LeaveRoom();
            }

            GUILayout.EndArea();
        }
    }
}
