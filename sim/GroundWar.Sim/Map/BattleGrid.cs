using System.Numerics;

namespace GroundWar.Sim.Map;

/// <summary>The battlefield split into squares, each scored for cover, visibility, height and who controls it.
/// Every AI layer can read it. Control is refreshed a few times a second.
///
/// Built to scale to a 20 x 20 km map (16 million 5 m squares). Nothing is worked out for the whole map up front:
/// the squares are grouped in chunks of 16 x 16 (80 m, lined up with the cover chunks), and a chunk's cover, height
/// and visibility are worked out the first time anything reads a square in it. Control is only kept for chunks that
/// have soldiers near them. See docs/systems/map-and-cover.md, "The battlefield grid".</summary>
public sealed class BattleGrid
{
    /// <summary>Squares per chunk edge (16, so a chunk is 80 m at the usual 5 m squares).</summary>
    public const int ChunkCells = 16;
    private const int ChunkArea = ChunkCells * ChunkCells;

    public float CellSize { get; }
    public int Width { get; }
    public int Height { get; }
    /// <summary>Best cover in the square, 0..1 (the map's own cover points, woods and crops; not foxholes dug later).</summary>
    public Layer Cover { get; }
    /// <summary>How open the view from this square is, 0 (boxed in) .. 1 (open field). Smoke is ignored.</summary>
    public Layer Visibility { get; }
    /// <summary>Ground height in metres at the middle of the square.</summary>
    public Layer GroundHeight { get; }
    /// <summary>-1 = Blue controls, +1 = Red controls, 0 = contested or empty.</summary>
    public Layer Control { get; }

    /// <summary>Chunks whose cover and height have been worked out, and whose visibility has (for the memory checks).</summary>
    public int StaticChunksBuilt { get; private set; }
    public int VisibilityChunksBuilt { get; private set; }
    /// <summary>Chunks holding control values after the last refresh.</summary>
    public int ControlChunksInUse => _controlTouched.Count;

    private readonly BattleMap _map;
    private readonly int _chunksX, _chunksY;
    private readonly float[]?[] _cover, _height, _visibility, _control;
    private readonly List<int> _controlTouched = new();
    private readonly int[] _controlStamp;
    private int _controlUpdate;

    /// <summary>One score per square, read like an array: <c>grid.Cover[grid.IndexOf(p)]</c>. Reading a square works
    /// out its chunk if that hasn't been done yet.</summary>
    public sealed class Layer
    {
        private readonly BattleGrid _g;
        private readonly Func<int, float[]?> _chunk;
        internal Layer(BattleGrid g, Func<int, float[]?> chunk) { _g = g; _chunk = chunk; }
        public int Length => _g.Width * _g.Height;
        public float this[int i]
        {
            get
            {
                int x = i % _g.Width, y = i / _g.Width;
                var c = _chunk((y / ChunkCells) * _g._chunksX + x / ChunkCells);
                return c == null ? 0f : c[(y % ChunkCells) * ChunkCells + x % ChunkCells];
            }
        }
    }

    public BattleGrid(BattleMap map, float cellSize = 5f)
    {
        _map = map;
        CellSize = cellSize;
        Width = Math.Max(1, (int)MathF.Ceiling(map.Width / cellSize));
        Height = Math.Max(1, (int)MathF.Ceiling(map.Height / cellSize));
        _chunksX = (Width + ChunkCells - 1) / ChunkCells;
        _chunksY = (Height + ChunkCells - 1) / ChunkCells;
        int n = _chunksX * _chunksY;
        _cover = new float[n][];
        _height = new float[n][];
        _visibility = new float[n][];
        _control = new float[n][];
        _controlStamp = new int[n];
        Cover = new Layer(this, c => { EnsureStatic(c); return _cover[c]; });
        GroundHeight = new Layer(this, c => { EnsureStatic(c); return _height[c]; });
        Visibility = new Layer(this, c => { EnsureVisibility(c); return _visibility[c]; });
        Control = new Layer(this, c => _control[c]);
    }

    public Vector2 CellCenter(int x, int y) => new((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

    public int IndexOf(Vector2 p)
    {
        int x = (int)(p.X / CellSize), y = (int)(p.Y / CellSize);
        if (x < 0 || y < 0 || x >= Width || y >= Height) return -1;
        return y * Width + x;
    }

    /// <summary>Cover and height for one chunk: the best of the map's cover points in each square, at least 0.45 in
    /// woods and 0.15 in crops. Foxholes are left out so the answer never depends on when it was worked out.</summary>
    private void EnsureStatic(int chunk)
    {
        if (_cover[chunk] != null) return;
        var cover = new float[ChunkArea];
        var height = new float[ChunkArea];
        int cx = chunk % _chunksX, cy = chunk / _chunksX;
        int x0 = cx * ChunkCells, y0 = cy * ChunkCells;
        var points = new List<CoverPoint>();
        float pad = CellSize; // a little extra; each point is placed by IndexOf, exactly as before
        _map.MapCoverIn(x0 * CellSize - pad, y0 * CellSize - pad, (x0 + ChunkCells) * CellSize + pad, (y0 + ChunkCells) * CellSize + pad, points);
        foreach (var cp in points)
        {
            int idx = IndexOf(cp.Position);
            if (idx < 0) continue;
            int x = idx % Width, y = idx / Width;
            if (x / ChunkCells != cx || y / ChunkCells != cy) continue;
            int li = (y - y0) * ChunkCells + (x - x0);
            cover[li] = MathF.Max(cover[li], cp.Strength);
        }
        var terrain = _map.Terrain;
        for (int ly = 0; ly < ChunkCells; ly++)
        for (int lx = 0; lx < ChunkCells; lx++)
        {
            int x = x0 + lx, y = y0 + ly;
            if (x >= Width || y >= Height) continue;
            var c = CellCenter(x, y);
            int li = ly * ChunkCells + lx;
            height[li] = terrain.HeightAt(c);
            // Woods are cover everywhere in them; crops only hide a man who keeps low.
            var kind = terrain.KindAt(c);
            if (kind == GroundKind.Woods) cover[li] = MathF.Max(cover[li], 0.45f);
            else if (kind == GroundKind.Crops) cover[li] = MathF.Max(cover[li], 0.15f);
        }
        _cover[chunk] = cover;
        _height[chunk] = height;
        StaticChunksBuilt++;
    }

    /// <summary>Visibility for one chunk: 16 sight lines 150 m long from each square, the share not blocked by walls,
    /// hedgerows, crests or woods (smoke ignored).</summary>
    private void EnsureVisibility(int chunk)
    {
        if (_visibility[chunk] != null) return;
        var vis = new float[ChunkArea];
        int x0 = (chunk % _chunksX) * ChunkCells, y0 = (chunk / _chunksX) * ChunkCells;
        const int rays = 16;
        const float rayLength = 150f;
        for (int ly = 0; ly < ChunkCells; ly++)
        for (int lx = 0; lx < ChunkCells; lx++)
        {
            int x = x0 + lx, y = y0 + ly;
            if (x >= Width || y >= Height) continue;
            var c = CellCenter(x, y);
            int open = 0;
            for (int r = 0; r < rays; r++)
            {
                float a = MathF.Tau * r / rays;
                var end = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * rayLength;
                if (!_map.StaticSightBlocked(c, end)) open++;
            }
            vis[ly * ChunkCells + lx] = open / (float)rays;
        }
        _visibility[chunk] = vis;
        VisibilityChunksBuilt++;
    }

    /// <summary>Recompute control from where the fighting soldiers stand. Only the chunks near soldiers hold values;
    /// last time's chunks are cleared or dropped, so the cost follows the soldiers, not the map.</summary>
    public void UpdateControl(IEnumerable<(Vector2 pos, int sign)> soldiers, float radius = 30f)
    {
        _controlUpdate++;
        foreach (int c in _controlTouched) Array.Clear(_control[c]!);
        var inUse = new List<int>();
        int reach = (int)MathF.Ceiling(radius / CellSize);
        foreach (var (pos, sign) in soldiers)
        {
            int cx = (int)(pos.X / CellSize), cy = (int)(pos.Y / CellSize);
            for (int y = Math.Max(0, cy - reach); y <= Math.Min(Height - 1, cy + reach); y++)
            for (int x = Math.Max(0, cx - reach); x <= Math.Min(Width - 1, cx + reach); x++)
            {
                float d = Vector2.Distance(CellCenter(x, y), pos);
                if (d > radius) continue;
                int chunk = (y / ChunkCells) * _chunksX + x / ChunkCells;
                var arr = _control[chunk] ??= new float[ChunkArea];
                if (_controlStamp[chunk] != _controlUpdate) { _controlStamp[chunk] = _controlUpdate; inUse.Add(chunk); }
                arr[(y % ChunkCells) * ChunkCells + x % ChunkCells] += sign * (1f - d / radius) * 0.35f;
            }
        }
        foreach (int c in _controlTouched)
            if (_controlStamp[c] != _controlUpdate) _control[c] = null; // nobody near any more
        _controlTouched.Clear();
        _controlTouched.AddRange(inUse);
        foreach (int c in inUse)
        {
            var arr = _control[c]!;
            for (int k = 0; k < arr.Length; k++) arr[k] = Math.Clamp(arr[k], -1f, 1f);
        }
    }
}
