using System.Numerics;

namespace GroundWar.Sim.Map;

/// <summary>
/// 1 m walkability grid with A* pathfinding. Walls block movement; craters slow it (handled by the mover).
///
/// Built to scale to a 20 x 20 km map (400 million cells). Nothing in it is sized to the whole map:
/// <list type="bullet">
/// <item>Blocked cells live in 64 x 64 m tiles, one bit per cell (512 bytes a tile). A tile with nothing blocked in
/// it is never allocated, so open country costs nothing; only the tile directory (one reference per tile) is.</item>
/// <item>A* scratch (cost so far, parent, visit stamp) is paged in 64 x 64 pages, handed out only for the tiles a
/// search actually touches and reused by the next search. A search is capped by <see cref="MaxExpansions"/>, so
/// its scratch is bounded by that, not by the map.</item>
/// </list>
/// See docs/systems/map-and-cover.md, "Path finding".
/// </summary>
public sealed class NavGrid
{
    public const float CellSize = 1f;
    /// <summary>Tile edge in cells (64). Tiles are the unit of storage for blocked cells and for A* scratch.</summary>
    public const int TileSize = 1 << TileShift;
    private const int TileShift = 6;
    private const int TileMask = TileSize - 1;
    private const int TileCells = TileSize * TileSize;

    public int Width { get; }
    public int Height { get; }
    public int TilesX { get; }
    public int TilesY { get; }

    // One bit per cell, one ulong per 64-cell row of a tile. Null = nothing blocked in the tile.
    private readonly ulong[]?[] _tiles;

    // A* scratch, paged per tile and reused between searches.
    private sealed class ScratchPage
    {
        public readonly float[] G = new float[TileCells];
        public readonly int[] Parent = new int[TileCells];
        public readonly int[] Stamp = new int[TileCells];
    }
    private readonly List<ScratchPage> _pages = new();
    private int _pagesUsed;
    private readonly int[] _pageOfTile;      // which page a tile uses in the current search
    private readonly int[] _pageStampOfTile; // ...valid only if this equals _currentStamp
    private int _currentStamp;
    private readonly PriorityQueue<int, float> _open = new();

    public int MaxExpansions { get; set; } = 40000;

    // Answers to earlier searches (docs/systems/performance.md). The grid only changes while it is being built, so the
    // same start and goal always give the same path: a stuck tank asking again every few seconds for a way the search
    // can't find (40,000 squares searched each time) now gets the answer at once. Any change to the grid empties it.
    private readonly Dictionary<(Vector2 Start, Vector2 Goal, int Max), Vector2[]?> _found = new();
    private const int FoundLimit = 8192;

    /// <summary>Searches asked for, searches answered from <see cref="_found"/>, and squares expanded by the rest
    /// (read by the runner's --perf report).</summary>
    public long Searches { get; private set; }
    public long SearchesRemembered { get; private set; }
    public long Expansions { get; private set; }

    public NavGrid(float worldWidth, float worldHeight, IEnumerable<Wall> walls, float agentRadius)
    {
        Width = Math.Max(1, (int)MathF.Ceiling(worldWidth / CellSize));
        Height = Math.Max(1, (int)MathF.Ceiling(worldHeight / CellSize));
        TilesX = (Width + TileMask) >> TileShift;
        TilesY = (Height + TileMask) >> TileShift;
        _tiles = new ulong[TilesX * TilesY][];
        _pageOfTile = new int[TilesX * TilesY];
        _pageStampOfTile = new int[TilesX * TilesY];
        foreach (var w in walls) Rasterize(w, agentRadius);
    }

    private void Rasterize(Wall w, float agentRadius)
    {
        float r = w.Thickness * 0.5f + agentRadius;
        int x0 = Math.Max(0, (int)((MathF.Min(w.A.X, w.B.X) - r) / CellSize) - 1);
        int x1 = Math.Min(Width - 1, (int)((MathF.Max(w.A.X, w.B.X) + r) / CellSize) + 1);
        int y0 = Math.Max(0, (int)((MathF.Min(w.A.Y, w.B.Y) - r) / CellSize) - 1);
        int y1 = Math.Min(Height - 1, (int)((MathF.Max(w.A.Y, w.B.Y) + r) / CellSize) + 1);
        float r2 = r * r;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            if (Core.Geo.PointSegmentDistSq(CellCenter(x, y), w.A, w.B, out _) < r2)
                SetBlocked(x, y);
        }
    }

    private void SetBlocked(int x, int y)
    {
        if (_found.Count > 0) _found.Clear();
        ref var tile = ref _tiles[(y >> TileShift) * TilesX + (x >> TileShift)];
        tile ??= new ulong[TileSize];
        tile[y & TileMask] |= 1UL << (x & TileMask);
    }

    public void Block(int x, int y) { if (InBounds(x, y)) SetBlocked(x, y); }

    /// <summary>Block every cell in the rectangle (inclusive, clipped to the grid).</summary>
    public void BlockRect(int x0, int y0, int x1, int y1)
    {
        x0 = Math.Max(0, x0); y0 = Math.Max(0, y0);
        x1 = Math.Min(Width - 1, x1); y1 = Math.Min(Height - 1, y1);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
            SetBlocked(x, y);
    }

    public Vector2 CellCenter(int x, int y) => new((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

    public bool InBounds(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

    public bool IsBlocked(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return true;
        var tile = _tiles[(y >> TileShift) * TilesX + (x >> TileShift)];
        return tile != null && ((tile[y & TileMask] >> (x & TileMask)) & 1UL) != 0;
    }

    public bool IsWalkable(Vector2 p) => !IsBlocked((int)(p.X / CellSize), (int)(p.Y / CellSize));

    // ---------------------------------------------------------------- memory report (for tests and the docs)

    /// <summary>Tiles that hold at least one blocked cell.</summary>
    public int AllocatedTiles { get { int n = 0; foreach (var t in _tiles) if (t != null) n++; return n; } }

    /// <summary>A* scratch pages ever handed out (the most tiles any one search has touched).</summary>
    public int ScratchPages => _pages.Count;

    /// <summary>Rough bytes held: tile directory and per-tile search bookkeeping, blocked tiles, A* scratch pages.</summary>
    public long ApproxBytes =>
        (long)_tiles.Length * (8 + 4 + 4) + (long)AllocatedTiles * (TileSize * 8 + 24) + (long)_pages.Count * TileCells * 12;

    // ---------------------------------------------------------------- queries

    /// <summary>Nearest walkable spot to p (searches up to maxRadius metres). Returns p if already walkable.</summary>
    public Vector2 NearestWalkable(Vector2 p, float maxRadius = 6f)
    {
        int cx = (int)(p.X / CellSize), cy = (int)(p.Y / CellSize);
        if (!IsBlocked(cx, cy)) return p;
        int maxR = (int)MathF.Ceiling(maxRadius / CellSize);
        Vector2 best = p;
        float bestD = float.MaxValue;
        for (int r = 1; r <= maxR; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                if (IsBlocked(cx + dx, cy + dy)) continue;
                var c = CellCenter(cx + dx, cy + dy);
                float d = Vector2.DistanceSquared(c, p);
                if (d < bestD) { bestD = d; best = c; }
            }
            if (bestD < float.MaxValue) return best;
        }
        return p;
    }

    /// <summary>True if a soldier can walk in a straight line from a to b.</summary>
    public bool StraightLineClear(Vector2 a, Vector2 b)
    {
        float dist = Vector2.Distance(a, b);
        int steps = Math.Max(1, (int)(dist / (CellSize * 0.4f)));
        for (int i = 0; i <= steps; i++)
        {
            if (!IsWalkable(Vector2.Lerp(a, b, i / (float)steps))) return false;
        }
        return true;
    }

    /// <summary>A* path from start to goal as a list of waypoints (smoothed). Null if unreachable
    /// (or if the search gives up after <see cref="MaxExpansions"/> squares).</summary>
    public List<Vector2>? FindPath(Vector2 start, Vector2 goal)
    {
        Searches++;
        var key = (start, goal, MaxExpansions);
        if (_found.TryGetValue(key, out var known))
        {
            SearchesRemembered++;
            return known == null ? null : new List<Vector2>(known);
        }
        var path = Search(start, goal);
        if (_found.Count >= FoundLimit) _found.Clear();
        _found[key] = path?.ToArray();
        return path;
    }

    private List<Vector2>? Search(Vector2 start, Vector2 goal)
    {
        start = NearestWalkable(start);
        goal = NearestWalkable(goal);
        if (StraightLineClear(start, goal)) return new List<Vector2> { goal };

        int sx = (int)(start.X / CellSize), sy = (int)(start.Y / CellSize);
        int gx = (int)(goal.X / CellSize), gy = (int)(goal.Y / CellSize);
        if (IsBlocked(sx, sy) || IsBlocked(gx, gy)) return null;

        _currentStamp++;
        _pagesUsed = 0;
        _open.Clear();
        int startIdx = sy * Width + sx, goalIdx = gy * Width + gx;
        Visit(sx, sy, 0f, -1);
        _open.Enqueue(startIdx, Heuristic(sx, sy, gx, gy));
        int expansions = 0;
        bool found = false;
        while (_open.TryDequeue(out int idx, out float f))
        {
            if (idx == goalIdx) { found = true; break; }
            int x = idx % Width, y = idx / Width;
            var page = PageFor(x, y);
            float g = page.G[Local(x, y)];
            if (f - Heuristic(x, y, gx, gy) > g + 0.001f) continue; // stale queue entry
            if (++expansions > MaxExpansions) break;
            Expansions++;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (IsBlocked(nx, ny)) continue;
                if (dx != 0 && dy != 0 && (IsBlocked(x + dx, y) || IsBlocked(x, y + dy))) continue; // no corner cutting
                float ng = g + (dx != 0 && dy != 0 ? 1.41421f : 1f);
                var np = PageFor(nx, ny);
                int nl = Local(nx, ny);
                if (np.Stamp[nl] == _currentStamp && np.G[nl] <= ng) continue;
                np.Stamp[nl] = _currentStamp; np.G[nl] = ng; np.Parent[nl] = idx;
                _open.Enqueue(ny * Width + nx, ng + Heuristic(nx, ny, gx, gy));
            }
        }
        if (!found) return null;

        var cells = new List<Vector2>();
        for (int i = goalIdx; i != -1;)
        {
            int x = i % Width, y = i / Width;
            cells.Add(CellCenter(x, y));
            i = PageFor(x, y).Parent[Local(x, y)];
        }
        cells.Reverse();
        cells[^1] = goal;
        return Smooth(start, cells);
    }

    private static int Local(int x, int y) => ((y & TileMask) << TileShift) | (x & TileMask);

    /// <summary>The scratch page for the tile holding (x, y) in the current search, handing one out if the
    /// search hasn't touched that tile yet. Pages keep stale stamps from earlier searches; the stamp check
    /// in the search ignores them, so pages are never cleared.</summary>
    private ScratchPage PageFor(int x, int y)
    {
        int t = (y >> TileShift) * TilesX + (x >> TileShift);
        if (_pageStampOfTile[t] == _currentStamp) return _pages[_pageOfTile[t]];
        if (_pagesUsed == _pages.Count) _pages.Add(new ScratchPage());
        _pageOfTile[t] = _pagesUsed;
        _pageStampOfTile[t] = _currentStamp;
        return _pages[_pagesUsed++];
    }

    private void Visit(int x, int y, float g, int parent)
    {
        var page = PageFor(x, y);
        int l = Local(x, y);
        page.Stamp[l] = _currentStamp;
        page.G[l] = g;
        page.Parent[l] = parent;
    }

    private static float Heuristic(int x, int y, int gx, int gy)
    {
        int dx = Math.Abs(x - gx), dy = Math.Abs(y - gy);
        return (dx + dy) + (1.41421f - 2f) * Math.Min(dx, dy);
    }

    private List<Vector2> Smooth(Vector2 start, List<Vector2> cells)
    {
        var result = new List<Vector2>();
        Vector2 from = start;
        int i = 0;
        while (i < cells.Count)
        {
            int furthest = i;
            for (int j = cells.Count - 1; j > i; j--)
            {
                if (StraightLineClear(from, cells[j])) { furthest = j; break; }
            }
            result.Add(cells[furthest]);
            from = cells[furthest];
            i = furthest + 1;
        }
        return result;
    }
}
