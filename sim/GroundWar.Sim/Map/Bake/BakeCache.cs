using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map.Bake;

/// <summary>
/// Keeps baked maps on disk next to their map files: <c>data/maps/farmhouse.json</c> is baked to
/// <c>data/maps/farmhouse.bake</c>. A bake whose fingerprint no longer matches the map (the map, the terrain rules or
/// the bake settings changed, or the bake code's version went up) is rebuilt and saved again, so a stale bake can
/// never be used. Bake files are not committed (see .gitignore); <c>--bake</c> on the runner makes them all.
/// </summary>
public static class BakeCache
{
    public static string BakePathFor(string mapJsonPath) => Path.ChangeExtension(mapJsonPath, ".bake");

    /// <summary>Loads the saved bake for a map if it is up to date, otherwise builds it and saves it.
    /// <paramref name="rebuilt"/> says which happened.</summary>
    public static MapBake LoadOrBuild(MapDef def, string bakePath, out bool rebuilt, TerrainRules? rules = null,
        BakeSettings? settings = null)
    {
        rules ??= new TerrainRules();
        settings ??= new BakeSettings();
        string hash = MapBake.ComputeHash(def, rules, settings);
        if (File.Exists(bakePath))
        {
            try
            {
                using var f = File.OpenRead(bakePath);
                var loaded = MapBake.Load(f, hash);
                if (loaded != null) { rebuilt = false; return loaded; }
            }
            catch (Exception e) when (e is IOException or InvalidDataException or EndOfStreamException) { /* rebuild */ }
        }
        var bake = MapBake.Build(def, rules, settings);
        string? dir = Path.GetDirectoryName(bakePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = bakePath + ".tmp";
        using (var f = File.Create(tmp)) bake.Save(f);
        File.Move(tmp, bakePath, overwrite: true);
        rebuilt = true;
        return bake;
    }
}
