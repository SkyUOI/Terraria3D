using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Keybrand (Item 671) thrown Projectile 1074, aiStyle 3 with the
/// ProjectileID.Sets.IsAPhaseblade special branch:
/// - Item 671: crit 16, autoReuse, useStyle 1, useAnimation/useTime 20, damage 105,
///   knockBack 6.5, melee, shoot 1074, shootSpeed 15.9, ShootsOnUseRelease=true.
///   The item is thrown by releasing Use while swinging; pressing Use again recalls it.
/// - Projectile 1074 defaults: width/height 46, friendly, penetrate -1, melee,
///   usesLocalNPCImmunity with localNPCHitCooldown 10.
/// - Outbound ai0=0: ai1 increments each update; spin += 0.4*direction with Item7
///   sound every 11 updates (pitch -0.3); after ai1 >= 30 velocity.Y += 1 px/update
///   (downward), velocity.X *= 0.96, cap fall speed 16, rotation settles toward
///   2.335 (direction > 0) or -3.948 (direction < 0), Item7 every 9 updates.
///   Terrain contact sets ai0=2 (embedded) and plays Item182; embedded rotation is
///   2.335, velocity.X=0, damage and knockback are multiplied by 0.6, hitbox width
///   is reduced by 28 px, and it deals local-immunity hits until recalled.
/// - Recall ai0=1: triggered by pressing Use while holding a phaseblade-family
///   weapon (including Keybrand), by timeLeft < 5 (auto recall after 1 minute), or
///   out-of-world; tileCollide=false, extraUpdates = clamp((int)(dist/3000)+1, 1, 20),
///   steering speed 40 px/update with acceleration 3 and independent axis
///   double-step, kills when intersecting the owner's rectangle. No distance kill.
/// - KeyBrandStrike (NPC.cs) scales damage by 1 + clamp((1 - life/lifeMax)/0.9, 0, 1):
///   up to 2x at <=10% health. Projectile damage rolls Main.DamageVar before
///   KeyBrandStrike, then applies the embedded 0.6 multiplier.
/// 3D mapping: 2D Y maps to world Y (downward gravity is -Y); 2D X maps to the
/// horizontal plane; velocity steering applies the vanilla per-axis acceleration to
/// all three axes. Authentic 58x62 Projectile_1074.png is rendered as a camera-facing
/// spinning quad; embedded position is offset toward the surface and dust bursts use
/// vanilla DustID 57/43.
/// </summary>
public partial class KeybrandProjectile : Node3D
{
    public const int VanillaProjectileId = 1074;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 46;
    public const int HeightPx = 46;
    public const int SpriteWidthPx = 58;
    public const int SpriteHeightPx = 62;
    public const float InitialShootSpeedPxPerTick = 15.9f;
    public const int GravityStartUpdates = 30;
    public const float GravityPxPerUpdate = 1f;
    public const float HorizontalDragPerUpdate = 0.96f;
    public const float MaxFallPxPerUpdate = 16f;
    public const float ReturnSpeedPxPerUpdate = 40f;
    public const float ReturnAccelPerUpdate = 3f;
    public const int ReturnExtraUpdatesMax = 20;
    public const int DefaultTimeLeftTicks = 3600;
    public const int AutoRecallThresholdTicks = 5;
    public const int LocalImmunityTicks = 10;
    public const float EmbeddedDamageMultiplier = 0.6f;
    public const float EmbeddedKnockbackMultiplier = 0.6f;
    public const int EmbeddedHitboxInflationPx = -14;
    public const float SpinSpeedRadiansPerUpdate = 0.4f;
    public const float EmbeddedRotationRadians = 2.335f;
    public const float NegativeEmbeddedRotationRadians = -3.948f;
    public const int SoundIntervalBeforeGravity = 11;
    public const int SoundIntervalFallingSpin = 9;
    public const int EmbeddedDustIntervalTicks = 12;
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld;
    // 46 - 2*14 = 18 px wide; 3D mapping uses half that width plus vertical size.
    public const float EmbeddedHitRadiusWorld = 0.38f;
    public const float TargetHitRadiusWorld = 0.55f;
    public const float ReturnKillDistanceWorld = 1.05f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "Keybrand";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 6.5f;
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public float SpinDirection { get; set; } = 1f;
    public float SpinRadians { get; private set; }
    public int Ai0 { get; private set; }
    public int Ai1 { get; private set; }
    public int LocalAi0 { get; private set; }
    public int LocalAi1 { get; private set; }
    public int TicksProcessed { get; private set; }
    public int TicksRemaining { get; private set; } = DefaultTimeLeftTicks;
    public int HitsRegistered { get; private set; }
    public int EmbeddedHits { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int SoundCount { get; private set; }
    public int ExtraUpdatesActive { get; private set; }
    public int SubUpdatesProcessed { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }
    public bool Returning => Ai0 == 1;
    public bool Embedded => Ai0 == 2;
    public bool Outbound => Ai0 == 0;
    public bool ReturnSoundPlayed => LocalAi0 > 0;
    public int ActiveTargetImmunitiesForTest => _immunities.Count;
    public float CurrentHitRadiusWorld => Embedded ? EmbeddedHitRadiusWorld : HitRadiusWorld;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private int _soundDelay;
    private bool _recallSoundPending;
    private bool _embeddedDustTimer;
    private readonly Dictionary<ulong, int> _immunities = new();

    public static readonly HashSet<string> PhasebladeFamilyItemIds = new()
    {
        "BluePhaseblade", "RedPhaseblade", "GreenPhaseblade", "PurplePhaseblade",
        "WhitePhaseblade", "YellowPhaseblade", "OrangePhaseblade", "PinkPhaseblade",
        "RainbowPhaseblade", "BluePhasesaber", "RedPhasesaber", "GreenPhasesaber",
        "PurplePhasesaber", "WhitePhasesaber", "YellowPhasesaber", "OrangePhasesaber",
        "PinkPhasesaber", "RainbowPhasesaber", "Keybrand", "MandibleBlade",
    };

    /// <summary>
    /// Vanilla NPC.KeyBrandStrike: t = life/lifeMax,
    /// lerp = Utils.GetLerpValue(1f, 0.1f, t, clamped: true),
    /// dmg = (int)(dmg * (1f + lerp)). Reach 2x at 10% or less life.
    /// </summary>
    public static int ApplyKeybrandStrike(int damage, int life, int lifeMax)
    {
        if (lifeMax <= 0 || damage <= 0) return damage;
        float t = Mathf.Clamp((float)life / lifeMax, 0f, 1f);
        float lerp = Mathf.Clamp((1f - t) / 0.9f, 0f, 1f);
        return (int)(damage * (1f + lerp));
    }

    public static bool IsPhasebladeFamilyItem(string? itemId) =>
        !string.IsNullOrEmpty(itemId) && PhasebladeFamilyItemIds.Contains(itemId!);

    public override void _Ready()
    {
        AddToGroup("keybrand_projectile");
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_1074", 1);
        _material = new StandardMaterial3D
        {
            AlbedoTexture = frames.Length > 0 ? frames[0].Albedo : null,
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.35f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.78f, 0.32f),
            EmissionEnergyMultiplier = 1.6f,
        };
        _quad = new MeshInstance3D
        {
            Name = "KeybrandQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(SpriteWidthPx * PxWorld, SpriteHeightPx * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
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

    public void RequestRecall()
    {
        if (Finished || Ai0 == 1) return;
        BeginRecall();
    }

    public void SetTicksRemainingForTest(int ticks) =>
        TicksRemaining = Mathf.Max(0, ticks);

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

    private bool IsPhasebladeUseHeld()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return false;
        return OwnerPlayer.UseInputHeld &&
            IsPhasebladeFamilyItem(OwnerPlayer.Inventory.SelectedItem?.ItemId) &&
            !OwnerPlayer.HasBuff("Stoned");
    }

    private void BeginRecall()
    {
        if (Ai0 == 1) return;
        Ai0 = 1;
        _recallSoundPending = true;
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
        DecrementImmunities();
        if (_soundDelay > 0) _soundDelay--;

        TicksRemaining--;
        if (TicksRemaining < AutoRecallThresholdTicks && Ai0 != 1)
        {
            TicksRemaining = AutoRecallThresholdTicks;
            BeginRecall();
        }
        if (Ai0 != 1 && IsPhasebladeUseHeld())
            BeginRecall();

        if (Ai0 == 0)
            StepOutbound();
        else if (Ai0 == 2)
            StepEmbedded();
        else if (Ai0 == 1)
            StepReturn();
        UpdateVisual();
    }

    private void StepOutbound()
    {
        Ai1++;
        NormalizeSpinAngle();
        if (Ai1 >= GravityStartUpdates)
        {
            VelocityPxPerUpdate = new Vector3(
                VelocityPxPerUpdate.X * HorizontalDragPerUpdate,
                VelocityPxPerUpdate.Y - GravityPxPerUpdate,
                VelocityPxPerUpdate.Z * HorizontalDragPerUpdate);
            if (VelocityPxPerUpdate.Y < -MaxFallPxPerUpdate)
                VelocityPxPerUpdate = new Vector3(
                    VelocityPxPerUpdate.X, -MaxFallPxPerUpdate, VelocityPxPerUpdate.Z);

            if (VelocityPxPerUpdate.Y < 0f)
            {
                if (SpinDirection > 0f)
                {
                    if (SpinRadians <= EmbeddedRotationRadians)
                        SpinRadians = (SpinRadians * 4f + EmbeddedRotationRadians) / 5f;
                    else
                        SpinRadians = (SpinRadians * 9f + EmbeddedRotationRadians +
                            Mathf.Tau) / 10f;
                }
                else if (SpinRadians >= NegativeEmbeddedRotationRadians)
                {
                    SpinRadians = (SpinRadians * 4f - 3.948f) / 5f;
                }
                else
                {
                    SpinRadians = (SpinRadians * 9f - 3.948f - Mathf.Tau) / 10f;
                }
            }
            else
            {
                SpinRadians += SpinSpeedRadiansPerUpdate * SpinDirection;
            }
        }
        else
        {
            SpinRadians += SpinSpeedRadiansPerUpdate * SpinDirection;
        }

        bool falling = Ai1 >= GravityStartUpdates && VelocityPxPerUpdate.Y < 0f;
        if (!falling && _soundDelay <= 0)
        {
            SoundManager.PlayLegacyNamedCue("Item_7", GlobalPosition);
            SoundCount++;
            _soundDelay = Ai1 >= GravityStartUpdates
                ? SoundIntervalFallingSpin
                : SoundIntervalBeforeGravity;
        }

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
                var hit = tool.Raycast(GlobalPosition, dir, dist + HitRadiusWorld);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                        ? hit.Normal.Normalized()
                        : -dir;
                    Vector3 embeddedPos = previous + dir *
                        Mathf.Max(0f, hit.Distance - 0.04f) + normal * 0.02f;
                    TryHitHostiles(previous, embeddedPos, embedded: false);
                    GlobalPosition = embeddedPos;
                    Embed();
                    return;
                }
            }
        }
        GlobalPosition = next;
        TryHitHostiles(previous, next, embedded: false);
    }

    private void Embed()
    {
        Ai0 = 2;
        Ai1 = 0;
        VelocityPxPerUpdate = Vector3.Zero;
        SpinRadians = EmbeddedRotationRadians;
        LocalAi0 = -1;
        LocalAi1 = 1;
        SoundManager.PlayLegacyNamedCue("Item_182", GlobalPosition);
        SoundCount++;
        EmitDustBurst(15);
        _embeddedDustTimer = false;
    }

    private void StepEmbedded()
    {
        SpinRadians = EmbeddedRotationRadians;
        VelocityPxPerUpdate = Vector3.Zero;
        if (LocalAi1 == 0)
        {
            LocalAi0 = -1;
            LocalAi1 = 1;
            SoundManager.PlayLegacyNamedCue("Item_182", GlobalPosition);
            SoundCount++;
        }
        _embeddedDustTimer = !_embeddedDustTimer;
        if (_embeddedDustTimer && TicksProcessed % EmbeddedDustIntervalTicks == 0)
            EmitDustBurst(3);
        TryHitHostiles(GlobalPosition, GlobalPosition, embedded: true);
    }

    private void StepReturn()
    {
        if (_recallSoundPending)
        {
            _recallSoundPending = false;
            bool fromEmbedded = LocalAi0 < 0;
            LocalAi0 = 1;
            SoundManager.PlayLegacyNamedCue(fromEmbedded ? "Item_182" : "Item_7", GlobalPosition);
            SoundCount++;
        }
        else if (LocalAi0 == 0)
        {
            LocalAi0 = 1;
            SoundManager.PlayLegacyNamedCue("Item_7", GlobalPosition);
            SoundCount++;
        }

        for (int sub = 0; sub < 32 && !Finished; sub++)
        {
            if (sub > 0)
            {
                float distPxForUpdates = OwnerCenter().DistanceTo(GlobalPosition) / PxWorld;
                int extra = Mathf.Clamp((int)(distPxForUpdates / 3000f) + 1, 1,
                    ReturnExtraUpdatesMax);
                ExtraUpdatesActive = extra;
                if (sub > extra)
                    break;
            }
            else
            {
                float distPx = OwnerCenter().DistanceTo(GlobalPosition) / PxWorld;
                ExtraUpdatesActive = Mathf.Clamp((int)(distPx / 3000f) + 1, 1,
                    ReturnExtraUpdatesMax);
            }

            Vector3 toOwner = OwnerCenter() - GlobalPosition;
            float distance = toOwner.Length();
            if (distance <= ReturnKillDistanceWorld)
            {
                Finish();
                return;
            }
            Vector3 desired = distance > 1e-5f
                ? toOwner / distance * ReturnSpeedPxPerUpdate
                : Vector3.Zero;
            VelocityPxPerUpdate = new Vector3(
                SteerAxis(VelocityPxPerUpdate.X, desired.X, ReturnAccelPerUpdate),
                SteerAxis(VelocityPxPerUpdate.Y, desired.Y, ReturnAccelPerUpdate),
                SteerAxis(VelocityPxPerUpdate.Z, desired.Z, ReturnAccelPerUpdate));
            if (VelocityPxPerUpdate.LengthSquared() > 1e-6f)
                SpinRadians = Mathf.Atan2(VelocityPxPerUpdate.Y, VelocityPxPerUpdate.X) -
                    EmbeddedRotationRadians;

            Vector3 previous = GlobalPosition;
            Vector3 next = previous + VelocityPxPerUpdate * PxWorld;
            GlobalPosition = next;
            SubUpdatesProcessed++;
            TryHitHostiles(previous, next, embedded: false);
            if (OwnerCenter().DistanceTo(GlobalPosition) <= ReturnKillDistanceWorld)
            {
                Finish();
                return;
            }
        }
    }

    private static float SteerAxis(float value, float target, float accel)
    {
        if (value < target)
        {
            value += accel;
            if (value < 0f && target > 0f) value += accel;
        }
        else if (value > target)
        {
            value -= accel;
            if (value > 0f && target < 0f) value -= accel;
        }
        return value;
    }

    private void NormalizeSpinAngle()
    {
        if (SpinRadians < -Mathf.Tau) SpinRadians += Mathf.Tau;
        else if (SpinRadians > Mathf.Tau) SpinRadians -= Mathf.Tau;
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

    private void TryHitHostiles(Vector3 lineStart, Vector3 lineEnd, bool embedded)
    {
        if (OwnerPlayer == null) return;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float radius = embedded ? EmbeddedHitRadiusWorld : HitRadiusWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_immunities.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > radius + TargetHitRadiusWorld)
                continue;
            int damage = Damage;
            if (ApplyDamageVariance)
                damage = DamageVariance.Roll(damage, OwnerPlayer.Luck);
            if (hostile.Health != null)
                damage = ApplyKeybrandStrike(damage, hostile.Health.CurrentHealth,
                    hostile.Health.MaxHealth);
            float knockback = Knockback;
            if (embedded)
            {
                damage = (int)(damage * EmbeddedDamageMultiplier);
                knockback *= EmbeddedKnockbackMultiplier;
            }
            Vector3 kb = abLenSq > 1e-6f
                ? ab.Normalized()
                : (VelocityPxPerUpdate.LengthSquared() > 1e-5f
                    ? VelocityPxPerUpdate.Normalized()
                    : Vector3.Forward);
            hostile.ReceiveDamage(damage, kb, knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false,
                crit: DamageCalculator.RollHitCrit(false, CritChance),
                rollDamageVariance: false, armorPenetration: ArmorPenetration);
            _immunities[id] = LocalImmunityTicks;
            HitsRegistered++;
            if (embedded) EmbeddedHits++;
            LastHitTypeId = hostile.TypeId;
            EmitHitDust(hostile.GlobalPosition + Vector3.Up * 0.65f);
        }
    }

    private void EmitDustBurst(int count)
    {
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        int dustId = TicksProcessed % 2 == 0 ? 57 : 43;
        VanillaDustBurst.Spawn(main, GlobalPosition, dustId, count,
            0.8f, 0.35f, 0.55f, 0.7f, "keybrand_dust", noGravity: false);
        DustBurstsSpawned++;
    }

    private void EmitHitDust(Vector3 position)
    {
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        VanillaDustBurst.Spawn(main, position, 57, 5,
            1.2f, 0.45f, 0.4f, 0.8f, "keybrand_hit_dust", noGravity: true);
        DustBurstsSpawned++;
    }

    private void UpdateVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 back = cam != null ? cam.GlobalBasis.Z.Normalized() : Vector3.Back;
        Basis cameraBasis = new(right, up, back);
        float visualRotation = Embedded ? EmbeddedRotationRadians : SpinRadians;
        Basis rotated = cameraBasis.Rotated(back, -visualRotation);
        _quad.GlobalTransform = new Transform3D(rotated, GlobalPosition);
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        VelocityPxPerUpdate = Vector3.Zero;
        HideVisual();
        QueueFree();
    }

    private void HideVisual()
    {
        if (_quad != null && GodotObject.IsInstanceValid(_quad))
            _quad.Visible = false;
    }
}
