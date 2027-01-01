using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Lightning Strike (Item 6155) Projectile 1117 (aiStyle 203):
/// - Defaults: width/height 16, friendly, ignoreWater, magic, tileCollide false.
/// - AI_203_StormLightning type 1117: num = 30 updates, num2 = 12 px target scan,
///   flag = true (CanBeChasedBy), UnpackTargetIndex(ai0); each update validates a
///   locked target (invalid/dead/dontTakeDamage/TooFar > 600 px kills the projectile,
///   which still triggers the Kill bolt). With no target it scans NPCs whose hitbox
///   closest point is within 12 px and locks one. A locked target sets center to the
///   target center and MoveTowards(center, 32 px/tick). ai1++ and Kill() at 30.
///   ai1 == int(30 * 0.15) == 4 plays SoundID.NPCHit34 and spawns windup particles.
/// - Kill() type 1117: seed = ai[2], LightningGenerator.LightningStrikeWeapon
///   (SourceRotationLimit PI/36, Length 750, RotationStrength 0.9, StepSize 8,
///   Layers 4, LayerStrengthFactor 1.5, PerpendicularDeviationFactor 5,
///   ReduceRandomnessAfter 0.8, SolidTileCollision false, max forks 2/depth 2 but
///   GenerateMainBoltPath passes bolts=null so only the main bolt is generated).
///   localAI[0] = 1 when no tile collision (always true for 1117), customHitbox =
///   MultiPointHitbox(16x16, bolt.positions), Damage() then clears hitbox. Colliding
///   for aiStyle 203/type1117: if localAI0 == 1, a 64x64 centered explosion rect;
///   plus MultiPointHitbox 16x16 points along the bolt; plus liquid electrification
///   (localAI0 == 3) when the strike tile has liquid. Damage type 1117 is multiplied
///   by 0.8 in Damage_PvE. StatusNPC applies buff 323 OnFire3 and buff 399
///   BlueLightning for 60 * Next(4,8) ticks each (4-7s, independent rolls).
/// 3D mapping: the 2D bolt plane (x lateral, y down) maps onto a fixed horizontal
/// SideAxis + world Up starting 750 px above the strike center; the 64x64 explosion
/// rect maps to a 52.26 px scaled radius sphere around the center; 16x16 point
/// hitboxes map to an 8 px capsule around the polyline; liquid electrification is
/// not modeled in 3D voxel terrain (recorded as a deviation).
/// </summary>
public partial class LightningStrikeProjectile : Node3D
{
    public const int VanillaProjectileId = 1117;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 16;
    public const int HeightPx = 16;
    public const int LifetimeTicks = 30;
    public const float TargetScanRadiusPx = 12f;
    public const float MoveSpeedPxPerTick = 32f;
    public const float TooFarPx = 600f;
    public const float DamageMultiplier = 0.8f;
    public const int WindupSoundTick = 4;
    public const float ExplosionRectPx = 64f;
    public const float LiquidsRangePx = 500f;
    public const float BoltLengthPx = 750f;
    public const int BoltStepSizePx = 8;
    public const int BoltLayers = 4;
    public const float BoltRotationStrength = 0.9f;
    public const float BoltLayerStrengthFactor = 1.5f;
    public const float BoltPerpendicularDeviationFactor = 5f;
    public const float BoltReduceRandomnessAfter = 0.8f;
    public const float BoltSourceRotationLimit = Mathf.Pi / 36f;
    public const int BuffDurationMinSeconds = 4;
    public const int BuffDurationMaxSeconds = 7;
    public const string SoundWindupName = "NPCHit34";
    public static readonly Color LightningColor = new(60f / 255f, 120f / 255f, 1f);

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "LightningStrike";
    public int Damage { get; set; } = 150;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 10f;
    public int ArmorPenetration { get; set; }
    public uint Seed { get; set; }
    public Vector3 SideAxis { get; set; } = Vector3.Right;
    public int BuffDurationRollOverrideForTest { get; set; } = -1;
    public int DustRollOverrideForTest { get; set; } = -1;
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int Ai1 => TicksProcessed;
    public Entity? Target { get; private set; }
    public bool TargetLocked => Target != null;
    public string LockedTargetTypeId => Target != null && GodotObject.IsInstanceValid(Target)
        ? Target.TypeId : string.Empty;
    public int TargetScanAttempts { get; private set; }
    public int LocalAi0 => 1;
    public int SoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int StrikeCount { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int LastBuffDurationRollForTest { get; private set; }
    public float LastOnFireSeconds { get; private set; }
    public float LastBlueLightningSeconds { get; private set; }
    public int BoltPointCount { get; private set; }
    public bool StrikeTriggered { get; private set; }
    public bool Finished { get; private set; }
    public IReadOnlyList<Vector3> LastBoltWorldPath => _lastBoltWorldPath;
    public Vector3 LastBoltWorldEndPoint => _lastBoltWorldPath.Count > 0
        ? _lastBoltWorldPath[^1] : GlobalPosition;
    public float Progress => Mathf.Clamp(TicksProcessed / (float)LifetimeTicks, 0f, 1f);

    private double _tickAccumulator;
    private MeshInstance3D? _blueQuad;
    private MeshInstance3D? _whiteQuad;
    private StandardMaterial3D? _blueMaterial;
    private StandardMaterial3D? _whiteMaterial;
    private OmniLight3D? _light;
    private readonly List<Vector3> _lastBoltWorldPath = new();
    private readonly List<Vector2> _lastBoltPath2D = new();

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("lightning_strike_projectile");
        Vector3 side = SideAxis;
        side.Y = 0f;
        if (side.LengthSquared() < 1e-5f) side = Vector3.Right;
        SideAxis = side.Normalized();
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        Texture2D? sheet = LocalAssets.Image("Projectile_1117");
        _blueMaterial = new StandardMaterial3D
        {
            AlbedoTexture = sheet,
            AlbedoColor = new Color(LightningColor.R, LightningColor.G, LightningColor.B, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = LightningColor,
            EmissionEnergyMultiplier = 2.4f,
            NoDepthTest = false,
        };
        _blueQuad = new MeshInstance3D
        {
            Name = "LightningStrikeWindupBlue",
            Mesh = new QuadMesh { Size = new Vector2(120f * PxWorld, 120f * PxWorld) },
            MaterialOverride = _blueMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_blueQuad);
        _whiteMaterial = new StandardMaterial3D
        {
            AlbedoTexture = sheet,
            AlbedoColor = new Color(1f, 1f, 1f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = Colors.White,
            EmissionEnergyMultiplier = 1.6f,
        };
        _whiteQuad = new MeshInstance3D
        {
            Name = "LightningStrikeWindupWhite",
            Mesh = new QuadMesh { Size = new Vector2(120f * PxWorld, 120f * PxWorld) },
            MaterialOverride = _whiteMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_whiteQuad);
        _light = new OmniLight3D
        {
            Name = "LightningStrikeLight",
            LightColor = LightningColor,
            LightEnergy = 1.4f,
            OmniRange = 6f,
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
        if (ticks > 6) ticks = 6;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        if (!Finished && !StrikeTriggered) UpdateVisual();
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        // Validate previously locked target.
        if (Target != null)
        {
            bool hadTarget = true;
            if (!GodotObject.IsInstanceValid(Target) || Target.IsDead ||
                Target.IsQueuedForDeletion() || Target.DamageImmune ||
                IsLightningTargetTooFar(Target))
            {
                Target = null;
                if (hadTarget)
                {
                    StrikeNow();
                    return;
                }
            }
        }
        if (Target == null)
        {
            Target = FindLightningTarget();
        }
        if (Target != null)
        {
            Vector3 targetCenter = Target.GlobalPosition + Vector3.Up * 0.6f;
            GlobalPosition = GlobalPosition.MoveToward(targetCenter,
                MoveSpeedPxPerTick * PxWorld);
        }
        TicksProcessed++;
        if (TicksProcessed == WindupSoundTick)
        {
            if (SoundManager.PlaySoundIdStyle(SoundWindupName, GlobalPosition))
                SoundCount++;
            SpawnWindupParticle();
        }
        SpawnPeriodicWindupDust();
        UpdateVisual();
        if (TicksProcessed >= LifetimeTicks)
            StrikeNow();
    }

    private bool IsLightningTargetTooFar(Entity target)
    {
        Vector3 center = target.GlobalPosition + Vector3.Up * 0.6f;
        return GlobalPosition.DistanceTo(center) > TooFarPx * PxWorld;
    }

    private Entity? FindLightningTarget()
    {
        TargetScanAttempts++;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return null;
        Entity? best = null;
        float bestDist = float.MaxValue;
        float threshold = TargetScanRadiusPx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 tc = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float closest = Mathf.Max(0f, tc.DistanceTo(GlobalPosition) - 0.45f);
            if (closest > threshold || closest >= bestDist) continue;
            best = hostile;
            bestDist = closest;
        }
        return best;
    }

    private void SpawnWindupParticle()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        DustBurstsSpawned++;
        VanillaDustBurst.Spawn(parent, GlobalPosition, 306, 2, 1.8f, 0.5f, 0.45f,
            1.5f, "lightning_strike_dust", noGravity: true);
    }

    private void SpawnPeriodicWindupDust()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        int roll = DustRollOverrideForTest >= 0
            ? DustRollOverrideForTest
            : (int)(GD.Randi() % 8);
        if (roll != 0) return;
        DustBurstsSpawned++;
        VanillaDustBurst.Spawn(parent, GlobalPosition, 226, 1, 2.2f, 0.42f, 0.4f,
            0.75f, "lightning_strike_dust", noGravity: true);
    }

    private void StrikeNow()
    {
        if (StrikeTriggered) return;
        StrikeTriggered = true;
        StrikeCount++;
        _lastBoltPath2D.Clear();
        _lastBoltWorldPath.Clear();
        VanillaLightningGenerator.GenerateMainBoltPath(Seed, BoltLengthPx,
            BoltRotationStrength, BoltStepSizePx, BoltLayers, BoltLayerStrengthFactor,
            BoltPerpendicularDeviationFactor, BoltReduceRandomnessAfter,
            BoltSourceRotationLimit, _lastBoltPath2D);
        foreach (Vector2 p in _lastBoltPath2D)
        {
            _lastBoltWorldPath.Add(GlobalPosition +
                SideAxis * (p.X * PxWorld) +
                Vector3.Up * (-p.Y * PxWorld));
        }
        BoltPointCount = _lastBoltWorldPath.Count;
        if (GetTree()?.CurrentScene is Main main)
        {
            var effect = new LightningStrikeEffect
            {
                Name = "LightningStrikeBolt1117",
                OwnerPlayer = OwnerPlayer,
                PathWorld = new List<Vector3>(_lastBoltWorldPath),
                StrikeCenter = GlobalPosition,
                Color = LightningColor,
            };
            main.AddChild(effect);
            effect.GlobalPosition = GlobalPosition;
        }
        ApplyStrikeDamage();
        HideWindupVisual();
        Finished = true;
        QueueFree();
    }

    private void ApplyStrikeDamage()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        int scaledDamage = (int)((float)Damage * DamageMultiplier);
        if (scaledDamage < 1) scaledDamage = 1;
        float scale = 2.01f; // AI_117 ai[1] = 2 + 0.01 before first update
        float explosionRadius = 26f * scale * PxWorld;
        float pathRadius = 8f * PxWorld;
        var hitIds = new HashSet<ulong>();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (!hitIds.Add(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float targetRadius = 0.45f;
            bool hit = targetCenter.DistanceTo(GlobalPosition) <= explosionRadius + targetRadius;
            if (!hit && _lastBoltWorldPath.Count > 0)
            {
                hit = DistanceToPolyline(targetCenter, _lastBoltWorldPath) <= pathRadius + targetRadius;
            }
            if (!hit) continue;
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = targetCenter - GlobalPosition;
            kb.Y = 0f;
            if (kb.LengthSquared() < 1e-5f) kb = Vector3.Forward;
            kb = kb.Normalized();
            hostile.ReceiveDamage(scaledDamage, kb, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true, crit: crit,
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            int onFireRoll = RollBuffDurationSeconds();
            int blueRoll = RollBuffDurationSeconds();
            LastBuffDurationRollForTest = onFireRoll;
            LastOnFireSeconds = onFireRoll;
            LastBlueLightningSeconds = blueRoll;
            hostile.ApplyEntityDebuff("OnFire3", onFireRoll);
            hostile.ApplyEntityDebuff("BlueLightning", blueRoll);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            OwnerPlayer.OnMagicProjectileHit(targetCenter);
            OwnerPlayer.TrySpawnManaCloakStarProc(targetCenter);
        }
    }

    private int RollBuffDurationSeconds()
    {
        if (BuffDurationRollOverrideForTest >= 0)
        {
            return Mathf.Clamp(BuffDurationRollOverrideForTest,
                BuffDurationMinSeconds, BuffDurationMaxSeconds);
        }
        return GD.RandRange(BuffDurationMinSeconds, BuffDurationMaxSeconds);
    }

    private static float DistanceToPolyline(Vector3 point, List<Vector3> path)
    {
        float best = float.MaxValue;
        for (int i = 0; i < path.Count; i++)
        {
            float d = point.DistanceTo(path[i]);
            if (d < best) best = d;
            if (i + 1 < path.Count)
            {
                Vector3 a = path[i];
                Vector3 b = path[i + 1];
                Vector3 ab = b - a;
                float lenSq = ab.LengthSquared();
                float t = lenSq > 1e-8f
                    ? Mathf.Clamp((point - a).Dot(ab) / lenSq, 0f, 1f) : 0f;
                float ds = point.DistanceTo(a + ab * t);
                if (ds < best) best = ds;
            }
        }
        return best;
    }

    private static float RemapClamped(float value, float fromMin, float fromMax,
        float toMin, float toMax)
    {
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    private void UpdateVisual()
    {
        if (_blueQuad == null || !GodotObject.IsInstanceValid(_blueQuad)) return;
        float progress = Progress;
        float num13 = RemapClamped(progress, 0f, 1f, 0f, 1f);
        float num14 = RemapClamped(num13, 0f, 0.25f, 0f, 1f);
        float num15 = Mathf.Sin(num14 * (Mathf.Pi / 2f)) * 0.6f;
        float num16 = RemapClamped(num14, 0f, 0.7f, 0f, 1f);
        num16 *= num16;
        num16 *= RemapClamped(num13, 0.7f, 1f, 0.7f, 1f);
        num16 *= RemapClamped(num13, 0.6f, 0.8f, 1f, 0.7f);
        num16 *= RemapClamped(num13, 0.8f, 1f, 1f, 2f);
        num16 *= 0.75f;
        float blueScale = num16 + Mathf.Sin(Mathf.Tau * num13 * 8f) * 0.09f;
        float whiteScale = num16 * 0.7f + Mathf.Sin(Mathf.Tau * num13 * 24f) * 0.09f;
        if (_blueMaterial != null)
            _blueMaterial.AlbedoColor = new Color(LightningColor.R, LightningColor.G,
                LightningColor.B, Mathf.Clamp(num15, 0f, 1f));
        if (_whiteMaterial != null)
            _whiteMaterial.AlbedoColor = new Color(1f, 1f, 1f, Mathf.Clamp(num15, 0f, 1f));
        _blueQuad.Visible = num15 > 0.01f;
        _blueQuad.Scale = Vector3.One * Mathf.Max(0.02f, blueScale);
        if (_whiteQuad != null && GodotObject.IsInstanceValid(_whiteQuad))
        {
            _whiteQuad.Visible = _blueQuad.Visible;
            _whiteQuad.Scale = Vector3.One * Mathf.Max(0.02f, whiteScale);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = _blueQuad.Visible;
            _light.LightEnergy = 0.9f + num16 * 2.2f;
            _light.OmniRange = 4.5f + num16 * 3f;
        }
    }

    private void HideWindupVisual()
    {
        if (_blueQuad != null && GodotObject.IsInstanceValid(_blueQuad)) _blueQuad.Visible = false;
        if (_whiteQuad != null && GodotObject.IsInstanceValid(_whiteQuad)) _whiteQuad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        HideWindupVisual();
        QueueFree();
    }
}

/// <summary>
/// Faithful port of the main-bolt path of Terraria 1.4.6.2 LightningGenerator
/// (LCG32Random, Generate, GenerateBolt with bolts=null, PickLayerToReroll /
/// PickHighLayerToReroll, Remap clamped). Coordinates are 2D pixels relative to
/// the target point, with +Y downward, matching Terraria Vector2 conventions.
/// </summary>
public static class VanillaLightningGenerator
{
    private struct Lcg32
    {
        public uint State;
        public Lcg32(uint seed) { State = seed; }
        public void Advance()
        {
            State = unchecked((uint)((int)State * -1856014347 + 1));
        }
        public double NextDouble()
        {
            Advance();
            return (double)State / 4294967296.0;
        }
        public float NextFloat() => (float)NextDouble();
    }

    private struct FloatRange
    {
        public float Minimum;
        public float Maximum;
        public FloatRange(float minimum, float maximum)
        {
            Minimum = minimum;
            Maximum = maximum;
        }
        public bool Contains(float f) => Minimum <= f && f <= Maximum;
        public float Lerp(float amount) => Minimum + (Maximum - Minimum) * amount;
    }

    private static float Remap(float value, float fromMin, float fromMax,
        float toMin, float toMax)
    {
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    /// <summary>
    /// LightningGenerator.GenerateMainBoltPath(seed, targetPosition),
    /// targetPosition treated as the origin. Returns the 2D bolt offsets from center.
    /// </summary>
    public static void GenerateMainBoltPath(uint seed, float length, float rotationStrength,
        int stepSize, int layers, float layerStrengthFactor, float perpendicularDeviationFactor,
        float reduceRandomnessAfter, float sourceRotationLimit, List<Vector2> outPositions)
    {
        outPositions.Clear();
        float angle = (float)((new Lcg32(seed).NextDouble() * 2.0 - 1.0) * sourceRotationLimit);
        // Terraria Vector2.UnitY = (0, 1); rotate then scale by length.
        Vector2 dir = new Vector2(0f, 1f).Rotated((float)angle) * length;
        Vector2 targetPos = Vector2.Zero;
        Vector2 startPos = targetPos - dir;
        GenerateBolt(seed, startPos, targetPos, rotationStrength, stepSize, layers,
            layerStrengthFactor, perpendicularDeviationFactor, reduceRandomnessAfter,
            outPositions);
    }

    private static void GenerateBolt(uint seed, Vector2 startPos, Vector2 targetPos,
        float rotationStrength, int stepSize, int layers, float layerStrengthFactor,
        float perpendicularDeviationFactor, float reduceRandomnessAfter,
        List<Vector2> outPositions)
    {
        var lcg = new Lcg32(seed);
        float num = 0f;
        float[] array = new float[layers];
        Vector2 vector = startPos;
        Vector2 value = targetPos - startPos;
        float num2 = value.Length();
        value /= num2;
        Vector2 value2 = new(value.Y, -value.X);
        int num3 = (int)Math.Max(num2 * 2f / stepSize, 1f);
        int count = 0;
        for (int i = 0; i < num3; i++)
        {
            outPositions.Add(vector);
            count++;
            Vector2 vector2 = targetPos - vector;
            float num5 = vector2.Dot(value);
            if (num5 < stepSize)
            {
                break;
            }
            float num6 = Mathf.Clamp(1f - num5 / num2, 0f, 1f);
            vector2 /= vector2.Length();
            float num7 = -vector2.Dot(value2);
            float num8 = Math.Max(0.01f, Math.Min(num6, 1f - num6) *
                perpendicularDeviationFactor * 2f);
            float num9 = Mathf.Clamp(num7 / num8, -1f, 1f);
            if (PickLayerToReroll(lcg.NextDouble(), 0.5f, layers, out int layer))
            {
                float num10 = rotationStrength;
                for (int num11 = layers - 1; num11 > layer; num11--)
                    num10 /= layerStrengthFactor;
                float num12 = lcg.NextFloat() * 2f - 1f;
                num12 += (num9 - num12 * Math.Abs(num9)) / 2f;
                float num13 = num12 * num10;
                float num14 = array[layer];
                float num15 = num13 - num14;
                num += num15;
                array[layer] = num13;
                if (layer == layers - 1)
                {
                    // Fork roll consumes the same next random draw, but GenerateMainBoltPath
                    // passes bolts=null so forks are not emitted (vanilla condition).
                    lcg.NextFloat();
                }
            }
            float num20 = Remap(num6, reduceRandomnessAfter, 1f, 0f, 1f);
            num20 += Remap(Math.Abs(num9), 0.5f, 1f, 0f, 1f);
            if (PickHighLayerToReroll(lcg.NextDouble(), num20, layers, out int highLayer))
            {
                num -= array[highLayer];
                array[highLayer] = 0f;
            }
            vector += vector2.Rotated(num) * stepSize;
        }
        _ = count;
    }

    private static bool PickLayerToReroll(double r, float chance, int layers, out int layer)
    {
        for (layer = 0; layer < layers; layer++)
        {
            if (r >= (double)(1f - chance))
                return true;
            r /= (double)chance;
        }
        return false;
    }

    private static bool PickHighLayerToReroll(double r, float chance, int layers, out int layer)
    {
        if (!PickLayerToReroll(r, chance, layers, out layer))
            return false;
        layer = layers - 1 - layer;
        return true;
    }
}
