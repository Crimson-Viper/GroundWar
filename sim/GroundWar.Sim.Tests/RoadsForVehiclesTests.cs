using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Vehicles on the roads: faster on a road than men, long drives planned along the road net
/// (docs/systems/roads-for-vehicles.md).</summary>
public class RoadsForVehiclesTests
{
    /// <summary>A 4 km strip of open country with a road along it 400 m north of the tank, as in the march route tests.</summary>
    private static MapDef RoadMap(bool withRoad = true)
    {
        var def = new MapDef { Name = "road", Width = 4096, Height = 1024 };
        if (!withRoad) return def;
        var road = new RoadDef { Kind = "road" };
        for (float x = 100f; x <= 4000f; x += 300f) road.Points.Add(new[] { x, 300f });
        def.Roads.Add(road);
        return def;
    }

    private const string Scenario = """
    {
      "name": "Drive", "map": "road", "timeLimit": 3600,
      "sides": [
        { "side": "Blue", "name": "Blue", "rear": [-1, 0],
          "groups": [
            { "name": "Blue Tank", "order": "Advance", "objective": [3700, 700], "objectiveRadius": 20, "facing": [1, 0],
              "spawnCenter": [250, 700], "spawnSize": [2, 2], "vehicles": { "tank": 1 } }
          ] },
        { "side": "Red", "name": "Red", "rear": [1, 0],
          "groups": [
            { "name": "Red Squad", "order": "Hold", "objective": [3950, 980], "objectiveRadius": 12, "facing": [-1, 0],
              "spawnCenter": [3950, 980], "spawnSize": [8, 8], "weapons": { "rifle": 4 } }
          ] }
      ]
    }
    """;

    private static Battle Drive(bool withRoad = true) =>
        new(TestData.Data, GameData.Parse<ScenarioDef>(Scenario), RoadMap(withRoad), 1);

    [Fact]
    public void VehiclesGoFasterOnARoadThanMen()
    {
        var b = Drive();
        var t = b.Rules.Terrain;
        var on = new Vector2(1000, 300);
        var off = new Vector2(1000, 330);
        Assert.Equal(t.VehicleRoadSpeedFactor, b.Map.VehicleSpeedFactor(on, Vector2.UnitX), 3);
        Assert.Equal(t.RoadSpeedFactor, b.Map.SpeedFactor(on, Vector2.UnitX), 3);
        Assert.True(t.VehicleRoadSpeedFactor > t.RoadSpeedFactor);
        Assert.Equal(1f, b.Map.VehicleSpeedFactor(off, Vector2.UnitX), 3);
    }

    [Fact]
    public void ALongDriveGoesAlongTheRoadAndAShortOneDoesNot()
    {
        var b = Drive();
        var via = b.DrivingRoute(new Vector2(250, 700), new Vector2(3700, 700));
        Assert.NotNull(via);
        Assert.All(via!, p => Assert.Equal(300f, p.Y));                 // all on the road
        Assert.True(via!.First().X < 700f && via!.Last().X > 3300f);    // joined near the start, left near the goal
        // Short: straight there.
        Assert.Null(b.DrivingRoute(new Vector2(250, 700), new Vector2(700, 700)));
        // No roads: straight there.
        Assert.Null(Drive(withRoad: false).DrivingRoute(new Vector2(250, 700), new Vector2(3700, 700)));
        // A road out of the way isn't worth the detour: along the south edge, the road 650 m north doesn't pay.
        Assert.Null(b.DrivingRoute(new Vector2(250, 950), new Vector2(1300, 950)));
    }

    [Fact]
    public void ATankDrivingFarTakesTheRoadAndGetsThereSooner()
    {
        float Arrive(bool road, out float onRoadShare)
        {
            var b = Drive(road);
            var tank = b.Soldiers.First(s => s.IsTank);
            int samples = 0, onRoad = 0;
            while (b.Time < 1200f && Vector2.Distance(tank.Position, new Vector2(3700, 700)) > 40f)
            {
                b.Step();
                if (b.Tick % 50 == 0) { samples++; if (MathF.Abs(tank.Position.Y - 300f) < 4f) onRoad++; }
            }
            onRoadShare = samples == 0 ? 0f : onRoad / (float)samples;
            return b.Time;
        }
        float withRoad = Arrive(true, out float share);
        float without = Arrive(false, out _);
        Assert.True(withRoad < 1200f, "the tank got there");
        Assert.True(share > 0.5f, $"most of the drive was on the road ({share:P0})");
        Assert.True(withRoad < without * 0.85f, $"by road {withRoad:0} s, straight across {without:0} s");
    }

    [Fact]
    public void RoadsJoinWhereTheyShareAPoint()
    {
        var def = new MapDef { Width = 3000, Height = 3000 };
        // An L: east along y=100 to (2900,100), then south to (2900,2900). A second road crosses without a shared point.
        def.Roads.Add(new RoadDef { Points = { new[] { 100f, 100f }, new[] { 1500f, 100f }, new[] { 2900f, 100f } } });
        def.Roads.Add(new RoadDef { Points = { new[] { 2900f, 100f }, new[] { 2900f, 1500f }, new[] { 2900f, 2900f } } });
        def.Roads.Add(new RoadDef { Kind = "track", Points = { new[] { 1500f, 0f }, new[] { 1500f, 3000f } } });
        var net = new RoadNetwork(def, TestData.Data.Rules.Terrain);
        var r = net.FindRoute(new Vector2(150, 150), new Vector2(2850, 2850), 1500f);
        // Straight across is 3.8 km; round the L at road speed is 5.4 km / 2 = 2.7 km of grass: worth it.
        Assert.NotNull(r);
        Assert.Contains(new Vector2(2900, 100), r!.Value.points);
        Assert.True(r.Value.cost < Vector2.Distance(new Vector2(150, 150), new Vector2(2850, 2850)));
    }
}
