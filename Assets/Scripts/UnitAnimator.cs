using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Helper component that drives an <see cref="Animator"/> directly via hard-coded
/// state names and CrossFading, bypassing the need to configure parameters
/// (bools/triggers) and transitions in the Animator window.
///
/// You just need an Animator Controller with the states dumped in it,
/// named exactly as defined in the Inspector.
///
/// The Ranger unit uses a two-state attack flow: Draw → Shoot.
/// Other units use a single Attack state.
/// An optional callback can be passed to TriggerAttack / TriggerShoot
/// which fires once the animation reaches ~90% completion, allowing
/// projectile spawning to be delayed until the animation is nearly done.
/// </summary>
[RequireComponent(typeof(Animator))]
public class UnitAnimator : MonoBehaviour
{
    // ─── Configuration ───────────────────────────────────────────────────
    [Header("Animation State Names")]
    [Tooltip("Exact name of the Idle animation state in the Animator window.")]
    public string idleStateName = "Idle";

    [Tooltip("Exact name of the Walk/Run animation state in the Animator window.")]
    public string walkStateName = "Walk";

    [Tooltip("Exact name of the generic Attack animation state in the Animator window.")]
    public string attackStateName = "Attack";

    [Tooltip("Exact name of the Death animation state in the Animator window.")]
    public string deathStateName = "Death";

    [Header("Ranger-Specific Animation State Names")]
    [Tooltip("Exact name of the Draw (bow pull-back) animation state. Used by Ranger only.")]
    public string drawStateName = "Draw";

    [Tooltip("Exact name of the Shoot (arrow release) animation state. Used by Ranger only.")]
    public string shootStateName = "Shoot";

    [Header("Settings")]
    [Tooltip("Duration of the blend when transitioning between states.")]
    public float crossFadeDuration = 0.2f;

    // ─── Cached References ───────────────────────────────────────────────
    private Animator animator;

    // ─── Runtime State ───────────────────────────────────────────────────
    private bool isWalking = false;
    private bool isAttacking = false;
    private bool isDead = false;

    /// <summary>The currently registered one-shot callback for attack/shoot completion.</summary>
    private Action onAnimationComplete;

    /// <summary>The name of the one-shot state we are waiting on (Attack or Shoot).</summary>
    private string waitingOnStateName;

    /// <summary>
    /// True while a one-shot animation (Attack / Shoot) is playing.
    /// External code can poll this if needed.
    /// </summary>
    public bool IsAttacking => isAttacking;

    // ─── Lifecycle ───────────────────────────────────────────────────────

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    /// <summary>
    /// Continuously enforce the base movement states (Idle vs. Walk)
    /// when we are not busy playing a one-shot animation (Attack or Death).
    /// Also fires the registered callback when the monitored one-shot
    /// animation reaches 90% completion.
    /// </summary>
    private void Update()
    {
        if (isDead) return;

        // Check if a one-shot animation has finished
        if (isAttacking)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

            // Fire the callback once the monitored state is 85% through (80-90% range)
            if (info.IsName(waitingOnStateName) && info.normalizedTime >= 0.85f)
            {
                // Cache and clear so re-entrant calls don't double-fire
                Action callback = onAnimationComplete;
                onAnimationComplete = null;
                waitingOnStateName = null;
                isAttacking = false;

                // Fire callback (e.g. spawn projectile)
                callback?.Invoke();

                // Revert to the correct locomotion state
                animator.CrossFade(isWalking ? walkStateName : idleStateName, crossFadeDuration);
            }

            return; // Don't override the one-shot while it plays
        }

        // Make sure the animator is playing the correct base locomotion state
        AnimatorStateInfo currentInfo = animator.GetCurrentAnimatorStateInfo(0);
        string expectedState = isWalking ? walkStateName : idleStateName;

        if (!currentInfo.IsName(expectedState) && !animator.IsInTransition(0))
        {
            animator.CrossFade(expectedState, crossFadeDuration);
        }
    }

    // ─── Public API ──────────────────────────────────────────────────────

    /// <summary>
    /// Toggles between the Walk and Idle states.
    /// This state is overridden temporarily if an Attack occurs.
    /// </summary>
    /// <param name="walking">True to play the walk/run animation; false for idle.</param>
    public void SetWalking(bool walking)
    {
        // Only trigger a transition if the intention actually changed
        if (isWalking != walking)
        {
            isWalking = walking;

            // Don't interrupt an active one-shot animation; Update() will handle it
            if (!isAttacking && !isDead)
            {
                animator.CrossFade(walking ? walkStateName : idleStateName, crossFadeDuration);
            }
        }
    }

    /// <summary>
    /// Plays the generic Attack animation state.
    /// The optional <paramref name="onComplete"/> callback fires when the
    /// animation is approximately 90% done (ideal moment to spawn a projectile).
    /// </summary>
    /// <param name="onComplete">
    /// Optional Action invoked once the attack animation is nearly complete.
    /// Pass null if no callback is needed.
    /// </param>
    public void TriggerAttack(Action onComplete = null)
    {
        if (isDead) return;

        isAttacking = true;
        onAnimationComplete = onComplete;
        waitingOnStateName = attackStateName;

        animator.CrossFade(attackStateName, 0.1f);
    }

    /// <summary>
    /// Plays the Ranger's two-phase shoot sequence: Draw first, then Shoot.
    /// The optional <paramref name="onShootComplete"/> callback fires when the
    /// Shoot animation is approximately 90% done (ideal moment to spawn the arrow).
    /// </summary>
    /// <param name="onShootComplete">
    /// Optional Action invoked once the Shoot animation is nearly complete.
    /// </param>
    public void TriggerShoot(Action onShootComplete = null)
    {
        if (isDead) return;

        // Start the Draw state, then chain into Shoot via a coroutine
        isAttacking = true;
        animator.CrossFade(drawStateName, 0.1f);

        StartCoroutine(ChainShootAfterDraw(onShootComplete));
    }

    // ─── Private Helpers ─────────────────────────────────────────────────

    /// <summary>
    /// Waits for the Draw animation to finish, then transitions to the Shoot
    /// state and registers the completion callback for Update() to pick up.
    /// </summary>
    /// <param name="onShootComplete">Callback to fire at the end of Shoot.</param>
    private IEnumerator ChainShootAfterDraw(Action onShootComplete)
    {
        // Wait until we are actually in the Draw state
        yield return new WaitUntil(() =>
            animator.GetCurrentAnimatorStateInfo(0).IsName(drawStateName) &&
            !animator.IsInTransition(0));

        // Wait until Draw is 85% complete before chaining into Shoot
        yield return new WaitUntil(() =>
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            return info.IsName(drawStateName) && info.normalizedTime >= 0.85f;
        });

        // Transition into the Shoot state
        animator.CrossFade(shootStateName, 0.05f);

        // Register the completion callback for the Shoot state; Update() watches it
        onAnimationComplete = onShootComplete;
        waitingOnStateName = shootStateName;
    }

    /// <summary>
    /// Forces the unit into the Death animation state permanently.
    /// Stops any running coroutines (e.g. the Ranger Draw→Shoot chain) and
    /// immediately interrupts whatever animation is currently playing so
    /// the Death state is guaranteed to begin on the very next frame.
    /// </summary>
    public void PlayDeath()
    {
        if (isDead) return;

        // Mark dead first so Update() stops interfering immediately
        isDead = true;
        isWalking = false;
        isAttacking = false;
        onAnimationComplete = null;
        waitingOnStateName = null;

        // Kill the Draw→Shoot coroutine (or any other running coroutine)
        StopAllCoroutines();

        // Force the animator to the Death state immediately.
        // Using Play() with normalizedTime = 0 ensures we start from frame 0
        // rather than blending from whatever one-shot state was active.
        animator.Play(deathStateName, 0, 0f);
    }
}
