using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Surrender and running to the rear (Core AI Spec open question 1, docs/systems/surrender.md).</summary>
public class SurrenderTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    /// <summary>A Blue rifleman pinned in the open, out of ammunition, with a Red man <paramref name="range"/> m off
    /// who can see him.</summary>
    private static (Battle b, Soldier me, Soldier enemy) Cornered(float range)
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        b.Rules.Surrender.ChancePerThink = 1f;
        var me = b.Soldiers.First(m => m.Side == Side.Blue && m.IsActive && !m.IsLeader && !m.Weapon.IsMachineGun);
        var enemy = b.Soldiers.First(m => m.Side == Side.Red && m.IsActive && !m.IsTank);
        enemy.Position = me.Position + new Vector2(range, 0f);
        me.VisibleEnemies.Clear(); me.VisibleEnemies.Add(enemy);
        enemy.VisibleEnemies.Clear(); enemy.VisibleEnemies.Add(me);
        me.Magazine = 0; me.SpareMagazines = 0;
        me.MoraleState = MoraleState.Pinned;
        me.Danger = 200f; me.Tolerance = 50f;
        me.Suppression = 90f;
        return (b, me, enemy);
    }

    [Fact]
    public void ACorneredManWithNoWayOutSurrenders()
    {
        var (b, me, enemy) = Cornered(15f);
        b.SoldierBrain.Think(me);
        Assert.Equal(SoldierStatus.Surrendered, me.Status);
        Assert.False(me.IsActive);
        Assert.Equal(1, b.Surrenders);
        Assert.Contains(enemy.Label, me.Thought);
    }

    [Fact]
    public void NotWhenTheEnemyIsFarOrCantSeeHim()
    {
        var (b, me, _) = Cornered(80f);
        b.SoldierBrain.Think(me);
        Assert.Equal(SoldierStatus.Active, me.Status);

        var (b2, me2, enemy2) = Cornered(15f);
        enemy2.VisibleEnemies.Clear(); // the enemy hasn't seen him: he can still hope to slip away
        b2.SoldierBrain.Think(me2);
        Assert.Equal(SoldierStatus.Active, me2.Status);
    }

    [Fact]
    public void NotWhenTurnedOff()
    {
        var (b, me, _) = Cornered(15f);
        b.Rules.Surrender.Enabled = false;
        b.SoldierBrain.Think(me);
        Assert.Equal(SoldierStatus.Active, me.Status);
    }

    [Fact]
    public void ABrokenManCaughtGivesHimselfUp()
    {
        var (b, me, _) = Cornered(15f);
        me.Magazine = 5; me.SpareMagazines = 5;
        me.MoraleState = MoraleState.Broken;
        b.SoldierBrain.Think(me);
        Assert.Equal(SoldierStatus.Surrendered, me.Status);
    }

    [Fact]
    public void MenJustAsCorneredGiveUpWithHim()
    {
        var (b, me, enemy) = Cornered(15f);
        var mate = me.Group.Members.First(m => m != me && m.IsActive && !m.IsLeader);
        mate.Position = me.Position + new Vector2(0f, 5f);
        mate.MoraleState = MoraleState.Pinned;
        mate.VisibleEnemies.Clear(); mate.VisibleEnemies.Add(enemy);
        enemy.VisibleEnemies.Add(mate);
        var steady = me.Group.Members.First(m => m != me && m != mate && m.IsActive && !m.IsLeader);
        steady.Position = me.Position + new Vector2(0f, -5f);
        steady.MoraleState = MoraleState.Steady; // not cornered in his own mind: fights on
        b.Hash.Rebuild(b.Soldiers);
        b.SoldierBrain.Think(me);
        Assert.Equal(SoldierStatus.Surrendered, me.Status);
        Assert.Equal(SoldierStatus.Surrendered, mate.Status);
        Assert.Equal(SoldierStatus.Active, steady.Status);
    }

    [Fact]
    public void FarPastHisToleranceWithNoCoverHeRunsForTheRear()
    {
        var (b, me, enemy) = Cornered(60f); // too far to be taken
        me.Magazine = 5; me.SpareMagazines = 5;
        me.Suppression = 40f;
        var rear = me.Group.Rear;
        // Clear every bit of cover round him so there is nothing to crawl or fall back to.
        foreach (var c in b.Map.CoverNear(me.Position, 120f)) c.ClaimedBy = 99999;
        float before = Vector2.Dot(me.Position, rear);
        b.SoldierBrain.Think(me);
        Assert.Equal(SoldierStatus.Active, me.Status);
        Assert.True(me.IsMoving, me.Thought);
        Assert.Contains("rear", me.Thought);
        Assert.True(Vector2.Dot(me.Destination!.Value, rear) > before + 20f);
    }

    [Fact]
    public void InOrdinaryBattlesSomeMenSurrenderAndAreNeverHitAfterwards()
    {
        int surrendered = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            var b = Load("farmhouse", seed);
            var gaveUp = new HashSet<int>();
            for (int i = 0; i < 20000 && b.Result == null; i++)
            {
                b.Step();
                if (i % 50 != 0) continue;
                foreach (var s in b.Soldiers)
                {
                    if (gaveUp.Contains(s.Id)) Assert.Equal(SoldierStatus.Surrendered, s.Status); // nobody shoots a prisoner
                    else if (s.Status == SoldierStatus.Surrendered) gaveUp.Add(s.Id);
                }
            }
            surrendered += b.Surrenders;
            if (surrendered >= 3) break; // seen enough
        }
        Assert.True(surrendered > 0, "nobody surrendered in 12 farmhouse battles");
    }
}
