using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map.Bake;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Commander-level routes: ~1 km areas and roads. See docs/systems/map-bake.md (Commander routes).</summary>
public class CommanderRouteTests
{
    private static RoadDef Road(string kind, params float[] xy)
    {
        var r = new RoadDef { Kind = kind };
        for (int i = 0; i + 1 < xy.Length; i += 2) r.Points.Add(new[] { xy[i], xy[i + 1] });
        return r;
    }

    private static AreaDef Woods(float x0, float y0, float x1, float y1) =>
        new() { Kind = "woods", Points = { new[] { x0, y0 }, new[] { x1, y0 }, new[] { x1, y1 }, new[] { x0, y1 } } };

    [Fact]
    public void RoadsAreReadFromTheMapFile()
    {
        var def = GameData.Parse<MapDef>("""{ "width": 500, "height": 500, "roads": [ { "kind": "track", "points": [[0,0],[100,50]] } ] }""");
        Assert.Single(def.Roads);
        Assert.Equal("track", def.Roads[0].Kind);
        Assert.Equal(2, def.Roads[0].Points.Count);
    }

    [Fact]
    public void OpenMapHasOneAreaPerRegionAllLinked()
    {
        var bake = MapBake.Build(new MapDef { Width = 3072, Height = 2048 });
        var g = bake.Commander;
        Assert.Equal(3, g.Width);
        Assert.Equal(2, g.Height);
        Assert.Equal(6, g.AreaCount);
        Assert.Equal(0, g.RoadNodeCount);
        var route = bake.FindCommanderRoute(new Vector2(100, 100), new Vector2(3000, 2000));
        Assert.NotNull(route);
        float straight = Vector2.Distance(new Vector2(100, 100), new Vector2(3000, 2000));
        Assert.InRange(route!.Cost, straight, straight * 1.15f); // going via the area middles costs a little extra
        Assert.All(route.Waypoints, w => Assert.False(w.OnRoad));
    }

    [Fact]
    public void ColumnTakesTheRoadAroundAForest()
    {
        // A forest across the direct line; a road runs around it to the north through open country.
        var def = new MapDef { Width = 4096, Height = 3072 };
        def.Areas.Add(Woods(800, 600, 3300, 3072));
        def.Roads.Add(Road("road", 300, 700, 600, 300, 3500, 300, 3800, 700));
        var bake = MapBake.Build(def);
        var route = bake.FindCommanderRoute(new Vector2(300, 700), new Vector2(3800, 700));
        Assert.NotNull(route);
        Assert.Contains(route!.Waypoints, w => w.OnRoad);
        Assert.Contains(route.Waypoints, w => w.Point == new Vector2(3500, 300));
        Assert.Equal(3900f / new TerrainRules().RoadSpeedFactor, route.Cost, 0);
    }

    [Fact]
    public void TrackIsSlowerThanARoad()
    {
        var def = new MapDef { Width = 2048, Height = 2048 };
        def.Roads.Add(Road("road", 100, 100, 1900, 100));
        def.Roads.Add(Road("track", 100, 1900, 1900, 1900));
        var bake = MapBake.Build(def);
        float roadCost = bake.FindCommanderRoute(new Vector2(100, 100), new Vector2(1900, 100))!.Cost;
        float trackCost = bake.FindCommanderRoute(new Vector2(100, 1900), new Vector2(1900, 1900))!.Cost;
        var rules = new TerrainRules();
        Assert.Equal(1800f / rules.RoadSpeedFactor, roadCost, 0);
        Assert.Equal(1800f / rules.TrackSpeedFactor, trackCost, 0);
    }

    [Fact]
    public void RoadsJoinWhereTheyShareAPoint()
    {
        var def = new MapDef { Width = 2048, Height = 2048 };
        def.Roads.Add(Road("road", 100, 1000, 1000, 1000));
        def.Roads.Add(Road("road", 1000.5f, 1000.5f, 1000, 1900)); // within 2 m: the same junction
        var bake = MapBake.Build(def);
        Assert.Equal(3, bake.Commander.RoadNodeCount);
        var route = bake.FindCommanderRoute(new Vector2(100, 1000), new Vector2(1000, 1900))!;
        Assert.Contains(route.Waypoints, w => w.OnRoad && Vector2.Distance(w.Point, new Vector2(1000, 1000)) < 2f);
        Assert.Equal(1800f / new TerrainRules().RoadSpeedFactor, route.Cost, 0);
    }

    [Fact]
    public void RouteCrossesABarrierOnlyAtTheBridge()
    {
        var def = new MapDef { Width = 4096, Height = 4096 };
        def.Walls.Add(new WallDef { A = new[] { 0f, 2000f }, B = new[] { 3000f, 2000f }, Thickness = 3f, High = true });
        def.Walls.Add(new WallDef { A = new[] { 3016f, 2000f }, B = new[] { 4096f, 2000f }, Thickness = 3f, High = true });
        var bake = MapBake.Build(def);
        var route = bake.FindCommanderRoute(new Vector2(500, 500), new Vector2(500, 3500));
        Assert.NotNull(route);
        Assert.True(route!.Cost > 2 * 2500f, $"cost {route.Cost}"); // out to the bridge at x 3000 and back
        // A leg between two area middles can hide the detour to the bridge; the squad level finds the actual way,
        // and every leg can be planned there.
        var squad = new SquadRouter(bake);
        var at = new Vector2(500, 500);
        float walked = 0f;
        foreach (var w in route.Waypoints)
        {
            var leg = squad.FindRoute(at, w.Point);
            Assert.NotNull(leg);
            walked += leg!.Cost;
            at = w.Point;
        }
        Assert.True(walked > 2 * 2500f, $"squad legs cost {walked}");

        def.Walls.RemoveAt(1);
        def.Walls.Add(new WallDef { A = new[] { 3000f, 2000f }, B = new[] { 4096f, 2000f }, Thickness = 3f, High = true });
        Assert.Null(MapBake.Build(def).FindCommanderRoute(new Vector2(500, 500), new Vector2(500, 3500)));
    }

    [Fact]
    public void CommanderAndSquadAgreeOnTheCostRoughly()
    {
        var def = TestMapGenerator.Generate(5000, 3);
        def.Roads.Clear(); // compare like with like: the squad level has no roads
        var bake = MapBake.Build(def);
        var squad = new SquadRouter(bake);
        var rng = new Core.Rng(4);
        int compared = 0;
        for (int i = 0; i < 40; i++)
        {
            var a = new Vector2(rng.Range(0, 5000), rng.Range(0, 5000));
            var b = new Vector2(rng.Range(0, 5000), rng.Range(0, 5000));
            var c = bake.FindCommanderRoute(a, b);
            var s = squad.FindRoute(a, b);
            Assert.Equal(s == null, c == null);
            if (s == null || s.Cost < 1500f) continue;
            compared++;
            // Close, though not exact: the commander counts the walk from the spot to the first area middle as a
            // straight line, and the squad level counts from the start pocket's middle.
            Assert.True(c!.Cost >= s.Cost * 0.95f && c.Cost <= s.Cost * 1.25f, $"{a} -> {b}: commander {c.Cost:0}, squad {s.Cost:0}");
        }
        Assert.True(compared >= 15);
    }

    [Fact]
    public void CommanderGraphSurvivesSaveAndLoad()
    {
        var def = TestMapGenerator.Generate(3000, 6);
        var bake = MapBake.Build(def);
        using var ms = new MemoryStream();
        bake.Save(ms);
        ms.Position = 0;
        var back = MapBake.Load(ms, bake.Hash)!;
        Assert.Equal(bake.Commander.Nodes, back.Commander.Nodes);
        Assert.Equal(bake.Commander.Edges, back.Commander.Edges);
        Assert.Equal(bake.Commander.PocketArea, back.Commander.PocketArea);
        var a = new Vector2(200, 300);
        var b = new Vector2(2800, 2700);
        Assert.Equal(bake.FindCommanderRoute(a, b)?.Waypoints, back.FindCommanderRoute(a, b)?.Waypoints);
    }

    [Fact]
    public void GeneratedMapRoadsCrossTheBarriersAtGaps()
    {
        var def = TestMapGenerator.Generate(20000, 1);
        Assert.True(def.Roads.Count > 40);
        var bake = MapBake.Build(def);
        // Most journeys between villages use a road.
        var rng = new Core.Rng(8);
        int routes = 0, onRoad = 0;
        for (int i = 0; i < 30; i++)
        {
            var ra = def.Roads[rng.NextInt(def.Roads.Count)];
            var rb = def.Roads[rng.NextInt(def.Roads.Count)];
            var r = bake.FindCommanderRoute(Map.BattleMap.V(ra.Points[0]), Map.BattleMap.V(rb.Points[^1]));
            if (r == null) continue;
            routes++;
            if (r.Waypoints.Any(w => w.OnRoad)) onRoad++;
        }
        Assert.True(routes >= 25, $"{routes} routes");
        Assert.True(onRoad > routes / 2, $"{onRoad} of {routes} use a road");
    }
}
