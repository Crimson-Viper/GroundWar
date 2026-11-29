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

    /// <summary>Fold the latest sightings into his enemy groups, and let old groups fade.</summary>
    internal void UpdateEnemyGroups(Battalion bn)
    {
        // Cluster the fresh sightings: anyone within merge range of a cluster joins it.
        var clusters = new List<(Vector2 Sum, int N, float Strength, int Mgs, int Tanks, float Seen, bool Sure)>();
        foreach (var k in Recent(bn))
        {
            var s = _b.GetSoldier(k.EnemyId);
            bool tank = s is { IsTank: true };
            float weight = tank ? Sr.TankWeight : k.IsMachineGun ? Sr.MachineGunWeight : 1f;
            int best = -1;
            float bestD = Sr.GroupMerge * Sr.GroupMerge;
            for (int i = 0; i < clusters.Count; i++)
            {
                float d = Vector2.DistanceSquared(clusters[i].Sum / clusters[i].N, k.LastPosition);
                if (d <= bestD) { bestD = d; best = i; }
            }
            bool sure = k.Confidence >= Sr.ConfirmedConfidence;
            if (best < 0) clusters.Add((k.LastPosition, 1, weight, k.IsMachineGun ? 1 : 0, tank ? 1 : 0, k.LastSeen, sure));
            else
            {
                var c = clusters[best];
                clusters[best] = (c.Sum + k.LastPosition, c.N + 1, c.Strength + weight, c.Mgs + (k.IsMachineGun ? 1 : 0), c.Tanks + (tank ? 1 : 0), MathF.Max(c.Seen, k.LastSeen), c.Sure || sure);
            }
        }
        // Each cluster updates the group it overlaps (the newest word replaces the old estimate), or starts one.
        foreach (var c in clusters)
        {
            var centre = c.Sum / c.N;
            var g = bn.EnemyGroups.Where(e => Vector2.Distance(e.Centre, centre) <= Sr.GroupMerge)
                .OrderBy(e => Vector2.Distance(e.Centre, centre)).FirstOrDefault();
            if (g == null) bn.EnemyGroups.Add(g = new EnemyGroup());
            if (g.LastSeen > c.Seen) continue;
            // Heard again where someone has already seen them: still confirmed, but only the sighting gives a strength.
            if (!c.Sure && g.Confirmed && c.Seen - g.LastSeen < Sr.SameTime) { g.LastSeen = c.Seen; continue; }
            g.Confirmed = c.Sure;
            g.Centre = centre;
            g.Men = c.N;
            g.Mgs = c.Mgs;
            g.Tanks = c.Tanks;
            g.Strength = c.Strength;
            g.LastSeen = c.Seen;
        }
        // Groups that now overlap merge; a group nobody has seen for a long time fades.
        for (int i = 0; i < bn.EnemyGroups.Count; i++)
            for (int j = bn.EnemyGroups.Count - 1; j > i; j--)
            {
                var a = bn.EnemyGroups[i];
                var b = bn.EnemyGroups[j];
                if (Vector2.Distance(a.Centre, b.Centre) > Sr.GroupMerge) continue;
                // The fresher picture wins; the older one is folded in only if it was seen at about the same time.
                var (keep, drop) = a.LastSeen >= b.LastSeen ? (a, b) : (b, a);
                if (keep.LastSeen - drop.LastSeen < Sr.SameTime)
                {
                    keep.Centre = (keep.Centre * keep.Men + drop.Centre * drop.Men) / MathF.Max(1, keep.Men + drop.Men);
                    keep.Men += drop.Men; keep.Mgs += drop.Mgs; keep.Tanks += drop.Tanks; keep.Strength += drop.Strength;
                    keep.Confirmed |= drop.Confirmed;
                }
                bn.EnemyGroups[i] = keep;
                bn.EnemyGroups.RemoveAt(j);
            }
        bn.EnemyGroups.RemoveAll(g => Time - g.LastSeen > Sr.GroupMemory);
        // A spot his own men are standing at and looking at, with nothing reported there for a while, is empty.
        for (int i = bn.EnemyGroups.Count - 1; i >= 0; i--)
        {
            var g = bn.EnemyGroups[i];
            if (Time - g.LastSeen < Sr.ClearAfter || !SeenEmpty(bn, g.Centre)) continue;
            bn.EnemyGroups.RemoveAt(i);
            Say(bn, $"Nothing found where {(g.Confirmed ? "" : "he suspected ")}{g.Men} enemy {(g.Confirmed ? "were last seen" : "were heard")}{Near(bn, g.Centre)}: struck off the map.");
        }
    }

    /// <summary>One of his own men is at the spot and can see it. (Own troops are always on his map.)</summary>
    private bool SeenEmpty(Battalion bn, Vector2 at)
    {
        foreach (var s in _b.Hash.Near(bn.Side, at, Sr.ClearRadius))
            if (s.IsEffective && !s.IsTank && Vector2.DistanceSquared(s.Position, at) <= Sr.ClearRadius * Sr.ClearRadius && !_b.Map.SightBlocked(s.Position, at))
                return true;
        return false;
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
                if (c.CommanderDown || !bn.Tasks.TryGetValue(c, out var t) || t.Kind is not (BattalionTaskKind.Hold or BattalionTaskKind.Reserve)) continue;
                if (c.State == CompanyState.Executing && c.Plan?.Kind != PlanKind.Defend) continue;
                float d = Vector2.Distance(c.Centroid, g.Centre);
                if (d > Sr.PatrolRange || d >= bestD) continue;
                // Patrols are for a quiet front: not from a company with enemy seen close in front of it lately.
                if (bn.EnemyGroups.Any(e => e.Confirmed && Time - e.LastSeen < Sr.PatrolQuiet && Vector2.Distance(e.Centre, c.Centroid) < Sr.PatrolRange)) continue;
                bestD = d; best = g; from = c;
            }
        }
        if (best == null || from == null) return;
        bn.LastPatrol = Time;
        best.PatrolledAt = Time;
        _b.SendOrder(from, new Order { Kind = OrderKind.Patrol, Objective = best.Centre, Radius = 25f });
        Say(bn, $"Sends a patrol from {from.Name} to look at {(best.Confirmed ? "where" : "the")} {best.Men} enemy {(best.Confirmed ? "were last seen" : "heard")}{Near(bn, best.Centre)}.");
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
