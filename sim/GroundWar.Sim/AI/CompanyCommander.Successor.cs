using GroundWar.Sim.Comms;
using GroundWar.Sim.Data;
using GroundWar.Sim.Units;

namespace GroundWar.Sim.AI;

/// <summary>
/// A successor for a company commander who is down (Core AI spec: "the next most senior man takes over after a short
/// delay"; the spec says it for squads, this is the same rule one level up). See docs/systems/successor.md.
/// </summary>
public sealed partial class CompanyCommander
{
    /// <summary>The commander is down. After company.successorDelay the leader of the strongest steady rifle squad
    /// takes over: his squad becomes the company's HQ, he is a little worse at the job, and the company's radio went
    /// with the old HQ unless his squad has a set. He tells battalion and picks the current order up again with a
    /// plan of his own. False while nobody has taken over.</summary>
    private bool TakeOver(Company c)
    {
        if (R.SuccessorDelay < 0f || Time - c.CommanderDownAt < R.SuccessorDelay) return false;
        var squad = c.Squads.Where(g => IsRifleSquad(g) && g.CountEffective >= 3 && !g.HasBroken && g.Nerve < SquadNerve.Wavering)
            .OrderByDescending(g => g.CountEffective).FirstOrDefault();
        if (squad == null) return false; // nobody fit to: he looks again on his next think

        var old = c.HqGroup;
        bool midOrder = c.State is CompanyState.Executing or CompanyState.BriefBack;
        string was = c.CommanderName;
        c.Squads.Remove(squad);
        c.Reports.Remove(squad);
        c.PinnedSquads.Remove(squad);
        if (c.SupportSquad == squad) c.SupportSquad = null;
        if (c.Patrol?.Squad == squad) c.Patrol = null;
        old.Company = null;
        c.HqGroup = squad;
        c.Successions++;
        c.CommanderName = $"{c.Name}'s acting commander";
        c.Traits = new TraitsDef
        {
            Aggression = c.Traits.Aggression, Caution = c.Traits.Caution, Composure = c.Traits.Composure,
            Competence = Math.Max(1, c.Traits.Competence - R.SuccessorPenalty),
            Initiative = Math.Max(1, c.Traits.Initiative - R.SuccessorPenalty),
        };
        c.CommanderDown = false;
        c.Defence = null;
        c.Plan = null;
        c.Options.Clear();
        c.BriefBackMessage = null;
        c.RefusedOrder = null;
        c.Replans = 0;
        c.State = CompanyState.AwaitingOrders;
        CancelPlanned(c, "a new commander");
        c.Status = StatusText(c);
        _b.Note(squad, $"{squad.Name}'s leader takes over {c.Name} from {was}{(squad.HasRadio ? "" : " (the company's radio is lost: runners to battalion)")}", LogKind.Key);
        _b.SendUp(c, $"{was} is down: {squad.Name}'s leader has taken over the company, {c.Effective}/{c.StartStrength} fit", MessageKind.Note, null, withContacts: true);
        // He picks up the order the company was in the middle of, with a plan of his own (no brief-back: battalion
        // is told). A company that had finished its order just holds what it has.
        if (midOrder && c.CurrentOrder is { Kind: OrderKind.Attack or OrderKind.Advance or OrderKind.Hold or OrderKind.Suppress } o) MakePlan(c, o, replan: true);
        return true;
    }
}
