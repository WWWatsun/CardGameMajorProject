using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;
using Game.Networking.Server.Validation;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Server.Session
{
    /// <summary>
    /// Lưu trữ trạng thái xác thực (Authoritative State) của một người chơi trên Host-Server.
    /// Hoàn toàn độc lập khỏi MonoBehaviour, sẵn sàng chạy headless.
    /// </summary>
    public class PlayerSessionState : IPlayerSessionQuery
    {
        public ulong ClientId { get; set; }
        public string EntityId { get; set; }
        public string PlayerName { get; set; }
        public int LeaderIndex { get; set; } = -1;
        public int FactionId { get; set; } = 0; // 0 = Player Team
        public int CurrentHp { get; set; }
        public int MaxHp { get; set; }
        public int CurrentShield { get; set; }
        public bool IsAlive => CurrentHp > 0;
        public CardDeckSystem DeckSystem { get; set; }
        public float LastActionTime { get; set; }
        public Vector3 Position { get; set; }

        private readonly Dictionary<StatusEffectType, float> _activeStatuses = new Dictionary<StatusEffectType, float>();
        public IReadOnlyDictionary<StatusEffectType, float> ActiveStatuses => _activeStatuses;

        public void ClearStatuses() => _activeStatuses.Clear();

        public PlayerSessionState(ulong clientId, string entityId, string playerName, int maxHp, CardDeckSystem deckSystem = null)
        {
            ClientId = clientId;
            EntityId = entityId ?? $"player_{clientId}";
            PlayerName = playerName ?? $"Player {clientId}";
            MaxHp = maxHp > 0 ? maxHp : 100;
            CurrentHp = MaxHp;
            CurrentShield = 0;
            DeckSystem = deckSystem ?? new CardDeckSystem();
            LastActionTime = 0f;
            Position = Vector3.zero;
        }

        public bool HasStatus(StatusEffectType statusType)
        {
            return _activeStatuses.ContainsKey(statusType);
        }

        public void ApplyStatus(StatusEffectType statusType, float duration)
        {
            if (statusType == StatusEffectType.None || !IsAlive) return;

            if (_activeStatuses.ContainsKey(statusType))
            {
                _activeStatuses[statusType] = Mathf.Max(_activeStatuses[statusType], duration);
            }
            else
            {
                _activeStatuses[statusType] = duration;
            }
        }

        public void RemoveStatus(StatusEffectType statusType)
        {
            if (_activeStatuses.ContainsKey(statusType))
            {
                _activeStatuses.Remove(statusType);
            }
        }

        public void TickStatuses(float deltaTime, Action<StatusEffectType, float> onStatusTick = null)
        {
            if (deltaTime <= 0f || _activeStatuses.Count == 0) return;

            var toRemove = new List<StatusEffectType>();
            var keys = new List<StatusEffectType>(_activeStatuses.Keys);

            foreach (var key in keys)
            {
                float remaining = _activeStatuses[key] - deltaTime;
                if (remaining <= 0f)
                {
                    toRemove.Add(key);
                }
                else
                {
                    _activeStatuses[key] = remaining;
                    onStatusTick?.Invoke(key, remaining);
                }
            }

            foreach (var key in toRemove)
            {
                _activeStatuses.Remove(key);
            }
        }

        public PlayerNetworkDto ToDto(bool includeFullHandDetails = true)
        {
            HandCardNetworkDto[] handDtos = null;
            if (includeFullHandDetails && DeckSystem != null)
            {
                var hand = DeckSystem.Hand;
                handDtos = new HandCardNetworkDto[hand.Count];
                for (int i = 0; i < hand.Count; i++)
                {
                    var card = hand[i];
                    if (card != null)
                    {
                        handDtos[i] = new HandCardNetworkDto(
                            card.RuntimeInstanceId,
                            card.Data != null ? card.Data.CardId : "",
                            card.Data != null ? card.Data.CardName : "Card",
                            card.CurrentInitialCooldown,
                            card.TotalInitialCooldown,
                            card.IsReady
                        );
                    }
                }
            }

            var statusDtos = new StatusEffectNetworkDto[_activeStatuses.Count];
            int sIdx = 0;
            foreach (var kvp in _activeStatuses)
            {
                statusDtos[sIdx++] = new StatusEffectNetworkDto(kvp.Key, kvp.Value);
            }

            return new PlayerNetworkDto(
                ClientId,
                EntityId,
                PlayerName,
                CurrentHp,
                MaxHp,
                CurrentShield,
                IsAlive,
                DeckSystem != null ? DeckSystem.HandCount : 0,
                DeckSystem != null ? DeckSystem.DrawPileCount : 0,
                DeckSystem != null ? DeckSystem.DiscardPileCount : 0,
                handDtos,
                statusDtos,
                LeaderIndex
            );
        }
    }
}
