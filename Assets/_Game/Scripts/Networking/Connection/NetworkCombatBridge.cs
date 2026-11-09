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
            if (scene.name == "BossWithBT_Viet" || scene.name == "WaveCombat_Viet" || scene.name.Contains("Boss") || scene.name.Contains("Wave"))
            {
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
            }
        }

        public void UnhookSceneEvents()
        {
            if (localPlayerEntity != null)
            {
                localPlayerEntity.OnHealthChanged -= HandlePlayerHealthChanged;
            }
        }

        private void HandlePlayerHealthChanged(int currentHp, int maxHp)
        {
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

            var anim = localPlayerEntity.GetComponent<EntityVisualAnimator>();
            if (anim != null)
            {
                anim.SetBaseColor(PlayerColors[slotIndex]);
            }
            else
            {
                var sr = localPlayerEntity.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = PlayerColors[slotIndex];
                    sr.sortingOrder = 1;
                }
            }

            localPlayerEntity.SetEntityInfo($"player_{LocalClientId}", $"Player {slotIndex + 1}");

            var healthUI = localPlayerEntity.GetComponentInChildren<EntityWorldHealthBarUI>();
            if (healthUI != null)
            {
                healthUI.SetEntityName($"Player {slotIndex + 1}");
            }
        }

        public void SetLocalPlayer(PlayerCombatEntity player) => localPlayerEntity = player;
        public void SetBoss(BossCombatEntity boss) => bossEntity = boss;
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
                // Remote Client gửi ServerRpc lên Host
                NetworkActionDispatcher.Instance.SendPlayCardAction(action);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Hiển thị thông báo khi hành động bị Server từ chối.
        /// </summary>
        public void NotifyActionRejected(string reason)
        {
            Debug.LogWarning($"[NetworkCombatBridge] Action Rejected by Server: {reason}");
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
            HasSnapshot = true;
            LatestSnapshot = snapshot;
            ValidateAndReconcileState(snapshot);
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

            for (int i = 0; i < enemyDtos.Length; i++)
            {
                var dto = enemyDtos[i];
                if (string.IsNullOrEmpty(dto.EntityId)) continue;

                snapshotIds.Add(dto.EntityId);

                if (!_enemies.TryGetValue(dto.EntityId, out var enemy) || enemy == null)
                {
                    // Nếu là Client, triệu hồi quái hiển thị dựa trên thông tin Snapshot từ Host
                    if (!isHost && EnemyWaveManager.Instance != null)
                    {
                        enemy = EnemyWaveManager.Instance.CreateEnemyFromDto(dto);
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
            }
        }

        private void ValidateAndReconcileBoss(BossNetworkDto bossDto, bool isHost)
        {
            if (bossDto.MaxHp <= 0 && string.IsNullOrEmpty(bossDto.EntityId)) return;

            if (bossEntity == null)
            {
                bossEntity = FindFirstObjectByType<BossCombatEntity>();
                if (bossEntity == null && !isHost && EnemyWaveManager.Instance != null && bossDto.MaxHp > 0 && bossDto.CurrentHp > 0)
                {
                    bossEntity = EnemyWaveManager.Instance.CreateBossFromDto(bossDto);
                }
            }

            if (bossEntity != null)
            {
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
                var anim = bossEntity.GetComponent<Game.Presentation.Visuals.EntityVisualAnimator>();
                if (anim != null && (bossEntity.transform.localScale == Vector3.zero || bossEntity.transform.localScale.x > 5f))
                {
                    anim.ResetVisualState();
                }

                // Đồng bộ trực tiếp HP và Break Gauge
                bossEntity.SetHealthDirectly(bossDto.CurrentHp, forceNotify: true);
                bossEntity.SetBreakGaugeDirectly(bossDto.CurrentBreakGauge, bossDto.IsBroken);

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

                    // Đặt vị trí và màu sắc theo đội hình
                    localPlayerEntity.transform.position = PartySlots[slotIndex];
                    var anim = localPlayerEntity.GetComponent<EntityVisualAnimator>();
                    if (anim != null)
                    {
                        anim.SetBaseColor(PlayerColors[slotIndex]);
                    }
                    else
                    {
                        var sr = localPlayerEntity.GetComponentInChildren<SpriteRenderer>();
                        if (sr != null)
                        {
                            sr.color = PlayerColors[slotIndex];
                            sr.sortingOrder = 1;
                        }
                    }

                    localPlayerEntity.SetEntityInfo($"player_{myClientId}", $"Player {slotIndex + 1}");

                    var healthUI = localPlayerEntity.GetComponentInChildren<EntityWorldHealthBarUI>();
                    if (healthUI != null)
                    {
                        healthUI.SetEntityName($"Player {slotIndex + 1}");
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

                    // Xác thực và điều hòa Cooldowns & Cards trong tay
                    ValidateAndReconcileHand(playerDto);
                }
                else
                {
                    // 2. REMOTE PLAYERS (Đồng đội trong phòng)
                    if (!_remotePlayers.TryGetValue(playerDto.ClientId, out var remoteVisual) || remoteVisual == null)
                    {
                        remoteVisual = SpawnRemotePlayerVisual(playerDto, slotIndex);
                    }

                    if (remoteVisual != null)
                    {
                        remoteVisual.SyncHealth(playerDto.CurrentHp, playerDto.MaxHp);
                    }
                }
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
            if (deckCtrl != null) Destroy(deckCtrl);

            var cloneSr = clone.GetComponentInChildren<SpriteRenderer>();
            if (cloneSr != null)
            {
                cloneSr.color = PlayerColors[slotIndex];
                cloneSr.sortingOrder = 1;
            }

            var remoteVisual = clone.AddComponent<RemotePlayerCombatVisual>();
            remoteVisual.Initialize(playerDto.ClientId, slotIndex, PlayerColors[slotIndex], $"Player {slotIndex + 1}");

            _remotePlayers[playerDto.ClientId] = remoteVisual;
            Debug.Log($"<color=#33ff33><b>[NetworkCombatBridge] Spawned Remote Player visual for Client {playerDto.ClientId} at Slot {slotIndex} ({spawnPos}) with color {PlayerColors[slotIndex]}.</b></color>");

            return remoteVisual;
        }

        private void ValidateAndReconcileHand(PlayerNetworkDto playerDto)
        {
            if (deckController == null || deckController.DeckSystem == null || playerDto.HandCards == null) return;

            var localHand = deckController.DeckSystem.Hand;

            // 1. Đồng bộ Cooldown cho các lá bài đang có
            foreach (var netCard in playerDto.HandCards)
            {
                for (int h = 0; h < localHand.Count; h++)
                {
                    if (localHand[h] != null && localHand[h].RuntimeInstanceId == netCard.InstanceId)
                    {
                        // Nếu lệch quá 0.15s, đồng bộ lại về giờ Server chính xác
                        if (Mathf.Abs(localHand[h].CurrentInitialCooldown - netCard.CurrentInitialCooldown) > 0.15f)
                        {
                            localHand[h].SetInitialCooldownDirectly(netCard.CurrentInitialCooldown);
                        }
                        break;
                    }
                }
            }

            // 2. Bù bài mới nếu Server có nhiều bài trên tay hơn Client cục bộ (do vừa đánh bài và Server rút lá mới)
            if (localHand.Count < playerDto.HandCards.Length)
            {
                int missingCount = playerDto.HandCards.Length - localHand.Count;
                for (int i = 0; i < missingCount; i++)
                {
                    deckController.DeckSystem.DrawCard();
                }
            }
        }

        private void ProcessCombatEvent(CombatEventDto evt)
        {
            switch (evt.EventType)
            {
                case CombatEventType.DamageDealt:
                    Debug.Log($"<color=#ff5555>[CombatEvent] {evt.SourceEntityId} dealt {evt.Value} dmg to {evt.TargetEntityId} ({evt.MetaData})</color>");

                    // Nếu SourceEntityId là Remote Player -> Kích hoạt animation tung chiêu lướt lên Boss/Enemy
                    if (!string.IsNullOrEmpty(evt.SourceEntityId) && evt.SourceEntityId.StartsWith("player_"))
                    {
                        foreach (var kvp in _remotePlayers)
                        {
                            var remoteVisual = kvp.Value;
                            if (remoteVisual != null && remoteVisual.CombatEntity != null && remoteVisual.CombatEntity.EntityId == evt.SourceEntityId)
                            {
                                ICombatEntity targetEnt = bossEntity;
                                if (!string.IsNullOrEmpty(evt.TargetEntityId))
                                {
                                    var enemyEnt = GetEnemyEntity(evt.TargetEntityId);
                                    if (enemyEnt != null) targetEnt = enemyEnt;
                                }
                                remoteVisual.TriggerCardCast(null, targetEnt);
                                break;
                            }
                        }
                    }
                    // Nếu SourceEntityId là Enemy -> Quái tấn công Player (chạy animation trên Client)
                    else if (!string.IsNullOrEmpty(evt.SourceEntityId) && evt.SourceEntityId.StartsWith("enemy_"))
                    {
                        var enemyEnt = GetEnemyEntity(evt.SourceEntityId);
                        if (enemyEnt != null)
                        {
                            ICombatEntity targetPlayer = null;
                            if (localPlayerEntity != null && localPlayerEntity.EntityId == evt.TargetEntityId)
                            {
                                targetPlayer = localPlayerEntity;
                            }
                            else
                            {
                                foreach (var kvp in _remotePlayers)
                                {
                                    if (kvp.Value != null && kvp.Value.CombatEntity != null && kvp.Value.CombatEntity.EntityId == evt.TargetEntityId)
                                    {
                                        targetPlayer = kvp.Value.CombatEntity;
                                        break;
                                    }
                                }
                            }
                            if (targetPlayer != null)
                            {
                                var anim = enemyEnt.GetComponent<EntityVisualAnimator>();
                                anim?.PlayBossAttackAnimation(targetPlayer);
                            }
                        }
                    }
                    break;

                case CombatEventType.BossBreakTriggered:
                    Debug.Log($"<color=#ffff00><b>[CombatEvent] *** BOSS BREAK GAUGE SHATTERED! 1.5x DAMAGE ACTIVE! ***</b></color>");
                    break;

                case CombatEventType.BossBreakRecovered:
                    Debug.Log($"<color=#aaaaaa>[CombatEvent] Boss recovered from Break.</color>");
                    break;

                case CombatEventType.EntityDied:
                    Debug.Log($"<color=#ff0000><b>[CombatEvent] Entity {evt.TargetEntityId} has been slain!</b></color>");
                    break;
            }
        }
    }
}
