using System.Numerics;
using GroundWar.Sim.AI;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>The battalion commander's strength map and attack thresholds. See docs/systems/strength-map.md.</summary>
public class StrengthMapTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static KeyPoint Point(Battle b, string name) => b.KeyPoints.Single(p => p.Name == name);

    /// <summary>Blue's HQ hears of these Red soldiers at this spot, now.</summary>
    private static void Seen(Battle b, IEnumerable<Soldier> enemies, Vector2 at)
    {
        var hq = b.Hq(Side.Blue)!;
        int i = 0;
        foreach (var e in enemies) hq.Knowledge.Report(e, at + new Vector2(i % 6 * 3f, i++ / 6 * 3f), b.Time, 1f);
    }

    private static List<Soldier> Red(Battle b, int n, bool mgs = false) =>
        b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank && s.Weapon.IsMachineGun == mgs).Take(n).ToList();

    [Fact]
    public void SightingsCloseTogetherAreOneGroupAndMachineGunsCountForMore()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        Seen(b, Red(b, 6), new Vector2(480, 170));
        Seen(b, Red(b, 2, mgs: true), new Vector2(490, 175));
        Seen(b, Red(b, 12).Skip(6).Take(4), new Vector2(800, 400));
        cmd.UpdateEnemyGroups(bn);
        Assert.Equal(2, bn.EnemyGroups.Count);
        var village = bn.EnemyGroups.OrderBy(g => Vector2.Distance(g.Centre, new Vector2(480, 170))).First();
        Assert.Equal(8, village.Men);
        Assert.Equal(2, village.Mgs);
        Assert.Equal(6 + 2 * b.Rules.Strength.MachineGunWeight, village.Strength, 2);
    }

    [Fact]
    public void AGroupIsRememberedAfterTheSightingsGoStaleThenFades()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var men = Red(b, 5);
        Seen(b, men, new Vector2(480, 170));
        cmd.UpdateEnemyGroups(bn);
        foreach (var m in men) b.Hq(Side.Blue)!.Knowledge.Forget(m.Id); // HQ has forgotten the sightings...
        cmd.UpdateEnemyGroups(bn);
        Assert.Single(bn.EnemyGroups); // ...but the commander still has the group on his map
        bn.EnemyGroups[0].LastSeen = b.Time - b.Rules.Strength.GroupMemory - 1f;
        cmd.UpdateEnemyGroups(bn);
        Assert.Empty(bn.EnemyGroups);
    }

    [Fact]
    public void AnEnemyHeldPlaceIsAssumedToHaveAGarrisonUntilHeKnowsBetter()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var village = Point(b, "the village");
        bn.Held[village] = Side.Red;
        Assert.Equal(b.Rules.Strength.AssumedGarrison, cmd.EnemyStrengthAt(bn, village), 1);
        Assert.Equal(0f, cmd.EnemyStrengthAt(bn, village, assumeGarrison: false));
        Seen(b, Red(b, 30), village.Position);
        cmd.UpdateEnemyGroups(bn);
        Assert.Equal(30f, cmd.EnemyStrengthAt(bn, village), 1);
    }

    [Fact]
    public void EachFailedAttackRaisesTheThresholdThere()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var village = Point(b, "the village");
        float first = cmd.Threshold(bn, village);
        cmd.CountFailure(bn, village);
        cmd.CountFailure(bn, village);
        Assert.Equal(first * (1f + 2f * b.Rules.Strength.FailureStep), cmd.Threshold(bn, village), 3);
        Assert.Equal(first, cmd.Threshold(bn, Point(b, "the farm")), 3);
    }

    [Fact]
    public void HeWaitsWhenTheOddsAreShort()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        Run(b, 1f);
        // Every Red man is reported at the village: far more than Blue's battalion can take on at 2 to 1.
        Seen(b, b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank), Point(b, "the village").Position);
        b.PlayerHandOver(true);
        bn.NextThink = b.Time;
        Run(b, 0.2f);
        Assert.DoesNotContain(bn.Tasks.Values, t => t.Kind == BattalionTaskKind.Attack && t.Point?.Name == "the village");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("Not strong enough to attack the village"));
    }

    [Fact]
    public void AnAttackWhoseOddsTurnIsCalledOff()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var village = Point(b, "the village");
        var a = b.Companies.Single(c => c.Name == "A Company");
        bn.Tasks[a] = new BattalionTask { Kind = BattalionTaskKind.Attack, Point = village, Issued = b.Time - 300f };
        bn.NewsOf(a).Strength = 8; // A Company has reported it is down to 8 men...
        Seen(b, Red(b, 40), village.Position); // ...and 40 enemy are known at the village (his guns and mortars don't make up the difference)
        cmd.UpdateEnemyGroups(bn);
        cmd.CheckOdds(bn);
        Assert.Equal(BattalionTaskKind.Hold, bn.Tasks[a].Kind);
        Assert.Equal(1, bn.Failures[village]);
        Assert.Contains(b.Messages, m => m.Down && m.Order?.Kind == OrderKind.FallBack);
    }
}
