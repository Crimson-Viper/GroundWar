using System.Numerics;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map.Bake;

/// <summary>A node of the commanders' graph: a stretch of country (one region's worth of connected ground) or a
/// point on a road.</summary>
public readonly record struct CommanderNode(bool IsRoad, Vector2 Point, int Region);

public readonly record struct CommanderEdge(int To, float Cost, bool Road);

/// <summary>One waypoint of a commander's route. <see cref="OnRoad"/> is true when the leg leading to it runs along
/// a road or track.</summary>
public readonly record struct CommanderWaypoint(Vector2 Point, bool OnRoad);

public sealed class CommanderRoute
{
    public required List<CommanderWaypoint> Waypoints { get; init; }
    /// <summary>Estimated cost in metres of open level grass: divide by marching speed for the time.</summary>
    public float Cost { get; init; }
    public int Expansions { get; init; }
}

/// <summary>
/// Level 1 of the route planning in the Core AI spec: the graph commanders plan on, in kilometres.
///
/// The map is cut into **regions** of 16 x 16 sectors (about 1 km). Within a region, pockets that join up form one
/// **area** (usually one per region; a barrier or a walled estate makes more). Each area is linked to the areas round
/// it with the true walking cost between their middles, worked out on the squad-level pocket graph when the map is
/// baked. **Roads** are added on top: every road point is a node, linked along the road at road or track speed and
/// to the area it lies in. A commander's route is an A* search over areas and road points: it uses the roads where
/// they save time, and cuts across country where they don't. See docs/systems/map-bake.md.
/// </summary>
public sealed class CommanderGraph
{
    public int RegionSectors { get; private set; }
    public float RegionSize { get; private set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    /// <summary>Area nodes come first (0 .. AreaCount-1), road nodes after.</summary>
    public int AreaCount { get; private set; }
    public CommanderNode[] Nodes { get; private set; } = Array.Empty<CommanderNode>();
    public int[] EdgeStart { get; private set; } = Array.Empty<int>();
    public CommanderEdge[] Edges { get; private set; } = Array.Empty<CommanderEdge>();
    /// <summary>The area each squad-level pocket belongs to.</summary>
    public int[] PocketArea { get; private set; } = Array.Empty<int>();
    /// <summary>The area each node lies in (an area's own number for an area node; -1 for a road point in a wall).</summary>
    public int[] NodeArea { get; private set; } = Array.Empty<int>();
    /// <summary>The bake pocket at the middle of each area (its route point).</summary>
    public int[] AreaPocket { get; private set; } = Array.Empty<int>();
    /// <summary>Fastest speed factor on the map (for the search's guess of the cost to go).</summary>
    public float MaxSpeedFactor { get; private set; } = 1f;
    private int[] _roadsInAreaStart = Array.Empty<int>();
    private int[] _roadsInArea = Array.Empty<int>();

    public int RoadNodeCount => Nodes.Length - AreaCount;

    public ReadOnlySpan<CommanderEdge> EdgesOf(int node) => Edges.AsSpan(EdgeStart[node], EdgeStart[node + 1] - EdgeStart[node]);

    public ReadOnlySpan<int> RoadNodesIn(int area) =>
        _roadsInArea.AsSpan(_roadsInAreaStart[area], _roadsInAreaStart[area + 1] - _roadsInAreaStart[area]);

    public int RegionOf(Vector2 p) =>
        Math.Clamp((int)(p.Y / RegionSize), 0, Height - 1) * Width + Math.Clamp((int)(p.X / RegionSize), 0, Width - 1);

    // ------------------------------------------------------------------ building

    internal static CommanderGraph Build(MapBake bake, MapDef def, TerrainRules rules, int regionSectors)
    {
        var g = new CommanderGraph
        {
            RegionSectors = regionSectors,
            RegionSize = regionSectors * bake.SectorSize,
            Width = (bake.Width + regionSectors - 1) / regionSectors,
            Height = (bake.Height + regionSectors - 1) / regionSectors,
        };
        int pockets = bake.Nodes.Length;
        int RegionOfPocket(int p)
        {
            int s = bake.Nodes[p].Sector;
            return s / bake.Width / regionSectors * g.Width + s % bake.Width / regionSectors;
        }

        // 1. Areas: pockets joined inside their own region.
        var area = new int[pockets];
        Array.Fill(area, -1);
        var areaPocket = new List<int>();
        var areaRegion = new List<int>();
        var stack = new Stack<int>();
        var members = new List<int>();
        for (int p = 0; p < pockets; p++)
        {
            if (area[p] >= 0) continue;
            int region = RegionOfPocket(p), id = areaPocket.Count;
            members.Clear();
            area[p] = id; stack.Push(p);
            while (stack.Count > 0)
            {
                int n = stack.Pop();
                members.Add(n);
                foreach (var e in bake.EdgesOf(n))
                    if (area[e.To] < 0 && RegionOfPocket(e.To) == region) { area[e.To] = id; stack.Push(e.To); }
            }
            // Its route point: the pocket nearest the middle of the area (weighted by pocket size).
            double sx = 0, sy = 0, w = 0;
            foreach (int n in members) { var nd = bake.Nodes[n]; sx += nd.Point.X * nd.Cells; sy += nd.Point.Y * nd.Cells; w += nd.Cells; }
            var mid = new Vector2((float)(sx / w), (float)(sy / w));
            int best = members[0];
            float bestD = float.MaxValue;
            foreach (int n in members)
            {
                float d = Vector2.DistanceSquared(bake.Nodes[n].Point, mid);
                if (d < bestD || (d == bestD && n < best)) { bestD = d; best = n; }
            }
            areaPocket.Add(best);
            areaRegion.Add(region);
        }
        int areas = areaPocket.Count;
        g.AreaCount = areas;
        g.PocketArea = area;
        g.AreaPocket = areaPocket.ToArray();

        // 2. Roads: points merged where they meet (within 2 m), linked along each road.
        var roadPoints = new List<Vector2>();
        var roadEdges = new List<(int a, int b, float cost)>();
        var merge = new Dictionary<(int, int), List<int>>();
        int RoadNode(Vector2 p)
        {
            var key = ((int)MathF.Floor(p.X / 2f), (int)MathF.Floor(p.Y / 2f));
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (merge.TryGetValue((key.Item1 + dx, key.Item2 + dy), out var list))
                    foreach (int i in list)
                        if (Vector2.DistanceSquared(roadPoints[i], p) <= 4f) return i;
            int id = roadPoints.Count;
            roadPoints.Add(p);
            if (!merge.TryGetValue(key, out var l)) merge[key] = l = new List<int>();
            l.Add(id);
            return id;
        }
        float maxSpeed = 1f;
        foreach (var road in def.Roads)
        {
            float speed = road.Kind.Equals("track", StringComparison.OrdinalIgnoreCase) ? rules.TrackSpeedFactor : rules.RoadSpeedFactor;
            maxSpeed = MathF.Max(maxSpeed, speed);
            int prev = -1;
            foreach (var pt in road.Points)
            {
                var p = BattleMap.V(pt);
                if (p.X < 0 || p.Y < 0 || p.X > def.Width || p.Y > def.Height) { prev = -1; continue; }
                int n = RoadNode(p);
                if (prev >= 0 && prev != n)
                    roadEdges.Add((prev, n, Vector2.Distance(roadPoints[prev], roadPoints[n]) / speed));
                prev = n;
            }
        }
        g.MaxSpeedFactor = maxSpeed;

        int total = areas + roadPoints.Count;
        var nodes = new CommanderNode[total];
        var nodeArea = new int[total];
        for (int a = 0; a < areas; a++)
        {
            nodes[a] = new CommanderNode(false, bake.Nodes[areaPocket[a]].Point, areaRegion[a]);
            nodeArea[a] = a;
        }
        for (int r = 0; r < roadPoints.Count; r++)
        {
            int pocket = bake.NodeAt(roadPoints[r]);
            nodes[areas + r] = new CommanderNode(true, roadPoints[r], g.RegionOf(roadPoints[r]));
            nodeArea[areas + r] = pocket >= 0 ? area[pocket] : -1;
        }
        g.Nodes = nodes;
        g.NodeArea = nodeArea;

        // 3. Area to area: the true cost between middles, searched on the pocket graph within the 3 x 3 regions
        //    round each area (in parallel; each area writes only its own list, so the result is fixed).
        var areaLinks = new List<(int to, float cost)>[areas];
        var areasOfRegion = new List<int>[g.Width * g.Height];
        for (int a = 0; a < areas; a++) (areasOfRegion[areaRegion[a]] ??= new()).Add(a);
        Parallel.For(0, areas, () => new PocketSearch(pockets), (a, _, search) =>
        {
            int region = areaRegion[a], rx = region % g.Width, ry = region / g.Width;
            var targets = new Dictionary<int, int>(); // pocket -> area
            for (int y = Math.Max(0, ry - 1); y <= Math.Min(g.Height - 1, ry + 1); y++)
            for (int x = Math.Max(0, rx - 1); x <= Math.Min(g.Width - 1, rx + 1); x++)
                foreach (int b in areasOfRegion[y * g.Width + x] ?? new List<int>())
                    if (b != a) targets[areaPocket[b]] = b;
            var found = search.Run(bake, areaPocket[a], targets, p =>
            {
                int pr = RegionOfPocket(p);
                return Math.Abs(pr % g.Width - rx) <= 1 && Math.Abs(pr / g.Width - ry) <= 1;
            });
            // Links to every area in the 3 x 3 window that can be reached inside it, with the true cost.
            var links = new List<(int, float)>();
            foreach (var (b, cost) in found.OrderBy(f => f.Key)) links.Add((b, cost));
            areaLinks[a] = links;
            return search;
        }, _ => { });

        // 4. Put the edges together: areas, roads along, roads to their area (both ways).
        var adj = new List<CommanderEdge>[total];
        for (int a = 0; a < areas; a++)
            foreach (var (b, cost) in areaLinks[a]) (adj[a] ??= new()).Add(new CommanderEdge(b, cost, false));
        foreach (var (ra, rb, cost) in roadEdges)
        {
            (adj[areas + ra] ??= new()).Add(new CommanderEdge(areas + rb, cost, true));
            (adj[areas + rb] ??= new()).Add(new CommanderEdge(areas + ra, cost, true));
        }
        for (int r = 0; r < roadPoints.Count; r++)
        {
            int a = nodeArea[areas + r];
            if (a < 0) continue;
            int sector = bake.SectorIndex(roadPoints[r]);
            float cost = Vector2.Distance(roadPoints[r], nodes[a].Point) * bake.MoveCost[sector];
            (adj[areas + r] ??= new()).Add(new CommanderEdge(a, cost, false));
            (adj[a] ??= new()).Add(new CommanderEdge(areas + r, cost, false));
        }
        g.SetEdges(adj);
        g.IndexRoads();
        return g;
    }

    private void SetEdges(List<CommanderEdge>?[] adj)
    {
        EdgeStart = new int[adj.Length + 1];
        for (int i = 0; i < adj.Length; i++) EdgeStart[i + 1] = EdgeStart[i] + (adj[i]?.Count ?? 0);
        Edges = new CommanderEdge[EdgeStart[^1]];
        for (int i = 0; i < adj.Length; i++) adj[i]?.CopyTo(Edges, EdgeStart[i]);
    }

    private void IndexRoads()
    {
        _roadsInAreaStart = new int[AreaCount + 1];
        for (int n = AreaCount; n < Nodes.Length; n++) if (NodeArea[n] >= 0) _roadsInAreaStart[NodeArea[n] + 1]++;
        for (int a = 0; a < AreaCount; a++) _roadsInAreaStart[a + 1] += _roadsInAreaStart[a];
        _roadsInArea = new int[_roadsInAreaStart[^1]];
        var fill = (int[])_roadsInAreaStart.Clone();
        for (int n = AreaCount; n < Nodes.Length; n++) if (NodeArea[n] >= 0) _roadsInArea[fill[NodeArea[n]]++] = n;
    }

    /// <summary>Dijkstra over bake pockets from one start, inside a window, until every target is found or the
    /// window is used up. Stops at the first target pocket on each branch (it doesn't search through other areas'
    /// middles), so each area links to the areas next to it.</summary>
    private sealed class PocketSearch
    {
        private readonly float[] _g;
        private readonly int[] _stamp;
        private int _current;
        private readonly PriorityQueue<int, float> _open = new();
        public PocketSearch(int n) { _g = new float[n]; _stamp = new int[n]; }

        public Dictionary<int, float> Run(MapBake bake, int start, Dictionary<int, int> targets, Func<int, bool> inWindow,
            bool includeStart = false)
        {
            var found = new Dictionary<int, float>();
            if (targets.Count == 0) return found;
            _current++;
            _open.Clear();
            _g[start] = 0; _stamp[start] = _current;
            _open.Enqueue(start, 0f);
            while (_open.TryDequeue(out int n, out float d))
            {
                if (d > _g[n]) continue;
                if ((n != start || includeStart) && targets.TryGetValue(n, out int area))
                {
                    found.TryAdd(area, d);
                    if (found.Count == targets.Count) break;
                    if (n != start) continue; // don't search beyond another area's middle
                }
                foreach (var e in bake.EdgesOf(n))
                {
                    if (!inWindow(e.To)) continue;
                    float nd = d + e.Cost;
                    if (_stamp[e.To] == _current && _g[e.To] <= nd) continue;
                    _stamp[e.To] = _current; _g[e.To] = nd;
                    _open.Enqueue(e.To, nd);
                }
            }
            return found;
        }
    }

    // ------------------------------------------------------------------ route search

    /// <summary>Plans a commander's route from one spot to another. Null if no route joins them.</summary>
    public CommanderRoute? FindRoute(MapBake bake, Vector2 from, Vector2 to)
    {
        int startPocket = bake.NodeAt(from), goalPocket = bake.NodeAt(to);
        if (startPocket < 0 || goalPocket < 0 || bake.Island[startPocket] != bake.Island[goalPocket]) return null;
        int startArea = PocketArea[startPocket], goalArea = PocketArea[goalPocket];
        float startCost = bake.MoveCost[bake.SectorIndex(from)], goalCost = bake.MoveCost[bake.SectorIndex(to)];
        // The first and last stretches are searched properly on the pocket graph, out to the middles of the areas
        // in the 3 x 3 regions round each end (and straight to the goal if it is that close). Without this every
        // route would detour through the middle of its start and goal areas.
        // One search per thread: a baked map is shared by every battle on it, and battles run side by side (the
        // runner's --battles, the tests), so the search's working arrays must not be shared between them.
        var search = (_search ??= new ThreadLocal<PocketSearch>()).Value ??= new PocketSearch(bake.Nodes.Length);
        var startLinks = EndLinks(search, bake, startPocket, goalPocket);
        var goalLinks = EndLinks(search, bake, goalPocket, startPocket);
        float startOffset = Vector2.Distance(from, bake.Nodes[startPocket].Point) * startCost;
        float goalOffset = Vector2.Distance(bake.Nodes[goalPocket].Point, to) * goalCost;

        int n = Nodes.Length, goal = n; // the goal is an extra node, number n
        var g = new float[n + 1];
        var parent = new int[n + 1];
        var road = new bool[n + 1];
        Array.Fill(g, float.MaxValue);
        Array.Fill(parent, -1);
        var closed = new bool[n + 1];
        var open = new PriorityQueue<int, float>();
        float H(int i) => (i == goal ? 0f : Vector2.Distance(Nodes[i].Point, to)) / MaxSpeedFactor;
        void Relax(int i, float cost, int from_, bool onRoad)
        {
            if (cost >= g[i]) return;
            g[i] = cost; parent[i] = from_; road[i] = onRoad;
            open.Enqueue(i, cost + H(i));
        }

        // Start: walk to a nearby area's middle, or to any road point in the start area, or straight to a close goal.
        foreach (var (a, cost) in startLinks)
            Relax(a == GoalKey ? goal : a, startOffset + cost + (a == GoalKey ? goalOffset : 0f), -1, false);
        foreach (int r in RoadNodesIn(startArea)) Relax(r, Vector2.Distance(from, Nodes[r].Point) * startCost, -1, false);

        int expansions = 0;
        while (open.TryDequeue(out int i, out _))
        {
            if (closed[i]) continue;
            closed[i] = true;
            expansions++;
            if (i == goal) break;
            foreach (var e in EdgesOf(i)) if (!closed[e.To]) Relax(e.To, g[i] + e.Cost, i, e.Road);
            // Finish: from a nearby area's middle by the searched way, or from a road point in the goal area straight.
            if (i < AreaCount && goalLinks.TryGetValue(i, out float toGoal)) Relax(goal, g[i] + toGoal + goalOffset, i, false);
            if (NodeArea[i] == goalArea) Relax(goal, g[i] + Vector2.Distance(Nodes[i].Point, to) * goalCost, i, false);
        }
        if (!closed[goal]) return null;

        var chain = new List<int>();
        for (int i = parent[goal]; i != -1; i = parent[i]) chain.Add(i);
        chain.Reverse();
        var wps = new List<CommanderWaypoint>();
        foreach (int i in chain) wps.Add(new CommanderWaypoint(Nodes[i].Point, road[i]));
        wps.Add(new CommanderWaypoint(to, false));
        return new CommanderRoute { Waypoints = wps, Cost = g[goal], Expansions = expansions };
    }

    private const int GoalKey = -2;
    private ThreadLocal<PocketSearch>? _search;

    /// <summary>Costs from one end pocket to the middles of the areas round it (and to the other end, as GoalKey).</summary>
    private Dictionary<int, float> EndLinks(PocketSearch search, MapBake bake, int pocket, int otherEnd)
    {
        int region = RegionOfSector(bake, bake.Nodes[pocket].Sector), rx = region % Width, ry = region / Width;
        var targets = new Dictionary<int, int>();
        for (int y = Math.Max(0, ry - 1); y <= Math.Min(Height - 1, ry + 1); y++)
        for (int x = Math.Max(0, rx - 1); x <= Math.Min(Width - 1, rx + 1); x++)
            for (int a = 0; a < AreaCount; a++)
                if (Nodes[a].Region == y * Width + x) targets[AreaPocket[a]] = a;
        targets[otherEnd] = GoalKey;
        var found = search.Run(bake, pocket, targets, p =>
        {
            int pr = RegionOfSector(bake, bake.Nodes[p].Sector);
            return Math.Abs(pr % Width - rx) <= 1 && Math.Abs(pr / Width - ry) <= 1;
        }, includeStart: true);
        return found;
    }

    private int RegionOfSector(MapBake bake, int s) => s / bake.Width / RegionSectors * Width + s % bake.Width / RegionSectors;

    // ------------------------------------------------------------------ saving

    internal void Save(BinaryWriter w)
    {
        w.Write(RegionSectors); w.Write(RegionSize); w.Write(Width); w.Write(Height); w.Write(AreaCount); w.Write(MaxSpeedFactor);
        w.Write(Nodes.Length);
        foreach (var nd in Nodes) { w.Write(nd.IsRoad); w.Write(nd.Point.X); w.Write(nd.Point.Y); w.Write(nd.Region); }
        foreach (int a in NodeArea) w.Write(a);
        w.Write(PocketArea.Length);
        foreach (int a in PocketArea) w.Write(a);
        foreach (int p in AreaPocket) w.Write(p);
        foreach (int s in EdgeStart) w.Write(s);
        w.Write(Edges.Length);
        foreach (var e in Edges) { w.Write(e.To); w.Write(e.Cost); w.Write(e.Road); }
    }

    internal static CommanderGraph Load(BinaryReader r)
    {
        var g = new CommanderGraph
        {
            RegionSectors = r.ReadInt32(), RegionSize = r.ReadSingle(), Width = r.ReadInt32(), Height = r.ReadInt32(),
            AreaCount = r.ReadInt32(), MaxSpeedFactor = r.ReadSingle(),
        };
        int n = r.ReadInt32();
        g.Nodes = new CommanderNode[n];
        for (int i = 0; i < n; i++) g.Nodes[i] = new CommanderNode(r.ReadBoolean(), new Vector2(r.ReadSingle(), r.ReadSingle()), r.ReadInt32());
        g.NodeArea = new int[n];
        for (int i = 0; i < n; i++) g.NodeArea[i] = r.ReadInt32();
        g.PocketArea = new int[r.ReadInt32()];
        for (int i = 0; i < g.PocketArea.Length; i++) g.PocketArea[i] = r.ReadInt32();
        g.AreaPocket = new int[g.AreaCount];
        for (int i = 0; i < g.AreaCount; i++) g.AreaPocket[i] = r.ReadInt32();
        g.EdgeStart = new int[n + 1];
        for (int i = 0; i <= n; i++) g.EdgeStart[i] = r.ReadInt32();
        g.Edges = new CommanderEdge[r.ReadInt32()];
        for (int i = 0; i < g.Edges.Length; i++) g.Edges[i] = new CommanderEdge(r.ReadInt32(), r.ReadSingle(), r.ReadBoolean());
        g.IndexRoads();
        return g;
    }
}
