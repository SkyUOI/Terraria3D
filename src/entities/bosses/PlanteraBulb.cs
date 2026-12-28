using Godot;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Plantera's Bulb: the breakable Underground Jungle plant that summons Plantera
/// in vanilla Terraria. Replaces the old craftable PlanterasBulb consumable flow.
/// </summary>
public partial class PlanteraBulb : StaticBody3D, IDamageable
{
    public string BulbId { get; set; } = string.Empty;
    public bool Broken { get; private set; }
    public bool IsDead => Broken;

    public override void _Ready()
    {
        AddToGroup("plantera_bulb");
        CollisionLayer = 1;
        CollisionMask = 0;
        AddChild(new CollisionShape3D
        {
            Name = "BulbCollider",
            Shape = new SphereShape3D { Radius = 0.65f },
        });
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = "Tiles_238",
            TotalFrames = 4,
            IdleFrame = 3,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = 0.045f,
            BottomOffsetY = -0.80f,
            AlwaysAnimate = false,
        };
        AddChild(sprite);
        if (BossModel3D.AttachPartModel(this, "PlanteraBulb", 1.0f) is { } bulbModel)
        {
            bulbModel.Position = new Vector3(0f, -0.80f, 0f);
            sprite.SuppressMesh = true;
        }
        AddChild(new OmniLight3D
        {
            Name = "BulbGlow",
            Position = new Vector3(0f, 0.45f, 0f),
            LightColor = new Color(1f, 0.45f, 0.75f),
            LightEnergy = 1.1f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        });
    }

    public void TakeDamage(int amount, Vector3 knockbackDirection, float knockbackForce, DamageType type)
    {
        if (Broken || amount <= 0) return;
        var main = GetTree()?.CurrentScene as Main;
        if (main?.Network?.IsClient == true) return;
        Broken = true;
        main?.Persistence?.MarkPlanteraBulbBroken(BulbId);
        main?.SpawnManager?.SpawnBossNearPlayer("Plantera");
        Terraria3D.audio.SoundManager.PlayBossRoar();
        QueueFree();
    }
}
