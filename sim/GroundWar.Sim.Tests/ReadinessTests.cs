using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Readiness and preparation in the attack decision (docs/systems/readiness.md).</summary>
public class ReadinessTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    [Fact]
    public void AFreshCompanyIsFullyReadyAndTiredShakenEmptyMenAreNot()
    {
        var b = Valley();
        var c = b.Companies.First(x => x.Side == Side.Blue);
        Assert.True(b.Readiness(c) > 0.95f, $"fresh {b.Readiness(c)}");
        foreach (var g in c.Squads) foreach (var m in g.Members) { m.Fatigue = 90f; m.Nerve = m.Bravery * 0.3f; m.SpareMagazines = 0; }
        Assert.True(b.Readiness(c) < b.Rules.Readiness.CompanyMinimum, $"spent {b.Readiness(c)}");
    }

    [Fact]
    public void ASpentCompanyRefusesAnAttackAndSaysWhy()
    {
        var b = Valley();
        Run(b, 1f);
        var c = b.Companies.First(x => x.Side == Side.Blue);
        foreach (var g in c.Squads) foreach (var m in g.Members) m.Fatigue = 95f;
        foreach (var g in c.Squads) foreach (var m in g.Members) m.Nerve = m.Bravery * 0.4f;
        var target = b.KeyPoints.First(p => !p.IsHq).Position;
        new GroundWar.Sim.AI.CompanyCommander(b).ReceiveOrder(c, new Order { Kind = OrderKind.Attack, Objective = target, Radius = 25f });
        Assert.Equal(CompanyState.Refused, c.State);
        Assert.Contains("worn out", c.RefusalReason);
    }

    [Fact]
    public void BattalionWontPickACompanyThatSaidItWasSpent()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var c = bn.Companies.First(x => bn.Tasks.TryGetValue(x, out var t) && t.Kind == BattalionTaskKind.Reserve) ;
        Run(b, 1f);
        var cmd = new GroundWar.Sim.AI.BattalionCommander(b);
        bn.NewsOf(c).Readiness = 0.3f;
        Assert.False(cmd.FreeForTest(bn, c, reserve: true));
        bn.NewsOf(c).Readiness = 0.9f;
        Assert.True(cmd.FreeForTest(bn, c, reserve: true));
    }

    [Fact]
    public void PreparationGrowsWhileSettled()
    {
        var b = Valley();
        var c = b.Companies.First(x => x.Side == Side.Blue);
        c.SettledSince = b.Time;
        Assert.Equal(0f, b.Preparation(c), 2);
        Run(b, b.Rules.Readiness.PrepTime / 2f);
        Assert.InRange(b.Preparation(c), 0.45f, 0.55f);
        Run(b, b.Rules.Readiness.PrepTime);
        Assert.Equal(1f, b.Preparation(c), 2);
    }
}
