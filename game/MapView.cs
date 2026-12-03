using System.Collections.Generic;
using Godot;
using GroundWar.Sim;
using GroundWar.Sim.Map;
using GroundWar.Sim.Units;
using Side = GroundWar.Sim.Units.Side;
using SVec2 = System.Numerics.Vector2;

namespace GroundWar.Game;

/// <summary>Draws the battlefield: ground, walls, craters, objectives, and the grid and cover overlays.</summary>
public partial class MapView : Node3D
{
    public enum GridMode { Off, Cover, Visibility, Control }

    private readonly Battle _battle;
    private MultiMeshInstance3D _gridMesh = null!;
    private MultiMeshInstance3D _coverMesh = null!;
    private GridMode _gridMode = GridMode.Off;
    private float _refreshTimer;

    public GridMode Grid => _gridMode;
    public bool CoverVisible => _coverMesh.Visible;

    public MapView(Battle battle) { _battle = battle; }

    public override void _Ready()
    {
        BuildGround();
        BuildWalls();
        BuildCraters();
        BuildObjectives();
        BuildGridOverlay();
        BuildCoverOverlay();
    }

    public void CycleGrid()
    {
        _gridMode = (GridMode)(((int)_gridMode + 1) % 4);
        _gridMesh.Visible = _gridMode != GridMode.Off;
        RefreshGrid();
    }

    public void ToggleCover()
    {
        _coverMesh.Visible = !_coverMesh.Visible;
        RefreshCover();
    }

    public override void _Process(double delta)
    {
        _refreshTimer -= (float)delta;
        if (_refreshTimer > 0) return;
        _refreshTimer = 0.25f;
        if (_battle.Map.Craters.Count != _cratersDrawn) RebuildFoxholes();
        if (WireSignature() != _wireDrawn) RebuildWire();
        if (_gridMode == GridMode.Control) RefreshGrid();
        if (_coverMesh.Visible) RefreshCover();
    }

    // ---------------------------------------------------------------- static scenery

    private void BuildGround()
    {
        var map = _battle.Map;
        var t = map.Terrain;
        if (t.Flat && !t.HasWoods && !t.HasCrops && !t.HasTrees)
        {
            // The plain grey test range, as before.
            var ground = new MeshInstance3D
            {
                Name = "Ground",
                Mesh = new PlaneMesh { Size = new Vector2(map.Width + 400, map.Height + 400) },
                Position = new Vector3(map.Width * 0.5f, 0, map.Height * 0.5f),
            };
            var mat = new ShaderMaterial { Shader = Draw.LoadShader("res://game/shaders/ground.gdshader") };
            mat.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
            ground.MaterialOverride = mat;
            AddChild(ground);
            return;
        }
        BuildTerrain();
        BuildTrees();
    }

    /// <summary>The ground as one mesh: a 4 m grid of points lifted to the terrain's height and coloured by what
    /// grows there (grass, wheat, woodland floor). It runs 200 m past the map's edge, so the hills don't end in a cliff.</summary>
    private void BuildTerrain()
    {
        var map = _battle.Map;
        var t = map.Terrain;
        const float margin = 200f;
        // On a big map the 4 m grid would be millions of points (an 8 km map: 4.4 million), too slow to build and
        // draw, so the grid is coarsened to keep about 1,000 squares a side (8 km: 12 m squares). Seen from far enough
        // out to take in a map that size, nobody can tell.
        int step = Mathf.Max(1, Mathf.CeilToInt((Mathf.Max(t.Width, t.Height) + 2 * margin / Terrain.CellSize) / 1000f));
        float cell = Terrain.CellSize * step;
        int x0 = -(int)(margin / cell), y0 = x0;
        int nx = (t.Width + step - 1) / step + 2 * (int)(margin / cell), ny = (t.Height + step - 1) / step + 2 * (int)(margin / cell);
        var verts = new Vector3[(nx + 1) * (ny + 1)];
        var normals = new Vector3[verts.Length];
        var colors = new Color[verts.Length];
        var grass = new Color(0.36f, 0.45f, 0.26f);
        var wheat = new Color(0.72f, 0.62f, 0.3f);
        var floor = new Color(0.25f, 0.31f, 0.2f);
        for (int y = 0; y <= ny; y++)
        for (int x = 0; x <= nx; x++)
        {
            var p = new SVec2((x + x0) * cell, (y + y0) * cell);
            int i = y * (nx + 1) + x;
            verts[i] = new Vector3(p.X, t.HeightAt(p), p.Y);
            float hx = t.HeightAt(p + new SVec2(cell, 0)) - t.HeightAt(p - new SVec2(cell, 0));
            float hy = t.HeightAt(p + new SVec2(0, cell)) - t.HeightAt(p - new SVec2(0, cell));
            normals[i] = new Vector3(-hx, 2f * cell, -hy).Normalized();
            // A corner takes the colour of the squares round it, so patches have soft edges.
            Color c = default; int n = 0;
            for (int dy = -1; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
            {
                var q = p + new SVec2((dx + 0.5f) * cell, (dy + 0.5f) * cell);
                var col = !map.InBounds(q) ? grass : t.KindAt(q) switch { GroundKind.Woods => floor, GroundKind.Crops => wheat, _ => grass };
                c += col; n++;
            }
            colors[i] = c / n;
        }
        var idx = new int[nx * ny * 6];
        int k = 0;
        for (int y = 0; y < ny; y++)
        for (int x = 0; x < nx; x++)
        {
            int a = y * (nx + 1) + x, b2 = a + 1, c2 = a + nx + 1, d = c2 + 1;
            idx[k++] = a; idx[k++] = b2; idx[k++] = c2;
            idx[k++] = b2; idx[k++] = d; idx[k++] = c2;
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var mat = new ShaderMaterial { Shader = Draw.LoadShader("res://game/shaders/terrain.gdshader") };
        mat.SetShaderParameter("map_size", new Vector2(map.Width, map.Height));
        AddChild(new MeshInstance3D { Name = "Ground", Mesh = mesh, MaterialOverride = mat });
    }

    /// <summary>Every tree the sim knows about (see Terrain.Trees), drawn as two batches: trunks and crowns.</summary>
    private void BuildTrees()
    {
        var trees = _battle.Map.Terrain.Trees;
        if (trees.Count == 0) return;
        var trunks = new List<Transform3D>(trees.Count);
        var crowns = new List<Transform3D>(trees.Count);
        for (int i = 0; i < trees.Count; i++)
        {
            var tr = trees[i];
            float h = tr.HeightMetres, trunk = h * 0.45f;
            float spread = h * 0.32f * (0.85f + 0.3f * ((i * 37) % 10) / 10f);
            trunks.Add(new Transform3D(Basis.FromScale(new Vector3(tr.Radius, trunk, tr.Radius)), Draw.To3(tr.Position, trunk * 0.5f)));
            var basis = new Basis(Vector3.Up, i * 1.7f) * Basis.FromScale(new Vector3(spread, h * 0.36f, spread));
            crowns.Add(new Transform3D(basis, Draw.To3(tr.Position, h * 0.66f)));
        }
        // Treetops thin out (dithered) as the camera comes close, so you can watch the men under them.
        var crownMat = Draw.Lit(new Color(0.2f, 0.36f, 0.17f));
        crownMat.DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither;
        crownMat.DistanceFadeMinDistance = 35f;
        crownMat.DistanceFadeMaxDistance = 80f;
        AddChild(Draw.Batch(new CylinderMesh { TopRadius = 0.7f, BottomRadius = 1f, Height = 1f, RadialSegments = 6, Rings = 1 },
            Draw.Lit(new Color(0.3f, 0.23f, 0.16f)), trunks));
        AddChild(Draw.Batch(new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 8, Rings = 5 },
            crownMat, crowns));
    }

    // Walls, craters and objective rings are each drawn as one batch, so a big map with hundreds
    // of them costs a few draw calls instead of hundreds.

    private void BuildWalls()
    {
        var low = new List<Transform3D>();
        var high = new List<Transform3D>();
        var hedges = new List<Transform3D>();
        foreach (var w in _battle.Map.Walls)
        {
            var mid = (w.A + w.B) * 0.5f;
            float h = w.HeightMetres;
            var basis = new Basis(Vector3.Up, Draw.YawFor(w.Direction)) * Basis.FromScale(new Vector3(w.Thickness, h + 0.6f, w.Length + w.Thickness)); // 0.6 m into the ground, for slopes
            if (w.Hedge)
            {
                // A hedgerow: a low earth bank with a thick, slightly ragged hedge on top.
                float hh = h * (0.9f + 0.2f * ((w.Id * 13) % 10) / 10f);
                var hb = new Basis(Vector3.Up, Draw.YawFor(w.Direction)) * Basis.FromScale(new Vector3(w.Thickness, hh + 0.6f, w.Length + w.Thickness));
                hedges.Add(new Transform3D(hb, Draw.To3(mid, hh * 0.5f - 0.3f)));
                continue;
            }
            (w.High ? high : low).Add(new Transform3D(basis, Draw.To3(mid, h * 0.5f - 0.3f)));
        }
        var box = new BoxMesh { Size = Vector3.One };
        if (low.Count > 0) AddChild(Draw.Batch(box, Draw.Lit(new Color(0.62f, 0.60f, 0.55f)), low));
        if (high.Count > 0) AddChild(Draw.Batch(box, Draw.Lit(new Color(0.48f, 0.45f, 0.42f)), high));
        if (hedges.Count > 0) AddChild(Draw.Batch(box, Draw.Lit(new Color(0.22f, 0.36f, 0.16f)), hedges));
    }

    private void BuildCraters()
    {
        var discs = new List<Transform3D>();
        var rims = new List<Transform3D>();
        _cratersDrawn = _battle.Map.Craters.Count;
        foreach (var c in _battle.Map.Craters)
        {
            if (c.Foxhole) continue;
            discs.Add(new Transform3D(Draw.GroundTilt(c.Center) * Basis.FromScale(new Vector3(c.Radius, 1, c.Radius)), Draw.To3(c.Center, 0.02f)));
            rims.Add(new Transform3D(Draw.GroundTilt(c.Center) * Basis.FromScale(new Vector3(c.Radius, 0.35f * c.Radius, c.Radius)), Draw.To3(c.Center, 0f)));
        }
        if (discs.Count == 0) return;
        AddChild(Draw.Batch(new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 0.04f, RadialSegments = 24 },
            Draw.Lit(new Color(0.28f, 0.26f, 0.23f)), discs));
        // A unit ring: scaled by the crater radius sideways; its height is divided back out above.
        AddChild(Draw.Batch(new TorusMesh { InnerRadius = 0.92f, OuterRadius = 1.3f, Rings = 24, RingSegments = 8 },
            Draw.Lit(new Color(0.36f, 0.34f, 0.30f)), rims));
    }

    private int _cratersDrawn;
    private Node3D? _foxholes;

    /// <summary>Foxholes are dug during the battle, so they're redrawn (as one batch) whenever a new one appears.</summary>
    private void RebuildFoxholes()
    {
        var map = _battle.Map;
        _cratersDrawn = map.Craters.Count;
        _foxholes?.QueueFree();
        var holes = new List<Transform3D>();
        var spoil = new List<Transform3D>();
        foreach (var c in map.Craters)
        {
            if (!c.Foxhole) continue;
            holes.Add(new Transform3D(Draw.GroundTilt(c.Center) * Basis.FromScale(new Vector3(c.Radius, 1, c.Radius)), Draw.To3(c.Center, 0.03f)));
            spoil.Add(new Transform3D(Draw.GroundTilt(c.Center) * Basis.FromScale(new Vector3(c.Radius * 1.1f, 0.5f, c.Radius * 1.1f)), Draw.To3(c.Center, 0f)));
        }
        _foxholes = new Node3D { Name = "Foxholes" };
        if (holes.Count > 0)
        {
            _foxholes.AddChild(Draw.Batch(new CylinderMesh { TopRadius = 1f, BottomRadius = 1f, Height = 0.04f, RadialSegments = 12 },
                Draw.Lit(new Color(0.20f, 0.17f, 0.13f)), holes));
            // The dug-out earth piled in a ring round the hole.
            _foxholes.AddChild(Draw.Batch(new TorusMesh { InnerRadius = 0.95f, OuterRadius = 1.45f, Rings = 12, RingSegments = 6 },
                Draw.Lit(new Color(0.42f, 0.34f, 0.24f)), spoil));
        }
        AddChild(_foxholes);
        // The cover overlay has one marker per cover point, so it needs rebuilding too.
        bool coverOn = _coverMesh.Visible;
        _coverMesh.QueueFree();
        BuildCoverOverlay();
        _coverMesh.Visible = coverOn;
    }

    // ---------------------------------------------------------------- barbed wire (docs/systems/trenches-and-wire.md)

    private int _wireDrawn;
    private Node3D? _wireNode;

    /// <summary>Changes whenever a belt is started or its state moves by a tenth, so the wire is redrawn then.</summary>
    private int WireSignature()
    {
        int sig = _battle.Map.Wire.Count * 1000;
        foreach (var w in _battle.Map.Wire) sig += (int)(w.Integrity * 10f) * (w.Id + 1) + w.Gaps.Count * 7 * (w.Id + 1);
        return sig;
    }

    /// <summary>Each belt as a row of pickets with a low coil between them. A belt being laid shows as far as it has
    /// got; a cut or decaying one loses pickets and coil along its length, and gaps cut by attackers are left open.</summary>
    private void RebuildWire()
    {
        _wireDrawn = WireSignature();
        _wireNode?.QueueFree();
        var posts = new List<Transform3D>();
        var coils = new List<Transform3D>();
        foreach (var w in _battle.Map.Wire)
        {
            float len = (w.B - w.A).Length();
            if (len < 1f || w.Integrity <= 0f) continue;
            var dir = (w.B - w.A) / len;
            int n = (int)(len / 3f);
            float yaw = Mathf.Atan2(-dir.Y, dir.X);
            for (int i = 0; i <= n; i++)
            {
                // Laying: the first part of the belt. Damaged: every so often a gap.
                float t = i / (float)System.Math.Max(1, n);
                if (w.Laying ? t > w.Integrity : (i * 7919 % 10) >= w.Integrity * 10f) continue;
                if (w.InGap(i * 3f) || i < n && w.InGap(i * 3f + 1.5f)) continue; // a gap the attackers have cut
                var p = w.A + dir * (i * 3f);
                posts.Add(new Transform3D(Basis.Identity, Draw.To3(p, 0.6f)));
                if (i < n)
                    coils.Add(new Transform3D(new Basis(Vector3.Up, yaw) * Basis.FromScale(new Vector3(3f, 1f, 1f)), Draw.To3(p + dir * 1.5f, 0.35f)));
            }
        }
        _wireNode = new Node3D { Name = "Wire" };
        if (posts.Count > 0)
        {
            _wireNode.AddChild(Draw.Batch(new BoxMesh { Size = new Vector3(0.08f, 1.2f, 0.08f) }, Draw.Lit(new Color(0.30f, 0.24f, 0.16f)), posts));
            _wireNode.AddChild(Draw.Batch(new BoxMesh { Size = new Vector3(1f, 0.6f, 0.5f) }, Draw.Lit(new Color(0.35f, 0.33f, 0.30f, 0.6f)), coils));
        }
        AddChild(_wireNode);
    }

    private void BuildObjectives()
    {
        // Rings are grouped by side and size, so they share a mesh and a material.
        var rings = new Dictionary<(Side, float), List<Transform3D>>();
        var flags = new Dictionary<Side, List<Transform3D>>();
        var poles = new List<Transform3D>();
        foreach (var g in _battle.Groups)
        {
            var key = (g.Side, g.ObjectiveRadius);
            if (!rings.TryGetValue(key, out var list)) rings[key] = list = new List<Transform3D>();
            list.Add(new Transform3D(Basis.FromScale(new Vector3(1, 0.1f, 1)), Draw.To3(g.Objective, 0.05f + g.Id * 0.02f)));
            // A flag for the attacker's objective.
            if (g.Order == GroupOrder.Advance)
            {
                poles.Add(new Transform3D(Basis.Identity, Draw.To3(g.Objective, 2.5f)));
                if (!flags.TryGetValue(g.Side, out var f)) flags[g.Side] = f = new List<Transform3D>();
                f.Add(new Transform3D(Basis.Identity, Draw.To3(g.Objective, 4.5f) + new Vector3(0, 0, 0.8f)));
            }
        }
        foreach (var ((side, radius), list) in rings)
        {
            var mesh = new TorusMesh { InnerRadius = radius - 0.25f, OuterRadius = radius + 0.25f, Rings = 64, RingSegments = 4 };
            AddChild(Draw.Batch(mesh, Draw.Unlit(SideColor(side, 0.35f), transparent: true), list, shadows: false));
        }
        if (poles.Count > 0)
            AddChild(Draw.Batch(new BoxMesh { Size = new Vector3(0.1f, 5f, 0.1f) }, Draw.Lit(new Color(0.2f, 0.2f, 0.2f)), poles));
        foreach (var (side, list) in flags)
            AddChild(Draw.Batch(new BoxMesh { Size = new Vector3(0.05f, 1f, 1.6f) }, Draw.Unlit(SideColor(side, 1f)), list));
    }

    private static Color SideColor(Side side, float alpha) =>
        side == Side.Blue ? new Color(0.35f, 0.55f, 1f, alpha) : new Color(1f, 0.35f, 0.3f, alpha);

    // ---------------------------------------------------------------- overlays

    private void BuildGridOverlay()
    {
        var grid = _battle.Grid;
        float size = grid.CellSize * 0.94f;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new PlaneMesh { Size = new Vector2(size, size) },
            InstanceCount = grid.Width * grid.Height,
        };
        for (int y = 0; y < grid.Height; y++)
        for (int x = 0; x < grid.Width; x++)
        {
            var c = grid.CellCenter(x, y);
            mm.SetInstanceTransform(y * grid.Width + x, new Transform3D(Basis.Identity, Draw.To3(c, 0.25f)));
        }
        _gridMesh = new MultiMeshInstance3D
        {
            Name = "GridOverlay",
            Multimesh = mm,
            MaterialOverride = Draw.VertexColored(transparent: true),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_gridMesh);
    }

    private void RefreshGrid()
    {
        if (_gridMode == GridMode.Off) return;
        var grid = _battle.Grid;
        var mm = _gridMesh.Multimesh;
        for (int i = 0; i < grid.Width * grid.Height; i++)
        {
            Color c = _gridMode switch
            {
                GridMode.Cover => grid.Cover[i] <= 0f ? new Color(0, 0, 0, 0.05f) : new Color(0.2f, 0.9f, 0.3f, 0.15f + 0.5f * grid.Cover[i]),
                GridMode.Visibility => new Color(1f, 0.9f, 0.3f, 0.05f + 0.45f * grid.Visibility[i]),
                _ => grid.Control[i] < 0
                    ? new Color(0.3f, 0.5f, 1f, 0.6f * -grid.Control[i])
                    : new Color(1f, 0.3f, 0.25f, 0.6f * grid.Control[i]),
            };
            mm.SetInstanceColor(i, c);
        }
    }

    private void BuildCoverOverlay()
    {
        var points = _battle.Map.CoverPoints;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = new BoxMesh { Size = new Vector3(0.5f, 0.2f, 1.2f) },
            InstanceCount = points.Count,
        };
        for (int i = 0; i < points.Count; i++)
        {
            var cp = points[i];
            // Each marker is a short bar pointing towards the side it protects from. Crater markers are small squares.
            var basis = cp.Facing == SVec2.Zero
                ? Basis.Identity.Scaled(new Vector3(1.6f, 1f, 0.6f))
                : new Basis(Vector3.Up, Draw.YawFor(cp.Facing));
            mm.SetInstanceTransform(i, new Transform3D(basis, Draw.To3(cp.Position, 0.1f)));
        }
        _coverMesh = new MultiMeshInstance3D
        {
            Name = "CoverOverlay",
            Multimesh = mm,
            MaterialOverride = Draw.VertexColored(transparent: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_coverMesh);
    }

    private void RefreshCover()
    {
        var points = _battle.Map.CoverPoints;
        var mm = _coverMesh.Multimesh;
        for (int i = 0; i < points.Count; i++)
        {
            var cp = points[i];
            Color c = cp.ClaimedBy >= 0 ? new Color(1f, 0.6f, 0.1f)
                : cp.Kind switch
                {
                    CoverKind.LowWall => new Color(0.2f, 0.9f, 0.3f),
                    CoverKind.Crater => new Color(0.8f, 0.9f, 0.2f),
                    CoverKind.Foxhole => new Color(0.75f, 0.5f, 0.25f),
                    CoverKind.Hedge => new Color(0.1f, 0.6f, 0.2f),
                    CoverKind.Tree => new Color(0.5f, 0.75f, 0.35f),
                    _ => cp.CanFire ? new Color(0.2f, 0.9f, 0.9f) : new Color(0.3f, 0.4f, 1f),
                };
            mm.SetInstanceColor(i, c);
        }
    }
}
