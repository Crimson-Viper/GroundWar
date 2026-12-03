using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Units;

/// <summary>Where the company commander is with his current order.</summary>
public enum CompanyState
{
    /// <summary>No order yet, or the last one is done: squads hold where they are.</summary>
    AwaitingOrders,
    /// <summary>A plan is made and has been sent to HQ; it runs 10 s after HQ hears it unless HQ steps in.</summary>
    BriefBack,
    /// <summary>Carrying out the plan, phase by phase.</summary>
    Executing,
    /// <summary>The order looked like a death trap: he has said so and is holding until told otherwise.</summary>
    Refused,
    /// <summary>The plan is done (objective taken, or holding as ordered).</summary>
    Holding,
}

public enum PlanKind { FrontalAssault, PinAndFlankLeft, PinAndFlankRight, WaitForSupport, Defend, Advance, Suppress, Halt, FallBack }

public enum PhaseKind { MoveUp, EstablishFire, Assault, Consolidate, Hold }

/// <summary>Mortar fire the commander means to ask for when a phase starts.</summary>
public sealed class PlannedFire
{
    public int Phase { get; init; }
    public Vector2 Target { get; init; }
    public FireKind Kind { get; init; }
    public int Rounds { get; init; }
    public string Reason { get; init; } = "";
}

/// <summary>One squad's job in one phase.</summary>
public sealed class SquadTask
{
    public Group Squad { get; init; } = null!;
    public Order Order { get; init; } = null!;
}

public sealed class PlanPhase
{
    public PhaseKind Kind { get; init; }
    public string Name { get; init; } = "";
    public List<SquadTask> Tasks { get; } = new();
    /// <summary>Seconds before the commander decides the phase has stalled.</summary>
    public float TimeLimit { get; init; } = 240f;
}

/// <summary>A course of action: phases of squad tasks, with the commander's estimate of how it will go.</summary>
public sealed class CompanyPlan
{
    public PlanKind Kind { get; init; }
    public string Summary { get; set; } = "";
    public List<PlanPhase> Phases { get; } = new();
    public float ExpectedLoss { get; set; }
    public float Success { get; set; }
    public float Speed { get; set; }
    public float Score { get; set; }
    /// <summary>The commander's guess at each squad's losses (fraction of its men).</summary>
    public List<(Group Squad, float Loss)> SquadLosses { get; } = new();
    /// <summary>The squad giving covering fire, in a pin-and-flank plan.</summary>
    public Group? Support { get; init; }
    /// <summary>The squad kept back in a defence plan, and where it waits.</summary>
    public Group? Reserve { get; init; }
    public Vector2 ReservePost { get; init; }
    /// <summary>Mortar fire he will ask battalion for, and in which phase.</summary>
    public List<PlannedFire> Fires { get; } = new();
    /// <summary>Tank platoons attached to the company that have a part in this plan (milestone 8).</summary>
    public List<Group> Tanks { get; } = new();
    /// <summary>Arrows for the brief-back on the player's map: (from, to, phase index).</summary>
    public List<(Vector2 From, Vector2 To, int Phase)> Arrows { get; } = new();
}

/// <summary>What a squad last told its company commander, and when.</summary>
public sealed class SquadReport
{
    public float Time { get; set; } = -999f;
    public int Strength { get; set; }
    public bool Pinned { get; set; }
    public float PinnedAt { get; set; } = -999f;
    public bool Taken { get; set; }
    public bool Failed { get; set; }
    public bool Broken { get; set; }
    public float BrokenAt { get; set; } = -999f;
    /// <summary>When the squad last said it couldn't hold and was falling back.</summary>
    public float FellBackAt { get; set; } = -999f;
    public float FailedAt { get; set; } = -999f;
    public float TakenAt { get; set; } = -999f;
}

/// <summary>The commander's defence: where each squad is meant to be, the squad he has kept back, and what it is
/// doing. See docs/systems/company-defence.md.</summary>
public sealed class CompanyDefence
{
    /// <summary>Each squad's post in the defence.</summary>
    public Dictionary<Group, Vector2> Posts { get; } = new();
    /// <summary>The squad he keeps back (null: none, or it has been used up).</summary>
    public Group? Reserve { get; set; }
    /// <summary>Where the reserve waits.</summary>
    public Vector2 ReservePost { get; set; }
    /// <summary>The squad whose post the reserve has gone to back up (null: it is waiting).</summary>
    public Group? Reinforcing { get; set; }
    /// <summary>The post the reserve is counterattacking (null: it isn't).</summary>
    public Group? Counterattacking { get; set; }
    public float CommittedAt { get; set; } = -999f;
    /// <summary>When enemy were last known near the post the reserve is backing up.</summary>
    public float LastPressure { get; set; } = -999f;
    /// <summary>Lost posts he has already told battalion about (so he doesn't repeat himself).</summary>
    public HashSet<Group> ReportedLost { get; } = new();
    public float LastHelp { get; set; } = -999f;
    /// <summary>Most of the forward posts have gone: the reserve stays where it is as the last line.</summary>
    public bool LineGone { get; set; }
}

/// <summary>A company: a commander with a personality, his HQ group (him and a radio operator) and his squads.
/// He turns orders from battalion HQ into plans and runs them. See docs/systems/company-commander.md.</summary>
public sealed class Company
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string CommanderName { get; set; } = "";
    public Side Side { get; init; }
    public Group HqGroup { get; set; } = null!;
    public List<Group> Squads { get; } = new();
    public TraitsDef Traits { get; set; } = new();
    /// <summary>What the commander knows of the enemy: what his squads have reported.</summary>
    public SideKnowledge Knowledge { get; init; } = null!;

    public CompanyState State { get; set; } = CompanyState.AwaitingOrders;
    public Order? CurrentOrder { get; set; }
    public CompanyPlan? Plan { get; set; }
    /// <summary>The plans he weighed up for the current order, best first (for the brief-back and the log).</summary>
    public List<CompanyPlan> Options { get; } = new();
    public int PhaseIndex { get; set; }
    public float PhaseStarted { get; set; }
    /// <summary>When two thirds of the squads were first in place in the current move-up phase (before PhaseStarted: not yet).</summary>
    public float PhaseQuorumAt { get; set; } = -999f;
    /// <summary>He has said he is in place and waiting for H-hour (so he says it once).</summary>
    public bool WaitingForHHour { get; set; }
    /// <summary>Extra seconds the current move-up phase has for a long march, on top of its time limit.</summary>
    public float PhaseMarchAllowance { get; set; }
    public float PlanStarted { get; set; }
    public int StrengthAtPlan { get; set; }
    /// <summary>The enemy machine guns he knew of when he made (or last checked) the plan.</summary>
    public HashSet<int> MgsPlannedFor { get; } = new();
    public Message? BriefBackMessage { get; set; }
    /// <summary>When the brief-back plan starts unless HQ steps in (-1 = waiting for HQ to hear it).</summary>
    /// <summary>The last order he refused, so that if HQ sends it again he knows they insist.</summary>
    public Order? RefusedOrder { get; set; }
    public float NextThink { get; set; }
    public float LastSitrep { get; set; } = -999f;
    public HashSet<Group> PinnedSquads { get; } = new();
    public string Status { get; set; } = "Waiting for orders";
    /// <summary>The last word from each squad.</summary>
    public Dictionary<Group, SquadReport> Reports { get; } = new();
    /// <summary>The commander (and his HQ) are out of the fight; the squads carry on with their last orders.</summary>
    public bool CommanderDown { get; set; }
    /// <summary>When he went down, and how many times command of the company has passed on (docs/systems/successor.md).</summary>
    public float CommanderDownAt { get; set; } = -999f;
    public int Successions { get; set; }
    /// <summary>New plans made for the current order (after the first).</summary>
    public int Replans { get; set; }
    public float PlanMadeAt { get; set; }
    /// <summary>HQ sent the order again after he refused it: he does it, whatever he thinks.</summary>
    public bool Insisted { get; set; }
    /// <summary>When battalion HQ heard the brief-back (-1 = not yet), and whether it has answered.</summary>
    public float BriefBackHeardAt { get; set; } = -1f;
    public bool BriefBackAnswered { get; set; }
    /// <summary>The commander's guess at each squad's losses (fraction of its men).</summary>
    public List<(Group Squad, float Loss)> SquadLosses { get; } = new();
    /// <summary>The squad giving covering fire in the current plan, if any.</summary>
    public Group? SupportSquad { get; set; }
    /// <summary>Enemy machine guns he has already turned the support squad's fire onto.</summary>
    public HashSet<int> MgsEngaged { get; } = new();
    /// <summary>Why he refused the last order (for the player).</summary>
    public string RefusalReason { get; set; } = "";
    /// <summary>The on-call fire missions he asked for when the plan started, by the planned fire they are for.</summary>
    public Dictionary<PlannedFire, FireMission> PlannedMissions { get; } = new();
    /// <summary>Every fire request he has made: where and when (so he doesn't keep asking for the same thing).</summary>
    public List<(Vector2 Target, float Time)> FireRequests { get; } = new();
    /// <summary>Mortar fire he asked for when he refused an order; once it has landed he thinks again.</summary>
    public FireMission? RefusalFire { get; set; }
    public int RefusalFires { get; set; }

    /// <summary>His defence, while the company is holding ground (null when attacking or moving).</summary>
    public CompanyDefence? Defence { get; set; }

    /// <summary>A squad he has sent to go and look at a place battalion asked about, if any (see docs/systems/patrols.md).</summary>
    public CompanyPatrol? Patrol { get; set; }

    /// <summary>His strength map: the enemy around his company as groups, from the reports reaching him
    /// (docs/systems/strength-map.md, "Company commanders").</summary>
    public List<EnemyGroup> EnemyGroups { get; } = new();

    /// <summary>When the company last got a new order: since then it has been settling in and preparing.</summary>
    public float SettledSince { get; set; }
    /// <summary>How prepared (0 to 1) its current attack was when ordered: time settled, lost on every change of plan.</summary>
    public float Preparation { get; set; }

    public PlanPhase? Phase => Plan != null && PhaseIndex < Plan.Phases.Count ? Plan.Phases[PhaseIndex] : null;
    public int Effective => Squads.Sum(s => s.CountEffective);
    public int StartStrength => Squads.Sum(s => s.StartStrength);
    public Vector2 Centroid
    {
        get
        {
            Vector2 sum = Vector2.Zero; int n = 0;
            foreach (var g in Squads) if (g.CountEffective > 0) { sum += g.Centroid; n++; }
            return n > 0 ? sum / n : HqGroup.Centroid;
        }
    }
}

/// <summary>A patrol: one squad sent to look at a suspected contact or a faded enemy group, then back to its post.</summary>
public sealed class CompanyPatrol
{
    public Group Squad { get; init; } = null!;
    public Vector2 Target { get; init; }
    public Vector2 Post { get; init; }
    public FireRule OldFireRule { get; init; }
    public float Started { get; init; }
    public int StrengthAtStart { get; init; }
    public bool Returning { get; set; }
}
