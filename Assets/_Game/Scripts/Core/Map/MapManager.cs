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
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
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

    public void SetNode(RoomNode node)
    {
        currentRoom = node;
    }

    public void ResetProgress()
    {
        currentFloor = 0;
        currentRoom = null;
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
    public void HandleNodeSelection(RoomNode node)
    {
        if (node.roomType == RoomType.Normal)
        {
            EnemyWaveManager.Instance.SummonEnemy(EnemyTier.Creep);
        }
        else if (node.roomType == RoomType.Elite)
        {
            EnemyWaveManager.Instance.SummonEnemy(EnemyTier.EliteCreep);
        }
        else if (node.roomType == RoomType.Boss)
        {
            EnemyWaveManager.Instance.SummonEnemy(EnemyTier.Boss);
        }
        else if (node.roomType == RoomType.Rest)
        {
            // Open the Resting UI, 2s for notice
            StartCoroutine(RestNodeCoroutine());
            StartCoroutine(DelayOpenMap());
        }
        else
        {
            StartCoroutine(DelayOpenMap());
        }
    }

    public IEnumerator RestNodeCoroutine()
    {
        RestingNode restingNode = FindAnyObjectByType<RestingNode>(FindObjectsInactive.Include);
        restingNode.gameObject.SetActive(true);
        yield return new WaitForSeconds(2f);
        restingNode.gameObject.SetActive(false);
    }

    public IEnumerator DelayOpenMap()
    {
        yield return new WaitForSeconds(3f);
        MapSelectionUI.Instance.OpenMapWithTimer();
    }

}
