using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Supply: depots, lines that can be cut, building supplies keeping holes up, rations capping readiness
/// (docs/systems/supply.md).</summary>
public class SupplyTests
{
    // Company defence drill: both sides have a battalion HQ, so both get a depot there.
    private static Battle Load(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/drill_defence.json", seed);

    private static Group Squad(Battle b, string name) => b.Groups.First(g => g.Name == name);

    /// <summary>Put a squad's fit men around <paramref name="at"/> and refresh what the supply check reads.</summary>
    private static void MoveSquad(Battle b, Group g, Vector2 at)
    {
        int i = 0;
        foreach (var m in g.Members.Where(m => m.IsEffective)) m.Position = at + new Vector2(i++ % 4 * 5f, i / 4 * 5f);
        g.Center = at;
        b.Hash.Rebuild(b.Soldiers);
    }

    private static Soldier PutEnemyAt(Battle b, Side enemy, Vector2 at)
    {
        var e = b.Soldiers.First(s => s.Side == enemy && s.IsEffective && !s.IsTank);
        e.Position = at;
        b.Hash.Rebuild(b.Soldiers);
        return e;
    }

    [Fact]
    public void ASideWithAnHqGetsADepotThereAndOlderScenariosNeedNoSupply()
    {
        var b = Load();
        Assert.Equal(2, b.Depots.Count);
        Assert.Contains(b.Depots, d => d.Side == Side.Blue && d.Position == new Vector2(8, 150));
        Assert.Contains(b.Depots, d => d.Side == Side.Red && d.Position == new Vector2(392, 150));

        // Squad attack has no HQ and no depots: nobody is ever short, however long it runs.
        var old = Battle.Load(TestData.Source, "scenarios/squad_attack.json", 1);
        Assert.Empty(old.Depots);
        old.Step();
        old.UpdateSupplyForTest(100_000f);
        Assert.All(old.Groups, g => { Assert.True(g.Supplied); Assert.Equal(1f, g.Stores); Assert.Equal(1f, g.Rations); });
    }

    [Fact]
    public void ASquadWithAClearLineToItsDepotIsRefilled()
    {
        var b = Load();
        b.Step();
        var g = Squad(b, "4th Squad");
        MoveSquad(b, g, new Vector2(200, 204));
        g.Stores = 0.2f; g.Rations = 0.2f;
        b.UpdateSupplyForTest(600f);
        Assert.True(g.Supplied, g.SupplyNote);
        Assert.True(g.Stores > 0.3f && g.Rations > 0.3f, $"{g.Stores} {g.Rations}");
    }

    [Fact]
    public void FurtherFromTheDepotRefillsSlower()
    {
        var b = Load();
        b.Step();
        var near = Squad(b, "3rd Squad");
        var far = Squad(b, "4th Squad");
        MoveSquad(b, near, new Vector2(60, 150));
        MoveSquad(b, far, new Vector2(230, 60));
        near.Rations = far.Rations = 0.2f;
        b.UpdateSupplyForTest(300f);
        Assert.True(near.Supplied && far.Supplied);
        Assert.True(near.Rations > far.Rations, $"{near.Rations} {far.Rations}");
    }

    [Fact]
    public void AnEnemyStandingAcrossTheLineCutsItButTheEnemyInFrontDoesNot()
    {
        var b = Load();
        b.Step();
        var g = Squad(b, "4th Squad");
        var at = new Vector2(200, 204);
        MoveSquad(b, g, at);
        // An enemy 40 m in front of the squad, on its side of the line's end: that's the fight, not a cut.
        var e = PutEnemyAt(b, Side.Red, at + Vector2.Normalize(at - new Vector2(8, 150)) * 40f);
        b.UpdateSupplyForTest(10f);
        Assert.True(g.Supplied, g.SupplyNote);
        // The same man half way back to the depot: the line is cut, and the squad lives on what it has.
        e.Position = (new Vector2(8, 150) + at) / 2f;
        b.Hash.Rebuild(b.Soldiers);
        g.Rations = 0.8f;
        b.UpdateSupplyForTest(600f);
        Assert.False(g.Supplied);
        Assert.Contains("cut off", g.SupplyNote);
        Assert.True(g.Rations < 0.8f, $"{g.Rations}");
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("4th Squad is cut off from supply"));
    }

    [Fact]
    public void ACutOffSquadUsesUpItsBuildingSuppliesAndItsHolesWearBackToScrapes()
    {
        var b = Load();
        b.Step();
        var g = Squad(b, "4th Squad");
        var at = new Vector2(200, 204);
        MoveSquad(b, g, at);
        PutEnemyAt(b, Side.Red, (new Vector2(8, 150) + at) / 2f);
        var man = g.Members.First(m => m.IsEffective);
        var cp = b.Map.AddFoxhole(man.Position);
        man.Cover = cp;
        cp.Hole!.Depth = 1f;
        b.Hash.Rebuild(b.Soldiers);

        var sr = b.Rules.Supply;
        b.UpdateSupplyForTest(sr.StoresLastFor * 0.5f);
        Assert.False(g.Supplied);
        Assert.Equal(0.5f, g.Stores, 2);
        // Stores left: the manned hole is kept up for nothing.
        b.UpdatePositionsForTest(600f);
        Assert.Equal(1f, cp.Hole.Depth, 3);
        b.UpdateSupplyForTest(sr.StoresLastFor * 0.5f);
        Assert.Equal(0f, g.Stores, 3);
        // Out of stores: it wears back to a scrape, but the man in it keeps it from caving in.
        b.UpdatePositionsForTest(sr.UnsuppliedDecayTime * 0.5f);
        Assert.Equal(0.5f, cp.Hole.Depth, 2);
        b.UpdatePositionsForTest(sr.UnsuppliedDecayTime);
        Assert.Equal(0f, cp.Hole.Depth, 3);
        b.UpdatePositionsForTest(b.Rules.Positions.CaveInAfter * 2f);
        Assert.False(cp.Hole.CavedIn);
        Assert.False(b.HasStores(g));
    }

    [Fact]
    public void ACompanyShortOfRationsCannotReachFullReadiness()
    {
        var b = Load();
        b.Step();
        var c = b.Companies.First(c => c.Side == Side.Blue);
        float fed = b.Readiness(c);
        Assert.True(fed > 0.9f, $"{fed}");
        foreach (var g in c.Squads) g.Rations = 0f;
        Assert.Equal(b.Rules.Supply.StarvedReadiness, b.Readiness(c), 3);
        foreach (var g in c.Squads) g.Rations = b.Rules.Supply.HungryBelow * 0.5f;
        float half = b.Readiness(c);
        Assert.True(half > b.Rules.Supply.StarvedReadiness && half < fed, $"{half}");
    }

    [Fact]
    public void ADepotIsTakenWhenTheEnemyIsOnItAndNoneOfItsOwn()
    {
        var b = Load();
        b.Step();
        var depot = b.Depots.First(d => d.Side == Side.Red);
        foreach (var s in b.Soldiers.Where(s => s.Side == Side.Red && Vector2.Distance(s.Position, depot.Position) < 30f))
            s.Position += new Vector2(-100, 0);
        PutEnemyAt(b, Side.Blue, depot.Position + new Vector2(3, 0));
        b.UpdateSupplyForTest(10f);
        Assert.True(depot.Lost);
    }

    [Fact]
    public void TurnedOffNobodyIsEverShort()
    {
        var b = Load();
        b.Rules.Supply.Enabled = false;
        b.Step();
        b.UpdateSupplyForTest(100_000f);
        Assert.All(b.Groups, g => Assert.Equal(1f, g.Rations));
        Assert.True(b.HasStores(b.Groups[0]));
    }
}
