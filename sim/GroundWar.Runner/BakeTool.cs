using System.Diagnostics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map.Bake;

/// <summary>
/// <c>--bake</c>: bakes every map in data/maps (writing data/maps/NAME.bake, skipping ones already up to date).
/// <c>--bake-generated SIZE [--seed N]</c>: builds a made-up square map SIZE metres across and times its bake
/// (nothing is saved). See docs/systems/map-bake.md.
/// </summary>
static class BakeTool
{
    public static void BakeAll(FolderDataSource source)
    {
        var rules = GameData.Load(source).Rules.Terrain;
        foreach (var file in Directory.GetFiles(Path.Combine(source.Root, "maps"), "*.json").OrderBy(f => f))
        {
            var def = GameData.Parse<MapDef>(File.ReadAllText(file));
            var sw = Stopwatch.StartNew();
            var bake = BakeCache.LoadOrBuild(def, BakeCache.BakePathFor(file), out bool rebuilt, rules);
            Console.WriteLine($"{Path.GetFileName(file),-24} {(rebuilt ? "baked " : "up to date")} {sw.ElapsedMilliseconds,6} ms  " +
                              $"{bake.Width}x{bake.Height} sectors, {bake.Nodes.Length} pockets, {bake.Edges.Length / 2} crossings");
        }
    }

    public static void BakeGenerated(float size, ulong seed)
    {
        var sw = Stopwatch.StartNew();
        var def = TestMapGenerator.Generate(size, seed);
        Console.WriteLine($"Generated {def.Name}: {def.Hills.Count} hills, {def.Ridges.Count} ridges, {def.Areas.Count} areas, " +
                          $"{def.Walls.Count} walls/hedges in {sw.ElapsedMilliseconds} ms");
        long before = GC.GetTotalMemory(true);
        var bake = MapBake.Build(def);
        long after = GC.GetTotalMemory(true);
        using var ms = new MemoryStream();
        bake.Save(ms);
        int islands = bake.Island.Length == 0 ? 0 : bake.Island.Max() + 1;
        Console.WriteLine($"Baked in {bake.BuildTime.TotalSeconds:0.00} s: {bake.Width}x{bake.Height} sectors of {bake.SectorSize} m, " +
                          $"{bake.Nodes.Length} pockets, {bake.Edges.Length / 2} crossings, {islands} islands");
        Console.WriteLine($"Bake in memory about {(after - before) / 1e6:0} MB; saved file {ms.Length / 1e6:0.0} MB");

        // Squad routes between random spots: the cost of one squad leader planning across the map.
        var router = new SquadRouter(bake);
        var rng = new GroundWar.Sim.Core.Rng(seed + 1000);
        router.FindRoute(new System.Numerics.Vector2(10, 10), new System.Numerics.Vector2(size - 10, size - 10)); // warm up
        int found = 0, none = 0; long expansions = 0; double worst = 0;
        var all = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++)
        {
            var one = Stopwatch.StartNew();
            var r = router.FindRoute(new System.Numerics.Vector2(rng.Range(0, size), rng.Range(0, size)),
                                     new System.Numerics.Vector2(rng.Range(0, size), rng.Range(0, size)));
            worst = Math.Max(worst, one.Elapsed.TotalMilliseconds);
            if (r == null) { none++; continue; }
            found++; expansions += r.Expansions;
        }
        Console.WriteLine($"Squad routes: 200 random, {found} found, {none} with no route; average {all.Elapsed.TotalMilliseconds / 200:0.0} ms " +
                          $"(worst {worst:0} ms), {expansions / Math.Max(1, found)} pockets searched each");

        // Commander routes: the same kind of trip, planned on areas and roads.
        var cg = bake.Commander;
        Console.WriteLine($"Commander graph: {cg.Width}x{cg.Height} regions of {cg.RegionSize} m, {cg.AreaCount} areas, " +
                          $"{cg.RoadNodeCount} road points, {cg.Edges.Length} links");
        rng = new GroundWar.Sim.Core.Rng(seed + 2000);
        int cFound = 0, onRoad = 0; long cExp = 0; double cWorst = 0;
        var call = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++)
        {
            var one = Stopwatch.StartNew();
            var r = bake.FindCommanderRoute(new System.Numerics.Vector2(rng.Range(0, size), rng.Range(0, size)),
                                            new System.Numerics.Vector2(rng.Range(0, size), rng.Range(0, size)));
            cWorst = Math.Max(cWorst, one.Elapsed.TotalMilliseconds);
            if (r == null) continue;
            cFound++; cExp += r.Expansions;
            if (r.Waypoints.Any(w => w.OnRoad)) onRoad++;
        }
        Console.WriteLine($"Commander routes: 200 random, {cFound} found ({onRoad} use a road); average " +
                          $"{call.Elapsed.TotalMilliseconds / 200:0.00} ms (worst {cWorst:0.0} ms), {cExp / Math.Max(1, cFound)} nodes searched each");
    }
}
