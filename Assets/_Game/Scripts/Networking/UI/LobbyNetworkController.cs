using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.Inventory;
using Game.DeckBuilder;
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
        public static string PendingPopupTitle { get; set; } = null;
        public static string PendingPopupMessage { get; set; } = null;
        public static float PendingPopupDuration { get; set; } = 3f;

        public static void SetPendingPopup(string title, string message, float duration = 3f)
        {
            PendingPopupTitle = title;
            PendingPopupMessage = message;
            PendingPopupDuration = duration > 0f ? duration : 3f;
        }

        public static void ClearPendingPopup()
        {
            PendingPopupTitle = null;
            PendingPopupMessage = null;
            PendingPopupDuration = 3f;
        }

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
    /// Toàn bộ giao diện được xây dựng bằng uGUI Canvas ngay trong Scene Hierarchy.
    /// </summary>
    public class LobbyNetworkController : MonoBehaviour
    {
        [Header("Scene Configuration")]
        [SerializeField] private string deckSelectionSceneName = "DeckSelection_Viet";
        [SerializeField] private string combatSceneName = "WaveCombat_Viet";
        [SerializeField] private string deckShopSceneName = "DeckShop";
        [SerializeField] private bool skipDeckSelectionSceneOnStart = true;

        [Header("Card & Deck Data")]
        [SerializeField] private CardDatabaseSO cardDatabase;
        [SerializeField] private PlayerDeckDataSO[] prebuiltDecks;

        [Header("Default Connection Settings")]
        [SerializeField] private string targetIp = "127.0.0.1";
        [SerializeField] private ushort targetPort = 25303;

        [Header("uGUI - Panels in Scene Hierarchy")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private GameObject titleScreenPanel;
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject deckEditorPanel;
        [SerializeField] private GameObject inRoomPanel;

        [Header("uGUI - Title Screen Elements")]
        [SerializeField] private Button titlePlayButton;
        [SerializeField] private Button titleDeckButton;
        [SerializeField] private TextMeshProUGUI titleDeckButtonText;
        [SerializeField] private Button titleShopButton;
        [SerializeField] private Button titleSettingsButton;
        [SerializeField] private Button titleQuitButton;
        [SerializeField] private TextMeshProUGUI titleStatusText;
        [SerializeField] private TextMeshProUGUI profilePlayerNameText;
        [SerializeField] private TextMeshProUGUI profileCoinsText;
        [SerializeField] private TextMeshProUGUI profileLeaderText;
        [SerializeField] private TextMeshProUGUI profileDeckStatusText;
        [SerializeField] private TextMeshProUGUI profileIpText;
        [SerializeField] private TextMeshProUGUI profileLanRoomsText;
        [SerializeField] private Button[] titleQuickLeaderButtons = new Button[4];
        [SerializeField] private Image[] titleQuickLeaderBgs = new Image[4];
        [SerializeField] private Button titleSoloHostButton;

        [Header("uGUI - Main Menu (Lobby Browser) Elements")]
        [SerializeField] private Button browserBackButton;
        [SerializeField] private Button browserCreateRoomButton;
        [SerializeField] private TextMeshProUGUI browserStatusText;
        [SerializeField] private Button browserRefreshLanButton;
        [SerializeField] private GameObject[] roomRowObjects = new GameObject[5];
        [SerializeField] private TextMeshProUGUI[] roomRowNameTexts = new TextMeshProUGUI[5];
        [SerializeField] private TextMeshProUGUI[] roomRowEndpointTexts = new TextMeshProUGUI[5];
        [SerializeField] private Button[] roomRowJoinButtons = new Button[5];
        [SerializeField] private TextMeshProUGUI[] roomRowJoinButtonTexts = new TextMeshProUGUI[5];
        [SerializeField] private TextMeshProUGUI emptyRoomsHintText;
        [SerializeField] private TextMeshProUGUI detectedHostText;
        [SerializeField] private TMP_InputField directIpInput;
        [SerializeField] private TMP_InputField directPortInput;
        [SerializeField] private Button directAutoLocalButton;
        [SerializeField] private Button directPasteButton;
        [SerializeField] private Button directJoinButton;
        [SerializeField] private TextMeshProUGUI directJoinButtonText;
        [SerializeField] private Image directJoinButtonBg;
        [SerializeField] private Button browserDeckLeaderButton;
        [SerializeField] private Button browserSoloHostButton;

        [Header("uGUI - Settings Elements")]
        [SerializeField] private TMP_InputField settingsPlayerNameInput;
        [SerializeField] private Slider settingsVolumeSlider;
        [SerializeField] private TextMeshProUGUI settingsVolumeLabel;
        [SerializeField] private Toggle settingsFullscreenToggle;
        [SerializeField] private Button settingsFps60Button;
        [SerializeField] private Image settingsFps60Bg;
        [SerializeField] private Button settingsFps120Button;
        [SerializeField] private Image settingsFps120Bg;
        [SerializeField] private Button settingsFpsUnlimitedButton;
        [SerializeField] private Image settingsFpsUnlimitedBg;
        [SerializeField] private Button settingsCancelButton;
        [SerializeField] private Button settingsSaveButton;

        [Header("uGUI - Deck Editor Elements")]
        [SerializeField] private DeckBuilderController lobbyDeckBuilder;
        [SerializeField] private Button deckEditorBackButton;
        [SerializeField] private Button[] deckEditorLeaderTabs = new Button[4];
        [SerializeField] private Image[] deckEditorLeaderTabBgs = new Image[4];
        [SerializeField] private Button deckEditorLoadPresetButton;
        [SerializeField] private Button deckEditorSaveButton;
        [SerializeField] private TextMeshProUGUI deckEditorSaveButtonText;
        [SerializeField] private TextMeshProUGUI deckEditorLibTitleText;
        [SerializeField] private GameObject[] libraryRowObjects = new GameObject[15];
        [SerializeField] private TextMeshProUGUI[] libraryRowNameTexts = new TextMeshProUGUI[15];
        [SerializeField] private Button[] libraryRowAddButtons = new Button[15];
        [SerializeField] private TextMeshProUGUI deckEditorCurrentTitleText;
        [SerializeField] private Button deckEditorClearButton;
        [SerializeField] private GameObject[] deckRowObjects = new GameObject[20];
        [SerializeField] private TextMeshProUGUI[] deckRowNameTexts = new TextMeshProUGUI[20];
        [SerializeField] private Button[] deckRowRemoveButtons = new Button[20];
        [SerializeField] private TextMeshProUGUI deckEditorLeaderDetailText;
        [SerializeField] private TextMeshProUGUI deckEditorCardDetailText;

        [Header("uGUI - In Room Elements")]
        [SerializeField] private TextMeshProUGUI roomTitleText;
        [SerializeField] private TextMeshProUGUI roomEndpointText;
        [SerializeField] private Button roomCopyIpButton;
        [SerializeField] private Button roomWaveCombatButton;
        [SerializeField] private Image roomWaveCombatBg;
        [SerializeField] private Button roomBossRaidButton;
        [SerializeField] private Image roomBossRaidBg;
        [SerializeField] private GameObject[] roomSlotObjects = new GameObject[4];
        [SerializeField] private TextMeshProUGUI[] roomSlotBadgeTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] roomSlotNameTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] roomSlotLeaderTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] roomSlotStatusTexts = new TextMeshProUGUI[4];
        [SerializeField] private Button[] roomQuickLeaderButtons = new Button[4];
        [SerializeField] private Image[] roomQuickLeaderBgs = new Image[4];
        [SerializeField] private Button roomCustomizeDeckButton;
        [SerializeField] private Button roomLeaveButton;
        [SerializeField] private Button roomStartBattleButton;
        [SerializeField] private TextMeshProUGUI roomClientWaitingText;

        private const string LeaderIdxPrefsKey = "Lobby_SelectedLeaderIndex";

        private LobbyState _currentState = LobbyState.TitleScreen;
        private LobbyState _returnStateAfterSubMenu = LobbyState.TitleScreen;
        private string _portInput = "25303";
        private string _statusMessage = "Sẵn sàng chiến đấu!";
        private bool _isClone = false;
        private float _connectionTimeoutAt;
        private const float ConnectionTimeoutSeconds = 12f;
        private bool _isVoluntaryLeave = false;
        private GameObject _noticeDialogGO;
        private TextMeshProUGUI _noticeTitleText;
        private TextMeshProUGUI _noticeBodyText;
        private Coroutine _noticeDialogCoroutine;

        // Player Profile & Settings State
        private string _playerName = "Overlord_VN";
        private float _masterVolume = 0.85f;
        private bool _isFullscreen = false;
        private int _targetFps = 60;
        private int _selectedLeaderIndex = 0;

        // Deck Editor State
        private readonly List<CardDataSO> _editingCards = new List<CardDataSO>();
        private CardDataSO _previewCard;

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

        private void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;

            var eventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem != null && !eventSystem.gameObject.activeSelf)
            {
                eventSystem.gameObject.SetActive(true);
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

            LoadUserSettings();
            InitializeActiveDeck();
            EnsureLobbyDeckBuilderWired();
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

            SetupAllButtonListeners();

            if (!string.IsNullOrEmpty(LobbyLaunchConfig.LastErrorMessage))
            {
                _statusMessage = $"<color=#ff4444><b>[!] {LobbyLaunchConfig.LastErrorMessage}</b></color>";
                LobbyLaunchConfig.LastErrorMessage = null;
                SetState(LobbyState.MainMenu);
            }
            else if (NetworkConnectionManager.Instance != null && NetworkConnectionManager.Instance.IsConnected)
            {
                _statusMessage = "<color=#55ff55>Đã quay lại phòng chờ.</color>";
                StopRoomDiscovery();
                RefreshRoomMembers();
                SetState(LobbyState.InRoom);
                if (NetworkConnectionManager.Instance != null)
                {
                    NetworkConnectionManager.Instance.IsLocalPlayerInRoom = true;
                }
                NetworkActionDispatcher.Instance?.SubmitRoomPresence(true);
            }
            else if (_isClone)
            {
                _statusMessage = "<color=#33ccff>Phát hiện ParrelSync Clone! Sẵn sàng kết nối vào Host.</color>";
                SetState(LobbyState.TitleScreen);
            }
            else
            {
                _statusMessage = "";
                SetState(LobbyState.TitleScreen);
            }

            RefreshUI();
            TryConsumePendingLobbyPopup();
        }

        private void OnDestroy()
        {
            if (lobbyDeckBuilder != null)
            {
                lobbyDeckBuilder.OnDeckSaved -= HandleLobbyDeckBuilderSaved;
            }
            StopRoomDiscovery();
            UnhookNetworkEvents();
        }

        public void SetState(LobbyState newState)
        {
            _currentState = newState;

            var netMgr = NetworkConnectionManager.Instance;
            if (netMgr != null)
            {
                bool inRoomState = _currentState == LobbyState.InRoom
                    || ((_currentState == LobbyState.DeckEditor || _currentState == LobbyState.Settings) && _returnStateAfterSubMenu == LobbyState.InRoom);
                netMgr.IsLocalPlayerInRoom = inRoomState;

                if (!inRoomState && _currentState != LobbyState.Connecting && netMgr.IsClient && !netMgr.IsHost)
                {
                    NetworkActionDispatcher.Instance?.SubmitRoomPresence(false);
                    netMgr.Disconnect();
                }
            }

            if (_currentState == LobbyState.Settings)
            {
                LoadUserSettings();
            }

            if (titleScreenPanel != null) titleScreenPanel.SetActive(_currentState == LobbyState.TitleScreen);
            if (mainMenuPanel != null) mainMenuPanel.SetActive(_currentState == LobbyState.MainMenu || _currentState == LobbyState.Connecting);
            if (settingsPanel != null) settingsPanel.SetActive(_currentState == LobbyState.Settings);
            if (deckEditorPanel != null) deckEditorPanel.SetActive(_currentState == LobbyState.DeckEditor);
            if (inRoomPanel != null) inRoomPanel.SetActive(_currentState == LobbyState.InRoom);

            if (_currentState == LobbyState.DeckEditor)
            {
                EnsureLobbyDeckBuilderWired();
                if (lobbyDeckBuilder != null)
                {
                    lobbyDeckBuilder.ConfigureForLobby(() => SetState(_returnStateAfterSubMenu));
                    lobbyDeckBuilder.SyncFromSelectedDeckHolder();
                }
            }

            RefreshUI();
            TryConsumePendingLobbyPopup();
        }

        private void SetupAllButtonListeners()
        {
            // Title Screen
            if (titlePlayButton != null) titlePlayButton.onClick.AddListener(() => SetState(LobbyState.MainMenu));
            if (titleDeckButton != null) titleDeckButton.onClick.AddListener(() => { _returnStateAfterSubMenu = LobbyState.TitleScreen; SetState(LobbyState.DeckEditor); });
            if (titleShopButton != null) titleShopButton.onClick.AddListener(OpenDeckShop);
            if (titleSettingsButton != null) titleSettingsButton.onClick.AddListener(() => { _returnStateAfterSubMenu = LobbyState.TitleScreen; SetState(LobbyState.Settings); });
            if (titleQuitButton != null) titleQuitButton.onClick.AddListener(QuitGame);
            if (titleSoloHostButton != null) titleSoloHostButton.onClick.AddListener(HostGame);

            if (titleQuickLeaderButtons != null)
            {
                for (int i = 0; i < titleQuickLeaderButtons.Length; i++)
                {
                    int idx = i;
                    if (titleQuickLeaderButtons[i] != null)
                        titleQuickLeaderButtons[i].onClick.AddListener(() => { LoadPrebuiltDeckForLeader(idx, saveImmediately: true); RefreshUI(); });
                }
            }

            // Main Menu (Lobby Browser)
            if (browserBackButton != null) browserBackButton.onClick.AddListener(() => SetState(LobbyState.TitleScreen));
            if (browserCreateRoomButton != null) browserCreateRoomButton.onClick.AddListener(HostGame);
            if (browserRefreshLanButton != null) browserRefreshLanButton.onClick.AddListener(() => { StopRoomDiscovery(); StartRoomDiscovery(); });
            if (directAutoLocalButton != null) directAutoLocalButton.onClick.AddListener(OnAutoLocalClicked);
            if (directPasteButton != null) directPasteButton.onClick.AddListener(OnPasteClicked);
            if (directJoinButton != null) directJoinButton.onClick.AddListener(OnDirectJoinClicked);
            if (browserDeckLeaderButton != null) browserDeckLeaderButton.onClick.AddListener(() => { _returnStateAfterSubMenu = LobbyState.MainMenu; SetState(LobbyState.DeckEditor); });
            if (browserSoloHostButton != null) browserSoloHostButton.onClick.AddListener(HostGame);

            if (directIpInput != null) directIpInput.onValueChanged.AddListener(v => targetIp = v);
            if (directPortInput != null) directPortInput.onValueChanged.AddListener(v => { _portInput = v; ushort.TryParse(v, out targetPort); });

            if (roomRowJoinButtons != null)
            {
                for (int i = 0; i < roomRowJoinButtons.Length; i++)
                {
                    int rowIdx = i;
                    if (roomRowJoinButtons[i] != null)
                    {
                        roomRowJoinButtons[i].onClick.AddListener(() => OnRoomRowJoinClicked(rowIdx));
                    }
                }
            }

            // Settings
            if (settingsPlayerNameInput != null) settingsPlayerNameInput.onValueChanged.AddListener(v => _playerName = v);
            if (settingsVolumeSlider != null) settingsVolumeSlider.onValueChanged.AddListener(OnVolumeSliderChanged);
            if (settingsFullscreenToggle != null) settingsFullscreenToggle.onValueChanged.AddListener(OnFullscreenToggleChanged);
            if (settingsFps60Button != null) settingsFps60Button.onClick.AddListener(() => SetFps(60));
            if (settingsFps120Button != null) settingsFps120Button.onClick.AddListener(() => SetFps(120));
            if (settingsFpsUnlimitedButton != null) settingsFpsUnlimitedButton.onClick.AddListener(() => SetFps(-1));
            if (settingsCancelButton != null) settingsCancelButton.onClick.AddListener(() => { LoadUserSettings(); SetState(_returnStateAfterSubMenu); });
            if (settingsSaveButton != null) settingsSaveButton.onClick.AddListener(() => { SaveUserSettings(); SetState(_returnStateAfterSubMenu); });

            // Deck Editor
            if (deckEditorBackButton != null) deckEditorBackButton.onClick.AddListener(() => SetState(_returnStateAfterSubMenu));
            if (deckEditorLeaderTabs != null)
            {
                for (int i = 0; i < deckEditorLeaderTabs.Length; i++)
                {
                    int idx = i;
                    if (deckEditorLeaderTabs[i] != null)
                        deckEditorLeaderTabs[i].onClick.AddListener(() => { LoadPrebuiltDeckForLeader(idx, saveImmediately: true); RefreshUI(); });
                }
            }
            if (deckEditorLoadPresetButton != null) deckEditorLoadPresetButton.onClick.AddListener(() => { LoadPrebuiltDeckForLeader(_selectedLeaderIndex, saveImmediately: false); RefreshUI(); });
            if (deckEditorSaveButton != null) deckEditorSaveButton.onClick.AddListener(() => { SaveCurrentDeckFromEditor(); SetState(_returnStateAfterSubMenu); });
            if (deckEditorClearButton != null) deckEditorClearButton.onClick.AddListener(() => { _editingCards.Clear(); RefreshUI(); });

            if (libraryRowAddButtons != null)
            {
                for (int i = 0; i < libraryRowAddButtons.Length; i++)
                {
                    int libIdx = i;
                    if (libraryRowAddButtons[i] != null)
                    {
                        libraryRowAddButtons[i].onClick.AddListener(() => OnLibraryAddClicked(libIdx));
                    }
                }
            }

            if (deckRowRemoveButtons != null)
            {
                for (int i = 0; i < deckRowRemoveButtons.Length; i++)
                {
                    int deckIdx = i;
                    if (deckRowRemoveButtons[i] != null)
                    {
                        deckRowRemoveButtons[i].onClick.AddListener(() => OnDeckRemoveClicked(deckIdx));
                    }
                }
            }

            // In Room
            if (roomCopyIpButton != null) roomCopyIpButton.onClick.AddListener(OnCopyIpClicked);
            if (roomWaveCombatButton != null) roomWaveCombatButton.onClick.AddListener(() => { combatSceneName = "WaveCombat_Viet"; SelectedDeckHolder.TargetCombatScene = combatSceneName; RefreshUI(); });
            if (roomBossRaidButton != null) roomBossRaidButton.onClick.AddListener(() => { combatSceneName = "BossWithBT_Viet"; SelectedDeckHolder.TargetCombatScene = combatSceneName; RefreshUI(); });
            if (roomQuickLeaderButtons != null)
            {
                for (int i = 0; i < roomQuickLeaderButtons.Length; i++)
                {
                    int idx = i;
                    if (roomQuickLeaderButtons[i] != null)
                        roomQuickLeaderButtons[i].onClick.AddListener(() => { LoadPrebuiltDeckForLeader(idx, saveImmediately: true); SyncLocalLeaderSelectionToRoom(isReady: true); RefreshUI(); });
                }
            }
            if (roomCustomizeDeckButton != null) roomCustomizeDeckButton.onClick.AddListener(() => { _returnStateAfterSubMenu = LobbyState.InRoom; SetState(LobbyState.DeckEditor); });
            if (roomLeaveButton != null) roomLeaveButton.onClick.AddListener(LeaveRoom);
            if (roomStartBattleButton != null) roomStartBattleButton.onClick.AddListener(StartGameFromRoom);
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnAutoLocalClicked()
        {
            ushort detected = NetworkConnectionManager.GetLastActiveHostPort(25303);
            targetPort = detected;
            _portInput = detected.ToString();
            targetIp = "127.0.0.1";
            _statusMessage = $"<color=#55ff55>Đã điền cổng Host nội bộ: {detected}</color>";
            if (directIpInput != null) directIpInput.text = targetIp;
            if (directPortInput != null) directPortInput.text = _portInput;
            RefreshUI();
            TryConsumePendingLobbyPopup();
        }

        private void OnPasteClicked()
        {
            if (!string.IsNullOrWhiteSpace(GUIUtility.systemCopyBuffer))
            {
                targetIp = GUIUtility.systemCopyBuffer.Trim();
                if (directIpInput != null) directIpInput.text = targetIp;
            }
        }

        private void OnDirectJoinClicked()
        {
            if (_currentState == LobbyState.Connecting)
            {
                LeaveRoom();
            }
            else
            {
                ConnectToServer();
            }
        }

        private void OnRoomRowJoinClicked(int rowIndex)
        {
            if (rowIndex >= 0 && rowIndex < _roomDisplayBuffer.Count)
            {
                JoinDiscoveredRoom(_roomDisplayBuffer[rowIndex]);
            }
        }

        private void OnVolumeSliderChanged(float val)
        {
            _masterVolume = Mathf.Clamp01(val);
            Game.Core.Settings.GameSettingsManager.ApplyVolume(_masterVolume);
            if (settingsVolumeLabel != null) settingsVolumeLabel.text = $"<b>Âm lượng tổng ({Mathf.RoundToInt(_masterVolume * 100)}%):</b>";
        }

        private void OnFullscreenToggleChanged(bool val)
        {
            _isFullscreen = val;
            Game.Core.Settings.GameSettingsManager.ApplyDisplayMode(_isFullscreen);
        }

        private void SetFps(int fps)
        {
            _targetFps = fps <= 0 ? -1 : fps;
            Game.Core.Settings.GameSettingsManager.ApplyTargetFps(_targetFps);
            RefreshSettingsFpsHighlights();
        }

        private void RefreshSettingsFpsHighlights()
        {
            ApplyFpsButtonStyle(settingsFps60Bg, _targetFps == 60);
            ApplyFpsButtonStyle(settingsFps120Bg, _targetFps == 120);
            ApplyFpsButtonStyle(settingsFpsUnlimitedBg, _targetFps <= 0);
        }

        private static void ApplyFpsButtonStyle(Image bg, bool active)
        {
            if (bg == null) return;
            bg.color = active ? new Color(0.12f, 0.36f, 0.22f, 1f) : new Color(0.14f, 0.17f, 0.24f, 1f);
            Transform border = bg.transform.Find("BorderOverlay");
            if (border != null && border.TryGetComponent<Image>(out var borderImg))
            {
                borderImg.color = active ? new Color(0.83f, 0.69f, 0.22f, 0.85f) : new Color(0.27f, 0.31f, 0.42f, 0.55f);
            }
        }

        private void OnLibraryAddClicked(int index)
        {
            var db = SelectedDeckHolder.GetDatabase();
            if (db != null && db.AllCards != null && index >= 0 && index < db.AllCards.Count)
            {
                if (_editingCards.Count < SelectedDeckHolder.RequiredDeckSize)
                {
                    var card = db.AllCards[index];
                    _editingCards.Add(card);
                    _previewCard = card;
                    RefreshUI();
                }
            }
        }

        private void OnDeckRemoveClicked(int index)
        {
            if (index >= 0 && index < _editingCards.Count)
            {
                _editingCards.RemoveAt(index);
                RefreshUI();
            }
        }

        private void OnCopyIpClicked()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager != null && manager.IsHost;
            string localIp = NetworkConnectionManager.GetLocalIpAddress();
            string endpointStr = isHost ? $"{localIp}:{targetPort}" : $"{targetIp}:{targetPort}";
            GUIUtility.systemCopyBuffer = endpointStr;
            _statusMessage = $"<color=#55ff55>Đã sao chép {endpointStr} vào bộ nhớ tạm!</color>";
            RefreshUI();
            TryConsumePendingLobbyPopup();
        }

        private void LoadUserSettings()
        {
            _playerName = Game.Core.Settings.GameSettingsManager.GetPlayerName(_isClone);
            _masterVolume = Game.Core.Settings.GameSettingsManager.GetMasterVolume();
            _isFullscreen = Game.Core.Settings.GameSettingsManager.GetFullscreen();
            _targetFps = Game.Core.Settings.GameSettingsManager.GetTargetFps();
            _selectedLeaderIndex = Mathf.Clamp(PlayerPrefs.GetInt(LeaderIdxPrefsKey, 0), 0, 3);
            if (!SelectedDeckHolder.IsLeaderUnlocked(_selectedLeaderIndex))
            {
                _selectedLeaderIndex = 0;
            }

            Game.Core.Settings.GameSettingsManager.ApplyVolume(_masterVolume);
            Game.Core.Settings.GameSettingsManager.ApplyTargetFps(_targetFps);
            if (PlayerPrefs.HasKey(Game.Core.Settings.GameSettingsManager.FullscreenPrefsKey) && Screen.fullScreen != _isFullscreen)
            {
                Game.Core.Settings.GameSettingsManager.ApplyDisplayMode(_isFullscreen);
            }

            if (settingsPlayerNameInput != null) settingsPlayerNameInput.SetTextWithoutNotify(_playerName);
            if (settingsVolumeSlider != null) settingsVolumeSlider.SetValueWithoutNotify(_masterVolume);
            if (settingsVolumeLabel != null) settingsVolumeLabel.text = $"<b>Âm lượng tổng ({Mathf.RoundToInt(_masterVolume * 100)}%):</b>";
            if (settingsFullscreenToggle != null) settingsFullscreenToggle.SetIsOnWithoutNotify(_isFullscreen);
            RefreshSettingsFpsHighlights();
        }

        private void SaveUserSettings()
        {
            string fallback = _isClone ? "Overlord_Clone" : Game.Core.Settings.GameSettingsManager.DefaultPlayerName;
            _playerName = string.IsNullOrWhiteSpace(_playerName) ? fallback : _playerName.Trim();

            Game.Core.Settings.GameSettingsManager.SaveAndApply(_playerName, _masterVolume, _isFullscreen, _targetFps, _isClone);
            PlayerPrefs.SetInt(LeaderIdxPrefsKey, _selectedLeaderIndex);
            PlayerPrefs.Save();

            if (NetworkConnectionManager.Instance != null)
            {
                NetworkConnectionManager.Instance.RoomName = $"Phòng của {_playerName}";
                if (NetworkConnectionManager.Instance.IsConnected)
                {
                    SyncLocalLeaderSelectionToRoom(isReady: true);
                }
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
            if (!SelectedDeckHolder.IsLeaderUnlocked(leaderIndex)) return;

            _selectedLeaderIndex = Mathf.Clamp(leaderIndex, 0, 3);
            var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(_selectedLeaderIndex);
            _editingCards.Clear();

            LeaderCardSO leader = prebuilt != null ? prebuilt.LeaderCard : null;
            if (prebuilt != null && prebuilt.Cards != null && prebuilt.Cards.Count > 0)
            {
                _editingCards.AddRange(prebuilt.Cards);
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
            _statusMessage = $"<color=#55ff55>Đã lưu Thủ lĩnh {SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex)} & Bộ bài ({_editingCards.Count}/20 lá)!</color>";
        }

        private void SyncLocalLeaderSelectionToRoom(bool isReady)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager == null) return;

            ulong myId = manager.LocalClientId;
            string leaderName = SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex);
            var cardIds = new List<string>();
            if (_editingCards != null)
            {
                for (int i = 0; i < _editingCards.Count; i++)
                {
                    if (_editingCards[i] != null)
                    {
                        cardIds.Add(!string.IsNullOrEmpty(_editingCards[i].CardId) ? _editingCards[i].CardId : _editingCards[i].CardName);
                    }
                }
            }

            string[] idArray = cardIds.ToArray();
            manager.SetPlayerSelection(myId, _selectedLeaderIndex, leaderName, isReady, _playerName, idArray);

            var dispatcher = NetworkActionDispatcher.Instance;
            if (dispatcher != null && (manager.IsHost || dispatcher.IsReady))
            {
                dispatcher.SubmitDeckSelection(myId, _selectedLeaderIndex, isReady, _playerName, idArray);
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
            RefreshLobbyBrowserUI();
        }

        private void HandleRoomRemoved(string roomId)
        {
            if (!string.IsNullOrEmpty(roomId)) _discoveredRooms.Remove(roomId);
            RefreshLobbyBrowserUI();
        }

        private void JoinDiscoveredRoom(RoomAdvertisementDto room)
        {
            if (room == null || !room.IsJoinable) return;
            targetIp = room.HostAddress;
            targetPort = room.GameplayPort;
            _portInput = targetPort.ToString();
            if (directIpInput != null) directIpInput.text = targetIp;
            if (directPortInput != null) directPortInput.text = _portInput;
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
                _connectionTimeoutAt = 0f;
                _statusMessage = "<color=#55ff55>Đã kết nối vào phòng thành công!</color>";
                StopRoomDiscovery();
                SetState(LobbyState.InRoom);
                if (NetworkConnectionManager.Instance != null)
                {
                    NetworkConnectionManager.Instance.IsLocalPlayerInRoom = true;
                }
                NetworkActionDispatcher.Instance?.SubmitRoomPresence(true);
            }
            RefreshRoomMembers();
            SyncLocalLeaderSelectionToRoom(isReady: true);
            RefreshUI();
            TryConsumePendingLobbyPopup();
        }

        private void HandlePlayerDisconnected(ulong clientId)
        {
            RefreshRoomMembers();
            RefreshUI();
            TryConsumePendingLobbyPopup();
        }

        private void HandleDisconnectedFromServer()
        {
            bool wasInRoom = _currentState == LobbyState.InRoom;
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
            SetState(LobbyState.MainMenu);

            if (!TryConsumePendingLobbyPopup() && !_isVoluntaryLeave && wasInRoom)
            {
                ShowTransientNoticeDialog("MẤT KẾT NỐI", "Mất kết nối tới chủ phòng.\nĐã quay về danh sách phòng.", 3f);
            }
        }

        private bool TryConsumePendingLobbyPopup()
        {
            if (string.IsNullOrEmpty(LobbyLaunchConfig.PendingPopupTitle) && string.IsNullOrEmpty(LobbyLaunchConfig.PendingPopupMessage))
            {
                return false;
            }

            string title = LobbyLaunchConfig.PendingPopupTitle;
            string message = LobbyLaunchConfig.PendingPopupMessage;
            float duration = LobbyLaunchConfig.PendingPopupDuration;
            LobbyLaunchConfig.ClearPendingPopup();

            ShowTransientNoticeDialog(title, message, duration);
            return true;
        }

        public void ShowTransientNoticeDialog(string title, string message, float duration = 3f)
        {
            Canvas targetCanvas = canvas != null ? canvas : FindFirstObjectByType<Canvas>();
            if (targetCanvas == null) return;

            if (_noticeDialogGO == null)
            {
                _noticeDialogGO = new GameObject("LobbyNoticeDialog", typeof(RectTransform));
                _noticeDialogGO.transform.SetParent(targetCanvas.transform, false);
                var rootRt = _noticeDialogGO.GetComponent<RectTransform>();
                rootRt.anchorMin = Vector2.zero;
                rootRt.anchorMax = Vector2.one;
                rootRt.offsetMin = Vector2.zero;
                rootRt.offsetMax = Vector2.zero;

                var scrimImg = _noticeDialogGO.AddComponent<Image>();
                scrimImg.color = new Color(0.03f, 0.04f, 0.07f, 0.72f);

                var cardGO = new GameObject("NoticeCard", typeof(RectTransform));
                cardGO.transform.SetParent(_noticeDialogGO.transform, false);
                var cardRt = cardGO.GetComponent<RectTransform>();
                cardRt.anchorMin = new Vector2(0.5f, 0.5f);
                cardRt.anchorMax = new Vector2(0.5f, 0.5f);
                cardRt.pivot = new Vector2(0.5f, 0.5f);
                cardRt.sizeDelta = new Vector2(560f, 220f);

                var borderImg = cardGO.AddComponent<Image>();
                borderImg.color = new Color(0.85f, 0.28f, 0.28f, 0.95f);

                var innerGO = new GameObject("NoticeInner", typeof(RectTransform));
                innerGO.transform.SetParent(cardGO.transform, false);
                var innerRt = innerGO.GetComponent<RectTransform>();
                innerRt.anchorMin = Vector2.zero;
                innerRt.anchorMax = Vector2.one;
                innerRt.offsetMin = new Vector2(3f, 3f);
                innerRt.offsetMax = new Vector2(-3f, -3f);

                var innerImg = innerGO.AddComponent<Image>();
                innerImg.color = new Color(0.09f, 0.10f, 0.15f, 0.98f);

                var titleGO = new GameObject("Title", typeof(RectTransform));
                titleGO.transform.SetParent(innerGO.transform, false);
                var titleRt = titleGO.GetComponent<RectTransform>();
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0.5f, 1f);
                titleRt.anchoredPosition = new Vector2(0f, -22f);
                titleRt.sizeDelta = new Vector2(-40f, 44f);

                _noticeTitleText = titleGO.AddComponent<TextMeshProUGUI>();
                _noticeTitleText.fontSize = 30;
                _noticeTitleText.fontStyle = FontStyles.Bold;
                _noticeTitleText.alignment = TextAlignmentOptions.Center;
                _noticeTitleText.color = new Color(1f, 0.42f, 0.42f, 1f);

                var bodyGO = new GameObject("Body", typeof(RectTransform));
                bodyGO.transform.SetParent(innerGO.transform, false);
                var bodyRt = bodyGO.GetComponent<RectTransform>();
                bodyRt.anchorMin = new Vector2(0f, 0f);
                bodyRt.anchorMax = new Vector2(1f, 1f);
                bodyRt.offsetMin = new Vector2(28f, 24f);
                bodyRt.offsetMax = new Vector2(-28f, -76f);

                _noticeBodyText = bodyGO.AddComponent<TextMeshProUGUI>();
                _noticeBodyText.fontSize = 20;
                _noticeBodyText.alignment = TextAlignmentOptions.Center;
                _noticeBodyText.textWrappingMode = TextWrappingModes.Normal;
                _noticeBodyText.color = new Color(0.92f, 0.93f, 0.96f, 1f);
            }

            if (_noticeTitleText != null) _noticeTitleText.text = string.IsNullOrEmpty(title) ? "THÔNG BÁO" : title;
            if (_noticeBodyText != null) _noticeBodyText.text = message ?? string.Empty;

            _noticeDialogGO.transform.SetAsLastSibling();
            _noticeDialogGO.SetActive(true);

            if (_noticeDialogCoroutine != null)
            {
                StopCoroutine(_noticeDialogCoroutine);
                _noticeDialogCoroutine = null;
            }
            if (isActiveAndEnabled)
            {
                _noticeDialogCoroutine = StartCoroutine(HideNoticeDialogAfterDelay(duration > 0f ? duration : 3f));
            }
        }

        private System.Collections.IEnumerator HideNoticeDialogAfterDelay(float duration)
        {
            yield return new WaitForSecondsRealtime(duration);
            if (_noticeDialogGO != null)
            {
                _noticeDialogGO.SetActive(false);
            }
            _noticeDialogCoroutine = null;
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
                    RefreshActiveHostUI();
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
                    _statusMessage = "<color=#ff5555>Quá thời gian kết nối (Timeout). Vui lòng kiểm tra lại địa chỉ phòng.</color>";
                    StartRoomDiscovery();
                    SetState(LobbyState.MainMenu);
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
                    RefreshInRoomUI();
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
            RefreshInRoomUI();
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

        public void OpenDeckShop()
        {
            SelectedDeckHolder.SaveToPrefs();
            SceneManager.LoadScene(deckShopSceneName);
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
                RefreshUI();
                return;
            }

            manager.RoomName = $"Phòng của {_playerName}";
            _statusMessage = $"<color=#55ff55>Đang khởi tạo Host tại cổng {targetPort}...</color>";
            Debug.Log($"[LobbyNetworkController] Starting Host on port {targetPort}...");

            SaveCurrentDeckFromEditor();
            manager.StartHost(port: targetPort);
            targetPort = manager.ServerPort;
            _portInput = targetPort.ToString();

            if (manager.IsHost)
            {
                _connectionTimeoutAt = 0f;
                StopRoomDiscovery();
                RefreshRoomMembers();
                SyncLocalLeaderSelectionToRoom(isReady: true);
                SetState(LobbyState.InRoom);
                if (NetworkConnectionManager.Instance != null)
                {
                    NetworkConnectionManager.Instance.IsLocalPlayerInRoom = true;
                }
                NetworkActionDispatcher.Instance?.SubmitRoomPresence(true);
            }
            else
            {
                _statusMessage = "<color=#ff4444>Không thể khởi tạo Host!</color>";
                RefreshUI();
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
                RefreshUI();
                return;
            }

            targetIp = resolvedIp;
            _connectionTimeoutAt = Time.unscaledTime + ConnectionTimeoutSeconds;
            _statusMessage = $"<color=#33ccff>Đang kết nối tới {resolvedIp}:{targetPort}...</color>";
            StopRoomDiscovery();
            Debug.Log($"[LobbyNetworkController] Connecting as Client to {resolvedIp}:{targetPort}...");

            SetState(LobbyState.Connecting);
            manager.StartClient(resolvedIp, targetPort);
        }

        public void LeaveRoom()
        {
            _isVoluntaryLeave = true;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                manager.Disconnect();
            }
            _isVoluntaryLeave = false;

            _connectionTimeoutAt = 0f;
            _roomMembers.Clear();
            _statusMessage = "<color=#cccccc>Đã rời phòng. Sẵn sàng tạo phòng hoặc kết nối lại.</color>";
            StartRoomDiscovery();
            SetState(LobbyState.MainMenu);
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

        // =========================================================================
        // uGUI Refresh Functions
        // =========================================================================
        private void EnsureLobbyDeckBuilderWired()
        {
            if (lobbyDeckBuilder == null && deckEditorPanel != null)
            {
                lobbyDeckBuilder = deckEditorPanel.GetComponentInChildren<DeckBuilderController>(true);
            }

            if (lobbyDeckBuilder != null)
            {
                lobbyDeckBuilder.OnDeckSaved -= HandleLobbyDeckBuilderSaved;
                lobbyDeckBuilder.OnDeckSaved += HandleLobbyDeckBuilderSaved;
            }
        }

        private void HandleLobbyDeckBuilderSaved()
        {
            _editingCards.Clear();
            if (SelectedDeckHolder.SelectedCards != null)
            {
                _editingCards.AddRange(SelectedDeckHolder.SelectedCards);
            }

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

            PlayerPrefs.SetInt(LeaderIdxPrefsKey, _selectedLeaderIndex);
            PlayerPrefs.Save();

            SyncLocalLeaderSelectionToRoom(isReady: true);
            _statusMessage = $"<color=#55ff55>Đã lưu Thủ lĩnh {SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex)} & Bộ bài ({_editingCards.Count}/{SelectedDeckHolder.RequiredDeckSize} lá)!</color>";
            SetState(_returnStateAfterSubMenu);
        }

        public void RefreshUI()
        {
            RefreshTitleScreenUI();
            RefreshLobbyBrowserUI();
            if (lobbyDeckBuilder == null)
            {
                RefreshDeckEditorUI();
            }
            RefreshInRoomUI();
        }

        private void RefreshTitleScreenUI()
        {
            string leaderName = SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex);
            int reqSize = SelectedDeckHolder.RequiredDeckSize;
            if (titleDeckButtonText != null)
            {
                titleDeckButtonText.text = $"BỘ BÀI & THỦ LĨNH ({leaderName} • <mspace=0.52em>{_editingCards.Count}/{reqSize}</mspace>)";
            }
            if (titleStatusText != null)
            {
                bool showStatus = !string.IsNullOrEmpty(_statusMessage) && (_isClone || _statusMessage.Contains("#ff"));
                titleStatusText.gameObject.SetActive(showStatus);
                titleStatusText.text = _statusMessage;
            }

            if (profilePlayerNameText != null) profilePlayerNameText.text = $"<b>Tên người chơi:</b> <size=+3><b><color=#ffffff>{_playerName}</color></b></size>";
            if (profileCoinsText != null) profileCoinsText.text = $"<b>Số dư Coin:</b> <color=#ffcc00><b><mspace=0.52em>{PlayerInventoryManager.Coins:N0}</mspace> Coin</b></color>";
            if (profileLeaderText != null)
            {
                Color lCol = SelectedDeckHolder.GetLeaderColor(_selectedLeaderIndex);
                string hex = ColorUtility.ToHtmlStringRGB(lCol);
                profileLeaderText.text = $"<b>Thủ lĩnh:</b> <color=#{hex}><b>{leaderName}</b></color>";
            }
            if (profileDeckStatusText != null)
            {
                bool valid = _editingCards.Count == reqSize;
                string st = valid ? $"<color=#55ff55><b><mspace=0.52em>{_editingCards.Count}/{reqSize}</mspace> Lá (Hợp lệ)</b></color>" : $"<color=#ff5555><b><mspace=0.52em>{_editingCards.Count}/{reqSize}</mspace> Lá (Chưa đủ!)</b></color>";
                profileDeckStatusText.text = $"<b>Bộ bài:</b> {st}";
            }
            if (profileIpText != null)
            {
                profileIpText.gameObject.SetActive(false);
            }
            if (profileLanRoomsText != null)
            {
                profileLanRoomsText.gameObject.SetActive(false);
            }

            if (titleQuickLeaderBgs != null)
            {
                for (int i = 0; i < titleQuickLeaderBgs.Length; i++)
                {
                    bool isUnlocked = SelectedDeckHolder.IsLeaderUnlocked(i);
                    bool isSel = (_selectedLeaderIndex == i);
                    if (titleQuickLeaderBgs[i] != null)
                    {
                        titleQuickLeaderBgs[i].color = isSel ? SelectedDeckHolder.GetLeaderColor(i) : (isUnlocked ? new Color(0.20f, 0.24f, 0.34f, 1f) : new Color(0.14f, 0.15f, 0.19f, 0.6f));
                    }
                    if (titleQuickLeaderButtons != null && i < titleQuickLeaderButtons.Length && titleQuickLeaderButtons[i] != null)
                    {
                        titleQuickLeaderButtons[i].interactable = isUnlocked;
                        Transform ic = titleQuickLeaderButtons[i].transform.Find("Icon");
                        if (ic != null) ic.gameObject.SetActive(isSel);
                    }
                }
            }
        }

        private void RefreshLobbyBrowserUI()
        {
            if (browserStatusText != null) browserStatusText.text = _statusMessage;

            RefreshActiveHostUI();

            _roomDisplayBuffer.Clear();
            _roomDisplayBuffer.AddRange(_discoveredRooms.Values);
            _roomDisplayBuffer.Sort((left, right) =>
            {
                int stateCompare = string.Compare(left.State, right.State, StringComparison.OrdinalIgnoreCase);
                if (stateCompare != 0) return stateCompare;
                return string.Compare(left.RoomName, right.RoomName, StringComparison.OrdinalIgnoreCase);
            });

            if (emptyRoomsHintText != null)
            {
                emptyRoomsHintText.gameObject.SetActive(_roomDisplayBuffer.Count == 0);
            }

            if (roomRowObjects != null)
            {
                for (int i = 0; i < roomRowObjects.Length; i++)
                {
                    if (roomRowObjects[i] == null) continue;

                    if (i < _roomDisplayBuffer.Count)
                    {
                        roomRowObjects[i].SetActive(true);
                        var room = _roomDisplayBuffer[i];
                        if (roomRowNameTexts != null && i < roomRowNameTexts.Length && roomRowNameTexts[i] != null)
                        {
                            roomRowNameTexts[i].text = $"<b>{room.RoomName}</b> <color=#55ff55>({room.PlayerCount}/{room.MaxPlayers})</color>";
                        }
                        if (roomRowEndpointTexts != null && i < roomRowEndpointTexts.Length && roomRowEndpointTexts[i] != null)
                        {
                            roomRowEndpointTexts[i].text = $"<color=#aaaaaa>{room.HostAddress}:{room.GameplayPort} • {room.State}</color>";
                        }
                        if (roomRowJoinButtons != null && i < roomRowJoinButtons.Length && roomRowJoinButtons[i] != null)
                        {
                            roomRowJoinButtons[i].interactable = room.IsJoinable;
                        }
                        if (roomRowJoinButtonTexts != null && i < roomRowJoinButtonTexts.Length && roomRowJoinButtonTexts[i] != null)
                        {
                            roomRowJoinButtonTexts[i].text = room.IsJoinable ? "VÀO PHÒNG" : "Đang Chơi";
                        }
                    }
                    else
                    {
                        roomRowObjects[i].SetActive(false);
                    }
                }
            }

            bool isConnecting = (_currentState == LobbyState.Connecting);
            if (directJoinButtonText != null)
            {
                directJoinButtonText.text = isConnecting ? "ĐANG KẾT NỐI... (HỦY)" : "KẾT NỐI VÀO PHÒNG NÀY";
            }
            if (directJoinButtonBg != null)
            {
                directJoinButtonBg.color = isConnecting ? new Color(0.95f, 0.55f, 0.2f, 1f) : new Color(0.2f, 0.65f, 1.0f, 1f);
            }
        }

        private void RefreshActiveHostUI()
        {
            if (detectedHostText != null)
            {
                detectedHostText.gameObject.SetActive(_activeHostDetected);
                if (_activeHostDetected)
                {
                    detectedHostText.text = $"<color=#55ff55>Phát hiện Host đang mở tại cổng: <b>{_detectedHostPort}</b></color>";
                }
            }
        }

        private void RefreshDeckEditorUI()
        {
            if (deckEditorLeaderTabBgs != null)
            {
                for (int i = 0; i < deckEditorLeaderTabBgs.Length; i++)
                {
                    bool isUnlocked = SelectedDeckHolder.IsLeaderUnlocked(i);
                    if (deckEditorLeaderTabBgs[i] != null)
                    {
                        bool active = (_selectedLeaderIndex == i);
                        deckEditorLeaderTabBgs[i].color = active ? SelectedDeckHolder.GetLeaderColor(i) : (isUnlocked ? new Color(0.3f, 0.35f, 0.45f, 1f) : new Color(0.18f, 0.18f, 0.2f, 0.6f));
                    }
                    if (deckEditorLeaderTabs != null && i < deckEditorLeaderTabs.Length && deckEditorLeaderTabs[i] != null)
                    {
                        deckEditorLeaderTabs[i].interactable = isUnlocked;
                    }
                }
            }

            bool canSave = _editingCards.Count == SelectedDeckHolder.RequiredDeckSize;
            if (deckEditorSaveButtonText != null)
            {
                int req = SelectedDeckHolder.RequiredDeckSize;
                deckEditorSaveButtonText.text = canSave ? $"Lưu Bộ Bài ({req}/{req})" : $"Tự Bù & Lưu ({_editingCards.Count}/{req})";
            }

            var db = SelectedDeckHolder.GetDatabase();
            var allCards = db != null ? db.AllCards : null;
            int totalLib = allCards != null ? allCards.Count : 0;
            if (deckEditorLibTitleText != null) deckEditorLibTitleText.text = $"<color=#33ccff><b>1. KHO THẺ BÀI ({totalLib} Lá)</b></color>";

            if (libraryRowObjects != null && allCards != null)
            {
                for (int i = 0; i < libraryRowObjects.Length; i++)
                {
                    if (libraryRowObjects[i] == null) continue;
                    if (i < allCards.Count)
                    {
                        libraryRowObjects[i].SetActive(true);
                        var card = allCards[i];
                        if (libraryRowNameTexts != null && i < libraryRowNameTexts.Length && libraryRowNameTexts[i] != null)
                        {
                            libraryRowNameTexts[i].text = $"{card.CardName} <color=#aaaaaa>({card.InitialCooldown:0.#}s)</color>";
                        }
                        if (libraryRowAddButtons != null && i < libraryRowAddButtons.Length && libraryRowAddButtons[i] != null)
                        {
                            libraryRowAddButtons[i].interactable = _editingCards.Count < SelectedDeckHolder.RequiredDeckSize;
                        }
                    }
                    else
                    {
                        libraryRowObjects[i].SetActive(false);
                    }
                }
            }

            string countColor = _editingCards.Count == SelectedDeckHolder.RequiredDeckSize ? "#55ff55" : "#ffcc00";
            if (deckEditorCurrentTitleText != null)
            {
                deckEditorCurrentTitleText.text = $"<b>2. BỘ BÀI: <color={countColor}>{_editingCards.Count} / {SelectedDeckHolder.RequiredDeckSize}</color></b>";
            }

            if (deckRowObjects != null)
            {
                for (int i = 0; i < deckRowObjects.Length; i++)
                {
                    if (deckRowObjects[i] == null) continue;
                    if (i < _editingCards.Count)
                    {
                        deckRowObjects[i].SetActive(true);
                        var card = _editingCards[i];
                        if (deckRowNameTexts != null && i < deckRowNameTexts.Length && deckRowNameTexts[i] != null && card != null)
                        {
                            deckRowNameTexts[i].text = $"{i + 1}. {card.CardName} <color=#aaaaaa>[{card.Type}]</color>";
                        }
                    }
                    else
                    {
                        deckRowObjects[i].SetActive(false);
                    }
                }
            }

            // Leader details
            var prebuilt = SelectedDeckHolder.GetPrebuiltDeck(_selectedLeaderIndex);
            var leader = prebuilt != null ? prebuilt.LeaderCard : null;
            Color lColor = SelectedDeckHolder.GetLeaderColor(_selectedLeaderIndex);
            string lHex = ColorUtility.ToHtmlStringRGB(lColor);

            if (deckEditorLeaderDetailText != null)
            {
                string lore = (leader != null && !string.IsNullOrEmpty(leader.CharacterLore)) ? $"\n<i>{leader.CharacterLore}</i>" : "";
                string hpCd = leader != null ? $"Máu: +{leader.BaseBonusHp} HP  |  Hồi chiêu: x{leader.CooldownRecoveryRate:0.0#}" : "";
                deckEditorLeaderDetailText.text = $"<b>Thủ lĩnh:</b> <color=#{lHex}><b>{SelectedDeckHolder.GetLeaderName(_selectedLeaderIndex)}</b></color>\n{hpCd}{lore}";
            }

            if (deckEditorCardDetailText != null)
            {
                if (_previewCard != null)
                {
                    deckEditorCardDetailText.text = $"<size=16><b><color=#33ccff>{_previewCard.CardName}</color></b></size>\n" +
                        $"• <b>Phân loại:</b> {_previewCard.Type}  |  <b>Hệ:</b> {_previewCard.Element}\n" +
                        $"• <b>Độ hiếm:</b> {_previewCard.Rarity}\n" +
                        $"• <b>Hồi chiêu:</b> <color=#ffcc00>{_previewCard.InitialCooldown:0.0}s</color>  |  <b>Tầm:</b> {_previewCard.CastRange:0.#}m\n\n" +
                        $"<b>Mô tả:</b> {_previewCard.Description}";
                }
                else
                {
                    deckEditorCardDetailText.text = "<i>Bấm vào một lá bài bất kỳ ở danh sách để xem chi tiết.</i>";
                }
            }
        }

        private void RefreshInRoomUI()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager != null && manager.IsHost;
            ulong myClientId = manager != null ? manager.LocalClientId : 0;

            RefreshRoomMembers();
            int currentCount = Mathf.Clamp(_roomMembers.Count > 0 ? _roomMembers.Count : (isHost ? 1 : 2), 1, 4);

            if (roomTitleText != null) roomTitleText.text = $"PHÒNG CHỜ TỔ ĐỘI ({_playerName})";
            if (roomEndpointText != null)
            {
                string localIp = NetworkConnectionManager.GetLocalIpAddress();
                string endpointStr = isHost ? $"{localIp}:{targetPort}" : $"{targetIp}:{targetPort}";
                roomEndpointText.text = $"Địa chỉ phòng: <b><color=#66d4ff>{endpointStr}</color></b>  |  Thành viên: <color=#55ff88><b><mspace=0.52em>{currentCount}/4</mspace></b></color>";
            }

            if (roomWaveCombatBg != null) roomWaveCombatBg.color = (combatSceneName == "WaveCombat_Viet") ? new Color(0.16f, 0.54f, 0.78f, 1f) : new Color(0.24f, 0.27f, 0.34f, 1f);
            if (roomBossRaidBg != null) roomBossRaidBg.color = (combatSceneName == "BossWithBT_Viet") ? new Color(0.78f, 0.36f, 0.18f, 1f) : new Color(0.24f, 0.27f, 0.34f, 1f);

            Color[] slotColors = new Color[]
            {
                new Color(0.30f, 0.65f, 1.00f, 1f),
                new Color(1.00f, 0.52f, 0.20f, 1f),
                new Color(0.80f, 0.40f, 1.00f, 1f),
                new Color(0.20f, 0.85f, 0.45f, 1f)
            };

            if (roomSlotObjects != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (roomSlotObjects[i] == null) continue;

                    bool isOccupied = i < _roomMembers.Count || (i == 0 && isHost);
                    ulong memberId = (i < _roomMembers.Count) ? _roomMembers[i] : (ulong)i;
                    bool isLocalSlot = isOccupied && (memberId == myClientId);

                    Color sCol = slotColors[i % slotColors.Length];
                    Transform stripe = roomSlotObjects[i].transform.Find("SlotStripe");
                    if (stripe != null) stripe.gameObject.SetActive(isOccupied);

                    if (roomSlotBadgeTexts != null && i < roomSlotBadgeTexts.Length && roomSlotBadgeTexts[i] != null)
                    {
                        string roleBadge = (i == 0) ? "<color=#ffcc00>[HOST]</color>" : "<color=#88ccff>[MEMBER]</color>";
                        string sHex = ColorUtility.ToHtmlStringRGB(sCol);
                        roomSlotBadgeTexts[i].text = isOccupied ? $"<color=#{sHex}>●</color> <b>SLOT {i + 1}</b> {roleBadge}" : $"<color=#667080>○ SLOT {i + 1} (TRỐNG)</color>";
                    }

                    if (roomSlotNameTexts != null && i < roomSlotNameTexts.Length && roomSlotNameTexts[i] != null)
                    {
                        if (isOccupied)
                        {
                            var sel = manager != null ? manager.GetPlayerSelection(memberId) : default;
                            string remoteName = !string.IsNullOrWhiteSpace(sel.PlayerName) ? sel.PlayerName : $"Player {i + 1} (ID:{memberId})";
                            string displayName = isLocalSlot ? $"{_playerName} (Bạn)" : remoteName;
                            roomSlotNameTexts[i].text = $"<size=+2><b>{displayName}</b></size>";
                        }
                        else
                        {
                            roomSlotNameTexts[i].text = "<color=#778090><i>Đang chờ người chơi khác...</i></color>";
                        }
                    }

                    if (roomSlotLeaderTexts != null && i < roomSlotLeaderTexts.Length && roomSlotLeaderTexts[i] != null)
                    {
                        if (isOccupied)
                        {
                            var sel = manager != null ? manager.GetPlayerSelection(memberId) : new PlayerDeckSelection(memberId, _selectedLeaderIndex, "Valeria", true);
                            int leaderIdx = isLocalSlot ? _selectedLeaderIndex : sel.LeaderIndex;
                            string lName = SelectedDeckHolder.GetLeaderName(leaderIdx);
                            string lHex = ColorUtility.ToHtmlStringRGB(SelectedDeckHolder.GetLeaderColor(leaderIdx));
                            int reqSize = SelectedDeckHolder.RequiredDeckSize;
                            roomSlotLeaderTexts[i].text = $"<color=#9aa4b8><size=-2>Thủ lĩnh xuất trận:</size></color>\n<size=+3><b><color=#{lHex}>{lName}</color></b></size>\nBộ bài: <color=#55ff88><b><mspace=0.52em>{reqSize}/{reqSize}</mspace> Lá</b></color>";
                        }
                        else
                        {
                            roomSlotLeaderTexts[i].text = "<color=#556070>OPEN SLOT</color>";
                        }
                    }

                    if (roomSlotStatusTexts != null && i < roomSlotStatusTexts.Length && roomSlotStatusTexts[i] != null)
                    {
                        roomSlotStatusTexts[i].text = isOccupied ? "<color=#55ff88><b>SẴN SÀNG CHIẾN ĐẤU</b></color>" : "";
                        Transform stIcon = roomSlotStatusTexts[i].transform.Find("Icon");
                        if (stIcon != null) stIcon.gameObject.SetActive(isOccupied);
                    }
                }
            }

            if (roomQuickLeaderBgs != null)
            {
                for (int i = 0; i < roomQuickLeaderBgs.Length; i++)
                {
                    bool isUnlocked = SelectedDeckHolder.IsLeaderUnlocked(i);
                    bool active = (_selectedLeaderIndex == i);
                    if (roomQuickLeaderBgs[i] != null)
                    {
                        roomQuickLeaderBgs[i].color = active ? SelectedDeckHolder.GetLeaderColor(i) : (isUnlocked ? new Color(0.20f, 0.24f, 0.34f, 1f) : new Color(0.14f, 0.15f, 0.19f, 0.6f));
                    }
                    if (roomQuickLeaderButtons != null && i < roomQuickLeaderButtons.Length && roomQuickLeaderButtons[i] != null)
                    {
                        roomQuickLeaderButtons[i].interactable = isUnlocked;
                        Transform ic = roomQuickLeaderButtons[i].transform.Find("Icon");
                        if (ic != null) ic.gameObject.SetActive(active);
                    }
                }
            }

            if (roomStartBattleButton != null)
            {
                roomStartBattleButton.gameObject.SetActive(isHost);
            }

            if (roomClientWaitingText != null)
            {
                roomClientWaitingText.gameObject.SetActive(!isHost);
                if (!isHost)
                {
                    roomClientWaitingText.text = _currentState == LobbyState.Connecting
                        ? $"<color=#33ccff>Đang kết nối tới {targetIp}:{targetPort}...</color>"
                        : "<color=#ffcc00>Đang chờ Chủ phòng (Host) bấm Bắt đầu trận đấu...</color>";
                }
            }
        }
    }
}
