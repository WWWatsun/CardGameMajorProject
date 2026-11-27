using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Networking.Connection;

namespace Game.Gameplay.UI
{
    /// <summary>
    /// Điều khiển phòng chọn Thủ lĩnh và Bộ bài (DeckSelection_Viet.unity).
    /// Toàn bộ giao diện được dựng sẵn bằng uGUI Canvas trong Scene Hierarchy.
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

        [Header("uGUI - Scene Hierarchy References")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private TextMeshProUGUI headerTitleText;
        [SerializeField] private Button backToLobbyButton;
        [SerializeField] private TextMeshProUGUI[] playerSlotTexts = new TextMeshProUGUI[4];

        [Header("uGUI - Leader Selection Cards")]
        [SerializeField] private Image[] leaderCardOutlines = new Image[4];
        [SerializeField] private TextMeshProUGUI[] leaderNameTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] leaderRoleTexts = new TextMeshProUGUI[4];
        [SerializeField] private TextMeshProUGUI[] leaderStatsTexts = new TextMeshProUGUI[4];
        [SerializeField] private Button[] leaderSelectButtons = new Button[4];
        [SerializeField] private TextMeshProUGUI[] leaderSelectButtonTexts = new TextMeshProUGUI[4];
        [SerializeField] private Image[] leaderSelectButtonBgs = new Image[4];

        [Header("uGUI - Deck List Section")]
        [SerializeField] private TextMeshProUGUI deckHeaderTitleText;
        [SerializeField] private TextMeshProUGUI deckCompositionSummaryText;
        [SerializeField] private RectTransform deckListContainer;
        [SerializeField] private GameObject[] cardRowObjects = new GameObject[20];
        [SerializeField] private TextMeshProUGUI[] cardRowTypeTexts = new TextMeshProUGUI[20];
        [SerializeField] private TextMeshProUGUI[] cardRowNameTexts = new TextMeshProUGUI[20];
        [SerializeField] private TextMeshProUGUI[] cardRowCountTexts = new TextMeshProUGUI[20];
        [SerializeField] private Button[] cardRowButtons = new Button[20];

        [Header("uGUI - Card Preview Section")]
        [SerializeField] private Image cardPreviewArtwork;
        [SerializeField] private TextMeshProUGUI cardPreviewNameText;
        [SerializeField] private TextMeshProUGUI cardPreviewTypeText;
        [SerializeField] private TextMeshProUGUI cardPreviewStatsText;
        [SerializeField] private TextMeshProUGUI cardPreviewDescriptionText;

        [Header("uGUI - Bottom Action Bar")]
        [SerializeField] private TextMeshProUGUI bottomStatusText;
        [SerializeField] private Button actionButton;
        [SerializeField] private TextMeshProUGUI actionButtonText;
        [SerializeField] private Image actionButtonBg;

        private int _selectedLeaderIndex = 0;
        private CardDataSO _previewCard;
        private bool _isClientReady = false;
        private string _statusFeedback = "";
        private readonly List<CardDataSO> _currentGroupedCards = new List<CardDataSO>();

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

        private static readonly Color[] LeaderColors = new Color[]
        {
            new Color(0.85f, 0.65f, 0.3f, 1f), // Valeria (Earth/Gold)
            new Color(1.0f, 0.35f, 0.2f, 1f),  // Ignis (Fire Red/Orange)
            new Color(0.4f, 0.9f, 0.7f, 1f),   // Lyra (Holy/Soul Teal)
            new Color(0.3f, 0.75f, 1.0f, 1f)   // Zephyr (Wind/Lightning Cyan)
        };

        private void Awake()
        {
            // Đảm bảo EventSystem và GraphicRaycaster hoạt động tốt
            var eventSystem = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystem != null && !eventSystem.gameObject.activeSelf)
            {
                eventSystem.gameObject.SetActive(true);
            }
        }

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

            SetupButtonListeners();
            SelectLeader(_selectedLeaderIndex);

            NetworkActionDispatcher.OnDeckSelectionsUpdated += HandleDeckSelectionsUpdated;
            StartCoroutine(SyncDeckSelectionCoroutine());
        }

        private void Update()
        {
            RefreshTopBarSlots();
            RefreshBottomBar();
        }

        private void OnDestroy()
        {
            NetworkActionDispatcher.OnDeckSelectionsUpdated -= HandleDeckSelectionsUpdated;
        }

        private void SetupButtonListeners()
        {
            if (backToLobbyButton != null)
            {
                backToLobbyButton.onClick.RemoveAllListeners();
                backToLobbyButton.onClick.AddListener(BackToLobby);
            }

            if (actionButton != null)
            {
                actionButton.onClick.RemoveAllListeners();
                actionButton.onClick.AddListener(OnActionButtonClicked);
            }

            if (leaderSelectButtons != null)
            {
                for (int i = 0; i < leaderSelectButtons.Length; i++)
                {
                    int leaderIdx = i;
                    if (leaderSelectButtons[i] != null)
                    {
                        leaderSelectButtons[i].onClick.RemoveAllListeners();
                        leaderSelectButtons[i].onClick.AddListener(() => SelectLeader(leaderIdx));
                    }
                }
            }

            if (cardRowButtons != null)
            {
                for (int i = 0; i < cardRowButtons.Length; i++)
                {
                    int rowIdx = i;
                    if (cardRowButtons[i] != null)
                    {
                        cardRowButtons[i].onClick.RemoveAllListeners();
                        cardRowButtons[i].onClick.AddListener(() => OnCardRowClicked(rowIdx));
                    }
                }
            }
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
                    RefreshUI();
                    yield break;
                }
                timeout -= 0.1f;
                yield return new WaitForSeconds(0.1f);
            }
        }

        private void HandleDeckSelectionsUpdated(ulong[] clientIds, int[] leaderIndices, bool[] readyStates)
        {
            RefreshTopBarSlots();
            RefreshBottomBar();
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
                PlayerPrefs.SetInt("Lobby_SelectedLeaderIndex", _selectedLeaderIndex);
                PlayerPrefs.Save();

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

            RefreshUI();
        }

        private void OnCardRowClicked(int rowIndex)
        {
            if (rowIndex >= 0 && rowIndex < _currentGroupedCards.Count)
            {
                _previewCard = _currentGroupedCards[rowIndex];
                RefreshPreview();
            }
        }

        private void OnActionButtonClicked()
        {
            var manager = NetworkConnectionManager.Instance;
            bool isConnected = manager != null && manager.IsNetworkActive;
            bool isHost = !isConnected || manager.IsHost;

            if (isHost)
            {
                StartBattle();
            }
            else
            {
                if (!_isClientReady)
                {
                    ClientConfirmReady();
                }
                else
                {
                    _isClientReady = false;
                    if (manager != null && manager.IsNetworkActive)
                    {
                        NetworkActionDispatcher.Instance?.SubmitDeckSelection(manager.LocalClientId, _selectedLeaderIndex, false);
                    }
                    RefreshBottomBar();
                }
            }
        }

        public void StartBattle()
        {
            var currentDeck = GetCurrentDeck();
            if (currentDeck == null || currentDeck.CardCount != SelectedDeckHolder.RequiredDeckSize)
            {
                _statusFeedback = $"<color=#ff4444>Bộ bài chưa đủ {SelectedDeckHolder.RequiredDeckSize} lá!</color>";
                RefreshBottomBar();
                return;
            }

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
            _statusFeedback = $"<color=#55ff55><b>ĐÃ CHỌN {lName}! ĐANG CHỜ HOST...</b></color>";

            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsNetworkActive)
            {
                ulong myId = manager.LocalClientId;
                NetworkActionDispatcher.Instance?.SubmitDeckSelection(myId, _selectedLeaderIndex, true);
            }

            RefreshBottomBar();
        }

        public void BackToLobby()
        {
            var netManager = NetworkConnectionManager.Instance;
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

        // =========================================================================
        // uGUI Refresh Functions
        // =========================================================================
        public void RefreshUI()
        {
            RefreshTopBarSlots();
            RefreshLeaderCards();
            RefreshDeckList();
            RefreshPreview();
            RefreshBottomBar();
        }

        private void RefreshTopBarSlots()
        {
            if (playerSlotTexts == null || playerSlotTexts.Length == 0) return;

            var manager = NetworkConnectionManager.Instance;
            var connectedList = manager != null ? manager.GetConnectedClientIds() : new List<ulong> { 0 };

            for (int i = 0; i < playerSlotTexts.Length; i++)
            {
                if (playerSlotTexts[i] == null) continue;

                bool isOccupied = i < connectedList.Count;
                ulong cid = isOccupied ? connectedList[i] : (ulong)i;

                var sel = manager != null ? manager.GetPlayerSelection(cid) : new PlayerDeckSelection(cid, _selectedLeaderIndex, "Valeria", i == 0);
                string leaderName = SelectedDeckHolder.GetLeaderName(sel.LeaderIndex);
                Color leaderColor = SelectedDeckHolder.GetLeaderColor(sel.LeaderIndex);
                string hexColor = ColorUtility.ToHtmlStringRGB(leaderColor);

                string tag = (i == 0) ? "[HOST]" : $"[P{i + 1}]";
                string statusText = isOccupied ? (sel.IsReady ? "<color=#55ff55>READY</color>" : "<color=#ffff00>CHOOSING</color>") : "<color=#666666>EMPTY</color>";

                if (isOccupied)
                {
                    playerSlotTexts[i].text = $"<b>{tag}</b> <color=#{hexColor}>{leaderName}</color> [{statusText}]";
                }
                else
                {
                    playerSlotTexts[i].text = $"<color=#666666>{tag} Trống</color>";
                }
            }
        }

        private void RefreshLeaderCards()
        {
            int count = prebuiltDecks != null ? prebuiltDecks.Length : 0;
            for (int i = 0; i < 4; i++)
            {
                bool hasDeck = i < count;
                var deck = hasDeck ? prebuiltDecks[i] : null;
                var leader = deck != null ? deck.LeaderCard : null;
                bool isSelected = (_selectedLeaderIndex == i);

                Color themeColor = (i < LeaderColors.Length) ? LeaderColors[i] : Color.white;
                string hexColor = ColorUtility.ToHtmlStringRGB(themeColor);

                if (leaderNameTexts != null && i < leaderNameTexts.Length && leaderNameTexts[i] != null)
                {
                    string leaderName = leader != null ? leader.LeaderName : (deck != null ? deck.DeckName : $"Thủ lĩnh {i + 1}");
                    leaderNameTexts[i].text = $"<color=#{hexColor}><b>{leaderName}</b></color>";
                }

                if (leaderRoleTexts != null && i < leaderRoleTexts.Length && leaderRoleTexts[i] != null)
                {
                    leaderRoleTexts[i].text = (i < LeaderRoleDescriptions.Length) ? LeaderRoleDescriptions[i] : "";
                }

                if (leaderStatsTexts != null && i < leaderStatsTexts.Length && leaderStatsTexts[i] != null)
                {
                    if (leader != null)
                    {
                        string ultiName = leader.UltimateAbilityCard != null ? leader.UltimateAbilityCard.CardName : "Chưa có";
                        leaderStatsTexts[i].text = $"Máu thưởng: <color=#55ff55><b>+{leader.BaseBonusHp} HP</b></color> | Tốc độ hồi: <color=#55ffff><b>{leader.CooldownRecoveryRate:F2}x</b></color>\nChiêu cuối (Ulti): <color=#ffdd44><b>{ultiName}</b></color>";
                    }
                    else
                    {
                        leaderStatsTexts[i].text = "";
                    }
                }

                if (leaderCardOutlines != null && i < leaderCardOutlines.Length && leaderCardOutlines[i] != null)
                {
                    leaderCardOutlines[i].color = isSelected ? new Color(1f, 0.85f, 0.2f, 1f) : new Color(0.2f, 0.25f, 0.35f, 0.8f);
                }

                bool isUnlocked = SelectedDeckHolder.IsLeaderUnlocked(i);

                if (leaderSelectButtonTexts != null && i < leaderSelectButtonTexts.Length && leaderSelectButtonTexts[i] != null)
                {
                    if (isSelected)
                    {
                        leaderSelectButtonTexts[i].text = "ĐANG CHỌN";
                    }
                    else if (!isUnlocked)
                    {
                        leaderSelectButtonTexts[i].text = "CHƯA MỞ KHÓA";
                    }
                    else
                    {
                        leaderSelectButtonTexts[i].text = "CHỌN THỦ LĨNH NÀY";
                    }
                }

                if (leaderSelectButtonBgs != null && i < leaderSelectButtonBgs.Length && leaderSelectButtonBgs[i] != null)
                {
                    if (isSelected)
                    {
                        leaderSelectButtonBgs[i].color = new Color(0.15f, 0.75f, 0.25f, 1f);
                    }
                    else if (!isUnlocked)
                    {
                        leaderSelectButtonBgs[i].color = new Color(0.35f, 0.35f, 0.4f, 1f);
                    }
                    else
                    {
                        leaderSelectButtonBgs[i].color = new Color(0.25f, 0.35f, 0.5f, 1f);
                    }
                }

                if (leaderSelectButtons != null && i < leaderSelectButtons.Length && leaderSelectButtons[i] != null)
                {
                    leaderSelectButtons[i].interactable = isUnlocked;
                }
            }
        }

        private void RefreshDeckList()
        {
            var currentDeck = GetCurrentDeck();
            var leader = currentDeck != null ? currentDeck.LeaderCard : null;
            string lName = leader != null ? leader.LeaderName : "Thủ lĩnh";
            int cardCount = currentDeck != null ? currentDeck.CardCount : 0;

            if (deckHeaderTitleText != null)
            {
                int req = SelectedDeckHolder.RequiredDeckSize;
                deckHeaderTitleText.text = $"<b>BỘ BÀI CỦA {lName.ToUpper()} (<color=#55ff55>{cardCount} / {req} LÁ</color>)</b>";
            }

            if (deckCompositionSummaryText != null && currentDeck != null)
            {
                deckCompositionSummaryText.text = $"Thành phần: Tấn công: <color=#ff6666><b>{currentDeck.AttackCount}</b></color> | Kỹ năng: <color=#66bbff><b>{currentDeck.SkillCount}</b></color> | Sức mạnh: <color=#ffcc33><b>{currentDeck.PowerCount}</b></color> | ICD TB: <b>{currentDeck.AverageCooldown:F1}s</b>";
            }

            _currentGroupedCards.Clear();
            var grouped = new Dictionary<string, (CardDataSO Card, int Count)>();

            if (currentDeck != null && currentDeck.Cards != null)
            {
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
            }

            var entries = new List<(CardDataSO Card, int Count)>(grouped.Values);
            for (int i = 0; i < entries.Count; i++)
            {
                _currentGroupedCards.Add(entries[i].Card);
            }

            if (cardRowObjects != null)
            {
                for (int i = 0; i < cardRowObjects.Length; i++)
                {
                    if (cardRowObjects[i] == null) continue;

                    if (i < entries.Count)
                    {
                        cardRowObjects[i].SetActive(true);
                        var entry = entries[i];
                        var card = entry.Card;

                        if (cardRowTypeTexts != null && i < cardRowTypeTexts.Length && cardRowTypeTexts[i] != null)
                        {
                            string typeColor = GetCardTypeColor(card.Type);
                            cardRowTypeTexts[i].text = $"<color={typeColor}>[{card.Type}]</color>";
                        }

                        if (cardRowNameTexts != null && i < cardRowNameTexts.Length && cardRowNameTexts[i] != null)
                        {
                            cardRowNameTexts[i].text = $"<b>{card.CardName}</b> <color=#aaaaaa>(ICD: {card.InitialCooldown:F1}s)</color>";
                        }

                        if (cardRowCountTexts != null && i < cardRowCountTexts.Length && cardRowCountTexts[i] != null)
                        {
                            cardRowCountTexts[i].text = $"<color=#ffdd44><b>x{entry.Count}</b></color>";
                        }
                    }
                    else
                    {
                        cardRowObjects[i].SetActive(false);
                    }
                }
            }
        }

        private void RefreshPreview()
        {
            if (_previewCard != null)
            {
                if (cardPreviewArtwork != null)
                {
                    if (_previewCard.CardArtwork != null)
                    {
                        cardPreviewArtwork.gameObject.SetActive(true);
                        cardPreviewArtwork.sprite = _previewCard.CardArtwork;
                    }
                    else
                    {
                        cardPreviewArtwork.gameObject.SetActive(false);
                    }
                }

                if (cardPreviewNameText != null)
                {
                    cardPreviewNameText.text = $"<color=#ffdd44><b>{_previewCard.CardName}</b></color>";
                }

                if (cardPreviewTypeText != null)
                {
                    string typeColor = GetCardTypeColor(_previewCard.Type);
                    cardPreviewTypeText.text = $"Loại: <color={typeColor}><b>{_previewCard.Type}</b></color> | Phẩm cấp: <b>{_previewCard.Rarity}</b>";
                }

                if (cardPreviewStatsText != null)
                {
                    cardPreviewStatsText.text = $"Hồi chiêu (ICD): <color=#55ffff><b>{_previewCard.InitialCooldown:F1}s</b></color> | Tầm đánh: <b>{_previewCard.CastRange}m</b>";
                }

                if (cardPreviewDescriptionText != null)
                {
                    string desc = !string.IsNullOrEmpty(_previewCard.Description) ? _previewCard.Description : "Không có mô tả chi tiết.";
                    cardPreviewDescriptionText.text = desc;
                }
            }
            else
            {
                if (cardPreviewArtwork != null) cardPreviewArtwork.gameObject.SetActive(false);
                if (cardPreviewNameText != null) cardPreviewNameText.text = "<color=#888888>Chưa chọn thẻ bài</color>";
                if (cardPreviewTypeText != null) cardPreviewTypeText.text = "";
                if (cardPreviewStatsText != null) cardPreviewStatsText.text = "";
                if (cardPreviewDescriptionText != null) cardPreviewDescriptionText.text = "Bấm vào một thẻ bài ở danh sách bên cạnh để xem chi tiết.";
            }
        }

        private void RefreshBottomBar()
        {
            var currentDeck = GetCurrentDeck();
            var leader = currentDeck != null ? currentDeck.LeaderCard : null;
            string lName = leader != null ? leader.LeaderName : "Chưa chọn";
            int count = currentDeck != null ? currentDeck.CardCount : 0;

            if (bottomStatusText != null)
            {
                if (!string.IsNullOrEmpty(_statusFeedback))
                {
                    bottomStatusText.text = _statusFeedback;
                }
                else
                {
                    int req = SelectedDeckHolder.RequiredDeckSize;
                    bottomStatusText.text = count == req
                        ? $"<color=#55ff55><b>Đã chọn: {lName} ({count}/{req} lá). Sẵn sàng vào trận!</b></color>"
                        : $"<color=#ffaa00><b>Cần đủ {req} lá để vào trận (Hiện có: {count}/{req}).</b></color>";
                }
            }

            var manager = NetworkConnectionManager.Instance;
            bool isConnected = manager != null && manager.IsNetworkActive;
            bool isHost = !isConnected || manager.IsHost;

            if (actionButton != null && actionButtonText != null)
            {
                if (isHost)
                {
                    bool allClientsReady = true;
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
                    actionButton.interactable = canStart;
                    actionButtonText.text = allClientsReady
                        ? "VÀO TRẬN"
                        : "VÀO TRẬN (CHỜ ĐỒNG ĐỘI)";

                    if (actionButtonBg != null)
                    {
                        actionButtonBg.color = allClientsReady ? new Color(0.2f, 0.85f, 0.3f, 1f) : new Color(1.0f, 0.65f, 0.2f, 1f);
                    }
                }
                else
                {
                    actionButton.interactable = true;
                    if (!_isClientReady)
                    {
                        actionButtonText.text = $"XÁC NHẬN CHỌN {lName.ToUpper()} (READY)";
                        if (actionButtonBg != null)
                        {
                            actionButtonBg.color = new Color(0.2f, 0.6f, 1.0f, 1f);
                        }
                    }
                    else
                    {
                        actionButtonText.text = $"ĐÃ READY ({lName}) - BẤM ĐỂ ĐỔI THỦ LĨNH";
                        if (actionButtonBg != null)
                        {
                            actionButtonBg.color = new Color(0.25f, 0.75f, 0.35f, 1f);
                        }
                    }
                }
            }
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
