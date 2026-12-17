using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Laser Drill (item 2798, vanilla Projectile 445) visual: thin emissive teal beam from the
/// player's hand to the targeted voxel face with the authentic Projectile_445 impact flare.
/// </summary>
public partial class LaserDrillBeam : Node3D
{
    public Vector3 StartPoint { get; set; }
    public Vector3 EndPoint { get; set; }
    public float LifeSeconds { get; set; } = 0.14f;
    public string SpriteName => "Projectile_445";
    public int SpriteFrames => 1;

    private float _age;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("martian_gear_projectile");
        AddToGroup("laser_drill_beam");
        GlobalPosition = StartPoint;
        Vector3 delta = EndPoint - StartPoint;
        float length = delta.Length();
        Vector3 mid = delta * 0.5f;
        Vector3 dir = length > 0.001f ? delta / length : Vector3.Forward;
        Basis basis = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.98f
            ? Basis.Identity
            : new Basis(new Quaternion(Vector3.Up, dir));
        var beamMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.55f, 1f, 0.85f, 0.78f),
            EmissionEnabled = true,
            Emission = new Color(0.35f, 0.95f, 0.75f),
            EmissionEnergyMultiplier = 3.8f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = false,
        };
        AddChild(new MeshInstance3D
        {
            Name = "LaserDrillBeamMesh",
            Transform = new Transform3D(basis, mid),
            Mesh = new CylinderMesh
            {
                TopRadius = 0.055f,
                BottomRadius = 0.035f,
                Height = Mathf.Max(0.05f, length),
                RadialSegments = 6,
                Rings = 1,
            },
            MaterialOverride = beamMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        var flare = new Hd2dSprite
        {
            Name = "LaserDrillImpactSprite",
            SpriteName = SpriteName,
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -16f * 0.032f * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(flare);
        flare.Position = delta;
        AddChild(new OmniLight3D
        {
            Name = "LaserDrillLight",
            Position = delta,
            LightColor = new Color(0.4f, 1f, 0.82f),
            LightEnergy = 1.8f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        });
    }

    public override void _Process(double delta)
    {
        _age += (float)delta;
        if (_age >= LifeSeconds)
            QueueFree();
    }
}
