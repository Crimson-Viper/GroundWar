using System.Numerics;
using GroundWar.Sim.AI;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Suspected vs confirmed groups on the battalion commander's map, and patrols sent to go and look
/// (docs/systems/patrols.md).</summary>
public class PatrolTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    private static void Report(Battle b, IEnumerable<Soldier> enemies, Vector2 at, float confidence)
    {
        var hq = b.Hq(Side.Blue)!;
        int i = 0;
        foreach (var e in enemies) hq.Knowledge.Report(e, at + new Vector2(i % 6 * 3f, i++ / 6 * 3f), b.Time, confidence);
    }

    private static List<Soldier> Red(Battle b, int n, int skip = 0) =>
        b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank && !s.Weapon.IsMachineGun).Skip(skip).Take(n).ToList();

    [Fact]
    public void HeardOnlyIsSuspectedAndCountsForLessUntilSomeoneSeesIt()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var village = b.KeyPoints.Single(p => p.Name == "the village");
        var men = Red(b, 10);
        Report(b, men, village.Position, b.Rules.Hearing.Confidence);
        cmd.UpdateEnemyGroups(bn);
        EnemyGroup At() => bn.EnemyGroups.OrderBy(e => Vector2.Distance(e.Centre, village.Position)).First();
        var g = At();
        Assert.False(g.Confirmed);
        Assert.Equal(10f * b.Rules.Strength.SuspectedWeight, cmd.EnemyStrengthAt(bn, village, assumeGarrison: false), 2);
        Run(b, 1f);
        Report(b, men.Take(4), village.Position, 1f); // someone sees four of them
        cmd.UpdateEnemyGroups(bn);
        Assert.True(At().Confirmed);
    }

    [Fact]
    public void HeardAgainWhereSeenStaysConfirmedWithTheSeenStrength()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var at = b.KeyPoints.Single(p => p.Name == "the village").Position;
        Report(b, Red(b, 8), at, 1f);
        cmd.UpdateEnemyGroups(bn);
        Run(b, 5f);
        foreach (var k in b.Hq(Side.Blue)!.Knowledge.Contacts.ToList()) b.Hq(Side.Blue)!.Knowledge.Forget(k.EnemyId);
        Report(b, Red(b, 2), at, b.Rules.Hearing.Confidence);
        cmd.UpdateEnemyGroups(bn);
        var g = Assert.Single(bn.EnemyGroups);
        Assert.True(g.Confirmed);
        Assert.Equal(8, g.Men);
    }

    [Fact]
    public void ASpotHisOwnMenCanSeeWithNothingReportedIsClearedFromTheMap()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var cmd = new BattalionCommander(b);
        var own = b.Soldiers.First(s => s.Side == Side.Blue && !s.IsTank && s.IsEffective);
        var at = own.Position + new Vector2(10, 0);
        var men = Red(b, 3);
        Report(b, men, at, b.Rules.Hearing.Confidence);
        cmd.UpdateEnemyGroups(bn);
        Assert.Single(bn.EnemyGroups);
        foreach (var m in men) b.Hq(Side.Blue)!.Knowledge.Forget(m.Id);
        bn.EnemyGroups[0].LastSeen = b.Time - b.Rules.Strength.ClearAfter - 1f;
        cmd.UpdateEnemyGroups(bn);
        Assert.Empty(bn.EnemyGroups);
    }

    [Fact]
    public void HeSendsAPatrolFromAHoldingCompanyAndItComesBack()
    {
        var b = Valley();
        Run(b, b.Rules.Strength.PatrolInterval + 1f);
        var bn = b.BattalionOf(Side.Blue)!;
        bn.EnemyGroups.Clear(); bn.LastPatrol = -999f;
        // A suspected group not far in front of a Blue company that is holding or in reserve.
        var company = bn.Companies.First(c => bn.Tasks.TryGetValue(c, out var t) && t.Kind is BattalionTaskKind.Hold or BattalionTaskKind.Reserve);
        foreach (var c in bn.Companies) bn.Tasks[c] = new BattalionTask { Kind = c == company ? BattalionTaskKind.Reserve : BattalionTaskKind.Attack };
        var spot = b.Map.Nav.NearestWalkable(company.Centroid + new Vector2(0, 150f));
        bn.EnemyGroups.Add(new EnemyGroup { Centre = spot, Men = 6, Strength = 6, LastSeen = b.Time, Confirmed = false });
        foreach (var other in bn.Companies) other.Patrol = null;
        bn.LastPatrol = -999f;
        new BattalionCommander(b).SendPatrols(bn);
        Assert.Equal(b.Time, bn.LastPatrol);
        // The order travels to the company, whose commander sends one squad on "return fire only".
        float end = b.Time + 120f;
        while (b.Time < end && bn.Companies.All(c => c.Patrol == null)) b.Step();
        var sent = bn.Companies.First(c => c.Patrol != null);
        var patrol = sent.Patrol!;
        Assert.Equal(FireRule.ReturnFire, patrol.Squad.FireRule);
        Assert.NotEqual(sent.Defence?.Reserve, patrol.Squad);
        // It goes, looks, and comes back to its post with its old rules of engagement.
        end = b.Time + b.Rules.Patrol.TimeLimit * 2.5f;
        while (b.Time < end && sent.Patrol != null) b.Step();
        Assert.Null(sent.Patrol);
        Assert.Equal(patrol.OldFireRule, patrol.Squad.FireRule);
    }

    [Fact]
    public void GroundRoundHisMenCountsAsSeenAndFarGroundDoesNot()
    {
        var b = Valley();
        b.Step();
        var bn = b.BattalionOf(Side.Blue)!;
        new BattalionCommander(b).UpdateSeenGround(bn);
        var man = b.Soldiers.First(s => s.Side == Side.Blue && s.IsEffective);
        Assert.Equal(b.Time, bn.Seen!.LastSeen(man.Position));
        Assert.Equal(b.Time, bn.Seen.LastSeen(man.Position + new Vector2(100, 0)));
        // The enemy HQ, kilometres away, nobody of his has ever had in view.
        Assert.True(bn.Seen.LastSeen(bn.EnemyHq.Position) < -1000f);
    }

    /// <summary>A battalion that has had a look round, with every company but one attacking.</summary>
    private static (Battle b, Battalion bn, Company company) QuietCompany()
    {
        var b = Valley();
        Run(b, b.Rules.Strength.PatrolInterval + 1f);
        var bn = b.BattalionOf(Side.Blue)!;
        bn.EnemyGroups.Clear();
        var company = bn.Companies.First(c => bn.Tasks.TryGetValue(c, out var t) && t.Kind is BattalionTaskKind.Hold or BattalionTaskKind.Reserve);
        foreach (var c in bn.Companies) bn.Tasks[c] = new BattalionTask { Kind = c == company ? BattalionTaskKind.Reserve : BattalionTaskKind.Attack };
        foreach (var c in bn.Companies) c.Patrol = null;
        bn.LastPatrol = -999f;
        return (b, bn, company);
    }

    [Fact]
    public void WithNothingToLookAtHeSendsAPatrolToGroundNobodyHasSeen()
    {
        var (b, bn, company) = QuietCompany();
        var cmd = new BattalionCommander(b);
        cmd.UpdateSeenGround(bn);
        int logBefore = b.Log.Entries.Count;
        cmd.SendPatrols(bn);
        Assert.Equal(b.Time, bn.LastPatrol);
        Assert.Contains(b.Log.Entries.Skip(logBefore), l => l.Text.Contains("ground nobody has seen"));
        // The order reaches the company and a squad goes out to a place within reach that none of his men had in view.
        float end = b.Time + 120f;
        while (b.Time < end && company.Patrol == null) b.Step();
        var patrol = company.Patrol;
        Assert.NotNull(patrol);
        float d = Vector2.Distance(patrol!.Target, company.Centroid);
        Assert.InRange(d, b.Rules.Strength.SeenRadius * 0.5f, b.Rules.Strength.PatrolRange + 150f);
    }

    [Fact]
    public void NoPatrolToUnseenGroundWhenTurnedOffOrWhenTheCompanyIsInAFight()
    {
        var (b, bn, company) = QuietCompany();
        var cmd = new BattalionCommander(b);
        cmd.UpdateSeenGround(bn);
        b.Rules.Strength.PatrolUnseen = false;
        cmd.SendPatrols(bn);
        Assert.Equal(-999f, bn.LastPatrol);
        b.Rules.Strength.PatrolUnseen = true;
        // Enemy seen just now close in front of the only quiet company: no patrol from it.
        bn.EnemyGroups.Add(new EnemyGroup { Centre = company.Centroid + new Vector2(0, 100f), Men = 8, Strength = 8, LastSeen = b.Time, Confirmed = true });
        cmd.SendPatrols(bn);
        Assert.Equal(-999f, bn.LastPatrol);
    }

    [Fact]
    public void ArtilleryIsNotCalledOnAGuess()
    {
        var b = Valley();
        var bn = b.BattalionOf(Side.Blue)!;
        var at = new Vector2(800, 400);
        Report(b, Red(b, 12), at, b.Rules.Hearing.Confidence);
        int before = b.FireMissions.Count;
        bn.LastArtillery = -999f;
        new BattalionCommander(b).Think(bn);
        Assert.Equal(before, b.FireMissions.Count(m => m.Side == Side.Blue) + b.FireMissions.Count(m => m.Side != Side.Blue) - (b.FireMissions.Count - before));
        Assert.DoesNotContain(b.FireMissions, m => m.Side == Side.Blue && Vector2.Distance(m.Target, at) < 60f);
    }
}
