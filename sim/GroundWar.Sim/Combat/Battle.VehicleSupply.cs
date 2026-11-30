using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim;

/// <summary>
/// Fuel and main-gun rounds for vehicles (Core AI Spec "Vehicles: fuel and ammunition"; docs/systems/vehicle-supply.md).
/// A tank burns fuel driving and idling; out of fuel it can't move (it fights where it stands). Running low on fuel, or
/// out of main-gun rounds, it drives back to its side's nearest depot it can reach, fills up and rearms, and returns
/// to its order. Only reads the depots and supply lines of Battle.Supply.cs (owned by the supply system).
/// </summary>
public sealed partial class Battle
{
    /// <summary>Does this side use fuel at all? Only when it has a depot to fill up at (like supply: no HQ, never short).</summary>
    internal bool TracksFuel(Side side) => Rules.VehicleSupply.Enabled && _sideHasSupply[(int)side];

    /// <summary>At the start: a side with no depot never runs out of fuel. Also notes which sides have tanks at all
    /// (men only look for a friendly tank nearby on a side that has some, vehicle-support.md).</summary>
    private void SetUpVehicleFuel()
    {
        foreach (var s in _soldiers)
        {
            if (!s.IsTank) continue;
            _sideHasTanks[(int)s.Side] = true;
            if (!TracksFuel(s.Side)) s.Fuel = float.PositiveInfinity;
        }
    }

    /// <summary>Fuel used: metres driven, or engine idling.</summary>
    internal void BurnFuel(Soldier t, float metres)
    {
        if (float.IsPositiveInfinity(t.Fuel) || metres <= 0f) return;
        bool had = t.Fuel > 0f;
        t.Fuel = MathF.Max(0f, t.Fuel - metres);
        if (had && t.Fuel <= 0f)
        {
            Note(t, "out of fuel: immobilised, fighting where it stands until fuel is brought up", LogKind.Key);
            StopMoving(t);
            t.RanDryAt = Time;
        }
    }

    /// <summary>Under a quarter of its high-explosive rounds left: the crew save them for clear targets.</summary>
    internal bool LowOnRounds(Soldier t) =>
        Rules.VehicleSupply.Enabled && t.MainGun != null && t.MainGunAmmo <= t.MainGun.Magazines * Rules.VehicleSupply.LowAmmoShare;

    /// <summary>Why this tank should go back to fill up, or null. Out of main-gun rounds altogether, or not enough fuel
    /// left to be sure of reaching the depot later.</summary>
    internal string? NeedsResupply(Soldier t, Depot depot)
    {
        var vs = Rules.VehicleSupply;
        if (!vs.Enabled) return null;
        if (t.MainGunAmmo <= 0 && t.ApAmmo <= 0) return "out of main-gun rounds";
        if (!float.IsPositiveInfinity(t.Fuel) && t.Fuel > 0f &&
            t.Fuel < Vector2.Distance(t.Position, depot.Position) * vs.FuelMargin + vs.FuelReserve)
            return "low on fuel";
        return null;
    }

    /// <summary>The nearest depot of its side that isn't lost and whose line to the tank isn't cut by the enemy.</summary>
    internal Depot? DepotFor(Soldier t)
    {
        Depot? best = null;
        float bd = float.MaxValue;
        foreach (var d in _depots)
        {
            if (d.Side != t.Side || d.Lost) continue;
            float dist = Vector2.Distance(d.Position, t.Position);
            if (dist >= bd || LineCut(d.Position, t.Position, t.Side)) continue;
            bd = dist;
            best = d;
        }
        return best;
    }

    /// <summary>A tank out of fuel where it stands (Core AI Spec, Agreed 30 Nov 2026: immobilised, recovered when fuel
    /// is delivered to it). Still in the fight, on a side that tracks fuel.</summary>
    internal static bool Stranded(Soldier t) => t.IsTank && t.IsActive && t.Fuel <= 0f;

    /// <summary>Is this tank still waiting for fuel from this depot, with the way to it open?</summary>
    internal bool StillStranded(Soldier t, Depot d) => Stranded(t) && !d.Lost && !LineCut(d.Position, t.Position, t.Side);

    /// <summary>A tank stranded out of fuel that this depot should send fuel to: the nearest of its side whose nearest
    /// open depot is this one, and that nobody is already bringing fuel to.</summary>
    internal Soldier? StrandedTankFor(Depot d, object? by)
    {
        if (!Rules.VehicleSupply.Enabled || d.Lost) return null;
        Soldier? best = null;
        float bd = float.MaxValue;
        foreach (var t in _soldiers)
        {
            if (t.Side != d.Side || !Stranded(t) || FuelOnTheWay(t, by)) continue;
            if (DepotFor(t) != d) continue;
            float dist = Vector2.Distance(t.Position, d.Position);
            if (dist < bd) { bd = dist; best = t; }
        }
        return best;
    }

    /// <summary>Is somebody (a party or truck other than <paramref name="by"/>) already loading or carrying fuel to this tank?</summary>
    private bool FuelOnTheWay(Soldier t, object? by)
    {
        foreach (var p in _parties)
            if (p != by && p.TargetTank == t && p.State is PartyState.Loading or PartyState.Out) return true;
        foreach (var k in _trucks)
            if (k != by && k.TargetTank == t && k.State is TruckState.Loading or TruckState.Out) return true;
        return false;
    }

    /// <summary>Fuel poured into a tank in the field. A stranded tank can move again; it is recovered.</summary>
    internal void Refuel(Soldier t, float fuel, string from)
    {
        if (float.IsPositiveInfinity(t.Fuel) || fuel <= 0f) return;
        bool wasDry = t.Fuel <= 0f;
        t.Fuel = MathF.Min(t.Vehicle!.FuelRange, t.Fuel + fuel);
        if (wasDry) t.Recovered++;
        Note(t, wasDry ? $"refuelled by {from}: recovered after {Time - t.RanDryAt:0} s stranded ({t.Fuel / 1000f:0} km of fuel)"
                       : $"topped up by {from} ({t.Fuel / 1000f:0} km of fuel)", LogKind.Key);
    }

    /// <summary>At the depot long enough: full of fuel and rounds again.</summary>
    internal void FillUp(Soldier t)
    {
        var v = t.Vehicle!;
        if (t.MainGun != null) t.MainGunAmmo = t.MainGun.Magazines;
        t.ApAmmo = v.MainGunAp != "" ? v.ApRounds : 0;
        t.Magazine = t.Weapon.MagazineSize;
        t.SpareMagazines = t.Weapon.Magazines;
        if (!float.IsPositiveInfinity(t.Fuel)) t.Fuel = v.FuelRange;
    }
}
