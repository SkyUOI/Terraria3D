using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 1044 (Mushroom Boi explosion):
/// - SetDefaults: width/height 8, aiStyle 117, friendly, alpha 255, ignoreWater,
///   timeLeft 60, tileCollide false, penetrate -1, hide true, usesLocalNPCImmunity
///   localNPCHitCooldown -1. Spawned by AI_067 flag6 with damage * 1.33,
///   knockBack * 3 and ai0 = 0, ai1 = 2.
/// - AI_117: ai[1] += 0.01, scale = ai[1] (2.0 -> 2.01 before first hit),
///   ai[0]++ and Kill at 3 * projFrames[1044] = 3 updates; on ai[0] == 1 sets
///   width = height = (int)(52 * scale) centered on Center and calls Damage()
///   (rect half extent 26 * scale px). DeadCellsMushroomBoiExplosion particle
///   plays DeadCellsMushroomExplode with 50% chance and a blood-red burst.
/// 3D mapping: sphere/capsule contact: hostiles within 26*2.01 px radius + target
/// radius take damage once with Summon damage and 6 knockback (item KB 2 * 3).
/// </summary>
public partial class DeadCellsMushroomExplosion : Node3D
{
    public const int VanillaProjectileId = 1044;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 8;
    public const int HeightPx = 8;
    public const int LifetimeTicks = 3;
    public const float ScaleAtHit = 2.01f;
    public const float HitRectPx = 52f;
    public const string SoundName = "DeadCellsMushroomExplode";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 10;
    public float Knockback { get; set; } = 6f;
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int SoundCount { get; private set; }
    public bool SoundRollOverrideForTest { get; set; } = true;
    public bool Finished { get; private set; }
    public float HitRadiusWorld => HitRectPx * 0.5f * ScaleAtHit * PxWorld;

    private double _tickAccumulator;
    private MeshInstance3D? _sphere;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private float _visualAge;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("deadcells_mushroom_explosion");
        AddToGroup("deadcells_minion_projectile");
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        _material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.18f, 0.12f, 0.45f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.22f, 0.12f),
            EmissionEnergyMultiplier = 2.4f,
        };
        _sphere = new MeshInstance3D
        {
            Name = "MushroomBoiExplosionSphere",
            Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 16, Rings = 8 },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_sphere);
        _light = new OmniLight3D
        {
            Name = "MushroomBoiExplosionLight",
            LightColor = new Color(1f, 0.3f, 0.16f),
            LightEnergy = 2.8f,
            OmniRange = 5.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 3) ticks = 3;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        if (TicksProcessed == 1)
            ApplyDamage();
        if (TicksProcessed >= LifetimeTicks)
        {
            Finished = true;
            HideVisual();
            QueueFree();
        }
    }

    private void ApplyDamage()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        bool playSound = SoundRollOverrideForTest ||
            GD.Randf() < 0.5f;
        if (playSound)
        {
            if (SoundManager.PlaySoundIdStyle(SoundName, GlobalPosition))
                SoundCount++;
        }
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent != null)
            VanillaDustBurst.Spawn(parent, GlobalPosition, 31, 18, 3.4f, 1.15f, 0.45f,
                1.5f, "deadcells_mushroom_dust", noGravity: true);
        float radius = HitRadiusWorld + 0.45f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (targetCenter.DistanceTo(GlobalPosition) > radius) continue;
            Vector3 kb = targetCenter - GlobalPosition;
            kb.Y = 0f;
            if (kb.LengthSquared() < 1e-5f) kb = Vector3.Forward;
            kb = kb.Normalized();
            float totalKb = Knockback + OwnerPlayer.MinionKnockbackBonus;
            hostile.ReceiveDamage(Damage, kb, totalKb, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    public override void _Process(double delta)
    {
        if (Finished) return;
        _visualAge += (float)delta;
        UpdateVisual();
    }

    public void SetVisualAgeForTest(float seconds)
    {
        _visualAge = Mathf.Max(0f, seconds);
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        float t = Mathf.Clamp(_visualAge / 0.28f, 0f, 1f);
        if (_sphere != null && GodotObject.IsInstanceValid(_sphere))
        {
            float radius = 0.25f + t * 1.15f;
            _sphere.Scale = Vector3.One * radius;
            _sphere.Visible = true;
        }
        if (_material != null)
        {
            Color c = _material.AlbedoColor;
            c.A = 0.45f * (1f - t);
            _material.AlbedoColor = c;
            _material.EmissionEnergyMultiplier = 2.4f * (1f - t * 0.7f);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 2.8f * (1f - t);
    }

    private void HideVisual()
    {
        if (_sphere != null && GodotObject.IsInstanceValid(_sphere)) _sphere.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
    }
}
