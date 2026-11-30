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

    /// <summary>Where a side's HQ stands: at its rail hub's middle when it has one (the hub is the HQ), otherwise where
    /// the scenario puts it.</summary>
    private Vector2 HqPosition(Side side, Data.HqDef hd) => _hubs[(int)side]?.Position ?? BattleMap.V(hd.Position);

    /// <summary>Key points for a scenario that lists none: the map's towns.</summary>
    private IEnumerable<Data.KeyPointDef> TownKeyPoints() =>
        _towns.Select(t => new Data.KeyPointDef { Name = t.Name, Position = new[] { t.Position.X, t.Position.Y }, Radius = MathF.Min(t.Radius, 60f) });
}

/// <summary>A train due in at a side's rail hub, and what became of it.</summary>
public sealed class Train
{
    public Side Side { get; init; }
    public float DueAt { get; init; }
    public List<Group> Groups { get; } = new();
    public bool Arrived { get; set; }
    /// <summary>The hub was lost before it came: it never arrives.</summary>
    public bool Cancelled { get; set; }
}

public sealed partial class Battle
{
    private readonly List<Train> _trains = new();
    public IReadOnlyList<Train> Trains => _trains;

    /// <summary>The names of the groups a side's trains bring, so Spawn puts them aboard at the hub.</summary>
    private HashSet<string> TrainGroupNames(Data.SideDef sd) => sd.Trains.SelectMany(t => t.Groups).ToHashSet();

    /// <summary>Put the train groups aboard: their men wait at the hub, out of the battle, until the train is in.
    /// Called after the companies are set up (a train group can't be in one).</summary>
    private void SetUpTrains()
    {
        foreach (var sd in Scenario.Sides)
        {
            if (sd.Trains.Count == 0) continue;
            var side = Enum.Parse<Side>(sd.Side, ignoreCase: true);
            if (_hubs[(int)side] == null) throw new InvalidDataException($"{side} has trains but the map gives it no main base (rail hub)");
            foreach (var td in sd.Trains.OrderBy(t => t.Time))
            {
                var train = new Train { Side = side, DueAt = td.Time };
                foreach (var name in td.Groups)
                {
                    var g = _groups.FirstOrDefault(x => x.Side == side && x.Name == name)
                            ?? throw new InvalidDataException($"A {side} train names unknown group '{name}'");
                    if (g.Company != null) throw new InvalidDataException($"Train group '{name}' is in a company; trains bring groups under battalion");
                    foreach (var m in g.Members) m.Status = SoldierStatus.OnTrain;
                    foreach (var m in _soldiers) if (m.CrewOf != null && g.Members.Contains(m.CrewOf)) m.Status = SoldierStatus.OnTrain;
                    g.Status = $"On the train, due at {Hub(side)!.Name} at {td.Time / 60f:0} min";
                    train.Groups.Add(g);
                }
                _trains.Add(train);
            }
        }
    }

    /// <summary>Every tick: a train that is due comes in, unless its hub has been lost.</summary>
    private void UpdateTrains()
    {
        foreach (var t in _trains)
        {
            if (t.Arrived || t.Cancelled || Time < t.DueAt) continue;
            var hub = _hubs[(int)t.Side]!;
            if (hub.Lost)
            {
                t.Cancelled = true;
                foreach (var g in t.Groups) g.Status = "Never arrived: the rail hub was lost";
                Log.Add(Time, -1, $"The train for {hub.Name} can't come in: the hub has been lost ({string.Join(", ", t.Groups.Select(g => g.Name))} won't arrive)", t.Side, LogKind.Key);
                continue;
            }
            t.Arrived = true;
            foreach (var g in t.Groups)
            {
                foreach (var m in g.Members)
                {
                    m.Status = SoldierStatus.Active;
                    m.NextThink = Time + Rng.Range(0f, Rules.Ai.ThinkInterval);
                    m.NextPerceive = Time + Rng.Range(0f, Rules.Perception.Interval);
                }
                foreach (var m in _soldiers)
                    if (m.CrewOf != null && g.Members.Contains(m.CrewOf) && m.Status == SoldierStatus.OnTrain) m.Status = SoldierStatus.Mounted;
                // Off the train, the group sets off for the place its orders name, as if the order came now (with a
                // march route along the roads for a long way).
                var kind = g.Order switch
                {
                    GroupOrder.Advance => Comms.OrderKind.Advance, GroupOrder.Attack => Comms.OrderKind.Attack,
                    GroupOrder.Suppress => Comms.OrderKind.Suppress, _ => Comms.OrderKind.Hold,
                };
                ApplyOrder(g, new Comms.Order
                {
                    Kind = kind, Objective = g.Objective, Radius = g.ObjectiveRadius, SupportPosition = g.SupportPosition,
                    Via = g.IsVehicles ? null : MarchRoute(hub.Position, g.Objective),
                });
                g.Status = "Unloading at the rail hub";
            }
            Log.Add(Time, -1, $"Train in at {hub.Name}: {string.Join(", ", t.Groups.Select(g => g.Name))}", t.Side, LogKind.Key);
        }
    }

    /// <summary>A broken man of a side with a rail hub near enough runs for the hub (and leaves on a train from
    /// there) instead of for the map edge. Null when there's no hub, it's lost, or it is too far.</summary>
    internal Vector2? FleeToHub(Soldier s)
    {
        if (_hubs[(int)s.Side] is not { Lost: false } hub) return null;
        if (Vector2.Distance(s.Position, hub.Position) > Rules.Ai.FleeToHubWithin) return null;
        return hub.Position;
    }

    /// <summary>A fleeing man has reached his side's rail hub: he leaves the battlefield there.</summary>
    internal bool AtOwnHub(Soldier s) =>
        _hubs[(int)s.Side] is { Lost: false } hub && Vector2.Distance(s.Position, hub.Position) <= hub.Radius;
}
