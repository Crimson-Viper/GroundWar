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
