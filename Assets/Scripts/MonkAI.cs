using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Monk AI — Tank archetype.
///
/// Behaviour: Highest HP, lowest attack damage, no healing abilities.
/// The Monk charges into the front line, soaks up damage, and
/// slowly beats down enemies with heavy but infrequent strikes.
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
///
/// Structurally identical to the Warrior tree, but with very different
/// stat values set in the Inspector (high HP, low damage).
/// </summary>
public class MonkAI : BehaviorTreeBase
{
    /// <summary>
    /// Construct the Monk's behavior tree: attack > chase > idle.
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
