using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Attacks after a long march: time for the march, not waiting for the last squads, and old reports that
/// cross with a new order. See docs/systems/long-marches.md.</summary>
public class LongMarchTests
{
    private static Battle Farm(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/farmhouse.json", seed);
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static void RunUntil(Battle b, Func<bool> done, float limit = 300f)
    {
        float end = b.Time + limit;
        while (!done() && b.Time < end) b.Step();
        Assert.True(done(), "timed out waiting");
    }

    [Fact]
    public void MovingUpGetsExtraTimeForALongMarchAndNoneForAShortOne()
    {
        var b = Battle.Load(TestData.Source, "scenarios/rail_battalion.json", 1);
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        // B Company is sent to a town about two kilometres away.
        RunUntil(b, () => bn.Companies.Any(c => c.State == CompanyState.Executing && c.Phase?.Kind == PhaseKind.MoveUp), 200f);
        var co = bn.Companies.First(c => c.State == CompanyState.Executing && c.Phase?.Kind == PhaseKind.MoveUp);
        float furthest = co.Phase!.Tasks.Max(t => Vector2.Distance(t.Squad.Centroid, t.Order.Objective));
        Assert.True(furthest > 1000f, $"a long march ({furthest:0} m)");
        Assert.True(co.PhaseMarchAllowance > 600f, $"allowance {co.PhaseMarchAllowance:0} s");

        // The farmhouse company forms up a couple of hundred metres away: no extra time.
        var f = Farm();
        var a = f.Companies.Single(c => c.Name == "A Company");
        RunUntil(f, () => a.State == CompanyState.Executing);
        Assert.Equal(0f, a.PhaseMarchAllowance);
    }

    /// <summary>Hold one squad back on the road while the others reach their places.</summary>
    private static bool GoesOnWithoutTheLastSquad(float stragglerWait)
    {
        var b = Valley();
        b.Rules.Company.StragglerWait = stragglerWait;
        var a = b.Companies.Single(c => c.Name == "A Company");
        b.SendOrder(a, new Order { Kind = OrderKind.Advance, Objective = new Vector2(230, 170), Radius = 30f });
        RunUntil(b, () => a.State == CompanyState.Executing && a.Phase?.Kind == PhaseKind.MoveUp, 200f);
        var phase = a.Phase!;
        var late = phase.Tasks[0].Squad;
        var home = late.Members.Select(m => m.Position).ToList();
        float end = b.Time + 150f;
        while (b.Time < end && a.Phase == phase)
        {
            foreach (var t in phase.Tasks.Skip(1))
                if (t.Squad.LastOrderReceived == t.Order) // once it has its order, it is there at once
                    foreach (var m in t.Squad.Members) m.Position = t.Order.Objective;
            for (int i = 0; i < late.Members.Count; i++) late.Members[i].Position = home[i];
            b.Step();
        }
        return a.Phase != phase;
    }

    [Fact]
    public void WithMostSquadsInPlaceHeGoesOnWithoutTheLastOne()
    {
        Assert.True(GoesOnWithoutTheLastSquad(stragglerWait: 20f));
        Assert.False(GoesOnWithoutTheLastSquad(stragglerWait: 100000f));
    }

    [Fact]
    public void AFailureReportAboutAnOrderHeHasReplacedDoesNotCountAgainstTheNewOne()
    {
        var b = Valley();
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        var a = b.Companies.Single(c => c.Name == "A Company");
        RunUntil(b, () => a.CurrentOrder != null, 200f);
        var village = b.KeyPoints.Single(p => p.Name == "the village");
        var farm = b.KeyPoints.Single(p => p.Name == "the farm");
        Assert.Same(a.CurrentOrder, bn.Tasks[a].Order);

        // Battalion gives A Company a new job; the company's "failed" report about the old one is still on its way.
        var next = new Order { Kind = OrderKind.Attack, Objective = farm.Position, Radius = 25f };
        bn.Tasks[a] = new BattalionTask { Kind = BattalionTaskKind.Attack, Point = farm, Order = next, Issued = b.Time };
        b.SendUp(a, "attack failed", MessageKind.Failed, null, withContacts: false);
        bn.NextThink = b.Time + 1000f; // keep him from re-planning while we watch the report come in
        Run(b, 120f);
        Assert.True(bn.NewsOf(a).FailedAt < bn.Tasks[a].Issued, "the old report is not held against the new order");

        // A failure report about the order he did give counts.
        bn.Tasks[a] = new BattalionTask { Kind = BattalionTaskKind.Attack, Point = village, Order = a.CurrentOrder, Issued = b.Time };
        b.SendUp(a, "attack failed", MessageKind.Failed, null, withContacts: false);
        Run(b, 120f);
        Assert.True(bn.NewsOf(a).FailedAt >= bn.Tasks[a].Issued);
    }
}
