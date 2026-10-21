using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using Unity.Jobs;
using Game.Gameplay.Combat;
using System.Collections;

namespace Game.Core.Map
{
    /// <summary>
    /// Builds and displays the Slay-the-Spire style node map on a UI Canvas.
    /// Generates all UI elements at runtime — no prefabs required.
    /// Assign custom sprites in the Inspector or let the script generate procedural circle and line sprites automatically.
    /// </summary>
    public class MapSelectionUI : MonoBehaviour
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

        // ─────────────────────────────────────────────
        //  Runtime state
        // ─────────────────────────────────────────────

        private GameplayMap map;
        private Canvas rootCanvas;
        private GameObject scrollViewGO;
        private RectTransform contentRect;

        // Cached runtime procedural sprites
        private static Sprite _proceduralCircleSprite;
        private static Sprite _proceduralSolidSprite;

        // Map from node id → its UI RectTransform (for drawing lines)
        private Dictionary<string, RectTransform> nodeRects = new Dictionary<string, RectTransform>();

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

        // Unicode icons per room type (used when no custom room sprite is assigned)
        private static readonly Dictionary<RoomType, string> roomIcons = new Dictionary<RoomType, string>
        {
            { RoomType.Normal,  "⚔" },
            { RoomType.Elite,   "☠" },
            { RoomType.Rest,    "△" },
            { RoomType.Shop,    "$" },
            { RoomType.Secret,  "?" },
            { RoomType.Boss,    "👹" },
        };

        // ─────────────────────────────────────────────
        //  Lifecycle
        // ─────────────────────────────────────────────

        private void Start()
        {
            if (mapGenerator == null)
                mapGenerator = GetComponentInParent<MapGenerator>();

            if (mapGenerator == null)
                mapGenerator = FindFirstObjectByType<MapGenerator>();

            if (mapGenerator == null)
            {
                Debug.LogError("[MapSelectionUI] No MapGenerator found in scene!");
                return;
            }

            EnemyWaveManager.Instance.OnAllEnemiesDefeated += MapToggle;

            map = mapGenerator.GenerateMap();
            BuildUI();
        }

        private void OnDestroy()
        {
            EnemyWaveManager.Instance.OnAllEnemiesDefeated -= MapToggle;
        }

        // ─────────────────────────────────────────────
        //  Public API
        // ─────────────────────────────────────────────

        /// <summary>
        /// Regenerate the map and rebuild the UI from scratch.
        /// </summary>
        public void Rebuild()
        {
            if (scrollViewGO != null) Destroy(scrollViewGO);
            if (rootCanvas != null) Destroy(rootCanvas.gameObject);
            nodeRects.Clear();

            map = mapGenerator.GenerateMap();
            BuildUI();
        }

        // ─────────────────────────────────────────────
        //  UI Construction
        // ─────────────────────────────────────────────

        private void BuildUI()
        {
            // 1. Create a dedicated Canvas
            CreateCanvas();

            // 2. Create a ScrollView so the map is scrollable vertically
            CreateScrollView();

            // 3. Size the content area
            float contentHeight = (map.totalLayers - 1) * layerSpacing + verticalPadding * 2;
            contentRect.sizeDelta = new Vector2(0, contentHeight);

            // 4. Draw connection lines FIRST (behind nodes)
            DrawAllConnections();

            // 5. Create node buttons on top of lines
            CreateAllNodes();

            // 6. Scroll to the bottom so floor 0 is visible first
            Canvas.ForceUpdateCanvases();
            var scrollRect = scrollViewGO.GetComponent<ScrollRect>();
            scrollRect.verticalNormalizedPosition = 0f;
        }

        // ────────── Canvas ──────────

        private void CreateCanvas()
        {
            var canvasGO = new GameObject("MapCanvas");
            canvasGO.transform.SetParent(transform);

            rootCanvas = canvasGO.AddComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.sortingOrder = 100;

            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGO.AddComponent<GraphicRaycaster>();
        }

        // ────────── ScrollView ──────────

        private void CreateScrollView()
        {
            // --- ScrollView root ---
            scrollViewGO = CreateUIObject("MapScrollView", rootCanvas.transform);
            var scrollViewRect = scrollViewGO.GetComponent<RectTransform>();
            StretchFull(scrollViewRect);

            // Background behind the map
            var scrollBg = scrollViewGO.AddComponent<Image>();
            scrollBg.sprite = backgroundSprite;
            scrollBg.color = new Color(0.10f, 0.10f, 0.15f, 0.95f);
            scrollBg.type = Image.Type.Simple;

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
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = colors;

            // Click handler
            string nodeId = node.id;
            btn.onClick.AddListener(() => OnNodeClicked(nodeId));

            // Icon text (TMP) - only displayed when not using a custom room art sprite
            var iconGO = CreateUIObject("Icon", rt);
            var iconRect = iconGO.GetComponent<RectTransform>();
            StretchFull(iconRect);
            var iconTMP = iconGO.AddComponent<TextMeshProUGUI>();
            iconTMP.text = (roomIcons.ContainsKey(node.roomType) ? roomIcons[node.roomType] : "?");
            iconTMP.fontSize = nodeSize * 0.42f;
            iconTMP.alignment = TextAlignmentOptions.Center;
            iconTMP.color = Color.white;
            iconTMP.textWrappingMode = TextWrappingModes.NoWrap;
            iconTMP.overflowMode = TextOverflowModes.Overflow;
            iconTMP.raycastTarget = false;

            // Label below the node showing the room type name
            var labelGO = CreateUIObject("Label", rt);
            var labelRect = labelGO.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 1f);
            labelRect.anchoredPosition = new Vector2(0, -6f);
            labelRect.sizeDelta = new Vector2(nodeSize * 1.8f, 22f);
            var labelTMP = labelGO.AddComponent<TextMeshProUGUI>();
            labelTMP.text = node.roomType.ToString();
            labelTMP.fontSize = 13f;
            labelTMP.fontStyle = FontStyles.Bold;
            labelTMP.alignment = TextAlignmentOptions.Top;
            labelTMP.color = new Color(0.9f, 0.9f, 0.9f);
            labelTMP.textWrappingMode = TextWrappingModes.NoWrap;
            labelTMP.overflowMode = TextOverflowModes.Overflow;
            labelTMP.raycastTarget = false;

            // Floor indicator (small text above node)
            var floorGO = CreateUIObject("Floor", rt);
            var floorRect = floorGO.GetComponent<RectTransform>();
            floorRect.anchorMin = new Vector2(0f, 1f);
            floorRect.anchorMax = new Vector2(1f, 1f);
            floorRect.pivot = new Vector2(0.5f, 0f);
            floorRect.anchoredPosition = new Vector2(0, 5f);
            floorRect.sizeDelta = new Vector2(nodeSize, 18f);
            var floorTMP = floorGO.AddComponent<TextMeshProUGUI>();
            floorTMP.text = $"F{node.layer + 1}";
            floorTMP.fontSize = 12f;
            floorTMP.alignment = TextAlignmentOptions.Bottom;
            floorTMP.color = new Color(0.7f, 0.7f, 0.7f);
            floorTMP.textWrappingMode = TextWrappingModes.NoWrap;
            floorTMP.raycastTarget = false;

            nodeRects[node.id] = rt;
        }

        // ────────── Connection Lines ──────────

        private void DrawAllConnections()
        {
            for (int layer = 0; layer < map.totalLayers; layer++)
            {
                foreach (var node in map.GetLayer(layer))
                {
                    Vector2 fromPos = GetNodePosition(node);

                    foreach (var childId in node.outNodeIds)
                    {
                        var child = map.GetNode(childId);
                        if (child == null) continue;

                        Vector2 toPos = GetNodePosition(child);
                        DrawLine(fromPos, toPos, node.roomType);
                    }
                }
            }
        }

        /// <summary>
        /// Draws a single line between two points inside the content RectTransform
        /// using a stretched UI Image with an assigned Sprite.
        /// </summary>
        private void DrawLine(Vector2 from, Vector2 to, RoomType fromType)
        {
            var lineGO = CreateUIObject("Line", contentRect);
            var rt = lineGO.GetComponent<RectTransform>();

            var img = lineGO.AddComponent<Image>();
            // Assign sprite so UGUI can properly render the line
            img.sprite = lineSprite;
            img.type = Image.Type.Simple;

            Color lineColor = roomColors.ContainsKey(fromType) ? roomColors[fromType] : Color.gray;
            lineColor.a = 0.65f;
            img.color = lineColor;
            img.raycastTarget = false;

            // Position & rotate the rect to span from → to
            Vector2 diff = to - from;
            float distance = diff.magnitude;
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(distance, lineWidth);
            rt.anchoredPosition = from;
            rt.localRotation = Quaternion.Euler(0, 0, angle);
        }


        // ─────────────────────────────────────────────
        //  Positioning helpers
        // ─────────────────────────────────────────────

        /// <summary>
        /// Converts a RoomNode's logical position to a pixel position inside the
        /// content RectTransform. Floor 0 is at the bottom, boss floor at the top.
        /// </summary>
        private Vector2 GetNodePosition(RoomNode node)
        {
            float y = verticalPadding + node.layer * layerSpacing;
            float x = (node.xPosition - 0.5f) * columnSpread;
            return new Vector2(x, y);
        }

        // ─────────────────────────────────────────────
        //  Interaction
        // ─────────────────────────────────────────────

        private void OnNodeClicked(string nodeId)
        {
            var node = map.GetNode(nodeId);
            if (node == null) return;
            Debug.Log(MapManager.Instance);

            Debug.Log($"[MapSelectionUI] Clicked node {nodeId} — {node.roomType} (Floor {node.layer + 1})");
            if (!MapManager.Instance.LegalNode(node))
            {
                Debug.Log($"[MapSelectionUI] the node does not clickable");
            }
            else
            {
                Debug.Log($"[MapSelectionUI] advanced to layer {node.layer + 1}");
                MapManager.Instance.FloorIncrement();
                MapManager.Instance.SetNode(node);
                SummonIfEncouterNode(node);
                MapToggle();
            }
        }

        public void MapToggle()
        {
            gameObject.SetActive(!gameObject.activeSelf);
        }

        private void SummonIfEncouterNode(RoomNode node)
        {
            if (node.roomType == RoomType.Normal)
            {
                EnemyWaveManager.Instance.SummonEnemy(Entities.EnemyTier.Creep);            
            }
            else if (node.roomType == RoomType.Elite)
            {
                EnemyWaveManager.Instance.SummonEnemy(Entities.EnemyTier.EliteCreep);          
            }
            else if (node.roomType == RoomType.Boss)
            {
                EnemyWaveManager.Instance.SummonEnemy(Entities.EnemyTier.Boss);
            }
            else
            {
                Invoke(nameof(OnWaitComplete), 3f);
            }
        }

        void OnWaitComplete()
        {
            Debug.Log("[MapSelectionUI] Toggle after non fighting");
            MapToggle();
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

