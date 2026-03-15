using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays a "Team X Wins" overlay on screen when all units on one team
/// have been eliminated. The Canvas, Panel, and Text are created entirely
/// in code at runtime — no prefab or scene setup is required.
///
/// Usage: Attach this component to any persistent GameObject in the scene
/// (e.g., the BattleManager GameObject). It will auto-wire with
/// <see cref="BattleManager.OnTeamEliminated"/> at Start.
/// </summary>
public class BattleUI : MonoBehaviour
{
    // ─── Runtime References (created in code) ────────────────────────────

    /// <summary>Root Canvas drawn on top of everything.</summary>
    private Canvas winCanvas;

    /// <summary>Background panel behind the text.</summary>
    private Image panelImage;

    /// <summary>Win message text element.</summary>
    private Text winText;

    // ─── Configuration ───────────────────────────────────────────────────
    [Header("Win UI Settings")]
    [Tooltip("Color of the win text for the Green team.")]
    public Color greenTeamColor = new Color(0.15f, 0.9f, 0.3f);

    [Tooltip("Color of the win text for the Red team.")]
    public Color redTeamColor = new Color(0.95f, 0.2f, 0.15f);

    [Tooltip("Font size of the win announcement text.")]
    public int fontSize = 72;

    // ─── Lifecycle ───────────────────────────────────────────────────────

    private void Start()
    {
        // Build the UI hierarchy in code
        BuildWinCanvas();

        // Subscribe to the BattleManager elimination event
        if (BattleManager.Instance != null)
        {
            BattleManager.Instance.OnTeamEliminated += OnTeamEliminated;
        }
        else
        {
            Debug.LogWarning("[BattleUI] BattleManager.Instance not found. " +
                             "Make sure BattleManager is in the scene and initialized first.");
        }
    }

    private void OnDestroy()
    {
        // Unsubscribe to prevent memory leaks if this object is destroyed
        if (BattleManager.Instance != null)
            BattleManager.Instance.OnTeamEliminated -= OnTeamEliminated;
    }

    // ─── Event Handler ───────────────────────────────────────────────────

    /// <summary>
    /// Invoked by <see cref="BattleManager.OnTeamEliminated"/> when a team
    /// has been fully wiped out. The opposing team is the winner.
    /// </summary>
    /// <param name="eliminatedTeam">The team that lost all its units.</param>
    private void OnTeamEliminated(Team eliminatedTeam)
    {
        // The winning team is the one that is NOT eliminated
        bool greenWins = eliminatedTeam == Team.Red;
        string teamName = greenWins ? "Green" : "Red";
        Color teamColor = greenWins ? greenTeamColor : redTeamColor;

        ShowWinMessage($"Team {teamName} Wins!", teamColor);
    }

    // ─── UI Builders ────────────────────────────────────────────────────

    /// <summary>
    /// Builds a full-screen semi-transparent canvas with centred text.
    /// The canvas starts hidden (alpha = 0) and is revealed via ShowWinMessage.
    /// </summary>
    private void BuildWinCanvas()
    {
        // ── Canvas ──────────────────────────────────────────────────────
        GameObject canvasGO = new GameObject("WinCanvas");
        winCanvas = canvasGO.AddComponent<Canvas>();
        winCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        winCanvas.sortingOrder = 100; // Render above everything else

        // Canvas Scaler for resolution independence
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGO.AddComponent<GraphicRaycaster>();

        // ── Semi-transparent background panel ───────────────────────────
        GameObject panelGO = new GameObject("WinPanel");
        panelGO.transform.SetParent(canvasGO.transform, false);

        panelImage = panelGO.AddComponent<Image>();
        panelImage.color = new Color(0f, 0f, 0f, 0.6f); // Dark translucent overlay

        // Stretch the panel to fill the entire canvas
        RectTransform panelRect = panelGO.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        // ── Win Text ─────────────────────────────────────────────────────
        GameObject textGO = new GameObject("WinText");
        textGO.transform.SetParent(panelGO.transform, false);

        winText = textGO.AddComponent<Text>();
        winText.text = "";
        winText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        winText.fontSize = fontSize;
        winText.fontStyle = FontStyle.Bold;
        winText.alignment = TextAnchor.MiddleCenter;
        winText.color = Color.white;

        // Add a text shadow for legibility
        Shadow shadow = textGO.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(4f, -4f);

        // Centre the text in the panel
        RectTransform textRect = textGO.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0.1f, 0.35f);
        textRect.anchorMax = new Vector2(0.9f, 0.65f);
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        // Hide the canvas until the battle ends
        winCanvas.enabled = false;
        panelImage.enabled = false;
        winText.enabled = false;
    }

    /// <summary>
    /// Reveals the win overlay with the appropriate message and colour.
    /// </summary>
    /// <param name="message">The full message to display (e.g. "Team Green Wins!").</param>
    /// <param name="color">Color to apply to the win text.</param>
    private void ShowWinMessage(string message, Color color)
    {
        if (winCanvas == null || winText == null) return;

        winText.text = message;
        winText.color = color;

        winCanvas.enabled  = true;
        panelImage.enabled = true;
        winText.enabled    = true;

        Debug.Log($"[BattleUI] Battle ended — {message}");
    }
}
