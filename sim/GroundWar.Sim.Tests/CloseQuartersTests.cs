using System.Numerics;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Cover up close and point-blank threat first (docs/systems/close-quarters.md).</summary>
public class CloseQuartersTests
{
    private static BattleMap Small() => new(TestData.SmallMap(), TestData.Data.Rules.Combat);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    [Fact]
    public void LowWallGivesFullWorthFarOffAndLittleAtPointBlank()
    {
        var map = Small();
        var c = TestData.Data.Rules.Combat;
        var behindWall = new Vector2(51f, 30f);
        float far = map.FireProtectionAt(behindWall, new Vector2(10, 30));
        float mid = map.FireProtectionAt(behindWall, new Vector2(41, 30));
        float close = map.FireProtectionAt(behindWall, new Vector2(48.5f, 30));
        Assert.Equal(c.LowWallProtection, far, 3);
        Assert.True(mid < far && mid > close, $"far {far} mid {mid} close {close}");
        Assert.Equal(c.LowWallProtection * c.PointBlankCoverWorth, close, 3);
        // A burst right by the wall is still stopped by it: blasts don't use the close-range fade.
        Assert.Equal(c.LowWallProtection, map.ProtectionAt(behindWall, new Vector2(48.5f, 30)), 3);
    }

    [Fact]
    public void AFoxholeKeepsMoreOfItsWorthUpCloseThanAWall()
    {
        var c = TestData.Data.Rules.Combat;
        float wall = c.CloseCoverFactor(2f);
        float hole = wall + (1f - wall) * c.FoxholeCloseKeep;
        Assert.True(hole > wall);
        Assert.Equal(1f, c.CloseCoverFactor(c.FullCoverRange), 3);
    }

    [Fact]
    public void HighWallStillHidesAManCompletelyUpClose()
    {
        var map = Small();
        Assert.Equal(1f, map.FireProtectionAt(new Vector2(52, 70), new Vector2(48, 70)));
    }

    [Fact]
    public void AnEnemyAFewMetresAwayIsShotBeforeTheManFiringAtHim()
    {
        var b = Battle.Load(TestData.Source, "scenarios/drill_mg.json", 1);
        Run(b, 0.5f);
        var me = b.Soldiers.First(s => s.Side == Side.Blue && !s.IsTank && !s.Weapon.AntiTankOnly && !s.Weapon.CanHurtArmour);
        var enemies = b.Soldiers.Where(s => s.Side == Side.Red && !s.IsTank).ToList();
        var far = enemies.First(e => e.Weapon.IsMachineGun);
        var near = enemies.First(e => e != far && !e.IsLeader);
        foreach (var f in b.Soldiers.Where(s => s.Side == Side.Blue && s != me)) f.Position = me.Position + new Vector2(0, -200);
        far.Position = me.Position + new Vector2(120, 0);
        near.Position = me.Position + new Vector2(0, 6);
        far.LastFiredTime = b.Time; // the machine gunner is firing at him right now
        b.Hash.Rebuild(b.Soldiers);
        me.VisibleEnemies.Clear();
        me.VisibleEnemies.Add(far);
        Assert.Equal(far, b.SoldierBrain.PickTarget(me));
        me.VisibleEnemies.Add(near);
        Assert.Equal(near, b.SoldierBrain.PickTarget(me));
    }
}
