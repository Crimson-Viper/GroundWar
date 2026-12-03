using System.Numerics;
using System.Text;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// A battalion-sized timeline (docs/systems/rail-battalion.md): the long-hold Timeline prints every squad, which is
/// unreadable at 190 squads, so this prints one short block per interval for a whole battalion battle: men fit per
/// side, tanks and trucks, who stands in each town, where each side's furthest men are (the front, in 1 km bands
/// north to south), supply, groups that look stuck, and the battalion commanders' and trains' log lines. It only
/// reads the battle. The runner prints it with --watch N; tests read <see cref="Snapshot"/>.
/// </summary>
public static class BattalionWatch
{
    /// <summary>How far a group with somewhere to go must have moved over <see cref="StuckAfter"/> seconds not to
    /// count as stuck.</summary>
    public const float StuckDistance = 25f;
    public const float StuckAfter = 1200f;

    public sealed class State
    {
        /// <summary>Where each group was, and when, at the last check it had moved since.</summary>
        public Dictionary<Group, (Vector2 At, float Since)> Moved { get; } = new();
        /// <summary>How many log entries have been read, counted like <see cref="BattleLog.Added"/> (the log drops
        /// its oldest entries once full, so an index into it would skip lines).</summary>
        public long LogRead { get; set; }
    }

    public readonly record struct SideSnapshot(int Fit, int Strength, int Tanks, int TanksAlive, int TanksStuck,
        int TanksOutOfFuel, int Trucks, int TrucksWrecked, int TruckTrips, int Squads, int SquadsSupplied,
        bool HubLost, float FurthestX, int Surrendered = 0, int Fled = 0);

    public readonly record struct Snapshot(SideSnapshot Blue, SideSnapshot Red, Dictionary<string, string> Towns,
        List<string> Stuck);

    private static bool Fighting(Soldier s) => s.IsEffective && !s.IsTruck && !s.Group.IsCarriers;

    /// <summary>Groups with somewhere to go (an order to advance or attack, not there yet) that haven't moved
    /// <see cref="StuckDistance"/> in <see cref="StuckAfter"/> seconds, while not in a fight.</summary>
    public static List<string> Stuck(Battle b, State st)
    {
        var list = new List<string>();
        foreach (var g in b.Groups)
        {
            if (g.OnTrain || g.CountEffective == 0 || g.IsCarriers) continue;
            var at = g.IsVehicles ? (g.Members.FirstOrDefault(m => m.IsEffective)?.Position ?? g.Center) : g.Centroid;
            if (!st.Moved.TryGetValue(g, out var was) || Vector2.Distance(was.At, at) > StuckDistance)
            {
                st.Moved[g] = (at, b.Time);
                continue;
            }
            bool going = g.Order is GroupOrder.Advance or GroupOrder.Attack
                && Vector2.Distance(at, g.Objective) > g.ObjectiveRadius + 30f;
            bool fighting = b.Time - g.LastUnderFireTime < 300f || g.Activity == Activity.Contact;
            bool immobile = g.IsVehicles && g.Members.All(m => !m.IsEffective || m.Immobilised);
            if (going && !fighting && !immobile && b.Time - was.Since >= StuckAfter)
                list.Add($"{g.Name} ({g.Order} {g.Objective.X:0},{g.Objective.Y:0}, at {at.X:0},{at.Y:0} for {(b.Time - was.Since) / 60f:0} min)");
        }
        return list;
    }

    public static Snapshot Take(Battle b, State st)
    {
        SideSnapshot Of(Side side)
        {
            var men = b.Soldiers.Where(s => s.Side == side && !s.IsTruck && !(s.Status == SoldierStatus.OnTrain)).ToList();
            var tanks = b.Soldiers.Where(s => s.Side == side && s.IsTank).ToList();
            var trucks = b.Trucks.Where(t => t.Group.Side == side).ToList();
            var squads = b.Groups.Where(g => g.Side == side && g.HasCohesion && !g.OnTrain && g.CountEffective > 0).ToList();
            var fit = men.Where(Fighting).ToList();
            float furthest = fit.Count == 0 ? float.NaN : side == Side.Blue ? fit.Max(s => s.Position.X) : fit.Min(s => s.Position.X);
            return new SideSnapshot(fit.Count, men.Count, tanks.Count, tanks.Count(t => t.Status == SoldierStatus.Active),
                tanks.Count(t => t.Status == SoldierStatus.Active && t.Immobilised),
                tanks.Count(t => t.Status == SoldierStatus.Active && t.Fuel <= 0f),
                trucks.Count, trucks.Count(t => t.State == TruckState.Wrecked), trucks.Sum(t => t.Trips),
                squads.Count, squads.Count(g => g.Supplied), b.Hub(side)?.Lost ?? false, furthest,
                men.Count(s => s.Status == SoldierStatus.Surrendered), men.Count(s => s.Status == SoldierStatus.Routed));
        }
        var towns = new Dictionary<string, string>();
        foreach (var t in b.Towns)
        {
            int blue = b.Hash.Near(Side.Blue, t.Position, t.Radius).Count(s => Fighting(s) && Vector2.Distance(s.Position, t.Position) <= t.Radius);
            int red = b.Hash.Near(Side.Red, t.Position, t.Radius).Count(s => Fighting(s) && Vector2.Distance(s.Position, t.Position) <= t.Radius);
            towns[t.Name] = blue > 0 && red > 0 ? $"contested {blue}:{red}" : blue > 0 ? $"Blue {blue}" : red > 0 ? $"Red {red}" : "empty";
        }
        return new Snapshot(Of(Side.Blue), Of(Side.Red), towns, Stuck(b, st));
    }

    /// <summary>Where the front is: for each 1 km band north to south, the furthest east of Blue's fighting men
    /// and the furthest west of Red's (the gap between them is no man's land; a negative gap means they are mixed).</summary>
    public static string Front(Battle b, float band = 1000f)
    {
        var sb = new StringBuilder();
        int n = (int)MathF.Ceiling(b.Map.Height / band);
        for (int i = 0; i < n; i++)
        {
            float y0 = i * band, y1 = y0 + band;
            float blue = float.NegativeInfinity, red = float.PositiveInfinity;
            string bn = "", rn = "";
            foreach (var s in b.Soldiers)
            {
                if (!Fighting(s) || (s.Status == SoldierStatus.OnTrain) || s.Position.Y < y0 || s.Position.Y >= y1) continue;
                if (s.Side == Side.Blue) { if (s.Position.X > blue) { blue = s.Position.X; bn = s.Group.Name; } }
                else if (s.Position.X < red) { red = s.Position.X; rn = s.Group.Name; }
            }
            if (float.IsInfinity(blue) && float.IsInfinity(red)) continue;
            string bt = float.IsInfinity(blue) ? "   -" : $"{blue,4:0}";
            string rt = float.IsInfinity(red) ? "   -" : $"{red,4:0}";
            sb.Append($" [{y0 / 1000f:0}-{y1 / 1000f:0} km: B {bt} R {rt}]");
            if (Environment.GetEnvironmentVariable("GW_FRONT_NAMES") == "1") sb.Append($"({bn}|{rn})");
        }
        return sb.ToString();
    }

    public static string Block(Battle b, State st)
    {
        var snap = Take(b, st);
        var sb = new StringBuilder();
        int min = (int)(b.Time / 60f);
        string Side(string name, SideSnapshot s) =>
            $"{name} {s.Fit}/{s.Strength} fit, tanks {s.TanksAlive}/{s.Tanks}{(s.TanksStuck > 0 ? $" ({s.TanksStuck} stuck)" : "")}{(s.TanksOutOfFuel > 0 ? $" ({s.TanksOutOfFuel} dry)" : "")}" +
            $", trucks {s.Trucks - s.TrucksWrecked}/{s.Trucks} ({s.TruckTrips} trips), squads supplied {s.SquadsSupplied}/{s.Squads}{(s.HubLost ? ", HUB LOST" : "")}" +
            $"{(s.Surrendered > 0 ? $", {s.Surrendered} surrendered" : "")}{(s.Fled > 0 ? $", {s.Fled} fled the field" : "")}";
        sb.Append($"=== {min / 60}:{min % 60:00}  {Side("Blue", snap.Blue)} | {Side("Red", snap.Red)}\n");
        sb.Append($"    towns: {string.Join(", ", snap.Towns.Select(kv => $"{kv.Key} {kv.Value}"))}\n");
        sb.Append($"    front:{Front(b)}\n");
        foreach (var bn in b.Battalions)
            if (bn.Intent != "") sb.Append($"    {bn.Commander}: {bn.Intent}\n");
        if (snap.Stuck.Count > 0) sb.Append($"    STUCK: {string.Join("; ", snap.Stuck)}\n");
        return sb.ToString();
    }

    private static readonly string[] Words =
    {
        "Train in", "can't come in", "has been overrun", "Battle over", "wrecked", "hub", "railhead", "out of fuel", "to hold", "to leave one behind",
        "H-hour", "has joined", "leader takes over",
    };

    /// <summary>Lines worth showing: the battalion commanders' (they start "Maj."), trains, trucks wrecked, the hub.</summary>
    public static bool IsKey(LogEntry e) =>
        e.Kind != LogKind.Thought && (e.Text.StartsWith("Maj.", StringComparison.Ordinal) || Words.Any(w => e.Text.Contains(w, StringComparison.Ordinal)))
        || Extra.Any(w => e.Text.Contains(w, StringComparison.Ordinal));

    /// <summary>More words to follow, for looking into one company or squad: GW_WATCH_WORDS="E Company,Capt. Reed".</summary>
    private static readonly string[] Extra = (Environment.GetEnvironmentVariable("GW_WATCH_WORDS") ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Where every man, tank and truck is now, as JSON, for tools/render_map.py --units (top-down pictures of
    /// the battle without the game).</summary>
    public static void WritePositions(Battle b, string path)
    {
        var sb = new StringBuilder();
        sb.Append($"{{\"time\":{b.Time:0},\"units\":[");
        bool first = true;
        foreach (var s in b.Soldiers)
        {
            if (s.Status is SoldierStatus.OnTrain or SoldierStatus.Mounted or SoldierStatus.Routed) continue;
            string kind = s.IsTank ? "tank" : s.IsTruck ? "truck" : s.Group.IsCarriers ? "carrier" : "man";
            string state = s.Status == SoldierStatus.Active ? (s.IsEffective ? "fit" : "broken") : "down";
            if (!first) sb.Append(',');
            first = false;
            sb.Append(System.FormattableString.Invariant($"[\"{s.Side}\",\"{kind}\",\"{state}\",{s.Position.X:0.0},{s.Position.Y:0.0}]"));
        }
        sb.Append("]}");
        File.WriteAllText(path, sb.ToString());
    }

    public static BattleResult Run(Battle b, float every, TextWriter output, IReadOnlyList<float>? snapshots = null, string snapshotPrefix = "units")
    {
        var st = new State();
        float next = 0f;
        int snap = 0;
        while (b.Result == null)
        {
            b.Step();
            var entries = b.Log.Entries;
            long first = b.Log.Added - entries.Count; // the oldest entry still in the log
            if (st.LogRead < first) st.LogRead = first;
            for (; st.LogRead < b.Log.Added; st.LogRead++)
            {
                var e = entries[(int)(st.LogRead - first)];
                if (!IsKey(e)) continue;
                int m = (int)(e.Time / 60f);
                output.WriteLine($"  [{m / 60}:{m % 60:00}:{(int)e.Time % 60:00}] {e.Text}");
            }
            if (b.Time >= next && b.Result == null) { output.Write(Block(b, st)); output.Flush(); next += every; }
            if (snapshots != null && snap < snapshots.Count && b.Time >= snapshots[snap])
            {
                string path = $"{snapshotPrefix}_{(int)snapshots[snap]}.json";
                WritePositions(b, path);
                output.WriteLine($"  (positions written to {path})");
                snap++;
            }
        }
        output.Write(Block(b, st));
        output.WriteLine($"Result: {b.Result.Winner?.ToString() ?? "draw"} ({b.Result.Reason}) at {b.Time / 60f:0} min");
        return b.Result;
    }
}
