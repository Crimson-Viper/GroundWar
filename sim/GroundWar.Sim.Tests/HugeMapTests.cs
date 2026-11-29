using System.Diagnostics;
using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using Xunit;
using Xunit.Abstractions;

namespace GroundWar.Sim.Tests;

/// <summary>The fine-level world (1 m nav grid, trees, cover points, battle grid) must fit a 20 x 20 km map.
/// See docs/systems/map-and-cover.md, "Huge maps". Memory and time limits here are generous on purpose (CI machines
/// vary); the numbers actually measured are printed to the test log.</summary>
public class HugeMapTests
{
    private const float Km20 = 20000f;
    private readonly ITestOutputHelper _out;
    public HugeMapTests(ITestOutputHelper output) => _out = output;

    private static Wall W(int id, float ax, float ay, float bx, float by, float thick = 0.6f) =>
        new() { Id = id, A = new Vector2(ax, ay), B = new Vector2(bx, by), Thickness = thick };

    /// <summary>A few farms' worth of walls dotted over the corners and middle of a 20 km square.</summary>
    private static List<Wall> ScatteredWalls()
    {
        var walls = new List<Wall>();
        foreach (var (cx, cy) in new[] { (300f, 300f), (10000f, 10000f), (19500f, 19500f), (4000f, 16000f) })
            for (int i = 0; i < 20; i++)
                walls.Add(W(walls.Count, cx + i * 12f, cy, cx + i * 12f, cy + 30f));
        return walls;
    }

    [Fact]
    public void ANavGridFor20KmBuildsSmallAndFast()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var sw = Stopwatch.StartNew();
        var nav = new NavGrid(Km20, Km20, ScatteredWalls(), 0.3f);
        sw.Stop();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        _out.WriteLine($"20 km nav grid: {nav.Width}x{nav.Height} cells, {nav.TilesX}x{nav.TilesY} tiles, " +
                       $"{nav.AllocatedTiles} allocated, ~{nav.ApproxBytes / 1024} KB held, {allocated / 1024} KB allocated, {sw.ElapsedMilliseconds} ms");
        Assert.Equal(20000, nav.Width);
        Assert.True(nav.AllocatedTiles < 40, $"{nav.AllocatedTiles} tiles allocated for a few walls");
        Assert.True(allocated < 8L * 1024 * 1024, $"allocated {allocated / 1024} KB");
        Assert.True(sw.ElapsedMilliseconds < 3000, $"took {sw.ElapsedMilliseconds} ms");
        Assert.False(nav.IsWalkable(new Vector2(19500f, 19515f)), "the far corner's walls are there");
        Assert.True(nav.IsWalkable(new Vector2(15000f, 3000f)));
        Assert.False(nav.IsWalkable(new Vector2(-0.5f, -0.5f)) && nav.IsWalkable(new Vector2(Km20 + 1f, 10f)));
    }

    [Fact]
    public void PathfindingWorksInTheFarCornerWithSmallScratch()
    {
        var nav = new NavGrid(Km20, Km20, ScatteredWalls(), 0.3f);
        // Go round a 30 m wall at the very edge of the map.
        Vector2 a = new(19590f, 19515f), b = new(19602f, 19515f);
        var path = nav.FindPath(a, b);
        Assert.NotNull(path);
        AssertLegsClear(nav, a, path!);
        Assert.Contains(path!, p => p.Y < 19500f || p.Y > 19530f);
        _out.WriteLine($"scratch pages after a short search: {nav.ScratchPages}");
        Assert.True(nav.ScratchPages <= 8, $"{nav.ScratchPages} scratch pages for a short detour");
    }

    [Fact]
    public void ALongDetourCrossesManyTilesAndStaysBounded()
    {
        // A 1.7 km wall with a gap 280 m from the start: the path must go along it, across five 64 m tiles, and A*
        // floods the half-disc in front of the wall (about 120,000 squares) on the way.
        var walls = new List<Wall> { W(0, 8000f, 10000f, 9280f, 10000f), W(1, 9300f, 10000f, 9700f, 10000f) };
        var nav = new NavGrid(Km20, Km20, walls, 0.3f) { MaxExpansions = 400000 };
        Vector2 a = new(9000f, 9990f), b = new(9000f, 10010f);
        var path = nav.FindPath(a, b);
        Assert.NotNull(path);
        AssertLegsClear(nav, a, path!);
        Assert.Contains(path!, p => p.X > 9275f && p.X < 9305f);
        _out.WriteLine($"long detour: {path!.Count} waypoints, {nav.ScratchPages} scratch pages (~{nav.ScratchPages * 48} KB)");
        Assert.True(nav.ScratchPages < 200, $"{nav.ScratchPages} pages");
        // The next search reuses the pages it already has.
        int pages = nav.ScratchPages;
        Assert.NotNull(nav.FindPath(b, a));
        Assert.Equal(pages, nav.ScratchPages);
    }

    [Fact]
    public void TankNavWoodsMatchTheTerrainSquareBySquare()
    {
        // An odd-shaped wood on a map whose size isn't a multiple of 4 m: every 1 m square whose middle is in a
        // woods square must be blocked for tanks, and nothing else (no walls here).
        var def = new MapDef { Name = "w", Width = 203, Height = 151 };
        def.Areas.Add(new AreaDef { Kind = "woods", Points = { new[] { 20f, 10f }, new[] { 190f, 40f }, new[] { 120f, 149f }, new[] { 5f, 90f } } });
        var map = new BattleMap(def, TestData.Data.Rules.Combat, TestData.Data.Rules.Terrain);
        var nav = map.TankNav;
        for (int y = 0; y < nav.Height; y++)
        for (int x = 0; x < nav.Width; x++)
            Assert.Equal(map.Terrain.KindAt(nav.CellCenter(x, y)) == GroundKind.Woods, nav.IsBlocked(x, y));
    }

    private static void AssertLegsClear(NavGrid nav, Vector2 start, List<Vector2> path)
    {
        var pts = new List<Vector2> { start };
        pts.AddRange(path);
        for (int i = 1; i < pts.Count; i++)
            Assert.True(nav.StraightLineClear(pts[i - 1], pts[i]), $"leg {i} cuts through a wall");
    }
}

public class HugeMapCoverTests
{
    private readonly ITestOutputHelper _out;
    public HugeMapCoverTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A20KmBattleMapBuildsWithoutMakingTreesOrCoverUpFront()
    {
        var def = GroundWar.Sim.Map.Bake.TestMapGenerator.Generate(20000f, 7);
        GC.Collect();
        long before = GC.GetTotalMemory(true);
        var sw = Stopwatch.StartNew();
        var map = new BattleMap(def, TestData.Data.Rules.Combat, TestData.Data.Rules.Terrain);
        long buildMs = sw.ElapsedMilliseconds;
        long held = GC.GetTotalMemory(true) - before;
        _out.WriteLine($"20 km battle map ({def.Walls.Count} walls, {def.Areas.Count} areas): built in {buildMs} ms, holds {held / (1024 * 1024)} MB; " +
                       $"{map.Terrain.TreeChunksBuilt} tree chunks, {map.CoverChunksBuilt} cover chunks made");
        Assert.Equal(0, map.Terrain.TreeChunksBuilt);
        Assert.Equal(0, map.CoverChunksBuilt);
        Assert.True(held < 400L * 1024 * 1024, $"holds {held / (1024 * 1024)} MB");

        // A battle in one corner only makes the cover and trees there.
        sw.Restart();
        int points = 0, behind = 0;
        for (float x = 2000; x < 3000; x += 25)
        for (float y = 2000; y < 3000; y += 25)
        {
            points += map.CoverNear(new Vector2(x, y), 20f).Count();
            if (map.ProtectionAt(new Vector2(x, y), new Vector2(x + 100, y)) > 0) behind++;
        }
        _out.WriteLine($"1 km square of queries: {points} cover hits, {behind} protected spots, {map.CoverChunksBuilt} cover chunks and " +
                       $"{map.Terrain.TreeChunksBuilt} tree chunks made, {sw.ElapsedMilliseconds} ms");
        Assert.True(points > 0);
        Assert.True(map.CoverChunksBuilt <= 15 * 15, $"{map.CoverChunksBuilt} cover chunks");
        Assert.True(map.Terrain.TreeChunksBuilt <= 17 * 17, $"{map.Terrain.TreeChunksBuilt} tree chunks");
    }

    [Fact]
    public void CoverIsTheSameWhicheverChunkIsMadeFirst()
    {
        var def = GroundWar.Sim.Map.Bake.TestMapGenerator.Generate(2000f, 3);
        var a = new BattleMap(def, TestData.Data.Rules.Combat, TestData.Data.Rules.Terrain);
        var b = new BattleMap(def, TestData.Data.Rules.Combat, TestData.Data.Rules.Terrain);
        // a: north-west to south-east, b: the other way round, with a foxhole dug before its chunk was made.
        var spots = new List<Vector2>();
        for (float y = 20; y < 2000; y += 40) for (float x = 20; x < 2000; x += 40) spots.Add(new Vector2(x, y));
        var hole = b.Nav.NearestWalkable(new Vector2(1001, 1001));
        b.AddFoxhole(hole);
        foreach (var p in spots) a.CoverNear(p, 30f).Count();
        a.AddFoxhole(hole);
        for (int i = spots.Count - 1; i >= 0; i--) b.CoverNear(spots[i], 30f).Count();
        string Key(CoverPoint c) => $"{c.Position.X:R},{c.Position.Y:R},{c.Kind},{c.Strength},{c.CanFire}";
        var sa = a.CoverPoints.Select(Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        var sb = b.CoverPoints.Select(Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        _out.WriteLine($"2 km generated map: {sa.Count} cover points");
        Assert.True(sa.Count > 1000);
        Assert.Equal(sa, sb);
        // And CoverNear lists them in the same order (soldiers pick the first of equally good spots).
        foreach (var p in spots.Take(200))
            Assert.Equal(a.CoverNear(p, 30f).Select(Key), b.CoverNear(p, 30f).Select(Key));
    }
}

public class HugeMapGridTests
{
    private readonly ITestOutputHelper _out;
    public HugeMapGridTests(ITestOutputHelper output) => _out = output;

    [Fact]
    public void A20KmBattleGridCostsNothingUntilReadAndControlFollowsTheSoldiers()
    {
        var def = GroundWar.Sim.Map.Bake.TestMapGenerator.Generate(20000f, 7);
        var map = new BattleMap(def, TestData.Data.Rules.Combat, TestData.Data.Rules.Terrain);
        GC.Collect();
        long before = GC.GetTotalMemory(true);
        var sw = Stopwatch.StartNew();
        var grid = new BattleGrid(map);
        long buildMs = sw.ElapsedMilliseconds;
        long held = GC.GetTotalMemory(true) - before;
        _out.WriteLine($"20 km battle grid: {grid.Width}x{grid.Height} squares, built in {buildMs} ms, holds {held / 1024} KB");
        Assert.Equal(4000, grid.Width);
        Assert.Equal(0, grid.StaticChunksBuilt);
        Assert.True(held < 8L * 1024 * 1024, $"holds {held / 1024} KB");
        Assert.True(buildMs < 1000, $"took {buildMs} ms");

        // A company commander scoring ground over a 1 km square.
        sw.Restart();
        float sum = 0;
        for (float x = 12000; x < 13000; x += 5)
        for (float y = 12000; y < 13000; y += 5)
            sum += grid.Cover[grid.IndexOf(new Vector2(x, y))];
        long coverMs = sw.ElapsedMilliseconds;
        sw.Restart();
        float vis = 0;
        for (float x = 12000; x < 12400; x += 5)
        for (float y = 12000; y < 12400; y += 5)
            vis += grid.Visibility[grid.IndexOf(new Vector2(x, y))];
        long visMs = sw.ElapsedMilliseconds;
        _out.WriteLine($"cover over 1 km: {grid.StaticChunksBuilt} chunks in {coverMs} ms; visibility over 400 m: " +
                       $"{grid.VisibilityChunksBuilt} chunks in {visMs} ms");
        Assert.True(sum > 0 && vis > 0);
        Assert.True(grid.StaticChunksBuilt <= 14 * 14, $"{grid.StaticChunksBuilt} chunks");
        Assert.True(grid.VisibilityChunksBuilt <= 6 * 6, $"{grid.VisibilityChunksBuilt} chunks");

        // Two battalions, 1,000 men each, 2 km apart: control is only kept round them.
        var rng = new Random(3);
        var men = new List<(Vector2, int)>();
        for (int i = 0; i < 1000; i++) men.Add((new Vector2(5000 + rng.Next(800), 5000 + rng.Next(800)), -1));
        for (int i = 0; i < 1000; i++) men.Add((new Vector2(7000 + rng.Next(800), 5000 + rng.Next(800)), 1));
        sw.Restart();
        grid.UpdateControl(men);
        grid.UpdateControl(men);
        long ctrlMs = sw.ElapsedMilliseconds / 2;
        _out.WriteLine($"control for 2,000 men: {grid.ControlChunksInUse} chunks in use, {ctrlMs} ms a refresh");
        Assert.True(grid.ControlChunksInUse < 300, $"{grid.ControlChunksInUse} chunks");
        Assert.True(grid.Control[grid.IndexOf(new Vector2(5400, 5400))] < 0);
        Assert.True(grid.Control[grid.IndexOf(new Vector2(7400, 5400))] > 0);
        // They all move away: the old chunks are dropped, not kept at zero.
        grid.UpdateControl(men.Select(m => (m.Item1 + new Vector2(6000, 6000), m.Item2)));
        Assert.Equal(0f, grid.Control[grid.IndexOf(new Vector2(5400, 5400))]);
        Assert.True(grid.ControlChunksInUse < 300);
    }
}

public class HugeMapSoldierHashTests
{
    [Fact]
    public void TheNearbySoldiersLookupFor20KmIsSmall()
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var hash = new GroundWar.Sim.Units.SoldierHash(20000f, 20000f);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 1024 * 1024, $"allocated {allocated / 1024} KB for an empty 20 km lookup");
        hash.Rebuild(Array.Empty<GroundWar.Sim.Units.Soldier>());
        Assert.Empty(hash.Near(GroundWar.Sim.Units.Side.Blue, new Vector2(19990f, 19990f), 300f));
    }
}
