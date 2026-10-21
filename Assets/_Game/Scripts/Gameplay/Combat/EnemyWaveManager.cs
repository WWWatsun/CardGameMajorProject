using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Entities;
using Game.Gameplay.Combat.Entities;
using Game.Networking.Connection;
using Game.Networking.Server.Session;
using Game.Networking.Shared.DTOs;
using Game.Presentation.UI;
using Game.Presentation.Visuals;

namespace Game.Gameplay.Combat
{
    /// <summary>
    /// Quản lý việc triệu hồi (Summon) và vòng đời của quái (Creep, Elite Creep, Boss) trong trận đấu.
    /// Việc sinh quái được quản lý Authoritative bởi Host.
    /// </summary>
    public class EnemyWaveManager : MonoBehaviour
    {
        public static EnemyWaveManager Instance { get; private set; }

        public static readonly Vector3[] SpawnPositions = new Vector3[]
        {
            new Vector3(4.0f, 1.2f, 0f),   // Slot 0 (trên phải)
            new Vector3(3.0f, -0.6f, 0f),  // Slot 1 (giữa phải)
            new Vector3(4.5f, -1.8f, 0f),  // Slot 2 (dưới phải)
            new Vector3(5.8f, 1.8f, 0f),   // Slot 3 (xa trên)
            new Vector3(5.8f, -0.6f, 0f),  // Slot 4 (xa giữa)
            new Vector3(2.5f, 1.8f, 0f),   // Slot 5 (gần trên)
        };

        [Header("Enemy Presets")]
        [SerializeField] private EnemyDataSO creepData;
        [SerializeField] private EnemyDataSO eliteCreepData;
        [SerializeField] private EnemyDataSO bossData;

        [Header("Template")]
        [SerializeField] private GameObject enemyTemplate;

        private readonly List<EnemyCombatEntity> _activeEnemies = new List<EnemyCombatEntity>();
        private int _enemyIndexCounter = 0;

        public IReadOnlyList<EnemyCombatEntity> ActiveEnemies => _activeEnemies;
        public int ActiveEnemyCount => _activeEnemies.Count;
        public int TotalSummonedCount => _enemyIndexCounter;

        public event Action OnAllEnemiesDefeated;

        public bool HasLivingEnemies()
        {
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                if (_activeEnemies[i] != null && _activeEnemies[i].IsAlive)
                    return true;
            }
            return false;
        }

        public static bool HasLivingEnemyInScene()
        {
            var boss = UnityEngine.Object.FindFirstObjectByType<BossCombatEntity>();
            if (boss != null && boss.IsAlive) return true;

            if (Instance != null && Instance.HasLivingEnemies()) return true;

            var enemies = UnityEngine.Object.FindObjectsByType<EnemyCombatEntity>(FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null && enemies[i].IsAlive) return true;
            }

            return false;
        }

        public EnemyDataSO CreepData => creepData;
        public EnemyDataSO EliteCreepData => eliteCreepData;
        public EnemyDataSO BossData => bossData;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(this);
                return;
            }

            LoadPresetsIfMissing();
        }

        private void LoadPresetsIfMissing()
        {
#if UNITY_EDITOR
            if (creepData == null)
                creepData = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDataSO>("Assets/_Game/ScriptableObjects/Enemies/Creep_Goblin.asset");
            if (eliteCreepData == null)
                eliteCreepData = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDataSO>("Assets/_Game/ScriptableObjects/Enemies/EliteCreep_Orc.asset");
            if (bossData == null)
                bossData = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDataSO>("Assets/_Game/ScriptableObjects/Enemies/Boss_Dragon.asset");
            if (enemyTemplate == null)
                enemyTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/CombatEntity/Enemy_Template.prefab");
#endif
            if (enemyTemplate == null)
            {
                enemyTemplate = Resources.Load<GameObject>("CombatEntity/Enemy_Template");
            }
        }

        private void Start()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isNetworkActive = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            bool isHost = !isNetworkActive || (manager != null && manager.IsHost);

            if (isHost && _activeEnemies.Count == 0 && !HasLivingEnemyInScene())
            {
                //SummonEnemy(EnemyTier.Creep);
            }
        }

        /// <summary>
        /// Triệu hồi kẻ địch theo Tier. Chỉ Host mới có quyền gọi hàm này.
        /// </summary>
        /// <summary>
        /// Yêu cầu triệu hồi quái. Nếu là Host hoặc Offline -> triệu hồi trực tiếp. Nếu là Client -> gửi ServerRpc lên Host.
        /// </summary>
        public void RequestSummon(EnemyTier tier)
        {
            var manager = NetworkConnectionManager.Instance;
            bool isNetworkActive = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            bool isHost = !isNetworkActive || (manager != null && manager.IsHost);

            if (isHost)
            {
                SummonEnemy(tier);
            }
            else
            {
                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                if (dispatcher != null)
                {
                    dispatcher.RequestSummonEnemy((int)tier);
                }
                else
                {
                    Debug.LogWarning("[EnemyWaveManager] Không tìm thấy NetworkActionDispatcher để gửi yêu cầu triệu hồi lên Host.");
                }
            }
        }

        /// <summary>
        /// Triệu hồi kẻ địch theo Tier. Chỉ Host mới có quyền gọi hàm này.
        /// </summary>
        public EnemyCombatEntity SummonEnemy(EnemyTier tier)
        {
            var manager = NetworkConnectionManager.Instance;
            bool isNetworkActive = Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsListening;
            bool isHost = !isNetworkActive || (manager != null && manager.IsHost);

            if (!isHost)
            {
                Debug.LogWarning("[EnemyWaveManager] Chỉ Host mới có quyền triệu hồi (Summon) quái!");
                return null;
            }

            EnemyDataSO data = GetEnemyDataForTier(tier);
            if (data == null)
            {
                Debug.LogError($"[EnemyWaveManager] Không tìm thấy dữ liệu cấu hình cho quái loại {tier}!");
                return null;
            }

            int slotIdx = _activeEnemies.Count % SpawnPositions.Length;
            Vector3 spawnPos = SpawnPositions[slotIdx];
            // Thêm chút độ lệch nếu vị trí đang trùng
            spawnPos += new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(-0.2f, 0.2f), 0f);

            string entityId = $"enemy_{_enemyIndexCounter++}";

            EnemyCombatEntity enemyEntity = CreateEnemyInstance(data, entityId, spawnPos);
            if (enemyEntity == null)
            {
                Debug.LogError("[EnemyWaveManager] Không thể tạo GameObject cho quái!");
                return null;
            }

            _activeEnemies.Add(enemyEntity);

            // Đăng ký vào Host Session State để quản lý authoritative
            if (manager != null && manager.HostSession != null)
            {
                var enemyState = new EnemySessionState(
                    entityId,
                    data.EnemyName,
                    data.EnemyTier,
                    data.MaxHp,
                    data.AttackDamage,
                    data.AttackInterval,
                    data.BreakGauge,
                    spawnPos,
                    data.TintColor,
                    data.VisualScale
                );
                manager.HostSession.AddEnemy(enemyState);

                // Phát sinh sự kiện triệu hồi
                manager.HostSession.EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    entityId,
                    entityId,
                    0,
                    $"Summoned {data.EnemyName} ({tier})!"
                ));
            }

            // Đăng ký vào NetworkCombatBridge cục bộ
            if (NetworkCombatBridge.Instance != null)
            {
                NetworkCombatBridge.Instance.RegisterEnemyEntity(enemyEntity);
            }

            // Phát sóng snapshot tức thời tới tất cả client để client sinh quái ngay lập tức
            if (manager != null && manager.HostSession != null)
            {
                var snapshot = manager.HostSession.GenerateSnapshot();
                NetworkCombatBridge.Instance?.ApplySnapshot(snapshot);
                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                dispatcher?.HandleServerSnapshotGenerated(snapshot);
            }

            Debug.Log($"<color=#ffaa00><b>[EnemyWaveManager] Host summoned {data.EnemyName} [{tier}] (ID: {entityId}) at {spawnPos}. Active enemies: {_activeEnemies.Count}</b></color>");

            return enemyEntity;
        }

        public EnemyDataSO GetEnemyDataForTier(EnemyTier tier)
        {
            LoadPresetsIfMissing();
            switch (tier)
            {
                case EnemyTier.Creep: return creepData;
                case EnemyTier.EliteCreep: return eliteCreepData;
                case EnemyTier.Boss: return bossData;
                default: return creepData;
            }
        }

        /// <summary>
        /// Tạo GameObject quái vật từ Template hoặc Local Player entity mẫu trong Scene.
        /// </summary>
        public EnemyCombatEntity CreateEnemyInstance(EnemyDataSO data, string entityId, Vector3 position)
        {
            GameObject template = enemyTemplate;
            if (template == null)
            {
#if UNITY_EDITOR
                template = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/CombatEntity/Enemy_Template.prefab");
#endif
                if (template == null)
                {
                    template = Resources.Load<GameObject>("CombatEntity/Enemy_Template");
                }
            }

            if (template == null && NetworkCombatBridge.Instance != null && NetworkCombatBridge.Instance.LocalPlayerEntity != null)
            {
                template = NetworkCombatBridge.Instance.LocalPlayerEntity.gameObject;
            }
            if (template == null)
            {
                var p = FindFirstObjectByType<PlayerCombatEntity>();
                if (p != null) template = p.gameObject;
            }

            if (template == null)
            {
                Debug.LogError("[EnemyWaveManager] Không tìm thấy template để nhân bản quái!");
                return null;
            }

            GameObject clone = Instantiate(template, position, Quaternion.identity, transform);
            clone.name = $"Enemy_{entityId}_{data?.EnemyName ?? "Unit"}";

            // Gỡ bỏ Player-specific components
            var deckCtrl = clone.GetComponent<PlayerDeckController>();
            if (deckCtrl != null)
            {
                DestroyImmediate(deckCtrl);
            }

            var playerComp = clone.GetComponent<PlayerCombatEntity>();
            if (playerComp != null)
            {
                DestroyImmediate(playerComp);
            }

            var enemyComp = clone.GetComponent<EnemyCombatEntity>();
            if (enemyComp == null) enemyComp = clone.AddComponent<EnemyCombatEntity>();

            // Cấu hình CombatTargetReceiver để nhận bài kéo thả từ người chơi
            var targetReceiver = clone.GetComponent<CombatTargetReceiver>();
            if (targetReceiver != null)
            {
                targetReceiver.BindCombatEntity(enemyComp);
            }

            var visualAnim = clone.GetComponent<EntityVisualAnimator>();
            if (visualAnim != null)
            {
                visualAnim.BindCombatEntity(enemyComp);
            }

            enemyComp.Initialize(data, entityId, position);
            return enemyComp;
        }

        /// <summary>
        /// Tạo GameObject quái vật từ thông tin DTO nhận từ Host Snapshot (dành cho Client).
        /// </summary>
        public EnemyCombatEntity CreateEnemyFromDto(EnemyNetworkDto dto)
        {
            EnemyDataSO data = GetEnemyDataForTier((EnemyTier)dto.Tier);
            Vector3 pos = new Vector3(dto.PosX, dto.PosY, 0f);

            EnemyCombatEntity enemyComp = CreateEnemyInstance(data, dto.EntityId, pos);
            if (enemyComp != null)
            {
                enemyComp.SetEntityInfo(dto.EntityId, dto.EnemyName);
                enemyComp.SetHealthDirectly(dto.CurrentHp, forceNotify: true);
                enemyComp.SetBreakGaugeDirectly(dto.CurrentBreakGauge, dto.IsBroken);

                if (!_activeEnemies.Contains(enemyComp))
                {
                    _activeEnemies.Add(enemyComp);
                }
                if (NetworkCombatBridge.Instance != null)
                {
                    NetworkCombatBridge.Instance.RegisterEnemyEntity(enemyComp);
                }
            }
            return enemyComp;
        }

        public void UnregisterEnemyOnClient(EnemyCombatEntity enemy)
        {
            if (enemy == null) return;
            _activeEnemies.Remove(enemy);
        }

        public void HandleEnemyDied(EnemyCombatEntity enemy)
        {
            if (enemy == null) return;

            _activeEnemies.Remove(enemy);

            // Cập nhật trạng thái chết trên Server session để Snapshot phát sóng IsAlive = false cho các Client
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var s = manager.HostSession.FindEnemyByEntityId(enemy.EntityId);
                if (s != null) s.CurrentHp = 0;
            }

            StartCoroutine(CleanupDeadEnemy(enemy, 1.2f));

            if (!HasLivingEnemyInScene())
            {
                Debug.Log("<color=#ffff00><b>[EnemyWaveManager] All enemy entities defeated! Combat ended.</b></color>");
                OnAllEnemiesDefeated?.Invoke();
            }
        }

        private System.Collections.IEnumerator CleanupDeadEnemy(EnemyCombatEntity enemy, float delay)
        {
            yield return new WaitForSeconds(delay);

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && enemy != null)
            {
                manager.HostSession.RemoveEnemy(enemy.EntityId);
                var snapshot = manager.HostSession.GenerateSnapshot();
                NetworkCombatBridge.Instance?.ApplySnapshot(snapshot);
                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                dispatcher?.HandleServerSnapshotGenerated(snapshot);
            }

            if (NetworkCombatBridge.Instance != null && enemy != null)
            {
                NetworkCombatBridge.Instance.UnregisterEnemyEntity(enemy.EntityId);
            }

            if (enemy != null && enemy.gameObject != null)
            {
                Destroy(enemy.gameObject);
            }
        }
    }
}
