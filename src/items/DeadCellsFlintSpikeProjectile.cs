using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 1041 (Dead Cells Flint ground spikes, aiStyle 157):
/// - Defaults: width/height 32, aiStyle 157, friendly, alpha 255, melee,
///   tileCollide false, ignoreWater, penetrate 4, usesLocalNPCImmunity
///   localNPCHitCooldown 25.
/// - Spawned by AI_198_Flint_EmitSpikes at walkable ground surfaces in 2-tile steps
///   from MountedCenter + direction*30 px (up to 13 spikes) with
///   ai0 = -2*i (pre-rise delay), ai1 = 1 + 0.04*i + rand*0.2 and velocity
///   (direction, -10) rotated by randNextFloatDirection * 2PI * 0.025.
/// - AI_157_SharpTears type 1041: scale 0.1*ai1 while ai0<0; once ai0 reaches 0
///   plays DeadCellsFlintWave, emits 3+2 Dust 228 in the spike direction, opacity
///   ramps +0.1/tick over ticks 0..3 (scale = opacity*ai1), fades -0.2/tick from
///   tick 14..18, and dies at ai0 >= 19. Frame 0 advances every 6 ticks, later
///   frames every 2 ticks through the 8-frame 200x48 sheet. Colliding is a line
///   from Center along velocity.SafeNormalize(-UnitY) of length 200*scale px with
///   width 22*scale px, disabled while ai0 < 0 (draw only).
/// - DrawProj 1041 draws the frame with origin (16, 24), rotation velocity angle.
/// 3D mapping: spike direction is mostly world Up with the 2D x component mapped
/// to horizontal aim and the same +-0.025*2PI random tilt; the sprite is a
/// camera-facing quad anchored at its 16,24 pixel origin and aligned to the spike
/// direction; line collision uses a 3D capsule against target centers with 25-tick
/// local immunity and 4 pierce.
/// </summary>
public partial class DeadCellsFlintSpikeProjectile : Node3D
{
    public const int VanillaProjectileId = 1041;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 32;
    public const int HeightPx = 32;
    public const int FrameCount = 8;
    public const int FrameWidthPx = 200;
    public const int FrameHeightPx = 48;
    public const int OriginXPx = 16;
    public const int OriginYPx = 24;
    public const int MaxTargets = 4;
    public const int LocalImmunityTicks = 25;
    public const int ActiveLifetimeTicks = 19;
    public const int FadeInTicks = 4;
    public const int FadeOutStartTick = 14;
    public const float LineLengthPx = 200f;
    public const float LineWidthPx = 22f;
    public const float OpacityStep = 0.1f;
    public const float FadeOutStep = 0.2f;
    public const string SoundWaveName = "DeadCellsFlintWave";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public Vector3 BasePosition { get; set; }
    public Vector3 SpikeDirection { get; set; } = Vector3.Up;
    public int InitialAi0 { get; set; }
    public float Ai1Scale { get; set; } = 1f;
    public int ProjectileId => VanillaProjectileId;
    public int Ai0 { get; private set; }
    public int TicksProcessed { get; private set; }
    public float Opacity { get; private set; }
    public float CurrentScale { get; private set; } = 0.1f;
    public int Frame { get; private set; }
    public int FrameCounter { get; private set; }
    public bool Initialized { get; private set; }
    public bool SoundPlayed { get; private set; }
    public int SoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }
    public float LineLengthWorld => LineLengthPx * CurrentScale * PxWorld;
    public float LineHitRadiusWorld => LineWidthPx * CurrentScale * PxWorld * 0.5f;

    private Node3D? _visualRoot;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private double _tickAccumulator;
    private readonly Dictionary<ulong, int> _immunityTicks = new();
    private readonly HashSet<ulong> _piercedIds = new();

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("deadcells_flint_spike");
        AddToGroup("deadcells_flint_projectile");
        Ai0 = InitialAi0;
        CurrentScale = 0.1f * Ai1Scale;
        GlobalPosition = BasePosition;
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        _visualRoot = new Node3D { Name = "SpikeRoot" };
        AddChild(_visualRoot);
        _material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.92f, 0.78f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.55f, 0.2f),
            EmissionEnergyMultiplier = 1.2f,
        };
        _material.AlbedoTexture = DeadCellsFlintSpriteCache.Frame("Projectile_1041", 0);
        _quad = new MeshInstance3D
        {
            Name = "DeadCellsFlintSpikeQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(FrameWidthPx * PxWorld, FrameHeightPx * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Position = new Vector3((FrameWidthPx * 0.5f - OriginXPx) * PxWorld,
                (OriginYPx - FrameHeightPx * 0.5f) * 0f, 0f),
        };
        _visualRoot.AddChild(_quad);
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
        TicksProcessed++;
        DecrementImmunities();
        bool flag2 = Ai0 < FadeInTicks && Ai0 >= 0;
        bool flag3 = Ai0 >= FadeOutStartTick;
        bool flag4 = Ai0 >= ActiveLifetimeTicks;
        bool wasNegative = Ai0 < 0;
        Ai0 += 1;
        if (Ai0 < 0)
        {
            Opacity = 0f;
            CurrentScale = 0.1f * Ai1Scale;
            UpdateVisual();
            return;
        }
        int frameInterval = Frame == 0 ? 6 : 2;
        FrameCounter++;
        if (FrameCounter >= frameInterval)
        {
            FrameCounter = 0;
            if (Frame < FrameCount - 1) Frame++;
        }
        if (!Initialized)
        {
            Initialized = true;
            DustBurstsSpawned++;
            SpawnActivationDust();
            if (SoundManager.PlaySoundIdStyle(SoundWaveName, BasePosition + Vector3.Up * 0.2f))
            {
                SoundPlayed = true;
                SoundCount++;
            }
            else
            {
                SoundManager.PlayLegacyNamedCue("deadcells_flint_wave", BasePosition);
                SoundPlayed = true;
                SoundCount++;
            }
        }
        if (flag2)
        {
            Opacity = Mathf.Min(1f, Opacity + OpacityStep);
            CurrentScale = Opacity * Ai1Scale;
        }
        if (flag3)
        {
            Opacity = Mathf.Max(0f, Opacity - FadeOutStep);
        }
        if (Ai0 >= 0)
            TryHitTargets();
        UpdateVisual();
        if (flag4)
            Finish();
        _ = wasNegative;
    }

    private void SpawnActivationDust()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        float roll = GD.Randf();
        Vector3 dir = SpikeDirection.Normalized();
        Vector3 center = BasePosition + dir * (24f * CurrentScale * PxWorld);
        Vector3 side = dir.Cross(Vector3.Up);
        if (side.LengthSquared() < 1e-4f) side = dir.Cross(Vector3.Right);
        side = side.LengthSquared() > 1e-4f ? side.Normalized() : Vector3.Right;
        Vector3 other = dir.Cross(side).Normalized();
        Vector3 scatter = (side * (roll * 2f - 1f) + other * (GD.Randf() * 2f - 1f)) *
            (24f * PxWorld);
        VanillaDustBurst.Spawn(parent, center + scatter, 228, 5, 2.2f, 0.5f, 0.5f,
            1.0f, "deadcells_flint_dust", noGravity: true);
    }

    private void DecrementImmunities()
    {
        if (_immunityTicks.Count == 0) return;
        var keys = new List<ulong>(_immunityTicks.Keys);
        foreach (ulong key in keys)
        {
            int next = _immunityTicks[key] - 1;
            if (next <= 0) _immunityTicks.Remove(key);
            else _immunityTicks[key] = next;
        }
    }

    private void TryHitTargets()
    {
        if (HitsRegistered >= MaxTargets) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 start = BasePosition;
        Vector3 end = start + SpikeDirection.Normalized() * LineLengthWorld;
        float radius = LineHitRadiusWorld + 0.55f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_piercedIds.Contains(id)) continue;
            if (_immunityTicks.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (DistanceToSegment(targetCenter, start, end) > radius) continue;
            _immunityTicks[id] = LocalImmunityTicks;
            _piercedIds.Add(id);
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = targetCenter - start;
            if (kb.LengthSquared() < 1e-4f) kb = -SpikeDirection;
            kb = kb.Normalized();
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            if (HitsRegistered >= MaxTargets) break;
        }
    }

    private static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq <= 1e-8f) return p.DistanceTo(a);
        float t = Mathf.Clamp((p - a).Dot(ab) / lenSq, 0f, 1f);
        return p.DistanceTo(a + ab * t);
    }

    private void UpdateVisual()
    {
        if (_visualRoot == null || !GodotObject.IsInstanceValid(_visualRoot)) return;
        if (_material != null)
        {
            _material.AlbedoTexture = DeadCellsFlintSpriteCache.Frame("Projectile_1041",
                Mathf.Clamp(Frame, 0, FrameCount - 1)) ?? _material.AlbedoTexture;
            _material.AlbedoColor = new Color(1f, 0.94f, 0.82f, Opacity);
            _material.EmissionEnergyMultiplier = 0.6f + Opacity * 1.6f;
        }
        if (_quad != null && GodotObject.IsInstanceValid(_quad))
            _quad.Visible = Opacity > 0.01f;
        Vector3 dir = SpikeDirection.LengthSquared() > 1e-5f
            ? SpikeDirection.Normalized() : Vector3.Up;
        Vector3 pos = BasePosition;
        _visualRoot.GlobalPosition = pos;
        Camera3D? cam = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GetViewport()?.GetCamera3D() : GetViewport()?.GetCamera3D();
        Vector3 viewDir = cam != null
            ? (cam.GlobalPosition - pos).Normalized() : Vector3.Back;
        Vector3 projected = dir - viewDir * dir.Dot(viewDir);
        if (projected.LengthSquared() < 1e-4f)
        {
            projected = cam != null
                ? cam.GlobalBasis.Y - viewDir * cam.GlobalBasis.Y.Dot(viewDir)
                : Vector3.Right;
            if (projected.LengthSquared() < 1e-4f) projected = Vector3.Right;
        }
        projected = projected.Normalized();
        Vector3 upAxis = viewDir.Cross(projected);
        if (upAxis.LengthSquared() < 1e-4f) upAxis = Vector3.Right;
        upAxis = upAxis.Normalized();
        // Ensure local Y points "up" on screen (not flipped).
        Vector3 cameraUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        if (upAxis.Dot(cameraUp) < 0f) upAxis = -upAxis;
        float scale = Mathf.Max(0.01f, CurrentScale);
        _visualRoot.GlobalBasis = new Basis(projected * scale, upAxis * scale, viewDir);
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_visualRoot != null && GodotObject.IsInstanceValid(_visualRoot))
            _visualRoot.Visible = false;
        QueueFree();
    }
}
