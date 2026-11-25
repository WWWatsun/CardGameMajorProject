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
        breakDuration = boss != null ? boss.BreakDuration : 4f;
        counter = 0f;
        if (boss != null)
        {
            boss.ApplyBreakFromBT();
        }

        var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
        if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
        {
            manager.HostSession.Boss.IsBroken = true;
            manager.HostSession.Boss.BreakStunRemaining = breakDuration;
            manager.HostSession.Boss.CurrentBreakGauge = 0f;
        }

        Debug.Log("[BTApplyBreak] Boss has entered the break phase");
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        counter += Time.deltaTime;
        float remaining = Mathf.Max(0f, breakDuration - counter);
        if (boss != null)
        {
            boss.UpdateBreakTimerFromBT(remaining);
        }

        if (counter >= breakDuration)
        {
            return Status.Success;
        }
        return Status.Running;
    }

    protected override void OnEnd()
    {
        Debug.Log($"[ApplyBreak] Pause {counter} from Apply");
        if (boss != null)
        {
            boss.RemoveBreakFromBT();
        }

        var manager = Game.Networking.Connection.NetworkConnectionManager.Instance;
        if (manager != null && manager.IsHost && manager.HostSession != null && manager.HostSession.Boss != null)
        {
            manager.HostSession.Boss.IsBroken = false;
            manager.HostSession.Boss.BreakStunRemaining = 0f;
            manager.HostSession.Boss.CurrentBreakGauge = manager.HostSession.Boss.MaxBreakGauge;
        }
    }
}


