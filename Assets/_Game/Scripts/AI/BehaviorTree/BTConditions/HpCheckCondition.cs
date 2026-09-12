using Game.Gameplay.Combat.Entities;
using System;
using Unity.Behavior;
using UnityEngine;

[Serializable, Unity.Properties.GeneratePropertyBag]
[Condition(name: "HPCheck", story: "[Agent] Hp to 0", category: "Conditions", id: "e1e3d64c185e28c9f1ca2acb96b6aab9")]
public partial class HpCheckCondition : Condition
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;

    public override bool IsTrue()
    {
        BossCombatEntity boss = Agent.Value.GetComponent<BossCombatEntity>();
        return boss.CurrentHp <= 0;
    }

    public override void OnStart()
    {
    }

    public override void OnEnd()
    {
    }
}
