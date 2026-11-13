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
                int playerHp = player.MaxHp;
                int healAmount = (int)(playerHp * restRate);
                player.RestoreHealth(healAmount);
                Debug.Log($"[RestingNode] Heal player {player.name} {healAmount} HP");
            }

            // Đồng bộ Authoritative Session trên Host
            var netManager = Game.Networking.Connection.NetworkConnectionManager.Instance;
            if (netManager != null && netManager.IsHost && netManager.HostSession != null)
            {
                foreach (var pState in netManager.HostSession.Players.Values)
                {
                    int healAmount = (int)(pState.MaxHp * restRate);
                    pState.CurrentHp = Mathf.Min(pState.MaxHp, pState.CurrentHp + healAmount);
                }
                var snap = netManager.HostSession.GenerateSnapshot();
                Game.Networking.Connection.NetworkCombatBridge.Instance?.ApplySnapshot(snap);
                Game.Networking.Connection.NetworkActionDispatcher.Instance?.HandleServerSnapshotGenerated(snap);
            }
        }
    }
}
