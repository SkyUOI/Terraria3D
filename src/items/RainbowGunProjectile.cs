using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Rainbow Gun (Item 1260) projectile pair:
/// - Projectile 250 (aiStyle 46) is the invisible controller: width/height 12,
///   penetrate -1, magic, alpha 255, scale 1.25, usesIDStaticNPCImmunity, tileCollide,
///   ignoreWater, friendly false (so it deals no damage itself). Every update it
///   increments localAI[0]; when &gt; 4 it resets to 3 and spawns a Projectile 251
///   trail segment at its center with velocity * 0.001 and the same damage/knockback.
///   ai[0] advances by 1 (or 1 - vel.Y/3 while rising); after ai[0] &gt; 30 gravity
///   adds 0.5 px/update down and horizontal drag is 0.95 when falling or 1.05 while
///   rising; speed is renormalized to 15.95 * scale (19.9375 px/update) every update.
///   Duration is clamped to 2400 updates; tile collision kills the 250 orb only.
/// - Projectile 251 (aiStyle 46) is the damaging rainbow trail: width/height 14,
///   friendly, penetrate -1, magic, light 0.3, tileCollide false, ignoreWater,
///   scale 1.25, usesIDStaticNPCImmunity with 10-update cooldown shared across all
///   251 segments, timeLeft 2400. It decelerates velocity *= 0.98 each update and
///   fades in over the first 10 updates and out over the last 10. Its 32x32 sprite
///   holds a 14x32 vertical rainbow bar rotated to its velocity direction; Main uses
///   DiscoR/G/B for the emitted light and GetAlpha returns (255-alpha) grayscale
///   brightness while the source texture supplies the rainbow colors.
/// 3D mapping: 2D X/Y velocity maps to the 3D travel vector (Y up positive). Trail
/// segments are lightweight records inside this controller; each segment is rendered
/// as a camera-facing quad whose long axis follows the controller's 3D flight
/// direction at spawn and whose width axis is perpendicular to the view ray. The
/// 2D brightness/alpha fade is mapped to vertex RGB/alpha = (255-alpha)/255. One
/// controller per owner stays alive until both its orb and all trail segments expire;
/// firing again kills the owner's old 250/251 field first (Player.cs 39152).
/// </summary>
public partial class RainbowGunProjectile : Node3D
{
    public const int VanillaControllerProjectileId = 250;
    public const int VanillaTrailProjectileId = 251;
    public const float PxWorld = 0.5f / 16f;
    public const float ControllerScale = 1.25f;
    public const float TrailScale = 1.25f;
    public const float ControllerSpeedPxPerUpdate = 15.95f;
    public const float ControllerInitialShootSpeedPx = 16f;
    public const int ControllerLifetimeTicks = 2400;
    public const int TrailLifetimeTicks = 2400;
    public const int TrailStaticImmunityTicks = 10;
    public const float TrailDragPerTick = 0.98f;
    public const int TrailFirstSpawnTick = 5;
    public const int TrailSpawnIntervalTicks = 2;
    public const int TrailMaxCapacity = 1400;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "RainbowGun";
    public int ProjectileId => VanillaControllerProjectileId;
    public int Damage { get; set; } = 45;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public float Knockback { get; set; } = 2.5f;
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public float InitialSpeedPxPerUpdate { get; set; } = ControllerInitialShootSpeedPx;
    public float VisualScale { get; set; } = ControllerScale;

    public Vector3 VelocityPxPerUpdate { get; private set; }
    public int TicksProcessed { get; private set; }
    public int OrbTicksProcessed { get; private set; }
    public int TicksRemaining { get; private set; } = ControllerLifetimeTicks;
    public float Ai0 { get; private set; }
    public int LocalAi0 { get; private set; }
    public float Rotation2D { get; private set; }
    public bool OrbFinished { get; private set; }
    public bool Finished { get; private set; }
    public int TrailSegmentsSpawned { get; private set; }
    public int ActiveTrailSegments => _trailSegments.Count;
    public int ActiveTrailQuadsForTest => _renderedTrailQuads;
    public float OldestTrailAlphaForTest =>
        _trailSegments.Count > 0 ? _trailSegments[0].Alpha : -1f;
    public float OldestTrailTicksRemainingForTest =>
        _trailSegments.Count > 0 ? _trailSegments[0].TicksRemaining : -1f;
    public float LatestTrailAlphaForTest =>
        _trailSegments.Count > 0 ? _trailSegments[^1].Alpha : -1f;
    public int TrailHits { get; private set; }
    public int TrailStaticHits { get; private set; }
    public string LastTrailHitTypeId { get; private set; } = string.Empty;
    public int LastTrailHitDamage { get; private set; }
    public Vector3 LastTrailSegmentPosition { get; private set; }

    private sealed class TrailState
    {
        public Vector3 Position;
        public Vector3 VelocityPx;
        public Vector3 Direction;
        public int TicksRemaining = TrailLifetimeTicks;
        public int LocalAi0;
        public int Age;
        public float Alpha;
    }

    private readonly List<TrailState> _trailSegments = new();
    private readonly Dictionary<ulong, int> _trailCooldownUntilTick = new();
    private double _tickAccumulator;
    private MeshInstance3D? _trailMeshInstance;
    private ArrayMesh? _trailMesh;
    private StandardMaterial3D? _trailMaterial;
    private OmniLight3D? _orbLight;
    private int _renderedTrailQuads;

    public override void _Ready()
    {
        AddToGroup("rainbow_gun_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();
        VelocityPxPerUpdate = InitialDirection * Math.Max(0f, InitialSpeedPxPerUpdate);
        if (VisualScale <= 0f) VisualScale = ControllerScale;
        BuildTrailVisual();
        _orbLight = new OmniLight3D
        {
            Name = "RainbowOrbLight",
            LightColor = new Color(1f, 0.35f, 0.55f),
            LightEnergy = 0.8f,
            OmniRange = 4.5f,
            ShadowEnabled = false,
        };
        AddChild(_orbLight);
    }

    private void BuildTrailVisual()
    {
        Texture2D? texture = LocalAssets.Image("Projectile_251");
        if (texture == null) return;
        _trailMaterial = new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = Colors.White,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            VertexColorUseAsAlbedo = true,
        };
        _trailMesh = new ArrayMesh();
        _trailMeshInstance = new MeshInstance3D
        {
            Name = "RainbowTrailMesh",
            Mesh = _trailMesh,
            MaterialOverride = _trailMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_trailMeshInstance);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void ForceKill()
    {
        if (Finished) return;
        Finished = true;
        OrbFinished = true;
        _trailSegments.Clear();
        _trailCooldownUntilTick.Clear();
        ClearTrailVisual();
        QueueFree();
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            ForceKill();
            return;
        }

        if (!OrbFinished)
            StepOrbTick();
        StepTrailSegments();
        TicksProcessed++;

        if (OrbFinished && _trailSegments.Count == 0)
            FinishField();
    }

    private void StepOrbTick()
    {
        LocalAi0++;
        if (LocalAi0 > 4)
        {
            LocalAi0 = 3;
            SpawnTrailSegment();
        }

        // 2D velocity.y is positive downward; 3D VelocityPx Y is positive upward.
        float vy2D = -VelocityPxPerUpdate.Y;
        float num346 = 1f;
        if (vy2D < 0f)
            num346 -= vy2D / 3f;
        Ai0 += num346;
        if (Ai0 > 30f)
        {
            VelocityPxPerUpdate = new Vector3(
                VelocityPxPerUpdate.X,
                VelocityPxPerUpdate.Y - 0.5f,
                VelocityPxPerUpdate.Z);
            float vyDownAfter = -VelocityPxPerUpdate.Y;
            float drag = vyDownAfter > 0f ? 0.95f : 1.05f;
            VelocityPxPerUpdate = new Vector3(
                VelocityPxPerUpdate.X * drag,
                VelocityPxPerUpdate.Y,
                VelocityPxPerUpdate.Z * drag);
        }

        float speed = VelocityPxPerUpdate.Length();
        if (speed > 0.0001f)
            VelocityPxPerUpdate = VelocityPxPerUpdate * (ControllerSpeedPxPerUpdate * VisualScale / speed);
        Rotation2D = Mathf.Atan2(-VelocityPxPerUpdate.Y, VelocityPxPerUpdate.X) - 1.57f;

        OrbTicksProcessed++;
        Vector3 step = VelocityPxPerUpdate * PxWorld;
        if (OrbHitsTerrain(GlobalPosition, step))
        {
            OrbFinished = true;
            VelocityPxPerUpdate = Vector3.Zero;
            if (_orbLight != null && GodotObject.IsInstanceValid(_orbLight))
                _orbLight.Visible = false;
            return;
        }
        GlobalPosition += step;
        if (_orbLight != null && GodotObject.IsInstanceValid(_orbLight))
        {
            float hue = (TicksProcessed * 0.006f) % 1f;
            _orbLight.LightColor = Color.FromHsv(hue, 0.35f, 1f);
        }
        TicksRemaining--;
        if (TicksRemaining <= 0)
        {
            OrbFinished = true;
            VelocityPxPerUpdate = Vector3.Zero;
            if (_orbLight != null && GodotObject.IsInstanceValid(_orbLight))
                _orbLight.Visible = false;
        }
    }

    private bool OrbHitsTerrain(Vector3 start, Vector3 step)
    {
        float dist = step.Length();
        if (dist < 0.00001f) return false;
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var hit = tool.Raycast(start, step / dist, dist + 0.12f);
        return hit != null;
    }

    private void SpawnTrailSegment()
    {
        LastTrailSegmentPosition = GlobalPosition;
        Vector3 direction = VelocityPxPerUpdate.LengthSquared() > 0.0001f
            ? VelocityPxPerUpdate.Normalized()
            : InitialDirection;
        _trailSegments.Add(new TrailState
        {
            Position = GlobalPosition,
            VelocityPx = VelocityPxPerUpdate * 0.001f,
            Direction = direction,
            TicksRemaining = TrailLifetimeTicks,
            LocalAi0 = 0,
            Age = 0,
            Alpha = 255f,
        });
        TrailSegmentsSpawned++;
    }

    private void StepTrailSegments()
    {
        if (_trailSegments.Count == 0) return;
        for (int i = _trailSegments.Count - 1; i >= 0; i--)
        {
            TrailState seg = _trailSegments[i];
            if (seg.LocalAi0 == 0)
            {
                seg.LocalAi0 = 1;
                seg.TicksRemaining = TrailLifetimeTicks;
            }
            seg.VelocityPx *= TrailDragPerTick;
            if (seg.TicksRemaining > TrailLifetimeTicks - 10)
            {
                int elapsed = TrailLifetimeTicks - seg.TicksRemaining;
                seg.Alpha = 255f - (int)(255f * elapsed / 10f);
            }
            else if (seg.TicksRemaining < 10)
            {
                seg.Alpha = 255f - (int)(255f * seg.TicksRemaining / 10f);
            }
            else
            {
                seg.Alpha = 0f;
            }
            seg.Age++;
            seg.Position += seg.VelocityPx * PxWorld;
            TryTrailHit(seg);
            seg.TicksRemaining--;
            if (seg.TicksRemaining <= 0)
                _trailSegments.RemoveAt(i);
        }
        UpdateTrailVisuals();
    }

    private void TryTrailHit(TrailState seg)
    {
        if (Damage <= 0 || OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return;
        const float radius = 14f * 0.5f * PxWorld + 0.45f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            if (targetCenter.DistanceTo(seg.Position) > radius) continue;
            ulong id = hostile.GetInstanceId();
            if (_trailCooldownUntilTick.TryGetValue(id, out int until) && TicksProcessed < until)
                continue;
            _trailCooldownUntilTick[id] = TicksProcessed + TrailStaticImmunityTicks;
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 dir = (targetCenter - seg.Position).LengthSquared() > 0.0001f
                ? (targetCenter - seg.Position).Normalized()
                : Vector3.Up;
            LastTrailHitDamage = Damage;
            LastTrailHitTypeId = hostile.TypeId;
            hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            TrailHits++;
            TrailStaticHits++;
            OwnerPlayer.OnMagicProjectileHit(seg.Position);
        }
    }

    private void UpdateTrailVisuals()
    {
        if (_trailMesh == null || _trailMeshInstance == null || _trailMaterial == null) return;
        int count = Mathf.Min(_trailSegments.Count, TrailMaxCapacity);
        _trailMesh.ClearSurfaces();
        _renderedTrailQuads = count;
        if (count <= 0) return;

        Camera3D? cam = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GetViewport()?.GetCamera3D()
            : GetViewport()?.GetCamera3D();
        Vector3 camPosition = cam != null ? cam.GlobalPosition : GlobalPosition + Vector3.Up * 10f;
        Vector3 cameraUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;

        // Vanilla 251 size is 32x32 at scale 1.25; the 14x32 opaque bar spans the
        // full height of the sprite. Segments spawn every 2 ticks at ~1.246 world
        // spacing, so 1.25-long quads tile into the continuous rainbow trail.
        float half = 32f * PxWorld * TrailScale * 0.5f;
        var vertices = new Vector3[count * 4];
        var uvs = new Vector2[count * 4];
        var colors = new Color[count * 4];
        var indices = new int[count * 6];
        int v = 0;
        int idx = 0;
        for (int i = 0; i < count; i++)
        {
            TrailState seg = _trailSegments[i];
            Vector3 trailAxis = seg.Direction.LengthSquared() > 0.0001f
                ? seg.Direction.Normalized()
                : InitialDirection;
            Vector3 toCamera = camPosition - seg.Position;
            Vector3 viewDir = toCamera.LengthSquared() > 0.0001f
                ? toCamera.Normalized()
                : -InitialDirection;
            // Camera-facing HD2D ribbon: project the 3D trail direction onto the
            // view plane so the 2D sprite bar rotates along the projected path.
            Vector3 longAxis = trailAxis - viewDir * trailAxis.Dot(viewDir);
            if (longAxis.LengthSquared() < 0.01f)
                longAxis = cameraUp;
            longAxis = longAxis.Normalized();
            Vector3 widthAxis = longAxis.Cross(viewDir);
            if (widthAxis.LengthSquared() < 0.0001f)
                widthAxis = cameraUp;
            widthAxis = widthAxis.Normalized();
            Vector3 longOffset = longAxis * half;
            Vector3 widthOffset = widthAxis * half;
            float brightness = 1f - Mathf.Clamp(seg.Alpha / 255f, 0f, 1f);
            Color color = new(brightness, brightness, brightness, brightness);

            // Vertices are local to this MeshInstance, a child of the moving
            // controller; subtract the controller world position to keep the
            // ribbons anchored at their world-space trail positions.
            Vector3 center = seg.Position - GlobalPosition;
            vertices[v] = center - longOffset - widthOffset;
            vertices[v + 1] = center - longOffset + widthOffset;
            vertices[v + 2] = center + longOffset + widthOffset;
            vertices[v + 3] = center + longOffset - widthOffset;
            uvs[v] = new Vector2(0f, 1f);
            uvs[v + 1] = new Vector2(1f, 1f);
            uvs[v + 2] = new Vector2(1f, 0f);
            uvs[v + 3] = new Vector2(0f, 0f);
            colors[v] = color;
            colors[v + 1] = color;
            colors[v + 2] = color;
            colors[v + 3] = color;
            indices[idx] = v;
            indices[idx + 1] = v + 1;
            indices[idx + 2] = v + 2;
            indices[idx + 3] = v;
            indices[idx + 4] = v + 2;
            indices[idx + 5] = v + 3;
            v += 4;
            idx += 6;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        _trailMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _trailMeshInstance.Mesh = _trailMesh;
    }

    private void ClearTrailVisual()
    {
        _renderedTrailQuads = 0;
        if (_trailMesh != null && GodotObject.IsInstanceValid(_trailMesh))
            _trailMesh.ClearSurfaces();
    }

    private void FinishField()
    {
        if (Finished) return;
        Finished = true;
        ClearTrailVisual();
        QueueFree();
    }
}
