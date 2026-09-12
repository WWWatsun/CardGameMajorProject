using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;
using Game.Gameplay.Combat.Entities;
using Game.Core.Combat;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "AttackTarget", story: "[Agent] deals [attack_damage] to [Target]", category: "Action", id: "705efc658b62c855d1e0c154834f417b")]
public partial class AttackTargetAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<int> Attack_damage;
    [SerializeReference] public BlackboardVariable<GameObject> Target;
    protected override Status OnStart()
    {
        BossCombatEntity boss = Agent.Value.GetComponent<BossCombatEntity>();
        PlayerCombatEntity player = Target.Value.GetComponent<PlayerCombatEntity>();

        if (boss != null && player != null)
        {
            Debug.Log("Boss Attack");
            boss.PerformAttackFromBT(player); //Should add a player param later
        }
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        return Status.Success;
    }

    protected override void OnEnd()
    {
    }
}

