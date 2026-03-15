using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space health bar that floats above a unit's head.
///
/// Positioning: Instead of a fixed offset, the bar reads the highest point
/// of all the unit's renderers after Start() initialises them, then adds
/// a small padding margin on top. This guarantees the bar is above the
/// head regardless of the unit's pivot, scale, or model size.
///
/// Visual style:
///   - Background is always solid red.
///   - Fill layer is always solid green.
///   - As the unit loses HP the green fill shrinks left, revealing the
///     red background — no colour morphing.
///
/// Hidden by default; becomes visible once the unit first takes damage.
/// Billboards toward the main camera every frame.
/// </summary>
public class HealthBarUI : MonoBehaviour
{
    // ─── Configuration ───────────────────────────────────────────────────
    [Header("Health Bar Layout")]
    [Tooltip("Extra world-space gap above the top of the unit's mesh.")]
    public float marginAboveHead = 0.25f;

    [Tooltip("Width of the health bar in world units.")]
    public float barWidth = 2.0f;

    [Tooltip("Height (thickness) of the health bar in world units.")]
    public float barHeight = 0.24f;

    [Tooltip("World-space scale of the canvas quad. Lower = smaller bar text/elements.")]
    public float canvasScale = 0.02f;

    // ─── Runtime References ──────────────────────────────────────────────
    private Canvas     canvas;
    private Image      fillImage;
    private Image      backgroundImage;
    private Transform  canvasTransform;
    private bool       isVisible = false;

    // ─── Lifecycle ───────────────────────────────────────────────────────

    /// <summary>
    /// Build the bar hierarchy in Awake so it exists, but position it
    /// at origin for now. Real positioning happens in Start() once all
    /// SkinnedMeshRenderers are initialised and have valid bounds.
    /// </summary>
    private void Awake()
    {
        CreateHealthBar();
        canvas.gameObject.SetActive(false); // Hidden until first damage
    }

    /// <summary>
    /// Compute the top of the unit's mesh and reposition the bar above it.
    /// Runs one frame after Awake so all renderers have valid bounds.
    /// </summary>
    private void Start()
    {
        PositionAboveHead();
    }

    /// <summary>
    /// Billboard the health bar canvas toward the main camera each frame.
    /// </summary>
    private void LateUpdate()
    {
        if (!isVisible || canvas == null) return;

        Camera cam = Camera.main;
        if (cam != null)
            canvas.transform.forward = cam.transform.forward;
    }

    // ─── Public API ──────────────────────────────────────────────────────

    /// <summary>
    /// Makes the health bar visible (if not already) and resizes the
    /// green fill to reflect the current health percentage.
    /// Called by <see cref="UnitStats.TakeDamage"/>.
    /// </summary>
    /// <param name="currentHealth">Current HP after damage.</param>
    /// <param name="maxHealth">Maximum HP for percentage calculation.</param>
    public void ShowAndUpdate(float currentHealth, float maxHealth)
    {
        if (!isVisible)
        {
            canvas.gameObject.SetActive(true);
            isVisible = true;
        }

        // Resize fill amount and lerp colour from green (full) → red (empty)
        float ratio = Mathf.Clamp01(currentHealth / maxHealth);
        fillImage.fillAmount = ratio;
        fillImage.color = Color.Lerp(Color.red, Color.green, ratio);
    }

    // ─── Private Helpers ─────────────────────────────────────────────────

    /// <summary>
    /// Measures all renderers on this GameObject and its children to find
    /// the world-space highest Y point, then positions the canvas that many
    /// units up (plus <see cref="marginAboveHead"/> padding), converted to
    /// local space so it works regardless of the unit's own scale.
    /// </summary>
    private void PositionAboveHead()
    {
        if (canvasTransform == null) return;

        float worldTopY = float.MinValue;
        bool  foundAny  = false;

        // Check both SkinnedMeshRenderer (characters) and MeshRenderer (props)
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            // Skip the health bar's own canvas renderer
            if (r.transform.IsChildOf(canvasTransform)) continue;

            float top = r.bounds.max.y;
            if (top > worldTopY)
            {
                worldTopY = top;
                foundAny  = true;
            }
        }

        if (!foundAny)
        {
            // Fallback: use a generous fixed offset if no renderers are found
            worldTopY = transform.position.y + 2.5f;
        }

        // Convert world Y to a local Y offset relative to this transform
        // accounting for the unit's own scale
        float worldOffset    = (worldTopY - transform.position.y) + marginAboveHead;
        float localYOffset   = worldOffset / transform.lossyScale.y;

        canvasTransform.localPosition = new Vector3(0f, localYOffset, 0f);
    }

    /// <summary>
    /// Builds the Canvas → Background (red) → Fill (green) hierarchy in code.
    /// The canvas starts at the origin; <see cref="PositionAboveHead"/> moves it.
    /// </summary>
    private void CreateHealthBar()
    {
        // ── Root: World-space Canvas ────────────────────────────────────
        GameObject canvasGO = new GameObject("HealthBarCanvas");
        canvasGO.transform.SetParent(transform);
        canvasGO.transform.localPosition = Vector3.zero; // Positioned later in Start()
        canvasGO.transform.localRotation = Quaternion.identity;

        // Scale converts rect units to world units (1 rect-unit = canvasScale world-units)
        canvasGO.transform.localScale = Vector3.one * canvasScale;
        canvasTransform = canvasGO.transform;

        canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        // Resize the RectTransform to the desired world dimensions
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(barWidth * 100f, barHeight * 100f);

        // ── Background — always solid red ───────────────────────────────
        GameObject bgGO = new GameObject("Background");
        bgGO.transform.SetParent(canvasGO.transform, false);

        backgroundImage = bgGO.AddComponent<Image>();
        backgroundImage.color = new Color(0.15f, 0.15f, 0.15f, 0.85f); // Dark grey background

        RectTransform bgRect = bgGO.GetComponent<RectTransform>();
        bgRect.anchorMin        = Vector2.zero;
        bgRect.anchorMax        = Vector2.one;
        bgRect.sizeDelta        = Vector2.zero;
        bgRect.anchoredPosition = Vector2.zero;

        // ── Fill — always solid green, shrinks with health ──────────────
        GameObject fillGO = new GameObject("Fill");
        fillGO.transform.SetParent(canvasGO.transform, false);

        fillImage = fillGO.AddComponent<Image>();
        fillImage.color      = Color.green; // Will be lerped in ShowAndUpdate
        fillImage.type       = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.fillAmount = 1f; // Starts at 100% (full green, red hidden)

        RectTransform fillRect = fillGO.GetComponent<RectTransform>();
        fillRect.anchorMin        = Vector2.zero;
        fillRect.anchorMax        = Vector2.one;
        fillRect.sizeDelta        = Vector2.zero;
        fillRect.anchoredPosition = Vector2.zero;
    }
}
