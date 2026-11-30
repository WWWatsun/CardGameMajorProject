using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;

namespace Game.Core.Deck
{
    public enum CardPackAcquisitionStatus
    {
        None = 0,
        New = 1,        // Card was not owned before the last pack opening session
        MoreCopies = 2  // Card was already owned before the last pack opening session, and received more copies
    }

    [System.Serializable]
    public class PackOpeningSessionResult
    {
        // Unique card key -> acquisition status (New or MoreCopies)
        public Dictionary<string, CardPackAcquisitionStatus> CardStatuses = new Dictionary<string, CardPackAcquisitionStatus>(StringComparer.OrdinalIgnoreCase);
        // Unique card key -> number of copies gained in this session
        public Dictionary<string, int> CopiesGained = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        // Ordered per-slot acquisition status (matches the 5 rolled cards order)
        public List<CardPackAcquisitionStatus> SlotStatuses = new List<CardPackAcquisitionStatus>();
        // Ordered per-slot copies gained
        public List<int> SlotCopiesGained = new List<int>();
        // Ordered list of rolled cards in this session
        public List<CardDataSO> RolledCards = new List<CardDataSO>();
    }

    /// <summary>
    /// Tracks cards unlocked/collected by the local player during a combat run.
    /// Initialized with the player's starting deck (from SelectedDeckHolder).
    /// Each booster pack opened adds cards strictly to this player's local inventory.
    /// This inventory is NOT shared with other players over the network.
    /// </summary>
    public class PlayerRunInventory : MonoBehaviour
    {
        private static PlayerRunInventory _instance;
        public static PlayerRunInventory ExistingInstance => _instance;
        public static PlayerRunInventory Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<PlayerRunInventory>();
                    if (_instance == null && Application.isPlaying)
                    {
                        var go = new GameObject("[Player_Run_Inventory]");
                        _instance = go.AddComponent<PlayerRunInventory>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        private readonly Dictionary<string, int> _ownedCardCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CardDataSO> _inventoryCards = new List<CardDataSO>();
        private PackOpeningSessionResult _lastPackSession = null;
        private bool _isInitialized = false;

        public bool IsActive => _isInitialized;
        public bool IsInitialized => _isInitialized;
        public bool HasNewCards => _lastPackSession != null && _lastPackSession.CardStatuses.Count > 0;
        public IReadOnlyList<CardDataSO> InventoryCards => _inventoryCards;
        public IReadOnlyDictionary<string, int> OwnedCardCounts => _ownedCardCounts;
        public int TotalOwnedCount => _inventoryCards.Count;
        public PackOpeningSessionResult LastPackSession => _lastPackSession;

        public event Action OnInventoryUpdated;

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                if (Application.isPlaying)
                {
                    DontDestroyOnLoad(gameObject);
                }
            }
            else if (_instance != this)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }
                else
                {
                    DestroyImmediate(gameObject);
                }
                return;
            }

            EnsureInitializedWithStartingDeck();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Ensures the inventory is seeded with the player's active starting deck cards.
        /// </summary>
        public void EnsureInitializedWithStartingDeck()
        {
            if (_isInitialized) return;

            // 0. If combat scene has active PlayerDeckController with a deck
            var combatDeckCtrl = FindFirstObjectByType<Game.Gameplay.Combat.PlayerDeckController>();
            if (combatDeckCtrl != null && combatDeckCtrl.PlayerDeckData != null && combatDeckCtrl.PlayerDeckData.Cards != null && combatDeckCtrl.PlayerDeckData.Cards.Count > 0)
            {
                InitializeWithDeck(combatDeckCtrl.PlayerDeckData.Cards);
                return;
            }

            // 1. If SelectedDeckHolder already has a valid deck in memory
            if (SelectedDeckHolder.HasValidDeck)
            {
                InitializeWithDeck(SelectedDeckHolder.GetSelectedCards());
                return;
            }

            // 2. Try loading saved deck from PlayerPrefs
            if (SelectedDeckHolder.LoadFromPrefs() && SelectedDeckHolder.HasValidDeck)
            {
                InitializeWithDeck(SelectedDeckHolder.GetSelectedCards());
                return;
            }

            // 3. Fallback: Load starter deck of the chosen leader
            int leaderIdx = PlayerPrefs.GetInt("Lobby_SelectedLeaderIndex", 0);
            string savedLeaderId = PlayerPrefs.GetString("PlayerSelectedDeck_LeaderId", string.Empty);
            PlayerDeckDataSO chosenLeaderDeck = null;
            if (!string.IsNullOrEmpty(savedLeaderId))
            {
                chosenLeaderDeck = SelectedDeckHolder.GetPrebuiltDeckForLeaderId(savedLeaderId);
            }
            if (chosenLeaderDeck == null)
            {
                chosenLeaderDeck = SelectedDeckHolder.GetPrebuiltDeck(leaderIdx);
            }

            if (chosenLeaderDeck != null && chosenLeaderDeck.Cards != null && chosenLeaderDeck.Cards.Count > 0)
            {
                SelectedDeckHolder.SetLeaderAndDeck(chosenLeaderDeck.LeaderCard, chosenLeaderDeck.Cards, chosenLeaderDeck);
                SelectedDeckHolder.SaveToPrefs();
                InitializeWithDeck(chosenLeaderDeck.Cards);
            }
            else
            {
                var defaultDeck = SelectedDeckHolder.GetPrebuiltDeck(0);
                if (defaultDeck != null && defaultDeck.Cards != null)
                {
                    InitializeWithDeck(defaultDeck.Cards);
                }
            }
        }

        /// <summary>
        /// Initializes or resets the run inventory with the specified starting deck.
        /// </summary>
        public void InitializeWithDeck(IEnumerable<CardDataSO> startingCards)
        {
            _ownedCardCounts.Clear();
            _inventoryCards.Clear();
            _lastPackSession = null;

            if (startingCards != null)
            {
                foreach (var card in startingCards)
                {
                    if (card != null)
                    {
                        AddCardInternal(card);
                    }
                }
            }

            _isInitialized = true;
            Debug.Log($"<color=#55ff88>[PlayerRunInventory] Initialized with {_inventoryCards.Count} cards ({_ownedCardCounts.Count} unique).</color>");
            OnInventoryUpdated?.Invoke();
        }

        /// <summary>
        /// Returns the acquisition status of a card from the latest pack opening session (New, MoreCopies, or None).
        /// </summary>
        public CardPackAcquisitionStatus GetLastSessionCardStatus(CardDataSO card)
        {
            if (card == null || _lastPackSession == null) return CardPackAcquisitionStatus.None;
            return GetLastSessionCardStatus(GetCardKey(card));
        }

        /// <summary>
        /// Returns the acquisition status of a card key from the latest pack opening session.
        /// </summary>
        public CardPackAcquisitionStatus GetLastSessionCardStatus(string cardKey)
        {
            if (string.IsNullOrEmpty(cardKey) || _lastPackSession == null) return CardPackAcquisitionStatus.None;
            return _lastPackSession.CardStatuses.TryGetValue(cardKey, out var status) ? status : CardPackAcquisitionStatus.None;
        }

        /// <summary>
        /// Returns how many copies of this card were gained in the latest pack opening session.
        /// </summary>
        public int GetLastSessionCopiesGained(CardDataSO card)
        {
            if (card == null || _lastPackSession == null) return 0;
            string key = GetCardKey(card);
            return _lastPackSession.CopiesGained.TryGetValue(key, out int count) ? count : 0;
        }

        /// <summary>
        /// Analyzes newly rolled pack cards against current inventory to determine which cards/slots are New or MoreCopies.
        /// Does NOT modify the inventory until CommitPackOpeningSession is called.
        /// </summary>
        public PackOpeningSessionResult CreatePackOpeningSession(IReadOnlyList<CardDataSO> rolledCards)
        {
            if (!_isInitialized)
            {
                EnsureInitializedWithStartingDeck();
            }

            var session = new PackOpeningSessionResult();
            if (rolledCards == null || rolledCards.Count == 0) return session;

            session.RolledCards.AddRange(rolledCards);

            // Simulate owned counts during the pack to differentiate 1st new roll vs subsequent duplicates in the same pack
            var tempOwned = new Dictionary<string, int>(_ownedCardCounts, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rolledCards.Count; i++)
            {
                var card = rolledCards[i];
                if (card == null)
                {
                    session.SlotStatuses.Add(CardPackAcquisitionStatus.None);
                    session.SlotCopiesGained.Add(0);
                    continue;
                }

                string key = GetCardKey(card);
                int baselineCount = _ownedCardCounts.TryGetValue(key, out int baseC) ? baseC : 0;
                int currentSimCount = tempOwned.TryGetValue(key, out int simC) ? simC : 0;

                // Slot status for the pack reveal screen:
                // If player had 0 copies prior to this pack and this is the first one in the pack -> New
                // Otherwise (had copies prior or already rolled one in this pack) -> MoreCopies
                CardPackAcquisitionStatus slotStatus = (currentSimCount == 0)
                    ? CardPackAcquisitionStatus.New
                    : CardPackAcquisitionStatus.MoreCopies;

                session.SlotStatuses.Add(slotStatus);
                session.SlotCopiesGained.Add(1);
                tempOwned[key] = currentSimCount + 1;

                // Session overall status for DeckBuilder thumbnail:
                // If the player did not own this card before this pack, it's New!
                // If the player already owned copies before this pack, it's MoreCopies!
                if (baselineCount == 0)
                {
                    session.CardStatuses[key] = CardPackAcquisitionStatus.New;
                }
                else
                {
                    session.CardStatuses[key] = CardPackAcquisitionStatus.MoreCopies;
                }

                if (session.CopiesGained.TryGetValue(key, out int gained))
                {
                    session.CopiesGained[key] = gained + 1;
                }
                else
                {
                    session.CopiesGained[key] = 1;
                }
            }

            // Populate exact total copies gained per slot for this pack session
            for (int i = 0; i < rolledCards.Count; i++)
            {
                var card = rolledCards[i];
                if (card != null)
                {
                    string key = GetCardKey(card);
                    if (session.CopiesGained.TryGetValue(key, out int totalGained))
                    {
                        session.SlotCopiesGained[i] = totalGained;
                    }
                }
            }

            return session;
        }

        /// <summary>
        /// Commits the pack opening session, permanently adding cards to inventory and saving
        /// this session as the ONLY active LastPackSession (overwriting any previous session).
        /// </summary>
        public void CommitPackOpeningSession(PackOpeningSessionResult session, IReadOnlyList<CardDataSO> cardsToAdd = null)
        {
            if (!_isInitialized)
            {
                EnsureInitializedWithStartingDeck();
            }

            var cards = cardsToAdd ?? session?.RolledCards;
            if (cards != null)
            {
                foreach (var card in cards)
                {
                    if (card != null)
                    {
                        AddCardInternal(card);
                    }
                }
            }

            // Crucial: ONLY store the latest session, replacing any previous session!
            _lastPackSession = session;
            _isInitialized = true;
            Debug.Log($"<color=#55ff88>[PlayerRunInventory] Committed pack opening session with {cards?.Count ?? 0} cards. Total owned: {_inventoryCards.Count}.</color>");
            OnInventoryUpdated?.Invoke();
        }

        /// <summary>
        /// Adds newly opened cards from a booster pack into the local player's inventory.
        /// Automatically computes and commits a pack opening session if one was not already created.
        /// </summary>
        public void AddCards(IEnumerable<CardDataSO> newCards, bool markAsNew = true)
        {
            if (!_isInitialized)
            {
                EnsureInitializedWithStartingDeck();
            }

            if (newCards == null) return;

            var cardsList = newCards as IReadOnlyList<CardDataSO> ?? new List<CardDataSO>(newCards);
            if (markAsNew)
            {
                var session = CreatePackOpeningSession(cardsList);
                CommitPackOpeningSession(session, cardsList);
            }
            else
            {
                int addedCount = 0;
                foreach (var card in cardsList)
                {
                    if (card != null)
                    {
                        AddCardInternal(card);
                        addedCount++;
                    }
                }
                _isInitialized = true;
                Debug.Log($"<color=#55ff88>[PlayerRunInventory] Added {addedCount} cards. Total owned: {_inventoryCards.Count} cards.</color>");
                OnInventoryUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Adds a single card into the local player's inventory.
        /// </summary>
        public void AddCard(CardDataSO card, bool markAsNew = true)
        {
            if (card == null) return;
            AddCards(new[] { card }, markAsNew);
        }

        public bool IsCardNew(CardDataSO card) => GetLastSessionCardStatus(card) == CardPackAcquisitionStatus.New;

        public bool IsCardNew(string cardKey) => GetLastSessionCardStatus(cardKey) == CardPackAcquisitionStatus.New;

        /// <summary>
        /// Clears all NEW / +copy card markers (e.g. when advancing to a new map node).
        /// </summary>
        public void ClearNewCardMarkers()
        {
            if (_lastPackSession == null) return;
            _lastPackSession = null;
            OnInventoryUpdated?.Invoke();
        }

        private void AddCardInternal(CardDataSO card)
        {
            _inventoryCards.Add(card);
            string key = GetCardKey(card);
            if (_ownedCardCounts.TryGetValue(key, out int count))
            {
                _ownedCardCounts[key] = count + 1;
            }
            else
            {
                _ownedCardCounts[key] = 1;
            }
        }

        /// <summary>
        /// Returns how many copies of the card the player owns in their run inventory.
        /// </summary>
        public int GetOwnedCount(CardDataSO card)
        {
            if (card == null) return 0;
            return GetOwnedCount(GetCardKey(card));
        }

        /// <summary>
        /// Returns how many copies of the card ID the player owns in their run inventory.
        /// </summary>
        public int GetOwnedCount(string cardKey)
        {
            if (string.IsNullOrEmpty(cardKey)) return 0;
            return _ownedCardCounts.TryGetValue(cardKey, out int count) ? count : 0;
        }

        /// <summary>
        /// Returns true if the player owns at least 1 copy of the card.
        /// </summary>
        public bool HasCard(CardDataSO card)
        {
            return GetOwnedCount(card) > 0;
        }

        /// <summary>
        /// Ensures that the player's inventory contains at least all the copies present in the specified deck.
        /// If any cards are missing from the inventory, they are added so the player always owns their active deck.
        /// </summary>
        public void EnsureDeckCardsOwned(IEnumerable<CardDataSO> deckCards)
        {
            if (deckCards == null) return;
            var countsInDeck = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var card in deckCards)
            {
                if (card == null) continue;
                string key = GetCardKey(card);
                countsInDeck[key] = countsInDeck.TryGetValue(key, out int c) ? c + 1 : 1;
            }

            bool updated = false;
            foreach (var card in deckCards)
            {
                if (card == null) continue;
                string key = GetCardKey(card);
                int needed = countsInDeck[key];
                int owned = GetOwnedCount(key);
                while (owned < needed)
                {
                    AddCardInternal(card);
                    owned++;
                    updated = true;
                }
            }

            if (updated)
            {
                _isInitialized = true;
                OnInventoryUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Resets the inventory (e.g. when leaving run or restarting).
        /// </summary>
        public void ResetInventory()
        {
            _ownedCardCounts.Clear();
            _inventoryCards.Clear();
            _lastPackSession = null;
            _isInitialized = false;
            OnInventoryUpdated?.Invoke();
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
