using System.Numerics;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Positions deepen while held and decay when left (docs/systems/positions.md).</summary>
public class PositionTests
{
    private static Battle Load(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/squad_attack.json", seed);

    /// <summary>A patch of open ground well away from every soldier.</summary>
    private static Vector2 OpenSpot(Battle b) =>
        Enumerable.Range(0, 400).Select(i => new Vector2(80 + i % 20 * 7, 40 + i / 20 * 6))
            .First(p => b.Map.ProtectionAt(p, p + new Vector2(60, 0)) == 0f
                        && b.Soldiers.All(s => Vector2.Distance(s.Position, p) > 5f));

    [Fact]
    public void ADeeperHoleProtectsMore()
    {
        var b = Load();
        var spot = OpenSpot(b);
        var cp = b.Map.AddFoxhole(spot);
        var from = spot + new Vector2(60, 0);
        float scrape = b.Map.ProtectionAt(spot, from);
        Assert.Equal(b.Rules.Combat.FoxholeProtection, scrape, 3);
        cp.Hole!.Depth = 0.5f;
        float half = b.Map.ProtectionAt(spot, from);
        cp.Hole.Depth = 1f;
        float deep = b.Map.ProtectionAt(spot, from);
        Assert.True(scrape < half && half < deep, $"{scrape} {half} {deep}");
        Assert.Equal(b.Rules.Combat.DeepFoxholeProtection, deep, 3);
    }

    [Fact]
    public void DefendersHoldingQuietGroundKeepDiggingTheirHolesDeeper()
    {
        var b = Load();
        for (int i = 0; i < 1200; i++) b.Step(); // two minutes: scrapes dug
        Assert.Contains(b.Map.Foxholes, h => h.Depth > 0f);
        // Ten more minutes of holding and the holes that are manned have gone on getting deeper.
        var before = b.Map.Foxholes.ToDictionary(h => h, h => h.Depth);
        for (int i = 0; i < 1800; i++) b.Step();
        Assert.Contains(b.Map.Foxholes, h => h.Depth > before[h]);
        Assert.All(b.Map.Foxholes, h => Assert.InRange(h.Depth, 0f, 1f));
    }

    [Fact]
    public void AnEmptyHoleLosesItsDepthAndInTheEndCavesIn()
    {
        var b = Load();
        b.Step();
        var spot = OpenSpot(b);
        var hole = b.Map.AddFoxhole(spot).Hole!;
        hole.Depth = 1f;
        var pr = b.Rules.Positions;
        b.UpdatePositionsForTest(pr.DecayTime * 0.5f);
        Assert.Equal(0.5f, hole.Depth, 2);
        b.UpdatePositionsForTest(pr.DecayTime * 0.5f);
        Assert.Equal(0f, hole.Depth, 2);
        Assert.False(hole.CavedIn);
        b.UpdatePositionsForTest(pr.CaveInAfter * 0.5f);
        Assert.False(hole.CavedIn);
        b.UpdatePositionsForTest(pr.CaveInAfter * 0.5f);
        Assert.True(hole.CavedIn);
        var from = spot + new Vector2(60, 0);
        Assert.Equal(b.Rules.Combat.CraterProtection, b.Map.ProtectionAt(spot, from), 3);
    }

    [Fact]
    public void AHoleSomeoneIsInDoesNotDecay()
    {
        var b = Load();
        b.Step();
        var man = b.Soldiers.First(s => s.Side == Side.Red && s.IsEffective && !s.IsTank);
        var hole = b.Map.AddFoxhole(man.Position).Hole!;
        hole.Depth = 0.6f;
        b.UpdatePositionsForTest(600f);
        Assert.Equal(0.6f, hole.Depth, 3);
    }

    [Fact]
    public void TurnedOffHolesStayAsDug()
    {
        var b = Load();
        b.Rules.Positions.Enabled = false;
        b.Step();
        var hole = b.Map.AddFoxhole(OpenSpot(b)).Hole!;
        hole.Depth = 1f;
        b.UpdatePositionsForTest(b.Rules.Positions.DecayTime);
        Assert.Equal(1f, hole.Depth);
    }
}
