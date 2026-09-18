namespace Game.Networking.Shared.Contracts
{
    /// <summary>
    /// Phân loại các hành vi/hành động (Actions) được gửi từ Client lên Server.
    /// </summary>
    public enum GameActionType : byte
    {
        None = 0,
        PlayCard = 1,
        CastLeaderSkill = 2,
        PassTurnOrDiscard = 3
    }
}
