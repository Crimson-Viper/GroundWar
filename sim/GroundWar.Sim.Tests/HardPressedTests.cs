using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Battalion answers a company that reports "hard pressed, no reserve left".
/// See docs/systems/helping-a-pressed-company.md.</summary>
public class HardPressedTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static Company Co(Battle b, string name) => b.Companies.Single(c => c.Name == name);

    /// <summary>Red's 1st Company, holding the village, calls for help; run until battalion has heard it and looked.</summary>
    private static (Battle, Battalion, Company) VillageCallsForHelp()
    {
        var b = Valley();
        Run(b, 10f);
        var bn = b.BattalionOf(Side.Red)!;
        var first = Co(b, "1st Company");
        b.SendUp(first, "hard pressed, no reserve left: 20/30 fit", MessageKind.HardPressed, null, withContacts: false);
        return (b, bn, first);
    }

    [Fact]
    public void BattalionSendsItsReserveToACompanyThatIsHardPressed()
    {
        var (b, bn, first) = VillageCallsForHelp();
        var third = Co(b, "3rd Company");
        var village = b.KeyPoints.Single(p => p.Name == "the village");
        Assert.Equal(BattalionTaskKind.Reserve, bn.Tasks[third].Kind);
        // Nothing happens until the report reaches battalion HQ.
        Run(b, 2f);
        Assert.Equal(BattalionTaskKind.Reserve, bn.Tasks[third].Kind);
        Run(b, 120f);
        Assert.Equal(BattalionTaskKind.Hold, bn.Tasks[third].Kind);
        Assert.Equal(village, bn.Tasks[third].Point);
        Assert.Contains(b.Messages, m => m.Down && m.Group == third.HqGroup && m.Order?.Kind == OrderKind.Hold
            && Vector2.Distance(m.Order.Objective, village.Position) < 1f);
        // 1st Company keeps its own job.
        Assert.Equal(village, bn.Tasks[first].Point);
        // One answer per call for help: no second company is sent for the same report.
        int orders = b.Messages.Count(m => m.Down && m.Order?.Kind == OrderKind.Hold && m.Group.IsCompanyHq && m.SentTime > 10f);
        Run(b, 60f);
        Assert.Equal(orders, b.Messages.Count(m => m.Down && m.Order?.Kind == OrderKind.Hold && m.Group.IsCompanyHq && m.SentTime > 10f));
    }

    [Fact]
    public void WithNobodyToSendHeSaysSo()
    {
        var (b, bn, first) = VillageCallsForHelp();
        // His reserve and his other company are both committed to a counterattack elsewhere.
        var farm = b.KeyPoints.Single(p => p.Name == "the farm");
        foreach (var name in new[] { "2nd Company", "3rd Company" })
            bn.Tasks[Co(b, name)] = new BattalionTask { Kind = BattalionTaskKind.Counterattack, Point = farm, Issued = b.Time };
        Run(b, 120f);
        Assert.DoesNotContain(b.Messages, m => m.Down && m.Order?.Kind == OrderKind.Hold && m.Group.IsCompanyHq && m.SentTime > 10f);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("1st Company is hard pressed") && e.Text.Contains("Nobody to send"));
    }

    [Fact]
    public void AnOldCallForHelpIsNotActedOn()
    {
        var (b, bn, first) = VillageCallsForHelp();
        b.Rules.Battalion.HelpFresh = 0f;
        Run(b, 120f);
        Assert.Equal(BattalionTaskKind.Reserve, bn.Tasks[Co(b, "3rd Company")].Kind);
    }
}
