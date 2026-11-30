using System.Numerics;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Field works (Core AI spec, "A held position deepens the longer it is held and supplied: foxholes become trenches
/// and wire is added", Agreed 29 Nov 2026). A squad holding quiet ground whose holes are dug deep goes on working: first
/// it lays a belt of wire across its front, then it joins its holes with trenches, a cell at a time. Both need building
/// supplies and add to the squad's upkeep. Wire left alone or unsupplied falls apart, and shellfire cuts it; a stretch
/// of trench nobody is in decays like an empty hole. Nothing draws a line: the works grow where squads happen to hold.
/// See docs/systems/trenches-and-wire.md.
/// </summary>
public sealed partial class Battle
{
    private float _nextWorksCheck;
    private readonly List<TrenchLink> _trenches = new();
    private readonly HashSet<(int, int)> _linked = new();
    public IReadOnlyList<TrenchLink> Trenches => _trenches;

    /// <summary>Every few seconds: each holding squad's next job, and the wire's upkeep.</summary>
    private void UpdateWorks()
    {
        var wr = Rules.Works;
        if (!wr.Enabled || !Rules.Positions.Enabled || Time < _nextWorksCheck) return;
        _nextWorksCheck = Time + wr.CheckInterval;
        if (Map.Foxholes.Count > 0)
            foreach (var g in _groups) PlanWorks(g);
        foreach (var w in Map.Wire)
        {
            if (w.Integrity <= 0f) continue;
            var owner = _groups[w.GroupId];
            var mid = (w.A + w.B) * 0.5f;
            bool kept = HasStores(owner) && owner.Members.Any(m => m.IsEffective && Vector2.DistanceSquared(m.Position, mid) <= wr.WireKeptWithin * wr.WireKeptWithin);
            if (!kept) w.Integrity = MathF.Max(0f, w.Integrity - wr.CheckInterval / MathF.Max(1f, wr.WireDecayTime));
        }
    }

    /// <summary>A squad's next job: nothing unless it is holding quiet ground with building supplies and most of its men
    /// are in deep holes. Then its wire belt, and after that a trench between two of its holes.</summary>
    private void PlanWorks(Group g)
    {
        var wr = Rules.Works;
        if (g.Digging != null && g.Digging.Done) g.Digging = null;
        bool holding = g.Order == GroupOrder.Hold && g.Tactic == Tactic.Defend && g.Activity != Activity.Contact
                       && !g.IsVehicles && !g.IsCrew && !g.IsCarriers && g.Nerve == SquadNerve.Steady && HasStores(g);
        if (!holding) return;
        if (g.Wire is { Laying: true } || g.Digging != null) return; // already busy
        int fit = 0, deep = 0;
        var holes = new List<Crater>();
        foreach (var m in g.Members)
        {
            if (!m.IsEffective) continue;
            fit++;
            if (m.InCover && m.Cover!.Hole is { CavedIn: false, Trench: null } h && h.Depth >= 1f) { deep++; holes.Add(h); }
        }
        if (fit == 0 || deep < wr.StartWhenDeep * fit) return;

        if (g.Wire == null)
        {
            var front = Core.Geo.SafeNormalize(g.Facing, new Vector2(1, 0));
            var mid = g.Center + front * wr.WireDistance;
            var across = new Vector2(-front.Y, front.X) * (wr.WireLength * 0.5f);
            if (Map.InBounds(mid - across) && Map.InBounds(mid + across) && Map.Nav.IsWalkable(mid))
            {
                g.Wire = Map.AddWire(mid - across, mid + across, g.Side, g.Id);
                Note(g, $"{g.Name} starts laying wire in front of its position");
                return;
            }
        }

        // The closest pair of its deep holes not yet joined.
        Crater? a = null, b = null;
        float best = wr.TrenchLink * wr.TrenchLink;
        for (int i = 0; i < holes.Count; i++)
        for (int j = i + 1; j < holes.Count; j++)
        {
            float d2 = Vector2.DistanceSquared(holes[i].Center, holes[j].Center);
            // Holes so close that a trench between them would have no cell of its own are as good as joined already.
            float touching = wr.TrenchCell + 1f;
            if (d2 > best || d2 < touching * touching) continue;
            if (_linked.Contains(Key(holes[i], holes[j]))) continue;
            best = d2; a = holes[i]; b = holes[j];
        }
        if (a == null || b == null) return;
        _linked.Add(Key(a, b));
        var link = new TrenchLink { Id = _trenches.Count, Side = g.Side, A = a, B = b };
        _trenches.Add(link);
        g.Digging = link;
        Note(g, $"{g.Name} starts a trench between two of its holes ({link.Length:0} m)");
    }

    private static (int, int) Key(Crater a, Crater b) => a.Id < b.Id ? (a.Id, b.Id) : (b.Id, a.Id);

    /// <summary>The squad has works under way for a man in a deep hole to help with.</summary>
    internal bool HasWorks(Group g) =>
        Rules.Works.Enabled && HasStores(g) && (g.Wire is { Laying: true } || g.Digging is { Done: false });

    internal string WorksThought(Group g) =>
        g.Wire is { Laying: true } w ? $"Laying wire ({100f * w.Integrity:0}%)"
        : g.Digging is { } t ? $"Digging a trench ({100f * MathF.Min(1f, t.Work / MathF.Max(1f, t.Length * Rules.Works.TrenchWorkPerMetre)):0}%)"
        : "Dug in deep";

    /// <summary>A man in his deep hole puts a tick of work into his squad's works.</summary>
    private void WorkOnWorks(Soldier s)
    {
        var g = s.Group;
        var wr = Rules.Works;
        if (!HasWorks(g)) { s.Action = SoldierAction.Idle; return; }
        if (g.Wire is { Laying: true } w)
        {
            w.Integrity = MathF.Min(1f, w.Integrity + Dt / MathF.Max(1f, wr.WireWork));
            if (w.Integrity >= 1f) { w.Laying = false; Note(g, $"{g.Name} has finished its wire"); }
            return;
        }
        var link = g.Digging!;
        link.Work += Dt;
        float len = link.Length;
        var dir = (link.B.Center - link.A.Center) / MathF.Max(0.01f, len);
        float perCell = wr.TrenchWorkPerMetre * wr.TrenchCell;
        while (!link.Done && link.Work >= perCell * (link.Cells.Count + 1))
        {
            float along = wr.TrenchCell * (link.Cells.Count + 1);
            if (along > len - 1f) { link.Done = true; break; }
            Map.AddTrenchCell(link.A.Center + dir * along, link);
            g.TrenchMetres += wr.TrenchCell;
        }
        if (!link.Done && wr.TrenchCell * (link.Cells.Count + 1) > len - 1f) link.Done = true;
        if (link.Done)
        {
            g.TrenchesDug++;
            g.Digging = null;
            Note(g, $"{g.Name} has dug a trench between two of its holes ({len:0} m)");
        }
    }

    /// <summary>A mortar bomb or shell bursting near wire cuts some of it.</summary>
    internal void CutWire(Vector2 at)
    {
        var wr = Rules.Works;
        if (Map.Wire.Count == 0) return;
        foreach (var w in Map.Wire)
        {
            if (w.Integrity <= 0f) continue;
            if (Core.Geo.PointSegmentDistSq(at, w.A, w.B, out _) > wr.WireCutRadius * wr.WireCutRadius) continue;
            w.Integrity = MathF.Max(0f, w.Integrity - wr.WireCutPerHit);
        }
    }

    /// <summary>A man on the move at a belt (docs/systems/trenches-and-wire.md). One of the enemy's men pressing an
    /// attack or advance stops and cuts a gap with his wire cutters, then goes on through it; anyone else struggles
    /// through slowly. Returns what his pace is multiplied by.</summary>
    private float InTheWire(Soldier s)
    {
        var wr = Rules.Works;
        var w = Map.WireAt(s.Position, wr.WireHalfWidth, wr.WireHoldsFrom, out float along);
        if (w == null) { s.WireCutting = 0f; return 1f; }
        bool cutter = wr.WireCutTime > 0f && w.Side != s.Side && !s.IsTank && s.IsActive && s.Action != SoldierAction.Flee
                      && s.Group.Order is GroupOrder.Attack or GroupOrder.Advance;
        if (!cutter) { s.WireCutting = 0f; return 1f - (1f - wr.WireSlowest) * w.Integrity; }
        s.WireCutting += Dt;
        s.Thought = $"Cutting a way through the wire ({100f * MathF.Min(1f, s.WireCutting / wr.WireCutTime):0}%)";
        if (s.WireCutting < wr.WireCutTime) return 0f; // kneeling at the wire with his cutters
        s.WireCutting = 0f;
        w.Gaps.Add((along, wr.WireGapWidth));
        Note(s, $"cut a gap in the wire", LogKind.Thought);
        if (w.Gaps.Count == 1) Note(s.Group, $"{s.Group.Name} has cut a way through the enemy's wire");
        return 1f;
    }

    /// <summary>Extra upkeep for a squad's works, on top of its holes: its wire belt, and its trench by the metre (a
    /// squad joins its holes with many short stretches, so counting stretches made upkeep grow out of all proportion;
    /// docs/systems/long-hold.md, problem 3).</summary>
    internal float WorksUpkeep(Group g)
    {
        var wr = Rules.Works;
        return (g.Wire is { Integrity: > 0f } ? wr.WireUpkeep : 0f) + g.TrenchMetres / 10f * wr.TrenchUpkeepPer10m;
    }

    /// <summary>A stretch of trench is kept up while anyone is in it.</summary>
    private Soldier? MannedTrench(TrenchLink t)
    {
        var mid = (t.A.Center + t.B.Center) * 0.5f;
        float r = t.Length * 0.5f + 1.5f;
        foreach (var o in Hash.Near(Side.Blue, mid, r)) if (o.IsEffective && Core.Geo.PointSegmentDistSq(o.Position, t.A.Center, t.B.Center, out _) < 2.25f) return o;
        foreach (var o in Hash.Near(Side.Red, mid, r)) if (o.IsEffective && Core.Geo.PointSegmentDistSq(o.Position, t.A.Center, t.B.Center, out _) < 2.25f) return o;
        return null;
    }

    /// <summary>For tests: plan works and check the wire now, as if <paramref name="seconds"/> had gone by.</summary>
    internal void UpdateWorksForTest(float seconds)
    {
        var keep = Rules.Works.CheckInterval;
        Rules.Works.CheckInterval = seconds;
        _nextWorksCheck = 0f;
        UpdateWorks();
        Rules.Works.CheckInterval = keep;
    }

    /// <summary>For tests: a man puts <paramref name="seconds"/> of work into his squad's works.</summary>
    internal void WorkForTest(Soldier s, float seconds)
    {
        int n = (int)(seconds / Dt);
        for (int i = 0; i < n; i++) WorkOnWorks(s);
    }

    /// <summary>For tests: a man at the wire for <paramref name="seconds"/>; returns his pace factor at the last tick.</summary>
    internal float InTheWireForTest(Soldier s, float seconds)
    {
        float f = 1f;
        int n = (int)MathF.Round(seconds / Dt);
        for (int i = 0; i < n; i++) f = InTheWire(s);
        return f;
    }
}
