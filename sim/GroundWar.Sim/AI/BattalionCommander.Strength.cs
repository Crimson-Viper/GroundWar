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
        var clusters = new List<(Vector2 Sum, int N, float Strength, int Mgs, int Tanks, float Seen)>();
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
            if (best < 0) clusters.Add((k.LastPosition, 1, weight, k.IsMachineGun ? 1 : 0, tank ? 1 : 0, k.LastSeen));
            else
            {
                var c = clusters[best];
                clusters[best] = (c.Sum + k.LastPosition, c.N + 1, c.Strength + weight, c.Mgs + (k.IsMachineGun ? 1 : 0), c.Tanks + (tank ? 1 : 0), MathF.Max(c.Seen, k.LastSeen));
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
                }
                bn.EnemyGroups[i] = keep;
                bn.EnemyGroups.RemoveAt(j);
            }
        bn.EnemyGroups.RemoveAll(g => Time - g.LastSeen > Sr.GroupMemory);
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
            if (Vector2.DistanceSquared(g.Centre, p.Position) <= r * r) s += g.Strength;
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
