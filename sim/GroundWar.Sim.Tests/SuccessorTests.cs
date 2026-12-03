using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>A squad leader takes over a company whose commander is down. See docs/systems/successor.md.</summary>
public class SuccessorTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static Company Co(Battle b, string name) => b.Companies.Single(c => c.Name == name);

    private static void KillHq(Company c) { foreach (var s in c.HqGroup.Members) s.Status = SoldierStatus.Dead; }

    [Fact]
    public void ASquadLeaderTakesOverAfterADelayAndIsALittleWorseAtIt()
    {
        var b = Valley();
        var c = Co(b, "C Company"); // Blue's reserve, out of the fight
        var oldHq = c.HqGroup;
        var squads = c.Squads.ToList();
        var traits = c.Traits;
        string captain = c.CommanderName;
        Run(b, 5f);
        KillHq(c);
        Run(b, 30f);
        Assert.True(c.CommanderDown);
        Assert.Same(oldHq, c.HqGroup);
        Run(b, b.Rules.Company.SuccessorDelay + 20f);
        Assert.False(c.CommanderDown);
        Assert.Equal(1, c.Successions);
        Assert.Contains(c.HqGroup, squads);
        Assert.True(c.HqGroup.IsCompanyHq);
        Assert.DoesNotContain(c.HqGroup, c.Squads);
        Assert.Equal(squads.Count - 1, c.Squads.Count);
        Assert.NotEqual(captain, c.CommanderName);
        Assert.Equal(traits.Competence - 1, c.Traits.Competence);
        Assert.Equal(traits.Initiative - 1, c.Traits.Initiative);
        Assert.Equal(traits.Aggression, c.Traits.Aggression);
        // Battalion is told, by whatever the new HQ has: a rifle squad has no radio, so a runner goes.
        Assert.Contains(b.Messages, m => !m.Down && m.Group == c.HqGroup && m.Text.Contains("has taken over the company")
            && m.Method == MessageMethod.Runner);
    }

    [Fact]
    public void TheNewCommanderTakesOrdersAndPlans()
    {
        var b = Valley();
        var c = Co(b, "C Company");
        Run(b, 5f);
        KillHq(c);
        Run(b, b.Rules.Company.SuccessorDelay + 40f);
        Assert.False(c.CommanderDown);
        b.SendOrder(c, new Order { Kind = OrderKind.Hold, Objective = c.Centroid, Radius = 30f });
        Run(b, 240f); // by runner now
        Assert.Equal(OrderKind.Hold, c.CurrentOrder?.Kind);
        Assert.NotNull(c.Plan);
    }

    [Fact]
    public void WithNoSquadFitToNobodyTakesOver()
    {
        var b = Valley();
        var c = Co(b, "C Company");
        Run(b, 5f);
        KillHq(c);
        foreach (var g in c.Squads) foreach (var s in g.Members.Skip(2)) s.Status = SoldierStatus.Dead;
        Run(b, b.Rules.Company.SuccessorDelay + 40f);
        Assert.True(c.CommanderDown);
    }

    [Fact]
    public void WithTheRuleOffNobodyTakesOver()
    {
        var b = Valley();
        b.Rules.Company.SuccessorDelay = -1f;
        var c = Co(b, "C Company");
        Run(b, 5f);
        KillHq(c);
        Run(b, 200f);
        Assert.True(c.CommanderDown);
    }
}
