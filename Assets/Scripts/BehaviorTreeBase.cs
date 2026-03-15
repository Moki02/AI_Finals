using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Abstract base class providing a reusable Behavior Tree framework for all
/// unit AI scripts. Subclasses override <see cref="BuildTree"/> to define
/// their unique decision logic.
///
/// Contains the core BT node types (Selector, Sequence, ActionNode) and
/// common helper methods for target acquisition, range checks, and facing.
///
/// Improved and completed from the original EnemyAI.cs pattern:
///   - Fixed delegate type (Func&lt;Nodestates&gt; instead of Func&lt;Node&gt;).
///   - Added shared enemy-finding helpers.
///   - Integrated animation driving via <see cref="UnitAnimator"/>.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(UnitStats))]
[RequireComponent(typeof(TeamHighlight))]
public abstract class BehaviorTreeBase : MonoBehaviour
{
    // ═══════════════════════════════════════════════════════════════════════
    // BT Node Infrastructure
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Possible return states for every behavior tree node.</summary>
    protected enum Nodestates { Success, Failure, Running }

    /// <summary>Abstract base class for all BT nodes.</summary>
    protected abstract class Node
    {
        /// <summary>Execute this node's logic for one tick.</summary>
        public abstract Nodestates Tick();
    }

    /// <summary>
    /// Composite node that evaluates children left-to-right and
    /// succeeds on the FIRST child that returns Success or Running.
    /// Equivalent to a logical OR gate.
    /// </summary>
    protected class Selector : Node
    {
        private readonly List<Node> children;

        public Selector(List<Node> children) => this.children = children;

        public override Nodestates Tick()
        {
            foreach (Node child in children)
            {
                Nodestates state = child.Tick();
                if (state == Nodestates.Success) return Nodestates.Success;
                if (state == Nodestates.Running) return Nodestates.Running;
            }
            return Nodestates.Failure;
        }
    }

    /// <summary>
    /// Composite node that evaluates children left-to-right and
    /// succeeds only if ALL children succeed.
    /// Equivalent to a logical AND gate.
    /// </summary>
    protected class Sequence : Node
    {
        private readonly List<Node> children;

        public Sequence(List<Node> children) => this.children = children;

        public override Nodestates Tick()
        {
            foreach (Node child in children)
            {
                Nodestates state = child.Tick();
                if (state == Nodestates.Failure) return Nodestates.Failure;
                if (state == Nodestates.Running) return Nodestates.Running;
            }
            return Nodestates.Success;
        }
    }

    /// <summary>
    /// Leaf node that wraps a delegate returning <see cref="Nodestates"/>.
    /// </summary>
    protected class ActionNode : Node
    {
        private readonly Func<Nodestates> action;

        /// <param name="action">
        /// Delegate executed each tick; must return a <see cref="Nodestates"/>.
        /// </param>
        public ActionNode(Func<Nodestates> action) => this.action = action;

        public override Nodestates Tick() => action();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Cached Component References
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>NavMesh agent driving pathfinding movement.</summary>
    protected NavMeshAgent agent;

    /// <summary>Per-unit stats (health, damage, etc.).</summary>
    protected UnitStats stats;

    /// <summary>Team membership component.</summary>
    protected TeamHighlight teamHighlight;

    /// <summary>Animation helper; may be null if no Animator exists.</summary>
    protected UnitAnimator unitAnimator;

    /// <summary>The root node of the behavior tree built by the subclass.</summary>
    protected Node root;

    /// <summary>Cached reference to the current target enemy.</summary>
    protected UnitStats currentTarget;

    // ═══════════════════════════════════════════════════════════════════════
    // Lifecycle
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Cache component references.</summary>
    protected virtual void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        stats = GetComponent<UnitStats>();
        teamHighlight = GetComponent<TeamHighlight>();
        unitAnimator = GetComponent<UnitAnimator>();
    }

    /// <summary>Build the behavior tree on start.</summary>
    protected virtual void Start()
    {
        root = BuildTree();
    }

    /// <summary>Tick the behavior tree every frame while alive.</summary>
    protected virtual void Update()
    {
        if (stats.isDead) return;

        // Update walk animation based on agent velocity
        if (unitAnimator != null)
        {
            bool isMoving = agent.enabled && !agent.isStopped &&
                            agent.velocity.sqrMagnitude > 0.1f;
            unitAnimator.SetWalking(isMoving);
        }

        root.Tick();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Abstract – Subclass Hook
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Subclasses must implement this to construct their unique BT.
    /// Called once during <see cref="Start"/>.
    /// </summary>
    /// <returns>The root <see cref="Node"/> of the behavior tree.</returns>
    protected abstract Node BuildTree();

    // ═══════════════════════════════════════════════════════════════════════
    // Common Action-Node Helpers (reusable by any subclass)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Finds the closest living enemy and caches it in <see cref="currentTarget"/>.
    /// Returns Success if an enemy was found, Failure otherwise.
    /// </summary>
    protected Nodestates FindClosestEnemy()
    {
        if (BattleManager.Instance == null) return Nodestates.Failure;

        currentTarget = BattleManager.Instance.GetClosestEnemy(
            transform.position, teamHighlight.team);

        return currentTarget != null ? Nodestates.Success : Nodestates.Failure;
    }

    /// <summary>
    /// Checks whether <see cref="currentTarget"/> is within attack range.
    /// Returns Success if in range, Failure otherwise.
    /// </summary>
    protected Nodestates IsInAttackRange()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        float dist = Vector3.Distance(transform.position,
                                       currentTarget.transform.position);
        return dist <= stats.attackRange ? Nodestates.Success : Nodestates.Failure;
    }

    /// <summary>
    /// Navigate toward <see cref="currentTarget"/> using the NavMeshAgent.
    /// Returns Running while moving, Failure if no target.
    /// </summary>
    protected Nodestates ChaseTarget()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        agent.isStopped = false;
        agent.SetDestination(currentTarget.transform.position);
        return Nodestates.Running;
    }

    /// <summary>
    /// Perform a melee attack on <see cref="currentTarget"/> if the
    /// cooldown has elapsed. Faces the target, stops movement, and
    /// triggers the attack animation.
    /// </summary>
    protected Nodestates AttackTarget()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        // Stop and face the enemy
        agent.isStopped = true;
        FaceTarget(currentTarget.transform);

        // Wait for cooldown
        if (stats.CanAttack())
        {
            // Play attack animation
            if (unitAnimator != null)
                unitAnimator.TriggerAttack();

            // Apply damage
            currentTarget.TakeDamage(stats.attackDamage);
        }

        return Nodestates.Running;
    }

    /// <summary>
    /// Idle fallback — stop the agent and return Running.
    /// </summary>
    protected Nodestates Idle()
    {
        agent.isStopped = true;
        return Nodestates.Running;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Utility Methods
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Smoothly rotates the unit to face the given target transform.
    /// </summary>
    /// <param name="target">Transform to look at.</param>
    protected void FaceTarget(Transform target)
    {
        Vector3 direction = (target.position - transform.position).normalized;
        if (direction.sqrMagnitude < 0.001f) return;

        direction.y = 0f; // Keep rotation on the horizontal plane
        Quaternion lookRotation = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation,
                                               Time.deltaTime * 10f);
    }

    /// <summary>
    /// Returns the distance between this unit and <paramref name="other"/>.
    /// </summary>
    protected float DistanceTo(Transform other)
    {
        return Vector3.Distance(transform.position, other.position);
    }
}
