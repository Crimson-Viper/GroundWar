using System.Numerics;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// Garrisons: when battalion takes a company off a place it holds, the order says "leave a squad here". The company
/// commander picks which squad stays; battalion never orders squads. See docs/systems/garrisons-and-hq-guard.md.
/// </summary>
public sealed partial class CompanyCommander
{
    /// <summary>Leave one rifle squad to hold the place: his weakest steady one, so the attack keeps his best.
    /// A company with few squads left keeps them all.</summary>
    private void LeaveGarrison(Company c, Vector2 at)
    {
        var bn = _b.Rules.Battalion;
        // A full squad (it started with eight men or more), not a weapons team such as the anti-tank team.
        var steady = c.Squads.Where(g => IsRifleSquad(g) && g.StartStrength >= 8 && g.CountEffective >= bn.GarrisonMinMen && !g.HasBroken
            && g.Nerve < SquadNerve.Wavering && g != c.Patrol?.Squad).ToList();
        if (steady.Count < bn.GarrisonMinSquads)
        {
            _b.Note(c.HqGroup, $"{c.CommanderName}: too few squads to leave one behind", LogKind.Key);
            return;
        }
        var stay = steady.OrderBy(g => g.CountEffective).ThenBy(g => Vector2.Distance(g.Centroid, at)).First();
        _b.LeaveGarrison(c, stay, at);
    }
}
