using System.Numerics;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>A side's main base: the rail hub where everything comes into the battlefield and leaves it.</summary>
public sealed class RailHub
{
    public Side Side { get; init; }
    public string Name { get; init; } = "Main base";
    public Vector2 Position { get; init; }
    public float Radius { get; init; } = 120f;
    /// <summary>The supply depot at the railhead: the top of the side's supply chain.</summary>
    public Depot? Depot { get; set; }
    /// <summary>Taken by the enemy: nothing more comes in or goes out (its depot is lost with it).</summary>
    public bool Lost => Depot?.Lost ?? false;
}

/// <summary>A named town on the map (data only: the houses and streets are ordinary walls and roads).</summary>
public sealed class Town
{
    public string Name { get; init; } = "";
    public Vector2 Position { get; init; }
    public float Radius { get; init; } = 150f;
}

/// <summary>
/// Main bases, towns and roads (Jimmy, 30 Nov 2026; Logistics and Fortification design doc). Each side's main base
/// is a rail hub at its own rear, where its railway comes in from off the map: supplies, fuel, reinforcements and
/// vehicles arrive there, and what leaves the battlefield leaves from there. The hub's depot is the top of the
/// side's supply chain. Towns are named places joined by roads; a scenario with no key points of its own has its
/// battalion commanders fight over the towns. See docs/systems/rail-hubs-and-towns.md.
/// </summary>
public sealed partial class Battle
{
    private readonly RailHub?[] _hubs = new RailHub?[2];
    private readonly List<Town> _towns = new();

    /// <summary>The side's main base (rail hub), if the map or scenario gives it one.</summary>
    public RailHub? Hub(Side side) => _hubs[(int)side];
    public IReadOnlyList<Town> Towns => _towns;

    /// <summary>Read the bases and towns from the map. Called before supply is set up, so the hub's depot comes first.</summary>
    private void SetUpRailHubs(Data.MapDef def)
    {
        foreach (var t in def.Towns)
            _towns.Add(new Town { Name = t.Name, Position = BattleMap.V(t.Position), Radius = t.Radius });
        foreach (var b in def.Bases)
        {
            var side = Enum.Parse<Side>(b.Side, ignoreCase: true);
            // Only a side that fights in this scenario gets its base.
            if (!Scenario.Sides.Any(s => Enum.Parse<Side>(s.Side, ignoreCase: true) == side)) continue;
            if (_hubs[(int)side] != null) throw new InvalidDataException($"The map gives {side} two main bases; a side has one");
            _hubs[(int)side] = new RailHub { Side = side, Name = b.Name, Position = BattleMap.V(b.Position), Radius = b.Radius };
        }
    }

    /// <summary>The railhead depot for a side with a hub (made by SetUpSupply, nearest the hub's middle it can stand).</summary>
    private Depot? AddHubDepot(Side side)
    {
        if (_hubs[(int)side] is not { } hub) return null;
        var d = new Depot { Id = _depots.Count, Side = side, Name = hub.Name + " railhead", Position = hub.Position, IsRailHub = true };
        _depots.Add(d);
        hub.Depot = d;
        return d;
    }

    /// <summary>Key points for a scenario that lists none: the map's towns.</summary>
    private IEnumerable<Data.KeyPointDef> TownKeyPoints() =>
        _towns.Select(t => new Data.KeyPointDef { Name = t.Name, Position = new[] { t.Position.X, t.Position.Y }, Radius = MathF.Min(t.Radius, 60f) });
}
