using System.Numerics;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Speed-ups must give exactly the answers the slow way gave (docs/systems/performance.md).</summary>
public class PerformanceTests
{
    private static Wall W(int id, float ax, float ay, float bx, float by, float thick = 0.6f) =>
        new() { Id = id, A = new Vector2(ax, ay), B = new Vector2(bx, by), Thickness = thick };

    [Fact]
    public void ARepeatedPathSearchIsRememberedAndGivesTheSamePath()
    {
        var nav = new NavGrid(400f, 400f, new[] { W(0, 100f, 50f, 100f, 350f) }, 0.3f);
        var first = nav.FindPath(new(50f, 200f), new(150f, 200f));
        long squares = nav.Expansions;
        var again = nav.FindPath(new(50f, 200f), new(150f, 200f));
        Assert.NotNull(first);
        Assert.Equal(first, again);
        Assert.NotSame(first, again); // each caller gets its own list
        Assert.Equal(1, nav.SearchesRemembered);
        Assert.Equal(squares, nav.Expansions); // the second answer cost no search

        // A failed search is remembered too, and a different limit is a different question.
        nav.MaxExpansions = 50;
        Assert.Null(nav.FindPath(new(50f, 200f), new(150f, 200f)));
        Assert.Null(nav.FindPath(new(50f, 200f), new(150f, 200f)));
        Assert.Equal(2, nav.SearchesRemembered);
    }

    [Fact]
    public void BlockingASquareForgetsRememberedPaths()
    {
        var nav = new NavGrid(200f, 200f, Array.Empty<Wall>(), 0.3f);
        var open = nav.FindPath(new(20f, 100f), new(180f, 100f));
        Assert.Single(open!); // straight there
        nav.BlockRect(100, 0, 101, 150);
        var round = nav.FindPath(new(20f, 100f), new(180f, 100f));
        Assert.True(round!.Count > 1, "the new wall must be gone round, not the remembered straight line used");
    }

    [Fact]
    public void FriendlyTankCheckMatchesWalkingTheHash()
    {
        var battle = Battle.Load(TestData.Source, "scenarios/tank_support.json", 3);
        float r = battle.Rules.Risk.FriendlyTankRadius;
        int near = 0, checks = 0;
        for (int tick = 0; tick < 900; tick++)
        {
            battle.Step();
            if (tick % 30 != 0) continue;
            foreach (var s in battle.Soldiers)
            foreach (var p in new[] { s.Position, s.Position + new Vector2(r * 0.9f, 7f), s.Position - new Vector2(3f, r * 1.05f) })
            {
                bool slow = battle.Hash.Near(s.Side, p, r).Any(f => f.IsTank && f.IsActive);
                Assert.Equal(slow, battle.Hash.AnyTankNear(s.Side, p, r));
                checks++;
                if (slow) near++;
            }
        }
        Assert.True(near > 0 && near < checks, $"{near} of {checks} checks found a tank: the test must see both answers");
    }

    [Fact]
    public void WideSearchesGiveTheSameMenInTheSameOrderAsTheRingWalk()
    {
        var battle = Battle.Load(TestData.Source, "scenarios/tank_support.json", 5);
        var rng = new Random(7);
        int compared = 0;
        for (int tick = 0; tick < 600; tick++)
        {
            battle.Step();
            if (tick % 50 != 0) continue;
            foreach (var s in battle.Soldiers.Where(m => m.IsActive).Take(40))
            foreach (float radius in new[] { 15f, 60f, 400f, 900f })
            foreach (var side in new[] { Side.Blue, Side.Red })
            {
                var p = s.Position + new Vector2(rng.NextSingle() * 40f - 20f, rng.NextSingle() * 40f - 20f);
                var fast = battle.Hash.Near(side, p, radius).ToList();
                var slow = battle.Hash.NearByRings(SoldierHash.Rings(), side, p, radius).ToList();
                Assert.Equal(slow, fast);
                compared += slow.Count;
            }
        }
        Assert.True(compared > 1000, $"only {compared} men compared");
    }
}
