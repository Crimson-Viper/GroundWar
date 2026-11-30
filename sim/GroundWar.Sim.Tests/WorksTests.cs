using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Field works: wire and trenches a holding squad builds once dug in deep (docs/systems/trenches-and-wire.md).</summary>
public class WorksTests
{
    /// <summary>Squad attack a few seconds in, with Red's 1st Squad dug in deep where it stands, holding quiet ground.</summary>
    private static (Battle b, Group g) DugInDeep(ulong seed = 1)
    {
        var b = Battle.Load(TestData.Source, "scenarios/squad_attack.json", seed);
        for (int i = 0; i < 20; i++) b.Step();
        var g = b.Groups.First(x => x.Name == "Red 1st Squad");
        // Spread the men out about 6 m apart along the squad's front, each in a deep hole.
        var front = Vector2.Normalize(g.Facing);
        var across = new Vector2(-front.Y, front.X);
        int i0 = 0;
        var centre = g.Center;
        foreach (var m in g.Members.Where(m => m.IsEffective))
        {
            m.Position = b.Map.Nav.NearestWalkable(centre + across * (6f * i0++ - 15f));
            var cp = b.Map.AddFoxhole(m.Position);
            cp.Hole!.Depth = 1f;
            m.Cover = cp;
        }
        b.Hash.Rebuild(b.Soldiers);
        g.Tactic = Tactic.Defend;
        g.Activity = Activity.Quiet;
        return (b, g);
    }

    [Fact]
    public void ASquadDugInDeepLaysWireInFrontThenJoinsItsHolesWithATrench()
    {
        var (b, g) = DugInDeep();
        b.UpdateWorksForTest(5f);
        Assert.NotNull(g.Wire);
        var w = g.Wire!;
        Assert.True(w.Laying);
        // The belt is in front of the squad, across its front.
        var mid = (w.A + w.B) / 2f;
        Assert.True(Vector2.Dot(mid - g.Center, Vector2.Normalize(g.Facing)) > b.Rules.Works.WireDistance * 0.8f);
        Assert.Equal(b.Rules.Works.WireLength, Vector2.Distance(w.A, w.B), 1);
        Assert.Null(g.Digging); // one job at a time

        var man = g.Members.First(m => m.IsEffective);
        b.WorkForTest(man, b.Rules.Works.WireWork);
        Assert.False(w.Laying);
        Assert.Equal(1f, w.Integrity, 2);
        b.UpdateWorksForTest(5f);
        Assert.NotNull(g.Digging);
        Assert.InRange(g.Digging!.Length, 2f, b.Rules.Works.TrenchLink);
    }

    [Fact]
    public void WireSlowsMenCrossingItToACrawl()
    {
        var (b, g) = DugInDeep();
        b.UpdateWorksForTest(5f);
        var w = g.Wire!;
        var mid = (w.A + w.B) / 2f;
        var wr = b.Rules.Works;
        Assert.Equal(1f, b.Map.WireFactor(mid, wr.WireHalfWidth, wr.WireHoldsFrom, wr.WireSlowest)); // just started: nothing yet
        w.Integrity = 1f;
        Assert.Equal(wr.WireSlowest, b.Map.WireFactor(mid, wr.WireHalfWidth, wr.WireHoldsFrom, wr.WireSlowest), 3);
        Assert.Equal(1f, b.Map.WireFactor(mid + Vector2.Normalize(g.Facing) * 10f, wr.WireHalfWidth, wr.WireHoldsFrom, wr.WireSlowest));
    }

    [Fact]
    public void AnAttackerAtTheEnemysWireCutsAGapThatLetsEveryoneThrough()
    {
        var (b, g) = DugInDeep();
        b.UpdateWorksForTest(5f);
        var w = g.Wire!;
        w.Integrity = 1f; w.Laying = false;
        var wr = b.Rules.Works;
        var mid = (w.A + w.B) / 2f;
        var attacker = b.Soldiers.First(s => s.Side == Side.Blue && s.IsEffective && !s.IsTank);
        attacker.Group.Order = GroupOrder.Attack;
        attacker.Position = mid;
        // He kneels at the wire with his cutters: he doesn't move until the gap is cut.
        Assert.Equal(0f, b.InTheWireForTest(attacker, wr.WireCutTime * 0.5f));
        Assert.Empty(w.Gaps);
        Assert.Contains("Cutting", attacker.Thought);
        Assert.Equal(1f, b.InTheWireForTest(attacker, wr.WireCutTime * 0.5f + 0.2f));
        Assert.Single(w.Gaps);
        // The gap lets anyone through unslowed; a few metres along, the wire still holds.
        Assert.Equal(1f, b.Map.WireFactor(mid, wr.WireHalfWidth, wr.WireHoldsFrom, wr.WireSlowest));
        var dir = Vector2.Normalize(w.B - w.A);
        Assert.Equal(wr.WireSlowest, b.Map.WireFactor(mid + dir * (wr.WireGapWidth + 1f), wr.WireHalfWidth, wr.WireHoldsFrom, wr.WireSlowest), 3);
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("has cut a way through the enemy's wire"));
    }

    [Fact]
    public void OnlyAttackersPressingOnCutWire()
    {
        var (b, g) = DugInDeep();
        b.UpdateWorksForTest(5f);
        var w = g.Wire!;
        w.Integrity = 1f; w.Laying = false;
        var wr = b.Rules.Works;
        var mid = (w.A + w.B) / 2f;
        // The squad's own man struggles through his own wire; he doesn't cut it.
        var own = g.Members.First(m => m.IsEffective);
        own.Position = mid;
        Assert.Equal(wr.WireSlowest, b.InTheWireForTest(own, wr.WireCutTime * 2f), 3);
        // An enemy man running away (or on no attack) doesn't stop to cut either.
        var enemy = b.Soldiers.First(s => s.Side == Side.Blue && s.IsEffective && !s.IsTank);
        enemy.Position = mid;
        enemy.Group.Order = GroupOrder.Hold;
        Assert.Equal(wr.WireSlowest, b.InTheWireForTest(enemy, wr.WireCutTime * 2f), 3);
        // Turned off: an attacker just struggles through.
        enemy.Group.Order = GroupOrder.Attack;
        wr.WireCutTime = 0f;
        Assert.Equal(wr.WireSlowest, b.InTheWireForTest(enemy, 30f), 3);
        Assert.Empty(w.Gaps);
    }

    [Fact]
    public void ShellfireCutsWireAndWireLeftAloneFallsApart()
    {
        var (b, g) = DugInDeep();
        b.UpdateWorksForTest(5f);
        var w = g.Wire!;
        w.Integrity = 1f; w.Laying = false;
        b.CutWire((w.A + w.B) / 2f + new Vector2(1f, 0));
        Assert.Equal(1f - b.Rules.Works.WireCutPerHit, w.Integrity, 3);
        b.CutWire((w.A + w.B) / 2f + Vector2.Normalize(g.Facing) * 20f); // too far off to touch it
        Assert.Equal(1f - b.Rules.Works.WireCutPerHit, w.Integrity, 3);

        // Its squad's men nearby keep it up; with them gone it falls apart.
        float before = w.Integrity;
        b.UpdateWorksForTest(600f);
        Assert.Equal(before, w.Integrity, 3);
        foreach (var m in g.Members) m.Position += Vector2.Normalize(g.Facing) * -200f;
        b.Hash.Rebuild(b.Soldiers);
        b.UpdateWorksForTest(b.Rules.Works.WireDecayTime * 0.25f);
        Assert.Equal(before - 0.25f, w.Integrity, 2);
    }

    [Fact]
    public void ATrenchIsDugACellAtATimeAndProtectsLikeADeepHoleAllAlong()
    {
        var (b, g) = DugInDeep();
        b.Rules.Works.WireLength = 0f; // skip the wire for this test
        g.Wire = b.Map.AddWire(Vector2.Zero, Vector2.Zero, g.Side, g.Id);
        g.Wire.Laying = false;
        b.UpdateWorksForTest(5f);
        var t = g.Digging!;
        var man = g.Members.First(m => m.IsEffective);
        var wr = b.Rules.Works;
        b.WorkForTest(man, wr.TrenchWorkPerMetre * wr.TrenchCell * 1.01f);
        Assert.Single(t.Cells);
        b.WorkForTest(man, t.Length * wr.TrenchWorkPerMetre);
        Assert.True(t.Done);
        Assert.Null(g.Digging);
        Assert.Equal(1, g.TrenchesDug);
        Assert.True(t.Cells.Count >= (int)(t.Length / wr.TrenchCell) - 1);
        // Half way along, a man is in a deep trench: protected like a deep hole, and walking at full pace.
        var half = (t.A.Center + t.B.Center) / 2f;
        var from = half + Vector2.Normalize(g.Facing) * 80f;
        Assert.Equal(b.Rules.Combat.DeepFoxholeProtection, b.Map.ProtectionAt(half, from), 2);
        Assert.False(b.Map.InCrater(half));
    }

    [Fact]
    public void TrenchUpkeepGoesByTheMetreAndHolesThatTouchAreNotJoined()
    {
        var (b, g) = DugInDeep();
        var wr = b.Rules.Works;
        g.Wire = b.Map.AddWire(Vector2.Zero, Vector2.Zero, g.Side, g.Id);
        g.Wire.Laying = false;
        g.Wire.Integrity = 0f; // no belt: upkeep is the trench alone
        Assert.Equal(0f, b.WorksUpkeep(g));
        b.UpdateWorksForTest(5f);
        var t = g.Digging!;
        var man = g.Members.First(m => m.IsEffective);
        b.WorkForTest(man, t.Length * wr.TrenchWorkPerMetre * 1.1f);
        Assert.True(t.Done);
        Assert.Equal(t.Cells.Count * wr.TrenchCell, g.TrenchMetres, 2);
        Assert.Equal(g.TrenchMetres / 10f * wr.TrenchUpkeepPer10m, b.WorksUpkeep(g), 3);
        // Ten stretches of a few metres each cost what their length costs, not ten times a fixed share
        // (docs/systems/long-hold.md, problem 3).
        Assert.True(b.WorksUpkeep(g) < 0.1f);

        // Holes so close that they touch are joined already: no trench is started between them. Further apart, one is.
        Assert.Null(PairDug(2.2f));
        Assert.NotNull(PairDug(4f));
    }

    /// <summary>A squad dug in deep with every man 20 m from the next (too far to join) except two holes
    /// <paramref name="gap"/> apart. The trench it starts, if any.</summary>
    private static TrenchLink? PairDug(float gap)
    {
        var (b, g) = DugInDeep();
        g.Wire = b.Map.AddWire(Vector2.Zero, Vector2.Zero, g.Side, g.Id);
        g.Wire.Laying = false;
        var men = g.Members.Where(m => m.IsEffective).ToList();
        var across = new Vector2(-Vector2.Normalize(g.Facing).Y, Vector2.Normalize(g.Facing).X);
        var start = men[0].Position;
        for (int i = 0; i < men.Count; i++)
        {
            var at = i == 1 ? start + across * gap : start + across * (20f * i);
            men[i].Position = at;
            var cp = b.Map.AddFoxhole(at);
            cp.Hole!.Depth = 1f;
            men[i].Cover = cp;
        }
        b.Hash.Rebuild(b.Soldiers);
        b.UpdateWorksForTest(5f);
        return g.Digging;
    }

    [Fact]
    public void AnEmptyTrenchDecaysAndAMannedOneDoesNot()
    {
        var (b, g) = DugInDeep();
        g.Wire = b.Map.AddWire(Vector2.Zero, Vector2.Zero, g.Side, g.Id);
        g.Wire.Laying = false;
        b.UpdateWorksForTest(5f);
        var t = g.Digging!;
        b.WorkForTest(g.Members.First(m => m.IsEffective), t.Length * b.Rules.Works.TrenchWorkPerMetre * 1.1f);
        var cell = t.Cells[t.Cells.Count / 2];
        // A man stands in the trench: every cell of it is kept up.
        var man = g.Members.First(m => m.IsEffective);
        man.Position = t.Cells[0].Center;
        foreach (var m in g.Members.Where(m => m != man)) m.Position += new Vector2(0, 300);
        b.Hash.Rebuild(b.Soldiers);
        b.UpdatePositionsForTest(1200f);
        Assert.Equal(1f, cell.Depth, 3);
        // Nobody in it: it loses its depth like an empty hole.
        man.Position += new Vector2(0, 300);
        b.Hash.Rebuild(b.Soldiers);
        b.UpdatePositionsForTest(b.Rules.Positions.DecayTime * 0.5f);
        Assert.Equal(0.5f, cell.Depth, 2);
    }

    [Fact]
    public void NoWorksWhenTurnedOff()
    {
        var (b, g) = DugInDeep();
        b.Rules.Works.Enabled = false;
        b.UpdateWorksForTest(5f);
        Assert.Null(g.Wire);
        b.Rules.Works.Enabled = true;
        b.UpdateWorksForTest(5f);
        Assert.NotNull(g.Wire);
        Assert.True(b.HasWorks(g));
    }

    [Fact]
    public void AFightStopsTheWork()
    {
        var (b, g) = DugInDeep();
        g.Activity = Activity.Contact;
        b.UpdateWorksForTest(5f);
        Assert.Null(g.Wire);
    }

    [Fact]
    public void InABattleDefendersHoldingQuietGroundGetOnWithTheirWorks()
    {
        // Squad attack with digging sped up a lot, so a few minutes stand for the hours it really takes.
        // Red holding with nobody coming: Blue's squads left out of the scenario.
        var data = GameData.Load(TestData.Source);
        var sc = GameData.LoadScenario(TestData.Source, "scenarios/squad_attack.json");
        sc.Sides.First(sd => sd.Side == "Blue").Groups.Clear();
        var b = new Battle(data, sc, GameData.LoadMap(TestData.Source, sc.Map), 1);
        b.Rules.Positions.DeepenTime = 20f;
        b.Rules.Works.WireWork = 300f;
        b.Rules.Works.TrenchWorkPerMetre = 10f;
        for (int i = 0; i < 2400; i++) b.Step(); // 4 minutes
        var dbg = string.Join("; ", b.Groups.Where(g => g.Side == Side.Red).Select(g => $"{g.Name} {g.Order} {g.Tactic} {g.Activity} {g.Nerve} deep={g.Members.Count(m => m.IsEffective && m.InCover && m.Cover!.Hole is { } h && h.Depth >= 1f)}/{g.Members.Count(m => m.IsEffective)} holes={g.Members.Count(m => m.IsEffective && m.InCover && m.Cover!.Hole != null)}"));
        Assert.True(b.Map.Wire.Any(w => w.Side == Side.Red && w.Integrity > 0f), dbg);
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("starts laying wire"));
        Assert.Contains(b.Soldiers, s => s.Side == Side.Red && (s.Thought.StartsWith("Laying wire") || s.Thought.StartsWith("Digging a trench")));
    }
}
