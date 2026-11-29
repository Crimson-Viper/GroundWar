using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Squad leaders planning routes on the map bake (docs/systems/squad-routes.md).</summary>
public class SquadRoutePlanningTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }

    [Fact]
    public void ASquadOnALongMovePlansARouteAndHeadsForItsFirstWaypoint()
    {
        var b = Load("squad_attack");
        var g = b.Groups.First(x => x.Name == "Blue 1st Squad"); // to its support position, ~110 m away
        Run(b, 1f);
        Assert.NotNull(g.Route);
        Assert.True(Vector2.Distance(g.Route![^1], g.SupportPosition!.Value) < 3f, "the route ends at the goal");
        Assert.Equal(g.SupportPosition!.Value, g.RouteGoal);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("Blue 1st Squad: route planned"));
        // Its teams are sent along the route, not straight at the goal.
        var heading = g.Route[g.RouteIndex];
        Assert.All(g.Teams.Where(t => t.Moving), t =>
            Assert.True(Vector2.Distance(t.Destination, g.Centroid) <= Vector2.Distance(heading, g.Centroid) + 25f));
    }

    [Fact]
    public void AShortMoveGoesStraight()
    {
        var b = Load("squad_attack");
        var g = b.Groups.First(x => x.Name == "Blue 1st Squad");
        g.SupportPosition = g.Centroid + new Vector2(40f, 0f);
        Run(b, 2f);
        Assert.Null(g.Route);
    }

    [Fact]
    public void WatchedGroundComesOnlyFromEnemiesTheSquadKnowsAbout()
    {
        var b = Load("squad_attack");
        var g = b.Groups.First(x => x.Name == "Blue 2nd Squad");
        foreach (var c in g.Knowledge.Contacts.ToList()) g.Knowledge.Forget(c.EnemyId);
        Assert.Null(b.WatchedGroundFor(g)); // knows of nobody: just the quickest way
        var enemy = b.Soldiers.First(s => s.Side == Side.Red);
        var at = new Vector2(206f, 100f);
        g.Knowledge.Report(enemy, at, b.Time, 1f);
        var penalty = b.WatchedGroundFor(g);
        Assert.NotNull(penalty);
        Assert.True(penalty!(b.Bake.SectorIndex(at)) > 1.5f, "the ground right by a known enemy costs more");
        // Forgotten after a while.
        g.Knowledge.Report(enemy, at, b.Time - b.Rules.Routes.ContactMemory - 1f, 1f);
        Assert.Null(b.WatchedGroundFor(g));
    }

    [Fact]
    public void ARouteIsReplannedOnceTheEnemyIsKnown()
    {
        // In the meeting engagement both squads set off knowing of nobody, and run into each other on the way.
        var b = Load("meeting");
        var g = b.Groups.First(x => x.Name == "Blue 1st Squad");
        Run(b, 2f);
        Assert.NotNull(g.Route);
        Assert.False(g.RouteKnewEnemy);
        float firstPlan = g.RoutePlannedAt;
        for (int i = 0; i < 900 && g.Knowledge.Count == 0; i++) b.Step();
        Assert.True(g.Knowledge.Count > 0, "the squads should meet");
        Run(b, 3f);
        Assert.True(g.RouteKnewEnemy && g.RoutePlannedAt > firstPlan, "a newly known enemy should make the leader re-plan");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("Blue 1st Squad: route planned") && e.Text.Contains("out of the enemy's sight"));
    }

    [Fact]
    public void BattlesOnTheSameMapShareOneBake()
    {
        var a = Load("squad_attack", 1);
        var c = Load("squad_attack", 2);
        Assert.Same(a.Bake, c.Bake);
    }
}
