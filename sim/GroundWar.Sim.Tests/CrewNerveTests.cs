using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Crew nerve: a tank's crew fear what can get through their armour and back out of sight when the danger
/// is past their nerve, then carry on. See docs/systems/crew-nerve.md.</summary>
public class CrewNerveTests
{
    private static Battle Platoons(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/tank_platoons.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static List<Soldier> BlueTanks(Battle b) => b.Soldiers.Where(s => s.IsTank && s.Side == Side.Blue).ToList();

    [Fact]
    public void ATanksNerveIsItsCrews()
    {
        var b = Platoons();
        foreach (var t in b.Soldiers.Where(s => s.IsTank))
        {
            // The crew's average bravery plus the armour's confidence (the platoon leader's tank gets the leader's
            // bonus on top, like a sergeant).
            float inside = MathF.Min(100f, t.Crew.Average(m => m.Bravery) + b.Data.Rules.CrewRisk.InsideArmour);
            float expected = t.IsLeader ? MathF.Min(100f, inside + b.Data.Rules.Soldier.LeaderBraveryBonus) : inside;
            Assert.Equal(expected, t.Bravery, 3);
            Assert.True(t.Bravery < 100f || t.IsLeader, "no longer a fixed 100");
        }
    }

    [Fact]
    public void CrewsAreBraverInsideTheTankAndOrdinaryInfantryOnceOut()
    {
        // Core AI Spec, Agreed 30 Nov 2026 (open question 14): "in a tank, yes. out of a tank, no."
        var b = Platoons();
        var t = BlueTanks(b).First(x => !x.IsLeader);
        float onFoot = t.Crew.Average(m => m.Bravery);
        Assert.True(t.Bravery >= onFoot + b.Data.Rules.CrewRisk.InsideArmour - 0.01f || t.Bravery >= 99.99f);
        var bravery = t.Crew.ToDictionary(m => m, m => m.Bravery);
        b.Abandon(t, "test");
        foreach (var m in t.Crew.Where(m => m.IsActive))
        {
            // Out of the tank each man has his own infantry bravery again, nothing from the armour.
            Assert.Equal(bravery[m], m.Bravery, 3);
            Assert.True(m.Nerve <= m.Bravery);
        }
        Assert.Contains(t.Crew, m => m.IsActive);
    }

    [Fact]
    public void ARoundThroughTheArmourMakesTheCrewBackOffFrontFirstThenCarryOn()
    {
        var b = Platoons();
        Run(b, 10f);
        var t = BlueTanks(b)[0];
        // A round has just come through, from a gun nobody had seen, and the crew are already shaken.
        t.LastPenetrated = b.Time;
        t.PenetratedBySurprise = true;
        t.Nerve = 30f;
        var start = t.Position;
        Run(b, 4f);
        Assert.True(t.BackingOff, "danger past nerve: the crew back off");
        Run(b, 4f);
        var moved = t.Position - start;
        Assert.True(moved.Length() > 2f, "it moves away");
        Assert.True(Vector2.Dot(moved, t.Facing) < 0f, "it reverses, keeping its front armour towards the danger");
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("crew backing out of sight"));

        // Quiet again and the crew's nerve back: they take up their order where they are.
        t.LastPenetrated = -1000f;
        t.Nerve = t.Bravery;
        Run(b, 20f);
        Assert.False(t.BackingOff);
        Assert.False(t.Reversing);
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("crew steadier, carrying on"));
    }

    [Fact]
    public void AnImmobilisedTankDoesNotBackOffItFightsWhereItStands()
    {
        var b = Platoons();
        Run(b, 10f);
        var t = BlueTanks(b)[0];
        t.Immobilised = true;
        t.LastPenetrated = b.Time;
        t.Nerve = 10f;
        Run(b, 3f);
        Assert.False(t.BackingOff);
    }
}
