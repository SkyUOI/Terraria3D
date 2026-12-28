using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D;

/// <summary>
/// Old One's Army lane portal (vanilla NPC 549, hidden helper with 8 frames of
/// NPC_549.png). Spawns on both sides of the Eternia Crystal Stand and marks where
/// Etherian enemies enter the arena.
/// </summary>
public partial class Dd2LanePortal : Node3D
{
    public const float PixelWorldSize = 0.025f;
    public bool LeftGate { get; set; }
    /// <summary>Client-side visual mirror driven by host world snapshots.</summary>
    public bool IsNetworkProxy { get; set; }

    private Node3D? _model3d;
    private float _clock;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_lane_portal");
        AddToGroup("dd2_portal");
        var raw = LocalAssets.RawImage("NPC_549");
        float frameH = raw == null ? 204f : raw.GetHeight() / 8f;
        var sprite = new Hd2dSprite
        {
            Name = "PortalSprite",
            SpriteName = "NPC_549",
            TotalFrames = 8,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 8,
            AnimationFps = 10f,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = 0f,
            AlwaysAnimate = true,
        };
        AddChild(sprite);
        _model3d = BossModel3D.AttachPartModel(this, "DD2LanePortal", 1.20f);
        if (_model3d != null)
        {
            _model3d.Position = new Vector3(0f, 2.74f, 0f);
            sprite.SuppressMesh = true;
        }
        AddChild(new OmniLight3D
        {
            Name = "PortalGlow",
            Position = new Vector3(0f, frameH * PixelWorldSize * 0.5f, 0f),
            LightColor = new Color(0.62f, 0.28f, 1f),
            LightEnergy = 1.7f,
            OmniRange = 10f,
            ShadowEnabled = false,
        });
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_model3d == null || !GodotObject.IsInstanceValid(_model3d)) return;
        _clock += (float)delta;
        float pulse = 1f + Mathf.Sin(_clock * 3.2f) * 0.035f;
        _model3d.Scale = new Vector3(1.20f * pulse, 1.20f * (2f - pulse), 1.20f);
    }

    /// <summary>World-space spawn point at the bottom center of the portal.</summary>
    public Vector3 SpawnPoint => GlobalPosition + Vector3.Up * 1.1f;
}
