# Behavior Tree 
Behavior Tree for the *CardGameProject* is inplemented with *Behavior package* from unity (**com.unity.behavior**)
The package contains the common features as:
* Built-in Actions, Conditions, and control flows (Sequences, Fallbacks, Parallels).
* Visual node flow editor for real-time tracking and debugging.
* Extensible framework for custom flows, actions, and conditions in C#.

For the project, *Behavior Tree* is used for the flow of boss fights. Including attacking cycle, special skills use, play stutter (break) animations and defeated animation.

# Implementation
Unity *Behavior package* provides an *Behavior Agent* to run the user's Behavior Tree. A *BT* supports a *BlackBoard* for storing values, different GameObjects or subtrees for code reuse. Values in *BlackBoard* can be retrived:

```cs
[SerializeReference] public BlackboardVariable<int> Attack_damage;
int attack_damage = Attack_damage.Value;
```

For every new block (*Action block* or *Condition block*), we can input *BlackBoard* values as part of the description:

```cs
[Serializable, GeneratePropertyBag]
[NodeDescription(name: "AttackTarget", story: "[Agent] deals [attack_damage] to [Target]", category: "Action", id: "")]
public partial class AttackTargetAction : Action
{
    [SerializeReference] public BlackboardVariable<GameObject> Agent;
    [SerializeReference] public BlackboardVariable<int> Attack_damage;
    [SerializeReference] public BlackboardVariable<GameObject> Target;
}
```

## Naming Convention
Most of the Nodes, BlackBoard variables will be automatically generated. However, to keep things consistent to read:
**Node classes**:
* Use CamelCase for each new node name. *Behavior package* will generate the word *Action* or *Condition* as the suffix

```cs
AttackTarget -> class AttackTargetAction 
CheckBreak -> class CheckBreakCondition
```

**BlackBoard variables**:
* For `gameObject`, use CamelCase
* For values (int, float, ...), use snake_case, the *Behavior package* will capitalize the first letter 

```cs
Agent -> [SerializeReference] public BlackboardVariable<GameObject> Agent;
attack_damage -> [SerializeReference] public BlackboardVariable<int> Attack_damage;
```

# Boss Behavior Tree
This is a standard boss behavior tree implemented in the game

![Boss Behavior Tree](BossBehaviorTree.svg)

Using the package of Unity Behavior (com.unity.behavior), the implementation in the game engine can be translate as follow:
![Unity Behavior Tree](UnityBehaviorTree.png)

## Passing Behavior Tree into Bosses
Boss prefab has been added a component 'BehaviorAgent', allowing to put an BehaviorGraph in its field via drag and drop. The BlackBoard values can be initialized with Start() method from BossCombatEntity. This structure allows BehaviorAgent to communicate with other components and fetch the neccessary field values for its BlackBoard

![Unity BehaviorAgent](BehaviorAgent.png)

```cs
//Setup for Behavior Tree
    Unity.Behavior.BehaviorGraphAgent behaviorGraphAgent = GetComponent<Unity.Behavior.BehaviorGraphAgent>();
    if (behaviorGraphAgent != null)
    {
        behaviorGraphAgent.SetVariableValue<GameObject>("player_entity", targetPlayer != null ? targetPlayer.gameObject : null);
        behaviorGraphAgent.SetVariableValue<float>("attack_interval", attackInterval);
        behaviorGraphAgent.SetVariableValue<int>("attack_damage", attackDamage);
    }
```

# References
* https://docs.unity3d.com/Packages/com.unity.behavior@1.0/manual/index.html

