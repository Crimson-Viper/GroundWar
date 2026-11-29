using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Commanders using the commander-level routes: march routes given with long-move orders, and march cost
/// in the battalion commander's choice. See docs/systems/commander-routes.md.</summary>
public class MarchRouteTests
{
    /// <summary>A 4 km strip of open country with a road along it, 300 m north of where the company starts.</summary>
    private static MapDef RoadMap()
    {
        var def = new MapDef { Name = "road", Width = 4096, Height = 1024 };
        var road = new RoadDef { Kind = "road" };
        for (float x = 100f; x <= 4000f; x += 300f) road.Points.Add(new[] { x, 300f }); // a point every 300 m, as a map maker draws one
        def.Roads.Add(road);
        return def;
    }

    private const string Scenario = """
    {
      "name": "March", "map": "road", "timeLimit": 3600,
      // Red marches; Blue (the player's side) only has a squad far off, so Red's captain doesn't wait for a brief-back.
      "sides": [
        { "side": "Red", "name": "Red", "rear": [-1, 0],
          "hq": { "name": "Red Battalion HQ", "position": [150, 600], "radio": true },
          "groups": [
            { "name": "A Coy HQ", "order": "Hold", "objective": [300, 550], "objectiveRadius": 6, "facing": [1, 0],
              "spawnCenter": [300, 550], "spawnSize": [4, 4], "weapons": { "rifle": 2 }, "radio": true },
            { "name": "1st Squad", "order": "Hold", "objective": [270, 600], "objectiveRadius": 12, "facing": [1, 0],
              "spawnCenter": [270, 600], "spawnSize": [12, 12], "weapons": { "rifle": 9, "lmg": 1 } },
            { "name": "2nd Squad", "order": "Hold", "objective": [330, 600], "objectiveRadius": 12, "facing": [1, 0],
              "spawnCenter": [330, 600], "spawnSize": [12, 12], "weapons": { "rifle": 9, "lmg": 1 } }
          ] },
        { "side": "Blue", "name": "Blue", "rear": [1, 0],
          "groups": [
            { "name": "Blue Squad", "order": "Hold", "objective": [3950, 950], "objectiveRadius": 12, "facing": [-1, 0],
              "spawnCenter": [3950, 950], "spawnSize": [12, 12], "weapons": { "rifle": 8, "lmg": 1 } }
          ] }
      ],
      "companies": [
        { "name": "A Company", "commander": "Capt. Hale", "hq": "A Coy HQ", "squads": ["1st Squad", "2nd Squad"] }
      ],
      "orders": [
        { "time": 1, "group": "A Company", "order": "Hold", "objective": [3700, 600], "objectiveRadius": 20 }
      ]
    }
    """;

    private static Battle March(ulong seed = 1) =>
        new(TestData.Data, GameData.Parse<ScenarioDef>(Scenario), RoadMap(), seed);

    private static void RunUntil(Battle b, Func<bool> done, float limit)
    {
        float end = b.Time + limit;
        while (!done() && b.Time < end) b.Step();
        Assert.True(done(), $"timed out waiting at {b.Time:0} s, result {b.Result?.Reason}: {string.Join(" / ", b.Log.Entries.Where(e => e.Kind == LogKind.Key).Take(12).Select(e => e.Text))}");
    }

    [Fact]
    public void ALongMoveComesWithAMarchRouteAlongTheRoad()
    {
        var b = March();
        var squad = b.Groups.Single(g => g.Name == "1st Squad");
        RunUntil(b, () => squad.LastOrderReceived?.Kind == OrderKind.Hold && squad.LastOrderReceived.Objective.X > 3000f, 120f);
        var via = squad.LastOrderReceived!.Via;
        Assert.NotNull(via);
        // 3.4 km across the grass, or up to the road, along it and back down: the road is quicker.
        Assert.Contains(via!, p => MathF.Abs(p.Y - 300f) < 5f);
        Assert.NotNull(squad.Via);
    }

    [Fact]
    public void TheSquadMakesForTheRoadAndMarchesFasterOnIt()
    {
        var b = March();
        var squad = b.Groups.Single(g => g.Name == "1st Squad");
        RunUntil(b, () => squad.LastOrderReceived?.Kind == OrderKind.Hold && squad.LastOrderReceived.Objective.X > 3000f, 120f);
        var start = squad.Centroid;
        RunUntil(b, () => squad.Centroid.Y < 340f, 600f); // up to the road first, not straight east
        Assert.True(squad.Centroid.X - start.X < 400f, $"should make for the road first, now at {squad.Centroid}");
        Assert.Null(b.Result); // a squad on the march keeps the battle going, however quiet
        Assert.True(b.Map.RoadFactor(new Vector2(1000, 302)) > 1.3f);
        Assert.Equal(1f, b.Map.RoadFactor(new Vector2(1000, 320)));
    }

    [Fact]
    public void AShortMoveHasNoMarchRoute()
    {
        var b = Battle.Load(TestData.Source, "scenarios/farmhouse.json", 1);
        var c = b.Companies.Single(x => x.Name == "A Company");
        RunUntil(b, () => c.Squads.Any(g => g.LastOrderReceived != null), 400f);
        Assert.All(c.Squads.Where(g => g.LastOrderReceived != null), g => Assert.Null(g.LastOrderReceived!.Via));
    }

    [Fact]
    public void MarchCostCountsTheRoad()
    {
        var b = March();
        var from = new Vector2(300, 600);
        var to = new Vector2(3700, 600);
        Assert.True(b.MarchCost(from, to) < Vector2.Distance(from, to), "by the road is quicker than straight across");
        var near = new Vector2(600, 600);
        Assert.Equal(Vector2.Distance(from, near), b.MarchCost(from, near), 1);
    }
}
