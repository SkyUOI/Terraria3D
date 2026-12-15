using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Portal Gun shot (vanilla projectile 601): flies from the muzzle toward the targeted
/// voxel surface with the authentic 2-frame Projectile_601 sprite, then requests portal
/// placement on arrival. Form 0 is orange (left click), form 1 blue (right click).
/// </summary>
public partial class PortalBoltProjectile : Node3D
{
    public const string BoltSpriteName = "Projectile_601";
    public const int BoltFrames = 2;
    public const float TravelSpeed = 38f;

    public Player? OwnerPlayer { get; set; }
    public Vector3 StartPosition { get; set; }
    public Vector3 TargetPosition { get; set; }
    public Vector3I SupportCell { get; set; }
    public Vector3 SurfaceNormal { get; set; } = Vector3.Up;
    public Vector3 LocalSurfacePoint { get; set; } = new(0.5f, 1.0f, 0.5f);
    public int Form { get; set; }
    public Color BoltColor => Form == 0
        ? new Color(1.0f, 0.55f, 0.12f)
        : new Color(0.18f, 0.72f, 1.0f);

    private Hd2dSprite? _sprite;
    private float _age;
    private const float MaxAge = 1.5f;

    public override void _Ready()
    {
        AddToGroup("portal_bolt");
        var frames = Hd2dSprite.GetOrBuildSheet(BoltSpriteName, BoltFrames);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "BoltSprite",
                SpriteName = BoltSpriteName,
                TotalFrames = BoltFrames,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = BoltFrames,
                AnimationFps = 12f,
                PixelWorldSize = 0.036f,
                BottomOffsetY = -frames[0].Height * 0.036f * 0.5f,
                AlwaysAnimate = true,
            };
            AddChild(_sprite);
            if (_sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")?.MaterialOverride is StandardMaterial3D mat)
            {
                mat.AlbedoColor = BoltColor;
                mat.EmissionEnabled = true;
                mat.Emission = BoltColor;
                mat.EmissionEnergyMultiplier = 2.2f;
            }
        }
        AddChild(new OmniLight3D
        {
            Name = "BoltLight",
            LightColor = BoltColor,
            LightEnergy = 1.8f,
            OmniRange = 5.0f,
            ShadowEnabled = false,
        });
        GlobalPosition = StartPosition;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _age += dt;
        Vector3 toTarget = TargetPosition - GlobalPosition;
        float dist = toTarget.Length();
        float step = TravelSpeed * dt;
        if (dist <= Mathf.Max(step, 0.35f) || _age >= MaxAge)
        {
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                OwnerPlayer.RequestPortalPlacement(SupportCell, SurfaceNormal, Form, LocalSurfacePoint);
            QueueFree();
            return;
        }
        GlobalPosition += toTarget / dist * step;
    }
}
