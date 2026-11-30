using System.Numerics;
using GroundWar.Sim.Units;
using Xunit;

namespace GroundWar.Sim.Tests;

/// <summary>Fuel and main-gun rounds for vehicles. See docs/systems/vehicle-supply.md.</summary>
public class VehicleSupplyTests
{
    private static Battle Platoons(ulong seed = 1) => Battle.Load(TestData.Source, "scenarios/tank_platoons.json", seed);
    private static void Run(Battle b, float seconds) { int n = (int)(seconds / Battle.Dt); for (int i = 0; i < n; i++) b.Step(); }
    private static Soldier BlueTank(Battle b) => b.Soldiers.First(s => s.IsTank && s.Side == Side.Blue);

    [Fact]
    public void TanksBurnFuelDrivingAndIdling()
    {
        var b = Platoons();
        var t = BlueTank(b);
        Assert.Equal(t.Vehicle!.FuelRange, t.Fuel);
        var start = t.Position;
        Run(b, 60f);
        Assert.True(t.Fuel < t.Vehicle.FuelRange, "fuel used");
        Assert.True(t.Fuel <= t.Vehicle.FuelRange - b.Rules.VehicleSupply.IdleBurn * 59f, "at least the idling");
    }

    [Fact]
    public void OutOfFuelATankCannotMoveAndFightsWhereItStands()
    {
        var b = Platoons();
        var t = BlueTank(b);
        Run(b, 5f);
        t.Fuel = 0.5f;
        Run(b, 5f);
        Assert.Equal(0f, t.Fuel);
        Assert.Equal(0f, Battle.DriveFactor(t));
        var here = t.Position;
        Run(b, 20f);
        Assert.True(Vector2.Distance(here, t.Position) < 0.01f, "it doesn't move");
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("out of fuel"));
    }

    [Fact]
    public void OutOfRoundsItGoesBackToTheDepotRearmsAndReturns()
    {
        var b = Platoons();
        var t = BlueTank(b);
        Run(b, 5f);
        var depot = b.Depots.First(d => d.Side == Side.Blue);
        t.MainGunAmmo = 0;
        t.ApAmmo = 0;
        Run(b, 2f);
        Assert.True(t.Resupplying);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("out of main-gun rounds, going back"));
        // Put it at the depot to save the drive, then wait while it fills up.
        t.Position = depot.Position;
        b.StopMoving(t);
        Run(b, b.Rules.VehicleSupply.ResupplyTime + 5f);
        Assert.False(t.Resupplying);
        Assert.Equal(t.MainGun!.Magazines, t.MainGunAmmo);
        Assert.Equal(t.Vehicle!.ApRounds, t.ApAmmo);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("filled up and rearmed"));
    }

    [Fact]
    public void LowOnFuelItHeadsBackBeforeItRunsDry()
    {
        var b = Platoons();
        var t = BlueTank(b);
        Run(b, 5f);
        var depot = b.Depots.First(d => d.Side == Side.Blue);
        t.Fuel = Vector2.Distance(t.Position, depot.Position) + 100f;
        Run(b, 2f);
        Assert.True(t.Resupplying);
        Assert.Contains(b.Log.Entries, e => e.Text.Contains("low on fuel, going back"));
    }

    [Fact]
    public void LowOnRoundsTheCrewSaveThem()
    {
        var b = Platoons();
        var t = BlueTank(b);
        Assert.False(b.LowOnRounds(t));
        t.MainGunAmmo = (int)(t.MainGun!.Magazines * 0.2f);
        Assert.True(b.LowOnRounds(t));
    }

    [Fact]
    public void ASideWithNoDepotNeverRunsOutOfFuel()
    {
        var b = Battle.Load(TestData.Source, "scenarios/tank_support.json", 1);
        Assert.DoesNotContain(b.Depots, d => d.Side == Side.Blue);
        var t = BlueTank(b);
        Run(b, 30f);
        Assert.True(float.IsPositiveInfinity(t.Fuel));
    }

    [Fact]
    public void ATankFindsItsWayBackToADepotFarBehindInAWalledYard()
    {
        // Long hold: Red's dump is in a walled farm 300 m behind the tanks, its gate on the far side. The 1 m search
        // alone gives up long before it gets round the yard (docs/systems/long-hold.md, problem 1).
        var b = Battle.Load(TestData.Source, "scenarios/long_hold.json", 1);
        b.Step();
        var t = b.Soldiers.First(s => s.IsTank && s.Side == Side.Red);
        t.Position = new Vector2(2560f, 630f);
        var depot = b.Depots.First(d => d.Side == Side.Red).Position;
        Assert.Null(b.Map.TankNav.FindPath(t.Position, b.Map.TankNav.NearestWalkable(depot, 15f)));
        Assert.True(b.SetTankMove(t, depot));
        Assert.True(Vector2.Distance(t.Path![^1], depot) < 15f, "the path ends at the depot");
        // Every step of it can be driven: no leg goes through a wall.
        var at = t.Position;
        foreach (var p in t.Path!) { Assert.True(b.Map.TankNav.StraightLineClear(at, p), $"blocked {at} -> {p}"); at = p; }
        // And a far drive across a 1 km map: Blue's tanks back to their HQ yard.
        var blue = b.Soldiers.First(s => s.IsTank && s.Side == Side.Blue);
        blue.Position = new Vector2(1000f, 600f);
        Assert.True(b.SetTankMove(blue, b.Depots.First(d => d.Side == Side.Blue).Position));
    }
}
