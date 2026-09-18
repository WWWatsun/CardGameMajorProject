using System;

namespace Game.Networking.Shared.Contracts
{
    /// <summary>
    /// Giao diện nền tảng cho mọi hành động (Action Contract) được gửi từ Client lên Server.
    /// Thiết kế bất biến (immutable), phi trạng thái (stateless) và zero-allocation-ready.
    /// </summary>
    public interface IGameAction
    {
        /// <summary>
        /// ID duy nhất của hành động. Dùng để chống Replay Attack và chống xử lý trùng lặp (Idempotency).
        /// </summary>
        Guid ActionId { get; }

        /// <summary>
        /// Số thứ tự Tick của client tại thời điểm phát lệnh. Dùng để đồng bộ và tính toán độ trễ (latency compensation).
        /// </summary>
        ulong ClientTick { get; }

        /// <summary>
        /// ID kết nối mạng (Connection / ClientId).
        /// Trường này sẽ được Server/Host ghi đè bằng ID của kênh kết nối thực tế để chống giả mạo danh tính (Client Impersonation).
        /// </summary>
        ulong SenderClientId { get; set; }

        /// <summary>
        /// Loại hành vi của action.
        /// </summary>
        GameActionType ActionType { get; }
    }
}
