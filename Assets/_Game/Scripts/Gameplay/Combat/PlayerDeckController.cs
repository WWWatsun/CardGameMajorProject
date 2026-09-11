using System;
using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.Interfaces;
using Game.Core.Settings;

namespace Game.Gameplay.Combat
{
    /// <summary>
    /// MonoBehaviour component controlling the player's deck and hand in the combat scene.
    /// Manages real-time cooldown progression, deck loading from PlayerDeckDataSO, card casting,
    /// and dispatches events for UI animations.
    /// </summary>
    public class PlayerDeckController : MonoBehaviour
    {
        [BoxGroup("Configurations")]
        [Tooltip("Core settings defining deck size, hand size (5), and GCD (0.5s)")]
        [SerializeField] private GameCoreSettingsSO coreSettings;

        [BoxGroup("Configurations")]
        [Tooltip("If true, introduces a delay between playing cards. If false (default), cards can be played simultaneously.")]
        [SerializeField] private bool enableGlobalCooldown = false;

        [BoxGroup("Deck Data")]
        [Tooltip("Active player deck asset configured from the Core Settings Test Player Deck tab")]
        [SerializeField] private PlayerDeckDataSO playerDeckData;

        [BoxGroup("Deck Data")]
        [Tooltip("Optional custom card list (used if PlayerDeckDataSO is not assigned)")]
        [SerializeField] private List<CardDataSO> customStartingDeck = new List<CardDataSO>();

        [BoxGroup("Deck Data")]
        [Tooltip("Optional Card Database fallback to populate deck if no cards are provided")]
        [SerializeField] private CardDatabaseSO cardDatabase;

        [BoxGroup("Lifecycle")]
        [SerializeField] private bool autoInitializeOnStart = true;

        private CardDeckSystem _deckSystem;
        private ICombatEntity _combatEntity;

        public CardDeckSystem DeckSystem => _deckSystem;
        public IReadOnlyList<RuntimeCard> Hand => _deckSystem?.Hand;
        public IReadOnlyList<RuntimeCard> DrawPile => _deckSystem?.DrawPile;
        public IReadOnlyList<RuntimeCard> DiscardPile => _deckSystem?.DiscardPile;

        public int HandCount => _deckSystem?.HandCount ?? 0;
        public int DrawPileCount => _deckSystem?.DrawPileCount ?? 0;
        public int DiscardPileCount => _deckSystem?.DiscardPileCount ?? 0;
        public bool IsGlobalCooldownActive => _deckSystem?.IsGlobalCooldownActive ?? false;
        public float CurrentGlobalCooldown => _deckSystem?.CurrentGlobalCooldown ?? 0f;

        // Public event delegations for UI listeners
        public event Action<RuntimeCard> OnCardDrawn;
        public event Action<RuntimeCard, EffectContext> OnCardPlayed;
        public event Action<RuntimeCard> OnCardDiscarded;
        public event Action<RuntimeCard> OnCardReady;
        public event Action<int> OnDeckReshuffled;
        public event Action OnHandUpdated;
        public event Action<int, int> OnPileCountsChanged;

        public ICombatEntity CombatEntity
        {
            get
            {
                if (_combatEntity == null)
                {
                    _combatEntity = GetComponent<ICombatEntity>();
                    if (_combatEntity == null)
                    {
                        _combatEntity = FindFirstObjectByType<Entities.PlayerCombatEntity>();
                    }
                }
                return _combatEntity;
            }
        }

        public void SetCombatEntity(ICombatEntity entity)
        {
            _combatEntity = entity;
        }

        private void Awake()
        {
            if (_combatEntity == null)
            {
                _combatEntity = GetComponent<ICombatEntity>();
            }

            _deckSystem = new CardDeckSystem();

            HookDeckEvents();
        }

        private void Start()
        {
            if (autoInitializeOnStart)
            {
                InitializeCombatDeck();
            }
        }

        private void Update()
        {
            _deckSystem?.Update(Time.deltaTime);
        }

        private void HookDeckEvents()
        {
            if (_deckSystem == null) return;

            _deckSystem.OnCardDrawn += card => OnCardDrawn?.Invoke(card);
            _deckSystem.OnCardPlayed += (card, ctx) => OnCardPlayed?.Invoke(card, ctx);
            _deckSystem.OnCardDiscarded += card => OnCardDiscarded?.Invoke(card);
            _deckSystem.OnCardReady += card => OnCardReady?.Invoke(card);
            _deckSystem.OnDeckReshuffled += count => OnDeckReshuffled?.Invoke(count);
            _deckSystem.OnHandUpdated += () => OnHandUpdated?.Invoke();
            _deckSystem.OnPileCountsChanged += (draw, discard) => OnPileCountsChanged?.Invoke(draw, discard);
        }

        /// <summary>
        /// Loads a new PlayerDeckDataSO and re-initializes combat deck.
        /// </summary>
        public void LoadDeck(PlayerDeckDataSO deckData)
        {
            playerDeckData = deckData;
            InitializeCombatDeck();
        }

        /// <summary>
        /// Builds the deck and draws the initial 5 cards.
        /// </summary>
        [Button("Initialize / Reset Combat Deck")]
        public void InitializeCombatDeck()
        {
            if (_deckSystem == null)
            {
                _deckSystem = new CardDeckSystem();
                HookDeckEvents();
            }

            int handSize = coreSettings != null ? coreSettings.HandSize : 5;
            float gcd = (enableGlobalCooldown && coreSettings != null) ? coreSettings.GlobalCooldown : 0f;
            _deckSystem.GlobalCooldownDuration = gcd;

            List<CardDataSO> deckCards = ResolveDeckCards();

            _deckSystem.Initialize(deckCards, startingHand: handSize, maxHand: handSize);

            Debug.Log($"[PlayerDeckController] Initialized deck with {deckCards.Count} cards. Drawn initial {HandCount} cards into hand. Draw Pile: {DrawPileCount}.");
        }

        /// <summary>
        /// Attempts to play a card from the hand.
        /// </summary>
        public bool TryPlayCard(
            RuntimeCard card,
            ICombatEntity target = null,
            Vector3? aimPosition = null,
            Vector3? aimDirection = null)
        {
            if (_deckSystem == null) return false;

            ICombatEntity caster = CombatEntity;
            if (caster != null && !caster.IsAlive)
            {
                Debug.LogWarning("[PlayerDeckController] Cannot play card: Player is dead!");
                return false;
            }

            return _deckSystem.PlayCard(card, caster, target, aimPosition, aimDirection);
        }

        /// <summary>
        /// Attempts to play a card by its hand index (0 to HandCount - 1).
        /// </summary>
        public bool TryPlayCardByIndex(
            int handIndex,
            ICombatEntity target = null,
            Vector3? aimPosition = null,
            Vector3? aimDirection = null)
        {
            if (_deckSystem == null) return false;

            ICombatEntity caster = CombatEntity;
            if (caster != null && !caster.IsAlive)
            {
                Debug.LogWarning("[PlayerDeckController] Cannot play card: Player is dead!");
                return false;
            }

            return _deckSystem.PlayCardByIndex(handIndex, caster, target, aimPosition, aimDirection);
        }

        /// <summary>
        /// Checks whether a specific card is currently playable.
        /// </summary>
        public bool CanPlayCard(RuntimeCard card)
        {
            if (CombatEntity != null && !CombatEntity.IsAlive) return false;
            return _deckSystem != null && _deckSystem.CanPlayCard(card);
        }

        /// <summary>
        /// Manually draws a card into hand if hand is below maximum capacity.
        /// </summary>
        public RuntimeCard DrawCard()
        {
            return _deckSystem?.DrawCard();
        }

        /// <summary>
        /// Discards a card from hand into the discard pile.
        /// </summary>
        public bool DiscardCard(RuntimeCard card, bool drawReplacement = true)
        {
            return _deckSystem != null && _deckSystem.DiscardCard(card, drawReplacement);
        }

        private List<CardDataSO> ResolveDeckCards()
        {
            var result = new List<CardDataSO>();

            // 1. From assigned PlayerDeckDataSO
            if (playerDeckData != null && playerDeckData.Cards != null && playerDeckData.Cards.Count > 0)
            {
                foreach (var card in playerDeckData.Cards)
                {
                    if (card != null) result.Add(card);
                }
                if (result.Count > 0) return result;
            }

            // 2. From custom starting deck inspector list
            if (customStartingDeck != null && customStartingDeck.Count > 0)
            {
                foreach (var card in customStartingDeck)
                {
                    if (card != null) result.Add(card);
                }
                if (result.Count > 0) return result;
            }

#if UNITY_EDITOR
            // 3. Fallback in Editor: Load TestPlayerDeck.asset
            var testDeckAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>("Assets/_Game/ScriptableObjects/TestPlayerDeck.asset");
            if (testDeckAsset != null && testDeckAsset.Cards.Count > 0)
            {
                playerDeckData = testDeckAsset;
                foreach (var card in testDeckAsset.Cards)
                {
                    if (card != null) result.Add(card);
                }
                if (result.Count > 0) return result;
            }
#endif

            // 4. Fallback from CardDatabaseSO (e.g. pick first 20 cards)
            if (cardDatabase != null)
            {
                if (cardDatabase.AllCards.Count == 0) cardDatabase.Initialize();
                int targetSize = coreSettings != null ? coreSettings.DeckSize : 20;
                for (int i = 0; i < Mathf.Min(targetSize, cardDatabase.AllCards.Count); i++)
                {
                    result.Add(cardDatabase.AllCards[i]);
                }
            }

            return result;
        }
    }
}
