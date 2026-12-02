using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core.Deck;
using Game.Core.Map;
using Game.Presentation.UI.ViewSystem.Views;

namespace Game.Presentation.UI.ViewSystem
{
    /// <summary>
    /// Runtime bootstrapper for the combat scene.
    /// Ensures that PlayerRunInventory, UIViewManager, and all registered Views
    /// (PackOpeningView, DeckBuilderView, MapSelectionView) exist and are hooked up.
    /// </summary>
    public class CombatViewSystemBootstrapper : MonoBehaviour
    {
        private static CombatViewSystemBootstrapper _instance;
        public static CombatViewSystemBootstrapper Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<CombatViewSystemBootstrapper>();
                    if (_instance == null && Application.isPlaying)
                    {
                        var go = new GameObject("[Combat_View_System_Bootstrapper]");
                        _instance = go.AddComponent<CombatViewSystemBootstrapper>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        private bool _isSubscribedToWaveManager = false;
        private bool _isRewardFlowActive = false;

        public bool IsRewardFlowActive => _isRewardFlowActive;

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(gameObject);
                }
            }
            else if (_instance != this)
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
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnsubscribeFromWaveManager();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            UnsubscribeFromWaveManager();
        }

        private void Start()
        {
            EnsureSystemsForActiveScene();
        }

        private void Update()
        {
            if (!_isSubscribedToWaveManager)
            {
                SubscribeToWaveManager();
            }

            if (MapSelectionUI.Instance != null
                && MapSelectionUI.Instance.HasActiveTimerSession
                && !MapSelectionUI.Instance.gameObject.activeInHierarchy)
            {
                MapSelectionUI.Instance.TickActiveTimerInBackground();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            UnsubscribeFromWaveManager();
            _isRewardFlowActive = false;
            EnsureSystemsForActiveScene();
        }

        private void SubscribeToWaveManager()
        {
            if (_isSubscribedToWaveManager) return;
            var waveMgr = Game.Gameplay.Combat.EnemyWaveManager.Instance != null 
                ? Game.Gameplay.Combat.EnemyWaveManager.Instance 
                : FindFirstObjectByType<Game.Gameplay.Combat.EnemyWaveManager>();

            if (waveMgr != null)
            {
                waveMgr.OnAllEnemiesDefeated -= HandleAllEnemiesDefeated;
                waveMgr.OnAllEnemiesDefeated += HandleAllEnemiesDefeated;
                _isSubscribedToWaveManager = true;
                Debug.Log("<color=#55ff88>[CombatViewSystemBootstrapper] Subscribed to EnemyWaveManager.OnAllEnemiesDefeated.</color>");
            }
        }

        private void UnsubscribeFromWaveManager()
        {
            var waveMgr = Game.Gameplay.Combat.EnemyWaveManager.Instance != null 
                ? Game.Gameplay.Combat.EnemyWaveManager.Instance 
                : FindFirstObjectByType<Game.Gameplay.Combat.EnemyWaveManager>();

            if (waveMgr != null)
            {
                waveMgr.OnAllEnemiesDefeated -= HandleAllEnemiesDefeated;
            }
            _isSubscribedToWaveManager = false;
        }

        public void TriggerRewardPackFlow()
        {
            HandleAllEnemiesDefeated();
        }

        public void ResetRewardFlowFlag()
        {
            _isRewardFlowActive = false;
        }

        private void HandleAllEnemiesDefeated()
        {
            if (_isRewardFlowActive)
            {
                Debug.Log("[CombatViewSystemBootstrapper] Reward flow is already active, ignoring duplicate trigger.");
                return;
            }

            // Nếu là Boss cuối và không còn node nào phía sau trong map -> Để NetworkCombatBridge xử lý Victory
            if (Game.Networking.Connection.NetworkCombatBridge.IsFinalMapBoss())
            {
                Debug.Log("[CombatViewSystemBootstrapper] Final boss defeated! Victory screen handled by NetworkCombatBridge.");
                return;
            }

            _isRewardFlowActive = true;
            Debug.Log("<color=#55ff55><b>[CombatViewSystemBootstrapper] All enemies defeated! Awarding 1 Booster Pack to player...</b></color>");
            StartCoroutine(ShowRewardPackRoutine());
        }

        private IEnumerator ShowRewardPackRoutine()
        {
            Debug.Log("<color=#55ff88><b>[CombatViewSystemBootstrapper] ShowRewardPackRoutine started! Waiting 1s for combat cleanup...</b></color>");
            yield return new WaitForSeconds(1.0f);

            // Hide Map if open
            MapSelectionUI.Instance?.SetMapVisible(false);

            EnsureSystemsForActiveScene(initializeMap: false);

            // Ensure PackOpeningView exists and is registered in UIViewManager
            var uiMgr = UIViewManager.Instance != null ? UIViewManager.Instance : FindFirstObjectByType<UIViewManager>();
            var packView = PackOpeningView.Instance != null ? PackOpeningView.Instance : FindFirstObjectByType<PackOpeningView>(FindObjectsInactive.Include);
            if (uiMgr != null && packView != null)
            {
                uiMgr.RegisterView(packView);
            }

            Debug.Log("<color=#55ff88><b>[CombatViewSystemBootstrapper] Displaying PackOpeningView now!</b></color>");

            var payload = new PackOpeningPayload
            {
                IsShop = false,
                Title = "PHẦN THƯỞNG CHIẾN THẮNG: MỞ GÓI BÀI"
            };

            if (uiMgr != null)
            {
                uiMgr.ShowView("PackOpeningView", payload);
            }
            else if (packView != null)
            {
                packView.Show(payload);
            }
            else
            {
                UIEventBus.ShowView("PackOpeningView", payload);
            }

            MapSelectionUI.Instance?.StartBackgroundTimerSessionIfNotActive(30f);
        }

        private bool IsCombatSceneActiveOrLoaded(out Scene combatScene)
        {
            combatScene = default;
            var active = SceneManager.GetActiveScene();
            if (IsCombatSceneName(active.name))
            {
                combatScene = active;
                return true;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc.isLoaded && IsCombatSceneName(sc.name))
                {
                    combatScene = sc;
                    return true;
                }
            }

            return false;
        }

        private static bool IsCombatSceneName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name == "WaveCombat_Viet" || name == "BossWithBT_Viet" || name.Contains("Combat") || name.Contains("Wave");
        }

        public void EnsureSystemsForActiveScene(bool initializeMap = true)
        {
            if (!IsCombatSceneActiveOrLoaded(out var combatScene))
            {
                // Not in combat scene (e.g. in Lobby)
                PlayerRunInventory.Instance?.ResetInventory();
                return;
            }

            if (SceneManager.GetActiveScene() != combatScene)
            {
                SceneManager.SetActiveScene(combatScene);
            }

            // 1. Ensure PlayerRunInventory
            if (PlayerRunInventory.Instance == null)
            {
                var invObj = new GameObject("[Player_Run_Inventory]");
                invObj.AddComponent<PlayerRunInventory>();
            }
            PlayerRunInventory.Instance?.EnsureInitializedWithStartingDeck();

            // 2. Ensure UIViewManager
            var uiMgr = UIViewManager.Instance != null ? UIViewManager.Instance : FindFirstObjectByType<UIViewManager>();
            if (uiMgr == null)
            {
                var canvas = GameObject.Find("CombatCanvas")?.GetComponent<Canvas>() ?? FindFirstObjectByType<Canvas>();
                if (canvas != null)
                {
                    var mgrObj = new GameObject("[UI_View_Manager]", typeof(RectTransform), typeof(UIViewManager));
                    mgrObj.transform.SetParent(canvas.transform, false);
                    uiMgr = mgrObj.GetComponent<UIViewManager>();
                    uiMgr.EnsureLayers();
                }
            }

            // 3. Ensure PackOpeningView
            var packView = PackOpeningView.Instance != null ? PackOpeningView.Instance : FindFirstObjectByType<PackOpeningView>(FindObjectsInactive.Include);
            if (packView == null && uiMgr != null)
            {
                var screenLayer = uiMgr.GetLayerTransform(UILayer.Screen);
                var targetParent = screenLayer != null ? screenLayer : uiMgr.transform;
                GameObject packPrefab = Resources.Load<GameObject>("UI/Views/PackOpeningView");
#if UNITY_EDITOR
                if (packPrefab == null)
                {
                    packPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/ViewSystem/PackOpeningView.prefab");
                }
#endif
                if (packPrefab != null)
                {
                    var packObj = Instantiate(packPrefab, targetParent);
                    packObj.name = "PackOpeningView";
                    packView = packObj.GetComponent<PackOpeningView>();
                }
                else
                {
                    var packObj = new GameObject("PackOpeningView", typeof(RectTransform), typeof(CanvasGroup), typeof(PackOpeningView));
                    packObj.transform.SetParent(targetParent, false);
                    packView = packObj.GetComponent<PackOpeningView>();
                }
                if (packView != null) packView.gameObject.SetActive(false);
            }
            if (packView != null && uiMgr != null)
            {
                uiMgr.RegisterView(packView);
            }

            // 4. Ensure DeckBuilderView
            var deckView = DeckBuilderView.Instance != null ? DeckBuilderView.Instance : FindFirstObjectByType<DeckBuilderView>(FindObjectsInactive.Include);
            if (deckView == null && uiMgr != null)
            {
                var screenLayer = uiMgr.GetLayerTransform(UILayer.Screen);
                var targetParent = screenLayer != null ? screenLayer : uiMgr.transform;
                GameObject deckPrefab = Resources.Load<GameObject>("UI/Views/DeckBuilderView");
#if UNITY_EDITOR
                if (deckPrefab == null)
                {
                    deckPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/UI/ViewSystem/DeckBuilderView.prefab");
                }
#endif
                if (deckPrefab != null)
                {
                    var deckObj = Instantiate(deckPrefab, targetParent);
                    deckObj.name = "DeckBuilderView";
                    deckView = deckObj.GetComponent<DeckBuilderView>();
                }
                if (deckView != null) deckView.gameObject.SetActive(false);
            }
            if (deckView != null && uiMgr != null)
            {
                uiMgr.RegisterView(deckView);
            }

            // 5. Ensure MapSelectionUI / NodeSelectionView
            var mapUI = MapSelectionUI.Instance != null ? MapSelectionUI.Instance : FindFirstObjectByType<MapSelectionUI>(FindObjectsInactive.Include);
            if (mapUI != null)
            {
                if (uiMgr != null)
                {
                    uiMgr.RegisterView(mapUI);
                }

                if (initializeMap)
                {
                    mapUI.InitializeMapForCombatScene();

                    bool isClientOnly = Game.Networking.Connection.NetworkConnectionManager.Instance != null
                        && Game.Networking.Connection.NetworkConnectionManager.Instance.IsClient;
                    // If starting a fresh run on Host/Offline (no room entered yet), make sure the map view is presented!
                    if (!isClientOnly && (MapManager.Instance == null || MapManager.Instance.CurrentRoom == null))
                    {
                        if (uiMgr != null)
                        {
                            uiMgr.ShowView("MapSelectionView");
                        }
                        mapUI.OpenMapWithTimer();
                    }
                }
            }

            SubscribeToWaveManager();

            Debug.Log("<color=#55ff88>[CombatViewSystemBootstrapper] Combat Views and Inventory verified for scene.</color>");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                var go = new GameObject("[Combat_View_System_Bootstrapper]");
                go.AddComponent<CombatViewSystemBootstrapper>();
            }
        }
    }
}
