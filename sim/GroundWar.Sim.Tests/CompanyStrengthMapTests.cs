using System.Numerics;
using GroundWar.Sim.AI;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Company commanders use the strength map too (docs/systems/strength-map.md, "Company commanders").</summary>
public class CompanyStrengthMapTests
{
    private static Battle Farm(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/farmhouse.json", seed);

    private static (Company C, Vector2 Objective, List<Soldier> Red) Setup(Battle b)
    {
        var c = b.Companies.First(x => x.Side == Side.Blue);
        var red = b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank && !s.Weapon.IsMachineGun).Take(8).ToList();
        var objective = new Vector2(red.Average(s => s.Position.X), red.Average(s => s.Position.Y));
        return (c, objective, red);
    }

    [Fact]
    public void HisReportsBecomeGroupsConfirmedOrSuspected()
    {
        var b = Farm();
        var (c, obj, red) = Setup(b);
        foreach (var e in red.Take(4)) c.Knowledge.Report(e, obj + new Vector2(e.Id % 5, 0), b.Time, 1f);
        foreach (var e in red.Skip(4)) c.Knowledge.Report(e, obj + new Vector2(300, e.Id % 5), b.Time, b.Rules.Hearing.Confidence);
        new CompanyCommander(b).UpdatePicture(c);
        Assert.Equal(2, c.EnemyGroups.Count);
        Assert.Contains(c.EnemyGroups, g => g.Confirmed && g.Men == 4);
        Assert.Contains(c.EnemyGroups, g => !g.Confirmed && g.Men == 4);
    }

    private static float FireAt(Battle b, Company c, Vector2 obj) =>
        new CompanyCommander(b).FireAtObjectiveForTest(c, new Order { Kind = OrderKind.Attack, Objective = obj, Radius = 25f });

    [Fact]
    public void HeardEnemyAtTheObjectiveWeighsLessThanSeenEnemy()
    {
        float Fire(float confidence)
        {
            var b = Farm();
            var (c, obj, _) = Setup(b);
            c.EnemyGroups.Clear();
            c.Knowledge.Expire(b.Time + 1e6f, 0f);
            // Plenty of them, more than he would assume is there anyway.
            foreach (var e in b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank).Take(20))
                c.Knowledge.Report(e, obj + new Vector2(e.Id % 7 * 3, 0), b.Time, confidence);
            return FireAt(b, c, obj);
        }
        float seen = Fire(1f), heard = Fire(0.3f);
        Assert.True(heard < seen, $"heard {heard} seen {seen}");
    }

    [Fact]
    public void HeRemembersAGroupAfterTheReportsGoStale()
    {
        var b = Farm();
        var (c, obj, _) = Setup(b);
        c.Knowledge.Expire(b.Time + 1e6f, 0f);
        c.EnemyGroups.Clear();
        float none = FireAt(b, c, obj);
        c.EnemyGroups.Add(new EnemyGroup { Centre = obj, Men = 20, Strength = 30, Mgs = 5, LastSeen = b.Time, Confirmed = true });
        float remembered = FireAt(b, c, obj);
        Assert.True(remembered > none, $"remembered {remembered} none {none}");
    }
}
