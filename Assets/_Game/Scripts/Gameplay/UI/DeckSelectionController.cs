using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core.Cards;
using Game.Core.Deck;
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

        private static readonly string[] LeaderAssetNames = new string[]
        {
            "Deck_Valeria",
            "Deck_Ignis",
            "Deck_Lyra",
            "Deck_Zephyr"
        };

        private static readonly string[] LeaderRoleDescriptions = new string[]
        {
            "🛡 TANK / PHÒNG THỦ: Cực trâu bò, tạo giáp dày và bảo vệ đồng đội.",
            "🔥 SÁT THƯƠNG / BÃO LỬA: Dồn sát thương phép cực mạnh, thiêu đốt diện rộng.",
            "✨ HỖ TRỢ / HỒI MÁU: Hồi phục sinh lực, triệu hồi linh thú và quấy nhiễu địch.",
            "⚡ TỐC ĐỘ / KHỐNG CHẾ: Hồi chiêu nhanh 1.2x, combo liên hoàn và làm choáng."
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
            if (!SelectedDeckHolder.IsLeaderUnlocked(index)) return;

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
                _statusFeedback = $"<color=#55ff55>Đã chọn: <b>{leaderName}</b> (Bộ bài 20 lá sẵn sàng)</color>";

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
                _statusFeedback = "<color=#ff4444>Bộ bài chưa đủ 20 lá!</color>";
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

        private void OnGUI()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isConnected = manager != null && manager.IsNetworkActive;
            bool isHost = !isConnected || manager.IsHost;

            float pad = 15f;
            float topBarHeight = 50f;
            float bottomBarHeight = 60f;

            // 1. TOP HEADER BAR
            DrawTopBar(pad, pad, Screen.width - (pad * 2), topBarHeight, isConnected, isHost);

            // 2. LEADER CARDS ROW (Phần trên - 4 Thủ Lĩnh)
            float upperY = pad + topBarHeight + 8f;
            float upperHeight = Mathf.Floor((Screen.height - topBarHeight - bottomBarHeight - (pad * 3)) * 0.46f);
            DrawLeaderSelectionRow(pad, upperY, Screen.width - (pad * 2), upperHeight);

            // 3. DECK & PREVIEW SECTION (Phần dưới - 2 Cột: 20 Thẻ đã build sẵn & Chi tiết Thẻ)
            float lowerY = upperY + upperHeight + 8f;
            float lowerHeight = Screen.height - lowerY - bottomBarHeight - pad - 6f;
            DrawDeckAndPreviewSection(pad, lowerY, Screen.width - (pad * 2), lowerHeight);

            // 4. BOTTOM ACTION BAR
            float bottomY = Screen.height - bottomBarHeight - pad;
            DrawBottomBar(pad, bottomY, Screen.width - (pad * 2), bottomBarHeight, isConnected, isHost);
        }

        private void DrawTopBar(float x, float y, float w, float h, bool isConnected, bool isHost)
        {
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUILayout.BeginArea(new Rect(x + 12f, y + 5f, w - 24f, h - 10f));
            GUILayout.BeginHorizontal();

            var titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold
            };
            GUILayout.Label("<color=#ffcc00>👑 CHỌN THỦ LĨNH (4 PLAYERS)</color>", titleStyle, GUILayout.Width(270));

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
                string statusText = isOccupied ? (sel.IsReady ? "<color=#55ff55>READY</color>" : "<color=#ffff00>CHOOSING</color>") : "<color=#666666>EMPTY</color>";

                string boxContent = isOccupied
                    ? $"<b>{tag}</b> <color=#{hexColor}>{leaderName}</color> [{statusText}]"
                    : $"<color=#666666>{tag} Trống</color>";

                GUILayout.Label(boxContent, GUI.skin.box, GUILayout.Width(170), GUILayout.Height(36));
                if (i < 3) GUILayout.Space(4);
            }

            GUILayout.FlexibleSpace();

            if (GUILayout.Button("<< Về Lobby", GUILayout.Width(100), GUILayout.Height(36)))
            {
                BackToLobby();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawLeaderSelectionRow(float x, float y, float w, float h)
        {
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUILayout.BeginArea(new Rect(x + 10f, y + 8f, w - 20f, h - 16f));

            GUILayout.Label("<b>BƯỚC 1: CHỌN THỦ LĨNH CỦA BẠN (MỖI THỦ LĨNH ĐÃ ĐƯỢC BUILD SẴN BỘ BÀI 20 LÁ RIÊNG BIỆT)</b>", GUILayout.Height(20));

            int deckCount = prebuiltDecks != null ? prebuiltDecks.Length : 0;
            if (deckCount == 0)
            {
                GUILayout.Label("<color=#ff4444>Chưa nạp được 4 bộ bài pre-built! Vui lòng kiểm tra thư mục Decks.</color>");
                GUILayout.EndArea();
                return;
            }

            GUILayout.BeginHorizontal();
            float colWidth = (w - 20f - ((deckCount - 1) * 8f)) / deckCount;

            for (int i = 0; i < deckCount; i++)
            {
                var deck = prebuiltDecks[i];
                var leader = deck != null ? deck.LeaderCard : null;
                bool isSelected = _selectedLeaderIndex == i;

                Color themeColor = (i < LeaderColors.Length) ? LeaderColors[i] : Color.white;
                string hexColor = ColorUtility.ToHtmlStringRGB(themeColor);

                // Viền sáng nếu đang được chọn
                GUI.backgroundColor = isSelected ? new Color(1f, 0.9f, 0.3f, 1f) : Color.white;
                GUILayout.BeginVertical("box", GUILayout.Width(colWidth), GUILayout.ExpandHeight(true));
                GUI.backgroundColor = Color.white;

                // Tên Thủ lĩnh
                string leaderName = leader != null ? leader.LeaderName : (deck != null ? deck.DeckName : $"Thủ lĩnh {i + 1}");
                var nameStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                GUILayout.Label($"<color=#{hexColor}><b>{leaderName}</b></color>", nameStyle);

                // Role & Nguyên tố
                string roleDesc = (i < LeaderRoleDescriptions.Length) ? LeaderRoleDescriptions[i] : "";
                GUILayout.Label($"<size=11>{roleDesc}</size>", GUILayout.ExpandHeight(true));

                // Thông số cơ bản
                if (leader != null)
                {
                    GUILayout.Label($"<size=11>Máu thưởng: <color=#55ff55><b>+{leader.BaseBonusHp} HP</b></color> | Tốc độ hồi: <color=#55ffff><b>{leader.CooldownRecoveryRate:F2}x</b></color></size>");
                    if (leader.UltimateAbilityCard != null)
                    {
                        GUILayout.Label($"<size=11>Chiêu Cuối (Ulti): <color=#ffdd44><b>{leader.UltimateAbilityCard.CardName}</b></color></size>");
                    }
                }

                GUILayout.Space(4);

                // Nút Chọn
                if (isSelected)
                {
                    GUI.backgroundColor = new Color(0.2f, 0.85f, 0.3f, 1f);
                    GUILayout.Button("✔ ĐANG CHỌN", GUILayout.Height(30));
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    bool isUnlocked = SelectedDeckHolder.IsLeaderUnlocked(i);
                    if (!isUnlocked)
                    {
                        GUI.backgroundColor = new Color(0.4f, 0.4f, 0.45f, 0.6f);
                        GUILayout.Button("🔒 CHƯA MỞ KHÓA", GUILayout.Height(30));
                        GUI.backgroundColor = Color.white;
                    }
                    else if (GUILayout.Button("CHỌN THỦ LĨNH NÀY", GUILayout.Height(30)))
                    {
                        SelectLeader(i);
                    }
                }

                GUILayout.EndVertical();
                if (i < deckCount - 1) GUILayout.Space(6);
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
            GUI.Box(new Rect(x, y, col1Width, h), GUIContent.none);
            GUILayout.BeginArea(new Rect(x + 10f, y + 8f, col1Width - 20f, h - 16f));

            string lName = leader != null ? leader.LeaderName : "Thủ lĩnh";
            int cardCount = currentDeck != null ? currentDeck.CardCount : 0;
            GUILayout.Label($"<b>BỘ BÀI 20 LÁ CỦA {lName.ToUpper()} (<color=#55ff55>{cardCount} / 20 LÁ</color>)</b>", GUILayout.Height(20));

            if (currentDeck != null && currentDeck.Cards != null)
            {
                // Thống kê thành phần deck
                int atks = currentDeck.AttackCount;
                int skls = currentDeck.SkillCount;
                int pwrs = currentDeck.PowerCount;
                GUILayout.Label($"<size=11>Thành phần: Tấn công: <color=#ff6666><b>{atks}</b></color> | Kỹ năng: <color=#66bbff><b>{skls}</b></color> | Sức mạnh: <color=#ffcc33><b>{pwrs}</b></color> | ICD TB: <b>{currentDeck.AverageCooldown:F1}s</b></size>");
                GUILayout.Space(4);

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
                    GUI.backgroundColor = isPreviewed ? new Color(0.3f, 0.8f, 1f, 1f) : Color.white;
                    GUILayout.BeginHorizontal("box");
                    GUI.backgroundColor = Color.white;

                    string typeColor = GetCardTypeColor(card.Type);
                    GUILayout.Label($"<color={typeColor}>[{card.Type}]</color>", GUILayout.Width(65));

                    string label = $"<b>{card.CardName}</b> <color=#aaaaaa>(ICD: {card.InitialCooldown:F1}s)</color>";
                    if (GUILayout.Button(label, GUI.skin.label, GUILayout.ExpandWidth(true)))
                    {
                        _previewCard = card;
                    }

                    GUILayout.Label($"<color=#ffdd44><b>x{count}</b></color>", GUILayout.Width(35));

                    if (GUILayout.Button("Xem", GUILayout.Width(45), GUILayout.Height(22)))
                    {
                        _previewCard = card;
                    }

                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
            }
            else
            {
                GUILayout.Label("<color=#888888>Chưa có thẻ bài trong deck này.</color>");
            }

            GUILayout.EndArea();

            // Cột 2: Chi tiết lá bài được chọn (Preview)
            float col2X = x + col1Width + 10f;
            GUI.Box(new Rect(col2X, y, col2Width, h), GUIContent.none);
            GUILayout.BeginArea(new Rect(col2X + 12f, y + 8f, col2Width - 24f, h - 16f));

            GUILayout.Label("<b>CHI TIẾT LÁ BÀI (PREVIEW)</b>", GUILayout.Height(20));

            if (_previewCard != null)
            {
                if (_previewCard.CardArtwork != null && _previewCard.CardArtwork.texture != null)
                {
                    var tex = _previewCard.CardArtwork.texture;
                    float imgSize = Mathf.Min(col2Width - 30f, 120f);
                    GUILayout.BeginHorizontal();
                    GUILayout.FlexibleSpace();
                    GUILayout.Box(tex, GUILayout.Width(imgSize), GUILayout.Height(imgSize));
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                }

                GUILayout.Space(4);
                var pTitleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 16,
                    fontStyle = FontStyle.Bold
                };
                GUILayout.Label($"<color=#ffdd44>{_previewCard.CardName}</color>", pTitleStyle);

                string typeColor = GetCardTypeColor(_previewCard.Type);
                GUILayout.Label($"Loại: <color={typeColor}><b>{_previewCard.Type}</b></color> | Phẩm cấp: <b>{_previewCard.Rarity}</b>");
                GUILayout.Label($"Hồi chiêu ban đầu (ICD): <color=#55ffff><b>{_previewCard.InitialCooldown:F1}s</b></color> | Tầm đánh: <b>{_previewCard.CastRange}m</b>");

                GUILayout.Space(6);
                GUILayout.Label("<b>Mô tả hiệu ứng:</b>");
                var descStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    wordWrap = true
                };
                string desc = !string.IsNullOrEmpty(_previewCard.Description) ? _previewCard.Description : "Không có mô tả chi tiết.";
                GUILayout.Label(desc, descStyle, GUILayout.ExpandHeight(true));
            }
            else
            {
                GUILayout.Label("<color=#888888>Bấm vào một lá bài ở danh sách bên cạnh để xem chi tiết.</color>");
            }

            GUILayout.EndArea();
        }

        private void DrawBottomBar(float x, float y, float w, float h, bool isConnected, bool isHost)
        {
            GUI.Box(new Rect(x, y, w, h), GUIContent.none);
            GUILayout.BeginArea(new Rect(x + 15f, y + 8f, w - 30f, h - 16f));
            GUILayout.BeginHorizontal();

            var currentDeck = GetCurrentDeck();
            var leader = currentDeck != null ? currentDeck.LeaderCard : null;
            string lName = leader != null ? leader.LeaderName : "Chưa chọn";
            int count = currentDeck != null ? currentDeck.CardCount : 0;

            var centerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleLeft
            };

            string statusMsg = count == SelectedDeckHolder.RequiredDeckSize
                ? $"<color=#55ff55><b>✔ Đã chọn: {lName} ({count}/20 lá bài chuẩn). Sẵn sàng vào trận!</b></color>"
                : $"<color=#ffaa00><b>⚠ Cần đủ 20 lá để vào trận (Hiện có: {count}/20).</b></color>";

            GUILayout.Label(statusMsg, centerStyle, GUILayout.ExpandWidth(true), GUILayout.Height(44));

            GUILayout.Space(15);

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
                GUI.backgroundColor = allClientsReady ? new Color(0.2f, 0.85f, 0.3f, 1f) : new Color(1.0f, 0.65f, 0.2f, 1f);
                var playBtnStyle = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold
                };
                string btnLabel = allClientsReady
                    ? $"⚔ PLAY (TẤT CẢ SẴN SÀNG - VÀO TRẬN)"
                    : $"⚔ PLAY (VÀO TRẬN - CHỜ THÊM BẠN HOẶC START)";

                if (GUILayout.Button(btnLabel, playBtnStyle, GUILayout.Width(420), GUILayout.Height(44)))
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
                    GUI.backgroundColor = new Color(0.2f, 0.6f, 1.0f, 1f);
                    var rdyStyle = new GUIStyle(GUI.skin.button)
                    {
                        fontSize = 15,
                        fontStyle = FontStyle.Bold
                    };
                    string rdyLabel = $"✔ XÁC NHẬN CHỌN {lName.ToUpper()} (READY)";
                    if (GUILayout.Button(rdyLabel, rdyStyle, GUILayout.Width(360), GUILayout.Height(44)))
                    {
                        ClientConfirmReady();
                    }
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    GUI.backgroundColor = new Color(0.25f, 0.75f, 0.35f, 1f);
                    var waitStyle = new GUIStyle(GUI.skin.button)
                    {
                        fontSize = 13,
                        fontStyle = FontStyle.Bold
                    };
                    string waitLabel = $"✔ ĐÃ READY ({lName}) - BẤM ĐỂ ĐỔI THỦ LĨNH";
                    if (GUILayout.Button(waitLabel, waitStyle, GUILayout.Width(380), GUILayout.Height(44)))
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
