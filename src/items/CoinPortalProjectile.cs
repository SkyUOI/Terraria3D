using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla lucky pot Coin Portal (projectile 518, WorldGen.cs:48218-48222): a portal
/// left behind by a pot broken with outstanding luck that sprays coins for players
/// nearby. The compressed-world mapping is a stationary portal that emits coin drops
/// every 0.6 seconds for roughly 12 seconds, then pops — vanilla drives coin timing
/// through its projectile AI ticks, which this project has not ported for type 518.
/// </summary>
public partial class CoinPortalProjectile : Node3D
{
    public const string SpriteName = "Projectile_518";
    private const float Lifetime = 12f;
    private const float EmitInterval = 0.6f;

    private float _age;
    private float _emitTimer;

    public static void Spawn(Main main, Vector3 worldPos)
    {
        if (main.SpawnManager == null) return;
        var portal = new CoinPortalProjectile { Position = worldPos };
        main.AddChild(portal);
    }

    public override void _Ready()
    {
        AddToGroup("projectiles");
        var sprite = new Hd2dSprite
        {
            Name = "PortalSprite",
            SpriteName = SpriteName,
            TotalFrames = 1,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 1,
            PixelWorldSize = 0.036f,
            AlwaysAnimate = true,
        };
        AddChild(sprite);
        if (sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")?.MaterialOverride is StandardMaterial3D mat)
        {
            mat.EmissionEnabled = true;
            mat.Emission = new Color(1f, 0.85f, 0.35f);
            mat.EmissionEnergyMultiplier = 1.6f;
        }

        AddChild(new OmniLight3D
        {
            Name = "PortalGlow",
            LightColor = new Color(1f, 0.85f, 0.35f),
            LightEnergy = 1.2f,
            OmniRange = 5f,
            ShadowEnabled = false,
        });
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        float dt = (float)delta;
        _age += dt;
        if (_age >= Lifetime)
        {
            QueueFree();
            return;
        }

        _emitTimer += dt;
        if (_emitTimer < EmitInterval) return;
        _emitTimer = 0f;
        if (GetParent() is not Main main || main.SpawnManager == null) return;
        // Coin spray approximating vanilla's portal payouts: mixed copper/silver drops.
        string coin = GD.Randf() < 0.35f ? "SilverCoin" : "CopperCoin";
        int amount = GD.RandRange(1, 3);
        main.SpawnManager.SpawnDroppedItem(coin, amount, GlobalPosition + Vector3.Up * 0.3f);
        SoundManager.PlayLegacyNamedCue("Coin_0", GlobalPosition);
    }
}
