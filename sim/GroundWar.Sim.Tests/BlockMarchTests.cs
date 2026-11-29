using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Quiet squads on the march move as one block (docs/systems/activity-lod.md, "Marching as one block").</summary>
public class BlockMarchTests
{
    private static Battle Valley(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/battalion.json", seed);

    private static void Calm(Battle b, Group g)
    {
        foreach (var c in g.Knowledge.Contacts.ToList()) g.Knowledge.Forget(c.EnemyId);
        foreach (var m in g.Members) { m.VisibleEnemies.Clear(); m.LastShotAtTime = -999f; }
        g.Front = null;
        g.LastAlarm = b.Time - b.Rules.Activity.QuietSpell - 1f;
    }

    /// <summary>A Blue squad, calm, its sergeant walking off on a long march.</summary>
    private static (Battle B, Group G, Soldier Lead) Marching()
    {
        var b = Valley();
        b.UpdateActivity();
        var g = b.Groups.First(x => x.Side == Side.Blue && x.HasCohesion && x.Leader != null);
        var lead = g.Leader!;
        g.Order = GroupOrder.Advance;
        b.UpdateActivity(); // takes note of the order
        lead.Path = new List<Vector2> { lead.Position, b.Map.Nav.NearestWalkable(lead.Position + new Vector2(0, 250)) };
        lead.PathIndex = 1;
        lead.MoveMode = MoveMode.Walk;
        lead.Facing = new Vector2(0, 1);
        Calm(b, g);
        b.UpdateActivity();
        return (b, g, lead);
    }

    [Fact]
    public void AQuietSquadOnTheMarchFormsABlockAroundItsSergeant()
    {
        var (b, g, lead) = Marching();
        Assert.Equal(Activity.Quiet, g.Activity);
        Assert.Equal(lead, g.BlockLeader);
        Assert.False(lead.InBlock);
        Assert.All(g.Members.Where(m => m != lead && m.IsEffective), m => Assert.True(m.InBlock));
    }

    [Fact]
    public void MenInTheBlockNeitherLookNorThinkButTheSergeantDoes()
    {
        var (b, g, lead) = Marching();
        foreach (var m in g.Members) { m.NextPerceive = 0f; }
        b.PerceiveAll();
        Assert.True(lead.NextPerceive > b.Time);
        Assert.All(g.Members.Where(m => m.InBlock), m => Assert.Equal(0f, m.NextPerceive));
    }

    [Fact]
    public void TheBlockKeepsTogetherOnTheMoveAndBreaksUpWhenAlarmed()
    {
        var b = Valley();
        var g = b.Groups.First(x => x.Side == Side.Blue && x.HasCohesion && x.Leader != null && x.Company != null);
        // A long march back towards its own rear, well away from the enemy.
        var goal = b.Map.Nav.NearestWalkable(g.Centroid + g.Rear * 400f);
        b.ApplyOrder(g, new GroundWar.Sim.Comms.Order { Kind = GroundWar.Sim.Comms.OrderKind.Advance, Objective = goal, Radius = 15f, IsWaypoint = true });
        float end = b.Time + 120f;
        while (b.Time < end && g.BlockLeader == null) { Calm(b, g); b.Step(); }
        Assert.NotNull(g.BlockLeader);
        var lead = g.BlockLeader!;
        var start = lead.Position;
        for (int i = 0; i < 100; i++) { Calm(b, g); b.Step(); }
        Assert.True(Vector2.Distance(start, lead.Position) > 5f, "the sergeant marched on");
        var men = g.Members.Where(m => m.InBlock).ToList();
        Assert.NotEmpty(men);
        Assert.All(men, m => Assert.True(Vector2.Distance(m.Position, lead.Position) <= b.Rules.Activity.BlockSpread + b.Rules.Activity.BlockSlack));
        b.Alarm(g);
        Assert.Null(g.BlockLeader);
        Assert.All(g.Members.Where(m => m.IsEffective), m => { Assert.False(m.InBlock); Assert.True(m.NextThink <= b.Time); });
    }
}
