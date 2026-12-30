using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Hostile 3D boss projectile (Twins lasers/flames, Queen Bee stingers, Destroyer probes,
/// Plantera seeds, Golem fireballs, Cultist phantasmal bolts, Moon Lord projectiles).
/// Damages the target player once and bursts on terrain contact. When <see cref="SpriteName"/>
/// is set it renders the authentic vertical-sheet vanilla projectile sprite instead of a sphere.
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
        TryApplyHitBuff(player, HitBuffId, HitBuffDurationSeconds, HitBuffChance);
        TryApplyHitBuff(player, SecondaryHitBuffId, SecondaryHitBuffDurationSeconds, SecondaryHitBuffChance);
    }

    private static void TryApplyHitBuff(Player player, string buffId, float durationSeconds, float chance)
    {
        if (string.IsNullOrEmpty(buffId) || durationSeconds <= 0f || chance <= 0f) return;
        if (chance < 1f && GD.Randf() >= chance) return;
        if (buffId == "Frozen" && player.HasBuff("Frozen")) return;
        player.ApplyBuff(buffId, durationSeconds);
    }
}
