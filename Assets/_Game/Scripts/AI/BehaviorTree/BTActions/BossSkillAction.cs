using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;
using Game.Gameplay.Combat.Entities;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "BossSkill", story: "[Agent] cast Skill [X] on [Target]", category: "Action", id: "b7b250ea2d8fa61aa04de1f5998778a3")]
public partial class BossSkillAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<int> X;
    [SerializeReference] public BlackboardVariable<GameObject> Target;
    protected override Status OnStart()
    {
        BossCombatEntity boss = Agent.Value.GetComponent<BossCombatEntity>();
        PlayerCombatEntity target = Target.Value.GetComponent<PlayerCombatEntity>();
        boss.UseSpecialFromBT(X.Value, target);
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

