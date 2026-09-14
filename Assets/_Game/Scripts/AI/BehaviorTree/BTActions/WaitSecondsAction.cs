using System;
using Unity.Behavior;
using UnityEngine;
using Action = Unity.Behavior.Action;
using Unity.Properties;

[Serializable, GeneratePropertyBag]
[NodeDescription(name: "WaitSeconds", story: "Wait for [x] seconds", category: "Action", id: "a7ea94d2589d1ac38d7727ec5cb48b5f")]
public partial class WaitSecondsAction : Action
{
    [SerializeReference] public BlackboardVariable<float> X;
    float m_timer = 0f;

    protected override Status OnStart()
    {
        m_timer = 0f;
        Debug.Log("[Counter:] start");
        return Status.Running;
    }

    protected override Status OnUpdate()
    {
        m_timer += Time.deltaTime;
        if (m_timer >= X.Value) return Status.Success;
        return Status.Running;
    }

    protected override void OnEnd()
    {
    }
}

