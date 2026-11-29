using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Activity LOD: how much thinking each squad does. See docs/systems/activity-lod.md.</summary>
public class ActivityLodTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static IEnumerable<Group> Squads(Battle b) => b.Groups.Where(g => g.HasCohesion);

    /// <summary>Nothing has happened to this squad for a good while: no enemy known, no order, no shots.</summary>
    private static void Calm(Battle b, Group g)
    {
        foreach (var c in g.Knowledge.Contacts.ToList()) g.Knowledge.Forget(c.EnemyId);
        foreach (var m in g.Members) m.VisibleEnemies.Clear();
        g.Front = null;
        g.LastAlarm = b.Time - b.Rules.Activity.QuietSpell - 1f;
    }

    private static Battle CalmValley()
    {
        var b = Valley();
        b.UpdateActivity(); // takes note of each squad's starting order
        foreach (var g in Squads(b)) Calm(b, g);
        b.UpdateActivity();
        return b;
    }

    [Fact]
    public void ASquadWithNothingGoingOnIsQuietAndLooksLessOften()
    {
        var b = CalmValley();
        var g = Squads(b).First(g => g.Side == Side.Blue);
        Assert.Equal(Activity.Quiet, g.Activity);
        Assert.Equal(b.Rules.Activity.QuietPerceiveFactor, b.PerceiveFactor(g.Members[0]));
        foreach (var m in g.Members) m.NextPerceive = 0f;
        b.PerceiveAll();
        var man = g.Members.First(m => m.IsActive);
        Assert.Equal(b.Time + b.Rules.Perception.Interval * b.Rules.Activity.QuietPerceiveFactor, man.NextPerceive, 3);
    }

    [Fact]
    public void EnemyKnownFurtherOffMakesItAlertAndCloseByPutsItInContact()
    {
        var b = CalmValley();
        var g = Squads(b).First(g => g.Side == Side.Blue);
        var enemy = b.Soldiers.First(s => s.Side == Side.Red && !s.IsTank);
        var ar = b.Rules.Activity;
        g.Knowledge.Report(enemy, g.Center + new Vector2((ar.ContactRange + ar.AlertRange) / 2f, 0f), b.Time, 0.5f);
        b.UpdateActivity();
        Assert.Equal(Activity.Alert, g.Activity);
        g.Knowledge.Report(enemy, g.Center + new Vector2(ar.ContactRange - 50f, 0f), b.Time, 0.5f);
        b.UpdateActivity();
        Assert.Equal(Activity.Contact, g.Activity);
    }

    [Fact]
    public void AShotHeardWakesTheSquadAtOnce()
    {
        var b = CalmValley();
        var g = Squads(b).First(g => g.Side == Side.Blue);
        foreach (var m in g.Members) { m.NextPerceive = b.Time + 5f; m.NextThink = b.Time + 5f; }
        // A Red rifleman fires close to the squad.
        var shooter = b.Soldiers.First(s => s.Side == Side.Red && !s.IsTank && !s.Weapon.IsMachineGun);
        shooter.Position = g.Center + new Vector2(150f, 0f);
        b.HearShot(shooter);
        Assert.Equal(Activity.Contact, g.Activity);
        Assert.All(g.Members, m => Assert.True(m.NextPerceive <= b.Time && m.NextThink <= b.Time, "every man looks and decides at once"));
    }

    [Fact]
    public void ANewOrderWakesTheSquad()
    {
        var b = CalmValley();
        var g = Squads(b).First(g => g.Side == Side.Blue);
        Assert.NotEqual(Activity.Contact, g.Activity);
        g.Objective += new Vector2(100f, 0f);
        b.UpdateActivity();
        Assert.Equal(Activity.Contact, g.Activity);
    }

    [Fact]
    public void ItDropsBackOnlyAfterAQuietSpell()
    {
        var b = CalmValley();
        var g = Squads(b).First(g => g.Side == Side.Blue);
        b.Alarm(g);
        g.LastAlarm = b.Time - b.Rules.Activity.QuietSpell + 1f; // nothing for most of the spell...
        b.UpdateActivity();
        Assert.Equal(Activity.Contact, g.Activity); // ...still paying attention
        g.LastAlarm = b.Time - b.Rules.Activity.QuietSpell - 1f;
        b.UpdateActivity();
        Assert.Equal(Activity.Quiet, g.Activity);
    }

    [Fact]
    public void SquadsInContactAlwaysLookOnTimeAndQuietMenTakeTurns()
    {
        var b = CalmValley();
        b.Rules.Activity.Budget = 5;
        var fighting = Squads(b).First(g => g.Side == Side.Red);
        b.Alarm(fighting);
        foreach (var s in b.Soldiers) s.NextPerceive = 0f;
        b.PerceiveAll();
        // Every man in the fighting squad has looked, whatever the budget...
        Assert.All(fighting.Members.Where(m => m.IsActive), m => Assert.True(m.NextPerceive > b.Time));
        // ...but only five of the quiet men; the rest get their turn on the next ticks, none left out.
        var quiet = b.Soldiers.Where(s => s.IsActive && s.Group.Activity != Activity.Contact).ToList();
        Assert.Equal(5, quiet.Count(s => s.NextPerceive > b.Time));
        for (int i = 0; i < quiet.Count / 5 + 1; i++) b.PerceiveAll();
        Assert.All(quiet, s => Assert.True(s.NextPerceive > b.Time));
        Assert.True(b.DeferredTicks > 0);
    }

    [Fact]
    public void TurnedOffEverySquadRunsInFull()
    {
        var b = CalmValley();
        b.Rules.Activity.Enabled = false;
        b.UpdateActivity();
        Assert.All(b.Groups, g => Assert.Equal(Activity.Contact, g.Activity));
    }

    [Fact]
    public void TheSameSeedGivesTheSameBattle()
    {
        var a = Valley(3);
        var c = Valley(3);
        Run(a, 120f);
        Run(c, 120f);
        Assert.Equal(a.Soldiers.Select(s => s.Position), c.Soldiers.Select(s => s.Position));
        Assert.Equal(a.Groups.Select(g => g.Activity), c.Groups.Select(g => g.Activity));
    }
}
