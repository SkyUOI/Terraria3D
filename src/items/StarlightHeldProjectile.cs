using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Starlight (Item 4923) held Projectile 927, aiStyle 75:
/// - Item 4923: useStyle 13, noUseGraphic, channel, noMelee, melee, damage 80,
///   crit 10, knockBack 4, autoReuse false, shoot 927, shootSpeed 15,
///   useAnimation 18, useTime 6. Player.ItemCheck_Shoot type 4923 spawns 927 with
///   ai[1] = GetAdjustedItemScale(item) * Utils.Remap(meleeSpeed, 1, 1/3, 1, 2)
///   where internal meleeSpeed is capped 1/attackSpeed, so scale grows to 2x at
///   3x melee attack speed.
/// - Projectile 927: width/height 40, aiStyle 75, tileCollide false, melee,
///   penetrate -1, ownerHitCheck. AI_075 keeps Center on the player, sets
///   scale = ai[1], cycles ai[0] 1..7/0 with itemAnimation 9 - ai[0], velocity =
///   aim * item.shootSpeed (15 px/tick, prefix shootSpeed only; NOT melee speed),
///   plays SoundID.Item1 every 6 ticks, and kills immediately when the channel
///   stops (player.channel false / deselected / CCed). Colliding sweeps a 40*scale
///   px-wide rect from 0 to 5*width*scale px (200*scale) along velocity; hit sets
///   targetNPC.immune[owner] = 4 ticks. Vanilla rendering draws the Item_4923 blade
///   icon plus Projectile_927 sparkles (DrawProj_PiercingStarlight).
/// 3D mapping: player center -> capsule segment of 200*scale px with radius
/// 20*scale px; 4-tick per-target cooldown; authentic Item_4923 icon rendered
/// camera-facing aligned along projected aim plus Projectile_927 sparkles; no
/// tile cutting / 2D spriteDirection flips.
/// </summary>
public partial class StarlightHeldProjectile : Node3D
{
    public const int VanillaProjectileId = 927;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 40;
    public const int HeightPx = 40;
    public const int HitSweepFactor = 5;
    public const int PerTargetImmunityTicks = 4;
    public const int SoundIntervalTicks = 6;
    public const int AnimationCycleTicks = 8;
    public const int ItemAnimationMaxTicks = 9;
    public const float DefaultShootSpeedPxPerTick = 15f;
    public const string SoundName = "Item_1";
    public const float TargetHitRadiusWorld = 0.55f;
    public const float BaseItemIconSizePx = 46f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "PiercingStarlight";
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 4f;
    public int ArmorPenetration { get; set; }
    public float Ai1Scale { get; set; } = 1f;
    public float ShootSpeedPxPerTick { get; set; } = DefaultShootSpeedPxPerTick;
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int Ai0 { get; private set; }
    public int CurrentItemAnimation => ItemAnimationMaxTicks - Ai0;
    public int SoundCount { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool ChannelActive { get; private set; }
    public bool Finished { get; private set; }
    public Vector3 CurrentAim { get; private set; } = Vector3.Forward;
    public Vector3 HitSegmentStart => OwnerCenter();
    public Vector3 HitSegmentEnd => OwnerCenter() + CurrentAim *
        (WidthPx * HitSweepFactor * Ai1Scale * PxWorld);
    public float HitRadiusWorld => WidthPx * 0.5f * Ai1Scale * PxWorld;

    private int _soundDelay;
    private double _tickAccumulator;
    private readonly Dictionary<ulong, int> _cooldowns = new();
    private MeshInstance3D? _bladeQuad;
    private readonly List<MeshInstance3D> _sparkQuads = new();

    public override void _Ready()
    {
        AddToGroup("starlight_held");
        BuildVisual();
        ChannelActive = ResolveChannelActive();
        UpdateAimAndVisuals();
    }

    private void BuildVisual()
    {
        _bladeQuad = new MeshInstance3D
        {
            Name = "StarlightBladeQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(BaseItemIconSizePx * PxWorld, BaseItemIconSizePx * PxWorld),
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var bladeSheet = Hd2dSprite.GetOrBuildSheet("Item_4923", 1);
        if (bladeSheet.Length > 0)
        {
            _bladeQuad.MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = bladeSheet[0].Albedo,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.4f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                EmissionEnabled = true,
                Emission = new Color(0.35f, 0.78f, 1f),
                EmissionEnergyMultiplier = 1.8f,
            };
        }
        AddChild(_bladeQuad);

        var sparkSheet = Hd2dSprite.GetOrBuildSheet("Projectile_927", 1);
        for (int i = 0; i < 3; i++)
        {
            var spark = new MeshInstance3D
            {
                Name = $"StarlightSpark_{i}",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(72f * PxWorld * 0.55f, 72f * PxWorld * 0.55f),
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            if (sparkSheet.Length > 0)
            {
                spark.MaterialOverride = new StandardMaterial3D
                {
                    AlbedoTexture = sparkSheet[0].Albedo,
                    AlbedoColor = new Color(1f, 1f, 1f, i == 0 ? 0.85f : 0.5f),
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    EmissionEnabled = true,
                    Emission = new Color(0.75f, 0.92f, 1f),
                    EmissionEnergyMultiplier = 2f,
                };
            }
            AddChild(spark);
            _sparkQuads.Add(spark);
        }
        AddChild(new OmniLight3D
        {
            Name = "StarlightLight",
            LightColor = new Color(0.45f, 0.78f, 1f),
            LightEnergy = 1.2f,
            OmniRange = 3.6f,
            ShadowEnabled = false,
        });
    }

    private bool ResolveChannelActive()
    {
        return OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer) &&
            !OwnerPlayer.IsDead && OwnerPlayer.UseInputHeld &&
            OwnerPlayer.Inventory.SelectedItem?.ItemId == SourceItemId &&
            !OwnerPlayer.HasBuff("Stoned");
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
        UpdateAimAndVisuals();
    }

    public void RefreshAim()
    {
        ChannelActive = ResolveChannelActive();
        UpdateAimAndVisuals();
    }

    public void ForceFinish()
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
        ChannelActive = ResolveChannelActive();
        if (!ChannelActive)
        {
            Finish();
            return;
        }
        TicksProcessed++;
        Ai0++;
        if (Ai0 >= AnimationCycleTicks)
            Ai0 = 0;

        Vector3 aim = OwnerPlayer.AimDirection;
        if (aim.LengthSquared() < 1e-5f) aim = Vector3.Forward;
        CurrentAim = aim.Normalized();

        _soundDelay--;
        if (_soundDelay <= 0)
        {
            SoundManager.PlayLegacyNamedCue(SoundName, OwnerCenter());
            SoundCount++;
            _soundDelay = SoundIntervalTicks;
        }

        DecrementCooldowns();
        TryHitHostiles();
        UpdateAimAndVisuals();
    }

    private void DecrementCooldowns()
    {
        if (_cooldowns.Count == 0) return;
        var keys = new List<ulong>(_cooldowns.Keys);
        foreach (ulong key in keys)
        {
            int next = _cooldowns[key] - 1;
            if (next <= 0) _cooldowns.Remove(key);
            else _cooldowns[key] = next;
        }
    }

    private void TryHitHostiles()
    {
        if (OwnerPlayer == null) return;
        Vector3 lineStart = OwnerCenter();
        Vector3 lineEnd = HitSegmentEnd;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float radius = HitRadiusWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_cooldowns.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > radius + TargetHitRadiusWorld)
                continue;
            if (!OwnerPlayer.HasLineOfSightForStarlight(lineStart, targetCenter))
                continue;
            _cooldowns[id] = PerTargetImmunityTicks;
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = new(targetCenter.X - lineStart.X, 0f, targetCenter.Z - lineStart.Z);
            if (kb.LengthSquared() < 1e-4f)
            {
                kb = new Vector3(CurrentAim.X, 0f, CurrentAim.Z);
                if (kb.LengthSquared() < 1e-4f) kb = Vector3.Forward;
            }
            kb = kb.Normalized();
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
        }
    }

    private void UpdateAimAndVisuals()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return;
        Vector3 center = OwnerCenter();
        GlobalPosition = center;
        Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
        Vector3 zAxis = cam != null ? (cam.GlobalPosition - center) : Vector3.Back;
        if (zAxis.LengthSquared() < 1e-5f) zAxis = Vector3.Back;
        zAxis = zAxis.Normalized();
        Vector3 tip = CurrentAim - zAxis * CurrentAim.Dot(zAxis);
        if (tip.LengthSquared() < 0.04f)
        {
            Vector3 camRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
            Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
            tip = (camRight * 0.82f + camUp * 0.57f).Normalized();
        }
        else
        {
            tip = tip.Normalized();
        }
        Vector3 side = zAxis.Cross(tip);
        Vector3 xAxis = (tip + side) / Mathf.Sqrt(2f);
        Vector3 yAxis = (tip - side) / Mathf.Sqrt(2f);
        var basis = new Basis(xAxis, yAxis, zAxis);
        if (_bladeQuad != null && GodotObject.IsInstanceValid(_bladeQuad))
            _bladeQuad.GlobalTransform = new Transform3D(basis, center);

        float lengthWorld = WidthPx * HitSweepFactor * Ai1Scale * PxWorld;
        for (int i = 0; i < _sparkQuads.Count; i++)
        {
            float t = _sparkQuads.Count <= 1 ? 0.5f : (float)i / (_sparkQuads.Count - 1);
            Vector3 offset = CurrentAim * (lengthWorld * (0.25f + 0.65f * t));
            Vector3 perp = CurrentAim.Cross(Vector3.Up);
            if (perp.LengthSquared() < 1e-4f) perp = CurrentAim.Cross(Vector3.Right);
            if (perp.LengthSquared() < 1e-4f) perp = Vector3.Right;
            perp = perp.Normalized();
            float lateral = (i - 1) * 0.22f * Ai1Scale;
            _sparkQuads[i].GlobalPosition = center + offset + perp * lateral;
        }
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
        if (_bladeQuad != null && GodotObject.IsInstanceValid(_bladeQuad))
            _bladeQuad.Visible = false;
        foreach (var spark in _sparkQuads)
        {
            if (spark != null && GodotObject.IsInstanceValid(spark))
                spark.Visible = false;
        }
    }
}
