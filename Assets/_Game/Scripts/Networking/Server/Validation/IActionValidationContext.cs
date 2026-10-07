using System;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Deck;

namespace Game.Networking.Server.Validation
{
    /// <summary>
    /// Giao diện cung cấp thông tin truy vấn của một Player Session cho Authoritative Validator.
    /// Hoàn toàn decoupled khỏi Unity GameObject để chạy được Headless Unit Test.
    /// </summary>
    public interface IPlayerSessionQuery
    {
        ulong ClientId { get; }
        string EntityId { get; }
        int FactionId { get; }
        bool IsAlive { get; }
        CardDeckSystem DeckSystem { get; }
        float LastActionTime { get; set; }
        Vector3 Position { get; }
        bool HasStatus(StatusEffectType statusType);
    }

    /// <summary>
    /// Giao diện cung cấp thông tin truy vấn mục tiêu chiến đấu (Boss/Allies/Enemies).
    /// </summary>
    public interface ITargetQuery
    {
        bool EntityExists(string entityId);
        bool IsEntityAlive(string entityId);
        int GetEntityFaction(string entityId);
        Vector3 GetEntityPosition(string entityId);
        bool HasStatus(string entityId, StatusEffectType statusType);
        bool HasLivingEnemies();
    }
}
