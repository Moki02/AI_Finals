using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ranger AI — Kiting archer archetype.
///
/// Behaviour: Medium HP, medium range, repositions when enemies approach.
/// The Ranger fires HLSL-rendered arrow projectiles and tries to maintain
/// an optimal distance from threats.
///
/// Animation flow:
///   The Ranger uses a two-phase attack animation: Draw (bow pull-back)
///   followed by Shoot (arrow release). The arrow projectile is only
///   spawned once the Shoot animation completes (~90%), ensuring the
///   visual timing matches the projectile appearing in the scene.
///
/// Behavior Tree:
///   Selector
///   ├── Sequence (Kite if enemy too close)
///   │   ├── FindClosestEnemy
///   │   ├── IsEnemyInKiteZone
///   │   └── KiteAndShoot
///   ├── Sequence (Ranged attack if in range)
///   │   ├── FindClosestEnemy
///   │   ├── IsInAttackRange
///   │   └── RangedAttack (fires arrow after Shoot anim)
///   ├── Sequence (Chase if out of range)
///   │   ├── FindClosestEnemy
///   │   └── ChaseTarget
///   └── Idle
/// </summary>
public class RangerAI : BehaviorTreeBase
{
    // ─── Configuration ───────────────────────────────────────────────────
    [Header("Ranger Settings")]
    [Tooltip("Distance below which the Ranger starts kiting backwards.")]
    public float kiteDistance = 5f;

    [Tooltip("Reference to the arrow projectile material (uses ArrowProjectile shader).")]
    public Material arrowMaterial;

    [Tooltip("Speed of the arrow projectile.")]
    public float projectileSpeed = 18f;

    /// <summary>
    /// Construct the Ranger's behavior tree: kite > attack > chase > idle.
    /// </summary>
    protected override Node BuildTree()
    {
        // Kite sequence: enemy found → too close → backpedal and shoot
        Node kiteSequence = new Sequence(new List<Node>
        {
            new ActionNode(FindClosestEnemy),
            new ActionNode(IsEnemyInKiteZone),
            new ActionNode(KiteAndShoot)
        });

        // Attack sequence: enemy found → in range → fire arrow
        Node attackSequence = new Sequence(new List<Node>
        {
            new ActionNode(FindClosestEnemy),
            new ActionNode(IsInAttackRange),
            new ActionNode(RangedAttack)
        });

        // Chase sequence: fallback if enemy is too far to attack
        Node chaseSequence = new Sequence(new List<Node>
        {
            new ActionNode(FindClosestEnemy),
            new ActionNode(ChaseTarget)
        });

        Node idleAction = new ActionNode(Idle);

        return new Selector(new List<Node>
        {
            kiteSequence,
            attackSequence,
            chaseSequence,
            idleAction
        });
    }

    // ─── Custom Action Nodes ─────────────────────────────────────────────

    /// <summary>
    /// Returns Success if the closest enemy is within the kite threshold
    /// (too close for comfort but still alive).
    /// </summary>
    private Nodestates IsEnemyInKiteZone()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        float dist = DistanceTo(currentTarget.transform);
        return dist <= kiteDistance ? Nodestates.Success : Nodestates.Failure;
    }

    /// <summary>
    /// Moves the Ranger backwards (away from the enemy) while simultaneously
    /// triggering a shoot when the cooldown allows. The arrow is fired only
    /// after the Shoot animation reaches completion (via callback).
    /// </summary>
    private Nodestates KiteAndShoot()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        // Move away from the enemy
        Vector3 awayDir = (transform.position - currentTarget.transform.position).normalized;
        Vector3 kiteDest = transform.position + awayDir * kiteDistance;

        agent.isStopped = false;
        agent.SetDestination(kiteDest);

        // Face the enemy while retreating
        FaceTarget(currentTarget.transform);

        // Only trigger if not already mid-animation and cooldown is ready
        if (stats.CanAttack() && (unitAnimator == null || !unitAnimator.IsAttacking))
        {
            // Capture the current target so the closure is safe even if target changes
            UnitStats capturedTarget = currentTarget;

            if (unitAnimator != null)
            {
                // Arrow spawns inside the callback — fires when Shoot anim finishes
                unitAnimator.TriggerShoot(() => SpawnArrowProjectile(capturedTarget));
            }
            else
            {
                // No animator: fire immediately
                SpawnArrowProjectile(capturedTarget);
            }
        }

        return Nodestates.Running;
    }

    /// <summary>
    /// Stop, face the target, then play the Draw → Shoot animation sequence.
    /// The arrow projectile spawns only once the Shoot animation is ~90% complete.
    /// </summary>
    private Nodestates RangedAttack()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        agent.isStopped = true;
        FaceTarget(currentTarget.transform);

        // Only trigger if not already mid-animation and cooldown is ready
        if (stats.CanAttack() && (unitAnimator == null || !unitAnimator.IsAttacking))
        {
            // Capture target reference for the closure
            UnitStats capturedTarget = currentTarget;

            if (unitAnimator != null)
            {
                // Arrow spawns inside the callback — fires when Shoot anim finishes
                unitAnimator.TriggerShoot(() => SpawnArrowProjectile(capturedTarget));
            }
            else
            {
                // No animator: fire immediately
                SpawnArrowProjectile(capturedTarget);
            }
        }

        return Nodestates.Running;
    }

    /// <summary>
    /// Creates an elongated arrow projectile 3× the original size using the
    /// HLSL arrow shader, and sends it toward the specified target.
    /// This method is designed to be called via an animation callback.
    /// </summary>
    /// <param name="target">The UnitStats reference to aim at.</param>
    private void SpawnArrowProjectile(UnitStats target)
    {
        // Guard: target may have died during the animation wind-up
        if (target == null || target.isDead) return;

        // Create a capsule scaled to look like an arrow shaft
        // Scale is 3× the original (0.08, 0.35, 0.08) → (0.24, 1.05, 0.24)
        GameObject projGO = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        projGO.name = "Arrow";
        projGO.transform.localScale = new Vector3(0.24f, 1.05f, 0.24f);

        // Position at the Ranger's bow-hand area
        Vector3 spawnPos = transform.position + Vector3.up * 1.3f +
                           transform.forward * 0.6f;
        projGO.transform.position = spawnPos;

        // Orient the arrow along the flight path
        Vector3 dir = (target.transform.position + Vector3.up - spawnPos).normalized;
        projGO.transform.rotation = Quaternion.LookRotation(dir) *
                                     Quaternion.Euler(90f, 0f, 0f);

        // Replace default collider with a trigger collider
        Destroy(projGO.GetComponent<Collider>());
        CapsuleCollider col = projGO.AddComponent<CapsuleCollider>();
        col.isTrigger = true;

        // Apply the HLSL arrow material if assigned, otherwise use team-colour fallback
        Renderer rend = projGO.GetComponent<Renderer>();
        if (arrowMaterial != null)
        {
            rend.material = arrowMaterial;
        }
        else
        {
            // Fallback: team-coloured with slight emission
            Color teamColor = teamHighlight.team == Team.Green
                ? new Color(0.3f, 0.9f, 0.2f)
                : new Color(0.9f, 0.2f, 0.15f);
            rend.material.color = teamColor;
            rend.material.EnableKeyword("_EMISSION");
            rend.material.SetColor("_EmissionColor", teamColor * 1.5f);
        }

        // Attach Projectile behaviour to drive movement and collision damage
        Projectile proj = projGO.AddComponent<Projectile>();
        proj.Initialize(target, stats.attackDamage, projectileSpeed);
    }
}
