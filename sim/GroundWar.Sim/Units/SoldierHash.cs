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
    private static (int dx, int dy, float minDist)[]? _rings;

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
        foreach (var s in soldiers)
        {
            if (!s.IsActive) continue;
            int x = Math.Clamp((int)(s.Position.X / CellSize), 0, _w - 1), y = Math.Clamp((int)(s.Position.Y / CellSize), 0, _h - 1);
            if (s.IsTank) _tanks[(int)s.Side].Add((s, x, y));
            var list = _cells[(int)s.Side].GetOrAdd(x, y);
            if (list.Count == 0) _used.Add(list);
            list.Add(s);
        }
    }

    /// <summary>Active soldiers of a side within radius, roughly nearest first (ring by ring).</summary>
    public IEnumerable<Soldier> Near(Side side, Vector2 p, float radius)
    {
        var rings = Rings();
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

    private static (int, int, float)[] Rings()
    {
        if (_rings != null) return _rings;
        const int max = 40; // 800 m
        var list = new List<(int, int, float)>();
        for (int dy = -max; dy <= max; dy++)
        for (int dx = -max; dx <= max; dx++)
        {
            // closest possible distance between a point in the centre cell and a point in this cell
            float mx = MathF.Max(0, MathF.Abs(dx) - 1) * CellSize, my = MathF.Max(0, MathF.Abs(dy) - 1) * CellSize;
            list.Add((dx, dy, MathF.Sqrt(mx * mx + my * my)));
        }
        list.Sort((a, b) => a.Item3.CompareTo(b.Item3));
        return _rings = list.ToArray();
    }
}
