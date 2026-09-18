using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Cards.Effects;
using Game.Core.Deck;
using Game.Networking.Connection;
using Game.Networking.Server.Validation;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Server.Session
{
    /// <summary>
    /// Host-Server State Container đóng vai trò là "Single Source of Truth" cho toàn bộ trận đấu Co-op LAN 2-4 người.
    /// Quản lý danh sách người chơi, Boss, vòng lặp simulation tick (30Hz), xác thực bảo mật và broadcast snapshot.
    /// </summary>
    public class HostCombatSession : ITargetQuery
    {
        private readonly Dictionary<ulong, PlayerSessionState> _players = new Dictionary<ulong, PlayerSessionState>();
        private readonly List<CombatEventDto> _tickEvents = new List<CombatEventDto>();

        public BossSessionState Boss { get; private set; }
        public ServerCombatEngine CombatEngine { get; }
        public ActionValidator Validator { get; }

        public ulong CurrentTick { get; private set; }
        public float CurrentTime { get; private set; }
        public bool IsSessionActive { get; private set; }

        public IReadOnlyDictionary<ulong, PlayerSessionState> Players => _players;
        public int PlayerCount => _players.Count;

        // Events for network dispatcher or local host bridge
        public event Action<GameSnapshotDto> OnSnapshotGenerated;
        public event Action<CombatEventDto> OnCombatEventEmitted;

        public HostCombatSession()
        {
            CombatEngine = new ServerCombatEngine();
            Validator = new ActionValidator();
            Boss = new BossSessionState("boss_1", "Default Boss", 2000, 100, 100f);
        }

        public void StartSession(string bossId = "boss_1", string bossName = "Raid Boss", int bossHp = 2000, int bossShield = 100, float maxBreak = 100f, int currentHp = -1, float currentBreak = 0f)
        {
            Boss = new BossSessionState(bossId, bossName, bossHp, bossShield, maxBreak);
            if (currentHp >= 0)
            {
                Boss.CurrentHp = currentHp;
            }
            if (currentBreak > 0f)
            {
                Boss.CurrentBreakGauge = currentBreak;
            }

            CurrentTick = 0;
            CurrentTime = 0f;
            IsSessionActive = true;
            _tickEvents.Clear();
            Validator.ClearHistory();
        }

        public void StopSession()
        {
            IsSessionActive = false;
        }

        public PlayerSessionState AddPlayer(
            ulong clientId,
            string playerName,
            IEnumerable<CardDataSO> deckCards,
            int maxHp = 100,
            string entityId = null,
            CardDeckSystem existingDeck = null)
        {
            var deck = existingDeck;
            if (deck == null)
            {
                deck = new CardDeckSystem();
                var cardsToUse = deckCards;
                if (cardsToUse == null)
                {
                    var manager = NetworkConnectionManager.Instance;
                    if (manager != null && manager.CachedStarterCards != null && manager.CachedStarterCards.Count > 0)
                    {
                        cardsToUse = manager.CachedStarterCards;
                    }
#if UNITY_EDITOR
                    if (cardsToUse == null)
                    {
                        var testDeckAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>("Assets/_Game/ScriptableObjects/TestPlayerDeck.asset");
                        if (testDeckAsset != null && testDeckAsset.Cards != null && testDeckAsset.Cards.Count > 0)
                        {
                            cardsToUse = testDeckAsset.Cards;
                        }
                    }
#endif
                }

                if (cardsToUse != null)
                {
                    deck.Initialize(cardsToUse, startingHand: 5, maxHand: 5);
                }
            }

            string finalEntityId = string.IsNullOrEmpty(entityId) ? $"player_{clientId}" : entityId;
            var player = new PlayerSessionState(clientId, finalEntityId, playerName, maxHp, deck);
            _players[clientId] = player;
            return player;
        }

        /// <summary>
        /// Đồng bộ bài trên tay của Remote Client lên Host để Server sở hữu chính xác các lá bài và GUID tương ứng.
        /// </summary>
        public void RegisterClientHand(ulong clientId, string[] cardIds, string[] instanceIds, float[] cooldowns = null)
        {
            if (!_players.TryGetValue(clientId, out var player) || player.DeckSystem == null) return;
            if (cardIds == null || cardIds.Length == 0) return;

            var newHand = new List<RuntimeCard>();
            for (int i = 0; i < cardIds.Length; i++)
            {
                string cId = cardIds[i];
                string instId = (instanceIds != null && i < instanceIds.Length) ? instanceIds[i] : null;
                CardDataSO cardData = ResolveCardData(cId, instId, player);
                if (cardData != null)
                {
                    var rc = new RuntimeCard(cardData);
                    if (!string.IsNullOrEmpty(instId))
                    {
                        var field = typeof(RuntimeCard).GetField("runtimeInstanceId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        field?.SetValue(rc, instId);
                    }
                    if (cooldowns != null && i < cooldowns.Length)
                    {
                        rc.SetInitialCooldownDirectly(cooldowns[i]);
                    }
                    else
                    {
                        rc.CompleteInitialCooldown();
                    }
                    newHand.Add(rc);
                }
            }

            if (newHand.Count > 0)
            {
                player.DeckSystem.SetHandCards(newHand);
                Debug.Log($"<color=#33ff33><b>[HostCombatSession] Registered {newHand.Count} hand cards for Client {clientId} with matching GUIDs and Cooldowns.</b></color>");
            }
        }

        public void RemovePlayer(ulong clientId)
        {
            if (_players.ContainsKey(clientId))
            {
                _players.Remove(clientId);
            }
        }

        public PlayerSessionState GetPlayer(ulong clientId)
        {
            _players.TryGetValue(clientId, out var p);
            return p;
        }

        /// <summary>
        /// Server simulation tick (chạy ở tần số 30Hz hoặc 60Hz).
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!IsSessionActive || deltaTime <= 0f) return;

            CurrentTick++;
            CurrentTime += deltaTime;
            _tickEvents.Clear();

            // 1. Tick Cooldowns và Buffs cho tất cả Players
            foreach (var kvp in _players)
            {
                var player = kvp.Value;
                if (!player.IsAlive) continue;

                player.DeckSystem?.Update(deltaTime);
                player.TickStatuses(deltaTime, (status, rem) =>
                {
                    // DOT ticks nếu cần
                });
            }

            // 2. Tick Boss Statuses & Break Recovery
            if (Boss != null && Boss.IsAlive)
            {
                Boss.TickStatuses(deltaTime);

                if (Boss.IsBroken)
                {
                    Boss.BreakStunRemaining -= deltaTime;
                    if (Boss.BreakStunRemaining <= 0f)
                    {
                        Boss.IsBroken = false;
                        Boss.BreakStunRemaining = 0f;
                        Boss.CurrentBreakGauge = 0f; // Reset Break Gauge sau khi hồi tỉnh

                        EmitEvent(new CombatEventDto(
                            CombatEventType.BossBreakRecovered,
                            Boss.EntityId,
                            Boss.EntityId,
                            0,
                            "Boss recovered from Break status!"
                        ));
                    }
                }
            }

            // 3. Generate Snapshot
            var snapshot = GenerateSnapshot();
            OnSnapshotGenerated?.Invoke(snapshot);
        }

        /// <summary>
        /// Xử lý một GameAction từ client gửi lên với quy trình Authoritative Server chuẩn:
        /// Ghi đè ClientId -> Validate -> Execute Domain Logic -> Record Combat Events.
        /// </summary>
        public bool ProcessAction(IGameAction action, ulong connectionId, out ValidationResult validationResult)
        {
            validationResult = ValidationResult.Failed(ValidationErrorCode.UnknownActionType, "Not processed");
            if (!IsSessionActive || action == null) return false;

            // Đảm bảo ClientId được gán bởi Connection ID đã xác thực
            action.SenderClientId = connectionId;

            if (!_players.TryGetValue(connectionId, out var player))
            {
                validationResult = ValidationResult.Failed(ValidationErrorCode.PlayerNotFound, $"ClientId {connectionId} not registered in session.");
                return false;
            }

            // Kiểm tra bảo mật với Validator
            validationResult = Validator.ValidateAction(action, player, this, CurrentTime);
            if (!validationResult.IsValid)
            {
                return false;
            }

            // Cập nhật LastActionTime cho Rate Limiting
            player.LastActionTime = CurrentTime;

            // Thực thi hành vi tùy theo Action Type
            bool success = false;
            switch (action.ActionType)
            {
                case GameActionType.PlayCard:
                    success = ExecutePlayCard((PlayCardAction)action, player);
                    break;

                case GameActionType.PassTurnOrDiscard:
                    success = ExecuteDiscard((PassTurnOrDiscardAction)action, player);
                    break;

                default:
                    success = true;
                    break;
            }

            if (success)
            {
                // Phát sóng Snapshot ngay lập tức để cả Host View và Clients cập nhật tức thời
                var instantSnapshot = GenerateSnapshot();
                OnSnapshotGenerated?.Invoke(instantSnapshot);
            }

            return success;
        }

        private bool ExecutePlayCard(PlayCardAction action, PlayerSessionState player)
        {
            var hand = player.DeckSystem.Hand;
            RuntimeCard targetCard = null;
            for (int i = 0; i < hand.Count; i++)
            {
                if (hand[i] != null && hand[i].RuntimeInstanceId == action.CardInstanceId)
                {
                    targetCard = hand[i];
                    break;
                }
            }

            // Fallback 1: Khớp theo CardId truyền kèm
            if (targetCard == null && !string.IsNullOrEmpty(action.CardId) && hand.Count > 0)
            {
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i] != null && hand[i].Data != null &&
                        (hand[i].Data.CardId == action.CardId || hand[i].Data.CardName == action.CardId))
                    {
                        targetCard = hand[i];
                        break;
                    }
                }
            }

            // Fallback 2: Khớp theo action.CardInstanceId nếu nó là CardId hoặc CardName
            if (targetCard == null && hand.Count > 0)
            {
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i] != null && hand[i].Data != null &&
                        (hand[i].Data.CardId == action.CardInstanceId || hand[i].Data.CardName == action.CardInstanceId))
                    {
                        targetCard = hand[i];
                        break;
                    }
                }
            }

            // Fallback 3: Khớp theo HandIndex nếu vị trí hợp lệ
            if (targetCard == null && action.HandIndex >= 0 && action.HandIndex < hand.Count)
            {
                targetCard = hand[action.HandIndex];
            }

            // Fallback 4: Resolve từ cơ sở dữ liệu CardDataSO khi lệch bộ bài cục bộ
            if (targetCard == null && (!string.IsNullOrEmpty(action.CardId) || !string.IsNullOrEmpty(action.CardInstanceId)))
            {
                CardDataSO foundCardData = ResolveCardData(action.CardId, action.CardInstanceId, player);
                if (foundCardData != null)
                {
                    targetCard = new RuntimeCard(foundCardData);
                }
            }

            if (targetCard == null) return false;

            // Xác định mục tiêu
            string targetId = string.IsNullOrEmpty(action.TargetEntityId) ? Boss.EntityId : action.TargetEntityId;

            // Trích xuất hiệu ứng từ CardDataSO nếu có
            int damageAmount = 25; // Default fallback damage
            float breakGaugeAmount = 20f; // Default break gauge damage
            int shieldAmount = 0;
            int healAmount = 0;

            if (targetCard.Data != null)
            {
                if (targetCard.Data.Type == CardType.Skill)
                {
                    damageAmount = 0;
                    shieldAmount = 30;
                }

                // Đọc các hiệu ứng cụ thể nếu có
                if (targetCard.Data.Effects != null)
                {
                    foreach (var effect in targetCard.Data.Effects)
                    {
                        if (effect is DamageEffectSO dmgEff)
                        {
                            damageAmount = Mathf.RoundToInt(dmgEff.BaseValue);
                            breakGaugeAmount = dmgEff.BreakGaugeDamage;
                        }
                        else if (effect is ShieldEffectSO shieldEff)
                        {
                            shieldAmount = Mathf.RoundToInt(shieldEff.BaseValue);
                        }
                        else if (effect is HealEffectSO healEff)
                        {
                            healAmount = Mathf.RoundToInt(healEff.BaseValue);
                        }
                    }
                }
            }

            // 1. Áp dụng Sát thương lên Boss nếu là Attack
            if (damageAmount > 0 && targetId == Boss.EntityId && Boss.IsAlive)
            {
                var calcResult = CombatEngine.ApplyAttackToBoss(player, Boss, damageAmount, breakGaugeAmount);

                EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    player.EntityId,
                    Boss.EntityId,
                    calcResult.FinalDamage,
                    calcResult.ShieldAbsorbed > 0 ? $"Shield absorbed {calcResult.ShieldAbsorbed}" : "",
                    Boss.Position
                ));

                if (calcResult.WasBreakTriggered)
                {
                    EmitEvent(new CombatEventDto(
                        CombatEventType.BossBreakTriggered,
                        player.EntityId,
                        Boss.EntityId,
                        0,
                        "BOSS BREAK GAUGE SHATTERED!",
                        Boss.Position
                    ));
                }

                if (calcResult.IsTargetKilled)
                {
                    EmitEvent(new CombatEventDto(
                        CombatEventType.EntityDied,
                        player.EntityId,
                        Boss.EntityId,
                        0,
                        "Boss Defeated!"
                    ));
                }
            }

            // 2. Áp dụng Shield nếu có
            if (shieldAmount > 0)
            {
                CombatEngine.ApplyShield(player, shieldAmount);
                EmitEvent(new CombatEventDto(
                    CombatEventType.ShieldApplied,
                    player.EntityId,
                    player.EntityId,
                    shieldAmount,
                    "Shield barrier active"
                ));
            }

            // 3. Áp dụng Heal nếu có
            if (healAmount > 0)
            {
                int healed = CombatEngine.ApplyHeal(player, healAmount);
                EmitEvent(new CombatEventDto(
                    CombatEventType.HealApplied,
                    player.EntityId,
                    player.EntityId,
                    healed,
                    "Health restored"
                ));
            }

            // 4. Cho CardDeckSystem thi triển bài: Bài vào Discard Pile & Tự động rút lá mới!
            if (player.DeckSystem != null)
            {
                if (player.DeckSystem.IsInHand(targetCard))
                {
                    player.DeckSystem.PlayCard(targetCard, null);
                }
                else if (action.HandIndex >= 0 && action.HandIndex < player.DeckSystem.HandCount)
                {
                    var handCard = player.DeckSystem.Hand[action.HandIndex];
                    player.DeckSystem.PlayCard(handCard, null);
                }
                else if (player.DeckSystem.HandCount > 0)
                {
                    var handCard = player.DeckSystem.Hand[0];
                    player.DeckSystem.PlayCard(handCard, null);
                }
            }

            EmitEvent(new CombatEventDto(
                CombatEventType.CardPlayed,
                player.EntityId,
                targetId,
                0,
                targetCard.Data != null ? targetCard.Data.CardName : "Card"
            ));

            return true;
        }

        private bool ExecuteDiscard(PassTurnOrDiscardAction action, PlayerSessionState player)
        {
            if (!string.IsNullOrEmpty(action.CardInstanceId))
            {
                var hand = player.DeckSystem.Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i] != null && hand[i].RuntimeInstanceId == action.CardInstanceId)
                    {
                        player.DeckSystem.DiscardCard(hand[i]);
                        break;
                    }
                }
            }
            return true;
        }

        public void EmitEvent(CombatEventDto evt)
        {
            _tickEvents.Add(evt);
            OnCombatEventEmitted?.Invoke(evt);
        }

        public GameSnapshotDto GenerateSnapshot()
        {
            var playerDtos = new PlayerNetworkDto[_players.Count];
            int pIdx = 0;
            foreach (var kvp in _players)
            {
                playerDtos[pIdx++] = kvp.Value.ToDto(includeFullHandDetails: true);
            }

            var bossDto = Boss != null ? Boss.ToDto() : default;
            return new GameSnapshotDto(CurrentTick, CurrentTime, playerDtos, bossDto, _tickEvents.ToArray());
        }

        #region ITargetQuery Implementation

        public bool EntityExists(string entityId)
        {
            if (Boss != null && Boss.EntityId == entityId) return true;
            foreach (var p in _players.Values)
            {
                if (p.EntityId == entityId) return true;
            }
            return false;
        }

        public bool IsEntityAlive(string entityId)
        {
            if (Boss != null && Boss.EntityId == entityId) return Boss.IsAlive;
            foreach (var p in _players.Values)
            {
                if (p.EntityId == entityId) return p.IsAlive;
            }
            return false;
        }

        public int GetEntityFaction(string entityId)
        {
            if (Boss != null && Boss.EntityId == entityId) return Boss.FactionId;
            foreach (var p in _players.Values)
            {
                if (p.EntityId == entityId) return p.FactionId;
            }
            return -1;
        }

        public Vector3 GetEntityPosition(string entityId)
        {
            if (Boss != null && Boss.EntityId == entityId) return Boss.Position;
            foreach (var p in _players.Values)
            {
                if (p.EntityId == entityId) return p.Position;
            }
            return Vector3.zero;
        }

        public bool HasStatus(string entityId, StatusEffectType statusType)
        {
            if (Boss != null && Boss.EntityId == entityId) return Boss.HasStatus(statusType);
            foreach (var p in _players.Values)
            {
                if (p.EntityId == entityId) return p.HasStatus(statusType);
            }
            return false;
        }

        public static CardDataSO ResolveCardData(string cardId, string cardInstanceId, IPlayerSessionQuery player = null)
        {
            string search = !string.IsNullOrEmpty(cardId) ? cardId : cardInstanceId;
            if (string.IsNullOrEmpty(search)) return null;

            // 1. Tìm trong DrawPile hoặc DiscardPile của người chơi
            if (player?.DeckSystem != null)
            {
                var drawPile = player.DeckSystem.DrawPile;
                for (int i = 0; i < drawPile.Count; i++)
                {
                    if (drawPile[i]?.Data != null && IsCardMatch(drawPile[i].Data, search))
                        return drawPile[i].Data;
                }

                var discardPile = player.DeckSystem.DiscardPile;
                for (int i = 0; i < discardPile.Count; i++)
                {
                    if (discardPile[i]?.Data != null && IsCardMatch(discardPile[i].Data, search))
                        return discardPile[i].Data;
                }
            }

            // 2. Tìm trong StarterCards của NetworkConnectionManager
            var starter = NetworkConnectionManager.Instance != null ? NetworkConnectionManager.Instance.CachedStarterCards : null;
            if (starter != null)
            {
                for (int i = 0; i < starter.Count; i++)
                {
                    if (starter[i] != null && IsCardMatch(starter[i], search))
                        return starter[i];
                }
            }

#if UNITY_EDITOR
            // 3. Fallback trong Editor: Tìm từ TestPlayerDeck
            var testDeck = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerDeckDataSO>("Assets/_Game/ScriptableObjects/TestPlayerDeck.asset");
            if (testDeck != null && testDeck.Cards != null)
            {
                for (int i = 0; i < testDeck.Cards.Count; i++)
                {
                    if (testDeck.Cards[i] != null && IsCardMatch(testDeck.Cards[i], search))
                        return testDeck.Cards[i];
                }
            }
#endif

            return null;
        }

        public static bool IsCardMatch(CardDataSO card, string query)
        {
            if (card == null || string.IsNullOrEmpty(query)) return false;
            return string.Equals(card.CardId, query, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(card.CardName, query, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(card.name, query, StringComparison.OrdinalIgnoreCase);
        }

        #endregion
    }
}
