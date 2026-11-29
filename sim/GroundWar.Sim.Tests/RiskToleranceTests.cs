using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Risk tolerance and danger: when staying alive beats orders (docs/systems/risk-tolerance.md).</summary>
public class RiskToleranceTests
{
    private static Battle Load(string name, ulong seed = 1) => Battle.Load(TestData.Source, $"scenarios/{name}.json", seed);
    private static Group Squad(Battle b, Side side) => b.Groups.First(g => g.Side == side && g.HasCohesion);
    private static void Run(Battle b, float seconds) { for (int i = 0; i < seconds * 10; i++) b.Step(); }
    private static void RemoveSide(Battle b, Side side) { foreach (var s in b.Soldiers.Where(s => s.Side == side)) s.Status = SoldierStatus.Dead; }

    [Fact]
    public void SomeMenAreBornBraverThanOthers()
    {
        var b = Load("stress_1000");
        var men = b.Soldiers.Where(s => !s.IsTank && !s.IsLeader && s.CrewOf == null).Select(s => s.Bravery).ToList();
        float mean = men.Average();
        float sd = MathF.Sqrt(men.Average(v => (v - mean) * (v - mean)));
        var sr = b.Rules.Soldier;
        Assert.InRange(mean, sr.BraveryMean - 2f, sr.BraveryMean + 2f);
        Assert.InRange(sd, sr.BraverySpread * 0.7f, sr.BraverySpread * 1.4f);
        Assert.Contains(men, v => v > 90f); // a few clearly brave men
        Assert.Contains(men, v => v < 55f); // and a few clearly shaky ones
        Assert.All(men, v => Assert.InRange(v, sr.BraveryMin, sr.BraveryMax));
    }

    [Fact]
    public void ToleranceFallsWithSquadLossesAndNoAmmoAndRisesWithALeaderNear()
    {
        var b = Load("drill_mg");
        RemoveSide(b, Side.Red);
        Run(b, 1);
        var g = Squad(b, Side.Blue);
        var s = g.Members.First(m => !m.IsLeader);
        var rr = b.Rules.Risk;

        s.LeaderNear = false;
        g.LossShare = 0f;
        float fresh = b.ToleranceOf(s, noAmmo: false);
        Assert.Equal(s.Nerve, fresh, 2);

        s.LeaderNear = true;
        Assert.Equal(fresh + rr.LeaderNearby, b.ToleranceOf(s, false), 2);
        s.LeaderNear = false;

        g.LossShare = 0.5f;
        Assert.Equal(fresh - rr.SquadLosses * 0.5f, b.ToleranceOf(s, false), 2);
        Assert.Equal(fresh - rr.SquadLosses * 0.5f - rr.NoAmmo, b.ToleranceOf(s, true), 2);
    }

    [Fact]
    public void SquadLossShareCountsTheMenWhoCantFight()
    {
        var b = Load("drill_mg");
        RemoveSide(b, Side.Red);
        var g = Squad(b, Side.Blue);
        foreach (var m in g.Members.Where(m => !m.IsLeader).Take(3)) m.Status = SoldierStatus.Wounded;
        Run(b, 0.2f);
        Assert.Equal(3f / g.StartStrength, g.LossShare, 2);
    }

    [Fact]
    public void CoverFacingTheFireLowersDangerAndFlankingFireRaisesIt()
    {
        var b = Load("drill_mg");
        RemoveSide(b, Side.Red);
        Run(b, 1);
        var g = Squad(b, Side.Blue);
        var s = g.Members.First(m => !m.IsLeader);
        var front = g.Front ?? g.Facing;
        s.Suppression = 50f;
        s.ThreatDistance = float.MaxValue;
        s.LastShotAtTime = b.Time;
        s.LastShotFrom = s.Position + front * 150f;

        s.LastProtection = 0f;
        float open = b.DangerOf(s, alone: false, tankFear: false);
        s.LastProtection = 1f;
        float cover = b.DangerOf(s, false, false);
        Assert.True(cover < open * 0.7f, $"good cover facing the fire should ease the danger ({cover:0} vs {open:0} in the open)");

        s.LastProtection = 0f;
        s.LastShotFrom = s.Position + new Vector2(-front.Y, front.X) * 150f; // from the side
        float flank = b.DangerOf(s, false, false);
        Assert.True(flank > open * 1.2f, $"fire from the flank should be worse ({flank:0} vs {open:0} from the front)");

        s.LastShotFrom = s.Position + front * 150f;
        s.ThreatDistance = 10f;
        Assert.True(b.DangerOf(s, false, false) > open, "an enemy close by adds danger");
        s.ThreatDistance = float.MaxValue;
        Assert.True(b.DangerOf(s, true, false) > open, "being alone adds danger");

        s.SurprisedUntil = b.Time + 2f;
        Assert.Equal(open * b.Rules.Risk.SurpriseFactor, b.DangerOf(s, false, false), 1);
        s.SurprisedUntil = -999f;
        s.Concealed = true;
        Assert.Equal(open * b.Rules.Risk.ConcealedFactor, b.DangerOf(s, false, false), 1);
    }

    [Fact]
    public void FireFromAShooterNobodyKnewAboutIsASurprise()
    {
        var b = Load("drill_mg");
        Run(b, 0.5f);
        var blue = Squad(b, Side.Blue);
        var red = b.Soldiers.First(s => s.Side == Side.Red && s.IsActive);
        Assert.Null(blue.Knowledge.Get(red.Id));
        var s = blue.Members.First(m => !m.IsLeader);
        b.AddSuppression(s, 20f, red);
        Assert.True(s.SurprisedUntil > b.Time, "fire from an unknown shooter should surprise him");
    }

    [Fact]
    public void PastHisToleranceHeStopsAdvancingAndNeverGoesTowardsTheFire()
    {
        int checkedMen = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            var b = Load("drill_mg", seed);
            RemoveSide(b, Side.Red);
            Run(b, 3);
            var g = Squad(b, Side.Blue);
            foreach (var s in g.Members.Where(m => m.IsActive && !m.IsLeader).Take(4))
            {
                var shooter = s.Position + (g.Front ?? g.Facing) * 120f;
                s.Suppression = 100f;
                s.LastSuppressedTime = b.Time;
                s.LastShotAtTime = b.Time;
                s.LastShotFrom = shooter;
                s.Nerve = 30f;
                s.NextThink = b.Time;
            }
            Run(b, 0.6f);
            foreach (var s in g.Members.Where(m => m.IsActive && !m.IsLeader).Take(4))
            {
                var shooter = s.LastShotFrom;
                Assert.Equal(MoraleState.Pinned, s.MoraleState);
                Assert.NotEqual(SoldierAction.Advance, s.Action);
                if (s.IsMoving && s.Destination is Vector2 d)
                    Assert.True(Vector2.Distance(d, shooter) >= Vector2.Distance(s.Position, shooter) - 1.5f,
                        $"{s.Label} is heading towards the fire: {s.Thought}");
                checkedMen++;
            }
        }
        Assert.True(checkedMen >= 15);
    }

    [Fact]
    public void WhenTheFireStopsHeGoesBackToHisOrders()
    {
        var b = Load("drill_mg");
        RemoveSide(b, Side.Red);
        Run(b, 3);
        var g = Squad(b, Side.Blue);
        var s = g.Members.First(m => m.IsActive && !m.IsLeader && m.Action == SoldierAction.Advance);
        s.Suppression = 100f;
        s.LastSuppressedTime = b.Time;
        s.LastShotAtTime = b.Time;
        s.LastShotFrom = s.Position + (g.Front ?? g.Facing) * 120f;
        s.NextThink = b.Time;
        Run(b, 0.6f);
        Assert.Equal(MoraleState.Pinned, s.MoraleState);
        Run(b, 40);
        Assert.NotEqual(MoraleState.Pinned, s.MoraleState);
        Assert.True(s.Danger < s.Tolerance);
    }

    [Fact]
    public void FallingBackToCoverBehindHimIsOneOfHisReactions()
    {
        // Across the suite's ordinary battles some men must choose to give up ground for cover behind them,
        // and some must go to ground where they are: the reaction depends on the situation.
        int fellBack = 0, wentToGround = 0, crawled = 0;
        for (ulong seed = 1; seed <= 4; seed++)
        {
            var b = Load("farmhouse", seed);
            b.RunToEnd();
            fellBack += b.Log.Entries.Count(e => e.Text.Contains("falling back to"));
            wentToGround += b.Log.Entries.Count(e => e.Text.Contains("Going to ground in good cover"));
            crawled += b.Log.Entries.Count(e => e.Text.Contains("Too hot: crawling"));
        }
        Assert.True(fellBack > 0, "nobody fell back to cover behind him");
        Assert.True(wentToGround > 0, "nobody went to ground in good cover");
        Assert.True(crawled > 0, "nobody crawled to nearby cover");
    }
}
