using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The battalion commander gives his machine-gun sections and spare tanks to companies himself.
/// See docs/systems/attaching-support.md.</summary>
public class AttachSupportTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static Battle Rail(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/rail_battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static void RunUntil(Battle b, Func<bool> done, float limit = 300f)
    {
        float end = b.Time + limit;
        while (!done() && b.Time < end) b.Step();
        Assert.True(done(), "timed out waiting");
    }

    [Fact]
    public void AnAttackerGivesAMachineGunSectionToEachAttackAndItGetsAPartInThePlan()
    {
        var b = Rail();
        b.PlayerHandOver(true);
        var bn = b.BattalionOf(Side.Blue)!;
        RunUntil(b, () => bn.SupportSent.Count >= 2, 60f);
        // Two attacks (a bold commander opens two), one section each, to a company that is attacking.
        var sent = bn.SupportSent.ToList();
        Assert.All(sent, kv => Assert.True(kv.Key.IsAsset && kv.Key.Mortars == null));
        Assert.All(sent, kv => Assert.Equal(BattalionTaskKind.Attack, bn.Tasks[kv.Value].Kind));
        Assert.Equal(2, sent.Select(kv => bn.Tasks[kv.Value].Point).Distinct().Count());
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("Gives MG Section"));
        // The tank platoon is still on its train, and the scenario has orders for it: he leaves it alone.
        Assert.DoesNotContain(sent, kv => kv.Key.IsVehicles);

        // The order travels like any order. Once the section has joined, it has a part in the company's plan.
        var (mg, co) = (sent[0].Key, sent[0].Value);
        Assert.Null(mg.Company);
        RunUntil(b, () => mg.Company == co, 600f);
        Assert.Contains(mg, co.Squads);
        RunUntil(b, () => co.Plan != null && co.Plan.Phases.Any(p => p.Tasks.Any(t => t.Squad == mg)), 300f);
        // He doesn't send it twice, and doesn't give the company another.
        b.Step();
        Assert.Single(b.Messages, m => m.Down && m.Group == mg && m.Order?.Kind == OrderKind.Attach);
        Assert.Equal(1, co.Squads.Count(g => g.IsAsset));
    }

    [Fact]
    public void WithTheRuleOffHeKeepsThem()
    {
        var b = Rail();
        b.Rules.Battalion.AttachSupport = false;
        b.PlayerHandOver(true);
        Run(b, 60f);
        Assert.Empty(b.BattalionOf(Side.Blue)!.SupportSent);
        Assert.Empty(b.BattalionOf(Side.Red)!.SupportSent);
    }

    [Fact]
    public void ADefenderGivesHisSectionToTheCompanyHoldingTheKeyPointNearestTheEnemy()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Red)!;
        Assert.Equal(Posture.Defend, bn.Posture);
        // Red has no section of his own in this battle: take a squad out of its company and call it one.
        var from = bn.Companies.First(c => bn.Tasks.TryGetValue(c, out var t) && t.Kind == BattalionTaskKind.Reserve);
        var mg = from.Squads.First(g => !g.IsCompanyHq);
        from.Squads.Remove(mg);
        from.Reports.Remove(mg);
        mg.Company = null;
        mg.IsAsset = true;
        RunUntil(b, () => bn.SupportSent.Count > 0, 60f);
        var to = bn.SupportSent[mg];
        var holding = bn.Tasks.Where(kv => kv.Value.Kind == BattalionTaskKind.Hold && kv.Value.Point != null)
            .OrderBy(kv => Vector2.Distance(kv.Value.Point!.Position, bn.EnemyHq.Position)).First().Key;
        Assert.Equal(holding, to);
        RunUntil(b, () => mg.Company == to, 600f);
        // It gets a post in the company's defence.
        RunUntil(b, () => to.Plan != null && to.Plan.Phases.Any(p => p.Tasks.Any(t => t.Squad == mg)), 300f);
    }
}
