using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla Projectile 540 Stardust Mark (Projectile.cs SetDefaults 5455-5463,
/// AI_103 28746-28775, UpdatePosition skip 17455-17458, GetAlpha 68404-68405).
/// Stationary 20x20 marker: ai[0] increments each 60 Hz tick;
/// ai[0] &gt;= 30 fades alpha +25 and kills at &gt;= 250; negative ai[0]
/// returns; otherwise alpha -25 until &lt; 0, clamps 0 and, for the single
/// selected marker (localAI[0] = selected NPC type), spawns that NPC at
/// (Center.X, Bottom.Y) once localAI[1] == 0. Scale is ai[1].
/// </summary>
public partial class StardustMarkProjectile : Node3D
{
    public const int ProjectileNumericId = 540;
    public const float PixelWorldSize = 0.03125f;
    public const float HitboxSizePx = 20f;
    public const float MarkerHeightPx = 20f;
    public const string ProjectileSpriteName = "Projectile_540";
    public const float FadeOutStartAi0 = 30f;
    public const float FadeKillAlpha = 250f;
    public const float InitialAlpha = 255f;
    public const float AlphaStep = 25f;
    public const float MaxTickStepsPerFrame = 8f;

    public struct MarkerState
    {
        public float Ai0;
        public float Ai1Scale;
        public float Alpha;
        public float LocalAi1;
        public int TicksProcessed;
        public bool SpawnRequested;
        public bool Dead;
        public bool Hidden;
    }

    public int SpawnEnemyNpcId { get; set; }
    public string SpawnEnemyTypeId { get; set; } = string.Empty;
    public string SpawnedEnemyTypeId { get; private set; } = string.Empty;
    public int SpawnedEnemyCount { get; private set; }
    public LunarEnemy? SpawnedEnemy { get; private set; }
    public float InitialAi0 { get; set; }
    public float InitialScale { get; set; } = 1f;
    public int InitialNpcId { get; set; }
    public Vector2 PatternVelocityPx { get; set; }
    public MarkerState State { get; private set; }
    public float MarkerAi0 => State.Ai0;
    public float MarkerAi1Scale => State.Ai1Scale;
    public float MarkerAlpha => State.Alpha;
    public float MarkerLocalAi1 => State.LocalAi1;
    public int MarkerTicksProcessed => State.TicksProcessed;
    public bool MarkerSpawnRequested => State.SpawnRequested;
    public bool MarkerDead => State.Dead;

    private float _accumulator;
    private Hd2dSprite? _sprite;

    public static MarkerState StepMarkerState(MarkerState state,
        bool hasSpawnTarget)
    {
        state.SpawnRequested = false;
        state.Dead = false;
        state.TicksProcessed++;
        state.Ai0 += 1f;
        if (state.Ai0 >= FadeOutStartAi0)
        {
            state.Alpha += AlphaStep;
            if (state.Alpha >= FadeKillAlpha)
                state.Dead = true;
        }
        else
        {
            if (!(state.Ai0 >= 0f))
            {
                state.Hidden = state.Alpha >= InitialAlpha;
                return state;
            }
            state.Alpha -= AlphaStep;
            if (state.Alpha < 0f)
            {
                state.Alpha = 0f;
                if (state.LocalAi1 == 0f && hasSpawnTarget)
                {
                    state.LocalAi1 = 1f;
                    state.SpawnRequested = true;
                }
            }
        }
        state.Hidden = state.Alpha >= InitialAlpha;
        return state;
    }

    public static int NpcIdForTypeId(string typeId) => typeId switch
    {
        "StardustCellBig" => 405,
        "StardustMilkywayWeaver" => 402,
        "StardustFlowInvader" => 407,
        _ => 0,
    };

    public static float SpawnHeightPxForNpcId(int npcId) => npcId switch
    {
        405 => 44f,
        402 => 32f,
        407 => 60f,
        _ => 0f,
    };

    /// <summary>
    /// Vanilla NewNPC Bottom=(int)Center.X, (int)Bottom.Y conversion to the
    /// spawned NPC's 3D center: marker bottom is 10 px screen-down of center
    /// and the NPC center is height/2 px screen-up from its bottom.
    /// </summary>
    public static Vector3 SpawnCenterOffsetWorld(int npcId)
    {
        float heightPx = SpawnHeightPxForNpcId(npcId);
        if (heightPx <= 0f) heightPx = 32f;
        float upPx = heightPx * 0.5f - MarkerHeightPx * 0.5f;
        return Vector3.Up * (upPx * PixelWorldSize);
    }

    public static StardustMarkProjectile? Spawn(Main? main,
        Vector3 worldCenter, Vector2 patternVelocityPx, float ai0,
        float scale, string spawnEnemyTypeId)
    {
        if (main == null || !GodotObject.IsInstanceValid(main)) return null;
        var marker = new StardustMarkProjectile
        {
            Name = "StardustMark540",
            InitialAi0 = ai0,
            InitialScale = scale,
            PatternVelocityPx = patternVelocityPx,
            SpawnEnemyTypeId = spawnEnemyTypeId ?? string.Empty,
            SpawnEnemyNpcId = NpcIdForTypeId(spawnEnemyTypeId ?? string.Empty),
            InitialNpcId = NpcIdForTypeId(spawnEnemyTypeId ?? string.Empty),
        };
        marker.State = new MarkerState
        {
            Ai0 = ai0,
            Ai1Scale = scale,
            Alpha = InitialAlpha,
            Hidden = true,
        };
        main.AddChild(marker);
        marker.GlobalPosition = worldCenter;
        return marker;
    }

    public override void _Ready()
    {
        AddToGroup("stardust_mark");
        if (State.Alpha == 0f && State.Ai0 == 0f && State.Ai1Scale == 0f)
        {
            State = new MarkerState
            {
                Ai0 = InitialAi0,
                Ai1Scale = InitialScale,
                Alpha = InitialAlpha,
                Hidden = true,
            };
        }
        _sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = ProjectileSpriteName,
            TotalFrames = 1,
            IdleFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = -HitboxSizePx * PixelWorldSize * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        ApplyVisual();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (State.Dead) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        _accumulator += dt * 60f;
        int steps = Mathf.Min((int)MaxTickStepsPerFrame,
            (int)_accumulator);
        if (steps <= 0) return;
        _accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            bool hasTarget = !string.IsNullOrEmpty(SpawnEnemyTypeId);
            State = StepMarkerState(State, hasTarget);
            if (State.SpawnRequested)
                SpawnSelectedEnemy();
            if (State.Dead)
            {
                ApplyVisual();
                QueueFree();
                return;
            }
        }
        ApplyVisual();
    }

    private void ApplyVisual()
    {
        if (_sprite == null || !GodotObject.IsInstanceValid(_sprite)) return;
        _sprite.Scale = Vector3.One * Mathf.Max(0.01f, State.Ai1Scale);
        _sprite.Visible = !State.Hidden && !State.Dead;
    }

    private void SpawnSelectedEnemy()
    {
        var main = GetTree()?.CurrentScene as Main;
        var spawner = main?.SpawnManager;
        if (spawner == null) return;
        int npcId = SpawnEnemyNpcId > 0
            ? SpawnEnemyNpcId
            : NpcIdForTypeId(SpawnEnemyTypeId);
        if (npcId <= 0) return;
        string typeId = SpawnEnemyTypeId switch
        {
            "StardustCellBig" => "StardustCellBig",
            "StardustMilkywayWeaver" => "StardustMilkywayWeaver",
            "StardustFlowInvader" => "StardustFlowInvader",
            _ => string.Empty,
        };
        if (string.IsNullOrEmpty(typeId)) return;
        Vector3 spawnCenter = GlobalPosition + SpawnCenterOffsetWorld(npcId);
        var enemy = spawner.SpawnLunarEnemy(typeId, spawnCenter, "");
        if (enemy == null) return;
        SpawnedEnemy = enemy;
        SpawnedEnemyTypeId = typeId;
        SpawnedEnemyCount++;
    }

    public void AdvanceTicksForTest(int ticks)
    {
        if (State.Dead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (State.Dead) return;
            bool hasTarget = !string.IsNullOrEmpty(SpawnEnemyTypeId);
            State = StepMarkerState(State, hasTarget);
            if (State.SpawnRequested)
                SpawnSelectedEnemy();
            if (State.Dead) return;
        }
        ApplyVisual();
    }
}
