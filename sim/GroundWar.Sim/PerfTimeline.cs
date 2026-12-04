using System.Diagnostics;
using System.Text;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// --perf N (docs/systems/performance.md): runs one battle and every N battle-seconds prints how fast it ran over that
/// stretch (battle-seconds per real second), how many men were fighting, the squads' activity levels, and where the
/// tick time went (the <see cref="Profile"/> laps). It only measures: the battle plays exactly as without it.
/// </summary>
public static class PerfTimeline
{
    /// <summary>A hash of every man's position, status, nerve and ammunition and of the log so far: two runs of the
    /// same battle that print the same fingerprints played out the same (used to check a speed-up changed nothing).</summary>
    public static ulong Fingerprint(Battle b)
    {
        ulong h = 1469598103934665603UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        foreach (var s in b.Soldiers)
        {
            Mix(BitConverter.SingleToUInt32Bits(s.Position.X));
            Mix(BitConverter.SingleToUInt32Bits(s.Position.Y));
            Mix((ulong)s.Status);
            Mix(BitConverter.SingleToUInt32Bits(s.Nerve));
            Mix((ulong)s.Magazine);
        }
        Mix((ulong)b.Log.Added);
        foreach (var e in b.Log.Entries) foreach (char c in e.Text) Mix(c);
        return h;
    }

    public static BattleResult? Run(Battle b, float every, float until, TextWriter output)
    {
        Profile.Enabled = true;
        long[] lastNav = new long[6];
        var sw = Stopwatch.StartNew();
        double lastWall = 0;
        float next = every;
        var lastLaps = new Dictionary<string, double>();
        var lastAct = new long[3];
        double totalWall = 0;
        output.WriteLine("  time   x-real   fit B/R    contact/alert/quiet%   ms per battle-second by part");
        while (b.Result == null && (until <= 0 || b.Time < until))
        {
            b.Step();
            if (b.Time + 1e-3f < next) continue;
            double wall = sw.Elapsed.TotalSeconds;
            double span = wall - lastWall;
            lastWall = wall;
            totalWall = wall;
            var sb = new StringBuilder();
            sb.Append($"{(int)(b.Time / 3600)}:{(int)(b.Time % 3600 / 60):00}:{(int)(b.Time % 60):00} ");
            sb.Append($"{every / Math.Max(span, 1e-6),7:0}x ");
            int fb = b.Soldiers.Count(s => s.Side == Side.Blue && s.IsEffective);
            int fr = b.Soldiers.Count(s => s.Side == Side.Red && s.IsEffective);
            sb.Append($"{fb,5}/{fr,-5} ");
            long a0 = b.ActivityTicks[0] - lastAct[0], a1 = b.ActivityTicks[1] - lastAct[1], a2 = b.ActivityTicks[2] - lastAct[2];
            for (int i = 0; i < 3; i++) lastAct[i] = b.ActivityTicks[i];
            double all = Math.Max(1, a0 + a1 + a2);
            sb.Append($"   {100 * a0 / all,3:0}/{100 * a1 / all,3:0}/{100 * a2 / all,3:0}          ");
            foreach (var (name, ms) in Profile.Milliseconds.OrderByDescending(kv => kv.Value - lastLaps.GetValueOrDefault(kv.Key)))
            {
                double d = ms - lastLaps.GetValueOrDefault(name);
                if (d / every >= 0.5) sb.Append($" {name} {d / every:0}");
            }
            foreach (var kv in Profile.Milliseconds) lastLaps[kv.Key] = kv.Value;
            long[] nav = { b.Map.Nav.Searches, b.Map.Nav.SearchesRemembered, b.Map.Nav.Expansions,
                           b.Map.TankNav.Searches, b.Map.TankNav.SearchesRemembered, b.Map.TankNav.Expansions };
            sb.Append($" | paths: men {nav[0] - lastNav[0]} ({nav[1] - lastNav[1]} remembered, {(nav[2] - lastNav[2]) / 1000}k squares)" +
                      $" tanks {nav[3] - lastNav[3]} ({nav[4] - lastNav[4]} remembered, {(nav[5] - lastNav[5]) / 1000}k squares)");
            lastNav = nav;
            int runners = 0, lateRunners = 0;
            foreach (var m in b.Messages)
                if (m.Method == Comms.MessageMethod.Runner && m.Status == Comms.MessageStatus.InTransit)
                { runners++; if (b.Time - m.SentTime > 1800f) lateRunners++; }
            sb.Append($" | runners out {runners} ({lateRunners} over 30 min)");
            sb.Append($"  state {Fingerprint(b):x16}");
            output.WriteLine(sb.ToString());
            next += every;
        }
        totalWall = sw.Elapsed.TotalSeconds;
        output.WriteLine();
        output.WriteLine($"Ran {b.Time / 60f:0} battle-minutes in {totalWall:0.0} s ({b.Time / totalWall:0}x real time).");
        output.WriteLine($"Final state {Fingerprint(b):x16} at tick {b.Tick}");
        output.WriteLine("Whole run, ms per battle-second:");
        foreach (var (name, ms) in Profile.Milliseconds.OrderByDescending(kv => kv.Value))
            output.WriteLine($"  {name,-16} {ms / b.Time,8:0.0}");
        return b.Result;
    }
}
