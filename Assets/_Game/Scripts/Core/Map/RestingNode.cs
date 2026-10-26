using Game.Gameplay.Combat.Entities;
using UnityEngine;

namespace Game.Core.Map
{
    /// <summary>
    /// Trigger when a MapNode Rest is clicked, or Secret roll into Rest
    /// Heals all the player 20% of their HP
    /// </summary>
    public class RestingNode : MonoBehaviour
    {
        float restRate = 0.2f;
        // Start is called once before the first execution of Update after the MonoBehaviour is created
        void Start()
        {

        }

        // Update is called once per frame
        void Update()
        {

        }

        private void OnEnable()
        {
            PlayerCombatEntity[] players = FindObjectsByType<PlayerCombatEntity>(FindObjectsSortMode.InstanceID);
            foreach(PlayerCombatEntity player in players)
            {
                int playerHp = player.CurrentHp;
                int healAmount = (int)(playerHp * restRate);
                player.RestoreHealth(healAmount);
                Debug.Log($"[RestingNode] Heal player {player.name} {healAmount} HP");
            }
        }
    }
}
