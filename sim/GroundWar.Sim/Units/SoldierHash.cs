using System.Numerics;

namespace GroundWar.Sim.Units;

/// <summary>Soldiers bucketed into 20 m squares per side, rebuilt every tick, so "who is near me" doesn't
/// have to check all 2,000 men. Squares only get a list once a soldier has stood in them, and a rebuild only clears
/// the squares used last tick, so a 20 km map (a million squares) costs no more than a small one.</summary>
public sealed class SoldierHash
{
    public const float CellSize = 20f;
    private readonly int _w, _h;
    private readonly Map.SparseBuckets<Soldier>[] _cells; // [side]
    private readonly List<List<Soldier>> _used = new();    // squares filled at the last rebuild
    // Tanks (and their squares at the last rebuild) per side: few enough that AnyTankNear checks them one by one
    // instead of walking every square in the radius (docs/systems/performance.md).
    private readonly List<(Soldier Tank, int X, int Y)>[] _tanks = { new(), new() };
    private static readonly (int dx, int dy, float minDist)[] _rings;
    private static readonly int[] _ringIndex; // [(dy + 40) * 81 + dx + 40] = place of that square in _rings
    static SoldierHash() => (_rings, _ringIndex) = BuildRings();
    // Squares holding men of each side at the last rebuild, with where they are: a wide search (a man looking 400 m)
    // checks these rather than every square in the radius (docs/systems/performance.md).
    private readonly List<(int X, int Y, List<Soldier> Men)>[] _occupied = { new(), new() };

    public SoldierHash(float width, float height)
    {
        _w = (int)MathF.Ceiling(width / CellSize);
        _h = (int)MathF.Ceiling(height / CellSize);
        _w = Math.Max(1, _w); _h = Math.Max(1, _h);
        _cells = new[] { new Map.SparseBuckets<Soldier>(_w, _h), new Map.SparseBuckets<Soldier>(_w, _h) };
    }

    public void Rebuild(IReadOnlyList<Soldier> soldiers)
    {
        foreach (var c in _used) c.Clear();
        _used.Clear();
        _tanks[0].Clear(); _tanks[1].Clear();
        _occupied[0].Clear(); _occupied[1].Clear();
        foreach (var s in soldiers)
        {
            if (!s.IsActive) continue;
            int x = Math.Clamp((int)(s.Position.X / CellSize), 0, _w - 1), y = Math.Clamp((int)(s.Position.Y / CellSize), 0, _h - 1);
            if (s.IsTank) _tanks[(int)s.Side].Add((s, x, y));
            var list = _cells[(int)s.Side].GetOrAdd(x, y);
            if (list.Count == 0) { _used.Add(list); _occupied[(int)s.Side].Add((x, y, list)); }
            list.Add(s);
        }
    }

    /// <summary>Active soldiers of a side within radius, roughly nearest first (ring by ring).</summary>
    public IEnumerable<Soldier> Near(Side side, Vector2 p, float radius)
    {
        var rings = Rings();
        int squares = RingsWithin(radius);
        var occupied = _occupied[(int)side];
        // Fewer squares hold men of this side than there are squares in the radius: go through those instead, in
        // the same ring order, so the men come out in exactly the order the ring walk below gives.
        return occupied.Count < squares ? NearByOccupied(occupied, p, radius, squares) : NearByRings(rings, side, p, radius);
    }

    internal IEnumerable<Soldier> NearByRings((int dx, int dy, float minDist)[] rings, Side side, Vector2 p, float radius)
    {
        int cx = Math.Clamp((int)(p.X / CellSize), 0, _w - 1), cy = Math.Clamp((int)(p.Y / CellSize), 0, _h - 1);
        float r2 = radius * radius;
        var cells = _cells[(int)side];
        foreach (var (dx, dy, minDist) in rings)
        {
            if (minDist > radius) yield break;
            int x = cx + dx, y = cy + dy;
            if (x < 0 || y < 0 || x >= _w || y >= _h) continue;
            var list = cells.Get(x, y);
            if (list == null) continue;
            foreach (var s in list)
                if (Vector2.DistanceSquared(s.Position, p) <= r2) yield return s;
        }
    }

    private IEnumerable<Soldier> NearByOccupied(List<(int X, int Y, List<Soldier> Men)> occupied, Vector2 p, float radius, int squares)
    {
        int cx = Math.Clamp((int)(p.X / CellSize), 0, _w - 1), cy = Math.Clamp((int)(p.Y / CellSize), 0, _h - 1);
        float r2 = radius * radius;
        var index = _ringIndex;
        // The scratch list comes from a small pool and goes back when the caller stops (searches can be nested).
        var hits = _scratch.Count > 0 ? _scratch.Pop() : new List<(int Ring, List<Soldier> Men)>(64);
        try
        {
            foreach (var (x, y, men) in occupied)
            {
                int dx = x - cx, dy = y - cy;
                if (dx < -RingMax || dx > RingMax || dy < -RingMax || dy > RingMax) continue;
                int ring = index[(dy + RingMax) * RingSide + dx + RingMax];
                if (ring >= squares) continue;
                hits.Add((ring, men));
            }
            if (hits.Count > 1) hits.Sort(ByRing); // ring places are all different: same order as the ring walk
            for (int i = 0; i < hits.Count; i++)
                foreach (var s in hits[i].Men)
                    if (Vector2.DistanceSquared(s.Position, p) <= r2) yield return s;
        }
        finally
        {
            hits.Clear();
            _scratch.Push(hits);
        }
    }

    private readonly Stack<List<(int Ring, List<Soldier> Men)>> _scratch = new();
    private static readonly Comparison<(int Ring, List<Soldier> Men)> ByRing = (a, b) => a.Ring.CompareTo(b.Ring);

    /// <summary>How many squares at the start of the ring order the ring walk visits for this radius (it stops at
    /// the first whose nearest point is further than the radius).</summary>
    private static int RingsWithin(float radius)
    {
        var rings = Rings();
        int lo = 0, hi = rings.Length; // first ring with minDist > radius
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (rings[mid].minDist > radius) hi = mid; else lo = mid + 1;
        }
        return lo;
    }

    public bool AnyNear(Side side, Vector2 p, float radius, Soldier? except)
    {
        foreach (var s in Near(side, p, radius)) if (s != except) return true;
        return false;
    }

    /// <summary>Is an active tank of this side within radius? Gives exactly what walking <see cref="Near"/> and
    /// testing each man would (same squares, same distance test), but only looks at the side's tanks.</summary>
    public bool AnyTankNear(Side side, Vector2 p, float radius)
    {
        var tanks = _tanks[(int)side];
        if (tanks.Count == 0) return false;
        int cx = Math.Clamp((int)(p.X / CellSize), 0, _w - 1), cy = Math.Clamp((int)(p.Y / CellSize), 0, _h - 1);
        float r2 = radius * radius;
        const int max = 40; // as far as Rings() reaches
        foreach (var (t, x, y) in tanks)
        {
            int dx = Math.Abs(x - cx), dy = Math.Abs(y - cy);
            if (dx > max || dy > max) continue;
            float mx = MathF.Max(0, dx - 1) * CellSize, my = MathF.Max(0, dy - 1) * CellSize;
            if (MathF.Sqrt(mx * mx + my * my) > radius) continue; // Near stops before this square
            if (t.IsActive && Vector2.DistanceSquared(t.Position, p) <= r2) return true;
        }
        return false;
    }

    private const int RingMax = 40, RingSide = 2 * RingMax + 1;

    internal static (int dx, int dy, float minDist)[] Rings() => _rings;

    private static ((int dx, int dy, float minDist)[], int[]) BuildRings()
    {
        const int max = RingMax; // 800 m
        var list = new List<(int, int, float)>();
        for (int dy = -max; dy <= max; dy++)
        for (int dx = -max; dx <= max; dx++)
        {
            // closest possible distance between a point in the centre cell and a point in this cell
            float mx = MathF.Max(0, MathF.Abs(dx) - 1) * CellSize, my = MathF.Max(0, MathF.Abs(dy) - 1) * CellSize;
            list.Add((dx, dy, MathF.Sqrt(mx * mx + my * my)));
        }
        list.Sort((a, b) => a.Item3.CompareTo(b.Item3));
        var rings = list.ToArray();
        var index = new int[RingSide * RingSide];
        for (int i = 0; i < rings.Length; i++) index[(rings[i].Item2 + max) * RingSide + rings[i].Item1 + max] = i;
        return (rings, index);
    }
}
