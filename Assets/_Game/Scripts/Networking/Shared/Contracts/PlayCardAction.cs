using System;
using UnityEngine;

namespace Game.Networking.Shared.Contracts
{
    /// <summary>
    /// Action Contract khi người chơi yêu cầu thi triển (Play) một lá bài từ trên tay.
    /// </summary>
    [Serializable]
    public struct PlayCardAction : IGameAction
    {
        [SerializeField] private string actionIdString;
        [SerializeField] private ulong clientTick;
        [SerializeField] private ulong senderClientId;

        [SerializeField] private string cardInstanceId;
        [SerializeField] private string cardId;
        [SerializeField] private int handIndex;
        [SerializeField] private string targetEntityId;
        [SerializeField] private Vector3 targetPosition;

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

        public GameActionType ActionType => GameActionType.PlayCard;

        /// <summary>
        /// InstanceId của thẻ bài trên tay người chơi (tương ứng với RuntimeCard.RuntimeInstanceId).
        /// </summary>
        public string CardInstanceId
        {
            get => cardInstanceId;
            set => cardInstanceId = value;
        }

        /// <summary>
        /// ID thẻ bài tĩnh (CardDataSO.CardId) để dự phòng khớp khi GUID giữa client và server lệch nhau.
        /// </summary>
        public string CardId
        {
            get => cardId;
            set => cardId = value;
        }

        /// <summary>
        /// Vị trí của thẻ trong tay [0..HandCount-1] làm fallback thứ 2.
        /// </summary>
        public int HandIndex
        {
            get => handIndex;
            set => handIndex = value;
        }

        /// <summary>
        /// ID của thực thể mục tiêu (Boss, Đồng minh, hoặc chính mình).
        /// </summary>
        public string TargetEntityId
        {
            get => targetEntityId;
            set => targetEntityId = value;
        }

        /// <summary>
        /// Vị trí mục tiêu trên mặt đất (cho các kỹ năng AoE hoặc định hướng).
        /// </summary>
        public Vector3 TargetPosition
        {
            get => targetPosition;
            set => targetPosition = value;
        }

        public PlayCardAction(string cardInstanceId, string targetEntityId = null, Vector3 targetPosition = default, ulong clientTick = 0, string cardId = null, int handIndex = -1)
        {
            var id = Guid.NewGuid();
            actionIdString = id.ToString();
            this.clientTick = clientTick;
            senderClientId = 0;
            this.cardInstanceId = cardInstanceId;
            this.cardId = cardId ?? string.Empty;
            this.handIndex = handIndex;
            this.targetEntityId = targetEntityId ?? string.Empty;
            this.targetPosition = targetPosition;
        }

        public PlayCardAction(Guid actionId, ulong clientTick, ulong senderClientId, string cardInstanceId, string targetEntityId, Vector3 targetPosition, string cardId = null, int handIndex = -1)
        {
            actionIdString = actionId.ToString();
            this.clientTick = clientTick;
            this.senderClientId = senderClientId;
            this.cardInstanceId = cardInstanceId;
            this.cardId = cardId ?? string.Empty;
            this.handIndex = handIndex;
            this.targetEntityId = targetEntityId ?? string.Empty;
            this.targetPosition = targetPosition;
        }
    }
}
