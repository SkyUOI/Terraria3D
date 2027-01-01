using System;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Vampire Knives Projectile 304:
/// - SetDefaults: width/height 30, aiStyle 2, friendly, penetrate 1, melee, light 0.2,
///   ignoreWater, alpha 255; extraUpdates 0. Each update spins the sprite by
///   (|vx| + |vy|) * 0.03; on the first update localAI0 becomes 1 and alpha becomes 0.
/// - After ai[0] reaches 30 updates, each update adds alpha += 10, multiplies damage by
///   0.9 (int truncation) and knockback by 0.9; when alpha >= 255 it despawns.
/// - Penetrate 1 gives maxPenetrate==1 and no local/static immunity, so it bypasses the
///   target's generic player immunity (vanilla Damage_PVE flag3) and is removed on hit.
/// - Every actual hit triggers vampireHeal(dealtDamage): 7.5% life-steal pool and a
///   Projectile 305 heal orb flying back to the owner (see Player.BiomeChestWeapons).
/// 3D mapping: 2D velocity maps to a 3D px/tick vector (Y up), and the sprite is a
/// fixed-Y HD2D billboard; 2D spin rotation is tracked in RotationRadians but not
/// applied to the billboard material.
/// </summary>
public partial class VampireKnifeProjectile : Node3D
{
    public const int VanillaProjectileId = 304;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 30;
    public const int HeightPx = 30;
    public const int TurnAlphaStartAi0 = 30;
    public const float TurnAlphaPerUpdate = 10f;
    public const float TurnDamageDecayPerUpdate = 0.9f;
    public const float TurnKnockbackDecayPerUpdate = 0.9f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "VampireKnives";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; } = Vector3.Forward * 15f;

    public int TicksProcessed { get; private set; }
    public int LocalAi0 { get; private set; }
    public float Ai0 { get; private set; }
    public float Alpha { get; private set; } = 255f;
    public float RotationRadians { get; private set; }
    public bool Finished { get; private set; }
    public bool Despawned { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int LastDealtDamage { get; private set; }
    public float CollisionRadius => WidthPx * 0.5f * PxWorld + 0.35f;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("vampire_knife_projectile");
        if (VelocityPxPerUpdate.LengthSquared() < 0.0001f)
            VelocityPxPerUpdate = Vector3.Forward * 15f;
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        Texture2D? texture = LocalAssets.Image("Projectile_304");
        if (texture != null)
        {
            _material = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = new Color(1f, 1f, 1f, 1f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            };
            _quad = new MeshInstance3D
            {
                Name = "VampireKnifeQuad",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(14f * PxWorld, 30f * PxWorld),
                },
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_quad);
        }
        _light = new OmniLight3D
        {
            Name = "VampireKnifeLight",
            LightColor = new Color(0.85f, 0.2f, 0.22f),
            LightEnergy = 0.7f,
            OmniRange = 2.4f,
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
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisual();
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }

        if (LocalAi0 == 0)
        {
            LocalAi0 = 1;
            Alpha = 0f;
        }

        float vx = VelocityPxPerUpdate.X;
        float vy2D = -VelocityPxPerUpdate.Y;
        RotationRadians += (Mathf.Abs(vx) + Mathf.Abs(vy2D)) * 0.03f;

        Ai0++;
        if (Ai0 >= TurnAlphaStartAi0)
        {
            Alpha += TurnAlphaPerUpdate;
            Damage = (int)(Damage * TurnDamageDecayPerUpdate);
            Knockback *= TurnKnockbackDecayPerUpdate;
            if (Alpha >= 255f)
            {
                Despawned = true;
                Finish();
                return;
            }
        }
        if (Ai0 < TurnAlphaStartAi0)
            RotationRadians = Mathf.Atan2(vy2D, vx) + 1.57f;

        TicksProcessed++;
        if (VelocityPxPerUpdate.LengthSquared() > 0.000001f)
        {
            Vector3 step = VelocityPxPerUpdate * PxWorld;
            float dist = step.Length();
            Vector3 dir = step / dist;
            if (RaycastsTerrain(GlobalPosition, dir, dist + CollisionRadius + 0.05f))
            {
                Finish();
                return;
            }
            GlobalPosition += step;
        }

        if (TryHitHostile())
        {
            Finish();
            return;
        }
        UpdateVisual();
    }

    private bool RaycastsTerrain(Vector3 start, Vector3 dir, float distance)
    {
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return tool.Raycast(start, dir, distance) != null;
    }

    private bool TryHitHostile()
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (targetCenter.DistanceTo(GlobalPosition) > CollisionRadius) continue;

            int damage = Damage;
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(hostile, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 dir = VelocityPxPerUpdate.LengthSquared() > 0.0001f
                ? new Vector3(VelocityPxPerUpdate.X, VelocityPxPerUpdate.Y, VelocityPxPerUpdate.Z).Normalized()
                : Vector3.Up;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                dir = (targetCenter - GlobalPosition).Normalized();
            hostile.ReceiveDamage(damage, dir, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);

            int dealt = hostile.Health?.LastDamageTaken ?? 0;
            int maxLife = hostile.Health?.MaxHealth ?? 0;
            LastDealtDamage = dealt;
            LastHitTypeId = hostile.TypeId;
            HitsRegistered++;
            // Vanilla Damage_PVE_Inner flag10 requires dealt damage > 0, lifeMax > 5,
            // friendly and !hostile; 304 then calls vampireHeal unless Moon Bite is active.
            if (dealt > 0 && maxLife > 5 && OwnerPlayer != null &&
                GodotObject.IsInstanceValid(OwnerPlayer))
                OwnerPlayer.OnVampireKnifeHit(dealt, targetCenter);
            return true;
        }
        return false;
    }

    private void UpdateVisual()
    {
        float opacity = 1f - Mathf.Clamp(Alpha / 255f, 0f, 1f);
        if (_material != null)
        {
            _material.AlbedoColor = new Color(1f, 1f, 1f, opacity);
        }
        if (_light != null)
            _light.LightEnergy = 0.7f * opacity;
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
