using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// How the battalion commander reads local strength (Core AI spec, "How commanders read local strength"). He groups
/// the sightings reaching his HQ into enemy groups, each with a centre, an estimated strength and when it was last
/// seen; a group he hasn't heard of for a while keeps its last estimate until it fades. From those he judges the enemy
/// at each key point against what he could send there, and attacks only when the odds clear his threshold. Each
/// failed attack on a place raises the threshold there and makes him wait longer. While an attack is going in he keeps
/// comparing, and calls it off if the odds fall below a floor.
/// See docs/systems/strength-map.md.
/// </summary>
public sealed partial class BattalionCommander
{
    private Data.StrengthRules Sr => _b.Rules.Strength;

    /// <summary>Fold the latest sightings into his enemy groups, and let old groups fade (see <see cref="EnemyPicture"/>).</summary>
    internal void UpdateEnemyGroups(Battalion bn)
    {
        EnemyPicture.Update(_b, bn.EnemyGroups, Recent(bn), bn.Side, g =>
            Say(bn, $"Nothing found where {(g.Confirmed ? "" : "he suspected ")}{g.Men} enemy {(g.Confirmed ? "were last seen" : "were heard")}{Near(bn, g.Centre)}: struck off the map."));
    }

    private string Near(Battalion bn, Vector2 at)
    {
        var p = bn.Points.OrderBy(k => Vector2.Distance(k.Position, at)).FirstOrDefault();
        return p != null && Vector2.Distance(p.Position, at) < p.Radius + 150f ? $" near {(p.IsHq ? (p == bn.OwnHq ? "HQ" : "the enemy HQ") : p.Name)}" : "";
    }

    /// <summary>"Go and look" (spec, Agreed 29 Nov 2026): every so often he sends a patrol to a suspected group, or to
    /// a confirmed one nobody has reported for a while, to confirm or clear it. The patrol comes from a company that is
    /// holding (never one attacking), the nearest in range; its commander sends one squad and calls it back after.</summary>
    internal void SendPatrols(Battalion bn)
    {
        if (Time - bn.LastPatrol < Sr.PatrolInterval || Time < Sr.PatrolInterval) return;
        EnemyGroup? best = null;
        Company? from = null;
        float bestD = float.MaxValue;
        foreach (var g in bn.EnemyGroups)
        {
            if (g.Confirmed && !g.Faded(Time, Sr.FadedAfter)) continue;
            if (Time - g.PatrolledAt < Sr.PatrolRepeat) continue;
            foreach (var c in bn.Companies)
            {
                float d = Vector2.Distance(c.Centroid, g.Centre);
                if (d > Sr.PatrolRange || d >= bestD || !CanPatrolFrom(bn, c)) continue;
                bestD = d; best = g; from = c;
            }
        }
        if (best == null || from == null) { PatrolUnseenGround(bn); return; }
        bn.LastPatrol = Time;
        best.PatrolledAt = Time;
        _b.SendOrder(from, new Order { Kind = OrderKind.Patrol, Objective = best.Centre, Radius = 25f });
        Say(bn, $"Sends a patrol from {from.Name} to look at {(best.Confirmed ? "where" : "the")} {best.Men} enemy {(best.Confirmed ? "were last seen" : "heard")}{Near(bn, best.Centre)}.");
    }

    /// <summary>Which companies may send a patrol now: holding or in reserve (not attacking), commander up, and no
    /// confirmed enemy seen close in front of them lately (patrols are for a quiet front).</summary>
    private bool CanPatrolFrom(Battalion bn, Company c)
    {
        if (c.CommanderDown || !bn.Tasks.TryGetValue(c, out var t) || t.Kind is not (BattalionTaskKind.Hold or BattalionTaskKind.Reserve)) return false;
        if (c.State == CompanyState.Executing && c.Plan?.Kind != PlanKind.Defend) return false;
        foreach (var e in bn.EnemyGroups)
            if (e.Confirmed && Time - e.LastSeen < Sr.PatrolQuiet && Vector2.Distance(e.Centre, c.Centroid) < Sr.PatrolRange) return false;
        return true;
    }

    /// <summary>"Patrols to ground nobody has seen" (spec): with no contact to look at, he sends a patrol to the patch of
    /// ground none of his men have had in view for longest (or ever), within reach of a quiet company, preferring
    /// ground towards the places he doesn't hold. Never along a line: always to one place.</summary>
    private void PatrolUnseenGround(Battalion bn)
    {
        if (!Sr.PatrolUnseen || bn.Seen == null) return;
        var seen = bn.Seen;
        // Where it matters: the key points he doesn't hold, and the enemy HQ.
        var goals = bn.Points.Where(p => p != bn.OwnHq && (!bn.Held.TryGetValue(p, out var h) || h != bn.Side)).Select(p => p.Position).ToList();
        Company? from = null;
        int bestCell = -1;
        float bestScore = float.MaxValue;
        foreach (var c in bn.Companies)
        {
            if (!CanPatrolFrom(bn, c)) continue;
            var cc = c.Centroid;
            int r = (int)MathF.Ceiling(Sr.PatrolRange / seen.CellSize);
            int cx = (int)(cc.X / seen.CellSize), cy = (int)(cc.Y / seen.CellSize);
            for (int y = Math.Max(0, cy - r); y <= Math.Min(seen.Height - 1, cy + r); y++)
            for (int x = Math.Max(0, cx - r); x <= Math.Min(seen.Width - 1, cx + r); x++)
            {
                int i = y * seen.Width + x;
                if (Time - seen.SeenAt[i] < Sr.UnseenAfter) continue;
                var p = seen.Centre(x, y);
                float d = Vector2.Distance(cc, p);
                if (d > Sr.PatrolRange || !_b.Map.Nav.IsWalkable(p)) continue;
                // Known enemy there is a matter for the group patrols, not this.
                if (bn.EnemyGroups.Any(e => Vector2.Distance(e.Centre, p) < Sr.PatrolRange * 0.5f)) continue;
                float goal = goals.Count == 0 ? 0f : goals.Min(gp => Vector2.Distance(gp, p));
                float score = goal + d;
                if (score >= bestScore) continue;
                bestScore = score; bestCell = i; from = c;
            }
        }
        if (from == null || bestCell < 0) return;
        var target = seen.Centre(bestCell % seen.Width, bestCell / seen.Width);
        bn.LastPatrol = Time;
        seen.SeenAt[bestCell] = Time; // he won't send another there while this one is out
        _b.SendOrder(from, new Order { Kind = OrderKind.Patrol, Objective = target, Radius = 25f });
        Say(bn, $"Sends a patrol from {from.Name} to look at ground nobody has seen{Near(bn, target)}.");
    }

    /// <summary>His men are always on his map (own troops are never hidden): the ground around each of them counts as
    /// seen now. A rough reach, not a sight line: a man is taken to see about this far round him.</summary>
    internal void UpdateSeenGround(Battalion bn)
    {
        if (!Sr.PatrolUnseen) return;
        var seen = bn.Seen ??= new SeenGround(_b.Map.Width, _b.Map.Height, Sr.SeenCell);
        float r = Sr.SeenRadius, r2 = r * r;
        foreach (var g in _b.Groups)
        {
            if (g.Side != bn.Side) continue;
            foreach (var m in g.Members)
            {
                if (!m.IsEffective) continue;
                var p = m.Position;
                int x0 = Math.Max(0, (int)((p.X - r) / seen.CellSize)), x1 = Math.Min(seen.Width - 1, (int)((p.X + r) / seen.CellSize));
                int y0 = Math.Max(0, (int)((p.Y - r) / seen.CellSize)), y1 = Math.Min(seen.Height - 1, (int)((p.Y + r) / seen.CellSize));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (Vector2.DistanceSquared(seen.Centre(x, y), p) <= r2) seen.SeenAt[y * seen.Width + x] = Time;
            }
        }
    }

    /// <summary>The enemy's strength at a key point, as he believes it: the groups he knows of there. At a place he
    /// believes the enemy holds (or the enemy HQ) he assumes at least a garrison, since the men he hasn't seen are
    /// still there (a careful man assumes more). A defender retaking a place he has just lost goes by what he has seen
    /// take it (<paramref name="assumeGarrison"/> false): the enemy there have not had time to dig in a garrison.</summary>
    internal float EnemyStrengthAt(Battalion bn, KeyPoint p, bool assumeGarrison = true)
    {
        float r = p.Radius + R.KeyPointRange + Sr.GroupMerge * 0.5f;
        float s = 0f;
        foreach (var g in bn.EnemyGroups)
            if (Vector2.DistanceSquared(g.Centre, p.Position) <= r * r) s += g.Strength * (g.Confirmed ? 1f : Sr.SuspectedWeight);
        if (assumeGarrison && (bn.Held.TryGetValue(p, out var held) && held == Battle.Enemy(bn.Side) || p.IsHq))
            s = MathF.Max(s, Sr.AssumedGarrison * MathF.Max(0.5f, 1f + Sr.PersonalityStep * (bn.Traits.Caution - 3)));
        return s;
    }

    /// <summary>What he could put against a key point: the fit men of these companies (as last reported), and the
    /// weight of his guns and mortars if he has them.</summary>
    private float OwnStrength(Battalion bn, IEnumerable<Company> companies)
    {
        float s = 0f;
        foreach (var c in companies) s += bn.NewsOf(c).Strength;
        if (_b.ArtilleryFor(bn.Side, FireKind.He) != null) s += Sr.ArtilleryWeight;
        if (_b.HasMortars(bn.Side, FireKind.He)) s += Sr.MortarWeight;
        return s;
    }

    /// <summary>The odds he wants before attacking this place: his personality's threshold, raised for every attack
    /// that has failed there.</summary>
    internal float Threshold(Battalion bn, KeyPoint p)
    {
        float t = Sr.AttackThreshold * MathF.Max(0.5f, 1f + Sr.PersonalityStep * (bn.Traits.Caution - bn.Traits.Aggression));
        int failed = bn.Failures.TryGetValue(p, out int n) ? n : 0;
        return t * (1f + Sr.FailureStep * failed);
    }

    /// <summary>How long he waits before trying a place again: longer after each failure there.</summary>
    private float RetryWait(Battalion bn, KeyPoint p) =>
        R.RetryDelay * (1f + (bn.Failures.TryGetValue(p, out int n) ? MathF.Max(0, n - 1) : 0));

    internal void CountFailure(Battalion bn, KeyPoint p)
    {
        bn.FailedAt[p] = Time;
        bn.Failures[p] = (bn.Failures.TryGetValue(p, out int n) ? n : 0) + 1;
    }

    /// <summary>Attacks keep checking: if the enemy at the place now outweighs the companies attacking it (as he hears
    /// it) by more than the floor allows, he calls it off and the companies pull back to hold.</summary>
    internal void CheckOdds(Battalion bn)
    {
        foreach (var grp in bn.Tasks.Where(kv => kv.Value.Kind == BattalionTaskKind.Attack && kv.Value.Point is { IsHq: false })
                     .GroupBy(kv => kv.Value.Point!).ToList())
        {
            var p = grp.Key;
            if (grp.All(kv => Time - kv.Value.Issued < Sr.OddsCheckAfter)) continue;
            float enemy = EnemyStrengthAt(bn, p);
            if (enemy <= 0f) continue;
            float own = OwnStrength(bn, grp.Select(kv => kv.Key));
            float floor = Sr.RetreatFloor * MathF.Max(0.5f, 1f + Sr.PersonalityStep * (bn.Traits.Caution - bn.Traits.Aggression));
            if (own / enemy >= floor) continue;
            CountFailure(bn, p);
            foreach (var (c, _) in grp)
            {
                _b.SendOrder(c, new Order { Kind = OrderKind.FallBack });
                bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Issued = Time };
            }
            Say(bn, $"The odds at {p.Name} have turned ({own:0} against {enemy:0}): calls off the attack, {string.Join(" and ", grp.Select(kv => kv.Key.Name))} to pull back.");
        }
    }
}
