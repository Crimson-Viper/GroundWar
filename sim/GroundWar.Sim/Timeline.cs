using System.Text;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// A timeline of a long battle (docs/systems/long-hold.md): every so often, one block of lines saying how each
/// squad's position, supply and works stand, what the carrying parties and tanks are doing, and the key log lines
/// since the last block. It only reads the battle. The runner prints it with --timeline; tests read the numbers.
/// </summary>
public static class Timeline
{
    /// <summary>The state of one squad at one moment.</summary>
    public readonly record struct SquadState(string Name, Side Side, int Fit, int Strength, int InDeepHoles,
        int InHoles, float Stores, float Rations, float Ammo, bool Supplied, bool HeadingHome, float Wire, int WireGaps,
        int Trenches, bool OnTrain = false);

    public static List<SquadState> Squads(Battle b)
    {
        var list = new List<SquadState>();
        foreach (var g in b.Groups)
        {
            if (!g.HasCohesion) continue;
            int fit = 0, deep = 0, holes = 0;
            foreach (var m in g.Members)
            {
                if (!m.IsEffective) continue;
                fit++;
                if (m.InCover && m.Cover!.Hole is { CavedIn: false } h)
                {
                    holes++;
                    if (h.Depth >= 1f) deep++;
                }
            }
            list.Add(new SquadState(g.Name, g.Side, fit, g.StartStrength, deep, holes, g.Stores, g.Rations,
                Battle.SquadAmmo(g), g.Supplied, g.HeadingHome, g.Wire?.Integrity ?? 0f, g.Wire?.Gaps.Count ?? 0,
                g.TrenchesDug, g.OnTrain));
        }
        return list;
    }

    /// <summary>Holes on the map: (all not caved in, deep, being trench cells).</summary>
    public static (int Holes, int Deep, int TrenchCells) Holes(Battle b)
    {
        int all = 0, deep = 0, cells = 0;
        foreach (var h in b.Map.Foxholes)
        {
            if (h.CavedIn) continue;
            if (h.Trench != null) { cells++; continue; }
            all++;
            if (h.Depth >= 1f) deep++;
        }
        return (all, deep, cells);
    }

    /// <summary>Words that mark the log lines worth showing in a timeline: supply, works, heading home, tanks filling up.</summary>
    public static readonly string[] KeyWords =
    {
        "cut off", "supply again", "making our way back", "carrying party", "handed over", "turned back", "wiped out",
        "wire", "trench", "filling up", "fill up", "filled up", "out of fuel", "refuelled by", "fuel cans", "depot", "dump", "Battle over",
        "taken", "attack", "Attack",
    };

    public static bool IsKey(LogEntry e)
    {
        if (e.Kind == LogKind.Thought || e.Text.Contains("->") || e.Text.Contains("route planned")) return false;
        foreach (var w in KeyWords) if (e.Text.Contains(w, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>One block of the timeline: the clock, holes and works, each squad, parties, tanks.</summary>
    public static string Block(Battle b)
    {
        var sb = new StringBuilder();
        int min = (int)(b.Time / 60f);
        var (holes, deep, cells) = Holes(b);
        int wireUp = b.Map.Wire.Count(w => w.Integrity > 0.01f);
        sb.Append($"--- {min / 60}:{min % 60:00}  holes {holes} ({deep} deep), trench cells {cells}, wire belts {wireUp}");
        sb.Append($", shots so far {b.Soldiers.Sum(s => s.ShotsFired)}, men hit {b.Soldiers.Count(s => s.Status is SoldierStatus.Dead or SoldierStatus.Wounded)}\n");
        foreach (var q in Squads(b))
        {
            string state = q.OnTrain ? "on the train" : q.Fit == 0 ? "gone" : q.HeadingHome ? "HEADING HOME" : q.Supplied ? "supplied" : "CUT OFF";
            string wire = q.Wire > 0f ? $" wire {100 * q.Wire:0}%{(q.WireGaps > 0 ? $" ({q.WireGaps} gaps)" : "")}" : "";
            string trench = q.Trenches > 0 ? $" trenches {q.Trenches}" : "";
            sb.Append($"    {q.Side,-4} {q.Name,-16} {q.Fit,2}/{q.Strength,-2} holes {q.InHoles,2} ({q.InDeepHoles,2} deep)  stores {100 * q.Stores,3:0}%  rations {100 * q.Rations,3:0}%  ammo {100 * q.Ammo,3:0}%  {state}{wire}{trench}\n");
        }
        foreach (var p in b.Parties)
            if (p.State != PartyState.AtDepot || p.Trips > 0)
                sb.Append($"    {p.Group.Side,-4} party {p.Id}: {p.Doing} ({p.Group.CountEffective} men, trips {p.Trips})\n");
        foreach (var t in b.Soldiers)
        {
            if (!t.IsTank) continue;
            string fuel = float.IsPositiveInfinity(t.Fuel) ? "no fuel use" : $"fuel {t.Fuel / 1000f:0.0} km";
            string state = t.Status == SoldierStatus.Dead ? "knocked out" : t.Resupplying ? "going back to fill up" : t.Immobilised ? "stuck" : "";
            sb.Append($"    {t.Side,-4} tank {t.Id} ({t.Group.Name}): {fuel}, {t.MainGunAmmo} rounds {state}\n");
        }
        return sb.ToString();
    }

    /// <summary>What happened over a whole long battle, counted from the battle and its log: the things the long-hold
    /// drill is there to show (docs/systems/long-hold.md).</summary>
    public readonly record struct Summary(int WireBelts, int TrenchMetres, int HolesCavedIn, int SquadsCutOff,
        int SquadsHeadedHome, int SquadsBroke, int HandOvers, int PartiesTurnedBack, int PartiesWipedOut, int WireGaps,
        int SquadsThroughWire, int TankFillUps, int TanksOutOfFuel, int TanksRecovered, int MenHit)
    {
        public override string ToString() =>
            $"wire belts {WireBelts}, trench {TrenchMetres} m, holes caved in {HolesCavedIn}, squads cut off {SquadsCutOff}, headed home {SquadsHeadedHome}, " +
            $"broke {SquadsBroke}, hand-overs {HandOvers}, parties turned back {PartiesTurnedBack}, wiped out {PartiesWipedOut}, " +
            $"wire gaps {WireGaps}, squads through wire {SquadsThroughWire}, tank fill-ups {TankFillUps}, out of fuel {TanksOutOfFuel}, recovered {TanksRecovered}, men hit {MenHit}";
    }

    public static Summary Summarise(Battle b)
    {
        int Count(string text) => b.Log.Entries.Count(e => e.Kind != LogKind.Thought && e.Text.Contains(text, StringComparison.Ordinal));
        int Squads(string text) => b.Log.Entries.Where(e => e.Kind != LogKind.Thought && e.Text.Contains(text, StringComparison.Ordinal))
            .Select(e => e.Text[..e.Text.IndexOf(text, StringComparison.Ordinal)]).Distinct().Count();
        return new Summary(
            WireBelts: Count("has finished its wire"),
            TrenchMetres: (int)MathF.Round(b.Map.Foxholes.Count(h => h.Trench != null) * b.Rules.Works.TrenchCell),
            HolesCavedIn: b.Map.Foxholes.Count(h => h.CavedIn && h.Trench == null),
            SquadsCutOff: Squads(" is cut off from supply"),
            SquadsHeadedHome: Squads(" has been cut off for "),
            SquadsBroke: Squads(" is breaking!"),
            HandOvers: Count(" hands over "),
            PartiesTurnedBack: Count(" turns back"),
            PartiesWipedOut: Count(" wiped out"),
            WireGaps: b.Map.Wire.Sum(w => w.Gaps.Count),
            SquadsThroughWire: Squads(" has cut a way through the enemy's wire"),
            TankFillUps: Count("filled up and rearmed"),
            TanksOutOfFuel: Count("out of fuel: immobilised"),
            TanksRecovered: b.Soldiers.Where(s => s.IsTank).Sum(s => s.Recovered),
            MenHit: b.Soldiers.Count(s => s.Status is SoldierStatus.Dead or SoldierStatus.Wounded));
    }

    /// <summary>Runs the battle to its end, writing a block every <paramref name="every"/> seconds of battle time and
    /// the key log lines in between.</summary>
    public static BattleResult Run(Battle b, float every, TextWriter output)
    {
        int logRead = 0;
        float next = 0f;
        while (b.Result == null)
        {
            b.Step();
            var entries = b.Log.Entries;
            for (; logRead < entries.Count; logRead++)
                if (IsKey(entries[logRead]))
                {
                    var e = entries[logRead];
                    int m = (int)(e.Time / 60f);
                    output.WriteLine($"  [{m / 60}:{m % 60:00}:{(int)e.Time % 60:00}] {e.Text}");
                }
            if (b.Time >= next && b.Result == null) { output.Write(Block(b)); next += every; }
        }
        output.Write(Block(b));
        output.WriteLine($"Result: {b.Result.Winner?.ToString() ?? "draw"} ({b.Result.Reason}) at {b.Time / 60f:0} min");
        return b.Result;
    }
}
