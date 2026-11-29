using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map.Bake;

/// <summary>Numbers that shape a bake. Changing any of them changes the bake's hash, so old bake files are rebuilt.</summary>
public sealed class BakeSettings
{
    /// <summary>Side of one sector, in whole metres. The squad-level route planner works in sectors.</summary>
    public float SectorSize { get; set; } = 64f;
    /// <summary>Half a man's width: walls are fattened by this much, the same as the soldiers' 1 m grid.</summary>
    public float AgentRadius { get; set; } = 0.3f;
    /// <summary>Pockets of ground smaller than this many square metres (inside a closed room, a gap between two
    /// walls) are left out of the route graph.</summary>
    public int MinPocketCells { get; set; } = 4;
    /// <summary>Sight rays cast from the middle of each sector to score how open it is.</summary>
    public int ViewRays { get; set; } = 16;
    /// <summary>How far each of those rays reaches, in metres.</summary>
    public float ViewRange { get; set; } = 400f;
    /// <summary>Sectors along each side of a commander-level region (16 x 64 m = about 1 km).</summary>
    public int RegionSectors { get; set; } = 16;
    /// <summary>Cover score of woods and of crops (matches the battlefield grid).</summary>
    public float WoodsCover { get; set; } = 0.45f;
    public float CropsCover { get; set; } = 0.15f;
    /// <summary>Extra cover score per 100 m of wall or hedgerow in a sector (capped at 1 overall).</summary>
    public float WallCoverPer100m { get; set; } = 0.3f;
}

/// <summary>One walkable pocket of one sector: a node of the squad-level route graph.</summary>
public readonly record struct BakeNode(int Sector, Vector2 Point, int Cells);

/// <summary>A crossing between two pockets in neighbouring sectors. <see cref="Portal"/> is the middle of the
/// widest stretch of shared edge; <see cref="Width"/> is how many metres of edge are open in all. A diagonal
/// crossing (between sectors that only share a corner, all four round it wholly open) has the corner as its portal
/// and width 0.</summary>
public readonly record struct BakeEdge(int To, Vector2 Portal, int Width, float Cost);

/// <summary>
/// What the coarse route planners need to know about a map, worked out once when the map is made ("the bake")
/// and saved beside it. See docs/systems/map-bake.md.
///
/// The map is cut into square sectors (64 m). For each sector the bake stores how much of it a man can walk on,
/// how slow it is to cross, how much cover and woodland it has, how high it is and how open the view from it is.
/// It also splits each sector into its walkable pockets (a sector cut in two by a long wall has two) and links
/// pockets that touch across a sector edge. That graph of pockets is what squad leaders plan routes on.
///
/// The bake reads only the map file and the terrain heights and ground kinds: never the soldiers' 1 m grid, which
/// on a 20 km map would be far too big to build in one piece.
/// </summary>
public sealed class MapBake
{
    /// <summary>Bump when the bake's contents or meaning change: every saved bake is then rebuilt.</summary>
    public const int Version = 3;
    private const string Magic = "GWBAKE";

    public string MapName { get; private set; } = "";
    /// <summary>Fingerprint of the map, the terrain rules and the bake settings this bake was made from.</summary>
    public string Hash { get; private set; } = "";
    public float MapWidth { get; private set; }
    public float MapHeight { get; private set; }
    public float SectorSize { get; private set; }
    /// <summary>Sectors across and down.</summary>
    public int Width { get; private set; }
    public int Height { get; private set; }
    public int SectorCount => Width * Height;

    // ---- per sector
    /// <summary>Share of the sector a man can stand on, 0 (all wall) .. 255 (all open).</summary>
    public byte[] Walkable { get; private set; } = Array.Empty<byte>();
    /// <summary>How long it takes to cross the walkable part compared with open level grass (1 = grass; woods,
    /// crops and slopes make it more).</summary>
    public float[] MoveCost { get; private set; } = Array.Empty<float>();
    /// <summary>Average cover, 0..1 (woods, crops, walls and hedgerows).</summary>
    public float[] Cover { get; private set; } = Array.Empty<float>();
    /// <summary>Share of the sector that is woodland, 0..1.</summary>
    public float[] Woods { get; private set; } = Array.Empty<float>();
    /// <summary>Average ground height, metres.</summary>
    public float[] MeanHeight { get; private set; } = Array.Empty<float>();
    /// <summary>Share of sight rays from the middle of the sector that run their full length, 0 (boxed in) .. 1.</summary>
    public float[] Openness { get; private set; } = Array.Empty<float>();
    /// <summary>Metres of hedgerow in the sector (hedges hide men moving along them).</summary>
    public float[] HedgeMetres { get; private set; } = Array.Empty<float>();

    // ---- route graph
    /// <summary>Nodes of sector s are FirstNode[s] .. FirstNode[s+1]-1.</summary>
    public int[] FirstNode { get; private set; } = Array.Empty<int>();
    public BakeNode[] Nodes { get; private set; } = Array.Empty<BakeNode>();
    /// <summary>Edges of node n are Edges[EdgeStart[n] .. EdgeStart[n+1]-1].</summary>
    public int[] EdgeStart { get; private set; } = Array.Empty<int>();
    public BakeEdge[] Edges { get; private set; } = Array.Empty<BakeEdge>();
    /// <summary>Island number of each node: two nodes are connected by some route exactly when their islands match.</summary>
    public int[] Island { get; private set; } = Array.Empty<int>();
    /// <summary>For sectors that are not one open pocket: which pocket (1-based local number, 0 = blocked) each 1 m
    /// cell belongs to. Null for sectors that are wholly one pocket or wholly blocked.</summary>
    private byte[]?[] _labels = Array.Empty<byte[]?>();
    private int _cellsPerSide;

    /// <summary>The commanders' graph of ~1 km areas and roads (level 1 of route planning).</summary>
    public CommanderGraph Commander { get; private set; } = null!;

    /// <summary>A commander's route (level 1): areas and roads, in kilometres. Null if none.</summary>
    public CommanderRoute? FindCommanderRoute(Vector2 from, Vector2 to) => Commander.FindRoute(this, from, to);

    /// <summary>Time taken to build (not saved).</summary>
    public TimeSpan BuildTime { get; private set; }

    // ------------------------------------------------------------------ queries

    public int SectorIndex(Vector2 p)
    {
        int x = Math.Clamp((int)(p.X / SectorSize), 0, Width - 1), y = Math.Clamp((int)(p.Y / SectorSize), 0, Height - 1);
        return y * Width + x;
    }

    public Vector2 SectorCenter(int s) => new((s % Width + 0.5f) * SectorSize, (s / Width + 0.5f) * SectorSize);

    public int NodeCount(int sector) => FirstNode[sector + 1] - FirstNode[sector];

    public ReadOnlySpan<BakeEdge> EdgesOf(int node) => Edges.AsSpan(EdgeStart[node], EdgeStart[node + 1] - EdgeStart[node]);

    /// <summary>The route-graph node a man standing at p is in, or -1 if p is inside a wall or a pocket too small to
    /// route from. A point a little inside a wall snaps to the nearest pocket within 4 m.</summary>
    public int NodeAt(Vector2 p)
    {
        int s = SectorIndex(p);
        int first = FirstNode[s], count = FirstNode[s + 1] - first;
        if (count == 0) return -1;
        var labels = _labels[s];
        if (labels == null) return first;
        int side = _cellsPerSide;
        float ox = s % Width * SectorSize, oy = s / Width * SectorSize;
        int cx = Math.Clamp((int)(p.X - ox), 0, side - 1), cy = Math.Clamp((int)(p.Y - oy), 0, side - 1);
        for (int r = 0; r <= 4; r++)
        for (int dy = -r; dy <= r; dy++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
            int x = cx + dx, y = cy + dy;
            if (x < 0 || y < 0 || x >= side || y >= side) continue;
            int l = labels[y * side + x];
            if (l > 0 && l <= count) return first + l - 1;
        }
        return -1;
    }

    /// <summary>True if some route joins a and b (both must be on walkable ground).</summary>
    public bool Connected(Vector2 a, Vector2 b)
    {
        int na = NodeAt(a), nb = NodeAt(b);
        return na >= 0 && nb >= 0 && Island[na] == Island[nb];
    }

    // ------------------------------------------------------------------ building

    /// <summary>Fingerprint of everything a bake depends on. A saved bake whose hash differs is out of date.</summary>
    public static string ComputeHash(MapDef def, TerrainRules rules, BakeSettings settings)
    {
        var json = JsonSerializer.Serialize(def) + "|" + JsonSerializer.Serialize(rules) + "|" +
                   JsonSerializer.Serialize(settings) + "|" + Version;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    public static MapBake Build(MapDef def, TerrainRules? rules = null, BakeSettings? settings = null)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        rules ??= new TerrainRules();
        settings ??= new BakeSettings();
        if (settings.SectorSize < 8f || settings.SectorSize != MathF.Floor(settings.SectorSize))
            throw new ArgumentException("Sector size must be a whole number of metres, 8 or more.");
        var terrain = new Terrain(def, rules, spawnTrees: false);
        var b = new MapBake
        {
            MapName = def.Name,
            Hash = ComputeHash(def, rules, settings),
            MapWidth = def.Width,
            MapHeight = def.Height,
            SectorSize = settings.SectorSize,
            Width = Math.Max(1, (int)MathF.Ceiling(def.Width / settings.SectorSize)),
            Height = Math.Max(1, (int)MathF.Ceiling(def.Height / settings.SectorSize)),
        };
        new Builder(b, def, terrain, rules, settings).Run();
        b.Commander = CommanderGraph.Build(b, def, rules, Math.Max(1, settings.RegionSectors));
        b.BuildTime = sw.Elapsed;
        return b;
    }

    /// <summary>Works out one sector at a time (in parallel: each sector only reads shared data and writes its own
    /// slots, so the result is the same whatever order they run in), then joins the pockets across sector edges.</summary>
    private sealed class Builder
    {
        private readonly MapBake _b;
        private readonly MapDef _def;
        private readonly Terrain _t;
        private readonly TerrainRules _r;
        private readonly BakeSettings _s;
        private readonly int _side;
        private readonly int _mapCellsX, _mapCellsY;
        private readonly List<(Vector2 a, Vector2 b, float r)>[] _wallsBySector;
        private readonly float[] _wallMetres;
        // Per sector, filled in parallel:
        private readonly List<(Vector2 point, int cells)>[] _pockets;
        private readonly byte[][] _borders; // 4 strips of labels per sector: N, S, W, E (each _side long)

        public Builder(MapBake b, MapDef def, Terrain t, TerrainRules r, BakeSettings s)
        {
            _b = b; _def = def; _t = t; _r = r; _s = s;
            _side = (int)MathF.Ceiling(s.SectorSize);
            b._cellsPerSide = _side;
            _mapCellsX = (int)MathF.Ceiling(def.Width);
            _mapCellsY = (int)MathF.Ceiling(def.Height);
            int n = b.SectorCount;
            _wallsBySector = new List<(Vector2, Vector2, float)>[n];
            _wallMetres = new float[n];
            _pockets = new List<(Vector2, int)>[n];
            _borders = new byte[n][];
            b.Walkable = new byte[n];
            b.MoveCost = new float[n];
            b.Cover = new float[n];
            b.Woods = new float[n];
            b.MeanHeight = new float[n];
            b.Openness = new float[n];
            b.HedgeMetres = new float[n];
            b._labels = new byte[]?[n];
        }

        public void Run()
        {
            BucketWalls();
            Parallel.For(0, _b.SectorCount, BakeSector);
            JoinSectors();
        }

        private void BucketWalls()
        {
            float ss = _s.SectorSize;
            foreach (var w in _def.Walls)
            {
                Vector2 a = BattleMap.V(w.A), bb = BattleMap.V(w.B);
                float len = Vector2.Distance(a, bb);
                // Wall and hedge metres per sector, for the cover score (sampled every metre).
                int steps = Math.Max(1, (int)len);
                for (int i = 0; i < steps; i++)
                {
                    var p = Vector2.Lerp(a, bb, (i + 0.5f) / steps);
                    if (p.X < 0 || p.Y < 0 || p.X >= _def.Width || p.Y >= _def.Height) continue;
                    int si = _b.SectorIndex(p);
                    _wallMetres[si] += len / steps;
                    if (w.Hedge) _b.HedgeMetres[si] += len / steps;
                }
                if (w.Hedge) continue; // a man can push through a hedge, so it doesn't block his route
                float r = w.Thickness * 0.5f + _s.AgentRadius;
                int x0 = Math.Max(0, (int)((MathF.Min(a.X, bb.X) - r - 1) / ss));
                int x1 = Math.Min(_b.Width - 1, (int)((MathF.Max(a.X, bb.X) + r + 1) / ss));
                int y0 = Math.Max(0, (int)((MathF.Min(a.Y, bb.Y) - r - 1) / ss));
                int y1 = Math.Min(_b.Height - 1, (int)((MathF.Max(a.Y, bb.Y) + r + 1) / ss));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    (_wallsBySector[y * _b.Width + x] ??= new()).Add((a, bb, r));
            }
        }

        private void BakeSector(int s)
        {
            int side = _side, sx = s % _b.Width, sy = s / _b.Width;
            int ox = sx * side, oy = sy * side;
            var blocked = new bool[side * side];
            // Cells past the edge of the map count as blocked.
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
                if (ox + x >= _mapCellsX || oy + y >= _mapCellsY) blocked[y * side + x] = true;
            var walls = _wallsBySector[s];
            if (walls != null)
                foreach (var (a, bb, r) in walls) Rasterize(blocked, ox, oy, a, bb, r);

            // Flood-fill the walkable cells into pockets (4-way: the soldiers' grid never cuts a corner, so this
            // is exactly which cells a man can walk between).
            var labels = new byte[side * side];
            var stack = new Stack<int>();
            var pockets = new List<(Vector2 point, int cells)>();
            var sums = new List<(double x, double y, int n)>();
            int walkable = 0;
            int next = 0;
            int[] comp = new int[side * side]; // temporary component number per cell (0 = none)
            for (int i = 0; i < side * side; i++)
            {
                if (blocked[i]) continue;
                walkable++;
                if (comp[i] != 0) continue;
                next++;
                double sxSum = 0, sySum = 0; int n = 0;
                stack.Push(i); comp[i] = next;
                while (stack.Count > 0)
                {
                    int c = stack.Pop();
                    int cx = c % side, cy = c / side;
                    sxSum += cx; sySum += cy; n++;
                    if (cx > 0 && !blocked[c - 1] && comp[c - 1] == 0) { comp[c - 1] = next; stack.Push(c - 1); }
                    if (cx < side - 1 && !blocked[c + 1] && comp[c + 1] == 0) { comp[c + 1] = next; stack.Push(c + 1); }
                    if (cy > 0 && !blocked[c - side] && comp[c - side] == 0) { comp[c - side] = next; stack.Push(c - side); }
                    if (cy < side - 1 && !blocked[c + side] && comp[c + side] == 0) { comp[c + side] = next; stack.Push(c + side); }
                }
                sums.Add((sxSum / n, sySum / n, n));
            }
            // Keep pockets big enough to matter, numbered 1..255 in order of first cell (so the result is fixed).
            var keep = new int[next + 1];
            int kept = 0;
            for (int c = 1; c <= next; c++)
                if (sums[c - 1].n >= _s.MinPocketCells && kept < 255) keep[c] = ++kept;
            var best = new (int cell, float d)[kept + 1];
            for (int k = 1; k <= kept; k++) best[k] = (-1, float.MaxValue);
            for (int i = 0; i < side * side; i++)
            {
                int k = keep[comp[i]];
                if (comp[i] == 0 || k == 0) continue;
                labels[i] = (byte)k;
                var (mx, my, _) = sums[comp[i] - 1];
                float d = (float)((i % side - mx) * (i % side - mx) + (i / side - my) * (i / side - my));
                if (d < best[k].d) best[k] = (i, d);
            }
            for (int c = 1; c <= next; c++)
            {
                int k = keep[c];
                if (k == 0) continue;
                int cell = best[k].cell;
                pockets.Add((new Vector2(ox + cell % side + 0.5f, oy + cell / side + 0.5f), sums[c - 1].n));
            }
            _pockets[s] = pockets;
            // Only sectors split into several pockets need their cell-by-cell labels kept (to tell which pocket a
            // man is in); most sectors are one pocket, so the saved bake stays small.
            if (kept > 1) _b._labels[s] = labels;
            var border = new byte[side * 4];
            for (int j = 0; j < side; j++)
            {
                border[j] = labels[j];                              // north row (y = 0)
                border[side + j] = labels[(side - 1) * side + j];   // south row
                border[2 * side + j] = labels[j * side];            // west column
                border[3 * side + j] = labels[j * side + side - 1]; // east column
            }
            _borders[s] = border;
            _b.Walkable[s] = (byte)Math.Round(255.0 * walkable / (side * side));

            // Ground: sampled on the terrain's own 4 m squares that fall inside this sector.
            int samples = 0, woods = 0;
            double cost = 0, cover = 0, height = 0;
            for (float y = oy + 2f; y < oy + side; y += Terrain.CellSize)
            for (float x = ox + 2f; x < ox + side; x += Terrain.CellSize)
            {
                if (x >= _def.Width || y >= _def.Height) continue;
                var p = new Vector2(x, y);
                var kind = _t.KindAt(p);
                float speed = kind switch { GroundKind.Woods => _r.WoodsSpeedFactor, GroundKind.Crops => _r.CropsSpeedFactor, _ => 1f };
                // Slope: a route crosses it going up about as often as down, and only uphill is slow, so count
                // half the uphill penalty for the steepest direction.
                float gx = _t.HeightAt(p + new Vector2(2, 0)) - _t.HeightAt(p - new Vector2(2, 0));
                float gy = _t.HeightAt(p + new Vector2(0, 2)) - _t.HeightAt(p - new Vector2(0, 2));
                float slope = MathF.Sqrt(gx * gx + gy * gy) / 4f;
                cost += (1f + 0.5f * _r.UphillSlowdown * slope) / speed;
                cover += kind switch { GroundKind.Woods => _s.WoodsCover, GroundKind.Crops => _s.CropsCover, _ => 0f };
                if (kind == GroundKind.Woods) woods++;
                height += _t.HeightAt(p);
                samples++;
            }
            if (samples > 0)
            {
                _b.MoveCost[s] = (float)(cost / samples);
                _b.Woods[s] = woods / (float)samples;
                _b.MeanHeight[s] = (float)(height / samples);
                _b.Cover[s] = MathF.Min(1f, (float)(cover / samples) + _s.WallCoverPer100m * _wallMetres[s] / 100f);
            }
            else _b.MoveCost[s] = 1f;

            // Openness: how much of the view from the middle (at eye height) runs its full length.
            var c0 = _b.SectorCenter(s);
            c0 = new Vector2(MathF.Min(c0.X, _def.Width - 1f), MathF.Min(c0.Y, _def.Height - 1f));
            int open = 0;
            for (int i = 0; i < _s.ViewRays; i++)
            {
                float ang = MathF.Tau * i / _s.ViewRays;
                var end = c0 + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * _s.ViewRange;
                end = new Vector2(Math.Clamp(end.X, 0f, _def.Width), Math.Clamp(end.Y, 0f, _def.Height));
                if (!_t.SightBlocked(c0, end)) open++;
            }
            _b.Openness[s] = _s.ViewRays > 0 ? open / (float)_s.ViewRays : 1f;
        }

        private void Rasterize(bool[] blocked, int ox, int oy, Vector2 a, Vector2 b, float r)
        {
            int side = _side;
            int x0 = Math.Max(0, (int)(MathF.Min(a.X, b.X) - r) - 1 - ox);
            int x1 = Math.Min(side - 1, (int)(MathF.Max(a.X, b.X) + r) + 1 - ox);
            int y0 = Math.Max(0, (int)(MathF.Min(a.Y, b.Y) - r) - 1 - oy);
            int y1 = Math.Min(side - 1, (int)(MathF.Max(a.Y, b.Y) + r) + 1 - oy);
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Geo.PointSegmentDistSq(new Vector2(ox + x + 0.5f, oy + y + 0.5f), a, b, out _) < r2)
                    blocked[y * side + x] = true;
        }

        private void JoinSectors()
        {
            int n = _b.SectorCount, side = _side;
            var first = new int[n + 1];
            for (int s = 0; s < n; s++) first[s + 1] = first[s] + _pockets[s].Count;
            var nodes = new BakeNode[first[n]];
            for (int s = 0; s < n; s++)
                for (int k = 0; k < _pockets[s].Count; k++)
                    nodes[first[s] + k] = new BakeNode(s, _pockets[s][k].point, _pockets[s][k].cells);

            var adj = new List<BakeEdge>[nodes.Length];
            for (int s = 0; s < n; s++)
            {
                int x = s % _b.Width, y = s / _b.Width;
                if (x + 1 < _b.Width) Link(s, s + 1, 3 * side, 2 * side, vertical: true);
                if (y + 1 < _b.Height) Link(s, s + _b.Width, side, 0, vertical: false);
                if (x + 1 < _b.Width && y + 1 < _b.Height)
                {
                    LinkDiagonal(s, s + _b.Width + 1, s + 1, s + _b.Width, new Vector2((x + 1) * side, (y + 1) * side));
                    LinkDiagonal(s + 1, s + _b.Width, s, s + _b.Width + 1, new Vector2((x + 1) * side, (y + 1) * side));
                }
            }

            // Diagonal crossings, only where all four sectors round the corner are wholly open single pockets, so
            // routes over open country aren't forced into steps (a staircase of straight crossings is 41% longer
            // than the diagonal and would bias every choice). Anywhere with walls stays straight-across only.
            void LinkDiagonal(int sa, int sb, int o1, int o2, Vector2 corner)
            {
                if (!Open(sa) || !Open(sb) || !Open(o1) || !Open(o2)) return;
                int na = first[sa], nb = first[sb];
                float cost = Vector2.Distance(nodes[na].Point, corner) * _b.MoveCost[sa] +
                             Vector2.Distance(corner, nodes[nb].Point) * _b.MoveCost[sb];
                (adj[na] ??= new()).Add(new BakeEdge(nb, corner, 0, cost));
                (adj[nb] ??= new()).Add(new BakeEdge(na, corner, 0, cost));
            }
            bool Open(int sector) => _pockets[sector].Count == 1 && _b.Walkable[sector] == 255;

            void Link(int sa, int sb, int offA, int offB, bool vertical)
            {
                byte[] ba = _borders[sa], bb = _borders[sb];
                // Runs of the shared edge where the same pair of pockets face each other.
                var runs = new Dictionary<(int, int), (int bestStart, int bestLen, int total)>();
                int j = 0;
                while (j < side)
                {
                    int la = ba[offA + j], lb = bb[offB + j];
                    if (la == 0 || lb == 0) { j++; continue; }
                    int start = j;
                    while (j < side && ba[offA + j] == la && bb[offB + j] == lb) j++;
                    int len = j - start;
                    runs.TryGetValue((la, lb), out var cur);
                    runs[(la, lb)] = len > cur.bestLen ? (start, len, cur.total + len) : (cur.bestStart, cur.bestLen, cur.total + len);
                }
                foreach (var ((la, lb), (start, len, total)) in runs.OrderBy(kv => kv.Key))
                {
                    int na = first[sa] + la - 1, nb = first[sb] + lb - 1;
                    float mid = start + len * 0.5f;
                    float ex = (sb % _b.Width) * side, ey = (sb / _b.Width) * side;
                    var portal = vertical ? new Vector2(ex, ey + mid) : new Vector2(ex + mid, ey);
                    float cost = Vector2.Distance(nodes[na].Point, portal) * _b.MoveCost[sa] +
                                 Vector2.Distance(portal, nodes[nb].Point) * _b.MoveCost[sb];
                    (adj[na] ??= new()).Add(new BakeEdge(nb, portal, total, cost));
                    (adj[nb] ??= new()).Add(new BakeEdge(na, portal, total, cost));
                }
            }

            var edgeStart = new int[nodes.Length + 1];
            for (int i = 0; i < nodes.Length; i++) edgeStart[i + 1] = edgeStart[i] + (adj[i]?.Count ?? 0);
            var edges = new BakeEdge[edgeStart[nodes.Length]];
            for (int i = 0; i < nodes.Length; i++)
                adj[i]?.CopyTo(edges, edgeStart[i]);

            _b.FirstNode = first;
            _b.Nodes = nodes;
            _b.EdgeStart = edgeStart;
            _b.Edges = edges;
            _b.Island = FindIslands(nodes.Length, edgeStart, edges);
        }
    }

    private static int[] FindIslands(int count, int[] start, BakeEdge[] edges)
    {
        var island = new int[count];
        Array.Fill(island, -1);
        var stack = new Stack<int>();
        int next = 0;
        for (int i = 0; i < count; i++)
        {
            if (island[i] >= 0) continue;
            island[i] = next;
            stack.Push(i);
            while (stack.Count > 0)
            {
                int n = stack.Pop();
                for (int e = start[n]; e < start[n + 1]; e++)
                    if (island[edges[e].To] < 0) { island[edges[e].To] = next; stack.Push(edges[e].To); }
            }
            next++;
        }
        return island;
    }

    // ------------------------------------------------------------------ saving and loading

    /// <summary>Writes the bake (gzip-compressed binary).</summary>
    public void Save(Stream stream)
    {
        using var gz = new GZipStream(stream, CompressionLevel.Optimal, leaveOpen: true);
        using var w = new BinaryWriter(gz, Encoding.UTF8, leaveOpen: true);
        w.Write(Magic); w.Write(Version); w.Write(Hash); w.Write(MapName);
        w.Write(MapWidth); w.Write(MapHeight); w.Write(SectorSize); w.Write(Width); w.Write(Height); w.Write(_cellsPerSide);
        w.Write(Walkable);
        foreach (var arr in new[] { MoveCost, Cover, Woods, MeanHeight, Openness, HedgeMetres }) WriteFloats(w, arr);
        WriteInts(w, FirstNode);
        w.Write(Nodes.Length);
        foreach (var nd in Nodes) { w.Write(nd.Sector); w.Write(nd.Point.X); w.Write(nd.Point.Y); w.Write(nd.Cells); }
        WriteInts(w, EdgeStart);
        w.Write(Edges.Length);
        foreach (var e in Edges) { w.Write(e.To); w.Write(e.Portal.X); w.Write(e.Portal.Y); w.Write(e.Width); w.Write(e.Cost); }
        int labelled = _labels.Count(l => l != null);
        w.Write(labelled);
        for (int s = 0; s < _labels.Length; s++)
            if (_labels[s] is { } l) { w.Write(s); w.Write(l); }
        Commander.Save(w);
    }

    /// <summary>Reads a saved bake. Returns null if the file is from another version or another map
    /// (<paramref name="expectedHash"/> given and different), so the caller rebuilds it.</summary>
    public static MapBake? Load(Stream stream, string? expectedHash = null)
    {
        using var gz = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
        using var r = new BinaryReader(gz, Encoding.UTF8, leaveOpen: true);
        if (r.ReadString() != Magic || r.ReadInt32() != Version) return null;
        var b = new MapBake { Hash = r.ReadString() };
        if (expectedHash != null && b.Hash != expectedHash) return null;
        b.MapName = r.ReadString();
        b.MapWidth = r.ReadSingle(); b.MapHeight = r.ReadSingle(); b.SectorSize = r.ReadSingle();
        b.Width = r.ReadInt32(); b.Height = r.ReadInt32(); b._cellsPerSide = r.ReadInt32();
        int n = b.Width * b.Height;
        b.Walkable = r.ReadBytes(n);
        b.MoveCost = ReadFloats(r); b.Cover = ReadFloats(r); b.Woods = ReadFloats(r);
        b.MeanHeight = ReadFloats(r); b.Openness = ReadFloats(r); b.HedgeMetres = ReadFloats(r);
        b.FirstNode = ReadInts(r);
        b.Nodes = new BakeNode[r.ReadInt32()];
        for (int i = 0; i < b.Nodes.Length; i++)
            b.Nodes[i] = new BakeNode(r.ReadInt32(), new Vector2(r.ReadSingle(), r.ReadSingle()), r.ReadInt32());
        b.EdgeStart = ReadInts(r);
        b.Edges = new BakeEdge[r.ReadInt32()];
        for (int i = 0; i < b.Edges.Length; i++)
            b.Edges[i] = new BakeEdge(r.ReadInt32(), new Vector2(r.ReadSingle(), r.ReadSingle()), r.ReadInt32(), r.ReadSingle());
        b._labels = new byte[]?[n];
        int labelled = r.ReadInt32();
        int cells = b._cellsPerSide * b._cellsPerSide;
        for (int i = 0; i < labelled; i++) { int s = r.ReadInt32(); b._labels[s] = r.ReadBytes(cells); }
        b.Island = FindIslands(b.Nodes.Length, b.EdgeStart, b.Edges);
        b.Commander = CommanderGraph.Load(r);
        return b;
    }

    private static void WriteFloats(BinaryWriter w, float[] a) { w.Write(a.Length); foreach (var f in a) w.Write(f); }
    private static void WriteInts(BinaryWriter w, int[] a) { w.Write(a.Length); foreach (var v in a) w.Write(v); }
    private static float[] ReadFloats(BinaryReader r) { var a = new float[r.ReadInt32()]; for (int i = 0; i < a.Length; i++) a[i] = r.ReadSingle(); return a; }
    private static int[] ReadInts(BinaryReader r) { var a = new int[r.ReadInt32()]; for (int i = 0; i < a.Length; i++) a[i] = r.ReadInt32(); return a; }
}
