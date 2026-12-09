using Game.Core.Map;
using Game.Core.Entities;
using Game.Gameplay.Combat;
using UnityEngine;
using System.Collections;

public class MapManager : MonoBehaviour
{
    public static MapManager Instance { get; private set; }
    [SerializeField] private int currentFloor = 0;
    public int CurrentFloor => currentFloor;

    [SerializeField] private RoomNode currentRoom = null;
    public RoomNode CurrentRoom => currentRoom;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (Application.isPlaying)
            {
                DontDestroyOnLoad(gameObject);
            }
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
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // ─────────────────────────────────────────────
    //  Map Settings
    // ─────────────────────────────────────────────
    public void FloorIncrement()
    {
        currentFloor++;
    }

    public void SetFloor(int floor)
    {
        currentFloor = floor;
    }

    public static event System.Action<RoomNode> OnCombatRoomEntered;
    public static event System.Action OnRunReset;

    public void SetNode(RoomNode node)
    {
        bool isEnteringNewNode = node != null && (currentRoom == null || !string.Equals(currentRoom.id, node.id, System.StringComparison.Ordinal));
        currentRoom = node;
        if (isEnteringNewNode)
        {
            Game.Core.Deck.PlayerRunInventory.Instance?.ClearNewCardMarkers();
            if (node.roomType == RoomType.Normal || node.roomType == RoomType.Elite || node.roomType == RoomType.Boss)
            {
                OnCombatRoomEntered?.Invoke(node);
            }
        }
    }

    public void ResetProgress()
    {
        currentFloor = 0;
        currentRoom = null;
        Game.Core.Deck.PlayerRunInventory.Instance?.ClearNewCardMarkers();
        OnRunReset?.Invoke();
    }

    // ─────────────────────────────────────────────
    //  Checking
    // ─────────────────────────────────────────────

    public bool LegalNode(RoomNode node)
    {
        if (node == null) return false;

        // Start of the game: All layer 0 is legal
        if (currentRoom == null && node.layer == 0)
        {
            return true;
        }
        else if (currentRoom != null && currentRoom.outNodeIds != null)
        {
            // Check the Target node ID compare to any of the outnode of the current one
            var outNodeIds = currentRoom.outNodeIds;
            foreach (var outNodeId in outNodeIds)
            {
                if (node.id == outNodeId) return true;
            }
        }

        // Otherwise: Not legal
        return false;
    }

    // ─────────────────────────────────────────────
    //  Handling
    // ─────────────────────────────────────────────
    public RoomType ResolveSecretOutcome()
    {
        int roll = Random.Range(1, 100);
        if (roll <= 40)
        {
            return RoomType.Normal;
        }
        if (roll <= 65)
        {
            return RoomType.Elite;
        }
        if (roll <= 80)
        {
            return RoomType.Rest;
        }
        return RoomType.Shop;
    }

    public void HandleNodeSelection(RoomNode node)
    {
        if (node == null) return;
        RoomType resolvedType = node.roomType == RoomType.Secret ? ResolveSecretOutcome() : node.roomType;
        HandleNodeSelection(node, resolvedType);
    }

    public void HandleNodeSelection(RoomNode node, RoomType resolvedType)
    {
        if (node == null) return;

        if (node.roomType == RoomType.Secret)
        {
            if (resolvedType == RoomType.Normal)
            {
                var waveMgr = EnemyWaveManager.Instance != null ? EnemyWaveManager.Instance : FindFirstObjectByType<EnemyWaveManager>();
                waveMgr?.SummonEnemy(EnemyTier.Creep);
            }
            else if (resolvedType == RoomType.Elite)
            {
                var waveMgr = EnemyWaveManager.Instance != null ? EnemyWaveManager.Instance : FindFirstObjectByType<EnemyWaveManager>();
                waveMgr?.SummonEnemy(EnemyTier.EliteCreep);
            }
            else if (resolvedType == RoomType.Rest)
            {
                StartCoroutine(RestNodeCoroutine());
                StartCoroutine(DelayOpenMap());
            }
            else
            {
                HandleShopNodeSelection();
            }
            return;
        }

        if (resolvedType == RoomType.Normal || resolvedType == RoomType.Elite || resolvedType == RoomType.Boss)
        {
            var waveMgr = EnemyWaveManager.Instance != null ? EnemyWaveManager.Instance : FindFirstObjectByType<EnemyWaveManager>();
            waveMgr?.SummonEncounter(node);
        }
        else if (resolvedType == RoomType.Rest)
        {
            // Open the Resting UI, 2s for notice
            StartCoroutine(RestNodeCoroutine());
            StartCoroutine(DelayOpenMap());
        }
        else if (resolvedType == RoomType.Shop)
        {
            // Link to Pack Opener
            HandleShopNodeSelection();
        }
    }

    public void HandleShopNodeSelection()
    {
        Debug.Log("<color=#ffd700><b>[MapManager] Entered Shop Node! Linking to Pack Opener...</b></color>");
        Game.Core.Deck.PlayerRunInventory.Instance?.EnsureInitializedWithStartingDeck();
        Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance?.EnsureSystemsForActiveScene(initializeMap: false);
        Game.Presentation.UI.ViewSystem.CombatViewSystemBootstrapper.Instance?.ResetRewardFlowFlag();

        var payload = new Game.Presentation.UI.ViewSystem.Views.PackOpeningPayload
        {
            IsShop = true,
            Title = "CỬA HÀNG THẺ BÀI: MỞ GÓI BÀI!"
        };

        var uiMgr = Game.Presentation.UI.ViewSystem.UIViewManager.Instance != null
            ? Game.Presentation.UI.ViewSystem.UIViewManager.Instance
            : FindFirstObjectByType<Game.Presentation.UI.ViewSystem.UIViewManager>();
        if (uiMgr != null)
        {
            uiMgr.ShowView("PackOpeningView", payload);
        }
        else
        {
            Game.Presentation.UI.ViewSystem.UIEventBus.ShowView("PackOpeningView", payload);
        }

        MapSelectionUI.Instance?.StartBackgroundTimerSessionIfNotActive(30f);
    }

    public IEnumerator RestNodeCoroutine()
    {
        RestingNode restingNode = FindAnyObjectByType<RestingNode>(FindObjectsInactive.Include);
        if (restingNode != null)
        {
            restingNode.gameObject.SetActive(true);
            yield return new WaitForSeconds(2f);
            restingNode.gameObject.SetActive(false);
        }
    }

    public IEnumerator DelayOpenMap()
    {
        yield return new WaitForSeconds(3f);
        MapSelectionUI.Instance.OpenMapWithTimer();
    }

}
