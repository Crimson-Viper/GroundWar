using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Going back to fill up (Core AI Spec "Vehicles: fuel and ammunition"; docs/systems/vehicle-supply.md). Out of
/// main-gun rounds, or with only enough fuel left to be sure of getting back, the commander reports and drives to
/// his side's nearest depot he can reach, waits while the tank is refuelled and rearmed, then takes up his order
/// again from there. Survival still comes first: a crew backing off does that before anything else.
/// </summary>
public sealed partial class TankBrain
{
    /// <summary>True while the tank is going back to fill up or filling up.</summary>
    private bool Resupply(Soldier t)
    {
        var g = t.Group;
        var vs = _b.Rules.VehicleSupply;
        if (!t.Resupplying)
        {
            if (!vs.Enabled || _b.DepotFor(t) is not { } depot || _b.NeedsResupply(t, depot) is not { } why) return false;
            t.Resupplying = true;
            t.ResupplyDepot = depot;
            t.ResupplyStarted = -1f;
            t.HullDownSpot = null;
            _b.Note(g, $"{t.Label}: {why}, going back to {depot.Name} to fill up", LogKind.Key);
        }
        var d = t.ResupplyDepot!;
        if (d.Lost)
        {
            t.Resupplying = false;
            _b.Note(g, $"{t.Label}: {d.Name} is lost, can't fill up");
            return false;
        }
        if (Vector2.Distance(t.Position, d.Position) > vs.DepotRadius)
        {
            t.ResupplyStarted = -1f;
            if (!t.IsMoving && _b.Time >= t.HaltUntil && !_b.SetTankMove(t, d.Position)) g.Status = "Can't find a way back to the depot";
            else g.Status = $"Going back to {d.Name} to fill up";
            return true;
        }
        if (t.ResupplyStarted < 0f)
        {
            t.ResupplyStarted = _b.Time;
            _b.StopMoving(t);
        }
        if (_b.Time - t.ResupplyStarted >= vs.ResupplyTime)
        {
            _b.FillUp(t);
            t.Resupplying = false;
            _b.Note(g, $"{t.Label}: filled up and rearmed at {d.Name}, going back");
            return false;
        }
        g.Status = $"Filling up and rearming at {d.Name}";
        return true;
    }
}
