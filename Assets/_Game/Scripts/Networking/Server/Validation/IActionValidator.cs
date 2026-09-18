using Game.Networking.Shared.Contracts;

namespace Game.Networking.Server.Validation
{
    /// <summary>
    /// Giao diện bộ kiểm tra tính hợp lệ của Action gửi từ Client.
    /// </summary>
    public interface IActionValidator
    {
        ValidationResult ValidateAction(
            IGameAction action,
            IPlayerSessionQuery player,
            ITargetQuery targetQuery,
            float currentServerTime);
    }
}
