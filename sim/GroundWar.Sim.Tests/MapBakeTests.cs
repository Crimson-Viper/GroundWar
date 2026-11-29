using System.Numerics;
using System.Text.Json;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using GroundWar.Sim.Map.Bake;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The map bake: sectors, pockets, crossings, saving and loading. See docs/systems/map-bake.md.</summary>
public class MapBakeTests
{
    private static MapDef Open(float w = 256, float h = 256) => new() { Name = "open", Width = w, Height = h };

    private static WallDef Wall(float ax, float ay, float bx, float by, bool hedge = false) =>
        new() { A = new[] { ax, ay }, B = new[] { bx, by }, Thickness = 1f, High = !hedge, Hedge = hedge };

    [Fact]
    public void OpenFlatMapIsOnePocketPerSectorAllJoined()
    {
        var bake = MapBake.Build(Open());
        Assert.Equal(4, bake.Width);
        Assert.Equal(4, bake.Height);
        Assert.Equal(16, bake.Nodes.Length);
        Assert.All(bake.Walkable, w => Assert.Equal(255, w));
        Assert.All(bake.MoveCost, c => Assert.Equal(1f, c, 3));
        Assert.All(bake.Openness, o => Assert.Equal(1f, o));
        Assert.Single(bake.Island.Distinct());
        // 4x4 sectors have 2 * 4 * 3 = 24 shared edges and 2 * 3 * 3 = 18 diagonals, each one crossing
        // (stored both ways).
        Assert.Equal(84, bake.Edges.Length);
        Assert.True(bake.Connected(new Vector2(5, 5), new Vector2(250, 250)));
    }

    [Fact]
    public void MapSizeThatIsNotAWholeNumberOfSectorsBlocksThePartBeyondTheEdge()
    {
        var bake = MapBake.Build(Open(100, 70));
        Assert.Equal(2, bake.Width);
        Assert.Equal(2, bake.Height);
        Assert.Equal(255, bake.Walkable[0]);
        Assert.InRange(bake.Walkable[3], 11, 16); // 36 x 6 of 64 x 64 metres, out of 255
        Assert.True(bake.Connected(new Vector2(10, 10), new Vector2(95, 68)));
    }

    [Fact]
    public void WallRightAcrossTheMapMakesTwoIslandsAndAGapJoinsThem()
    {
        var cut = Open();
        cut.Walls.Add(Wall(0, 100, 256, 100));
        var bake = MapBake.Build(cut);
        Assert.False(bake.Connected(new Vector2(30, 30), new Vector2(30, 200)));
        Assert.True(bake.Connected(new Vector2(30, 30), new Vector2(200, 30)));

        var gap = Open();
        gap.Walls.Add(Wall(0, 100, 150, 100));
        gap.Walls.Add(Wall(156, 100, 256, 100));
        var joined = MapBake.Build(gap);
        Assert.True(joined.Connected(new Vector2(30, 30), new Vector2(30, 200)));
    }

    [Fact]
    public void HedgeDoesNotCutTheRouteButCounts()
    {
        var def = Open();
        def.Walls.Add(Wall(0, 100, 256, 100, hedge: true));
        var bake = MapBake.Build(def);
        Assert.True(bake.Connected(new Vector2(30, 30), new Vector2(30, 200)));
        Assert.Equal(64f, bake.HedgeMetres[bake.SectorIndex(new Vector2(30, 100))], 0);
        Assert.True(bake.Cover[bake.SectorIndex(new Vector2(30, 100))] > 0.1f);
    }

    [Fact]
    public void SectorSplitByAWallHasTwoPocketsAndKnowsWhichSideYouAreOn()
    {
        var def = Open(128, 128);
        def.Walls.Add(Wall(0, 32, 128, 32)); // cuts the top row of sectors in two, and the map too
        var bake = MapBake.Build(def);
        int s = bake.SectorIndex(new Vector2(10, 10));
        Assert.Equal(2, bake.NodeCount(s));
        int north = bake.NodeAt(new Vector2(10, 10)), south = bake.NodeAt(new Vector2(10, 50));
        Assert.NotEqual(north, south);
        Assert.Equal(s, bake.Nodes[north].Sector);
        Assert.Equal(s, bake.Nodes[south].Sector);
        Assert.True(bake.Nodes[north].Point.Y < 32 && bake.Nodes[south].Point.Y > 32);
        Assert.NotEqual(bake.Island[north], bake.Island[south]);
        // Standing in the wall itself snaps to a side within a few metres.
        Assert.True(bake.NodeAt(new Vector2(10, 32)) >= 0);
    }

    [Fact]
    public void ClosedRoomIsItsOwnIsland()
    {
        var def = Open(128, 128);
        def.Walls.Add(Wall(20, 20, 40, 20));
        def.Walls.Add(Wall(40, 20, 40, 40));
        def.Walls.Add(Wall(40, 40, 20, 40));
        def.Walls.Add(Wall(20, 40, 20, 20));
        var bake = MapBake.Build(def);
        Assert.False(bake.Connected(new Vector2(30, 30), new Vector2(100, 100)));
        Assert.True(bake.Connected(new Vector2(10, 10), new Vector2(100, 100)));
    }

    [Fact]
    public void WoodsAndSlopesAreSlowerAndWoodsAreCover()
    {
        var def = Open(256, 128);
        def.Areas.Add(new AreaDef { Kind = "woods", Points = { new[] { 0f, 0f }, new[] { 64f, 0f }, new[] { 64f, 64f }, new[] { 0f, 64f } } });
        def.Hills.Add(new HillDef { Center = new[] { 192f, 64f }, Radius = 60f, Height = 20f });
        var bake = MapBake.Build(def);
        int wood = bake.SectorIndex(new Vector2(30, 30));
        int open = bake.SectorIndex(new Vector2(100, 100));
        int hill = bake.SectorIndex(new Vector2(170, 40));
        Assert.Equal(1f, bake.Woods[wood], 2);
        Assert.True(bake.Cover[wood] >= 0.45f);
        Assert.True(bake.MoveCost[wood] > 1.2f);
        Assert.Equal(1f, bake.MoveCost[open], 2);
        Assert.True(bake.MoveCost[hill] > 1.1f);
        Assert.True(bake.MeanHeight[hill] > 3f);
        Assert.True(bake.Openness[wood] < 0.5f); // you can't see far out of the middle of a wood
    }

    [Fact]
    public void CrossingCostsFollowTheGround()
    {
        var def = Open(256, 64);
        def.Areas.Add(new AreaDef { Kind = "woods", Points = { new[] { 128f, 0f }, new[] { 192f, 0f }, new[] { 192f, 64f }, new[] { 128f, 64f } } });
        var bake = MapBake.Build(def);
        float CostBetween(int sa, int sb)
        {
            int a = bake.FirstNode[sa];
            foreach (var e in bake.EdgesOf(a)) if (bake.Nodes[e.To].Sector == sb) return e.Cost;
            return float.NaN;
        }
        float openCrossing = CostBetween(0, 1), woodsCrossing = CostBetween(1, 2);
        Assert.Equal(64f, openCrossing, 1);
        Assert.True(woodsCrossing > openCrossing * 1.05f);
    }

    [Fact]
    public void SaveAndLoadGiveTheSameBake()
    {
        var def = TestMapGenerator.Generate(1500, 3);
        var bake = MapBake.Build(def);
        using var ms = new MemoryStream();
        bake.Save(ms);
        ms.Position = 0;
        var back = MapBake.Load(ms, bake.Hash);
        Assert.NotNull(back);
        Assert.Equal(bake.Walkable, back!.Walkable);
        Assert.Equal(bake.MoveCost, back.MoveCost);
        Assert.Equal(bake.Openness, back.Openness);
        Assert.Equal(bake.Nodes, back.Nodes);
        Assert.Equal(bake.Edges, back.Edges);
        Assert.Equal(bake.Island, back.Island);
        var rng = new Core.Rng(9);
        for (int i = 0; i < 500; i++)
        {
            var p = new Vector2(rng.Range(0, 1500), rng.Range(0, 1500));
            Assert.Equal(bake.NodeAt(p), back.NodeAt(p));
        }
    }

    [Fact]
    public void BakeIsTheSameEveryTime()
    {
        var def = TestMapGenerator.Generate(1500, 5);
        byte[] Bytes()
        {
            using var ms = new MemoryStream();
            MapBake.Build(def).Save(ms);
            return ms.ToArray();
        }
        Assert.Equal(Bytes(), Bytes());
    }

    [Fact]
    public void ChangedMapGivesADifferentHashAndTheOldBakeIsRefused()
    {
        var def = Open();
        var bake = MapBake.Build(def);
        using var ms = new MemoryStream();
        bake.Save(ms);
        def.Walls.Add(Wall(0, 100, 50, 100));
        string newHash = MapBake.ComputeHash(def, new TerrainRules(), new BakeSettings());
        Assert.NotEqual(bake.Hash, newHash);
        ms.Position = 0;
        Assert.Null(MapBake.Load(ms, newHash));
        Assert.NotEqual(bake.Hash, MapBake.ComputeHash(Open(), new TerrainRules { WoodsSpeedFactor = 0.5f }, new BakeSettings()));
    }

    [Fact]
    public void CacheRebuildsOnlyWhenTheMapChanges()
    {
        string dir = Path.Combine(Path.GetTempPath(), "gw-bake-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string path = Path.Combine(dir, "m.bake");
            var def = Open();
            BakeCache.LoadOrBuild(def, path, out bool first);
            BakeCache.LoadOrBuild(def, path, out bool second);
            def.Walls.Add(Wall(0, 100, 50, 100));
            BakeCache.LoadOrBuild(def, path, out bool third);
            File.WriteAllText(path, "not a bake");
            var b = BakeCache.LoadOrBuild(def, path, out bool fourth);
            Assert.True(first);
            Assert.False(second);
            Assert.True(third);
            Assert.True(fourth);
            Assert.Equal(16, b.Width * b.Height);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void EveryRepoMapBakes()
    {
        var rules = TestData.Data.Rules.Terrain;
        foreach (var file in Directory.GetFiles(Path.Combine(TestData.Source.Root, "maps"), "*.json"))
        {
            var def = GameData.Parse<MapDef>(File.ReadAllText(file));
            var bake = MapBake.Build(def, rules);
            Assert.True(bake.Nodes.Length >= bake.SectorCount / 2, file);
            // The middle of every repo map can reach most of the rest of it.
            int mid = bake.NodeAt(new Vector2(def.Width / 2, def.Height / 2));
            if (mid < 0) continue;
            int reach = bake.Island.Count(i => i == bake.Island[mid]);
            Assert.True(reach > bake.Nodes.Length * 0.8f, file);
        }
    }

    [Fact]
    public void GeneratedMapIsTheSameForTheSameSeed()
    {
        string a = JsonSerializer.Serialize(TestMapGenerator.Generate(3000, 7));
        string b = JsonSerializer.Serialize(TestMapGenerator.Generate(3000, 7));
        string c = JsonSerializer.Serialize(TestMapGenerator.Generate(3000, 8));
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
    }

    [Fact]
    public void FiveKilometreMapBakesQuicklyAndCrossesItsBarriersAtTheGaps()
    {
        var def = TestMapGenerator.Generate(5000, 1);
        var bake = MapBake.Build(def);
        Assert.True(bake.BuildTime.TotalSeconds < 20, $"bake took {bake.BuildTime.TotalSeconds:0.0} s");
        // Most of the map is one big island: the barriers have gaps.
        int biggest = bake.Island.GroupBy(i => i).Max(g => g.Count());
        Assert.True(biggest > bake.Nodes.Length * 0.95f, $"largest island {biggest} of {bake.Nodes.Length}");
    }

    [Fact]
    public void TerrainHeightsAreUnchangedByTheFasterBuild()
    {
        // The terrain now only visits the corners each hill reaches; heights must match the plain sum of every hill.
        var def = TestMapGenerator.Generate(2000, 4);
        var t = new Terrain(def, new TerrainRules(), spawnTrees: false);
        var rng = new Core.Rng(2);
        for (int i = 0; i < 200; i++)
        {
            float x = MathF.Floor(rng.Range(0, 2000) / Terrain.CellSize) * Terrain.CellSize;
            float y = MathF.Floor(rng.Range(0, 2000) / Terrain.CellSize) * Terrain.CellSize;
            var p = new Vector2(x, y);
            float expected = 0f;
            foreach (var h in def.Hills) expected += Bump(Vector2.Distance(p, BattleMap.V(h.Center)), h.Radius) * h.Height;
            foreach (var r in def.Ridges)
                expected += Bump(MathF.Sqrt(Core.Geo.PointSegmentDistSq(p, BattleMap.V(r.A), BattleMap.V(r.B), out _)), r.Width) * r.Height;
            Assert.Equal(expected, t.HeightAt(p), 3);
        }

        static float Bump(float d, float radius) =>
            d >= radius || radius <= 0f ? 0f : 0.5f * (1f + MathF.Cos(MathF.PI * d / radius));
    }
}
