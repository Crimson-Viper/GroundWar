using System.Numerics;
using GroundWar.Sim.Data;
using GroundWar.Sim.Map;

namespace GroundWar.Sim.Units;

public enum Side { Blue = 0, Red = 1 }

/// <summary>Mounted: a tank crewman inside his tank (milestone 8). He takes no part until he bails out.</summary>
/// <summary>OnTrain: not on the battlefield yet, coming in by train to his side's rail hub
/// (docs/systems/rail-hubs-and-towns.md). Not drawn, not counted, takes no part until the train is in.</summary>
/// <summary>Surrendered: gave himself up (docs/systems/surrender.md). Out of the battle, never shot at, counts as lost.</summary>
public enum SoldierStatus { Active, Wounded, Dead, Routed, Mounted, OnTrain, Surrendered }

/// <summary>A tank crewman's job (milestone 8). See docs/systems/tanks.md.</summary>
public enum CrewRole { None, Commander, Gunner, Loader, Driver, BowGunner }

public enum Stance { Standing, Crouched, Prone }

/// <summary>Steady; Shaken (danger getting near his tolerance: slower, less accurate); Pinned (danger past his
/// tolerance: staying alive beats orders, see docs/systems/risk-tolerance.md); Broken (nerve gone: runs, ignores orders).</summary>
public enum MoraleState { Steady, Shaken, Pinned, Broken }

public enum SoldierAction { Idle, TakeCover, Engage, Advance, HugCover, Flee, Dig }

public enum MoveMode { None, Walk, Run, Crawl }

/// <summary>What his squad leader wants from him: stay in an area, or get to one.</summary>
public enum TaskMode { Hold, Move }

public sealed class Soldier
{
    public int Id { get; init; }
    public Side Side { get; init; }
    public Group Group { get; init; } = null!;
    public WeaponDef Weapon { get; init; } = null!;
    public float Skill { get; set; }
    /// <summary>Built-in bravery: the most nerve he can have. Some men are braver than others.</summary>
    public float Bravery { get; set; }
    public bool IsLeader { get; set; }
    /// <summary>A veteran (Core AI Spec, open question 5): a simple trait, about one man in ten. He is braver than most
    /// and steadies the men around him the way a sergeant does (docs/systems/leaders-and-veterans.md).</summary>
    public bool IsVeteran { get; set; }

    public string Label => $"{(Side == Side.Blue ? 'B' : 'R')}{Id}";
    public string Role => Vehicle != null ? Vehicle.Name
        : CrewRole != CrewRole.None ? CrewRole switch { CrewRole.BowGunner => "Tank bow gunner", var r => $"Tank {r.ToString().ToLowerInvariant()}" }
        : IsLeader ? "Sergeant" : Weapon.AntiTankOnly ? "Bazooka gunner" : Weapon.CanHurtArmour ? "Anti-tank rifleman" : Weapon.IsMachineGun ? "MG gunner" : "Rifleman";

    // Vehicle. A tank is one "soldier" standing for the whole crew: Weapon is its machine gun,
    // MainGun its cannon. Facing is the hull; the turret turns on its own.
    public VehicleDef? Vehicle { get; init; }
    /// <summary>A vehicle: where it stood and where it wanted to go the last time no way could be found
    /// (Battle.SetTankMove doesn't search again for the same question).</summary>
    public System.Numerics.Vector2 NoWayFrom { get; set; } = new(float.NaN, float.NaN);
    public System.Numerics.Vector2 NoWayTo { get; set; } = new(float.NaN, float.NaN);
    public bool IsTank => Vehicle is { Soft: false };
    /// <summary>A soft vehicle (a supply truck, docs/systems/trucks.md). Not a tank: it has no armour and no gun.</summary>
    public bool IsTruck => Vehicle is { Soft: true };
    public WeaponDef? MainGun { get; init; }
    public Vector2 TurretFacing { get; set; } = Vector2.UnitX;
    public int MainGunAmmo { get; set; }
    public float MainGunTimer { get; set; }
    /// <summary>Who or where the main gun is laid on.</summary>
    public Soldier? GunTarget { get; set; }
    public Vector2? GunAim { get; set; }
    /// <summary>Tracks broken: the tank can still shoot but not move.</summary>
    public bool Immobilised { get; set; }
    /// <summary>The tank stops to fire its main gun (a "short halt") and doesn't move off before this time.</summary>
    public float HaltUntil { get; set; }
    /// <summary>Armour-piercing rounds (for enemy tanks); MainGunAmmo is the high-explosive rounds.</summary>
    public int ApAmmo { get; set; }
    /// <summary>The five men inside (milestone 8): commander, gunner, loader, driver, bow gunner.</summary>
    public List<Soldier> Crew { get; } = new();
    /// <summary>For a crewman: his job and his tank.</summary>
    public CrewRole CrewRole { get; init; }
    public Soldier? CrewOf { get; init; }
    /// <summary>A crewman who got out of his tank (when it was knocked out or abandoned).</summary>
    public bool GotOut { get; set; }
    /// <summary>A crewman still inside his tank: at his post, or killed or wounded in it. Not drawn on the ground.</summary>
    public bool InTank => CrewOf != null && !GotOut;
    /// <summary>Platoon (milestone 8): where the platoon leader wants this tank, and whether it is halted to watch
    /// over the tanks that are moving.</summary>
    public Vector2? PlatoonGoal { get; set; }
    public bool Overwatch { get; set; }
    /// <summary>Crew nerve (docs/systems/crew-nerve.md): danger and tolerance worked out by the tank commander,
    /// whether the crew are backing off out of the threat's sight, and where to.</summary>
    public float CrewDanger { get; set; }
    public float CrewTolerance { get; set; }
    public bool BackingOff { get; set; }
    public Vector2? BackOffSpot { get; set; }
    public float BackOffSince { get; set; }
    /// <summary>Driving backwards (front armour kept to the threat).</summary>
    public bool Reversing { get; set; }
    /// <summary>Hull-down (docs/systems/hull-down.md): the spot behind a crest the commander picked, and when he looks again.</summary>
    public Vector2? HullDownSpot { get; set; }
    public float NextHullDownLook { get; set; }
    /// <summary>Fuel and resupply (docs/systems/vehicle-supply.md): metres of driving left, whether it is going back to
    /// fill up and rearm, at which depot, and when it started filling up there.</summary>
    public float Fuel { get; set; } = float.PositiveInfinity;
    public bool Resupplying { get; set; }
    public Depot? ResupplyDepot { get; set; }
    public float ResupplyStarted { get; set; } = -1f;
    /// <summary>When it last ran out of fuel, and how many times fuel brought out to it has got it moving again.</summary>
    public float RanDryAt { get; set; }
    public int Recovered { get; set; }
    /// <summary>For a man: one of our tanks is close by (vehicle-support.md).</summary>
    public bool FriendlyTankNear { get; set; }
    /// <summary>For a tank: halted to let its company's infantry catch up (vehicle-support.md).</summary>
    public bool WaitingForInfantry { get; set; }
    /// <summary>When a round last came through the armour, and when one last bounced off; whether by surprise.</summary>
    public float LastPenetrated { get; set; } = -1000f;
    public float LastStruck { get; set; } = -1000f;
    public bool PenetratedBySurprise { get; set; }
    public bool StruckBySurprise { get; set; }
    /// <summary>The crew have got out (knocked out, or abandoned).</summary>
    public bool BailedOut { get; set; }

    // Body
    public Vector2 Position { get; set; }
    public Vector2 Facing { get; set; } = Vector2.UnitX;
    public SoldierStatus Status { get; set; } = SoldierStatus.Active;
    public Stance Stance { get; set; } = Stance.Standing;
    public bool IsMoving => MoveMode != MoveMode.None && Path != null;
    public bool IsActive => Status == SoldierStatus.Active;
    /// <summary>Can still fight: alive, unhurt, and not running away.</summary>
    public bool IsEffective => Status == SoldierStatus.Active && MoraleState != MoraleState.Broken;

    // Mind
    /// <summary>His nerve: starts at his bravery, knocked down by what happens around him (friends hit, near misses,
    /// his leader killed), recovers in safety. See docs/systems/risk-tolerance.md.</summary>
    public float Nerve { get; set; }
    /// <summary>How much danger he will take before staying alive beats his orders: nerve, plus a leader nearby,
    /// less his squad's losses and running out of ammunition. Worked out every tick.</summary>
    public float Tolerance { get; set; }
    /// <summary>How much danger he is in right now, from fire, the direction it comes from, his cover, how close
    /// the enemy is and whether he is alone. Same scale as Tolerance.</summary>
    public float Danger { get; set; }
    /// <summary>Shot at by someone his squad didn't know was there: fire counts extra until this time.</summary>
    public float SurprisedUntil { get; set; } = -999f;
    /// <summary>He heard a shell coming and has thrown himself flat: until this time he lies prone and doesn't move.</summary>
    public float FlatUntil { get; set; } = -999f;
    /// <summary>How tired he is, 0 (fresh) to 100 (done in). Marching, running and assaulting tire him; rest brings
    /// him back slowly. See docs/systems/tiredness.md.</summary>
    public float Fatigue { get; set; }
    /// <summary>Resting between shifts of digging and works (docs/systems/tiredness.md).</summary>
    public bool RestingFromWork { get; set; }
    /// <summary>He is marching in his squad's block (activity LOD): no senses or thoughts of his own, he keeps his
    /// place around the sergeant (<see cref="BlockOffset"/>, in the sergeant's facing).</summary>
    public bool InBlock { get; set; }
    public Vector2 BlockOffset { get; set; }
    internal List<Vector2>? BlockPath { get; set; }
    /// <summary>Standing in woods or crops (from his last think): he believes he can't be seen.</summary>
    public bool Concealed { get; set; }
    /// <summary>His unhurt sergeant or company officer is close by (from his last think).</summary>
    public bool LeaderNear { get; set; }
    /// <summary>Distance to the nearest enemy he knows about (from his last think).</summary>
    public float ThreatDistance { get; set; } = float.MaxValue;
    /// <summary>Danger over tolerance: self-preservation has taken over (MoraleState.Pinned).</summary>
    public bool SurvivalMode => MoraleState == MoraleState.Pinned;
    public float Suppression { get; set; }
    public MoraleState MoraleState { get; set; } = MoraleState.Steady;
    public SoldierAction Action { get; set; } = SoldierAction.Idle;
    public float ActionStarted { get; set; }
    /// <summary>Plain-words reason for the current action, shown in the debug overlay.</summary>
    public string Thought { get; set; } = "";
    public float LastProtection { get; set; }

    // Weapon
    public int Magazine { get; set; }
    public int SpareMagazines { get; set; }
    /// <summary>Hand grenades left, and when he next looks for a chance to throw one.</summary>
    public int Grenades { get; set; }
    public float NextGrenade { get; set; }
    public float ReloadTimer { get; set; }
    public float FireTimer { get; set; }
    public int BurstRemaining { get; set; }
    public float BurstTimer { get; set; }
    public Soldier? Target { get; set; }
    public List<Soldier> VisibleEnemies { get; } = new();

    // Movement
    public List<Vector2>? Path { get; set; }
    public int PathIndex { get; set; }
    public MoveMode MoveMode { get; set; }
    public Vector2? Destination { get; set; }
    public CoverPoint? Cover { get; set; }
    /// <summary>Seconds spent digging a foxhole at <see cref="DigSpot"/>.</summary>
    public float DigProgress { get; set; }
    /// <summary>Seconds spent cutting a gap in the enemy's wire where he stands (docs/systems/trenches-and-wire.md).</summary>
    public float WireCutting { get; set; }
    public Vector2 DigSpot { get; set; }

    // Orders from the squad leader
    public Team? Team { get; set; }
    public TaskMode Task { get; set; } = TaskMode.Hold;
    public Vector2 TaskPosition { get; set; }
    public float TaskRadius { get; set; } = 10f;
    public bool TaskRun { get; set; }
    public bool TaskAssault { get; set; }
    /// <summary>Where the squad wants fire put down, even if he can't see anyone there.</summary>
    public Vector2? FireAt { get; set; }
    /// <summary>The spot he is firing at when he has no man in his sights (area fire).</summary>
    public Vector2? AreaTarget { get; set; }

    // Timers and memory
    public float NextThink { get; set; }
    public float NextPerceive { get; set; }
    public float LastFiredTime { get; set; } = -999f;
    /// <summary>Until this time he has given himself away (fired, threw a grenade, ran) and is easy to pick out.</summary>
    public float ExposedUntil { get; set; } = -999f;
    /// <summary>How noticeable what he last did was (the weapon's signature; 1 for running or throwing).</summary>
    public float ExposedSignature { get; set; } = 1f;
    /// <summary>Until this time he has just been running: not marked like a shooter, but he can't vanish by lying still.</summary>
    public float StirredUntil { get; set; } = -999f;
    /// <summary>When the enemy last heard him fire (hearing is once per burst, see Battle.Hearing.cs).</summary>
    public float LastHeardTime { get; set; } = -999f;
    public float LastSuppressedTime { get; set; } = -999f;
    public float LastShotAtTime { get; set; } = -999f;
    public Vector2 LastShotFrom { get; set; }

    // Stats for the after-action report and tests
    public int ShotsFired { get; set; }
    public int Hits { get; set; }
    public float TimeInCover { get; set; }
    public float TimeUnderFire { get; set; }

    public bool InCover => Cover != null && Vector2.DistanceSquared(Position, Cover.Position) < 0.8f * 0.8f;
    public bool UnderFire(float now, float window) => now - LastShotAtTime < window;
}
