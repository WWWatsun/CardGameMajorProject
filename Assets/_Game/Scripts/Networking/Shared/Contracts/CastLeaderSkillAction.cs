using System;
using UnityEngine;

namespace Game.Networking.Shared.Contracts
{
    /// <summary>
    /// Action Contract khi người chơi kích hoạt kỹ năng đặc biệt của Thẻ Chủ Lực (Leader Skill).
    /// </summary>
    [Serializable]
    public struct CastLeaderSkillAction : IGameAction
    {
        [SerializeField] private string actionIdString;
        [SerializeField] private ulong clientTick;
        [SerializeField] private ulong senderClientId;

        [SerializeField] private string skillId;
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

        public GameActionType ActionType => GameActionType.CastLeaderSkill;

        public string SkillId
        {
            get => skillId;
            set => skillId = value;
        }

        public string TargetEntityId
        {
            get => targetEntityId;
            set => targetEntityId = value;
        }

        public Vector3 TargetPosition
        {
            get => targetPosition;
            set => targetPosition = value;
        }

        public CastLeaderSkillAction(string skillId, string targetEntityId = null, Vector3 targetPosition = default, ulong clientTick = 0)
        {
            actionIdString = Guid.NewGuid().ToString();
            this.clientTick = clientTick;
            senderClientId = 0;
            this.skillId = skillId;
            this.targetEntityId = targetEntityId ?? string.Empty;
            this.targetPosition = targetPosition;
        }

        public CastLeaderSkillAction(Guid actionId, ulong clientTick, ulong senderClientId, string skillId, string targetEntityId, Vector3 targetPosition)
        {
            actionIdString = actionId.ToString();
            this.clientTick = clientTick;
            this.senderClientId = senderClientId;
            this.skillId = skillId;
            this.targetEntityId = targetEntityId ?? string.Empty;
            this.targetPosition = targetPosition;
        }
    }
}
