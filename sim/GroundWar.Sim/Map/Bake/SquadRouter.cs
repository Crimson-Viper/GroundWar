using System.Numerics;

namespace GroundWar.Sim.Map.Bake;

/// <summary>A squad leader's route: the crossing points to walk through, in order, ending at the goal.
/// Soldiers walk each leg on their own fine grid. See docs/systems/map-bake.md (Squad routes).</summary>
public sealed class SquadRoute
{
    public required List<Vector2> Waypoints { get; init; }
    /// <summary>Estimated walking cost (metres of open level grass, plus extra for watched ground).</summary>
    public float Cost { get; init; }
    /// <summary>Route-graph nodes the search looked at (for timing and the path budget).</summary>
    public int Expansions { get; init; }
}

/// <summary>
/// Plans squad routes on the map bake's graph of 64 m pockets (level 2 of the Core AI spec's route planning).
/// A* search, where each crossing costs its baked walking cost times an optional extra per sector (for ground the
/// enemy is known to watch). The result is pulled straight wherever the ground in between is plain open ground, so
/// a squad on an open field walks straight instead of zigzagging from sector to sector.
///
/// One router owns one set of search scratch arrays, sized to the number of pockets (about 100,000 on a 20 km map),
/// and runs one search at a time. A search can be stepped a little at a time, which is how <see cref="RouteQueue"/>
/// shares a fixed budget per tick between many squads.
/// </summary>
public sealed class SquadRouter
{
    private readonly MapBake _bake;
    private readonly float[] _g;
    private readonly int[] _parent;
    private readonly int[] _parentEdge;
    private readonly int[] _stamp;
    private readonly bool[] _closed;
    private int _currentStamp;
    private readonly PriorityQueue<int, float> _open = new();

    public MapBake Bake => _bake;

    public SquadRouter(MapBake bake)
    {
        _bake = bake;
        int n = bake.Nodes.Length;
        _g = new float[n];
        _parent = new int[n];
        _parentEdge = new int[n];
        _stamp = new int[n];
        _closed = new bool[n];
    }

    /// <summary>Plans a whole route at once. Null if there is none (the goal is walled off or in a wall).
    /// <paramref name="sectorPenalty"/>, if given, multiplies the cost of crossing each sector (1 = no extra).</summary>
    public SquadRoute? FindRoute(Vector2 from, Vector2 to, Func<int, float>? sectorPenalty = null)
    {
        var search = Begin(from, to, sectorPenalty);
        while (!search.Done) search.Step(int.MaxValue);
        return search.Result;
    }

    /// <summary>Starts a search to be stepped with <see cref="Search.Step"/>. Only one search per router may be
    /// running at a time (starting another abandons the first).</summary>
    public Search Begin(Vector2 from, Vector2 to, Func<int, float>? sectorPenalty = null) => new(this, from, to, sectorPenalty);

    public sealed class Search
    {
        private readonly SquadRouter _r;
        private readonly Vector2 _from, _to;
        private readonly Func<int, float>? _penalty;
        private readonly int _start, _goal, _stamp;
        public bool Done { get; private set; }
        public SquadRoute? Result { get; private set; }
        public int Expansions { get; private set; }

        internal Search(SquadRouter r, Vector2 from, Vector2 to, Func<int, float>? penalty)
        {
            _r = r; _from = from; _to = to; _penalty = penalty;
            var b = r._bake;
            _start = b.NodeAt(from);
            _goal = b.NodeAt(to);
            _stamp = ++r._currentStamp;
            r._open.Clear();
            if (_start < 0 || _goal < 0 || b.Island[_start] != b.Island[_goal]) { Done = true; return; }
            if (_start == _goal) { Finish(new List<int>()); return; }
            r.Visit(_start, 0f, -1, -1);
            r._open.Enqueue(_start, H(_start));
        }

        private float H(int node) => Vector2.Distance(_r._bake.Nodes[node].Point, _r._bake.Nodes[_goal].Point);

        /// <summary>Looks at up to <paramref name="maxExpansions"/> more pockets. Returns how many it looked at.</summary>
        public int Step(int maxExpansions)
        {
            if (Done) return 0;
            if (_r._currentStamp != _stamp) throw new InvalidOperationException("Another search was started on this router.");
            var b = _r._bake;
            int done = 0;
            while (done < maxExpansions)
            {
                if (!_r._open.TryDequeue(out int n, out _)) { Done = true; return done; } // can't happen inside one island
                if (_r._closed[n]) continue;
                _r._closed[n] = true;
                done++;
                Expansions++;
                if (n == _goal)
                {
                    var nodes = new List<int>();
                    for (int i = n; i != -1; i = _r._parent[i]) nodes.Add(i);
                    nodes.Reverse();
                    Finish(nodes);
                    return done;
                }
                float g = _r._g[n];
                for (int e = b.EdgeStart[n]; e < b.EdgeStart[n + 1]; e++)
                {
                    var edge = b.Edges[e];
                    int m = edge.To;
                    if (_r._stamp[m] == _stamp && _r._closed[m]) continue;
                    float cost = edge.Cost;
                    if (_penalty != null)
                    {
                        // Half of each crossing is in each sector.
                        cost *= 0.5f * (MathF.Max(1f, _penalty(b.Nodes[n].Sector)) + MathF.Max(1f, _penalty(b.Nodes[m].Sector)));
                    }
                    float ng = g + cost;
                    if (_r._stamp[m] == _stamp && _r._g[m] <= ng) continue;
                    _r.Visit(m, ng, n, e);
                    _r._open.Enqueue(m, ng + H(m));
                }
            }
            return done;
        }

        private void Finish(List<int> nodes)
        {
            var b = _r._bake;
            // Waypoints: the portal of every crossing, then the goal.
            var pts = new List<Vector2> { _from };
            for (int i = 1; i < nodes.Count; i++) pts.Add(b.Edges[_r._parentEdge[nodes[i]]].Portal);
            pts.Add(_to);
            Result = new SquadRoute
            {
                Waypoints = _r.PullStraight(pts, _penalty),
                Cost = nodes.Count > 0 ? _r._g[_goal] : Vector2.Distance(_from, _to) * b.MoveCost[b.SectorIndex(_from)],
                Expansions = Expansions,
            };
            Done = true;
        }
    }

    private void Visit(int n, float g, int parent, int edge)
    {
        if (_stamp[n] != _currentStamp) _closed[n] = false;
        _stamp[n] = _currentStamp;
        _g[n] = g;
        _parent[n] = parent;
        _parentEdge[n] = edge;
    }

    /// <summary>Drops waypoints that can be skipped by walking straight across plain ground: every sector on the
    /// straight line is wholly open (one pocket, nothing blocked), no slower than the sectors the route used, and
    /// carries no extra penalty. Returns the waypoints after the start.</summary>
    private List<Vector2> PullStraight(List<Vector2> pts, Func<int, float>? penalty)
    {
        var result = new List<Vector2>();
        int i = 0;
        while (i < pts.Count - 1)
        {
            int furthest = i + 1;
            for (int j = pts.Count - 1; j > i + 1; j--)
                if (PlainBetween(pts[i], pts[j], penalty)) { furthest = j; break; }
            result.Add(pts[furthest]);
            i = furthest;
        }
        return result;
    }

    private bool PlainBetween(Vector2 a, Vector2 b, Func<int, float>? penalty)
    {
        float ss = _bake.SectorSize;
        float dist = Vector2.Distance(a, b);
        int steps = Math.Max(1, (int)MathF.Ceiling(dist / (ss * 0.25f)));
        int last = -1;
        for (int k = 0; k <= steps; k++)
        {
            int s = _bake.SectorIndex(Vector2.Lerp(a, b, k / (float)steps));
            if (s == last) continue;
            last = s;
            if (_bake.Walkable[s] < 255 || _bake.NodeCount(s) != 1 || _bake.MoveCost[s] > 1.05f) return false;
            if (penalty != null && penalty(s) > 1f) return false;
        }
        return true;
    }
}

/// <summary>
/// Many squads asking for routes at once share a fixed amount of searching per tick, so a whole battalion
/// re-planning in the same second can't stall the battle (Core AI spec: "Path searches share a fixed budget per
/// tick"). Requests are served first come, first served; each finished route is handed to its callback.
/// The order and the results depend only on the order of requests, so battles stay deterministic.
/// </summary>
public sealed class RouteQueue
{
    private readonly SquadRouter _router;
    private readonly Queue<(Vector2 from, Vector2 to, Func<int, float>? penalty, Action<SquadRoute?> done)> _waiting = new();
    private SquadRouter.Search? _active;
    private Action<SquadRoute?>? _activeDone;

    /// <summary>Pockets the router may look at per tick, across all requests.</summary>
    public int BudgetPerTick { get; set; }
    public int Waiting => _waiting.Count + (_active != null ? 1 : 0);

    public RouteQueue(SquadRouter router, int budgetPerTick = 4000)
    {
        _router = router;
        BudgetPerTick = budgetPerTick;
    }

    public void Request(Vector2 from, Vector2 to, Action<SquadRoute?> done, Func<int, float>? sectorPenalty = null) =>
        _waiting.Enqueue((from, to, sectorPenalty, done));

    /// <summary>Spends this tick's budget. Returns how many pockets were looked at.</summary>
    public int Tick()
    {
        int left = BudgetPerTick, spent = 0;
        while (left > 0)
        {
            if (_active == null)
            {
                if (_waiting.Count == 0) break;
                var (from, to, penalty, done) = _waiting.Dequeue();
                _active = _router.Begin(from, to, penalty);
                _activeDone = done;
            }
            int used = _active.Step(left);
            left -= used; spent += used;
            if (_active.Done)
            {
                var cb = _activeDone!;
                var result = _active.Result;
                _active = null; _activeDone = null;
                cb(result);
                if (used == 0) left--; // an instant answer (no route, or same pocket) still costs a little
            }
        }
        return spent;
    }
}
