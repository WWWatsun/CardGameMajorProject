using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;
using Game.Gameplay.Combat.Entities;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "ApplyBreak", story: "Apply break on [Agent]", category: "Action", id: "90e314d261072c4b26d40e15bba60aed")]
public partial class ApplyBreakAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    private float breakDuration = 4f;
    private float counter = 0f;
    BossCombatEntity boss;
    float breakbar;

    protected override Status OnStart()
    {
        boss = Agent.Value.GetComponent<BossCombatEntity>();
        breakDuration = boss.BreakDuration;
        counter = 0f;
        boss.ApplyBreakFromBT();
        Debug.Log("[BTApplyBreak] Boss has entered the break phase");
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        counter += Time.deltaTime;
        if (counter >= breakDuration)
        {
            return Status.Success;
        }
        return Status.Running;
    }

    protected override void OnEnd()
    {
        Debug.Log($"[ApplyBreak] Pause {counter} from Apply");
        boss.RemoveBreakFromBT();
    }
}


