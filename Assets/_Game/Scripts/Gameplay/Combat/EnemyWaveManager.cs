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
        private BossCombatEntity _activeBoss;
        private int _enemyIndexCounter = 0;

        public IReadOnlyList<EnemyCombatEntity> ActiveEnemies => _activeEnemies;
        public BossCombatEntity ActiveBoss => _activeBoss;
        public int ActiveEnemyCount => _activeEnemies.Count + (_activeBoss != null && _activeBoss.IsAlive ? 1 : 0);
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
            if (_activeBoss != null && _activeBoss.IsAlive) return true;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                if (_activeEnemies[i] != null && _activeEnemies[i].IsAlive)
                    return true;
            }
            return false;
        }

        public static bool HasLivingEnemyInScene()
        {
            if (Instance != null && Instance.HasLivingEnemies()) return true;

            var boss = UnityEngine.Object.FindFirstObjectByType<BossCombatEntity>();
            if (boss != null && boss.IsAlive) return true;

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
                    if (node.roomType == RoomType.Boss || FindBossData(id)?.BossId == id)
                    {
                        SummonBoss(id);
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
            else if (node.roomType == RoomType.Boss) SummonBoss();
        }

        public void RequestSummon(EnemyTier tier)
        {
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager == null || manager.IsHost;

            if (isHost)
            {
                if (tier == EnemyTier.Boss)
                {
                    SummonBoss();
                }
                else
                {
                    SummonEnemy(tier);
                }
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
        /// Triệu hồi Creep hoặc EliteCreep (EnemyCombatEntity).
        /// </summary>
        public EnemyCombatEntity SummonEnemy(EnemyTier tier, string specificDataId = null)
        {
            if (tier == EnemyTier.Boss)
            {
                SummonBoss(specificDataId);
                return null;
            }

            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager == null || manager.IsHost;

            if (!isHost)
            {
                Debug.LogWarning("[EnemyWaveManager] Chỉ Host mới có quyền triệu hồi (Summon) quái!");
                return null;
            }

            bool isStartingNewBattle = !HasLivingEnemies();

            int slotIdx = _activeEnemies.Count % SpawnPositions.Length;
            Vector3 spawnPos = SpawnPositions[slotIdx] + new Vector3(UnityEngine.Random.Range(-0.2f, 0.2f), UnityEngine.Random.Range(-0.2f, 0.2f), 0f);
            string entityId = $"enemy_{_enemyIndexCounter++}";

            EnemyDataSO data = FindEnemyData(specificDataId, tier);
            if (data == null)
            {
                Debug.LogError($"[EnemyWaveManager] Không tìm thấy EnemyDataSO cho loại {tier}!");
                return null;
            }

            EnemyCombatEntity enemyEntity = CreateEnemyInstance(data, entityId, spawnPos);
            if (enemyEntity == null) return null;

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
                data.VisualScale,
                data.EnemyId,
                data.BreakDuration,
                data.BreakMultiplier
            );

            _activeEnemies.Add(enemyEntity);

            if (isStartingNewBattle)
            {
                ResetPlayerHandsForNewBattle();
            }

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

        /// <summary>
        /// Triệu hồi Boss (BossCombatEntity) với đầy đủ Behavior Tree, Skills và Break Poise.
        /// </summary>
        public BossCombatEntity SummonBoss(string specificDataId = null)
        {
            var manager = NetworkConnectionManager.Instance;
            bool isHost = manager == null || manager.IsHost;

            if (!isHost)
            {
                Debug.LogWarning("[EnemyWaveManager] Chỉ Host mới có quyền triệu hồi Boss!");
                return null;
            }

            bool isStartingNewBattle = !HasLivingEnemies();

            BossesSO bossSo = FindBossData(specificDataId);
            if (bossSo == null)
            {
                Debug.LogError("[EnemyWaveManager] Không tìm thấy BossesSO trong bossPool!");
                return null;
            }

            Vector3 spawnPos = new Vector3(4.5f, 0.5f, 0f);
            string entityId = !string.IsNullOrEmpty(bossSo.BossId) ? bossSo.BossId : $"boss_{_enemyIndexCounter++}";

            BossCombatEntity bossEntity = CreateBossInstance(bossSo, entityId, spawnPos);
            if (bossEntity == null) return null;

            _activeBoss = bossEntity;

            if (isStartingNewBattle)
            {
                ResetPlayerHandsForNewBattle();
            }

            if (manager != null && manager.HostSession != null)
            {
                manager.HostSession.Boss.EntityId = entityId;
                manager.HostSession.Boss.BossName = !string.IsNullOrEmpty(bossSo.BossName) ? bossSo.BossName : "Boss";
                manager.HostSession.Boss.MaxHp = bossSo.BossHp > 0 ? bossSo.BossHp : 500;
                manager.HostSession.Boss.CurrentHp = manager.HostSession.Boss.MaxHp;
                manager.HostSession.Boss.MaxBreakGauge = bossSo.BossBreakGauge > 0f ? bossSo.BossBreakGauge : 40f;
                manager.HostSession.Boss.CurrentBreakGauge = manager.HostSession.Boss.MaxBreakGauge;
                manager.HostSession.Boss.IsBroken = false;
                manager.HostSession.Boss.AttackInterval = bossSo.BossAttackIntervals > 0f ? bossSo.BossAttackIntervals : 4f;
                manager.HostSession.Boss.AttackTimerRemaining = manager.HostSession.Boss.AttackInterval;
                manager.HostSession.Boss.Position = spawnPos;

                manager.HostSession.EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    entityId,
                    entityId,
                    0,
                    $"Summoned Boss {manager.HostSession.Boss.BossName}!"
                ));
            }

            if (NetworkCombatBridge.Instance != null)
            {
                NetworkCombatBridge.Instance.SetBoss(bossEntity);
            }

            if (manager != null && manager.HostSession != null)
            {
                var snapshot = manager.HostSession.GenerateSnapshot();
                NetworkCombatBridge.Instance?.ApplySnapshot(snapshot);
                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                dispatcher?.HandleServerSnapshotGenerated(snapshot);
            }

            Debug.Log($"<color=#ff3333><b>[EnemyWaveManager] Host summoned Boss {bossEntity.EntityName} (ID: {entityId}, DataId: {bossEntity.DataId}) at {spawnPos}!</b></color>");
            return bossEntity;
        }

        /// <summary>
        /// Resets every player's deck and draws a fresh starting hand with reset cooldowns when a new battle starts.
        /// </summary>
        private void ResetPlayerHandsForNewBattle()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var localDeckCtrl = FindFirstObjectByType<PlayerDeckController>();
                manager.HostSession.ResetAllPlayerHandsForNewBattle(clientId =>
                {
                    if (clientId == 0 && localDeckCtrl != null)
                    {
                        return localDeckCtrl.ResolveDeckCards();
                    }
                    return manager.ResolvePlayerDeckCards(clientId);
                });

                var hostPlayer = manager.HostSession.GetPlayer(0);
                if (localDeckCtrl != null && (hostPlayer == null || hostPlayer.DeckSystem != localDeckCtrl.DeckSystem))
                {
                    localDeckCtrl.InitializeCombatDeck();
                    if (hostPlayer != null)
                    {
                        hostPlayer.DeckSystem = localDeckCtrl.DeckSystem;
                    }
                }
            }
            else
            {
                var localDeckCtrl = FindFirstObjectByType<PlayerDeckController>();
                if (localDeckCtrl != null)
                {
                    localDeckCtrl.InitializeCombatDeck();
                }
            }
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

            var visualAnim = clone.GetComponentInChildren<EntityVisualAnimator>();
            if (visualAnim != null) visualAnim.BindCombatEntity(enemyComp);

            return enemyComp;
        }

        public EnemyCombatEntity CreateEnemyInstance(EnemyDataSO data, string entityId, Vector3 position)
        {
            EnemyTier tier = data != null ? data.EnemyTier : EnemyTier.Creep;
            var enemyComp = SpawnAndBindEntity(ResolveTemplate(tier), entityId, data?.EnemyName, position);
            if (enemyComp != null) enemyComp.Initialize(data, entityId, position);
            return enemyComp;
        }

        public BossCombatEntity CreateBossInstance(BossesSO data, string entityId, Vector3 position)
        {
            GameObject template = bossTemplate ?? ResolveTemplate(EnemyTier.Boss);
            if (template == null)
            {
                Debug.LogError("[EnemyWaveManager] Không tìm thấy bossTemplate!");
                return null;
            }

            GameObject clone = Instantiate(template, position, Quaternion.identity, transform);
            clone.name = $"Boss_{entityId}_{data?.BossName ?? "Overlord"}";

            var deckCtrl = clone.GetComponent<PlayerDeckController>();
            if (deckCtrl != null) DestroyImmediate(deckCtrl);

            var playerComp = clone.GetComponent<PlayerCombatEntity>();
            if (playerComp != null) DestroyImmediate(playerComp);

            var enemyComp = clone.GetComponent<EnemyCombatEntity>();
            if (enemyComp != null) DestroyImmediate(enemyComp);

            var bossComp = clone.GetComponent<BossCombatEntity>();
            if (bossComp == null) bossComp = clone.AddComponent<BossCombatEntity>();

            var targetReceiver = clone.GetComponent<CombatTargetReceiver>();
            if (targetReceiver != null) targetReceiver.BindCombatEntity(bossComp);

            var visualAnim = clone.GetComponentInChildren<EntityVisualAnimator>();
            if (visualAnim != null) visualAnim.BindCombatEntity(bossComp);

            var bossUI = clone.GetComponentInChildren<BossWorldUIController>(true);
            if (bossUI != null)
            {
                bossUI.BindEntity(bossComp);
                var smallBar = clone.GetComponentInChildren<EntityWorldHealthBarUI>(true);
                if (smallBar != null) smallBar.gameObject.SetActive(false);
            }

            bossComp.Initialize(data, entityId, position);
            return bossComp;
        }

        public BossCombatEntity CreateBossFromDto(BossNetworkDto dto)
        {
            Vector3 pos = new Vector3(4.5f, 0.5f, 0f);
            BossesSO bossSo = FindBossData(dto.EntityId);
            BossCombatEntity bossComp = CreateBossInstance(bossSo, dto.EntityId, pos);

            if (bossComp != null)
            {
                var btAgent = bossComp.GetComponent<Unity.Behavior.BehaviorGraphAgent>();
                if (btAgent != null) btAgent.enabled = false;

                bossComp.SetEntityInfo(dto.EntityId, dto.BossName);
                bossComp.SetHealthDirectly(dto.CurrentHp, forceNotify: true);
                bossComp.SetBreakGaugeDirectly(dto.CurrentBreakGauge, dto.IsBroken, dto.BreakStunRemaining);
                bossComp.UpdateAttackUIFromBT(dto.AttackTimerRemaining, dto.AttackInterval);

                _activeBoss = bossComp;
                if (NetworkCombatBridge.Instance != null)
                {
                    NetworkCombatBridge.Instance.SetBoss(bossComp);
                }
            }
            return bossComp;
        }

        public EnemyCombatEntity CreateEnemyFromDto(EnemyNetworkDto dto)
        {
            EnemyTier tier = (EnemyTier)dto.Tier;
            Vector3 pos = new Vector3(dto.PosX, dto.PosY, 0f);

            EnemyCombatEntity enemyComp = CreateEnemyInstance(FindEnemyData(dto.DataId, tier), dto.EntityId, pos);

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

        public void HandleBossDied(BossCombatEntity boss)
        {
            if (boss == null) return;
            if (_activeBoss == boss) _activeBoss = null;

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
            {
                manager.HostSession.Boss.CurrentHp = 0;
            }

            StartCoroutine(CleanupDeadBoss(boss, 1.5f));

            if (!HasLivingEnemyInScene())
            {
                Debug.Log("<color=#ffff00><b>[EnemyWaveManager] Boss defeated! Combat ended.</b></color>");
                OnAllEnemiesDefeated?.Invoke();
            }
        }

        private System.Collections.IEnumerator CleanupDeadBoss(BossCombatEntity boss, float delay)
        {
            yield return new WaitForSeconds(delay);

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                manager.HostSession.SetWaveCombatMode();
                var snapshot = manager.HostSession.GenerateSnapshot();
                NetworkCombatBridge.Instance?.ApplySnapshot(snapshot);
                var dispatcher = NetworkActionDispatcher.Instance != null ? NetworkActionDispatcher.Instance : FindFirstObjectByType<NetworkActionDispatcher>();
                dispatcher?.HandleServerSnapshotGenerated(snapshot);
            }

            if (NetworkCombatBridge.Instance != null && NetworkCombatBridge.Instance.BossEntity == boss)
            {
                NetworkCombatBridge.Instance.SetBoss(null);
            }

            if (boss != null && boss.gameObject != null)
            {
                Destroy(boss.gameObject);
            }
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
