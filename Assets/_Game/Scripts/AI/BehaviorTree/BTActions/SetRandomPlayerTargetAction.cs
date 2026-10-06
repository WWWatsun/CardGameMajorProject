using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;
using Game.Gameplay.Combat.Entities;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "SetRandomPlayerTarget", story: "Set [Target] randomly with PlayerCombatEntity", category: "Action", id: "b41f8814226ab205541f7ddcdee12644")]
public partial class SetRandomPlayerTargetAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Target;

    protected override Status OnStart()
    {
        PlayerCombatEntity[] players = UnityEngine.Object.FindObjectsByType<PlayerCombatEntity>(FindObjectsSortMode.None);
        if (players != null && players.Length > 0)
        {
            int randomIndex = UnityEngine.Random.Range(0, players.Length);
            if (players[randomIndex] is PlayerCombatEntity)
            {
                Target.Value = players[randomIndex].gameObject;
                return Status.Success;
            }
        }
        Target.Value = null;
        return Status.Failure;
    }

    protected override Status OnUpdate()
    {
        return Status.Success;
    }

    protected override void OnEnd()
    {
    }
}

