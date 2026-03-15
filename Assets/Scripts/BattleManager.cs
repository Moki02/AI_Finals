using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Singleton manager that tracks all living units on each team and
/// provides queries for AI scripts to locate enemies and allies.
/// Does NOT spawn units — they are placed manually in the scene.
/// </summary>
public class BattleManager : MonoBehaviour
{
    // ─── Singleton ───────────────────────────────────────────────────────
    /// <summary>Global singleton instance.</summary>
    public static BattleManager Instance { get; private set; }

    // ─── Team Rosters ────────────────────────────────────────────────────
    /// <summary>All living units on the Green team.</summary>
    private readonly List<UnitStats> greenTeam = new List<UnitStats>();

    /// <summary>All living units on the Red team.</summary>
    private readonly List<UnitStats> redTeam = new List<UnitStats>();

    // ─── Lifecycle ───────────────────────────────────────────────────────

    /// <summary>Enforce singleton pattern; persist across scenes.</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // ─── Registration ────────────────────────────────────────────────────

    /// <summary>
    /// Called by <see cref="TeamHighlight.Start"/> to register a unit
    /// with its team roster.
    /// </summary>
    /// <param name="unit">The unit to register.</param>
    /// <param name="team">Which team the unit belongs to.</param>
    public void RegisterUnit(UnitStats unit, Team team)
    {
        List<UnitStats> roster = GetRoster(team);
        if (!roster.Contains(unit))
            roster.Add(unit);
    }

    /// <summary>
    /// Called by <see cref="UnitStats.Die"/> to remove a unit from
    /// its team roster when it is killed. After removing, checks whether
    /// the losing team has been fully eliminated and fires <see cref="OnTeamEliminated"/>.
    /// </summary>
    /// <param name="unit">The unit to unregister.</param>
    public void UnregisterUnit(UnitStats unit)
    {
        bool wasGreen = greenTeam.Remove(unit);
        bool wasRed   = redTeam.Remove(unit);

        // Fire the elimination event when a team reaches zero units
        if (wasGreen && greenTeam.Count == 0)
            OnTeamEliminated?.Invoke(Team.Green);
        else if (wasRed && redTeam.Count == 0)
            OnTeamEliminated?.Invoke(Team.Red);
    }

    /// <summary>
    /// Event fired when all units on a team have been defeated.
    /// The <see cref="Team"/> argument is the team that was eliminated
    /// (i.e. the other team has won).
    /// </summary>
    public event System.Action<Team> OnTeamEliminated;

    /// <summary>
    /// Returns true when the specified team has no living units remaining.
    /// </summary>
    /// <param name="team">The team to inspect.</param>
    /// <returns>True if the roster is empty.</returns>
    public bool IsTeamDefeated(Team team)
    {
        return GetRoster(team).Count == 0;
    }

    // ─── Queries ─────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the roster list for the given team.
    /// </summary>
    private List<UnitStats> GetRoster(Team team)
    {
        return team == Team.Green ? greenTeam : redTeam;
    }

    /// <summary>
    /// Returns the list of all living enemy units relative to
    /// the querying unit's team.
    /// </summary>
    /// <param name="myTeam">The team of the querying unit.</param>
    /// <returns>Live enemy roster.</returns>
    public List<UnitStats> GetEnemies(Team myTeam)
    {
        return myTeam == Team.Green ? redTeam : greenTeam;
    }

    /// <summary>
    /// Returns the list of all living allied units (including self)
    /// for the querying unit's team.
    /// </summary>
    /// <param name="myTeam">The team of the querying unit.</param>
    /// <returns>Live allied roster.</returns>
    public List<UnitStats> GetAllies(Team myTeam)
    {
        return GetRoster(myTeam);
    }

    /// <summary>
    /// Finds the nearest living enemy to the given world position.
    /// Returns null if no enemies remain.
    /// </summary>
    /// <param name="position">World-space position to measure from.</param>
    /// <param name="myTeam">The team of the querying unit.</param>
    /// <returns>Closest enemy <see cref="UnitStats"/>, or null.</returns>
    public UnitStats GetClosestEnemy(Vector3 position, Team myTeam)
    {
        List<UnitStats> enemies = GetEnemies(myTeam);
        UnitStats closest = null;
        float bestDist = float.MaxValue;

        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            // Purge destroyed references
            if (enemies[i] == null || enemies[i].isDead)
            {
                enemies.RemoveAt(i);
                continue;
            }

            float dist = Vector3.Distance(position, enemies[i].transform.position);
            if (dist < bestDist)
            {
                bestDist = dist;
                closest = enemies[i];
            }
        }

        return closest;
    }

    /// <summary>
    /// Finds the nearest living ally that has lost health.
    /// Useful for healer/support behaviour (not currently used
    /// since Monk is a tank, but kept for extensibility).
    /// </summary>
    /// <param name="position">World-space position to measure from.</param>
    /// <param name="myTeam">The team of the querying unit.</param>
    /// <returns>Closest injured ally, or null.</returns>
    public UnitStats GetClosestInjuredAlly(Vector3 position, Team myTeam)
    {
        List<UnitStats> allies = GetAllies(myTeam);
        UnitStats closest = null;
        float bestDist = float.MaxValue;

        foreach (UnitStats ally in allies)
        {
            if (ally == null || ally.isDead) continue;
            if (ally.health >= ally.maxHealth) continue; // Not injured

            float dist = Vector3.Distance(position, ally.transform.position);
            if (dist < bestDist)
            {
                bestDist = dist;
                closest = ally;
            }
        }

        return closest;
    }
}
