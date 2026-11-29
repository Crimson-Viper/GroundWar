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
        GC.KeepAlive(bake);
    }
}
