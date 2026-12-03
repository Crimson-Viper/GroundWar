using System.Diagnostics;
using GroundWar.Sim;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;

// Usage:
//   dotnet run --project sim/GroundWar.Runner -- [--scenario scenarios/firefight.json] [--battles 20] [--seed 1] [--log]
//   --log prints every decision for the first battle.
//   --report prints the after-action report of the first battle.
//   --map maps/x.json plays the scenario on another map (e.g. to check a result isn't down to the ground).
//   --realism adds the realism report for the scenario: how the battles were fought, against the targets in
//     data/realism.json (docs/systems/realism-report.md).
//   --realism-suite plays every scenario listed in data/realism.json and prints one table of all of them.
//   --bake bakes every map in data/maps; --bake-generated 20000 times the bake of a made-up 20 km map
//     (docs/systems/map-bake.md).
//   --timeline 600 prints the first battle as a timeline: every 600 battle-seconds, each squad's holes, supply and
//     works, the carrying parties and the tanks, with the key log lines in between; and for every battle one line
//     counting what the long-hold drill looks for (docs/systems/long-hold.md).
//   --bench-paths [2000,5000,10000,20000] runs the huge-map path benchmark at those map sizes.
//   --write-map 20000 out.json [--seed N] writes a made-up battle map that size, with towns, roads and each side's
//     main base (rail hub), as a map file (docs/systems/rail-hubs-and-towns.md). tools/render_map.py draws it.

string scenario = "scenarios/firefight.json";
int battles = 20;
bool report = false;
ulong seed = 1;
bool log = false;
string? mapOverride = null;
bool realism = false, suite = false, battlesGiven = false, bakeAll = false;
float bakeGenerated = 0f;
string? benchPaths = null;
float writeMapSize = 0f;
string writeMapPath = "";
float timeline = 0f;
float watch = 0f;
float perf = 0f, perfUntil = 0f;
List<float>? snapshots = null;
string snapshotPrefix = "units";
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--scenario": scenario = args[++i]; break;
        case "--battles": battles = int.Parse(args[++i]); battlesGiven = true; break;
        case "--realism": realism = true; break;
        case "--realism-suite": suite = true; break;
        case "--seed": seed = ulong.Parse(args[++i]); break;
        case "--log": log = true; break;
        case "--map": mapOverride = args[++i]; break;
        case "--report": report = true; break;
        case "--snapshots": snapshots = args[++i].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToList(); snapshotPrefix = args[++i]; break;
        case "--watch": watch = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--timeline": timeline = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--perf": perf = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--until": perfUntil = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
        case "--profile": GroundWar.Sim.Core.Profile.Enabled = true; break;
        case "--bake": bakeAll = true; break;
        case "--bench-paths": benchPaths = i + 1 < args.Length && !args[i + 1].StartsWith("--") ? args[++i] : "2000,5000,10000,20000"; break;
        case "--write-map": writeMapSize = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); writeMapPath = args[++i]; break;
        case "--bake-generated": bakeGenerated = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture); break;
    }
}

var source = FolderDataSource.FindFrom(AppContext.BaseDirectory);
var sourceCwd = Directory.Exists(Path.Combine(Directory.GetCurrentDirectory(), "data"))
    ? new FolderDataSource(Path.Combine(Directory.GetCurrentDirectory(), "data")) : source;

if (bakeAll) { BakeTool.BakeAll(sourceCwd); return; }
if (benchPaths != null) { PathBench.Run(benchPaths, seed); return; }
if (writeMapSize > 0f)
{
    var generated = GroundWar.Sim.Map.Bake.TestMapGenerator.Generate(writeMapSize, seed, withBases: true);
    generated.Name = $"rail_country_{(int)writeMapSize}m_{seed}";
    File.WriteAllText(writeMapPath, System.Text.Json.JsonSerializer.Serialize(generated,
        new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase }));
    Console.WriteLine($"Wrote {writeMapPath}: {generated.Towns.Count} towns, {generated.Roads.Count} roads and tracks, " +
                      $"{generated.Bases.Count} main bases, {generated.Railways.Count} railways, {generated.Walls.Count} walls/hedges");
    return;
}
if (bakeGenerated > 0f) { BakeTool.BakeGenerated(bakeGenerated, seed); return; }

if (suite)
{
    RealismSuite.Run(sourceCwd, battlesGiven ? battles : 30, seed);
    return;
}
if (perf > 0f)
{
    var pb = Battle.Load(sourceCwd, scenario, seed, mapOverride);
    pb.PlayerHandOver(true);
    Console.WriteLine($"Scenario: {scenario}   seed {seed}   speed report every {perf:0} battle-seconds");
    var pr = PerfTimeline.Run(pb, perf, perfUntil, Console.Out);
    Console.WriteLine(pr == null ? "Stopped before the end." : $"Result: {pr.Winner?.ToString() ?? "draw"} at {pr.Time:0} s");
    return;
}
var realismTotals = new RealismTotals();

Console.WriteLine($"Scenario: {scenario}{(mapOverride != null ? $" on {mapOverride}" : "")}   battles: {battles}   first seed: {seed}");
Console.WriteLine();
Console.WriteLine(" seed  winner  time   blue lost  red lost  blue broke  red broke  shots   hits  in-cover%");

int blueWins = 0, redWins = 0, draws = 0;
int tanks = 0, tanksKnockedOut = 0, tanksImmobilised = 0, crewBackOffs = 0, hullDownHits = 0, infantryWaits = 0;
float totalTime = 0;
var sw = Stopwatch.StartNew();
long ticks = 0;
var activityTicks = new long[3];
for (int b = 0; b < battles; b++)
{
    var battle = Battle.Load(sourceCwd, scenario, seed + (ulong)b, mapOverride);
    // No player here: the player's battalion (if the scenario has one) is run by his staff, like the enemy's.
    battle.PlayerHandOver(true);
    if (realism) realismTotals.Add(RealismProbe.Run(battle));
    var result = watch > 0f && b == 0 ? BattalionWatch.Run(battle, watch, Console.Out, snapshots, snapshotPrefix)
        : timeline > 0f && b == 0 ? Timeline.Run(battle, timeline, Console.Out) : battle.RunToEnd();
    ticks += battle.Tick;
    if (timeline > 0f) Console.WriteLine($"  seed {seed + (ulong)b}: {Timeline.Summarise(battle)}");
    for (int i = 0; i < 3; i++) activityTicks[i] += battle.ActivityTicks[i];
    totalTime += result.Time;
    if (result.Winner == Side.Blue) blueWins++;
    else if (result.Winner == Side.Red) redWins++;
    else draws++;

    foreach (var t in battle.Soldiers.Where(s => s.IsTank))
    {
        tanks++;
        if (t.Status == SoldierStatus.Dead) tanksKnockedOut++;
        else if (t.Immobilised) tanksImmobilised++;
    }
    crewBackOffs += battle.Log.Entries.Count(e => e.Text.Contains("crew backing out of sight"));
    hullDownHits += battle.Log.Entries.Count(e => e.Text.Contains("hull-down)"));
    infantryWaits += battle.Log.Entries.Count(e => e.Text.Contains("waiting for them to come up"));

    string Lost(Side side) => $"{battle.Soldiers.Count(s => s.Side == side && (s.Status == SoldierStatus.Dead || s.Status == SoldierStatus.Wounded))}/{battle.Soldiers.Count(s => s.Side == side)}";
    int Broke(Side side) => battle.Soldiers.Count(s => s.Side == side && (s.Status == SoldierStatus.Routed || (s.IsActive && s.MoraleState == MoraleState.Broken)));
    int shots = battle.Soldiers.Sum(s => s.ShotsFired);
    int hits = battle.Soldiers.Sum(s => s.Hits);
    float underFire = battle.Soldiers.Sum(s => s.TimeUnderFire);
    float inCover = battle.Soldiers.Sum(s => s.TimeInCover);
    float total = battle.Soldiers.Count * result.Time;
    Console.WriteLine($"{seed + (ulong)b,5}  {(result.Winner?.ToString() ?? "draw"),-6} {result.Time,5:0}s  {Lost(Side.Blue),9}  {Lost(Side.Red),8}  {Broke(Side.Blue),10}  {Broke(Side.Red),9}  {shots,5}  {hits,5}  {100f * inCover / MathF.Max(total, 1f),8:0}");

    if (report && b == 0)
    {
        Console.WriteLine();
        Console.WriteLine(AfterActionReport.Build(battle).ToText());
        Console.WriteLine();
    }
    if (log && b == 0)
    {
        Console.WriteLine();
        foreach (var e in battle.Log.Entries) Console.WriteLine($"  [{e.Time,6:0.0}] {e.Text}");
        Console.WriteLine();
    }
}
sw.Stop();
Console.WriteLine();
Console.WriteLine($"Blue wins {blueWins}, Red wins {redWins}, draws {draws}.  Average length {totalTime / battles:0} s.");
if (tanks > 0)
    Console.WriteLine($"Tanks: {tanks} fought, {tanksKnockedOut} knocked out, {tanksImmobilised} more immobilised (stuck but still fighting). Crews backed out of sight {crewBackOffs} times; {hullDownHits} hits landed on hull-down tanks; tanks waited for their infantry {infantryWaits} times.");
Console.WriteLine($"Simulated {ticks * Battle.Dt / 60f:0} battle-minutes in {sw.Elapsed.TotalSeconds:0.0} s ({ticks * Battle.Dt / sw.Elapsed.TotalSeconds:0}x real time).");
if (realism)
{
    Console.WriteLine();
    Console.Write(realismTotals.ToText(RealismTargets.Load(sourceCwd)));
}
if (GroundWar.Sim.Core.Profile.Enabled)
{
    Console.WriteLine();
    Console.WriteLine("Time per part of the tick (ms per simulated second):");
    double secs = ticks * Battle.Dt;
    foreach (var (name, ms) in GroundWar.Sim.Core.Profile.Milliseconds.OrderByDescending(kv => kv.Value))
        Console.WriteLine($"  {name,-10} {ms / secs,8:0.0}");
    double all = Math.Max(1, activityTicks.Sum());
    Console.WriteLine($"Squad time by activity level: Contact {100 * activityTicks[0] / all:0}%, Alert {100 * activityTicks[1] / all:0}%, Quiet {100 * activityTicks[2] / all:0}%");
}

/// <summary>--realism-suite: every scenario in data/realism.json side by side, one row per measure.</summary>
static class RealismSuite
{
    public static void Run(IDataSource source, int battles, ulong seed)
    {
        var targets = RealismTargets.Load(source);
        var all = new List<(string Name, RealismTotals Totals)>();
        foreach (string scenario in targets.Suite)
        {
            var totals = new RealismTotals();
            int blue = 0, red = 0, draws = 0;
            for (int b = 0; b < battles; b++)
            {
                var battle = Battle.Load(source, scenario, seed + (ulong)b);
                battle.PlayerHandOver(true);
                totals.Add(RealismProbe.Run(battle));
                if (battle.Result!.Winner == Side.Blue) blue++;
                else if (battle.Result.Winner == Side.Red) red++;
                else draws++;
            }
            string name = Path.GetFileNameWithoutExtension(scenario);
            all.Add((name, totals));
            Console.Error.WriteLine($"  {name}: Blue {blue}, Red {red}, draws {draws}");
        }

        Console.WriteLine($"Realism suite: {battles} battles of each scenario, first seed {seed}. A * marks a value outside the target.");
        Console.WriteLine();
        Console.Write($"{"measure",-52} {"target",-11}");
        foreach (var (name, _) in all) Console.Write($" {Short(name),14}");
        Console.WriteLine();
        var rows = all.Select(a => a.Totals.Lines(targets)).ToList();
        for (int r = 0; r < rows[0].Count; r++)
        {
            Console.Write($"{rows[0][r].Label,-52} {rows[0][r].TargetText,-11}");
            foreach (var lines in rows) Console.Write($" {lines[r].ValueText + (lines[r].Ok == false ? "*" : " "),14}");
            Console.WriteLine();
        }
        Console.Write($"{"In range",-52} {"",-11}");
        int okAll = 0, ofAll = 0;
        foreach (var (_, totals) in all)
        {
            var (ok, of) = totals.Score(targets);
            okAll += ok; ofAll += of;
            Console.Write($" {$"{ok} of {of} ",14}");
        }
        Console.WriteLine();
        Console.WriteLine();
        Console.WriteLine($"Overall: {okAll} of {ofAll} measures inside their target.");
        Console.WriteLine();
        Console.WriteLine("How the battles ended:");
        foreach (var (name, totals) in all)
            Console.WriteLine($"  {Short(name),-14} {string.Join(", ", totals.Endings.OrderByDescending(e => e.Value).Select(e => $"{e.Key} {e.Value}"))}");
    }

    private static string Short(string name) => name.Length <= 14 ? name : name[..14];
}
