using System.Numerics;
using GroundWar.Sim.Map;

namespace GroundWar.Sim;

/// <summary>Vehicles on the roads (docs/systems/roads-for-vehicles.md): long drives go along the road net when that
/// is quicker at vehicle speeds, and vehicles drive faster on roads than men march.</summary>
public sealed partial class Battle
{
    private RoadNetwork? _roads;

    /// <summary>The map as loaded from its file (roads, railways, towns, bases), for drawing. Don't change it.</summary>
    public Data.MapDef MapDef => _mapDef;

    /// <summary>The map's roads as a graph for vehicles (made the first time a vehicle asks).</summary>
    public RoadNetwork Roads => _roads ??= new RoadNetwork(_mapDef, Rules.Terrain);

    /// <summary>
    /// The road points a vehicle should drive through to get from <paramref name="from"/> to <paramref name="to"/>,
    /// in order, for a drive long enough to be worth planning (terrain.vehicleRoadsBeyond) when going by road is
    /// quicker than straight across country. Null for a short drive, a map with no roads in reach, or when straight
    /// across is as quick. Used for tanks (and anything else driven by SetTankMove), and meant for trucks.
    /// </summary>
    public List<Vector2>? DrivingRoute(Vector2 from, Vector2 to)
    {
        var tr = Rules.Terrain;
        if (Vector2.Distance(from, to) < tr.VehicleRoadsBeyond) return null;
        return Roads.FindRoute(from, to, tr.VehicleRoadReach)?.points;
    }

    /// <summary>A vehicle's path on the 1 m tank grid through the road points of its driving route, leg by leg. If a leg
    /// can't be driven (something across the road), null: the vehicle drives the ordinary way instead. Only the last
    /// leg (road to goal) may be planned on the map bake (LongTankPath) if the grid search gives up.</summary>
    private List<Vector2>? RoadTankPath(Vector2 from, Vector2 to, List<Vector2> via)
    {
        var path = new List<Vector2>();
        var at = from;
        var points = via.Append(to).ToList();
        for (int i = 0; i < points.Count; i++)
        {
            var goal = Map.TankNav.NearestWalkable(points[i], 15f);
            if (Vector2.Distance(at, goal) < 1f) continue;
            // Legs between road points are short; only the last (road to goal) may need the bake's help.
            var leg = Map.TankNav.FindPath(at, goal) ?? (i == points.Count - 1 ? LongTankPath(at, goal) : null);
            if (leg == null || leg.Count == 0) return null; // the road is blocked here: drive the ordinary way instead
            path.AddRange(leg);
            at = leg[^1];
        }
        return path.Count > 0 ? path : null;
    }
}
