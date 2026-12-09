using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Presentation.UI;

namespace Game.DeckBuilder.UI
{
    /// <summary>
    /// Card Database window:
    /// - When no leader is chosen yet, displays ONLY the Leader cards to pick first.
    /// - Once a leader is chosen, displays ONLY cards matching the leader's 2 colors (+ Neutral),
    ///   with search, type filter, element filter, sort, copy badges, and hover inspection.
    /// </summary>
    public class CardPoolPanelUI : MonoBehaviour
    {
        public enum SortMode
        {
            DefaultElement = 0,
            NameAZ = 1,
            CooldownLowHigh = 2,
            RarityHighLow = 3,
            RecentAcquired = 4
        }

        [Header("Leader Mode (When No Leader Chosen)")]
        [SerializeField] private GameObject leadersScrollView;
        [SerializeField] private Transform leadersGridContainer;
        [SerializeField] private LeaderPickerCardUI leaderCardPrefab;
        [SerializeField] private GameObject leaderInstructionBanner;

        [Header("Card Mode (After Leader Chosen)")]
        [SerializeField] private GameObject cardsScrollView;
        [SerializeField] private Transform cardsGridContainer;
        [SerializeField] private DeckBuilderCardThumbnailUI cardThumbnailPrefab;
        [SerializeField] private CardDisplayUI cardVisualPrefab;

        [Header("Shared Header & Filters")]
        [SerializeField] private TextMeshProUGUI headerCountText;
        [SerializeField] private TMP_InputField searchInputField;
        [SerializeField] private GameObject cardFiltersGroup;
        [SerializeField] private TMP_Dropdown typeFilterDropdown;
        [SerializeField] private TMP_Dropdown sortDropdown;
        [SerializeField] private GameObject elementFilterRow;
        [SerializeField] private TextMeshProUGUI emptyStateText;

        [Tooltip("Ordered: [0]=All, [1]=Neutral, [2]=Fire, [3]=Water, [4]=Earth, [5]=Air, [6]=Light, [7]=Dark")]
        [SerializeField] private Button[] elementFilterButtons = new Button[8];
        [SerializeField] private Image[] elementFilterOutlines = new Image[8];

        private readonly List<LeaderPickerCardUI> _leaderPool = new List<LeaderPickerCardUI>();
        private readonly List<DeckBuilderCardThumbnailUI> _cardPool = new List<DeckBuilderCardThumbnailUI>();
        private readonly List<DeckBuilderCardThumbnailUI> _workingCards = new List<DeckBuilderCardThumbnailUI>();

        private CardDatabaseSO _database;
        private DeckBuilderModel _model;

        private string _searchQuery = string.Empty;
        private ElementType? _selectedElementFilter = null;
        private CardType? _selectedTypeFilter = null;
        private SortMode _sortMode = SortMode.DefaultElement;

        public DeckBuilderCardThumbnailUI CardThumbnailPrefab => cardThumbnailPrefab;
        public bool SuppressHover { get; set; }

        public event Action<LeaderCardSO> OnLeaderSelected;
        public event Action<LeaderCardSO> OnLeaderHovered;
        public event Action OnLeaderUnhovered;

        public event Action<CardDataSO> OnCardAddRequested;
        public event Action<CardDataSO> OnCardRemoveRequested;
        public event Action<CardDataSO> OnCardHovered;
        public event Action<CardDataSO> OnCardUnhovered;
        public event Action<DeckBuilderCardThumbnailUI, PointerEventData> OnCardDragStarted;
        public event Action<DeckBuilderCardThumbnailUI, PointerEventData> OnCardDragging;
        public event Action<DeckBuilderCardThumbnailUI, PointerEventData> OnCardDragEnded;

        public bool CanSelectLeader { get; set; } = true;
        public bool UseRunInventoryLimits { get; set; } = true;
        public bool ShowOnlyOwnedLeaders { get; set; } = false;
        public Func<LeaderCardSO, bool> LeaderOwnershipPredicate { get; set; }

        public bool IsLeaderOwned(LeaderCardSO leader)
        {
            if (leader == null) return false;
            if (LeaderOwnershipPredicate != null)
            {
                return LeaderOwnershipPredicate(leader);
            }

            if (!string.IsNullOrEmpty(leader.LeaderId))
            {
                return Game.Core.Inventory.PlayerInventoryManager.IsLeaderOwned(leader.LeaderId);
            }

            for (int idx = 0; idx < 4; idx++)
            {
                var pre = Game.Core.Deck.SelectedDeckHolder.GetPrebuiltDeck(idx);
                if (pre != null && pre.LeaderCard == leader)
                {
                    return Game.Core.Deck.SelectedDeckHolder.IsLeaderUnlocked(idx);
                }
            }

            return false;
        }

        public List<LeaderCardSO> GetVisibleLeaders()
        {
            var result = new List<LeaderCardSO>();
            for (int i = 0; i < _leaderPool.Count; i++)
            {
                var cardUI = _leaderPool[i];
                if (cardUI != null && cardUI.gameObject.activeSelf && cardUI.Leader != null)
                {
                    result.Add(cardUI.Leader);
                }
            }
            return result;
        }

        private void Awake()
        {
            BindFilterControls();
        }

        private void OnEnable()
        {
            var inv = Game.Core.Deck.PlayerRunInventory.ExistingInstance;
            if (inv != null)
            {
                inv.OnInventoryUpdated -= HandleInventoryUpdated;
                inv.OnInventoryUpdated += HandleInventoryUpdated;
            }
        }

        private void OnDisable()
        {
            var inv = Game.Core.Deck.PlayerRunInventory.ExistingInstance;
            if (inv != null)
            {
                inv.OnInventoryUpdated -= HandleInventoryUpdated;
            }
        }

        private void OnDestroy()
        {
            ClearPools();
        }

        private void HandleInventoryUpdated()
        {
            EnsureInventoryCardsInPool();
            RefreshView();
        }

        public void Initialize(CardDatabaseSO database, DeckBuilderModel model)
        {
            _database = database;
            _model = model;

            PopulateDropdowns();
            BuildPools();
            RefreshView();
        }

        public void ResetFiltersToDefault()
        {
            _searchQuery = string.Empty;
            _selectedElementFilter = null;
            _selectedTypeFilter = null;
            _sortMode = SortMode.DefaultElement;

            if (searchInputField != null) searchInputField.SetTextWithoutNotify(string.Empty);
            if (typeFilterDropdown != null) typeFilterDropdown.SetValueWithoutNotify(0);
            if (sortDropdown != null) sortDropdown.SetValueWithoutNotify(0);

            RefreshView();
        }

        public void RefreshView()
        {
            bool hasLeader = (_model != null && _model.HasLeader) || !CanSelectLeader;

            if (leadersScrollView != null) leadersScrollView.SetActive(!hasLeader && CanSelectLeader);
            if (leaderInstructionBanner != null) leaderInstructionBanner.SetActive(!hasLeader && CanSelectLeader);

            if (cardsScrollView != null) cardsScrollView.SetActive(hasLeader);
            if (cardFiltersGroup != null) cardFiltersGroup.SetActive(hasLeader);
            if (elementFilterRow != null) elementFilterRow.SetActive(hasLeader);

            if (!hasLeader && CanSelectLeader)
            {
                RefreshLeaderMode();
            }
            else
            {
                RefreshCardMode();
            }
        }

        private void RefreshLeaderMode()
        {
            int visibleCount = 0;
            for (int i = 0; i < _leaderPool.Count; i++)
            {
                var cardUI = _leaderPool[i];
                var leader = cardUI != null ? cardUI.Leader : null;
                if (leader == null) continue;

                bool isOwned = IsLeaderOwned(leader);
                if (ShowOnlyOwnedLeaders && !isOwned)
                {
                    cardUI.gameObject.SetActive(false);
                    continue;
                }

                bool matches = string.IsNullOrEmpty(_searchQuery) ||
                               (leader.LeaderName != null && leader.LeaderName.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0) ||
                               CardColorUtility.GetElementDisplayName(leader.PrimaryElement).IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0 ||
                               CardColorUtility.GetElementDisplayName(leader.SecondaryElement).IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;

                cardUI.gameObject.SetActive(matches);
                if (matches)
                {
                    cardUI.SetSelected(false);
                    bool locked = !ShowOnlyOwnedLeaders && !UseRunInventoryLimits && !isOwned;
                    cardUI.SetLocked(locked);
                    visibleCount++;
                }
            }

            if (headerCountText != null)
            {
                headerCountText.text = ShowOnlyOwnedLeaders
                    ? $"CHỌN THỦ LĨNH SỞ HỮU ({visibleCount})"
                    : $"STEP 1: PICK A LEADER ({visibleCount} / {_leaderPool.Count})";
            }

            if (emptyStateText != null)
            {
                emptyStateText.text = ShowOnlyOwnedLeaders
                    ? "Bạn chưa sở hữu Thủ lĩnh nào phù hợp."
                    : "No leaders match your search.";
                emptyStateText.gameObject.SetActive(visibleCount == 0);
            }
        }

        private void RefreshCardMode()
        {
            EnsureInventoryCardsInPool();

            if (_model?.Leader == null)
            {
                if (emptyStateText != null)
                {
                    emptyStateText.text = "Leader is being loaded...";
                    emptyStateText.gameObject.SetActive(true);
                }
                return;
            }

            if (_selectedElementFilter.HasValue && !_model.Leader.SupportsElement(_selectedElementFilter.Value))
            {
                _selectedElementFilter = null;
            }

            UpdateElementFilterButtonsForLeader();

            _workingCards.Clear();
            int totalEligible = 0;

            for (int i = 0; i < _cardPool.Count; i++)
            {
                var thumb = _cardPool[i];
                var card = thumb != null ? thumb.Card : null;
                if (card == null) continue;

                // Strictly only show cards belonging to the leader's two colors (+ Neutral)
                bool eligible = _model.IsCardElementAllowed(card);
                if (!eligible)
                {
                    thumb.gameObject.SetActive(false);
                    continue;
                }

                var runInv = UseRunInventoryLimits ? Game.Core.Deck.PlayerRunInventory.ExistingInstance : null;
                bool useInv = runInv != null && runInv.IsActive;

                int ownedCopies = useInv
                    ? runInv.GetOwnedCount(card)
                    : DeckBuilderModel.MaxCopiesPerCard;

                if (ownedCopies <= 0)
                {
                    thumb.gameObject.SetActive(false);
                    continue;
                }

                totalEligible++;

                bool matches = MatchesCardFilters(card);
                thumb.gameObject.SetActive(matches);

                if (matches)
                {
                    int copies = _model.GetCopyCount(card);
                    int maxAllowed = Mathf.Min(ownedCopies, DeckBuilderModel.MaxCopiesPerCard);
                    thumb.RefreshState(copies, maxAllowed, true, _model.IsDeckFull);

                    CardPackAcquisitionStatus acqStatus = CardPackAcquisitionStatus.None;
                    int copiesGained = 0;
                    var invForBadge = UseRunInventoryLimits ? Game.Core.Deck.PlayerRunInventory.ExistingInstance : null;
                    if (invForBadge != null)
                    {
                        acqStatus = invForBadge.GetLastSessionCardStatus(card);
                        copiesGained = invForBadge.GetLastSessionCopiesGained(card);
                    }
                    thumb.SetAcquisitionStatus(acqStatus, copiesGained);

                    _workingCards.Add(thumb);
                }
            }

            SortWorkingCards();

            for (int i = 0; i < _workingCards.Count; i++)
            {
                _workingCards[i].transform.SetSiblingIndex(i);
            }

            int lastPackCardsCount = 0;
            var runInvSummary = UseRunInventoryLimits ? Game.Core.Deck.PlayerRunInventory.ExistingInstance : null;
            if (runInvSummary != null)
            {
                for (int i = 0; i < _workingCards.Count; i++)
                {
                    if (_workingCards[i]?.Card != null && runInvSummary.GetLastSessionCardStatus(_workingCards[i].Card) != CardPackAcquisitionStatus.None)
                    {
                        lastPackCardsCount++;
                    }
                }
            }

            if (headerCountText != null)
            {
                if (lastPackCardsCount > 0)
                {
                    headerCountText.text = $"CARD DATABASE ({_workingCards.Count} / {totalEligible})  •  <color=#FFD166><b>{lastPackCardsCount} TỪ GÓI VỪA MỞ</b></color>";
                }
                else
                {
                    headerCountText.text = $"CARD DATABASE ({_workingCards.Count} / {totalEligible})";
                }
            }

            if (emptyStateText != null)
            {
                emptyStateText.text = "No cards match the current filter.";
                emptyStateText.gameObject.SetActive(_workingCards.Count == 0);
            }
        }

        private void BindFilterControls()
        {
            if (searchInputField != null)
            {
                searchInputField.onValueChanged.AddListener(val =>
                {
                    _searchQuery = val != null ? val.Trim() : string.Empty;
                    RefreshView();
                });
            }

            if (typeFilterDropdown != null)
            {
                typeFilterDropdown.onValueChanged.AddListener(idx =>
                {
                    _selectedTypeFilter = idx <= 0 ? null : (CardType?)(idx - 1);
                    RefreshView();
                });
            }

            if (sortDropdown != null)
            {
                sortDropdown.onValueChanged.AddListener(idx =>
                {
                    _sortMode = (SortMode)Mathf.Clamp(idx, 0, 4);
                    RefreshView();
                });
            }

            for (int i = 0; i < elementFilterButtons.Length; i++)
            {
                if (elementFilterButtons[i] == null) continue;
                int captured = i;
                elementFilterButtons[i].onClick.AddListener(() =>
                {
                    _selectedElementFilter = captured == 0 ? null : (ElementType?)(captured - 1);
                    RefreshView();
                });
            }
        }

        private void PopulateDropdowns()
        {
            if (typeFilterDropdown != null && typeFilterDropdown.options.Count == 0)
            {
                typeFilterDropdown.AddOptions(new List<string>
                {
                    "All Types", "Attack", "Skill", "Power", "Status", "Summon"
                });
            }

            if (sortDropdown != null && sortDropdown.options.Count == 0)
            {
                sortDropdown.AddOptions(new List<string>
                {
                    "Sort: Element", "Sort: Name (A-Z)", "Sort: Cooldown", "Sort: Rarity", "Sort: Last Pack"
                });
            }
        }

        private void BuildPools()
        {
            ClearPools();

            if (_database == null) return;

            if (_database.AllLeaders != null && leaderCardPrefab != null && leadersGridContainer != null)
            {
                for (int i = 0; i < _database.AllLeaders.Count; i++)
                {
                    var leader = _database.AllLeaders[i];
                    if (leader == null) continue;

                    var leaderUI = Instantiate(leaderCardPrefab, leadersGridContainer);
                    leaderUI.Setup(leader, false);
                    leaderUI.OnSelected += HandleLeaderClicked;
                    leaderUI.OnHovered += HandleLeaderHovered;
                    leaderUI.OnUnhovered += HandleLeaderUnhovered;
                    _leaderPool.Add(leaderUI);
                }
            }

            if (_database.AllCards != null && (cardThumbnailPrefab != null || cardVisualPrefab != null) && cardsGridContainer != null)
            {
                for (int i = 0; i < _database.AllCards.Count; i++)
                {
                    var card = _database.AllCards[i];
                    if (card == null) continue;

                    CreateThumbnailInstance(card);
                }
            }

            EnsureInventoryCardsInPool();
        }

        /// <summary>
        /// Guarantees that any cards unlocked or collected into PlayerRunInventory during the run
        /// have active thumbnail objects in the card pool.
        /// </summary>
        public void EnsureInventoryCardsInPool()
        {
            var runInv = UseRunInventoryLimits ? Game.Core.Deck.PlayerRunInventory.ExistingInstance : null;
            if (runInv == null || !runInv.IsActive)
            {
                return;
            }

            var invCards = runInv.InventoryCards;
            if (invCards == null || invCards.Count == 0) return;

            for (int i = 0; i < invCards.Count; i++)
            {
                var card = invCards[i];
                if (card == null) continue;

                string targetKey = Game.DeckBuilder.DeckBuilderModel.GetCardKey(card);
                bool alreadyInPool = false;
                for (int j = 0; j < _cardPool.Count; j++)
                {
                    if (_cardPool[j] != null && _cardPool[j].Card != null)
                    {
                        if (_cardPool[j].Card == card || string.Equals(Game.DeckBuilder.DeckBuilderModel.GetCardKey(_cardPool[j].Card), targetKey, StringComparison.OrdinalIgnoreCase))
                        {
                            alreadyInPool = true;
                            break;
                        }
                    }
                }

                if (!alreadyInPool && (cardThumbnailPrefab != null || cardVisualPrefab != null) && cardsGridContainer != null)
                {
                    CreateThumbnailInstance(card);
                }
            }
        }

        private DeckBuilderCardThumbnailUI CreateThumbnailInstance(CardDataSO card)
        {
            DeckBuilderCardThumbnailUI thumb = null;
            if (cardThumbnailPrefab != null)
            {
                thumb = Instantiate(cardThumbnailPrefab, cardsGridContainer);
            }
            else if (cardVisualPrefab != null)
            {
                CardDisplayUI display = Instantiate(cardVisualPrefab, cardsGridContainer);
                thumb = display.GetComponent<DeckBuilderCardThumbnailUI>() ?? display.gameObject.AddComponent<DeckBuilderCardThumbnailUI>();
            }

            if (thumb == null) return null;

            thumb.Setup(card);
            thumb.OnLeftClicked += HandleCardLeftClicked;
            thumb.OnRightClicked += HandleCardRightClicked;
            thumb.OnHovered += HandleCardHovered;
            thumb.OnUnhovered += HandleCardUnhovered;
            thumb.OnDragStarted += HandleThumbDragStarted;
            thumb.OnDragging += HandleThumbDragging;
            thumb.OnDragEnded += HandleThumbDragEnded;
            _cardPool.Add(thumb);
            return thumb;
        }

        private void ClearPools()
        {
            for (int i = 0; i < _leaderPool.Count; i++)
            {
                if (_leaderPool[i] != null)
                {
                    _leaderPool[i].OnSelected -= HandleLeaderClicked;
                    _leaderPool[i].OnHovered -= HandleLeaderHovered;
                    _leaderPool[i].OnUnhovered -= HandleLeaderUnhovered;
                    Destroy(_leaderPool[i].gameObject);
                }
            }
            _leaderPool.Clear();

            for (int i = 0; i < _cardPool.Count; i++)
            {
                if (_cardPool[i] != null)
                {
                    _cardPool[i].OnLeftClicked -= HandleCardLeftClicked;
                    _cardPool[i].OnRightClicked -= HandleCardRightClicked;
                    _cardPool[i].OnHovered -= HandleCardHovered;
                    _cardPool[i].OnUnhovered -= HandleCardUnhovered;
                    _cardPool[i].OnDragStarted -= HandleThumbDragStarted;
                    _cardPool[i].OnDragging -= HandleThumbDragging;
                    _cardPool[i].OnDragEnded -= HandleThumbDragEnded;
                    Destroy(_cardPool[i].gameObject);
                }
            }
            _cardPool.Clear();
            _workingCards.Clear();
        }

        private bool MatchesCardFilters(CardDataSO card)
        {
            if (_selectedElementFilter.HasValue && card.Element != _selectedElementFilter.Value)
            {
                return false;
            }

            if (_selectedTypeFilter.HasValue && card.Type != _selectedTypeFilter.Value)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(_searchQuery))
            {
                bool matchName = card.CardName != null && card.CardName.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchDesc = card.Description != null && card.Description.IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchElement = CardColorUtility.GetElementDisplayName(card.Element).IndexOf(_searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!matchName && !matchDesc && !matchElement)
                {
                    return false;
                }
            }

            return true;
        }

        private void SortWorkingCards()
        {
            _workingCards.Sort((a, b) =>
            {
                var ca = a.Card;
                var cb = b.Card;

                if (_sortMode == SortMode.RecentAcquired)
                {
                    int sa = GetAcquisitionPriority(ca);
                    int sb = GetAcquisitionPriority(cb);
                    if (sa != sb) return sa.CompareTo(sb);
                }
                else if (_sortMode == SortMode.DefaultElement)
                {
                    int oa = GetLeaderElementPriority(ca.Element);
                    int ob = GetLeaderElementPriority(cb.Element);
                    if (oa != ob) return oa.CompareTo(ob);
                }
                else if (_sortMode == SortMode.CooldownLowHigh)
                {
                    int cdCmp = ca.InitialCooldown.CompareTo(cb.InitialCooldown);
                    if (cdCmp != 0) return cdCmp;
                }
                else if (_sortMode == SortMode.RarityHighLow)
                {
                    int rCmp = cb.Rarity.CompareTo(ca.Rarity);
                    if (rCmp != 0) return rCmp;
                }

                return string.Compare(ca.CardName, cb.CardName, StringComparison.OrdinalIgnoreCase);
            });
        }

        private int GetAcquisitionPriority(CardDataSO card)
        {
            if (card == null || Game.Core.Deck.PlayerRunInventory.Instance == null) return 3;
            var st = Game.Core.Deck.PlayerRunInventory.Instance.GetLastSessionCardStatus(card);
            if (st == CardPackAcquisitionStatus.New) return 0;
            if (st == CardPackAcquisitionStatus.MoreCopies) return 1;
            return 2;
        }

        private int GetLeaderElementPriority(ElementType element)
        {
            if (_model?.Leader != null)
            {
                if (element == _model.Leader.PrimaryElement) return 0;
                if (element == _model.Leader.SecondaryElement) return 1;
            }
            if (element == ElementType.Neutral) return 2;
            return 3 + (int)element;
        }

        private void UpdateElementFilterButtonsForLeader()
        {
            for (int i = 0; i < elementFilterButtons.Length; i++)
            {
                if (elementFilterButtons[i] == null) continue;

                if (i == 0)
                {
                    elementFilterButtons[i].gameObject.SetActive(true);
                }
                else
                {
                    var el = (ElementType)(i - 1);
                    bool supported = _model != null && _model.HasLeader && _model.Leader.SupportsElement(el);
                    elementFilterButtons[i].gameObject.SetActive(supported);
                }
            }

            for (int i = 0; i < elementFilterOutlines.Length; i++)
            {
                if (elementFilterOutlines[i] == null) continue;

                bool isSelected = (i == 0 && !_selectedElementFilter.HasValue) ||
                                  (i > 0 && _selectedElementFilter.HasValue && (int)_selectedElementFilter.Value == (i - 1));
                elementFilterOutlines[i].enabled = isSelected;
            }
        }

        private void HandleLeaderClicked(LeaderCardSO leader) => OnLeaderSelected?.Invoke(leader);
        private void HandleLeaderHovered(LeaderCardSO leader) => OnLeaderHovered?.Invoke(leader);
        private void HandleLeaderUnhovered(LeaderCardSO _) => OnLeaderUnhovered?.Invoke();

        private void HandleCardLeftClicked(CardDataSO card) => OnCardAddRequested?.Invoke(card);
        private void HandleCardRightClicked(CardDataSO card) => OnCardRemoveRequested?.Invoke(card);
        private void HandleCardHovered(CardDataSO card)
        {
            if (!SuppressHover) OnCardHovered?.Invoke(card);
        }
        private void HandleCardUnhovered(CardDataSO card)
        {
            if (!SuppressHover) OnCardUnhovered?.Invoke(card);
        }
        private void HandleThumbDragStarted(DeckBuilderCardThumbnailUI thumb, PointerEventData eventData) => OnCardDragStarted?.Invoke(thumb, eventData);
        private void HandleThumbDragging(DeckBuilderCardThumbnailUI thumb, PointerEventData eventData) => OnCardDragging?.Invoke(thumb, eventData);
        private void HandleThumbDragEnded(DeckBuilderCardThumbnailUI thumb, PointerEventData eventData) => OnCardDragEnded?.Invoke(thumb, eventData);
    }
}
