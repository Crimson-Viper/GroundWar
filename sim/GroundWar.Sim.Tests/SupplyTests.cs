using System.Numerics;
using GroundWar.Sim.Data;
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

    /// <summary>The drill with no orders sent: everybody holds where the scenario puts them.</summary>
    private static Battle Quiet(ulong seed = 1)
    {
        var data = GameData.Load(TestData.Source);
        var sc = GameData.LoadScenario(TestData.Source, "scenarios/drill_defence.json");
        sc.Orders.Clear();
        return new Battle(data, sc, GameData.LoadMap(TestData.Source, sc.Map), seed);
    }

    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }

    private static void EmptyPouches(Group g)
    {
        foreach (var m in g.Members) { m.SpareMagazines = 0; m.Magazine = Math.Min(m.Magazine, 1); }
    }

    [Fact]
    public void EachDepotHasCarryingPartiesOfRealMen()
    {
        var b = Load();
        var sr = b.Rules.Supply;
        Assert.Equal(b.Depots.Count * sr.PartiesPerDepot, b.Parties.Count);
        foreach (var p in b.Parties)
        {
            Assert.True(p.Group.IsCarriers);
            Assert.Equal(sr.PartySize, p.Group.Members.Count);
            Assert.All(p.Group.Members, m => Assert.Contains(m, b.Soldiers));
            Assert.True(Vector2.Distance(p.Group.Center == Vector2.Zero ? p.Home : p.Group.Center, p.Depot.Position) < 40f);
            Assert.False(p.Group.HasCohesion);
        }
        // No depots, no parties: the older scenarios are fought as before.
        Assert.Empty(Battle.Load(TestData.Source, "scenarios/squad_attack.json", 1).Parties);
    }

    [Fact]
    public void ASquadShortOfAmmunitionIsSentAPartyThatWalksOutHandsOverAndComesBack()
    {
        var b = Quiet();
        b.Rules.Supply.LoadTime = 20f;
        var g = Squad(b, "4th Squad");
        b.Step();
        EmptyPouches(g);
        float before = Battle.SquadAmmo(g);
        Run(b, 15f);
        var p = b.Parties.Single(p => p.Target == g);
        Assert.Equal(PartyState.Loading, p.State);
        var home = p.Group.Center;
        float dist = Vector2.Distance(home, g.Center);
        // Walking out takes time: at least the distance at a fast walk.
        Run(b, 30f);
        Assert.Equal(PartyState.Out, p.State);
        Assert.True(Battle.SquadAmmo(g) <= before + 0.01f);
        Run(b, dist / 1.2f + 120f);
        Assert.True(p.Trips >= 1, $"{p.State} {p.Doing} at {Vector2.Distance(p.Group.Center, g.Center):0} m");
        Assert.True(Battle.SquadAmmo(g) > before + 0.3f, $"{before} -> {Battle.SquadAmmo(g)}");
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("hands over") && l.Text.Contains("4th Squad"));
        // And it walks back to wait at the depot.
        Run(b, b.Rules.Supply.HandOverTime + dist / 1.0f + 60f);
        Assert.Equal(PartyState.AtDepot, p.State);
        Assert.True(Vector2.Distance(p.Group.Center, p.Home) < 20f);
    }

    [Fact]
    public void FurtherFromTheDepotTheLoadTakesLongerToArrive()
    {
        float Arrival(string squad)
        {
            var b = Quiet();
            b.Rules.Supply.LoadTime = 10f;
            var g = Squad(b, squad);
            b.Step();
            g.Rations = 0.2f;
            for (int i = 0; i < 20000; i++) { b.Step(); if (g.Rations > 0.5f) return b.Time; }
            return float.MaxValue;
        }
        // Two squads of the same company, one close to the depot and one further out.
        float near = Arrival("2nd Squad"), far = Arrival("4th Squad");
        Assert.True(near < float.MaxValue && far < float.MaxValue, $"{near} {far}");
        Assert.True(near < far, $"near {near} s, far {far} s");
    }

    [Fact]
    public void AHandOverTopsUpOtherSquadsNearTheDrop()
    {
        var b = Load();
        b.Step();
        var p = b.Parties.First(p => p.Group.Side == Side.Blue);
        var a = Squad(b, "1st Squad");
        var c = Squad(b, "2nd Squad");
        MoveSquad(b, a, new Vector2(60, 140));
        MoveSquad(b, c, new Vector2(80, 160));
        EmptyPouches(a); EmptyPouches(c);
        a.Rations = c.Rations = 0.2f;
        b.SendPartyForTest(p, a);
        foreach (var m in p.Group.Members) m.Position = a.Center + new Vector2(3, 3);
        p.Group.Center = a.Center + new Vector2(3, 3);
        b.UpdateSupplyForTest(10f);
        Assert.Equal(PartyState.HandingOver, p.State);
        Assert.True(a.Rations > 0.9f && Battle.SquadAmmo(a) > 0.8f, $"{a.Rations} {Battle.SquadAmmo(a)}");
        // What was left over went to the squad beside it.
        Assert.True(c.Rations > 0.5f && Battle.SquadAmmo(c) > 0.3f, $"{c.Rations} {Battle.SquadAmmo(c)}");
    }

    [Fact]
    public void ACarrierHitLosesHisShareAndAPartyTurnsBackFromTheEnemyAhead()
    {
        var b = Load();
        b.Step();
        var p = b.Parties.First(p => p.Group.Side == Side.Blue);
        var g = Squad(b, "4th Squad");
        var at = new Vector2(200, 204);
        MoveSquad(b, g, at);
        b.SendPartyForTest(p, g);
        float full = p.Ammo;
        Assert.True(full > 0f);
        // Two of six hit on the way: a third of the load is gone.
        p.Group.Members[1].Status = SoldierStatus.Dead;
        p.Group.Members[2].Status = SoldierStatus.Dead;
        b.UpdateSupplyForTest(10f);
        Assert.Equal(full * 4f / 6f, p.Ammo, 2);
        Assert.Equal(PartyState.Out, p.State);
        // An enemy man turns up across the way between the party and the squad: it turns back.
        PutEnemyAt(b, Side.Red, (p.Group.Center + at) / 2f);
        b.UpdateSupplyForTest(10f);
        Assert.Equal(PartyState.Back, p.State);
        Assert.Contains("enemy across the way", p.Doing);
    }

    [Fact]
    public void APartyWipedOutIsGoneWithItsLoad()
    {
        var b = Load();
        b.Step();
        var p = b.Parties.First(p => p.Group.Side == Side.Blue);
        b.SendPartyForTest(p, Squad(b, "4th Squad"));
        foreach (var m in p.Group.Members) m.Status = SoldierStatus.Dead;
        b.UpdateSupplyForTest(10f);
        Assert.Equal(PartyState.Gone, p.State);
        Assert.Equal(0f, p.Ammo);
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("wiped out"));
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

    /// <summary>4th Squad holding out at (200, 204) with an enemy man half way back to the depot: cut off.</summary>
    private static (Battle, Group, Soldier) CutOffSquad()
    {
        var b = Quiet();
        b.Step();
        var g = Squad(b, "4th Squad");
        var at = new Vector2(200, 204);
        MoveSquad(b, g, at);
        g.HoldPosition = at; g.Post = at;
        var e = PutEnemyAt(b, Side.Red, (new Vector2(8, 150) + at) / 2f);
        return (b, g, e);
    }

    [Fact]
    public void ASquadCutOffLongEnoughMakesForFriendlyLines()
    {
        var (b, g, _) = CutOffSquad();
        var sr = b.Rules.Supply;
        b.UpdateSupplyForTest(10f);
        Assert.False(g.Supplied);
        Assert.False(g.HeadingHome);
        // Not yet: a passing patrol across the line doesn't send it home.
        b.AdvanceTimeForTest(sr.HeadHomeAfter * 0.5f);
        b.UpdateSupplyForTest(10f);
        Assert.False(g.HeadingHome);
        Assert.Equal(GroupOrder.Hold, g.Order);
        b.AdvanceTimeForTest(sr.HeadHomeAfter * 0.6f);
        b.UpdateSupplyForTest(10f);
        Assert.True(g.HeadingHome);
        Assert.Equal(GroupOrder.Advance, g.Order);
        Assert.True(g.MoveOnly);
        // Home is behind the nearest squad of its side that still has supply (3rd Squad, at (40, 168)).
        var third = Squad(b, "3rd Squad");
        Assert.True(third.Supplied);
        Assert.True(Vector2.Distance(g.Objective, third.Center + third.Rear * sr.HomeBehind) < 5f, $"{g.Objective}");
        Assert.Contains(b.Log.Entries, l => l.Text.Contains("4th Squad has been cut off") && l.Text.Contains("friendly lines"));
    }

    [Fact]
    public void ACutOffSquadInACloseFightOrNotHoldingStaysPut()
    {
        var (b, g, e) = CutOffSquad();
        var sr = b.Rules.Supply;
        b.UpdateSupplyForTest(10f);
        b.AdvanceTimeForTest(sr.HeadHomeAfter + 10f);
        // An enemy seen 40 m away just now: it doesn't get up and leave under his nose.
        var close = b.Soldiers.Last(s => s.Side == Side.Red && s.IsEffective && !s.Group.IsCarriers);
        g.Knowledge.Report(close, g.Center + new Vector2(40f, 0f), b.Time, 1f);
        b.UpdateSupplyForTest(10f);
        Assert.False(g.HeadingHome);
        // A squad on the attack carries on with it.
        g.Knowledge.Forget(close.Id);
        g.Order = GroupOrder.Attack;
        b.UpdateSupplyForTest(10f);
        Assert.False(g.HeadingHome);
        // Turned off: never.
        g.Order = GroupOrder.Hold;
        sr.HeadHomeAfter = 0f;
        b.UpdateSupplyForTest(10f);
        Assert.False(g.HeadingHome);
    }

    [Fact]
    public void ASquadBackInSupplyIsNoLongerHeadingHome()
    {
        var (b, g, e) = CutOffSquad();
        b.UpdateSupplyForTest(10f);
        b.AdvanceTimeForTest(b.Rules.Supply.HeadHomeAfter + 10f);
        b.UpdateSupplyForTest(10f);
        Assert.True(g.HeadingHome);
        // It gets back behind its own lines and the sergeant settles it there.
        e.Status = SoldierStatus.Dead;
        MoveSquad(b, g, g.Objective);
        Run(b, 15f);
        Assert.Equal(GroupOrder.Hold, g.Order);
        Assert.True(g.Supplied, g.SupplyNote);
        Assert.False(g.HeadingHome);
        Assert.Equal(-1f, g.CutSince);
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
