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

/// <summary>Trains: groups arriving at a side's rail hub during the battle, and broken men leaving from it.</summary>
public class TrainTests
{
    private static readonly float[] HubAt = { 15f, 150f };

    /// <summary>The company defence drill with a main base for Blue and a train bringing a reserve squad and a tank.</summary>
    private static Battle WithTrain(float due = 60f, Action<ScenarioDef>? edit = null, bool hub = true)
    {
        var data = GameData.Load(TestData.Source);
        var sc = GameData.LoadScenario(TestData.Source, "scenarios/drill_defence.json");
        sc.Orders.Clear();
        var blue = sc.Sides.First(s => s.Side == "Blue");
        blue.Groups.Add(new GroupDef { Name = "Reserve Squad", Order = "Hold", Objective = new[] { 60f, 150f }, ObjectiveRadius = 12f,
            SpawnCenter = new[] { 200f, 20f }, SpawnSize = new[] { 10f, 10f }, Weapons = new() { ["rifle"] = 8, ["lmg"] = 1 } });
        blue.Groups.Add(new GroupDef { Name = "Reserve Tank", Order = "Hold", Objective = new[] { 50f, 120f }, ObjectiveRadius = 15f,
            SpawnCenter = new[] { 200f, 20f }, SpawnSize = new[] { 2f, 2f }, Vehicles = new() { ["tank"] = 1 } });
        blue.Trains.Add(new TrainDef { Time = due, Groups = { "Reserve Squad", "Reserve Tank" } });
        edit?.Invoke(sc);
        var map = GameData.LoadMap(TestData.Source, sc.Map);
        if (hub) map.Bases.Add(new BaseDef { Side = "Blue", Name = "Blue main base", Position = HubAt, Radius = 25f });
        return new Battle(data, sc, map, 1);
    }

    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    [Fact]
    public void TrainGroupsWaitAtTheHubOutOfTheBattleUntilTheTrainIsIn()
    {
        var b = WithTrain(due: 60f);
        var squad = b.Groups.First(g => g.Name == "Reserve Squad");
        var tank = b.Soldiers.First(s => s.IsTank && s.Side == Side.Blue);
        Assert.True(squad.OnTrain);
        Assert.All(squad.Members, m => Assert.Equal(SoldierStatus.OnTrain, m.Status));
        Assert.Equal(SoldierStatus.OnTrain, tank.Status);
        Assert.All(tank.Crew, m => Assert.Equal(SoldierStatus.OnTrain, m.Status));
        Assert.All(squad.Members, m => Assert.True(Vector2.Distance(m.Position, new Vector2(HubAt[0], HubAt[1])) < 30f, "waiting at the hub, not where the group def put them"));
        Assert.Single(b.Trains);

        Run(b, 30f);
        Assert.True(squad.OnTrain);
        Assert.All(squad.Members, m => { Assert.Equal(0, m.ShotsFired); Assert.Equal(SoldierStatus.OnTrain, m.Status); });
        Assert.Contains("On the train", squad.Status);

        Run(b, 35f);
        Assert.True(b.Trains[0].Arrived);
        Assert.False(squad.OnTrain);
        Assert.All(squad.Members, m => Assert.Equal(SoldierStatus.Active, m.Status));
        Assert.Equal(SoldierStatus.Active, tank.Status);
        Assert.All(tank.Crew, m => Assert.Equal(SoldierStatus.Mounted, m.Status));
        Assert.Contains(b.Log.Entries, e => e.Text.StartsWith("Train in at Blue main base: Reserve Squad, Reserve Tank"));

        // Once in, the squad sets off for its post like any other (50 m east of the hub).
        float best = 0f;
        for (int k = 0; k < 60 && best < 35f; k++) { Run(b, 1f); best = MathF.Max(best, squad.Members.Average(m => m.Position.X) - HubAt[0]); }
        Assert.True(best >= 35f, $"the squad got {best:0} m from the hub towards its post");
    }

    [Fact]
    public void ATrainForALostHubNeverComes()
    {
        var b = WithTrain(due: 30f);
        b.Hub(Side.Blue)!.Depot!.Lost = true;
        Run(b, 35f);
        Assert.True(b.Trains[0].Cancelled);
        Assert.False(b.Trains[0].Arrived);
        Assert.True(b.Groups.First(g => g.Name == "Reserve Squad").OnTrain);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("can't come in: the hub has been lost"));
    }

    [Fact]
    public void TrainsNeedAHubAndBringGroupsUnderBattalion()
    {
        Assert.Throws<InvalidDataException>(() => WithTrain(hub: false));
        Assert.Throws<InvalidDataException>(() => WithTrain(edit: sc => sc.Companies[0].Squads.Add("Reserve Squad")));
        Assert.Throws<InvalidDataException>(() => WithTrain(edit: sc => sc.Sides[0].Trains[0].Groups.Add("Nobody")));
    }

    [Fact]
    public void ABrokenManNearHisHubLeavesTheBattlefieldThere()
    {
        var b = WithTrain(due: 10_000f);
        var man = b.Soldiers.First(s => s.Side == Side.Blue && s.Group.Name == "1st Squad");
        man.Position = new Vector2(70, 150);
        man.Nerve = 0f;
        man.MoraleState = MoraleState.Broken;
        b.Hash.Rebuild(b.Soldiers);
        Run(b, 60f);
        Assert.Equal(SoldierStatus.Routed, man.Status);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains(man.Label) && e.Text.Contains("rail hub"));
    }

    /// <summary>Trains are only the explanation for how men and supplies reach the battlefield (Jimmy, 30 Nov 2026):
    /// men still on the train can't be seen, shot or shelled, even by an enemy standing right beside the hub.</summary>
    [Fact]
    public void MenOnTheTrainCantBeSeenOrHit()
    {
        var b = WithTrain(due: 10_000f);
        var hub = new Vector2(HubAt[0], HubAt[1]);
        var aboard = b.Soldiers.Where(s => s.Status == SoldierStatus.OnTrain).ToList();
        Assert.NotEmpty(aboard);
        // An enemy rifleman 20 m from the hub (outside the HQ overrun radius), looking straight at it.
        var red = b.Soldiers.First(s => s.Side == Side.Red && s.IsActive && !s.IsTank && s.Vehicle == null);
        red.Position = hub + new Vector2(20f, 35f);
        red.Facing = Vector2.Normalize(hub - red.Position);
        b.Hash.Rebuild(b.Soldiers);
        Assert.DoesNotContain(b.Hash.Near(Side.Blue, hub, 60f), s => s.Status == SoldierStatus.OnTrain);
        for (int k = 0; k < 10; k++)
        {
            Run(b, 0.5f);
            Assert.DoesNotContain(red.VisibleEnemies, e => e.Status == SoldierStatus.OnTrain);
        }
        Assert.All(aboard, m => Assert.Equal(SoldierStatus.OnTrain, m.Status));
    }

    /// <summary>The railway line is scenery (Jimmy, 30 Nov 2026): it can't be cut and the battle doesn't read it, so
    /// the same battle with the line taken off the map plays out exactly the same, trains and all.</summary>
    [Fact]
    public void TheRailwayLineIsSceneryAndChangesNothing()
    {
        Battle Make(bool rails)
        {
            var data = GameData.Load(TestData.Source);
            var sc = GameData.LoadScenario(TestData.Source, "scenarios/rail_hubs.json");
            var map = GameData.LoadMap(TestData.Source, sc.Map);
            Assert.NotEmpty(map.Railways);
            if (!rails) map.Railways.Clear();
            var b = new Battle(data, sc, map, 1);
            b.PlayerHandOver(true);
            return b;
        }
        var with = Make(true);
        var without = Make(false);
        Run(with, 1260f);
        Run(without, 1260f);
        Assert.True(with.Trains.All(t => t.Arrived) && without.Trains.All(t => t.Arrived));
        Assert.Equal(with.Soldiers.Select(s => (s.Position, s.Status)), without.Soldiers.Select(s => (s.Position, s.Status)));
    }

    [Fact]
    public void TheRailHubsScenarioHasEachHqInItsBaseAndItsTankComesUpTheRoadByTrain()
    {
        var b = Battle.Load(TestData.Source, "scenarios/rail_hubs.json", 1);
        b.PlayerHandOver(true);
        foreach (var side in new[] { Side.Blue, Side.Red })
        {
            var hub = b.Hub(side)!;
            Assert.True(Vector2.Distance(b.Hq(side)!.Position, hub.Position) <= hub.Radius, $"{side}'s HQ is inside its main base");
            Assert.Single(b.Depots, d => d.Side == side && d.IsRailHub);
        }
        Assert.Equal(new[] { "Osmont", "Salmere", "Salvale", "Wenby" }, b.Towns.Select(t => t.Name).OrderBy(n => n));
        var tank = b.Soldiers.First(s => s.IsTank);
        Run(b, 1300f);
        Assert.True(b.Trains.All(t => t.Arrived));
        // 2.8 km by road from the hub in under 400 s (it unloads at 15 minutes).
        Assert.True(Vector2.Distance(tank.Position, new Vector2(3250, 3270)) < 400f, $"tank at {tank.Position}");
    }
}
