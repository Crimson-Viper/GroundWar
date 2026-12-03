using System.Numerics;

namespace GroundWar.Sim.Units;

/// <summary>What a squad has been told to do (by the scenario now; by its company commander from milestone 5).</summary>
public enum GroupOrder
{
    /// <summary>Defend the objective area.</summary>
    Hold,
    /// <summary>Move to the objective, fight if needed, then hold it.</summary>
    Advance,
    /// <summary>Take the objective from the enemy: fix them with fire, go round, assault.</summary>
    Attack,
    /// <summary>Go to the support position and keep the enemy at the objective pinned with fire.</summary>
    Suppress,
}

/// <summary>How the squad is going about its order right now. Picked by the squad leader (see SquadBrain).</summary>
public enum Tactic
{
    Travel,          // moving in a loose file, no enemy expected
    Bounding,        // half moves, half watches
    FireAndMovement, // one team shoots while the other rushes forward, then swap
    Flank,           // gun team pins the enemy, rifle team goes round the side
    Assault,         // the final rush onto the enemy position
    Suppress,        // everyone fires on the enemy position from where they are
    Defend,          // hold positions with good fields of fire
    FallBack,        // retreat by teams, one covering the other
}

/// <summary>The squad's nerve as a unit, from its cohesion. Steady; Shaken (goes to ground, won't start an assault);
/// Wavering (gives up an attack, falls back from a defence); Broken (runs for its rally point).</summary>
public enum SquadNerve { Steady, Shaken, Wavering, Broken }

public enum TeamRole { Gun, Rifle }

/// <summary>How much thinking a squad does right now (activity LOD): Contact in full, Alert less, Quiet least.
/// See docs/systems/activity-lod.md.</summary>
public enum Activity { Contact, Alert, Quiet }

/// <summary>Rules of engagement a commander puts on an order (spec Default). See docs/systems/hearing-and-holding-fire.md.</summary>
public enum FireRule { FireAtWill, ReturnFire, HoldFire }

/// <summary>Half a squad. WW2 squads split into a gun team (around the light machine gun) and a rifle team.</summary>
public sealed class Team
{
    public int Id { get; init; }
    public TeamRole Role { get; init; }
    public string Name => Role == TeamRole.Gun ? "gun team" : "rifle team";
    public List<Soldier> Members { get; } = new();
    public Vector2 Destination { get; set; }
    public bool Moving { get; set; }
    public float MoveStarted { get; set; }

    public IEnumerable<Soldier> Effective => Members.Where(m => m.IsEffective);
    public int CountEffective => Members.Count(m => m.IsEffective);

    public Vector2 Centroid
    {
        get
        {
            Vector2 sum = Vector2.Zero;
            int n = 0;
            foreach (var m in Members)
                if (m.IsEffective) { sum += m.Position; n++; }
            return n > 0 ? sum / n : (Members.Count > 0 ? Members[0].Position : Vector2.Zero);
        }
    }
}

/// <summary>A squad: 8 to 12 men under a sergeant, with one order, two teams and its own picture of the enemy.</summary>
public sealed class Group
{
    public int Id { get; init; }
    public Side Side { get; init; }
    public string Name { get; init; } = "";
    public GroupOrder Order { get; set; }
    public Vector2 Objective { get; set; }
    public float ObjectiveRadius { get; set; } = 15f;
    /// <summary>For a Suppress order: where to set up the guns.</summary>
    public Vector2? SupportPosition { get; set; }
    /// <summary>Where the enemy is expected before anyone is spotted.</summary>
    public Vector2 Facing { get; set; }
    public Vector2 Rear { get; set; }
    public List<Soldier> Members { get; } = new();
    public List<Team> Teams { get; } = new();
    public Soldier? Leader { get; set; }
    public bool HasBroken { get; set; }
    public int StartStrength { get; set; }
    /// <summary>Share of the squad killed, wounded, routed or broken (updated every tick). Lowers each man's risk tolerance.</summary>
    public float LossShare { get; set; }
    /// <summary>How tired its fit men are on average (0 to 100), worked out once a tick. See docs/systems/tiredness.md.</summary>
    public float Fatigue { get; set; }
    /// <summary>Building supplies it holds, 0 to 1 of a full load (wire, timber, sandbags). Keeping dug holes up uses
    /// them; with none, its holes wear back to scrapes. See docs/systems/supply.md.</summary>
    public float Stores { get; set; } = 1f;
    /// <summary>Food and water, 0 to 1 of a full load. Running low caps its company's readiness.</summary>
    public float Rations { get; set; } = 1f;
    /// <summary>The wire belt it laid in front of its position, if any (docs/systems/trenches-and-wire.md).</summary>
    public Map.WireBelt? Wire { get; set; }
    /// <summary>The stretch of trench it is digging now, if any.</summary>
    public Map.TrenchLink? Digging { get; set; }
    /// <summary>Stretches of trench it has finished.</summary>
    public int TrenchesDug { get; set; }
    /// <summary>Metres of trench the squad has dug (its upkeep goes by this, docs/systems/trenches-and-wire.md).</summary>
    public float TrenchMetres { get; set; }
    /// <summary>Supply is reaching it: a depot in reach and no enemy across the line to it.</summary>
    public bool Supplied { get; set; } = true;
    /// <summary>When its supply was cut (-1 while supplied).</summary>
    public float CutSince { get; set; } = -1f;
    /// <summary>Cut off too long, it has left its post and is making for friendly lines.</summary>
    public bool HeadingHome { get; set; }
    /// <summary>The depot supplying it (the nearest with an open line), or null.</summary>
    public Depot? SupplyDepot { get; set; }
    /// <summary>Why it is or isn't supplied, in plain words, for the details panel.</summary>
    public string SupplyNote { get; set; } = "";
    /// <summary>Its attack ran out of steam: the men were too tired to go on.</summary>
    public bool Spent { get; set; }
    /// <summary>Marching as one block (activity LOD): the man who leads it, or null when it isn't.</summary>
    public Soldier? BlockLeader { get; set; }
    internal float BlockLeaderStopped { get; set; } = -1f;
    /// <summary>Middle of the squad's fighting men, worked out once a tick.</summary>
    public Vector2 Center { get; set; }
    /// <summary>Rules of engagement on its order: fire at will (normal), return fire only, hold fire.</summary>
    public FireRule FireRule { get; set; } = FireRule.FireAtWill;
    /// <summary>The squad is holding its fire right now (an ambush, or its rules of engagement). Its men don't shoot.</summary>
    public bool HoldingFire { get; set; }
    /// <summary>Why it is holding fire, in plain words, for the soldiers' thoughts.</summary>
    public string HoldFireReason { get; set; } = "";
    /// <summary>A hidden squad's ambush has been sprung (it opened fire); it stays sprung until things go quiet.</summary>
    public bool AmbushSprung { get; set; }
    /// <summary>Nearest enemy seen a second ago, to tell whether they are still getting closer (ambush timing).</summary>
    internal float AmbushLastNearest { get; set; } = float.MaxValue;
    internal float AmbushLastCheck { get; set; } = -999f;
    /// <summary>Since when the enemy an ambush is waiting for has stopped getting closer (-1: he is still closing).</summary>
    internal float AmbushStallSince { get; set; } = -1f;
    /// <summary>Its loss share at the last fire-discipline check: a man going down springs an ambush.</summary>
    internal float FireCheckLoss { get; set; }

    // The squad's nerve as a unit (see Battle.Cohesion.cs)
    /// <summary>0 to 100: how well the squad is holding together.</summary>
    public float Cohesion { get; set; } = 100f;
    public SquadNerve Nerve { get; set; } = SquadNerve.Steady;
    /// <summary>Taking fire from the side, from behind, or from two directions at once.</summary>
    public bool Flanked { get; set; }
    public float FlankedSince { get; set; } = -999f;
    /// <summary>Which way the squad is facing the enemy: where he first showed himself. Null until he does.</summary>
    public Vector2? Front { get; set; }
    internal float FrontFireAt { get; set; }
    /// <summary>Where the flanking fire is coming from.</summary>
    public Vector2 FlankedFrom { get; set; }
    /// <summary>Enemy known between the squad and its way to the rear.</summary>
    public bool CutOff { get; set; }
    /// <summary>Where its broken men run to and pull themselves together. Null = nowhere safe: off the field.</summary>
    public Vector2? RallyPoint { get; set; }
    public float RallyPointSet { get; set; } = -999f;
    public float BrokeAt { get; set; } = -999f;
    /// <summary>How many times the squad has broken and rallied.</summary>
    public int Rallies { get; set; }
    /// <summary>The squad gave up its attack because its nerve went (not because it was ordered to).</summary>
    public bool GaveUp { get; set; }
    /// <summary>The order it gave up, to take up again if it steadies before anyone tells it otherwise.</summary>
    public GroupOrder? GaveUpOrder { get; set; }
    /// <summary>The battalion HQ's own men: they stand and defend it whatever happens.</summary>
    public bool IsHqStaff { get; set; }
    /// <summary>A squad its company left behind to hold a key point; it answers to battalion now.</summary>
    public bool IsGarrison { get; set; }
    internal int CohesionCasualties { get; set; }
    internal float CohesionLeaderLost { get; set; } = -999f;
    internal float LastUnderFire { get; set; } = -999f;
    /// <summary>When any of the squad was last shot at.</summary>
    public float LastUnderFireTime => LastUnderFire;
    internal float NextCohesion { get; set; }
    /// <summary>When the squad last pulled back because its nerve went.</summary>
    public float LastFallBack { get; set; } = -999f;
    /// <summary>Shaken on the attack and lying where it is, shooting back.</summary>
    public bool WentToGround { get; set; }
    /// <summary>The squad knew of some enemy when cohesion was last worked out (a second ago).</summary>
    internal bool KnewOfEnemy { get; set; }
    /// <summary>Uses squad cohesion: a squad of men on foot (not tanks, crews, or an HQ).</summary>
    public bool HasCohesion => !IsVehicles && !IsCrew && !IsCarriers && !IsCompanyHq && !IsHqStaff && StartStrength >= 3;

    /// <summary>What this squad knows about the enemy: only what its own men saw or heard, or nearby squads told it.</summary>
    public SideKnowledge Knowledge { get; }

    // Squad leader's state
    public Tactic Tactic { get; set; } = Tactic.Travel;
    public float TacticStarted { get; set; }
    public string Status { get; set; } = "";
    public float NextThink { get; set; }

    /// <summary>Activity LOD: the squad's level now, and when something last needed its full attention.</summary>
    public Activity Activity { get; set; } = Activity.Contact;
    public float LastAlarm { get; set; } = -999f;
    internal GroupOrder ActivityOrder { get; set; } = (GroupOrder)(-1);
    internal Vector2 ActivityObjective { get; set; }
    public Vector2 EnemyEstimate { get; set; }
    public Vector2 FlankWaypoint { get; set; }
    public Vector2 FlankPoint { get; set; }
    public bool FlankLegTwo { get; set; }
    public float PinnedSince { get; set; } = -1f;
    public Vector2 HoldPosition { get; set; }
    /// <summary>Where the squad was told to be (or the ground it took): it goes back here after falling back.
    /// Null while it is on an advance or an attack. See docs/systems/standing-orders.md.</summary>
    public Vector2? Post { get; set; }
    /// <summary>The post was picked by a commander or the scenario (a Hold order on a chosen spot): the squad keeps to
    /// it and doesn't move to better ground on its own.</summary>
    public bool PostOrdered { get; set; }
    /// <summary>The squad leader's planned route to where he is going: waypoints, ending at the goal. Null = straight.
    /// See docs/systems/squad-routes.md.</summary>
    public List<Vector2>? Route { get; set; }
    /// <summary>The commander's march route for the current order (places to pass through), and how far along it
    /// the squad is. See docs/systems/commander-routes.md.</summary>
    public List<Vector2>? Via { get; set; }
    public int ViaIndex { get; set; }
    /// <summary>Where the march route leads (the order's goal).</summary>
    public Vector2 ViaGoal { get; set; }
    /// <summary>Where the route leads.</summary>
    public Vector2 RouteGoal { get; set; }
    /// <summary>The waypoint the squad is heading for now.</summary>
    public int RouteIndex { get; set; }
    /// <summary>A route has been asked for and not yet come back.</summary>
    internal bool RoutePending { get; set; }
    internal int RouteRequest { get; set; }
    internal float RoutePlannedAt { get; set; } = -999f;
    internal bool RouteKnewEnemy { get; set; }
    /// <summary>Breaking contact after an ambush: where the squad is getting to (null = not). See SquadBrain.Ambush.cs.</summary>
    public Vector2? BreakContactTo { get; set; }
    internal Vector2 BreakContactFrom { get; set; }
    internal float BreakContactSince { get; set; } = -999f;
    /// <summary>When the squad last reacted to an ambush (it doesn't react to the same one twice).</summary>
    public float LastBrokeContact { get; set; } = -999f;
    /// <summary>When the sergeant next looks for better cover near the post.</summary>
    internal float NextResite { get; set; }
    public int MovingTeam { get; set; } = 1;
    public GroupOrder OriginalOrder { get; set; }
    /// <summary>Digging in (Core AI Spec open question 7, docs/systems/digging-in.md): the squad's hold is a field
    /// commander's order to hold (or the end of an advance he ordered), so it digs in at once. A hold the squad fell into
    /// by itself (attack called off, halted, fallen back, rallied) is digging in on its own: only after a quiet while.</summary>
    public bool HoldOrdered { get; set; }
    /// <summary>The order the squad had when it last looked, and since when (for digging in without orders).</summary>
    internal GroupOrder OrderSeen { get; set; } = (GroupOrder)(-1);
    public float OrderSince { get; set; }
    public bool TookObjective { get; set; }
    public bool AttackFailed { get; set; }
    /// <summary>When the squad last lost its leader (-999 = never). Losing one replacement after another
    /// in quick succession is one shock to the men, not several.</summary>
    public float LeaderLostTime { get; set; } = -999f;
    /// <summary>The company this squad belongs to (or whose HQ it is), if any.</summary>
    public Company? Company { get; set; }
    /// <summary>This group is a company HQ (the commander and his radio operator), not a fighting squad.</summary>
    public bool IsCompanyHq => Company != null && Company.HqGroup == this;
    /// <summary>The squad carries a radio set.</summary>
    public bool HasRadio { get; set; }
    // What the squad has already reported to HQ, so it doesn't repeat itself.
    public bool ReportedContact { get; set; }
    public float LastSitrep { get; set; } = -999f;
    public int ReportedLossQuarter { get; set; }
    public bool ReportedPinned { get; set; }
    public bool ReportedBroken { get; set; }
    /// <summary>The fall-back it last reported (its LastFallBack time then).</summary>
    public float ReportedFallBack { get; set; } = -999f;
    public bool ReportedTaken { get; set; }
    public bool ReportedFailed { get; set; }
    /// <summary>Has been ordered to attack, advance or suppress at some point (for the time-limit result).</summary>
    public bool EverAttacked { get; set; }
    /// <summary>The Advance order is only to get somewhere (a waypoint), so arriving doesn't count as taking an objective.</summary>
    public bool MoveOnly { get; set; }
    /// <summary>The last order that reached the squad (so a company commander knows his order has arrived).</summary>
    public GroundWar.Sim.Comms.Order? LastOrderReceived { get; set; }
    /// <summary>A group of vehicles (a tank section) rather than a squad of men.</summary>
    public bool IsVehicles => Members.Count > 0 && Members.All(m => m.IsTank);
    /// <summary>A mortar section: its men work the tubes instead of fighting as a squad.</summary>
    public MortarSection? Mortars { get; set; }
    /// <summary>A battalion asset (an MG section or mortars) that the player can attach to a company.</summary>
    public bool IsAsset { get; set; }
    /// <summary>The crews of a tank platoon (milestone 8): they ride inside until they bail out.</summary>
    public bool IsCrew { get; set; }
    /// <summary>A depot's carrying party (docs/systems/supply.md): it carries supplies to the squads, and doesn't fight
    /// as a squad, report, or count as attacking.</summary>
    public bool IsCarriers { get; set; }
    /// <summary>A depot's supply truck (docs/systems/trucks.md). Also IsCarriers: not a fighting force.</summary>
    public bool IsTrucks { get; set; }
    /// <summary>A tank platoon: which half is bounding forward (the other watches over it), and since when.</summary>
    public int BoundingSection { get; set; }
    public float BoundStarted { get; set; }
    public bool PulledBack { get; set; }
    public bool IsAttacking => Order is GroupOrder.Attack or GroupOrder.Advance or GroupOrder.Suppress;

    public Group(Side side)
    {
        Side = side;
        Knowledge = new SideKnowledge(side);
    }

    public Team Gun => Teams[0];
    public Team Rifles => Teams.Count > 1 ? Teams[1] : Teams[0];

    public int CountActive => Members.Count(m => m.IsActive);
    public int CountEffective => Members.Count(m => m.IsEffective);
    /// <summary>Still on the train to the side's rail hub (docs/systems/rail-hubs-and-towns.md): not in the battle yet.</summary>
    public bool OnTrain => Members.Count > 0 && Members[0].Status == SoldierStatus.OnTrain;

    public Vector2 Centroid
    {
        get
        {
            Vector2 sum = Vector2.Zero;
            int n = 0;
            foreach (var m in Members)
                if (m.IsEffective) { sum += m.Position; n++; }
            return n > 0 ? sum / n : (Members.Count > 0 ? Members[0].Position : Objective);
        }
    }
}

/// <summary>The tubes, ammunition and fire missions of a mortar section (milestone 7).</summary>
public sealed class MortarSection
{
    public int Tubes { get; init; }
    public int AmmoHe { get; set; }
    public int AmmoSmoke { get; set; }
    public Queue<GroundWar.Sim.Comms.FireMission> Queue { get; } = new();
    public GroundWar.Sim.Comms.FireMission? Current { get; set; }
    /// <summary>When the tubes are laid on the current target and can start firing.</summary>
    public float ReadyAt { get; set; }
    public float NextRound { get; set; }
    public int Ammo(GroundWar.Sim.Comms.FireKind k) => k == GroundWar.Sim.Comms.FireKind.Smoke ? AmmoSmoke : AmmoHe;
}
