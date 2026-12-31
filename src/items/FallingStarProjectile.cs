using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 9 (Starfury) and 503 (Star Wrath) aiStyle 5 falling stars:
/// - Spawned high above the player, flying straight toward the aim point at
///   25 px/tick (Starfury, melee speed scaled) or 8 px/tick (Star Wrath, scaled).
/// - Starfury: damage is weapon damage * 1.5, knockback 0, penetrate 2, scale 0.8,
///   alpha becomes 150 until the star reaches ai[1], then fades to 0; tile collision
///   only activates once the bottom reaches ai[1]; spin rotation.
/// - Star Wrath: penetrate 2, local immunity 15 updates, extraUpdates 1 (two updates
///   per tick), alpha starts 255 and fades to 150 then to 0 after crossing ai[1],
///   texture oriented along velocity.
/// 3D mapping: same speed/alpha/target-height rules in 3D with camera-space sprite
/// quads; terrain kill uses voxel raycast once tile collision activates.
/// </summary>
public partial class FallingStarProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int ProjectileId { get; set; } = 9;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerTick { get; set; } = Vector3.Down * 25f;
    public float TargetY { get; set; }
    public int ExtraUpdates { get; set; }
    public float LifeSeconds { get; set; } = 60f;
    public int PierceRemaining { get; set; } = 2;
    public bool UsesLocalImmunity { get; set; }
    public int LocalHitCooldownUpdates { get; set; } = 15;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public bool TileCollisionActive { get; private set; }
    public int UpdatesElapsed => _updates;
    public float ElapsedTicks => _updates / (float)(ExtraUpdates + 1);
    public float CurrentAlpha => _alpha;
    public float CurrentOpacity => Mathf.Clamp(1f - _alpha / 255f, 0f, 1f);
    public float CurrentSpinRotation => _spinRotation;
    public float LocalAi0 => _localAi0;
    public float HitRadius => ProjectileId == 9 ? 0.7f : 0.8f;

    private const float PxWorld = 0.5f / 16f;
    private float _alpha;
    private float _spinRotation;
    private float _localAi0;
    private int _updates;
    private int _maxUpdates;
    private bool _finished;
    private readonly HashSet<ulong> _hitOnce = new();
    private readonly Dictionary<ulong, int> _localCooldown = new();
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;

    private static float RemapClamped(float value, float fromMin, float fromMax, float toMin, float toMax)
    {
        if (Mathf.IsEqualApprox(fromMax, fromMin)) return toMin;
        float t = Mathf.Clamp((value - fromMin) / (fromMax - fromMin), 0f, 1f);
        return Mathf.Lerp(toMin, toMax, t);
    }

    public override void _Ready()
    {
        AddToGroup("falling_star");
        _alpha = ProjectileId == 503 ? 255f : 0f;
        _maxUpdates = Mathf.Max(1, (int)Mathf.Round(LifeSeconds * 60f * (ExtraUpdates + 1)));
        BuildVisual();
        UpdateVisuals();
    }

    private void BuildVisual()
    {
        Texture2D? texture = LocalAssets.Image(ProjectileId == 503 ? "Projectile_503" : "Projectile_9");
        if (texture != null)
        {
            var mat = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = Colors.White,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            float scaleFactor = (ProjectileId == 9 ? 0.8f : 1f) * PxWorld;
            _quad = new MeshInstance3D
            {
                Name = ProjectileId == 503 ? "StarWrathStarQuad" : "StarfuryStarQuad",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(
                        texture.GetWidth() * scaleFactor,
                        texture.GetHeight() * scaleFactor),
                },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_quad);
            _material = mat;
        }
        _light = new OmniLight3D
        {
            Name = "FallingStarLight",
            LightColor = ProjectileId == 503 ? new Color(0.78f, 0.55f, 1f) : new Color(1f, 0.82f, 0.35f),
            LightEnergy = 1.4f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_light);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_finished) return;
        int ticks = Mathf.Max(1, Mathf.RoundToInt((float)delta * 60f));
        StepTicksForTest(ticks);
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (_finished) break;
            StepTick();
        }
        UpdateVisuals();
    }

    private void StepTick()
    {
        int subUpdates = ExtraUpdates + 1;
        for (int i = 0; i < subUpdates; i++)
        {
            if (_finished) return;
            StepUpdate();
        }
    }

    private void StepUpdate()
    {
        _updates++;
        DecrementLocalCooldowns();
        float speedSum = Mathf.Abs(VelocityPxPerTick.X) + Mathf.Abs(VelocityPxPerTick.Y) +
            Mathf.Abs(VelocityPxPerTick.Z);
        _localAi0 += speedSum * 0.01f;
        if (ProjectileId == 9)
            _spinRotation += speedSum * 0.01f;

        float floorAlpha = GlobalPosition.Y <= TargetY ? 0f : 150f;
        _alpha -= 15f;
        if (_alpha < floorAlpha) _alpha = floorAlpha;
        _alpha = Mathf.Clamp(_alpha, 0f, 255f);

        float halfHeight = ProjectileId == 9 ? 12f * 0.8f * PxWorld : 0f;
        TileCollisionActive = ProjectileId == 503
            ? GlobalPosition.Y <= TargetY
            : GlobalPosition.Y - halfHeight <= TargetY;

        Vector3 step = VelocityPxPerTick * PxWorld;
        float distance = step.Length();
        if (distance > 0.0001f)
        {
            Vector3 dir = step / distance;
            if (TileCollisionActive &&
                TryRaycastTerrain(GlobalPosition, dir, distance + 0.05f, out Vector3 hitPoint))
            {
                GlobalPosition = hitPoint;
                Finish();
                return;
            }
            GlobalPosition += step;
        }

        TryHitHostiles();
        if (_finished) return;
        if (_updates >= _maxUpdates)
            Finish();
    }

    private void DecrementLocalCooldowns()
    {
        if (_localCooldown.Count == 0) return;
        var keys = new List<ulong>(_localCooldown.Keys);
        foreach (ulong key in keys)
        {
            int next = _localCooldown[key] - 1;
            if (next <= 0) _localCooldown.Remove(key);
            else _localCooldown[key] = next;
        }
    }

    private void TryHitHostiles()
    {
        if (PierceRemaining <= 0) return;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (PierceRemaining <= 0) break;
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (targetCenter.DistanceTo(GlobalPosition) > HitRadius + 0.65f) continue;
            if (UsesLocalImmunity)
            {
                if (_localCooldown.ContainsKey(id)) continue;
                _localCooldown[id] = LocalHitCooldownUpdates;
            }
            else
            {
                if (!_hitOnce.Add(id)) continue;
            }
            int damage = Damage;
            if (hostile is Entity victim)
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(victim, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = new(VelocityPxPerTick.X, 0f, VelocityPxPerTick.Z);
            if (kb.LengthSquared() < 0.0001f) kb = Vector3.Forward;
            kb = kb.Normalized();
            hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
                respectInvincibility: false, crit: crit, rollDamageVariance: true,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Finish();
                return;
            }
        }
    }

    private bool TryRaycastTerrain(Vector3 from, Vector3 dir, float maxDistance, out Vector3 hitPoint)
    {
        hitPoint = from;
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(from, dir, maxDistance);
        if (hit == null) return false;
        hitPoint = from + dir * Mathf.Max(0f, hit.Distance - 0.02f);
        return true;
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }

    public void SetShowcaseState(Vector3 position, float spinRotation, float opacity = 1f)
    {
        GlobalPosition = position;
        _spinRotation = spinRotation;
        _alpha = (1f - Mathf.Clamp(opacity, 0f, 1f)) * 255f;
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        Camera3D? cam = OwnerPlayer?.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 forward = cam != null ? -cam.GlobalBasis.Z.Normalized() : Vector3.Forward;
        Basis basis;
        if (ProjectileId == 503)
        {
            Vector3 v = VelocityPxPerTick;
            if (v.LengthSquared() < 0.0001f) v = Vector3.Down;
            Vector2 projected = new(v.Dot(right), v.Dot(up));
            if (projected.LengthSquared() < 0.0001f) projected = new Vector2(0f, -1f);
            projected = projected.Normalized();
            Vector3 rx = right * projected.Y - up * projected.X;
            Vector3 ry = right * projected.X + up * projected.Y;
            basis = new Basis(rx, ry, forward);
        }
        else
        {
            float c = Mathf.Cos(_spinRotation);
            float s = Mathf.Sin(_spinRotation);
            Vector3 rx = right * c + up * s;
            Vector3 ry = -right * s + up * c;
            basis = new Basis(rx, ry, forward);
        }
        _quad.GlobalTransform = new Transform3D(basis, GlobalPosition);
        Color color;
        if (ProjectileId == 503)
        {
            float cos = Mathf.Cos(_localAi0);
            color = new Color(1f, 0.86f, 1f)
                .Lerp(new Color(0.72f, 0.35f, 1f), 0.25f + 0.25f * cos);
        }
        else
        {
            float phase = _spinRotation * 2f;
            color = new Color(1f, 0.84f, 0.25f)
                .Lerp(new Color(1f, 0.35f, 0.68f), 0.5f - 0.5f * Mathf.Cos(phase));
        }
        color.A = CurrentOpacity;
        if (_material != null) _material.AlbedoColor = color;
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.LightEnergy = 1.5f * CurrentOpacity;
            _light.LightColor = ProjectileId == 503 ? new Color(0.78f, 0.55f, 1f) : color;
        }
    }
}
