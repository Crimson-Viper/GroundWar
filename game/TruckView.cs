using Godot;
using GroundWar.Sim.Units;
using Side = GroundWar.Sim.Units.Side;

namespace GroundWar.Game;

/// <summary>Draws one supply truck (docs/systems/trucks.md): the model from models/truck.glb (see docs/models.md and
/// UnitModels), or, without it, grey boxes: a cab, a canvas-covered load bed and four wheels. A wrecked truck goes
/// dark.</summary>
public partial class TruckView : Node3D
{
    public Soldier Truck { get; }
    private readonly System.Collections.Generic.List<StandardMaterial3D> _mats = new();
    private bool _wrecked;

    public TruckView(Soldier truck) { Truck = truck; }

    public override void _Ready()
    {
        var colour = Truck.Side == Side.Blue ? TankView.BlueColor : TankView.RedColor;
        var model = UnitModels.LoadTruck();
        if (model != null)
        {
            var holder = new Node3D { Basis = UnitModels.FaceForward };
            holder.AddChild(model);
            AddChild(holder);
            _mats.AddRange(UnitModels.Paint(model, colour));
            return;
        }
        var v = Truck.Vehicle!;
        var paint = Draw.Lit(colour, 0.8f);
        var canvas = Draw.Lit(new Color(0.45f, 0.43f, 0.33f));
        var tyre = Draw.Lit(new Color(0.12f, 0.12f, 0.12f));
        _mats.Add(paint); _mats.Add(canvas);
        // -Z is forward.
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(v.Width, 1.4f, 1.8f) }, MaterialOverride = paint, Position = new Vector3(0, 1.4f, -v.Length * 0.5f + 0.9f) });
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(v.Width, 1.6f, v.Length - 2.0f) }, MaterialOverride = canvas, Position = new Vector3(0, 1.7f, 1.0f) });
        foreach (float z in new[] { -v.Length * 0.32f, v.Length * 0.3f })
            foreach (float x in new[] { -1f, 1f })
                AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.45f, Height = 0.3f, RadialSegments = 10 },
                    MaterialOverride = tyre, Position = new Vector3(x * v.Width * 0.45f, 0.45f, z), RotationDegrees = new Vector3(0, 0, 90),
                });
    }

    public void UpdateVisual(Vector3 position, bool shown)
    {
        Visible = shown;
        if (!shown) return;
        Position = position;
        Rotation = new Vector3(0, Draw.YawFor(Truck.Facing), 0);
        if (Truck.Status == SoldierStatus.Dead && !_wrecked)
        {
            _wrecked = true;
            foreach (var m in _mats) { m.AlbedoColor = m.AlbedoColor.Darkened(0.75f); m.Metallic = 0f; }
        }
    }
}
