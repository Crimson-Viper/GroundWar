namespace GroundWar.Sim.Data;

/// <summary>A battle setup from data/scenarios/*.json: which map, who fights, and their orders.</summary>
public sealed class ScenarioDef
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Map { get; set; } = "";
    public float TimeLimit { get; set; } = 600f;
    /// <summary>Does the battle end once the shooting has died down and nobody is attacking? True for ordinary battles.
    /// False runs it to the time limit: the long-hold drill, where quiet hours are the point (docs/systems/long-hold.md).</summary>
    public bool EndWhenQuiet { get; set; } = true;
    public List<SideDef> Sides { get; set; } = new();
    /// <summary>Orders HQ sends during the battle (the enemy's plan, or a scripted test). They travel like any message.</summary>
    public List<ScheduledOrderDef> Orders { get; set; } = new();
    /// <summary>Companies: a commander, his HQ group and the squads under him (milestone 5).</summary>
    public List<CompanyDef> Companies { get; set; } = new();
    /// <summary>How the battle is won. "Objective" (the default): take or hold the objective. "Hq" (milestone 7):
    /// destroy the enemy's battalion HQ, or leave him unable to fight.</summary>
    public string Victory { get; set; } = "Objective";
    /// <summary>Places that matter on this map (a village, a farm, a crossroads): what battalion commanders fight over.</summary>
    public List<KeyPointDef> KeyPoints { get; set; } = new();
    /// <summary>Battalion commanders run by the computer (milestone 7). The player's side has one too: his staff,
    /// who run the battle only if he hands it over to them.</summary>
    public List<BattalionDef> Battalions { get; set; } = new();
}

/// <summary>A named place on the map that battalion commanders fight over.</summary>
public sealed class KeyPointDef
{
    public string Name { get; set; } = "";
    public float[] Position { get; set; } = new float[2];
    public float Radius { get; set; } = 40f;
}

/// <summary>A battalion commander: his personality, whether he attacks or defends, and his reserve.</summary>
public sealed class BattalionDef
{
    public string Side { get; set; } = "Red";
    public string Commander { get; set; } = "Major";
    /// <summary>"Attack" (take the key points one by one, then the enemy HQ) or "Defend" (hold them, counterattack).</summary>
    public string Posture { get; set; } = "Defend";
    public TraitsDef Traits { get; set; } = new();
    /// <summary>Companies kept back at the start (by name).</summary>
    public List<string> Reserve { get; set; } = new();
}

/// <summary>Guns off the map that battalion HQ can call on by radio (milestone 7).</summary>
public sealed class ArtilleryDef
{
    public string Name { get; set; } = "Artillery";
    public int Guns { get; set; } = 4;
    public int He { get; set; } = 48;
    public int Smoke { get; set; }
}

/// <summary>A company: its commander's personality, his HQ group, and his squads (by group name).</summary>
public sealed class CompanyDef
{
    public string Name { get; set; } = "";
    public string Commander { get; set; } = "Captain";
    /// <summary>The group that is the company HQ (the commander and his radio operator).</summary>
    public string Hq { get; set; } = "";
    public List<string> Squads { get; set; } = new();
    public TraitsDef Traits { get; set; } = new();
}

/// <summary>A commander's personality, each 1 (low) to 5 (high). See docs/systems/company-commander.md.</summary>
public sealed class TraitsDef
{
    public int Aggression { get; set; } = 3;
    public int Caution { get; set; } = 3;
    public int Initiative { get; set; } = 3;
    public int Competence { get; set; } = 3;
    public int Composure { get; set; } = 3;
}

/// <summary>An order a side's HQ sends at a set time.</summary>
public sealed class ScheduledOrderDef
{
    public float Time { get; set; }
    /// <summary>The squad, or the company, the order is for.</summary>
    public string Group { get; set; } = "";
    /// <summary>"Hold", "Advance", "Attack", "Suppress", "Halt", "FallBack", "FireMission" (mortars) or "Attach" (MG section).</summary>
    public string Order { get; set; } = "Hold";
    public float[]? Objective { get; set; }
    public float ObjectiveRadius { get; set; } = 15f;
    public float[]? SupportPosition { get; set; }
    /// <summary>For "Attach": the company the MG section joins (empty = back under battalion).</summary>
    public string AttachTo { get; set; } = "";
    /// <summary>For "FireMission": "He" or "Smoke", and how many rounds.</summary>
    public string Fire { get; set; } = "He";
    public int Rounds { get; set; } = 6;
}

/// <summary>A side's headquarters: where orders come from and reports go to.</summary>
public sealed class HqDef
{
    public string Name { get; set; } = "HQ";
    public float[] Position { get; set; } = new float[2];
    /// <summary>A radio set at HQ (WW2: company HQ and above).</summary>
    public bool Radio { get; set; } = true;
    /// <summary>The HQ's own men (clerks, signallers, the commander's runners), e.g. { "rifle": 6 }. They stand at
    /// the HQ and defend it. With none, the HQ is just a place.</summary>
    public Dictionary<string, int> Staff { get; set; } = new();
}

/// <summary>A field telephone line laid from HQ. Its far end is where a squad can pick up the phone.</summary>
public sealed class PhoneLineDef
{
    /// <summary>The route of the cable after HQ, ending at the phone.</summary>
    public float[][] Points { get; set; } = Array.Empty<float[]>();
}

public sealed class SideDef
{
    public string Side { get; set; } = "Blue";
    public string Name { get; set; } = "";
    /// <summary>Direction this side runs to when broken, e.g. [-1, 0] for west.</summary>
    public float[] Rear { get; set; } = { -1f, 0f };
    public List<GroupDef> Groups { get; set; } = new();
    /// <summary>With an HQ, orders and reports travel by phone, radio, runner or flare and take time.
    /// Without one (older scenarios), everything is instant.</summary>
    public HqDef? Hq { get; set; }
    public List<PhoneLineDef> PhoneLines { get; set; } = new();
    /// <summary>Guns off the map that this side's battalion HQ can call on.</summary>
    public ArtilleryDef? Artillery { get; set; }
    /// <summary>Supply depots. With none listed, a side with an HQ has one at its HQ; a side with neither is never
    /// short of supply (the older small scenarios). See docs/systems/supply.md.</summary>
    public List<DepotDef> Depots { get; set; } = new();
    /// <summary>Trains bringing groups to this side's rail hub during the battle (the map must give the side a main
    /// base). The groups are listed in "groups" as usual and must not be in a company. See
    /// docs/systems/rail-hubs-and-towns.md.</summary>
    public List<TrainDef> Trains { get; set; } = new();
}

/// <summary>A train due in at the side's rail hub.</summary>
public sealed class TrainDef
{
    /// <summary>When it is due in, in battle seconds.</summary>
    public float Time { get; set; }
    /// <summary>The groups aboard (by name): reinforcements, tanks.</summary>
    public List<string> Groups { get; set; } = new();
}

/// <summary>A supply dump near the front, fed from the rear. Carrying parties take supplies from it to the squads.</summary>
public sealed class DepotDef
{
    public string Name { get; set; } = "Depot";
    public float[] Position { get; set; } = new float[2];
}

public sealed class GroupDef
{
    public string Name { get; set; } = "";
    /// <summary>"Hold", "Advance", "Attack" or "Suppress". See GroupOrder.</summary>
    public string Order { get; set; } = "Hold";
    /// <summary>For "Suppress": where to set up and fire from.</summary>
    public float[]? SupportPosition { get; set; }
    public float[] Objective { get; set; } = new float[2];
    public float ObjectiveRadius { get; set; } = 15f;
    /// <summary>Where the enemy is expected, used before anyone is spotted.</summary>
    public float[] Facing { get; set; } = { 1f, 0f };
    public float[] SpawnCenter { get; set; } = new float[2];
    public float[] SpawnSize { get; set; } = { 10f, 20f };
    /// <summary>Weapon id to count, e.g. { "rifle": 9, "lmg": 1 }.</summary>
    public Dictionary<string, int> Weapons { get; set; } = new();
    /// <summary>Vehicle id to count, e.g. { "tank": 1 }. A group with vehicles is a vehicle section, not a squad.</summary>
    public Dictionary<string, int> Vehicles { get; set; } = new();
    /// <summary>A vehicle section's fuel at the start, as a share of a full tank (1 = full). Only matters on a side
    /// with a depot (docs/systems/vehicle-supply.md).</summary>
    public float Fuel { get; set; } = 1f;
    public float MoraleBonus { get; set; }
    /// <summary>Rules of engagement: "FireAtWill" (default), "ReturnFire" or "HoldFire".</summary>
    public string Fire { get; set; } = "FireAtWill";
    /// <summary>The squad carries a radio set (rare for a WW2 squad).</summary>
    public bool Radio { get; set; }
    /// <summary>A mortar section: number of tubes, and rounds of HE and smoke. The men in "weapons" are the crew.</summary>
    public int Mortars { get; set; }
    public int MortarHe { get; set; }
    public int MortarSmoke { get; set; }
    /// <summary>A battalion asset (MG section, mortars) rather than a company squad: the player can attach it.</summary>
    public bool Asset { get; set; }
}
