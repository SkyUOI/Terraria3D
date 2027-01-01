using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 537 (StardustSoldierLaser / Stardust Laser) AI_084
/// (Projectile.cs 5427-5436, 26938-27245, collision 13913-13923,
/// Damage_CanDealDamage 10869, draw 28099-28129): attached 6 px forward and
/// 4 px above the owning Stargazer 411 center, 90-tick lifetime, scale
/// sin(t*pi/90)*8 capped at 0.8, 2-sample zero-width laser scan up to
/// 2400 px, beam length lerped 50% per tick, no damage while localAI0<=30,
/// and line-vs-player-AABB pierce width 22*scale.
/// </summary>
public partial class BossHazardProjectile
{
    public const float Projectile537MaxLifetimeTicks = 90f;
    public const float Projectile537MaxScale = 0.8f;
    public const float Projectile537BeamWidthPx = 22f;
    public const float Projectile537MaxScanDistancePx = 2400f;
    public const float Projectile537ScanLerpAmount = 0.5f;
    public const float Projectile537DamageStartTicks = 30f;
    public const float Projectile537OwnerForwardOffsetPx = 6f;
    public const float Projectile537OwnerUpOffsetPx = 4f;
    public const float Projectile537PlayerRadiusWorld = 0.45f;

    public struct Projectile537State
    {
        public float LocalAi0;
        public float LocalAi1; // laser scan length in pixels
        public float Scale;
        public Vector3 Direction; // normalized world beam direction
        public float VisualFade;
        public float VisualWidthScale;
        public bool CanDamage;
        public bool Dead;
    }

    public struct Projectile537Context
    {
        public bool OwnerValid;
        public float ScanDistancePx;
    }

    public static bool IsFiniteProjectile537Vector(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) &&
        float.IsFinite(value.Z);

    /// <summary>
    /// AI_084 velocity sanitization (Projectile.cs 26940-26941 / 27093-27098):
    /// NaN/zero falls back to screen-up (-UnitY), which maps to Godot +Y.
    /// </summary>
    public static Vector3 NormalizeProjectile537Direction(Vector3 velocity)
    {
        if (!IsFiniteProjectile537Vector(velocity) ||
            velocity.LengthSquared() <= 0.000001f)
            return Vector3.Up;
        return velocity.Normalized();
    }

    public static Vector3 Projectile537AttachPosition(
        Vector3 ownerCenterWorld, Vector3 ownerHeadingWorld,
        float pixelWorld)
    {
        Vector3 heading = new(ownerHeadingWorld.X, 0f,
            ownerHeadingWorld.Z);
        heading = heading.LengthSquared() > 0.000001f
            ? heading.Normalized()
            : Vector3.Right;
        return ownerCenterWorld +
            heading * (Projectile537OwnerForwardOffsetPx * pixelWorld) +
            Vector3.Up * (Projectile537OwnerUpOffsetPx * pixelWorld);
    }

    public static float Projectile537ScaleAtTick(float localAi0)
    {
        float scale = Mathf.Sin(localAi0 * Mathf.Pi /
            Projectile537MaxLifetimeTicks) * 10f * Projectile537MaxScale;
        return Mathf.Clamp(scale, 0f, Projectile537MaxScale);
    }

    public static float Projectile537VisualFadeAtTick(float localAi0)
    {
        float fadeIn = Mathf.Clamp(
            (localAi0 - 20f) / 10f, 0f, 1f);
        float fadeOut = Mathf.Clamp(
            (Projectile537MaxLifetimeTicks - localAi0) / 30f, 0f, 1f);
        return fadeIn * fadeOut;
    }

    public static float Projectile537VisualWidthScaleAtFade(float fade) =>
        Mathf.Lerp(0.25f, 1.5f, Mathf.Clamp(fade, 0f, 1f));

    /// <summary>
    /// One fixed 60 Hz tick of vanilla Projectile.AI_084 for type 537.
    /// The owner attachment and terrain scan distance are resolved by the
    /// runtime before calling this pure state step.
    /// </summary>
    public static Projectile537State StepProjectile537State(
        Projectile537State state, in Projectile537Context ctx)
    {
        if (state.Dead) return state;
        state.Direction = NormalizeProjectile537Direction(state.Direction);
        if (!ctx.OwnerValid)
        {
            state.Dead = true;
            state.CanDamage = false;
            return state;
        }
        state.LocalAi0 += 1f;
        if (state.LocalAi0 >= Projectile537MaxLifetimeTicks)
        {
            state.Dead = true;
            state.CanDamage = false;
            return state;
        }
        state.Scale = Projectile537ScaleAtTick(state.LocalAi0);
        state.Direction = NormalizeProjectile537Direction(state.Direction);
        float scan = Mathf.Clamp(ctx.ScanDistancePx, 0f,
            Projectile537MaxScanDistancePx);
        state.LocalAi1 = Mathf.Lerp(state.LocalAi1, scan,
            Projectile537ScanLerpAmount);
        state.CanDamage = state.LocalAi0 >
            Projectile537DamageStartTicks;
        state.VisualFade =
            Projectile537VisualFadeAtTick(state.LocalAi0);
        state.VisualWidthScale =
            Projectile537VisualWidthScaleAtFade(state.VisualFade);
        return state;
    }

    /// <summary>Vanilla 537 pierce line width 22*scale against player hitbox.</summary>
    public static bool Projectile537BeamHitsPlayer(
        Vector3 beamOrigin, Vector3 beamDirection, float beamLengthPx,
        float scale, float pixelWorld, Vector3 playerCenter,
        float playerHalfHeight, float playerRadiusWorld)
    {
        if (beamLengthPx <= 0f || scale <= 0f ||
            !IsFiniteProjectile537Vector(beamOrigin) ||
            !IsFiniteProjectile537Vector(playerCenter))
            return false;
        Vector3 dir = NormalizeProjectile537Direction(beamDirection);
        Vector3 beamEnd = beamOrigin +
            dir * (beamLengthPx * pixelWorld);
        Vector3 playerTop = playerCenter +
            Vector3.Up * Mathf.Max(0.01f, playerHalfHeight);
        Vector3 playerBottom = playerCenter -
            Vector3.Up * Mathf.Max(0.01f, playerHalfHeight);
        float beamHalfWidth =
            Projectile537BeamWidthPx * scale * pixelWorld * 0.5f;
        float tolerance = beamHalfWidth + playerRadiusWorld;
        return SegmentSegmentDistance(beamOrigin, beamEnd,
            playerBottom, playerTop) <= tolerance;
    }

    private static float SegmentSegmentDistance(
        Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
    {
        Vector3 d1 = q1 - p1;
        Vector3 d2 = q2 - p2;
        Vector3 r = p1 - p2;
        float a = d1.Dot(d1);
        float e = d2.Dot(d2);
        float f = d2.Dot(r);
        float s;
        float t;
        if (a <= 0.0000001f && e <= 0.0000001f)
            return r.Length();
        if (a <= 0.0000001f)
        {
            s = 0f;
            t = Mathf.Clamp(f / e, 0f, 1f);
        }
        else
        {
            float c = d1.Dot(r);
            if (e <= 0.0000001f)
            {
                t = 0f;
                s = Mathf.Clamp(-c / a, 0f, 1f);
            }
            else
            {
                float b = d1.Dot(d2);
                float denom = a * e - b * b;
                if (denom > 0.0000001f)
                    s = Mathf.Clamp((b * f - c * e) / denom,
                        0f, 1f);
                else
                    s = 0f;
                t = (b * s + f) / e;
                if (t < 0f)
                {
                    t = 0f;
                    s = Mathf.Clamp(-c / a, 0f, 1f);
                }
                else if (t > 1f)
                {
                    t = 1f;
                    s = Mathf.Clamp((b - c) / a, 0f, 1f);
                }
            }
        }
        Vector3 c1 = p1 + d1 * s;
        Vector3 c2 = p2 + d2 * t;
        return c1.DistanceTo(c2);
    }

    public bool VanillaProjectile537 { get; set; }
    public Node3D? Vanilla537Owner => _vanilla537Owner;
    public float Vanilla537LocalAi0 =>
        _vanilla537Initialized ? _projectile537State.LocalAi0 : 0f;
    public float Vanilla537LengthPx =>
        _vanilla537Initialized ? _projectile537State.LocalAi1 : 0f;
    public float Vanilla537Scale =>
        _vanilla537Initialized ? _projectile537State.Scale : 0f;
    public Vector3 Vanilla537Direction =>
        _vanilla537Initialized ? _projectile537State.Direction : Vector3.Up;
    public bool Vanilla537Dead =>
        _vanilla537Initialized && _projectile537State.Dead;
    public float Vanilla537VisualFade =>
        _vanilla537Initialized ? _projectile537State.VisualFade : 0f;
    public float Vanilla537VisualWidthScale =>
        _vanilla537Initialized
            ? _projectile537State.VisualWidthScale
            : 0.25f;
    public int Vanilla537TicksProcessed => _vanilla537TicksProcessed;
    public int Vanilla537HitTicks => _vanilla537HitTicks;
    public int Vanilla537DamageEvents => _vanilla537DamageEvents;

    private bool _vanilla537Initialized;
    private Projectile537State _projectile537State;
    private float _vanilla537Accumulator;
    private Node3D? _vanilla537Owner;
    private int _vanilla537TicksProcessed;
    private int _vanilla537HitTicks;
    private int _vanilla537DamageEvents;
    private MeshInstance3D? _proj537HeadA;
    private MeshInstance3D? _proj537HeadB;
    private MeshInstance3D? _proj537BodyA;
    private MeshInstance3D? _proj537BodyB;
    private MeshInstance3D? _proj537TailA;
    private MeshInstance3D? _proj537TailB;
    private StandardMaterial3D? _proj537HeadMat;
    private StandardMaterial3D? _proj537BodyMat;
    private StandardMaterial3D? _proj537TailMat;
    private QuadMesh? _proj537Quad;

    private float Projectile537PixelWorld =>
        SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 1f / 32f;

    /// <summary>
    /// Called by Stargazer 411 immediately after spawning the Projectile 537
    /// hazard. Hides the generic single-sprite billboard and builds the
    /// authentic three-region beam visual.
    /// </summary>
    public void ConfigureVanillaProjectile537(Node3D owner)
    {
        VanillaProjectile537 = true;
        VanillaProjectileName = "StardustSoldierLaser";
        _vanilla537Owner = owner;
        _vanilla537Accumulator = 0f;
        _vanilla537TicksProcessed = 0;
        _vanilla537HitTicks = 0;
        _vanilla537DamageEvents = 0;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Visible = false;
            _sprite.SuppressMesh = true;
        }
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
            _model3d.Visible = false;
        InitializeVanillaProjectile537();
        BuildProjectile537Visuals();
        UpdateProjectile537Visuals();
    }

    private void InitializeVanillaProjectile537()
    {
        if (_vanilla537Initialized) return;
        _vanilla537Initialized = true;
        float pixel = Projectile537PixelWorld;
        Vector3 initialPx = Velocity / (pixel * 60f);
        Vector3 direction =
            NormalizeProjectile537Direction(initialPx);
        _projectile537State = new Projectile537State
        {
            LocalAi0 = 0f,
            LocalAi1 = 0f,
            Scale = 0f,
            Direction = direction,
            VisualFade = 0f,
            VisualWidthScale = 0.25f,
            CanDamage = false,
            Dead = false,
        };
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.LightColor = new Color(0.55f, 0.9f, 1f);
            _light.LightEnergy = 0f;
            _light.OmniRange = 4f;
        }
    }

    private static Texture2D? BuildProjectile537RegionTexture(
        Image? sheet, Rect2I region)
    {
        if (sheet == null) return null;
        return ImageTexture.CreateFromImage(sheet.GetRegion(region));
    }

    private StandardMaterial3D CreateProjectile537Material(
        Texture2D? texture, bool repeat)
    {
        return new StandardMaterial3D
        {
            AlbedoTexture = texture,
            AlbedoColor = new Color(1f, 1f, 1f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureRepeat = repeat,
        };
    }

    private void BuildProjectile537Visuals()
    {
        if (_proj537HeadA != null) return;
        Image? raw = LocalAssets.RawImage("Projectile_537");
        Texture2D? headTexture = BuildProjectile537RegionTexture(
            raw, new Rect2I(0, 0, 26, 22));
        Texture2D? bodyTexture = BuildProjectile537RegionTexture(
            raw, new Rect2I(0, 25, 26, 28));
        Texture2D? tailTexture = BuildProjectile537RegionTexture(
            raw, new Rect2I(0, 56, 26, 22));
        _proj537HeadMat = CreateProjectile537Material(headTexture, false);
        _proj537BodyMat = CreateProjectile537Material(bodyTexture, true);
        _proj537TailMat = CreateProjectile537Material(tailTexture, false);
        _proj537Quad = new QuadMesh { Size = new Vector2(1f, 1f) };
        _proj537HeadA = CreateProjectile537Quad("BeamHeadA",
            _proj537HeadMat);
        _proj537HeadB = CreateProjectile537Quad("BeamHeadB",
            _proj537HeadMat);
        _proj537BodyA = CreateProjectile537Quad("BeamBodyA",
            _proj537BodyMat);
        _proj537BodyB = CreateProjectile537Quad("BeamBodyB",
            _proj537BodyMat);
        _proj537TailA = CreateProjectile537Quad("BeamTailA",
            _proj537TailMat);
        _proj537TailB = CreateProjectile537Quad("BeamTailB",
            _proj537TailMat);
    }

    private MeshInstance3D CreateProjectile537Quad(string name,
        StandardMaterial3D material) =>
        new()
        {
            Name = name,
            Mesh = _proj537Quad,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };

    private void EnsureProjectile537VisualNodes()
    {
        if (_proj537HeadA == null || _proj537HeadA.IsInsideTree()) return;
        _proj537HeadA.Visible = false;
        AddChild(_proj537HeadA);
        AddChild(_proj537HeadB!);
        AddChild(_proj537BodyA!);
        AddChild(_proj537BodyB!);
        AddChild(_proj537TailA!);
        AddChild(_proj537TailB!);
    }

    private static void SetProjectile537CrossQuad(
        MeshInstance3D? a, MeshInstance3D? b, Vector3 dir,
        Vector3 side, Vector3 up, Vector3 center, float length,
        float width, bool visible)
    {
        if (a == null || b == null) return;
        bool show = visible && length > 0.001f && width > 0.001f;
        a.Visible = show;
        b.Visible = show;
        if (!show) return;
        Vector3 widthAxis = side;
        Vector3 normal = widthAxis.Cross(dir);
        if (normal.LengthSquared() > 0.000001f)
            normal = normal.Normalized();
        a.Transform = new Transform3D(
            new Basis(widthAxis * width, dir * length, normal),
            center);
        widthAxis = up;
        normal = widthAxis.Cross(dir);
        if (normal.LengthSquared() > 0.000001f)
            normal = normal.Normalized();
        b.Transform = new Transform3D(
            new Basis(widthAxis * width, dir * length, normal),
            center);
    }

    private void UpdateProjectile537Visuals()
    {
        if (!_vanilla537Initialized) return;
        EnsureProjectile537VisualNodes();
        Vector3 dir = _projectile537State.Direction;
        float pixel = Projectile537PixelWorld;
        float widthScale = _projectile537State.VisualWidthScale;
        float fade = _projectile537State.VisualFade;
        float totalLength = _projectile537State.LocalAi1 * pixel;
        float width = 26f * pixel * widthScale;
        float headLength = 22f * pixel * widthScale;
        float tailLength = 22f * pixel * widthScale;
        bool visible = totalLength > 0.03f && fade > 0.005f;
        Color tint = new(1f, 1f, 1f, fade * 0.9f);
        if (_proj537HeadMat != null)
            _proj537HeadMat.AlbedoColor = tint;
        if (_proj537TailMat != null)
            _proj537TailMat.AlbedoColor = tint;
        if (_proj537BodyMat != null)
            _proj537BodyMat.AlbedoColor = tint;

        Vector3 side = dir.Cross(Vector3.Up);
        if (side.LengthSquared() < 0.0001f) side = Vector3.Right;
        side = side.Normalized();
        Vector3 up = side.Cross(dir);
        if (up.LengthSquared() < 0.0001f) up = Vector3.Up;
        up = up.Normalized();

        float headCenter = Mathf.Min(totalLength * 0.5f, headLength * 0.25f);
        float tailStart = Mathf.Max(headLength * 0.5f,
            totalLength - tailLength);
        float bodyStart = Mathf.Min(headLength * 0.35f, tailStart);
        float bodyLength = Mathf.Max(0f, tailStart - bodyStart);

        SetProjectile537CrossQuad(_proj537HeadA, _proj537HeadB, dir,
            side, up, dir * headCenter, headLength, width, visible);
        SetProjectile537CrossQuad(_proj537BodyA, _proj537BodyB, dir,
            side, up, dir * (bodyStart + bodyLength * 0.5f),
            bodyLength, width, visible && bodyLength > 0.01f);
        SetProjectile537CrossQuad(_proj537TailA, _proj537TailB, dir,
            side, up, dir * (tailStart + tailLength * 0.5f),
            tailLength, width, visible);

        if (_proj537BodyMat != null)
        {
            float tileWorld = 28f * pixel * Mathf.Max(0.1f, widthScale);
            float tiles = bodyLength > 0.0001f
                ? Mathf.Max(0.05f, bodyLength / tileWorld)
                : 0.05f;
            _proj537BodyMat.Uv1Scale = new Vector3(1f, tiles, 1f);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Position = dir * (totalLength * 0.5f);
            _light.LightEnergy = visible ? fade * 1.8f : 0f;
            _light.OmniRange = Mathf.Clamp(
                Mathf.Max(2f, totalLength * 0.45f), 2f, 10f);
        }
    }

    private float ScanVanillaProjectile537Terrain(Vector3 originWorld,
        Vector3 directionWorld, float pixel)
    {
        float maxWorld = Projectile537MaxScanDistancePx * pixel;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var terrain = main?.Terrain;
        if (terrain == null) return Projectile537MaxScanDistancePx;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return Projectile537MaxScanDistancePx;
        using var hit = tool.Raycast(originWorld, directionWorld,
            maxWorld + 0.05f);
        if (hit == null) return Projectile537MaxScanDistancePx;
        Vector3 localOrigin = terrain.ToLocal(originWorld);
        Vector3 localAhead = terrain.ToLocal(
            originWorld + directionWorld);
        Vector3 localDelta = localAhead - localOrigin;
        float localDirLength = localDelta.Length();
        if (localDirLength <= 0.000001f)
            return Projectile537MaxScanDistancePx;
        Vector3 localDir = localDelta / localDirLength;
        Vector3 cellMin = new(hit.Position.X, hit.Position.Y,
            hit.Position.Z);
        Vector3 cellMax = cellMin + Vector3.One;
        float t = RayAabbEntry(localOrigin, localDir, cellMin, cellMax);
        if (!float.IsFinite(t) || t <= 0f) return 0f;
        float worldDistance = t * localDirLength;
        return Mathf.Clamp(worldDistance / pixel, 0f,
            Projectile537MaxScanDistancePx);
    }

    private static float RayAabbEntry(Vector3 origin, Vector3 dir,
        Vector3 min, Vector3 max)
    {
        float tMin = 0f;
        float tMax = float.MaxValue;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = axis == 0 ? origin.X : axis == 1 ? origin.Y : origin.Z;
            float d = axis == 0 ? dir.X : axis == 1 ? dir.Y : dir.Z;
            float lo = axis == 0 ? min.X : axis == 1 ? min.Y : min.Z;
            float hi = axis == 0 ? max.X : axis == 1 ? max.Y : max.Z;
            if (Mathf.Abs(d) < 0.000001f)
            {
                if (o < lo || o > hi) return float.MaxValue;
                continue;
            }
            float t1 = (lo - o) / d;
            float t2 = (hi - o) / d;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tMin = Mathf.Max(tMin, t1);
            tMax = Mathf.Min(tMax, t2);
            if (tMin > tMax) return float.MaxValue;
        }
        return tMin;
    }

    private void StepVanillaProjectile537Runtime(float dt)
    {
        if (!_vanilla537Initialized) InitializeVanillaProjectile537();
        _vanilla537Accumulator += dt * 60f;
        int steps = Mathf.Min(10, (int)_vanilla537Accumulator);
        if (steps <= 0) return;
        _vanilla537Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (!GodotObject.IsInstanceValid(this) ||
                IsQueuedForDeletion()) return;
            StepVanillaProjectile537Tick();
        }
    }

    private void StepVanillaProjectile537Tick()
    {
        float pixel = Projectile537PixelWorld;
        bool ownerValid = false;
        Vector3 attach = GlobalPosition;
        if (_vanilla537Owner is entities.enemies.LunarEnemy owner &&
            GodotObject.IsInstanceValid(owner) && !owner.IsDead &&
            !owner.IsQueuedForDeletion() &&
            owner.IsLunarAi003Stargazer)
        {
            ownerValid = true;
            attach = Projectile537AttachPosition(owner.GlobalPosition,
                owner.LunarAi003StargazerHeading, pixel);
        }

        Vector3 direction =
            NormalizeProjectile537Direction(_projectile537State.Direction);
        float scanPx = Projectile537MaxScanDistancePx;
        if (ownerValid)
            scanPx = ScanVanillaProjectile537Terrain(attach, direction,
                pixel);

        var ctx = new Projectile537Context
        {
            OwnerValid = ownerValid,
            ScanDistancePx = scanPx,
        };
        _projectile537State = StepProjectile537State(
            _projectile537State, in ctx);
        if (_projectile537State.Dead)
        {
            RecordImpact(GlobalPosition, false);
            QueueFree();
            return;
        }
        GlobalPosition = attach;
        Velocity = _projectile537State.Direction * (pixel * 60f);
        _vanilla537TicksProcessed++;
        UpdateProjectile537Visuals();

        if (!_projectile537State.CanDamage || IsNetworkProxy)
            return;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main?.Network?.IsClient == true) return;
        Player? player = TargetPlayer;
        if (player == null || !GodotObject.IsInstanceValid(player) ||
            player.IsDead)
            return;
        if (!Projectile537BeamHitsPlayer(
                GlobalPosition,
                _projectile537State.Direction,
                _projectile537State.LocalAi1,
                _projectile537State.Scale,
                pixel,
                player.GlobalPosition,
                player.FeetOffsetY,
                Projectile537PlayerRadiusWorld))
            return;
        _vanilla537HitTicks++;
        Vector3 knockback = player.GlobalPosition - GlobalPosition;
        knockback.Y = 0f;
        if (knockback.LengthSquared() < 0.0001f)
        {
            knockback = new Vector3(_projectile537State.Direction.X, 0f,
                _projectile537State.Direction.Z);
        }
        if (knockback.LengthSquared() > 0.0001f)
            knockback = knockback.Normalized();
        else
            knockback = Vector3.Right;
        int healthBefore = player.Health;
        player.TakeDamage(
            player.BannerDamage(BannerSource, Damage, incoming: true),
            knockback, 0f, DamageType.Contact,
            VanillaDeathMessages.ForHazardProjectile(this));
        if (player.Health < healthBefore)
            _vanilla537DamageEvents++;
    }

    /// <summary>Deterministic test hook: advance AI_084 fixed ticks directly.</summary>
    public void AdvanceVanillaProjectile537ForTest(int ticks)
    {
        if (!_vanilla537Initialized) InitializeVanillaProjectile537();
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) ||
                IsQueuedForDeletion()) return;
            StepVanillaProjectile537Tick();
        }
    }
}
