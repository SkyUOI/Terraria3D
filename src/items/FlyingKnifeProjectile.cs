using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Flying Knife (Item 3030) Projectile 491, aiStyle 9
/// (AI_009_MagicMissiles_Old):
/// - SetDefaults: width/height 26, aiStyle 9, friendly, melee, penetrate -1.
/// - While channeled (player.channel && held item shoot == 491) the owner steers
///   velocity toward the cursor: max speed 20 px/update, distance > 20 px uses
///   velocity = (velocity * 4 + desired * 20) / 5; inside 100 px velocity grows
///   by x1.1 up to 20 and ai0 oscillates -10..0; otherwise velocity = desired.
/// - When the channel ends ai0 becomes 1; once localAI0 > 15 the projectile sets
///   tileCollide=false and returns with velocity = (velocity * 5 + desired * 25) / 6;
///   it dies within 20 px of the player center or beyond 2000 px. Outbound terrain
///   hits reflect the changed axis and set ai0 = -10.
/// - Rotation spins +0.3/update while controlled/returning and aligns to velocity
///   when idle; every other update emits vanilla DustID 15/57/58. Hits use the
///   default projectile owner immunity of 10 ticks per target.
/// 3D mapping: cursor target is OwnerPlayer.AimOrigin + AimDirection * 12 world
/// units; 2D X/Y steering maps to the 3D aim vector; the authentic 26x34
/// Projectile_491.png is rendered as a camera-facing spinning quad.
/// </summary>
public partial class FlyingKnifeProjectile : Node3D
{
    public const int VanillaProjectileId = 491;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 26;
    public const int HeightPx = 26;
    public const float MaxSpeedPxPerUpdate = 20f;
    public const float ReturnSpeedPxPerUpdate = 25f;
    public const float InitialShootSpeedPxPerUpdate = 17f;
    public const float KillDistancePx = 2000f;
    public const float KillDistanceWorld = KillDistancePx * PxWorld;
    public const float ReturnKillDistancePx = 20f;
    public const float ReturnKillDistanceWorld = ReturnKillDistancePx * PxWorld;
    public const float NearTargetPx = 20f;
    public const float AccelerationDistancePx = 100f;
    public const float CursorTargetRangeWorld = 12f;
    public const int ReturnEnabledAfterTicks = 15;
    public const int PerTargetImmunityTicks = 10;
    public const float TargetHitRadiusWorld = 0.55f;
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld;
    public const float SpinRadiansPerTick = 0.3f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "FlyingKnife";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 4.5f;
    public int ArmorPenetration { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int Ai0 { get; private set; }
    public int LocalAi0 { get; private set; }
    public int TicksProcessed { get; private set; }
    public int HitsRegistered { get; private set; }
    public int DustPuffsSpawned { get; private set; }
    public int Bounces { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool ChannelActive { get; private set; }
    public bool Returning => Ai0 > 0;
    public float SpinRadians { get; private set; }
    public bool Finished { get; private set; }
    public float HitRadius => HitRadiusWorld;
    public int ActiveTargetImmunitiesForTest => _immunities.Count;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private readonly Dictionary<ulong, int> _immunities = new();

    public override void _Ready()
    {
        AddToGroup("flying_knife_projectile");
        BuildVisual();
        ChannelActive = ResolveChannelActive();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_491", 1);
        _material = new StandardMaterial3D
        {
            AlbedoTexture = frames.Length > 0 ? frames[0].Albedo : null,
            AlbedoColor = new Color(1f, 1f, 1f, 1f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.35f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.5f, 0.85f, 1f),
            EmissionEnergyMultiplier = 1.7f,
        };
        _quad = new MeshInstance3D
        {
            Name = "FlyingKnifeQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(WidthPx * PxWorld, 34f * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "FlyingKnifeLight",
            LightColor = new Color(0.55f, 0.85f, 1f),
            LightEnergy = 1.0f,
            OmniRange = 3.0f,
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

    public void RefreshAim()
    {
        ChannelActive = ResolveChannelActive();
        UpdateVisual();
    }

    public void ForceFinishForTest()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
    }

    private bool ResolveChannelActive()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            OwnerPlayer.IsDead || !OwnerPlayer.UseInputHeld)
            return false;
        return OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId &&
            !OwnerPlayer.HasBuff("Stoned");
    }

    private Vector3 OwnerCenter()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return GlobalPosition;
        return OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
    }

    private Vector3 CursorTarget()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return GlobalPosition + Vector3.Forward * 12f;
        Vector3 aim = OwnerPlayer.AimDirection;
        if (aim.LengthSquared() < 1e-5f) aim = Vector3.Forward;
        Vector3 origin = OwnerPlayer.AimOrigin;
        return origin + aim.Normalized() * CursorTargetRangeWorld;
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            OwnerPlayer.IsDead)
        {
            Finish();
            return;
        }
        DecrementImmunities();
        ChannelActive = ResolveChannelActive();
        TicksProcessed++;
        LocalAi0++;

        if (ChannelActive && Ai0 <= 0)
        {
            // AI_009_MagicMissiles_Old type 491 steering block.
            Vector3 toTarget = CursorTarget() - GlobalPosition;
            float distancePx = toTarget.Length() / PxWorld;
            if (Ai0 < 0) Ai0++;
            if (distancePx < AccelerationDistancePx)
            {
                if (VelocityPxPerUpdate.Length() < MaxSpeedPxPerUpdate)
                {
                    VelocityPxPerUpdate *= 1.1f;
                    if (VelocityPxPerUpdate.Length() > MaxSpeedPxPerUpdate)
                        VelocityPxPerUpdate = VelocityPxPerUpdate.Normalized() * MaxSpeedPxPerUpdate;
                }
                if (Ai0 == 0) Ai0 = -10;
            }
            else if (distancePx > NearTargetPx)
            {
                Vector3 desired = toTarget.LengthSquared() > 1e-6f
                    ? toTarget.Normalized() * MaxSpeedPxPerUpdate
                    : Vector3.Zero;
                VelocityPxPerUpdate = (VelocityPxPerUpdate * 4f + desired) / 5f;
            }
            else
            {
                VelocityPxPerUpdate = toTarget.LengthSquared() > 1e-6f
                    ? toTarget.Normalized() * MaxSpeedPxPerUpdate
                    : Vector3.Zero;
            }
        }
        else if (!ChannelActive && Ai0 <= 0)
        {
            // Releasing the channel switches to the return phase (ai[0] = 1).
            Ai0 = 1;
        }

        if (Ai0 > 0 && LocalAi0 > ReturnEnabledAfterTicks)
        {
            Vector3 toOwner = OwnerCenter() - GlobalPosition;
            float distance = toOwner.Length();
            if (distance < ReturnKillDistanceWorld)
            {
                Finish();
                return;
            }
            Vector3 desired = distance > 1e-5f
                ? toOwner / distance * ReturnSpeedPxPerUpdate
                : Vector3.Zero;
            VelocityPxPerUpdate = (VelocityPxPerUpdate * 5f + desired) / 6f;
        }

        if (GlobalPosition.DistanceTo(OwnerCenter()) > KillDistanceWorld)
        {
            Finish();
            return;
        }

        // Rotation spin/aim state.
        if (Ai0 < 0 || VelocityPxPerUpdate.LengthSquared() < 1e-6f)
            SpinRadians += SpinRadiansPerTick;
        else if (Ai0 > 0)
            SpinRadians += SpinRadiansPerTick;
        else
            SpinRadians = Mathf.Atan2(VelocityPxPerUpdate.Y, VelocityPxPerUpdate.X) +
                Mathf.Pi * 0.5f;

        Vector3 previous = GlobalPosition;
        Vector3 stepWorld = VelocityPxPerUpdate * PxWorld;
        Vector3 next = previous + stepWorld;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer.MainScene;

        if (Ai0 <= 0 && main?.Terrain != null && stepWorld.LengthSquared() > 1e-9f)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = stepWorld.Length();
                Vector3 dir = stepWorld / dist;
                var hit = tool.Raycast(GlobalPosition, dir, dist + HitRadiusWorld);
                if (hit != null)
                {
                    if (Ai0 <= 0) Ai0 = -10;
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                        ? hit.Normal.Normalized()
                        : -dir;
                    float dot = VelocityPxPerUpdate.Dot(normal);
                    if (dot < 0f)
                        VelocityPxPerUpdate -= 2f * dot * normal;
                    GlobalPosition = GlobalPosition + dir *
                        Mathf.Max(0f, hit.Distance - 0.04f) + normal * 0.02f;
                    Bounces++;
                    UpdateVisual();
                    return;
                }
            }
        }

        GlobalPosition = next;
        TryHitHostiles(previous, next);
        if (TicksProcessed % 2 == 0)
            EmitDust();
        UpdateVisual();
    }

    private void DecrementImmunities()
    {
        if (_immunities.Count == 0) return;
        var keys = new List<ulong>(_immunities.Keys);
        foreach (ulong key in keys)
        {
            int next = _immunities[key] - 1;
            if (next <= 0) _immunities.Remove(key);
            else _immunities[key] = next;
        }
    }

    private void TryHitHostiles(Vector3 lineStart, Vector3 lineEnd)
    {
        if (OwnerPlayer == null) return;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            if (hostile.Health != null && hostile.Health.IsInvincible) continue;
            ulong id = hostile.GetInstanceId();
            if (_immunities.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > HitRadiusWorld + TargetHitRadiusWorld)
                continue;
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = VelocityPxPerUpdate.LengthSquared() > 1e-5f
                ? VelocityPxPerUpdate.Normalized()
                : Vector3.Forward;
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            _immunities[id] = PerTargetImmunityTicks;
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void EmitDust()
    {
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        int dustId = TicksProcessed % 6 == 0 ? 15 : (TicksProcessed % 4 == 0 ? 57 : 58);
        VanillaDustBurst.Spawn(main, GlobalPosition, dustId, 1,
            0.4f, 0.25f, 0.55f, 0.7f, "flying_knife_dust", noGravity: true);
        DustPuffsSpawned++;
    }

    private void UpdateVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 forward = cam != null ? -cam.GlobalBasis.Z.Normalized() : Vector3.Forward;
        Basis cameraBasis = new(right, up, -forward);
        Basis rotated = cameraBasis.Rotated(cameraBasis.Z.Normalized(), -SpinRadians);
        _quad.GlobalTransform = new Transform3D(rotated, GlobalPosition);
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.GlobalPosition = GlobalPosition;
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
    }

    private void HideVisual()
    {
        if (_quad != null && GodotObject.IsInstanceValid(_quad))
            _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.Visible = false;
    }
}
