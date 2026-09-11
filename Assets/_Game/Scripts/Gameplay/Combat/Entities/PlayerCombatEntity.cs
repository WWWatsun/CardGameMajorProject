using UnityEngine;

namespace Game.Gameplay.Combat.Entities
{
    /// <summary>
    /// Player combat entity in World Space. Represents the player square in combat.
    /// </summary>
    public class PlayerCombatEntity : CombatEntityBase
    {
        [Header("Player References")]
        [SerializeField] private PlayerDeckController deckController;

        public PlayerDeckController DeckController => deckController;

        protected override void Awake()
        {
            entityId = "player_hero";
            entityName = "Player";
            factionId = 0; // Ally/Player Team

            base.Awake();

            if (deckController == null)
            {
                deckController = FindFirstObjectByType<PlayerDeckController>();
            }

            if (deckController != null)
            {
                deckController.SetCombatEntity(this);
            }
        }

        protected override void Die()
        {
            base.Die();
            Debug.Log("<color=red>[PlayerCombatEntity] Player was defeated! Game Over.</color>");
        }
    }
}
