using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.UI;
using Game.Networking.Connection;
using Game.Networking.Discovery;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.UI
{
    public enum LobbyState
    {
        TitleScreen,
        MainMenu,
        DeckEditor,
        Settings,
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
        public static ushort TargetPort { get; set; } = 25303;
        public static string LastErrorMessage { get; set; } = null;

        public static void Reset()
        {
            HasConfig = false;
            DesiredRole = NetworkRole.None;
            TargetIp = "127.0.0.1";
            TargetPort = 25303;
        }
    }

    /// <summary>
    /// Điều khiển toàn bộ giao diện Menu chính, Chỉnh sửa Bộ bài, Cài đặt, Danh sách Phòng (LAN/WAN) và Phòng chờ 4 người (Lobby_Viet.unity).
    /// </summary>
    public class LobbyNetworkController : MonoBehaviour
    {
        [Header("Scene Configuration")]
        [SerializeField] private string deckSelectionSceneName = "DeckSelection_Viet";
        [SerializeField] private string combatSceneName = "WaveCombat_Viet";
        [SerializeField] private bool skipDeckSelectionSceneOnStart = true;

        [Header("Card & Deck Data")]
        [SerializeField] private CardDatabaseSO cardDatabase;
        [SerializeField] private PlayerDeckDataSO[] prebuiltDecks;

        [Header("Default Connection Settings")]
        [SerializeField] private string targetIp = "127.0.0.1";
        [SerializeField] private ushort targetPort = 25303;

        private const string PlayerNamePrefsKey = "Lobby_PlayerName";
        private const string VolumePrefsKey = "Lobby_MasterVolume";
        private const string FpsPrefsKey = "Lobby_TargetFps";
        private const string LeaderIdxPrefsKey = "Lobby_SelectedLeaderIndex";

        private LobbyState _currentState = LobbyState.TitleScreen;
        private LobbyState _returnStateAfterSubMenu = LobbyState.TitleScreen;
        private string _portInput = "25303";
        private string _statusMessage = "Sẵn sàng chiến đấu!";
        private bool _isClone = false;
        private float _connectionTimeoutAt;
        private const float ConnectionTimeoutSeconds = 12f;

        // Player Profile & Settings State
        private string _playerName = "Overlord_VN";
        private float _masterVolume = 0.85f;
        private int _targetFps = 60;
        private int _selectedLeaderIndex = 0;

        // Deck Editor State
        private readonly List<CardDataSO> _editingCards = new List<CardDataSO>();
        private CardDataSO _previewCard;
        private Vector2 _libraryScrollPos;
        private Vector2 _deckScrollPos;
        private Vector2 _roomListScrollPos;

        // Room Discovery & Members
        private LanRoomDiscoveryService _discoveryService;
        private readonly Dictionary<string, RoomAdvertisementDto> _discoveredRooms =
            new Dictionary<string, RoomAdvertisementDto>();
        private readonly List<RoomAdvertisementDto> _roomDisplayBuffer =
            new List<RoomAdvertisementDto>();
        private readonly List<ulong> _roomMembers = new List<ulong>();

        private float _nextRoomSyncTime = 0f;
        private float _nextHostCheckTime = 0f;
        private bool _activeHostDetected = false;
        private ushort _detectedHostPort = 25303;

        // Cached GUIStyles to eliminate GC spikes on low-end machines
        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _mainBtnStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _settingsTitleStyle;
        private GUIStyle _joinBtnStyle;
        private GUIStyle _startStyle;
        private GUIStyle _waitStyle;
        private GUIStyle _panelStyle;
        private GUIStyle _subPanelStyle;
        private GUIStyle _smallBtnStyle;

        // Dark Fantasy UI procedural textures & background
        private Texture2D _bgTex;
        private bool _bgAttemptedLoad;
        private Texture2D _vignetteTex;
        private Texture2D _panelTex;
        private Texture2D _subPanelTex;
        private Texture2D _btnNormalTex;
        private Texture2D _btnHoverTex;
        private Texture2D _btnActiveTex;
        private Texture2D _goldLineTex;

        private static Texture2D CreateFramedPanelTexture(int size, Color bgTop, Color bgBottom, Color outerBorder, Color innerBorder, Color cornerAccent)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                float t = (float)y / (size - 1);
                Color fill = Color.Lerp(bgBottom, bgTop, t);
                for (int x = 0; x < size; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool isInner = x == 1 || y == 1 || x == size - 2 || y == size - 2;
                    bool isBevel = x == 2 || y == 2 || x == size - 3 || y == size - 3;
                    bool isCorner = (x < 5 || x >= size - 5) && (y < 5 || y >= size - 5) && (isOuter || isInner || isBevel);

                    if (isCorner && (isOuter || isInner)) tex.SetPixel(x, y, cornerAccent);
                    else if (isOuter) tex.SetPixel(x, y, outerBorder);
                    else if (isInner) tex.SetPixel(x, y, innerBorder);
                    else if (isBevel) tex.SetPixel(x, y, new Color(innerBorder.r, innerBorder.g, innerBorder.b, innerBorder.a * 0.45f));
                    else tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateButtonTexture(int size, Color top, Color bottom, Color border, Color topHighlight)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                float t = (float)y / (size - 1);
                Color fill = Color.Lerp(bottom, top, t);
                for (int x = 0; x < size; x++)
                {
                    if (x == 0 || y == 0 || x == size - 1 || y == size - 1)
                        tex.SetPixel(x, y, border);
                    else if (y == size - 2)
                        tex.SetPixel(x, y, topHighlight);
                    else
                        tex.SetPixel(x, y, fill);
                }
            }
            tex.Apply();
            return tex;
        }

        private void EnsureStyles()
        {
            DarkFantasyGuiTheme.EnsureInitialized();
            Font titleFont = DarkFantasyGuiTheme.TitleFont;
            Font uiFont = DarkFantasyGuiTheme.UiFont;

            if (!_bgAttemptedLoad)
            {
                _bgAttemptedLoad = true;
                _bgTex = Resources.Load<Texture2D>("UI/Lobby_Bg");
            }

            if (_vignetteTex == null)
            {
                _vignetteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                Color vCol = new Color(0.02f, 0.03f, 0.06f, 0.55f);
                _vignetteTex.SetPixels(new[] { vCol, vCol, vCol, vCol });
                _vignetteTex.Apply();
            }

            if (_goldLineTex == null)
            {
                _goldLineTex = new Texture2D(64, 1, TextureFormat.RGBA32, false);
                for (int i = 0; i < 64; i++)
                {
                    float dist = Mathf.Abs(i - 31.5f) / 31.5f;
                    float alpha = Mathf.Clamp01(1f - dist * dist);
                    _goldLineTex.SetPixel(i, 0, new Color(0.95f, 0.76f, 0.28f, alpha * 0.85f));
                }
                _goldLineTex.Apply();
            }

            if (_panelTex == null)
            {
                _panelTex = CreateFramedPanelTexture(
                    32,
                    new Color(0.07f, 0.09f, 0.14f, 0.92f),
                    new Color(0.04f, 0.05f, 0.09f, 0.95f),
                    new Color(0.78f, 0.59f, 0.22f, 0.95f),
                    new Color(0.32f, 0.24f, 0.09f, 0.90f),
                    new Color(1.00f, 0.85f, 0.40f, 1.00f));
            }

            if (_subPanelTex == null)
            {
                _subPanelTex = CreateFramedPanelTexture(
                    24,
                    new Color(0.09f, 0.12f, 0.18f, 0.88f),
                    new Color(0.05f, 0.07f, 0.12f, 0.92f),
                    new Color(0.22f, 0.36f, 0.52f, 0.85f),
                    new Color(0.10f, 0.18f, 0.28f, 0.85f),
                    new Color(0.35f, 0.75f, 0.95f, 0.95f));
            }

            if (_btnNormalTex == null)
            {
                _btnNormalTex = CreateButtonTexture(
                    24,
                    new Color(0.22f, 0.26f, 0.34f, 0.95f),
                    new Color(0.11f, 0.13f, 0.19f, 0.98f),
                    new Color(0.62f, 0.49f, 0.22f, 0.95f),
                    new Color(0.45f, 0.48f, 0.56f, 0.65f));
                _btnHoverTex = CreateButtonTexture(
                    24,
                    new Color(0.32f, 0.38f, 0.48f, 0.98f),
                    new Color(0.16f, 0.20f, 0.28f, 0.98f),
                    new Color(1.00f, 0.82f, 0.34f, 1.00f),
                    new Color(0.95f, 0.84f, 0.50f, 0.85f));
                _btnActiveTex = CreateButtonTexture(
                    24,
                    new Color(0.14f, 0.18f, 0.24f, 1.00f),
                    new Color(0.24f, 0.30f, 0.40f, 1.00f),
                    new Color(0.35f, 0.85f, 1.00f, 1.00f),
                    new Color(0.35f, 0.85f, 1.00f, 0.50f));
            }

            if (_panelStyle == null)
            {
                _panelStyle = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(6, 6, 6, 6),
                    padding = new RectOffset(12, 12, 12, 12)
                };
                _panelStyle.normal.background = _panelTex;
            }

            if (_subPanelStyle == null)
            {
                _subPanelStyle = new GUIStyle(GUI.skin.box)
                {
                    border = new RectOffset(5, 5, 5, 5),
                    padding = new RectOffset(14, 14, 12, 12)
                };
                _subPanelStyle.normal.background = _subPanelTex;
            }

            if (_smallBtnStyle == null)
            {
                _smallBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    font = uiFont,
                    fontSize = 13,
                    fontStyle = uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true,
                    border = new RectOffset(4, 4, 4, 4)
                };
                _smallBtnStyle.normal.background = _btnNormalTex;
                _smallBtnStyle.hover.background = _btnHoverTex;
                _smallBtnStyle.active.background = _btnActiveTex;
                _smallBtnStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f);
                _smallBtnStyle.hover.textColor = new Color(1.0f, 0.92f, 0.65f);
            }

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    font = titleFont,
                    fontSize = 34,
                    fontStyle = titleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
            }
            if (_subStyle == null)
            {
                _subStyle = new GUIStyle(GUI.skin.label)
                {
                    font = uiFont,
                    fontSize = 13,
                    fontStyle = FontStyle.Italic,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
            }
            if (_mainBtnStyle == null)
            {
                _mainBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    font = uiFont,
                    fontSize = 16,
                    fontStyle = uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true,
                    border = new RectOffset(4, 4, 4, 4)
                };
                _mainBtnStyle.normal.background = _btnNormalTex;
                _mainBtnStyle.hover.background = _btnHoverTex;
                _mainBtnStyle.active.background = _btnActiveTex;
                _mainBtnStyle.normal.textColor = Color.white;
                _mainBtnStyle.hover.textColor = new Color(1.0f, 0.95f, 0.72f);
            }
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(GUI.skin.label)
                {
                    font = titleFont,
                    fontSize = 21,
                    fontStyle = titleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
            }
            if (_settingsTitleStyle == null)
            {
                _settingsTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    font = titleFont,
                    fontSize = 22,
                    fontStyle = titleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
            }
            if (_joinBtnStyle == null)
            {
                _joinBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    font = uiFont,
                    fontSize = 15,
                    fontStyle = uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    border = new RectOffset(4, 4, 4, 4)
                };
                _joinBtnStyle.normal.background = _btnNormalTex;
                _joinBtnStyle.hover.background = _btnHoverTex;
                _joinBtnStyle.active.background = _btnActiveTex;
            }
            if (_startStyle == null)
            {
                _startStyle = new GUIStyle(GUI.skin.button)
                {
                    font = uiFont,
                    fontSize = 16,
                    fontStyle = uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    border = new RectOffset(4, 4, 4, 4)
                };
                _startStyle.normal.background = _btnNormalTex;
                _startStyle.hover.background = _btnHoverTex;
                _startStyle.active.background = _btnActiveTex;
            }
            if (_waitStyle == null)
            {
                _waitStyle = new GUIStyle(GUI.skin.label)
                {
                    font = uiFont,
                    fontSize = 15,
                    fontStyle = uiFont != null ? FontStyle.Normal : FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
            }
        }

        private void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;

            // Nếu scene có EventSystem nhưng không có Canvas UI, tạm tắt EventSystem để tránh InputSystemUIInputModule nuốt click của IMGUI OnGUI
            var eventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem != null && FindFirstObjectByType<Canvas>() == null)
            {
                eventSystem.gameObject.SetActive(false);
            }

            if (cardDatabase != null)
            {
                cardDatabase.Initialize();
                SelectedDeckHolder.Database = cardDatabase;
            }
            if (prebuiltDecks != null && prebuiltDecks.Length > 0)
            {
                SelectedDeckHolder.SetPrebuiltDecks(prebuiltDecks);
            }
        }

        private void Start()
        {
            _isClone = NetworkConnectionManager.IsParrelSyncClone();

            LoadUserSettings();
            InitializeActiveDeck();

            ushort detectedPort = NetworkConnectionManager.GetLastActiveHostPort(targetPort);
            targetPort = detectedPort;
            _portInput = targetPort.ToString();

            EnsureNetworkManagerReady();
            HookNetworkEvents();
            StartRoomDiscovery();

            if (!string.IsNullOrEmpty(LobbyLaunchConfig.LastErrorMessage))
            {
                _statusMessage = $"<color=#ff4444><b>[!] {LobbyLaunchConfig.LastErrorMessage}</b></color>";
                LobbyLaunchConfig.LastErrorMessage = null;
                _currentState = LobbyState.MainMenu;
            }
            else if (NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsConnected)
            {
                _currentState = LobbyState.InRoom;
                _statusMessage = "<color=#55ff55>Đã quay lại phòng chờ.</color>";
                StopRoomDiscovery();
                RefreshRoomMembers();
            }
            else if (_isClone)
            {
                _statusMessage = "<color=#33ccff>Phát hiện ParrelSync Clone! Sẵn sàng kết nối vào Host.</color>";
            }
            else
            {
                _statusMessage = "<color=#55ff55>Sẵn sàng tạo phòng (Host) hoặc tham gia (Join).</color>";
            }
        }

        private void OnDestroy()
        {
            StopRoomDiscovery();
            UnhookNetworkEvents();
        }

        private void LoadUserSettings()
        {
            string defaultName = _isClone ? "Overlord_Clone" : "Overlord_VN";
            _playerName = PlayerPrefs.GetString(PlayerNamePrefsKey, defaultName);
            _masterVolume = PlayerPrefs.GetFloat(VolumePrefsKey, 0.85f);
            _targetFps = PlayerPrefs.GetInt(FpsPrefsKey, 60);
            _selectedLeaderIndex = Mathf.Clamp(PlayerPrefs.GetInt(LeaderIdxPrefsKey, 0), 0, 3);

            AudioListener.volume = _masterVolume;
            Application.targetFrameRate = _targetFps;
        }

        private void SaveUserSettings()
        {
            if (string.IsNullOrWhiteSpace(_playerName))
                _playerName = "Overlord_VN";

            PlayerPrefs.SetString(PlayerNamePrefsKey, _playerName.Trim());
            PlayerPrefs.SetFloat(VolumePrefsKey, _masterVolume);
            PlayerPrefs.SetInt(FpsPrefsKey, _targetFps);
            PlayerPrefs.SetInt(LeaderIdxPrefsKey, _selectedLeaderIndex);
            PlayerPrefs.Save();

            AudioListener.volume = _masterVolume;
            Application.targetFrameRate = _targetFps;

            if (NetworkConnectionManager.Instance != null)
            {
                NetworkConnectionManager.Instance.RoomName = $"Phòng của {_playerName}";
            }
        }

        private void InitializeActiveDeck()
        {
            var db = SelectedDeckHolder.GetDatabase();
            bool loaded = SelectedDeckHolder.LoadFromPrefs(db);
            if (!loaded || !SelectedDeckHolder.HasValidDeck)
            {
                LoadPrebuiltDeckForLeader(_selectedLeaderIndex, saveImmediately: true);
            }
            else
            {
                _editingCards.Clear();
                _editingCards.AddRange(SelectedDeckHolder.SelectedCards);
                if (SelectedDeckHolder.SelectedLeader != null)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(i);
                        if (prebuilt != null && prebuilt.LeaderCard == SelectedDeckHolder.SelectedLeader)
                        {
                            _selectedLeaderIndex = i;
                            break;
                        }
                    }
                }
            }

            if (_editingCards.Count > 0)
            {
                _previewCard = _editingCards[0];
            }
        }

        private void LoadPrebuiltDeckForLeader(int leaderIndex, bool saveImmediately)
        {
            _selectedLeaderIndex = Mathf.Clamp(leaderIndex, 0, 3);
            var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(_selectedLeaderIndex);
            _editingCards.Clear();

            LeaderCardSO leader = prebuilt != null ? prebuilt.LeaderCard : null;
            if (prebuilt != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
                _editingCards.AddRange(prebuilt.Cards);
                while (_editingCards.Count < SelectedDeckHolder.RequiredDeckSize)
                {
                    _editingCards.Add(prebuilt.Cards[_editingCards.Count % prebuilt.Cards.Count]);
                }
                if (_editingCards.Count > SelectedDeckHolder.RequiredDeckSize)
                {
                    _editingCards.RemoveRange(SelectedDeckHolder.RequiredDeckSize, _editingCards.Count - SelectedDeckHolder.RequiredDeckSize);
                }
            }
            else
            {
                var db = SelectedDeckHolder.GetDatabase();
                if (db != null && db.AllCards != null && db.AllCards.Count > 0)
                {
                    for (int i = 0; i < SelectedDeckHolder.RequiredDeckSize; i++)
                    {
                        _editingCards.Add(db.AllCards[i % db.AllCards.Count]);
                    }
                }
            }

            if (_editingCards.Count > 0 && _previewCard == null)
            {
                _previewCard = _editingCards[0];
            }

            if (saveImmediately)
            {
                SelectedDeckHolder.SetLeaderAndDeck(leader, _editingCards, prebuilt);
                SelectedDeckHolder.SaveToPrefs();
                PlayerPrefs.SetInt(LeaderIdxPrefsKey, _selectedLeaderIndex);
                PlayerPrefs.Save();
            }
        }

        private void SaveCurrentDeckFromEditor()
        {
            var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(_selectedLeaderIndex);
            LeaderCardSO leader = prebuilt != null ? prebuilt.LeaderCard : SelectedDeckHolder.SelectedLeader;

            while (_editingCards.Count < SelectedDeckHolder.RequiredDeckSize && prebuilt != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
                _editingCards.Add(prebuilt.Cards[_editingCards.Count % prebuilt.Cards.Count]);
            }

            SelectedDeckHolder.SetLeaderAndDeck(leader, _editingCards, prebuilt);
            SelectedDeckHolder.SaveToPrefs();
            PlayerPrefs.SetInt(LeaderIdxPrefsKey, _selectedLeaderIndex);
            PlayerPrefs.Save();

            SyncLocalLeaderSelectionToRoom(isReady: true);
            _statusMessage = $"<color=#55ff55>Đã lưu Thủ lĩnh {SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex)} & Bộ bài ({_editingCards.Count}/25 lá)!</color>";
        }

        private void SyncLocalLeaderSelectionToRoom(bool isReady)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager == null) return;

            ulong myId = manager.LocalClientId;
            string leaderName = SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex);
            manager.SetPlayerSelection(myId, _selectedLeaderIndex, leaderName, isReady);

            var dispatcher = NetworkActionDispatcher.Instance;
            if (dispatcher != null && (manager.IsHost || dispatcher.IsReady))
            {
                dispatcher.SubmitDeckSelection(myId, _selectedLeaderIndex, isReady);
            }
        }

        private void StartRoomDiscovery()
        {
            if (_discoveryService != null) return;

            var manager = NetworkConnectionManager.Instance;
            _discoveryService = manager != null ? manager.DiscoveryService : null;
            if (_discoveryService == null)
            {
                _statusMessage = "<color=#ffcc66>Quét LAN tạm tắt. Vẫn có thể kết nối trực tiếp qua IP/Domain.</color>";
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

            manager.RoomName = $"Phòng của {_playerName}";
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
                _statusMessage = "<color=#55ff55>Đã kết nối vào phòng thành công!</color>";
                StopRoomDiscovery();
            }
            RefreshRoomMembers();
            SyncLocalLeaderSelectionToRoom(isReady: true);
        }

        private void HandlePlayerDisconnected(ulong clientId)
        {
            RefreshRoomMembers();
        }

        private void HandleDisconnectedFromServer()
        {
            _currentState = LobbyState.MainMenu;
            _connectionTimeoutAt = 0f;
            if (!string.IsNullOrEmpty(LobbyLaunchConfig.LastErrorMessage))
            {
                _statusMessage = $"<color=#ff4444><b>[!] {LobbyLaunchConfig.LastErrorMessage}</b></color>";
                LobbyLaunchConfig.LastErrorMessage = null;
            }
            else
            {
                _statusMessage = "<color=#ff5555>Không thể kết nối hoặc đã ngắt kết nối với Host.</color>";
            }
            _roomMembers.Clear();
            StartRoomDiscovery();
        }

        private void Update()
        {
            if (_currentState == LobbyState.MainMenu || _currentState == LobbyState.TitleScreen)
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
                    _statusMessage = "<color=#ff5555>Quá thời gian kết nối (Timeout). Hãy kiểm tra lại IP/Port hoặc Radmin VPN.</color>";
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
                            dispatcher.RequestDeckSelections();
                            manager.RefreshRoomAdvertisement();
                        }
                        else
                        {
                            dispatcher.RequestRoomMembers();
                            dispatcher.RequestDeckSelections();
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
            }
        }

        private void RefreshRoomMembers()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                var ids = manager.GetConnectedClientIds();
                if (ids != null && ids.Count > 0)
                {
                    _roomMembers.Clear();
                    _roomMembers.AddRange(ids);
                }
            }
        }

        public void HostGame()
        {
            if (_currentState == LobbyState.Connecting || _currentState == LobbyState.InRoom) return;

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

            manager.RoomName = $"Phòng của {_playerName}";
            _statusMessage = $"<color=#55ff55>Đang khởi tạo Host tại cổng {targetPort}...</color>";
            Debug.Log($"[LobbyNetworkController] Starting Host on port {targetPort}...");

            manager.StartHost(port: targetPort);
            targetPort = manager.ServerPort;
            _portInput = targetPort.ToString();

            if (manager.IsHost)
            {
                _currentState = LobbyState.InRoom;
                _connectionTimeoutAt = 0f;
                StopRoomDiscovery();
                RefreshRoomMembers();
                SyncLocalLeaderSelectionToRoom(isReady: true);
            }
            else
            {
                _statusMessage = "<color=#ff4444>Không thể khởi tạo Host!</color>";
            }
        }

        public void ConnectToServer()
        {
            if (_currentState == LobbyState.Connecting || _currentState == LobbyState.InRoom) return;

            if (ushort.TryParse(_portInput, out ushort parsedPort))
            {
                targetPort = parsedPort;
            }

            NetworkConnectionManager.TryResolveEndpoint(targetIp, targetPort, out string resolvedIp, out ushort resolvedPort);
            targetPort = resolvedPort;
            _portInput = targetPort.ToString();

            if (resolvedIp == "127.0.0.1" || resolvedIp == "localhost")
            {
                ushort activePort = NetworkConnectionManager.GetLastActiveHostPort(0);
                if (activePort > 0 && targetPort != activePort)
                {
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
            _statusMessage = $"<color=#33ccff>Đang kết nối tới {resolvedIp}:{targetPort}...</color>";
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
            _statusMessage = "<color=#cccccc>Đã rời phòng. Sẵn sàng tạo phòng hoặc kết nối lại.</color>";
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

            Game.Core.Map.MapSelectionUI.Instance?.ResetMapSession();
            MapManager.Instance?.ResetProgress();

            SaveCurrentDeckFromEditor();
            SelectedDeckHolder.TargetCombatScene = combatSceneName;

            string targetScene = (!skipDeckSelectionSceneOnStart && !string.IsNullOrEmpty(deckSelectionSceneName))
                ? deckSelectionSceneName
                : combatSceneName;

            Debug.Log($"<color=#55ff55><b>[LobbyNetworkController] Host started the game! Transitioning to '{targetScene}'...</b></color>");
            manager.LoadNetworkScene(targetScene);
        }

        private void DrawBackdrop()
        {
            if (_bgTex != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _bgTex, ScaleMode.ScaleAndCrop);
            }
            if (_vignetteTex != null)
            {
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _vignetteTex, ScaleMode.StretchToFill);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();
            DrawBackdrop();

            switch (_currentState)
            {
                case LobbyState.TitleScreen:
                    DrawTitleScreen();
                    break;
                case LobbyState.DeckEditor:
                    DrawDeckEditor();
                    break;
                case LobbyState.Settings:
                    DrawSettings();
                    break;
                case LobbyState.MainMenu:
                case LobbyState.Connecting:
                    DrawLobbyBrowser();
                    break;
                case LobbyState.InRoom:
                    DrawRoomView();
                    break;
            }
        }

        // =========================================================================
        // 1. MÀN HÌNH CHÍNH (TITLE SCREEN)
        // =========================================================================
        private void DrawTitleScreen()
        {
            float boxWidth = Mathf.Min(880f, Screen.width - 24f);
            float boxHeight = Mathf.Min(540f, Screen.height - 24f);
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(xPos + 28f, yPos + 22f, boxWidth - 56f, boxHeight - 44f));

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            Rect leftSwordRect = GUILayoutUtility.GetRect(28f, 28f, GUILayout.Width(28f), GUILayout.Height(36f));
            DarkFantasyGuiTheme.DrawIcon(new Rect(leftSwordRect.x, leftSwordRect.y + 4f, 28f, 28f), "crossed-swords", new Color(1f, 0.84f, 0.42f));
            GUILayout.Space(10);
            GUILayout.Label("<color=#ffd76a>CARD BATTLE OVERLORD</color>", _titleStyle, GUILayout.Height(36f));
            GUILayout.Space(10);
            Rect rightSwordRect = GUILayoutUtility.GetRect(28f, 28f, GUILayout.Width(28f), GUILayout.Height(36f));
            DarkFantasyGuiTheme.DrawIcon(new Rect(rightSwordRect.x, rightSwordRect.y + 4f, 28f, 28f), "crossed-swords", new Color(1f, 0.84f, 0.42f));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            if (_goldLineTex != null)
            {
                Rect lineRect = GUILayoutUtility.GetRect(boxWidth - 120f, 2f, GUILayout.ExpandWidth(true));
                GUI.DrawTexture(lineRect, _goldLineTex, ScaleMode.StretchToFill);
            }
            GUILayout.Space(14);

            GUILayout.BeginHorizontal();

            // Cột Trái: 4 Nút Điều Hướng Chính
            GUILayout.BeginVertical(GUILayout.Width(boxWidth * 0.52f));

            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.35f, 1f);
            if (DarkFantasyGuiTheme.IconButton("play-button", "PLAY / VÀO SẢNH MULTIPLAYER", _mainBtnStyle, new Color(0.75f, 1f, 0.78f), 20f, GUILayout.Height(58)))
            {
                _currentState = LobbyState.MainMenu;
            }

            GUILayout.Space(10);
            GUI.backgroundColor = new Color(0.25f, 0.6f, 1.0f, 1f);
            string leaderName = SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex);
            if (DarkFantasyGuiTheme.IconButton("card-draw", $"BỘ BÀI & THỦ LĨNH ({leaderName} • {_editingCards.Count}/{SelectedDeckHolder.RequiredDeckSize})", _mainBtnStyle, new Color(0.75f, 0.90f, 1f), 20f, GUILayout.Height(52)))
            {
                _returnStateAfterSubMenu = LobbyState.TitleScreen;
                _currentState = LobbyState.DeckEditor;
            }

            GUILayout.Space(10);
            GUI.backgroundColor = new Color(0.75f, 0.78f, 0.85f, 1f);
            if (DarkFantasyGuiTheme.IconButton("cog", "CÀI ĐẶT (SETTINGS)", _mainBtnStyle, new Color(0.90f, 0.92f, 0.96f), 20f, GUILayout.Height(48)))
            {
                _returnStateAfterSubMenu = LobbyState.TitleScreen;
                _currentState = LobbyState.Settings;
            }

            GUILayout.Space(10);
            GUI.backgroundColor = new Color(0.9f, 0.3f, 0.3f, 1f);
            if (DarkFantasyGuiTheme.IconButton("exit-door", "THOÁT GAME (QUIT)", _mainBtnStyle, new Color(1f, 0.72f, 0.72f), 20f, GUILayout.Height(44)))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndVertical();

            GUILayout.Space(18);

            // Cột Phải: Hồ sơ Chiến Binh & Trạng thái Bộ bài
            GUILayout.BeginVertical(_subPanelStyle);
            GUILayout.Space(4);
            DarkFantasyGuiTheme.IconLabel("shield", "<color=#ffd76a><b>HỒ SƠ CHIẾN BINH ĐANG TRANG BỊ</b></color>", DarkFantasyGuiTheme.SectionHeaderStyle, new Color(1f, 0.84f, 0.42f), 18f);
            GUILayout.Space(8);

            Color leaderCol = SelectedDeckHolder.GetLeaderColor(_selectedLeaderIndex);
            string leaderHex = ColorUtility.ToHtmlStringRGB(leaderCol);

            DarkFantasyGuiTheme.IconLabel("castle", $"<b>Tên người chơi:</b> <size=17><b><color=#ffffff>{_playerName}</color></b></size>", DarkFantasyGuiTheme.BodyLabelStyle, new Color(0.78f, 0.85f, 0.96f), 18f);
            GUILayout.Space(6);
            DarkFantasyGuiTheme.IconLabel("crown", $"<b>Thủ lĩnh:</b> <color=#{leaderHex}><b>{leaderName}</b></color>", DarkFantasyGuiTheme.BodyLabelStyle, leaderCol, 16f);
            GUILayout.Space(6);

            bool deckValid = _editingCards.Count == SelectedDeckHolder.RequiredDeckSize;
            string deckStatus = deckValid
                ? $"<color=#55ff55><b>{_editingCards.Count}/{SelectedDeckHolder.RequiredDeckSize} Lá (Hợp lệ)</b></color>"
                : $"<color=#ff5555><b>{_editingCards.Count}/{SelectedDeckHolder.RequiredDeckSize} Lá (Chưa đủ!)</b></color>";
            DarkFantasyGuiTheme.IconLabel("card-draw", $"<b>Bộ bài:</b> {deckStatus}", DarkFantasyGuiTheme.BodyLabelStyle, new Color(0.95f, 0.85f, 0.55f), 16f);

            GUILayout.Space(16);
            GUILayout.Label("<b>Đổi nhanh Thủ lĩnh:</b>", DarkFantasyGuiTheme.BodyLabelStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++)
            {
                bool isSel = (_selectedLeaderIndex == i);
                GUI.backgroundColor = isSel ? SelectedDeckHolder.GetLeaderColor(i) : new Color(0.35f, 0.35f, 0.4f, 1f);
                string tabName = SelectedDeckHolder.GetLeaderName(i);
                if (GUILayout.Button(isSel ? $"★ {tabName}" : tabName, _smallBtnStyle, GUILayout.Height(40)))
                {
                    LoadPrebuiltDeckForLeader(i, saveImmediately: true);
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(12);
            GUI.backgroundColor = new Color(0.85f, 0.70f, 0.30f, 1f);
            if (DarkFantasyGuiTheme.IconButton("lightning-trio", "Tạo Phòng & Chơi Đơn Ngay (Solo Host)", _smallBtnStyle, new Color(1f, 0.92f, 0.55f), 18f, GUILayout.Height(42)))
            {
                HostGame();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.EndVertical();
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        // =========================================================================
        // 2. MÀN HÌNH CHỈNH SỬA BỘ BÀI & THỦ LĨNH (DECK EDITOR)
        // =========================================================================
        private void DrawDeckEditor()
        {
            float boxWidth = Mathf.Min(960f, Screen.width - 20f);
            float boxHeight = Mathf.Min(580f, Screen.height - 20f);
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(xPos + 20f, yPos + 16f, boxWidth - 40f, boxHeight - 32f));

            // Thanh công cụ trên cùng
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀ Quay Lại", GUILayout.Width(105), GUILayout.Height(34)))
            {
                _currentState = _returnStateAfterSubMenu;
            }

            GUILayout.Space(8);
            GUILayout.Label("<color=#ffcc00><b>THỦ LĨNH:</b></color>", GUILayout.Width(75));
            for (int i = 0; i < 4; i++)
            {
                bool active = (_selectedLeaderIndex == i);
                GUI.backgroundColor = active ? SelectedDeckHolder.GetLeaderColor(i) : new Color(0.4f, 0.4f, 0.45f, 1f);
                string lName = SelectedDeckHolder.GetLeaderName(i);
                if (GUILayout.Button(active ? $"👑 {lName}" : lName, GUILayout.Height(34), GUILayout.Width(105)))
                {
                    _selectedLeaderIndex = i;
                }
            }
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button($"Nạp Mẫu {SelectedDeckHolder.RequiredDeckSize} Lá", _smallBtnStyle, GUILayout.Width(145), GUILayout.Height(34)))
            {
                LoadPrebuiltDeckForLeader(_selectedLeaderIndex, saveImmediately: false);
            }

            bool canSave = _editingCards.Count == SelectedDeckHolder.RequiredDeckSize;
            GUI.backgroundColor = canSave ? new Color(0.2f, 0.85f, 0.35f, 1f) : new Color(0.9f, 0.6f, 0.2f, 1f);
            if (GUILayout.Button(canSave ? $"Lưu Bộ Bài ({SelectedDeckHolder.RequiredDeckSize}/{SelectedDeckHolder.RequiredDeckSize})" : $"Tự Bù & Lưu ({_editingCards.Count}/{SelectedDeckHolder.RequiredDeckSize})", _smallBtnStyle, GUILayout.Height(34)))
            {
                SaveCurrentDeckFromEditor();
                _currentState = _returnStateAfterSubMenu;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(10);

            var db = SelectedDeckHolder.GetDatabase();
            var allCards = db != null ? db.AllCards : null;

            float colWidth = (boxWidth - 65f) / 3f;

            GUILayout.BeginHorizontal();

            // Cột 1: Kho Bài (Card Library)
            GUILayout.BeginVertical("box", GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));
            int totalLib = allCards != null ? allCards.Count : 0;
            GUILayout.Label($"<color=#33ccff><b>1. KHO THẺ BÀI ({totalLib} Lá)</b></color>");
            _libraryScrollPos = GUILayout.BeginScrollView(_libraryScrollPos);
            if (allCards != null)
            {
                for (int i = 0; i < allCards.Count; i++)
                {
                    var card = allCards[i];
                    if (card == null) continue;

                    GUILayout.BeginHorizontal("box");
                    if (GUILayout.Button($"{card.CardName} <color=#aaaaaa>({card.InitialCooldown:0.#}s)</color>", GUI.skin.label))
                    {
                        _previewCard = card;
                    }

                    GUI.enabled = _editingCards.Count < SelectedDeckHolder.RequiredDeckSize;
                    GUI.backgroundColor = new Color(0.25f, 0.8f, 0.35f, 1f);
                    if (GUILayout.Button("+", GUILayout.Width(32), GUILayout.Height(24)))
                    {
                        _editingCards.Add(card);
                        _previewCard = card;
                    }
                    GUI.backgroundColor = Color.white;
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
            }
            else
            {
                GUILayout.Label($"Không tìm thấy CardDatabase. Hãy nhấn 'Nạp Mẫu {SelectedDeckHolder.RequiredDeckSize} Lá'.");
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.Space(8);

            // Cột 2: Bộ Bài Đang Chọn (20 Lá)
            GUILayout.BeginVertical("box", GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));
            string countColor = _editingCards.Count == SelectedDeckHolder.RequiredDeckSize ? "#55ff55" : "#ffcc00";
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>2. BỘ BÀI HIỆN TẠI: <color={countColor}>{_editingCards.Count} / {SelectedDeckHolder.RequiredDeckSize}</color></b>");
            if (_editingCards.Count > 0 && GUILayout.Button("Xóa hết", GUILayout.Width(65)))
            {
                _editingCards.Clear();
            }
            GUILayout.EndHorizontal();

            _deckScrollPos = GUILayout.BeginScrollView(_deckScrollPos);
            for (int i = 0; i < _editingCards.Count; i++)
            {
                var card = _editingCards[i];
                if (card == null) continue;

                GUILayout.BeginHorizontal("box");
                if (GUILayout.Button($"{i + 1}. {card.CardName} <color=#aaaaaa>[{card.Type}]</color>", GUI.skin.label))
                {
                    _previewCard = card;
                }

                GUI.backgroundColor = new Color(0.9f, 0.3f, 0.3f, 1f);
                if (GUILayout.Button("-", GUILayout.Width(32), GUILayout.Height(24)))
                {
                    _editingCards.RemoveAt(i);
                    GUI.backgroundColor = Color.white;
                    GUILayout.EndHorizontal();
                    break;
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.Space(8);

            // Cột 3: Chi Tiết Thẻ Bài & Thủ Lĩnh
            GUILayout.BeginVertical("box", GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));
            GUILayout.Label("<color=#ffcc00><b>3. CHI TIẾT THỦ LĨNH & LÁ BÀI</b></color>");

            var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(_selectedLeaderIndex);
            var leader = prebuilt != null ? prebuilt.LeaderCard : null;
            Color lColor = SelectedDeckHolder.GetLeaderColor(_selectedLeaderIndex);
            string lHex = ColorUtility.ToHtmlStringRGB(lColor);

            GUILayout.BeginVertical("box");
            GUILayout.Label($"👑 <b>Thủ lĩnh:</b> <color=#{lHex}><b>{SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex)}</b></color>");
            if (leader != null)
            {
                GUILayout.Label($"❤️ Máu cộng thêm: +{leader.BaseBonusHp} HP  |  ⚡ Hồi chiêu: x{leader.CooldownRecoveryRate:0.0#}");
                if (!string.IsNullOrEmpty(leader.CharacterLore))
                {
                    GUILayout.Label($"<i>{leader.CharacterLore}</i>");
                }
            }
            GUILayout.EndVertical();

            GUILayout.Space(8);
            if (_previewCard != null)
            {
                GUILayout.BeginVertical("box");
                GUILayout.Label($"<size=16><b><color=#33ccff>{_previewCard.CardName}</color></b></size>");
                GUILayout.Space(4);
                GUILayout.Label($"• <b>Phân loại:</b> {_previewCard.Type}  |  <b>Hệ:</b> {_previewCard.Element}");
                GUILayout.Label($"• <b>Độ hiếm:</b> {_previewCard.Rarity}");
                GUILayout.Label($"• <b>Hồi chiêu (Draw Lock):</b> <color=#ffcc00>{_previewCard.InitialCooldown:0.0} giây</color>");
                GUILayout.Label($"• <b>Tầm đánh:</b> {_previewCard.CastRange:0.#}m  |  <b>Mục tiêu:</b> {_previewCard.TargetType}");
                GUILayout.Space(6);
                GUILayout.Label("<b>Mô tả kỹ năng:</b>");
                GUILayout.Label(string.IsNullOrEmpty(_previewCard.Description) ? "Chưa có mô tả." : _previewCard.Description);
                GUILayout.EndVertical();
            }
            else
            {
                GUILayout.Label("<i>Hãy bấm vào một lá bài bất kỳ ở cột bên trái để xem thông số chi tiết.</i>");
            }
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // =========================================================================
        // 3. MÀN HÌNH CÀI ĐẶT (SETTINGS)
        // =========================================================================
        private void DrawSettings()
        {
            float boxWidth = 540f;
            float boxHeight = 420f;
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(xPos + 28f, yPos + 22f, boxWidth - 56f, boxHeight - 44f));

            GUILayout.Label("<color=#ffcc00>⚙ CÀI ĐẶT HỆ THỐNG (SETTINGS)</color>", _settingsTitleStyle);
            GUILayout.Space(18);

            // 1. Tên hiển thị
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Tên Chiến Binh (Player Name):</b>", GUILayout.Width(210));
            _playerName = GUILayout.TextField(_playerName, 24);
            GUILayout.EndHorizontal();
            GUILayout.Space(12);

            // 2. Âm lượng tổng
            GUILayout.BeginHorizontal();
            GUILayout.Label($"<b>Âm lượng tổng ({Mathf.RoundToInt(_masterVolume * 100)}%):</b>", GUILayout.Width(210));
            float newVol = GUILayout.HorizontalSlider(_masterVolume, 0f, 1f);
            if (!Mathf.Approximately(newVol, _masterVolume))
            {
                _masterVolume = newVol;
                AudioListener.volume = _masterVolume;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(14);

            // 3. Chế độ màn hình
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Chế độ hiển thị:</b>", GUILayout.Width(210));
            bool isFull = Screen.fullScreen;
            bool newFull = GUILayout.Toggle(isFull, isFull ? " Toàn màn hình (Fullscreen)" : " Cửa sổ (Windowed)");
            if (newFull != isFull)
            {
                Screen.fullScreen = newFull;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(12);

            // 4. Giới hạn FPS
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Giới hạn khung hình (FPS):</b>", GUILayout.Width(210));
            if (GUILayout.Toggle(_targetFps == 60, "60 FPS", "Button")) _targetFps = 60;
            if (GUILayout.Toggle(_targetFps == 120, "120 FPS", "Button")) _targetFps = 120;
            if (GUILayout.Toggle(_targetFps <= 0, "Không giới hạn", "Button")) _targetFps = -1;
            GUILayout.EndHorizontal();
            GUILayout.Space(12);

            // 5. Cổng mặc định
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Cổng mạng mặc định (Port):</b>", GUILayout.Width(210));
            _portInput = GUILayout.TextField(_portInput, GUILayout.Width(90));
            if (ushort.TryParse(_portInput, out ushort p)) targetPort = p;
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀ Hủy", GUILayout.Height(40), GUILayout.Width(130)))
            {
                LoadUserSettings();
                _currentState = _returnStateAfterSubMenu;
            }

            GUILayout.Space(12);
            GUI.backgroundColor = new Color(0.2f, 0.85f, 0.35f, 1f);
            if (GUILayout.Button("💾 LƯU CÀI ĐẶT & QUAY LẠI", GUILayout.Height(40)))
            {
                SaveUserSettings();
                _currentState = _returnStateAfterSubMenu;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        // =========================================================================
        // 4. DANH SÁCH PHÒNG & KẾT NỐI ĐA MẠNG (2-COLUMN LOBBY BROWSER)
        // =========================================================================
        private void DrawLobbyBrowser()
        {
            float boxWidth = Mathf.Min(920f, Screen.width - 20f);
            float boxHeight = Mathf.Min(540f, Screen.height - 20f);
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(xPos + 22f, yPos + 18f, boxWidth - 44f, boxHeight - 36f));

            // Header
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀ Menu Chính", _smallBtnStyle, GUILayout.Width(130), GUILayout.Height(40)))
            {
                _currentState = LobbyState.TitleScreen;
            }

            GUILayout.Label("<color=#ffcc00>SẢNH PHÒNG CHỜ</color>", _headerStyle, GUILayout.Height(40));

            GUI.backgroundColor = new Color(0.25f, 0.90f, 0.45f, 1f);
            if (GUILayout.Button("+ TẠO PHÒNG MỚI (HOST)", _smallBtnStyle, GUILayout.Width(215), GUILayout.Height(40)))
            {
                HostGame();
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label(_statusMessage);
            GUILayout.Space(8);

            float colWidth = (boxWidth - 60f) * 0.5f;
            GUILayout.BeginHorizontal();

            // Cột Trái: Danh sách phòng tự động quét
            GUILayout.BeginVertical(_subPanelStyle, GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));
            GUILayout.BeginHorizontal();
            DarkFantasyGuiTheme.IconLabel("castle", "<color=#33ccff><b>PHÒNG ĐANG MỞ</b></color>", DarkFantasyGuiTheme.SectionHeaderStyle, new Color(0.35f, 0.85f, 1f), 16f);
            if (GUILayout.Button("Quét Lại", _smallBtnStyle, GUILayout.Width(90), GUILayout.Height(30)))
            {
                StopRoomDiscovery();
                StartRoomDiscovery();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            _roomDisplayBuffer.Clear();
            _roomDisplayBuffer.AddRange(_discoveredRooms.Values);
            _roomDisplayBuffer.Sort((left, right) =>
            {
                int stateCompare = string.Compare(left.State, right.State, StringComparison.OrdinalIgnoreCase);
                if (stateCompare != 0) return stateCompare;
                return string.Compare(left.RoomName, right.RoomName, StringComparison.OrdinalIgnoreCase);
            });

            _roomListScrollPos = GUILayout.BeginScrollView(_roomListScrollPos);
            if (_roomDisplayBuffer.Count == 0)
            {
                GUILayout.Space(20);
                GUILayout.Label("<color=#aaaaaa><i>Chưa tìm thấy phòng nào đang mở.\nHãy bấm '+ TẠO PHÒNG MỚI' hoặc nhập địa chỉ IP ở cột bên phải.</i></color>", DarkFantasyGuiTheme.BodyLabelStyle);
            }
            else
            {
                foreach (RoomAdvertisementDto room in _roomDisplayBuffer)
                {
                    GUILayout.BeginHorizontal(DarkFantasyGuiTheme.CardRowStyle);
                    GUILayout.BeginVertical();
                    GUILayout.Label($"<b>{room.RoomName}</b> <color=#55ff55>({room.PlayerCount}/{room.MaxPlayers})</color>");
                    GUILayout.Label($"<color=#aaaaaa>{room.HostAddress}:{room.GameplayPort} • {room.State}</color>");
                    GUILayout.EndVertical();

                    bool canJoin = room.IsJoinable;
                    GUI.enabled = canJoin;
                    GUI.backgroundColor = canJoin ? new Color(0.2f, 0.7f, 1.0f, 1f) : Color.gray;
                    if (GUILayout.Button(canJoin ? "VÀO PHÒNG" : "Đang Chơi", _smallBtnStyle, GUILayout.Width(105f), GUILayout.Height(36f)))
                    {
                        JoinDiscoveredRoom(room);
                    }
                    GUI.backgroundColor = Color.white;
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.Space(12);

            // Cột Phải: Kết nối trực tiếp qua IP / Tên miền
            GUILayout.BeginVertical(_subPanelStyle, GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));
            DarkFantasyGuiTheme.IconLabel("globe", "<color=#ffcc00><b>KẾT NỐI TRỰC TIẾP</b></color>", DarkFantasyGuiTheme.SectionHeaderStyle, new Color(1f, 0.84f, 0.35f), 16f);

            if (_activeHostDetected)
            {
                GUILayout.Space(4);
                GUILayout.Label($"<color=#55ff55>🟢 Phát hiện Host trên máy này tại cổng: <b>{_detectedHostPort}</b></color>");
            }

            GUILayout.Space(10);
            GUILayout.Label("<b>Địa chỉ Host (IP hoặc Domain:Port):</b>");
            targetIp = GUILayout.TextField(targetIp, GUILayout.Height(28));

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>Cổng (Port):</b>", GUILayout.Width(95));
            _portInput = GUILayout.TextField(_portInput, GUILayout.Width(90), GUILayout.Height(26));
            if (ushort.TryParse(_portInput, out ushort p)) targetPort = p;

            if (GUILayout.Button("Auto Local", GUILayout.Height(26)))
            {
                ushort detected = NetworkConnectionManager.GetLastActiveHostPort(25303);
                targetPort = detected;
                _portInput = detected.ToString();
                targetIp = "127.0.0.1";
                _statusMessage = $"<color=#55ff55>Đã điền cổng Host nội bộ: {detected}</color>";
            }
            if (GUILayout.Button("Dán (Paste)", GUILayout.Height(26)))
            {
                if (!string.IsNullOrWhiteSpace(GUIUtility.systemCopyBuffer))
                {
                    targetIp = GUIUtility.systemCopyBuffer.Trim();
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(16);
            bool isConnecting = (_currentState == LobbyState.Connecting);
            if (isConnecting)
            {
                GUI.backgroundColor = new Color(0.95f, 0.55f, 0.2f, 1f);
                if (GUILayout.Button($"⏳ ĐANG KẾT NỐI TỚI {targetIp}:{targetPort}... (HỦY)", _joinBtnStyle, GUILayout.Height(48)))
                {
                    LeaveRoom();
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.2f, 0.65f, 1.0f, 1f);
                if (GUILayout.Button("🚀 KẾT NỐI VÀO PHÒNG NÀY (JOIN)", _joinBtnStyle, GUILayout.Height(48)))
                {
                    ConnectToServer();
                }
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("🃏 Đổi Bộ Bài / Thủ Lĩnh", GUILayout.Height(34)))
            {
                _returnStateAfterSubMenu = LobbyState.MainMenu;
                _currentState = LobbyState.DeckEditor;
            }
            if (GUILayout.Button("🎮 Chơi Đơn (Solo Host)", GUILayout.Height(34)))
            {
                HostGame();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // =========================================================================
        // 5. PHÒNG CHỜ 4 NGƯỜI CHƠI (4-SLOT HORIZONTAL GRID)
        // =========================================================================
        private void DrawRoomView()
        {
            float boxWidth = Mathf.Min(960f, Screen.width - 20f);
            float boxHeight = Mathf.Min(560f, Screen.height - 20f);
            float xPos = (Screen.width - boxWidth) * 0.5f;
            float yPos = (Screen.height - boxHeight) * 0.5f;

            GUI.Box(new Rect(xPos, yPos, boxWidth, boxHeight), GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(xPos + 22f, yPos + 16f, boxWidth - 44f, boxHeight - 32f));

            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager != null && manager.IsHost;
            ulong myClientId = manager != null ? manager.LocalClientId : 0;

            RefreshRoomMembers();
            int currentCount = Mathf.Clamp(_roomMembers.Count > 0 ? _roomMembers.Count : (isHost ? 1 : 2), 1, 4);

            // Thanh Header Phòng Chờ
            GUILayout.BeginHorizontal(_subPanelStyle);
            GUILayout.BeginVertical();
            DarkFantasyGuiTheme.IconLabel("castle", $"<size=18><b><color=#ffcc00>PHÒNG CHỜ TỔ ĐỘI ({_playerName})</color></b></size>", DarkFantasyGuiTheme.SectionHeaderStyle, new Color(1f, 0.84f, 0.35f), 20f);
            string localIp = NetworkConnectionManager.GetLocalIpAddress();
            string endpointStr = isHost ? $"{localIp}:{targetPort}" : $"{targetIp}:{targetPort}";
            GUILayout.Label($"<color=#b8c4d8>Địa chỉ phòng: <b><color=#33ccff>{endpointStr}</color></b>  |  Thành viên: <color=#55ff88><b>{currentCount}/4</b></color></color>");
            GUILayout.EndVertical();

            if (DarkFantasyGuiTheme.IconButton("scroll-unfurled", "Copy IP:Port", _smallBtnStyle, new Color(0.85f, 0.92f, 1f), 16f, GUILayout.Width(135), GUILayout.Height(40)))
            {
                GUIUtility.systemCopyBuffer = endpointStr;
                _statusMessage = $"<color=#55ff55>Đã sao chép {endpointStr} vào bộ nhớ tạm!</color>";
            }

            if (isHost)
            {
                GUILayout.Space(10);
                bool isWave = combatSceneName == "WaveCombat_Viet";
                GUI.backgroundColor = isWave ? new Color(0.35f, 0.85f, 1.0f, 1f) : new Color(0.55f, 0.60f, 0.68f, 1f);
                if (DarkFantasyGuiTheme.IconButton("wave-crest", "Wave Combat", _smallBtnStyle, new Color(0.55f, 0.90f, 1f), 16f, GUILayout.Width(140), GUILayout.Height(40)))
                {
                    combatSceneName = "WaveCombat_Viet";
                    SelectedDeckHolder.TargetCombatScene = combatSceneName;
                }

                bool isBoss = combatSceneName == "BossWithBT_Viet";
                GUI.backgroundColor = isBoss ? new Color(1.0f, 0.55f, 0.30f, 1f) : new Color(0.55f, 0.60f, 0.68f, 1f);
                if (DarkFantasyGuiTheme.IconButton("dragon-head", "Boss Raid", _smallBtnStyle, new Color(1f, 0.65f, 0.45f), 16f, GUILayout.Width(128), GUILayout.Height(40)))
                {
                    combatSceneName = "BossWithBT_Viet";
                    SelectedDeckHolder.TargetCombatScene = combatSceneName;
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(12);

            // 4 Cột Ngang Cho 4 Người Chơi (P1..P4)
            Color[] slotColors = new Color[]
            {
                new Color(0.3f, 0.65f, 1.0f, 1f), // P1 Xanh dương
                new Color(1.0f, 0.52f, 0.2f, 1f), // P2 Đỏ cam
                new Color(0.8f, 0.4f, 1.0f, 1f),  // P3 Tím
                new Color(0.2f, 0.85f, 0.4f, 1f)  // P4 Xanh lục
            };

            float slotWidth = (boxWidth - 76f) / 4f;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 4; i++)
            {
                bool isOccupied = i < _roomMembers.Count || (i == 0 && isHost);
                ulong memberId = (i < _roomMembers.Count) ? _roomMembers[i] : (ulong)i;
                bool isLocalSlot = isOccupied && (memberId == myClientId);

                GUILayout.BeginVertical("box", GUILayout.Width(slotWidth), GUILayout.Height(290f));
                string colorHex = ColorUtility.ToHtmlStringRGB(slotColors[i]);
                string roleBadge = (i == 0) ? "<color=#ffcc00>[HOST]</color>" : "<color=#88ccff>[MEMBER]</color>";

                if (isOccupied)
                {
                    var sel = manager != null ? manager.GetPlayerSelection(memberId) : new PlayerDeckSelection(memberId, _selectedLeaderIndex, "Valeria", true);
                    int leaderIdx = isLocalSlot ? _selectedLeaderIndex : sel.LeaderIndex;
                    string lName = SelectedDeckHolder.GetLeaderName(leaderIdx);
                    string lHex = ColorUtility.ToHtmlStringRGB(SelectedDeckHolder.GetLeaderColor(leaderIdx));

                    GUILayout.Label($"<color=#{colorHex}>■</color> <b>SLOT {i + 1}</b> {roleBadge}");
                    string displayName = isLocalSlot ? $"{_playerName} (Bạn)" : $"Player {i + 1} (ID:{memberId})";
                    GUILayout.Label($"<size=14><b>{displayName}</b></size>");
                    GUILayout.Space(12);

                    // Khung Thủ lĩnh trong Slot
                    GUILayout.BeginVertical("box");
                    GUILayout.Label("<color=#aaaaaa>Thủ lĩnh xuất trận:</color>");
                    GUILayout.Label($"<size=17><b><color=#{lHex}>👑 {lName}</color></b></size>");
                    GUILayout.Space(4);
                    GUILayout.Label($"Bộ bài: <color=#55ff55><b>{SelectedDeckHolder.RequiredDeckSize} / {SelectedDeckHolder.RequiredDeckSize} Lá</b></color>");
                    GUILayout.EndVertical();

                    GUILayout.FlexibleSpace();
                    GUILayout.Label("<color=#55ff55><b>✔ SẴN SÀNG CHIẾN ĐẤU</b></color>");
                }
                else
                {
                    GUILayout.Label($"<color=#666666>□ SLOT {i + 1} (TRỐNG)</color>");
                    GUILayout.FlexibleSpace();
                    GUILayout.Label("<color=#777777><i>Đang chờ người chơi khác tham gia...</i></color>");
                    GUILayout.FlexibleSpace();
                    GUILayout.Label("<color=#555555>OPEN SLOT</color>");
                }

                GUILayout.EndVertical();
                if (i < 3) GUILayout.Space(8);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(12);

            // Thanh chọn nhanh Thủ lĩnh & Bộ bài ngay trong phòng
            GUILayout.BeginHorizontal("box");
            GUILayout.Label("<b>Đổi nhanh Thủ lĩnh của bạn:</b>", GUILayout.Width(185));
            for (int i = 0; i < 4; i++)
            {
                bool active = (_selectedLeaderIndex == i);
                GUI.backgroundColor = active ? SelectedDeckHolder.GetLeaderColor(i) : new Color(0.4f, 0.4f, 0.45f, 1f);
                string lName = SelectedDeckHolder.GetLeaderName(i);
                if (GUILayout.Button(active ? $"★ {lName}" : lName, GUILayout.Height(32)))
                {
                    LoadPrebuiltDeckForLeader(i, saveImmediately: true);
                    SyncLocalLeaderSelectionToRoom(isReady: true);
                }
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(10);
            if (DarkFantasyGuiTheme.IconButton("card-draw", $"Tùy Chỉnh {SelectedDeckHolder.RequiredDeckSize} Lá Bài", _smallBtnStyle, new Color(0.85f, 0.92f, 1f), 16f, GUILayout.Width(195), GUILayout.Height(36)))
            {
                _returnStateAfterSubMenu = LobbyState.InRoom;
                _currentState = LobbyState.DeckEditor;
            }
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            // Thanh hành động dưới cùng (Rời phòng / Bắt đầu trận đấu)
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.85f, 0.3f, 0.3f, 1f);
            if (GUILayout.Button("◀ Rời Phòng (Leave Room)", GUILayout.Width(210), GUILayout.Height(46)))
            {
                LeaveRoom();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(14);

            if (isHost)
            {
                skipDeckSelectionSceneOnStart = GUILayout.Toggle(
                    skipDeckSelectionSceneOnStart,
                    " Vào thẳng trận chiến (Bỏ qua Scene chọn bài cũ)",
                    GUILayout.Width(310));

                GUI.backgroundColor = new Color(0.2f, 0.85f, 0.35f, 1f);
                if (GUILayout.Button("⚔️ VÀO TRẬN NGAY (START BATTLE)", _startStyle, GUILayout.Height(46)))
                {
                    StartGameFromRoom();
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                string statusText = _currentState == LobbyState.Connecting
                    ? $"<color=#33ccff>Đang kết nối tới {targetIp}:{targetPort}...</color>"
                    : "<color=#ffcc00>⏳ Đang chờ Chủ phòng (Host) bấm Bắt đầu trận đấu...</color>";
                GUILayout.Label(statusText, _waitStyle, GUILayout.Height(46));
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
