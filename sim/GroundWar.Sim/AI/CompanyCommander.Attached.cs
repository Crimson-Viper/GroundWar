using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Core;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

public sealed partial class CompanyCommander
{
    /// <summary>A machine-gun section from battalion has joined while he has a plan running. He doesn't start
    /// again: he gives it a part in the plan he has (covering fire in an attack, a post in the middle of a
    /// defence) and, if the plan is under way, sends it its order. With no plan, it waits behind his HQ and is one
    /// of his squads from his next plan on. See docs/systems/attaching-support.md.</summary>
    public void SectionJoined(Company c, Group mg)
    {
        if (c.CommanderDown || c.Plan is not { } plan || c.CurrentOrder is not { } o || plan.Phases.Count == 0) return;
        if (plan.Phases.Any(p => p.Tasks.Any(t => t.Squad == mg))) return;
        var dir = Geo.SafeNormalize(o.Objective - c.Centroid, -c.HqGroup.Rear);
        var perp = new Vector2(-dir.Y, dir.X);
        PlanPhase? Phase(PhaseKind k) => plan.Phases.FirstOrDefault(p => p.Kind == k);
        string part;
        switch (plan.Kind)
        {
            case PlanKind.FrontalAssault:
            case PlanKind.PinAndFlankLeft:
            case PlanKind.PinAndFlankRight:
                // Beside the squad giving covering fire if there is one, otherwise the best fire position he can find.
                var beside = plan.Support != null ? Phase(PhaseKind.MoveUp)?.Tasks.FirstOrDefault(t => t.Squad == plan.Support)?.Order.Objective : null;
                var at = beside != null ? Spot(beside.Value + perp * 15f) : SupportSpot(o, dir, perp);
                if (Phase(PhaseKind.MoveUp) is { } move) Task(move, mg, MoveTo(at, 10f));
                if (Phase(PhaseKind.EstablishFire) is { } fire) Task(fire, mg, Make(OrderKind.Suppress, o.Objective, o.Radius + 5f, at));
                else if (Phase(PhaseKind.Assault) is { } assault) Task(assault, mg, Make(OrderKind.Suppress, o.Objective, o.Radius + 5f, at));
                if (Phase(PhaseKind.Consolidate) is { } cons) Task(cons, mg, MoveTo(Spot(o.Objective - dir * 25f), 12f));
                plan.Arrows.Add((mg.Centroid, at, 0));
                part = $"{mg.Name} gives covering fire{(plan.Support != null ? $" beside {plan.Support.Name}" : "")}.";
                break;
            case PlanKind.Defend:
                var post = DefenceSpot(o.Objective, c.HqGroup.Facing);
                Task(plan.Phases[0], mg, Make(OrderKind.Hold, post, 12f));
                plan.Arrows.Add((mg.Centroid, post, 0));
                part = $"{mg.Name} in the middle of the position.";
                break;
            case PlanKind.Suppress:
                Task(plan.Phases[0], mg, Make(OrderKind.Suppress, o.Objective, o.Radius, o.SupportPosition ?? c.Centroid));
                part = $"{mg.Name} adds its fire.";
                break;
            case PlanKind.Advance:
                Task(plan.Phases[0], mg, MoveTo(Spot(o.Objective - dir * 20f), 15f));
                part = $"{mg.Name} follows the company.";
                break;
            default:
                return;
        }
        plan.Summary += " " + part;
        _b.Note(c.HqGroup, $"{c.CommanderName}: {mg.Name} has joined. {part}", LogKind.Key);
        if (c.State is not (CompanyState.Executing or CompanyState.Holding)) return;
        // Under way already: its order for the phase he is in, or the last one it would have had by now.
        int upTo = Math.Min(c.PhaseIndex, plan.Phases.Count - 1);
        for (int i = upTo; i >= 0; i--)
            if (plan.Phases[i].Tasks.FirstOrDefault(t => t.Squad == mg) is { } task)
            {
                _b.SendCompanyOrder(c, mg, task.Order);
                break;
            }
    }
}
