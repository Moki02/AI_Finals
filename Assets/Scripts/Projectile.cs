using System.Collections;
using UnityEngine;

/// <summary>
/// Generic projectile behaviour used by Wizard (magic bolt) and
/// Ranger (arrow). Moves toward a target, deals damage on arrival,
/// and self-destructs.
///
/// Spawned at runtime by the AI scripts — no prefab required.
///
/// When flagged as a magic projectile (<see cref="isMagic"/>), a
/// compact impact burst + smoke puff is spawned at the hit point for
/// visual flair (no additional damage).
/// </summary>
public class Projectile : MonoBehaviour
{
    // ─── Runtime State ───────────────────────────────────────────────────
    private UnitStats target;
    private float damage;
    private float speed;

    /// <summary>When true, an explosion + smoke VFX is spawned on hit.</summary>
    private bool isMagic = false;

    /// <summary>Set to true once Initialize() has been called.</summary>
    private bool initialized = false;

    /// <summary>Maximum lifetime in seconds before auto-destroy to prevent leaks.</summary>
    private const float MaxLifetime = 5f;

    /// <summary>Distance threshold (world units) to count as a "hit".</summary>
    private const float HitThreshold = 0.6f;

    // ─── Public API ──────────────────────────────────────────────────────

    /// <summary>
    /// Set up the projectile's target, damage, speed, and optional magic flag.
    /// Called by the AI script immediately after instantiation.
    /// </summary>
    /// <param name="target">The enemy unit to fly toward.</param>
    /// <param name="damage">Damage to deal on impact.</param>
    /// <param name="speed">Movement speed in units/second.</param>
    /// <param name="isMagic">
    /// If true, a small explosion + smoke VFX spawns at the impact point (visual only).
    /// </param>
    public void Initialize(UnitStats target, float damage, float speed, bool isMagic = false)
    {
        this.target   = target;
        this.damage   = damage;
        this.speed    = speed;
        this.isMagic  = isMagic;
        this.initialized = true;

        // Self-destruct after max lifetime to avoid lingering objects
        Destroy(gameObject, MaxLifetime);
    }

    // ─── Lifecycle ───────────────────────────────────────────────────────

    /// <summary>
    /// Move toward the target each frame. If the target is dead or
    /// destroyed, continue along the last known direction.
    /// </summary>
    private void Update()
    {
        if (!initialized) return;

        // Determine the current aim point
        Vector3 aimPoint;
        if (target != null && !target.isDead)
        {
            // Aim at the target's centre mass
            aimPoint = target.transform.position + Vector3.up * 1f;
        }
        else
        {
            // Target gone — fly forward along current heading until lifetime expires
            transform.position += transform.forward * speed * Time.deltaTime;
            return;
        }

        // Move toward the aim point
        Vector3 direction = (aimPoint - transform.position).normalized;
        transform.position += direction * speed * Time.deltaTime;

        // Rotate to face flight direction (visual orientation)
        if (direction.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(direction) *
                                  Quaternion.Euler(90f, 0f, 0f);
        }

        // Check for impact
        float dist = Vector3.Distance(transform.position, aimPoint);
        if (dist <= HitThreshold)
        {
            OnHit(aimPoint);
        }
    }

    // ─── Private Helpers ─────────────────────────────────────────────────

    /// <summary>
    /// Called when the projectile reaches its target.
    /// Applies damage, optionally spawns VFX, then destroys self.
    /// </summary>
    /// <param name="hitPoint">World-space position of the impact.</param>
    private void OnHit(Vector3 hitPoint)
    {
        // Apply damage to the target if it is still alive
        if (target != null && !target.isDead)
            target.TakeDamage(damage);

        // Spawn compact explosion + smoke for magic projectiles (visual only)
        if (isMagic)
            SpawnMagicImpactVFX(hitPoint);

        // Disable updates immediately; projectile destroys itself
        initialized = false;
        Destroy(gameObject);
    }

    /// <summary>
    /// Spawns two layered VFX GameObjects at the impact point:
    ///   1) A small bright flash sphere that expands and fades quickly.
    ///   2) A larger grey-tinted smoke sphere that rises and fades slowly.
    /// Both are purely cosmetic — no collider or damage.
    /// </summary>
    /// <param name="position">World-space impact position.</param>
    private void SpawnMagicImpactVFX(Vector3 position)
    {
        // ── 1) Flash burst ── small, bright, fast ────────────────────────
        GameObject flashGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flashGO.name = "MagicFlash";
        Destroy(flashGO.GetComponent<Collider>());
        flashGO.transform.position = position;
        flashGO.transform.localScale = Vector3.one * 0.15f;

        Material flashMat = new Material(Shader.Find("Standard"));
        SetTransparentMode(flashMat);
        Color flashColor = new Color(1f, 0.7f, 0.2f, 1f);   // Orange-yellow
        flashMat.color = flashColor;
        flashMat.EnableKeyword("_EMISSION");
        flashMat.SetColor("_EmissionColor", flashColor * 5f);
        flashGO.GetComponent<Renderer>().material = flashMat;

        // Driver: expand from 0.15 → 1.2 and fade out over 0.25 s
        ExplosionDriver flashDriver = flashGO.AddComponent<ExplosionDriver>();
        flashDriver.Play(flashGO, flashMat,
            startScale: 0.15f, maxScale: 1.2f, duration: 0.25f,
            riseSpeed: 0f);

        // ── 2) Smoke puff ── larger, grey, rises slowly ──────────────────
        GameObject smokeGO = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        smokeGO.name = "MagicSmoke";
        Destroy(smokeGO.GetComponent<Collider>());
        // Spawn the smoke slightly above the flash centre
        smokeGO.transform.position = position + Vector3.up * 0.2f;
        smokeGO.transform.localScale = Vector3.one * 0.1f;

        Material smokeMat = new Material(Shader.Find("Standard"));
        SetTransparentMode(smokeMat);
        Color smokeColor = new Color(0.55f, 0.45f, 0.65f, 0.75f);  // Soft violet-grey
        smokeMat.color = smokeColor;
        smokeGO.GetComponent<Renderer>().material = smokeMat;

        // Driver: expand from 0.1 → 1.8 while rising, fade out over 0.55 s
        ExplosionDriver smokeDriver = smokeGO.AddComponent<ExplosionDriver>();
        smokeDriver.Play(smokeGO, smokeMat,
            startScale: 0.1f, maxScale: 1.8f, duration: 0.55f,
            riseSpeed: 0.8f);
    }

    /// <summary>
    /// Configures a Standard shader material for alpha-blended transparency.
    /// </summary>
    /// <param name="mat">The material to configure.</param>
    private static void SetTransparentMode(Material mat)
    {
        mat.SetFloat("_Mode", 3f);  // Transparent
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
    }
}

// ─── Explosion VFX Driver ─────────────────────────────────────────────────────

/// <summary>
/// Disposable MonoBehaviour attached to each VFX sphere.
/// Drives an expand-while-rising + alpha-fade coroutine, then
/// destroys the GameObject when done.
/// Lives independently of the Projectile so it survives its destruction.
/// </summary>
internal class ExplosionDriver : MonoBehaviour
{
    /// <summary>
    /// Begin the VFX animation.
    /// </summary>
    /// <param name="vfxGO">The GameObject to animate and destroy.</param>
    /// <param name="mat">Material whose colour alpha we animate.</param>
    /// <param name="startScale">Initial uniform scale.</param>
    /// <param name="maxScale">Peak uniform scale reached at end of lifetime.</param>
    /// <param name="duration">Total animation duration in seconds.</param>
    /// <param name="riseSpeed">Upward drift speed in world units/second.</param>
    public void Play(GameObject vfxGO, Material mat,
                     float startScale, float maxScale,
                     float duration, float riseSpeed)
    {
        StartCoroutine(AnimateVFX(vfxGO, mat, startScale, maxScale, duration, riseSpeed));
    }

    /// <summary>
    /// Coroutine that scales up and fades the VFX sphere, optionally drifting upward.
    /// </summary>
    private IEnumerator AnimateVFX(GameObject vfxGO, Material mat,
                                   float startScale, float maxScale,
                                   float duration, float riseSpeed)
    {
        float elapsed = 0f;
        Color startColor = mat.color;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration); // 0 → 1

            // Expand
            float scale = Mathf.Lerp(startScale, maxScale, t);
            if (vfxGO != null)
                vfxGO.transform.localScale = Vector3.one * scale;

            // Rise upward (smoke drifts, flash stays put)
            if (vfxGO != null && riseSpeed > 0f)
                vfxGO.transform.position += Vector3.up * riseSpeed * Time.deltaTime;

            // Fade out alpha using a smooth ease-out curve
            float fadeT = 1f - Mathf.Sqrt(1f - (1f - t) * (1f - t)); // Ease-in fade
            Color c = startColor;
            c.a = Mathf.Lerp(startColor.a, 0f, fadeT);
            if (mat != null)
            {
                mat.color = c;
                // Dim emission along with alpha for the flash
                if (mat.IsKeywordEnabled("_EMISSION"))
                    mat.SetColor("_EmissionColor", c * (5f * (1f - t)));
            }

            yield return null;
        }

        if (vfxGO != null)
            Destroy(vfxGO);
    }
}
