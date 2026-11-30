using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Tiredness and attacks that run out of steam (docs/systems/tiredness.md).</summary>
public class FatigueTests
{
    private static Battle Load(string name = "drill_mg", ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    [Fact]
    public void RunningTiresMoreThanWalkingAndRestBringsHimBack()
    {
        var b = Load();
        Run(b, 0.5f);
        var men = b.Soldiers.Where(s => s.Side == Side.Blue && !s.IsTank && s.IsEffective).Take(2).ToList();
        var walker = men[0];
        var runner = men[1];
        foreach (var (m, mode) in new[] { (walker, MoveMode.Walk), (runner, MoveMode.Run) })
        {
            m.Fatigue = 0f;
            m.Path = new List<Vector2> { m.Position, m.Position + new Vector2(0, -400) };
            m.PathIndex = 1;
            m.MoveMode = mode;
            for (int i = 0; i < 100; i++) b.UpdateFatigueForTest(m);
        }
        Assert.True(runner.Fatigue > walker.Fatigue * 4f, $"run {runner.Fatigue} walk {walker.Fatigue}");
        runner.Path = null; runner.MoveMode = MoveMode.None; runner.LastShotAtTime = -999f;
        float before = runner.Fatigue;
        for (int i = 0; i < 100; i++) b.UpdateFatigueForTest(runner);
        Assert.True(runner.Fatigue < before);
    }

    [Fact]
    public void ATiredManMarchesSlowerButStillRunsFlatOut()
    {
        var b = Load();
        Run(b, 0.5f);
        var m = b.Soldiers.First(s => s.Side == Side.Blue && !s.IsTank && s.IsEffective);
        float Step(MoveMode mode, float fatigue)
        {
            var start = m.Position;
            m.Fatigue = fatigue;
            m.Path = new List<Vector2> { start, start + new Vector2(0, -50) };
            m.PathIndex = 1;
            m.MoveMode = mode;
            b.MoveForTest(m);
            float d = Vector2.Distance(start, m.Position);
            m.Position = start;
            return d;
        }
        float freshWalk = Step(MoveMode.Walk, 0f), tiredWalk = Step(MoveMode.Walk, 100f);
        Assert.Equal(1f - b.Rules.Fatigue.MarchSlowdown, tiredWalk / freshWalk, 2);
        Assert.Equal(Step(MoveMode.Run, 0f), Step(MoveMode.Run, 100f), 3); // under fire he still rushes as fast
        // A little tired barely shows: it grows with the square of his fatigue.
        Assert.True(Step(MoveMode.Walk, 30f) / freshWalk > 0.97f);
    }

    [Fact]
    public void ATiredManShootsWorseAndGivesUpSooner()
    {
        var b = Load();
        Run(b, 0.5f);
        var s = b.Soldiers.First(x => x.Side == Side.Blue && !x.IsTank && x.IsEffective);
        var e = b.Soldiers.First(x => x.Side == Side.Red && !x.IsTank && x.IsEffective);
        s.Fatigue = 0f;
        float fresh = b.HitChance(s, e);
        float freshTol = b.ToleranceOf(s, false);
        s.Fatigue = 100f;
        Assert.True(b.HitChance(s, e) < fresh || fresh == 0f);
        Assert.True(b.ToleranceOf(s, false) < freshTol || freshTol <= 1f);
    }

    [Fact]
    public void TakingGroundTiresTheSquad()
    {
        var b = Load();
        Run(b, 0.5f);
        var g = b.Groups.First(x => x.Side == Side.Blue && x.HasCohesion);
        foreach (var m in g.Members) m.Fatigue = 10f;
        b.TireForTakingGround(g);
        Assert.All(g.Members.Where(m => m.IsEffective), m => Assert.Equal(10f + b.Rules.Fatigue.TakingGround, m.Fatigue, 2));
    }

    [Fact]
    public void ASpentSquadStopsItsAttackWhereItIs()
    {
        var b = Load("squad_attack");
        Run(b, 5f);
        var g = b.Groups.First(x => x.Side == Side.Blue && x.HasCohesion && x.Order is GroupOrder.Attack or GroupOrder.Advance && !x.MoveOnly);
        foreach (var m in g.Members) m.Fatigue = 90f;
        float end = b.Time + 10f;
        while (b.Time < end && !g.Spent) b.Step();
        Assert.True(g.Spent);
        Assert.Equal(GroupOrder.Hold, g.Order);
        Assert.True(g.AttackFailed);
    }

    [Fact]
    public void MenWorkInShiftsRestingWhenTheSpadeHasWornThemOut()
    {
        // The long hold: quiet ground, every man digging in (docs/systems/tiredness.md, "Working in shifts").
        var b = Load("long_hold");
        Run(b, 300f);
        var man = b.Groups.First(g => g.Name == "1st Squad").Members
            .First(m => m.InCover && m.Cover!.Hole is { Depth: < 1f } && m.Action == SoldierAction.Dig);
        man.Fatigue = 55f;
        Run(b, 30f);
        Assert.True(man.RestingFromWork);
        Assert.NotEqual(SoldierAction.Dig, man.Action);
        Assert.True(man.Fatigue < 55f, "he gets his breath back");
        man.Fatigue = 35f; // rested a little, not enough
        Run(b, 10f);
        Assert.NotEqual(SoldierAction.Dig, man.Action);
        man.Fatigue = 24f; // rested
        Run(b, 20f);
        Assert.False(man.RestingFromWork);
        Assert.Equal(SoldierAction.Dig, man.Action);

        // Turned off, he digs on however tired he is.
        var off = Load("long_hold");
        off.Rules.Fatigue.WorkRestAbove = 0f;
        Run(off, 300f);
        var tired = off.Groups.First(g => g.Name == "1st Squad").Members
            .First(m => m.InCover && m.Cover!.Hole is { Depth: < 1f } && m.Action == SoldierAction.Dig);
        tired.Fatigue = 90f;
        Run(off, 30f);
        Assert.Equal(SoldierAction.Dig, tired.Action);
    }
}
