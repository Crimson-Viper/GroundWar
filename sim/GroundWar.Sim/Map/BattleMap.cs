using System.Numerics;
using GroundWar.Sim.Core;
using GroundWar.Sim.Data;

namespace GroundWar.Sim.Map;

/// <summary>The ground: walls, hedgerows, craters, hills and woods (see <see cref="Terrain"/>), generated cover
/// points, sight lines and walkability.</summary>
public sealed class BattleMap
{
    public const float BucketSize = 10f;

    public string Name { get; }
    public float Width { get; }
    public float Height { get; }
    public IReadOnlyList<Wall> Walls => _walls;
    public IReadOnlyList<Crater> Craters => _craters;
    /// <summary>The foxholes dug in this battle (also in <see cref="Craters"/>).</summary>
    public IReadOnlyList<Crater> Foxholes => _foxholes;

    /// <summary>What a foxhole gives: from a fresh scrape's protection up to a deep hole's, by its depth.</summary>
    public float HoleProtection(Crater c) =>
        _combat.FoxholeProtection + (_combat.DeepFoxholeProtection - _combat.FoxholeProtection) * Math.Clamp(c.Depth, 0f, 1f);
    /// <summary>Every cover point on the map. Makes the cover for every chunk not yet made, so it is for drawing
    /// and tests on battle-sized maps; the sim uses <see cref="CoverNear"/>, which makes cover only where it looks.</summary>
    public IReadOnlyList<CoverPoint> CoverPoints { get { EnsureAllCover(); return _cover; } }
    public NavGrid Nav { get; }
    private NavGrid? _tankNav;
    /// <summary>Where a tank fits: walls get a wide margin, so tanks keep to streets and open ground.
    /// Built the first time a tank needs it.</summary>
    public NavGrid TankNav => _tankNav ??= BuildTankNav();
    /// <summary>Hills, woods and crops.</summary>
    public Terrain Terrain { get; }
    private readonly TerrainRules _tr;
    private readonly List<Wall> _hedges = new();
    private readonly SparseBuckets<Wall> _hedgeBuckets;

    private readonly List<Wall> _walls = new();
    private readonly List<Wall> _highWalls = new();
    private readonly List<Crater> _craters = new();
    private readonly List<Crater> _foxholes = new();
    private readonly List<CoverPoint> _cover = new();
    private readonly int _bucketsX, _bucketsY;
    private readonly SparseBuckets<Wall> _wallBuckets;
    private readonly SparseBuckets<Crater> _craterBuckets;
    private readonly SparseBuckets<Wall> _highWallBuckets;
    private readonly int[] _wallStamp;
    private int _sightStamp;
    private readonly CombatRules _combat;

    public BattleMap(MapDef def, CombatRules combat, TerrainRules? terrain = null)
    {
        _combat = combat;
        _tr = terrain ?? new TerrainRules();
        Terrain = new Terrain(def, _tr);
        Name = def.Name;
        Width = def.Width;
        Height = def.Height;
        foreach (var w in def.Walls)
        {
            var wall = new Wall { Id = _walls.Count, A = V(w.A), B = V(w.B), Thickness = w.Thickness, High = w.High && !w.Hedge, Hedge = w.Hedge };
            _walls.Add(wall);
            if (wall.High) _highWalls.Add(wall);
            if (wall.Hedge) _hedges.Add(wall);
        }
        foreach (var c in def.Craters)
            _craters.Add(new Crater { Id = _craters.Count, Center = V(c.Center), Radius = c.Radius });

        Nav = new NavGrid(Width, Height, _walls.Where(w => !w.Hedge), 0.3f); // a man can push through a hedge

        _bucketsX = (int)MathF.Ceiling(Width / BucketSize);
        _bucketsY = (int)MathF.Ceiling(Height / BucketSize);
        _wallBuckets = NewBuckets<Wall>();
        _craterBuckets = NewBuckets<Crater>();
        _highWallBuckets = NewBuckets<Wall>();
        _hedgeBuckets = NewBuckets<Wall>();
        foreach (var w in _hedges)
        {
            float pad = w.Thickness * 0.5f + _tr.HedgePeerDistance;
            AddToBuckets(_hedgeBuckets, w, MathF.Min(w.A.X, w.B.X) - pad, MathF.Min(w.A.Y, w.B.Y) - pad,
                MathF.Max(w.A.X, w.B.X) + pad, MathF.Max(w.A.Y, w.B.Y) + pad);
        }
        _wallStamp = new int[_walls.Count];
        foreach (var w in _highWalls)
            AddToBuckets(_highWallBuckets, w, MathF.Min(w.A.X, w.B.X) - 1, MathF.Min(w.A.Y, w.B.Y) - 1,
                MathF.Max(w.A.X, w.B.X) + 1, MathF.Max(w.A.Y, w.B.Y) + 1);
        foreach (var w in _walls)
        {
            float pad = w.Thickness + combat.CoverCheckDistance;
            AddToBuckets(_wallBuckets, w, MathF.Min(w.A.X, w.B.X) - pad, MathF.Min(w.A.Y, w.B.Y) - pad,
                MathF.Max(w.A.X, w.B.X) + pad, MathF.Max(w.A.Y, w.B.Y) + pad);
        }
        foreach (var c in _craters)
            AddToBuckets(_craterBuckets, c, c.Center.X - c.Radius, c.Center.Y - c.Radius, c.Center.X + c.Radius, c.Center.Y + c.Radius);
        // Roads and tracks: a man walking along one goes faster (see SpeedFactor).
        _roadBuckets = NewBuckets<RoadPiece>();
        _hasRoads = def.Roads.Count > 0;
        foreach (var r in def.Roads)
        {
            bool road = r.Kind != "track";
            float half = (road ? _tr.RoadWidth : _tr.TrackWidth) * 0.5f;
            for (int i = 0; i + 1 < r.Points.Count; i++)
            {
                var piece = new RoadPiece(V(r.Points[i]), V(r.Points[i + 1]), half, road ? _tr.RoadSpeedFactor : _tr.TrackSpeedFactor,
                    road ? _tr.VehicleRoadSpeedFactor : _tr.VehicleTrackSpeedFactor);
                AddToBuckets(_roadBuckets, piece, MathF.Min(piece.A.X, piece.B.X) - half, MathF.Min(piece.A.Y, piece.B.Y) - half,
                    MathF.Max(piece.A.X, piece.B.X) + half, MathF.Max(piece.A.Y, piece.B.Y) + half);
            }
        }

        _coverChunksX = (_bucketsX + CoverChunkBuckets - 1) / CoverChunkBuckets;
        _coverChunksY = (_bucketsY + CoverChunkBuckets - 1) / CoverChunkBuckets;
        _coverChunks = new CoverChunk?[_coverChunksX * _coverChunksY];
        _wallsByChunk = new SparseBuckets<Wall>(_coverChunksX, _coverChunksY);
        _cratersByChunk = new SparseBuckets<Crater>(_coverChunksX, _coverChunksY);
        float reach = CoverStepOut + CoverWindowMargin;
        foreach (var w in _walls)
        {
            float pad = w.Thickness * 0.5f + reach;
            AddToChunks(_wallsByChunk, w, MathF.Min(w.A.X, w.B.X) - pad, MathF.Min(w.A.Y, w.B.Y) - pad,
                MathF.Max(w.A.X, w.B.X) + pad, MathF.Max(w.A.Y, w.B.Y) + pad);
        }
        foreach (var c in _craters)
            AddToChunks(_cratersByChunk, c, c.Center.X - c.Radius - reach, c.Center.Y - c.Radius - reach,
                c.Center.X + c.Radius + reach, c.Center.Y + c.Radius + reach);
    }

    public static Vector2 V(float[] a) => a.Length >= 2 ? new Vector2(a[0], a[1]) : Vector2.Zero;

    public bool InBounds(Vector2 p) => p.X >= 0 && p.Y >= 0 && p.X <= Width && p.Y <= Height;

    public Vector2 Clamp(Vector2 p, float margin = 1f) =>
        new(Math.Clamp(p.X, margin, Width - margin), Math.Clamp(p.Y, margin, Height - margin));

    // ---------------------------------------------------------------- sight and cover

    /// <summary>True if something hides b from a: a high wall, a crest, a hedgerow neither is up against,
    /// too much woodland, or a smoke screen.</summary>
    public bool SightBlocked(Vector2 a, Vector2 b) =>
        (_smoke.Count > 0 && SmokeBlocks(a, b)) || MasonryBlocked(a, b) || (_hedges.Count > 0 && HedgeBlocks(a, b)) ||
        Terrain.SightBlocked(a, b);

    /// <summary>Sight blocked by the map itself (walls, hedgerows, crests, woods), ignoring smoke. For scores worked out
    /// lazily (the battle grid's visibility), which must not depend on when they happen to be worked out.</summary>
    public bool StaticSightBlocked(Vector2 a, Vector2 b) =>
        MasonryBlocked(a, b) || (_hedges.Count > 0 && HedgeBlocks(a, b)) || Terrain.SightBlocked(a, b);

    /// <summary>True if something solid stands between a and b: a high wall or the ground itself. (Smoke, hedges
    /// and woods hide, but don't stop a bullet or a blast.)</summary>
    public bool WallBlocked(Vector2 a, Vector2 b) => MasonryBlocked(a, b) || Terrain.GroundBlocks(a, b);

    private bool MasonryBlocked(Vector2 a, Vector2 b)
    {
        if (_highWalls.Count <= 8)
        {
            foreach (var w in _highWalls)
                if (WallBlocks(w, a, b)) return true;
            return false;
        }
        return WalkBuckets(_highWallBuckets, a, b, false);
    }

    /// <summary>A hedgerow hides what is beyond it, unless the watcher or the man watched is right up against it
    /// (then he is looking through the leaves).</summary>
    private bool HedgeBlocks(Vector2 a, Vector2 b)
    {
        if (_hedges.Count <= 8)
        {
            foreach (var w in _hedges)
                if (HedgeHides(w, a, b)) return true;
            return false;
        }
        return WalkBuckets(_hedgeBuckets, a, b, true);
    }

    private bool HedgeHides(Wall w, Vector2 a, Vector2 b)
    {
        if (!WallBlocks(w, a, b)) return false;
        float peer = w.Thickness * 0.5f + _tr.HedgePeerDistance;
        return Geo.PointSegmentDistSq(a, w.A, w.B, out _) > peer * peer && Geo.PointSegmentDistSq(b, w.A, w.B, out _) > peer * peer;
    }

    /// <summary>Walk the 10 m squares the line passes through (Amanatides and Woo) and only test the walls in them.</summary>
    private bool WalkBuckets(SparseBuckets<Wall> buckets, Vector2 a, Vector2 b, bool hedge)
    {
        _sightStamp++;
        int x = Math.Clamp((int)(a.X / BucketSize), 0, _bucketsX - 1), y = Math.Clamp((int)(a.Y / BucketSize), 0, _bucketsY - 1);
        int ex = Math.Clamp((int)(b.X / BucketSize), 0, _bucketsX - 1), ey = Math.Clamp((int)(b.Y / BucketSize), 0, _bucketsY - 1);
        Vector2 d = b - a;
        int stepX = d.X > 0 ? 1 : -1, stepY = d.Y > 0 ? 1 : -1;
        float tDeltaX = d.X != 0 ? MathF.Abs(BucketSize / d.X) : float.MaxValue;
        float tDeltaY = d.Y != 0 ? MathF.Abs(BucketSize / d.Y) : float.MaxValue;
        float nextX = (stepX > 0 ? (x + 1) * BucketSize : x * BucketSize);
        float nextY = (stepY > 0 ? (y + 1) * BucketSize : y * BucketSize);
        float tMaxX = d.X != 0 ? (nextX - a.X) / d.X : float.MaxValue;
        float tMaxY = d.Y != 0 ? (nextY - a.Y) / d.Y : float.MaxValue;
        for (int guard = 0; guard < 4 * (_bucketsX + _bucketsY); guard++)
        {
            var list = buckets.Get(x, y);
            if (list != null)
            foreach (var w in list)
            {
                if (_wallStamp[w.Id] == _sightStamp) continue;
                _wallStamp[w.Id] = _sightStamp;
                if (hedge ? HedgeHides(w, a, b) : WallBlocks(w, a, b)) return true;
            }
            if (x == ex && y == ey) break;
            if (tMaxX < tMaxY) { tMaxX += tDeltaX; x += stepX; }
            else { tMaxY += tDeltaY; y += stepY; }
            if (x < 0 || y < 0 || x >= _bucketsX || y >= _bucketsY) break;
        }
        return false;
    }

    private static bool WallBlocks(Wall w, Vector2 a, Vector2 b)
    {
        float r = w.Thickness * 0.5f;
        return Geo.SegmentSegmentDistSq(a, b, w.A, w.B, out _, out _) < r * r;
    }

    public bool HasLineOfSight(Vector2 a, Vector2 b) => !SightBlocked(a, b);

    /// <summary>Is a tank at <paramref name="tank"/> hull-down to a gun at <paramref name="from"/>: the ground hides
    /// its hull (a point <paramref name="hullHeight"/> up) while its turret can still see over (docs/systems/hull-down.md)?</summary>
    public bool HullDown(Vector2 tank, Vector2 from, float hullHeight) =>
        !Terrain.Flat && Terrain.GroundBlocksAt(from, Terrain.EyeHeight, tank, hullHeight) && !SightBlocked(from, tank);

    /// <summary>How well a man at <paramref name="pos"/> is protected from fire coming from <paramref name="from"/>.
    /// 0 = in the open, 1 = completely hidden behind a high wall.</summary>
    public float ProtectionAt(Vector2 pos, Vector2 from) => Protection(pos, from, false);

    /// <summary>Protection from a man firing at <paramref name="pos"/> from <paramref name="from"/>: the same as
    /// <see cref="ProtectionAt"/>, but cover is worth less the closer he is (spec: cover up close), because a few metres
    /// off he can fire over, around or into it. Used for bullets and for judging cover against rifles and MGs;
    /// blasts and grenades use the plain <see cref="ProtectionAt"/>, since a wall stops fragments however close.</summary>
    public float FireProtectionAt(Vector2 pos, Vector2 from) => Protection(pos, from, true);

    private float Protection(Vector2 pos, Vector2 from, bool closeFades)
    {
        if (WallBlocked(from, pos)) return 1f;
        float prot = 0f;
        bool inFoxhole = false;
        var wb = BucketAt(_wallBuckets, pos);
        if (wb != null)
        {
            float check2 = _combat.CoverCheckDistance * _combat.CoverCheckDistance;
            foreach (var w in wb)
            {
                if (w.High) continue;
                float half = w.Thickness * 0.5f;
                float d2 = Geo.PointSegmentDistSq(pos, w.A, w.B, out _);
                float reach = _combat.CoverCheckDistance + half;
                if (d2 > reach * reach) continue;
                // Does the line of fire actually pass through this wall close to the target?
                if (Geo.SegmentSegmentDistSq(from, pos, w.A, w.B, out float s, out _) < (half + 0.05f) * (half + 0.05f))
                {
                    float distFromTarget = (1f - s) * Vector2.Distance(from, pos);
                    if (distFromTarget * distFromTarget <= check2 + half * half)
                        prot = MathF.Max(prot, w.Hedge ? _tr.HedgeProtection : _combat.LowWallProtection);
                }
            }
        }
        var cb = BucketAt(_craterBuckets, pos);
        if (cb != null)
        {
            foreach (var c in cb)
            {
                if (Vector2.DistanceSquared(pos, c.Center) < c.Radius * c.Radius &&
                    Vector2.Distance(from, c.Center) > c.Radius + 2f)
                {
                    bool hole = c.Foxhole && !c.CavedIn;
                    float cp = hole ? HoleProtection(c) : _combat.CraterProtection;
                    if (cp > prot) { prot = cp; inFoxhole = hole; }
                }
            }
        }
        if (Terrain.HasWoods || Terrain.HasTrees)
        {
            // Among trees there is always something in the way; right behind a trunk, a good deal more.
            if (prot < _tr.TreeProtection && Terrain.BehindTree(pos, from)) prot = _tr.TreeProtection;
            else if (prot < _tr.WoodsProtection && Terrain.KindAt(pos) == GroundKind.Woods) prot = _tr.WoodsProtection;
        }
        if (prot <= 0f || !closeFades) return prot;
        // Cover up close: a few metres off, the shooter fires over, around or into it.
        float range2 = Vector2.DistanceSquared(pos, from);
        if (range2 >= _combat.FullCoverRange * _combat.FullCoverRange) return prot;
        float f = _combat.CloseCoverFactor(MathF.Sqrt(range2));
        if (inFoxhole) f += (1f - f) * _combat.FoxholeCloseKeep;
        return prot * f;
    }

    /// <summary>True if a man here is in, or right up against, a hedgerow.</summary>
    public bool AtHedge(Vector2 pos, float within)
    {
        if (_hedges.Count == 0) return false;
        var hb = BucketAt(_hedgeBuckets, pos);
        if (hb == null) return false;
        foreach (var w in hb)
        {
            float r = w.Thickness * 0.5f + within;
            if (Geo.PointSegmentDistSq(pos, w.A, w.B, out _) < r * r) return true;
        }
        return false;
    }

    /// <summary>How fast a man gets over this bit of ground heading this way (1 = open level going):
    /// slower pushing through a hedge, among trees, in crops and uphill.</summary>
    public float SpeedFactor(Vector2 pos, Vector2 dir) => Speed(pos, dir, RoadFactor(pos));

    /// <summary>As <see cref="SpeedFactor"/>, for a vehicle: off the road the same, but a road or track speeds a
    /// vehicle up more than a man (docs/systems/roads-for-vehicles.md).</summary>
    public float VehicleSpeedFactor(Vector2 pos, Vector2 dir) => Speed(pos, dir, RoadFactor(pos, vehicle: true));

    private float Speed(Vector2 pos, Vector2 dir, float road)
    {
        float f = 1f;
        if (road > 1f) f = road; // a road through a wood or a field is clear going
        else
        {
            if (AtHedge(pos, 0f)) f *= _tr.HedgeSpeedFactor;
            var kind = Terrain.KindAt(pos);
            if (kind == GroundKind.Woods) f *= _tr.WoodsSpeedFactor;
            else if (kind == GroundKind.Crops) f *= _tr.CropsSpeedFactor;
        }
        float slope = Terrain.SlopeAlong(pos, dir);
        if (slope > 0f) f /= 1f + _tr.UphillSlowdown * slope;
        return f;
    }

    private readonly record struct RoadPiece(Vector2 A, Vector2 B, float HalfWidth, float Speed, float VehicleSpeed);
    private SparseBuckets<RoadPiece> _roadBuckets = null!;
    private bool _hasRoads;

    /// <summary>On a road or track: how much faster a man (or a vehicle) goes along it (1 = not on one).</summary>
    public float RoadFactor(Vector2 pos, bool vehicle = false)
    {
        var rb = BucketAt(_roadBuckets, pos);
        if (rb == null) return 1f;
        float best = 1f;
        foreach (var r in rb)
        {
            float speed = vehicle ? r.VehicleSpeed : r.Speed;
            if (speed > best && Geo.PointSegmentDistSq(pos, r.A, r.B, out _) <= r.HalfWidth * r.HalfWidth) best = speed;
        }
        return best;
    }

    /// <summary>How much harder a man here is to pick out (multiplies the chance to spot him; 1 = no help).
    /// stance: 0 standing, 1 crouched, 2 prone.</summary>
    public float Concealment(Vector2 pos, int stance)
    {
        float c = 1f;
        var kind = Terrain.KindAt(pos);
        if (kind == GroundKind.Woods) c = _tr.WoodsConcealment;
        else if (kind == GroundKind.Crops && stance > 0) c = stance == 2 ? _tr.CropsProneConcealment : _tr.CropsCrouchedConcealment;
        if (c > _tr.HedgeConcealment && AtHedge(pos, _tr.HedgePeerDistance)) c = _tr.HedgeConcealment;
        return c;
    }

    /// <summary>Where a tank fits: masonry gets a wide margin, and hedgerows and woods are out of bounds.</summary>
    private NavGrid BuildTankNav()
    {
        var nav = new NavGrid(Width, Height, _walls, 1.8f);
        // Walk the 4 m terrain squares, not the 1 m nav squares (16 times fewer on a huge map): every nav
        // square whose middle lies in a woods square is blocked. Each 4 m square covers exactly 4 x 4 nav squares.
        if (Terrain.HasWoods)
        {
            int k = (int)(Terrain.CellSize / NavGrid.CellSize);
            for (int y = 0; y < Terrain.Height; y++)
            for (int x = 0; x < Terrain.Width; x++)
                if (Terrain.KindAtCell(x, y) == GroundKind.Woods && !OnRoadCell(x, y))
                    nav.BlockRect(x * k, y * k, x * k + k - 1, y * k + k - 1);
        }
        return nav;
    }

    /// <summary>A road or track through a wood is a way through it for a tank or truck (docs/systems/roads-for-vehicles.md):
    /// is the middle of this 4 m terrain square on one?</summary>
    private bool OnRoadCell(int x, int y) =>
        _hasRoads && RoadFactor(new Vector2((x + 0.5f) * Terrain.CellSize, (y + 0.5f) * Terrain.CellSize)) > 1f;

    /// <summary>A soldier has finished digging a foxhole here: a small hole that protects all round,
    /// better than a shell crater. Returns its cover point.</summary>
    public CoverPoint AddFoxhole(Vector2 pos)
    {
        var c = new Crater { Id = _craters.Count, Center = pos, Radius = 0.9f, Foxhole = true };
        _craters.Add(c);
        _foxholes.Add(c);
        AddToBuckets(_craterBuckets, c, pos.X - c.Radius, pos.Y - c.Radius, pos.X + c.Radius, pos.Y + c.Radius);
        var chunk = EnsureCoverChunkAt(pos); // the map's own cover here first, so nothing depends on when it was dug
        var cp = new CoverPoint { Id = _cover.Count, Position = pos, Kind = CoverKind.Foxhole, Facing = Vector2.Zero,
            Strength = _combat.FoxholeProtection, CanFire = true, Hole = c };
        _cover.Add(cp);
        AddToChunkBucket(chunk, cp);
        return cp;
    }

    public bool InCrater(Vector2 pos)
    {
        var cb = BucketAt(_craterBuckets, pos);
        if (cb == null) return false;
        foreach (var c in cb)
            if (c.Trench == null && Vector2.DistanceSquared(pos, c.Center) < c.Radius * c.Radius) return true;
        return false;
    }

    /// <summary>One more cell of a trench: a deep hole joined to the next, men can stand in it or walk along it.</summary>
    public CoverPoint AddTrenchCell(Vector2 pos, TrenchLink link)
    {
        var c = new Crater { Id = _craters.Count, Center = pos, Radius = 0.9f, Foxhole = true, Depth = 1f, Trench = link };
        _craters.Add(c);
        _foxholes.Add(c);
        link.Cells.Add(c);
        AddToBuckets(_craterBuckets, c, pos.X - c.Radius, pos.Y - c.Radius, pos.X + c.Radius, pos.Y + c.Radius);
        var chunk = EnsureCoverChunkAt(pos);
        var cp = new CoverPoint { Id = _cover.Count, Position = pos, Kind = CoverKind.Foxhole, Facing = Vector2.Zero,
            Strength = _combat.DeepFoxholeProtection, CanFire = true, Hole = c };
        _cover.Add(cp);
        AddToChunkBucket(chunk, cp);
        return cp;
    }

    // Barbed wire (docs/systems/trenches-and-wire.md)
    private readonly List<WireBelt> _wire = new();
    public IReadOnlyList<WireBelt> Wire => _wire;
    public WireBelt AddWire(Vector2 a, Vector2 b, Units.Side side, int groupId)
    {
        var w = new WireBelt { Id = _wire.Count, A = a, B = b, Side = side, GroupId = groupId };
        _wire.Add(w);
        return w;
    }

    /// <summary>How much wire slows a man here: 1 with none, down to <paramref name="slowest"/> in an intact belt.</summary>
    public float WireFactor(Vector2 pos, float halfWidth, float holdsFrom, float slowest)
    {
        if (_wire.Count == 0) return 1f;
        float f = 1f;
        foreach (var w in _wire)
            if (Holding(w, pos, halfWidth, holdsFrom, out _)) f = MathF.Min(f, 1f - (1f - slowest) * w.Integrity);
        return f;
    }

    /// <summary>The belt holding up a man at <paramref name="pos"/>, if any, and how far along it he is (metres from A).</summary>
    public WireBelt? WireAt(Vector2 pos, float halfWidth, float holdsFrom, out float along)
    {
        along = 0f;
        foreach (var w in _wire)
            if (Holding(w, pos, halfWidth, holdsFrom, out along)) return w;
        return null;
    }

    /// <summary>A belt holds a man up where he is within its half width, it is laid enough, and no gap is cut there.</summary>
    private static bool Holding(WireBelt w, Vector2 pos, float halfWidth, float holdsFrom, out float along)
    {
        along = 0f;
        if (w.Integrity < holdsFrom) return false;
        if (Geo.PointSegmentDistSq(pos, w.A, w.B, out float t) > halfWidth * halfWidth) return false;
        along = t * w.Length;
        return w.Gaps.Count == 0 || !w.InGap(along);
    }

    /// <summary>Cover points within radius of p.</summary>
    public IEnumerable<CoverPoint> CoverNear(Vector2 p, float radius)
    {
        int x0 = Math.Max(0, (int)((p.X - radius) / BucketSize)), x1 = Math.Min(_bucketsX - 1, (int)((p.X + radius) / BucketSize));
        int y0 = Math.Max(0, (int)((p.Y - radius) / BucketSize)), y1 = Math.Min(_bucketsY - 1, (int)((p.Y + radius) / BucketSize));
        float r2 = radius * radius;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var list = EnsureCoverChunk(x / CoverChunkBuckets, y / CoverChunkBuckets)
                .Buckets[(y % CoverChunkBuckets) * CoverChunkBuckets + x % CoverChunkBuckets];
            if (list == null) continue;
            foreach (var c in list)
                if (Vector2.DistanceSquared(c.Position, p) <= r2) yield return c;
        }
    }

    /// <summary>The map's own cover points (not foxholes dug during the battle) inside the rectangle, minimum edges
    /// included, maximum edges not. Makes the cover chunks there if needed.</summary>
    public void MapCoverIn(float minX, float minY, float maxX, float maxY, List<CoverPoint> into)
    {
        int x0 = Math.Max(0, (int)(minX / BucketSize)), x1 = Math.Min(_bucketsX - 1, (int)(maxX / BucketSize));
        int y0 = Math.Max(0, (int)(minY / BucketSize)), y1 = Math.Min(_bucketsY - 1, (int)(maxY / BucketSize));
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            var list = EnsureCoverChunk(x / CoverChunkBuckets, y / CoverChunkBuckets)
                .Buckets[(y % CoverChunkBuckets) * CoverChunkBuckets + x % CoverChunkBuckets];
            if (list == null) continue;
            foreach (var c in list)
                if (c.Kind != CoverKind.Foxhole && c.Position.X >= minX && c.Position.Y >= minY && c.Position.X < maxX && c.Position.Y < maxY)
                    into.Add(c);
        }
    }

    // ---------------------------------------------------------------- cover generation (per chunk, on demand)
    //
    // Cover points are made for one 80 m chunk at a time, the first time anything looks there (CoverNear, a
    // foxhole, or CoverPoints for drawing). On a 20 km map the trees and hedgerows alone would make tens of millions
    // of points up front. A chunk's points depend only on the map, never on which chunk was made first, so the
    // game, the headless runner and a replay always get the same points. See docs/systems/map-and-cover.md.

    /// <summary>A cover chunk is 8 x 8 of the 10 m lookup squares (80 m), lined up with the tree chunks.</summary>
    public const int CoverChunkBuckets = 8;
    public const float CoverChunkSize = BucketSize * CoverChunkBuckets;
    /// <summary>Cover points closer than this to an earlier one are dropped (no piling up).</summary>
    private const float CoverSpacing = 1.2f;
    /// <summary>How far from its wall a wall cover point can end up: half the wall plus 0.6 m, plus up to four
    /// 0.3 m steps out to reach walkable ground.</summary>
    private const float CoverStepOut = 0.6f + 1.2f + 0.1f;
    /// <summary>A chunk looks this far past its own edges when deciding which points crowd out which, so a point near
    /// the edge is judged against the same neighbours as if the whole map had been done at once.</summary>
    public const float CoverWindowMargin = 8f;

    private sealed class CoverChunk
    {
        public readonly List<CoverPoint>?[] Buckets = new List<CoverPoint>?[CoverChunkBuckets * CoverChunkBuckets];
    }
    private readonly int _coverChunksX, _coverChunksY;
    private readonly CoverChunk?[] _coverChunks;
    private readonly SparseBuckets<Wall> _wallsByChunk;     // walls whose cover can reach each chunk's window
    private readonly SparseBuckets<Crater> _cratersByChunk; // the map's craters likewise (not foxholes)
    private bool _allCoverBuilt;
    /// <summary>Cover chunks made so far (for the memory checks).</summary>
    public int CoverChunksBuilt { get; private set; }

    private readonly record struct Candidate(Vector2 Pos, CoverKind Kind, Vector2 Facing, float Strength, bool CanFire);

    private CoverChunk EnsureCoverChunkAt(Vector2 p) =>
        EnsureCoverChunk(Math.Clamp((int)(p.X / BucketSize), 0, _bucketsX - 1) / CoverChunkBuckets,
                         Math.Clamp((int)(p.Y / BucketSize), 0, _bucketsY - 1) / CoverChunkBuckets);

    private void AddToChunkBucket(CoverChunk chunk, CoverPoint cp)
    {
        int bx = (int)(cp.Position.X / BucketSize), by = (int)(cp.Position.Y / BucketSize);
        if (cp.Position.X < 0 || cp.Position.Y < 0 || bx >= _bucketsX || by >= _bucketsY) return; // on the far edge line
        (chunk.Buckets[(by % CoverChunkBuckets) * CoverChunkBuckets + bx % CoverChunkBuckets] ??= new List<CoverPoint>()).Add(cp);
    }

    private void EnsureAllCover()
    {
        if (_allCoverBuilt) return;
        for (int y = 0; y < _coverChunksY; y++)
        for (int x = 0; x < _coverChunksX; x++)
            EnsureCoverChunk(x, y);
        _allCoverBuilt = true;
    }

    private CoverChunk EnsureCoverChunk(int cx, int cy)
    {
        ref var slot = ref _coverChunks[cy * _coverChunksX + cx];
        if (slot != null) return slot;
        var chunk = new CoverChunk();
        slot = chunk;
        CoverChunksBuilt++;

        // Every candidate spot in the chunk plus a margin, in one fixed order: walls by number (along each wall,
        // both faces), then craters, then trees (the order of Terrain.Trees). Earlier candidates win.
        float x0 = cx * CoverChunkSize, y0 = cy * CoverChunkSize;
        float wx0 = x0 - CoverWindowMargin, wy0 = y0 - CoverWindowMargin;
        float wx1 = x0 + CoverChunkSize + CoverWindowMargin, wy1 = y0 + CoverChunkSize + CoverWindowMargin;
        bool InWindow(Vector2 p) => p.X >= wx0 && p.Y >= wy0 && p.X < wx1 && p.Y < wy1;
        var cands = new List<Candidate>();
        var walls = _wallsByChunk.Get(cx, cy);
        if (walls != null) foreach (var w in walls) WallCandidates(w, cands, InWindow);
        var craters = _cratersByChunk.Get(cx, cy);
        if (craters != null)
            foreach (var c in craters)
            {
                int count = Math.Clamp((int)(c.Radius * 1.6f), 3, 10);
                for (int i = 0; i < count; i++)
                {
                    float ang = MathF.Tau * i / count;
                    var pos = c.Center + new Vector2(MathF.Cos(ang), MathF.Sin(ang)) * (c.Radius * 0.55f);
                    if (InWindow(pos)) cands.Add(new Candidate(pos, CoverKind.Crater, Vector2.Zero, _combat.CraterProtection, true));
                }
            }
        if (Terrain.HasTrees)
        {
            // A man can get behind any tree.
            var trees = new List<(long Key, Tree Tree)>();
            Terrain.TreesInRect(wx0, wy0, wx1, wy1, trees);
            trees.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var (_, t) in trees)
                if (InWindow(t.Position)) cands.Add(new Candidate(t.Position, CoverKind.Tree, Vector2.Zero, _tr.TreeProtection, true));
        }

        // Greedy thinning in that order, over the whole window: a spot is kept unless an earlier kept spot is within
        // 1.2 m. Only the kept spots inside this chunk are stored; the margin is there so spots near the edge see
        // their neighbours in the next chunk.
        var kept = new Dictionary<long, List<Vector2>>();
        long Key(int gx, int gy) => ((long)gy << 32) ^ (uint)gx;
        float r2 = CoverSpacing * CoverSpacing;
        foreach (var c in cands)
        {
            if (!InBounds(c.Pos) || !Nav.IsWalkable(c.Pos)) continue;
            int gx = (int)MathF.Floor(c.Pos.X / CoverSpacing), gy = (int)MathF.Floor(c.Pos.Y / CoverSpacing);
            bool crowded = false;
            for (int dy = -1; dy <= 1 && !crowded; dy++)
            for (int dx = -1; dx <= 1 && !crowded; dx++)
                if (kept.TryGetValue(Key(gx + dx, gy + dy), out var list))
                    foreach (var q in list)
                        if (Vector2.DistanceSquared(q, c.Pos) <= r2) { crowded = true; break; }
            if (crowded) continue;
            if (!kept.TryGetValue(Key(gx, gy), out var mine)) kept[Key(gx, gy)] = mine = new List<Vector2>();
            mine.Add(c.Pos);

            int bx = Math.Min((int)(c.Pos.X / BucketSize), _bucketsX - 1), by = Math.Min((int)(c.Pos.Y / BucketSize), _bucketsY - 1);
            if (bx / CoverChunkBuckets != cx || by / CoverChunkBuckets != cy) continue; // belongs to a neighbour
            var cp = new CoverPoint { Id = _cover.Count, Position = c.Pos, Kind = c.Kind, Facing = c.Facing, Strength = c.Strength, CanFire = c.CanFire };
            _cover.Add(cp);
            AddToChunkBucket(chunk, cp);
        }
        return chunk;
    }

    /// <summary>Spots every 2 m along both faces of a wall: low wall, hedge, or high wall (the middle of a high
    /// wall is a safe hiding spot; its ends are corners you can lean out of and fire).</summary>
    private void WallCandidates(Wall w, List<Candidate> into, Func<Vector2, bool> inWindow)
    {
        const float spacing = 2f;
        Vector2 dir = w.Direction, normal = Geo.Perp(dir);
        float len = w.Length;
        int count = Math.Max(1, (int)(len / spacing));
        float offset = w.Thickness * 0.5f + 0.6f;
        for (int i = 0; i <= count; i++)
        {
            float along = count == 0 ? len * 0.5f : len * i / count;
            Vector2 basePos = w.A + dir * along;
            bool nearEnd = along < 1.5f || along > len - 1.5f;
            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float side = sideIndex == 0 ? 1f : -1f;
                Vector2 pos = basePos + normal * (offset * side);
                if (!inWindow(pos) && !inWindow(pos + normal * (1.2f * side))) continue;
                // Step out from the wall until the spot is walkable (the nav grid is 1 m squares).
                for (int n = 0; n < 4 && !Nav.IsWalkable(pos); n++) pos += normal * (0.3f * side);
                if (!inWindow(pos)) continue;
                if (w.Hedge) into.Add(new Candidate(pos, CoverKind.Hedge, -normal * side, _tr.HedgeProtection, true));
                else if (w.High) into.Add(new Candidate(pos, CoverKind.HighWall, -normal * side, nearEnd ? 0.85f : 0.95f, nearEnd));
                else into.Add(new Candidate(pos, CoverKind.LowWall, -normal * side, _combat.LowWallProtection, true));
            }
        }
    }

    // ---------------------------------------------------------------- buckets

    private SparseBuckets<T> NewBuckets<T>() => new(_bucketsX, _bucketsY);

    private static void AddToBuckets<T>(SparseBuckets<T> buckets, T item, float minX, float minY, float maxX, float maxY) =>
        buckets.AddRect(item, (int)(minX / BucketSize), (int)(minY / BucketSize), (int)(maxX / BucketSize), (int)(maxY / BucketSize));

    private static void AddToChunks<T>(SparseBuckets<T> chunks, T item, float minX, float minY, float maxX, float maxY) =>
        chunks.AddRect(item, (int)MathF.Floor(minX / CoverChunkSize), (int)MathF.Floor(minY / CoverChunkSize),
            (int)MathF.Floor(maxX / CoverChunkSize), (int)MathF.Floor(maxY / CoverChunkSize));

    private static List<T>? BucketAt<T>(SparseBuckets<T> buckets, Vector2 p)
    {
        return buckets.Get((int)(p.X / BucketSize), (int)(p.Y / BucketSize));
    }

    // ---------------------------------------------------------------- smoke screens (milestone 7)

    private readonly List<SmokeCloud> _smoke = new();
    /// <summary>Smoke clouds from smoke shells. They hide everything behind them until they thin out.</summary>
    public IReadOnlyList<SmokeCloud> Smoke => _smoke;

    public SmokeCloud AddSmoke(Vector2 at, float radius, float born, float duration)
    {
        var c = new SmokeCloud { Center = at, FullRadius = radius, Born = born, Expires = born + duration };
        _smoke.Add(c);
        return c;
    }

    /// <summary>Clouds grow to full size over a few seconds, drift with the wind and thin out at the end.</summary>
    public void UpdateSmoke(float time, float dt, Vector2 wind, float growTime)
    {
        for (int i = _smoke.Count - 1; i >= 0; i--)
        {
            var c = _smoke[i];
            if (time >= c.Expires) { _smoke.RemoveAt(i); continue; }
            c.Center += wind * dt;
            float age = time - c.Born, left = c.Expires - time;
            float grow = Math.Clamp(age / MathF.Max(growTime, 0.1f), 0f, 1f);
            float thin = Math.Clamp(left / 10f, 0f, 1f);
            c.Radius = c.FullRadius * (0.3f + 0.7f * grow) * (0.6f + 0.4f * thin);
            c.Density = MathF.Min(grow * 1.5f, 1f) * thin;
        }
    }

    /// <summary>A line of sight is blocked if it passes through the thick middle of a cloud. Two men close
    /// together inside the smoke can still see each other.</summary>
    private bool SmokeBlocks(Vector2 a, Vector2 b)
    {
        if (Vector2.DistanceSquared(a, b) < 12f * 12f) return false;
        foreach (var c in _smoke)
        {
            if (c.Density < 0.5f) continue;
            float core = c.Radius * 0.8f;
            if (Geo.PointSegmentDistSq(c.Center, a, b, out _) < core * core) return true;
        }
        return false;
    }
}
