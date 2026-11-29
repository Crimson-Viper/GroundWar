using System.Numerics;

namespace GroundWar.Sim.Map;

public sealed class Wall
{
    public int Id { get; init; }
    public Vector2 A { get; init; }
    public Vector2 B { get; init; }
    public float Thickness { get; init; }
    public bool High { get; init; }
    /// <summary>A hedgerow, not masonry: see <see cref="Data.WallDef.Hedge"/>.</summary>
    public bool Hedge { get; init; }
    public float Length => Vector2.Distance(A, B);
    public Vector2 Direction => Vector2.Normalize(B - A);
    public float HeightMetres => Hedge ? 2.2f : High ? 2.6f : 1.0f;
}

public sealed class Crater
{
    public int Id { get; init; }
    public Vector2 Center { get; init; }
    public float Radius { get; init; }
    /// <summary>Dug by a soldier during the battle, not part of the map.</summary>
    public bool Foxhole { get; init; }
    /// <summary>A foxhole's depth: 0 a fresh scrape, 1 dug all the way down. See docs/systems/positions.md.</summary>
    public float Depth { get; set; }
    /// <summary>A foxhole left empty too long has caved in: no better than a shell crater until someone digs it out.</summary>
    public bool CavedIn { get; set; }
    /// <summary>How long (seconds) it has been left empty with no depth left.</summary>
    public float BareFor { get; set; }
}

public enum CoverKind { LowWall, HighWall, Crater, Foxhole, Hedge, Tree }

/// <summary>A spot a soldier can take cover at. Generated from the map's walls and craters.</summary>
public sealed class CoverPoint
{
    public int Id { get; init; }
    public Vector2 Position { get; init; }
    public CoverKind Kind { get; init; }
    /// <summary>Direction the cover protects against (points from the soldier towards the wall). Zero for craters (all round).</summary>
    public Vector2 Facing { get; init; }
    public float Strength { get; init; }
    /// <summary>False for the middle of a high wall: safe, but you cannot see or shoot from it.</summary>
    public bool CanFire { get; init; }
    public int ClaimedBy { get; set; } = -1;
    /// <summary>The hole itself, for a dug foxhole.</summary>
    public Crater? Hole { get; init; }
}

/// <summary>A smoke screen from a smoke shell: it blocks sight (not bullets) until it thins out.</summary>
public sealed class SmokeCloud
{
    public Vector2 Center { get; set; }
    public float FullRadius { get; init; }
    public float Radius { get; set; }
    /// <summary>0 = thin wisps, 1 = thick. Below one half it no longer hides anything.</summary>
    public float Density { get; set; }
    public float Born { get; init; }
    public float Expires { get; init; }
}
