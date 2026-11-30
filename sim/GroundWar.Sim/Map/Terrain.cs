using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map;

/// <summary>What grows on a square of ground.</summary>
public enum GroundKind : byte { Open, Woods, Crops }

/// <summary>A single tree: something to get behind.</summary>
public readonly record struct Tree(Vector2 Position, float Radius, float HeightMetres);

/// <summary>
/// The shape of the ground and what grows on it: height (hills, ridges, hollows), woods and standing crops.
/// Kept as a grid of 4 m squares built once from the map file. A crest hides what is behind it from eyes and
/// bullets alike; woods hide men from view after a few tens of metres but don't stop a bullet.
/// See docs/systems/terrain.md.
/// </summary>
public sealed class Terrain
{
    public const float CellSize = 4f;
    /// <summary>Height of a man's eyes (and of the top of the man being looked at) above the ground.</summary>
    public const float EyeHeight = 1.5f;

    public int Width { get; }
    public int Height { get; }
    /// <summary>True if the whole map is level (then none of the height sums are done).</summary>
    public bool Flat { get; }
    public bool HasWoods { get; }
    public bool HasCrops { get; }
    public float MinHeight { get; }
    public float MaxHeight { get; }
    /// <summary>True if there is any tree on the map (woods, or single trees from the map file).</summary>
    public bool HasTrees { get; }

    /// <summary>Every tree on the map, in a fixed order (woods squares row by row, then the map file's single trees).
    /// Built the first time it is asked for. For drawing and tests on battle-sized maps: on a 20 km map this is
    /// millions of trees, so the sim itself never calls it and uses <see cref="TreesIn"/> / <see cref="BehindTree"/>,
    /// which make trees only for the 80 m chunks they look at.</summary>
    public IReadOnlyList<Tree> Trees => _allTrees ??= BuildAllTrees();

    /// <summary>Trees are made per chunk of 20 x 20 terrain squares (80 m), the first time anything looks there.</summary>
    public const int TreeChunkCells = 20;
    /// <summary>Tree chunks made so far (for the memory checks).</summary>
    public int TreeChunksBuilt { get; private set; }

    private readonly float[] _h;          // (Width+1) x (Height+1) corner heights
    private readonly GroundKind[] _kind;  // Width x Height
    private readonly bool _spawnTrees;
    private readonly int _chunksX, _chunksY;
    private readonly TreeChunk?[] _treeChunks;
    private readonly List<(int Index, Tree Tree)> _singleTrees = new();   // from the map file, in file order
    private readonly Dictionary<int, List<int>> _singleTreesByCell = new(); // terrain square -> indexes into _singleTrees
    private List<Tree>? _allTrees;

    /// <summary>The trees of one 80 m chunk, grouped by terrain square: the trees of square (x, y) are
    /// Trees[CellStart[i]..CellStart[i+1]) where i is the square's index inside the chunk.</summary>
    private sealed class TreeChunk
    {
        public Tree[] Trees = Array.Empty<Tree>();
        public long[] Keys = Array.Empty<long>();
        public readonly int[] CellStart = new int[TreeChunkCells * TreeChunkCells + 1];
    }
    private readonly float _mapW, _mapH;
    private readonly TerrainRules _r;

    /// <param name="spawnTrees">False skips placing the woodland trees (the map bake only needs heights and
    /// ground kinds, and on a 20 km map the trees run to millions).</param>
    public Terrain(MapDef def, TerrainRules rules, bool spawnTrees = true)
    {
        _r = rules;
        _mapW = def.Width; _mapH = def.Height;
        Width = Math.Max(1, (int)MathF.Ceiling(def.Width / CellSize));
        Height = Math.Max(1, (int)MathF.Ceiling(def.Height / CellSize));
        _h = new float[(Width + 1) * (Height + 1)];
        _kind = new GroundKind[Width * Height];
        _spawnTrees = spawnTrees;
        _chunksX = (Width + TreeChunkCells - 1) / TreeChunkCells;
        _chunksY = (Height + TreeChunkCells - 1) / TreeChunkCells;
        _treeChunks = new TreeChunk?[spawnTrees ? _chunksX * _chunksY : 0];

        // Each hill and ridge only touches the corners inside its own reach, so the cost grows with the size of
        // the features, not (map size x number of features). This is what lets a 20 km map with hundreds of hills
        // build in seconds (docs/systems/map-bake.md).
        float min = 0f, max = 0f;
        if (def.Hills.Count > 0 || def.Ridges.Count > 0)
        {
            foreach (var hill in def.Hills)
            {
                var c = BattleMap.V(hill.Center);
                AddBump(c.X - hill.Radius, c.Y - hill.Radius, c.X + hill.Radius, c.Y + hill.Radius,
                    p => Bump(Vector2.Distance(p, c), hill.Radius) * hill.Height);
            }
            foreach (var r in def.Ridges)
            {
                Vector2 a = BattleMap.V(r.A), b = BattleMap.V(r.B);
                AddBump(MathF.Min(a.X, b.X) - r.Width, MathF.Min(a.Y, b.Y) - r.Width,
                    MathF.Max(a.X, b.X) + r.Width, MathF.Max(a.Y, b.Y) + r.Width,
                    p => Bump(MathF.Sqrt(Geo.PointSegmentDistSq(p, a, b, out _)), r.Width) * r.Height);
            }
            foreach (float h in _h) { min = MathF.Min(min, h); max = MathF.Max(max, h); }
        }
        MinHeight = min; MaxHeight = max;
        Flat = max - min < 0.05f;

        foreach (var area in def.Areas)
        {
            var kind = area.Kind.ToLowerInvariant() switch
            {
                "woods" or "wood" or "forest" => GroundKind.Woods,
                "crops" or "wheat" or "grass" => GroundKind.Crops,
                _ => GroundKind.Open,
            };
            if (kind == GroundKind.Open || area.Points.Count < 3) continue;
            var pts = area.Points.Select(BattleMap.V).ToArray();
            float x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
            for (int y = Math.Max(0, (int)(y0 / CellSize)); y <= Math.Min(Height - 1, (int)(y1 / CellSize)); y++)
            for (int x = Math.Max(0, (int)(x0 / CellSize)); x <= Math.Min(Width - 1, (int)(x1 / CellSize)); x++)
                if (InPolygon(new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize), pts))
                    _kind[y * Width + x] = kind;
        }

        foreach (var k in _kind)
        {
            if (k == GroundKind.Woods) HasWoods = true;
            else if (k == GroundKind.Crops) HasCrops = true;
        }

        // Trees: one or two to each square of woods, always in the same places for the same map (the sim and the
        // picture must agree, and a replay must find them where they were). Woodland trees are a pure function of
        // the square they stand in, so they are made per 80 m chunk only when something looks there
        // (EnsureChunk). Single trees from the map file are few and are just filed by square here.
        if (spawnTrees)
            foreach (var t in def.Trees)
            {
                var p = BattleMap.V(t);
                if (p.X < 0 || p.Y < 0 || p.X >= _mapW || p.Y >= _mapH) continue;
                int cell = CellIndex(p);
                if (!_singleTreesByCell.TryGetValue(cell, out var list)) _singleTreesByCell[cell] = list = new List<int>();
                list.Add(_singleTrees.Count);
                _singleTrees.Add((_singleTrees.Count, new Tree(p, 0.4f, 9f)));
            }
        HasTrees = spawnTrees && (HasWoods || _singleTrees.Count > 0);
    }

    /// <summary>Sort key for a tree that gives the same order as the old whole-map tree list: woods trees by
    /// square (row by row) then by number within the square, then single trees in map-file order.</summary>
    private long WoodsKey(int cellIndex, int i) => (long)cellIndex * 2 + i;
    private long SingleKey(int index) => (long)Width * Height * 2 + index;

    /// <summary>The woodland trees of one terrain square (none if it isn't woods).</summary>
    private void WoodsTreesOf(int x, int y, List<Tree> into, List<long>? keys)
    {
        if (_kind[y * Width + x] != GroundKind.Woods) return;
        uint seed = (uint)(x * 73856093) ^ (uint)(y * 19349663);
        int n = 1 + (int)(Hash01(seed) * 2f);
        for (int i = 0; i < n; i++)
        {
            var p = new Vector2((x + 0.15f + 0.7f * Hash01(seed + 11u * (uint)i + 1u)) * CellSize,
                                (y + 0.15f + 0.7f * Hash01(seed + 17u * (uint)i + 2u)) * CellSize);
            if (p.X >= _mapW || p.Y >= _mapH) continue; // a square cut by the map edge
            into.Add(new Tree(p, 0.25f + 0.2f * Hash01(seed + 5u * (uint)i + 3u), 7f + 5f * Hash01(seed + 7u * (uint)i + 4u)));
            keys?.Add(WoodsKey(y * Width + x, i));
        }
    }

    private TreeChunk EnsureChunk(int chunkX, int chunkY)
    {
        ref var chunk = ref _treeChunks[chunkY * _chunksX + chunkX];
        if (chunk != null) return chunk;
        var c = new TreeChunk();
        var trees = new List<Tree>();
        var keys = new List<long>();
        int x0 = chunkX * TreeChunkCells, y0 = chunkY * TreeChunkCells;
        for (int ly = 0; ly < TreeChunkCells; ly++)
        for (int lx = 0; lx < TreeChunkCells; lx++)
        {
            int x = x0 + lx, y = y0 + ly;
            c.CellStart[ly * TreeChunkCells + lx] = trees.Count;
            if (x >= Width || y >= Height) continue;
            WoodsTreesOf(x, y, trees, keys);
            if (_singleTreesByCell.TryGetValue(y * Width + x, out var singles))
                foreach (int si in singles) { trees.Add(_singleTrees[si].Tree); keys.Add(SingleKey(si)); }
        }
        c.CellStart[^1] = trees.Count;
        c.Trees = trees.ToArray();
        c.Keys = keys.ToArray();
        TreeChunksBuilt++;
        return chunk = c;
    }

    private List<Tree> BuildAllTrees()
    {
        var all = new List<Tree>();
        if (!_spawnTrees) return all;
        if (HasWoods)
            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                WoodsTreesOf(x, y, all, null);
        foreach (var (_, t) in _singleTrees) all.Add(t);
        return all;
    }

    private void AddBump(float x0, float y0, float x1, float y1, Func<Vector2, float> height)
    {
        int cx0 = Math.Max(0, (int)MathF.Floor(x0 / CellSize)), cy0 = Math.Max(0, (int)MathF.Floor(y0 / CellSize));
        int cx1 = Math.Min(Width, (int)MathF.Ceiling(x1 / CellSize)), cy1 = Math.Min(Height, (int)MathF.Ceiling(y1 / CellSize));
        for (int y = cy0; y <= cy1; y++)
        for (int x = cx0; x <= cx1; x++)
            _h[y * (Width + 1) + x] += height(new Vector2(x * CellSize, y * CellSize));
    }

    /// <summary>A smooth mound: 1 in the middle, 0 at the edge and beyond.</summary>
    private static float Bump(float d, float radius) =>
        d >= radius || radius <= 0f ? 0f : 0.5f * (1f + MathF.Cos(MathF.PI * d / radius));

    private static float Hash01(uint v)
    {
        v ^= v >> 16; v *= 0x7feb352du; v ^= v >> 15; v *= 0x846ca68bu; v ^= v >> 16;
        return (v & 0xFFFFFF) / (float)0x1000000;
    }

    private static bool InPolygon(Vector2 p, Vector2[] pts)
    {
        bool inside = false;
        for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            if ((pts[i].Y > p.Y) != (pts[j].Y > p.Y) &&
                p.X < (pts[j].X - pts[i].X) * (p.Y - pts[i].Y) / (pts[j].Y - pts[i].Y) + pts[i].X)
                inside = !inside;
        return inside;
    }

    private int CellIndex(Vector2 p) =>
        Math.Clamp((int)(p.Y / CellSize), 0, Height - 1) * Width + Math.Clamp((int)(p.X / CellSize), 0, Width - 1);

    /// <summary>Height of the ground in metres at a spot (0 on a flat map).</summary>
    public float HeightAt(Vector2 p)
    {
        if (Flat) return 0f;
        float fx = Math.Clamp(p.X / CellSize, 0f, Width - 0.001f), fy = Math.Clamp(p.Y / CellSize, 0f, Height - 0.001f);
        int x = (int)fx, y = (int)fy;
        float tx = fx - x, ty = fy - y;
        int i = y * (Width + 1) + x;
        float top = _h[i] + (_h[i + 1] - _h[i]) * tx;
        float bottom = _h[i + Width + 1] + (_h[i + Width + 2] - _h[i + Width + 1]) * tx;
        return top + (bottom - top) * ty;
    }

    public GroundKind KindAt(Vector2 p) => _kind[CellIndex(p)];

    /// <summary>What grows on terrain square (x, y) (4 m squares; no bounds check beyond the array's).</summary>
    public GroundKind KindAtCell(int x, int y) => _kind[y * Width + x];

    /// <summary>How steeply the ground climbs going from a towards b (rise over run; negative downhill).</summary>
    public float SlopeAlong(Vector2 at, Vector2 dir)
    {
        if (Flat) return 0f;
        return (HeightAt(at + dir * 2f) - HeightAt(at - dir * 2f)) / 4f;
    }

    /// <summary>True if the ground itself (a crest, a hill) stands between a and b.</summary>
    public bool GroundBlocks(Vector2 a, Vector2 b) => !Flat && Blocks(a, b, false);

    /// <summary>True if the ground or too much woodland stands between a and b.</summary>
    public bool SightBlocked(Vector2 a, Vector2 b) => (!Flat || HasWoods) && Blocks(a, b, true);

    /// <summary>True if the ground stands between a point ha metres above the ground at a and one hb metres above
    /// the ground at b (hull-down checks: does a crest hide a tank's hull from a gun?).</summary>
    public bool GroundBlocksAt(Vector2 a, float ha, Vector2 b, float hb)
    {
        if (Flat) return false;
        float dist = Vector2.Distance(a, b);
        if (dist < CellSize) return false;
        int n = (int)MathF.Ceiling(dist / CellSize);
        float za = HeightAt(a) + ha, zb = HeightAt(b) + hb;
        for (int i = 1; i < n; i++)
        {
            float t = i / (float)n;
            if (HeightAt(Vector2.Lerp(a, b, t)) > za + (zb - za) * t) return true;
        }
        return false;
    }

    private bool Blocks(Vector2 a, Vector2 b, bool woods)
    {
        float dist = Vector2.Distance(a, b);
        if (dist < CellSize) return false;
        int n = (int)MathF.Ceiling(dist / CellSize);
        float step = dist / n;
        float za = HeightAt(a) + EyeHeight, zb = HeightAt(b) + EyeHeight;
        float through = 0f;
        woods &= HasWoods;
        for (int i = 1; i < n; i++)
        {
            float t = i / (float)n;
            var p = Vector2.Lerp(a, b, t);
            float line = za + (zb - za) * t;
            float ground = Flat ? 0f : HeightAt(p);
            if (ground > line) return true;
            if (woods && _kind[CellIndex(p)] == GroundKind.Woods && line < ground + _r.TreeHeight)
            {
                through += step;
                if (through > _r.WoodsSightDepth) return true;
            }
        }
        return false;
    }

    /// <summary>Is there a tree trunk close in front of a man here, between him and where the fire comes from?</summary>
    public bool BehindTree(Vector2 pos, Vector2 from)
    {
        if (!HasTrees) return false;
        var toFire = Geo.SafeNormalize(from - pos, Vector2.UnitX);
        int cx = Math.Clamp((int)(pos.X / CellSize), 0, Width - 1), cy = Math.Clamp((int)(pos.Y / CellSize), 0, Height - 1);
        for (int y = Math.Max(0, cy - 1); y <= Math.Min(Height - 1, cy + 1); y++)
        for (int x = Math.Max(0, cx - 1); x <= Math.Min(Width - 1, cx + 1); x++)
        {
            var (trees, start, end) = CellTrees(x, y);
            for (int ti = start; ti < end; ti++)
            {
                var d = trees[ti].Position - pos;
                float len = d.Length();
                if (len > _r.TreeCoverDistance) continue;
                if (len < 0.05f || Vector2.Dot(d / len, toFire) > 0.7f) return true;
            }
        }
        return false;
    }

    /// <summary>The trees standing in terrain square (cellX, cellY), making its chunk's trees if needed.</summary>
    public IEnumerable<Tree> TreesIn(int cellX, int cellY)
    {
        if (!HasTrees) yield break;
        var (trees, start, end) = CellTrees(cellX, cellY);
        for (int i = start; i < end; i++) yield return trees[i];
    }

    private (Tree[] trees, int start, int end) CellTrees(int x, int y)
    {
        if (!HasTrees) return (Array.Empty<Tree>(), 0, 0);
        var c = EnsureChunk(x / TreeChunkCells, y / TreeChunkCells);
        int li = (y % TreeChunkCells) * TreeChunkCells + x % TreeChunkCells;
        return (c.Trees, c.CellStart[li], c.CellStart[li + 1]);
    }

    /// <summary>Every tree whose square overlaps the rectangle (metres), with a key that sorts trees into the same
    /// fixed order as <see cref="Trees"/>. Used to place cover points chunk by chunk (BattleMap).</summary>
    public void TreesInRect(float minX, float minY, float maxX, float maxY, List<(long Key, Tree Tree)> into)
    {
        if (!HasTrees) return;
        int x0 = Math.Max(0, (int)(minX / CellSize)), x1 = Math.Min(Width - 1, (int)(maxX / CellSize));
        int y0 = Math.Max(0, (int)(minY / CellSize)), y1 = Math.Min(Height - 1, (int)(maxY / CellSize));
        if (maxX < 0 || maxY < 0) return;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var c = EnsureChunk(x / TreeChunkCells, y / TreeChunkCells);
            int li = (y % TreeChunkCells) * TreeChunkCells + x % TreeChunkCells;
            for (int i = c.CellStart[li]; i < c.CellStart[li + 1]; i++) into.Add((c.Keys[i], c.Trees[i]));
        }
    }
}
