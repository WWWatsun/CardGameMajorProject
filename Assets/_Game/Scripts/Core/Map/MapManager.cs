using Game.Core.Map;
using UnityEngine;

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

    public void FloorIncrement()
    {
        currentFloor++;
    }

    public void SetFloor(int floor)
    {
        currentFloor = floor;
    }

    public void ResetProgress()
    {
        currentFloor = 0;
        currentRoom = null;
    }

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

    public void SetNode(RoomNode node)
    {
        currentRoom = node;
    }
}
