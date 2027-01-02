using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 thrown glowstick-family projectiles (Projectile 50 Glowstick,
/// 53 Sticky Glowstick, 473 Spelunker Glowstick, 515 Bouncy Glowstick,
/// 870 Fairy Glowstick -> AI_170, 1089 Rainbow Glowstick).
/// aiStyle 14 common motion: +0.2 px/tick^2 gravity after 5 ticks, max fall 16 px/tick,
/// 0.97 horizontal ground drag once resting, spin rotation += horizSpeed * 0.1.
/// Light color/lifetime come from Item.cs and Projectile.SetDefaults.
/// </summary>
public partial class GlowstickProjectile : Node3D
{
    public const float PixelWorld = 0.03125f;
    public const float VelocityScale = PixelWorld * 60f;
    public const int MaxSpelunkerSparkles = 48;
    public const int SpelunkerScanRadiusBlocks = 30;
    public const int FairyScanRadiusBlocks = 10;

    /// <summary>Test hook: -1 uses 25% vanilla dust chance, 0 always spawns a sparkle.</summary>
    public static int SpelunkerRollOverrideForTest = -1;

    public string SourceItemId { get; set; } = string.Empty;
    public int ProjectileType { get; set; } = 50;
    public string SpriteName { get; set; } = "Projectile_50";
    public int SpriteFrames { get; set; } = 1;
    public int LifetimeTicks { get; set; } = 18000;
    public Color BaseLightColor { get; set; } = new(0.7f, 1.0f, 0.8f);
    public Player? OwnerPlayer { get; set; }

    public Vector3 VelocityWorld { get; private set; }
    public Vector3 VelocityPxPerTick => _velocityPx;
    public int TicksLeft { get; private set; }
    public int AgeTicks { get; private set; }
    public int Frame { get; private set; }
    public int TerrainContacts { get; private set; }
    public int Bounces { get; private set; }
    public int SpelunkerSparklesSpawned { get; private set; }
    public int SpelunkerChecks { get; private set; }
    public bool Stuck { get; private set; }
    public bool Finished { get; private set; }
    public bool FairyHovering => ProjectileType == 870 && _fairyPhase >= 1;
    public int FairyPhase => _fairyPhase;
    public bool FairySoundPlayed { get; private set; }
    public bool LightVisible => _light?.Visible == true;
    public Color CurrentLightColor => _light?.LightColor ?? new Color(0, 0, 0, 0);
    public Color CurrentSpriteTint => _material?.AlbedoColor ?? Colors.White;
    public float SpinRadians { get; private set; }
    public Vector3 LastTerrainNormal { get; private set; }
    public bool IsRainbow => ProjectileType == 1089;
    public string CurrentTextureFrameName => _frames.Length > 0 && Frame >= 0 && Frame < _frames.Length
        ? $"{SpriteName}#{Frame}" : string.Empty;

    private const float SurfaceGap = 0.03f;
    private const float CollisionProbe = 0.05f;

    private Vector3 _velocityPx;
    private float _tickAccumulator;
    private int _fairyPhase;
    private int _fairyFrameCounter;
    private int _spelunkerTimer;
    private Hd2dSprite.FramePair[] _frames = [];
    private MeshInstance3D? _mesh;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("glowstick_projectile");
        AddToGroup($"glowstick_projectile_{ProjectileType}");
        TicksLeft = Mathf.Max(0, LifetimeTicks);
        BuildVisual();
        _light = new OmniLight3D
        {
            Name = "GlowstickLight",
            LightColor = ClampLightColor(IsRainbow ? ItemRarity.DiscoColor(0.0) : BaseLightColor),
            LightEnergy = 2.2f,
            OmniRange = 8.0f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        UpdateVisualTick();
    }

    public void Launch(Vector3 initialVelocityWorldPerSecond)
    {
        _velocityPx = initialVelocityWorldPerSecond / VelocityScale;
        VelocityWorld = _velocityPx * VelocityScale;
    }

    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisualTick();
        UpdateBillboard();
    }

    public void SetFairyPhaseForTest(int phase)
    {
        _fairyPhase = Math.Max(0, phase);
        if (_fairyPhase > 0) Stuck = false;
    }

    public void SetTicksLeftForTest(int ticks) => TicksLeft = Mathf.Max(0, ticks);

    public void SimulateTerrainContactForTest(Vector3 normal, Vector3 preVelocityPxPerTick)
    {
        _velocityPx = preVelocityPxPerTick;
        Vector3 n = normal.LengthSquared() > 0.001f ? normal.Normalized() : Vector3.Up;
        LastTerrainNormal = n;
        HandleTerrainContact(n);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        float dt = Mathf.Clamp((float)delta, 0f, 0.05f);
        if (dt <= 0f) return;
        _tickAccumulator += dt * 60f;
        while (_tickAccumulator >= 1f && !Finished)
        {
            _tickAccumulator -= 1f;
            StepTick();
        }
        UpdateVisualTick();
    }

    public override void _Process(double delta)
    {
        if (Finished) return;
        UpdateVisualTick();
        UpdateBillboard();
    }

    private void BuildVisual()
    {
        int frameCount = Mathf.Max(1, SpriteFrames);
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, frameCount, 1, frameCount);
        if (frames.Length > 0)
        {
            _frames = frames;
            _material = new StandardMaterial3D
            {
                AlbedoTexture = frames[0].Albedo,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
                AlphaScissorThreshold = 0.5f,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            };
            _mesh = new MeshInstance3D
            {
                Name = "GlowstickSprite",
                Mesh = new QuadMesh
                {
                    Size = new Vector2(frames[0].Width * PixelWorld, frames[0].Height * PixelWorld),
                },
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_mesh);
            ApplyFrame();
            return;
        }

        // Fallback if an image is unavailable (keeps the light/projectile functional).
        Color fallback = IsRainbow ? Colors.White : BaseLightColor;
        _material = new StandardMaterial3D
        {
            AlbedoColor = fallback,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = fallback,
            EmissionEnergyMultiplier = 1.5f,
        };
        _mesh = new MeshInstance3D
        {
            Name = "GlowstickSprite",
            Mesh = new SphereMesh { Radius = 0.08f, Height = 0.16f },
            MaterialOverride = _material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_mesh);
    }

    private void StepTick()
    {
        if (Finished) return;
        if (TicksLeft <= 0)
        {
            Finish();
            return;
        }
        AgeTicks++;
        TicksLeft--;
        if (ProjectileType == 870 && _fairyPhase >= 1)
        {
            StepFairyTick();
            if (TicksLeft <= 0) Finish();
            return;
        }

        StepAiStyle14();
        if (ProjectileType == 473)
        {
            _spelunkerTimer++;
            if (_spelunkerTimer >= 10)
            {
                _spelunkerTimer = 0;
                SpelunkerChecks++;
                SpelunkerSparklesSpawned += SpawnSpelunkerSparkles(this, GlobalPosition);
            }
        }
        if (TicksLeft <= 0) Finish();
    }

    private void StepAiStyle14()
    {
        if (Stuck)
        {
            VelocityWorld = Vector3.Zero;
            return;
        }

        bool afterGravityDelay = AgeTicks > 5;
        if (afterGravityDelay)
        {
            Vector3 horizontal = new(_velocityPx.X, 0f, _velocityPx.Z);
            if (_velocityPx.Y == 0f && horizontal.LengthSquared() > 0.000001f)
            {
                horizontal *= 0.97f;
                if (horizontal.Length() < 0.01f) horizontal = Vector3.Zero;
            }
            _velocityPx.X = horizontal.X;
            _velocityPx.Z = horizontal.Z;
            _velocityPx.Y -= 0.2f;
        }
        if (_velocityPx.Y < -16f) _velocityPx.Y = -16f;

        VelocityWorld = _velocityPx * VelocityScale;
        Vector3 motion = _velocityPx * PixelWorld;
        if (motion.LengthSquared() > 0.0000001f)
            MoveAndCollide(motion);

        Vector3 horizontalAfter = new(_velocityPx.X, 0f, _velocityPx.Z);
        SpinRadians = Mathf.PosMod(SpinRadians + horizontalAfter.Length() * 0.1f, Mathf.Tau);
    }

    private void StepFairyTick()
    {
        if (_fairyPhase == 1)
        {
            SoundManager.PlayLegacyNamedCue("Item_28", GlobalPosition);
            FairySoundPlayed = true;
            _velocityPx.X = 0f;
            _velocityPx.Z = 0f;
            _fairyPhase = 2;
        }

        _fairyFrameCounter++;
        if (_fairyFrameCounter > 4)
        {
            _fairyFrameCounter = 0;
            Frame++;
            if (Frame >= Mathf.Max(1, SpriteFrames)) Frame = 0;
        }

        if (_velocityPx.Length() > 1f && TicksLeft % 10 == 0)
        {
            Vector3 push = ComputeFairyOpenSpacePush();
            if (push.Length() > 1f) _velocityPx = push;
        }
        _velocityPx *= 0.95f;
        if (_velocityPx.Length() < 1f) _velocityPx = Vector3.Zero;
        VelocityWorld = _velocityPx * VelocityScale;

        Vector3 motion = _velocityPx * PixelWorld;
        if (motion.LengthSquared() > 0.0000001f)
            MoveAndCollide(motion, fairyHovering: true);
    }

    private void MoveAndCollide(Vector3 motion, bool fairyHovering = false)
    {
        float distance = motion.Length();
        if (distance <= 0.000001f) return;
        Vector3 direction = motion / distance;
        Main? main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain != null && !Stuck)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                var hit = tool.Raycast(GlobalPosition, direction, distance + CollisionProbe);
                if (hit != null)
                {
                    Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                        ? hit.Normal.Normalized() : -direction;
                    float advance = Mathf.Max(0f, hit.Distance - SurfaceGap);
                    GlobalPosition += direction * advance;
                    LastTerrainNormal = normal;
                    if (fairyHovering)
                    {
                        // AI_170 has no tile bounce handler: cancel motion into the surface.
                        float into = _velocityPx.Dot(normal);
                        if (into < 0f) _velocityPx -= normal * into;
                        VelocityWorld = _velocityPx * VelocityScale;
                        return;
                    }
                    HandleTerrainContact(normal);
                    return;
                }
            }
        }
        GlobalPosition += motion;
    }

    private void HandleTerrainContact(Vector3 normal)
    {
        TerrainContacts++;
        Vector3 pre = _velocityPx;

        if (ProjectileType == 53)
        {
            // Sticky Glowstick (Projectile 53) has tileCollide=false and an explicit
            // overlap check that zeroes X and pins Y against gravity (net zero).
            Stuck = true;
            _velocityPx = Vector3.Zero;
            VelocityWorld = Vector3.Zero;
            return;
        }

        if (ProjectileType == 870 && _fairyPhase == 0)
        {
            // First contact: velocity = -lastVelocity, ai[1] = 1 -> next tick AI_170.
            _velocityPx = -pre;
            _fairyPhase = 1;
            Bounces++;
            VelocityWorld = _velocityPx * VelocityScale;
            return;
        }

        bool floor = normal.Y > 0.55f;
        bool ceiling = normal.Y < -0.55f;
        Vector3 v = pre;

        if (ProjectileType == 1089)
        {
            // Projectile 1089: near-lossless 0.99 bounce with minimum 1 px/tick.
            if (floor)
            {
                float down = Mathf.Max(0f, -pre.Y);
                float rebound = down * 0.99f;
                if (down > 0f && down < 1f) rebound = 1f;
                v.Y = rebound;
            }
            else if (ceiling)
            {
                float up = Mathf.Max(0f, pre.Y);
                float rebound = -up * 0.99f;
                if (up > 0f && up < 1f) rebound = -1f;
                v.Y = rebound;
            }
            else
            {
                Vector3 horiz = new(pre.X, 0f, pre.Z);
                Vector3 n = new(normal.X, 0f, normal.Z);
                if (n.LengthSquared() > 0.001f)
                {
                    n = n.Normalized();
                    float vn = horiz.Dot(n);
                    if (vn < 0f)
                    {
                        Vector3 reflected = horiz - 2f * vn * n;
                        Vector3 bounced = reflected * 0.99f;
                        if ((bounced - horiz).Length() < 1f)
                        {
                            float len = bounced.Length();
                            bounced = len > 0.0001f ? bounced / len : reflected.Normalized();
                        }
                        v.X = bounced.X;
                        v.Z = bounced.Z;
                    }
                    else
                    {
                        v.X = 0f;
                        v.Z = 0f;
                    }
                }
            }
            _velocityPx = v;
            Bounces++;
            VelocityWorld = _velocityPx * VelocityScale;
            return;
        }

        float restitution = ProjectileType == 50 ? 0.2f : 0.5f;
        float yThreshold = ProjectileType == 50 ? 1.5f : 1.0f;
        if (floor)
        {
            float down = Mathf.Max(0f, -pre.Y);
            v.Y = down > yThreshold ? down * restitution : 0f;
            Bounces++;
        }
        else if (ceiling)
        {
            // Vanilla's upward (lastVelocity.Y < 0) branch never reflects off ceilings.
            v.Y = 0f;
            Bounces++;
        }
        else
        {
            Vector3 horiz = new(pre.X, 0f, pre.Z);
            Vector3 n = new(normal.X, 0f, normal.Z);
            if (n.LengthSquared() > 0.001f)
            {
                n = n.Normalized();
                float vn = horiz.Dot(n);
                if (vn < 0f)
                {
                    Vector3 reflected = horiz - 2f * vn * n;
                    Vector3 bounced = reflected * restitution;
                    v.X = bounced.X;
                    v.Z = bounced.Z;
                }
                else
                {
                    v.X = 0f;
                    v.Z = 0f;
                }
            }
            Bounces++;
        }
        _velocityPx = v;
        VelocityWorld = _velocityPx * VelocityScale;
    }

    private Vector3 ComputeFairyOpenSpacePush()
    {
        Main? main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return Vector3.Zero;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return Vector3.Zero;

        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        Vector3I center = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        int r = FairyScanRadiusBlocks;
        Vector3 sum = Vector3.Zero;
        int count = 0;
        for (int x = center.X - r; x <= center.X + r; x++)
        {
            for (int y = center.Y - r; y <= center.Y + r; y++)
            {
                for (int z = center.Z - r; z <= center.Z + r; z++)
                {
                    int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
                    if (model <= 0 || !Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model))
                        continue;
                    Vector3 v = new(center.X - x, center.Y - y, center.Z - z);
                    float len = v.Length();
                    if (len > r) continue;
                    Vector3 push = len > 0.0001f ? v / len : Vector3.Zero;
                    push *= Mathf.Max(r - len, 0f) * 3f;
                    sum += push;
                    count++;
                }
            }
        }
        if (count == 0) return Vector3.Zero;
        return sum / count;
    }

    private void UpdateVisualTick()
    {
        if (_light == null) return;
        Color color = IsRainbow
            ? ItemRarity.DiscoColor(AgeTicks / 60.0)
            : BaseLightColor;
        Color clamped = ClampLightColor(color);
        _light.LightColor = clamped;
        if (_material != null)
        {
            if (IsRainbow) _material.AlbedoColor = new Color(color.R, color.G, color.B, 1f);
            else _material.AlbedoColor = Colors.White;
        }
        if (ProjectileType == 870) ApplyFrame();
    }

    private void ApplyFrame()
    {
        if (_material == null || _frames.Length == 0) return;
        int idx = Mathf.Clamp(Frame, 0, _frames.Length - 1);
        _material.AlbedoTexture = _frames[idx].Albedo;
    }

    private void UpdateBillboard()
    {
        if (_mesh == null || Finished) return;
        Camera3D? camera = GetViewport()?.GetCamera3D();
        if (camera == null) return;
        Basis basis = camera.GlobalBasis.Orthonormalized();
        if (ProjectileType != 870)
            basis = basis * new Basis(Vector3.Back, SpinRadians);
        GlobalBasis = basis;
    }

    private static Color ClampLightColor(Color color) => new(
        Mathf.Clamp(color.R, 0f, 1f),
        Mathf.Clamp(color.G, 0f, 1f),
        Mathf.Clamp(color.B, 0f, 1f),
        color.A);

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        TicksLeft = 0;
        SetPhysicsProcess(false);
        SetProcess(false);
        Visible = false;
        if (_light != null)
        {
            _light.Visible = false;
            _light.QueueFree();
            _light = null;
        }
        QueueFree();
    }

    // ── Shared Spelunker Glowstick sparkle helper ─────────────────────────────

    private static readonly string[] SpelunkerGemBlocks =
    [
        "AmethystStoneBlock", "TopazStoneBlock", "SapphireStoneBlock",
        "EmeraldStoneBlock", "RubyStoneBlock", "DiamondStoneBlock", "AmberStoneBlock",
    ];

    private static StandardMaterial3D? _sparkleMaterial;
    private static Mesh? _sparkleMesh;

    public static bool IsSpelunkerBlockId(string id) =>
        id.EndsWith("Ore", StringComparison.Ordinal) ||
        id is "Meteorite" or "Hellstone" or "DemoniteOre" or "CrimtaneOre" or "LifeCrystalBlock" ||
        Array.IndexOf(SpelunkerGemBlocks, id) >= 0;

    /// <summary>
    /// SpelunkerProjectileHelper.AddSpotToCheck / CheckSpot: 30 tile radius, 25%
    /// Dust 204 chance on each unique spelunkable tile every 10 ticks. In 3D this
    /// scans loaded voxels around the source and spawns glowing through-wall markers
    /// (analogous to golden treasure sparkles), capped at 48 per check.
    /// </summary>
    public static int SpawnSpelunkerSparkles(Node context, Vector3 center)
    {
        Main? main = context.GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return 0;
        int r = SpelunkerScanRadiusBlocks;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return 0;

        Vector3 local = main.Terrain.ToLocal(center);
        Vector3I centerCell = new(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        var candidates = new List<Vector3>();

        int span = r * 2 + 1;
        var boxOrigin = centerCell - new Vector3I(r, r, r);
        using var scanBuf = new VoxelBuffer();
        scanBuf.Create(span, span, span);
        tool.Copy(boxOrigin, scanBuf, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        byte[] raw = scanBuf.GetChannelAsByteArray(VoxelBuffer.ChannelId.ChannelType);
        bool is16Bit = scanBuf.GetChannelDepth((uint)VoxelBuffer.ChannelId.ChannelType) == VoxelBuffer.Depth.Depth16Bit;
        int totalCells = span * span * span;
        ReadOnlySpan<ushort> models16 = is16Bit && raw.Length >= totalCells * 2
            ? System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(raw.AsSpan(0, totalCells * 2))
            : ReadOnlySpan<ushort>.Empty;

        // VoxelBuffer channel layout is Z-X-Y contiguous.
        float radiusSq = r * r;
        for (int lz = 0; lz < span; lz++)
        {
            for (int lx = 0; lx < span; lx++)
            {
                int colBase = (lz * span + lx) * span;
                for (int ly = 0; ly < span; ly++)
                {
                    int model = !models16.IsEmpty
                        ? models16[colBase + ly]
                        : (raw.Length > colBase + ly ? raw[colBase + ly] : 0);
                    if (model == 0) continue;
                    string id = Blocks.Id(model);
                    if (id == "Air" || !IsSpelunkerBlockId(id)) continue;
                    var cell = boxOrigin + new Vector3I(lx, ly, lz);
                    float dx = centerCell.X - cell.X;
                    float dy = centerCell.Y - cell.Y;
                    float dz = centerCell.Z - cell.Z;
                    if (dx * dx + dy * dy + dz * dz > radiusSq) continue;
                    candidates.Add(main.Terrain.ToGlobal((Vector3)cell + new Vector3(0.5f, 0.5f, 0.5f)));
                }
            }
        }

        foreach (Node node in context.GetTree().GetNodesInGroup("placed_chest"))
        {
            if (node is not PlacedChest chest || !GodotObject.IsInstanceValid(chest) || chest.IsQueuedForDeletion())
                continue;
            if (chest.GlobalPosition.DistanceTo(center) <= r * Constants.BlockSize)
                candidates.Add(chest.GlobalPosition + Vector3.Up * 0.25f);
        }

        if (candidates.Count == 0) return 0;
        int spawned = 0;
        for (int i = 0; i < candidates.Count && spawned < MaxSpelunkerSparkles; i++)
        {
            bool roll = SpelunkerRollOverrideForTest >= 0
                ? SpelunkerRollOverrideForTest == 0
                : GD.RandRange(0, 3) == 0;
            if (!roll) continue;
            SpawnSparkle(main, candidates[i]);
            spawned++;
        }
        return spawned;
    }

    private static void SpawnSparkle(Main main, Vector3 position)
    {
        if (_sparkleMaterial == null)
        {
            _sparkleMaterial = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.90f, 0.45f, 0.95f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                EmissionEnabled = true,
                Emission = new Color(1f, 0.82f, 0.30f),
                EmissionEnergyMultiplier = 2.4f,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                NoDepthTest = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            _sparkleMesh = new SphereMesh { Radius = 0.055f, Height = 0.11f };
        }
        var sparkle = new Node3D { Name = "SpelunkerGlowstickSparkle" };
        sparkle.AddToGroup("spelunker_glowstick_sparkle");
        var mesh = new MeshInstance3D
        {
            Name = "SparkleMesh",
            Mesh = _sparkleMesh,
            MaterialOverride = _sparkleMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        sparkle.AddChild(mesh);
        main.AddChild(sparkle);
        sparkle.GlobalPosition = position;
        var tween = sparkle.CreateTween();
        tween.TweenProperty(mesh, "scale", Vector3.Zero, 0.45f)
            .SetTrans(Tween.TransitionType.Quad)
            .SetEase(Tween.EaseType.In);
        tween.TweenCallback(Callable.From(sparkle.QueueFree));
    }
}
