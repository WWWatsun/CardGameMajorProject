using System;
using System.Collections.Generic;
using Game.Core.Cards;
using Game.Core.Deck;

namespace Game.DeckBuilder
{
    /// <summary>
    /// Grouped representation of a unique card and its copy count inside the deck being built.
    /// </summary>
    public readonly struct DeckEntryGroup
    {
        public readonly CardDataSO Card;
        public readonly int Count;

        public DeckEntryGroup(CardDataSO card, int count)
        {
            Card = card;
            Count = count;
        }
    }

    /// <summary>
    /// Pure C# domain model managing deck-building rules and session state:
    /// - A leader card must be selected first.
    /// - Only Neutral cards or cards matching either of the leader's two colors are allowed.
    /// - Maximum 3 copies of the same card.
    /// - Standard deck size is 20 cards.
    /// </summary>
    public class DeckBuilderModel
    {
        public const int MaxDeckSize = 20;
        public const int MaxCopiesPerCard = 3;

        private readonly List<CardDataSO> _cards = new List<CardDataSO>();
        private readonly Dictionary<string, int> _copyCounts = new Dictionary<string, int>();

        public string DeckName { get; set; } = "New Custom Deck";
        public bool UseRunInventoryLimits { get; set; } = true;
        public LeaderCardSO Leader { get; private set; }
        public IReadOnlyList<CardDataSO> Cards => _cards;
        public int CardCount => _cards.Count;
        public bool HasLeader => Leader != null;
        public bool IsDeckFull => _cards.Count >= MaxDeckSize;
        public bool IsDeckComplete => Leader != null && _cards.Count == MaxDeckSize;

        public event Action<LeaderCardSO> OnLeaderChanged;
        public event Action<CardDataSO> OnCardAdded;
        public event Action<CardDataSO> OnCardRemoved;
        public event Action OnDeckCleared;
        public event Action OnDeckChanged;

        /// <summary>
        /// Selects or switches the active leader. Clears any existing cards so color constraints remain valid.
        /// </summary>
        public void SetLeader(LeaderCardSO leader)
        {
            Leader = leader;
            _cards.Clear();
            _copyCounts.Clear();

            OnLeaderChanged?.Invoke(Leader);
            OnDeckCleared?.Invoke();
            OnDeckChanged?.Invoke();
        }

        /// <summary>
        /// Returns true if the card's element is allowed under the currently selected leader.
        /// </summary>
        public bool IsCardElementAllowed(CardDataSO card)
        {
            if (Leader == null || card == null) return false;
            return Leader.SupportsElement(card.Element);
        }

        /// <summary>
        /// Returns the number of copies of the specified card currently in the deck.
        /// </summary>
        public int GetCopyCount(CardDataSO card)
        {
            if (card == null) return 0;
            string key = GetCardKey(card);
            return _copyCounts.TryGetValue(key, out int count) ? count : 0;
        }

        public bool CanAddCard(CardDataSO card)
        {
            return CanAddCard(card, out _);
        }

        /// <summary>
        /// Validates whether one more copy of the specified card can be added to the deck.
        /// </summary>
        public bool CanAddCard(CardDataSO card, out string failureReason)
        {
            if (card == null)
            {
                failureReason = "Invalid card.";
                return false;
            }

            if (Leader == null && SelectedDeckHolder.SelectedLeader != null)
            {
                Leader = SelectedDeckHolder.SelectedLeader;
            }

            if (Leader == null)
            {
                failureReason = "Pick a Leader card first before adding cards.";
                return false;
            }

            if (!IsCardElementAllowed(card))
            {
                string pName = CardColorUtility.GetElementDisplayName(Leader.PrimaryElement);
                string sName = CardColorUtility.GetElementDisplayName(Leader.SecondaryElement);
                string cardEl = CardColorUtility.GetElementDisplayName(card.Element);
                failureReason = $"{card.CardName} ({cardEl}) does not match {Leader.LeaderName}'s colors ({pName} / {sName} or Neutral).";
                return false;
            }

            if (_cards.Count >= MaxDeckSize)
            {
                failureReason = $"Deck is already full ({MaxDeckSize}/{MaxDeckSize} cards).";
                return false;
            }

            if (GetCopyCount(card) >= MaxCopiesPerCard)
            {
                failureReason = $"Copy limit reached: max {MaxCopiesPerCard} copies of {card.CardName} allowed.";
                return false;
            }

            if (UseRunInventoryLimits && Game.Core.Deck.PlayerRunInventory.ExistingInstance != null && Game.Core.Deck.PlayerRunInventory.ExistingInstance.IsActive)
            {
                int owned = Game.Core.Deck.PlayerRunInventory.ExistingInstance.GetOwnedCount(card);
                if (GetCopyCount(card) >= owned)
                {
                    failureReason = $"Bạn chỉ sở hữu {owned} bản sao của '{card.CardName}'. Hãy mở thêm gói bài để bổ sung!";
                    return false;
                }
            }

            failureReason = string.Empty;
            return true;
        }

        /// <summary>
        /// Attempts to add one copy of the card to the deck.
        /// </summary>
        public bool AddCard(CardDataSO card, out string failureReason)
        {
            if (!CanAddCard(card, out failureReason))
            {
                return false;
            }

            string key = GetCardKey(card);
            _cards.Add(card);
            _copyCounts[key] = GetCopyCount(card) + 1;

            OnCardAdded?.Invoke(card);
            OnDeckChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Removes a single copy of the given card from the deck.
        /// </summary>
        public bool RemoveCard(CardDataSO card)
        {
            if (card == null) return false;

            string targetKey = GetCardKey(card);
            int removeIdx = -1;

            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                if (_cards[i] != null && GetCardKey(_cards[i]) == targetKey)
                {
                    removeIdx = i;
                    break;
                }
            }

            if (removeIdx < 0) return false;

            _cards.RemoveAt(removeIdx);

            int current = GetCopyCount(card);
            if (current <= 1)
            {
                _copyCounts.Remove(targetKey);
            }
            else
            {
                _copyCounts[targetKey] = current - 1;
            }

            OnCardRemoved?.Invoke(card);
            OnDeckChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Clears all cards from the deck (and optionally the leader).
        /// </summary>
        public void ClearDeck(bool keepLeader = true)
        {
            _cards.Clear();
            _copyCounts.Clear();

            if (!keepLeader)
            {
                Leader = null;
                OnLeaderChanged?.Invoke(null);
            }

            OnDeckCleared?.Invoke();
            OnDeckChanged?.Invoke();
        }

        /// <summary>
        /// Loads an existing leader and card list while enforcing all deck-building constraints.
        /// </summary>
        public int LoadDeck(LeaderCardSO leader, IEnumerable<CardDataSO> cards, string deckName = null)
        {
            if (!string.IsNullOrEmpty(deckName))
            {
                DeckName = deckName;
            }

            Leader = leader;
            _cards.Clear();
            _copyCounts.Clear();

            int skipped = 0;
            if (Leader != null && cards != null)
            {
                foreach (var card in cards)
                {
                    if (card == null) continue;
                    if (CanAddCard(card, out _))
                    {
                        string key = GetCardKey(card);
                        _cards.Add(card);
                        _copyCounts[key] = GetCopyCount(card) + 1;
                    }
                    else
                    {
                        skipped++;
                    }
                }
            }

            OnLeaderChanged?.Invoke(Leader);
            OnDeckChanged?.Invoke();
            return skipped;
        }

        /// <summary>
        /// Returns grouped unique cards in the deck sorted by element, card type, cooldown, and name.
        /// </summary>
        public List<DeckEntryGroup> GetGroupedCardsSorted()
        {
            var map = new Dictionary<string, (CardDataSO Card, int Count)>();
            for (int i = 0; i < _cards.Count; i++)
            {
                var card = _cards[i];
                if (card == null) continue;

                string key = GetCardKey(card);
                if (map.TryGetValue(key, out var existing))
                {
                    map[key] = (existing.Card, existing.Count + 1);
                }
                else
                {
                    map[key] = (card, 1);
                }
            }

            var list = new List<DeckEntryGroup>(map.Count);
            foreach (var kvp in map)
            {
                list.Add(new DeckEntryGroup(kvp.Value.Card, kvp.Value.Count));
            }

            list.Sort((a, b) =>
            {
                int elCmp = GetElementSortOrder(a.Card.Element).CompareTo(GetElementSortOrder(b.Card.Element));
                if (elCmp != 0) return elCmp;

                int typeCmp = a.Card.Type.CompareTo(b.Card.Type);
                if (typeCmp != 0) return typeCmp;

                int cdCmp = a.Card.InitialCooldown.CompareTo(b.Card.InitialCooldown);
                if (cdCmp != 0) return cdCmp;

                return string.Compare(a.Card.CardName, b.Card.CardName, StringComparison.OrdinalIgnoreCase);
            });

            return list;
        }

        public int GetCountByType(CardType type)
        {
            int count = 0;
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] != null && _cards[i].Type == type)
                {
                    count++;
                }
            }
            return count;
        }

        public float GetAverageCooldown()
        {
            if (_cards.Count == 0) return 0f;
            float sum = 0f;
            int valid = 0;
            for (int i = 0; i < _cards.Count; i++)
            {
                if (_cards[i] != null)
                {
                    sum += _cards[i].InitialCooldown;
                    valid++;
                }
            }
            return valid > 0 ? sum / valid : 0f;
        }

        public string GetValidationStatus(out bool isComplete)
        {
            if (Leader == null && SelectedDeckHolder.SelectedLeader != null)
            {
                Leader = SelectedDeckHolder.SelectedLeader;
            }

            if (Leader == null)
            {
                isComplete = false;
                return "Step 1: Select a Leader card first.";
            }

            if (_cards.Count < MaxDeckSize)
            {
                int remaining = MaxDeckSize - _cards.Count;
                isComplete = false;
                return $"Building deck: {_cards.Count}/{MaxDeckSize} cards — add {remaining} more.";
            }

            isComplete = true;
            return $"Deck complete ({MaxDeckSize}/{MaxDeckSize})! Ready to save.";
        }

        private int GetElementSortOrder(ElementType element)
        {
            if (Leader != null)
            {
                if (element == Leader.PrimaryElement) return 0;
                if (element == Leader.SecondaryElement) return 1;
            }
            if (element == ElementType.Neutral) return 2;
            return 3 + (int)element;
        }

        public static string GetCardKey(CardDataSO card)
        {
            if (card == null) return string.Empty;
            if (!string.IsNullOrEmpty(card.CardId)) return card.CardId;
            if (!string.IsNullOrEmpty(card.CardName)) return card.CardName;
            return card.name;
        }
    }
}
