using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Networking.Shared.Contracts;
using Game.Networking.Server.Session;

namespace Game.Networking.Server.Validation
{
    /// <summary>
    /// Bộ xác thực Authoritative Server độc lập (Pure C#).
    /// Chịu trách nhiệm bảo vệ toàn vẹn trận đấu, chống cheat:
    /// 1. Chống Replay Attack (Duplicate Action ID).
    /// 2. Chống Spam packet / Flood lệnh (Rate Limiting & GCD).
    /// 3. Chống hack đánh bài khi đang bị khống chế (Stun / Hypnosis) hoặc đã chết.
    /// 4. Chống hack sinh bài ảo (Card không có trên tay Server).
    /// 5. Chống hack bỏ qua Cooldown (Initial Cooldown Check với latency tolerance).
    /// 6. Chống hack tầm đánh (Cast Range Check).
    /// </summary>
    public class ActionValidator : IActionValidator
    {
        private readonly HashSet<Guid> _processedActionIds;
        private readonly Queue<Guid> _actionIdOrder;
        private readonly int _maxHistorySize;

        /// <summary>
        /// Dung sai độ trễ mạng chấp nhận được khi bài gần hết cooldown (350ms = 0.35s).
        /// </summary>
        public float LatencyToleranceSeconds { get; set; } = 0.35f;

        /// <summary>
        /// Khoảng thời gian tối thiểu giữa 2 action từ cùng 1 player (chống spam flood packet).
        /// </summary>
        public float MinActionIntervalSeconds { get; set; } = 0.08f;

        /// <summary>
        /// Tầm thi triển tối đa (tính bằng mét). Đặt 0 nếu không giới hạn tầm.
        /// </summary>
        public float MaxCastRange { get; set; } = 35f;

        public ActionValidator(int maxHistorySize = 2000)
        {
            _maxHistorySize = maxHistorySize;
            _processedActionIds = new HashSet<Guid>();
            _actionIdOrder = new Queue<Guid>(maxHistorySize);
        }

        public void ClearHistory()
        {
            _processedActionIds.Clear();
            _actionIdOrder.Clear();
        }

        public ValidationResult ValidateAction(
            IGameAction action,
            IPlayerSessionQuery player,
            ITargetQuery targetQuery,
            float currentServerTime)
        {
            if (action == null)
            {
                return ValidationResult.Failed(ValidationErrorCode.UnknownActionType, "Action is null.");
            }

            // 1. Anti-Replay Attack & Duplicate Check
            if (action.ActionId == Guid.Empty)
            {
                return ValidationResult.Failed(ValidationErrorCode.DuplicateActionId, "ActionId cannot be empty.");
            }

            if (_processedActionIds.Contains(action.ActionId))
            {
                return ValidationResult.Failed(ValidationErrorCode.DuplicateActionId, $"Duplicate ActionId detected: {action.ActionId}. Replay attack prevented.");
            }

            // 2. Player Session Existence
            if (player == null)
            {
                return ValidationResult.Failed(ValidationErrorCode.PlayerNotFound, "Player session not found.");
            }

            // 3. Sender Impersonation Check (nếu SenderClientId đã được gán)
            if (action.SenderClientId != 0 && action.SenderClientId != player.ClientId)
            {
                return ValidationResult.Failed(ValidationErrorCode.PlayerNotFound, $"ClientId mismatch: Action claims {action.SenderClientId}, actual is {player.ClientId}.");
            }

            // 4. Player Alive & Status Check
            if (!player.IsAlive)
            {
                return ValidationResult.Failed(ValidationErrorCode.PlayerIsDead, "Player is incapacitated or dead.");
            }

            if (player.HasStatus(StatusEffectType.Stun) || player.HasStatus(StatusEffectType.Hypnosis))
            {
                return ValidationResult.Failed(ValidationErrorCode.PlayerIsStunnedOrIncapacitated, "Player is incapacitated by crowd control (Stun/Hypnosis).");
            }

            // 5. Rate Limiting & GCD Check
            if (player.LastActionTime > 0f)
            {
                float elapsed = currentServerTime - player.LastActionTime;
                if (elapsed < MinActionIntervalSeconds)
                {
                    return ValidationResult.Failed(ValidationErrorCode.RateLimitExceeded, $"Action rate limit exceeded ({elapsed:F3}s < {MinActionIntervalSeconds}s).");
                }
            }

            if (player.DeckSystem != null && player.DeckSystem.IsGlobalCooldownActive)
            {
                return ValidationResult.Failed(ValidationErrorCode.RateLimitExceeded, "Global Cooldown (GCD) is currently active.");
            }

            // 6. Action Type Specific Validation
            ValidationResult typeResult;
            switch (action.ActionType)
            {
                case GameActionType.PlayCard:
                    typeResult = ValidatePlayCard((PlayCardAction)action, player, targetQuery);
                    break;

                case GameActionType.CastLeaderSkill:
                    typeResult = ValidateLeaderSkill((CastLeaderSkillAction)action, player, targetQuery);
                    break;

                case GameActionType.PassTurnOrDiscard:
                    typeResult = ValidateDiscard((PassTurnOrDiscardAction)action, player);
                    break;

                default:
                    typeResult = ValidationResult.Failed(ValidationErrorCode.UnknownActionType, $"Unsupported action type: {action.ActionType}");
                    break;
            }

            if (!typeResult.IsValid)
            {
                return typeResult;
            }

            // Record action into deduplication window upon successful validation
            RecordActionId(action.ActionId);
            return ValidationResult.Success();
        }

        private ValidationResult ValidatePlayCard(PlayCardAction action, IPlayerSessionQuery player, ITargetQuery targetQuery)
        {
            if (targetQuery != null && !targetQuery.HasLivingEnemies())
            {
                return ValidationResult.Failed(ValidationErrorCode.InvalidTarget, "All enemies have been defeated! Combat ended.");
            }

            if (string.IsNullOrEmpty(action.CardInstanceId))
            {
                return ValidationResult.Failed(ValidationErrorCode.CardNotInHand, "CardInstanceId is missing.");
            }

            if (player.DeckSystem == null)
            {
                return ValidationResult.Failed(ValidationErrorCode.CardNotInHand, "Player deck system is not initialized.");
            }

            // Kiểm tra thẻ bài có thực sự nằm trong Hand của người chơi trên Server không
            RuntimeCard targetCard = null;
            var hand = player.DeckSystem.Hand;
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

            // Fallback 4: Resolve từ cơ sở dữ liệu CardDataSO khi lệch bộ bài cục bộ giữa Client và Server
            if (targetCard == null && (!string.IsNullOrEmpty(action.CardId) || !string.IsNullOrEmpty(action.CardInstanceId)))
            {
                CardDataSO foundCardData = HostCombatSession.ResolveCardData(action.CardId, action.CardInstanceId, player);
                if (foundCardData != null)
                {
                    targetCard = new RuntimeCard(foundCardData);
                }
            }

            if (targetCard == null)
            {
                return ValidationResult.Failed(ValidationErrorCode.CardNotInHand, $"Card {action.CardInstanceId} not found in player hand.");
            }

            // Kiểm tra Initial Cooldown với latency tolerance
            if (targetCard.CurrentInitialCooldown > LatencyToleranceSeconds)
            {
                return ValidationResult.Failed(ValidationErrorCode.CardOnCooldown,
                    $"Card '{targetCard.Data?.CardName ?? targetCard.RuntimeInstanceId}' is not ready ({targetCard.CurrentInitialCooldown:F2}s remaining).");
            }

            // Kiểm tra Target (nếu có chỉ định)
            if (!string.IsNullOrEmpty(action.TargetEntityId))
            {
                if (targetQuery == null || !targetQuery.EntityExists(action.TargetEntityId))
                {
                    return ValidationResult.Failed(ValidationErrorCode.InvalidTarget, $"Target entity '{action.TargetEntityId}' does not exist.");
                }

                if (!targetQuery.IsEntityAlive(action.TargetEntityId))
                {
                    return ValidationResult.Failed(ValidationErrorCode.InvalidTarget, $"Target entity '{action.TargetEntityId}' is already dead.");
                }

                // Range Check (squared distance to avoid costly Math.Sqrt)
                if (MaxCastRange > 0f)
                {
                    Vector3 targetPos = targetQuery.GetEntityPosition(action.TargetEntityId);
                    float sqrDistance = (targetPos - player.Position).sqrMagnitude;
                    if (sqrDistance > (MaxCastRange * MaxCastRange))
                    {
                        return ValidationResult.Failed(ValidationErrorCode.TargetOutOfRange,
                            $"Target '{action.TargetEntityId}' is out of cast range ({Mathf.Sqrt(sqrDistance):F1}m > {MaxCastRange}m).");
                    }
                }
            }

            return ValidationResult.Success();
        }

        private ValidationResult ValidateLeaderSkill(CastLeaderSkillAction action, IPlayerSessionQuery player, ITargetQuery targetQuery)
        {
            if (string.IsNullOrEmpty(action.SkillId))
            {
                return ValidationResult.Failed(ValidationErrorCode.InvalidTarget, "SkillId cannot be empty.");
            }

            if (!string.IsNullOrEmpty(action.TargetEntityId) && targetQuery != null)
            {
                if (!targetQuery.EntityExists(action.TargetEntityId) || !targetQuery.IsEntityAlive(action.TargetEntityId))
                {
                    return ValidationResult.Failed(ValidationErrorCode.InvalidTarget, $"Target '{action.TargetEntityId}' is invalid or dead.");
                }
            }

            return ValidationResult.Success();
        }

        private ValidationResult ValidateDiscard(PassTurnOrDiscardAction action, IPlayerSessionQuery player)
        {
            if (!string.IsNullOrEmpty(action.CardInstanceId) && player.DeckSystem != null)
            {
                bool inHand = false;
                var hand = player.DeckSystem.Hand;
                for (int i = 0; i < hand.Count; i++)
                {
                    if (hand[i] != null && hand[i].RuntimeInstanceId == action.CardInstanceId)
                    {
                        inHand = true;
                        break;
                    }
                }

                if (!inHand)
                {
                    return ValidationResult.Failed(ValidationErrorCode.CardNotInHand, $"Discard card {action.CardInstanceId} not found in hand.");
                }
            }

            return ValidationResult.Success();
        }

        private void RecordActionId(Guid actionId)
        {
            if (_processedActionIds.Count >= _maxHistorySize)
            {
                if (_actionIdOrder.Count > 0)
                {
                    var oldest = _actionIdOrder.Dequeue();
                    _processedActionIds.Remove(oldest);
                }
            }

            _processedActionIds.Add(actionId);
            _actionIdOrder.Enqueue(actionId);
        }
    }
}
