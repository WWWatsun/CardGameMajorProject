using System;
using UnityEngine;

namespace Game.Networking.Shared.Contracts
{
    /// <summary>
    /// Action Contract khi người chơi bỏ lượt hoặc hủy bỏ một lá bài cụ thể khỏi tay.
    /// </summary>
    [Serializable]
    public struct PassTurnOrDiscardAction : IGameAction
    {
        [SerializeField] private string actionIdString;
        [SerializeField] private ulong clientTick;
        [SerializeField] private ulong senderClientId;

        [SerializeField] private string cardInstanceId;

        public Guid ActionId
        {
            get => Guid.TryParse(actionIdString, out var g) ? g : Guid.Empty;
            set => actionIdString = value.ToString();
        }

        public ulong ClientTick
        {
            get => clientTick;
            set => clientTick = value;
        }

        public ulong SenderClientId
        {
            get => senderClientId;
            set => senderClientId = value;
        }

        public GameActionType ActionType => GameActionType.PassTurnOrDiscard;

        public string CardInstanceId
        {
            get => cardInstanceId;
            set => cardInstanceId = value;
        }

        public PassTurnOrDiscardAction(string cardInstanceId = null, ulong clientTick = 0)
        {
            actionIdString = Guid.NewGuid().ToString();
            this.clientTick = clientTick;
            senderClientId = 0;
            this.cardInstanceId = cardInstanceId ?? string.Empty;
        }

        public PassTurnOrDiscardAction(Guid actionId, ulong clientTick, ulong senderClientId, string cardInstanceId)
        {
            actionIdString = actionId.ToString();
            this.clientTick = clientTick;
            this.senderClientId = senderClientId;
            this.cardInstanceId = cardInstanceId ?? string.Empty;
        }
    }
}
