using Godot;
using Terraria3D.entities.components;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Vanilla NPC 328 Pumpking Blade arms (NPC.cs SetDefaults 10896-10911, AI_059).
/// Spawned by Pumpking 327 as two invulnerable separate NPCs (left ai0=-1, right ai0=+1,
/// right initial ai3=150). 80x80 px, Classic 5000 HP / 14 defense / 65 contact damage,
/// dontTakeDamage=true, noGravity/noTileCollide. AI_059 motion lives in pure
/// MoonBossAi Arm59; this BossPart mirrors the exact state into a hotbox/contact entity.
/// </summary>
public partial class PumpkingBlade : BossPart
{
    public const float Pixel = 0.03125f;
    public const float WidthPx = 80f;
    public const float HeightPx = 80f;
    public const int ClassicLife = 5000;
    public const int BaseDefense = 14;
    public const int ClassicContactDamage = 65;

    public int ArmSide { get; set; } = -1;
    public float ArmCenterXPx { get; private set; }
    public float ArmCenterYScreenPx { get; private set; }
    public float ArmRotationRadians { get; private set; }
    public int ArmSpriteDirection { get; private set; }
    public float ArmAi2 { get; private set; }
    public float ArmAi3 { get; private set; }
    public float ArmLocalAi1 { get; private set; }
    public bool ArmActive { get; private set; } = true;
    public bool ArmSynced { get; private set; }

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("pumpking_blade");
        if (Health != null)
            Health.KnockbackResistance = 1f;
        ConfigureContactDamageShape(new SphereShape3D { Radius = WidthPx * Pixel * 0.5f });
    }

    protected override void TickPart(float dt)
    {
        Velocity = Vector3.Zero;
    }

    /// <summary>Mirror one fixed tick of MoonBossAi Arm59 into the hotbox entity.</summary>
    public void SyncFromArm(float centerXPx, float centerYScreenPx, float rotationRadians,
        int spriteDirection, float ai2, float ai3, float localAi1, bool active, float zLock)
    {
        ArmCenterXPx = centerXPx;
        ArmCenterYScreenPx = centerYScreenPx;
        ArmRotationRadians = rotationRadians;
        ArmSpriteDirection = spriteDirection;
        ArmAi2 = ai2;
        ArmAi3 = ai3;
        ArmLocalAi1 = localAi1;
        ArmActive = active;
        ArmSynced = true;
        GlobalPosition = new Vector3(centerXPx * Pixel, -centerYScreenPx * Pixel, zLock);
        Velocity = Vector3.Zero;
    }

    public override void OnDamage(int amount, Vector3 knockbackDir, float knockbackForce)
    {
        // Vanilla NPC 328 has dontTakeDamage = true.
    }
}
