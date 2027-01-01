using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 389 (Retinazer / Mini Retina Laser), fired by Projectile 387
/// Retanimini (aiStyle 66) at 8 px/update with extraUpdates 2 (24 px/tick):
/// - 4x4 hitbox, friendly, scale 1.2, timeLeft 300, penetrate 1, tileCollide true,
///   gravity 0 (AI_001 flag3 false list), light 0.75, alpha fades from 255 by 15/update.
/// - On hit: minion damage already multiplied by 1.15 in AI_066, knockback 0.
/// 3D mapping: swept capsule test from previous center to next center against hostile
/// centers (radius 2 px * 1.2 + 0.45 world), voxel raycast terrain stop, and the 2x42
/// vanilla beam sprite rendered as a camera-facing quad aligned with the 3D velocity.
/// </summary>
public partial class MiniRetinaLaserProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public Vector3 Velocity { get; set; } = Vector3.Forward;
    public float CollisionTargetRadius { get; set; } = 0.45f;
    public int ProjectileId => 389;
    public float VanillaSpeedPxPerUpdate => 8f;
    public int WidthPx => 4;
    public int HeightPx => 4;
    public float ScaleFactor => 1.2f;
    public int ExtraUpdates => 2;
    public int LifeTicks { get; set; } = 300;
    public int SimulatedTicks { get; private set; }
    public int ElapsedUpdates => SimulatedTicks * (ExtraUpdates + 1);
    public float VelocityWorldPerTick => Velocity.Length() / 60f;
    public float SpeedPxPerTick => Velocity.Length() / ClassicPxWorld / 60f;
    public bool Finished => _finished;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int LastAppliedDamage { get; private set; }
    public float CurrentOpacity { get; private set; }
    public bool TerrainHit { get; private set; }

    public const float PxWorld = 0.5f / 16f;
    private const float ClassicPxWorld = PxWorld;
    private const float WidePx = 2f;
    private const float TallPx = 42f;
    private const int VanillaShootSpeedPxPerUpdate = 8;
    private bool _finished;
    private bool _initialized;
    private bool _soundPlayed;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private readonly HashSet<ulong> _hitIds = new();
    private static Texture2D? _cachedTexture;

    public override void _Ready()
    {
        AddToGroup("mini_retina_laser");
        if (Velocity.LengthSquared() < 0.0001f) Velocity = Vector3.Forward;
        BuildVisual();
        UpdateVisual();
        _initialized = true;
    }

    private static Texture2D? LoadBeamTexture()
    {
        if (_cachedTexture != null) return _cachedTexture;
        Texture2D? sheet = LocalAssets.Image("Projectile_389");
        if (sheet != null)
        {
            Image? img = sheet.GetImage();
            if (img != null && !img.IsEmpty())
            {
                if (img.IsCompressed()) img.Decompress();
                img.Convert(Image.Format.Rgba8);
                _cachedTexture = ImageTexture.CreateFromImage(img);
            }
        }
        return _cachedTexture;
    }

    private void BuildVisual()
    {
        Texture2D? texture = LoadBeamTexture();
        _material = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(1f, 1f, 1f, CurrentOpacity),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.35f, 0.75f),
            EmissionEnergyMultiplier = 2.6f,
        };
        _quad = new MeshInstance3D
        {
            Name = "MiniRetinaLaserQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(
                    WidePx * PxWorld * ScaleFactor,
                    TallPx * PxWorld * ScaleFactor),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "MiniRetinaLaserLight",
            LightColor = new Color(0.8f, 0.25f, 0.55f),
            LightEnergy = 0.75f,
            OmniRange = 4.2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished || !_initialized) return;
        double acc = _tickCarry + delta * 60.0;
        int steps = (int)acc;
        _tickCarry = acc - steps;
        if (steps > 6) steps = 6;
        for (int i = 0; i < steps && !_finished; i++)
            StepSingleTick();
        UpdateVisual();
    }

    private double _tickCarry;

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !_finished; i++)
            StepSingleTick();
        UpdateVisual();
    }

    private void StepSingleTick()
    {
        if (_finished) return;
        if (SimulatedTicks >= LifeTicks)
        {
            Finish();
            return;
        }
        SimulatedTicks++;
        if (!_soundPlayed)
        {
            _soundPlayed = true;
            SoundManager.PlayLegacyNamedCue("Item_12", GlobalPosition);
        }
        float alpha = Mathf.Max(0f, 255f - ElapsedUpdates * 15f);
        CurrentOpacity = 1f - alpha / 255f;
        Vector3 step = Velocity / 60f;
        if (step.LengthSquared() < 0.0000001f)
        {
            Finish();
            return;
        }
        Vector3 previous = GlobalPosition;
        Vector3 next = previous + step;
        if (TryTerrainHit(previous, step))
        {
            TerrainHit = true;
            Finish();
            return;
        }
        if (TryHitHostilesSwept(previous, next, step.Normalized()))
        {
            Finish();
            return;
        }
        GlobalPosition = next;
    }

    private bool TryTerrainHit(Vector3 from, Vector3 step)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float dist = step.Length();
        var hit = tool.Raycast(from, step / dist, dist + 0.04f);
        if (hit == null) return false;
        GlobalPosition = from + step / dist * Mathf.Max(0f, hit.Distance - 0.02f);
        return true;
    }

    private bool TryHitHostilesSwept(Vector3 lineStart, Vector3 lineEnd, Vector3 direction)
    {
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        float projectileRadius = WidthPx * 0.5f * ScaleFactor * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (!_hitIds.Add(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 0.000001f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > projectileRadius + CollisionTargetRadius)
            {
                _hitIds.Remove(id);
                continue;
            }
            int damage = Damage;
            bool crit = false;
            WhipTagProcPlan? procPlan = null;
            int baseDamageBeforeTagProcs = damage;
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            {
                damage = OwnerPlayer.PrepareWhipTagHit(hostile, damage, this,
                    out _, out crit, out procPlan);
                if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                    direction = (targetCenter - GlobalPosition).Normalized();
            }
            LastAppliedDamage = damage;
            // Vanilla Projectile 389 uses global NPC immunity on its single hit (penetrate 1).
            hostile.ReceiveDamage(damage, direction, 0f, DamageType.Summon, playerAttack: true,
                respectInvincibility: true, crit: crit, rollDamageVariance: true,
                armorPenetration: 0);
            if (procPlan != null && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                OwnerPlayer.ApplyWhipTagHitEffects(hostile, this, baseDamageBeforeTagProcs, procPlan);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            GlobalPosition = closest;
            return true;
        }
        return false;
    }

    private void UpdateVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        if (_material != null)
            _material.AlbedoColor = new Color(1f, 1f, 1f, CurrentOpacity);
        Vector3 tip = Velocity.LengthSquared() > 0.0001f ? Velocity.Normalized() : Vector3.Forward;
        Camera3D? cam = GetViewport()?.GetCamera3D();
        Vector3 z = cam != null ? cam.GlobalPosition - GlobalPosition : Vector3.Back;
        z -= tip * z.Dot(tip);
        if (z.LengthSquared() < 0.0001f)
        {
            Vector3 camUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
            z = camUp - tip * camUp.Dot(tip);
            if (z.LengthSquared() < 0.0001f) z = Vector3.Back - tip * Vector3.Back.Dot(tip);
        }
        z = z.LengthSquared() > 0.0001f ? z.Normalized() : Vector3.Back;
        // X x Y = Z: X = Y cross Z keeps the camera-facing quad right-handed.
        Vector3 right = tip.Cross(z);
        if (right.LengthSquared() < 0.0001f) right = Vector3.Right;
        right = right.Normalized();
        _quad.GlobalTransform = new Transform3D(new Basis(right, tip, z), GlobalPosition);
        _quad.Visible = CurrentOpacity > 0.01f && !_finished;
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.GlobalPosition = GlobalPosition;
            _light.Visible = !_finished;
        }
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
