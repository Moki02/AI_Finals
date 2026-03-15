using UnityEngine;

/// <summary>
/// Enum defining the two opposing teams in the auto battler.
/// </summary>
public enum Team
{
    Green,
    Red
}

/// <summary>
/// Applies a team-coloured tint to all renderers on this unit using
/// <see cref="MaterialPropertyBlock"/> (avoids material instancing).
/// Also registers the unit with <see cref="BattleManager"/> on start.
/// </summary>
public class TeamHighlight : MonoBehaviour
{
    // ─── Inspector Fields ────────────────────────────────────────────────
    [Tooltip("Which team this unit belongs to.")]
    public Team team = Team.Green;

    // ─── Colour Definitions ──────────────────────────────────────────────
    /// <summary>Tint applied to Green team units.</summary>
    private static readonly Color GreenTint = new Color(0.2f, 1f, 0.3f, 1f);

    /// <summary>Tint applied to Red team units.</summary>
    private static readonly Color RedTint = new Color(1f, 0.25f, 0.2f, 1f);

    // ─── Lifecycle ───────────────────────────────────────────────────────

    /// <summary>
    /// Register with BattleManager and apply the team colour tint
    /// to every <see cref="Renderer"/> on this GameObject and its children.
    /// </summary>
    private void Start()
    {
        // Register this unit with the global battle manager
        UnitStats stats = GetComponent<UnitStats>();
        if (stats != null && BattleManager.Instance != null)
            BattleManager.Instance.RegisterUnit(stats, team);

        // Determine the correct colour for this team
        Color tint = (team == Team.Green) ? GreenTint : RedTint;

        // Apply colour via MaterialPropertyBlock to avoid duplicating materials
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        Renderer[] renderers = GetComponentsInChildren<Renderer>();

        foreach (Renderer rend in renderers)
        {
            rend.GetPropertyBlock(block);
            block.SetColor("_BaseColor", tint);   // URP Lit shader property
            block.SetColor("_Color", tint);        // Fallback for Standard shader
            rend.SetPropertyBlock(block);
        }
    }
}
