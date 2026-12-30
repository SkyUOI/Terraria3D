using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Hostile 3D boss projectile (Twins lasers/flames, Queen Bee stingers, Destroyer probes,
/// Plantera seeds, Golem fireballs, Cultist phantasmal bolts, Moon Lord projectiles).
/// Damages the target player once and bursts on terrain contact. When <see cref="SpriteName"/>
/// is set it renders the authentic vertical-sheet vanilla projectile sprite instead of a sphere.
/// SpriteName "Projectile_658"/"Projectile_657" also selects the vanilla AI_128 Sandnado
/// marker and AI_127 vertical Sandnado column state machines from Sand Elemental AI_102.
/// </summary>
public partial class BossHazardProjectile : Node3D
{
    public Vector3 Velocity { get; set; }
    public int Damage { get; set; } = 20;
    /// <summary>Damage type passed to Player.TakeDamage (Cold for Icy Merman Icewater Spit).</summary>
    public DamageType HitDamageType { get; set; } = DamageType.Contact;
    /// <summary>Guaranteed/chance on-hit debuff (vanilla Projectile.StatusPlayer style).</summary>
    public string HitBuffId { get; set; } = "";
    public float HitBuffDurationSeconds { get; set; }
    public float HitBuffChance { get; set; } = 1f;
    public string SecondaryHitBuffId { get; set; } = "";
    public float SecondaryHitBuffDurationSeconds { get; set; }
    public float SecondaryHitBuffChance { get; set; } = 1f;
    /// <summary>Spiked Jungle Slime Projectile 176 rolls the weaker poison only if the primary roll failed.</summary>
    public bool SecondaryHitBuffOnlyIfPrimaryMissed { get; set; }
    public float Radius { get; set; } = 0.35f;
    public float LifeSeconds { get; set; } = 5f;
    public Color BoltColor { get; set; } = new(1f, 0.32f, 0.22f);
    /// <summary>Banner family inherited along the parent-child spawn chain (vanilla
    /// Projectile.bannerIdToRespondTo / FindBannerToAssociateTo). Empty means untagged hazards
    /// such as traps must never receive banner damage reduction.</summary>
    public string BannerSource { get; set; } = "";
    public Player? TargetPlayer { get; set; }
    /// <summary>Host-assigned network id for multiplayer mirroring (0 = not networked).</summary>
    public long NetId { get; set; }
    /// <summary>True on clients for display-only mirrors spawned by the host snapshot/RPC.</summary>
    public bool IsNetworkProxy { get; set; }
    /// <summary>Host-side impact metadata replicated with the removal RPC (vanilla projectile hit sync).</summary>
    public bool HasImpact { get; private set; }
    public Vector3 ImpactPosition { get; private set; }
    public bool ImpactHitPlayer { get; private set; }

    public void RecordImpact(Vector3 position, bool hitPlayer)
    {
        if (HasImpact) return;
        HasImpact = true;
        ImpactPosition = position;
        ImpactHitPlayer = hitPlayer;
    }

    // Optional authentic sprite presentation (vanilla Projectile_*.png vertical strips).
    public string SpriteName { get; set; } = "";
    public int SpriteFrames { get; set; } = 1;
    public float SpritePixelWorldSize { get; set; } = 0.03f;
    public float SpriteFps { get; set; } = 8f;

    // Optional custom motion / collision controls used by Phantasmal Spheres and Moon Leech Clot.
    public float DragPerSecond { get; set; }
    /// <summary>Seconds before DragPerSecond starts (Javelin Hostile slows after 60 ticks).</summary>
    public float DragStartSeconds { get; set; }
    public bool Armed { get; set; } = true;
    public bool DisableTerrainCollision { get; set; }
    // Optional homing used by the Martian Saucer missile (Projectile 448).
    public float HomingDelaySeconds { get; set; }
    public float HomingTurnRatePerSecond { get; set; }
    public float HomingTargetSpeed { get; set; }
    /// <summary>Optional minimum target distance before homing applies (vanilla Projectile 575 uses 40 px).</summary>
    public float HomingMinDistance { get; set; }
    /// <summary>When true runs the vanilla Projectile 538 (Stardust Twinkle) AI_014 fade/grow path.</summary>
    public bool VanillaProjectile538 { get; set; }
    public float Vanilla538Ai0 => _vanilla538Ai0;
    public float Vanilla538Alpha => _vanilla538Alpha;
    /// <summary>Optional downward acceleration in units/s^2 (Flying Dutchman cannonballs).</summary>
    public float ArcGravity { get; set; }
    /// <summary>Seconds before ArcGravity starts (Wooden Arrow Hostile after 20 ticks).</summary>
    public float ArcGravityDelaySeconds { get; set; }
    /// <summary>Per-tick velocity multiplier during the optional speed-growth window (Demon Sickle 1.06).</summary>
    public float SpeedGrowthFactorPerTick { get; set; } = 1f;
    public float SpeedGrowthStartSeconds { get; set; }
    public float SpeedGrowthEndSeconds { get; set; } = float.PositiveInfinity;

    // Vanilla Duke Fishron Sharknado (Projectile 384/our 385) and Cthulhunado (386)
    // AI_64 minion chain: spawns Sharkron / Sharkron2 using the AI_071 state machine.
    public int DukeTornadoKind { get; private set; }
    public DukeTornadoState DukeTornadoSnapshot => _dukeTornadoState;
    public int DukeTornadoAi0 => _dukeTornadoState.Ai0;
    public int DukeTornadoAi1 => _dukeTornadoState.Ai1;
    public int DukeTornadoTicksProcessed { get; private set; }
    public int DukeTornadoMinionsSpawned { get; private set; }

    public struct DukeTornadoState
    {
        public int Kind; // 1 = Sharknado, 2 = Cthulhunado
        public int Ai0;
        public int Ai1;
        public int SpawnedMinionCount;
        public bool SpawnMinionThisTick;
        public float MinionWidthPx;
        public float MinionVerticalOffsetPx;
    }

    private DukeTornadoState _dukeTornadoState;
    private readonly PhysicsRayQueryParameters3D _rayQuery = new() { CollisionMask = uint.MaxValue };
    private readonly Godot.Collections.Array<Rid> _excludeRids = new();
    private float _dukeTornadoAccumulator;

    /// <summary>One fixed 60 Hz tick of vanilla Projectile AI_64's 384/386 child chain.</summary>
    public static DukeTornadoState StepDukeTornadoState(DukeTornadoState state)
    {
        state.SpawnMinionThisTick = false;
        if (state.Kind is not (1 or 2) || state.Ai1 <= 0) return state;
        if (state.Ai0 > 0)
            state.Ai0--;
        if (state.Ai0 == 1)
        {
            bool cthulhu = state.Kind == 2;
            int num506 = cthulhu ? 16 : 10;
            int num507 = cthulhu ? 16 : 15;
            float num508 = cthulhu ? 1.5f : 1f;
            int total = num506 + num507;
            float parentScale = (total - state.Ai1) * num508 / total;
            int divisor = cthulhu ? 2 : 4;
            if (state.Ai1 % divisor == 0)
            {
                int childAi1 = state.Ai1 - 1;
                float childScale = (total - childAi1) * num508 / total;
                state.SpawnMinionThisTick = true;
                state.MinionWidthPx = 150f * parentScale;
                state.MinionVerticalOffsetPx =
                    42f * parentScale * 0.5f + 42f * childScale * 0.5f - 2f;
                state.SpawnedMinionCount++;
            }
            state.Ai1 -= 1;
            state.Ai0 = state.Ai1 > 0 ? 10 : 0;
        }
        return state;
    }

    public void ConfigureDukeTornado(int kind, int initialAi0, int initialAi1)
    {
        DukeTornadoKind = kind is 1 or 2 ? kind : 0;
        _dukeTornadoState = new DukeTornadoState
        {
            Kind = DukeTornadoKind,
            Ai0 = initialAi0,
            Ai1 = initialAi1,
        };
        _dukeTornadoAccumulator = 0f;
        DukeTornadoTicksProcessed = 0;
        DukeTornadoMinionsSpawned = 0;
    }

    private void StepDukeTornadoRuntimeTicks(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (_dukeTornadoState.Ai1 <= 0) break;
            _dukeTornadoState = StepDukeTornadoState(_dukeTornadoState);
            DukeTornadoTicksProcessed++;
            if (_dukeTornadoState.SpawnMinionThisTick)
                SpawnDukeTornadoMinion();
        }
    }

    public void AdvanceDukeTornadoForTest(int ticks)
    {
        if (DukeTornadoKind <= 0) return;
        StepDukeTornadoRuntimeTicks(Mathf.Max(0, ticks));
    }

    private void SpawnDukeTornadoMinion()
    {
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null || main.Network?.IsClient == true) return;
        string typeId = _dukeTornadoState.Kind == 2 ? "Sharkron2" : "Sharkron";
        Vector3 spawnPos = GlobalPosition + Vector3.Up *
            (_dukeTornadoState.MinionVerticalOffsetPx * entities.enemies.Enemy.SharkronPixel);
        var before = new HashSet<ulong>();
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            if (node is entities.enemies.Enemy existing)
                before.Add(existing.GetInstanceId());
        spawner.SpawnMinion(typeId, spawnPos);
        entities.enemies.Enemy? spawned = null;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is entities.enemies.Enemy candidate && candidate.TypeId == typeId &&
                !before.Contains(candidate.GetInstanceId()))
            {
                spawned = candidate;
                break;
            }
        }
        if (spawned == null) return;
        float ai3 = _dukeTornadoState.Kind == 2 ? -1.5f : 0f;
        // Vanilla 384/386 carry effectively zero velocity when spawning 372/373
        // (Projectile 385 carried the travel motion), so children start stationary.
        spawned.ConfigureSharkronSpawnContext(_dukeTornadoState.MinionWidthPx, ai3, Vector3.Zero);
        DukeTornadoMinionsSpawned++;
    }

    internal static Vector3 ApplySpeedGrowthForFrame(Vector3 velocity, float factorPerTick, float dt) =>
        factorPerTick == 1f ? velocity : velocity * Mathf.Pow(factorPerTick, dt * 60f);

    private bool _sandnadoMarker;
    private bool _sandnadoColumn;
    private SandnadoProjectileState.MarkerState _sandnadoMarkerState;
    private SandnadoProjectileState.SandnadoState _sandnadoColumnState;
    private float _sandnadoAccumulator;
    private bool _sandnadoMarkerSnapped;
    private bool _sandnadoColumnLayoutReady;
    private float _sandnadoColumnMinY;
    private float _sandnadoColumnMaxY;
    private float _sandnadoColumnWidthWorld;
    private float _sandnadoColumnHeightWorld;
    private float _sandnadoVisualPhase;
    private readonly List<SandnadoLayerVisual> _sandnadoLayers = new();

    private sealed class SandnadoLayerVisual
    {
        public required MeshInstance3D Mesh;
        public required StandardMaterial3D Material;
        public float VerticalT;
    }

    public bool IsSandnadoMarker => _sandnadoMarker;
    public bool IsSandnadoColumn => _sandnadoColumn;
    public int SandnadoMarkerTicks => _sandnadoMarkerState.Ticks;
    public int SandnadoColumnTicks => _sandnadoColumnState.Ticks;
    public int SandnadoColumnDamage => Damage;
    public float SandnadoColumnWidthWorld => _sandnadoColumnWidthWorld;
    public float SandnadoColumnHeightWorld => _sandnadoColumnHeightWorld;
    public float SandnadoColumnMinY => _sandnadoColumnMinY;
    public float SandnadoColumnMaxY => _sandnadoColumnMaxY;
    public bool SandnadoColumnLayoutReady => _sandnadoColumnLayoutReady;

    private float _age;
    private float _vanilla538Accumulator;
    private float _vanilla538Ai0;
    private float _vanilla538Alpha = 255f;
    private OmniLight3D? _light;
    private Hd2dSprite? _sprite;
    private Node3D? _model3d;

    public override void _Ready()
    {
        AddToGroup("boss_projectile");
        if (!string.IsNullOrEmpty(SpriteName))
        {
            var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, Mathf.Max(1, SpriteFrames));
            if (frames.Length > 0)
            {
                int count = Mathf.Min(frames.Length, Mathf.Max(1, SpriteFrames));
                _sprite = new Hd2dSprite
                {
                    Name = "HazardSprite",
                    SpriteName = SpriteName,
                    TotalFrames = count,
                    IdleFrame = 0,
                    WalkStartFrame = 0,
                    WalkFrameCount = count > 1 ? count : 0,
                    AnimationFps = SpriteFps,
                    PixelWorldSize = SpritePixelWorldSize,
                    BottomOffsetY = -frames[0].Height * SpritePixelWorldSize * 0.5f,
                    AlwaysAnimate = count > 1,
                };
                AddChild(_sprite);
                string? npcModel = entities.enemies.EnemyModel3D.ResolveNpcSpriteToModelId(SpriteName);
                if (!string.IsNullOrEmpty(npcModel))
                    _model3d = entities.enemies.EnemyModel3D.TryAttachCenteredModel(_sprite, npcModel);
            }
        }
        if (_sprite == null)
        {
            AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = Radius, Height = Radius * 2f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = BoltColor,
                    EmissionEnabled = true,
                    Emission = BoltColor,
                    EmissionEnergyMultiplier = 2.8f,
                    Roughness = 0.2f,
                },
            });
        }
        _light = new OmniLight3D
        {
            LightColor = BoltColor,
            LightEnergy = _sprite != null ? 1.35f : 1.6f,
            OmniRange = 4.0f + Radius * 2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
        if (SpriteName == "Projectile_658")
            ConfigureSandnadoMarker();
        else if (SpriteName == "Projectile_657")
            ConfigureSandnadoColumn();
    }

    private void ConfigureSandnadoMarker()
    {
        _sandnadoMarker = true;
        _sandnadoColumn = false;
        _sandnadoMarkerState = default;
        _sandnadoAccumulator = 0f;
        _sandnadoMarkerSnapped = false;
        Armed = false;
        DisableTerrainCollision = true;
        Velocity = Vector3.Zero;
        Damage = 0;
        LifeSeconds = SandnadoProjectileState.MarkerDurationSeconds;
        BoltColor = new Color(0.96f, 0.82f, 0.43f);
        if (_sprite != null)
        {
            _sprite.Visible = false;
        }
        if (_light != null)
        {
            _light.LightColor = BoltColor;
            _light.LightEnergy = 0f;
            _light.OmniRange = 4.5f;
        }
    }

    private void ConfigureSandnadoColumn()
    {
        _sandnadoMarker = false;
        _sandnadoColumn = true;
        _sandnadoColumnState = default;
        _sandnadoAccumulator = 0f;
        _sandnadoColumnLayoutReady = false;
        Armed = false;
        DisableTerrainCollision = true;
        Velocity = Vector3.Zero;
        LifeSeconds = SandnadoProjectileState.SandnadoDurationSeconds;
        BoltColor = new Color(0.84f, 0.72f, 0.39f);
        if (_sprite != null)
            _sprite.Visible = false;
        if (_light != null)
        {
            _light.LightColor = BoltColor;
            _light.LightEnergy = 1.2f;
            _light.OmniRange = 9f;
        }
    }

    private void SnapSandnadoMarkerToCellCenter()
    {
        Vector3I cell = FluidSystem.WorldToCell(GlobalPosition);
        float cellSize = FluidSystem.CellSize;
        GlobalPosition = new Vector3(
            (cell.X + 0.5f) * cellSize,
            (cell.Y + 0.5f) * cellSize,
            (cell.Z + 0.5f) * cellSize);
    }

    private bool SandnadoCellSolid(VoxelTool tool, int cellX, int row, int cellZ)
    {
        int model = (int)tool.GetVoxel(new Vector3I(cellX, -row, cellZ));
        return model > 0 && Blocks.IsSolidModel(model);
    }

    private void SandnadoExpandVertically(VoxelTool tool, int cellX, int cellZ,
        int startRow, int maxExpandUp, int maxExpandDown,
        out int topRow, out int bottomRow)
    {
        topRow = startRow;
        bottomRow = startRow;
        for (int i = 0; i < maxExpandUp; i++)
        {
            if (SandnadoCellSolid(tool, cellX, topRow, cellZ))
                break;
            topRow--;
        }
        for (int i = 0; i < maxExpandDown; i++)
        {
            if (SandnadoCellSolid(tool, cellX, bottomRow, cellZ))
                break;
            bottomRow++;
        }
    }

    private void InitializeSandnadoColumnLayout()
    {
        _sandnadoColumnLayoutReady = true;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        float cellSize = FluidSystem.CellSize;
        Vector3I centerCell = FluidSystem.WorldToCell(GlobalPosition);
        int topRow;
        int bottomRow;
        if (main?.Terrain != null)
        {
            using var tool = main.Terrain.GetVoxelTool();
            int centerRow = -centerCell.Y;
            SandnadoExpandVertically(tool, centerCell.X, centerCell.Z,
                centerRow, 15, 15, out topRow, out bottomRow);
        }
        else
        {
            int centerRow = -centerCell.Y;
            topRow = centerRow - 15;
            bottomRow = centerRow + 15;
        }
        topRow++;
        bottomRow--;
        if (bottomRow <= topRow)
            bottomRow = topRow + 1;
        float topWorldY = (-topRow + 0.5f) * cellSize;
        float bottomWorldY = (-bottomRow + 0.5f) * cellSize;
        _sandnadoColumnMinY = Mathf.Min(topWorldY, bottomWorldY);
        _sandnadoColumnMaxY = Mathf.Max(topWorldY, bottomWorldY);
        _sandnadoColumnHeightWorld = _sandnadoColumnMaxY - _sandnadoColumnMinY;
        _sandnadoColumnWidthWorld = _sandnadoColumnHeightWorld * 0.13f;
        float centerY = (_sandnadoColumnMinY + _sandnadoColumnMaxY) * 0.5f;
        GlobalPosition = new Vector3(
            (centerCell.X + 0.5f) * cellSize,
            centerY,
            (centerCell.Z + 0.5f) * cellSize);
        _sandnadoColumnMinY = centerY - _sandnadoColumnHeightWorld * 0.5f;
        _sandnadoColumnMaxY = centerY + _sandnadoColumnHeightWorld * 0.5f;
        BuildSandnadoColumnVisuals();
    }

    private void BuildSandnadoColumnVisuals()
    {
        foreach (var old in _sandnadoLayers)
        {
            if (GodotObject.IsInstanceValid(old.Mesh))
                old.Mesh.QueueFree();
        }
        _sandnadoLayers.Clear();
        if (_light != null)
            _light.OmniRange = Mathf.Max(5f, _sandnadoColumnHeightWorld * 0.65f);
        int layers = Mathf.Clamp(
            Mathf.CeilToInt(_sandnadoColumnHeightWorld / 0.42f), 6, 32);
        const float layerPixel = 0.03125f;
        float spriteWorldSize = 60f * layerPixel;
        Texture2D? tornadoTexture = LocalAssets.Image("Projectile_657");
        for (int i = 0; i < layers; i++)
        {
            float t = (i + 0.5f) / layers;
            float y = -_sandnadoColumnHeightWorld * 0.5f +
                t * _sandnadoColumnHeightWorld;
            var material = new StandardMaterial3D
            {
                AlbedoTexture = tornadoTexture,
                AlbedoColor = new Color(1.0f, 0.76f, 0.30f, 0f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
            var mesh = new MeshInstance3D
            {
                Name = $"SandnadoLayer_{i}",
                Mesh = new QuadMesh { Size = new Vector2(spriteWorldSize, spriteWorldSize) },
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(0f, y, 0f),
                Scale = Vector3.One * 0.85f,
                Visible = false,
            };
            AddChild(mesh);
            _sandnadoLayers.Add(new SandnadoLayerVisual
            {
                Mesh = mesh,
                Material = material,
                VerticalT = t,
            });
        }
    }

    private void StepSandnadoMarkerTick()
    {
        if (!_sandnadoMarkerSnapped)
        {
            _sandnadoMarkerSnapped = true;
            SnapSandnadoMarkerToCellCenter();
        }
        _sandnadoMarkerState = SandnadoProjectileState.StepMarker(
            _sandnadoMarkerState);
        float opacity = SandnadoProjectileState.MarkerOpacity(
            _sandnadoMarkerState.Ticks);
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Visible = opacity > 0.015f && !_sandnadoMarkerState.Finished;
            _sprite.Scale = Vector3.One * (0.85f + opacity * 0.25f);
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.LightEnergy = opacity * 1.8f;
            _light.OmniRange = 3.5f;
        }
        if (_sandnadoMarkerState.SpawnColumn)
            SpawnSandnadoColumnChild();
        if (_sandnadoMarkerState.Finished)
        {
            RecordImpact(GlobalPosition, false);
            QueueFree();
        }
    }

    private void SpawnSandnadoColumnChild()
    {
        if (IsNetworkProxy) return;
        var main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        var spawner = main?.SpawnManager;
        if (main == null || spawner == null || main.Network?.IsClient == true)
            return;
        int columnDamage = SandnadoProjectileState.ColumnDamage(
            main.IsExpertOrMaster);
        spawner.SpawnHostileProjectile(
            GlobalPosition, Vector3.Zero, BoltColor, columnDamage,
            Mathf.Max(0.75f, _sandnadoColumnWidthWorld * 0.5f),
            SandnadoProjectileState.SandnadoDurationSeconds,
            TargetPlayer, "Projectile_657", 1,
            SandnadoProjectileState.SnapPixelSize, 1f, true,
            BannerSource, this);
    }

    private void StepSandnadoColumnTick()
    {
        if (!_sandnadoColumnLayoutReady)
            InitializeSandnadoColumnLayout();
        _sandnadoColumnState = SandnadoProjectileState.StepSandnado(
            _sandnadoColumnState);
        float opacity = SandnadoProjectileState.SandnadoOpacity(
            _sandnadoColumnState.Ticks);
        UpdateSandnadoColumnVisuals(opacity);
        ApplySandnadoColumnDamage();
        if (_sandnadoColumnState.Finished)
        {
            RecordImpact(GlobalPosition, false);
            QueueFree();
        }
    }

    private void UpdateSandnadoColumnVisuals(float opacity)
    {
        _sandnadoVisualPhase += 0.17f;
        float radius = _sandnadoColumnWidthWorld * 0.16f + 0.05f;
        int count = _sandnadoLayers.Count;
        for (int i = 0; i < count; i++)
        {
            var layer = _sandnadoLayers[i];
            if (!GodotObject.IsInstanceValid(layer.Mesh)) continue;
            float t = layer.VerticalT;
            float y = -_sandnadoColumnHeightWorld * 0.5f +
                t * _sandnadoColumnHeightWorld;
            float angle = _sandnadoVisualPhase + i * 0.85f;
            float taper = 1f - Mathf.Abs(t - 0.5f) * 0.55f;
            layer.Mesh.Position = new Vector3(
                Mathf.Cos(angle) * radius * taper, y,
                Mathf.Sin(angle) * radius * taper);
            float profile = t <= 0.5f ? t * 2f : 2f - t * 2f;
            float scale = 0.85f + (t - 0.15f) * 0.4f;
            layer.Mesh.Scale = Vector3.One * Mathf.Clamp(scale, 0.75f, 1.25f);
            float layerOpacity = (0.35f + 0.65f * profile) * opacity;
            layer.Material.AlbedoColor = new Color(
                1.0f, 0.76f, 0.30f, layerOpacity);
            layer.Mesh.Visible = opacity > 0.02f;
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.LightEnergy = 1.3f * opacity;
    }

    private void ApplySandnadoColumnDamage()
    {
        if (IsNetworkProxy || Damage <= 0 || TargetPlayer == null ||
            !GodotObject.IsInstanceValid(TargetPlayer) || TargetPlayer.IsDead)
            return;
        Vector3 playerCenter = TargetPlayer.GlobalPosition + Vector3.Up * 0.8f;
        if (playerCenter.Y < _sandnadoColumnMinY ||
            playerCenter.Y > _sandnadoColumnMaxY)
            return;
        Vector2 horizontal = new(
            playerCenter.X - GlobalPosition.X,
            playerCenter.Z - GlobalPosition.Z);
        float hitRadius = _sandnadoColumnWidthWorld * 0.5f + 0.35f;
        if (horizontal.LengthSquared() > hitRadius * hitRadius) return;
        Vector3 knockback = horizontal.LengthSquared() > 0.0001f
            ? new Vector3(horizontal.X, 0f, horizontal.Y).Normalized()
            : Vector3.Right;
        TargetPlayer.TakeDamage(
            TargetPlayer.BannerDamage(BannerSource, Damage, incoming: true),
            knockback, SandnadoProjectileState.Knockback, DamageType.Contact);
    }

    /// <summary>Deterministic test hook: advance AI_127/128 ticks directly.</summary>
    public void AdvanceSandnadoForTest(int ticks)
    {
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion()) return;
            if (_sandnadoMarker)
                StepSandnadoMarkerTick();
            else if (_sandnadoColumn)
                StepSandnadoColumnTick();
            else
                return;
        }
    }

    /// <summary>Resolve the banner family from a vanilla-style parent source: child projectiles
    /// inherit their parent projectile's family, and projectiles fired by an entity use its TypeId.</summary>
    public static string InheritBannerSource(Node? source, string explicitSource = "")
    {
        if (!string.IsNullOrEmpty(explicitSource)) return explicitSource;
        return source switch
        {
            BossHazardProjectile projectile => projectile.BannerSource,
            Entity entity => entity.TypeId,
            _ => string.Empty,
        };
    }

    /// <summary>Spawn a secondary hostile projectile that inherits this projectile's banner family.</summary>
    public BossHazardProjectile? SpawnChild(Vector3 origin, Vector3 velocity, Color color, int damage,
        float radius = 0.35f, float lifeSeconds = 5f, string spriteName = "", int spriteFrames = 1,
        float spritePixel = 0.03f, float spriteFps = 8f, bool disableTerrainCollision = false)
    {
        Main? main = GetTree()?.CurrentScene as Main ?? TargetPlayer?.MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        return main.SpawnManager?.SpawnHostileProjectile(origin, velocity, color, damage, radius, lifeSeconds,
            TargetPlayer, spriteName, spriteFrames, spritePixel, spriteFps, disableTerrainCollision,
            BannerSource, this);
    }

    public override void _ExitTree()
    {
        base._ExitTree();
        if (!IsNetworkProxy && NetId > 0 && GetTree()?.CurrentScene is Main main)
            main.Network?.NotifyBossProjectileRemoved(this);
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_sandnadoMarker || _sandnadoColumn)
        {
            _sandnadoAccumulator += dt * 60f;
            int steps = (int)_sandnadoAccumulator;
            if (steps <= 0) return;
            _sandnadoAccumulator -= steps;
            if (steps > 10) steps = 10;
            for (int i = 0; i < steps; i++)
            {
                if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
                    return;
                if (_sandnadoMarker)
                    StepSandnadoMarkerTick();
                else if (_sandnadoColumn)
                    StepSandnadoColumnTick();
            }
            return;
        }
        _age += dt;
        if (_age >= LifeSeconds)
        {
            RecordImpact(GlobalPosition, false);
            QueueFree();
            return;
        }
        if (DukeTornadoKind > 0 && _dukeTornadoState.Ai1 > 0)
        {
            _dukeTornadoAccumulator += dt * 60f;
            int steps = (int)_dukeTornadoAccumulator;
            if (steps > 0)
            {
                _dukeTornadoAccumulator -= steps;
                if (steps > 10) steps = 10;
                StepDukeTornadoRuntimeTicks(steps);
            }
        }
        if (VanillaProjectile538 && !StepVanillaProjectile538(dt))
            return;
        if (ArcGravity > 0f && _age >= ArcGravityDelaySeconds)
            Velocity += Vector3.Down * ArcGravity * dt;
        if (DragPerSecond > 0f && _age >= DragStartSeconds)
            Velocity *= Mathf.Exp(-DragPerSecond * dt);
        if (SpeedGrowthFactorPerTick != 1f &&
            _age >= SpeedGrowthStartSeconds && _age < SpeedGrowthEndSeconds)
            Velocity = ApplySpeedGrowthForFrame(Velocity, SpeedGrowthFactorPerTick, dt);
        if (HomingTurnRatePerSecond > 0f && _age >= HomingDelaySeconds && TargetPlayer != null &&
            GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 targetPoint = TargetPlayer.GlobalPosition + Vector3.Up * 0.75f;
            Vector3 toTarget = targetPoint - GlobalPosition;
            if (toTarget.LengthSquared() > 0.0001f &&
                (HomingMinDistance <= 0f || toTarget.Length() > HomingMinDistance))
            {
                float speed = HomingTargetSpeed > 0f ? HomingTargetSpeed : Velocity.Length();
                Vector3 desired = toTarget.Normalized() * speed;
                Velocity = Velocity.Lerp(desired, Mathf.Clamp(HomingTurnRatePerSecond * dt, 0f, 1f));
            }
        }
        Vector3 next = GlobalPosition + Velocity * dt;

        // Terrain collision (avoid passing through solid voxels): use short physics ray on layer 1.
        if (!DisableTerrainCollision)
        {
            var space = GetWorld3D()?.DirectSpaceState;
            if (space != null)
            {
                _excludeRids.Clear();
                if (TargetPlayer != null) _excludeRids.Add(TargetPlayer.GetRid());
                _rayQuery.From = GlobalPosition;
                _rayQuery.To = next;
                _rayQuery.Exclude = _excludeRids;
                var hit = space.IntersectRay(_rayQuery);
                if (hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity)
                {
                    RecordImpact(next, false);
                    QueueFree();
                    return;
                }
            }
        }
        GlobalPosition = next;
        if (_model3d != null && GodotObject.IsInstanceValid(_model3d))
            _model3d.RotateY(dt * 2.2f);

        if (Armed && TargetPlayer != null && GodotObject.IsInstanceValid(TargetPlayer) && !TargetPlayer.IsDead)
        {
            Vector3 center = TargetPlayer.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= Radius + 0.75f)
            {
                Vector3 dir = Velocity.LengthSquared() > 0.01f ? Velocity.Normalized() : Vector3.Forward;
                if (Damage > 0)
                    TargetPlayer.TakeDamage(TargetPlayer.BannerDamage(BannerSource, Damage, incoming: true),
                        dir, 3.5f, HitDamageType);
                if (!TargetPlayer.IsDead)
                    ApplyHitBuffs(TargetPlayer);
                RecordImpact(GlobalPosition, true);
                QueueFree();
            }
        }
    }

    /// <summary>Vanilla Projectile 538 AI_014 branch: tick-based grow/fade and gravity.</summary>
    private bool StepVanillaProjectile538(float dt)
    {
        _vanilla538Accumulator += dt * 60f;
        int steps = (int)_vanilla538Accumulator;
        if (steps <= 0) return true;
        _vanilla538Accumulator -= steps;
        if (steps > 8) steps = 8;
        float pixel = SpritePixelWorldSize > 0f ? SpritePixelWorldSize : 0.03125f;
        float gravityPerTick = 0.1f * pixel * 60f;
        for (int i = 0; i < steps; i++)
        {
            _vanilla538Ai0 += 1f;
            if (_vanilla538Ai0 > 60f || Velocity.Y <= 0f)
            {
                _vanilla538Alpha += 6f;
                Velocity *= 0.5f;
                if (_vanilla538Alpha >= 255f && _vanilla538Ai0 > 5f)
                {
                    RecordImpact(GlobalPosition, false);
                    QueueFree();
                    return false;
                }
            }
            else if (_vanilla538Ai0 > 5f)
            {
                Velocity += Vector3.Down * gravityPerTick;
                Velocity = new Vector3(Velocity.X * 1.025f, Velocity.Y, Velocity.Z * 1.025f);
                _vanilla538Alpha -= 23f;
                if (_vanilla538Alpha < 0f) _vanilla538Alpha = 0f;
                float scale = 0.8f * (255f - _vanilla538Alpha) / 255f;
                if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
                    _sprite.Scale = Vector3.One * scale;
            }
        }
        return true;
    }

    private void ApplyHitBuffs(Player player)
    {
        bool primaryApplied = TryApplyHitBuff(player, HitBuffId, HitBuffDurationSeconds, HitBuffChance);
        if (!SecondaryHitBuffOnlyIfPrimaryMissed || !primaryApplied)
            TryApplyHitBuff(player, SecondaryHitBuffId, SecondaryHitBuffDurationSeconds,
                SecondaryHitBuffChance);
    }

    private static bool TryApplyHitBuff(Player player, string buffId, float durationSeconds, float chance)
    {
        if (string.IsNullOrEmpty(buffId) || durationSeconds <= 0f || chance <= 0f) return false;
        if (chance < 1f && GD.Randf() >= chance) return false;
        if (buffId == "Frozen" && player.HasBuff("Frozen")) return false;
        player.ApplyBuff(buffId, durationSeconds);
        return true;
    }
}
