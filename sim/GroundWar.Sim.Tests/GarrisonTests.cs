using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Garrisons left in key points, and every battalion commander guarding his own HQ.
/// See docs/systems/garrisons-and-hq-guard.md.</summary>
public class GarrisonTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static Company Co(Battle b, string name) => b.Companies.Single(c => c.Name == name);

    private static void PutSquadAt(Group g, Vector2 at)
    {
        g.Order = GroupOrder.Hold;
        g.HoldPosition = g.Objective = at;
        foreach (var s in g.Members) { s.Position = at; s.TaskPosition = at; }
    }

    [Fact]
    public void ACompanyToldToLeaveAGarrisonLeavesOneSquadBehind()
    {
        var b = Valley();
        b.Rules.Battalion.GarrisonMinSquads = 3; // the valley's companies have four squads
        var a = Co(b, "A Company");
        var before = a.Squads.ToList();
        var here = a.Centroid;
        b.SendOrder(a, new Order { Kind = OrderKind.Attack, Objective = new Vector2(480, 170), Radius = 25f, Garrison = here });
        // Nothing happens until the order reaches the company commander.
        Run(b, 2f);
        Assert.DoesNotContain(b.Groups, g => g.IsGarrison);
        Run(b, 100f);
        var left = Assert.Single(b.Groups, g => g.IsGarrison);
        Assert.Null(left.Company);
        Assert.DoesNotContain(left, a.Squads);
        Assert.Contains(left, before);
        Assert.Equal(before.Count - 1, a.Squads.Count(before.Contains));
        Assert.Equal(GroupOrder.Hold, left.Order);
        Assert.True(Vector2.Distance(left.HoldPosition, here) < 1f);
        // The rest of the company gets on with the attack; the squad left behind has no part in the plan.
        Assert.DoesNotContain(a.Options.SelectMany(o => o.Phases).SelectMany(p => p.Tasks), t => t.Squad == left);
    }

    [Fact]
    public void ACompanyWithFewSquadsKeepsThemAll()
    {
        var b = Valley(); // default rule: five steady rifle squads before one is left behind
        var a = Co(b, "A Company");
        b.SendOrder(a, new Order { Kind = OrderKind.Attack, Objective = new Vector2(480, 170), Radius = 25f, Garrison = a.Centroid });
        Run(b, 100f);
        Assert.DoesNotContain(b.Groups, g => g.IsGarrison);
    }

    [Fact]
    public void BattalionTellsACompanyLeavingAKeyPointToGarrisonItAndThePlaceStaysHis()
    {
        var b = Valley();
        b.Rules.Battalion.GarrisonMinSquads = 3;
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        Run(b, 10f);
        var village = b.KeyPoints.Single(p => p.Name == "the village");
        var a = Co(b, "A Company");
        // As if A Company had taken the village and held it: battalion now sends it on to the next place.
        bn.Held[village] = Side.Blue;
        foreach (var c in bn.Companies.Where(c => bn.Tasks[c].Kind == BattalionTaskKind.Attack))
            bn.Tasks[c] = new BattalionTask { Kind = BattalionTaskKind.Hold, Point = c == a ? village : null, Issued = b.Time };
        bn.NextThink = b.Time;
        b.Step();
        Assert.Equal(BattalionTaskKind.Attack, bn.Tasks[a].Kind);
        var order = b.Messages.Last(m => m.Down && m.Group == a.HqGroup && m.Order?.Kind == OrderKind.Attack).Order!;
        Assert.Equal(village.Position, order.Garrison);
        Run(b, 100f);
        Assert.True(bn.Garrisons.TryGetValue(village, out var garrison));
        Assert.True(garrison!.IsGarrison);
        // Enemy seen at the village: with the garrison there, it is still his.
        PutSquadAt(garrison, village.Position);
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Red).Take(3))
            b.Hq(Side.Blue)!.Knowledge.Report(s, village.Position, b.Time, 1f);
        bn.NextThink = b.Time;
        b.Step();
        Assert.Equal(Side.Blue, bn.Held[village]);
        // The garrison wiped out: the village has fallen.
        foreach (var s in garrison.Members) s.Status = SoldierStatus.Dead;
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Red).Take(3))
            b.Hq(Side.Blue)!.Knowledge.Report(s, village.Position, b.Time, 1f);
        bn.NextThink = b.Time;
        b.Step();
        Assert.Equal(Side.Red, bn.Held[village]);
    }

    [Fact]
    public void AnAttackerSendsHisReserveBackToGuardHisHqAndFreesItWhenItIsQuiet()
    {
        var b = Valley();
        b.Rules.Battalion.HqGuardStandDown = 60f;
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        Assert.Equal(Posture.Attack, bn.Posture);
        Run(b, 10f);
        var c = Co(b, "C Company");
        Assert.Equal(BattalionTaskKind.Reserve, bn.Tasks[c].Kind);
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Red).Take(4))
            b.Hq(Side.Blue)!.Knowledge.Report(s, bn.OwnHq.Position + new Vector2(120f, 0f), b.Time, 1f);
        bn.NextThink = b.Time;
        b.Step();
        Assert.Equal(bn.OwnHq, bn.Tasks[c].Point);
        Assert.True(bn.Tasks[c].WasReserve);
        Assert.Contains(b.Messages, m => m.Down && m.Group == c.HqGroup && m.Order?.Kind == OrderKind.Hold
            && Vector2.Distance(m.Order.Objective, bn.OwnHq.Position) < 1f);
        // No enemy near the HQ for a while (HQ forgets the sightings after two minutes): the company is his reserve again.
        Run(b, 260f);
        Assert.Equal(BattalionTaskKind.Reserve, bn.Tasks[c].Kind);
    }

    [Fact]
    public void WithNobodyFreeHeCallsACompanyOffItsAttackToSaveHisHq()
    {
        var b = Valley();
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        Run(b, 10f);
        // His reserve is already committed elsewhere.
        var village = b.KeyPoints.Single(p => p.Name == "the village");
        bn.Tasks[Co(b, "C Company")] = new BattalionTask { Kind = BattalionTaskKind.Attack, Point = village, Issued = b.Time };
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Red).Take(4))
            b.Hq(Side.Blue)!.Knowledge.Report(s, bn.OwnHq.Position + new Vector2(120f, 0f), b.Time, 1f);
        bn.NextThink = b.Time;
        b.Step();
        var guard = Assert.Single(bn.Tasks, kv => kv.Value.Point == bn.OwnHq);
        Assert.False(guard.Value.WasReserve);
    }
}
