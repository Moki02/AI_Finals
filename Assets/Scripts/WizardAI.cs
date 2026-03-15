using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wizard AI — Ranged glass cannon archetype.
///
/// Behaviour: Low HP, long attack range, flees when enemies get close.
/// The Wizard fires magic bolt projectiles rendered with a custom HLSL shader.
///
/// Animation delay:
///   The magic bolt is only spawned once the Attack animation reaches
///   ~90% completion (via a callback from UnitAnimator.TriggerAttack).
///   This synchronises the visual cast gesture with the projectile appearing.
///
/// Behavior Tree:
///   Selector
///   ├── Sequence (Flee if enemy too close)
///   │   ├── FindClosestEnemy
///   │   ├── IsEnemyTooClose
///   │   └── FleeFromEnemy
///   ├── Sequence (Ranged attack if in range)
///   │   ├── FindClosestEnemy
///   │   ├── IsInAttackRange
///   │   └── RangedAttack (fires magic bolt after cast anim)
///   ├── Sequence (Chase if out of range)
///   │   ├── FindClosestEnemy
///   │   └── ChaseTarget
///   └── Idle
/// </summary>
public class WizardAI : BehaviorTreeBase
{
    // ─── Configuration ───────────────────────────────────────────────────
    [Header("Wizard Settings")]
    [Tooltip("Distance at which the Wizard panics and runs away.")]
    public float fleeDistance = 4f;

    [Tooltip("Reference to the magic projectile material (uses MagicProjectile shader).")]
    public Material magicProjectileMaterial;

    [Tooltip("Speed of the magic projectile.")]
    public float projectileSpeed = 12f;

    /// <summary>
    /// Construct the Wizard's behavior tree: flee > ranged attack > chase > idle.
    /// </summary>
    protected override Node BuildTree()
    {
        // Flee sequence: enemy found → too close → run away
        Node fleeSequence = new Sequence(new List<Node>
        {
            new ActionNode(FindClosestEnemy),
            new ActionNode(IsEnemyTooClose),
            new ActionNode(FleeFromEnemy)
        });

        // Attack sequence: enemy found → in range → fire magic bolt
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
            fleeSequence,
            attackSequence,
            chaseSequence,
            idleAction
        });
    }

    // ─── Custom Action Nodes ─────────────────────────────────────────────

    /// <summary>
    /// Checks if the closest enemy is within the flee threshold.
    /// Returns Success if the enemy is dangerously close.
    /// </summary>
    private Nodestates IsEnemyTooClose()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        float dist = DistanceTo(currentTarget.transform);
        return dist <= fleeDistance ? Nodestates.Success : Nodestates.Failure;
    }

    /// <summary>
    /// Moves the Wizard away from the closest enemy.
    /// Calculates a flee destination opposite to the threat direction.
    /// </summary>
    private Nodestates FleeFromEnemy()
    {
        if (currentTarget == null || currentTarget.isDead)
            return Nodestates.Failure;

        // Calculate direction away from the enemy
        Vector3 fleeDir = (transform.position - currentTarget.transform.position).normalized;
        Vector3 fleeDest = transform.position + fleeDir * fleeDistance;

        agent.isStopped = false;
        agent.SetDestination(fleeDest);
        return Nodestates.Running;
    }

    /// <summary>
    /// Stop, face the target, and trigger the cast animation.
    /// The magic projectile is spawned inside a callback that fires once
    /// the Attack animation reaches ~90% completion, so the bolt visually
    /// leaves the wizard's hand at the right moment.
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
            // Capture the target so the closure remains valid during the animation
            UnitStats capturedTarget = currentTarget;

            if (unitAnimator != null)
            {
                // Bolt spawns inside the callback — fires when Attack anim finishes
                unitAnimator.TriggerAttack(() => SpawnMagicProjectile(capturedTarget));
            }
            else
            {
                // No animator: fire immediately
                SpawnMagicProjectile(capturedTarget);
            }
        }

        return Nodestates.Running;
    }

    /// <summary>
    /// Creates a large glowing magic bolt (7× original scale) with the HLSL magic
    /// shader and sends it toward the specified target.
    /// The Projectile component is flagged as magic so it spawns an explosion VFX on hit.
    /// </summary>
    /// <param name="target">The UnitStats reference to aim at.</param>
    private void SpawnMagicProjectile(UnitStats target)
    {
        // Guard: target may have died during the animation wind-up
        if (target == null || target.isDead) return;

        // Create a sphere primitive for the projectile
        // Original scale was 0.3; 5× → 1.5 world units diameter (down from 7× for cleaner look)
        GameObject projGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        projGO.name = "MagicBolt";
        projGO.transform.localScale = Vector3.one * 1.5f;

        // Position it at the caster's hand height
        Vector3 spawnPos = transform.position + Vector3.up * 1.2f +
                           transform.forward * 0.5f;
        projGO.transform.position = spawnPos;

        // Remove the default collider and add a trigger collider scaled to match
        Destroy(projGO.GetComponent<Collider>());
        SphereCollider col = projGO.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.5f; // Local-space radius; world radius = 0.5 × 2.1 ≈ 1.05

        // Apply the HLSL magic material if assigned, otherwise use a fallback colour
        Renderer rend = projGO.GetComponent<Renderer>();
        if (magicProjectileMaterial != null)
        {
            rend.material = magicProjectileMaterial;
        }
        else
        {
            // Fallback: bright team-coloured emissive sphere
            rend.material.EnableKeyword("_EMISSION");
            Color teamColor = teamHighlight.team == Team.Green
                ? new Color(0.2f, 1f, 0.4f)
                : new Color(1f, 0.3f, 0.2f);
            rend.material.SetColor("_EmissionColor", teamColor * 3f);
            rend.material.color = teamColor;
        }

        // Attach the Projectile behaviour to drive movement, collision damage,
        // and the magic explosion VFX on hit
        Projectile proj = projGO.AddComponent<Projectile>();
        proj.Initialize(target, stats.attackDamage, projectileSpeed, isMagic: true);
    }
}
