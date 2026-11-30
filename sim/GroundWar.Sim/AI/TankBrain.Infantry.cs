using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Tanks and infantry together (Core AI Spec "Vehicles and infantry"; docs/systems/vehicle-support.md). A group on
/// the march moves at the pace of its slowest man or vehicle: a tank attached to a company that is advancing or
/// attacking doesn't race ahead of the company's own infantry going the same way. More than 60 m ahead of the leading
/// man, it halts and waits for them to come up (still fighting from where it is).
/// </summary>
public sealed partial class TankBrain
{
    private bool WaitForInfantry(Soldier t, Vector2 goal)
    {
        var vs = _b.Rules.VehicleSupport;
        var g = t.Group;
        if (!vs.Enabled || g.Company == null || g.Order is not (GroupOrder.Advance or GroupOrder.Attack)) { t.WaitingForInfantry = false; return false; }
        var dir = Geo.SafeNormalize(goal - t.Position, g.Facing);
        float mine = Vector2.Dot(t.Position, dir);
        float lead = float.MinValue;
        foreach (var sq in g.Company.Squads)
        {
            if (sq.IsVehicles || sq.IsCompanyHq || sq.IsCrew || sq.HasBroken || sq.Order is not (GroupOrder.Advance or GroupOrder.Attack)) continue;
            foreach (var m in sq.Members)
            {
                if (!m.IsEffective || Vector2.DistanceSquared(m.Position, t.Position) > vs.InfantryRadius * vs.InfantryRadius) continue;
                lead = MathF.Max(lead, Vector2.Dot(m.Position, dir));
            }
        }
        if (lead == float.MinValue || mine - lead <= vs.LeadLimit) { t.WaitingForInfantry = false; return false; }
        if (!t.WaitingForInfantry) _b.Note(g, $"{t.Label}: {mine - lead:0} m ahead of our infantry, waiting for them to come up");
        t.WaitingForInfantry = true;
        // Stop only if the move it is on takes it further forward.
        if (t.IsMoving && t.Destination is { } dest && Vector2.Dot(dest, dir) > mine + 1f) _b.StopMoving(t);
        g.Status = "Waiting for the infantry to come up";
        return true;
    }
}
