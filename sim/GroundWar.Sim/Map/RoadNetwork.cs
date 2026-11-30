using System.Numerics;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map;

/// <summary>
/// The map's roads and tracks as a graph, for vehicles (docs/systems/roads-for-vehicles.md). Every road point is a
/// node; roads meet where they share a point (within 2 m), as in the commanders' graph. A drive is planned as: across
/// country to a point on the road net, along the roads, and across country again to the goal, whichever way is
/// quickest at vehicle speeds. Small: one node per road point (a 20 km map has a few thousand).
/// </summary>
public sealed class RoadNetwork
{
    private readonly List<Vector2> _points = new();
    private readonly List<List<(int to, float cost)>> _edges = new();
    private readonly SparseBuckets<int> _byBucket;
    private const float BucketSize = 250f;

    public int NodeCount => _points.Count;
    public Vector2 Point(int i) => _points[i];

    public RoadNetwork(MapDef def, TerrainRules rules)
    {
        _byBucket = new SparseBuckets<int>(Math.Max(1, (int)MathF.Ceiling(def.Width / BucketSize)), Math.Max(1, (int)MathF.Ceiling(def.Height / BucketSize)));
        var merge = new Dictionary<(int, int), List<int>>();
        foreach (var road in def.Roads)
        {
            bool track = road.Kind.Equals("track", StringComparison.OrdinalIgnoreCase);
            float speed = track ? rules.VehicleTrackSpeedFactor : rules.VehicleRoadSpeedFactor;
            int prev = -1;
            foreach (var pt in road.Points)
            {
                var p = BattleMap.V(pt);
                int n = Node(p, merge);
                if (prev >= 0 && prev != n)
                {
                    float cost = Vector2.Distance(_points[prev], _points[n]) / speed;
                    _edges[prev].Add((n, cost));
                    _edges[n].Add((prev, cost));
                }
                prev = n;
            }
        }
    }

    private int Node(Vector2 p, Dictionary<(int, int), List<int>> merge)
    {
        var key = ((int)MathF.Floor(p.X / 2f), (int)MathF.Floor(p.Y / 2f));
        for (int dy = -1; dy <= 1; dy++)
        for (int dx = -1; dx <= 1; dx++)
            if (merge.TryGetValue((key.Item1 + dx, key.Item2 + dy), out var list))
                foreach (int i in list)
                    if (Vector2.DistanceSquared(_points[i], p) <= 4f) return i;
        int id = _points.Count;
        _points.Add(p);
        _edges.Add(new List<(int, float)>());
        if (!merge.TryGetValue(key, out var l)) merge[key] = l = new List<int>();
        l.Add(id);
        int bx = Math.Clamp((int)(p.X / BucketSize), 0, _byBucket.Width - 1), by = Math.Clamp((int)(p.Y / BucketSize), 0, _byBucket.Height - 1);
        _byBucket.GetOrAdd(bx, by).Add(id);
        return id;
    }

    /// <summary>Road points within <paramref name="reach"/> of <paramref name="p"/>, nearest first, at most <paramref name="max"/>.</summary>
    public List<int> NodesNear(Vector2 p, float reach, int max = 8)
    {
        var found = new List<(float d, int i)>();
        int r = (int)MathF.Ceiling(reach / BucketSize);
        int cx = (int)(p.X / BucketSize), cy = (int)(p.Y / BucketSize);
        for (int y = Math.Max(0, cy - r); y <= Math.Min(_byBucket.Height - 1, cy + r); y++)
        for (int x = Math.Max(0, cx - r); x <= Math.Min(_byBucket.Width - 1, cx + r); x++)
        {
            var b = _byBucket.Get(x, y);
            if (b == null) continue;
            foreach (int i in b)
            {
                float d = Vector2.DistanceSquared(_points[i], p);
                if (d <= reach * reach) found.Add((d, i));
            }
        }
        found.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.i.CompareTo(b.i));
        return found.Take(max).Select(f => f.i).ToList();
    }

    /// <summary>
    /// The quickest drive from <paramref name="from"/> to <paramref name="to"/> that uses the roads: the road points to
    /// drive through, in order (the vehicle goes across country to the first and from the last). Cost is in metres of
    /// open grass (distance divided by speed factor). Null when there are no roads in reach, or when driving straight
    /// across country is at least as quick.
    /// </summary>
    public (List<Vector2> points, float cost)? FindRoute(Vector2 from, Vector2 to, float reach)
    {
        if (_points.Count == 0) return null;
        var starts = NodesNear(from, reach);
        var ends = NodesNear(to, reach);
        if (starts.Count == 0 || ends.Count == 0) return null;
        float direct = Vector2.Distance(from, to);

        // Dijkstra from all the ways on at once; the ways off add their cross-country leg at the end.
        var exit = new Dictionary<int, float>();
        foreach (int e in ends) exit[e] = Vector2.Distance(_points[e], to);
        var dist = new Dictionary<int, float>();
        var prev = new Dictionary<int, int>();
        var open = new PriorityQueue<int, float>();
        foreach (int s in starts)
        {
            float d = Vector2.Distance(from, _points[s]);
            if (!dist.TryGetValue(s, out var old) || d < old) { dist[s] = d; prev[s] = -1; open.Enqueue(s, d); }
        }
        float best = direct;
        int bestEnd = -1;
        while (open.TryDequeue(out int n, out float d))
        {
            if (d > dist[n]) continue;
            if (d >= best) break; // nothing left can beat the best found (or driving straight there)
            if (exit.TryGetValue(n, out var off) && d + off < best) { best = d + off; bestEnd = n; }
            foreach (var (m, c) in _edges[n])
            {
                float nd = d + c;
                if (dist.TryGetValue(m, out var md) && md <= nd) continue;
                dist[m] = nd; prev[m] = n; open.Enqueue(m, nd);
            }
        }
        if (bestEnd < 0) return null;
        var path = new List<Vector2>();
        for (int n = bestEnd; n >= 0; n = prev[n]) path.Add(_points[n]);
        path.Reverse();
        return (path, best);
    }
}
