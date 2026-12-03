using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>H-hour: companies sent against a place together assault at the same time. See docs/systems/h-hour.md.</summary>
public class HHourTests
{
    private static Battle Farm(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/farmhouse.json", seed);
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void RunUntil(Battle b, Func<bool> done, float limit = 300f)
    {
        float end = b.Time + limit;
        while (!done() && b.Time < end) b.Step();
        Assert.True(done(), "timed out waiting");
    }

    private static List<Order> FirstAttackOrders(Battle b)
    {
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        RunUntil(b, () => bn.Tasks.Count(kv => kv.Value.Kind == BattalionTaskKind.Attack) >= 2, 60f);
        return bn.Tasks.Values.Where(t => t.Kind == BattalionTaskKind.Attack).Select(t => t.Order!).ToList();
    }

    [Fact]
    public void CompaniesSentInTogetherGetTheSameHHour()
    {
        var b = Valley();
        var orders = FirstAttackOrders(b);
        Assert.Equal(2, orders.Count);
        Assert.Equal(orders[0].Objective, orders[1].Objective);
        Assert.Equal(orders[0].NotBefore, orders[1].NotBefore);
        // Time for the orders, the planning and the march of the one with furthest to go.
        Assert.True(orders[0].NotBefore >= b.Time + b.Rules.Battalion.HHourMargin - 30f, $"H-hour {orders[0].NotBefore:0} at {b.Time:0}");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("H-hour"));
    }

    [Fact]
    public void WithTheRuleOffThereIsNoHHour()
    {
        var b = Valley();
        b.Rules.Battalion.HHour = false;
        Assert.All(FirstAttackOrders(b), o => Assert.Equal(0f, o.NotBefore));
    }

    /// <summary>When A Company first gives covering fire or assaults, with the given H-hour on its order.</summary>
    private static (float Started, bool Waited) AttackStarts(float notBefore)
    {
        var b = Farm();
        var a = b.Companies.Single(c => c.Name == "A Company");
        // The scenario orders the attack at 0:05; the same order again, with an H-hour, replaces it.
        while (b.Time < 6f) b.Step();
        b.SendOrder(a, new Order { Kind = OrderKind.Attack, Objective = new Vector2(299, 152), Radius = 22f, NotBefore = notBefore });
        bool waited = false;
        float end = b.Time + 900f;
        while (b.Time < end && !(a.State == CompanyState.Executing && a.Phase is { Kind: PhaseKind.EstablishFire or PhaseKind.Assault }))
        {
            waited |= a.WaitingForHHour;
            b.Step();
        }
        Assert.True(b.Time < end, "the attack never started");
        return (b.Time, waited);
    }

    [Fact]
    public void ACompanyInPlaceEarlyWaitsForHHour()
    {
        var (asap, waitedAsap) = AttackStarts(0f);
        Assert.False(waitedAsap);
        float hHour = asap + 240f;
        var (held, waited) = AttackStarts(hHour);
        Assert.True(waited, "he says he is in place and waiting");
        // The covering fire starts a little before H-hour so that it is going when the assault is due.
        Assert.InRange(held, hHour - 60f, hHour + 5f);
    }

    [Fact]
    public void ACompanyThatIsLateGoesInAsSoonAsItIsReady()
    {
        var (asap, _) = AttackStarts(0f);
        var (late, waited) = AttackStarts(30f); // H-hour long gone by the time he is in place
        Assert.False(waited);
        Assert.InRange(late, asap - 1f, asap + 1f);
    }
}
