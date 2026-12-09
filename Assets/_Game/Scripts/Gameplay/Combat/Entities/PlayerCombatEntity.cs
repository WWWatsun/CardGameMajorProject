using UnityEngine;
using Game.Core.Cards;
using Game.Core.Interfaces;

namespace Game.Gameplay.Combat.Entities
{
    /// <summary>
    /// Player combat entity in World Space. Represents the player square in combat.
    /// </summary>
    public class PlayerCombatEntity : CombatEntityBase
    {
        [Header("Player References")]
        [SerializeField] private PlayerDeckController deckController;

        [Header("Shield & Defensive Stats")]
        [SerializeField] private int shield = 0;

        public PlayerDeckController DeckController => deckController;
        public int Shield => shield;
        public override int CurrentShield => FetchShieldFromCombatEntity();

        protected override void Awake()
        {
            entityId = "player_hero";
            entityName = Game.Core.Settings.GameSettingsManager.GetPlayerName();
            factionId = 0; // Ally/Player Team

            base.Awake();

            FetchShieldFromCombatEntity();
            OnShieldChanged += HandleShieldChanged;
        }

        protected override void Start()
        {
            base.Start();

            if (GetComponent<Game.Gameplay.Combat.Visuals.RemotePlayerCombatVisual>() != null)
            {
                deckController = null;
                return;
            }

            if (deckController == null)
            {
                deckController = FindFirstObjectByType<PlayerDeckController>();
            }

            if (deckController != null)
            {
                deckController.SetCombatEntity(this);
            }

            if (GetComponent<Game.Gameplay.Combat.Visuals.RemotePlayerCombatVisual>() == null &&
                Game.Core.Deck.SelectedDeckHolder.SelectedLeader != null)
            {
                ApplyLeaderVisuals(Game.Core.Deck.SelectedDeckHolder.SelectedLeader);
            }
        }

        protected virtual void OnDestroy()
        {
            OnShieldChanged -= HandleShieldChanged;
        }

        private void HandleShieldChanged(int newShield)
        {
            shield = newShield;
        }

        private void Update()
        {
            FetchShieldFromCombatEntity();
        }

        /// <summary>
        /// Fetches and updates the shield field directly from CombatEntityBase's ActiveStatuses readonly dictionary.
        /// </summary>
        public int FetchShieldFromCombatEntity()
        {
            if (ActiveStatuses != null && ActiveStatuses.TryGetValue(StatusEffectType.Shield, out float val))
            {
                shield = Mathf.Max(0, Mathf.RoundToInt(val));
            }
            else
            {
                shield = 0;
            }

            return shield;
        }

        public override void TakeDamage(Game.Core.Combat.DamageInfo damageInfo)
        {
            base.TakeDamage(damageInfo);

            var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (manager != null && manager.IsHost && manager.HostSession != null)
            {
                var playerSession = manager.HostSession.FindPlayerByEntityId(entityId);
                if (playerSession != null)
                {
                    playerSession.CurrentHp = currentHp;
                    playerSession.CurrentShield = CurrentShield;
                }
            }
        }

        public override void ApplyStatus(StatusEffectSO statusEffect, float duration, float flatValue)
        {
            base.ApplyStatus(statusEffect, duration, flatValue);
            FetchShieldFromCombatEntity();
        }

        public override void RemoveStatus(StatusEffectType statusType)
        {
            base.RemoveStatus(statusType);
            FetchShieldFromCombatEntity();
        }

        public override void SetShieldDirectly(int newShield)
        {
            base.SetShieldDirectly(newShield);
            FetchShieldFromCombatEntity();
        }

        public void ApplyLeaderVisuals(LeaderCardSO leader)
        {
            if (leader == null || leader.AnimatorController == null) return;
            var anim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
            if (anim != null)
            {
                anim.SetAnimatorController(leader.AnimatorController);
            }
        }

        public void SetAnimatorController(RuntimeAnimatorController controller)
        {
            if (controller == null) return;
            var anim = GetComponentInChildren<Game.Presentation.Visuals.EntityVisualAnimator>();
            if (anim != null)
            {
                anim.SetAnimatorController(controller);
            }
        }

        protected override void Die()
        {
            base.Die();
            Debug.Log("<color=red>[PlayerCombatEntity] Player was defeated! Game Over.</color>");
        }
    }
}
