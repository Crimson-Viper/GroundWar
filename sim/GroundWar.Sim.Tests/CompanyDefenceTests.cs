using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The company commander on the defence: a squad kept back, backing up a pressed post, retaking a lost one.
/// See docs/systems/company-defence.md.</summary>
public class CompanyDefenceTests
{
    private static Battle Drill(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/drill_defence.json", seed);
    private static Battle Farm(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/farmhouse.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static void RunUntil(Battle b, Func<bool> done, float limit = 300f)
    {
        float end = b.Time + limit;
        while (!done() && b.Time < end) b.Step();
        Assert.True(done(), "timed out waiting");
    }
    private static Company Red(Battle b) => b.Companies.Single(c => c.Side == Side.Red);
    private static Group Squad(Company c, string name) => c.Squads.Single(g => g.Name == name);

    /// <summary>Tell the commander that enemy are standing at a spot (as if his squads had reported them).</summary>
    private static void EnemyAt(Battle b, Company c, Vector2 at, int count)
    {
        foreach (var e in b.Soldiers.Where(s => s.Side == Side.Blue && s.IsEffective).Take(count))
            c.Knowledge.Report(e, at + new Vector2(e.Id % 5, e.Id % 3), b.Time, 1f);
    }

    [Fact]
    public void ASquadPlacedBehindTheOthersIsHisReserve()
    {
        var b = Drill();
        var c = Red(b);
        RunUntil(b, () => c.Defence != null, 30f);
        Assert.Same(Squad(c, "Orchard Squad"), c.Defence!.Reserve);
        Assert.Equal(4, c.Defence.Posts.Count);
    }

    [Fact]
    public void WithoutASquadToSpareThereIsNoReserve()
    {
        // The farmhouse company has two rifle squads and a gun team: all three are needed in the line.
        var b = Farm();
        var c = Red(b);
        RunUntil(b, () => c.Defence != null, 30f);
        Assert.Null(c.Defence!.Reserve);
    }

    [Fact]
    public void ADefencePlanOnNewGroundKeepsTwoUpAndOneBack()
    {
        var b = Drill();
        var c = Red(b);
        Run(b, 2f);
        var at = new Vector2(230, 150);
        b.SendOrder(c, new Order { Kind = OrderKind.Hold, Objective = at, Radius = 20f });
        RunUntil(b, () => c.Plan?.Kind == PlanKind.Defend, 120f);
        var plan = c.Plan!;
        Assert.NotNull(plan.Reserve);
        Assert.True(plan.Reserve!.Members.Count(m => !m.Weapon.IsMachineGun) >= 5, "the reserve is a rifle squad, not a gun team");
        // The line faces west (the enemy's side): the reserve waits well east of it.
        var line = plan.Phases[0].Tasks.Where(t => t.Squad != plan.Reserve).Select(t => t.Order.Objective.X).Average();
        Assert.True(plan.ReservePost.X - line > 35f, $"reserve {plan.ReservePost.X:0} should be behind the line {line:0}");
    }

    [Fact]
    public void ToldToHoldWhereTheyAlreadyAreTheSquadsKeepTheirPosts()
    {
        var b = Farm();
        var c = Red(b);
        var before = c.Squads.ToDictionary(g => g, g => g.Post ?? g.HoldPosition);
        Run(b, 2f);
        b.SendOrder(c, new Order { Kind = OrderKind.Hold, Objective = new Vector2(299, 152), Radius = 22f });
        RunUntil(b, () => c.Plan?.Kind == PlanKind.Defend, 120f);
        foreach (var t in c.Plan!.Phases[0].Tasks)
            Assert.True(Vector2.Distance(t.Order.Objective, before[t.Squad]) < 1f, $"{t.Squad.Name} should keep its post");
    }

    [Fact]
    public void ThePressedPostIsBackedUpByTheReserve()
    {
        var b = Drill();
        var c = Red(b);
        RunUntil(b, () => c.Defence != null, 30f);
        var yard = Squad(c, "Yard Squad");
        // Ten enemy 80 m out from the yard (close enough to the farmhouse and barn too: he backs up the post they press).
        EnemyAt(b, c, c.Defence!.Posts[yard] + new Vector2(-80, 0), 10);
        c.NextThink = b.Time;
        Run(b, 0.2f);
        var pressed = c.Defence.Reinforcing;
        Assert.NotNull(pressed);
        Assert.NotSame(c.Defence.Reserve, pressed);
        var reserve = Squad(c, "Orchard Squad");
        RunUntil(b, () => reserve.LastOrderReceived?.Kind == OrderKind.Hold && Vector2.Distance(reserve.LastOrderReceived.Objective, c.Defence.Posts[pressed!]) < 50f, 60f);
        // It waits behind the post, not in front of it.
        Assert.True(reserve.LastOrderReceived!.Objective.X > c.Defence.Posts[pressed!].X);
    }

    [Fact]
    public void ALostPostIsCounterattackedWhenTheReserveHasTheMen()
    {
        var b = Drill();
        var c = Red(b);
        RunUntil(b, () => c.Defence != null, 30f);
        var yard = Squad(c, "Yard Squad");
        c.Reports[yard].BrokenAt = b.Time; // Yard Squad has said it broke...
        EnemyAt(b, c, c.Defence!.Posts[yard], 2); // ...and two of the enemy are on its post
        c.NextThink = b.Time;
        Run(b, 0.2f);
        Assert.Same(yard, c.Defence.Counterattacking);
        var reserve = Squad(c, "Orchard Squad");
        RunUntil(b, () => reserve.LastOrderReceived?.Kind == OrderKind.Attack, 60f);
        Assert.True(Vector2.Distance(reserve.LastOrderReceived!.Objective, c.Defence.Posts[yard]) < 1f);
    }

    [Fact]
    public void TooManyEnemyOnThePostAndHeOnlyReportsIt()
    {
        var b = Drill();
        var c = Red(b);
        RunUntil(b, () => c.Defence != null, 30f);
        var yard = Squad(c, "Yard Squad");
        c.Reports[yard].BrokenAt = b.Time;
        EnemyAt(b, c, c.Defence!.Posts[yard], 12); // 8 men in the reserve against 12: not for a careful captain
        c.NextThink = b.Time;
        Run(b, 0.2f);
        Assert.Null(c.Defence.Counterattacking);
        Assert.Contains(yard, c.Defence.ReportedLost);
        Assert.Contains(b.Messages, m => !m.Down && m.Group == c.HqGroup && m.Text.Contains("post lost"));
    }

    [Fact]
    public void WhenMostOfTheLineHasGoneTheReserveStaysPut()
    {
        var b = Drill();
        var c = Red(b);
        RunUntil(b, () => c.Defence != null, 30f);
        foreach (var name in new[] { "Yard Squad", "Farmhouse Squad" }) c.Reports[Squad(c, name)].BrokenAt = b.Time;
        EnemyAt(b, c, c.Defence!.Posts[Squad(c, "Yard Squad")], 2);
        c.NextThink = b.Time;
        Run(b, 0.2f);
        Assert.True(c.Defence.LineGone);
        Assert.Null(c.Defence.Counterattacking);
        Run(b, 30f);
        Assert.NotEqual(OrderKind.Attack, Squad(c, "Orchard Squad").LastOrderReceived?.Kind);
    }

    [Fact]
    public void AHoldingSquadThatFallsBackSaysSo()
    {
        var b = Drill();
        var c = Red(b);
        var yard = Squad(c, "Yard Squad");
        Run(b, 1f);
        yard.LastFallBack = b.Time;
        RunUntil(b, () => c.Reports[yard].FellBackAt > 0f, 60f);
    }
}
