using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 502 (Meowmere) aiStyle 8 bouncing cat:
/// - Spawned with 1.25x weapon damage, 12 px/tick velocity scaled by melee speed,
///   penetrate 5, local immunity 10 ticks, usesLocalNPCImmunity.
/// - After 20 ticks gravity adds 0.2 px/tick downward each tick (cap 16 px/tick).
/// - On terrain collision: ai[0] increments 1..5, meows with rising pitch, reflects
///   the hit velocity axes; each bounce deals melee AoE damage in a square of
///   40 + 8 * bounce px (radius 20 + 4 * bounce px) with penetrate -1; on the 5th
///   bounce it moves one more step and dies.
/// - Rainbow trail rendered from Projectile_250 segments / max 25 old positions.
/// 3D mapping: same tick rules with voxel terrain raycast and camera-space quads.
/// </summary>
public partial class MeowmereProjectile : Node3D
{
    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 6.5f;
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerTick { get; set; } = Vector3.Forward * 12f;
    public int PierceRemaining { get; set; } = 5;
    public float LifeSeconds { get; set; } = 60f;
    public int LocalHitCooldownTicks { get; set; } = 10;
    public int GravityStartTicks { get; set; } = 20;
    public float GravityPxPerTick { get; set; } = 0.2f;
    public float MaxFallSpeedPx { get; set; } = 16f;
    public int BounceCount => _bounceCount;
    public int GravityAge => _gravityTimer;
    public int DirectHits { get; private set; }
    public int BounceHits { get; private set; }
    public int HitsRegistered => DirectHits + BounceHits;
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished => _finished;
    public float LastBounceRadiusPx { get; private set; }
    public int TrailPointCount => _trail.Count;
    public float ElapsedTicks => _elapsedTicks;
    public float CurrentSpeedPxPerTick => VelocityPxPerTick.Length();

    private const float PxWorld = 0.5f / 16f;
    private const int MaxTrailPoints = 25;
    private const float CatWorldScale = 1f;
    private const float TrailWidthWorld = 14f * PxWorld;
    private int _bounceCount;
    private int _gravityTimer;
    private int _elapsedTicks;
    private bool _finished;
    private readonly List<Vector3> _trail = new();
    private readonly Dictionary<ulong, int> _localCooldown = new();
    private MeshInstance3D? _catQuad;
    private StandardMaterial3D? _catMaterial;
    private OmniLight3D? _light;
    private readonly List<MeshInstance3D> _trailQuads = new();
    private readonly List<StandardMaterial3D> _trailMaterials = new();

    public override void _Ready()
    {
        AddToGroup("meowmere_projectile");
        BuildVisual();
        UpdateVisuals();
    }

    private void BuildVisual()
    {
        Texture2D? catTexture = LocalAssets.Image("Projectile_502");
        if (catTexture != null)
        {
            var mat = new StandardMaterial3D
            {
                AlbedoTexture = catTexture,
                AlbedoColor = new Color(1f, 1f, 1f, 0.85f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _catQuad = new MeshInstance3D
            {
                Name = "MeowmereCatQuad",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(
                        catTexture.GetWidth() * PxWorld * CatWorldScale,
                        catTexture.GetHeight() * PxWorld * CatWorldScale),
                },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_catQuad);
            _catMaterial = mat;
        }
        _light = new OmniLight3D
        {
            Name = "MeowmereCatLight",
            LightColor = new Color(1f, 0.6f, 0.9f),
            LightEnergy = 1.2f,
            OmniRange = 4f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        Texture2D? trailTexture = LocalAssets.Image("Projectile_250");
        for (int i = 0; i < MaxTrailPoints - 1; i++)
        {
            var mat = new StandardMaterial3D
            {
                AlbedoTexture = trailTexture,
                AlbedoColor = new Color(1f, 1f, 1f, 0f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            var quad = new MeshInstance3D
            {
                Name = $"MeowmereTrail{i}",
                Mesh = new QuadMesh { Size = Vector2.One },
                MaterialOverride = mat,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Visible = false,
            };
            AddChild(quad);
            _trailQuads.Add(quad);
            _trailMaterials.Add(mat);
        }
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
        DecrementLocalCooldowns();
        PushTrail(GlobalPosition);
        _elapsedTicks++;
        _gravityTimer++;
        if (_gravityTimer >= GravityStartTicks)
        {
            VelocityPxPerTick += Vector3.Down * GravityPxPerTick;
            if (VelocityPxPerTick.Y < -MaxFallSpeedPx)
                VelocityPxPerTick = new Vector3(VelocityPxPerTick.X, -MaxFallSpeedPx, VelocityPxPerTick.Z);
        }

        Vector3 step = VelocityPxPerTick * PxWorld;
        float distance = step.Length();
        if (distance > 0.0001f)
        {
            Vector3 dir = step / distance;
            if (TryRaycastTerrain(GlobalPosition, dir, distance + 0.05f,
                    out Vector3 hitPoint, out Vector3 normal))
            {
                GlobalPosition = hitPoint;
                HandleTerrainBounce(normal);
                if (_finished) return;
            }
            else
            {
                GlobalPosition += step;
            }
        }

        TryHitHostilesDirect();
        if (_finished) return;
        if (_elapsedTicks >= Mathf.Max(1, (int)Mathf.Round(LifeSeconds * 60f)))
            Finish();
    }

    private void PushTrail(Vector3 position)
    {
        _trail.Insert(0, position);
        if (_trail.Count > MaxTrailPoints)
            _trail.RemoveAt(_trail.Count - 1);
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

    private bool TryRaycastTerrain(Vector3 from, Vector3 dir, float maxDistance,
        out Vector3 hitPoint, out Vector3 normal)
    {
        hitPoint = from;
        normal = Vector3.Up;
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(from, dir, maxDistance);
        if (hit == null) return false;
        normal = hit.Normal.LengthSquared() > 0.01f ? hit.Normal.Normalized() : -dir;
        hitPoint = from + dir * Mathf.Max(0f, hit.Distance - 0.02f);
        return true;
    }

    /// <summary>
    /// Deterministic hook for the same terrain-bounce branch used by the voxel
    /// raycast (normal is the surface normal pointing away from the solid).
    /// </summary>
    public void ApplyTerrainBounceForTest(Vector3 normal)
    {
        if (_finished) return;
        HandleTerrainBounce(normal);
        UpdateVisuals();
    }

    private void HandleTerrainBounce(Vector3 normal)
    {
        _bounceCount = Mathf.Clamp(_bounceCount + 1, 1, 5);
        LastBounceRadiusPx = 20f + 4f * _bounceCount;
        SoundManager.PlayLegacyNamedCue("Item_37", GlobalPosition);
        if (_bounceCount >= 5)
        {
            GlobalPosition += VelocityPxPerTick * PxWorld;
            DoBounceAoE();
            Finish();
            return;
        }
        Vector3 n = normal.LengthSquared() > 0.01f ? normal.Normalized() : Vector3.Up;
        if (Mathf.Abs(n.Y) > 0.5f)
            VelocityPxPerTick = new Vector3(VelocityPxPerTick.X, -VelocityPxPerTick.Y, VelocityPxPerTick.Z);
        else if (Mathf.Abs(n.X) > Mathf.Abs(n.Z))
            VelocityPxPerTick = new Vector3(-VelocityPxPerTick.X, VelocityPxPerTick.Y, VelocityPxPerTick.Z);
        else
            VelocityPxPerTick = new Vector3(VelocityPxPerTick.X, VelocityPxPerTick.Y, -VelocityPxPerTick.Z);
        DoBounceAoE();
    }

    private void DoBounceAoE()
    {
        float radius = LastBounceRadiusPx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (targetCenter.DistanceTo(GlobalPosition) > radius + 0.65f) continue;
            if (_localCooldown.ContainsKey(id)) continue;
            _localCooldown[id] = LocalHitCooldownTicks;
            ApplyMeleeHit(hostile);
            BounceHits++;
        }
    }

    private void TryHitHostilesDirect()
    {
        if (PierceRemaining <= 0) return;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (PierceRemaining <= 0) break;
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.85f + 0.55f) continue;
            if (_localCooldown.ContainsKey(id)) continue;
            _localCooldown[id] = LocalHitCooldownTicks;
            ApplyMeleeHit(hostile);
            DirectHits++;
            PierceRemaining--;
            if (PierceRemaining <= 0)
            {
                Finish();
                return;
            }
        }
    }

    private void ApplyMeleeHit(Entity hostile)
    {
        int damage = Damage;
        damage = OwnerPlayer.ApplyMeleeProjectileEffects(hostile, damage);
        bool crit = DamageCalculator.RollHitCrit(false, CritChance);
        Vector3 kb = new(VelocityPxPerTick.X, 0f, VelocityPxPerTick.Z);
        if (kb.LengthSquared() < 0.0001f) kb = Vector3.Forward;
        kb = kb.Normalized();
        hostile.ReceiveDamage(damage, kb, Knockback, DamageType.Melee, playerAttack: true,
            respectInvincibility: false, crit: crit, rollDamageVariance: true,
            armorPenetration: ArmorPenetration);
        LastHitTypeId = hostile.TypeId;
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (_catQuad != null && GodotObject.IsInstanceValid(_catQuad)) _catQuad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        foreach (var quad in _trailQuads)
            if (quad != null && GodotObject.IsInstanceValid(quad)) quad.Visible = false;
        QueueFree();
    }

    public void SetShowcaseStart(Vector3 position, Vector3 velocityPx)
    {
        GlobalPosition = position;
        VelocityPxPerTick = velocityPx;
        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        Camera3D? cam = OwnerPlayer?.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 forward = cam != null ? -cam.GlobalBasis.Z.Normalized() : Vector3.Forward;
        if (_catQuad != null && GodotObject.IsInstanceValid(_catQuad))
        {
            Vector3 v = VelocityPxPerTick;
            if (v.LengthSquared() < 0.0001f) v = Vector3.Forward;
            Vector2 projected = new(v.Dot(right), v.Dot(up));
            if (projected.LengthSquared() < 0.0001f) projected = new Vector2(1f, 0f);
            projected = projected.Normalized();
            Vector3 rx = right * projected.Y - up * projected.X;
            Vector3 ry = right * projected.X + up * projected.Y;
            _catQuad.GlobalTransform = new Transform3D(new Basis(rx, ry, forward), GlobalPosition);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            float hue = Mathf.PosMod(_elapsedTicks * 0.055f, 1f);
            _light.LightColor = Color.FromHsv(hue, 0.55f, 1f);
            _light.GlobalPosition = GlobalPosition;
        }
        UpdateTrail(right, up, forward);
    }

    private void UpdateTrail(Vector3 right, Vector3 up, Vector3 forward)
    {
        var points = new List<Vector3> { GlobalPosition };
        for (int i = 0; i < _trail.Count && points.Count < MaxTrailPoints; i++)
            points.Add(_trail[i]);
        int segmentCount = Mathf.Min(points.Count - 1, _trailQuads.Count);
        float hueBase = _elapsedTicks * 0.055f;
        for (int i = 0; i < _trailQuads.Count; i++)
        {
            var quad = _trailQuads[i];
            var mat = _trailMaterials[i];
            if (quad == null || !GodotObject.IsInstanceValid(quad)) continue;
            if (i >= segmentCount)
            {
                quad.Visible = false;
                continue;
            }
            Vector3 a = points[i];
            Vector3 b = points[i + 1];
            Vector3 delta = b - a;
            Vector2 p2 = new(delta.Dot(right), delta.Dot(up));
            if (p2.LengthSquared() < 0.0001f)
            {
                quad.Visible = false;
                continue;
            }
            float screenLength = p2.Length();
            Vector2 dir2 = p2 / screenLength;
            float length3D = delta.Length();
            float widthScale = TrailWidthWorld;
            float lengthScale = Mathf.Max(screenLength, length3D * 0.35f);
            Vector3 side = right * (-dir2.Y) + up * dir2.X;
            Vector3 along = right * dir2.X + up * dir2.Y;
            Basis basis = new(side * widthScale, along * lengthScale, forward);
            quad.GlobalTransform = new Transform3D(basis, (a + b) * 0.5f);
            float t = (float)i / Mathf.Max(1, segmentCount);
            Color color = Color.FromHsv(Mathf.PosMod(hueBase + t * 0.75f, 1f), 0.85f, 1f);
            color.A = Mathf.Lerp(0.72f, 0.12f, t);
            mat.AlbedoColor = color;
            quad.Visible = true;
        }
    }
}
