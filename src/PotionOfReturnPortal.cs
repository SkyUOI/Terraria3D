using Godot;

namespace Terraria3D;

/// <summary>
/// Visual 3D portal for Potion of Return (ItemID 4870): one home portal where the player
/// returns to spawn and one exit portal at the original use position. Interacting with the
/// home portal returns the player to the original location and consumes both portals.
/// </summary>
public partial class PotionOfReturnPortal : Node3D
{
    public bool IsHomePortal { get; set; }
    public string PortalKind => IsHomePortal ? "Home" : "Exit";
    public int PulseTicks { get; private set; }
    private MeshInstance3D? _ring;

    public override void _Ready()
    {
        AddToGroup("potion_of_return_portal");
        Name = IsHomePortal ? "PotionOfReturnHomePortal" : "PotionOfReturnExitPortal";
        Color color = IsHomePortal ? new Color(0.32f, 0.86f, 1f) : new Color(0.64f, 0.48f, 1f);
        _ring = new MeshInstance3D
        {
            Name = "PortalRing",
            Mesh = new TorusMesh { InnerRadius = 0.34f, OuterRadius = 0.62f, Rings = 24, RingSegments = 8 },
            RotationDegrees = new Vector3(90f, 0f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = color,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                EmissionEnabled = true,
                Emission = color,
                EmissionEnergyMultiplier = 2.2f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            },
        };
        AddChild(_ring);
        AddChild(new OmniLight3D
        {
            Name = "PortalLight",
            LightColor = color,
            LightEnergy = 1.3f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        });
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        PulseTicks++;
        RotationDegrees = new Vector3(RotationDegrees.X, RotationDegrees.Y + dt * 75f, RotationDegrees.Z);
        float pulse = 1f + 0.06f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 4f);
        if (_ring != null)
            _ring.Scale = Vector3.One * pulse;
    }
}
