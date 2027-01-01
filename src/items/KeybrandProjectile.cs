using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 throwable sword family sharing the aiStyle 3
/// ProjectileID.Sets.IsAPhaseblade branch: Keybrand (1074) plus Phaseblades
/// (1059-1064, 1071, 1075, 1101) and Phasesabers (1065-1070, 1072, 1076, 1102).
/// - Projectile defaults: width/height 38 (phaseblade) or 46 (phasesaber/Keybrand),
///   friendly, penetrate -1, melee, usesLocalNPCImmunity localNPCHitCooldown 10.
///   Rainbow 1101/1102 carry glowMask 372/373 rendered with the multi-lerp phase
///   color; other colors use Item.GetPhaseColorDirect values.
/// - Outbound ai0=0: ai1 increments each update; spin += 0.4*direction; Keybrand
///   plays Item7 every 11 updates (pitch -0.3), phaseblades play Item15 every 14.
///   After ai1 >= 30 velocity.Y += 1 px/update (downward), velocity.X *= 0.96,
///   cap fall 16; rotation settles toward 2.335 or -3.948; phaseblades settle
///   silently while Keybrand plays Item7 every 9 updates while rising.
///   Terrain contact sets ai0=2 (embedded); Keybrand plays Item182 and spawns 15
///   Dust 57/43; phaseblades play Item15 and spawn 5 color-mapped dust (88/90/89/86/
///   91/87/138/325/267). Embedded rotation is 2.335, velocity.X=0, knockback x0.6,
///   damage x0.6 (default, including Keybrand and rainbow 1102) or x0.5 for
///   phasesaber IDs 1065-1070/1072/1076; hitbox width is reduced by 28 px.
/// - Recall ai0=1: triggered by pressing Use while holding any phaseblade-family
///   weapon, by timeLeft < 5 (auto recall after 1 minute), or out-of-world;
///   tileCollide=false, extraUpdates = clamp((int)(dist/3000)+1, 1, 20), steering
///   40 px/update with accel 3 and per-axis double-step, kills on owner contact.
/// - KeyBrandStrike (NPC.cs) applies only to Projectile 1074 (1 + clamp((1-life/
///   lifeMax)/0.9,0,1), up to 2x at <=10% life); phaseblade projectiles never use it.
/// 3D mapping: 2D Y maps to world Y (downward gravity is -Y); steering applies the
/// vanilla per-axis acceleration to X/Y/Z; authentic Projectile_*.png sprites are
/// camera-facing spinning quads; rainbow overlay uses Glow_372/373 tinted by the
/// current cyclic phase color.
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
    public const int PhasebladeSoundInterval = 14;
    public const int EmbeddedDustIntervalTicks = 12;
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld;
    // 46 - 2*14 = 18 px wide; 3D mapping uses half that width plus vertical size.
    public const float EmbeddedHitRadiusWorld = 0.38f;
    public const float PhasebladeEmbeddedHitRadiusWorld = 0.30f;
    public const float TargetHitRadiusWorld = 0.55f;
    public const float ReturnKillDistanceWorld = 1.05f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "Keybrand";
    public int ProjectileId { get; set; } = VanillaProjectileId;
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
    public bool IsKeybrand => ProjectileId == VanillaProjectileId;
    public bool IsPhasebladeSaber => IsPhasesaberProjectileId(ProjectileId);
    public bool UsesRainbowGlowMask => !string.IsNullOrEmpty(GlowMaskSpriteName);
    public string SpriteName => $"Projectile_{ProjectileId}";
    public string GlowMaskSpriteName => GlowMaskSpriteNameFor(ProjectileId);
    public float BodyHitRadiusWorld => BodyWidthPxFor(ProjectileId) * 0.5f * PxWorld;
    public float EmbeddedHitRadiusWorldValue =>
        IsKeybrand || IsPhasebladeSaber ? EmbeddedHitRadiusWorld
            : PhasebladeEmbeddedHitRadiusWorld;
    public float CurrentHitRadiusWorld =>
        Embedded ? EmbeddedHitRadiusWorldValue : BodyHitRadiusWorld;
    public float EmbeddedDamageMultiplierValue => EmbeddedDamageMultiplierFor(ProjectileId);
    public int EmbeddedDustId =>
        ProjectileId == VanillaProjectileId ? 57 : EmbedDustIdForProjectile(ProjectileId);
    public int MiscCounterForPhaseColorForTest { get; set; } = -1;
    public Color CurrentPhaseColor => PhaseColorForProjectile(ProjectileId,
        MiscCounterForPhaseColorForTest >= 0
            ? MiscCounterForPhaseColorForTest
            : (int)(Engine.GetPhysicsFrames() % 300UL));

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private MeshInstance3D? _glowQuad;
    private StandardMaterial3D? _glowMaterial;
    private OmniLight3D? _light;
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

    private static readonly Color[] PhasePalette =
    {
        new(0.10f, 0.50f, 1.00f), // Blue (1059/1065)
        new(1.00f, 0.20f, 0.10f), // Red (1060/1066)
        new(0.10f, 1.00f, 0.20f), // Green (1061/1067)
        new(0.80f, 0.10f, 1.00f), // Purple (1062/1068)
        new(0.80f, 0.90f, 1.00f), // White (1063/1069)
        new(0.80f, 0.80f, 0.00f), // Yellow (1064/1070)
        new(0.90f, 0.50f, 0.00f), // Orange (1071/1072)
        new(1.00f, 0.10f, 0.40f), // Pink (1075/1076)
        new(0.10f, 0.50f, 1.00f), // Rainbow wrap (1101/1102)
    };

    public static bool IsPhasebladeFamilyProjectileId(int id) =>
        (id >= 1059 && id <= 1072 && id != 1073) ||
        id is 1074 or 1075 or 1076 or 1101 or 1102;

    public static bool IsPhasesaberProjectileId(int id) =>
        (id >= 1065 && id <= 1070) || id is 1072 or 1076 or 1102;

    public static bool IsPhasebladeBladeProjectileId(int id) =>
        (id >= 1059 && id <= 1064) || id is 1071 or 1075 or 1101;

    public static int BodyWidthPxFor(int id) => IsPhasesaberProjectileId(id) ? 46 : 38;

    public static int SpriteWidthPxFor(int id) => id switch
    {
        VanillaProjectileId => 58,
        _ when IsPhasesaberProjectileId(id) => 56,
        _ => 48,
    };

    public static int SpriteHeightPxFor(int id) => id switch
    {
        VanillaProjectileId => 62,
        _ when IsPhasesaberProjectileId(id) => 56,
        _ => 48,
    };

    public static float EmbeddedDamageMultiplierFor(int id) => id is
        1065 or 1066 or 1067 or 1068 or 1069 or 1070 or 1072 or 1076
        ? 0.5f : 0.6f;

    public static int EmbedDustIdForProjectile(int id) => id switch
    {
        1059 or 1065 => 88,
        1060 or 1066 => 90,
        1061 or 1067 => 89,
        1062 or 1068 => 86,
        1064 or 1070 => 87,
        1063 or 1069 => 91,
        1071 or 1072 => 138,
        1075 or 1076 => 325,
        1101 or 1102 => 267,
        _ => -1,
    };

    public static string GlowMaskSpriteNameFor(int id) => id switch
    {
        1101 => "Glow_372",
        1102 => "Glow_373",
        _ => "",
    };

    private static int PhasePaletteIndexFor(int id) => id switch
    {
        1059 or 1065 => 0,
        1060 or 1066 => 1,
        1061 or 1067 => 2,
        1062 or 1068 => 3,
        1063 or 1069 => 4,
        1064 or 1070 => 5,
        1071 or 1072 => 6,
        1075 or 1076 => 7,
        _ => -1,
    };

    public static Color PhaseColorForProjectileForTest(int projectileId, int miscCounter) =>
        PhaseColorForProjectile(projectileId, miscCounter);

    public static Color PhaseColorForProjectile(int projectileId, int miscCounter)
    {
        if (projectileId is 1101 or 1102)
            return MultiLerpPhaseColor(miscCounter);
        int index = PhasePaletteIndexFor(projectileId);
        return index >= 0 ? PhasePalette[index] : new Color(1f, 0.78f, 0.32f);
    }

    /// <summary>Vanilla Utils.MultiLerp(Main.LocalPlayer.miscCounterNormalized, phaseColors).</summary>
    private static Color MultiLerpPhaseColor(int miscCounter)
    {
        int wrapped = ((miscCounter % 300) + 300) % 300;
        float percent = wrapped / 300f;
        int count = PhasePalette.Length;
        float num = 1f / (count - 1);
        float num2 = num;
        int index = 0;
        while (percent / num2 > 1f && index < count - 2)
        {
            num2 += num;
            index++;
        }
        float t = Mathf.Clamp((percent - num * index) / num, 0f, 1f);
        return PhasePalette[index].Lerp(PhasePalette[index + 1], t);
    }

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
        AddToGroup("phaseblade_projectile");
        BuildVisual();
        UpdateVisual();
    }

    private string SpinSoundName => IsKeybrand ? "Item_7" : "Item_15";
    private string EmbedSoundName => IsKeybrand ? "Item_182" : "Item_15";

    private void BuildVisual()
    {
        bool keybrand = IsKeybrand;
        Color emission = keybrand ? new Color(1f, 0.78f, 0.32f) : CurrentPhaseColor;
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, 1);
        int spriteWidth = SpriteWidthPxFor(ProjectileId);
        int spriteHeight = SpriteHeightPxFor(ProjectileId);
        var quadSize = new Vector2(spriteWidth * PxWorld, spriteHeight * PxWorld);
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
            Emission = emission,
            EmissionEnergyMultiplier = keybrand ? 1.6f : 1.5f,
        };
        _quad = new MeshInstance3D
        {
            Name = keybrand ? "KeybrandQuad" : $"PhasebladeQuad_{ProjectileId}",
            Mesh = new QuadMesh { Size = quadSize },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);

        if (UsesRainbowGlowMask)
        {
            var glowFrames = Hd2dSprite.GetOrBuildSheet(GlowMaskSpriteName, 1);
            _glowMaterial = new StandardMaterial3D
            {
                AlbedoTexture = glowFrames.Length > 0 ? glowFrames[0].Albedo : null,
                AlbedoColor = CurrentPhaseColor,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BlendMode = BaseMaterial3D.BlendModeEnum.Add,
                EmissionEnabled = true,
                Emission = CurrentPhaseColor,
                EmissionEnergyMultiplier = 2.2f,
            };
            _glowQuad = new MeshInstance3D
            {
                Name = "RainbowGlowMaskQuad",
                Mesh = new QuadMesh { Size = quadSize },
                MaterialOverride = _glowMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_glowQuad);
        }
        if (!keybrand)
        {
            _light = new OmniLight3D
            {
                Name = "PhasebladeLight",
                LightColor = CurrentPhaseColor,
                LightEnergy = 0.8f,
                OmniRange = 3.2f,
                ShadowEnabled = false,
            };
            AddChild(_light);
        }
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
            SoundManager.PlayLegacyNamedCue(SpinSoundName, GlobalPosition);
            SoundCount++;
            _soundDelay = IsKeybrand
                ? (Ai1 >= GravityStartUpdates ? SoundIntervalFallingSpin : SoundIntervalBeforeGravity)
                : PhasebladeSoundInterval;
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
                var hit = tool.Raycast(GlobalPosition, dir, dist + BodyHitRadiusWorld);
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
        SoundManager.PlayLegacyNamedCue(EmbedSoundName, GlobalPosition);
        SoundCount++;
        EmitDustBurst(IsKeybrand ? 15 : 5);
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
            SoundManager.PlayLegacyNamedCue(EmbedSoundName, GlobalPosition);
            SoundCount++;
        }
        _embeddedDustTimer = !_embeddedDustTimer;
        if (_embeddedDustTimer && TicksProcessed % EmbeddedDustIntervalTicks == 0)
            EmitDustBurst(IsKeybrand ? 3 : 2);
        TryHitHostiles(GlobalPosition, GlobalPosition, embedded: true);
    }

    private void StepReturn()
    {
        if (_recallSoundPending)
        {
            _recallSoundPending = false;
            bool fromEmbedded = LocalAi0 < 0;
            LocalAi0 = 1;
            string recallSound = IsKeybrand
                ? (fromEmbedded ? "Item_182" : "Item_7")
                : "Item_15";
            SoundManager.PlayLegacyNamedCue(recallSound, GlobalPosition);
            SoundCount++;
        }
        else if (LocalAi0 == 0)
        {
            LocalAi0 = 1;
            SoundManager.PlayLegacyNamedCue(IsKeybrand ? "Item_7" : "Item_15", GlobalPosition);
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
        float radius = embedded ? EmbeddedHitRadiusWorldValue : BodyHitRadiusWorld;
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
            if (IsKeybrand && hostile.Health != null)
                damage = ApplyKeybrandStrike(damage, hostile.Health.CurrentHealth,
                    hostile.Health.MaxHealth);
            float knockback = Knockback;
            if (embedded)
            {
                damage = (int)(damage * EmbeddedDamageMultiplierValue);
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
        int dustId;
        if (IsKeybrand)
            dustId = TicksProcessed % 2 == 0 ? 57 : 43;
        else
            dustId = EmbedDustIdForProjectile(ProjectileId);
        if (dustId < 0) return;
        VanillaDustBurst.Spawn(main, GlobalPosition, dustId, count,
            0.8f, 0.35f, 0.55f, 0.7f,
            IsKeybrand ? "keybrand_dust" : "phaseblade_dust", noGravity: false);
        DustBurstsSpawned++;
    }

    private void EmitHitDust(Vector3 position)
    {
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        int dustId = IsKeybrand ? 57 : EmbedDustIdForProjectile(ProjectileId);
        if (dustId < 0) return;
        VanillaDustBurst.Spawn(main, position, dustId, IsKeybrand ? 5 : 3,
            1.2f, 0.45f, 0.4f, 0.8f,
            IsKeybrand ? "keybrand_hit_dust" : "phaseblade_hit_dust", noGravity: true);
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
        var transform = new Transform3D(rotated, GlobalPosition);
        _quad.GlobalTransform = transform;
        Color phaseColor = CurrentPhaseColor;
        if (_material != null && !IsKeybrand)
            _material.Emission = phaseColor;
        if (_glowQuad != null && GodotObject.IsInstanceValid(_glowQuad))
        {
            _glowQuad.GlobalTransform = transform;
            if (_glowMaterial != null)
            {
                _glowMaterial.AlbedoColor = phaseColor;
                _glowMaterial.Emission = phaseColor;
            }
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.GlobalPosition = GlobalPosition;
            _light.LightColor = phaseColor;
            _light.LightEnergy = Embedded ? 0.5f : 0.8f;
        }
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
        if (_glowQuad != null && GodotObject.IsInstanceValid(_glowQuad))
            _glowQuad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.Visible = false;
    }
}
