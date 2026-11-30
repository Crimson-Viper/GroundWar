using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>A supply dump: its carrying parties take ammunition, building supplies and rations from it to the squads.</summary>
public sealed class Depot
{
    public int Id { get; init; }
    public Side Side { get; init; }
    public string Name { get; init; } = "Depot";
    public Vector2 Position { get; init; }
    /// <summary>Taken by the enemy: it supplies nobody any more.</summary>
    public bool Lost { get; set; }
    /// <summary>The railhead at a side's main base (docs/systems/rail-hubs-and-towns.md): where supplies come in by
    /// train. Forward depots are fed from it.</summary>
    public bool IsRailHub { get; init; }
}

/// <summary>
/// The first piece of logistics (Core AI spec, "Fortifications need supply" and "Supply caps readiness", Agreed
/// 29 Nov 2026). Each side has depots (by default one at its HQ). Every few seconds each squad is checked: is a depot
/// in reach, and is the line from the depot to the squad clear of enemy fighting men? If so, the depot's carrying
/// parties (real men, Battle.Carriers.cs) bring it ammunition, building supplies and rations when it runs short. If
/// not, it lives on what it has.
/// Keeping dug holes up uses building supplies; a squad with none left can't deepen its holes, and the holes it is in
/// wear back to scrapes. Rations run down all the time, and a company short of them can't reach full readiness.
/// Nothing draws a front line: a line is cut wherever enemy men actually stand across it.
/// See docs/systems/supply.md.
/// </summary>
public sealed partial class Battle
{
    private readonly List<Depot> _depots = new();
    private float _nextSupplyCheck;

    public IReadOnlyList<Depot> Depots => _depots;

    /// <summary>The side has supply at all (a depot listed or an HQ). A side with neither is never short.</summary>
    private readonly bool[] _sideHasSupply = new bool[2];

    private void SetUpSupply()
    {
        foreach (var sd in Scenario.Sides)
        {
            var side = Enum.Parse<Side>(sd.Side, ignoreCase: true);
            foreach (var d in sd.Depots)
                _depots.Add(new Depot { Id = _depots.Count, Side = side, Name = d.Name, Position = new Vector2(d.Position[0], d.Position[1]) });
            // A side with a main base is supplied from its railhead; the HQ dump is only for a side without one.
            if (AddHubDepot(side) == null && sd.Depots.Count == 0 && Hq(side) is { } hq)
                _depots.Add(new Depot { Id = _depots.Count, Side = side, Name = hq.Name + " dump", Position = hq.Position });
        }
        foreach (var d in _depots) _sideHasSupply[(int)d.Side] = true;
        SetUpParties();
        SetUpTrucks();
    }

    /// <summary>Every few seconds: depots taken, then each squad's supply worked out and its stocks moved on.</summary>
    private void UpdateSupply()
    {
        var sr = Rules.Supply;
        if (!sr.Enabled || _depots.Count == 0 || Time < _nextSupplyCheck) return;
        float dt = sr.CheckInterval;
        _nextSupplyCheck = Time + sr.CheckInterval;
        foreach (var d in _depots)
        {
            if (d.Lost) continue;
            // A railhead whose hub is the HQ falls only when the HQ is overrun (UpdateHqs), so the two can't part.
            if (d.IsRailHub && _hq[(int)d.Side]?.Hub != null) continue;
            var enemy = Enemy(d.Side);
            if (AnyEffectiveNear(enemy, d.Position, sr.DepotTakenRadius) && !AnyEffectiveNear(d.Side, d.Position, sr.DepotTakenRadius))
            {
                d.Lost = true;
                Log.Add(Time, -1, $"{d.Name} has been taken by the enemy", d.Side, LogKind.Event);
            }
        }
        foreach (var g in _groups) SupplyGroup(g, dt);
        UpdateParties();
    }

    private void SupplyGroup(Group g, float dt)
    {
        var sr = Rules.Supply;
        if (!_sideHasSupply[(int)g.Side] || g.IsVehicles || g.IsCarriers) return;
        int fit = 0, inHoles = 0;
        var sum = Vector2.Zero;
        foreach (var m in g.Members)
        {
            if (!m.IsEffective) continue;
            fit++;
            sum += m.Position;
            if (m.InCover && m.Cover!.Kind == GroundWar.Sim.Map.CoverKind.Foxhole) inHoles++;
        }
        if (fit == 0) return;
        // Where the squad is now (not g.Center, which is only worked out after the first tick's supply check: at the
        // start every squad would be taken to stand at the map's corner, in reach of the west side's depot only).
        var centre = sum / fit;

        // Find the nearest depot in reach whose line to the squad is clear.
        Depot? best = null;
        float bestD = float.MaxValue;
        bool anyInReach = false;
        foreach (var d in _depots)
        {
            if (d.Side != g.Side || d.Lost) continue;
            float dist = Vector2.Distance(d.Position, centre);
            if (dist > sr.MaxReach) continue;
            anyInReach = true;
            if (dist >= bestD || LineCut(d.Position, centre, g.Side)) continue;
            best = d; bestD = dist;
        }
        bool was = g.Supplied;
        g.Supplied = best != null;
        g.SupplyDepot = best;
        g.SupplyNote = best != null ? $"from {best.Name}, {bestD:0} m" : anyInReach ? "cut off: enemy across the line to the depot" : "no depot in reach";
        if (was && !g.Supplied) Note(g, $"{g.Name} is cut off from supply ({g.SupplyNote})");
        else if (!was && g.Supplied) Note(g, $"{g.Name} has supply again ({g.SupplyNote})");
        MaybeHeadHome(g);

        // Use: building supplies only while keeping holes up, rations all the time.
        float works = Rules.Works.Enabled ? WorksUpkeep(g) : 0f;
        if (inHoles > 0 || works > 0f) g.Stores = MathF.Max(0f, g.Stores - dt * ((inHoles > 0 ? 1f : 0f) + works) / sr.StoresLastFor);
        g.Rations = MathF.Max(0f, g.Rations - dt / sr.RationsLastFor);
        // Nothing comes in here: the carrying parties bring it (Battle.Carriers.cs).
    }

    /// <summary>An enemy fighting man near the line from <paramref name="from"/> to <paramref name="to"/> cuts it. The last
    /// stretch next to the squad is left out: the enemy it is fighting in front of it doesn't cut its supply.</summary>
    internal bool LineCut(Vector2 from, Vector2 to, Side side)
    {
        var sr = Rules.Supply;
        var enemy = Enemy(side);
        float len = Vector2.Distance(from, to);
        float usable = len - sr.FrontGap;
        if (usable <= 0f) return false;
        var dir = (to - from) / len;
        float step = sr.CutRadius; // samples a radius apart, each looking a radius round: the whole strip is covered
        for (float t = 0f; t <= usable; t += step)
            if (AnyEffectiveNear(enemy, from + dir * MathF.Min(t, usable), sr.CutRadius)) return true;
        return false;
    }

    private bool AnyEffectiveNear(Side side, Vector2 p, float r)
    {
        foreach (var o in Hash.Near(side, p, r)) if (o.IsEffective) return true;
        return false;
    }

    /// <summary>Readiness can't go above this for a company short of rations.</summary>
    internal float RationCap(Company c)
    {
        var sr = Rules.Supply;
        if (!sr.Enabled || !_sideHasSupply[(int)c.Side]) return 1f;
        float sum = 0f; int n = 0;
        foreach (var g in c.Squads) { if (g.IsVehicles) continue; sum += g.Rations; n++; }
        if (n == 0) return 1f;
        float r = sum / n;
        if (r >= sr.HungryBelow) return 1f;
        return sr.StarvedReadiness + (1f - sr.StarvedReadiness) * r / MathF.Max(0.01f, sr.HungryBelow);
    }

    /// <summary>The squad has the building supplies to work on its holes (always true without supply).</summary>
    internal bool HasStores(Group g) => !Rules.Supply.Enabled || !_sideHasSupply[(int)g.Side] || g.Stores > 0f;

    /// <summary>For tests: run the supply check now, as if <paramref name="seconds"/> had gone by.</summary>
    internal void UpdateSupplyForTest(float seconds)
    {
        var keep = Rules.Supply.CheckInterval;
        Rules.Supply.CheckInterval = seconds;
        _nextSupplyCheck = 0f;
        UpdateSupply();
        Rules.Supply.CheckInterval = keep;
    }
}
