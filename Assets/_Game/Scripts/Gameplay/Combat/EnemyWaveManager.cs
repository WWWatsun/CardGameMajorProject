using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Entites;
using Game.Core.Entities;
using Game.Core.Map;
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
    /// Hỗ trợ Pool cả EnemyDataSO (Creep/Elite) lẫn BossesSO (Boss có Skills & Break) để scale theo Map/Node/Tầng.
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

        [Header("Default Presets")]
        [SerializeField] private EnemyDataSO creepData;
        [SerializeField] private EnemyDataSO eliteCreepData;
        [SerializeField] private BossesSO bossData;

        [Header("Scalable Pools (Auto-populated from ScriptableObjects/Enemies)")]
        [SerializeField] private List<EnemyDataSO> creepPool = new List<EnemyDataSO>();
        [SerializeField] private List<EnemyDataSO> elitePool = new List<EnemyDataSO>();
        [SerializeField] private List<BossesSO> bossPool = new List<BossesSO>();

        [Header("Template")]
        [SerializeField] private GameObject enemyTemplate;
        [SerializeField] private GameObject eliteTemplate;
        [SerializeField] private GameObject bossTemplate;

        private readonly List<EnemyCombatEntity> _activeEnemies = new List<EnemyCombatEntity>();
        private int _enemyIndexCounter = 0;

        public IReadOnlyList<EnemyCombatEntity> ActiveEnemies => _activeEnemies;
        public int ActiveEnemyCount => _activeEnemies.Count;
        public int TotalSummonedCount => _enemyIndexCounter;

        public EnemyDataSO CreepData => creepData;
        public EnemyDataSO EliteCreepData => eliteCreepData;
        public BossesSO BossData => bossData;
        public IReadOnlyList<EnemyDataSO> CreepPool => creepPool;
        public IReadOnlyList<EnemyDataSO> ElitePool => elitePool;
        public IReadOnlyList<BossesSO> BossPool => bossPool;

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

        public void LoadPresetsIfMissing()
        {
#if UNITY_EDITOR
            if (creepData == null)
                creepData = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDataSO>("Assets/_Game/ScriptableObjects/Enemies/Creeps/Creep_Goblin.asset");
            if (eliteCreepData == null)
                eliteCreepData = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDataSO>("Assets/_Game/ScriptableObjects/Enemies/Elites/EliteCreep_Orc.asset");
            if (bossData == null)
                bossData = UnityEditor.AssetDatabase.LoadAssetAtPath<BossesSO>("Assets/_Game/ScriptableObjects/Enemies/Bosses/Overlord.asset");

            string[] enemyGuids = UnityEditor.AssetDatabase.FindAssets("t:EnemyDataSO", new[] { "Assets/_Game/ScriptableObjects" });
            foreach (string guid in enemyGuids)
            {
                var so = UnityEditor.AssetDatabase.LoadAssetAtPath<EnemyDataSO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (so == null) continue;
                if (so.EnemyTier == EnemyTier.Creep && !creepPool.Contains(so))
                    creepPool.Add(so);
                else if (so.EnemyTier == EnemyTier.EliteCreep && !elitePool.Contains(so))
                    elitePool.Add(so);
            }

            string[] bossGuids = UnityEditor.AssetDatabase.FindAssets("t:BossesSO", new[] { "Assets/_Game/ScriptableObjects" });
            foreach (string guid in bossGuids)
            {
                var so = UnityEditor.AssetDatabase.LoadAssetAtPath<BossesSO>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
                if (so != null && !bossPool.Contains(so))
                    bossPool.Add(so);
            }

            if (enemyTemplate == null)
                enemyTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/CombatEntity/Enemy_Template.prefab");
            if (bossTemplate == null)
                bossTemplate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/CombatEntity/BossPrefab.prefab");
#endif
            if (creepData != null && !creepPool.Contains(creepData)) creepPool.Add(creepData);
            if (eliteCreepData != null && !elitePool.Contains(eliteCreepData)) elitePool.Add(eliteCreepData);
            if (bossData != null && !bossPool.Contains(bossData)) bossPool.Add(bossData);

            if (creepData == null && creepPool.Count > 0) creepData = creepPool[0];
            if (eliteCreepData == null && elitePool.Count > 0) eliteCreepData = elitePool[0];
            if (bossData == null && bossPool.Count > 0) bossData = bossPool[0];

            if (enemyTemplate == null)
            {
                enemyTemplate = Resources.Load<GameObject>("CombatEntity/Enemy_Template");
            }
            if (bossTemplate == null)
            {
                bossTemplate = Resources.Load<GameObject>("CombatEntity/BossPrefab");
            }
        }

        public EnemyDataSO FindEnemyData(string dataId, EnemyTier fallbackTier = EnemyTier.Creep)
        {
            LoadPresetsIfMissing();
            if (!string.IsNullOrEmpty(dataId))
            {
                for (int i = 0; i < creepPool.Count; i++)
                    if (creepPool[i] != null && (creepPool[i].EnemyId == dataId || creepPool[i].name == dataId))
                        return creepPool[i];
                for (int i = 0; i < elitePool.Count; i++)
                    if (elitePool[i] != null && (elitePool[i].EnemyId == dataId || elitePool[i].name == dataId))
                        return elitePool[i];
            }
            return fallbackTier == EnemyTier.EliteCreep ? (eliteCreepData ?? creepData) : (creepData ?? eliteCreepData);
        }

        public BossesSO FindBossData(string dataId = null)
        {
            LoadPresetsIfMissing();
            if (!string.IsNullOrEmpty(dataId))
            {
                for (int i = 0; i < bossPool.Count; i++)
                    if (bossPool[i] != null && (bossPool[i].BossId == dataId || bossPool[i].name == dataId))
                        return bossPool[i];
            }
            return bossData ?? (bossPool.Count > 0 ? bossPool[0] : null);
        }

        /// <summary>
        /// Triệu hồi toàn bộ quái/boss được cấu hình cho một RoomNode trên Map.
        /// </summary>
        public void SummonEncounter(RoomNode node)
        {
            if (node == null) return;
            LoadPresetsIfMissing();

            if (node.encounterIds != null && node.encounterIds.Count > 0)
            {
                EnemyTier fallbackTier = node.roomType == RoomType.Boss ? EnemyTier.Boss
                    : (node.roomType == RoomType.Elite ? EnemyTier.EliteCreep : EnemyTier.Creep);

                for (int i = 0; i < node.encounterIds.Count; i++)
                {
                    string id = node.encounterIds[i];
                    if (FindBossData(id) != null && (node.roomType == RoomType.Boss || FindEnemyData(id, fallbackTier)?.EnemyId != id))
                    {
                        SummonEnemy(EnemyTier.Boss, id);
                    }
                    else
                    {
                        var enemySo = FindEnemyData(id, fallbackTier);
                        SummonEnemy(enemySo != null ? enemySo.EnemyTier : fallbackTier, id);
                    }
                }
                return;
            }

            if (node.roomType == RoomType.Normal) SummonEnemy(EnemyTier.Creep);
            else if (node.roomType == RoomType.Elite) SummonEnemy(EnemyTier.EliteCreep);
            else if (node.roomType == RoomType.Boss) SummonEnemy(EnemyTier.Boss);
        }

        public void RequestSummon(EnemyTier tier)
        {
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager == null || manager.IsHost;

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

        public EnemyCombatEntity SummonEnemy(EnemyTier tier, string specificDataId = null)
        {
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager == null || manager.IsHost;

            if (!isHost)
            {
                Debug.LogWarning("[EnemyWaveManager] Chỉ Host mới có quyền triệu hồi (Summon) quái!");
                return null;
            }

            int slotIdx = _activeEnemies.Count % SpawnPositions.Length;
            Vector3 spawnPos = tier == EnemyTier.Boss
                ? new Vector3(4.5f, 0.5f, 0f)
                : (SpawnPositions[slotIdx] + new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(-0.2f, 0.2f), 0f));
            string entityId = $"enemy_{_enemyIndexCounter++}";

            EnemyCombatEntity enemyEntity;
            EnemySessionState enemyState;

            if (tier == EnemyTier.Boss)
            {
                BossesSO bossSo = FindBossData(specificDataId);
                if (bossSo == null)
                {
                    Debug.LogError("[EnemyWaveManager] Không tìm thấy BossesSO trong bossPool!");
                    return null;
                }

                enemyEntity = CreateBossInstance(bossSo, entityId, spawnPos);
                if (enemyEntity == null) return null;

                enemyState = new EnemySessionState(
                    entityId,
                    !string.IsNullOrEmpty(bossSo.BossName) ? bossSo.BossName : "Boss",
                    EnemyTier.Boss,
                    bossSo.BossHp,
                    bossSo.BossAtk,
                    bossSo.BossAttackIntervals,
                    bossSo.BossBreakGauge,
                    spawnPos,
                    bossSo.TintColor,
                    bossSo.VisualScale,
                    bossSo.BossId,
                    bossSo.BossBreakDuration,
                    bossSo.BossBreakMultiplier
                );
            }
            else
            {
                EnemyDataSO data = FindEnemyData(specificDataId, tier);
                if (data == null)
                {
                    Debug.LogError($"[EnemyWaveManager] Không tìm thấy EnemyDataSO cho loại {tier}!");
                    return null;
                }

                enemyEntity = CreateEnemyInstance(data, entityId, spawnPos);
                if (enemyEntity == null) return null;

                enemyState = new EnemySessionState(
                    entityId,
                    data.EnemyName,
                    data.EnemyTier,
                    data.MaxHp,
                    data.AttackDamage,
                    data.AttackInterval,
                    data.BreakGauge,
                    spawnPos,
                    data.TintColor,
                    data.VisualScale,
                    data.EnemyId,
                    data.BreakDuration,
                    data.BreakMultiplier
                );
            }

            _activeEnemies.Add(enemyEntity);

            if (manager != null && manager.HostSession != null)
            {
                manager.HostSession.AddEnemy(enemyState);
                manager.HostSession.EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    entityId,
                    entityId,
                    0,
                    $"Summoned {enemyState.EnemyName} ({tier})!"
                ));
            }

            if (NetworkCombatBridge.Instance != null)
            {
                NetworkCombatBridge.Instance.RegisterEnemyEntity(enemyEntity);
            }

            if (manager != null && manager.HostSession != null)
            {
                var snapshot = manager.HostSession.GenerateSnapshot();
                NetworkCombatBridge.Instance?.ApplySnapshot(snapshot);
                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                dispatcher?.HandleServerSnapshotGenerated(snapshot);
            }

            Debug.Log($"<color=#ffaa00><b>[EnemyWaveManager] Host summoned {enemyEntity.EntityName} [{tier}] (ID: {entityId}, DataId: {enemyEntity.DataId}) at {spawnPos}. Active: {_activeEnemies.Count}</b></color>");
            return enemyEntity;
        }

        public EnemyDataSO GetEnemyDataForTier(EnemyTier tier)
        {
            return FindEnemyData(null, tier);
        }

        private GameObject ResolveTemplate(EnemyTier tier)
        {
            GameObject template = enemyTemplate;
            if (tier == EnemyTier.EliteCreep && eliteTemplate != null) template = eliteTemplate;
            else if (tier == EnemyTier.Boss && bossTemplate != null) template = bossTemplate;

            if (template == null)
            {
#if UNITY_EDITOR
                template = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/CombatEntity/Enemy_Template.prefab");
#endif
                if (template == null) template = Resources.Load<GameObject>("CombatEntity/Enemy_Template");
            }
            if (template == null && NetworkCombatBridge.Instance != null && NetworkCombatBridge.Instance.LocalPlayerEntity != null)
                template = NetworkCombatBridge.Instance.LocalPlayerEntity.gameObject;
            if (template == null)
            {
                var p = FindFirstObjectByType<PlayerCombatEntity>();
                if (p != null) template = p.gameObject;
            }
            return template;
        }

        private EnemyCombatEntity SpawnAndBindEntity(GameObject template, string entityId, string displayName, Vector3 position)
        {
            if (template == null)
            {
                Debug.LogError("[EnemyWaveManager] Không tìm thấy template để nhân bản quái!");
                return null;
            }

            GameObject clone = Instantiate(template, position, Quaternion.identity, transform);
            clone.name = $"Enemy_{entityId}_{displayName ?? "Unit"}";

            var deckCtrl = clone.GetComponent<PlayerDeckController>();
            if (deckCtrl != null) DestroyImmediate(deckCtrl);

            var playerComp = clone.GetComponent<PlayerCombatEntity>();
            if (playerComp != null) DestroyImmediate(playerComp);

            var oldBoss = clone.GetComponent<BossCombatEntity>();
            if (oldBoss != null) DestroyImmediate(oldBoss);

            var btAgent = clone.GetComponent<Unity.Behavior.BehaviorGraphAgent>();
            if (btAgent != null) DestroyImmediate(btAgent);

            var enemyComp = clone.GetComponent<EnemyCombatEntity>();
            if (enemyComp == null) enemyComp = clone.AddComponent<EnemyCombatEntity>();

            var targetReceiver = clone.GetComponent<CombatTargetReceiver>();
            if (targetReceiver != null) targetReceiver.BindCombatEntity(enemyComp);

            var visualAnim = clone.GetComponent<EntityVisualAnimator>();
            if (visualAnim != null) visualAnim.BindCombatEntity(enemyComp);

            var bossUI = clone.GetComponentInChildren<BossWorldUIController>(true);
            if (bossUI != null)
            {
                bossUI.BindEntity(enemyComp);
                var smallBar = clone.GetComponentInChildren<EntityWorldHealthBarUI>(true);
                if (smallBar != null) smallBar.gameObject.SetActive(false);
            }

            return enemyComp;
        }

        public EnemyCombatEntity CreateEnemyInstance(EnemyDataSO data, string entityId, Vector3 position)
        {
            EnemyTier tier = data != null ? data.EnemyTier : EnemyTier.Creep;
            var enemyComp = SpawnAndBindEntity(ResolveTemplate(tier), entityId, data?.EnemyName, position);
            if (enemyComp != null) enemyComp.Initialize(data, entityId, position);
            return enemyComp;
        }

        public EnemyCombatEntity CreateBossInstance(BossesSO data, string entityId, Vector3 position)
        {
            var enemyComp = SpawnAndBindEntity(ResolveTemplate(EnemyTier.Boss), entityId, data?.BossName, position);
            if (enemyComp != null) enemyComp.Initialize(data, entityId, position);
            return enemyComp;
        }

        public EnemyCombatEntity CreateEnemyFromDto(EnemyNetworkDto dto)
        {
            EnemyTier tier = (EnemyTier)dto.Tier;
            Vector3 pos = new Vector3(dto.PosX, dto.PosY, 0f);

            EnemyCombatEntity enemyComp = tier == EnemyTier.Boss
                ? CreateBossInstance(FindBossData(dto.DataId), dto.EntityId, pos)
                : CreateEnemyInstance(FindEnemyData(dto.DataId, tier), dto.EntityId, pos);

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
