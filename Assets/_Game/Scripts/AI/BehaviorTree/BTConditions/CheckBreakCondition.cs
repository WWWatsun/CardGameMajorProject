using Game.Gameplay.Combat.Entities;
using System;
using Unity.Behavior;
using UnityEngine;

[Serializable, Unity.Properties.GeneratePropertyBag]
[Condition(name: "CheckBreak", story: "[Agent] break bar to 0", category: "Conditions", id: "1a6cbf0bf5b43b9389fa86bf610eb007")]
public partial class CheckBreakCondition : Condition
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;

    public override bool IsTrue()
    {
        BossCombatEntity boss = Agent.Value.GetComponent<BossCombatEntity>();
        Debug.Log($"Boss Condition: {boss.CurrentBreakGauge}");
        return boss.CurrentBreakGauge <= 0;
    }

    public override void OnStart()
    {
    }

    public override void OnEnd()
    {
    }
}
