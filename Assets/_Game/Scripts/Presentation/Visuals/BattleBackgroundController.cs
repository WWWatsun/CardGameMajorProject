using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using Game.Core.Map;
using Game.Gameplay.Combat;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Game.Presentation.Visuals
{
    /// <summary>
    /// Displays and cycles through the battle background sprites between each battle.
    /// Automatically fits the sprite to cover the main camera view.
    /// </summary>
    public class BattleBackgroundController : MonoBehaviour
    {
        private const string DefaultBgFolder = "Assets/_Game/Art/BG";

        public static BattleBackgroundController Instance { get; private set; }

        [Header("Renderer & Assets")]
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private List<Sprite> backgrounds = new List<Sprite>();

        [Header("Layout")]
        [SerializeField] private float backgroundZ = 5f;
        [SerializeField] private int sortingOrder = -100;
        [SerializeField] private bool fitToCamera = true;

        private int _currentIndex;
        private bool _hasStartedFirstBattle;
        private bool _pendingFallbackCycle;
        private EnemyWaveManager _subscribedWaveManager;

        public int CurrentIndex => _currentIndex;
        public IReadOnlyList<Sprite> Backgrounds => backgrounds;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            EnsureRenderer();
#if UNITY_EDITOR
            LoadDefaultBackgroundsIfEmpty();
#endif
            ApplyBackground(0);
        }

        private void OnEnable()
        {
            MapManager.OnCombatRoomEntered += HandleCombatRoomEntered;
            MapManager.OnRunReset += HandleRunReset;
            TrySubscribeWaveManager();
        }

        private void OnDisable()
        {
            MapManager.OnCombatRoomEntered -= HandleCombatRoomEntered;
            MapManager.OnRunReset -= HandleRunReset;
            UnsubscribeWaveManager();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_subscribedWaveManager == null)
            {
                TrySubscribeWaveManager();
            }

            // Fallback for standalone testing without MapManager:
            // when a new enemy/boss is spawned after the previous wave was defeated, cycle background.
            if (_pendingFallbackCycle && EnemyWaveManager.HasLivingEnemyInScene())
            {
                _pendingFallbackCycle = false;
                CycleNextBackground();
            }
        }

        private void LateUpdate()
        {
            if (fitToCamera)
            {
                FitSpriteToCamera();
            }
        }

        /// <summary>
        /// Advances to the next background in the list, wrapping around to the start.
        /// </summary>
        public void CycleNextBackground()
        {
            if (backgrounds == null || backgrounds.Count == 0) return;
            _currentIndex = (_currentIndex + 1) % backgrounds.Count;
            ApplyBackground(_currentIndex);
        }

        /// <summary>
        /// Sets the active background by index (wrapped into valid range).
        /// </summary>
        public void SetBackgroundIndex(int index)
        {
            if (backgrounds == null || backgrounds.Count == 0) return;
            int count = backgrounds.Count;
            _currentIndex = ((index % count) + count) % count;
            ApplyBackground(_currentIndex);
        }

        private void HandleCombatRoomEntered(RoomNode node)
        {
            _pendingFallbackCycle = false;

            if (backgrounds == null || backgrounds.Count == 0) return;

            if (!_hasStartedFirstBattle)
            {
                _hasStartedFirstBattle = true;
                SetBackgroundIndex(0);
                return;
            }

            CycleNextBackground();
        }

        private void HandleRunReset()
        {
            _hasStartedFirstBattle = false;
            _pendingFallbackCycle = false;
            SetBackgroundIndex(0);
        }

        private void HandleAllEnemiesDefeated()
        {
            if (MapManager.Instance == null || MapManager.Instance.CurrentRoom == null)
            {
                _pendingFallbackCycle = true;
            }
        }

        private void TrySubscribeWaveManager()
        {
            var waveMgr = EnemyWaveManager.Instance != null
                ? EnemyWaveManager.Instance
                : FindFirstObjectByType<EnemyWaveManager>();

            if (waveMgr == null || waveMgr == _subscribedWaveManager) return;

            UnsubscribeWaveManager();
            _subscribedWaveManager = waveMgr;
            _subscribedWaveManager.OnAllEnemiesDefeated += HandleAllEnemiesDefeated;
        }

        private void UnsubscribeWaveManager()
        {
            if (_subscribedWaveManager != null)
            {
                _subscribedWaveManager.OnAllEnemiesDefeated -= HandleAllEnemiesDefeated;
                _subscribedWaveManager = null;
            }
        }

        private void EnsureRenderer()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<SpriteRenderer>();
                if (targetRenderer == null)
                {
                    targetRenderer = gameObject.AddComponent<SpriteRenderer>();
                }
            }

            targetRenderer.sortingOrder = sortingOrder;
        }

        private void ApplyBackground(int index)
        {
            EnsureRenderer();
            if (backgrounds == null || backgrounds.Count == 0) return;

            int clampedIndex = Mathf.Clamp(index, 0, backgrounds.Count - 1);
            _currentIndex = clampedIndex;
            targetRenderer.sprite = backgrounds[clampedIndex];
            targetRenderer.sortingOrder = sortingOrder;

            if (fitToCamera)
            {
                FitSpriteToCamera();
            }
        }

        private void FitSpriteToCamera()
        {
            if (targetRenderer == null || targetRenderer.sprite == null) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Transform bgTransform = targetRenderer.transform;
            Vector3 spriteSize = targetRenderer.sprite.bounds.size;
            if (spriteSize.x <= 0.001f || spriteSize.y <= 0.001f) return;

            float frustumHeight;
            if (cam.orthographic)
            {
                frustumHeight = cam.orthographicSize * 2f;
            }
            else
            {
                float distance = Mathf.Abs(backgroundZ - cam.transform.position.z);
                if (distance <= 0.01f) distance = 10f;
                frustumHeight = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            }

            float frustumWidth = frustumHeight * cam.aspect;
            float scale = Mathf.Max(frustumWidth / spriteSize.x, frustumHeight / spriteSize.y);

            bgTransform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, backgroundZ);
            bgTransform.localScale = new Vector3(scale, scale, 1f);
        }

#if UNITY_EDITOR
        private void Reset()
        {
            EnsureRenderer();
            LoadDefaultBackgroundsIfEmpty(forceReload: true);
            ApplyBackground(0);
        }

        private void OnValidate()
        {
            if (backgrounds == null || backgrounds.Count == 0)
            {
                LoadDefaultBackgroundsIfEmpty();
            }
        }

        /// <summary>
        /// Loads all Sprite assets directly inside Assets/_Game/Art/BG (excluding subfolders) in natural name order.
        /// </summary>
        public void LoadDefaultBackgroundsIfEmpty(bool forceReload = false)
        {
            if (!forceReload && backgrounds != null && backgrounds.Count > 0) return;

            if (backgrounds == null)
            {
                backgrounds = new List<Sprite>();
            }
            else
            {
                backgrounds.Clear();
            }

            if (!AssetDatabase.IsValidFolder(DefaultBgFolder)) return;

            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { DefaultBgFolder });
            var entries = new List<(string path, Sprite sprite)>();

            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(assetPath)) continue;

                // Only include top-level files in DefaultBgFolder (skip Paralax subfolder)
                string dir = System.IO.Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
                if (!string.Equals(dir, DefaultBgFolder, StringComparison.OrdinalIgnoreCase)) continue;

                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sprite != null)
                {
                    entries.Add((assetPath, sprite));
                }
            }

            entries.Sort((a, b) => CompareNatural(
                System.IO.Path.GetFileNameWithoutExtension(a.path),
                System.IO.Path.GetFileNameWithoutExtension(b.path)));

            for (int i = 0; i < entries.Count; i++)
            {
                backgrounds.Add(entries[i].sprite);
            }
        }

        private static int CompareNatural(string a, string b)
        {
            var matchA = Regex.Match(a, @"^(.*?)(\d+)$");
            var matchB = Regex.Match(b, @"^(.*?)(\d+)$");
            if (matchA.Success && matchB.Success)
            {
                int prefixCmp = string.Compare(matchA.Groups[1].Value, matchB.Groups[1].Value, StringComparison.OrdinalIgnoreCase);
                if (prefixCmp != 0) return prefixCmp;
                if (int.TryParse(matchA.Groups[2].Value, out int numA) && int.TryParse(matchB.Groups[2].Value, out int numB))
                {
                    return numA.CompareTo(numB);
                }
            }
            return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
        }
#endif
    }
}
