using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Harpoon (Item 160) Projectile 23, aiStyle 13:
/// - Item 160: autoReuse, noMelee, useStyle 5, useAnimation/useTime 30, damage 25,
///   knockBack 6, scale 1.1, shoot 23, shootSpeed 15, ranged, UseSound Item10.
/// - Projectile 23: width/height 4, aiStyle 13, friendly, penetrate 3, alpha 255,
///   ranged, usesLocalNPCImmunity with 12-tick localNPCHitCooldown.
/// - AI_013 type 23: dies when owner dead or distance > 2000 px; while ai0 == 0
///   (outbound) returns once ai1 > 10 and the use button is released, or once the
///   owner distance exceeds 1000 px. ai1 increments and alpha fades to 0 after 6
///   updates; from ai1 >= 17 velocity.Y += 0.6 px/update (downward) and
///   velocity.X *= 0.995. On terrain hit velocity is zeroed and ai0 = 1. Return
///   phase disables tile collision and moves toward the owner at 20 px/update,
///   dying within 50 px.
/// - StatusNPC: every hit applies Bleeding (buff 30) for 60 * Next(8,13) ticks
///   (8-12 seconds). When penetrate reaches 0 it is set to -1 and ai0 switches
///   to 1 (return), but the returning spear keeps damaging with local immunity.
/// 3D mapping: 2D X maps to the horizontal plane and 2D Y to world vertical; the
/// 4 px hitbox maps to a line sweep with a 0.35 world target radius; the authentic
/// 14x42 Projectile_23.png is aligned along the projected velocity in the camera
/// plane once vanilla's alpha fade makes it visible.
/// </summary>
public partial class HarpoonProjectile : Node3D
{
    public const int VanillaProjectileId = 23;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 4;
    public const int HeightPx = 4;
    public const int InitialPierce = 3;
    public const float OutboundSpeedPxPerTick = 15f;
    public const float ReturnSpeedPxPerTick = 20f;
    public const float GravityPxPerUpdate = 0.6f;
    public const float HorizontalDragPerUpdate = 0.995f;
    public const int GravityStartUpdate = 17;
    public const int ReleaseReturnAfterUpdates = 10;
    public const int LocalImmunityTicks = 12;
    public const float MaxRangePx = 1000f;
    public const float MaxRangeWorld = MaxRangePx * PxWorld;
    public const float KillDistancePx = 2000f;
    public const float KillDistanceWorld = KillDistancePx * PxWorld;
    public const float ReturnKillDistancePx = 50f;
    public const float ReturnKillDistanceWorld = ReturnKillDistancePx * PxWorld;
    public const float HitRadiusWorld = 0.35f;
    public const float TargetHitRadiusWorld = 0.55f;
    public const string BleedDebuffId = "Bleeding";
    public const int BleedMinSeconds = 8;
    public const int BleedMaxSeconds = 12;
    public const int FadeInUpdates = 5;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "Harpoon";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 6f;
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public float BleedDurationSecondsOverrideForTest { get; set; } = -1f;
    public int PierceRemaining { get; private set; } = InitialPierce;
    public int Ai0 { get; private set; }
    public int Ai1 { get; private set; }
    public int TicksProcessed { get; private set; }
    public int HitsRegistered { get; private set; }
    public int Bounces { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string LastAppliedBuffId { get; private set; } = string.Empty;
    public bool Returning => Ai0 > 0;
    public bool Finished { get; private set; }
    public int ActiveTargetImmunitiesForTest => _immunity.Count;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private readonly Dictionary<ulong, int> _immunity = new();

    public override void _Ready()
    {
        AddToGroup("harpoon_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_23", 1);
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
            Emission = new Color(0.6f, 0.8f, 1f),
            EmissionEnergyMultiplier = 1.4f,
        };
        _quad = new MeshInstance3D
        {
            Name = "HarpoonQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(14f * PxWorld, 42f * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "HarpoonLight",
            LightColor = new Color(0.65f, 0.82f, 1f),
            LightEnergy = 0.7f,
            OmniRange = 2.4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        UpdateVisual();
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
    }

    public void ForceFinishForTest()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
    }

    private Vector3 OwnerCenter()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return GlobalPosition;
        return OwnerPlayer.GlobalPosition + Vector3.Up * 0.95f;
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
        TicksProcessed++;
        DecrementImmunity();

        if (GlobalPosition.DistanceTo(OwnerCenter()) > KillDistanceWorld)
        {
            Finish();
            return;
        }

        if (Ai0 == 0)
        {
            if (Ai1 > ReleaseReturnAfterUpdates && !OwnerPlayer.UseInputHeld)
                BeginReturn();
            if (GlobalPosition.DistanceTo(OwnerCenter()) > MaxRangeWorld)
                BeginReturn();

            Ai1++;
            if (Ai1 > FadeInUpdates)
                UpdateVisual();

            if (Ai1 >= GravityStartUpdate)
            {
                Ai1 = GravityStartUpdate;
                VelocityPxPerUpdate = new Vector3(
                    VelocityPxPerUpdate.X * HorizontalDragPerUpdate,
                    VelocityPxPerUpdate.Y - GravityPxPerUpdate,
                    VelocityPxPerUpdate.Z * HorizontalDragPerUpdate);
            }
        }

        if (Ai0 == 1)
        {
            Vector3 toOwner = OwnerCenter() - GlobalPosition;
            float distance = toOwner.Length();
            if (distance < ReturnKillDistanceWorld)
            {
                Finish();
                return;
            }
            if (distance > 1e-5f)
                VelocityPxPerUpdate = toOwner / distance * ReturnSpeedPxPerTick;
        }

        Vector3 previous = GlobalPosition;
        Vector3 stepWorld = VelocityPxPerUpdate * PxWorld;
        Vector3 next = previous + stepWorld;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer.MainScene;

        if (Ai0 == 0 && main?.Terrain != null && stepWorld.LengthSquared() > 1e-9f)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = stepWorld.Length();
                Vector3 dir = stepWorld / dist;
                var hit = tool.Raycast(GlobalPosition, dir, dist + HitRadiusWorld);
                if (hit != null)
                {
                    GlobalPosition = previous + dir *
                        Mathf.Max(0f, hit.Distance - 0.04f);
                    Bounces++;
                    VelocityPxPerUpdate = Vector3.Zero;
                    BeginReturn();
                    UpdateVisual();
                    return;
                }
            }
        }

        GlobalPosition = next;
        TryHitHostiles(previous, next);
        UpdateVisual();
    }

    private void BeginReturn()
    {
        if (Ai0 == 1) return;
        if (Ai0 == 0)
            VelocityPxPerUpdate = Vector3.Zero;
        Ai0 = 1;
    }

    private void DecrementImmunity()
    {
        if (_immunity.Count == 0) return;
        var keys = new List<ulong>(_immunity.Keys);
        foreach (ulong key in keys)
        {
            int next = _immunity[key] - 1;
            if (next <= 0) _immunity.Remove(key);
            else _immunity[key] = next;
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
            ulong id = hostile.GetInstanceId();
            if (_immunity.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > HitRadiusWorld + TargetHitRadiusWorld)
                continue;
            _immunity[id] = LocalImmunityTicks;
            Vector3 kb = VelocityPxPerUpdate.LengthSquared() > 1e-5f
                ? VelocityPxPerUpdate.Normalized()
                : Vector3.Forward;
            hostile.ReceiveDamage(Damage, kb, Knockback, DamageType.Ranged,
                playerAttack: true, respectInvincibility: false,
                crit: DamageCalculator.RollHitCrit(false, CritChance),
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            if (hostile is Entity victim)
            {
                float seconds = BleedDurationSecondsOverrideForTest >= 0f
                    ? BleedDurationSecondsOverrideForTest
                    : GD.RandRange(BleedMinSeconds, BleedMaxSeconds);
                victim.ApplyEntityDebuff(BleedDebuffId, seconds);
                LastAppliedBuffId = BleedDebuffId;
            }
            if (PierceRemaining > 0)
            {
                PierceRemaining--;
                if (PierceRemaining == 0)
                    BeginReturn();
            }
        }
    }

    private void UpdateVisual()
    {
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.GlobalPosition = GlobalPosition;
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        bool visible = Ai1 > FadeInUpdates && !Finished;
        _quad.Visible = visible;
        if (!visible) return;
        Camera3D? cam = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GetViewport()?.GetCamera3D() : null;
        Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 camBack = cam != null ? cam.GlobalBasis.Z.Normalized() : Vector3.Back;
        Vector3 velocity = VelocityPxPerUpdate.LengthSquared() > 1e-6f
            ? VelocityPxPerUpdate
            : OwnerCenter() - GlobalPosition;
        Vector3 screenDir = camRight * velocity.Dot(camRight) + camUp * velocity.Dot(camUp);
        if (screenDir.LengthSquared() < 1e-6f)
            screenDir = camUp;
        screenDir = screenDir.Normalized();
        Vector3 side = screenDir.Cross(camBack).Normalized();
        Basis basis = new(side, screenDir, camBack);
        _quad.GlobalTransform = new Transform3D(basis, GlobalPosition);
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
