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
        private readonly Dictionary<string, EnemySessionState> _enemies = new Dictionary<string, EnemySessionState>();
        private readonly List<CombatEventDto> _tickEvents = new List<CombatEventDto>();

        public BossSessionState Boss { get; private set; }
        public ServerCombatEngine CombatEngine { get; }
        public ActionValidator Validator { get; }

        public ulong CurrentTick { get; private set; }
        public float CurrentTime { get; private set; }
        public bool IsSessionActive { get; private set; }

        public IReadOnlyDictionary<ulong, PlayerSessionState> Players => _players;
        public int PlayerCount => _players.Count;

        public IReadOnlyDictionary<string, EnemySessionState> Enemies => _enemies;
        public int EnemyCount => _enemies.Count;

        // Events for network dispatcher or local host bridge
        public event Action<GameSnapshotDto> OnSnapshotGenerated;
        public event Action<CombatEventDto> OnCombatEventEmitted;

        public HostCombatSession()
        {
            CombatEngine = new ServerCombatEngine();
            Validator = new ActionValidator();
            Boss = new BossSessionState("boss_1", "Default Boss", 2000, 100, 100f);
        }

        public void StartSession(string bossId = "boss_1", string bossName = "Raid Boss", int bossHp = 2000, int bossShield = 100, float maxBreak = 100f, int currentHp = -1, float currentBreak = -1f)
        {
            Boss = new BossSessionState(bossId, bossName, bossHp, bossShield, maxBreak);
            if (currentHp >= 0)
            {
                Boss.CurrentHp = currentHp;
            }
            if (currentBreak >= 0f)
            {
                Boss.CurrentBreakGauge = currentBreak;
            }

            CurrentTick = 0;
            CurrentTime = 0f;
            IsSessionActive = true;
            _tickEvents.Clear();
            _enemies.Clear();
            Validator.ClearHistory();
        }

        public void StopSession()
        {
            IsSessionActive = false;
        }

        public void ResetForNewMatch()
        {
            CurrentTick = 0;
            CurrentTime = 0f;
            IsSessionActive = true;
            _tickEvents.Clear();
            _enemies.Clear();
            Validator.ClearHistory();

            foreach (var player in _players.Values)
            {
                if (player == null) continue;
                player.CurrentShield = 0;
                player.LastActionTime = -10f;
                player.CurrentHp = player.MaxHp;
                player.ClearStatuses();
            }
        }

        public void ResetAllPlayerHandsForNewBattle(Func<ulong, IEnumerable<CardDataSO>> resolveDeckCards = null)
        {
            foreach (var player in _players.Values)
            {
                if (player == null || player.DeckSystem == null) continue;

                IEnumerable<CardDataSO> resolvedCards = resolveDeckCards?.Invoke(player.ClientId);
                player.DeckSystem.ResetForNewBattle(resolvedCards);
            }
        }

        public void SetWaveCombatMode()
        {
            if (Boss != null)
            {
                Boss.CurrentHp = 0;
                Boss.MaxHp = 0;
            }
        }

        public void AddEnemy(EnemySessionState enemy)
        {
            if (enemy == null || string.IsNullOrEmpty(enemy.EntityId)) return;
            _enemies[enemy.EntityId] = enemy;
        }

        public bool RemoveEnemy(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return false;
            return _enemies.Remove(entityId);
        }

        public void ClearEnemies()
        {
            _enemies.Clear();
        }

        public EnemySessionState FindEnemyByEntityId(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return null;
            if (_enemies.TryGetValue(entityId, out var enemy)) return enemy;
            foreach (var e in _enemies.Values)
            {
                if (e.EntityId.Equals(entityId, StringComparison.OrdinalIgnoreCase)) return e;
            }
            return null;
        }

        public void ApplyDirectDamageToPlayer(string playerEntityId, int damage, string attackerEntityId = "")
        {
            var p = FindPlayerByEntityId(playerEntityId);
            if (p != null && p.IsAlive)
            {
                p.CurrentHp = Mathf.Max(0, p.CurrentHp - damage);
                EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    attackerEntityId,
                    p.EntityId,
                    damage,
                    $"{p.PlayerName} took {damage} damage"
                ));
            }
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
                bool isCardsEmpty = cardsToUse == null;
                if (!isCardsEmpty && cardsToUse is System.Collections.ICollection col)
                {
                    isCardsEmpty = col.Count == 0;
                }

                if (isCardsEmpty)
                {
                    var manager = NetworkConnectionManager.Instance;
                    if (manager != null && manager.CachedStarterCards != null && manager.CachedStarterCards.Count > 0)
                    {
                        cardsToUse = manager.CachedStarterCards;
                    }
                    if (cardsToUse == null || (cardsToUse is System.Collections.ICollection c1 && c1.Count == 0))
                    {
                        var defaultPrebuilt = SelectedDeckHolder.GetPrebuiltDeck(0);
                        if (defaultPrebuilt != null && defaultPrebuilt.Cards != null && defaultPrebuilt.Cards.Count > 0)
                        {
                            cardsToUse = defaultPrebuilt.Cards;
                        }
                    }
#if UNITY_EDITOR
                    if (cardsToUse == null || (cardsToUse is System.Collections.ICollection c2 && c2.Count == 0))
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
                        rc.SetRuntimeInstanceId(instId);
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
                        Boss.CurrentBreakGauge = Boss.MaxBreakGauge; // Reset Break Gauge về Max sau khi hồi tỉnh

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

            // 2.5. Tick Enemies Break Recovery & Statuses
            foreach (var enemy in _enemies.Values)
            {
                if (!enemy.IsAlive) continue;
                if (enemy.IsBroken)
                {
                    enemy.BreakStunRemaining -= deltaTime;
                    if (enemy.BreakStunRemaining <= 0f)
                    {
                        enemy.IsBroken = false;
                        enemy.BreakStunRemaining = 0f;
                        enemy.CurrentBreakGauge = 0f;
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

            // Xác định mục tiêu (hỗ trợ cả boss target, enemy target, self-target, và player target)
            string targetId = action.TargetEntityId;
            bool isSelfOrPlayerTarget = false;
            EnemySessionState targetEnemy = null;

            if (string.IsNullOrEmpty(targetId))
            {
                if (targetCard.Data != null && (targetCard.Data.TargetType == TargetType.Self || targetCard.Data.TargetType == TargetType.SingleAlly || targetCard.Data.TargetType == TargetType.AllAllies))
                {
                    targetId = player.EntityId;
                    isSelfOrPlayerTarget = true;
                }
                else if (Boss != null && Boss.IsAlive && Boss.MaxHp > 0)
                {
                    targetId = Boss.EntityId;
                }
                else
                {
                    // Tìm quái còn sống đầu tiên
                    foreach (var e in _enemies.Values)
                    {
                        if (e.IsAlive)
                        {
                            targetEnemy = e;
                            targetId = e.EntityId;
                            break;
                        }
                    }
                }
            }
            else if (IsBossTarget(targetId))
            {
                targetId = Boss != null ? Boss.EntityId : targetId;
            }
            else
            {
                targetEnemy = FindEnemyByEntityId(targetId);
                if (targetEnemy == null)
                {
                    // Self-target hoặc player-target card (heal, shield, buff, self-sacrifice)
                    isSelfOrPlayerTarget = true;
                }
            }

            PlayerSessionState targetPlayer = isSelfOrPlayerTarget ? (FindPlayerByEntityId(targetId) ?? player) : null;

            // Trích xuất hiệu ứng từ CardDataSO nếu có
            int damageAmount = 0;
            float breakGaugeAmount = 0f;
            int shieldAmount = 0;
            int healAmount = 0;

            if (targetCard.Data != null && targetCard.Data.Effects != null && targetCard.Data.Effects.Count > 0)
            {
                foreach (var effect in targetCard.Data.Effects)
                {
                    if (effect is DamageEffectSO dmgEff)
                    {
                        damageAmount += dmgEff.GetDamage(player.CurrentShield);
                        breakGaugeAmount += dmgEff.BreakGaugeDamage;
                    }
                    else if (effect is ShieldEffectSO shieldEff)
                    {
                        shieldAmount += Mathf.RoundToInt(shieldEff.BaseValue);
                    }
                    else if (effect is HealEffectSO healEff)
                    {
                        healAmount += Mathf.RoundToInt(healEff.BaseValue);
                    }
                }
            }
            else
            {
                // Fallback chỉ khi Card không có SO Effects cấu hình sẵn
                if (targetCard.Data != null && targetCard.Data.Type == CardType.Skill)
                {
                    shieldAmount = 30;
                }
                else
                {
                    damageAmount = 25;
                    breakGaugeAmount = 20f;
                }
            }

            // 1. Áp dụng Sát thương lên Boss nếu mục tiêu là Boss
            if (damageAmount > 0 && Boss != null && targetId == Boss.EntityId && Boss.IsAlive)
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
            // 1.5. Áp dụng Sát thương lên Quái (Creep, Elite, Dynamic Boss)
            else if (damageAmount > 0 && targetEnemy != null && targetEnemy.IsAlive)
            {
                int finalDmg = damageAmount;
                if (targetEnemy.IsBroken)
                {
                    float mult = targetEnemy.BreakMultiplier > 0f ? targetEnemy.BreakMultiplier : 1.5f;
                    finalDmg = Mathf.RoundToInt(finalDmg * mult);
                }

                targetEnemy.CurrentHp = Mathf.Max(0, targetEnemy.CurrentHp - finalDmg);

                if (breakGaugeAmount > 0f && !targetEnemy.IsBroken)
                {
                    targetEnemy.CurrentBreakGauge = Mathf.Min(targetEnemy.MaxBreakGauge, targetEnemy.CurrentBreakGauge + breakGaugeAmount);
                    if (targetEnemy.CurrentBreakGauge >= targetEnemy.MaxBreakGauge)
                    {
                        targetEnemy.IsBroken = true;
                        targetEnemy.BreakStunRemaining = targetEnemy.BreakDuration > 0f ? targetEnemy.BreakDuration : 3.5f;
                        EmitEvent(new CombatEventDto(
                            CombatEventType.BossBreakTriggered,
                            player.EntityId,
                            targetEnemy.EntityId,
                            0,
                            $"{targetEnemy.EnemyName} STAGGERED!",
                            targetEnemy.Position
                        ));
                    }
                }

                EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    player.EntityId,
                    targetEnemy.EntityId,
                    finalDmg,
                    $"{targetEnemy.EnemyName} took {finalDmg} dmg",
                    targetEnemy.Position
                ));

                if (!targetEnemy.IsAlive)
                {
                    EmitEvent(new CombatEventDto(
                        CombatEventType.EntityDied,
                        player.EntityId,
                        targetEnemy.EntityId,
                        0,
                        $"{targetEnemy.EnemyName} Defeated!"
                    ));
                }
            }
            // 2. Áp dụng Sát thương lên Player (Tự trừ máu bản thân / Sacrifice HP)
            else if (damageAmount > 0 && isSelfOrPlayerTarget && targetPlayer != null && targetPlayer.IsAlive)
            {
                int hpBefore = targetPlayer.CurrentHp;
                targetPlayer.CurrentHp = Mathf.Max(0, targetPlayer.CurrentHp - damageAmount);
                int actualDmg = hpBefore - targetPlayer.CurrentHp;

                EmitEvent(new CombatEventDto(
                    CombatEventType.DamageDealt,
                    player.EntityId,
                    targetPlayer.EntityId,
                    actualDmg,
                    "Health sacrificed",
                    targetPlayer.Position
                ));

                if (targetPlayer.CurrentHp <= 0)
                {
                    EmitEvent(new CombatEventDto(
                        CombatEventType.EntityDied,
                        player.EntityId,
                        targetPlayer.EntityId,
                        0,
                        $"{targetPlayer.PlayerName} was defeated!"
                    ));
                }
            }

            // 3. Áp dụng Shield nếu có
            if (shieldAmount > 0)
            {
                if (targetCard.Data != null && targetCard.Data.TargetType == TargetType.AllAllies)
                {
                    foreach (var p in _players.Values)
                    {
                        if (p.IsAlive)
                        {
                            CombatEngine.ApplyShield(p, shieldAmount);
                            EmitEvent(new CombatEventDto(
                                CombatEventType.ShieldApplied,
                                player.EntityId,
                                p.EntityId,
                                shieldAmount,
                                "Party shield barrier active"
                            ));
                        }
                    }
                }
                else
                {
                    var recipient = targetPlayer ?? player;
                    CombatEngine.ApplyShield(recipient, shieldAmount);
                    EmitEvent(new CombatEventDto(
                        CombatEventType.ShieldApplied,
                        player.EntityId,
                        recipient.EntityId,
                        shieldAmount,
                        "Shield barrier active"
                    ));
                }
            }

            // 4. Áp dụng Heal nếu có
            if (healAmount > 0)
            {
                if (targetCard.Data != null && targetCard.Data.TargetType == TargetType.AllAllies)
                {
                    foreach (var p in _players.Values)
                    {
                        if (p.IsAlive)
                        {
                            int h = CombatEngine.ApplyHeal(p, healAmount);
                            EmitEvent(new CombatEventDto(
                                CombatEventType.HealApplied,
                                player.EntityId,
                                p.EntityId,
                                h,
                                "Party health restored"
                            ));
                        }
                    }
                }
                else
                {
                    var recipient = targetPlayer ?? player;
                    int healed = CombatEngine.ApplyHeal(recipient, healAmount);
                    EmitEvent(new CombatEventDto(
                        CombatEventType.HealApplied,
                        player.EntityId,
                        recipient.EntityId,
                        healed,
                        "Health restored"
                    ));
                }
            }

            // 5. Cho CardDeckSystem thi triển bài: Bài vào Discard Pile & Tự động rút lá mới!
            if (player.DeckSystem != null)
            {
                Game.Core.Interfaces.ICombatEntity targetEntity = null;
                Game.Core.Interfaces.ICombatEntity casterEntity = null;

                var bridge = NetworkCombatBridge.Instance;
                if (bridge != null)
                {
                    casterEntity = (player.ClientId == bridge.LocalClientId) ? bridge.LocalPlayerEntity : null;
                    if (IsBossTarget(targetId))
                    {
                        targetEntity = bridge.BossEntity;
                    }
                    else if (targetEnemy != null)
                    {
                        targetEntity = bridge.GetEnemyEntity(targetEnemy.EntityId);
                    }
                    else if (isSelfOrPlayerTarget)
                    {
                        targetEntity = bridge.GetCombatEntity(targetId) ?? casterEntity;
                    }
                }

                // Bảo toàn trạng thái HP/Shield Authoritative trong HostCombatSession để CardDeckSystem.PlayCard không ghi đè hoặc cộng dồn 2 lần qua callback
                var savedHpShield = new List<(PlayerSessionState State, int Hp, int Shield)>(_players.Count);
                foreach (var pState in _players.Values)
                {
                    savedHpShield.Add((pState, pState.CurrentHp, pState.CurrentShield));
                }

                // Đảm bảo lá bài đã qua bước ActionValidator (có dung sai LatencyToleranceSeconds) luôn đủ điều kiện thi triển và rút lá mới trên Server
                targetCard.CompleteInitialCooldown();

                if (player.DeckSystem.IsInHand(targetCard))
                {
                    player.DeckSystem.PlayCard(targetCard, casterEntity, targetEntity);
                }
                else if (action.HandIndex >= 0 && action.HandIndex < player.DeckSystem.HandCount)
                {
                    var handCard = player.DeckSystem.Hand[action.HandIndex];
                    handCard?.CompleteInitialCooldown();
                    player.DeckSystem.PlayCard(handCard, casterEntity, targetEntity);
                }
                else if (player.DeckSystem.HandCount > 0)
                {
                    var handCard = player.DeckSystem.Hand[0];
                    handCard?.CompleteInitialCooldown();
                    player.DeckSystem.PlayCard(handCard, casterEntity, targetEntity);
                }

                for (int i = 0; i < savedHpShield.Count; i++)
                {
                    savedHpShield[i].State.CurrentHp = savedHpShield[i].Hp;
                    savedHpShield[i].State.CurrentShield = savedHpShield[i].Shield;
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

            var enemyDtos = new EnemyNetworkDto[_enemies.Count];
            int eIdx = 0;
            foreach (var kvp in _enemies)
            {
                enemyDtos[eIdx++] = kvp.Value.ToDto();
            }

            return new GameSnapshotDto(CurrentTick, CurrentTime, playerDtos, bossDto, _tickEvents.ToArray(), enemyDtos);
        }

        #region ITargetQuery Implementation

        /// <summary>
        /// Tìm PlayerSessionState theo EntityId, hỗ trợ fallback theo pattern "player_{clientId}".
        /// </summary>
        public PlayerSessionState FindPlayerByEntityId(string entityId)
        {
            if (string.IsNullOrEmpty(entityId)) return null;
            foreach (var p in _players.Values)
            {
                if (p.EntityId == entityId) return p;
            }
            // Fallback: match "player_{clientId}" pattern khi EntityId không khớp chính xác
            if (entityId.StartsWith("player_"))
            {
                string idPart = entityId.Substring(7);
                if (ulong.TryParse(idPart, out ulong cid) && _players.TryGetValue(cid, out var player))
                    return player;
            }
            // Fallback: Nếu chỉ có 1 Player trong Session và entityId là player_hero / player
            if (_players.Count == 1 && (entityId.Equals("player_hero", StringComparison.OrdinalIgnoreCase) || entityId.Equals("player", StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var p in _players.Values) return p;
            }
            return null;
        }

        public bool IsBossTarget(string entityId)
        {
            if (Boss == null || Boss.MaxHp <= 0 || string.IsNullOrEmpty(entityId)) return false;
            if (Boss.EntityId == entityId) return true;
            string lower = entityId.ToLowerInvariant();
            string bossLower = !string.IsNullOrEmpty(Boss.EntityId) ? Boss.EntityId.ToLowerInvariant() : "";
            return lower == "boss" || lower == "overlord" || lower == "boss_overlord" ||
                   lower == "boss_1" || (!string.IsNullOrEmpty(bossLower) && (bossLower.Contains(lower) || lower.Contains(bossLower)));
        }

        public bool EntityExists(string entityId)
        {
            if (IsBossTarget(entityId)) return true;
            if (FindPlayerByEntityId(entityId) != null) return true;
            return FindEnemyByEntityId(entityId) != null;
        }

        public bool IsEntityAlive(string entityId)
        {
            if (IsBossTarget(entityId)) return Boss != null && Boss.IsAlive && Boss.MaxHp > 0;
            var p = FindPlayerByEntityId(entityId);
            if (p != null) return p.IsAlive;
            var e = FindEnemyByEntityId(entityId);
            return e != null && e.IsAlive;
        }

        public int GetEntityFaction(string entityId)
        {
            if (IsBossTarget(entityId)) return Boss != null ? Boss.FactionId : 1;
            var p = FindPlayerByEntityId(entityId);
            if (p != null) return p.FactionId;
            var e = FindEnemyByEntityId(entityId);
            return e != null ? e.FactionId : -1;
        }

        public Vector3 GetEntityPosition(string entityId)
        {
            if (IsBossTarget(entityId)) return Boss != null ? Boss.Position : Vector3.zero;
            var p = FindPlayerByEntityId(entityId);
            if (p != null) return p.Position;
            var e = FindEnemyByEntityId(entityId);
            return e != null ? e.Position : Vector3.zero;
        }

        public bool HasStatus(string entityId, StatusEffectType statusType)
        {
            if (IsBossTarget(entityId)) return Boss != null && Boss.HasStatus(statusType);
            var p = FindPlayerByEntityId(entityId);
            if (p != null) return p.HasStatus(statusType);
            return false;
        }

        public bool HasLivingEnemies()
        {
            if (Boss != null && Boss.IsAlive && Boss.MaxHp > 0) return true;
            foreach (var e in _enemies.Values)
            {
                if (e.IsAlive) return true;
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

            // 4. Fallback cuối cùng: Tìm trong CardDatabase toàn cục
            var db = Game.Core.Deck.SelectedDeckHolder.GetDatabase();
            if (db != null)
            {
                if (db.TryGetCard(search, out var dbCard) && dbCard != null) return dbCard;
                for (int i = 0; i < db.AllCards.Count; i++)
                {
                    if (db.AllCards[i] != null && IsCardMatch(db.AllCards[i], search))
                        return db.AllCards[i];
                }
            }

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
