using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Combat;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Gameplay.Combat.Visuals;
using Game.Presentation.UI;
using Game.Presentation.Visuals;
using Game.Networking.Server.Session;
using Game.Networking.Server.Validation;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;
using Game.Core.Interfaces;
using Game.Core.Inventory;
using Game.Core.UI;

namespace Game.Networking.Connection
{
    /// <summary>
    /// Cầu nối (Bridge) giữa Network Session với Scene GameObject (PlayerCombatEntity, BossCombatEntity, PlayerDeckController, UI).
    /// Tiếp nhận GameSnapshot từ Host-Server và đồng bộ trực tiếp lên GameObjects trong scene.
    /// Quản lý hiển thị các người chơi khác (Remote Players) và đồng bộ animation tung chiêu.
    /// </summary>
    public class NetworkCombatBridge : MonoBehaviour
    {
        public static NetworkCombatBridge Instance { get; private set; }

        public static readonly Vector3[] PartySlots = new Vector3[]
        {
            new Vector3(-5.4f, 1.2f, 0f),  // P1 (Slot 0 - Chủ lực/Host: Xanh Dương)
            new Vector3(-3.0f, -0.6f, 0f), // P2 (Slot 1 - Tiên phong/Client: Cam Cháy)
            new Vector3(-5.4f, -1.5f, 0f), // P3 (Slot 2 - Hỗ trợ: Tím)
            new Vector3(-3.0f, 1.8f, 0f)   // P4 (Slot 3 - Hậu vệ: Xanh Lá)
        };

        public static readonly Color[] PlayerColors = new Color[]
        {
            new Color(0.15f, 0.60f, 1.0f, 1f), // P1: XANH DƯƠNG RỰC RỠ
            new Color(1.0f, 0.40f, 0.05f, 1f), // P2: CAM CHÁY NỔI BẬT
            new Color(0.85f, 0.25f, 1.0f, 1f), // P3: TÍM NEON
            new Color(0.15f, 0.90f, 0.35f, 1f)  // P4: XANH LÁ NEON
        };

        [Header("Scene References")]
        [SerializeField] private PlayerCombatEntity localPlayerEntity;
        [SerializeField] private BossCombatEntity bossEntity;
        [SerializeField] private BossWorldUIController bossUIController;
        [SerializeField] private PlayerDeckController deckController;
        [SerializeField] private InvalidTargetBannerUI invalidBanner;

        [Header("Local Client Configuration")]
        [SerializeField] private ulong localClientId = 0;

        private readonly Dictionary<ulong, RemotePlayerCombatVisual> _remotePlayers = new Dictionary<ulong, RemotePlayerCombatVisual>();
        private readonly Dictionary<string, EnemyCombatEntity> _enemies = new Dictionary<string, EnemyCombatEntity>();
        private readonly Dictionary<string, float> _pendingPlayedCardIds = new Dictionary<string, float>();
        private const float PendingPlayCardWindowSeconds = 0.6f;
        private const int BossVictoryRewardCoins = 100;

        private bool _showVictoryDialog = false;
        private bool _victoryBtnPressed = false;
        private float _victoryShownAt = -1f;
        private bool _isApplyingSnapshot = false;
        private int _lastLocalSlotIndex = -1;
        private GUIStyle _winTitleStyle;
        private GUIStyle _winTitleShadowStyle;
        private GUIStyle _winSubStyle;
        private GUIStyle _winRewardAmountStyle;
        private GUIStyle _winRewardLabelStyle;
        private GUIStyle _winBalanceStyle;
        private GUIStyle _winBtnStyle;
        private Texture2D _winScrimTex;
        private Texture2D _winGlowTex;
        private Texture2D _winRaysTex;

        private bool _showDefeatDialog = false;
        private float _defeatShownAt = -1f;
        private Coroutine _defeatReturnCoroutine;
        private const float DefeatAutoReturnDelay = 3f;
        public bool IsDefeatDialogShown => _showDefeatDialog;

        public IReadOnlyDictionary<ulong, RemotePlayerCombatVisual> RemotePlayers => _remotePlayers;
        public IReadOnlyDictionary<string, EnemyCombatEntity> Enemies => _enemies;

        public ulong LocalClientId
        {
            get
            {
                var manager = NetworkConnectionManager.Instance;
                if (manager != null && manager.IsNetworkActive)
                {
                    return manager.LocalClientId;
                }
                return localClientId;
            }
        }
        public bool HasSnapshot { get; private set; }
        public GameSnapshotDto LatestSnapshot { get; private set; }

        public BossCombatEntity BossEntity => bossEntity;
        public PlayerCombatEntity LocalPlayerEntity => localPlayerEntity;

        public EnemyCombatEntity GetEnemyEntity(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return null;
            if (_enemies.TryGetValue(entityId, out var e)) return e;
            foreach (var kvp in _enemies)
            {
                if (kvp.Value != null && kvp.Value.EntityId.Equals(entityId, StringComparison.OrdinalIgnoreCase))
                    return kvp.Value;
            }
            return null;
        }

        public ICombatEntity GetCombatEntity(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return bossEntity;
            if (bossEntity != null && (string.Equals(bossEntity.EntityId, entityId, StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(entityId, "boss", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(entityId, "boss_1", StringComparison.OrdinalIgnoreCase)))
                return bossEntity;
            var enemy = GetEnemyEntity(entityId);
            if (enemy != null) return enemy;
            if (localPlayerEntity != null && string.Equals(localPlayerEntity.EntityId, entityId, StringComparison.OrdinalIgnoreCase))
                return localPlayerEntity;
            foreach (var kvp in _remotePlayers)
            {
                if (kvp.Value != null && kvp.Value.CombatEntity != null && string.Equals(kvp.Value.CombatEntity.EntityId, entityId, StringComparison.OrdinalIgnoreCase))
                    return kvp.Value.CombatEntity;
            }
            return null;
        }

        public void RegisterEnemyEntity(EnemyCombatEntity enemy)
        {
            if (enemy == null || string.IsNullOrEmpty(enemy.EntityId)) return;
            _enemies[enemy.EntityId] = enemy;
        }

        public void UnregisterEnemyEntity(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return;
            _enemies.Remove(entityId);
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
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
            _showVictoryDialog = false;
            _showDefeatDialog = false;
            _defeatShownAt = -1f;
            if (_defeatReturnCoroutine != null)
            {
                StopCoroutine(_defeatReturnCoroutine);
                _defeatReturnCoroutine = null;
            }

            if (scene.name == "BossWithBT_Viet" || scene.name == "WaveCombat_Viet" || scene.name.Contains("Boss") || scene.name.Contains("Wave"))
            {
                _lastLocalSlotIndex = -1;
                _pendingPlayedCardIds.Clear();
                _enemies.Clear();
                FindSceneReferencesIfMissing();
                HookSceneEvents();
                PositionAndColorLocalPlayer();
            }
        }

        private void Start()
        {
            FindSceneReferencesIfMissing();
            HookSceneEvents();
            PositionAndColorLocalPlayer();
        }

        private void OnDestroy()
        {
            UnhookSceneEvents();
        }

        public void FindSceneReferencesIfMissing()
        {
            if (localPlayerEntity == null)
            {
                var allPlayers = FindObjectsByType<PlayerCombatEntity>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var p in allPlayers)
                {
                    if (p != null && p.GetComponent<RemotePlayerCombatVisual>() == null)
                    {
                        localPlayerEntity = p;
                        break;
                    }
                }
            }
            if (bossEntity == null)
            {
                bossEntity = FindFirstObjectByType<BossCombatEntity>(FindObjectsInactive.Include);
                if (bossEntity != null)
                {
                    bossEntity.OnDeath -= HandleBossDefeated;
                    bossEntity.OnDeath += HandleBossDefeated;
                }
            }
            if (deckController == null)
            {
                deckController = FindFirstObjectByType<PlayerDeckController>(FindObjectsInactive.Include);
            }
            if (invalidBanner == null)
            {
                invalidBanner = FindFirstObjectByType<InvalidTargetBannerUI>(FindObjectsInactive.Include);
            }
            if (bossUIController == null)
            {
                bossUIController = FindFirstObjectByType<BossWorldUIController>(FindObjectsInactive.Include);
            }
        }

        public void HookSceneEvents()
        {
            if (localPlayerEntity != null)
            {
                localPlayerEntity.OnHealthChanged += HandlePlayerHealthChanged;
                localPlayerEntity.OnShieldChanged += HandlePlayerShieldChanged;
                localPlayerEntity.OnDeath -= HandleLocalPlayerDeath;
                localPlayerEntity.OnDeath += HandleLocalPlayerDeath;
            }
            if (bossEntity != null)
            {
                bossEntity.OnDeath -= HandleBossDefeated;
                bossEntity.OnDeath += HandleBossDefeated;
            }
            if (EnemyWaveManager.Instance != null)
            {
                EnemyWaveManager.Instance.OnAllEnemiesDefeated -= HandleBossDefeated;
                EnemyWaveManager.Instance.OnAllEnemiesDefeated += HandleBossDefeated;
            }
        }

        public void UnhookSceneEvents()
        {
            if (localPlayerEntity != null)
            {
                localPlayerEntity.OnHealthChanged -= HandlePlayerHealthChanged;
                localPlayerEntity.OnShieldChanged -= HandlePlayerShieldChanged;
                localPlayerEntity.OnDeath -= HandleLocalPlayerDeath;
            }
            if (bossEntity != null)
            {
                bossEntity.OnDeath -= HandleBossDefeated;
            }
            if (EnemyWaveManager.Instance != null)
            {
                EnemyWaveManager.Instance.OnAllEnemiesDefeated -= HandleBossDefeated;
            }
        }

        public static bool IsFinalMapBoss()
        {
            if (MapManager.Instance != null && MapManager.Instance.CurrentRoom != null)
            {
                var room = MapManager.Instance.CurrentRoom;
                bool isBossRoom = room.roomType == Game.Core.Map.RoomType.Boss;
                bool hasNoNextNodes = room.outNodeIds == null || room.outNodeIds.Count == 0;
                return isBossRoom && hasNoNextNodes;
            }

            var currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (currentScene.Contains("BossWithBT"))
            {
                return true;
            }

            return false;
        }

        public void TriggerVictory()
        {
            if (!IsFinalMapBoss()) return;
            if (_showVictoryDialog) return;

            _showVictoryDialog = true;
            _victoryBtnPressed = false;
            _victoryShownAt = Time.unscaledTime;
            PlayerInventoryManager.AddCoins(BossVictoryRewardCoins);
        }

        private void HandleBossDefeated()
        {
            TriggerVictory();
        }

        private static bool IsInActiveCombatScene()
        {
            var sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            return sceneName == "BossWithBT_Viet" || sceneName == "WaveCombat_Viet" || sceneName.Contains("Boss") || sceneName.Contains("Wave");
        }

        private void HandleLocalPlayerDeath()
        {
            var manager = NetworkConnectionManager.Instance;
            if ((manager == null || !manager.IsNetworkActive) && IsInActiveCombatScene())
            {
                TriggerDefeat();
            }
        }

        public void TriggerDefeat()
        {
            if (_showDefeatDialog || _showVictoryDialog) return;

            _showDefeatDialog = true;
            _defeatShownAt = Time.unscaledTime;

            var packView = Game.Presentation.UI.ViewSystem.Views.PackOpeningView.Instance;
            if (packView != null && packView.gameObject.activeInHierarchy)
            {
                packView.InstantHide();
            }
            var deckView = Game.Presentation.UI.ViewSystem.Views.DeckBuilderView.Instance;
            if (deckView != null && deckView.gameObject.activeInHierarchy)
            {
                deckView.ForceCancelAndRevertToLastSavedDeck();
            }
            if (Game.Core.Map.MapSelectionUI.Instance != null && Game.Core.Map.MapSelectionUI.Instance.IsMapOpen)
            {
                Game.Core.Map.MapSelectionUI.Instance.SetMapVisible(false, 0f);
            }

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                manager.HostSession.StopSession();
            }

            if (Application.isPlaying && isActiveAndEnabled)
            {
                if (_defeatReturnCoroutine != null)
                {
                    StopCoroutine(_defeatReturnCoroutine);
                }
                _defeatReturnCoroutine = StartCoroutine(DefeatReturnToLobbyRoutine());
            }
        }

        private System.Collections.IEnumerator DefeatReturnToLobbyRoutine()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isConnectedClient = manager != null && manager.IsClient && manager.IsNetworkActive;
            float waitSeconds = isConnectedClient ? DefeatAutoReturnDelay + 4.0f : DefeatAutoReturnDelay;

            yield return new WaitForSecondsRealtime(waitSeconds);
            if (!IsInActiveCombatScene())
            {
                _showDefeatDialog = false;
                _defeatReturnCoroutine = null;
                yield break;
            }
            ReturnToLobbyFromDefeat(forceDisconnectOnClient: isConnectedClient);
        }

        private void ReturnToLobbyFromDefeat(bool forceDisconnectOnClient = false)
        {
            _showDefeatDialog = false;
            _defeatReturnCoroutine = null;
            Game.Core.Map.MapSelectionUI.Instance?.ResetMapSession();
            MapManager.Instance?.ResetProgress();

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.IsNetworkActive)
            {
                manager.LoadNetworkScene("Lobby_Viet");
            }
            else
            {
                if (forceDisconnectOnClient)
                {
                    manager?.Disconnect();
                }
                if (Application.isPlaying)
                {
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
                }
            }
        }

        private void HandlePlayerHealthChanged(int currentHp, int maxHp)
        {
            if (_isApplyingSnapshot) return;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var p = manager.HostSession.GetPlayer(localClientId);
                if (p != null)
                {
                    p.CurrentHp = currentHp;
                    p.MaxHp = maxHp;
                }
            }
        }

        private void HandlePlayerShieldChanged(int currentShield)
        {
            if (_isApplyingSnapshot) return;
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var p = manager.HostSession.GetPlayer(localClientId);
                if (p != null)
                {
                    p.CurrentShield = currentShield;
                }
            }
        }

        public void SetLocalClientId(ulong clientId)
        {
            localClientId = clientId;
            PositionAndColorLocalPlayer();
        }

        public void PositionAndColorLocalPlayer()
        {
            if (localPlayerEntity == null)
            {
                FindSceneReferencesIfMissing();
            }
            if (localPlayerEntity == null) return;

            int slotIndex = 0;
            if (LatestSnapshot.Players != null && LatestSnapshot.Players.Length > 0)
            {
                for (int i = 0; i < LatestSnapshot.Players.Length; i++)
                {
                    if (LatestSnapshot.Players[i].ClientId == LocalClientId)
                    {
                        slotIndex = i;
                        break;
                    }
                }
            }
            else
            {
                slotIndex = Mathf.Clamp((int)LocalClientId, 0, PartySlots.Length - 1);
            }

            slotIndex = Mathf.Clamp(slotIndex, 0, PartySlots.Length - 1);
            localPlayerEntity.transform.position = PartySlots[slotIndex];

            var anim = localPlayerEntity.GetComponentInChildren<EntityVisualAnimator>();
            if (anim != null)
            {
                if (anim.transform == localPlayerEntity.transform)
                {
                    anim.SetBaseLocalPosition(localPlayerEntity.transform.localPosition);
                }
                anim.SetBaseColor(Color.white);
            }
            else
            {
                var sr = localPlayerEntity.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = Color.white;
                    sr.sortingOrder = 1;
                }
            }

            string localName = Game.Core.Settings.GameSettingsManager.GetPlayerName();
            localPlayerEntity.SetEntityInfo($"player_{LocalClientId}", localName);

            var healthUI = localPlayerEntity.GetComponentInChildren<EntityWorldHealthBarUI>();
            if (healthUI != null)
            {
                healthUI.SetEntityName(localName);
            }
        }

        public void SetLocalPlayer(PlayerCombatEntity player) => localPlayerEntity = player;
        public void SetBoss(BossCombatEntity boss)
        {
            if (bossEntity != null) bossEntity.OnDeath -= HandleBossDefeated;
            bossEntity = boss;
            if (bossEntity != null)
            {
                bossEntity.OnDeath -= HandleBossDefeated;
                bossEntity.OnDeath += HandleBossDefeated;
            }
        }
        public void SetDeckController(PlayerDeckController controller) => deckController = controller;

        /// <summary>
        /// Gửi yêu cầu chơi một thẻ bài từ Client lên Host-Server thông qua NetworkActionDispatcher hoặc HostSession.
        /// </summary>
        public bool SubmitPlayCard(string cardInstanceId, string targetEntityId = null, Vector3 targetPos = default, string cardId = null, int handIndex = -1)
        {
            var action = new PlayCardAction(cardInstanceId, targetEntityId, targetPos, 0, cardId, handIndex);
            var manager = NetworkConnectionManager.Instance;

            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                // Host xử lý trực tiếp Authoritative trên session
                bool ok = manager.HostSession.ProcessAction(action, localClientId, out var valResult);
                if (!ok)
                {
                    NotifyActionRejected(valResult.Reason);
                }
                return ok;
            }
            else if (NetworkActionDispatcher.Instance != null && NetworkActionDispatcher.Instance.IsReady)
            {
                // Remote Client gửi Broadcast lên Host và đánh dấu thẻ đang chờ Server xác nhận
                if (!string.IsNullOrEmpty(cardInstanceId))
                {
                    _pendingPlayedCardIds[cardInstanceId] = Time.unscaledTime;
                }
                NetworkActionDispatcher.Instance.SendPlayCardAction(action);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Hiển thị thông báo khi hành động bị Server từ chối và khôi phục lại bài trên tay theo trạng thái Server.
        /// </summary>
        public void NotifyActionRejected(string reason)
        {
            Debug.LogWarning($"[NetworkCombatBridge] Action Rejected by Server: {reason}");
            _pendingPlayedCardIds.Clear();

            // Rollback trạng thái bài trên tay của Remote Client về đúng Snapshot mới nhất của Server
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager != null && manager.IsHost;
            if (!isHost && HasSnapshot && LatestSnapshot.Players != null)
            {
                ulong myId = LocalClientId;
                for (int i = 0; i < LatestSnapshot.Players.Length; i++)
                {
                    if (LatestSnapshot.Players[i].ClientId == myId)
                    {
                        ValidateAndReconcileHand(LatestSnapshot.Players[i], isHost: false);
                        break;
                    }
                }
            }

            if (invalidBanner != null)
            {
                invalidBanner.Show(reason);
            }
            else if (InvalidTargetBannerUI.Instance != null)
            {
                InvalidTargetBannerUI.Instance.Show(reason);
            }
        }

        /// <summary>
        /// Khôi phục trạng thái visual và dọn dẹp bộ nhớ đệm khi ngắt kết nối mạng.
        /// </summary>
        public void ResetCombatSceneState()
        {
            HasSnapshot = false;
            LatestSnapshot = default;
            _lastLocalSlotIndex = -1;
            _pendingPlayedCardIds.Clear();
            _showVictoryDialog = false;
            _showDefeatDialog = false;
            _defeatShownAt = -1f;
            if (_defeatReturnCoroutine != null)
            {
                StopCoroutine(_defeatReturnCoroutine);
                _defeatReturnCoroutine = null;
            }

            foreach (var kvp in _remotePlayers)
            {
                if (kvp.Value != null)
                {
                    Destroy(kvp.Value.gameObject);
                }
            }
            _remotePlayers.Clear();

            if (invalidBanner != null) invalidBanner.gameObject.SetActive(false);
            Debug.Log("[NetworkCombatBridge] Combat scene state and Remote Players reset due to network disconnect.");
        }

        /// <summary>
        /// Tiếp nhận GameSnapshotDto từ Server và cập nhật các GameObject trên Scene.
        /// Server là Nguồn Chân Lý Duy Nhất (Single Source of Truth).
        /// </summary>
        public void ApplySnapshot(GameSnapshotDto snapshot)
        {
            _isApplyingSnapshot = true;
            try
            {
                HasSnapshot = true;
                LatestSnapshot = snapshot;
                ValidateAndReconcileState(snapshot);
            }
            finally
            {
                _isApplyingSnapshot = false;
            }
        }

        /// <summary>
        /// Xác thực toàn bộ dữ liệu trạng thái trận đấu với Server Snapshot (Server Authority).
        /// Server luôn là Single Source of Truth. Client tự động reconcile theo Server.
        /// </summary>
        public void ValidateAndReconcileState(GameSnapshotDto snapshot)
        {
            FindSceneReferencesIfMissing();

            var manager = NetworkConnectionManager.Instance != null ? NetworkConnectionManager.Instance : FindFirstObjectByType<NetworkConnectionManager>();
            bool isHost = manager != null && manager.IsHost;

            // 1. Xác thực và điều hòa trạng thái Boss
            ValidateAndReconcileBoss(snapshot.Boss, isHost);

            // 1.5. Xác thực và điều hòa trạng thái Quái (Creep, Elite, Boss động)
            ValidateAndReconcileEnemies(snapshot.Enemies, isHost);

            // 2. Xác thực và điều hòa trạng thái Player và Hand
            ValidateAndReconcilePlayers(snapshot.Players, isHost);

            // 3. Xử lý các sự kiện chiến đấu
            if (snapshot.Events != null)
            {
                for (int i = 0; i < snapshot.Events.Length; i++)
                {
                    ProcessCombatEvent(snapshot.Events[i]);
                }
            }
        }

        private void ValidateAndReconcileEnemies(EnemyNetworkDto[] enemyDtos, bool isHost)
        {
            if (enemyDtos == null) return;

            var snapshotIds = new HashSet<string>();
            bool hasLivingEnemy = false;

            for (int i = 0; i < enemyDtos.Length; i++)
            {
                var dto = enemyDtos[i];
                if (string.IsNullOrEmpty(dto.EntityId)) continue;
                if (dto.IsAlive && dto.CurrentHp > 0)
                {
                    hasLivingEnemy = true;
                }

                snapshotIds.Add(dto.EntityId);

                if (!_enemies.TryGetValue(dto.EntityId, out var enemy) || enemy == null)
                {
                    // Nếu là Client, triệu hồi quái hiển thị dựa trên thông tin Snapshot từ Host
                    var waveMgr = EnemyWaveManager.Instance != null ? EnemyWaveManager.Instance : FindFirstObjectByType<EnemyWaveManager>();
                    if (!isHost && waveMgr != null)
                    {
                        enemy = waveMgr.CreateEnemyFromDto(dto);
                        if (enemy != null)
                        {
                            _enemies[dto.EntityId] = enemy;
                        }
                    }
                }
                else
                {
                    // Đồng bộ HP, trạng thái sống/chết và Break Gauge
                    if (enemy.CurrentHp != dto.CurrentHp)
                    {
                        enemy.SetHealthDirectly(dto.CurrentHp, forceNotify: true);
                    }
                    if (!dto.IsAlive && enemy.IsAlive)
                    {
                        enemy.SetHealthDirectly(0, forceNotify: true);
                    }
                    enemy.SetBreakGaugeDirectly(dto.CurrentBreakGauge, dto.IsBroken);
                    if (!isHost)
                    {
                        enemy.UpdateAttackTimerFromSnapshot(dto.AttackTimerRemaining, dto.AttackInterval);
                    }
                }
            }

            // Dọn dẹp quái đã bị xóa khỏi snapshot (chỉ cần chạy trên Client)
            if (!isHost)
            {
                var toRemove = new List<string>();
                foreach (var kvp in _enemies)
                {
                    if (!snapshotIds.Contains(kvp.Key))
                    {
                        toRemove.Add(kvp.Key);
                        if (kvp.Value != null)
                        {
                            if (EnemyWaveManager.Instance != null)
                            {
                                EnemyWaveManager.Instance.UnregisterEnemyOnClient(kvp.Value);
                            }
                            Destroy(kvp.Value.gameObject, 0.5f);
                        }
                    }
                }
                foreach (var id in toRemove)
                {
                    _enemies.Remove(id);
                }

                if (hasLivingEnemy)
                {
                    var mapUi = Game.Core.Map.MapSelectionUI.Instance;
                    if (mapUi != null && (mapUi.IsMapOpen || mapUi.gameObject.activeInHierarchy))
                    {
                        mapUi.SetMapVisible(false, 0f);
                        if (Game.Presentation.UI.ViewSystem.UIViewManager.Instance != null && !string.IsNullOrEmpty(mapUi.ViewId))
                        {
                            Game.Presentation.UI.ViewSystem.UIViewManager.Instance.HideView(mapUi.ViewId);
                        }
                    }
                }
            }
        }

        private void ValidateAndReconcileBoss(BossNetworkDto bossDto, bool isHost)
        {
            if (bossDto.MaxHp <= 0 && string.IsNullOrEmpty(bossDto.EntityId)) return;

            if (bossEntity == null)
            {
                bossEntity = FindFirstObjectByType<BossCombatEntity>();
                var waveMgr = EnemyWaveManager.Instance != null ? EnemyWaveManager.Instance : FindFirstObjectByType<EnemyWaveManager>();
                if (bossEntity == null && !isHost && waveMgr != null && bossDto.MaxHp > 0 && bossDto.CurrentHp > 0)
                {
                    bossEntity = waveMgr.CreateBossFromDto(bossDto);
                }
            }

            if (bossEntity != null)
            {
                if (bossDto.MaxHp > 0 && bossDto.CurrentHp <= 0 && IsFinalMapBoss())
                {
                    TriggerVictory();
                }

                if (!isHost && bossDto.CurrentHp <= 0 && bossEntity.IsAlive)
                {
                    bossEntity.SetHealthDirectly(0, forceNotify: true);
                }

                // Đảm bảo GameObject của Boss luôn Active
                if (!bossEntity.gameObject.activeSelf)
                {
                    bossEntity.gameObject.SetActive(true);
                }

                // Nếu Server xác nhận Boss còn sống (CurrentHp > 0) nhưng cục bộ đang bị chết / ẩn visual
                if (bossDto.CurrentHp > 0 && !bossEntity.IsAlive)
                {
                    bossEntity.Revive(bossDto.CurrentHp);
                }

                // Luôn khôi phục visual scale nếu bị lệch
                var anim = bossEntity.GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
                if (anim != null && (bossEntity.transform.localScale == Vector3.zero || bossEntity.transform.localScale.x > 5f))
                {
                    anim.ResetVisualState();
                }

                // Đồng bộ trực tiếp HP và Break Gauge
                bossEntity.SetHealthDirectly(bossDto.CurrentHp, forceNotify: true);
                bossEntity.SetBreakGaugeDirectly(bossDto.CurrentBreakGauge, bossDto.IsBroken, bossDto.BreakStunRemaining);

                if (!isHost)
                {
                    bossEntity.UpdateAttackUIFromBT(bossDto.AttackTimerRemaining, bossDto.AttackInterval);
                }

                // Đồng bộ UI Overhead
                if (bossUIController == null)
                {
                    bossUIController = FindFirstObjectByType<BossWorldUIController>();
                }
                if (bossUIController != null)
                {
                    bossUIController.ForceRefreshUI(
                        bossDto.CurrentHp,
                        bossDto.MaxHp,
                        bossDto.CurrentBreakGauge,
                        bossDto.MaxBreakGauge,
                        bossDto.AttackTimerRemaining,
                        bossDto.AttackInterval
                    );
                }
            }
        }

        private void ValidateAndReconcilePlayers(PlayerNetworkDto[] players, bool isHost)
        {
            if (players == null || players.Length == 0) return;

            if (localPlayerEntity == null)
            {
                FindSceneReferencesIfMissing();
            }
            if (localPlayerEntity == null) return;

            ulong myClientId = LocalClientId;

            for (int i = 0; i < players.Length; i++)
            {
                var playerDto = players[i];
                int slotIndex = Mathf.Clamp(i, 0, PartySlots.Length - 1);

                if (playerDto.ClientId == myClientId)
                {
                    // 1. LOCAL PLAYER
                    if (localPlayerEntity == null) continue;

                    if (!localPlayerEntity.gameObject.activeSelf)
                    {
                        localPlayerEntity.gameObject.SetActive(true);
                    }

                    // Đặt vị trí và màu sắc theo đội hình (chỉ đặt lại vị trí khi đổi slot để không cắt ngang tween đánh bài)
                    var anim = localPlayerEntity.GetComponentInChildren<EntityVisualAnimator>();
                    if (_lastLocalSlotIndex != slotIndex)
                    {
                        _lastLocalSlotIndex = slotIndex;
                        localPlayerEntity.transform.position = PartySlots[slotIndex];
                        if (anim != null && anim.transform == localPlayerEntity.transform)
                        {
                            anim.SetBaseLocalPosition(localPlayerEntity.transform.localPosition);
                        }
                    }
                    if (anim != null)
                    {
                        anim.SetBaseColor(Color.white);
                    }
                    else
                    {
                        var sr = localPlayerEntity.GetComponentInChildren<SpriteRenderer>();
                        if (sr != null)
                        {
                            sr.color = Color.white;
                            sr.sortingOrder = 1;
                        }
                    }

                    string localName = !string.IsNullOrWhiteSpace(playerDto.PlayerName)
                        ? playerDto.PlayerName
                        : Game.Core.Settings.GameSettingsManager.GetPlayerName(NetworkConnectionManager.IsParrelSyncClone());
                    localPlayerEntity.SetEntityInfo($"player_{myClientId}", localName);

                    var healthUI = localPlayerEntity.GetComponentInChildren<EntityWorldHealthBarUI>();
                    if (healthUI != null)
                    {
                        healthUI.SetEntityName(localName);
                    }

                    // Nếu Server báo Player còn sống nhưng cục bộ bị chết
                    if (playerDto.CurrentHp > 0 && !localPlayerEntity.IsAlive)
                    {
                        localPlayerEntity.Revive(playerDto.CurrentHp);
                    }

                    // Khôi phục scale Player nếu bị co về zero hoặc quá nhỏ
                    if (localPlayerEntity.transform.localScale.x <= 0.05f)
                    {
                        localPlayerEntity.transform.localScale = new Vector3(1.4f, 1.4f, 1f);
                    }

                    // Đồng bộ HP của Local Player theo Authoritative Server Snapshot (cho cả Host và Client)
                    if (playerDto.CurrentHp != localPlayerEntity.CurrentHp)
                    {
                        localPlayerEntity.SetHealthDirectly(playerDto.CurrentHp, forceNotify: true);
                    }

                    // Đồng bộ Shield của Local Player theo Authoritative Server Snapshot
                    if (playerDto.CurrentShield != localPlayerEntity.Shield)
                    {
                        localPlayerEntity.SetShieldDirectly(playerDto.CurrentShield);
                    }

                    // Đảm bảo Local Player dùng đúng AnimatorController của Thủ lĩnh đã chọn
                    var localLeaderController = ResolveLeaderAnimatorController(ResolvePlayerLeaderIndex(playerDto, isLocal: true));
                    if (localLeaderController != null)
                    {
                        var localAnimator = localPlayerEntity.GetComponentInChildren<Animator>();
                        if (localAnimator == null || localAnimator.runtimeAnimatorController != localLeaderController)
                        {
                            localPlayerEntity.SetAnimatorController(localLeaderController);
                        }
                    }

                    // Xác thực và điều hòa Cooldowns & Cards trong tay
                    ValidateAndReconcileHand(playerDto, isHost);
                }
                else
                {
                    // 2. REMOTE PLAYERS (Đồng đội trong phòng)
                    string remoteName = !string.IsNullOrWhiteSpace(playerDto.PlayerName)
                        ? playerDto.PlayerName
                        : $"Player {slotIndex + 1}";

                    if (!_remotePlayers.TryGetValue(playerDto.ClientId, out var remoteVisual) || remoteVisual == null)
                    {
                        remoteVisual = SpawnRemotePlayerVisual(playerDto, slotIndex);
                    }

                    if (remoteVisual != null)
                    {
                        remoteVisual.SyncName(remoteName);
                        remoteVisual.SyncHealth(playerDto.CurrentHp, playerDto.MaxHp);
                        remoteVisual.SyncShield(playerDto.CurrentShield, playerDto.MaxHp);
                        var remoteLeaderController = ResolveLeaderAnimatorController(ResolvePlayerLeaderIndex(playerDto, isLocal: false));
                        if (remoteLeaderController != null)
                        {
                            remoteVisual.SetAnimatorController(remoteLeaderController);
                        }
                    }
                }
            }

            bool allHaveValidMaxHp = true;
            bool anyAlive = false;
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i].MaxHp <= 0)
                {
                    allHaveValidMaxHp = false;
                    break;
                }
                if (players[i].CurrentHp > 0)
                {
                    anyAlive = true;
                    break;
                }
            }

            if (allHaveValidMaxHp && !anyAlive)
            {
                TriggerDefeat();
            }
        }

        private RemotePlayerCombatVisual SpawnRemotePlayerVisual(PlayerNetworkDto playerDto, int slotIndex)
        {
            if (localPlayerEntity == null)
            {
                FindSceneReferencesIfMissing();
            }
            if (localPlayerEntity == null) return null;

            Vector3 spawnPos = PartySlots[Mathf.Clamp(slotIndex, 0, PartySlots.Length - 1)];
            GameObject clone = Instantiate(localPlayerEntity.gameObject, spawnPos, Quaternion.identity, localPlayerEntity.transform.parent);
            clone.name = $"Remote_Player_{playerDto.ClientId}";
            Vector3 scale = localPlayerEntity.transform.localScale;
            if (scale.x <= 0.05f) scale = new Vector3(1.4f, 1.4f, 1f);
            clone.transform.localScale = scale;
            clone.SetActive(true);

            // Remote Player không cần PlayerDeckController vì Remote Client tự chạy deck của riêng họ
            var deckCtrl = clone.GetComponent<PlayerDeckController>();
            if (deckCtrl != null) DestroyImmediate(deckCtrl);

            var cloneSr = clone.GetComponentInChildren<SpriteRenderer>();
            if (cloneSr != null)
            {
                cloneSr.color = Color.white;
                cloneSr.sortingOrder = 1;
            }

            string resolvedName = !string.IsNullOrWhiteSpace(playerDto.PlayerName)
                ? playerDto.PlayerName
                : $"Player {slotIndex + 1}";
            var remoteVisual = clone.AddComponent<RemotePlayerCombatVisual>();
            remoteVisual.Initialize(playerDto.ClientId, slotIndex, PlayerColors[slotIndex], resolvedName);

            int remoteLeaderIndex = ResolvePlayerLeaderIndex(playerDto, isLocal: false);
            var remoteLeaderController = ResolveLeaderAnimatorController(remoteLeaderIndex);
            if (remoteLeaderController != null)
            {
                remoteVisual.SetAnimatorController(remoteLeaderController);
            }

            _remotePlayers[playerDto.ClientId] = remoteVisual;
            Debug.Log($"<color=#33ff33><b>[NetworkCombatBridge] Spawned Remote Player visual for Client {playerDto.ClientId} at Slot {slotIndex} ({spawnPos}) with LeaderIndex={remoteLeaderIndex}.</b></color>");

            return remoteVisual;
        }

        private static int ResolvePlayerLeaderIndex(PlayerNetworkDto playerDto, bool isLocal)
        {
            if (playerDto.LeaderIndex >= 0)
            {
                return playerDto.LeaderIndex;
            }

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.PlayerSelections.TryGetValue(playerDto.ClientId, out var sel))
            {
                return sel.LeaderIndex;
            }

            if (isLocal && Game.Core.Deck.SelectedDeckHolder.SelectedLeader != null)
            {
                var decks = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDecks();
                if (decks != null)
                {
                    for (int i = 0; i < decks.Length; i++)
                    {
                        if (decks[i] != null && decks[i].LeaderCard == Game.Core.Deck.SelectedDeckHolder.SelectedLeader)
                        {
                            return i;
                        }
                    }
                }
            }

            return -1;
        }

        private static RuntimeAnimatorController ResolveLeaderAnimatorController(int leaderIndex)
        {
            if (leaderIndex < 0) return null;
            var deck = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(leaderIndex);
            return deck != null && deck.LeaderCard != null ? deck.LeaderCard.AnimatorController : null;
        }

        private void ValidateAndReconcileHand(PlayerNetworkDto playerDto, bool isHost = false)
        {
            if (deckController == null)
            {
                FindSceneReferencesIfMissing();
            }
            if (deckController == null) return;
            if (deckController.DeckSystem == null)
            {
                deckController.InitializeCombatDeck();
            }
            if (deckController.DeckSystem == null || playerDto.HandCards == null) return;

            if (!isHost && playerDto.HandCards.Length == 0 && playerDto.DrawPileCount == 0 && playerDto.DiscardPileCount == 0)
            {
                NetworkActionDispatcher.Instance?.SubmitLocalIdentityAndDeck(isReady: true);
                return;
            }

            var deckSystem = deckController.DeckSystem;
            var localHand = deckSystem.Hand;

            // Trên Host: HostSession dùng chung tham chiếu CardDeckSystem với local player nên chỉ cần đồng bộ Cooldown nếu lệch
            if (isHost)
            {
                foreach (var netCard in playerDto.HandCards)
                {
                    for (int h = 0; h < localHand.Count; h++)
                    {
                        if (localHand[h] != null && localHand[h].RuntimeInstanceId == netCard.InstanceId)
                        {
                            if (Mathf.Abs(localHand[h].CurrentInitialCooldown - netCard.CurrentInitialCooldown) > 0.15f)
                            {
                                localHand[h].SetInitialCooldownDirectly(netCard.CurrentInitialCooldown);
                            }
                            break;
                        }
                    }
                }
                return;
            }

            // Trên Remote Client: Server là Single Source of Truth cho toàn bộ danh sách bài trên tay (InstanceId, CardId, Cooldown)
            float now = Time.unscaledTime;
            var serverCardIds = new HashSet<string>();
            for (int i = 0; i < playerDto.HandCards.Length; i++)
            {
                if (!string.IsNullOrEmpty(playerDto.HandCards[i].InstanceId))
                {
                    serverCardIds.Add(playerDto.HandCards[i].InstanceId);
                }
            }

            // 1. Dọn dẹp danh sách thẻ đang chờ xác nhận (_pendingPlayedCardIds) nếu Server đã xử lý xong hoặc đã hết hạn chờ
            if (_pendingPlayedCardIds.Count > 0)
            {
                var toClear = new List<string>();
                foreach (var kvp in _pendingPlayedCardIds)
                {
                    if (!serverCardIds.Contains(kvp.Key) || (now - kvp.Value) > PendingPlayCardWindowSeconds)
                    {
                        toClear.Add(kvp.Key);
                    }
                }
                for (int i = 0; i < toClear.Count; i++)
                {
                    _pendingPlayedCardIds.Remove(toClear[i]);
                }
            }

            bool handStructureChanged = false;

            // 2. Xóa các lá bài cục bộ bị lệch (không tồn tại trong Hand của Server)
            var staleCards = new List<Game.Core.Cards.RuntimeCard>();
            for (int h = 0; h < localHand.Count; h++)
            {
                var localCard = localHand[h];
                if (localCard == null || !serverCardIds.Contains(localCard.RuntimeInstanceId))
                {
                    staleCards.Add(localCard);
                }
            }
            bool removedStaleCards = false;
            for (int i = 0; i < staleCards.Count; i++)
            {
                if (deckSystem.RemoveReconciledHandCard(staleCards[i]))
                {
                    handStructureChanged = true;
                    removedStaleCards = true;
                }
            }

            if (removedStaleCards)
            {
                deckSystem.NotifyHandReconciled(playerDto.DrawPileCount, playerDto.DiscardPileCount);
            }

            // 3. Đồng bộ Cooldown cho bài đã có hoặc thêm bài mới rút từ Server
            for (int i = 0; i < playerDto.HandCards.Length; i++)
            {
                var netCard = playerDto.HandCards[i];
                if (string.IsNullOrEmpty(netCard.InstanceId)) continue;

                // Nếu lá bài này vừa được Client đánh ra và đang chờ Server xử lý gói tin (tránh hiện tượng nháy bài do snapshot cũ trên đường truyền)
                if (_pendingPlayedCardIds.ContainsKey(netCard.InstanceId))
                {
                    continue;
                }

                Game.Core.Cards.RuntimeCard existingCard = null;
                for (int h = 0; h < localHand.Count; h++)
                {
                    if (localHand[h] != null && localHand[h].RuntimeInstanceId == netCard.InstanceId)
                    {
                        existingCard = localHand[h];
                        break;
                    }
                }

                if (existingCard != null)
                {
                    // Nếu lệch quá 0.15s, đồng bộ lại về giờ Server chính xác
                    if (Mathf.Abs(existingCard.CurrentInitialCooldown - netCard.CurrentInitialCooldown) > 0.15f)
                    {
                        existingCard.SetInitialCooldownDirectly(netCard.CurrentInitialCooldown);
                    }
                }
                else
                {
                    // Bài mới do Server rút (hoặc khôi phục sau khi bị Reject / đồng bộ đầu trận)
                    var cardData = ResolveClientCardData(netCard.CardId, netCard.CardName);
                    if (cardData != null)
                    {
                        var syncedCard = new Game.Core.Cards.RuntimeCard(cardData, netCard.InstanceId, netCard.CurrentInitialCooldown);
                        deckSystem.AddReconciledHandCard(syncedCard, triggerDrawEvent: true);
                        handStructureChanged = true;
                    }
                }
            }

            if (handStructureChanged)
            {
                deckSystem.NotifyHandReconciled(playerDto.DrawPileCount, playerDto.DiscardPileCount);
            }
        }

        private Game.Core.Cards.CardDataSO ResolveClientCardData(string cardId, string cardName)
        {
            var data = HostCombatSession.ResolveCardData(cardId, cardName, null);
            if (data != null) return data;

            if (deckController != null)
            {
                var localCards = deckController.ResolveDeckCards();
                if (localCards != null)
                {
                    for (int i = 0; i < localCards.Count; i++)
                    {
                        if (localCards[i] != null &&
                            (HostCombatSession.IsCardMatch(localCards[i], cardId) || HostCombatSession.IsCardMatch(localCards[i], cardName)))
                        {
                            return localCards[i];
                        }
                    }
                    if (localCards.Count > 0) return localCards[0];
                }
            }
            return null;
        }

        private void ProcessCombatEvent(CombatEventDto evt)
        {
            switch (evt.EventType)
            {
                case CombatEventType.DamageDealt:
                    Debug.Log($"<color=#ff5555>[CombatEvent] {evt.SourceEntityId} dealt {evt.Value} dmg to {evt.TargetEntityId} ({evt.MetaData})</color>");

                    // Kích hoạt hit shake / reaction cho entity nhận sát thương
                    if (evt.Value > 0)
                    {
                        GetCombatEntity(evt.TargetEntityId)?.Transform?.GetComponentInChildren<EntityVisualAnimator>()?.PlayHitReaction();
                    }

                    // Nếu SourceEntityId là Enemy -> Quái tấn công Player (chạy animation trên Client)
                    if (!string.IsNullOrEmpty(evt.SourceEntityId) && evt.SourceEntityId.StartsWith("enemy_"))
                    {
                        var enemyEnt = GetEnemyEntity(evt.SourceEntityId);
                        if (enemyEnt != null)
                        {
                            ICombatEntity targetPlayer = GetCombatEntity(evt.TargetEntityId);
                            if (targetPlayer != null)
                            {
                                var anim = enemyEnt.GetComponentInChildren<EntityVisualAnimator>();
                                anim?.PlayBossAttackAnimation(targetPlayer);
                            }
                        }
                    }
                    break;

                case CombatEventType.CardPlayed:
                    {
                        ICombatEntity targetEnt = GetCombatEntity(evt.TargetEntityId);
                        Game.Core.Cards.CardDataSO playedCardData = null;
                        if (!string.IsNullOrEmpty(evt.MetaData) && Game.Core.Deck.SelectedDeckHolder.Database != null)
                        {
                            Game.Core.Deck.SelectedDeckHolder.Database.TryGetCardByName(evt.MetaData, out playedCardData);
                        }

                        if (!string.IsNullOrEmpty(evt.SourceEntityId))
                        {
                            bool handledRemote = false;
                            foreach (var kvp in _remotePlayers)
                            {
                                var remoteVisual = kvp.Value;
                                if (remoteVisual != null && remoteVisual.CombatEntity != null && remoteVisual.CombatEntity.EntityId == evt.SourceEntityId)
                                {
                                    remoteVisual.TriggerCardCast(playedCardData, targetEnt);
                                    handledRemote = true;
                                    break;
                                }
                            }

                            if (!handledRemote && localPlayerEntity != null && localPlayerEntity.EntityId == evt.SourceEntityId)
                            {
                                var localAnim = localPlayerEntity.GetComponentInChildren<EntityVisualAnimator>();
                                if (localAnim != null && !localAnim.RecentlyPlayedCastAnimation(0.25f))
                                {
                                    localAnim.PlayCardCastAnimation(playedCardData, targetEnt);
                                }
                            }
                        }
                    }
                    break;

                case CombatEventType.ShieldApplied:
                    GetCombatEntity(evt.TargetEntityId)?.Transform?.GetComponentInChildren<EntityVisualAnimator>()?.PlaySupportEffectReaction(new Color(0.35f, 0.80f, 1f, 1f));
                    break;

                case CombatEventType.HealApplied:
                    GetCombatEntity(evt.TargetEntityId)?.Transform?.GetComponentInChildren<EntityVisualAnimator>()?.PlaySupportEffectReaction(new Color(0.35f, 1f, 0.45f, 1f));
                    break;

                case CombatEventType.BossBreakTriggered:
                    Debug.Log($"<color=#ffff00><b>[CombatEvent] *** BOSS BREAK GAUGE SHATTERED! 1.5x DAMAGE ACTIVE! ***</b></color>");
                    break;

                case CombatEventType.BossBreakRecovered:
                    Debug.Log($"<color=#aaaaaa>[CombatEvent] Boss recovered from Break.</color>");
                    break;

                case CombatEventType.EntityDied:
                    Debug.Log($"<color=#ff0000><b>[CombatEvent] Entity {evt.TargetEntityId} has been slain!</b></color>");
                    if (evt.MetaData == "Boss Defeated!" || 
                        (bossEntity != null && string.Equals(bossEntity.EntityId, evt.TargetEntityId, StringComparison.OrdinalIgnoreCase)) || 
                        (!string.IsNullOrEmpty(evt.TargetEntityId) && evt.TargetEntityId.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        TriggerVictory();
                    }
                    else
                    {
                        StartCoroutine(CheckCombatEnemiesDefeatedDelayed(0.3f));
                    }
                    break;
            }
        }

        private System.Collections.IEnumerator CheckCombatEnemiesDefeatedDelayed(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!Game.Gameplay.Combat.EnemyWaveManager.HasLivingEnemyInScene())
            {
                Debug.Log("<color=#ffff00><b>[NetworkCombatBridge] All enemies defeated from combat event! Triggering reward flow...</b></color>");
                Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance?.TriggerRewardPackFlow();
            }
        }

        private void EnsureVictoryStyles()
        {
            DarkFantasyGuiTheme.EnsureInitialized();

            if (_winScrimTex == null)
            {
                _winScrimTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    hideFlags = HideFlags.DontSave
                };
                Color scrim = new Color(0.02f, 0.03f, 0.06f, 0.84f);
                _winScrimTex.SetPixels(new[] { scrim, scrim, scrim, scrim });
                _winScrimTex.Apply();
            }

            if (_winGlowTex == null)
            {
                _winGlowTex = CreateRadialGlowTexture(96, new Color(0.95f, 0.72f, 0.22f, 1f));
            }

            if (_winRaysTex == null)
            {
                _winRaysTex = CreateSunburstTexture(128, new Color(1f, 0.84f, 0.34f, 1f));
            }

            if (_winTitleStyle == null)
            {
                Font titleFont = DarkFantasyGuiTheme.TitleFont;
                Font uiFont = DarkFantasyGuiTheme.UiFont;
                Font bodyFont = DarkFantasyGuiTheme.BodyFont != null ? DarkFantasyGuiTheme.BodyFont : uiFont;

                _winTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    font = titleFont,
                    fontSize = 36,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                _winTitleStyle.normal.textColor = new Color(1f, 0.89f, 0.48f, 1f);

                _winTitleShadowStyle = new GUIStyle(_winTitleStyle);
                _winTitleShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.85f);

                _winSubStyle = new GUIStyle(GUI.skin.label)
                {
                    font = uiFont,
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true
                };
                _winSubStyle.normal.textColor = new Color(0.90f, 0.93f, 0.97f, 1f);

                _winRewardLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    font = bodyFont,
                    fontSize = 12,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true
                };
                _winRewardLabelStyle.normal.textColor = new Color(0.66f, 0.72f, 0.82f, 1f);

                _winRewardAmountStyle = new GUIStyle(GUI.skin.label)
                {
                    font = titleFont != null ? titleFont : uiFont,
                    fontSize = 22,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true
                };
                _winRewardAmountStyle.normal.textColor = new Color(1f, 0.86f, 0.36f, 1f);

                _winBalanceStyle = new GUIStyle(GUI.skin.label)
                {
                    font = uiFont,
                    fontSize = 13,
                    alignment = TextAnchor.MiddleRight,
                    richText = true
                };
                _winBalanceStyle.normal.textColor = new Color(0.76f, 0.81f, 0.90f, 1f);
            }

            if (_winBtnStyle == null)
            {
                _winBtnStyle = new GUIStyle(DarkFantasyGuiTheme.PrimaryButtonStyle)
                {
                    font = DarkFantasyGuiTheme.UiFont,
                    fontSize = 16,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }

            // Re-sync button state backgrounds in case Unity cleared unpersisted textures across scene loads
            var baseBtn = DarkFantasyGuiTheme.PrimaryButtonStyle;
            if (_winBtnStyle.normal.background == null) _winBtnStyle.normal.background = baseBtn.normal.background;
            if (_winBtnStyle.hover.background == null) _winBtnStyle.hover.background = baseBtn.hover.background;
            if (_winBtnStyle.active.background == null) _winBtnStyle.active.background = baseBtn.active.background;
            if (_winBtnStyle.focused.background == null) _winBtnStyle.focused.background = baseBtn.hover.background;
        }

        private static Texture2D CreateRadialGlowTexture(int size, Color glowColor)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 2.2f);
                    tex.SetPixel(x, y, new Color(glowColor.r, glowColor.g, glowColor.b, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSunburstTexture(int size, Color rayColor)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    float angle = Mathf.Atan2(dy, dx);
                    float rays = 0.5f + 0.5f * Mathf.Cos(angle * 10f);
                    rays = Mathf.Pow(rays, 2.2f);
                    float falloff = Mathf.Pow(1f - r, 1.8f);
                    tex.SetPixel(x, y, new Color(rayColor.r, rayColor.g, rayColor.b, rays * falloff));
                }
            }
            tex.Apply();
            return tex;
        }

        private void DrawVictoryEmbers(Rect cardRect, float time, float alpha)
        {
            if (Event.current.type != EventType.Repaint) return;
            const int count = 14;
            for (int i = 0; i < count; i++)
            {
                float seed = i * 1.6180339f;
                float speed = 0.14f + (i % 4) * 0.045f;
                float life = Mathf.Repeat(time * speed + seed, 1f);
                float baseX = cardRect.x - 40f + Mathf.Repeat(seed * 237.3f, cardRect.width + 80f);
                float driftX = Mathf.Sin(time * 1.7f + seed * 6.28f) * 14f;
                float px = baseX + driftX;
                float py = cardRect.yMax + 24f - life * (cardRect.height + 110f);
                float size = 6f + (i % 3) * 4f;
                float fade = Mathf.Sin(life * Mathf.PI);

                GUI.color = new Color(1f, 0.88f, 0.44f, fade * 0.65f * alpha);
                GUI.DrawTexture(new Rect(px - size * 0.5f, py - size * 0.5f, size, size), _winGlowTex, ScaleMode.StretchToFill);
            }
        }

        private void ReturnToLobbyFromVictory()
        {
            _showVictoryDialog = false;
            _victoryBtnPressed = false;
            Game.Core.Map.MapSelectionUI.Instance?.ResetMapSession();
            MapManager.Instance?.ResetProgress();
            var manager = NetworkConnectionManager.Instance;
            if (manager != null)
            {
                manager.LoadNetworkScene("Lobby_Viet");
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene("Lobby_Viet");
            }
        }

        private static float EaseOutCubic(float x)
        {
            float c = Mathf.Clamp01(x);
            return 1f - Mathf.Pow(1f - c, 3f);
        }

        private void OnGUI()
        {
            if (_showDefeatDialog && !_showVictoryDialog)
            {
                DrawDefeatDialog();
                return;
            }

            if (!_showVictoryDialog) return;

            EnsureVictoryStyles();

            float now = Time.unscaledTime;
            float elapsed = _victoryShownAt >= 0f ? Mathf.Max(0f, now - _victoryShownAt) : 1f;
            float cardEase = EaseOutCubic(elapsed / 0.28f);
            float crestEase = EaseOutCubic((elapsed - 0.06f) / 0.28f);
            float rewardEase = EaseOutCubic((elapsed - 0.14f) / 0.28f);
            float btnEase = EaseOutCubic((elapsed - 0.22f) / 0.26f);
            float coinCountProgress = EaseOutCubic((elapsed - 0.16f) / 0.45f);
            int displayedCoins = Mathf.RoundToInt(BossVictoryRewardCoins * coinCountProgress);

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            // Fullscreen dark scrim
            GUI.color = new Color(1f, 1f, 1f, cardEase);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _winScrimTex, ScaleMode.StretchToFill);

            float width = 520f;
            float height = 352f;
            float x = (Screen.width - width) * 0.5f;
            float y = (Screen.height - height) * 0.5f + Mathf.Lerp(12f, 0f, cardEase);
            Rect cardRect = new Rect(x, y, width, height);

            float modalScale = Mathf.Lerp(0.94f, 1f, cardEase);
            Vector2 modalCenter = cardRect.center;
            GUIUtility.ScaleAroundPivot(new Vector2(modalScale, modalScale), modalCenter);

            // Floating golden embers behind/around dialog
            DrawVictoryEmbers(cardRect, now, cardEase);

            // Rotating sunburst rays + warm pulsing backlight behind top-center crest
            Vector2 crestPivot = new Vector2(modalCenter.x, cardRect.y - 2f);
            Matrix4x4 beforeRaysMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(now * 10f, crestPivot);
            GUI.color = new Color(1f, 1f, 1f, 0.16f * crestEase);
            GUI.DrawTexture(new Rect(crestPivot.x - 170f, crestPivot.y - 170f, 340f, 340f), _winRaysTex, ScaleMode.StretchToFill);
            GUI.matrix = beforeRaysMatrix;

            float glowPulse = 0.24f + 0.09f * Mathf.Sin(now * 2.2f);
            GUI.color = new Color(1f, 1f, 1f, glowPulse * cardEase);
            GUI.DrawTexture(new Rect(modalCenter.x - 165f, cardRect.y - 82f, 330f, 224f), _winGlowTex, ScaleMode.StretchToFill);

            // Main dark-fantasy framed card
            GUI.color = new Color(1f, 1f, 1f, cardEase);
            GUI.Box(cardRect, GUIContent.none, DarkFantasyGuiTheme.PanelStyle);

            // Top-center overlapping crest medallion with staggered scale
            float crestSize = 72f;
            Rect crestRect = new Rect(modalCenter.x - crestSize * 0.5f, cardRect.y - crestSize * 0.44f, crestSize, crestSize);
            Matrix4x4 beforeCrestMatrix = GUI.matrix;
            float crestScale = Mathf.Lerp(0.78f, 1f, crestEase);
            GUIUtility.ScaleAroundPivot(new Vector2(crestScale, crestScale), crestRect.center);
            GUI.color = new Color(1f, 1f, 1f, crestEase);
            GUI.Box(crestRect, GUIContent.none, DarkFantasyGuiTheme.SubPanelStyle);
            DarkFantasyGuiTheme.DrawIcon(
                new Rect(crestRect.x + 15f, crestRect.y + 15f, crestSize - 30f, crestSize - 30f),
                "trophy-cup",
                new Color(1f, 0.88f, 0.44f, crestEase));

            // Flanking laurel accents beside crest
            Color laurelTint = new Color(0.84f, 0.66f, 0.26f, 0.92f * crestEase);
            DarkFantasyGuiTheme.DrawIcon(new Rect(crestRect.x - 38f, crestRect.y + 20f, 28f, 28f), "laurel-crown", laurelTint);
            DarkFantasyGuiTheme.DrawIcon(new Rect(crestRect.xMax + 10f, crestRect.y + 20f, 28f, 28f), "laurel-crown", laurelTint);
            GUI.matrix = beforeCrestMatrix;

            // Inner content area (concentric padding: 28px)
            Rect innerRect = new Rect(cardRect.x + 28f, cardRect.y + 42f, width - 56f, height - 68f);
            GUILayout.BeginArea(innerRect);

            // Title with crisp dark bevel drop shadow
            GUI.color = new Color(1f, 1f, 1f, cardEase);
            Rect titleRect = GUILayoutUtility.GetRect(innerRect.width, 46f);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 2f, titleRect.width, titleRect.height), "CHIẾN THẮNG", _winTitleShadowStyle);
            GUI.Label(titleRect, "CHIẾN THẮNG", _winTitleStyle);

            GUILayout.Space(2f);
            GUILayout.Label("ĐÃ TIÊU DIỆT BOSS THÀNH CÔNG", _winSubStyle, GUILayout.Height(24f));

            GUILayout.Space(12f);
            DarkFantasyGuiTheme.DrawGoldDivider(2f);
            GUILayout.Space(16f + Mathf.Lerp(8f, 0f, rewardEase));

            // Concentric reward pill with staggered fade + animated coin count-up
            GUI.color = new Color(1f, 1f, 1f, rewardEase);
            GUILayout.BeginHorizontal(DarkFantasyGuiTheme.SubPanelStyle, GUILayout.Height(72f));
            GUILayout.Space(6f);

            Rect coinIconRect = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f), GUILayout.Height(36f));
            coinIconRect.y += 10f;
            DarkFantasyGuiTheme.DrawIcon(coinIconRect, "two-coins", new Color(1f, 0.85f, 0.34f, rewardEase));

            GUILayout.Space(10f);
            GUILayout.BeginVertical();
            GUILayout.Space(4f);
            GUILayout.Label("PHẦN THƯỞNG CHIẾN THẮNG", _winRewardLabelStyle, GUILayout.Height(18f));
            GUILayout.Label($"+{displayedCoins} Coin", _winRewardAmountStyle, GUILayout.Height(28f));
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical();
            GUILayout.Space(16f);
            GUILayout.Label($"Tổng: <color=#ffe27a><b>{PlayerInventoryManager.Coins:N0}</b></color>", _winBalanceStyle, GUILayout.Width(135f), GUILayout.Height(24f));
            GUILayout.EndVertical();
            GUILayout.Space(6f);
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            // Primary CTA with hover aura + 0.96 tactile press scale
            GUI.color = new Color(1f, 1f, 1f, btnEase);
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            Rect btnRect = GUILayoutUtility.GetRect(340f, 52f, GUILayout.Width(340f), GUILayout.Height(52f));
            bool isHovered = Event.current.type != EventType.Layout && btnRect.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && isHovered)
            {
                _victoryBtnPressed = true;
            }
            else if (Event.current.type == EventType.MouseUp && Event.current.button == 0)
            {
                _victoryBtnPressed = false;
            }
            bool isPressed = _victoryBtnPressed && isHovered;

            if (isHovered && Event.current.type == EventType.Repaint)
            {
                GUI.color = new Color(1f, 0.92f, 0.55f, 0.22f * btnEase);
                GUI.DrawTexture(new Rect(btnRect.x - 18f, btnRect.y - 10f, btnRect.width + 36f, btnRect.height + 20f), _winGlowTex, ScaleMode.StretchToFill);
                GUI.color = new Color(1f, 1f, 1f, btnEase);
            }

            Matrix4x4 beforeBtnMatrix = GUI.matrix;
            if (isPressed)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(0.96f, 0.96f), btnRect.center);
            }

            if (GUI.Button(btnRect, "   QUAY LẠI PHÒNG CHỜ", _winBtnStyle))
            {
                GUI.matrix = beforeBtnMatrix;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                GUI.matrix = prevMatrix;
                GUI.color = prevColor;
                ReturnToLobbyFromVictory();
                return;
            }

            if (Event.current.type == EventType.Repaint)
            {
                DarkFantasyGuiTheme.DrawIcon(
                    new Rect(btnRect.x + 22f, btnRect.y + (btnRect.height - 20f) * 0.5f, 20f, 20f),
                    "exit-door",
                    new Color(0.96f, 0.90f, 0.72f, btnEase));
            }
            GUI.matrix = beforeBtnMatrix;

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndArea();

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        private void DrawDefeatDialog()
        {
            EnsureVictoryStyles();

            float now = Time.unscaledTime;
            float elapsed = _defeatShownAt >= 0f ? Mathf.Max(0f, now - _defeatShownAt) : 0f;
            float cardEase = EaseOutCubic(elapsed / 0.25f);
            int remainingSecs = Mathf.Max(0, Mathf.CeilToInt(DefeatAutoReturnDelay - elapsed));

            Color prevColor = GUI.color;
            Matrix4x4 prevMatrix = GUI.matrix;

            GUI.color = new Color(1f, 1f, 1f, cardEase);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), _winScrimTex, ScaleMode.StretchToFill);

            float width = 520f;
            float height = 240f;
            float x = (Screen.width - width) * 0.5f;
            float y = (Screen.height - height) * 0.5f + Mathf.Lerp(12f, 0f, cardEase);
            Rect cardRect = new Rect(x, y, width, height);

            float modalScale = Mathf.Lerp(0.94f, 1f, cardEase);
            GUIUtility.ScaleAroundPivot(new Vector2(modalScale, modalScale), cardRect.center);

            GUI.color = new Color(1f, 1f, 1f, cardEase);
            GUI.Box(cardRect, GUIContent.none, DarkFantasyGuiTheme.PanelStyle);

            Rect innerRect = new Rect(cardRect.x + 28f, cardRect.y + 30f, width - 56f, height - 60f);
            GUILayout.BeginArea(innerRect);

            var defeatTitleStyle = new GUIStyle(_winTitleStyle);
            defeatTitleStyle.normal.textColor = new Color(1f, 0.36f, 0.36f, 1f);

            Rect titleRect = GUILayoutUtility.GetRect(innerRect.width, 46f);
            GUI.Label(new Rect(titleRect.x, titleRect.y + 2f, titleRect.width, titleRect.height), "THẤT BẠI", _winTitleShadowStyle);
            GUI.Label(titleRect, "THẤT BẠI", defeatTitleStyle);

            GUILayout.Space(4f);
            GUILayout.Label("TOÀN ĐỘI ĐÃ GỤC NGÃ", _winSubStyle, GUILayout.Height(24f));

            GUILayout.Space(14f);
            DarkFantasyGuiTheme.DrawGoldDivider(2f);
            GUILayout.Space(18f);

            var countdownStyle = new GUIStyle(_winSubStyle);
            countdownStyle.fontSize = 16;
            countdownStyle.normal.textColor = new Color(0.96f, 0.88f, 0.70f, 1f);
            GUILayout.Label($"Đang quay về phòng chờ sau {remainingSecs}s...", countdownStyle, GUILayout.Height(28f));

            GUILayout.EndArea();

            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }
    }
}
