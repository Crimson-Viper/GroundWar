namespace GroundWar.Sim.Data;

// Tuning numbers for the battle. Loaded from data/rules.json; the defaults here are only a fallback.
// Every number that affects how a fight feels should live here (or in weapons.json), not in code.

public sealed class Rules
{
    public SoldierRules Soldier { get; set; } = new();
    public PerceptionRules Perception { get; set; } = new();
    public CombatRules Combat { get; set; } = new();
    public MoraleRules Morale { get; set; } = new();
    public RiskRules Risk { get; set; } = new();
    public SurrenderRules Surrender { get; set; } = new();
    public CrewRiskRules CrewRisk { get; set; } = new();
    public HullDownRules HullDown { get; set; } = new();
    public VehicleSupplyRules VehicleSupply { get; set; } = new();
    public VehicleSupportRules VehicleSupport { get; set; } = new();
    public HearingRules Hearing { get; set; } = new();
    public FireDisciplineRules FireDiscipline { get; set; } = new();
    public StandingRules Standing { get; set; } = new();
    public RouteRules Routes { get; set; } = new();
    public DrillRules Drill { get; set; } = new();
    public CloseCombatRules CloseCombat { get; set; } = new();
    public CohesionRules Cohesion { get; set; } = new();
    public AiRules Ai { get; set; } = new();
    public SquadRules Squad { get; set; } = new();
    public CommsRules Comms { get; set; } = new();
    public CompanyRules Company { get; set; } = new();
    public DefenceRules Defence { get; set; } = new();
    public SupportRules Support { get; set; } = new();
    public BattalionRules Battalion { get; set; } = new();
    public StrengthRules Strength { get; set; } = new();
    public PatrolRules Patrol { get; set; } = new();
    public FatigueRules Fatigue { get; set; } = new();
    public ReadinessRules Readiness { get; set; } = new();
    public PositionRules Positions { get; set; } = new();
    public SupplyRules Supply { get; set; } = new();
    public TruckRules Trucks { get; set; } = new();
    public WorksRules Works { get; set; } = new();
    public ActivityRules Activity { get; set; } = new();
    public TerrainRules Terrain { get; set; } = new();
}

/// <summary>Hills, woods, hedgerows and crops. See docs/systems/terrain.md.</summary>
public sealed class TerrainRules
{
    /// <summary>Height of the treetops: a line of sight passing above this clears the wood.</summary>
    public float TreeHeight { get; set; } = 8f;
    /// <summary>Metres of woodland a man can see through before the trees close the view.</summary>
    public float WoodsSightDepth { get; set; } = 30f;
    /// <summary>A trunk this close, on the side the fire comes from, counts as cover.</summary>
    public float TreeCoverDistance { get; set; } = 1.5f;
    public float WoodsProtection { get; set; } = 0.2f;
    public float TreeProtection { get; set; } = 0.6f;
    public float HedgeProtection { get; set; } = 0.4f;
    /// <summary>A man this close to a hedgerow can see (and be seen) through it.</summary>
    public float HedgePeerDistance { get; set; } = 2.5f;
    public float HedgeSpeedFactor { get; set; } = 0.3f;
    public float WoodsSpeedFactor { get; set; } = 0.8f;
    public float CropsSpeedFactor { get; set; } = 0.9f;
    /// <summary>Going uphill: speed is divided by 1 + this x the slope (so 3 makes a 1-in-5 climb 60% slower).</summary>
    public float UphillSlowdown { get; set; } = 3f;
    /// <summary>Chance-to-spot multipliers for a man in each kind of ground (1 = no help).</summary>
    public float WoodsConcealment { get; set; } = 0.5f;
    public float HedgeConcealment { get; set; } = 0.4f;
    public float CropsProneConcealment { get; set; } = 0.2f;
    public float CropsCrouchedConcealment { get; set; } = 0.5f;
    /// <summary>How far a man lying flat in crops can see. To see further (and shoot) he has to get up on a knee.</summary>
    public float CropsProneViewRange { get; set; } = 12f;
    /// <summary>How much faster a column marches along a road / a track than across open grass (commander routes).</summary>
    public float RoadSpeedFactor { get; set; } = 1.4f;
    public float TrackSpeedFactor { get; set; } = 1.15f;
    /// <summary>How much faster a vehicle drives along a road / a track than across open grass. Bigger than for men:
    /// a WW2 vehicle on a road goes about twice its cross-country speed (docs/systems/roads-for-vehicles.md).</summary>
    public float VehicleRoadSpeedFactor { get; set; } = 2f;
    public float VehicleTrackSpeedFactor { get; set; } = 1.4f;
    /// <summary>A drive at least this long (metres) is planned along the roads when that is quicker.</summary>
    public float VehicleRoadsBeyond { get; set; } = 600f;
    /// <summary>How far from the start or the goal a vehicle looks for a way onto the roads (metres).</summary>
    public float VehicleRoadReach { get; set; } = 1500f;
    /// <summary>Width of a road and of a track on the ground: a man this close to its line walks at its speed.</summary>
    public float RoadWidth { get; set; } = 6f;
    public float TrackWidth { get; set; } = 4f;
    /// <summary>How much being higher than the target helps the commander's choice of a support position (per metre).</summary>
    public float HighGroundBonus { get; set; } = 0.15f;
}

public sealed class SquadRules
{
    public float ThinkInterval { get; set; } = 1.5f;
    public float TravelStep { get; set; } = 40f;
    public float BoundStep { get; set; } = 30f;
    /// <summary>How much a squad prefers a bound that ends out of the enemy's sight (cover scores 0 to 1.2).</summary>
    public float DeadGroundBonus { get; set; } = 0.5f;
    public float RushStep { get; set; } = 22f;
    public float TeamRadius { get; set; } = 9f;
    /// <summary>Gap between men in the open, and the least a man leaves between his spot and a squad mate's (squad drill).</summary>
    public float ManSpacing { get; set; } = 5f;
    /// <summary>A moving man with a squad mate this close in front of him eases off until the gap opens (keeps his interval).</summary>
    public float KeepInterval { get; set; } = 3f;
    /// <summary>...to this share of his speed.</summary>
    public float IntervalSlowdown { get; set; } = 0.4f;
    public float MaxBoundTime { get; set; } = 40f;
    public float BoundingRange { get; set; } = 150f;
    public float ContactRange { get; set; } = 350f;
    public float PlanRange { get; set; } = 140f;
    public float QuietEndTime { get; set; } = 60f;
    public float FlankOffset { get; set; } = 50f;
    public float FlankSideStep { get; set; } = 45f;
    public float AssaultRange { get; set; } = 60f;
    public float LiftFireRange { get; set; } = 25f;
    public float EnemyQuietTime { get; set; } = 4f;
    public float PinnedAbortTime { get; set; } = 20f;
    public float FallBackStrength { get; set; } = 0.4f;
    public float FallBackStep { get; set; } = 40f;
    public float ShareRadius { get; set; } = 80f;
    public float AreaFireAccuracy { get; set; } = 0.3f;
    public float FriendlyFireSafety { get; set; } = 8f;
}

public sealed class SoldierRules
{
    public float WalkSpeed { get; set; } = 1.5f;
    public float RunSpeed { get; set; } = 3.5f;
    public float CrawlSpeed { get; set; } = 0.6f;
    public float CraterSpeedFactor { get; set; } = 0.7f;
    public float SkillMin { get; set; } = 0.8f;
    public float SkillMax { get; set; } = 1.2f;
    /// <summary>Built-in bravery: each man's is drawn around the mean with this spread (a rough bell curve),
    /// then kept between the min and max. See docs/systems/risk-tolerance.md.</summary>
    public float BraveryMean { get; set; } = 72f;
    public float BraverySpread { get; set; } = 9f;
    public float BraveryMin { get; set; } = 40f;
    public float BraveryMax { get; set; } = 95f;
    public float LeaderBraveryBonus { get; set; } = 10f;
    /// <summary>Share of men who are veterans, and how much braver a veteran is (docs/systems/leaders-and-veterans.md).</summary>
    public float VeteranShare { get; set; } = 0.1f;
    public float VeteranBraveryBonus { get; set; } = 8f;
    public float KillChanceOnHit { get; set; } = 0.45f;
}

public sealed class PerceptionRules
{
    public float Interval { get; set; } = 0.5f;
    public float ViewRange { get; set; } = 400f;
    public float AutoSpotRange { get; set; } = 25f;
    public int MaxTracked { get; set; } = 12;
    public float BaseSpotChance { get; set; } = 0.5f;
    public float FarSpotChance { get; set; } = 0.04f;
    public float FiringMultiplier { get; set; } = 4f;
    public float FiringWindow { get; set; } = 3f;
    public float MovingMultiplier { get; set; } = 1.5f;
    public float ProneMultiplier { get; set; } = 0.5f;
    /// <summary>A man lying still in woods, a hedge or crops, not firing, is far harder to pick out than the
    /// concealment alone says: nothing moves to catch the eye.</summary>
    public float StillHiddenMultiplier { get; set; } = 0.2f;
    /// <summary>...and beyond this range he can't be seen at all.</summary>
    public float StillHiddenRange { get; set; } = 60f;
    public float CoverMultiplier { get; set; } = 0.5f;
    public float ContactMemory { get; set; } = 30f;
    public float SharedContactWindow { get; set; } = 2f;
    public float MuzzleFlashRevealChance { get; set; } = 0.35f;
    /// <summary>Seconds a man who throws a grenade stays exposed, and seconds after running before he can lie hidden.</summary>
    public float ThrowExposure { get; set; } = 3f;
    public float RunExposure { get; set; } = 1.5f;
    /// <summary>A man up on his weapon aiming (engaging, between shots) is this much easier to pick out.</summary>
    public float AimingMultiplier { get; set; } = 1.5f;
}

public sealed class CombatRules
{
    public float LowWallProtection { get; set; } = 0.7f;
    public float CraterProtection { get; set; } = 0.6f;
    /// <summary>A dug foxhole: all-round protection, better than a crater.</summary>
    public float FoxholeProtection { get; set; } = 0.75f;
    /// <summary>A foxhole dug all the way down (held and worked on for a long time): what it rises to from
    /// <see cref="FoxholeProtection"/>. See docs/systems/positions.md.</summary>
    public float DeepFoxholeProtection { get; set; } = 0.9f;
    public float CoverCheckDistance { get; set; } = 1.8f;
    public float StandingHitFactor { get; set; } = 1f;
    public float CrouchedHitFactor { get; set; } = 0.6f;
    public float ProneHitFactor { get; set; } = 0.35f;
    public float MovingTargetFactor { get; set; } = 0.7f;
    public float ShakenAccuracy { get; set; } = 0.8f;
    public float SuppressionAccuracyLoss { get; set; } = 0.75f;
    public float CoverSuppressionShield { get; set; } = 0.5f;
    /// <summary>Cover up close (spec, Agreed 29 Nov 2026): against a shooter this close or closer, cover keeps only
    /// <see cref="PointBlankCoverWorth"/> of its protection, because he can fire over, around or into it.</summary>
    public float PointBlankCoverRange { get; set; } = 3f;
    /// <summary>Share of its protection that cover keeps at point blank (0 = none, 1 = full).</summary>
    public float PointBlankCoverWorth { get; set; } = 0.3f;
    /// <summary>From this range out, cover gives its full protection. Between the two ranges it rises in a straight line.</summary>
    public float FullCoverRange { get; set; } = 20f;
    /// <summary>A foxhole keeps more of its worth up close than a wall or a bush (0 = same as any cover, 1 = never fades).
    /// Exceptions like a bunker's firing slit are tuned here.</summary>
    public float FoxholeCloseKeep { get; set; } = 0.25f;

    /// <summary>How much of a piece of cover's protection is left against a shooter <paramref name="range"/> metres away.</summary>
    public float CloseCoverFactor(float range)
    {
        if (range >= FullCoverRange) return 1f;
        float span = MathF.Max(0.01f, FullCoverRange - PointBlankCoverRange);
        float t = Math.Clamp((range - PointBlankCoverRange) / span, 0f, 1f);
        return PointBlankCoverWorth + (1f - PointBlankCoverWorth) * t;
    }
}

public sealed class MoraleRules
{
    public float ShakenBelow { get; set; } = 50f;
    public float PinnedBelow { get; set; } = 32f;
    public float BrokenBelow { get; set; } = 18f;
    public float RallyAbove { get; set; } = 40f;
    public float RallySafeDistance { get; set; } = 80f;

    public float SuppressionShaken { get; set; } = 35f;
    public float SuppressionPinned { get; set; } = 55f;
    public float SuppressionNoFire { get; set; } = 80f;
    public float SuppressionMax { get; set; } = 100f;
    public float SuppressionDecayDelay { get; set; } = 1.5f;
    public float SuppressionDecayPerSecond { get; set; } = 12f;

    public float NearMissMoralePerSuppression { get; set; } = 0.08f;
    public float FriendKilled { get; set; } = 12f;
    public float FriendWounded { get; set; } = 7f;
    public float FriendRadius { get; set; } = 25f;
    public float LeaderKilled { get; set; } = 15f;
    /// <summary>Morale lost per second by a man who can see an enemy tank this close and has nothing that can hurt it.</summary>
    public float TankFearPerSecond { get; set; } = 0.8f;
    public float TankFearRange { get; set; } = 150f;
    /// <summary>Seconds after losing a leader during which losing his replacement too adds no further shock.</summary>
    public float LeaderShockWindow { get; set; } = 30f;
    public float EnemyDownSeen { get; set; } = 3f;
    public float GroupBrokenFraction { get; set; } = 0.5f;
    public float GroupBrokenShock { get; set; } = 12f;

    public float RecoverPerSecond { get; set; } = 0.4f;
    public float RecoverInCoverPerSecond { get; set; } = 0.3f;
    public float RecoverLeaderNearbyPerSecond { get; set; } = 0.3f;
    public float LeaderRadius { get; set; } = 25f;
    public float AloneDrainPerSecond { get; set; } = 0.3f;
    public float AloneRadius { get; set; } = 15f;
    public float NoAmmoDrainPerSecond { get; set; } = 0.5f;
    public float QuietSuppression { get; set; } = 10f;
}

/// <summary>Hearing: gunfire and movement give a rough position, never a sighting.
/// See docs/systems/hearing-and-holding-fire.md.</summary>
public sealed class HearingRules
{
    /// <summary>How far a squad hears a rifle, a machine gun, and a heavy weapon (bazooka, anti-tank rifle).</summary>
    public float RifleRange { get; set; } = 500f;
    public float MachineGunRange { get; set; } = 800f;
    public float HeavyRange { get; set; } = 900f;
    /// <summary>A shooter is heard at most once every this many seconds (one burst, not every round).</summary>
    public float ShotInterval { get; set; } = 2f;
    /// <summary>The guessed position is off by about this many metres, plus this share of the distance.</summary>
    public float ErrorBase { get; set; } = 5f;
    public float ErrorPerMetre { get; set; } = 0.08f;
    /// <summary>How sure a heard position is (a sighting is 1.0, a muzzle flash 0.5).</summary>
    public float Confidence { get; set; } = 0.3f;
    /// <summary>Men running (not walking or crawling) are heard this close; tanks this close whenever they move.</summary>
    public float RunningRange { get; set; } = 40f;
    public float TankRange { get; set; } = 300f;
}

/// <summary>Holding fire: ambushes, rules of engagement and saving the last rounds.
/// See docs/systems/hearing-and-holding-fire.md.</summary>
public sealed class FireDisciplineRules
{
    /// <summary>A hidden squad holding ground opens fire when an enemy it can see comes this close.</summary>
    public float AmbushOpenRange { get; set; } = 100f;
    /// <summary>...once they stop getting closer, or at once when they come this close.</summary>
    public float AmbushPointBlank { get; set; } = 50f;
    /// <summary>...or when it has stopped getting closer for this long (it halted short of the killing ground).</summary>
    public float AmbushStallTime { get; set; } = 5f;
    /// <summary>Share of its men in concealment (woods, hedge, crops) for a squad to count as hidden.</summary>
    public float ConcealedShare { get; set; } = 0.5f;
    /// <summary>A spot counts as concealment when it cuts the chance of being seen to this or less.</summary>
    public float ConcealmentAtMost { get; set; } = 0.7f;
    /// <summary>The squad counts as spotted if the enemy has seen one of its men this recently.</summary>
    public float SpottedWindow { get; set; } = 10f;
    /// <summary>After this long with no shots near it and nobody seeing it, a sprung ambush is set again.</summary>
    public float ResetQuietTime { get; set; } = 60f;
    /// <summary>"Hold fire" orders still allow shooting at an enemy this close (self-defence).</summary>
    public float SelfDefenceRange { get; set; } = 30f;
    /// <summary>"Return fire" squads shoot for this long after being shot at.</summary>
    public float ReturnFireWindow { get; set; } = 10f;
    /// <summary>Under this share of his ammunition left, a man saves rounds: no covering fire, only good shots, slower.</summary>
    public float LowAmmoShare { get; set; } = 0.3f;
    public float LowAmmoMinHitChance { get; set; } = 0.06f;
    public float LowAmmoSlowdown { get; set; } = 1.5f;
    /// <summary>Saving ammunition (docs/systems/saving-ammunition.md): under this share of his load a man starts letting
    /// long shots go; the furthest he fires shrinks with his rounds down to SaveAmmoRange (m) when nearly out. A man firing
    /// at him, or one within point-blank range, is always fair game. 0 turns it off.</summary>
    public float SaveAmmoShare { get; set; } = 0.5f;
    public float SaveAmmoRange { get; set; } = 80f;
}

/// <summary>Standing habits of a squad with no new orders: contest the ground from the best cover, go back to its
/// post after a fight; and wounded men crawling into cover. See docs/systems/standing-orders.md.</summary>
public sealed class StandingRules
{
    /// <summary>A holding squad looks for better cover up to this far from its post.</summary>
    public float ContestLeash { get; set; } = 60f;
    /// <summary>Seconds between the sergeant's looks for a better spot.</summary>
    public float ResiteInterval { get; set; } = 30f;
    /// <summary>He only moves the squad if the new spot scores this much better (0 to 1.3 scale).</summary>
    public float ResiteGain { get; set; } = 0.3f;
    /// <summary>A cover spot counts if it protects this well against fire from the front.</summary>
    public float GoodCover { get; set; } = 0.3f;
    /// <summary>Not under fire for this long before the squad moves to a better spot.</summary>
    public float ResiteQuietTime { get; set; } = 15f;
    /// <summary>After a fall-back, this long with nobody shooting at the squad before it goes back to its post.</summary>
    public float ReturnQuietTime { get; set; } = 60f;
    /// <summary>...and no enemy known this close to the post in the last ReturnQuietTime seconds.</summary>
    public float PostClearRange { get; set; } = 80f;
    /// <summary>A holding squad this far beyond its area, with no enemy about, moves there as a squad.</summary>
    public float TravelBeyond { get; set; } = 30f;
    /// <summary>A wounded man crawls to cover this close, if it is clearly better than where he fell.</summary>
    public float WoundedCrawlRadius { get; set; } = 6f;
    /// <summary>Wounded men crawl at this share of normal crawling speed.</summary>
    public float WoundedCrawlSpeed { get; set; } = 0.5f;
}

/// <summary>Risk tolerance and danger: when self-preservation takes over from orders.
/// See docs/systems/risk-tolerance.md.</summary>
/// <summary>Surrender and running to the rear (Core AI Spec open question 1; docs/systems/surrender.md).</summary>
public sealed class SurrenderRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>An enemy this close who can see him can take him.</summary>
    public float Range { get; set; } = 30f;
    /// <summary>A broken man gives up when an enemy who can see him is this close.</summary>
    public float BrokenRange { get; set; } = 25f;
    /// <summary>Chance he gives up each time he thinks while cornered (so not every cornered man gives up at once).</summary>
    public float ChancePerThink { get; set; } = 0.35f;
    /// <summary>No effective squad mate this close: the men round him are gone.</summary>
    public float MatesRadius { get; set; } = 20f;
    /// <summary>Men this close who are just as cornered give up with him.</summary>
    public float GroupRadius { get; set; } = 15f;
    /// <summary>Running to the rear: past tolerance this many times over with no cover in reach, he runs back...</summary>
    public float RunToRearRatio { get; set; } = 1.6f;
    /// <summary>...to cover up to this far that is no nearer the enemy, or else this far straight back.</summary>
    public float RunToRearRadius { get; set; } = 100f;
    public float RunToRearDistance { get; set; } = 60f;
}

public sealed class RiskRules
{
    // Tolerance = nerve + leader nearby - squad losses - out of ammunition.
    /// <summary>Added while his own unhurt sergeant or his company's officer is within LeaderRadius.</summary>
    public float LeaderNearby { get; set; } = 8f;
    public float LeaderRadius { get; set; } = 30f;
    /// <summary>A veteran steadies men this close to him (a sergeant or officer: LeaderRadius).</summary>
    public float VeteranRadius { get; set; } = 20f;
    /// <summary>Taken off for the whole squad gone (scaled by the share of the squad killed, wounded or run).</summary>
    public float SquadLosses { get; set; } = 30f;
    public float NoAmmo { get; set; } = 15f;

    // Danger = fire (suppression, less what his cover stops, more from the flank) + enemy close + alone + tank.
    /// <summary>Danger per point of suppression (the fire on him), before cover and direction.</summary>
    public float FireWeight { get; set; } = 1.3f;
    /// <summary>Share of the fire danger that good cover facing the fire takes away (at 100% protection).</summary>
    public float CoverEase { get; set; } = 0.5f;
    /// <summary>Fire from more than FlankAngle degrees off the squad's front counts this much more.</summary>
    public float FlankFactor { get; set; } = 1.3f;
    public float FlankAngle { get; set; } = 70f;
    /// <summary>Fire from a shooter his squad didn't know about counts this much more, for SurpriseTime seconds.</summary>
    public float SurpriseFactor { get; set; } = 2f;
    public float SurpriseTime { get; set; } = 4f;
    /// <summary>Hidden in woods or standing crops, fire frightens him this much (he believes he can't be seen).</summary>
    public float ConcealedFactor { get; set; } = 0.75f;
    /// <summary>A known enemy this close adds up to CloseDanger (scaled by how close, halved in good cover).</summary>
    public float CloseRange { get; set; } = 60f;
    public float CloseDanger { get; set; } = 25f;
    public float AloneDanger { get; set; } = 8f;
    /// <summary>An enemy tank he can see inside morale.tankFearRange and has nothing to hurt it with.</summary>
    public float TankDanger { get; set; } = 25f;
    /// <summary>One of our own tanks within FriendlyTankRadius: enemy-tank fear and danger times FriendlyTankEase
    /// (tanks and infantry together, docs/systems/vehicle-support.md).</summary>
    public float FriendlyTankRadius { get; set; } = 40f;
    public float FriendlyTankEase { get; set; } = 0.5f;

    // When danger passes tolerance he is "pinned" (survival mode). He goes back to his orders once danger falls
    // below ResumeRatio x tolerance. Over ShakenRatio he is shaken; over HeadsDownRatio he won't even shoot back.
    public float ShakenRatio { get; set; } = 0.6f;
    public float ResumeRatio { get; set; } = 0.8f;
    public float HeadsDownRatio { get; set; } = 1.4f;
    /// <summary>An assaulting man keeps going until danger is this many times his tolerance.</summary>
    public float AssaultRatio { get; set; } = 1.4f;

    // The survival reaction, chosen from where he is.
    /// <summary>Cover here at least this good against the fire: go to ground where he is.</summary>
    public float GoodCover { get; set; } = 0.5f;
    /// <summary>Better cover within this many metres: crawl to it.</summary>
    public float CrawlRadius { get; set; } = 8f;
    /// <summary>Otherwise cover up to this far away that isn't closer to the enemy: run back to it.</summary>
    public float FallBackRadius { get; set; } = 40f;
}

/// <summary>The squad's nerve as a unit. See docs/systems/morale-and-suppression.md ("Squad cohesion").</summary>
public sealed class CohesionRules
{
    /// <summary>Below these the squad is shaken (goes to ground), wavering (gives up the attack or falls back)
    /// and broken (runs for its rally point).</summary>
    public float ShakenBelow { get; set; } = 60f;
    public float WaveringBelow { get; set; } = 40f;
    public float BrokenBelow { get; set; } = 20f;
    /// <summary>A state only lifts once cohesion is this far back above its line, so a squad doesn't flicker.</summary>
    public float Hysteresis { get; set; } = 8f;
    /// <summary>Lost for each man hit, for a squad of ten (a smaller squad feels each loss more).</summary>
    public float CasualtyShock { get; set; } = 14f;
    /// <summary>The most cohesion a squad can have falls by this much for each 1% of its men hit.</summary>
    public float CeilingPerLossPercent { get; set; } = 1.9f;
    public float LeaderLost { get; set; } = 12f;
    /// <summary>Lost per second with every man pinned (in proportion with fewer).</summary>
    public float PinnedDrainPerSecond { get; set; } = 0.4f;
    /// <summary>Fire from the side or from two directions at once: lost at once, then per second while it lasts.</summary>
    public float FlankedShock { get; set; } = 14f;
    public float FlankedDrainPerSecond { get; set; } = 1.2f;
    /// <summary>Degrees off the squad's front beyond which incoming fire counts as from the flank.</summary>
    public float FlankAngle { get; set; } = 70f;
    /// <summary>Each man also loses this much of his own morale when the squad finds itself flanked.</summary>
    public float FlankedMoraleShock { get; set; } = 6f;
    /// <summary>Seconds of fire from the new direction before a defending squad has turned to face it.</summary>
    public float TurnToFaceTime { get; set; } = 20f;
    /// <summary>Enemy known behind the squad, between it and its way out.</summary>
    public float CutOffDrainPerSecond { get; set; } = 1.0f;
    public float CutOffRange { get; set; } = 150f;
    /// <summary>Coming under fire with no idea the enemy was there; doubled inside AmbushRange.</summary>
    public float SurpriseShock { get; set; } = 8f;
    public float AmbushRange { get; set; } = 80f;
    /// <summary>A squad of the same side breaking within this distance.</summary>
    public float NeighbourBroke { get; set; } = 8f;
    public float NeighbourRadius { get; set; } = 120f;
    /// <summary>Regained per second once nobody has shot at the squad for QuietTime seconds; more with a sergeant.</summary>
    public float RecoverPerSecond { get; set; } = 0.5f;
    public float RecoverWithLeaderPerSecond { get; set; } = 0.3f;
    public float QuietTime { get; set; } = 8f;
    /// <summary>A broken squad rallies when its cohesion is back above this (and it has been left alone).</summary>
    public float RallyAt { get; set; } = 32f;
    /// <summary>How far to the rear a broken squad runs before it stops to pull itself together.</summary>
    public float RallyDistance { get; set; } = 110f;
    public float RallyRadius { get; set; } = 12f;
    /// <summary>An enemy known this close to the rally point (or fire falling on it) and the men keep running.</summary>
    public float RallyDangerDistance { get; set; } = 60f;
    /// <summary>A wavering squad that gives up an attack pulls back this far.</summary>
    public float PullBackDistance { get; set; } = 60f;
}

public sealed class AiRules
{
    public float ThinkInterval { get; set; } = 0.4f;
    public float CoverSearchRadius { get; set; } = 25f;
    public float SuppressedCoverSearchRadius { get; set; } = 8f;
    public float StickinessBonus { get; set; } = 10f;
    /// <summary>Seconds of digging for one man to dig a foxhole (shortened from real life so it shows in a battle).</summary>
    public float DigTime { get; set; } = 90f;
    /// <summary>A man only digs if nobody has shot at him for this many seconds.</summary>
    public float DigQuietTime { get; set; } = 10f;
    /// <summary>Digging in without orders (docs/systems/digging-in.md): a squad holding where it ended up by itself, or
    /// sitting in a support position, starts digging after this long with no new order and no fire on the man. -1 = never.</summary>
    public float UnorderedDigTime { get; set; } = 180f;
    public float UnderFireWindow { get; set; } = 5f;
    public float MapEdgeRoutDistance { get; set; } = 4f;
    /// <summary>A broken man this close to his side's rail hub runs for it, and leaves the battlefield there by train,
    /// instead of running for the map edge (docs/systems/rail-hubs-and-towns.md).</summary>
    public float FleeToHubWithin { get; set; } = 400f;
    /// <summary>Point-blank threat first (spec, Agreed 29 Nov 2026): an enemy this close outranks every other target,
    /// even one firing at him.</summary>
    public float PointBlankRange { get; set; } = 8f;
}

/// <summary>How orders and reports travel between HQ and squads (milestone 4). See docs/systems/messages-and-delay.md.</summary>
public sealed class CommsRules
{
    /// <summary>Seconds for a telephone message: cranking the handset, getting the right man, saying it.</summary>
    public float PhoneDelay { get; set; } = 12f;
    public float PhoneDelayJitter { get; set; } = 5f;
    /// <summary>A squad can use a phone line if its sergeant is this close to the line's end.</summary>
    public float PhoneReach { get; set; } = 25f;
    /// <summary>A shell bursting this close to a cable cuts it.</summary>
    public float LineCutRadius { get; set; } = 3f;
    /// <summary>Seconds for a radio message: coding it, sending, decoding.</summary>
    public float RadioDelay { get; set; } = 30f;
    public float RadioDelayJitter { get; set; } = 10f;
    /// <summary>Chance a radio message doesn't get through first time and has to be sent again (double the delay).</summary>
    public float RadioRepeatChance { get; set; } = 0.15f;
    /// <summary>Seconds from a flare going up to the squad acting on it.</summary>
    public float FlareDelay { get; set; } = 6f;
    /// <summary>A squad sees a flare if its sergeant has a clear line to HQ within this range.</summary>
    public float FlareRange { get; set; } = 1500f;
    /// <summary>Metres a second a runner covers (running, taking cover now and then).</summary>
    public float RunnerSpeed { get; set; } = 3f;
    /// <summary>Enemies who can see a runner within this range may shoot him.</summary>
    public float RunnerDangerRange { get; set; } = 250f;
    /// <summary>A runner with further than this to go plans his way on the map bake (the squad leaders' 64 m route
    /// graph) and finds his path on the 1 m grid only for the next stretch. 0 = always search the whole way on the
    /// 1 m grid, as before. See docs/systems/performance.md.</summary>
    public float RunnerPlanBeyond { get; set; } = 150f;
    /// <summary>He plans the long way again once the squad he is looking for has moved this far.</summary>
    public float RunnerReplanMoved { get; set; } = 100f;
    /// <summary>Chance a second that a runner is hit, per enemy that can see him, at point blank (less further out).</summary>
    public float RunnerHitPerSecond { get; set; } = 0.004f;
    /// <summary>When a runner carrying an order is shot, HQ sends the order again this many seconds later (when he hasn't come back).</summary>
    public float RunnerLostResend { get; set; } = 60f;
    /// <summary>Squads in contact send a situation report this often.</summary>
    public float SitrepInterval { get; set; } = 30f;
    /// <summary>HQ forgets a sighting this long after the enemy was last seen (it keeps old news longer than a squad does).</summary>
    public float HqContactMemory { get; set; } = 120f;
    /// <summary>True: the player sees the enemy only as reports reach HQ. False: as soon as any of their soldiers sees him.</summary>
    public bool PlayerSeesReportsOnly { get; set; } = true;

    // Inside a company (milestone 5): the commander and his squads.
    /// <summary>A squad sergeant this close to his company commander just shouts (or walks over).</summary>
    public float VoiceRange { get; set; } = 60f;
    public float VoiceDelay { get; set; } = 3f;
    /// <summary>Seconds for a message on the company's own short-range radio net (plain speech, no coding).</summary>
    public float CompanyRadioDelay { get; set; } = 10f;
    public float CompanyRadioDelayJitter { get; set; } = 4f;
    /// <summary>A company commander sends battalion a situation report this often.</summary>
    public float CompanySitrepInterval { get; set; } = 60f;
    /// <summary>A brief-back plan starts this long after HQ hears it, unless the player approves or rejects it first.</summary>
    public float BriefBackWait { get; set; } = 10f;
    /// <summary>Seconds for HQ's "approved" or "rejected" to reach a commander who is waiting on the radio for it.</summary>
    public float BriefBackReplyDelay { get; set; } = 5f;
}

/// <summary>How company commanders weigh plans (milestone 5). See docs/systems/company-commander.md.</summary>
public sealed class CompanyRules
{
    /// <summary>Base expected loss (fraction of the company) above which a plan is a death trap. Traits move it.</summary>
    public float DeathTrapLoss { get; set; } = 0.35f;
    /// <summary>A plan whose chance of success is below this is a death trap too.</summary>
    public float DeathTrapSuccess { get; set; } = 0.3f;
    /// <summary>Fire value of an enemy the commander assumes is on an objective he knows nothing about (plus 2 per point of caution).</summary>
    public float AssumedEnemyFire { get; set; } = 6f;
    /// <summary>How deadly a second of exposure to one point of enemy fire is (tunes expected losses).</summary>
    public float ExposureLethality { get; set; } = 0.00045f;
    /// <summary>Seconds after a company commander goes down before the leader of his strongest steady squad takes
    /// over (negative: nobody ever does). The new man is this much worse in competence and initiative.</summary>
    public float SuccessorDelay { get; set; } = 120f;
    public int SuccessorPenalty { get; set; } = 1;
    /// <summary>A move-up phase is given extra time for a long march: for the squad with furthest to go, this many
    /// seconds per metre (by the commander's reckoning of the march) beyond the first <see cref="MarchFree"/> metres.</summary>
    public float MarchSecondsPerMetre { get; set; } = 1f;
    public float MarchFree { get; set; } = 300f;
    /// <summary>Moving up: once two thirds of his squads are in place he waits this long (s) for the rest, then goes on.</summary>
    public float StragglerWait { get; set; } = 90f;
    /// <summary>Distance from the objective of the start line, the support position and the flank assembly area.</summary>
    public float StartLineDistance { get; set; } = 170f;
    public float SupportDistance { get; set; } = 130f;
    public float FlankWidth { get; set; } = 70f;
    /// <summary>Seconds the support squad fires before the flankers go in.</summary>
    public float EstablishFireTime { get; set; } = 20f;
    /// <summary>Distance the company HQ keeps behind its squads.</summary>
    public float HqBehind { get; set; } = 60f;
    /// <summary>Losing this fraction of the men he had when he made the plan makes the commander think again.</summary>
    public float ReplanLoss { get; set; } = 0.35f;
    /// <summary>After this many new plans for one order, he stops and holds.</summary>
    public int MaxReplans { get; set; } = 2;
}

/// <summary>Battalion support (milestone 7): mortars, smoke and fire requests. See docs/systems/support-fire.md.</summary>
public sealed class SupportRules
{
    /// <summary>Incoming! (spec, Agreed 29 Nov 2026). Seconds before a shell lands that men near the spot hear it coming.
    /// A heavy shell whistles in from further off than a mortar bomb, which comes down almost silently.</summary>
    public float ShellWarning { get; set; } = 2.5f;
    public float MortarWarning { get; set; } = 1.2f;
    /// <summary>Men within this share of a round's fear radius hear it coming.</summary>
    public float WarningRadiusFactor { get; set; } = 1f;
    /// <summary>Chance a man reacts in time once shells have already landed close by in this fire mission,
    /// and for the very first rounds, which catch men by surprise.</summary>
    public float WarningHeedChance { get; set; } = 0.85f;
    public float FirstRoundHeedChance { get; set; } = 0.35f;
    /// <summary>Seconds he stays flat after the round lands before getting up or moving on.</summary>
    public float FlatAfterLanding { get; set; } = 2f;
    /// <summary>Fear (suppression) from the sound alone, before the round lands.</summary>
    public float WarningFear { get; set; } = 8f;

    /// <summary>Seconds for a mortar section to lay its tubes on a new target before the first round.</summary>
    public float SetUpTime { get; set; } = 12f;
    /// <summary>Seconds between rounds from one tube.</summary>
    public float RoundInterval { get; set; } = 5f;
    /// <summary>Time of flight: this many seconds, plus one per <see cref="FlightSpeed"/> metres.</summary>
    public float FlightTime { get; set; } = 8f;
    public float FlightSpeed { get; set; } = 150f;
    /// <summary>Spread of the first rounds (metres, one standard deviation), and of later ones once the fall of
    /// shot has been corrected.</summary>
    public float FirstSpread { get; set; } = 30f;
    public float AdjustedSpread { get; set; } = 14f;
    /// <summary>Mortars can't fire closer than this, or further.</summary>
    public float MinRange { get; set; } = 80f;
    public float MaxRange { get; set; } = 2500f;
    /// <summary>Two crew are needed to work each tube.</summary>
    public int CrewPerTube { get; set; } = 2;
    /// <summary>Smoke: full radius of one round's cloud (metres), how long it lasts, how long it takes to build up.</summary>
    public float SmokeRadius { get; set; } = 14f;
    public float SmokeDuration { get; set; } = 75f;
    public float SmokeGrowTime { get; set; } = 6f;
    /// <summary>Wind in metres per second (x, y): smoke drifts with it.</summary>
    public float[] Wind { get; set; } = { 0.4f, 0.15f };
    /// <summary>Rounds a commander asks for: HE prep fire, smoke, and quick fire on a machine gun.</summary>
    public int PrepRounds { get; set; } = 9;
    public int SmokeRounds { get; set; } = 6;
    public int QuickRounds { get; set; } = 4;
    /// <summary>Seconds a company commander waits between his own fire requests on the same area.</summary>
    public float RequestCooldown { get; set; } = 90f;
    /// <summary>Friendly troops closer than this to a target make the commander lift or shift the fire.</summary>
    public float DangerClose { get; set; } = 60f;
    /// <summary>A defending commander fires on attackers seen within this distance of his position.</summary>
    public float DefensiveFireRange { get; set; } = 350f;

    /// <summary>Artillery (guns off the map): seconds for the call to reach the guns by radio, to lay them, between
    /// rounds from one gun, and in flight; spread of the first and of corrected rounds (metres).</summary>
    public float ArtilleryCallDelay { get; set; } = 25f;
    public float ArtillerySetUpTime { get; set; } = 20f;
    public float ArtilleryRoundInterval { get; set; } = 8f;
    public float ArtilleryFlightTime { get; set; } = 25f;
    public float ArtilleryFirstSpread { get; set; } = 55f;
    public float ArtilleryAdjustedSpread { get; set; } = 28f;
    /// <summary>Rounds battalion asks for in one artillery mission.</summary>
    public int ArtilleryRounds { get; set; } = 8;
}

/// <summary>Battalion commanders and HQs (milestone 7, part 2). See docs/systems/battalion-commander.md.</summary>
public sealed class BattalionRules
{
    /// <summary>Seconds between a battalion commander's looks at the battle.</summary>
    public float ThinkInterval { get; set; } = 20f;
    /// <summary>An HQ is destroyed when enemy men are within this many metres of it and none of its own are, for
    /// <see cref="HqCaptureTime"/> seconds.</summary>
    public float HqCaptureRadius { get; set; } = 30f;
    public float HqCaptureTime { get; set; } = 15f;
    /// <summary>A company with at least this fraction of its men fit is fresh enough to attack.</summary>
    public float FreshStrength { get; set; } = 0.55f;
    /// <summary>Below this fraction a company is spent: it holds where it is.</summary>
    public float SpentStrength { get; set; } = 0.3f;
    /// <summary>Seconds after a failed attack before the same place is tried again.</summary>
    public float RetryDelay { get; set; } = 180f;
    /// <summary>Seconds he waits on a company that refused before insisting or giving up on that place.</summary>
    public float RefusalWait { get; set; } = 120f;
    /// <summary>An attack that hasn't taken its key point after this long is treated as having failed.</summary>
    /// <summary>Companies he sends against one key point together (concentration of force).</summary>
    public int CompaniesPerAttack { get; set; } = 2;
    /// <summary>An attack not done this long after the order counts as failed (plus the march allowance below).</summary>
    public float AttackTimeLimit { get; set; } = 900f;
    /// <summary>On a big map the march to the place can take longer than the attack itself: a company marching more
    /// than this many metres (by the commander's reckoning, Battle.MarchCost) gets extra time for the rest of the way...</summary>
    public float AttackMarchBeyond { get; set; } = 1000f;
    /// <summary>...at this many seconds per metre (1 s/m: a company marching in bounds, halting, keeping together).</summary>
    public float AttackMarchSecondsPerMetre { get; set; } = 1f;
    /// <summary>After a long march, the attack's time limit starts when the company is this close (m) to the place.</summary>
    public float AttackArriveRange { get; set; } = 500f;
    /// <summary>Enemy known this close to a key point count as being at it (on top of its radius).</summary>
    public float KeyPointRange { get; set; } = 40f;
    /// <summary>Enemy known this close to his HQ make a defender send his reserve to guard it.</summary>
    public float HqThreatRange { get; set; } = 350f;
    /// <summary>An attacker whose HQ guard has seen no enemy near the HQ for this long (s) is free again.</summary>
    public float HqGuardStandDown { get; set; } = 600f;
    /// <summary>Companies sent against a place together are given an H-hour: now + <see cref="HHourMargin"/> seconds
    /// (orders, planning, forming up) + this many seconds per metre of the longest march among them.</summary>
    public bool HHour { get; set; } = true;
    public float HHourSecondsPerMetre { get; set; } = 0.9f;
    public float HHourMargin { get; set; } = 300f;
    /// <summary>He gives his machine-gun sections and unattached tank platoons to companies himself: an attacker
    /// to his attacks, a defender to the companies holding key points.</summary>
    public bool AttachSupport { get; set; } = true;
    /// <summary>A company's "hard pressed, no reserve left" is acted on if it is no older than this (s).</summary>
    public float HelpFresh { get; set; } = 240f;
    /// <summary>He helps a hard-pressed company with guns on enemy known within this far (m) of it.</summary>
    public float HelpFireRange { get; set; } = 300f;
    /// <summary>A company taken off a key point it holds is told to leave a squad there as a garrison.</summary>
    public bool GarrisonTowns { get; set; } = true;
    /// <summary>A company leaves a garrison only if it has at least this many steady rifle squads...</summary>
    public int GarrisonMinSquads { get; set; } = 5;
    /// <summary>...each with at least this many fit men (a squad smaller than this is no garrison).</summary>
    public int GarrisonMinMen { get; set; } = 5;
    /// <summary>Seconds between his artillery missions, the fewest enemy known together worth one, and how close to
    /// his own men he won't fire.</summary>
    public float ArtilleryCooldown { get; set; } = 120f;
    public int ArtilleryMinTargets { get; set; } = 5;
    public float ArtilleryDangerClose { get; set; } = 110f;
    /// <summary>Sightings older than this (seconds) are too stale to fire on or count.</summary>
    public float ContactAge { get; set; } = 90f;
}

/// <summary>Squad route planning on the map bake. See docs/systems/squad-routes.md.</summary>
public sealed class RouteRules
{
    /// <summary>A commander gives a march route (via the area-and-road graph) for a move longer than this (metres).</summary>
    public float CommanderBeyond { get; set; } = 600f;
    /// <summary>A squad counts a place on the march route as passed within this distance (metres).</summary>
    public float ViaReach { get; set; } = 60f;
    /// <summary>Places on the march route this close to the start or the goal are left out (metres).</summary>
    public float ViaTrim { get; set; } = 150f;
    /// <summary>The march route only applies while the squad is heading for the goal it was given for (within this).</summary>
    public float ViaGoalMatch { get; set; } = 30f;
    /// <summary>A squad leader plans a route for any move longer than this; shorter ones go straight.</summary>
    public float PlanBeyond { get; set; } = 100f;
    /// <summary>Route-graph pockets searched per tick, shared by every squad (keeps re-planning from stalling the battle).</summary>
    public int BudgetPerTick { get; set; } = 4000;
    /// <summary>While the squad knows of the enemy, it re-plans its route this often (seconds).</summary>
    public float ReplanInterval { get; set; } = 30f;
    /// <summary>Enemies seen within this many seconds count when working out which ground they watch.</summary>
    public float ContactMemory { get; set; } = 120f;
    /// <summary>At most this many known enemy positions (one per sector, nearest first) shape a route.</summary>
    public int MaxWatchers { get; set; } = 16;
    /// <summary>Ground within this range that a known enemy can see costs more.</summary>
    public float WatchRange { get; set; } = 800f;
    /// <summary>How much more: up to 1 + this, for open ground right next to him.</summary>
    public float WatchWeight { get; set; } = 3f;
    /// <summary>The squad counts a waypoint as reached when its middle is this close.</summary>
    public float WaypointReach { get; set; } = 15f;
}

/// <summary>Squad battle drill: reacting to an ambush. See docs/systems/squad-drill.md.</summary>
public sealed class DrillRules
{
    /// <summary>A squad on the move fired on by an enemy this close (not the one on its objective) is ambushed.</summary>
    public float AmbushRange { get; set; } = 150f;
    /// <summary>An enemy this close to the squad's objective is the fight it came for, not an ambush.</summary>
    public float ObjectiveClear { get; set; } = 60f;
    /// <summary>Ambushed this close, a steady squad with enough men assaults straight through.</summary>
    public float AssaultThroughRange { get; set; } = 40f;
    /// <summary>...with at least this share of its men still fighting.</summary>
    public float AssaultThroughStrength { get; set; } = 0.7f;
    /// <summary>Otherwise it breaks contact to a spot about this far away, out of the ambushers' sight if it can.</summary>
    public float BreakContactDistance { get; set; } = 80f;
    /// <summary>It gives up getting clear after this long and carries on.</summary>
    public float BreakContactTime { get; set; } = 90f;
    /// <summary>After reacting to an ambush it won't react to another for this long (seconds).</summary>
    public float AmbushCooldown { get; set; } = 90f;
}

/// <summary>Close combat: hand grenades and the squad leader's submachine gun (docs/systems/squad-drill.md).</summary>
public sealed class CloseCombatRules
{
    /// <summary>Hand grenades each rifleman and squad leader carries (machine gunners carry none).</summary>
    public int GrenadesPerMan { get; set; } = 2;
    /// <summary>The furthest a man throws one, and the nearest he throws at (closer, he'd catch it himself).</summary>
    public float ThrowRange { get; set; } = 30f;
    public float MinThrowRange { get; set; } = 8f;
    /// <summary>He only throws at an enemy behind cover (this much protection from him), unless he is assaulting or
    /// the enemy is within <see cref="AlwaysThrowRange"/>.</summary>
    public float ThrowAtCover { get; set; } = 0.3f;
    public float AlwaysThrowRange { get; set; } = 20f;
    /// <summary>No throw if a squad mate is this close to where it would land.</summary>
    public float FriendClear { get; set; } = 8f;
    /// <summary>Seconds from the throw to the bang (flight and fuse).</summary>
    public float Fuse { get; set; } = 2.5f;
    /// <summary>How far from the aim it lands: this many metres plus a share of the distance.</summary>
    public float ScatterBase { get; set; } = 1.5f;
    public float ScatterPerMetre { get; set; } = 0.1f;
    /// <summary>Seconds between one man's throws, and between looks for a chance to throw.</summary>
    public float ThrowCooldown { get; set; } = 8f;
    public float CheckInterval { get; set; } = 1f;
    /// <summary>The squad leader of a rifle squad carries a submachine gun ("smg" in weapons.json), not a rifle.</summary>
    public bool LeaderSmg { get; set; } = true;
}

/// <summary>The company commander on the defence: a squad kept back, sent to help a post that is pressed and to
/// retake one that is lost (docs/systems/company-defence.md).</summary>
public sealed class DefenceRules
{
    /// <summary>With at least this many rifle squads (five riflemen or more), he keeps one back in reserve.</summary>
    public int ReserveMinSquads { get; set; } = 3;
    /// <summary>How far behind the line the reserve waits, in metres.</summary>
    public float ReserveBehind { get; set; } = 60f;
    /// <summary>A squad the scenario put at least this far behind the rest of the company is his reserve.</summary>
    public float ReserveDepth { get; set; } = 40f;
    /// <summary>Told to hold where his squads already are (all within this of the objective's edge): they keep their posts.</summary>
    public float InPlaceRange { get; set; } = 80f;
    /// <summary>A post is pressed when this many enemy, for each fit man holding it, are known within
    /// <see cref="PressedRange"/> of it (and at least <see cref="PressedMin"/>), or any are and its squad has said it is pinned.</summary>
    public float PressedRange { get; set; } = 120f;
    public float PressedRatio { get; set; } = 1f;
    public int PressedMin { get; set; } = 3;
    /// <summary>The reserve goes to ground this far behind a pressed post, to back it up.</summary>
    public float ReinforceBehind { get; set; } = 30f;
    /// <summary>A reinforcing reserve goes back to its own spot once no enemy has been seen near the post this long.</summary>
    public float StandDownTime { get; set; } = 90f;
    /// <summary>A post is lost when enemy are known this close to it and its squad has broken, fallen back or is
    /// down to <see cref="LostStrength"/> of its men.</summary>
    public float LostRange { get; set; } = 40f;
    public float LostStrength { get; set; } = 0.4f;
    /// <summary>Enemy counted as holding a lost post: those known this close to it.</summary>
    public float EnemyOnPostRange { get; set; } = 60f;
    /// <summary>He counterattacks with the reserve when it has this many fit men for each enemy on the post. A
    /// cautious man wants 15% more per point of caution over aggression; a bold man less.</summary>
    public float CounterattackRatio { get; set; } = 1.5f;
    /// <summary>A counterattack that hasn't retaken the post after this long has failed.</summary>
    public float CounterattackTime { get; set; } = 240f;
    /// <summary>Contacts older than this are not counted (seconds).</summary>
    public float ContactAge { get; set; } = 30f;
    /// <summary>"Hard pressed, no reserve left": he tells battalion no more often than this.</summary>
    public float HelpInterval { get; set; } = 180f;
}

/// <summary>The battalion commander's strength map and attack thresholds (docs/systems/strength-map.md).</summary>
public sealed class StrengthRules
{
    /// <summary>Suspected vs confirmed (spec, Agreed 29 Nov 2026). A report at least this sure (a sighting is 1, a
    /// muzzle flash 0.5) confirms a group; below it (heard only, 0.3) the group is only suspected.</summary>
    public float ConfirmedConfidence { get; set; } = 0.5f;
    /// <summary>A suspected group counts for this share of its estimated strength: he isn't sure it is there.</summary>
    public float SuspectedWeight { get; set; } = 0.5f;
    /// <summary>A company commander counts a group he remembers but has no fresh report of at this share of its strength.</summary>
    public float RememberedWeight { get; set; } = 0.6f;
    /// <summary>"Go and look": a confirmed group nobody has reported for this long (seconds) has faded and is worth a patrol.</summary>
    public float FadedAfter { get; set; } = 150f;
    /// <summary>Seconds between patrols he sends, and how far (metres) from the company sending it a patrol may go.</summary>
    public float PatrolInterval { get; set; } = 120f;
    public float PatrolRange { get; set; } = 500f;
    /// <summary>No patrol from a company with a confirmed enemy group within <see cref="PatrolRange"/> seen this recently (seconds).</summary>
    public float PatrolQuiet { get; set; } = 120f;
    /// <summary>He doesn't look at the same group again for this long (seconds).</summary>
    public float PatrolRepeat { get; set; } = 300f;
    /// <summary>A group is cleared from his map when his own men stand within this many metres of it, can see the spot,
    /// and nobody has reported it for <see cref="ClearAfter"/> seconds: the spot has been seen empty.</summary>
    public float ClearRadius { get; set; } = 35f;
    public float ClearAfter { get; set; } = 20f;
    /// <summary>Patrols to ground nobody has seen: with no contact to look at, he sends one to ground none of his men
    /// have had in view for <see cref="UnseenAfter"/> seconds (or ever). See docs/systems/patrols.md.</summary>
    public bool PatrolUnseen { get; set; } = true;
    public float UnseenAfter { get; set; } = 600f;
    /// <summary>The ground grid's cell (metres), and how far round himself (metres) a man is taken to see.</summary>
    public float SeenCell { get; set; } = 50f;
    public float SeenRadius { get; set; } = 150f;
    /// <summary>Sightings within this many metres of each other are one enemy group.</summary>
    public float GroupMerge { get; set; } = 80f;
    /// <summary>A group nobody has reported for this long (seconds) fades from his map.</summary>
    public float GroupMemory { get; set; } = 600f;
    /// <summary>Two overlapping groups seen within this many seconds of each other are added together; otherwise
    /// the fresher one replaces the older.</summary>
    public float SameTime { get; set; } = 60f;
    /// <summary>What a machine gun and a tank count for, against 1 for a man.</summary>
    public float MachineGunWeight { get; set; } = 3f;
    public float TankWeight { get; set; } = 8f;
    /// <summary>The garrison he assumes at a place he believes the enemy holds but has seen nobody at.</summary>
    public float AssumedGarrison { get; set; } = 20f;
    /// <summary>What his artillery and his mortars add to his side of the odds.</summary>
    public float ArtilleryWeight { get; set; } = 12f;
    public float MortarWeight { get; set; } = 6f;
    /// <summary>The odds (his strength over the enemy's at the place) he wants before he attacks.</summary>
    public float AttackThreshold { get; set; } = 2f;
    /// <summary>Each point of caution over aggression raises the threshold and the floor by this share (lowers them the other way, to half at most).</summary>
    public float PersonalityStep { get; set; } = 0.15f;
    /// <summary>Each failed attack on a place raises his threshold there by this share.</summary>
    public float FailureStep { get; set; } = 0.25f;
    /// <summary>He calls off an attack whose odds drop below this...</summary>
    public float RetreatFloor { get; set; } = 0.8f;
    /// <summary>...once it has been going this long (seconds).</summary>
    public float OddsCheckAfter { get; set; } = 120f;
    /// <summary>How often he says he is waiting for better odds at a place (seconds).</summary>
    public float WaitingSayInterval { get; set; } = 300f;
}

/// <summary>Activity LOD: how much thinking each squad does. See docs/systems/activity-lod.md.</summary>
public sealed class ActivityRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>Known enemy closer than this keeps a squad in Contact.</summary>
    public float ContactRange { get; set; } = 450f;
    /// <summary>Known enemy closer than this (or holding a place with a front) makes a squad Alert rather than Quiet.</summary>
    public float AlertRange { get; set; } = 1000f;
    /// <summary>Seconds of nothing happening before a squad drops out of Contact.</summary>
    public float QuietSpell { get; set; } = 30f;
    public float AlertPerceiveFactor { get; set; } = 2f;
    public float QuietPerceiveFactor { get; set; } = 4f;
    public float AlertThinkFactor { get; set; } = 2.5f;
    public float QuietThinkFactor { get; set; } = 4f;
    public float QuietSquadThinkFactor { get; set; } = 2f;
    /// <summary>Looks, and separately thoughts, that men outside Contact may have in one tick; the rest wait their turn.</summary>
    public int Budget { get; set; } = 400;
    /// <summary>Quiet squads on the march move as one block: the sergeant looks, thinks and finds the way, his men keep
    /// their places around him with no senses of their own (docs/systems/activity-lod.md, "Marching as one block").</summary>
    public bool BlockMarch { get; set; } = true;
    /// <summary>A man further than this from his place in the block (metres) drops out of it and finds his own way.</summary>
    public float BlockSlack { get; set; } = 30f;
    /// <summary>Places in the block are no further than this from the sergeant.</summary>
    public float BlockSpread { get; set; } = 25f;
}

/// <summary>Patrols sent to go and look at suspected contacts. See docs/systems/patrols.md.</summary>
public sealed class PatrolRules
{
    /// <summary>A squad needs at least this many fit men to be sent.</summary>
    public int MinMen { get; set; } = 5;
    /// <summary>It has had its look when its middle is this close (metres) to the place.</summary>
    public float ArriveRadius { get; set; } = 25f;
    /// <summary>Called back after this many seconds if it hasn't got there.</summary>
    public float TimeLimit { get; set; } = 360f;
}

/// <summary>Tiredness: attacks run out of steam (spec, Agreed 29 Nov 2026). See docs/systems/tiredness.md.
/// Rates are points of fatigue (0 to 100) per second.</summary>
public sealed class FatigueRules
{
    public bool Enabled { get; set; } = true;
    public float WalkPerSecond { get; set; } = 0.012f;
    public float RunPerSecond { get; set; } = 0.10f;
    public float CrawlPerSecond { get; set; } = 0.06f;
    /// <summary>Running in at the enemy in a close assault.</summary>
    public float AssaultPerSecond { get; set; } = 0.22f;
    public float DigPerSecond { get; set; } = 0.03f;
    /// <summary>Working in shifts: a man in a hole stops deepening it or working on the squad's works at this fatigue,
    /// and starts again once rested down to <see cref="WorkBackBelow"/>. 0 turns it off (he digs until he drops).</summary>
    public float WorkRestAbove { get; set; } = 50f;
    public float WorkBackBelow { get; set; } = 25f;
    /// <summary>Added to every fit man of a squad when it takes its objective: taking ground tires men more.</summary>
    public float TakingGround { get; set; } = 12f;
    /// <summary>Rest: standing still, nobody shooting at him.</summary>
    public float RestPerSecond { get; set; } = 0.025f;
    /// <summary>At 100 fatigue he moves this much slower, shoots this much worse, and will take this much less danger.</summary>
    public float Slowdown { get; set; } = 0f;
    /// <summary>At 100 fatigue he walks this much slower (marching, crawling excepted). See docs/systems/tiredness.md.</summary>
    public float MarchSlowdown { get; set; } = 0.25f;
    public float AccuracyLoss { get; set; } = 0.2f;
    public float ToleranceLoss { get; set; } = 12f;
    /// <summary>A squad whose fit men average this tired stops its attack where it is: it is spent.</summary>
    public float SpentAt { get; set; } = 65f;
}

/// <summary>Readiness and preparation in the attack decision (spec, Agreed 29 Nov 2026). See docs/systems/readiness.md.</summary>
public sealed class ReadinessRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>How readiness is made up (weights add to 1): rested men, steady nerves, ammunition.</summary>
    public float RestWeight { get; set; } = 0.4f;
    public float NerveWeight { get; set; } = 0.35f;
    public float AmmoWeight { get; set; } = 0.25f;
    /// <summary>A company commander refuses an attack when his company's readiness is below this (unless insisted on).</summary>
    public float CompanyMinimum { get; set; } = 0.55f;
    /// <summary>Battalion won't pick a company for an attack whose last reported readiness is below this.</summary>
    public float BattalionMinimum { get; set; } = 0.6f;
    /// <summary>Seconds settled in place, with no new order, for full preparation.</summary>
    public float PrepTime { get; set; } = 300f;
    /// <summary>Fully prepared, the company commander expects this much less loss (ground scouted, men settled).</summary>
    public float PrepLossCut { get; set; } = 0.2f;
    /// <summary>Fully prepared companies need this much less local advantage from battalion before he sends them.</summary>
    public float PrepThresholdCut { get; set; } = 0.2f;
}

/// <summary>Dug positions deepen while held and decay when left alone (Core AI spec, "Who decides to dig in" and
/// "Fortifications need supply"). See docs/systems/positions.md.</summary>
public sealed class PositionRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>Seconds of digging in his own hole to take it from a fresh scrape to fully deep.</summary>
    public float DeepenTime { get; set; } = 3600f;
    /// <summary>Seconds for an empty hole to lose all its depth (from fully deep back to a scrape).</summary>
    public float DecayTime { get; set; } = 3600f;
    /// <summary>Seconds an empty hole with no depth left lasts before it caves in and is no better than a crater.</summary>
    public float CaveInAfter { get; set; } = 1800f;
    /// <summary>How often (seconds) the holes are checked for who is in them.</summary>
    public float CheckInterval { get; set; } = 5f;
    /// <summary>A man this close to a hole's centre (metres) is in it, and keeps it up.</summary>
    public float ManRadius { get; set; } = 1.2f;
}

/// <summary>Supply trucks (Core AI Spec, Agreed 30 Nov 2026: trucks are the first soft vehicle). See
/// docs/systems/trucks.md.</summary>
public sealed class TruckRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>Supply trucks parked at each depot (the vehicle type is "truck" in data/vehicles.json).</summary>
    public int PerDepot { get; set; } = 1;
    /// <summary>A truck only takes jobs further than this (metres) from its depot; nearer squads are walked to by the
    /// carrying parties. A stranded tank is driven to however near it is.</summary>
    public float MinDistance { get; set; } = 500f;
    /// <summary>A truck won't drive to a spot that any enemy its side knows of is this close to (metres), and turns
    /// back if such an enemy turns up within half of it of the truck.</summary>
    public float KeepBack { get; set; } = 300f;
    /// <summary>Only sightings this recent (seconds) count for KeepBack.</summary>
    public float EnemyMemory { get; set; } = 120f;
    /// <summary>Shot at this recently (seconds), the driver turns back with his load.</summary>
    public float TurnBackAfterFire { get; set; } = 3f;
    /// <summary>Seconds to load at the depot, and to unload at the drop.</summary>
    public float LoadTime { get; set; } = 240f;
    public float UnloadTime { get; set; } = 120f;
    /// <summary>The truck stops this close (metres) to the squad or tank it is driving to, and unloads.</summary>
    public float DropRadius { get; set; } = 40f;
}

/// <summary>The first piece of logistics: depots, supply reaching squads along a line that can be cut, and squads'
/// building supplies and rations (Core AI spec, "Fortifications need supply" and "Supply caps readiness"). See
/// docs/systems/supply.md.</summary>
public sealed class SupplyRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>How often (seconds) each squad's supply is worked out.</summary>
    public float CheckInterval { get; set; } = 10f;
    /// <summary>A depot further than this (metres) from a squad can't supply it.</summary>
    public float MaxReach { get; set; } = 4000f;
    /// <summary>An enemy fighting man this close (metres) to the line from depot to squad cuts it.</summary>
    public float CutRadius { get; set; } = 60f;
    /// <summary>The last stretch of the line next to the squad (metres) that the enemy it is fighting doesn't cut.</summary>
    public float FrontGap { get; set; } = 80f;
    /// <summary>Carrying parties at each depot, and men in each (real soldiers with rifles).</summary>
    public int PartiesPerDepot { get; set; } = 2;
    public int PartySize { get; set; } = 6;
    /// <summary>Seconds a party takes to load up at the depot before it sets out.</summary>
    public float LoadTime { get; set; } = 300f;
    /// <summary>What each carrier brings: ammunition in men's full loads, building supplies and rations in squad loads.</summary>
    public float AmmoPerCarrier { get; set; } = 4f;
    public float StoresPerCarrier { get; set; } = 0.5f;
    public float RationsPerCarrier { get; set; } = 0.5f;
    /// <summary>Fuel cans each carrier takes to a tank stranded out of fuel, in metres of driving (two 20-litre cans
    /// take a medium tank about 5 km). docs/systems/vehicle-supply.md.</summary>
    public float FuelPerCarrier { get; set; } = 5000f;
    /// <summary>A squad is sent a party when its men's ammunition falls below this share of a full load...</summary>
    public float SendWhenAmmoBelow { get; set; } = 0.6f;
    /// <summary>...or its building supplies or rations below this.</summary>
    public float SendWhenBelow { get; set; } = 0.5f;
    /// <summary>A party this close (metres) to its squad hands over its load...</summary>
    public float HandOverRadius { get; set; } = 30f;
    /// <summary>...to it first, then to other squads of its side this close to the drop, while any is left.</summary>
    public float DropRadius { get; set; } = 120f;
    /// <summary>Seconds handing over before it heads back.</summary>
    public float HandOverTime { get; set; } = 60f;
    /// <summary>A squad holding ground cut off from supply this many seconds makes for friendly lines (0: never).</summary>
    public float HeadHomeAfter { get; set; } = 600f;
    /// <summary>...but not while it has seen enemy this close (metres) in the last ten seconds.</summary>
    public float HeadHomeNotWithin { get; set; } = 60f;
    /// <summary>It makes for a spot this far (metres) behind the nearest squad of its side that still has supply.</summary>
    public float HomeBehind { get; set; } = 30f;
    /// <summary>Seconds a full load of building supplies lasts a squad keeping its holes up, with none coming in.</summary>
    public float StoresLastFor { get; set; } = 7200f;
    /// <summary>Seconds a squad's full rations last with none coming in.</summary>
    public float RationsLastFor { get; set; } = 14400f;
    /// <summary>A manned hole whose squad is out of building supplies loses its depth over this many seconds (down to a scrape).</summary>
    public float UnsuppliedDecayTime { get; set; } = 7200f;
    /// <summary>Rations below this share start to cap the company's readiness...</summary>
    public float HungryBelow { get; set; } = 0.5f;
    /// <summary>...down to this cap when the rations are gone.</summary>
    public float StarvedReadiness { get; set; } = 0.5f;
    /// <summary>Enemy fighting men this close (metres) to a depot, with none of its own side, take it.</summary>
    public float DepotTakenRadius { get; set; } = 25f;
}

/// <summary>Field works a holding squad builds on its own once its holes are deep: a wire belt in front, then trenches
/// joining its holes (Core AI spec, "A held position deepens"; Logistics and Fortification doc, field works). See
/// docs/systems/trenches-and-wire.md.</summary>
public sealed class WorksRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>How often (seconds) each squad's works are planned and the wire is checked for upkeep.</summary>
    public float CheckInterval { get; set; } = 5f;
    /// <summary>A squad starts on works once this share of its fit men are in fully deep holes.</summary>
    public float StartWhenDeep { get; set; } = 0.5f;
    /// <summary>Two of the squad's deep holes this close (metres) are joined by a trench.</summary>
    public float TrenchLink { get; set; } = 12f;
    /// <summary>A trench is dug in cells this long (metres).</summary>
    public float TrenchCell { get; set; } = 1.5f;
    /// <summary>Man-seconds of digging for each metre of trench.</summary>
    public float TrenchWorkPerMetre { get; set; } = 1200f;
    /// <summary>The wire belt: this far (metres) in front of the squad, this long, and man-seconds to lay it.</summary>
    public float WireDistance { get; set; } = 35f;
    public float WireLength { get; set; } = 30f;
    public float WireWork { get; set; } = 14400f;
    /// <summary>A man this close (metres) to a belt is in it.</summary>
    public float WireHalfWidth { get; set; } = 1.5f;
    /// <summary>A belt holds men up once it is this complete; an intact one slows them to this share of their pace.</summary>
    public float WireHoldsFrom { get; set; } = 0.25f;
    public float WireSlowest { get; set; } = 0.15f;
    /// <summary>A mortar bomb or shell this close (metres) to a belt cuts this much of it.</summary>
    public float WireCutRadius { get; set; } = 5f;
    public float WireCutPerHit { get; set; } = 0.3f;
    /// <summary>Seconds an attacker at the enemy's wire takes to cut a gap with his cutters (0: they don't cut)...</summary>
    public float WireCutTime { get; set; } = 20f;
    /// <summary>...and how wide (metres) the gap is: anyone goes through it unslowed.</summary>
    public float WireGapWidth { get; set; } = 3f;
    /// <summary>A belt its squad has left, or can't keep up for want of building supplies, falls apart over this long (seconds).</summary>
    public float WireDecayTime { get; set; } = 7200f;
    /// <summary>Its squad's men within this many metres keep a belt up.</summary>
    public float WireKeptWithin { get; set; } = 80f;
    /// <summary>Extra building supplies used: a belt adds this share to a squad's upkeep, and each 10 m of its trench this share.</summary>
    public float WireUpkeep { get; set; } = 0.5f;
    public float TrenchUpkeepPer10m { get; set; } = 0.1f;
}

/// <summary>
/// A vehicle crew's danger and tolerance (docs/systems/crew-nerve.md, Core AI Spec "Vehicles"). The crew only fear
/// what can get through their armour. Past tolerance they back out of sight, front armour kept to the threat.
/// </summary>
public sealed class CrewRiskRules
{
    public bool Enabled { get; set; } = true;
    // Tolerance = crew nerve + platoon leader near - crew losses.
    /// <summary>Inside the tank the crew are this much braver than the same men on foot (Agreed 30 Nov 2026, open
    /// question 14). Added to the crew's average bravery for the tank's nerve; the men keep their own once out.</summary>
    public float InsideArmour { get; set; } = 12f;
    public float LeaderNearby { get; set; } = 8f;
    public float LeaderRadius { get; set; } = 80f;
    /// <summary>Taken off for the whole crew gone (scaled by the share of the crew killed or wounded inside).</summary>
    public float CrewLosses { get; set; } = 30f;

    // Danger = hits + guns that can get through the armour facing them + tank-hunters close + alone.
    /// <summary>A round came through the armour: this much danger, fading to nothing over PenetratedTime seconds.</summary>
    public float PenetratedDanger { get; set; } = 45f;
    public float PenetratedTime { get; set; } = 25f;
    /// <summary>An anti-tank round bounced off: this much danger, fading over StruckTime seconds.</summary>
    public float StruckDanger { get; set; } = 20f;
    public float StruckTime { get; set; } = 10f;
    /// <summary>A hit from a shooter the crew didn't know about counts this much more (danger and nerve).</summary>
    public float SurpriseFactor { get; set; } = 2f;
    /// <summary>A known enemy tank or gun that can get through the armour facing it: up to this much (less at long range).</summary>
    public float GunThreat { get; set; } = 30f;
    /// <summary>A known infantry anti-tank weapon (bazooka) close enough to fire and able to get through.</summary>
    public float CloseAtThreat { get; set; } = 25f;
    /// <summary>The bazooka counts while within its range plus this margin.</summary>
    public float CloseAtMargin { get; set; } = 40f;
    /// <summary>Each threat after the worst one counts this share.</summary>
    public float ExtraThreatShare { get; set; } = 0.5f;
    /// <summary>A threat last seen longer ago than this is no longer counted.</summary>
    public float ThreatMemory { get; set; } = 20f;
    /// <summary>Enemy infantry inside the stand-off distance and none of our own within 30 m.</summary>
    public float HunterDanger { get; set; } = 15f;
    /// <summary>No friendly tank or infantry within AloneRadius.</summary>
    public float AloneDanger { get; set; } = 8f;
    public float AloneRadius { get; set; } = 100f;

    // Nerve.
    public float PenetratedNerve { get; set; } = 15f;
    public float StruckNerve { get; set; } = 4f;
    /// <summary>Nerve comes back this fast once nothing has hit the tank for QuietTime seconds.</summary>
    public float RecoverPerSecond { get; set; } = 1f;
    public float QuietTime { get; set; } = 15f;

    // Backing off.
    /// <summary>Past tolerance the crew back off; they take up their orders again under ResumeRatio x tolerance.</summary>
    public float ResumeRatio { get; set; } = 0.8f;
    /// <summary>How far back they look for a spot the threat can't see.</summary>
    public float BackOffMin { get; set; } = 20f;
    public float BackOffMax { get; set; } = 90f;
    /// <summary>Reversing speed as a share of forward speed.</summary>
    public float ReverseSpeed { get; set; } = 0.5f;
    /// <summary>Having backed off, they stay at least this long before moving up again.</summary>
    public float MinBackOffTime { get; set; } = 12f;
}

/// <summary>Hull-down (docs/systems/hull-down.md): a tank behind a crest that hides its hull from a gun but lets its
/// turret see over. Harder to see and to hit, and only the front of the turret can be hit.</summary>
public sealed class HullDownRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>The hull counts as hidden when the ground hides a point this high above the ground at the tank.</summary>
    public float HullHeight { get; set; } = 0.9f;
    /// <summary>Hit chance against a hull-down tank, and spot chance, as shares of the normal.</summary>
    public float HitFactor { get; set; } = 0.4f;
    public float SpotFactor { get; set; } = 0.5f;
    /// <summary>Threats that see only its turret frighten the crew this much (spec: being unseen eases danger).</summary>
    public float DangerFactor { get; set; } = 0.6f;
    /// <summary>How far a halted tank looks for a hull-down spot (less while on overwatch), and how often.</summary>
    public float SearchRadius { get; set; } = 30f;
    public float OverwatchRadius { get; set; } = 12f;
    public float LookInterval { get; set; } = 8f;
}

/// <summary>Fuel and main-gun rounds for vehicles (docs/systems/vehicle-supply.md, Core AI Spec "Vehicles: fuel and
/// ammunition"). Fuel is only used up on a side that has a depot to fill up at.</summary>
public sealed class VehicleSupplyRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>Fuel an idling engine burns, as metres of driving per second.</summary>
    public float IdleBurn { get; set; } = 0.3f;
    /// <summary>Under this share of its high-explosive rounds, the crew only fire at clear targets.</summary>
    public float LowAmmoShare { get; set; } = 0.25f;
    /// <summary>A target must score at least this (a bunch of men, an MG or anti-tank weapon) for a low tank to fire.</summary>
    public float LowAmmoMinScore { get; set; } = 3f;
    /// <summary>It heads back to fill up when its fuel won't take it to the depot this many times over plus Reserve.</summary>
    public float FuelMargin { get; set; } = 1.5f;
    public float FuelReserve { get; set; } = 3000f;
    /// <summary>At the depot (within DepotRadius) it takes this long to fill up and rearm.</summary>
    public float DepotRadius { get; set; } = 20f;
    public float ResupplyTime { get; set; } = 120f;
    /// <summary>Seconds to pour delivered fuel into a stranded tank before the party or truck leaves it.</summary>
    public float RefuelTime { get; set; } = 90f;
}

/// <summary>Tanks and infantry together (docs/systems/vehicle-support.md): attached tanks don't race ahead of the
/// company's infantry going the same way.</summary>
public sealed class VehicleSupportRules
{
    public bool Enabled { get; set; } = true;
    /// <summary>A tank further than this ahead of the leading man of its company's advancing squads waits.</summary>
    public float LeadLimit { get; set; } = 60f;
    /// <summary>Only infantry within this distance of the tank count.</summary>
    public float InfantryRadius { get; set; } = 400f;
}

