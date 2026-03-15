using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Warrior AI — Melee brawler archetype.
///
/// Behaviour: High HP, high damage, short range.
/// The Warrior charges straight at the closest enemy and attacks
/// with powerful melee strikes.
///
/// Behavior Tree:
///   Selector
///   ├── Sequence (Attack if in range)
///   │   ├── FindClosestEnemy
///   │   ├── IsInAttackRange
///   │   └── AttackTarget
///   ├── Sequence (Chase closest enemy)
///   │   ├── FindClosestEnemy
///   │   └── ChaseTarget
///   └── Idle
/// </summary>
public class WarriorAI : BehaviorTreeBase
{
    /// <summary>
    /// Construct the Warrior's behavior tree: attack > chase > idle.
    /// </summary>
    protected override Node BuildTree()
    {
        // Attack sequence: find enemy → check range → melee attack
        Node attackSequence = new Sequence(new List<Node>
        {
            new ActionNode(FindClosestEnemy),
            new ActionNode(IsInAttackRange),
            new ActionNode(AttackTarget)
        });

        // Chase sequence: find enemy → navigate toward them
        Node chaseSequence = new Sequence(new List<Node>
        {
            new ActionNode(FindClosestEnemy),
            new ActionNode(ChaseTarget)
        });

        // Idle fallback
        Node idleAction = new ActionNode(Idle);

        // Root selector: try attack first, then chase, then idle
        return new Selector(new List<Node>
        {
            attackSequence,
            chaseSequence,
            idleAction
        });
    }
}
