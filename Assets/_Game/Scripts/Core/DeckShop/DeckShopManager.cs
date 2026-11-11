using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.Inventory;

public class DeckShopManager : MonoBehaviour
{
    public const int DefaultLeaderPrice = 500;

    [SerializeField] private string lobbySceneName = "Lobby_Viet";
    [SerializeField] private LeaderCardSO[] leaders;

    public IReadOnlyList<LeaderCardSO> Leaders => leaders;
    public int LeaderPrice => DefaultLeaderPrice;

    private void Awake()
    {
        if (leaders == null || leaders.Length == 0)
        {
            var db = SelectedDeckHolder.GetDatabase();
            if (db != null) leaders = new List<LeaderCardSO>(db.AllLeaders).ToArray();
        }
    }

    public void BuyLeader(LeaderCardSO leader)
    {
        if (leader == null || PlayerInventoryManager.IsLeaderOwned(leader.LeaderId)) return;

        if (PlayerInventoryManager.SpendCoins(DefaultLeaderPrice))
        {
            PlayerInventoryManager.UnlockLeader(leader.LeaderId);
        }
    }

    public void ReturnToLobby() => SceneManager.LoadScene(lobbySceneName);
}
