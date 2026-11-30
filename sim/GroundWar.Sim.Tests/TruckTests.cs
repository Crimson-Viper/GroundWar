using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Supply trucks, the first soft vehicle (Core AI Spec, Agreed 30 Nov 2026). See docs/systems/trucks.md.</summary>
public class TruckTests
{
    // The long-hold drill: Blue's dump is 1.1 km behind its line and its tank platoon waits 850 m out, low on fuel.
    private static Battle Platoons(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/long_hold.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static Truck BlueTruck(Battle b) => b.Trucks.First(k => k.Depot.Side == Side.Blue);


    [Fact]
    public void EachDepotHasATruckThatIsSoftAndNotAFightingForce()
    {
        var b = Platoons();
        Assert.NotEmpty(b.Depots);
        foreach (var d in b.Depots) Assert.Single(b.Trucks, k => k.Depot == d);
        var t = BlueTruck(b).Vehicle;
        Assert.True(t.IsTruck);
        Assert.False(t.IsTank, "a truck is not a tank anywhere in the code");
        Assert.True(t.Group.IsTrucks && t.Group.IsCarriers);
        Assert.Equal(TruckState.AtDepot, BlueTruck(b).State);
        Run(b, 20f);
        Assert.Equal(SoldierStatus.Active, t.Status);
        Assert.False(t.InBlock);
        Assert.True(Vector2.Distance(t.Position, BlueTruck(b).Home) < 1f, "with nothing to do it stays parked");
    }

    [Fact]
    public void NoTruckOnAMapTooSmallForItEverToBeNeeded()
    {
        // The farmhouse map is 400 x 300 m with the HQs at its ends: nothing is ever 500 m from a depot.
        var b = Battle.Load(TestData.Source, "scenarios/farmhouse.json", 1);
        Assert.NotEmpty(b.Depots);
        Assert.Empty(b.Trucks);
    }

    [Fact]
    public void ATruckDrivesFuelToAStrandedTankAndRecoversIt()
    {
        var b = Platoons();
        b.Rules.Trucks.LoadTime = 1f;
        var k = BlueTruck(b);
        var tank = b.Soldiers.First(s => s.IsTank && s.Side == Side.Blue);
        Run(b, 3f);
        tank.Fuel = 0.5f;
        Run(b, b.Rules.Supply.CheckInterval + 5f);
        Assert.True(k.TargetTank == tank, $"the truck takes the job ({k.Doing}; {Vector2.Distance(tank.Position, k.Depot.Position):0} m from depot; enemy {b.NearestKnownEnemy(Side.Blue, tank.Position):0} m; cut {b.LineCut(k.Depot.Position, tank.Position, Side.Blue)}; depotFor {b.DepotFor(tank)?.Name}; parties {string.Join(",", b.Parties.Select(p => p.TargetTank?.Label))})");
        Assert.DoesNotContain(b.Parties, p => p.TargetTank == tank); // the carrying parties leave it to the truck
        // Let it drive (the tank is a few hundred metres out); it unloads within its drop radius.
        for (int i = 0; i < 400 && Battle.Stranded(tank) && tank.IsActive && k.State != TruckState.Back; i++) Run(b, 1f);
        Assert.False(Battle.Stranded(tank), $"refuelled ({k.Doing}, {Vector2.Distance(k.Vehicle.Position, tank.Position):0} m)");
        Assert.Equal(1, tank.Recovered);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("unloads fuel for"));
    }

    [Fact]
    public void ASquadFarFromItsDepotRunningShortGetsATruckload()
    {
        var b = Platoons();
        b.Rules.Trucks.LoadTime = 1f;
        var k = BlueTruck(b);
        Run(b, 2f);
        // 2nd Squad holds the line 1.1 km from the dump: too far for the carrying parties to be the best way.
        var squad = b.Groups.First(g => g.Name == "2nd Squad");
        squad.Stores = 0.1f;
        squad.Rations = 0.1f;
        Run(b, b.Rules.Supply.CheckInterval * 2 + 2f);
        Assert.True(k.Target == squad, k.Doing);
        for (int i = 0; i < 400 && k.State is TruckState.Loading or TruckState.Out; i++) Run(b, 1f);
        Assert.Equal(TruckState.Unloading, k.State);
        Assert.True(squad.Stores > 0.9f && squad.Rations > 0.9f, "a truckload tops the squad right up");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("unloads") && e.Text.Contains(squad.Name));
    }

    [Fact]
    public void NoTruckIsSentToSquadsCloseToTheDepotOrNearTheEnemy()
    {
        var b = Platoons();
        var k = BlueTruck(b);
        var near = b.Groups.First(g => g.Side == Side.Blue && !g.IsVehicles && !g.IsCrew && !g.IsCarriers && g.Members.Count >= 4);
        foreach (var m in near.Members) m.Position = b.Map.Nav.NearestWalkable(k.Depot.Position + new Vector2(30f, 0f));
        Run(b, 0.5f); // the squad's middle moves with its men
        near.Stores = 0f;
        Run(b, b.Rules.Supply.CheckInterval * 2 + 1f);
        Assert.NotEqual(near, k.Target); // 30 m from the depot: the carrying parties walk it over
    }

    [Fact]
    public void BulletsCanWreckATruckAndAGrenadeAlwaysDoesAndItsLoadIsLost()
    {
        var b = Platoons();
        var k = BlueTruck(b);
        var t = k.Vehicle;
        var shooter = b.Soldiers.First(s => s.Side == Side.Red && !s.IsTank && s.IsActive && s.Weapon.Id == "rifle");
        // Many rifle hits: some leave it running, and in the end one wrecks it.
        int hits = 0;
        while (t.IsActive && hits < 200) { b.HitForTest(t, shooter, grenade: false); hits++; }
        Assert.False(t.IsActive);
        Run(b, 0.2f);
        Assert.Equal(TruckState.Wrecked, k.State);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("wrecked by"));

        var b2 = Platoons(2);
        var k2 = BlueTruck(b2);
        b2.HitForTest(k2.Vehicle, b2.Soldiers.First(s => s.Side == Side.Red && !s.IsTank && s.IsActive), grenade: true);
        Assert.False(k2.Vehicle.IsActive, "a grenade always wrecks it");
    }

    [Fact]
    public void ShotAtOnTheWayTheDriverTurnsBackWithHisLoad()
    {
        var b = Platoons();
        b.Rules.Trucks.LoadTime = 1f;
        var k = BlueTruck(b);
        var tank = b.Soldiers.First(s => s.IsTank && s.Side == Side.Blue);
        Run(b, 3f);
        tank.Fuel = 0.5f;
        for (int i = 0; i < 40 && k.State != TruckState.Out; i++) Run(b, 1f);
        Assert.Equal(TruckState.Out, k.State);
        Run(b, 2f);
        var shooter = b.Soldiers.First(s => s.Side == Side.Red && !s.IsTank && s.IsActive);
        b.AddSuppression(k.Vehicle, 10f, shooter); // a near miss
        Run(b, 0.2f);
        Assert.Equal(TruckState.Back, k.State);
        Assert.True(k.Fuel > 0f, "it still has its load");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("turns back (under fire)"));
    }

    [Fact]
    public void ATruckLeftInTheOpenIsSeenAndShotAt()
    {
        // Spotting: a truck is as easy to see as its spot multiplier says (big and dusty).
        var b = Platoons();
        var t = BlueTruck(b).Vehicle;
        Assert.True(t.Vehicle!.SpotMultiplier > 1f);
        var rifleman = b.Soldiers.First(s => s.Side == Side.Red && !s.IsTank && s.IsActive);
        rifleman.Position = t.Position + new Vector2(150f, 0f);
        Assert.True(b.HitChance(rifleman, t) > 0f);
    }
}
