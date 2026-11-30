using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using GroundWar.Sim.Map.Bake;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Main bases (rail hubs), towns and roads (docs/systems/rail-hubs-and-towns.md).</summary>
public class RailHubTests
{
    /// <summary>The company defence drill on the farmhouse map, with the map given a main base for Blue (and towns).</summary>
    private static Battle WithBases(Action<MapDef> edit, Action<ScenarioDef>? editScenario = null)
    {
        var data = GameData.Load(TestData.Source);
        var sc = GameData.LoadScenario(TestData.Source, "scenarios/drill_defence.json");
        sc.Orders.Clear();
        editScenario?.Invoke(sc);
        var map = GameData.LoadMap(TestData.Source, sc.Map);
        edit(map);
        return new Battle(data, sc, map, 1);
    }

    [Fact]
    public void ASideWithAMainBaseIsSuppliedFromItsRailheadInsteadOfAnHqDump()
    {
        var b = WithBases(m => m.Bases.Add(new BaseDef { Side = "Blue", Name = "Blue main base", Position = new[] { 15f, 150f } }));
        var hub = b.Hub(Side.Blue);
        Assert.NotNull(hub);
        Assert.Null(b.Hub(Side.Red));
        // Blue: one depot, the railhead, at the base; no dump at the HQ.
        var blue = b.Depots.Where(d => d.Side == Side.Blue).ToList();
        Assert.Single(blue);
        Assert.True(blue[0].IsRailHub);
        Assert.Equal(new Vector2(15, 150), blue[0].Position);
        Assert.Same(blue[0], hub!.Depot);
        Assert.Contains("railhead", blue[0].Name);
        // Red has no base on this map: it keeps its HQ dump, as before.
        var red = b.Depots.Where(d => d.Side == Side.Red).ToList();
        Assert.Single(red);
        Assert.False(red[0].IsRailHub);
        Assert.Equal(new Vector2(392, 150), red[0].Position);
        // The railhead has carrying parties like any depot.
        Assert.Contains(b.Parties, p => p.Depot == blue[0]);
    }

    [Fact]
    public void ListedForwardDepotsAreKeptBesideTheRailhead()
    {
        var b = WithBases(m => m.Bases.Add(new BaseDef { Side = "Blue", Position = new[] { 15f, 150f } }),
            sc => sc.Sides.First(s => s.Side == "Blue").Depots.Add(new DepotDef { Name = "Forward dump", Position = new[] { 60f, 150f } }));
        var blue = b.Depots.Where(d => d.Side == Side.Blue).ToList();
        Assert.Equal(2, blue.Count);
        Assert.Single(blue, d => d.IsRailHub);
        Assert.Single(blue, d => d.Name == "Forward dump" && !d.IsRailHub);
    }

    [Fact]
    public void ATakenRailheadMeansTheHubIsLost()
    {
        var b = WithBases(m => m.Bases.Add(new BaseDef { Side = "Blue", Position = new[] { 15f, 150f } }));
        var hub = b.Hub(Side.Blue)!;
        Assert.False(hub.Lost);
        hub.Depot!.Lost = true;
        Assert.True(hub.Lost);
    }

    [Fact]
    public void ASideHasOnlyOneMainBase()
    {
        Assert.Throws<InvalidDataException>(() => WithBases(m =>
        {
            m.Bases.Add(new BaseDef { Side = "Blue", Position = new[] { 15f, 150f } });
            m.Bases.Add(new BaseDef { Side = "Blue", Position = new[] { 15f, 50f } });
        }));
    }

    [Fact]
    public void ABattalionWithNoKeyPointsFightsOverTheTowns()
    {
        var data = GameData.Load(TestData.Source);
        var sc = GameData.LoadScenario(TestData.Source, "scenarios/battalion.json");
        sc.KeyPoints.Clear();
        var map = GameData.LoadMap(TestData.Source, sc.Map);
        map.Towns.Add(new TownDef { Name = "Hollowford", Position = new[] { 480f, 170f }, Radius = 120f });
        map.Towns.Add(new TownDef { Name = "Ashby", Position = new[] { 503f, 450f }, Radius = 40f });
        var b = new Battle(data, sc, map, 1);
        Assert.Equal(2, b.Towns.Count);
        Assert.Equal(new[] { "Hollowford", "Ashby" }, b.KeyPoints.Select(k => k.Name));
        Assert.Equal(60f, b.KeyPoints[0].Radius); // a big town's key point is its middle, not its whole spread
        Assert.Equal(40f, b.KeyPoints[1].Radius);

        // A scenario's own key points win over the towns.
        var own = Battle.Load(TestData.Source, "scenarios/battalion.json", 1);
        Assert.Equal(GameData.LoadScenario(TestData.Source, "scenarios/battalion.json").KeyPoints.Select(k => k.Name), own.KeyPoints.Select(k => k.Name));
    }

    [Fact]
    public void MapsWithoutBasesAreUnchanged()
    {
        // No repo map has bases or towns yet, and generated test maps only get them when asked.
        var b = Battle.Load(TestData.Source, "scenarios/drill_defence.json", 1);
        Assert.Null(b.Hub(Side.Blue));
        Assert.Null(b.Hub(Side.Red));
        Assert.DoesNotContain(b.Depots, d => d.IsRailHub);
        var plain = TestMapGenerator.Generate(3000, 2);
        Assert.Empty(plain.Bases);
        Assert.Empty(plain.Towns);
        Assert.Empty(plain.Railways);
    }

    [Fact]
    public void AGeneratedBattleMapHasTwoBasesNamedTownsAndOneRoadNet()
    {
        var def = TestMapGenerator.Generate(8000, 3, withBases: true);
        Assert.Equal(2, def.Bases.Count);
        var blue = def.Bases.Single(x => x.Side == "Blue");
        var red = def.Bases.Single(x => x.Side == "Red");
        Assert.True(blue.Position[0] < 1000f && red.Position[0] > 7000f, "each base is near its own edge");
        Assert.Equal(2, def.Railways.Count);
        Assert.Contains(def.Railways, r => r.Points[0][0] == 0f);    // Blue's line comes in from the west edge
        Assert.Contains(def.Railways, r => r.Points[0][0] == 8000f); // Red's from the east
        Assert.NotEmpty(def.Towns);
        Assert.Equal(def.Towns.Count, def.Towns.Select(t => t.Name).Distinct().Count());

        // Every town and both bases are on one road net (roads meet where they share a point).
        var points = new List<Vector2>();
        var parent = new List<int>();
        int Node(Vector2 p)
        {
            for (int i = 0; i < points.Count; i++) if (Vector2.DistanceSquared(points[i], p) <= 4f) return i;
            points.Add(p); parent.Add(parent.Count); return points.Count - 1;
        }
        int Find(int i) { while (parent[i] != i) i = parent[i]; return i; }
        foreach (var r in def.Roads.Where(r => r.Kind == "road"))
            for (int k = 0; k + 1 < r.Points.Count; k++)
                parent[Find(Node(BattleMap.V(r.Points[k])))] = Find(Node(BattleMap.V(r.Points[k + 1])));
        int net = Find(Node(BattleMap.V(blue.Position)));
        Assert.Equal(net, Find(Node(BattleMap.V(red.Position))));
        foreach (var t in def.Towns) Assert.Equal(net, Find(Node(BattleMap.V(t.Position))));

        // The commanders' graph finds a way from one base to the other that runs mostly along roads.
        var bake = MapBake.Build(def);
        var route = bake.FindCommanderRoute(BattleMap.V(blue.Position), BattleMap.V(red.Position));
        Assert.NotNull(route);
        Assert.True(route!.Waypoints.Count(w => w.OnRoad) > route.Waypoints.Count / 2);
    }
}
