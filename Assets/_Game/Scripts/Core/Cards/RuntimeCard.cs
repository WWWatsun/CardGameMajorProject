using System;
using UnityEngine;

namespace Game.Core.Cards
{
    /// <summary>
    /// Đại diện cho một phiên bản thực thi (instance) của thẻ bài trên Hand hoặc Deck của người chơi.
    /// Kiến trúc Cooldown-Only: Thẻ bài không tốn năng lượng (Energy Cost = 0).
    /// Chi phí duy nhất để sử dụng là chờ hết thời gian hồi ban đầu (Initial Cooldown).
    /// Khi thi triển xong, thẻ không có thời gian hồi chiêu để dùng lại (No reuse cooldown).
    /// </summary>
    [Serializable]
    public class RuntimeCard
    {
        [SerializeField] private string runtimeInstanceId;
        [SerializeField] private CardDataSO cardData;
        [SerializeField] private float currentInitialCooldown;
        [SerializeField] private float dynamicCooldownModifier;
        [SerializeField] private int upgradeLevel;

        public string RuntimeInstanceId => runtimeInstanceId;
        public CardDataSO Data => cardData;
        public float CurrentInitialCooldown => currentInitialCooldown;
        public float DynamicCooldownModifier => dynamicCooldownModifier;
        public int UpgradeLevel => upgradeLevel;

        /// <summary>
        /// Tổng thời gian hồi ban đầu sau khi tính toán các hiệu ứng bổ trợ/giảm thời gian chờ.
        /// </summary>
        public float TotalInitialCooldown => cardData != null ? Mathf.Max(0f, cardData.InitialCooldown + dynamicCooldownModifier) : 0f;

        /// <summary>
        /// Tiến độ hoàn thành thời gian hồi ban đầu [0..1] (1 = đã sẵn sàng, 0 = vừa rút vào tay). Rất thuận tiện cho UI ProgressBar/FillAmount.
        /// </summary>
        public float CooldownProgress => TotalInitialCooldown > 0f ? Mathf.Clamp01(1f - (currentInitialCooldown / TotalInitialCooldown)) : 1f;

        /// <summary>
        /// Tỷ lệ thời gian chờ còn lại [0..1] (1 = đang chờ tối đa, 0 = đã sẵn sàng).
        /// </summary>
        public float CooldownRemainingNormalized => TotalInitialCooldown > 0f ? Mathf.Clamp01(currentInitialCooldown / TotalInitialCooldown) : 0f;

        /// <summary>
        /// Thẻ còn đang trong trạng thái chờ thời gian hồi ban đầu.
        /// </summary>
        public bool IsOnInitialCooldown => currentInitialCooldown > 0f;

        /// <summary>
        /// Thẻ đã sẵn sàng để thi triển (thời gian hồi ban đầu đã kết thúc).
        /// </summary>
        public bool IsReady => currentInitialCooldown <= 0f;

        // Backward-compatibility properties
        public float CurrentDrawCooldown => currentInitialCooldown;
        public bool IsLockedByDrawCooldown => currentInitialCooldown > 0f;
        public bool IsOnCooldown => false; // Thẻ không có hồi chiêu để dùng lại

        public RuntimeCard(CardDataSO data)
        {
            runtimeInstanceId = Guid.NewGuid().ToString("N");
            cardData = data;
            dynamicCooldownModifier = 0f;
            upgradeLevel = 0;
            currentInitialCooldown = data != null ? data.InitialCooldown : 0f;
        }

        public RuntimeCard(CardDataSO data, string instanceId, float initialCooldown)
        {
            runtimeInstanceId = !string.IsNullOrEmpty(instanceId) ? instanceId : Guid.NewGuid().ToString("N");
            cardData = data;
            dynamicCooldownModifier = 0f;
            upgradeLevel = 0;
            currentInitialCooldown = Mathf.Max(0f, initialCooldown);
        }

        /// <summary>
        /// Gán trực tiếp RuntimeInstanceId phục vụ đồng bộ Authoritative giữa Server và Client.
        /// </summary>
        public void SetRuntimeInstanceId(string instanceId)
        {
            if (!string.IsNullOrEmpty(instanceId))
            {
                runtimeInstanceId = instanceId;
            }
        }

        /// <summary>
        /// Cập nhật thời gian hồi ban đầu theo deltaTime.
        /// </summary>
        public void UpdateCooldown(float deltaTime)
        {
            if (currentInitialCooldown > 0f)
            {
                currentInitialCooldown = Mathf.Max(0f, currentInitialCooldown - deltaTime);
            }
        }

        /// <summary>
        /// Kiểm tra bài có đủ điều kiện để đánh không (chi phí duy nhất là chờ hết Initial Cooldown).
        /// </summary>
        public bool CanPlay()
        {
            return IsReady;
        }

        /// <summary>
        /// Quá tải CanPlay để tương thích ngược với các lời gọi truyền năng lượng.
        /// </summary>
        public bool CanPlay(int availableEnergy)
        {
            return IsReady;
        }

        /// <summary>
        /// Đánh dấu thẻ đã được thi triển. Thẻ KHÔNG có thời gian hồi chiêu để dùng lại.
        /// </summary>
        public void TriggerCast()
        {
            // Cards do not have a reuse cooldown.
            // Action is consumed / played immediately.
        }

        /// <summary>
        /// Khởi động lại Initial Cooldown khi thẻ được rút mới từ Deck lên Hand.
        /// </summary>
        public void ResetInitialCooldown()
        {
            currentInitialCooldown = TotalInitialCooldown;
        }

        /// <summary>
        /// Tương thích ngược: Gọi ResetInitialCooldown.
        /// </summary>
        public void ResetDrawCooldown()
        {
            ResetInitialCooldown();
        }

        /// <summary>
        /// Lập tức hoàn tất thời gian chờ ban đầu (cho các hiệu ứng tức thời).
        /// </summary>
        public void CompleteInitialCooldown()
        {
            currentInitialCooldown = 0f;
        }

        /// <summary>
        /// Gán trực tiếp thời gian hồi ban đầu còn lại (phục vụ đồng bộ mạng chính xác giữa Client và Server).
        /// </summary>
        public void SetInitialCooldownDirectly(float remainingCooldown)
        {
            currentInitialCooldown = Mathf.Max(0f, remainingCooldown);
        }

        /// <summary>
        /// Điều chỉnh thời gian hồi ban đầu (ví dụ: buff giảm 0.5s thời gian chờ ban đầu).
        /// </summary>
        public void ModifyCooldown(float delta)
        {
            dynamicCooldownModifier += delta;
            if (currentInitialCooldown > TotalInitialCooldown)
            {
                currentInitialCooldown = TotalInitialCooldown;
            }
        }

        public void ResetCooldownModifier()
        {
            dynamicCooldownModifier = 0f;
        }
    }
}
