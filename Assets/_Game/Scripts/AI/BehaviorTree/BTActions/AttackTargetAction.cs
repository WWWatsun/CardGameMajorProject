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
        if (Agent == null || Agent.Value == null || Target == null || Target.Value == null)
        {
            return Status.Failure;
        }

        CombatEntityBase source = Agent.Value.GetComponent<CombatEntityBase>();
        CombatEntityBase target = Target.Value.GetComponent<CombatEntityBase>();

        if (source != null && target != null && target.IsAlive)
        {
            int damage = Attack_damage != null && Attack_damage.Value > 0 ? Attack_damage.Value : 15;

            // Nếu Agent là Boss tấn công Player
            if (source is BossCombatEntity boss && target is PlayerCombatEntity player)
            {
                boss.PerformAttackFromBT(player);
            }
            else
            {
                // Nếu Agent là Player tấn công Boss (hoặc bất kỳ entity nào tấn công đối thủ)
                DamageInfo dmg = new DamageInfo(source, damage);
                target.TakeDamage(dmg);
                Debug.Log($"<color=green>[AttackTargetAction] {source.EntityName} attacked {target.EntityName} for {damage} damage!</color>");
            }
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

