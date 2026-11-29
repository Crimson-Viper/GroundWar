using System.Collections.Concurrent;
using System.Numerics;
using GroundWar.Sim.Map.Bake;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>Squad route planning on the map bake (level 2 of the Core AI spec's route planning).
/// See docs/systems/squad-routes.md.</summary>
public sealed partial class Battle
{
    // One bake per map and terrain rules for the whole process: battles on the same map share it (it is read-only).
    private static readonly ConcurrentDictionary<string, Lazy<MapBake>> Bakes = new();

    /// <summary>The coarse picture of the map that squad and commander routes are planned on.</summary>
    public MapBake Bake { get; private set; } = null!;
    /// <summary>Squad route requests, served a fixed amount of searching per tick (see RouteQueue).</summary>
    internal RouteQueue Routes { get; private set; } = null!;

    private void SetUpRoutes(Data.MapDef def)
    {
        var settings = new BakeSettings();
        string hash = MapBake.ComputeHash(def, Rules.Terrain, settings);
        Bake = Bakes.GetOrAdd(hash, _ => new Lazy<MapBake>(() => MapBake.Build(def, Rules.Terrain, settings))).Value;
        Routes = new RouteQueue(new SquadRouter(Bake), Rules.Routes.BudgetPerTick);
    }

    /// <summary>A commander's march route for a long move (level 1 of the spec's route planning): the places to pass
    /// through between <paramref name="from"/> and <paramref name="to"/>, from the area-and-road graph, leaving out
    /// those close to either end. Null for a short move, or when every place on it is close to an end.
    /// See docs/systems/commander-routes.md.</summary>
    internal List<Vector2>? MarchRoute(Vector2 from, Vector2 to)
    {
        var rr = Rules.Routes;
        if (Vector2.Distance(from, to) < rr.CommanderBeyond) return null;
        var route = Bake.FindCommanderRoute(from, to);
        if (route == null) return null;
        var via = new List<Vector2>();
        foreach (var w in route.Waypoints)
            if (Vector2.Distance(w.Point, from) > rr.ViaTrim && Vector2.Distance(w.Point, to) > rr.ViaTrim) via.Add(w.Point);
        return via.Count > 0 ? via : null;
    }

    /// <summary>How far a march is, as a commander reckons it: the cost of his route on the area-and-road graph for a
    /// long move (metres of open grass; roads make it shorter, detours to a bridge longer), the straight distance for a
    /// short one or when there is no way at all.</summary>
    internal float MarchCost(Vector2 from, Vector2 to)
    {
        float d = Vector2.Distance(from, to);
        if (d < Rules.Routes.CommanderBeyond) return d;
        return Bake.FindCommanderRoute(from, to)?.Cost ?? d * 3f;
    }

    /// <summary>Extra cost per sector for ground the squad's known enemies can see (never the truth: only what the
    /// squad knows). Null when it knows of nobody, so the route is just the quickest.</summary>
    internal Func<int, float>? WatchedGroundFor(Group g)
    {
        var rr = Rules.Routes;
        var centre = g.Centroid;
        var near = new List<(float d, Vector2 p)>();
        foreach (var c in g.Knowledge.Contacts)
        {
            if (Time - c.LastSeen > rr.ContactMemory) continue;
            near.Add((Vector2.DistanceSquared(c.LastPosition, centre), c.LastPosition));
        }
        if (near.Count == 0) return null;
        near.Sort((a, b) => a.d.CompareTo(b.d));
        // Several men in one place watch the same ground: one per sector is enough.
        var seen = new HashSet<int>();
        var enemies = new List<Vector2>();
        foreach (var (_, p) in near)
        {
            if (!seen.Add(Bake.SectorIndex(p))) continue;
            enemies.Add(p);
            if (enemies.Count >= rr.MaxWatchers) break;
        }
        var penalty = WatchedGround.Build(Bake, enemies, Map.SightBlocked, rr.WatchRange, rr.WatchWeight);
        return s => penalty[s];
    }
}
