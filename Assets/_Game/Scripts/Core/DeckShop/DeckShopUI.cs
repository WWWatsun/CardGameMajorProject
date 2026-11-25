using UnityEngine;
using Game.Core.Cards;
using Game.Core.Inventory;
using Game.Core.UI;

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

        DarkFantasyGuiTheme.DrawBackdrop(Screen.width, Screen.height);

        // Thanh tiêu đề & Số dư Coin
        GUILayout.BeginArea(new Rect(24, 18, Screen.width - 48, 48));
        GUILayout.BeginHorizontal();
        if (DarkFantasyGuiTheme.IconButton("exit-door", "QUAY LẠI", DarkFantasyGuiTheme.ButtonStyle,
            new Color(0.95f, 0.85f, 0.72f), 16f, GUILayout.Width(150), GUILayout.Height(40)))
        {
            shopManager.ReturnToLobby();
        }
        GUILayout.FlexibleSpace();
        DarkFantasyGuiTheme.IconLabel("shop", "<color=#ffcc44>CỬA HÀNG THỦ LĨNH</color>",
            DarkFantasyGuiTheme.TitleLabelStyle, new Color(1f, 0.85f, 0.35f), 22f, GUILayout.Height(40));
        GUILayout.FlexibleSpace();
        GUILayout.BeginHorizontal(DarkFantasyGuiTheme.SubPanelStyle, GUILayout.Width(175), GUILayout.Height(40));
        DarkFantasyGuiTheme.IconLabel("coins", $"<color=#ffd966><b>{PlayerInventoryManager.Coins:N0} Coin</b></color>",
            DarkFantasyGuiTheme.BodyLabelStyle, new Color(1f, 0.85f, 0.3f), 18f);
        GUILayout.EndHorizontal();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        // Danh sách các nút mua Leader
        GUILayout.BeginArea(new Rect(40, 86, Screen.width - 80, Screen.height - 180));
        GUILayout.BeginHorizontal();

        var leaders = shopManager.Leaders;
        if (leaders != null)
        {
            foreach (var leader in leaders)
            {
                if (leader == null) continue;
                bool owned = PlayerInventoryManager.IsLeaderOwned(leader.LeaderId);
                string elementIcon = GetElementIcon(leader.PrimaryElement.ToString());

                GUILayout.BeginVertical(owned ? DarkFantasyGuiTheme.SubPanelStyle : DarkFantasyGuiTheme.PanelStyle, GUILayout.Width(220));
                DarkFantasyGuiTheme.IconLabel(elementIcon, $"<color=#f7e4b4>{leader.LeaderName}</color>",
                    DarkFantasyGuiTheme.SectionHeaderStyle, new Color(0.95f, 0.82f, 0.45f), 18f);
                GUILayout.Label($"<color=#b8c4d8>Hệ: {leader.PrimaryElement}</color>", DarkFantasyGuiTheme.BodyLabelStyle);
                GUILayout.Space(12);

                GUIStyle btnStyle = owned ? DarkFantasyGuiTheme.ButtonStyle : DarkFantasyGuiTheme.PrimaryButtonStyle;
                string btnIcon = owned ? "check-mark" : "two-coins";
                Color tint = owned ? new Color(0.55f, 0.9f, 0.6f) : new Color(1f, 0.86f, 0.35f);
                string label = owned ? "ĐÃ SỞ HỮU" : $"MUA ({shopManager.LeaderPrice} Coin)";
                if (DarkFantasyGuiTheme.IconButton(btnIcon, label, btnStyle, tint, 16f, GUILayout.Height(38)))
                {
                    shopManager.BuyLeader(leader);
                }
                GUILayout.EndVertical();
                GUILayout.Space(16);
            }
        }

        GUILayout.EndHorizontal();
        GUILayout.EndArea();

#if UNITY_EDITOR
        DrawCoinDebug();
#endif
    }

    private static string GetElementIcon(string elementName)
    {
        if (string.IsNullOrEmpty(elementName)) return "crown";
        string lower = elementName.ToLowerInvariant();
        if (lower.Contains("fire")) return "fire";
        if (lower.Contains("lightning") || lower.Contains("wind") || lower.Contains("storm")) return "lightning-trio";
        if (lower.Contains("light") || lower.Contains("water") || lower.Contains("ice") || lower.Contains("arcane")) return "sparkles";
        return "shield";
    }

    void DrawCoinDebug()
    {
        // Debug Tool: +500 / -500 Coin ở góc dưới bên phải (Chỉ hiển thị trong Editor)
        float debugW = 210f;
        float debugH = 82f;
        Rect debugRect = new Rect(Screen.width - debugW - 20f, Screen.height - debugH - 20f, debugW, debugH);

        GUILayout.BeginArea(debugRect, DarkFantasyGuiTheme.SubPanelStyle);
        DarkFantasyGuiTheme.IconLabel("cog", "<color=#b0bac9>Debug Coin</color>",
            DarkFantasyGuiTheme.BodyLabelStyle, new Color(0.7f, 0.78f, 0.9f), 14f);
        GUILayout.Space(4);
        GUILayout.BeginHorizontal();

        if (GUILayout.Button("<color=#7dff9e>+500</color>", DarkFantasyGuiTheme.ButtonStyle, GUILayout.Height(32)))
        {
            PlayerInventoryManager.AddCoins(500);
        }

        if (GUILayout.Button("<color=#ff8a8a>-500</color>", DarkFantasyGuiTheme.ButtonStyle, GUILayout.Height(32)))
        {
            PlayerInventoryManager.SpendCoins(500);
        }

        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }
}
