using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Patrols (Core AI spec, "Patrols go to suspected contacts", Agreed 29 Nov 2026). Battalion asks a holding company to
/// go and look at a suspected contact or a faded enemy group. The company commander sends one squad, on "return fire
/// only" so it looks rather than starts a fight. It comes back to its post when it gets there, runs into the enemy,
/// loses a man, or takes too long. What it sees goes up the normal way, so the group is confirmed, or cleared because
/// the spot was seen empty. The front is never drawn: a patrol is only ever sent to a place, never along a line.
/// See docs/systems/patrols.md.
/// </summary>
public sealed partial class CompanyCommander
{
    private Data.PatrolRules Pr => _b.Rules.Patrol;

    /// <summary>Pick the squad to go: fit, not in a fight, not his reserve, nearest the place.</summary>
    private void SendPatrol(Company c, Vector2 target)
    {
        if (c.Patrol != null) return; // one patrol out at a time
        Group? best = null;
        float bestD = float.MaxValue;
        foreach (var g in c.Squads)
        {
            if (g.IsVehicles || g.Mortars != null || g.HasBroken || g.CountEffective < Pr.MinMen) continue;
            if (InAFight(g) || g == c.Defence?.Reserve || g == c.SupportSquad) continue;
            if (c.State == CompanyState.Executing && c.Plan?.Kind != PlanKind.Defend) continue;
            float d = Vector2.Distance(g.Centroid, target);
            if (d < bestD) { bestD = d; best = g; }
        }
        if (best == null)
        {
            _b.Note(c.HqGroup, $"{c.CommanderName}: no squad free to send on a patrol", LogKind.Key);
            return;
        }
        c.Patrol = new CompanyPatrol
        {
            Squad = best, Target = target, Post = best.HoldPosition, OldFireRule = best.FireRule,
            Started = Time, StrengthAtStart = best.CountEffective,
        };
        best.FireRule = FireRule.ReturnFire;
        _b.SendCompanyOrder(c, best, new Order { Kind = OrderKind.Advance, Objective = target, Radius = Pr.ArriveRadius, IsWaypoint = true });
        _b.Note(c.HqGroup, $"{c.CommanderName}: {best.Name} goes on patrol to look at the place battalion asked about, {bestD:0} m away", LogKind.Key);
    }

    /// <summary>Its men can see the enemy or are being shot at.</summary>
    private bool InAFight(Group g)
    {
        foreach (var m in g.Members)
            if (m.IsActive && (m.VisibleEnemies.Count > 0 || m.UnderFire(Time, _b.Rules.Ai.UnderFireWindow))) return true;
        return false;
    }

    /// <summary>Bring the patrol home when it has looked, met the enemy, lost a man, or taken too long.</summary>
    private void WatchPatrol(Company c)
    {
        var p = c.Patrol!;
        var g = p.Squad;
        if (p.Returning)
        {
            if (g.CountEffective == 0 || Vector2.Distance(g.Centroid, p.Post) <= Pr.ArriveRadius || Time - p.Started > Pr.TimeLimit * 2f)
                c.Patrol = null;
            return;
        }
        string? why = null;
        if (g.CountEffective == 0 || g.HasBroken) why = "is gone";
        else if (InAFight(g)) why = "has run into the enemy";
        else if (g.CountEffective < p.StrengthAtStart) why = "has lost a man";
        else if (Vector2.Distance(g.Centroid, p.Target) <= Pr.ArriveRadius + 5f) why = "has had a look";
        else if (Time - p.Started > Pr.TimeLimit) why = "is taking too long";
        if (why == null) return;
        g.FireRule = p.OldFireRule;
        p.Returning = true;
        if (g.CountEffective > 0 && !g.HasBroken)
            _b.SendCompanyOrder(c, g, new Order { Kind = OrderKind.Hold, Objective = p.Post, Radius = 15f });
        _b.Note(c.HqGroup, $"{c.CommanderName}: the patrol ({g.Name}) {why}; back to its post", LogKind.Key);
    }
}
