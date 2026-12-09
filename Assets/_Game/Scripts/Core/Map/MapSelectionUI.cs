using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using Game.Gameplay.Combat;
using Game.Networking.Connection;
using Game.Presentation.UI.ViewSystem;
using System.Collections;

namespace Game.Core.Map
{
    /// <summary>
    /// Builds and displays the Slay-the-Spire style node map on a UI Canvas.
    /// Synchronizes map seed, open/close state, selected node, and 30s countdown timer across Host and Clients.
    /// Implements UIView to integrate seamlessly with the project's ViewSystem.
    /// </summary>
    public class MapSelectionUI : UIView
    {
        // ─────────────────────────────────────────────
        //  Inspector
        // ─────────────────────────────────────────────

        [Header("References")]
        [Tooltip("MapGenerator to get map data from. Auto-found on this GO or parent if null.")]
        [SerializeField] private MapGenerator mapGenerator;

        [Header("Sprites (Optional - Procedural fallback used if null)")]
        [Tooltip("Default sprite for map nodes. If null, a clean procedural circle sprite is generated.")]
        [SerializeField] private Sprite defaultNodeSprite;

        [Tooltip("Sprite used for connection lines between nodes. If null, a solid white sprite is generated.")]
        [SerializeField] private Sprite lineSprite;

        [Tooltip("Sprite used for the map background panel.")]
        [SerializeField] private Sprite backgroundSprite;

        [Header("Layout")]
        [Tooltip("Vertical spacing between floors (pixels).")]
        [SerializeField] private float layerSpacing = 160f;

        [Tooltip("Horizontal spread of nodes within one floor (pixels).")]
        [SerializeField] private float columnSpread = 500f;

        [Tooltip("Diameter of each node button (pixels).")]
        [SerializeField] private float nodeSize = 80f;

        [Tooltip("Extra padding at top and bottom of the scroll content.")]
        [SerializeField] private float verticalPadding = 120f;

        [Header("Visuals")]
        [Tooltip("Width of the connection lines between nodes.")]
        [SerializeField] private float lineWidth = 5f;

        [Header("Timer Settings")]
        [Tooltip("Time limit (seconds) for the Host to choose the next room before auto-selecting.")]
        [SerializeField] private float selectionTimeLimit = 30f;

        // ─────────────────────────────────────────────
        //  Runtime state
        // ─────────────────────────────────────────────

        private GameplayMap map;
        private Canvas rootCanvas;
        private GameObject scrollViewGO;
        private RectTransform contentRect;
        private TextMeshProUGUI _timerBannerText;

        private bool _isMapOpen = false;
        private float _selectionTimer = 30f;
        private float _syncBroadcastTimer = 0f;
        private int _lastDisplayedSecond = -1;
        private string _pendingSelectedNodeId = string.Empty;
        private bool _hasActiveTimerSession = false;
        private float _timerDeadlineUnscaled = 0f;
        private bool _wasMapOpenFromHost = false;
        private string _lastSyncedRoomNodeId = string.Empty;
        private int _lastResolvedRoomTypeCode = 0;
        private string _authoritativePackedMapData = string.Empty;
        private string _lastSyncedPackedMapData = string.Empty;

        public bool IsMapOpen => _isMapOpen;
        public Canvas RootCanvas => rootCanvas;
        public GameplayMap CurrentMap => map;
        public string PendingSelectedNodeId => _pendingSelectedNodeId;
        public bool HasActiveTimerSession => _hasActiveTimerSession;
        public bool EffectiveBroadcastMapOpen => _isMapOpen || _hasActiveTimerSession;

        // Cached runtime procedural sprites
        private static Sprite _proceduralCircleSprite;
        private static Sprite _proceduralSolidSprite;

        // Map from node id → its UI RectTransform & Image
        private readonly Dictionary<string, RectTransform> nodeRects = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, Image> nodeImages = new Dictionary<string, Image>();

        // Colours per room type
        private static readonly Dictionary<RoomType, Color> roomColors = new Dictionary<RoomType, Color>
        {
            { RoomType.Normal,  new Color(0.45f, 0.75f, 0.45f) },  // green
            { RoomType.Elite,   new Color(0.92f, 0.55f, 0.20f) },  // orange-red
            { RoomType.Rest,    new Color(0.35f, 0.65f, 0.90f) },  // light blue
            { RoomType.Shop,    new Color(0.95f, 0.82f, 0.25f) },  // gold
            { RoomType.Secret,  new Color(0.70f, 0.45f, 0.85f) },  // purple
            { RoomType.Boss,    new Color(0.90f, 0.20f, 0.25f) },  // red
        };

        // Icons / text badges per room type
        private static readonly Dictionary<RoomType, string> roomIcons = new Dictionary<RoomType, string>
        {
            { RoomType.Normal,  "VS" },
            { RoomType.Elite,   "ELITE" },
            { RoomType.Rest,    "REST" },
            { RoomType.Shop,    "SHOP" },
            { RoomType.Secret,  "?" },
            { RoomType.Boss,    "BOSS" },
        };

        // ─────────────────────────────────────────────
        //  Lifecycle
        // ─────────────────────────────────────────────
        public static MapSelectionUI Instance { get; private set; }

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(ViewId))
            {
                var idField = typeof(UIView).GetField("viewId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                idField?.SetValue(this, "MapSelectionView");
            }

            // Ensure the map selection view does not immediately disable itself in Awake
            var hideField = typeof(UIView).GetField("hideOnAwake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            hideField?.SetValue(this, false);

            base.Awake();
            if (Instance == null)
            {
                Instance = this;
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

            EnsureInitializedAndSubscribed();
        }

        public void EnsureInitializedAndSubscribed()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            EnsureMapGenerator();

            NetworkActionDispatcher.OnMapStateUpdated -= HandleClientMapStateUpdated;
            NetworkActionDispatcher.OnMapStateUpdated += HandleClientMapStateUpdated;
            NetworkActionDispatcher.OnMapStateRequested -= HandleServerMapStateRequested;
            NetworkActionDispatcher.OnMapStateRequested += HandleServerMapStateRequested;
            NetworkActionDispatcher.OnDeckEditingStatusChanged -= HandleDeckEditingStatusChanged;
            NetworkActionDispatcher.OnDeckEditingStatusChanged += HandleDeckEditingStatusChanged;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        public void EnsureMapGenerator()
        {
            if (mapGenerator == null || mapGenerator.gameObject == null)
            {
                mapGenerator = GetComponentInParent<MapGenerator>();
                if (mapGenerator == null) mapGenerator = FindFirstObjectByType<MapGenerator>();
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            HideMapDialog();
            base.OnDisable();
        }

        private void Start()
        {
            InitializeMapForCombatScene();
        }

        protected override void OnDestroy()
        {
            NetworkActionDispatcher.OnMapStateUpdated -= HandleClientMapStateUpdated;
            NetworkActionDispatcher.OnMapStateRequested -= HandleServerMapStateRequested;
            NetworkActionDispatcher.OnDeckEditingStatusChanged -= HandleDeckEditingStatusChanged;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            base.OnDestroy();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void HandleDeckEditingStatusChanged(ulong[] editingClientIds)
        {
            UpdateTimerBannerText(Mathf.CeilToInt(_selectionTimer));

            if (IsHostPlayer() && _hasActiveTimerSession
                && (editingClientIds == null || editingClientIds.Length == 0)
                && !string.IsNullOrEmpty(_pendingSelectedNodeId)
                && map != null && MapManager.Instance != null)
            {
                var pendingNode = map.GetNode(_pendingSelectedNodeId);
                if (pendingNode != null && MapManager.Instance.LegalNode(pendingNode))
                {
                    SelectNodeAsHost(pendingNode);
                }
            }
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name == "Lobby_Viet" || scene.name.Contains("Lobby"))
            {
                ResetMapSession();
            }
            else if (scene.name == "WaveCombat_Viet" || scene.name.Contains("Wave"))
            {
                InitializeMapForCombatScene();
            }
        }

        private static void DestroyUIObjectSafely(GameObject go)
        {
            if (go == null) return;
            go.SetActive(false);
            if (Application.isPlaying)
            {
                go.transform.SetParent(null, false);
                Destroy(go);
            }
            else
            {
                DestroyImmediate(go);
            }
        }

        private void ClearBuiltUIObjects()
        {
            DestroyUIObjectSafely(scrollViewGO);
            var oldHeader = transform.Find("MapTimerHeader");
            if (oldHeader != null) DestroyUIObjectSafely(oldHeader.gameObject);
            var oldBtn = transform.Find("Btn_EditDeck_Map");
            if (oldBtn != null) DestroyUIObjectSafely(oldBtn.gameObject);
            DestroyUIObjectSafely(_dialogGO);
            _dialogGO = null;
            _timerBannerText = null;
            scrollViewGO = null;
            nodeRects.Clear();
            nodeImages.Clear();
        }

        public void ResetMapSession()
        {
            ClearBuiltUIObjects();
            map = null;
            _pendingSelectedNodeId = string.Empty;
            _hasActiveTimerSession = false;
            _wasMapOpenFromHost = false;
            _lastSyncedRoomNodeId = string.Empty;
            _lastResolvedRoomTypeCode = 0;
            _authoritativePackedMapData = string.Empty;
            _lastSyncedPackedMapData = string.Empty;

            if (mapGenerator != null)
            {
                mapGenerator.Seed = 0;
            }

            if (MapManager.Instance != null)
            {
                MapManager.Instance.ResetProgress();
            }
        }

        public void InitializeMapForCombatScene()
        {
            EnsureInitializedAndSubscribed();

            if (IsHostPlayer())
            {
                if (mapGenerator == null)
                {
                    Debug.LogWarning("[MapSelectionUI] Waiting for MapGenerator in scene...");
                    return;
                }

                if (map == null || scrollViewGO == null)
                {
                    // Host luôn tạo Seed ngẫu nhiên mới để tạo Map mới hoàn toàn cho mỗi vòng chơi
                    mapGenerator.Seed = UnityEngine.Random.Range(10000, 999999);

                    if (MapManager.Instance != null)
                    {
                        MapManager.Instance.ResetProgress();
                    }
                    map = mapGenerator.GenerateMap();
                    _authoritativePackedMapData = map != null ? map.SerializeToPackedString() : string.Empty;
                    BuildUI();
                }

                OpenMapWithTimer(selectionTimeLimit);
            }
            else
            {
                // Client KHÔNG tự sinh map ngẫu nhiên cục bộ; luôn đăng ký nhận & replay cache hoặc yêu cầu Map chuẩn từ Server
                if (MapManager.Instance != null && map == null)
                {
                    MapManager.Instance.ResetProgress();
                }
                if (NetworkActionDispatcher.Instance != null && NetworkActionDispatcher.Instance.HasCachedMapState)
                {
                    HandleClientMapStateUpdated(NetworkActionDispatcher.Instance.LatestMapState);
                }
                NetworkActionDispatcher.Instance?.RequestMapState();
            }
        }

        private void Update()
        {
            if (!_isMapOpen) return;

            if (_hasActiveTimerSession)
            {
                _selectionTimer = Mathf.Max(0f, _timerDeadlineUnscaled - Time.unscaledTime);
            }
            else if (_selectionTimer > 0f)
            {
                _selectionTimer = Mathf.Max(0f, _selectionTimer - Time.deltaTime);
            }

            int sec = Mathf.CeilToInt(_selectionTimer);
            if (sec != _lastDisplayedSecond)
            {
                _lastDisplayedSecond = sec;
                UpdateTimerBannerText(sec);
            }

            UpdatePendingNodeBlinkVisual();

            if (IsHostPlayer())
            {
                _syncBroadcastTimer += Time.unscaledDeltaTime;
                if (_syncBroadcastTimer >= 1.0f)
                {
                    _syncBroadcastTimer = 0f;
                    BroadcastCurrentMapState();
                }

                if (_selectionTimer <= 0f)
                {
                    AutoSelectNextNodeOnTimeout();
                }
            }
        }

        public void TickActiveTimerInBackground()
        {
            if (!_hasActiveTimerSession || !IsHostPlayer()) return;

            _selectionTimer = Mathf.Max(0f, _timerDeadlineUnscaled - Time.unscaledTime);
            _syncBroadcastTimer += Time.unscaledDeltaTime;
            if (_syncBroadcastTimer >= 1.0f)
            {
                _syncBroadcastTimer = 0f;
                BroadcastCurrentMapState();
            }

            if (_selectionTimer <= 0f)
            {
                AutoSelectNextNodeOnTimeout();
            }
        }

        private void UpdatePendingNodeBlinkVisual()
        {
            if (string.IsNullOrEmpty(_pendingSelectedNodeId) || map == null) return;
            if (!nodeImages.TryGetValue(_pendingSelectedNodeId, out var img) || img == null) return;
            if (!nodeRects.TryGetValue(_pendingSelectedNodeId, out var rt) || rt == null) return;

            var node = map.GetNode(_pendingSelectedNodeId);
            if (node == null) return;

            Color baseCol = roomColors.ContainsKey(node.roomType) ? roomColors[node.roomType] : Color.gray;
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            img.color = Color.Lerp(baseCol, new Color(1f, 0.96f, 0.55f, 1f), 0.25f + 0.70f * blink);
            rt.localScale = Vector3.one * Mathf.Lerp(1.16f, 1.34f, blink);
        }

        // ─────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────

        /// <summary>
        /// Regenerate the map and rebuild the UI from scratch.
        /// </summary>
        public void Rebuild()
        {
            ClearBuiltUIObjects();

            EnsureMapGenerator();
            if (mapGenerator != null)
            {
                map = mapGenerator.GenerateMap();
                if (IsHostPlayer())
                {
                    _authoritativePackedMapData = map != null ? map.SerializeToPackedString() : string.Empty;
                }
            }
            BuildUI();
            RefreshNodeVisuals();
        }

        private void RebuildFromSyncedMap(GameplayMap syncedMap)
        {
            ClearBuiltUIObjects();
            map = syncedMap;
            BuildUI();
            RefreshNodeVisuals();
        }

        // ─────────────────────────────────────────────
        //  UI Construction
        // ─────────────────────────────────────────────

        private void BuildUI()
        {
            var rt = GetComponent<RectTransform>();
            if (rt != null)
            {
                StretchFull(rt);
                rt.localPosition = Vector3.zero;
                rt.localScale = Vector3.one;
            }

            // Clean up any stale children from previous runs
            if (scrollViewGO != null) Destroy(scrollViewGO);
            var oldHeader = transform.Find("MapTimerHeader");
            if (oldHeader != null) Destroy(oldHeader.gameObject);
            var oldBtn = transform.Find("Btn_EditDeck_Map");
            if (oldBtn != null) Destroy(oldBtn.gameObject);
            if (_dialogGO != null) Destroy(_dialogGO);

            rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas == null && Application.isEditor && !Application.isPlaying)
            {
                CreateFallbackCanvas();
            }

            // 1. Create a ScrollView filling this RectTransform
            CreateScrollView();

            // 2. Size the content area
            if (map != null)
            {
                float contentHeight = (map.totalLayers - 1) * layerSpacing + verticalPadding * 2;
                if (contentRect != null) contentRect.sizeDelta = new Vector2(0, contentHeight);

                // 3. Draw connection lines FIRST (behind nodes)
                DrawAllConnections();

                // 4. Create node buttons on top of lines
                CreateAllNodes();
            }

            // 5. Create top header banner with 30s countdown timer
            CreateTimerHeaderBanner();

            // 6. Create Edit Deck button before moving to next node
            CreateEditDeckButton();

            // 7. Scroll to the bottom so floor 0 is visible first
            Canvas.ForceUpdateCanvases();
            if (scrollViewGO != null)
            {
                var scrollRect = scrollViewGO.GetComponent<ScrollRect>();
                if (scrollRect != null) scrollRect.verticalNormalizedPosition = 0f;
            }
            RefreshNodeVisuals();
        }

        private void CreateFallbackCanvas()
        {
            var existing = GetComponentInParent<Canvas>();
            if (existing != null)
            {
                rootCanvas = existing;
                return;
            }

            var canvasGO = CreateUIObject("MapFallbackCanvas", transform);
            rootCanvas = canvasGO.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 100;

            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGO.AddComponent<GraphicRaycaster>();
        }

        private void CreateTimerHeaderBanner()
        {
            var headerGO = CreateUIObject("MapTimerHeader", this.transform);
            var rt = headerGO.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -18f);
            rt.sizeDelta = new Vector2(860f, 64f);

            var bg = headerGO.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.09f, 0.14f, 0.92f);

            var textGO = CreateUIObject("TimerText", headerGO.transform);
            var textRt = textGO.GetComponent<RectTransform>();
            StretchFull(textRt);
            textRt.offsetMin = new Vector2(16f, 6f);
            textRt.offsetMax = new Vector2(-16f, -6f);

            _timerBannerText = textGO.AddComponent<TextMeshProUGUI>();
            _timerBannerText.fontSize = 24;
            _timerBannerText.color = new Color(1f, 0.92f, 0.45f, 1f);
            _timerBannerText.alignment = TextAlignmentOptions.Center;
            _timerBannerText.textWrappingMode = TextWrappingModes.NoWrap;

            _lastDisplayedSecond = -1;
            UpdateTimerBannerText(Mathf.CeilToInt(_selectionTimer));
        }

        private void CreateEditDeckButton()
        {
            var btnGO = CreateUIObject("Btn_EditDeck_Map", this.transform);
            var rt = btnGO.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-30f, 30f);
            rt.sizeDelta = new Vector2(250f, 54f);

            var img = btnGO.AddComponent<Image>();
            img.color = new Color(0.88f, 0.58f, 0.15f, 1f);

            var btn = btnGO.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                SetMapVisible(false);
                UIEventBus.ShowView("DeckBuilderView");
            });

            var textGO = CreateUIObject("Text", btnGO.transform);
            var textRt = textGO.GetComponent<RectTransform>();
            StretchFull(textRt);
            var tmp = textGO.AddComponent<TextMeshProUGUI>();
            tmp.text = "CHỈNH BỘ BÀI (DECK)";
            tmp.fontSize = 17;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
        }

        private void UpdateTimerBannerText(int remainingSeconds)
        {
            if (_timerBannerText == null) return;

            bool isAnyoneEditing = NetworkActionDispatcher.Instance != null && NetworkActionDispatcher.Instance.IsAnyPlayerEditingDeck;
            int nextFloor = (MapManager.Instance != null ? MapManager.Instance.CurrentFloor : 0) + 1;

            if (isAnyoneEditing)
            {
                string pendingNote = "";
                if (!string.IsNullOrEmpty(_pendingSelectedNodeId) && map != null)
                {
                    var pNode = map.GetNode(_pendingSelectedNodeId);
                    if (pNode != null)
                    {
                        pendingNote = $" | Đã chọn: <b>{pNode.roomType}</b>";
                    }
                }
                _timerBannerText.text = $"<color=#ffaa00>ĐANG CHỜ MỞ GÓI BÀI / CHỈNH BỘ BÀI (Tầng {nextFloor}{pendingNote}) — Còn: {remainingSeconds}s</color>";
                return;
            }

            if (IsHostPlayer())
            {
                _timerBannerText.text = $"CHỦ PHÒNG CHỌN PHÒNG TIẾP THEO (Tầng {nextFloor}) — Tự chọn sau: {remainingSeconds}s";
            }
            else
            {
                _timerBannerText.text = $"ĐANG CHỜ CHỦ PHÒNG CHỌN ĐƯỜNG (Tầng {nextFloor}) — Tự chọn sau: {remainingSeconds}s";
            }
        }

        // ────────── ScrollView ──────────

        private void CreateScrollView()
        {
            // --- ScrollView root filling the entire view ---
            scrollViewGO = CreateUIObject("MapScrollView", this.transform);
            var scrollViewRect = scrollViewGO.GetComponent<RectTransform>();
            StretchFull(scrollViewRect);

            // Background behind the map: solid dark backdrop covering combat
            var scrollBg = scrollViewGO.AddComponent<Image>();
            scrollBg.sprite = backgroundSprite;
            scrollBg.color = new Color(0.08f, 0.09f, 0.13f, 0.98f);
            scrollBg.type = Image.Type.Simple;
            scrollBg.raycastTarget = true;

            var scrollRect = scrollViewGO.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 40f;

            // --- Viewport (masks content using RectMask2D for reliable clipping) ---
            var viewportGO = CreateUIObject("Viewport", scrollViewGO.transform);
            var viewportRect = viewportGO.GetComponent<RectTransform>();
            StretchFull(viewportRect);
            viewportGO.AddComponent<RectMask2D>();

            // --- Content (holds all nodes & lines) ---
            var contentGO = CreateUIObject("Content", viewportGO.transform);
            contentRect = contentGO.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 0);
            contentRect.anchorMax = new Vector2(1, 0);
            contentRect.pivot = new Vector2(0.5f, 0);
            contentRect.anchoredPosition = Vector2.zero;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
        }

        // ────────── Nodes ──────────

        private void CreateAllNodes()
        {
            for (int layer = 0; layer < map.totalLayers; layer++)
            {
                var nodes = map.GetLayer(layer);
                foreach (var node in nodes)
                {
                    CreateNodeUI(node);
                }
            }
        }

        private void CreateNodeUI(RoomNode node)
        {
            // Container
            var nodeGO = CreateUIObject($"Node_{node.id}", contentRect);
            var rt = nodeGO.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(nodeSize, nodeSize);

            // Position: floor 0 at the bottom, boss at the top
            Vector2 pos = GetNodePosition(node);
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;

            // Background / Sprite Graphic
            var bg = nodeGO.AddComponent<Image>();
            Sprite nodeSpr = defaultNodeSprite;
            bg.sprite = nodeSpr;
            bg.type = Image.Type.Simple;
            bg.color = roomColors.ContainsKey(node.roomType) ? roomColors[node.roomType] : Color.gray;

            // Make it an interactive Button
            var btn = nodeGO.AddComponent<Button>();
            btn.targetGraphic = bg;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            btn.colors = colors;

            // Click handler
            string nodeId = node.id;
            btn.onClick.AddListener(() => OnNodeClicked(nodeId));

            // Icon text (TMP)
            var iconGO = CreateUIObject("Icon", rt);
            var iconRect = iconGO.GetComponent<RectTransform>();
            StretchFull(iconRect);

            var iconTMP = iconGO.AddComponent<TextMeshProUGUI>();
            string iconText = roomIcons.ContainsKey(node.roomType) ? roomIcons[node.roomType] : "?";
            iconTMP.text = iconText;
            iconTMP.fontSize = iconText.Length > 2 ? nodeSize * 0.25f : nodeSize * 0.4f;
            iconTMP.fontStyle = FontStyles.Bold;
            iconTMP.alignment = TextAlignmentOptions.Center;
            iconTMP.color = Color.white;
            iconTMP.textWrappingMode = TextWrappingModes.NoWrap;
            iconTMP.overflowMode = TextOverflowModes.Overflow;

            // Room type label below the node
            var labelGO = CreateUIObject("Label", rt);
            var labelRect = labelGO.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0.5f, 0f);
            labelRect.anchorMax = new Vector2(0.5f, 0f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = new Vector2(0, -4f);
            labelRect.sizeDelta = new Vector2(140f, 26f);

            var labelTMP = labelGO.AddComponent<TextMeshProUGUI>();
            labelTMP.text = node.roomType.ToString();
            labelTMP.fontSize = 15;
            labelTMP.color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
            labelTMP.alignment = TextAlignmentOptions.Top;
            labelTMP.textWrappingMode = TextWrappingModes.NoWrap;
            labelTMP.overflowMode = TextOverflowModes.Overflow;

            // Floor indicator (small text above node)
            if (node.column == 0)
            {
                var floorGO = CreateUIObject("FloorLabel", rt);
                var floorRect = floorGO.GetComponent<RectTransform>();
                floorRect.anchorMin = new Vector2(0.5f, 1f);
                floorRect.anchorMax = new Vector2(0.5f, 1f);
                floorRect.pivot = new Vector2(0.5f, 0f);
                floorRect.anchoredPosition = new Vector2(0, 4f);
                floorRect.sizeDelta = new Vector2(120f, 22f);

                var floorTMP = floorGO.AddComponent<TextMeshProUGUI>();
                floorTMP.text = $"F{node.layer + 1}";
                floorTMP.fontSize = 12;
                floorTMP.color = new Color(0.6f, 0.6f, 0.65f, 0.7f);
                floorTMP.alignment = TextAlignmentOptions.Bottom;
                floorTMP.textWrappingMode = TextWrappingModes.NoWrap;
            }

            nodeRects[node.id] = rt;
            nodeImages[node.id] = bg;
        }

        private void RefreshNodeVisuals()
        {
            if (map == null || MapManager.Instance == null) return;

            foreach (var kvp in nodeRects)
            {
                string id = kvp.Key;
                var rt = kvp.Value;
                if (rt == null) continue;

                var node = map.GetNode(id);
                if (node == null) continue;

                bool isLegal = MapManager.Instance.LegalNode(node);
                bool isCurrent = MapManager.Instance.CurrentRoom != null && MapManager.Instance.CurrentRoom.id == id;

                Color baseCol = roomColors.ContainsKey(node.roomType) ? roomColors[node.roomType] : Color.gray;
                if (nodeImages.TryGetValue(id, out var img) && img != null)
                {
                    if (isLegal)
                    {
                        img.color = baseCol;
                        rt.localScale = Vector3.one * 1.15f;
                    }
                    else if (isCurrent)
                    {
                        img.color = Color.Lerp(baseCol, Color.white, 0.35f);
                        rt.localScale = Vector3.one * 1.05f;
                    }
                    else
                    {
                        img.color = new Color(baseCol.r * 0.55f, baseCol.g * 0.55f, baseCol.b * 0.55f, 0.65f);
                        rt.localScale = Vector3.one * 0.92f;
                    }
                }
            }
        }

        // ────────── Connection Lines ──────────

        private void DrawAllConnections()
        {
            for (int layer = 0; layer < map.totalLayers - 1; layer++)
            {
                var nodes = map.GetLayer(layer);
                foreach (var fromNode in nodes)
                {
                    Vector2 fromPos = GetNodePosition(fromNode);

                    foreach (string toId in fromNode.outNodeIds)
                    {
                        var toNode = map.GetNode(toId);
                        if (toNode == null) continue;

                        Vector2 toPos = GetNodePosition(toNode);
                        DrawLine(fromPos, toPos, $"Line_{fromNode.id}_to_{toId}");
                    }
                }
            }
        }

        private void DrawLine(Vector2 from, Vector2 to, string lineName)
        {
            var lineGO = CreateUIObject(lineName, contentRect);
            var rt = lineGO.GetComponent<RectTransform>();

            Vector2 diff = to - from;
            float distance = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (from + to) * 0.5f;
            rt.sizeDelta = new Vector2(distance, lineWidth);
            rt.localRotation = Quaternion.Euler(0, 0, angle);

            var img = lineGO.AddComponent<Image>();
            img.sprite = lineSprite;
            img.color = new Color(0.55f, 0.55f, 0.60f, 0.50f);
            img.raycastTarget = false;
        }

        // ────────── Positioning ──────────

        private Vector2 GetNodePosition(RoomNode node)
        {
            float y = verticalPadding + node.layer * layerSpacing;
            float x = (node.xPosition - 0.5f) * columnSpread;
            return new Vector2(x, y);
        }

        // ─────────────────────────────────────────────
        //  Host Verification, Timer & Network Sync
        // ─────────────────────────────────────────────

        private GameObject _dialogGO;
        private Coroutine _dialogCoroutine;

        private bool IsHostPlayer()
        {
            var netManager = NetworkConnectionManager.Instance;
            if (netManager == null) return true;
            if (netManager.IsClient) return false;
            return !netManager.IsNetworkActive || netManager.IsHost;
        }

        private void ShowMapDialog(string message)
        {
            if (_dialogGO == null)
            {
                _dialogGO = CreateUIObject("HostOnlyDialogPanel", this.transform);
                var rt = _dialogGO.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(620f, 140f);

                var img = _dialogGO.AddComponent<Image>();
                img.color = new Color(0.12f, 0.12f, 0.14f, 0.95f);

                var textGO = CreateUIObject("DialogText", _dialogGO.transform);
                var textRt = textGO.GetComponent<RectTransform>();
                StretchFull(textRt);
                textRt.offsetMin = new Vector2(20f, 15f);
                textRt.offsetMax = new Vector2(-20f, -15f);

                var tmp = textGO.AddComponent<TextMeshProUGUI>();
                tmp.fontSize = 22;
                tmp.color = new Color(1f, 0.85f, 0.4f, 1f);
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.Normal;
            }

            var dialogTmp = _dialogGO.GetComponentInChildren<TextMeshProUGUI>();
            if (dialogTmp != null) dialogTmp.text = message;

            _dialogGO.transform.SetAsLastSibling();
            _dialogGO.SetActive(true);

            if (_dialogCoroutine != null)
            {
                StopCoroutine(_dialogCoroutine);
                _dialogCoroutine = null;
            }
            if (isActiveAndEnabled)
            {
                _dialogCoroutine = StartCoroutine(HideDialogRoutine(2.5f));
            }
        }

        private void HideMapDialog()
        {
            if (_dialogCoroutine != null)
            {
                StopCoroutine(_dialogCoroutine);
                _dialogCoroutine = null;
            }
            if (_dialogGO != null)
            {
                _dialogGO.SetActive(false);
            }
        }

        private void ShowHostOnlyDialog()
        {
            ShowMapDialog("Chỉ có chủ phòng được phép chọn phòng tiếp theo");
        }

        private void ShowDeckEditingBlockedDialog()
        {
            ShowMapDialog("<color=#ffaa00><b>ĐANG CHỜ NGƯỜI CHƠI CHỈNH SỬA BỘ BÀI!</b></color>\nKhông thể chuyển phòng khi có người chơi đang chỉnh sửa bộ bài.");
        }

        private IEnumerator HideDialogRoutine(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (_dialogGO != null)
            {
                _dialogGO.SetActive(false);
            }
            _dialogCoroutine = null;
        }

        public bool CanSelectNode(out string failureReason)
        {
            if (!IsHostPlayer())
            {
                failureReason = "Chỉ có chủ phòng được phép chọn phòng tiếp theo";
                return false;
            }

            if (NetworkActionDispatcher.Instance != null && NetworkActionDispatcher.Instance.IsAnyPlayerEditingDeck)
            {
                failureReason = "Có người chơi đang chỉnh sửa bộ bài";
                return false;
            }

            failureReason = null;
            return true;
        }

        private void OnNodeClicked(string nodeId)
        {
            if (!IsHostPlayer())
            {
                ShowHostOnlyDialog();
                return;
            }

            if (map == null) return;
            var node = map.GetNode(nodeId);
            if (node == null) return;

            Debug.Log($"[MapSelectionUI] Clicked node {nodeId} — {node.roomType} (Floor {node.layer + 1})");
            if (MapManager.Instance != null && !MapManager.Instance.LegalNode(node))
            {
                Debug.Log("[MapSelectionUI] The selected node is not legal for the current path.");
                return;
            }

            if (NetworkActionDispatcher.Instance != null && NetworkActionDispatcher.Instance.IsAnyPlayerEditingDeck)
            {
                _pendingSelectedNodeId = node.id;
                RefreshNodeVisuals();
                UpdateTimerBannerText(Mathf.CeilToInt(_selectionTimer));
                ShowMapDialog($"<color=#ffdd55><b>ĐÃ CHỌN TRƯỚC PHÒNG {node.roomType}!</b></color>\nĐang chờ người chơi khác mở gói bài / chỉnh xong bộ bài (hoặc tự vào khi hết giờ).");
                BroadcastCurrentMapState();
                return;
            }

            SelectNodeAsHost(node);
        }

        private void SelectNodeAsHost(RoomNode node)
        {
            if (node == null) return;

            _pendingSelectedNodeId = string.Empty;
            _hasActiveTimerSession = false;
            _wasMapOpenFromHost = false;
            _lastSyncedRoomNodeId = string.Empty;
            _lastResolvedRoomTypeCode = 0;
            HideMapDialog();

            RoomType effectiveType = node.roomType;
            if (node.roomType == RoomType.Secret && MapManager.Instance != null)
            {
                effectiveType = MapManager.Instance.ResolveSecretOutcome();
                _lastResolvedRoomTypeCode = (int)effectiveType + 1;
            }

            Debug.Log($"[MapSelectionUI] Host selected node {node.id} ({node.roomType}, resolved={effectiveType}) -> advancing to Floor {node.layer + 1}");
            if (MapManager.Instance != null)
            {
                MapManager.Instance.FloorIncrement();
                MapManager.Instance.SetNode(node);
            }

            CombatViewSystemBootstrapper.Instance?.ResetRewardFlowFlag();

            SetMapVisible(false, 0f);
            if (UIViewManager.Instance != null && !string.IsNullOrEmpty(ViewId))
            {
                UIViewManager.Instance.HideView(ViewId);
            }
            BroadcastCurrentMapState();
            MapManager.Instance?.HandleNodeSelection(node, effectiveType);
        }

        private void AutoSelectNextNodeOnTimeout()
        {
            if (map == null)
            {
                EnsureMapGenerator();
                if (mapGenerator != null)
                {
                    map = mapGenerator.GenerateMap();
                }
            }
            if (map == null || MapManager.Instance == null) return;

            var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance != null
                ? Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance
                : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>(FindObjectsInactive.Include);
            if (packView != null && packView.gameObject.activeInHierarchy)
            {
                packView.InstantHide();
            }

            var deckView = Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance != null
                ? Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance
                : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.DeckBuilderView>(FindObjectsInactive.Include);
            if (deckView != null && deckView.gameObject.activeInHierarchy)
            {
                deckView.ForceCancelAndRevertToLastSavedDeck();
            }

            NetworkActionDispatcher.Instance?.ClearAllDeckEditingStatuses();

            RoomNode chosen = null;
            if (!string.IsNullOrEmpty(_pendingSelectedNodeId))
            {
                var pending = map.GetNode(_pendingSelectedNodeId);
                if (pending != null && MapManager.Instance.LegalNode(pending))
                {
                    chosen = pending;
                }
            }

            if (chosen == null)
            {
                var legalNodes = new List<RoomNode>();
                for (int layer = 0; layer < map.totalLayers; layer++)
                {
                    var layerNodes = map.GetLayer(layer);
                    for (int i = 0; i < layerNodes.Count; i++)
                    {
                        if (MapManager.Instance.LegalNode(layerNodes[i]))
                        {
                            legalNodes.Add(layerNodes[i]);
                        }
                    }
                }

                if (legalNodes.Count > 0)
                {
                    chosen = legalNodes[UnityEngine.Random.Range(0, legalNodes.Count)];
                }
            }

            if (chosen != null)
            {
                Debug.Log($"<color=#ffaa00><b>[MapSelectionUI] Hết 30s lựa chọn! Tự động vào phòng tiếp theo: {chosen.id} ({chosen.roomType})</b></color>");
                SelectNodeAsHost(chosen);
            }
            else
            {
                _pendingSelectedNodeId = string.Empty;
                _hasActiveTimerSession = false;
                SetMapVisible(false, 0f);
                BroadcastCurrentMapState();
            }
        }

        public void HandleAllEnemiesDefeated()
        {
            if (CombatViewSystemBootstrapper.Instance != null)
            {
                CombatViewSystemBootstrapper.Instance.TriggerRewardPackFlow();
            }
            else
            {
                UIEventBus.ShowView("PackOpeningView", new Game.Presentation.UI.ViewSystem.Views.PackOpeningPayload
                {
                    IsShop = false,
                    Title = "PHẦN THƯỞNG CHIẾN THẮNG: MỞ GÓI BÀI"
                });
            }
        }

        protected override void OnBeforeShow(object payload)
        {
            base.OnBeforeShow(payload);
            EnsureMapGenerator();
            if (map == null || scrollViewGO == null)
            {
                InitializeMapForCombatScene();
            }

            var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance != null 
                ? Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance 
                : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>(FindObjectsInactive.Include);
            if (packView != null && packView.gameObject.activeSelf)
            {
                packView.InstantHide();
            }

            SetMapVisible(true);
        }

        protected override void OnBeforeHide()
        {
            base.OnBeforeHide();
            SetMapVisible(false);
        }

        public void StartBackgroundTimerSessionIfNotActive(float duration = 30f)
        {
            if (!IsHostPlayer() || _hasActiveTimerSession) return;

            EnsureMapGenerator();
            if (map == null && mapGenerator != null)
            {
                map = mapGenerator.GenerateMap();
            }

            float resolvedDuration = duration > 0f ? duration : selectionTimeLimit;
            _hasActiveTimerSession = true;
            _selectionTimer = resolvedDuration;
            _timerDeadlineUnscaled = Time.unscaledTime + resolvedDuration;
            _pendingSelectedNodeId = string.Empty;
            BroadcastCurrentMapState();
        }

        public void OpenMapWithTimer(float duration = 30f)
        {
            EnsureMapGenerator();
            if (map == null || scrollViewGO == null)
            {
                InitializeMapForCombatScene();
            }

            var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance != null 
                ? Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance 
                : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>(FindObjectsInactive.Include);
            if (packView != null && packView.gameObject.activeSelf)
            {
                packView.InstantHide();
            }

            float resolvedDuration;
            if (_hasActiveTimerSession && IsHostPlayer())
            {
                resolvedDuration = Mathf.Max(0.5f, _timerDeadlineUnscaled - Time.unscaledTime);
            }
            else
            {
                resolvedDuration = duration > 0f ? duration : selectionTimeLimit;
                _hasActiveTimerSession = true;
                _timerDeadlineUnscaled = Time.unscaledTime + resolvedDuration;
                _pendingSelectedNodeId = string.Empty;
            }

            if (UIViewManager.Instance != null && !string.IsNullOrEmpty(ViewId))
            {
                UIViewManager.Instance.ShowView(ViewId);
            }
            SetMapVisible(true, resolvedDuration);
            if (IsHostPlayer())
            {
                BroadcastCurrentMapState();
            }
        }

        public void ShowSyncedMapForClient()
        {
            float remaining = _hasActiveTimerSession
                ? Mathf.Max(1f, _timerDeadlineUnscaled - Time.unscaledTime)
                : selectionTimeLimit;

            if (UIViewManager.Instance != null && !string.IsNullOrEmpty(ViewId))
            {
                UIViewManager.Instance.ShowView(ViewId);
            }
            SetMapVisible(true, remaining);
        }

        public void ResumeMapAfterDeckEdit()
        {
            if (!_hasActiveTimerSession)
            {
                OpenMapWithTimer(selectionTimeLimit);
                return;
            }

            float remaining = Mathf.Max(0f, _timerDeadlineUnscaled - Time.unscaledTime);
            if (UIViewManager.Instance != null && !string.IsNullOrEmpty(ViewId))
            {
                UIViewManager.Instance.ShowView(ViewId);
            }
            SetMapVisible(true, remaining);
            if (IsHostPlayer())
            {
                BroadcastCurrentMapState();
            }
        }

        public void SetMapVisible(bool visible, float timer = 30f)
        {
            _isMapOpen = visible;
            HideMapDialog();
            if (visible && !gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            if (visible)
            {
                var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance != null 
                    ? Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance 
                    : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>(FindObjectsInactive.Include);
                if (packView != null && packView.gameObject.activeSelf)
                {
                    packView.InstantHide();
                }

                _selectionTimer = timer > 0f ? timer : selectionTimeLimit;
                _lastDisplayedSecond = -1;
                if (map == null || scrollViewGO == null)
                {
                    if (IsHostPlayer())
                    {
                        Rebuild();
                    }
                    else if (map != null)
                    {
                        RebuildFromSyncedMap(map);
                    }
                }
            }

            var cg = GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.alpha = visible ? 1f : 0f;
                cg.blocksRaycasts = visible;
                cg.interactable = visible;
            }

            if (scrollViewGO != null)
            {
                scrollViewGO.SetActive(visible);
            }

            if (_timerBannerText != null && _timerBannerText.transform.parent != null)
            {
                _timerBannerText.transform.parent.gameObject.SetActive(visible);
            }

            var editDeckBtn = transform.Find("Btn_EditDeck_Map");
            if (editDeckBtn != null)
            {
                editDeckBtn.gameObject.SetActive(visible);
            }

            if (visible)
            {
                RefreshNodeVisuals();
                UpdateTimerBannerText(Mathf.CeilToInt(_selectionTimer));
            }
            else
            {
                UIViewManager.Instance?.ClearCurrentScreen(this);
                gameObject.SetActive(false);
            }
        }

        public void MapToggle()
        {
            SetMapVisible(!_isMapOpen, selectionTimeLimit);
            if (IsHostPlayer())
            {
                BroadcastCurrentMapState();
            }
        }

        private void BroadcastCurrentMapState()
        {
            if (!IsHostPlayer() || mapGenerator == null) return;

            string curNodeId = (MapManager.Instance != null && MapManager.Instance.CurrentRoom != null)
                ? MapManager.Instance.CurrentRoom.id
                : string.Empty;
            int curFloor = MapManager.Instance != null ? MapManager.Instance.CurrentFloor : 0;

            if (map != null && string.IsNullOrEmpty(_authoritativePackedMapData))
            {
                _authoritativePackedMapData = map.SerializeToPackedString();
            }

            NetworkActionDispatcher.Instance?.BroadcastMapState(
                mapGenerator.Seed,
                EffectiveBroadcastMapOpen,
                curNodeId,
                curFloor,
                _selectionTimer,
                _pendingSelectedNodeId,
                _lastResolvedRoomTypeCode,
                _authoritativePackedMapData
            );
        }

        private void HandleServerMapStateRequested()
        {
            if (IsHostPlayer())
            {
                BroadcastCurrentMapState();
            }
        }

        private void HandleClientMapStateUpdated(MapStateBroadcast msg)
        {
            if (IsHostPlayer()) return;

            if (mapGenerator == null)
            {
                mapGenerator = GetComponentInParent<MapGenerator>() ?? FindFirstObjectByType<MapGenerator>();
            }

            if (!string.IsNullOrEmpty(msg.PackedMapData))
            {
                if (map == null || !string.Equals(_lastSyncedPackedMapData, msg.PackedMapData, System.StringComparison.Ordinal))
                {
                    var syncedMap = GameplayMap.DeserializeFromPackedString(msg.PackedMapData);
                    if (syncedMap != null)
                    {
                        _lastSyncedPackedMapData = msg.PackedMapData;
                        if (mapGenerator != null && msg.MapSeed != 0)
                        {
                            mapGenerator.Seed = msg.MapSeed;
                        }
                        RebuildFromSyncedMap(syncedMap);
                    }
                }
            }
            else if (mapGenerator != null && msg.MapSeed != 0 && (map == null || mapGenerator.Seed != msg.MapSeed))
            {
                mapGenerator.Seed = msg.MapSeed;
                Rebuild();
            }

            bool isNewNodeId = !string.IsNullOrEmpty(msg.CurrentNodeId)
                && !string.Equals(msg.CurrentNodeId, _lastSyncedRoomNodeId, System.StringComparison.Ordinal);
            RoomNode syncedNode = (map != null && !string.IsNullOrEmpty(msg.CurrentNodeId))
                ? map.GetNode(msg.CurrentNodeId)
                : null;
            RoomType effectiveRoomType = syncedNode != null ? syncedNode.roomType : RoomType.Normal;
            if (msg.ResolvedRoomTypeCode > 0 && System.Enum.IsDefined(typeof(RoomType), msg.ResolvedRoomTypeCode - 1))
            {
                effectiveRoomType = (RoomType)(msg.ResolvedRoomTypeCode - 1);
            }

            if (MapManager.Instance != null && map != null)
            {
                MapManager.Instance.SetFloor(msg.CurrentFloor);
                if (syncedNode != null)
                {
                    MapManager.Instance.SetNode(syncedNode);
                    if (isNewNodeId && effectiveRoomType == RoomType.Rest)
                    {
                        MapManager.Instance.StartCoroutine(MapManager.Instance.RestNodeCoroutine());
                    }
                }
                else
                {
                    MapManager.Instance.SetNode(null);
                }
            }

            bool enteredNewCombatRoom = _wasMapOpenFromHost || isNewNodeId || _isMapOpen;

            _pendingSelectedNodeId = msg.PendingNodeId ?? string.Empty;
            _hasActiveTimerSession = msg.IsMapOpen;
            if (msg.IsMapOpen)
            {
                _wasMapOpenFromHost = true;
                _timerDeadlineUnscaled = Time.unscaledTime + msg.RemainingTimer;
                _selectionTimer = msg.RemainingTimer;

                var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance != null
                    ? Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance
                    : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>(FindObjectsInactive.Include);
                var deckView = Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance != null
                    ? Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance
                    : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.DeckBuilderView>(FindObjectsInactive.Include);

                bool clientInPackFlow = (packView != null && packView.gameObject.activeInHierarchy && packView.IsVisible)
                    || (Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance != null && Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance.IsRewardFlowActive);
                bool clientInDeckBuilder = deckView != null && deckView.gameObject.activeInHierarchy && deckView.IsVisible;

                if (clientInPackFlow || clientInDeckBuilder)
                {
                    // Cập nhật dữ liệu map & timer ngầm, KHÔNG che PackOpeningView / DeckBuilderView của Client
                    return;
                }
            }
            else
            {
                _wasMapOpenFromHost = false;
                if (!string.IsNullOrEmpty(msg.CurrentNodeId))
                {
                    _lastSyncedRoomNodeId = msg.CurrentNodeId;
                }

                if (!enteredNewCombatRoom)
                {
                    return;
                }

                if (isNewNodeId && syncedNode != null && effectiveRoomType == RoomType.Shop)
                {
                    var deckViewShop = Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance != null
                        ? Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance
                        : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.DeckBuilderView>(FindObjectsInactive.Include);
                    if (deckViewShop != null && deckViewShop.gameObject.activeInHierarchy)
                    {
                        deckViewShop.ForceCancelAndRevertToLastSavedDeck();
                    }

                    SetMapVisible(false, 0f);
                    if (UIViewManager.Instance != null && !string.IsNullOrEmpty(ViewId))
                    {
                        UIViewManager.Instance.HideView(ViewId);
                    }
                    MapManager.Instance?.HandleShopNodeSelection();
                    return;
                }

                Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance?.ResetRewardFlowFlag();

                var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance != null
                    ? Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance
                    : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.PackOpeningView>(FindObjectsInactive.Include);
                if (packView != null && packView.gameObject.activeInHierarchy)
                {
                    packView.Hide();
                }

                var deckView = Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance != null
                    ? Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance
                    : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.Views.DeckBuilderView>(FindObjectsInactive.Include);
                if (deckView != null && deckView.gameObject.activeInHierarchy)
                {
                    deckView.ForceCancelAndRevertToLastSavedDeck();
                }
            }

            SetMapVisible(msg.IsMapOpen, msg.RemainingTimer);
            if (msg.IsMapOpen)
            {
                RefreshNodeVisuals();
            }
            else if (UIViewManager.Instance != null && !string.IsNullOrEmpty(ViewId))
            {
                UIViewManager.Instance.HideView(ViewId);
            }
        }

        // ─────────────────────────────────────────────
        //  UI utility
        // ─────────────────────────────────────────────

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
