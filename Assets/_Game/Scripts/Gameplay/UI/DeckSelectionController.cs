using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.UI;
using Game.Networking.Connection;

namespace Game.Gameplay.UI
{
    /// <summary>
    /// Điều khiển phòng chọn Thủ lĩnh và Bộ bài (DeckSelection_Viet).
    /// Cho phép người chơi chọn 1 trong 4 Thủ lĩnh (Valeria, Ignis, Lyra, Zephyr),
    /// mỗi Thủ lĩnh sở hữu một bộ bài 20 lá được build sẵn phù hợp với thuộc tính/lối chơi.
    /// Khi Host bấm "PLAY", toàn bộ người chơi trong phòng sẽ được đưa vào WaveCombat_Viet.
    /// </summary>
    public class DeckSelectionController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private CardDatabaseSO cardDatabase;
        [SerializeField] private PlayerDeckDataSO[] prebuiltDecks;
        [SerializeField] private string targetCombatScene = "WaveCombat_Viet";
        [SerializeField] private string lobbyScene = "Lobby_Viet";

        private int _selectedLeaderIndex = 0;
        private CardDataSO _previewCard;
        private Vector2 _deckScroll;
        private bool _isClientReady = false;
        private string _statusFeedback = "";

        // Cached GUIStyles to avoid per-frame GC allocations in OnGUI
        private GUIStyle _leaderNameStyle;
        private GUIStyle _previewTitleStyle;
        private GUIStyle _statusLabelStyle;
        private GUIStyle _slotBoxStyle;
        private GUIStyle _cardNameBtnStyle;

        private static readonly string[] LeaderAssetNames = new string[]
        {
            "Deck_Valeria",
            "Deck_Ignis",
            "Deck_Lyra",
            "Deck_Zephyr"
        };

        private static readonly string[] LeaderRoleDescriptions = new string[]
        {
            "TANK / PHÒNG THỦ: Cực trâu bò, tạo giáp dày và bảo vệ đồng đội.",
            "SÁT THƯƠNG / BÃO LỬA: Dồn sát thương phép cực mạnh, thiêu đốt diện rộng.",
            "HỖ TRỢ / HỒI MÁU: Hồi phục sinh lực, triệu hồi linh thú và quấy nhiễu địch.",
            "TỐC ĐỘ / KHỐNG CHẾ: Hồi chiêu nhanh 1.2x, combo liên hoàn và làm choáng."
        };

        private static readonly string[] LeaderIconNames = new string[]
        {
            "shield",
            "fire",
            "sparkles",
            "lightning-trio"
        };

        private static readonly Color[] LeaderColors = new Color[]
        {
            new Color(0.85f, 0.65f, 0.3f, 1f), // Valeria (Earth/Gold)
            new Color(1.0f, 0.35f, 0.2f, 1f),  // Ignis (Fire Red/Orange)
            new Color(0.4f, 0.9f, 0.7f, 1f),   // Lyra (Holy/Soul Teal)
            new Color(0.3f, 0.75f, 1.0f, 1f)   // Zephyr (Wind/Lightning Cyan)
        };

        private void Start()
        {
            EnsureDatabaseAndDecksLoaded();

            // Khôi phục lựa chọn trước đó nếu có trong PlayerPrefs
            if (SelectedDeckHolder.LoadFromPrefs(cardDatabase) && SelectedDeckHolder.SelectedLeader != null)
            {
                for (int i = 0; i < prebuiltDecks.Length; i++)
                {
                    if (prebuiltDecks[i] != null && prebuiltDecks[i].LeaderCard != null &&
                        prebuiltDecks[i].LeaderCard.LeaderId == SelectedDeckHolder.SelectedLeader.LeaderId)
                    {
                        _selectedLeaderIndex = i;
                        break;
                    }
                }
            }

            SelectLeader(_selectedLeaderIndex);

            NetworkActionDispatcher.OnDeckSelectionsUpdated += HandleDeckSelectionsUpdated;

            StartCoroutine(SyncDeckSelectionCoroutine());
        }

        private System.Collections.IEnumerator SyncDeckSelectionCoroutine()
        {
            float timeout = 5f;
            while (timeout > 0f)
            {
                var manager = NetworkConnectionManager.Instance;
                var dispatcher = NetworkActionDispatcher.Instance;
                if (manager != null && manager.IsNetworkActive && dispatcher != null && dispatcher.IsReady)
                {
                    ulong myId = manager.LocalClientId;
                    bool isHost = manager.IsHost;
                    _isClientReady = isHost;
                    dispatcher.SubmitDeckSelection(myId, _selectedLeaderIndex, _isClientReady);
                    dispatcher.RequestDeckSelections();
                    yield break;
                }
                timeout -= 0.1f;
                yield return new WaitForSeconds(0.1f);
            }
        }

        private void OnDestroy()
        {
            NetworkActionDispatcher.OnDeckSelectionsUpdated -= HandleDeckSelectionsUpdated;
        }

        private void HandleDeckSelectionsUpdated(ulong[] clientIds, int[] leaderIndices, bool[] readyStates)
        {
            // Tự động repaint giao diện OnGUI
        }

        private void EnsureDatabaseAndDecksLoaded()
        {
            if (cardDatabase == null)
            {
                cardDatabase = SelectedDeckHolder.GetDatabase();
            }

#if UNITY_EDITOR
            if (cardDatabase == null)
            {
                cardDatabase = UnityEditor.AssetDatabase.LoadAssetAtPath<CardDatabaseSO>("Assets/_Game/ScriptableObjects/CardDatabase.asset");
            }
#endif

            if (cardDatabase != null)
            {
                cardDatabase.Initialize();
                SelectedDeckHolder.Database = cardDatabase;
            }

            // Nạp 4 bộ bài build sẵn nếu chưa gán trong Inspector
            if (prebuiltDecks == null || prebuiltDecks.Length == 0)
            {
                var list = new List<PlayerDeckDataSO>();
                for (int i = 0; i < LeaderAssetNames.Length; i++)
                {
                    string name = LeaderAssetNames[i];
                    PlayerDeckDataSO deckAsset = Resources.Load<PlayerDeckDataSO>($"Decks/{name}");

#if UNITY_EDITOR
                    if (deckAsset == null)
                    {
                        deckAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>($"Assets/_Game/ScriptableObjects/Decks/{name}.asset");
                    }
#endif
                    if (deckAsset != null)
                    {
                        list.Add(deckAsset);
                    }
                }

                if (list.Count > 0)
                {
                    prebuiltDecks = list.ToArray();
                }
            }
        }

        public void SelectLeader(int index)
        {
            if (prebuiltDecks == null || index < 0 || index >= prebuiltDecks.Length) return;

            _selectedLeaderIndex = index;
            var deck = prebuiltDecks[index];
            if (deck != null)
            {
                var leader = deck.LeaderCard;
                SelectedDeckHolder.SetLeaderAndDeck(leader, deck.Cards, deck);
                SelectedDeckHolder.SaveToPrefs();

                if (deck.Cards != null && deck.Cards.Count > 0)
                {
                    _previewCard = deck.Cards[0];
                }

                string leaderName = leader != null ? leader.LeaderName : deck.DeckName;
                _statusFeedback = $"<color=#55ff55>Đã chọn: <b>{leaderName}</b> (Bộ bài {SelectedDeckHolder.RequiredDeckSize} lá sẵn sàng)</color>";

                var manager = NetworkConnectionManager.Instance;
                if (manager != null && manager.IsNetworkActive)
                {
                    ulong myId = manager.LocalClientId;
                    bool isHost = manager.IsHost;
                    NetworkActionDispatcher.Instance?.SubmitDeckSelection(myId, _selectedLeaderIndex, isHost ? true : _isClientReady);
                }
            }
        }

        public void StartBattle()
        {
            var currentDeck = GetCurrentDeck();
            if (currentDeck == null || currentDeck.CardCount != SelectedDeckHolder.RequiredDeckSize)
            {
                _statusFeedback = $"<color=#ff4444>Bộ bài chưa đủ {SelectedDeckHolder.RequiredDeckSize} lá!</color>";
                return;
            }

            // Lưu bộ bài và Thủ lĩnh vào Holder
            SelectedDeckHolder.SetLeaderAndDeck(currentDeck.LeaderCard, currentDeck.Cards, currentDeck);
            SelectedDeckHolder.SaveToPrefs();

            string finalCombatScene = !string.IsNullOrEmpty(SelectedDeckHolder.TargetCombatScene)
                ? SelectedDeckHolder.TargetCombatScene
                : targetCombatScene;

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.IsNetworkActive)
            {
                Debug.Log($"<color=#55ff55>[DeckSelectionController] Host bắt đầu trận đấu! Tải Scene '{finalCombatScene}'...</color>");
                manager.LoadNetworkScene(finalCombatScene);
            }
            else
            {
                Debug.Log($"<color=#55ff55>[DeckSelectionController] Tải Scene '{finalCombatScene}'...</color>");
                SceneManager.LoadScene(finalCombatScene);
            }
        }

        public void ClientConfirmReady()
        {
            var currentDeck = GetCurrentDeck();
            if (currentDeck == null) return;

            SelectedDeckHolder.SetLeaderAndDeck(currentDeck.LeaderCard, currentDeck.Cards, currentDeck);
            SelectedDeckHolder.SaveToPrefs();

            _isClientReady = true;
            string lName = currentDeck.LeaderCard != null ? currentDeck.LeaderCard.LeaderName : "Thủ lĩnh";
            _statusFeedback = $"<color=#55ff55><b>✔ ĐÃ CHỌN {lName}! ĐANG CHỜ HOST BẤM PLAY...</b></color>";

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsNetworkActive)
            {
                ulong myId = manager.LocalClientId;
                NetworkActionDispatcher.Instance?.SubmitDeckSelection(myId, _selectedLeaderIndex, true);
            }
        }

        public void BackToLobby()
        {
            var netManager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (netManager != null)
            {
                netManager.Disconnect();
            }
            SceneManager.LoadScene(lobbyScene);
        }

        private PlayerDeckDataSO GetCurrentDeck()
        {
            if (prebuiltDecks != null && _selectedLeaderIndex >= 0 && _selectedLeaderIndex < prebuiltDecks.Length)
            {
                return prebuiltDecks[_selectedLeaderIndex];
            }
            return null;
        }

        private void EnsureStyles()
        {
            DarkFantasyGuiTheme.EnsureInitialized();

            if (_leaderNameStyle == null)
            {
                _leaderNameStyle = new GUIStyle(GUI.skin.label)
                {
                    font = DarkFantasyGuiTheme.TitleFont,
                    fontSize = 17,
                    fontStyle = DarkFantasyGuiTheme.TitleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true
                };
            }

            if (_previewTitleStyle == null)
            {
                _previewTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    font = DarkFantasyGuiTheme.TitleFont,
                    fontSize = 19,
                    fontStyle = DarkFantasyGuiTheme.TitleFont != null ? FontStyle.Normal : FontStyle.Bold,
                    richText = true
                };
            }

            if (_statusLabelStyle == null)
            {
                _statusLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    font = DarkFantasyGuiTheme.UiFont,
                    fontSize = 14,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true
                };
            }

            if (_slotBoxStyle == null)
            {
                _slotBoxStyle = new GUIStyle(DarkFantasyGuiTheme.SubPanelStyle)
                {
                    font = DarkFantasyGuiTheme.UiFont,
                    fontSize = 12,
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    padding = new RectOffset(8, 8, 4, 4)
                };
            }

            if (_cardNameBtnStyle == null)
            {
                _cardNameBtnStyle = new GUIStyle(GUI.skin.label)
                {
                    font = DarkFantasyGuiTheme.UiFont,
                    fontSize = 13,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true
                };
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            DarkFantasyGuiTheme.DrawBackdrop(Screen.width, Screen.height);

            var manager = NetworkConnectionManager.Instance;
            bool isConnected = manager != null && manager.IsNetworkActive;
            bool isHost = !isConnected || manager.IsHost;

            float pad = 16f;
            float gap = 10f;
            float topBarHeight = 58f;
            float bottomBarHeight = 66f;

            // 1. TOP HEADER BAR
            DrawTopBar(pad, pad, Screen.width - (pad * 2), topBarHeight, isConnected, isHost);

            // 2. LEADER CARDS ROW (Phần trên - 4 Thủ Lĩnh)
            float upperY = pad + topBarHeight + gap;
            float upperHeight = Mathf.Floor((Screen.height - topBarHeight - bottomBarHeight - (pad * 2) - (gap * 3)) * 0.45f);
            DrawLeaderSelectionRow(pad, upperY, Screen.width - (pad * 2), upperHeight);

            // 3. DECK & PREVIEW SECTION (Phần dưới - 2 Cột: 20 Thẻ đã build sẵn & Chi tiết Thẻ)
            float lowerY = upperY + upperHeight + gap;
            float lowerHeight = Screen.height - lowerY - bottomBarHeight - pad - gap;
            DrawDeckAndPreviewSection(pad, lowerY, Screen.width - (pad * 2), lowerHeight);

            // 4. BOTTOM ACTION BAR
            float bottomY = Screen.height - bottomBarHeight - pad;
            DrawBottomBar(pad, bottomY, Screen.width - (pad * 2), bottomBarHeight, isConnected, isHost);
        }

        private void DrawTopBar(float x, float y, float w, float h, bool isConnected, bool isHost)
        {
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, DarkFantasyGuiTheme.PanelStyle);
            GUILayout.BeginArea(new Rect(x + 14f, y + 9f, w - 28f, h - 18f));
            GUILayout.BeginHorizontal();

            DarkFantasyGuiTheme.IconLabel("crown", "<color=#ffcc44>CHỌN THỦ LĨNH</color>", DarkFantasyGuiTheme.TitleLabelStyle, new Color(1f, 0.82f, 0.30f), 22f, GUILayout.Width(240), GUILayout.Height(40));

            // Hiển thị trạng thái của 4 slots
            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            var connectedList = manager != null ? manager.GetConnectedClientIds() : new List<ulong> { 0 };

            for (int i = 0; i < 4; i++)
            {
                bool isOccupied = i < connectedList.Count;
                ulong cid = isOccupied ? connectedList[i] : (ulong)i;

                var sel = manager != null ? manager.GetPlayerSelection(cid) : new Game.Networking.Connection.PlayerDeckSelection(cid, 0, "Valeria", i == 0);
                string leaderName = Game.Core.Deck.SelectedDeckHolder.GetLeaderName(sel.LeaderIndex);
                Color leaderColor = Game.Core.Deck.SelectedDeckHolder.GetLeaderColor(sel.LeaderIndex);
                string hexColor = ColorUtility.ToHtmlStringRGB(leaderColor);

                string tag = (i == 0) ? "[HOST]" : $"[P{i + 1}]";
                string statusText = isOccupied ? (sel.IsReady ? "<color=#55ff88>READY</color>" : "<color=#ffdd55>CHOOSING</color>") : "<color=#6e7b8f>EMPTY</color>";

                string boxContent = isOccupied
                    ? $"<b>{tag}</b> <color=#{hexColor}>{leaderName}</color> • {statusText}"
                    : $"<color=#6e7b8f>{tag} Trống</color>";

                GUILayout.Label(boxContent, _slotBoxStyle, GUILayout.Width(180), GUILayout.Height(40));
                if (i < 3) GUILayout.Space(6);
            }

            GUILayout.FlexibleSpace();

            if (DarkFantasyGuiTheme.IconButton("exit-door", "Về Lobby", DarkFantasyGuiTheme.ButtonStyle, new Color(0.95f, 0.85f, 0.65f), 16f, GUILayout.Width(134), GUILayout.Height(40)))
            {
                BackToLobby();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawLeaderSelectionRow(float x, float y, float w, float h)
        {
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, DarkFantasyGuiTheme.PanelStyle);
            GUILayout.BeginArea(new Rect(x + 14f, y + 10f, w - 28f, h - 20f));

            DarkFantasyGuiTheme.IconLabel("crown", "<color=#ffd866>BƯỚC 1: CHỌN THỦ LĨNH</color>", DarkFantasyGuiTheme.SectionHeaderStyle, new Color(1f, 0.84f, 0.35f), 16f, GUILayout.Height(22));
            DarkFantasyGuiTheme.DrawGoldDivider();
            GUILayout.Space(6);

            int deckCount = prebuiltDecks != null ? prebuiltDecks.Length : 0;
            if (deckCount == 0)
            {
                GUILayout.Label("<color=#ff5555>Chưa nạp được 4 bộ bài pre-built! Vui lòng kiểm tra thư mục Decks.</color>", DarkFantasyGuiTheme.BodyLabelStyle);
                GUILayout.EndArea();
                return;
            }

            GUILayout.BeginHorizontal();
            float colWidth = (w - 28f - ((deckCount - 1) * 10f)) / deckCount;

            for (int i = 0; i < deckCount; i++)
            {
                var deck = prebuiltDecks[i];
                var leader = deck != null ? deck.LeaderCard : null;
                bool isSelected = _selectedLeaderIndex == i;

                Color themeColor = (i < LeaderColors.Length) ? LeaderColors[i] : Color.white;
                string hexColor = ColorUtility.ToHtmlStringRGB(themeColor);
                string iconName = (i < LeaderIconNames.Length) ? LeaderIconNames[i] : "crown";

                GUIStyle cardStyle = isSelected ? DarkFantasyGuiTheme.SelectedPanelStyle : DarkFantasyGuiTheme.SubPanelStyle;
                GUILayout.BeginVertical(cardStyle, GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));

                // Tên Thủ lĩnh + Icon thật
                string leaderName = leader != null ? leader.LeaderName : (deck != null ? deck.DeckName : $"Thủ lĩnh {i + 1}");
                DarkFantasyGuiTheme.IconLabel(iconName, $"<color=#{hexColor}>{leaderName.ToUpper()}</color>", _leaderNameStyle, themeColor, 20f, GUILayout.Height(26));

                // Role & Nguyên tố
                string roleDesc = (i < LeaderRoleDescriptions.Length) ? LeaderRoleDescriptions[i] : "";
                GUILayout.Label($"<color=#d7e0ed><size=12>{roleDesc}</size></color>", DarkFantasyGuiTheme.BodyLabelStyle, GUILayout.ExpandHeight(true));

                // Thông số cơ bản
                if (leader != null)
                {
                    GUILayout.Label($"<size=12>Máu thưởng: <color=#55ff88><b>+{leader.BaseBonusHp} HP</b></color>  |  Hồi chiêu: <color=#55ddff><b>{leader.CooldownRecoveryRate:F2}x</b></color></size>", DarkFantasyGuiTheme.BodyLabelStyle);
                    if (leader.UltimateAbilityCard != null)
                    {
                        GUILayout.Label($"<size=12>Chiêu Cuối: <color=#ffdd55><b>{leader.UltimateAbilityCard.CardName}</b></color></size>", DarkFantasyGuiTheme.BodyLabelStyle);
                    }
                }

                GUILayout.Space(6);

                // Nút Chọn (min 40px hit area)
                if (isSelected)
                {
                    GUI.backgroundColor = new Color(0.55f, 1.0f, 0.70f, 1f);
                    DarkFantasyGuiTheme.IconButton("check-mark", "ĐANG CHỌN", DarkFantasyGuiTheme.PrimaryButtonStyle, new Color(0.75f, 1f, 0.78f), 16f, GUILayout.Height(40));
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    if (GUILayout.Button("CHỌN THỦ LĨNH NÀY", DarkFantasyGuiTheme.ButtonStyle, GUILayout.Height(40)))
                    {
                        SelectLeader(i);
                    }
                }

                GUILayout.EndVertical();
                if (i < deckCount - 1) GUILayout.Space(10);
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawDeckAndPreviewSection(float x, float y, float w, float h)
        {
            var currentDeck = GetCurrentDeck();
            var leader = currentDeck != null ? currentDeck.LeaderCard : null;

            float col1Width = Mathf.Floor(w * 0.58f);
            float col2Width = w - col1Width - 10f;

            // Cột 1: Danh sách 20 thẻ bài build sẵn của Leader hiện tại
            GUI.Box(new Rect(x, y, col1Width, h), GUIContent.none, DarkFantasyGuiTheme.PanelStyle);
            GUILayout.BeginArea(new Rect(x + 14f, y + 10f, col1Width - 28f, h - 20f));

            string lName = leader != null ? leader.LeaderName : "Thủ lĩnh";
            int cardCount = currentDeck != null ? currentDeck.CardCount : 0;
            DarkFantasyGuiTheme.IconLabel("card-draw", $"<color=#ffd866>BỘ BÀI CỦA {lName.ToUpper()}</color>  (<color=#55ff88><b>{cardCount} / {SelectedDeckHolder.RequiredDeckSize} LÁ</b></color>)", DarkFantasyGuiTheme.SectionHeaderStyle, new Color(1f, 0.84f, 0.35f), 16f, GUILayout.Height(22));
            DarkFantasyGuiTheme.DrawGoldDivider();
            GUILayout.Space(4);

            if (currentDeck != null && currentDeck.Cards != null)
            {
                // Thống kê thành phần deck
                int atks = currentDeck.AttackCount;
                int skls = currentDeck.SkillCount;
                int pwrs = currentDeck.PowerCount;
                GUILayout.Label($"<size=12><color=#b5c2d6>Thành phần:</color> Tấn công <color=#ff6b6b><b>{atks}</b></color>  •  Kỹ năng <color=#66bbff><b>{skls}</b></color>  •  Sức mạnh <color=#ffcc33><b>{pwrs}</b></color>  •  ICD TB <color=#55ddff><b>{currentDeck.AverageCooldown:F1}s</b></color></size>", DarkFantasyGuiTheme.BodyLabelStyle);
                GUILayout.Space(6);

                // Nhóm bài để hiển thị gọn gàng (x1, x2)
                var grouped = new Dictionary<string, (CardDataSO Card, int Count)>();
                for (int i = 0; i < currentDeck.Cards.Count; i++)
                {
                    var c = currentDeck.Cards[i];
                    if (c == null) continue;
                    string key = !string.IsNullOrEmpty(c.CardId) ? c.CardId : c.name;
                    if (grouped.ContainsKey(key))
                    {
                        var exist = grouped[key];
                        grouped[key] = (exist.Card, exist.Count + 1);
                    }
                    else
                    {
                        grouped[key] = (c, 1);
                    }
                }

                _deckScroll = GUILayout.BeginScrollView(_deckScroll);
                foreach (var kvp in grouped)
                {
                    var card = kvp.Value.Card;
                    int count = kvp.Value.Count;

                    bool isPreviewed = _previewCard == card;
                    GUI.backgroundColor = isPreviewed ? new Color(1.0f, 0.90f, 0.55f, 1f) : Color.white;
                    GUILayout.BeginHorizontal(isPreviewed ? DarkFantasyGuiTheme.SelectedPanelStyle : DarkFantasyGuiTheme.CardRowStyle, GUILayout.Height(36));
                    GUI.backgroundColor = Color.white;

                    string typeColor = GetCardTypeColor(card.Type);
                    GUILayout.Label($"<color={typeColor}><b>[{card.Type}]</b></color>", _cardNameBtnStyle, GUILayout.Width(72), GUILayout.Height(24));

                    string label = $"<b>{card.CardName}</b>  <color=#8fa0b8>(ICD: {card.InitialCooldown:F1}s)</color>";
                    if (GUILayout.Button(label, _cardNameBtnStyle, GUILayout.ExpandWidth(true), GUILayout.Height(24)))
                    {
                        _previewCard = card;
                    }

                    GUILayout.Label($"<color=#ffdd55><b>x{count}</b></color>", _cardNameBtnStyle, GUILayout.Width(36), GUILayout.Height(24));

                    if (GUILayout.Button(isPreviewed ? "Đang xem" : "Xem", DarkFantasyGuiTheme.ButtonStyle, GUILayout.Width(82), GUILayout.Height(28)))
                    {
                        _previewCard = card;
                    }

                    GUILayout.EndHorizontal();
                    GUILayout.Space(4);
                }
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.Label("<color=#8fa0b8>Chưa có thẻ bài trong deck này.</color>", DarkFantasyGuiTheme.BodyLabelStyle);
            }

            GUILayout.EndArea();

            // Cột 2: Chi tiết lá bài được chọn (Preview)
            float col2X = x + col1Width + 10f;
            GUI.Box(new Rect(col2X, y, col2Width, h), GUIContent.none, DarkFantasyGuiTheme.PanelStyle);
            GUILayout.BeginArea(new Rect(col2X + 14f, y + 10f, col2Width - 28f, h - 20f));

            GUILayout.Label("<color=#ffd866>CHI TIẾT LÁ BÀI</color>", DarkFantasyGuiTheme.SectionHeaderStyle, GUILayout.Height(22));
            DarkFantasyGuiTheme.DrawGoldDivider();
            GUILayout.Space(6);

            if (_previewCard != null)
            {
                if (_previewCard.CardArtwork != null && _previewCard.CardArtwork.texture != null)
                {
                    var tex = _previewCard.CardArtwork.texture;
                    float imgSize = Mathf.Min(col2Width - 40f, 128f);
                    GUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                    GUILayout.BeginVertical(DarkFantasyGuiTheme.SubPanelStyle, GUILayout.Width(imgSize + 12f), GUILayout.Height(imgSize + 12f));
                    Rect imgRect = GUILayoutUtility.GetRect(imgSize, imgSize);
                    GUI.DrawTexture(imgRect, tex, ScaleMode.ScaleToFit);
                    GUILayout.EndVertical();
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.Space(6);
                }

                GUILayout.Label($"<color=#ffdd55>{_previewCard.CardName}</color>", _previewTitleStyle);
                GUILayout.Space(2);

                string typeColor = GetCardTypeColor(_previewCard.Type);
                GUILayout.Label($"Loại: <color={typeColor}><b>{_previewCard.Type}</b></color>  |  Phẩm cấp: <color=#e2e8f0><b>{_previewCard.Rarity}</b></color>", DarkFantasyGuiTheme.BodyLabelStyle);
                GUILayout.Label($"Hồi chiêu (ICD): <color=#55ddff><b>{_previewCard.InitialCooldown:F1}s</b></color>  |  Tầm đánh: <color=#e2e8f0><b>{_previewCard.CastRange}m</b></color>", DarkFantasyGuiTheme.BodyLabelStyle);

                GUILayout.Space(8);
                GUILayout.Label("<color=#cbd5e1><b>Mô tả hiệu ứng:</b></color>", DarkFantasyGuiTheme.BodyLabelStyle);
                GUILayout.Space(4);
                string desc = !string.IsNullOrEmpty(_previewCard.Description) ? _previewCard.Description : "Không có mô tả chi tiết.";
                GUILayout.Label(desc, DarkFantasyGuiTheme.InsetBoxStyle, GUILayout.ExpandHeight(true));
            }
            else
            {
                GUILayout.Label("<color=#8fa0b8>Bấm vào một lá bài ở danh sách bên cạnh để xem chi tiết.</color>", DarkFantasyGuiTheme.BodyLabelStyle);
            }

            GUILayout.EndArea();
        }

        private void DrawBottomBar(float x, float y, float w, float h, bool isConnected, bool isHost)
        {
            GUI.Box(new Rect(x, y, w, h), GUIContent.none, DarkFantasyGuiTheme.PanelStyle);
            GUILayout.BeginArea(new Rect(x + 16f, y + 10f, w - 32f, h - 20f));
            GUILayout.BeginHorizontal();

            var currentDeck = GetCurrentDeck();
            var leader = currentDeck != null ? currentDeck.LeaderCard : null;
            string lName = leader != null ? leader.LeaderName : "Chưa chọn";
            int count = currentDeck != null ? currentDeck.CardCount : 0;

            string statusMsg = count == SelectedDeckHolder.RequiredDeckSize
                ? $"<color=#55ff88><b>Đã chọn: {lName} ({count}/{SelectedDeckHolder.RequiredDeckSize} lá). Sẵn sàng vào trận!</b></color>"
                : $"<color=#ffaa33><b>Cần đủ {SelectedDeckHolder.RequiredDeckSize} lá để vào trận (Hiện có: {count}/{SelectedDeckHolder.RequiredDeckSize}).</b></color>";

            GUILayout.Label(statusMsg, _statusLabelStyle, GUILayout.ExpandWidth(true), GUILayout.Height(46));

            GUILayout.Space(16);

            if (isHost)
            {
                // Kiểm tra xem tất cả Client kết nối đã Ready chưa
                bool allClientsReady = true;
                var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
                if (manager != null && isConnected)
                {
                    var clientIds = manager.GetConnectedClientIds();
                    foreach (var cid in clientIds)
                    {
                        if (cid == 0) continue;
                        var sel = manager.GetPlayerSelection(cid);
                        if (!sel.IsReady)
                        {
                            allClientsReady = false;
                            break;
                        }
                    }
                }

                bool canStart = count == SelectedDeckHolder.RequiredDeckSize;
                GUI.enabled = canStart;
                GUI.backgroundColor = allClientsReady ? Color.white : new Color(1.0f, 0.80f, 0.45f, 1f);
                string btnLabel = allClientsReady
                    ? "VÀO TRẬN"
                    : "VÀO TRẬN (CHỜ ĐỒNG ĐỘI)";

                if (DarkFantasyGuiTheme.IconButton("crossed-swords", btnLabel, DarkFantasyGuiTheme.PrimaryButtonStyle, new Color(1f, 0.90f, 0.45f), 20f, GUILayout.Width(320), GUILayout.Height(46)))
                {
                    StartBattle();
                }
                GUI.backgroundColor = Color.white;
                GUI.enabled = true;
            }
            else
            {
                // Client: Nút Confirm Ready
                if (!_isClientReady)
                {
                    string rdyLabel = $"XÁC NHẬN {lName.ToUpper()} (READY)";
                    if (DarkFantasyGuiTheme.IconButton("check-mark", rdyLabel, DarkFantasyGuiTheme.PrimaryButtonStyle, new Color(0.6f, 1f, 0.7f), 18f, GUILayout.Width(320), GUILayout.Height(46)))
                    {
                        ClientConfirmReady();
                    }
                }
                else
                {
                    GUI.backgroundColor = new Color(0.70f, 0.90f, 1.0f, 1f);
                    string waitLabel = $"ĐÃ READY ({lName}) - ĐỔI THỦ LĨNH";
                    if (DarkFantasyGuiTheme.IconButton("check-mark", waitLabel, DarkFantasyGuiTheme.ButtonStyle, new Color(0.4f, 0.9f, 1f), 18f, GUILayout.Width(340), GUILayout.Height(46)))
                    {
                        _isClientReady = false;
                        var manager = NetworkConnectionManager.Instance;
                        if (manager != null && manager.IsNetworkActive)
                        {
                            NetworkActionDispatcher.Instance?.SubmitDeckSelection(manager.LocalClientId, _selectedLeaderIndex, false);
                        }
                    }
                    GUI.backgroundColor = Color.white;
                }
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private static string GetCardTypeColor(CardType type)
        {
            switch (type)
            {
                case CardType.Attack: return "#ff6666";
                case CardType.Skill: return "#66bbff";
                case CardType.Power: return "#ffcc33";
                case CardType.Summon: return "#cc88ff";
                default: return "#ffffff";
            }
        }
    }
}
