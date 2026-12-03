using System.Numerics;
using GroundWar.Sim.Comms;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Units;

/// <summary>A named place battalion commanders fight over (a village, a farm), or an HQ.</summary>
public sealed class KeyPoint
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public Vector2 Position { get; init; }
    public float Radius { get; init; } = 40f;
    /// <summary>The enemy's battalion HQ (the last objective of an attack).</summary>
    public bool IsHq { get; init; }
}

public enum Posture { Attack, Defend }

/// <summary>What battalion has given a company to do.</summary>
public enum BattalionTaskKind
{
    /// <summary>Kept back, out of the fight, ready to be sent where it's needed.</summary>
    Reserve,
    /// <summary>Holding a key point (or where it is, when <see cref="BattalionTask.Point"/> is null).</summary>
    Hold,
    /// <summary>Attacking a key point.</summary>
    Attack,
    /// <summary>A defender's reserve retaking a key point it has lost.</summary>
    Counterattack,
}

public sealed class BattalionTask
{
    public BattalionTaskKind Kind { get; init; }
    public KeyPoint? Point { get; init; }
    /// <summary>The order he sent for this task (null for a task with no order of its own).</summary>
    public Order? Order { get; init; }
    /// <summary>When the order was sent.</summary>
    public float Issued { get; init; }
    /// <summary>Extra seconds an attack is given for a long march to the place (on top of battalion.attackTimeLimit).</summary>
    public float MarchAllowance { get; init; }
    /// <summary>For an attack with a long march (MarchAllowance > 0): when the company first came within
    /// battalion.attackArriveRange of the place, the moment its attack time limit starts counting (-1: not yet).</summary>
    public float ArrivedAt { get; set; } = -1f;
    /// <summary>H-hour he set for this attack (0: none): its time limit doesn't start before then.</summary>
    public float HHour { get; init; }
    /// <summary>The company has said it refused this order, and when.</summary>
    public float RefusedAt { get; set; } = -1f;
    public bool Insisted { get; set; }
    /// <summary>For a company guarding its own HQ: it was his reserve before, and goes back to being it.</summary>
    public bool WasReserve { get; init; }
}

/// <summary>What battalion HQ last heard from a company. Battalion only knows what its companies tell it: a
/// company that has been cut to pieces is "fresh" until a report says otherwise.</summary>
public sealed class CompanyNews
{
    public float Time { get; set; } = -999f;
    public int Strength { get; set; }
    public MessageKind Last { get; set; }
    /// <summary>When it last reported taking its objective, failing, or refusing.</summary>
    public float TakenAt { get; set; } = -999f;
    public float FailedAt { get; set; } = -999f;
    public float RefusedAt { get; set; } = -999f;
    /// <summary>When it last sent a plan (a brief-back, or word that it's going ahead or changing plan).</summary>
    public float PlanAt { get; set; } = -999f;
    /// <summary>When it last said it was hard pressed with no reserve left, and when he last did something about it.</summary>
    public float HelpAt { get; set; } = -999f;
    public float HelpAnswered { get; set; } = -999f;
    /// <summary>How ready for an attack it said it was (0 to 1): rested, steady, with ammunition. 1 until it reports.</summary>
    public float Readiness { get; set; } = 1f;
}

/// <summary>A group of enemy the battalion commander knows of: sightings close together, taken as one. It keeps its
/// last estimate after the sightings go stale, until it fades (see docs/systems/strength-map.md).</summary>
public sealed class EnemyGroup
{
    public Vector2 Centre { get; set; }
    public int Men { get; set; }
    public int Mgs { get; set; }
    public int Tanks { get; set; }
    /// <summary>Weighted strength: a man counts 1, a machine gun or a tank more.</summary>
    public float Strength { get; set; }
    public float LastSeen { get; set; }
    /// <summary>Someone has seen it (spec: suspected vs confirmed). Heard only: suspected, a rough place and no
    /// reliable strength, counted for less until someone sees it.</summary>
    public bool Confirmed { get; set; }
    /// <summary>When he last sent a patrol to look at it.</summary>
    public float PatrolledAt { get; set; } = -999f;
    public bool Faded(float now, float after) => Confirmed && now - LastSeen > after;
}

/// <summary>A battalion commander and what he believes about the battle (milestone 7, part 2). He orders his
/// companies, never their squads. See docs/systems/battalion-commander.md.</summary>
public sealed class Battalion
{
    public Side Side { get; init; }
    public string Commander { get; init; } = "Major";
    public TraitsDef Traits { get; init; } = new();
    public Posture Posture { get; init; }
    public List<Company> Companies { get; } = new();
    /// <summary>The key points, plus the two HQs (as key points: his own, and the enemy's).</summary>
    public List<KeyPoint> Points { get; } = new();
    public KeyPoint EnemyHq { get; set; } = null!;
    public KeyPoint OwnHq { get; set; } = null!;
    public Dictionary<Company, BattalionTask> Tasks { get; } = new();
    public Dictionary<Company, CompanyNews> News { get; } = new();
    /// <summary>Who he believes holds each key point (null = nobody he knows of).</summary>
    public Dictionary<KeyPoint, Side?> Held { get; } = new();
    /// <summary>When an attack on a key point last failed.</summary>
    public Dictionary<KeyPoint, float> FailedAt { get; } = new();
    /// <summary>How many attacks on each key point have failed: each one raises his threshold there.</summary>
    public Dictionary<KeyPoint, int> Failures { get; } = new();
    /// <summary>The squad left behind to hold each key point when its company was sent elsewhere.
    /// See docs/systems/garrisons-and-hq-guard.md.</summary>
    public Dictionary<KeyPoint, Group> Garrisons { get; } = new();
    /// <summary>Machine-gun sections and tank platoons he has sent to join a company, until they have joined it.
    /// See docs/systems/attaching-support.md.</summary>
    public Dictionary<Group, Company> SupportSent { get; } = new();
    /// <summary>When enemy were last known near his own HQ.</summary>
    public float LastHqThreat { get; set; } = -999f;
    /// <summary>The enemy groups he knows of (his strength map). See docs/systems/strength-map.md.</summary>
    public List<EnemyGroup> EnemyGroups { get; } = new();
    /// <summary>When he last said he was waiting for better odds at each place (so he doesn't repeat it every look).</summary>
    public Dictionary<KeyPoint, float> WaitingSaid { get; } = new();
    /// <summary>True when the computer runs this battalion. The player's own battalion only runs itself if he
    /// hands it over to his staff.</summary>
    public bool Active { get; set; }
    public float NextThink { get; set; }
    public float LastArtillery { get; set; } = -999f;
    /// <summary>When he last sent a patrol to go and look at a suspected or faded group.</summary>
    public float LastPatrol { get; set; } = -999f;
    /// <summary>When his men last had each patch of ground in view (null until his first look). See docs/systems/patrols.md.</summary>
    public SeenGround? Seen { get; set; }
    /// <summary>What he is trying to do, in a line (shown in the game).</summary>
    public string Intent { get; set; } = "";
    /// <summary>Still pressing an attack or counterattack: the battle doesn't end for quiet while this is so.</summary>
    public bool Busy { get; set; }
    public bool Started { get; set; }

    public CompanyNews NewsOf(Company c)
    {
        if (!News.TryGetValue(c, out var n)) News[c] = n = new CompanyNews { Strength = c.StartStrength };
        return n;
    }

    /// <summary>The fraction of a company still fit, as far as battalion has heard.</summary>
    public float StrengthOf(Company c) => c.StartStrength == 0 ? 0f : NewsOf(c).Strength / (float)c.StartStrength;
}

/// <summary>A coarse grid of when a battalion's men last had each patch of ground in view, for patrols to ground nobody
/// has seen. Never-seen ground holds a time long before the battle.</summary>
public sealed class SeenGround
{
    public float CellSize { get; }
    public int Width { get; }
    public int Height { get; }
    public float[] SeenAt { get; }

    public SeenGround(float worldWidth, float worldHeight, float cellSize)
    {
        CellSize = cellSize;
        Width = Math.Max(1, (int)MathF.Ceiling(worldWidth / cellSize));
        Height = Math.Max(1, (int)MathF.Ceiling(worldHeight / cellSize));
        SeenAt = new float[Width * Height];
        Array.Fill(SeenAt, -1e6f);
    }

    public Vector2 Centre(int x, int y) => new((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);
    public float LastSeen(Vector2 p) => SeenAt[Math.Clamp((int)(p.Y / CellSize), 0, Height - 1) * Width + Math.Clamp((int)(p.X / CellSize), 0, Width - 1)];
}
