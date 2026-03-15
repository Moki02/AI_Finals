using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Stores per-unit combat statistics and handles damage / death logic.
/// Attach to every unit alongside a NavMeshAgent and an AI script.
/// </summary>
public class UnitStats : MonoBehaviour
{
    // ─── Inspector Fields ────────────────────────────────────────────────
    [Header("Death Behaviour")]
    [Tooltip("If true, the unit instantly hides all its renderers when it dies and " +
             "is removed after a short delay. Use for units whose death animation is " +
             "missing or broken (e.g. Monk).")]
    public bool disappearOnDeath = false;
    [Tooltip("Maximum hit points for this unit.")]
    public float maxHealth = 100f;

    [Header("Combat")]
    [Tooltip("Damage dealt per attack.")]
    public float attackDamage = 10f;

    [Tooltip("Distance at which the unit can strike / cast.")]
    public float attackRange = 2f;

    [Tooltip("Seconds between consecutive attacks.")]
    public float attackCooldown = 1.5f;

    // ─── Runtime State ───────────────────────────────────────────────────
    /// <summary>Current health; decremented by <see cref="TakeDamage"/>.</summary>
    [HideInInspector] public float health;

    /// <summary>True after <see cref="Die"/> has been called.</summary>
    [HideInInspector] public bool isDead = false;

    /// <summary>Countdown timer until the next attack is allowed.</summary>
    [HideInInspector] public float attackTimer = 0f;

    // ─── Cached References ───────────────────────────────────────────────
    private HealthBarUI healthBar;

    // ─── Lifecycle ───────────────────────────────────────────────────────

    /// <summary>Initialise health to the configured maximum.</summary>
    private void Awake()
    {
        health = maxHealth;
        healthBar = GetComponent<HealthBarUI>();
    }

    /// <summary>Tick attack cooldown timer each frame.</summary>
    private void Update()
    {
        if (attackTimer > 0f)
            attackTimer -= Time.deltaTime;
    }

    // ─── Public API ──────────────────────────────────────────────────────

    /// <summary>
    /// Inflict <paramref name="amount"/> damage on this unit.
    /// Triggers the health bar to become visible and handles death.
    /// </summary>
    /// <param name="amount">Raw damage value (clamped to remaining health).</param>
    public void TakeDamage(float amount)
    {
        if (isDead) return;

        health -= amount;

        // Show and update the floating health bar
        if (healthBar != null)
            healthBar.ShowAndUpdate(health, maxHealth);

        if (health <= 0f)
        {
            health = 0f;
            Die();
        }
    }

    /// <summary>
    /// Returns true when the attack cooldown has elapsed and
    /// resets the cooldown timer so the next attack must wait.
    /// </summary>
    public bool CanAttack()
    {
        if (attackTimer <= 0f)
        {
            attackTimer = attackCooldown;
            return true;
        }
        return false;
    }

    /// <summary>
    /// Handle unit death: unregister from BattleManager, play death
    /// animation (if available), and schedule GameObject destruction.
    /// </summary>
    private void Die()
    {
        isDead = true;

        // Unregister from the global team list
        BattleManager.Instance.UnregisterUnit(this);

        // Stop NavMesh movement
        NavMeshAgent agent = GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.isStopped = true;
            agent.enabled = false;
        }

        if (disappearOnDeath)
        {
            // Hide all renderers immediately — no death animation needed
            foreach (Renderer rend in GetComponentsInChildren<Renderer>())
                rend.enabled = false;

            // Destroy quickly (small delay so BattleManager event still fires)
            Destroy(gameObject, 0.5f);
        }
        else
        {
            // ── Diagnostic: log what this unit has so death issues are easy to spot ──
            UnitAnimator unitAnim = GetComponent<UnitAnimator>();
            Animator    rawAnim  = GetComponent<Animator>();

            Debug.Log($"[UnitStats] {gameObject.name} died. " +
                      $"UnitAnimator found: {unitAnim != null}, " +
                      $"Animator found: {rawAnim != null}, " +
                      $"Death state name: '{(unitAnim != null ? unitAnim.deathStateName : "N/A")}'");

            if (unitAnim != null)
            {
                unitAnim.PlayDeath();
                Debug.Log($"[UnitStats] PlayDeath() called on {gameObject.name}.");
            }
            else
            {
                // Fallback: try to play Death directly via the raw Animator
                if (rawAnim != null)
                {
                    Debug.LogWarning($"[UnitStats] {gameObject.name} has no UnitAnimator — " +
                                     "falling back to rawAnim.Play(\"Death\").");
                    rawAnim.Play("Death", 0, 0f);
                }
                else
                {
                    Debug.LogWarning($"[UnitStats] {gameObject.name} has NO UnitAnimator " +
                                     "AND NO Animator — death animation impossible.");
                }
            }

            // Destroy after 10 seconds so the full death animation can play
            Destroy(gameObject, 10f);
        }
    }
}
