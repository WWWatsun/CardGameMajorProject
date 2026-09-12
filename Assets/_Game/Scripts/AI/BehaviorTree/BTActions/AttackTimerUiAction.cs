using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;
using Game.Gameplay.Combat.Entities;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "AttackTimerUI", story: "Update [Agent] Attack cooldown bar", category: "Action", id: "2a4d1a77cdef754c4e569fe94551f33e")]
public partial class AttackTimerUiAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    float timer;
    float interval;
    BossCombatEntity boss;
    protected override Status OnStart()
    {
        boss = Agent.Value.GetComponent<BossCombatEntity>();
        interval = boss.AttackInterval;
        timer = interval;
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        timer -= Time.deltaTime;
        boss.UpdateAttackUIFromBT(timer, interval);
        if (timer<=0) return Status.Success;
        return Status.Running;
    }

    protected override void OnEnd()
    {
    }
}

