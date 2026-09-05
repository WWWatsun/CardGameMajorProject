using System;
using UnityEngine;

namespace Game.Core.Cards
{
    /// <summary>
    /// Đại diện cho một phiên bản thực thi (instance) của thẻ bài trên Hand hoặc Deck của người chơi.
    /// Quản lý trạng thái thời gian thực: Draw Cooldown, Cooldown hồi chiêu, và biến thiên năng lượng.
    /// </summary>
    [Serializable]
    public class RuntimeCard
    {
        [SerializeField] private string runtimeInstanceId;
        [SerializeField] private CardDataSO cardData;
        [SerializeField] private float currentDrawCooldown;
        [SerializeField] private float currentCooldown;
        [SerializeField] private int dynamicCostModifier;
        [SerializeField] private int upgradeLevel;

        public string RuntimeInstanceId => runtimeInstanceId;
        public CardDataSO Data => cardData;
        public float CurrentDrawCooldown => currentDrawCooldown;
        public float CurrentCooldown => currentCooldown;
        public int DynamicCostModifier => dynamicCostModifier;
        public int UpgradeLevel => upgradeLevel;

        public int CurrentEnergyCost => cardData != null ? Mathf.Max(0, cardData.EnergyCost + dynamicCostModifier) : 0;
        public bool IsLockedByDrawCooldown => currentDrawCooldown > 0f;
        public bool IsOnCooldown => currentCooldown > 0f;
        public bool IsReady => !IsLockedByDrawCooldown && !IsOnCooldown;

        public RuntimeCard(CardDataSO data)
        {
            runtimeInstanceId = Guid.NewGuid().ToString("N");
            cardData = data;
            currentDrawCooldown = data != null ? data.InitialDrawCooldown : 0f;
            currentCooldown = 0f;
            dynamicCostModifier = 0;
            upgradeLevel = 0;
        }

        /// <summary>
        /// Cập nhật thời gian hồi chiêu theo deltaTime (chạy trên cả Client UI và Server Simulation).
        /// </summary>
        public void UpdateCooldown(float deltaTime)
        {
            if (currentDrawCooldown > 0f)
            {
                currentDrawCooldown = Mathf.Max(0f, currentDrawCooldown - deltaTime);
            }

            if (currentCooldown > 0f)
            {
                currentCooldown = Mathf.Max(0f, currentCooldown - deltaTime);
            }
        }

        /// <summary>
        /// Kiểm tra bài có đủ điều kiện để đánh không (sẵn sàng và đủ năng lượng).
        /// </summary>
        public bool CanPlay(int availableEnergy)
        {
            return IsReady && availableEnergy >= CurrentEnergyCost;
        }

        /// <summary>
        /// Kích hoạt hồi chiêu sau khi thẻ vừa được sử dụng xong.
        /// </summary>
        public void TriggerCast()
        {
            if (cardData != null)
            {
                currentCooldown = cardData.CardCooldown;
            }
        }

        /// <summary>
        /// Reset lại Draw Cooldown khi thẻ bài được rút mới từ Deck lên Hand.
        /// </summary>
        public void ResetDrawCooldown()
        {
            if (cardData != null)
            {
                currentDrawCooldown = cardData.InitialDrawCooldown;
            }
        }

        /// <summary>
        /// Điều chỉnh năng lượng tạm thời (ví dụ: buff giảm cost 1 năng lượng).
        /// </summary>
        public void ModifyCost(int delta)
        {
            dynamicCostModifier += delta;
        }

        public void ResetCostModifier()
        {
            dynamicCostModifier = 0;
        }
    }
}
