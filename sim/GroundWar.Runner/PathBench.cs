using System.Diagnostics;
using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Map.Bake;

/// <summary>
/// <c>--bench-paths [2000,5000,10000,20000]</c>: the huge-map benchmark. For each map size it makes a generated map,
/// bakes it, and times squad routes, commander routes and a battalion re-planning at once through the per-tick
/// route budget. Prints one table so growth with map size is plain to see. See docs/systems/map-bake.md (Benchmark).
/// </summary>
static class PathBench
{
    public static void Run(string sizesArg, ulong seed)
    {
        var sizes = sizesArg.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Console.WriteLine($"Huge-map path benchmark, seed {seed}, {Environment.ProcessorCount} cores");
        Console.WriteLine();
        Console.WriteLine("  map   bake s   MB  file MB   pockets   areas | squad ms: avg   p95  worst | cmdr ms: avg  worst | 200 squads at once: ticks  ms/tick");
        foreach (float size in sizes)
        {
            var def = TestMapGenerator.Generate(size, seed);
            long before = GC.GetTotalMemory(true);
            var bake = MapBake.Build(def);
            long mem = GC.GetTotalMemory(true) - before;
            using var ms = new MemoryStream();
            bake.Save(ms);

            var rng = new Rng(seed + 77);
            Vector2 Spot() => new(rng.Range(0, size), rng.Range(0, size));
            var router = new SquadRouter(bake);
            router.FindRoute(Spot(), Spot()); // warm up
            var squadMs = new List<double>();
            for (int i = 0; i < 300; i++)
            {
                var sw = Stopwatch.StartNew();
                router.FindRoute(Spot(), Spot());
                squadMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            squadMs.Sort();
            var cmdMs = new List<double>();
            for (int i = 0; i < 300; i++)
            {
                var sw = Stopwatch.StartNew();
                bake.FindCommanderRoute(Spot(), Spot());
                cmdMs.Add(sw.Elapsed.TotalMilliseconds);
            }
            cmdMs.Sort();

            // A battalion's worth of squads (200, both sides) all asking for routes in the same tick, each a few km
            // (an approach march), served through the budget queue.
            var queue = new RouteQueue(new SquadRouter(bake));
            int served = 0;
            for (int i = 0; i < 200; i++)
            {
                var a = Spot();
                var b = new Vector2(Math.Clamp(a.X + rng.Range(-3000, 3000), 0, size), Math.Clamp(a.Y + rng.Range(-3000, 3000), 0, size));
                queue.Request(a, b, _ => served++);
            }
            int ticks = 0;
            double worstTick = 0;
            while (queue.Waiting > 0)
            {
                var sw = Stopwatch.StartNew();
                queue.Tick();
                worstTick = Math.Max(worstTick, sw.Elapsed.TotalMilliseconds);
                ticks++;
            }

            Console.WriteLine($"{size / 1000,4:0} km {bake.BuildTime.TotalSeconds,7:0.0} {mem / 1e6,5:0} {ms.Length / 1e6,7:0.0} {bake.Nodes.Length,9} {bake.Commander.AreaCount,7} |" +
                              $"        {Avg(squadMs),5:0.0} {Pct(squadMs, 0.95),5:0.0} {squadMs[^1],6:0} |" +
                              $"     {Avg(cmdMs),5:0.00} {cmdMs[^1],6:0.0} |                    {ticks,5} {worstTick,8:0.0}");
            GC.KeepAlive(bake);
        }
        Console.WriteLine();
        Console.WriteLine("ms/tick is the worst tick while the queue drains (budget 4,000 pockets a tick; a tick is 100 ms of battle).");
    }

    private static double Avg(List<double> v) => v.Average();
    private static double Pct(List<double> v, double p) => v[Math.Min(v.Count - 1, (int)(v.Count * p))];
}
