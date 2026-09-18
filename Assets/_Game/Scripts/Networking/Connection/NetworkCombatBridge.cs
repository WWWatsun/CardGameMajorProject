using System;
using UnityEngine;
using Game.Core.Combat;
using Game.Gameplay.Combat;
using Game.Gameplay.Combat.Entities;
using Game.Presentation.UI;
using Game.Networking.Server.Session;
using Game.Networking.Server.Validation;
using Game.Networking.Shared.Contracts;
using Game.Networking.Shared.DTOs;

namespace Game.Networking.Connection
{
    /// <summary>
    /// Cầu nối (Bridge) giữa Network Session với Scene GameObject (PlayerCombatEntity, BossCombatEntity, PlayerDeckController, UI).
    /// Tiếp nhận GameSnapshot từ Host-Server và đồng bộ trực tiếp lên GameObjects trong scene.
    /// </summary>
    public class NetworkCombatBridge : MonoBehaviour
    {
        public static NetworkCombatBridge Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private PlayerCombatEntity localPlayerEntity;
        [SerializeField] private BossCombatEntity bossEntity;
        [SerializeField] private BossWorldUIController bossUIController;
        [SerializeField] private PlayerDeckController deckController;
        [SerializeField] private InvalidTargetBannerUI invalidBanner;

        [Header("Local Client Configuration")]
        [SerializeField] private ulong localClientId = 0;

        public ulong LocalClientId => localClientId;
        public bool HasSnapshot { get; private set; }
        public GameSnapshotDto LatestSnapshot { get; private set; }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            FindSceneReferencesIfMissing();
            HookSceneEvents();
        }

        private void OnDestroy()
        {
            UnhookSceneEvents();
        }

        public void FindSceneReferencesIfMissing()
        {
            if (localPlayerEntity == null)
            {
                localPlayerEntity = FindFirstObjectByType<PlayerCombatEntity>();
            }
            if (bossEntity == null)
            {
                bossEntity = FindFirstObjectByType<BossCombatEntity>();
            }
            if (deckController == null)
            {
                deckController = FindFirstObjectByType<PlayerDeckController>();
            }
            if (invalidBanner == null)
            {
                invalidBanner = FindFirstObjectByType<InvalidTargetBannerUI>();
            }
            if (bossUIController == null)
            {
                bossUIController = FindFirstObjectByType<BossWorldUIController>();
            }
        }

        private void HookSceneEvents()
        {
            if (localPlayerEntity != null)
            {
                localPlayerEntity.OnHealthChanged += HandlePlayerHealthChanged;
            }
        }

        private void UnhookSceneEvents()
        {
            if (localPlayerEntity != null)
            {
                localPlayerEntity.OnHealthChanged -= HandlePlayerHealthChanged;
            }
        }

        private void HandlePlayerHealthChanged(int currentHp, int maxHp)
        {
            var manager = NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var p = manager.HostSession.GetPlayer(localClientId);
                if (p != null)
                {
                    p.CurrentHp = currentHp;
                    p.MaxHp = maxHp;
                }
            }
        }

        public void SetLocalClientId(ulong clientId)
        {
            localClientId = clientId;
        }

        public void SetLocalPlayer(PlayerCombatEntity player) => localPlayerEntity = player;
        public void SetBoss(BossCombatEntity boss) => bossEntity = boss;
        public void SetDeckController(PlayerDeckController controller) => deckController = controller;

        /// <summary>
        /// Gửi yêu cầu chơi một thẻ bài từ Client lên Host-Server thông qua NetworkActionDispatcher hoặc HostSession.
        /// </summary>
        public bool SubmitPlayCard(string cardInstanceId, string targetEntityId = null, Vector3 targetPos = default, string cardId = null, int handIndex = -1)
        {
            var action = new PlayCardAction(cardInstanceId, targetEntityId, targetPos, 0, cardId, handIndex);
            var manager = NetworkConnectionManager.Instance != null ? NetworkConnectionManager.Instance : FindFirstObjectByType<NetworkConnectionManager>();

            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                // Host xử lý trực tiếp Authoritative trên session
                bool ok = manager.HostSession.ProcessAction(action, localClientId, out var valResult);
                if (!ok)
                {
                    NotifyActionRejected(valResult.Reason);
                }
                return ok;
            }
            else if (NetworkActionDispatcher.Instance != null)
            {
                // Remote Client gửi ServerRpc lên Host
                NetworkActionDispatcher.Instance.SendPlayCardAction(action);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Hiển thị thông báo khi hành động bị Server từ chối.
        /// </summary>
        public void NotifyActionRejected(string reason)
        {
            Debug.LogWarning($"[NetworkCombatBridge] Action Rejected by Server: {reason}");
            if (invalidBanner != null)
            {
                invalidBanner.Show(reason);
            }
            else if (InvalidTargetBannerUI.Instance != null)
            {
                InvalidTargetBannerUI.Instance.Show(reason);
            }
        }

        /// <summary>
        /// Khôi phục trạng thái visual và dọn dẹp bộ nhớ đệm khi ngắt kết nối mạng.
        /// </summary>
        public void ResetCombatSceneState()
        {
            HasSnapshot = false;
            LatestSnapshot = default;
            if (invalidBanner != null) invalidBanner.gameObject.SetActive(false);
            Debug.Log("[NetworkCombatBridge] Combat scene state reset due to network disconnect.");
        }

        /// <summary>
        /// Tiếp nhận GameSnapshotDto từ Server và cập nhật các GameObject trên Scene.
        /// Server là Nguồn Chân Lý Duy Nhất (Single Source of Truth).
        /// </summary>
        public void ApplySnapshot(GameSnapshotDto snapshot)
        {
            HasSnapshot = true;
            LatestSnapshot = snapshot;
            ValidateAndReconcileState(snapshot);
        }

        /// <summary>
        /// Xác thực toàn bộ dữ liệu trạng thái trận đấu với Server Snapshot (Server Authority).
        /// Server luôn là Single Source of Truth. Client tự động reconcile theo Server.
        /// </summary>
        public void ValidateAndReconcileState(GameSnapshotDto snapshot)
        {
            FindSceneReferencesIfMissing();

            var manager = NetworkConnectionManager.Instance != null ? NetworkConnectionManager.Instance : FindFirstObjectByType<NetworkConnectionManager>();
            bool isHost = manager != null && manager.IsHost;

            // 1. Xác thực và điều hòa trạng thái Boss
            ValidateAndReconcileBoss(snapshot.Boss, isHost);

            // 2. Xác thực và điều hòa trạng thái Player và Hand
            ValidateAndReconcilePlayers(snapshot.Players, isHost);

            // 3. Xử lý các sự kiện chiến đấu
            if (snapshot.Events != null)
            {
                for (int i = 0; i < snapshot.Events.Length; i++)
                {
                    ProcessCombatEvent(snapshot.Events[i]);
                }
            }
        }

        private void ValidateAndReconcileBoss(BossNetworkDto bossDto, bool isHost)
        {
            if (bossDto.MaxHp <= 0 && string.IsNullOrEmpty(bossDto.EntityId)) return;

            if (bossEntity == null)
            {
                bossEntity = FindFirstObjectByType<BossCombatEntity>();
            }

            if (bossEntity != null)
            {
                // Đảm bảo GameObject của Boss luôn Active
                if (!bossEntity.gameObject.activeSelf)
                {
                    bossEntity.gameObject.SetActive(true);
                }

                // Nếu Server xác nhận Boss còn sống (CurrentHp > 0) nhưng cục bộ đang bị chết / ẩn visual
                if (bossDto.CurrentHp > 0 && !bossEntity.IsAlive)
                {
                    bossEntity.Revive(bossDto.CurrentHp);
                }

                // Luôn khôi phục visual scale nếu bị lệch
                var anim = bossEntity.GetComponent<Game.Presentation.Visuals.EntityVisualAnimator>();
                if (anim != null && (bossEntity.transform.localScale == Vector3.zero || bossEntity.transform.localScale.x > 5f))
                {
                    anim.ResetVisualState();
                }

                // Đồng bộ trực tiếp HP và Break Gauge
                bossEntity.SetHealthDirectly(bossDto.CurrentHp, forceNotify: true);
                bossEntity.SetBreakGaugeDirectly(bossDto.CurrentBreakGauge, bossDto.IsBroken);

                if (!isHost)
                {
                    bossEntity.UpdateAttackUIFromBT(bossDto.AttackTimerRemaining, bossDto.AttackInterval);
                }

                // Đồng bộ UI Overhead
                if (bossUIController == null)
                {
                    bossUIController = FindFirstObjectByType<BossWorldUIController>();
                }
                if (bossUIController != null)
                {
                    bossUIController.ForceRefreshUI(
                        bossDto.CurrentHp,
                        bossDto.MaxHp,
                        bossDto.CurrentBreakGauge,
                        bossDto.MaxBreakGauge,
                        bossDto.AttackTimerRemaining,
                        bossDto.AttackInterval
                    );
                }
            }
        }

        private void ValidateAndReconcilePlayers(PlayerNetworkDto[] players, bool isHost)
        {
            if (players == null || localPlayerEntity == null) return;

            for (int i = 0; i < players.Length; i++)
            {
                var playerDto = players[i];
                if (playerDto.ClientId == localClientId)
                {
                    // Đảm bảo Player GameObject luôn Active
                    if (!localPlayerEntity.gameObject.activeSelf)
                    {
                        localPlayerEntity.gameObject.SetActive(true);
                    }

                    // Nếu Server báo Player còn sống nhưng cục bộ bị chết
                    if (playerDto.CurrentHp > 0 && !localPlayerEntity.IsAlive)
                    {
                        localPlayerEntity.Revive(playerDto.CurrentHp);
                    }

                    // Khôi phục scale Player nếu bị co về zero
                    var anim = localPlayerEntity.GetComponent<Game.Presentation.Visuals.EntityVisualAnimator>();
                    if (anim != null && localPlayerEntity.transform.localScale == Vector3.zero)
                    {
                        anim.ResetVisualState();
                    }

                    // Trên Client: Đồng bộ HP theo Server
                    if (!isHost && playerDto.CurrentHp != localPlayerEntity.CurrentHp)
                    {
                        localPlayerEntity.SetHealthDirectly(playerDto.CurrentHp, forceNotify: true);
                    }

                    // Xác thực và điều hòa Cooldowns & Cards trong tay
                    ValidateAndReconcileHand(playerDto);
                }
            }
        }

        private void ValidateAndReconcileHand(PlayerNetworkDto playerDto)
        {
            if (deckController == null || deckController.DeckSystem == null || playerDto.HandCards == null) return;

            var localHand = deckController.DeckSystem.Hand;
            foreach (var netCard in playerDto.HandCards)
            {
                for (int h = 0; h < localHand.Count; h++)
                {
                    if (localHand[h] != null && localHand[h].RuntimeInstanceId == netCard.InstanceId)
                    {
                        // Nếu lệch quá 0.15s, đồng bộ lại về giờ Server chính xác
                        if (Mathf.Abs(localHand[h].CurrentInitialCooldown - netCard.CurrentInitialCooldown) > 0.15f)
                        {
                            localHand[h].SetInitialCooldownDirectly(netCard.CurrentInitialCooldown);
                        }
                        break;
                    }
                }
            }
        }

        private void ProcessCombatEvent(CombatEventDto evt)
        {
            switch (evt.EventType)
            {
                case CombatEventType.DamageDealt:
                    Debug.Log($"<color=#ff5555>[CombatEvent] {evt.SourceEntityId} dealt {evt.Value} dmg to {evt.TargetEntityId} ({evt.MetaData})</color>");
                    break;

                case CombatEventType.BossBreakTriggered:
                    Debug.Log($"<color=#ffff00><b>[CombatEvent] *** BOSS BREAK GAUGE SHATTERED! 1.5x DAMAGE ACTIVE! ***</b></color>");
                    break;

                case CombatEventType.BossBreakRecovered:
                    Debug.Log($"<color=#aaaaaa>[CombatEvent] Boss recovered from Break.</color>");
                    break;

                case CombatEventType.EntityDied:
                    Debug.Log($"<color=#ff0000><b>[CombatEvent] Entity {evt.TargetEntityId} has been slain!</b></color>");
                    break;
            }
        }
    }
}
