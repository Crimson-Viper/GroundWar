using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Standing habits with no new orders, and wounded men seeking cover (docs/systems/standing-orders.md).</summary>
public class StandingOrdersTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }
    private static Group Named(Battle b, string name) => b.Groups.First(g => g.Name == name);

    /// <summary>Firing cover against the front within the squad's area (what the sergeant looks at).</summary>
    private static int CoverSpots(Battle b, Vector2 p, float r, Vector2 front) =>
        b.Map.CoverNear(p, r).Count(c => c.CanFire && b.Map.ProtectionAt(c.Position, c.Position + front * 150f) >= b.Rules.Standing.GoodCover);

    private static void PutSquadAt(Group g, Vector2 p)
    {
        foreach (var m in g.Members)
        {
            m.Position = p + new Vector2((m.Id % 3 - 1) * 2f, (m.Id % 4 - 1.5f) * 2f);
            m.Path = null;
            m.MoveMode = MoveMode.None;
            m.Destination = null;
            m.TaskPosition = p;
        }
    }

    /// <summary>A spot in the open, with good cover within reach behind or beside it (not towards the front).</summary>
    private static Vector2? OpenSpotNearCover(Battle b, Group g, Vector2 near, float searchRadius)
    {
        var front = g.Facing;
        for (float y = -searchRadius; y <= searchRadius; y += 8f)
        for (float x = -searchRadius; x <= searchRadius; x += 8f)
        {
            var p = near + new Vector2(x, y);
            if (p.X < 20 || p.Y < 20 || p.X > b.Map.Width - 20 || p.Y > b.Map.Height - 20) continue;
            if (!b.Map.Nav.IsWalkable(p) || CoverSpots(b, p, g.ObjectiveRadius, front) > 0) continue;
            if (b.Map.Concealment(p, 2) <= b.Rules.FireDiscipline.ConcealmentAtMost) continue;
            // Good ground within 40 m, not in front of it.
            foreach (var c in b.Map.CoverNear(p, 40f))
                if (Vector2.Dot(c.Position - p, front) < 0f && CoverSpots(b, c.Position, g.ObjectiveRadius, front) >= g.CountEffective)
                    return p;
        }
        return null;
    }

    [Fact]
    public void ASquadHoldingOnItsOwnInTheOpenMovesToBetterGroundNearby()
    {
        var b = Load("farmhouse_support");
        Run(b, 0.5f);
        var g = Named(b, "1st Squad");
        var open = OpenSpotNearCover(b, g, g.HoldPosition, 60f);
        Assert.True(open != null, "test map should have open ground near cover");
        // As if it had called off an attack here: a hold it took up itself, not one it was ordered to.
        PutSquadAt(g, open!.Value);
        g.Order = GroupOrder.Hold;
        g.HoldPosition = open.Value;
        g.Post = null;
        g.PostOrdered = false;
        g.NextResite = b.Time;
        g.NextThink = b.Time;
        Run(b, 3f);
        Assert.NotEqual(open.Value, g.HoldPosition);
        Assert.True(CoverSpots(b, g.HoldPosition, g.ObjectiveRadius, g.Facing) > 0, "the new spot should have cover");
        Assert.True(Vector2.Distance(g.HoldPosition, open.Value) <= b.Rules.Standing.ContestLeash + 10f, "it stays near its post");
        Assert.True(Vector2.Dot(g.HoldPosition - open.Value, g.Facing) <= 10f, "it doesn't move towards the enemy to do it");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("moving to better ground"));
    }

    [Fact]
    public void ASquadOnAnOrderedPostStaysPut()
    {
        var b = Load("farmhouse_support");
        Run(b, 0.5f);
        var g = Named(b, "1st Squad");
        var open = OpenSpotNearCover(b, g, g.HoldPosition, 60f)!.Value;
        PutSquadAt(g, open);
        g.Order = GroupOrder.Hold;
        g.HoldPosition = open;
        g.Post = open;
        g.PostOrdered = true; // the commander picked this spot
        g.NextResite = b.Time;
        g.NextThink = b.Time;
        Run(b, 3f);
        Assert.Equal(open, g.HoldPosition);
    }

    [Fact]
    public void AfterFallingBackASquadGoesBackToItsPostOnceItIsQuiet()
    {
        var b = Load("farmhouse_support");
        Run(b, 0.5f);
        var g = Named(b, "1st Squad");
        var post = g.Post!.Value;
        var back = b.Map.Nav.NearestWalkable(post + new Vector2(0f, 100f));
        PutSquadAt(g, back);
        g.HoldPosition = back; // where it fell back to
        g.LastFallBack = b.Time - 100f;
        g.NextThink = b.Time;
        Run(b, 3f);
        Assert.Equal(post, g.HoldPosition);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("going back to its post"));
        float start = Vector2.Distance(g.Centroid, post);
        Run(b, 30f);
        Assert.Equal(Tactic.Bounding, g.Tactic); // close to the front: by bounds, one team covering the other
        Assert.True(Vector2.Distance(g.Centroid, post) < start - 10f, $"it should be on its way back as a squad ({start:0} m -> {Vector2.Distance(g.Centroid, post):0} m)");
    }

    [Fact]
    public void ASquadDoesNotGoBackWhileTheEnemyIsAtItsPost()
    {
        var b = Load("farmhouse_support");
        Run(b, 0.5f);
        var g = Named(b, "1st Squad");
        var post = g.Post!.Value;
        var back = b.Map.Nav.NearestWalkable(post + new Vector2(0f, 100f));
        PutSquadAt(g, back);
        g.HoldPosition = back;
        g.LastFallBack = b.Time - 100f;
        var enemy = b.Soldiers.First(s => s.Side == Side.Red && s.IsActive);
        g.Knowledge.Report(enemy, post + new Vector2(10f, 0f), b.Time, 1f); // just seen on the post
        g.NextThink = b.Time;
        Run(b, 3f);
        Assert.Equal(back, g.HoldPosition);
    }

    [Fact]
    public void AWoundedManCrawlsIntoNearbyCover()
    {
        var b = Load("farmhouse_support");
        Run(b, 0.5f);
        var s = b.Soldiers.First(m => m.Side == Side.Blue && m.IsActive && !m.IsLeader && !m.IsTank);
        // Find a wall with open ground a few metres along it.
        foreach (var c in b.Map.CoverPoints)
        {
            if (c.Facing == Vector2.Zero) continue;
            var from = c.Position + c.Facing * 100f;
            float safe = b.Map.ProtectionAt(c.Position, from);
            if (safe < 0.5f) continue;
            var side = new Vector2(-c.Facing.Y, c.Facing.X);
            foreach (var p in new[] { c.Position + side * 4f, c.Position - side * 4f, c.Position - c.Facing * 4f })
            {
                if (!b.Map.Nav.IsWalkable(p) || b.Map.ProtectionAt(p, from) > safe - 0.4f) continue;
                s.Position = p;
                s.Status = SoldierStatus.Wounded;
                b.WoundedCrawl(s, from);
                Assert.NotNull(s.Path);
                Run(b, 30f);
                Assert.True(b.Map.ProtectionAt(s.Position, from) >= safe - 0.1f, "he should have reached the cover");
                Assert.Equal(SoldierStatus.Wounded, s.Status);
                Assert.Equal(Stance.Prone, s.Stance);
                return;
            }
        }
        Assert.Fail("test map should have a wall with open ground beside it");
    }
}
