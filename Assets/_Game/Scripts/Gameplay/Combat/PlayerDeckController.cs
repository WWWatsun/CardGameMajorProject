using System;
using System.Collections.Generic;
using UnityEngine;
using NaughtyAttributes;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Core.Interfaces;
using Game.Core.Settings;
using Game.Networking.Connection;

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

        public PlayerDeckDataSO PlayerDeckData => playerDeckData;
        public LeaderCardSO LeaderCard => (playerDeckData != null && playerDeckData.LeaderCard != null) ? playerDeckData.LeaderCard : SelectedDeckHolder.SelectedLeader;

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
                if (_combatEntity == null || (_combatEntity is UnityEngine.Object uo && uo == null))
                {
                    _combatEntity = GetComponent<ICombatEntity>();
                    if (_combatEntity == null || (_combatEntity is UnityEngine.Object uo2 && uo2 == null))
                    {
                        var players = FindObjectsByType<Entities.PlayerCombatEntity>(FindObjectsSortMode.None);
                        foreach (var p in players)
                        {
                            if (p != null && p.GetComponent<Visuals.RemotePlayerCombatVisual>() == null)
                            {
                                _combatEntity = p;
                                break;
                            }
                        }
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
            if (_combatEntity == null || (_combatEntity is UnityEngine.Object uo && uo == null))
            {
                _combatEntity = GetComponent<ICombatEntity>() 
                    ?? GetComponentInParent<ICombatEntity>() 
                    ?? GetComponentInChildren<ICombatEntity>();

                if (_combatEntity == null || (_combatEntity is UnityEngine.Object uo2 && uo2 == null))
                {
                    var players = FindObjectsByType<Entities.PlayerCombatEntity>(FindObjectsSortMode.None);
                    foreach (var p in players)
                    {
                        if (p != null && p.GetComponent<Visuals.RemotePlayerCombatVisual>() == null)
                        {
                            _combatEntity = p;
                            break;
                        }
                    }
                }
            }

            if (_deckSystem == null)
            {
                _deckSystem = new CardDeckSystem();
            }

            HookDeckEvents();

            if (autoInitializeOnStart && (_deckSystem == null || _deckSystem.HandCount == 0))
            {
                InitializeCombatDeck();
            }
        }

        private void Start()
        {
            if (autoInitializeOnStart)
            {
                // Ngăn chặn việc khởi tạo lại bộ bài lần 2 nếu mạng hoặc scene bind đã nạp bài
                if (_deckSystem == null || _deckSystem.HandCount == 0)
                {
                    InitializeCombatDeck();
                }
            }
        }

        public bool ShouldTickLocally()
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null
                && manager.IsHost
                && manager.IsInCombatScene
                && manager.HostSession != null
                && manager.HostSession.IsSessionActive)
            {
                return false;
            }
            return true;
        }

        private void Update()
        {
            if (ShouldTickLocally())
            {
                _deckSystem?.Update(Time.deltaTime);
            }
        }

        private void HookDeckEvents()
        {
            if (_deckSystem == null) return;

            _deckSystem.OnCardDrawn += card => OnCardDrawn?.Invoke(card);
            _deckSystem.OnCardPlayed += (card, ctx) => OnCardPlayed?.Invoke(card, ctx);
            _deckSystem.OnCardDiscarded += card => OnCardDiscarded?.Invoke(card);
            _deckSystem.OnCardReady += card => OnCardReady?.Invoke(card);
            _deckSystem.OnDeckReshuffled += count => OnDeckReshuffled?.Invoke(count);
            _deckSystem.OnHandUpdated += () =>
            {
                OnHandUpdated?.Invoke();
            };
            _deckSystem.OnPileCountsChanged += (draw, discard) => OnPileCountsChanged?.Invoke(draw, discard);
        }

        public void SyncHandWithServer()
        {
            var dispatcher = FindFirstObjectByType<Game.Networking.Connection.NetworkActionDispatcher>();
            if (dispatcher != null && dispatcher.IsReady)
            {
                dispatcher.RegisterClientHandToServer();
            }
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
            if (_deckSystem == null || card == null) return false;

            ICombatEntity caster = CombatEntity;
            if (caster != null && !caster.IsAlive)
            {
                Debug.LogWarning("[PlayerDeckController] Cannot play card: Player is dead!");
                return false;
            }

            if (target != null && !target.IsAlive)
            {
                Debug.LogWarning($"[PlayerDeckController] Cannot play card: Target {target.EntityId} is already dead!");
                if (Game.Presentation.UI.InvalidTargetBannerUI.Instance != null)
                {
                    Game.Presentation.UI.InvalidTargetBannerUI.Instance.Show("Target is already defeated!");
                }
                return false;
            }

            if (!EnemyWaveManager.HasLivingEnemyInScene())
            {
                if (Game.Presentation.UI.InvalidTargetBannerUI.Instance != null)
                {
                    Game.Presentation.UI.InvalidTargetBannerUI.Instance.Show("All enemies defeated! Combat ended.");
                }
                return false;
            }

            if (!CanPlayCard(card))
            {
                return false;
            }

            var manager = NetworkConnectionManager.Instance != null ? NetworkConnectionManager.Instance : FindFirstObjectByType<NetworkConnectionManager>();
            if (manager != null && manager.IsConnected)
            {
                var bridge = NetworkCombatBridge.Instance != null ? NetworkCombatBridge.Instance : FindFirstObjectByType<NetworkCombatBridge>();
                if (bridge != null)
                {
                    string targetId = target != null ? target.EntityId : null;
                    int handIdx = -1;
                    if (_deckSystem != null && _deckSystem.Hand != null)
                    {
                        for (int i = 0; i < _deckSystem.Hand.Count; i++)
                        {
                            if (_deckSystem.Hand[i] == card) { handIdx = i; break; }
                        }
                    }
                    string cardId = card.Data != null ? (!string.IsNullOrEmpty(card.Data.CardId) ? card.Data.CardId : card.Data.CardName) : null;
                    bool submitted = bridge.SubmitPlayCard(card.RuntimeInstanceId, targetId, aimPosition ?? Vector3.zero, cardId, handIdx);
                    if (submitted)
                    {
                        if (!manager.IsHost)
                        {
                            // Trên Remote Client: Tiêu thụ thẻ bài dự đoán (Client Prediction) để phản hồi hiệu ứng tức thì,
                            // nhưng KHÔNG tự rút lá bài ngẫu nhiên ở local (drawReplacement: false) để tránh lệch GUID với Server.
                            // Lá bài rút mới sẽ được đồng bộ Authoritative từ Server qua SnapshotBroadcast.
                            _deckSystem.PlayCard(card, caster, target, aimPosition, aimDirection, drawReplacement: false);
                        }
                        return true;
                    }
                    return false;
                }
            }

            // Fallback nếu không kết nối mạng (Singleplayer / Offline)
            return _deckSystem.PlayCard(card, caster, target, aimPosition, aimDirection, drawReplacement: true);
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
            RuntimeCard cardToPlay = (handIndex >= 0 && handIndex < HandCount) ? Hand[handIndex] : null;
            if (cardToPlay == null) return false;
            return TryPlayCard(cardToPlay, target, aimPosition, aimDirection);
        }

        private void NotifyNetworkCardPlayed(RuntimeCard card, ICombatEntity target, Vector3? aimPosition)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsConnected)
            {
                var bridge = NetworkCombatBridge.Instance;
                if (bridge != null)
                {
                    string targetId = target != null ? target.EntityId : null;
                    bridge.SubmitPlayCard(card.RuntimeInstanceId, targetId, aimPosition ?? Vector3.zero);
                }
            }
        }

        /// <summary>
        /// Checks whether a specific card is currently playable.
        /// </summary>
        public bool CanPlayCard(RuntimeCard card)
        {
            if (CombatEntity != null && !CombatEntity.IsAlive) return false;
            if (!EnemyWaveManager.HasLivingEnemyInScene()) return false;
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

        public List<CardDataSO> GetCurrentCombatCards()
        {
            var list = new List<CardDataSO>();
            if (playerDeckData != null && playerDeckData.Cards != null && playerDeckData.Cards.Count > 0)
            {
                list.AddRange(playerDeckData.Cards);
                return list;
            }
            if (_deckSystem != null)
            {
                if (_deckSystem.Hand != null) foreach (var c in _deckSystem.Hand) { if (c?.Data != null) list.Add(c.Data); }
                if (_deckSystem.DrawPile != null) foreach (var c in _deckSystem.DrawPile) { if (c?.Data != null) list.Add(c.Data); }
                if (_deckSystem.DiscardPile != null) foreach (var c in _deckSystem.DiscardPile) { if (c?.Data != null) list.Add(c.Data); }
            }
            return list;
        }

        public List<CardDataSO> ResolveDeckCards()
        {
            // 0. Ensure SelectedDeckHolder is loaded from prefs if not already in memory
            if (!SelectedDeckHolder.HasValidDeck)
            {
                SelectedDeckHolder.LoadFromPrefs();
            }

            // 1. If still invalid, resolve the starter deck of the leader chosen by the player
            if (!SelectedDeckHolder.HasValidDeck)
            {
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
                }
            }

            // 2. Return the 20-card starter/active deck of the chosen Leader
            if (SelectedDeckHolder.HasValidDeck)
            {
                if (SelectedDeckHolder.SelectedDeckData != null)
                {
                    playerDeckData = SelectedDeckHolder.SelectedDeckData;
                }
                else if (SelectedDeckHolder.SelectedLeader != null)
                {
                    playerDeckData = SelectedDeckHolder.GetPrebuiltDeckForLeader(SelectedDeckHolder.SelectedLeader);
                }
                string leaderName = SelectedDeckHolder.SelectedLeader != null ? SelectedDeckHolder.SelectedLeader.LeaderName : "Custom";
                Debug.Log($"<color=#55ff55>[PlayerDeckController] Using Leader '{leaderName}' deck ({SelectedDeckHolder.SelectedCards.Count} cards) for combat.</color>");
                return SelectedDeckHolder.GetSelectedCards();
            }

            var result = new List<CardDataSO>();

            // 3. Fallback: From assigned PlayerDeckDataSO in inspector
            if (playerDeckData != null && playerDeckData.Cards != null && playerDeckData.Cards.Count > 0)
            {
                SelectedDeckHolder.SetLeaderAndDeck(playerDeckData.LeaderCard, playerDeckData.Cards, playerDeckData);
                SelectedDeckHolder.SaveToPrefs();
                foreach (var card in playerDeckData.Cards)
                {
                    if (card != null) result.Add(card);
                }
                if (result.Count > 0) return result;
            }

            // 4. Fallback: From custom starting deck inspector list
            if (customStartingDeck != null && customStartingDeck.Count > 0)
            {
                foreach (var card in customStartingDeck)
                {
                    if (card != null) result.Add(card);
                }
                if (result.Count > 0) return result;
            }

            // 5. Fallback from CardDatabaseSO (pick first 20 cards)
            if (cardDatabase != null)
            {
                if (cardDatabase.AllCards.Count == 0) cardDatabase.Initialize();
                int targetSize = coreSettings != null ? coreSettings.DeckSize : 20;
                for (int i = 0; i < Mathf.Min(targetSize, cardDatabase.AllCards.Count); i++)
                {
                    result.Add(cardDatabase.AllCards[i]);
                }
            }

            // 6. Absolute fallback: Load default prebuilt deck or database
            if (result.Count == 0)
            {
                var fallbackPrebuilt = SelectedDeckHolder.GetPrebuiltDeck(0);
                if (fallbackPrebuilt != null && fallbackPrebuilt.Cards != null && fallbackPrebuilt.Cards.Count > 0)
                {
                    SelectedDeckHolder.SetLeaderAndDeck(fallbackPrebuilt.LeaderCard, fallbackPrebuilt.Cards, fallbackPrebuilt);
                    SelectedDeckHolder.SaveToPrefs();
                    return SelectedDeckHolder.GetSelectedCards();
                }

                var db = SelectedDeckHolder.GetDatabase();
                if (db != null)
                {
                    db.Initialize();
                    int targetSize = coreSettings != null ? coreSettings.DeckSize : 20;
                    for (int i = 0; i < Mathf.Min(targetSize, db.AllCards.Count); i++)
                    {
                        result.Add(db.AllCards[i]);
                    }
                }
            }

            return result;
        }
    }
}
