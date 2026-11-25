using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;

namespace Game.Core.Deck
{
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
        private readonly HashSet<string> _newlyAcquiredCardKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _isInitialized = false;

        public bool IsActive => _isInitialized;
        public bool IsInitialized => _isInitialized;
        public bool HasNewCards => _newlyAcquiredCardKeys.Count > 0;
        public IReadOnlyList<CardDataSO> InventoryCards => _inventoryCards;
        public IReadOnlyDictionary<string, int> OwnedCardCounts => _ownedCardCounts;
        public int TotalOwnedCount => _inventoryCards.Count;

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
            _newlyAcquiredCardKeys.Clear();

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
        /// Adds newly opened cards from a booster pack into the local player's inventory.
        /// </summary>
        public void AddCards(IEnumerable<CardDataSO> newCards, bool markAsNew = true)
        {
            if (!_isInitialized)
            {
                EnsureInitializedWithStartingDeck();
            }

            if (newCards == null) return;

            int addedCount = 0;
            foreach (var card in newCards)
            {
                if (card != null)
                {
                    AddCardInternal(card);
                    if (markAsNew)
                    {
                        _newlyAcquiredCardKeys.Add(GetCardKey(card));
                    }
                    addedCount++;
                }
            }

            _isInitialized = true;
            Debug.Log($"<color=#55ff88>[PlayerRunInventory] Added {addedCount} cards from booster pack. Total owned: {_inventoryCards.Count} cards.</color>");
            OnInventoryUpdated?.Invoke();
        }

        /// <summary>
        /// Adds a single card into the local player's inventory.
        /// </summary>
        public void AddCard(CardDataSO card, bool markAsNew = true)
        {
            if (!_isInitialized)
            {
                EnsureInitializedWithStartingDeck();
            }

            if (card == null) return;
            AddCardInternal(card);
            if (markAsNew)
            {
                _newlyAcquiredCardKeys.Add(GetCardKey(card));
            }
            _isInitialized = true;
            OnInventoryUpdated?.Invoke();
        }

        public bool IsCardNew(CardDataSO card) => card != null && IsCardNew(GetCardKey(card));

        public bool IsCardNew(string cardKey) => !string.IsNullOrEmpty(cardKey) && _newlyAcquiredCardKeys.Contains(cardKey);

        /// <summary>
        /// Clears all NEW card markers (e.g. when advancing to a new map node).
        /// </summary>
        public void ClearNewCardMarkers()
        {
            if (_newlyAcquiredCardKeys.Count == 0) return;
            _newlyAcquiredCardKeys.Clear();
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
            _newlyAcquiredCardKeys.Clear();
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
