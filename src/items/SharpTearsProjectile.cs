using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Sharp Tears Projectile 756 (aiStyle 157):
/// - Defaults: 32x32 hitbox, friendly magic, tileCollide false, ignoreWater,
///   penetrate 4, usesLocalNPCImmunity localNPCHitCooldown 25, alpha 255.
/// - Player.ItemCheck_Shoot 4270: aim point jittered 8 px; FindSharpTearsSpot picks
///   a solid tile opening within 200 px of the clamped aim point (fallback: near
///   player), then spawns at a random point in that tile with velocity from the
///   spot toward the aim point normalized to 16 px/update and ai[1] 0.8..1.3.
///   Projectile does not move: UpdatePosition returns early for type 756.
/// - AI_157_SharpTears (default 756): ai[0] ticks 0..34, opacity ramps +0.1 per
///   tick while ai[0] in [0,20) with scale = opacity * ai[1], fades -0.2 per tick
///   from ai[0] 30, and kills at ai[0] 35. A random static frame 0..5 from the
///   200x192 vertical sheet is chosen and rotation follows velocity. Collision is
///   a line from Center along velocity of length 200*scale px and width 22*scale px,
///   dealing magic damage with 25-tick local immunity and 4 penetrate.
///   3D mapping: aim/collision line lives in world 3D, the blade quad is rendered
///   camera-facing with its long axis projected toward AimDirection, and spawn
///   uses a voxel aim ray plus a nearby solid tile opening when available.
/// </summary>
public partial class SharpTearsProjectile : Node3D
{
    public const int VanillaProjectileId = 756;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 32;
    public const int HeightPx = 32;
    public const int FrameCount = 6;
    public const int FrameWidthPx = 200;
    public const int FrameHeightPx = 32;
    public const int OriginXPx = 16;
    public const int OriginYPx = 16;
    public const int LifetimeTicks = 35;
    public const int FadeInEndTicks = 20;
    public const int FadeOutStartTicks = 30;
    public const int LocalImmunityTicks = 25;
    public const int PenetrateTargets = 4;
    public const float OpacityInStep = 0.1f;
    public const float OpacityOutStep = 0.2f;
    public const float LineLengthPx = 200f;
    public const float LineWidthPx = 22f;
    public const float InitialScaleFloor = 0.1f;

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public float Knockback { get; set; } = 1f;
    public int ArmorPenetration { get; set; }
    public Vector3 BasePosition { get; set; }
    public Vector3 AimDirection { get; set; } = Vector3.Forward;
    public float Ai1Scale { get; set; } = 1f;
    public int InitialFrame { get; set; } = -1;
    public int ProjectileId => VanillaProjectileId;
    public int Ai0 { get; private set; }
    public int TicksProcessed { get; private set; }
    public float Opacity { get; private set; }
    public float CurrentScale { get; private set; }
    public int Frame { get; private set; }
    public int RemainingPenetrate { get; private set; } = PenetrateTargets;
    public int HitsRegistered { get; private set; }
    public int LocalImmunityHits { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool SoundPlayed { get; private set; }
    public int SoundCount { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }
    public float LineLengthWorld => LineLengthPx * CurrentScale * PxWorld;
    public float LineHitRadiusWorld => LineWidthPx * CurrentScale * PxWorld * 0.5f;
    public Vector3 EndPosition => BasePosition + AimDirection.Normalized() * LineLengthWorld;

    private sealed class SharpTearsSpriteCache
    {
        private static readonly Dictionary<int, Texture2D?> Cache = new();

        public static Texture2D? Frame(int frameIndex)
        {
            if (Cache.TryGetValue(frameIndex, out Texture2D? cached)) return cached;
            Texture2D? result = null;
            Texture2D? sheet = LocalAssets.Image("Projectile_756");
            if (sheet != null)
            {
                Image? img = sheet.GetImage();
                if (img != null && !img.IsEmpty())
                {
                    if (img.IsCompressed()) img.Decompress();
                    img.Convert(Image.Format.Rgba8);
                    int frames = img.GetHeight() / FrameHeightPx;
                    if (frames > 0 && img.GetWidth() == FrameWidthPx)
                    {
                        int clamped = Mathf.Clamp(frameIndex, 0, frames - 1);
                        Image crop = img.GetRegion(new Rect2I(0, clamped * FrameHeightPx,
                            FrameWidthPx, FrameHeightPx));
                        result = ImageTexture.CreateFromImage(crop);
                    }
                }
            }
            Cache[frameIndex] = result;
            return result;
        }
    }

    private bool _initialized;
    private Node3D? _visualRoot;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;
    private double _tickAccumulator;
    private readonly Dictionary<ulong, int> _immunityTicks = new();
    private readonly HashSet<ulong> _tickHitIds = new();

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("sharp_tears_projectile");
        GlobalPosition = BasePosition;
        if (AimDirection.LengthSquared() < 1e-6f) AimDirection = Vector3.Forward;
        AimDirection = AimDirection.Normalized();
        if (Ai1Scale <= 0f) Ai1Scale = 1f;
        if (InitialFrame >= 0)
            Frame = Mathf.Clamp(InitialFrame, 0, FrameCount - 1);
        else
            Frame = GD.RandRange(0, FrameCount - 1);
        CurrentScale = InitialScaleFloor * Ai1Scale;
        Opacity = 0f;
        BuildVisual();
        UpdateVisual();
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

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        TicksProcessed++;
        bool fadeIn = Ai0 >= 0 && Ai0 < FadeInEndTicks;
        bool fadeOut = Ai0 >= FadeOutStartTicks;
        bool expire = Ai0 >= LifetimeTicks;
        Ai0 += 1;
        DecrementImmunities();
        if (!_initialized)
        {
            _initialized = true;
            SpawnActivationDust();
            if (SoundManager.PlaySoundIdStyle("Item60", BasePosition) ||
                SoundManager.TryPlayLegacyNamedCue("Item_60", BasePosition))
            {
                SoundPlayed = true;
                SoundCount++;
            }
        }
        if (fadeIn)
        {
            Opacity = Mathf.Min(1f, Opacity + OpacityInStep);
            CurrentScale = Opacity * Ai1Scale;
            SpawnActiveDust(2);
        }
        if (fadeOut)
        {
            Opacity = Mathf.Max(0f, Opacity - OpacityOutStep);
            SpawnActiveDust(2);
        }
        TryHitTargets();
        UpdateVisual();
        if (expire)
            Finish();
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
        if (RemainingPenetrate <= 0) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        Vector3 start = BasePosition;
        Vector3 end = start + AimDirection * LineLengthWorld;
        float radius = LineHitRadiusWorld + 0.55f;
        _tickHitIds.Clear();
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (!_tickHitIds.Add(id)) continue;
            if (_immunityTicks.ContainsKey(id))
            {
                LocalImmunityHits++;
                continue;
            }
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (DistanceToSegment(targetCenter, start, end) > radius) continue;
            int before = hostile.Health?.CurrentHealth ?? 0;
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 kb = targetCenter - start;
            if (kb.LengthSquared() < 1e-4f) kb = AimDirection;
            kb = kb.Normalized();
            hostile.ReceiveDamage(Damage, kb, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            int after = hostile.Health?.CurrentHealth ?? before;
            if (after == before) continue;
            HitsRegistered++;
            RemainingPenetrate = Mathf.Max(0, RemainingPenetrate - 1);
            LastHitTypeId = hostile.TypeId;
            _immunityTicks[id] = LocalImmunityTicks;
            OwnerPlayer.OnMagicProjectileHit(targetCenter);
            if (RemainingPenetrate <= 0) break;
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

    private void SpawnActivationDust()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        DustBurstsSpawned++;
        entities.bosses.DeerclopsDustBurst.Spawn(parent, BasePosition, 30,
            new Color(0.92f, 0.24f, 0.24f, 0.85f), 2.2f, 0.6f, 0.45f, 0.065f,
            "sharp_tears_dust");
    }

    private void SpawnActiveDust(int count)
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null || count <= 0) return;
        DustBurstsSpawned++;
        Vector3 center = BasePosition + AimDirection * (LineLengthWorld * 0.35f);
        entities.bosses.DeerclopsDustBurst.Spawn(parent, center, count,
            new Color(0.92f, 0.24f, 0.24f, 0.75f), 1.2f, 0.4f, 0.3f, 0.05f,
            "sharp_tears_dust");
    }

    private void BuildVisual()
    {
        _visualRoot = new Node3D { Name = "SharpTearsVisualRoot" };
        AddChild(_visualRoot);
        _material = new StandardMaterial3D
        {
            AlbedoTexture = SharpTearsSpriteCache.Frame(Frame),
            AlbedoColor = new Color(1f, 0.92f, 0.92f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true,
            Emission = new Color(0.65f, 0.08f, 0.08f),
            EmissionEnergyMultiplier = 0.8f,
        };
        _quad = new MeshInstance3D
        {
            Name = "SharpTearsBladeQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(FrameWidthPx * PxWorld, FrameHeightPx * PxWorld),
            },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _visualRoot.AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "SharpTearsLight",
            LightColor = new Color(1f, 0.22f, 0.22f),
            LightEnergy = 0f,
            OmniRange = 4.0f,
            ShadowEnabled = false,
        };
        _visualRoot.AddChild(_light);
    }

    private void UpdateVisual()
    {
        GlobalPosition = BasePosition;
        if (_visualRoot == null || !GodotObject.IsInstanceValid(_visualRoot)) return;
        Vector3 aim = AimDirection.LengthSquared() > 1e-6f
            ? AimDirection.Normalized() : Vector3.Forward;
        Camera3D? cam = OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer)
            ? OwnerPlayer.GetViewport()?.GetCamera3D() : GetViewport()?.GetCamera3D();
        Vector3 viewDir = cam != null
            ? (cam.GlobalPosition - BasePosition).Normalized() : Vector3.Back;
        Vector3 screenUp = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        Vector3 screenRight = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 projected = aim - viewDir * aim.Dot(viewDir);
        // Aiming along the camera view leaves a near-zero screen projection; orient
        // the slash across the crosshair horizontally instead of rolling arbitrarily
        // on perspective noise (the 3D damage line still follows AimDirection).
        if (projected.LengthSquared() < 0.09f) projected = screenRight;
        Vector3 xAxis = projected.Normalized();
        Vector3 yAxis = viewDir.Cross(xAxis);
        if (yAxis.LengthSquared() < 1e-4f) yAxis = screenUp;
        yAxis = yAxis.Normalized();
        if (yAxis.Dot(screenUp) < 0f) yAxis = -yAxis;
        float scale = Mathf.Max(0.001f, CurrentScale);
        Vector3 centerOffset = aim * (((FrameWidthPx * 0.5f) - OriginXPx) * PxWorld * scale);
        if (_quad != null && GodotObject.IsInstanceValid(_quad))
        {
            _quad.GlobalTransform = new Transform3D(
                new Basis(xAxis * scale, yAxis * scale, viewDir),
                BasePosition + centerOffset);
            _quad.Visible = Opacity > 0.01f;
        }
        if (_material != null)
            _material.AlbedoColor = new Color(1f, 0.92f, 0.92f, Opacity);
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 0.85f * CurrentScale * Mathf.Clamp(Opacity, 0f, 1f);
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
