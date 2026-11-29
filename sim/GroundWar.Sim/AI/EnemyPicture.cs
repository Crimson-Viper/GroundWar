using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// A commander's picture of the enemy as groups (Core AI spec, "How commanders read local strength"): reports close
/// together are taken as one group with a centre, an estimated strength and when it was last seen; a group is
/// confirmed (seen) or suspected (heard); it keeps its last estimate after the reports go stale until it fades or a
/// spot his own men can see turns out empty. Battalion and company commanders both keep one, each from the reports
/// that reach him. See docs/systems/strength-map.md and docs/systems/patrols.md.
/// </summary>
public static class EnemyPicture
{
    /// <summary>Fold the latest sightings into the enemy groups, let old groups fade, and strike off groups at a spot
    /// his own men can see with nothing reported there for a while (<paramref name="cleared"/> is told of each).</summary>
    public static void Update(Battle battle, List<EnemyGroup> groups, IEnumerable<Contact> recent, Side own, Action<EnemyGroup>? cleared)
    {
        var Sr = battle.Rules.Strength;
        float Time = battle.Time;
        // Cluster the fresh sightings: anyone within merge range of a cluster joins it.
        var clusters = new List<(Vector2 Sum, int N, float Strength, int Mgs, int Tanks, float Seen, bool Sure)>();
        foreach (var k in recent)
        {
            var s = battle.GetSoldier(k.EnemyId);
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
            var g = groups.Where(e => Vector2.Distance(e.Centre, centre) <= Sr.GroupMerge)
                .OrderBy(e => Vector2.Distance(e.Centre, centre)).FirstOrDefault();
            if (g == null) groups.Add(g = new EnemyGroup());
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
        for (int i = 0; i < groups.Count; i++)
            for (int j = groups.Count - 1; j > i; j--)
            {
                var a = groups[i];
                var b = groups[j];
                if (Vector2.Distance(a.Centre, b.Centre) > Sr.GroupMerge) continue;
                // The fresher picture wins; the older one is folded in only if it was seen at about the same time.
                var (keep, drop) = a.LastSeen >= b.LastSeen ? (a, b) : (b, a);
                if (keep.LastSeen - drop.LastSeen < Sr.SameTime)
                {
                    keep.Centre = (keep.Centre * keep.Men + drop.Centre * drop.Men) / MathF.Max(1, keep.Men + drop.Men);
                    keep.Men += drop.Men; keep.Mgs += drop.Mgs; keep.Tanks += drop.Tanks; keep.Strength += drop.Strength;
                    keep.Confirmed |= drop.Confirmed;
                }
                groups[i] = keep;
                groups.RemoveAt(j);
            }
        groups.RemoveAll(g => Time - g.LastSeen > Sr.GroupMemory);
        // A spot his own men are standing at and looking at, with nothing reported there for a while, is empty.
        for (int i = groups.Count - 1; i >= 0; i--)
        {
            var g = groups[i];
            if (Time - g.LastSeen < Sr.ClearAfter || !SeenEmpty(battle, own, g.Centre)) continue;
            groups.RemoveAt(i);
            cleared?.Invoke(g);
        }
    }


    /// <summary>One of his own men is at the spot and can see it. (Own troops are always on a commander's map.)</summary>
    public static bool SeenEmpty(Battle battle, Side own, Vector2 at)
    {
        float r = battle.Rules.Strength.ClearRadius;
        foreach (var s in battle.Hash.Near(own, at, r))
            if (s.IsEffective && !s.IsTank && Vector2.DistanceSquared(s.Position, at) <= r * r && !battle.Map.SightBlocked(s.Position, at))
                return true;
        return false;
    }

    /// <summary>Weighted strength he believes is within <paramref name="radius"/> of a place: suspected groups count for less.</summary>
    public static float StrengthNear(Battle battle, List<EnemyGroup> groups, Vector2 at, float radius)
    {
        float s = 0f;
        foreach (var g in groups)
            if (Vector2.DistanceSquared(g.Centre, at) <= radius * radius) s += g.Strength * (g.Confirmed ? 1f : battle.Rules.Strength.SuspectedWeight);
        return s;
    }
}
