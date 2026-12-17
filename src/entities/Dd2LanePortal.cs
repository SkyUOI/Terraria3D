using Godot;
using Terraria3D.entities;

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

    /// <summary>World-space spawn point at the bottom center of the portal.</summary>
    public Vector3 SpawnPoint => GlobalPosition + Vector3.Up * 1.1f;
}
