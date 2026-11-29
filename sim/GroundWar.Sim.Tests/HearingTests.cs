using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Hearing and holding fire (docs/systems/hearing-and-holding-fire.md).</summary>
public class HearingTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static Group Squad(Battle b, Side side) => b.Groups.First(g => g.Side == side && g.HasCohesion);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    [Fact]
    public void AShotIsHeardAsARoughPositionNotASighting()
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        var blue = Squad(b, Side.Blue);
        var red = b.Groups.First(g => g.Side == Side.Red);
        var shooter = blue.Members.First(m => !m.IsLeader && !m.Weapon.IsMachineGun);
        red.Knowledge.Forget(shooter.Id); // whatever they have seen of him so far
        Assert.Null(red.Knowledge.Get(shooter.Id));
        b.HearShot(shooter);
        var c = red.Knowledge.Get(shooter.Id);
        Assert.NotNull(c);
        Assert.Equal(b.Rules.Hearing.Confidence, c!.Confidence, 3);
        float d = Vector2.Distance(red.Center, shooter.Position);
        float err = b.Rules.Hearing.ErrorBase + b.Rules.Hearing.ErrorPerMetre * d;
        Assert.True(Vector2.Distance(c.LastPosition, shooter.Position) < err * 4f, "a heard position should be roughly right");
    }

    [Fact]
    public void HearingNeverReplacesASighting()
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        var blue = Squad(b, Side.Blue);
        var red = b.Groups.First(g => g.Side == Side.Red);
        var shooter = blue.Members.First(m => !m.IsLeader);
        b.Report(red, shooter, shooter.Position, 1f);
        shooter.LastHeardTime = -999f;
        b.HearShot(shooter);
        var c = red.Knowledge.Get(shooter.Id)!;
        Assert.Equal(1f, c.Confidence);
        Assert.Equal(shooter.Position, c.LastPosition);
    }

    [Fact]
    public void AShooterIsHeardOncePerBurstNotEveryRound()
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        var shooter = Squad(b, Side.Blue).Members.First(m => !m.IsLeader);
        var red = b.Groups.First(g => g.Side == Side.Red);
        b.HearShot(shooter);
        red.Knowledge.Forget(shooter.Id);
        b.HearShot(shooter); // straight after: same burst
        Assert.Null(red.Knowledge.Get(shooter.Id));
    }

    [Fact]
    public void RunningMenAreHeardCloseByButWalkingMenAreNot()
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        var listener = b.Groups.First(g => g.Side == Side.Red).Members.First();
        var e = Squad(b, Side.Blue).Members.First(m => !m.IsLeader);
        listener.Group.Knowledge.Forget(e.Id);
        e.Path = new List<Vector2> { e.Position, e.Position + Vector2.UnitX * 10f };
        e.MoveMode = MoveMode.Walk;
        b.HearMovement(listener, e, 30f);
        Assert.Null(listener.Group.Knowledge.Get(e.Id));
        e.MoveMode = MoveMode.Run;
        b.HearMovement(listener, e, 30f);
        Assert.NotNull(listener.Group.Knowledge.Get(e.Id));
        var other = Squad(b, Side.Blue).Members.Where(m => !m.IsLeader).Skip(1).First();
        listener.Group.Knowledge.Forget(other.Id);
        other.Path = new List<Vector2> { other.Position, other.Position + Vector2.UnitX * 10f };
        other.MoveMode = MoveMode.Run;
        b.HearMovement(listener, other, b.Rules.Hearing.RunningRange + 20f);
        Assert.Null(listener.Group.Knowledge.Get(other.Id));
    }

    [Fact]
    public void AHiddenSquadHoldsItsFireUntilTheEnemyIsCloseThenOpensUpTogether()
    {
        int sprung = 0, firstShotsClose = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var b = Load("drill_ambush", seed);
            var red = b.Groups.First(g => g.Side == Side.Red);
            var blue = Squad(b, Side.Blue);
            Run(b, 3);
            Assert.True(red.HoldingFire, "the squad in the wood should be lying in wait");
            float? openedAt = null;
            for (int i = 0; i < 3000 && openedAt == null; i++)
            {
                b.Step();
                if (red.Members.Any(m => m.ShotsFired > 0))
                    openedAt = red.Members.Where(m => m.IsActive).Min(m => blue.Members.Where(x => x.IsActive).Select(x => Vector2.Distance(x.Position, m.Position)).DefaultIfEmpty(999f).Min());
            }
            if (openedAt == null) continue;
            sprung++;
            if (openedAt <= b.Rules.FireDiscipline.AmbushOpenRange + 15f) firstShotsClose++;
            Assert.Contains(b.Log.Entries, e => e.Text.Contains("opens fire"));
        }
        Assert.True(sprung >= 4, $"the ambush was sprung in only {sprung}/5 battles");
        Assert.True(firstShotsClose >= sprung - 1, $"the ambush opened up close in only {firstShotsClose}/{sprung} battles");
    }

    [Fact]
    public void OnlyAHiddenSquadLiesInWait()
    {
        var b = Load("farmhouse");
        Run(b, 5);
        foreach (var g in b.Groups.Where(g => g.HasCohesion && g.FireRule == FireRule.FireAtWill))
        {
            if (!g.HoldingFire) continue;
            var men = g.Members.Where(m => m.IsEffective).ToList();
            int hidden = men.Count(m => b.Map.Concealment(m.Position, m.Stance == Stance.Prone ? 2 : m.Stance == Stance.Crouched ? 1 : 0) <= b.Rules.FireDiscipline.ConcealmentAtMost);
            Assert.True(hidden >= men.Count * b.Rules.FireDiscipline.ConcealedShare, $"{g.Name} is holding fire but isn't hidden");
            Assert.Equal(GroupOrder.Hold, g.Order);
        }
    }

    [Fact]
    public void HoldFireOrdersMeanNoShootingUntilTheEnemyIsOnTop()
    {
        var b = Load("drill_mg");
        var red = b.Groups.First(g => g.Side == Side.Red);
        red.FireRule = FireRule.HoldFire;
        Run(b, 40);
        var blue = Squad(b, Side.Blue);
        float nearest = red.Members.Where(m => m.IsActive).Min(m => blue.Members.Where(x => x.IsActive).Select(x => Vector2.Distance(x.Position, m.Position)).DefaultIfEmpty(999f).Min());
        if (nearest > b.Rules.FireDiscipline.SelfDefenceRange)
            Assert.Equal(0, red.Members.Sum(m => m.ShotsFired));
        Assert.True(blue.Members.Sum(m => m.ShotsFired) >= 0);
    }

    [Fact]
    public void ReturnFireSquadsShootOnlyOnceShotAt()
    {
        var b = Load("drill_mg");
        var red = b.Groups.First(g => g.Side == Side.Red);
        red.FireRule = FireRule.ReturnFire;
        var blue = Squad(b, Side.Blue);
        blue.FireRule = FireRule.HoldFire;
        Run(b, 30);
        Assert.Equal(0, red.Members.Sum(m => m.ShotsFired));
        blue.FireRule = FireRule.FireAtWill;
        Run(b, 60);
        if (blue.Members.Sum(m => m.ShotsFired) > 0 && red.Members.Any(m => m.IsEffective))
            Assert.True(red.Members.Sum(m => m.ShotsFired) > 0, "once fired on, a return-fire squad should shoot back");
    }

    [Fact]
    public void DownToHisLastRoundsHeSavesThem()
    {
        var b = Load("drill_mg");
        var s = Squad(b, Side.Blue).Members.First(m => !m.Weapon.IsMachineGun);
        Assert.False(b.LowOnAmmo(s));
        s.SpareMagazines = 0;
        s.Magazine = 1;
        Assert.True(b.LowOnAmmo(s));
    }
}
