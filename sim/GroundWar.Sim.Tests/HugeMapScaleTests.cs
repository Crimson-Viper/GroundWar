using System.Diagnostics;
using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map.Bake;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>A generated 20 km map, baked once and shared by the tests below.</summary>
public sealed class HugeMapFixture
{
    public MapDef Def { get; } = TestMapGenerator.Generate(20000, 1);
    public MapBake Bake { get; }
    public HugeMapFixture() { Bake = MapBake.Build(Def); }
}

/// <summary>
/// The route planning holds at R.U.S.E. size (20 x 20 km). Time limits are generous (tests run in Debug on shared CI
/// machines); the real numbers are in docs/systems/map-bake.md (Benchmark) from <c>--bench-paths</c>.
/// </summary>
public class HugeMapScaleTests : IClassFixture<HugeMapFixture>
{
    private readonly HugeMapFixture _f;
    public HugeMapScaleTests(HugeMapFixture f) { _f = f; }

    [Fact]
    public void TwentyKilometreMapBakesInSecondsAndStaysSmall()
    {
        var b = _f.Bake;
        Assert.Equal(313, b.Width);
        Assert.True(b.BuildTime.TotalSeconds < 90, $"bake took {b.BuildTime.TotalSeconds:0.0} s");
        using var ms = new MemoryStream();
        b.Save(ms);
        Assert.True(ms.Length < 20_000_000, $"bake file {ms.Length / 1e6:0.0} MB");
        // Most of the map is one island: barriers have gaps and roads cross them.
        int biggest = b.Island.GroupBy(i => i).Max(g => g.Count());
        Assert.True(biggest > b.Nodes.Length * 0.95f);
    }

    [Fact]
    public void SquadAndCommanderRoutesAcrossTwentyKilometresAreQuick()
    {
        var b = _f.Bake;
        var router = new SquadRouter(b);
        var rng = new Core.Rng(21);
        Vector2 Spot() => new(rng.Range(0, 20000), rng.Range(0, 20000));
        router.FindRoute(Spot(), Spot());
        b.FindCommanderRoute(Spot(), Spot());
        var sw = Stopwatch.StartNew();
        int found = 0;
        for (int i = 0; i < 40; i++) if (router.FindRoute(Spot(), Spot()) != null) found++;
        double squadMs = sw.Elapsed.TotalMilliseconds / 40;
        sw.Restart();
        for (int i = 0; i < 40; i++) if (b.FindCommanderRoute(Spot(), Spot()) != null) found++;
        double cmdMs = sw.Elapsed.TotalMilliseconds / 40;
        Assert.True(found >= 76, $"{found} of 80 routes found");
        Assert.True(squadMs < 100, $"squad route {squadMs:0.0} ms");
        Assert.True(cmdMs < 50, $"commander route {cmdMs:0.0} ms");
    }

    [Fact]
    public void BattalionReplanningAtOnceIsSpreadByTheBudget()
    {
        var queue = new RouteQueue(new SquadRouter(_f.Bake), budgetPerTick: 4000);
        var rng = new Core.Rng(31);
        int served = 0;
        for (int i = 0; i < 200; i++)
        {
            var a = new Vector2(rng.Range(0, 20000), rng.Range(0, 20000));
            var b = new Vector2(Math.Clamp(a.X + rng.Range(-3000, 3000), 0, 20000), Math.Clamp(a.Y + rng.Range(-3000, 3000), 0, 20000));
            queue.Request(a, b, _ => served++);
        }
        int ticks = 0;
        while (queue.Waiting > 0)
        {
            Assert.True(queue.Tick() <= 4000);
            Assert.True(++ticks < 300, "queue never drained");
        }
        Assert.Equal(200, served);
        Assert.True(ticks > 5, $"{ticks} ticks: the work wasn't spread"); // 200 approach marches don't fit in one tick
    }

    [Fact]
    public void JourneysBetweenVillagesMostlyUseRoads()
    {
        var def = _f.Def;
        Assert.True(def.Roads.Count > 40);
        var rng = new Core.Rng(8);
        int routes = 0, onRoad = 0;
        for (int i = 0; i < 30; i++)
        {
            var ra = def.Roads[rng.NextInt(def.Roads.Count)];
            var rb = def.Roads[rng.NextInt(def.Roads.Count)];
            var r = _f.Bake.FindCommanderRoute(Map.BattleMap.V(ra.Points[0]), Map.BattleMap.V(rb.Points[^1]));
            if (r == null) continue;
            routes++;
            if (r.Waypoints.Any(w => w.OnRoad)) onRoad++;
        }
        Assert.True(routes >= 25, $"{routes} routes");
        Assert.True(onRoad > routes / 2, $"{onRoad} of {routes} use a road");
    }
}
