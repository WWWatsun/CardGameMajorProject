using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Cards.Effects;
using Game.Core.Interfaces;

namespace Game.Core.Deck
{
    /// <summary>
    /// Pure C# domain logic managing the Player's Draw Pile, Hand, and Discard Pile.
    /// Core rules implemented:
    /// 1. Draws 5 cards at match start.
    /// 2. Cards in hand are not playable until their Initial Cooldown has finished (cooldown <= 0).
    /// 3. When a card is played, it executes its effects, enters the Discard Pile, and immediately draws a replacement card into Hand.
    /// 4. When the Draw Pile is empty and a card must be drawn, all cards in Discard Pile are recycled into Draw Pile and shuffled.
    /// </summary>
    public class CardDeckSystem
    {
        private readonly List<RuntimeCard> _drawPile = new List<RuntimeCard>();
        private readonly List<RuntimeCard> _hand = new List<RuntimeCard>();
        private readonly List<RuntimeCard> _discardPile = new List<RuntimeCard>();
        private readonly List<RuntimeCard> _exhaustPile = new List<RuntimeCard>();

        private System.Random _random;

        public IReadOnlyList<RuntimeCard> DrawPile => _drawPile;
        public IReadOnlyList<RuntimeCard> Hand => _hand;
        public IReadOnlyList<RuntimeCard> DiscardPile => _discardPile;
        public IReadOnlyList<RuntimeCard> ExhaustPile => _exhaustPile;

        public int DrawPileCount => _drawPile.Count;
        public int HandCount => _hand.Count;
        public int DiscardPileCount => _discardPile.Count;
        public int ExhaustPileCount => _exhaustPile.Count;

        public bool IsInHand(RuntimeCard card) => card != null && _hand.Contains(card);
        public bool IsInDiscard(RuntimeCard card) => card != null && _discardPile.Contains(card);
        public bool IsInDrawPile(RuntimeCard card) => card != null && _drawPile.Contains(card);

        public int StartingHandSize { get; set; } = 5;
        public int MaxHandSize { get; set; } = 5;
        public float GlobalCooldownDuration { get; set; } = 0f;
        public float CurrentGlobalCooldown { get; private set; } = 0f;
        public bool IsGlobalCooldownActive => CurrentGlobalCooldown > 0f;

        // Events for UI / Audio / Combat observers
        public event Action<RuntimeCard> OnCardDrawn;
        public event Action<RuntimeCard, EffectContext> OnCardPlayed;
        public event Action<RuntimeCard> OnCardDiscarded;
        public event Action<RuntimeCard> OnCardReady;
        public event Action<int> OnDeckReshuffled;
        public event Action OnHandUpdated;
        public event Action<int, int> OnPileCountsChanged;

        public CardDeckSystem(int? seed = null)
        {
            _random = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        /// <summary>
        /// Initializes the deck with card assets, shuffles the draw pile, and draws the initial starting hand (5 cards).
        /// </summary>
        public void Initialize(IEnumerable<CardDataSO> cards, int startingHand = 5, int maxHand = 5, int? seed = null)
        {
            if (seed.HasValue)
            {
                _random = new System.Random(seed.Value);
            }

            StartingHandSize = startingHand;
            MaxHandSize = maxHand;
            CurrentGlobalCooldown = 0f;

            bool hadPreviousHand = _hand.Count > 0;

            _drawPile.Clear();
            _hand.Clear();
            _discardPile.Clear();
            _exhaustPile.Clear();

            if (hadPreviousHand)
            {
                OnHandUpdated?.Invoke();
            }

            if (cards != null)
            {
                foreach (var cardData in cards)
                {
                    if (cardData != null)
                    {
                        _drawPile.Add(new RuntimeCard(cardData));
                    }
                }
            }

            ShuffleDrawPile();

            // Draw initial starting cards (default: 5)
            DrawCards(StartingHandSize);

            OnPileCountsChanged?.Invoke(_drawPile.Count, _discardPile.Count);
            OnHandUpdated?.Invoke();
        }

        /// <summary>
        /// Resets the deck for a new battle: collects all cards from Draw Pile, Hand, Discard Pile,
        /// and Exhaust Pile (or uses overrideCards if provided), shuffles them, and draws a fresh
        /// starting hand with reset initial cooldowns.
        /// </summary>
        public void ResetForNewBattle(IEnumerable<CardDataSO> overrideCards = null, int? seed = null)
        {
            List<CardDataSO> cardsToUse = null;

            if (overrideCards != null)
            {
                cardsToUse = new List<CardDataSO>();
                foreach (var cardData in overrideCards)
                {
                    if (cardData != null)
                    {
                        cardsToUse.Add(cardData);
                    }
                }
            }

            if (cardsToUse == null || cardsToUse.Count == 0)
            {
                cardsToUse = new List<CardDataSO>(_drawPile.Count + _hand.Count + _discardPile.Count + _exhaustPile.Count);
                for (int i = 0; i < _drawPile.Count; i++)
                    if (_drawPile[i]?.Data != null) cardsToUse.Add(_drawPile[i].Data);
                for (int i = 0; i < _hand.Count; i++)
                    if (_hand[i]?.Data != null) cardsToUse.Add(_hand[i].Data);
                for (int i = 0; i < _discardPile.Count; i++)
                    if (_discardPile[i]?.Data != null) cardsToUse.Add(_discardPile[i].Data);
                for (int i = 0; i < _exhaustPile.Count; i++)
                    if (_exhaustPile[i]?.Data != null) cardsToUse.Add(_exhaustPile[i].Data);
            }

            if (cardsToUse.Count == 0)
            {
                return;
            }

            Initialize(cardsToUse, StartingHandSize, MaxHandSize, seed);
        }

        /// <summary>
        /// Ghi đè danh sách bài trên tay phục vụ đồng bộ mạng Authoritative giữa Client và Server.
        /// </summary>
        public void SetHandCards(IEnumerable<RuntimeCard> cards)
        {
            _hand.Clear();
            if (cards != null)
            {
                _hand.AddRange(cards);
            }
            OnHandUpdated?.Invoke();
        }

        /// <summary>
        /// Loại bỏ một lá bài bị lệch khỏi tay khi Reconcile với Server Snapshot.
        /// </summary>
        public bool RemoveReconciledHandCard(RuntimeCard card)
        {
            if (card == null) return false;
            return _hand.Remove(card);
        }

        /// <summary>
        /// Thêm một lá bài từ Server Snapshot vào tay Client (kích hoạt OnCardDrawn nếu là bài mới rút từ Server).
        /// </summary>
        public void AddReconciledHandCard(RuntimeCard card, bool triggerDrawEvent = true)
        {
            if (card == null || _hand.Contains(card)) return;
            _hand.Add(card);
            if (triggerDrawEvent)
            {
                OnCardDrawn?.Invoke(card);
            }
        }

        /// <summary>
        /// Phát sự kiện cập nhật Hand và số lượng bài Draw/Discard sau khi hoàn tất Reconcile với Server.
        /// </summary>
        public void NotifyHandReconciled(int serverDrawPileCount = -1, int serverDiscardPileCount = -1)
        {
            int drawCount = serverDrawPileCount >= 0 ? serverDrawPileCount : _drawPile.Count;
            int discardCount = serverDiscardPileCount >= 0 ? serverDiscardPileCount : _discardPile.Count;
            OnPileCountsChanged?.Invoke(drawCount, discardCount);
            OnHandUpdated?.Invoke();
        }

        /// <summary>
        /// Updates cooldowns of cards currently in the player's hand and global cooldown.
        /// </summary>
        public void Update(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            if (CurrentGlobalCooldown > 0f)
            {
                CurrentGlobalCooldown = Mathf.Max(0f, CurrentGlobalCooldown - deltaTime);
            }

            bool anyCardChanged = false;
            for (int i = 0; i < _hand.Count; i++)
            {
                var card = _hand[i];
                if (card == null) continue;

                bool wasReady = card.IsReady;
                card.UpdateCooldown(deltaTime);

                if (!wasReady && card.IsReady)
                {
                    anyCardChanged = true;
                    OnCardReady?.Invoke(card);
                }
            }

            if (anyCardChanged)
            {
                OnHandUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Draws one card from the Draw Pile into the Hand.
        /// If the Draw Pile is empty, automatically moves the Discard Pile into Draw Pile and shuffles it.
        /// The drawn card's Initial Cooldown is reset to TotalInitialCooldown.
        /// </summary>
        public RuntimeCard DrawCard()
        {
            if (_hand.Count >= MaxHandSize)
            {
                return null;
            }

            if (_drawPile.Count == 0)
            {
                if (_discardPile.Count > 0)
                {
                    ReshuffleDiscardIntoDraw();
                }
                else
                {
                    // No cards left anywhere to draw
                    return null;
                }
            }

            if (_drawPile.Count == 0)
            {
                return null;
            }

            RuntimeCard drawnCard = _drawPile[0];
            _drawPile.RemoveAt(0);

            // Freshly drawn card begins its cooldown lockout
            drawnCard.ResetInitialCooldown();
            _hand.Add(drawnCard);

            OnCardDrawn?.Invoke(drawnCard);
            OnHandUpdated?.Invoke();
            OnPileCountsChanged?.Invoke(_drawPile.Count, _discardPile.Count);

            return drawnCard;
        }

        /// <summary>
        /// Draws multiple cards sequentially into the hand.
        /// </summary>
        public List<RuntimeCard> DrawCards(int count)
        {
            var drawn = new List<RuntimeCard>();
            for (int i = 0; i < count; i++)
            {
                var card = DrawCard();
                if (card != null)
                {
                    drawn.Add(card);
                }
            }
            return drawn;
        }

        /// <summary>
        /// Checks if a card is currently playable.
        /// A card is playable only if:
        /// - It is in the player's Hand
        /// - Its Initial Cooldown has finished (CurrentInitialCooldown <= 0)
        /// - Global Cooldown (GCD) is not active
        /// </summary>
        public bool CanPlayCard(RuntimeCard card)
        {
            if (card == null) return false;
            if (!_hand.Contains(card)) return false;
            if (!card.CanPlay()) return false;
            if (IsGlobalCooldownActive) return false;

            return true;
        }

        /// <summary>
        /// Plays a card from hand:
        /// 1. Validates card readiness (cooldown <= 0).
        /// 2. Executes card effects.
        /// 3. Moves card to Discard Pile.
        /// 4. Immediately draws a replacement card into hand (when drawReplacement is true; on Remote Clients drawReplacement is false so the Server's authoritative drawn card is used).
        /// </summary>
        public bool PlayCard(
            RuntimeCard card,
            ICombatEntity caster = null,
            ICombatEntity target = null,
            Vector3? aimPosition = null,
            Vector3? aimDirection = null,
            bool drawReplacement = true)
        {
            if (!CanPlayCard(card))
            {
                return false;
            }

            if (caster != null && !caster.IsAlive)
            {
                return false;
            }

            card.TriggerCast();

            var context = new EffectContext(
                caster,
                target,
                aimPosition ?? Vector3.zero,
                aimDirection ?? Vector3.forward,
                card.Data);

            // Execute card effects
            if (card.Data != null && card.Data.Effects != null)
            {
                for (int i = 0; i < card.Data.Effects.Count; i++)
                {
                    var effect = card.Data.Effects[i];
                    if (effect == null) continue;

                    if (effect is CooldownModifierEffectSO cdEffect)
                    {
                        if (cdEffect.InstantlyComplete)
                        {
                            CompleteHandCooldowns();
                        }
                        else
                        {
                            ReduceHandCooldowns(cdEffect.BaseValue);
                        }
                    }
                    else
                    {
                        effect.Execute(caster, target, context);
                    }
                }
            }

            // Move from Hand to Discard Pile
            _hand.Remove(card);
            _discardPile.Add(card);

            if (GlobalCooldownDuration > 0f)
            {
                CurrentGlobalCooldown = GlobalCooldownDuration;
            }

            try
            {
                OnCardPlayed?.Invoke(card, context);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogException(ex);
            }

            OnPileCountsChanged?.Invoke(_drawPile.Count, _discardPile.Count);

            // Automatically replenish hand with a new card when authoritative (Host / Offline)
            if (drawReplacement)
            {
                DrawCard();
            }

            OnHandUpdated?.Invoke();
            return true;
        }

        /// <summary>
        /// Plays a card by hand index [0..HandCount-1].
        /// </summary>
        public bool PlayCardByIndex(
            int handIndex,
            ICombatEntity caster = null,
            ICombatEntity target = null,
            Vector3? aimPosition = null,
            Vector3? aimDirection = null)
        {
            if (handIndex < 0 || handIndex >= _hand.Count) return false;
            return PlayCard(_hand[handIndex], caster, target, aimPosition, aimDirection);
        }

        /// <summary>
        /// Discards a card directly from hand into the discard pile (e.g. discard card mechanics).
        /// </summary>
        public bool DiscardCard(RuntimeCard card, bool drawReplacement = true)
        {
            if (card == null || !_hand.Contains(card)) return false;

            _hand.Remove(card);
            _discardPile.Add(card);

            OnCardDiscarded?.Invoke(card);
            OnPileCountsChanged?.Invoke(_drawPile.Count, _discardPile.Count);

            if (drawReplacement)
            {
                DrawCard();
            }

            OnHandUpdated?.Invoke();
            return true;
        }

        /// <summary>
        /// Exhausts a card permanently from combat into the exhaust pile.
        /// </summary>
        public bool ExhaustCard(RuntimeCard card, bool drawReplacement = true)
        {
            if (card == null || !_hand.Contains(card)) return false;

            _hand.Remove(card);
            _exhaustPile.Add(card);

            if (drawReplacement)
            {
                DrawCard();
            }

            OnHandUpdated?.Invoke();
            OnPileCountsChanged?.Invoke(_drawPile.Count, _discardPile.Count);
            return true;
        }

        /// <summary>
        /// Reduces initial cooldowns for all cards currently in hand by a fixed number of seconds.
        /// </summary>
        public void ReduceHandCooldowns(float seconds)
        {
            if (seconds <= 0f) return;

            bool anyCardReady = false;
            for (int i = 0; i < _hand.Count; i++)
            {
                var card = _hand[i];
                if (card == null) continue;

                bool wasReady = card.IsReady;
                card.UpdateCooldown(seconds);

                if (!wasReady && card.IsReady)
                {
                    anyCardReady = true;
                    OnCardReady?.Invoke(card);
                }
            }

            if (anyCardReady)
            {
                OnHandUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Instantly finishes the initial cooldown of all cards currently held in hand.
        /// </summary>
        public void CompleteHandCooldowns()
        {
            bool anyCardReady = false;
            for (int i = 0; i < _hand.Count; i++)
            {
                var card = _hand[i];
                if (card == null) continue;

                if (!card.IsReady)
                {
                    card.CompleteInitialCooldown();
                    anyCardReady = true;
                    OnCardReady?.Invoke(card);
                }
            }

            if (anyCardReady)
            {
                OnHandUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Recycles all cards in Discard Pile into Draw Pile and shuffles them.
        /// </summary>
        public void ReshuffleDiscardIntoDraw()
        {
            int count = _discardPile.Count;
            if (count == 0) return;

            _drawPile.AddRange(_discardPile);
            _discardPile.Clear();

            ShuffleDrawPile();

            OnDeckReshuffled?.Invoke(count);
            OnPileCountsChanged?.Invoke(_drawPile.Count, _discardPile.Count);
        }

        /// <summary>
        /// Shuffles the Draw Pile in-place using Fisher-Yates shuffle algorithm.
        /// </summary>
        public void ShuffleDrawPile()
        {
            if (_drawPile.Count <= 1) return;

            int n = _drawPile.Count;
            while (n > 1)
            {
                n--;
                int k = _random.Next(n + 1);
                var value = _drawPile[k];
                _drawPile[k] = _drawPile[n];
                _drawPile[n] = value;
            }
        }
    }
}
