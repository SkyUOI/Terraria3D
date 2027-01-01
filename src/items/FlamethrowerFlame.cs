using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Flamethrower (Item 506) Projectile 85, aiStyle 193:
/// - Item 506: useStyle 5, autoReuse, useAnimation 30, useTime 6, shoot 85,
///   useAmmo Gel, UseSound Item34, damage 35, knockBack 0.3, shootSpeed 7,
///   noMelee, ranged.
/// - Projectile 85 defaults: width/height 6, friendly, alpha 255, penetrate 4,
///   extraUpdates 2 (3 updates per tick), ranged, usesLocalNPCImmunity with
///   localNPCHitCooldown -1 (each target once per flame), armorPenetration 15.
/// - AI_193: localAI[0] increments per update and kills at 72 (24 ticks); after
///   update 60 velocity *= 0.95/update; Damage_CanDealDamage is false once
///   localAI[0] >= 54; hitbox inflates remap(localAI[0], 0..72, 10..40) px around
///   the 6 px base; fire dust 6 (or frost 135 when ai0=1) while localAI[0] < 50
///   and dark smoke 31 after 50; terrain contact damps velocity and holds the
///   flame at the wall.
/// - StatusNPC type 85: buff 324 Frostburn2 when ai[0] == 1 (Elf Melter variant)
///   else buff 323 OnFire3 for 1200 ticks (20 seconds). This 3D Flamethrower uses
///   the ai[0] == 0 path (OnFire3) and maps authentic Projectile_85.png as a
///   velocity-aligned ribbon.
/// </summary>
public partial class FlamethrowerFlame : Node3D
{
    public const int VanillaProjectileId = 85;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 6;
    public const int HeightPx = 6;
    public const int ExtraUpdates = 2;
    public const int UpdatesPerTick = ExtraUpdates + 1;
    public const int MaxUpdates = 72;
    public const int DamageCutoffUpdates = 54;
    public const int SlowStartUpdates = 60;
    public const float SlowMultiplierPerUpdate = 0.95f;
    public const int InitialPierce = 4;
    public const int BaseArmorPenetration = 15;
    public const float BaseHalfWidthPx = 3f;
    public const float MinInflatePx = 10f;
    public const float MaxInflatePx = 40f;
    public const int BuffTicks = 1200;
    public const float BuffSeconds = BuffTicks / 60f;
    public const string FlamethrowerBuffId = "OnFire3";
    public const string ElfMelterBuffId = "Frostburn";
    public const float TargetHitRadiusWorld = 0.55f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "Flamethrower";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 0.3f;
    public int ArmorPenetration { get; set; } = BaseArmorPenetration;
    public bool UseFrostburnVariant { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public Color FlameColor { get; set; } = new(1.0f, 0.55f, 0.18f, 0.94f);
    public int LocalAi0 { get; private set; }
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int PierceRemaining { get; private set; } = InitialPierce;
    public int HitsRegistered { get; private set; }
    public int DustPuffsSpawned { get; private set; }
    public int WallBounces { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string LastAppliedBuffId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }
    public float CurrentRadiusWorld => ComputeRadiusWorld(LocalAi0);
    public bool CanDealDamage => LocalAi0 < DamageCutoffUpdates && PierceRemaining > 0;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private readonly HashSet<ulong> _hitIds = new();

    public static float ComputeRadiusWorld(int localAi0)
    {
        float t = Mathf.Clamp((float)localAi0 / MaxUpdates, 0f, 1f);
        float inflate = Mathf.Lerp(MinInflatePx, MaxInflatePx, t);
        return (BaseHalfWidthPx + inflate) * PxWorld;
    }

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("flamethrower_flame");
        BuildVisual();
    }

    private void BuildVisual()
    {
        var tex = LocalAssets.Image("Projectile_85");
        _material = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            AlbedoColor = FlameColor,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        };
        _quad = new MeshInstance3D
        {
            Name = "FlamethrowerRibbon",
            Mesh = new QuadMesh { Size = new Vector2(1.15f, 6.0f) },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "FlamethrowerLight",
            LightColor = new Color(1.0f, 0.55f, 0.2f),
            LightEnergy = 1.7f,
            OmniRange = 5.0f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        OrientToCamera();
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

    public void ForceFinishForTest()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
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
        for (int update = 0; update < UpdatesPerTick && !Finished; update++)
            StepUpdate();
        UpdateVisual();
    }

    private void StepUpdate()
    {
        UpdatesProcessed++;
        LocalAi0++;
        if (LocalAi0 >= MaxUpdates)
        {
            Finish();
            return;
        }
        if (LocalAi0 >= SlowStartUpdates)
            VelocityPxPerUpdate *= SlowMultiplierPerUpdate;

        Vector3 previous = GlobalPosition;
        Vector3 stepWorld = VelocityPxPerUpdate * PxWorld;
        Vector3 next = previous + stepWorld;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer.MainScene;
        if (main?.Terrain != null && stepWorld.LengthSquared() > 1e-9f)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = stepWorld.Length();
                Vector3 dir = stepWorld / dist;
                var hit = tool.Raycast(GlobalPosition, dir, dist + CurrentRadiusWorld);
                if (hit != null)
                {
                    next = previous + dir * Mathf.Max(0f, hit.Distance - 0.04f);
                    VelocityPxPerUpdate *= SlowMultiplierPerUpdate;
                    WallBounces++;
                }
            }
        }
        GlobalPosition = next;
        if (CanDealDamage)
            TryHitHostiles(previous, GlobalPosition);
        EmitDust();
    }

    private void TryHitHostiles(Vector3 lineStart, Vector3 lineEnd)
    {
        if (OwnerPlayer == null || PierceRemaining <= 0) return;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float radius = CurrentRadiusWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_hitIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > radius + TargetHitRadiusWorld)
                continue;
            _hitIds.Add(id);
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
                string buffId = UseFrostburnVariant ? ElfMelterBuffId : FlamethrowerBuffId;
                victim.ApplyEntityDebuff(buffId, BuffSeconds);
                LastAppliedBuffId = buffId;
            }
            PierceRemaining--;
            if (PierceRemaining <= 0)
                return;
        }
    }

    private void EmitDust()
    {
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        int dustId = UseFrostburnVariant ? 135 : 6;
        if (LocalAi0 < 50)
        {
            if (GD.Randf() < 0.25f)
            {
                VanillaDustBurst.Spawn(main, GlobalPosition, dustId, 1,
                    0.9f, 0.45f, 0.45f, 0.95f, "flamethrower_dust", noGravity: true);
                DustPuffsSpawned++;
            }
        }
        else if (GD.Randf() < 0.18f)
        {
            VanillaDustBurst.Spawn(main, GlobalPosition, 31, 1,
                0.4f, 0.35f, 0.55f, 0.75f, "flamethrower_smoke", noGravity: true);
            DustPuffsSpawned++;
        }
    }

    private void UpdateVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        float t = Mathf.Clamp((float)LocalAi0 / MaxUpdates, 0f, 1f);
        float grow = Mathf.Lerp(0.55f, 1.2f, Mathf.Clamp(t / 0.55f, 0f, 1f));
        _quad.Scale = new Vector3(grow, 1f, grow);
        if (_material != null)
        {
            float alpha = FlameColor.A;
            if (t > 0.82f)
                alpha *= Mathf.Clamp(1f - (t - 0.82f) / 0.18f, 0f, 1f);
            _material.AlbedoColor = new Color(FlameColor.R, FlameColor.G, FlameColor.B, alpha);
        }
        if (_light != null)
        {
            _light.LightEnergy = Mathf.Lerp(1.7f, 0.45f, Mathf.Clamp(t, 0f, 1f));
            _light.GlobalPosition = GlobalPosition;
        }
        OrientToCamera();
    }

    private void OrientToCamera()
    {
        if (_quad == null) return;
        Vector3 dir = VelocityPxPerUpdate.LengthSquared() > 0.001f
            ? VelocityPxPerUpdate.Normalized()
            : Vector3.Forward;
        var cam = GetViewport()?.GetCamera3D();
        Vector3 toCam = cam != null ? (cam.GlobalPosition - GlobalPosition) : Vector3.Back;
        if (toCam.LengthSquared() < 0.001f) toCam = Vector3.Back;
        toCam = toCam.Normalized();
        Vector3 right = dir.Cross(toCam);
        if (right.LengthSquared() < 0.001f)
            right = Vector3.Right;
        right = right.Normalized();
        Vector3 normal = right.Cross(dir).Normalized();
        var basis = new Basis(right, dir, normal);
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
