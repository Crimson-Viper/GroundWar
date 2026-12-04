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

    [Fact]
    public void ARunnerOnALongRunPlansOnTheCoarseMapAndStillArrives()
    {
        // The same order by runner, the old way (searching the whole way on the 1 m grid) and the new (planned on the
        // map bake, searched a stretch at a time): both arrive, in about the same time.
        float Deliver(float planBeyond, out bool planned)
        {
            var b = Battle.Load(TestData.Source, "scenarios/orders_under_fire.json", 1);
            b.Rules.Comms.RunnerPlanBeyond = planBeyond;
            b.Rules.Comms.RunnerHitPerSecond = 0f; // nobody shoots him: this is about finding the way
            var g = b.Groups.Single(x => x.Name == "Blue 2nd Squad");
            planned = false;
            GroundWar.Sim.Comms.Message? m = null;
            for (int i = 0; i < 6000; i++)
            {
                b.Step();
                m ??= b.Messages.FirstOrDefault(x => x.Down && x.Group == g && x.Method == GroundWar.Sim.Comms.MessageMethod.Runner);
                if (m == null) continue;
                planned |= m.RunnerRoute != null;
                if (m.Status == GroundWar.Sim.Comms.MessageStatus.Delivered) return m.DoneTime - m.SentTime;
            }
            Assert.Fail($"the runner never arrived (planBeyond {planBeyond})");
            return 0f;
        }
        float old = Deliver(0f, out bool oldPlanned);
        float now = Deliver(20f, out bool nowPlanned);
        Assert.False(oldPlanned);
        Assert.True(nowPlanned, "with a low limit the run should have been planned on the map bake");
        Assert.InRange(now, old * 0.7f, old * 1.3f + 5f);
    }

    [Fact]
    public void AStuckTankDoesNotSearchAgainForTheSameWay()
    {
        var battle = Battle.Load(TestData.Source, "scenarios/tank_support.json", 3);
        var tank = battle.Soldiers.Single(s => s.IsTank);
        var nowhere = new Vector2(-500f, -500f); // off the map: no way there
        long before = battle.Map.TankNav.Searches;
        bool first = battle.SetTankMove(tank, nowhere);
        long afterFirst = battle.Map.TankNav.Searches;
        bool second = battle.SetTankMove(tank, nowhere);
        Assert.Equal(first, second);
        if (!first) Assert.Equal(afterFirst, battle.Map.TankNav.Searches); // the second time nothing was searched
        // A real destination still works afterwards.
        Assert.True(battle.SetTankMove(tank, tank.Position + new Vector2(15f, 0f)) || battle.Map.TankNav.Searches > before);
    }

    [Fact]
    public void NoRunnerIsLeftRunningRoundInCirclesInTheRailBattle()
    {
        // The first version of the planned runs had runners turning back to a place they had already passed, for ever:
        // their orders never arrived and the battalions fought far less. Every runner sent in the first 5 minutes of
        // the rail battalion battle (the furthest has under 1 km to go, 6 minutes at 3 m/s) must be in by minute 20.
        var b = Battle.Load(TestData.Source, "scenarios/rail_battalion.json", 1);
        b.PlayerHandOver(true);
        while (b.Time < 1200f) b.Step();
        var early = b.Messages.Where(m => m.Method == GroundWar.Sim.Comms.MessageMethod.Runner && m.SentTime < 300f).ToList();
        Assert.True(early.Count > 3, $"only {early.Count} runners were sent early");
        var stillOut = early.Where(m => m.Status == GroundWar.Sim.Comms.MessageStatus.InTransit).Select(m => m.Describe()).ToList();
        Assert.True(stillOut.Count == 0, "still running after 15 minutes: " + string.Join("; ", stillOut));
    }
}
