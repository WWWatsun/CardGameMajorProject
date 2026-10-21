using System;

namespace Game.Networking.Shared.DTOs
{
    [Serializable]
    public sealed class RoomAdvertisementDto
    {
        public string RoomId;
        public string RoomName;
        public string HostAddress;
        public ushort GameplayPort;
        public int PlayerCount;
        public int MaxPlayers;
        public string Mode;
        public string State;
        public long LastSeenUtcTicks;

        public bool IsJoinable => GameplayPort > 0 && PlayerCount >= 0 && MaxPlayers > 0 && PlayerCount < MaxPlayers &&
            !string.Equals(State, "Closed", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(State, "InGame", StringComparison.OrdinalIgnoreCase);

        public RoomAdvertisementDto Clone()
        {
            return new RoomAdvertisementDto
            {
                RoomId = RoomId,
                RoomName = RoomName,
                HostAddress = HostAddress,
                GameplayPort = GameplayPort,
                PlayerCount = PlayerCount,
                MaxPlayers = MaxPlayers,
                Mode = Mode,
                State = State,
                LastSeenUtcTicks = LastSeenUtcTicks
            };
        }
    }
}
