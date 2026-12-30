using System;
using UnityEngine;
using Game.Core.Cards;
using Game.Core.Combat;
using Game.Core.Interfaces;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.UI;
using Game.Presentation.Visuals;

namespace Game.Gameplay.Combat.Visuals
{
    /// <summary>
    /// Đại diện hiển thị trực quan cho người chơi từ xa (Remote Client) trong Scene chiến đấu (BossWithBT_Viet).
    /// Quản lý SpriteRenderer, PlayerCombatEntity, EntityVisualAnimator và EntityWorldHealthBarUI độc lập cho từng đồng đội.
    /// Cho phép các người chơi nhìn thấy nhau đứng trong trận và thấy nhau tung chiêu / nhận sát thương theo thời gian thực.
    /// </summary>
    public class RemotePlayerCombatVisual : MonoBehaviour
    {
        [Header("Identity & Slot")]
        [SerializeField] private ulong clientId;
        [SerializeField] private int slotIndex;
        [SerializeField] private string playerName;

        [Header("Components")]
        [SerializeField] private PlayerCombatEntity combatEntity;
        [SerializeField] private EntityVisualAnimator visualAnimator;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private EntityWorldHealthBarUI healthBarUI;
        private RuntimeAnimatorController _appliedAnimatorController;

        public ulong ClientId => clientId;
        public int SlotIndex => slotIndex;
        public string PlayerName => playerName;
        public PlayerCombatEntity CombatEntity => combatEntity;
        public EntityVisualAnimator VisualAnimator => visualAnimator;
        public SpriteRenderer Renderer => spriteRenderer;
        public EntityWorldHealthBarUI HealthBarUI => healthBarUI;

        public void Initialize(ulong id, int slot, Color playerColor, string displayName)
        {
            clientId = id;
            slotIndex = slot;
            playerName = string.IsNullOrEmpty(displayName) ? $"Player {slot + 1}" : displayName;
            _appliedAnimatorController = null;

            gameObject.name = $"Remote_Player_{clientId}";

            // Lấy hoặc tự động gán các components
            if (combatEntity == null) combatEntity = GetComponent<PlayerCombatEntity>();
            if (visualAnimator == null) visualAnimator = GetComponentInChildren<EntityVisualAnimator>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (healthBarUI == null) healthBarUI = GetComponentInChildren<EntityWorldHealthBarUI>();

            // Cấu hình CombatEntity cho Remote Player
            if (combatEntity != null)
            {
                combatEntity.SetEntityInfo($"player_{clientId}", playerName);
            }

            // Keep sprite color white so character sprites preserve their original artwork colors
            if (visualAnimator != null)
            {
                visualAnimator.SetBaseColor(Color.white);
            }
            else if (spriteRenderer != null)
            {
                spriteRenderer.color = Color.white;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = 1;
            }

            // Cấu hình thanh máu trên đầu
            if (healthBarUI != null)
            {
                if (combatEntity != null)
                {
                    healthBarUI.BindCombatEntity(combatEntity);
                }
                healthBarUI.SetEntityName(playerName);
            }
        }

        public void SyncName(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName)) return;
            string trimmed = displayName.Trim();
            if (string.Equals(playerName, trimmed, StringComparison.Ordinal)) return;

            playerName = trimmed;
            if (combatEntity != null)
            {
                combatEntity.SetEntityInfo($"player_{clientId}", playerName);
            }
            if (healthBarUI != null)
            {
                healthBarUI.SetEntityName(playerName);
            }
        }

        public void SetAnimatorController(RuntimeAnimatorController controller)
        {
            if (controller == null) return;
            if (_appliedAnimatorController == controller) return;
            if (visualAnimator == null) visualAnimator = GetComponentInChildren<EntityVisualAnimator>();
            if (visualAnimator != null)
            {
                _appliedAnimatorController = controller;
                visualAnimator.SetAnimatorController(controller);
            }
        }

        /// <summary>
        /// Kích hoạt hoạt ảnh tung chiêu khi đồng đội chơi một lá bài lên Boss hoặc mục tiêu.
        /// </summary>
        public void TriggerCardCast(RuntimeCard card, ICombatEntity target)
        {
            if (visualAnimator != null)
            {
                visualAnimator.PlayCardCastAnimation(card, target);
            }
        }

        /// <summary>
        /// Kích hoạt hoạt ảnh tung chiêu từ CardDataSO (phục vụ đồng bộ Defend / Attack combo cho Remote Player).
        /// </summary>
        public void TriggerCardCast(CardDataSO cardData, ICombatEntity target)
        {
            if (visualAnimator != null)
            {
                visualAnimator.PlayCardCastAnimation(cardData, target);
            }
        }

        /// <summary>
        /// Cập nhật máu của Remote Player từ Server Snapshot.
        /// </summary>
        public void SyncHealth(int currentHp, int maxHp)
        {
            if (combatEntity != null)
            {
                combatEntity.SetHealthDirectly(currentHp, forceNotify: true);
            }
        }

        /// <summary>
        /// Cập nhật khiên của Remote Player từ Server Snapshot.
        /// </summary>
        public void SyncShield(int currentShield, int maxHp = 0)
        {
            if (combatEntity != null)
            {
                if (combatEntity.CurrentShield != currentShield)
                {
                    combatEntity.SetShieldDirectly(currentShield);
                }
            }
            else if (healthBarUI != null)
            {
                healthBarUI.UpdateShield(currentShield, maxHp > 0 ? maxHp : 100, immediate: false);
            }
        }
    }
}
