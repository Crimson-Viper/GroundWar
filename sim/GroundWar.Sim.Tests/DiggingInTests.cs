using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Digging in without orders (Core AI Spec open question 7, docs/systems/digging-in.md).</summary>
public class DiggingInTests
{
    private static Battle Quiet(bool ordered)
    {
        var b = Battle.Load(TestData.Source, "scenarios/squad_attack.json", 1);
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Blue)) s.Status = SoldierStatus.Dead; // nobody to fight
        foreach (var g in b.Groups.Where(g => g.Side == Side.Red)) g.HoldOrdered = ordered;
        return b;
    }

    private static int Digging(Battle b) => b.Soldiers.Count(s => s.Side == Side.Red && s.IsActive && s.Action == SoldierAction.Dig);
    private static void RunTo(Battle b, float t) { while (b.Time < t) b.Step(); }

    [Fact]
    public void ASquadOrderedToHoldDigsInAtOnce()
    {
        var b = Quiet(ordered: true);
        RunTo(b, 60f);
        Assert.True(Digging(b) > 0, "nobody digging a minute into an ordered hold");
    }

    [Fact]
    public void ASquadHoldingWithNoOrdersDigsInOnItsOwnAfterAQuietWhile()
    {
        var b = Quiet(ordered: false);
        float wait = b.Rules.Ai.UnorderedDigTime;
        RunTo(b, wait * 0.6f);
        Assert.Equal(0, Digging(b));
        RunTo(b, wait + 60f);
        Assert.True(Digging(b) > 0, "nobody digging in on his own after the quiet while");
        Assert.Contains(b.Soldiers, s => s.Side == Side.Red && s.Thought.Contains("on his own"));
    }

    [Fact]
    public void DiggingInWithoutOrdersCanBeTurnedOff()
    {
        var b = Quiet(ordered: false);
        b.Rules.Ai.UnorderedDigTime = -1f;
        RunTo(b, 300f);
        Assert.Equal(0, Digging(b));
    }
}
