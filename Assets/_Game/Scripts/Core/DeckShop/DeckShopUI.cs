using UnityEngine;
using Game.Core.Cards;
using Game.Core.Inventory;

public class DeckShopUI : MonoBehaviour
{
    [SerializeField] private DeckShopManager shopManager;

    private void Awake()
    {
        if (shopManager == null)
        {
            shopManager = FindFirstObjectByType<DeckShopManager>();
        }
    }

    private void OnGUI()
    {
        if (shopManager == null) return;

        // Nút quay lại & Số dư Coin
        if (GUI.Button(new Rect(20, 20, 160, 40), "⬅ QUAY LẠI"))
        {
            shopManager.ReturnToLobby();
        }

        GUI.Box(new Rect(Screen.width - 180, 20, 160, 40), $"🪙 {PlayerInventoryManager.Coins:N0} Coin");

        // Danh sách các nút mua Leader
        GUILayout.BeginArea(new Rect(40, 80, Screen.width - 80, Screen.height - 180));
        GUILayout.BeginHorizontal();

        var leaders = shopManager.Leaders;
        if (leaders != null)
        {
            foreach (var leader in leaders)
            {
                if (leader == null) continue;
                bool owned = PlayerInventoryManager.IsLeaderOwned(leader.LeaderId);

                GUILayout.BeginVertical("box", GUILayout.Width(200));
                GUILayout.Label($"<b>{leader.LeaderName}</b>");
                GUILayout.Label($"Hệ: {leader.PrimaryElement}");
                GUILayout.Space(10);

                GUI.backgroundColor = owned ? Color.gray : Color.yellow;
                if (GUILayout.Button(owned ? "ĐÃ SỞ HỮU" : $"MUA ({shopManager.LeaderPrice} Coin)", GUILayout.Height(35)))
                {
                    shopManager.BuyLeader(leader);
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndVertical();
                GUILayout.Space(15);
            }
        }

        GUILayout.EndHorizontal();
        GUILayout.EndArea();

#if UNITY_EDITOR
        DrawCoinDebug();
#endif
    }

    void DrawCoinDebug()
    {
        // Debug Tool: +500 / -500 Coin ở góc dưới bên phải (Chỉ hiển thị trong Editor)
        float debugW = 200f;
        float debugH = 75f;
        Rect debugRect = new Rect(Screen.width - debugW - 20f, Screen.height - debugH - 20f, debugW, debugH);

        GUI.Box(debugRect, "🛠 Debug Coin");
        GUILayout.BeginArea(new Rect(debugRect.x + 10f, debugRect.y + 25f, debugW - 20f, 40f));
        GUILayout.BeginHorizontal();

        GUI.backgroundColor = new Color(0.3f, 0.9f, 0.4f);
        if (GUILayout.Button("+500", GUILayout.Height(35)))
        {
            PlayerInventoryManager.AddCoins(500);
        }

        GUI.backgroundColor = new Color(0.9f, 0.35f, 0.35f);
        if (GUILayout.Button("-500", GUILayout.Height(35)))
        {
            PlayerInventoryManager.SpendCoins(500);
        }
        GUI.backgroundColor = Color.white;

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
