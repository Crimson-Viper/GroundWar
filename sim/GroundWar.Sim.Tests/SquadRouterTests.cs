using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using GroundWar.Sim.Map.Bake;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Squad-level routes on the map bake, watched ground, and the per-tick route budget.
/// See docs/systems/map-bake.md (Squad routes).</summary>
public class SquadRouterTests
{
    private static WallDef Wall(float ax, float ay, float bx, float by) =>
        new() { A = new[] { ax, ay }, B = new[] { bx, by }, Thickness = 1f, High = true };

    private static AreaDef Woods(float x0, float y0, float x1, float y1) =>
        new() { Kind = "woods", Points = { new[] { x0, y0 }, new[] { x1, y0 }, new[] { x1, y1 }, new[] { x0, y1 } } };

    [Fact]
    public void OpenGroundRouteIsStraight()
    {
        var bake = MapBake.Build(new MapDef { Width = 1024, Height = 1024 });
        var route = new SquadRouter(bake).FindRoute(new Vector2(20, 20), new Vector2(1000, 900));
        Assert.NotNull(route);
        Assert.Single(route!.Waypoints);
        Assert.Equal(new Vector2(1000, 900), route.Waypoints[^1]);
    }

    [Fact]
    public void RouteGoesThroughTheGapInALongWall()
    {
        var def = new MapDef { Width = 1024, Height = 1024 };
        def.Walls.Add(Wall(0, 500, 800, 500));
        def.Walls.Add(Wall(808, 500, 1024, 500)); // the only gap: x 800..808
        var bake = MapBake.Build(def);
        var route = new SquadRouter(bake).FindRoute(new Vector2(100, 100), new Vector2(100, 900));
        Assert.NotNull(route);
        Assert.True(route!.Cost > 1400f); // 100 -> gap -> back is far longer than the 800 m straight line
        // Every leg can be walked on the soldiers' own 1 m grid, and only through the gap.
        var map = new BattleMap(def, new CombatRules());
        var at = new Vector2(100, 100);
        float walked = 0f;
        foreach (var wp in route.Waypoints)
        {
            var leg = map.Nav.FindPath(at, wp);
            Assert.NotNull(leg);
            foreach (var p in leg!) { walked += Vector2.Distance(at, p); at = p; }
        }
        Assert.True(walked > 1400f, $"walked {walked:0} m");
        Assert.True(walked < route.Cost * 1.15f, $"walked {walked:0} m, route said {route.Cost:0}");
    }

    [Fact]
    public void NoRouteIntoAWalledOffArea()
    {
        var def = new MapDef { Width = 512, Height = 512 };
        def.Walls.Add(Wall(0, 256, 512, 256));
        var router = new SquadRouter(MapBake.Build(def));
        var search = router.Begin(new Vector2(50, 50), new Vector2(50, 450));
        Assert.True(search.Done); // known at once from the islands, no searching
        Assert.Null(search.Result);
    }

    [Fact]
    public void ShortDetourBeatsGoingThroughAWood()
    {
        var def = new MapDef { Width = 1280, Height = 640 };
        def.Areas.Add(Woods(384, 256, 896, 384)); // a long narrow wood along the straight line, open ground around it
        var route = new SquadRouter(MapBake.Build(def)).FindRoute(new Vector2(100, 320), new Vector2(1180, 320));
        Assert.NotNull(route);
        Assert.Contains(route!.Waypoints, p => p.Y < 256 || p.Y > 384);
    }

    [Fact]
    public void RouteKeepsOutOfSightOfAKnownEnemy()
    {
        // A wood belt south of the straight line; the enemy watches the open ground from the north.
        var def = new MapDef { Width = 1280, Height = 768 };
        def.Areas.Add(Woods(160, 420, 1120, 700));
        var rules = new TerrainRules();
        var terrain = new Terrain(def, rules, spawnTrees: false);
        var bake = MapBake.Build(def, rules);
        var router = new SquadRouter(bake);
        var from = new Vector2(100, 400);
        var to = new Vector2(1180, 400);

        var plain = router.FindRoute(from, to)!;
        Assert.All(plain.Waypoints, p => Assert.True(p.Y < 430));

        var watched = WatchedGround.Build(bake, new[] { new Vector2(640, 60) }, terrain.SightBlocked);
        var careful = router.FindRoute(from, to, s => watched[s])!;
        Assert.True(careful.Waypoints.Average(p => p.Y) > 450, string.Join(" ", careful.Waypoints));
    }

    [Fact]
    public void BudgetedQueueGivesTheSameRoutesSpreadOverTicks()
    {
        var def = TestMapGenerator.Generate(3000, 2);
        var bake = MapBake.Build(def);
        var rng = new Core.Rng(11);
        var pairs = Enumerable.Range(0, 30).Select(_ =>
            (new Vector2(rng.Range(0, 3000), rng.Range(0, 3000)), new Vector2(rng.Range(0, 3000), rng.Range(0, 3000)))).ToList();

        var direct = new SquadRouter(bake);
        var expected = pairs.Select(p => direct.FindRoute(p.Item1, p.Item2)).ToList();

        var queue = new RouteQueue(new SquadRouter(bake), budgetPerTick: 300);
        var got = new SquadRoute?[pairs.Count];
        var finished = new bool[pairs.Count];
        for (int i = 0; i < pairs.Count; i++)
        {
            int k = i;
            queue.Request(pairs[i].Item1, pairs[i].Item2, r => { got[k] = r; finished[k] = true; });
        }
        int ticks = 0;
        while (queue.Waiting > 0)
        {
            int spent = queue.Tick();
            Assert.True(spent <= 300);
            ticks++;
            Assert.True(ticks < 10000);
        }
        Assert.True(ticks > 3, $"only {ticks} ticks: the budget didn't spread the work");
        Assert.All(finished, Assert.True);
        for (int i = 0; i < pairs.Count; i++)
        {
            Assert.Equal(expected[i] == null, got[i] == null);
            if (expected[i] == null) continue;
            Assert.Equal(expected[i]!.Waypoints, got[i]!.Waypoints);
            Assert.Equal(expected[i]!.Cost, got[i]!.Cost);
        }
    }

    [Fact]
    public void RoutesAcrossAFiveKilometreMapAreQuick()
    {
        var def = TestMapGenerator.Generate(5000, 1);
        var bake = MapBake.Build(def);
        var router = new SquadRouter(bake);
        var rng = new Core.Rng(5);
        router.FindRoute(new Vector2(100, 100), new Vector2(4900, 4900)); // warm up
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int found = 0;
        for (int i = 0; i < 50; i++)
        {
            var r = router.FindRoute(new Vector2(rng.Range(0, 5000), rng.Range(0, 5000)), new Vector2(rng.Range(0, 5000), rng.Range(0, 5000)));
            if (r != null) found++;
        }
        double msEach = sw.Elapsed.TotalMilliseconds / 50;
        Assert.True(found >= 40, $"only {found} of 50 routes found");
        Assert.True(msEach < 50, $"{msEach:0.0} ms per route");
    }
}
