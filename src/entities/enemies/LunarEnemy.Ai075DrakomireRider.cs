using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_075 Drakomire Rider 416 runtime (SetDefaults 12926-12934:
/// 800 HP / 28 DEF / 80 DMG / knockBackResist .2, 18x40, aiStyle 75;
/// AI_075 generic mount framework 29963-30456, 416 branch 29983-30020 and
/// mount finalization 30285-30330; Transform(518) at 30456).
/// First tick spawns the Drakomire 415 mount at its center, stores the
/// mount runtime id in ai[0], pins itself at the mount center plus
/// (-mount.spriteDirection*10, +30 up) px with zero velocity and inherits
/// spriteDirection/direction. Without a valid active 415 mount it transforms
/// into Solar Drakanian 518, preserving the vanilla life ratio
/// oldLife * 1000 / 800 (minimum 1).
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi075MountNpcId = 415;
    public const int LunarAi075TransformTargetNpcId = 518;
    public const float LunarAi075BaseKnockbackResist = 0.2f;
    public const float LunarAi075MountBackOffsetPx = 10f;
    public const float LunarAi075MountUpOffsetPx = 30f;
    public const int LunarAi075DiscourageDespawnTicks = 60;

    public struct LunarAi075State
    {
        public float LocalAi0;
        public float Ai0;
        public bool SpawnMountRequested;
        public bool MountedThisTick;
        public bool TransformRequested;
        public int MountFacingSign;
        public int SpriteDirection;
    }

    public struct LunarAi075Context
    {
        public bool IsClient;
        public bool MountExists;
        public int MountType;
        public int MountRuntimeId;
        public int SpawnedMountRuntimeId;
        public int SpawnedMountType;
        public int MountFacingSign;
    }

    /// <summary>
    /// Pure vanilla AI_075 416 branch (NPC.cs 29983-30020 / 30285-30456):
    /// localAI0 0 -> spawn 415 and set ai0; then mount if the active 415
    /// matches ai0, otherwise Transform(518). Every mounted tick discourages
    /// despawn for 60 ticks, zeroes velocity and snaps to the mount offset.
    /// </summary>
    public static LunarAi075State StepLunarAi075State(
        LunarAi075State state, in LunarAi075Context ctx)
    {
        state.SpawnMountRequested = false;
        state.MountedThisTick = false;
        state.TransformRequested = false;

        if (state.LocalAi0 == 0f && !ctx.IsClient)
        {
            state.LocalAi0 = 1f;
            state.SpawnMountRequested = true;
            if (ctx.SpawnedMountType == LunarAi075MountNpcId)
                state.Ai0 = ctx.SpawnedMountRuntimeId;
        }

        bool mountMatches = ctx.MountExists &&
            ctx.MountType == LunarAi075MountNpcId &&
            ctx.MountRuntimeId == (int)state.Ai0;
        if (mountMatches)
        {
            state.MountedThisTick = true;
            int facing = ctx.MountFacingSign == 0
                ? state.MountFacingSign
                : (ctx.MountFacingSign < 0 ? -1 : 1);
            state.MountFacingSign = facing;
            state.SpriteDirection = facing;
            return state;
        }

        state.TransformRequested = true;
        return state;
    }

    /// <summary>
    /// Vanilla NPC.cs 30303-30309 mount snap converted to 3D: the rider center
    /// is pinned to mount center + (-spriteDirection*10, screen-up 30) px.
    /// 2D horizontal offset is mapped along -mount heading (behind the mount)
    /// and screen-up maps to +Godot Y.
    /// </summary>
    public static Vector3 LunarAi075MountOffsetPx(Vector3 mountHeading)
    {
        Vector3 horizontal = new(mountHeading.X, 0f, mountHeading.Z);
        if (horizontal.LengthSquared() <= 0.000001f)
            horizontal = Vector3.Right;
        horizontal = horizontal.Normalized();
        return -horizontal * LunarAi075MountBackOffsetPx +
            Vector3.Up * LunarAi075MountUpOffsetPx;
    }

    /// <summary>
    /// Vanilla NPC.Transform(518): SetDefaults changes lifeMax 800 -> 1000 and
    /// life becomes oldLife * newLifeMax / oldLifeMax with integer division,
    /// clamped to at least 1.
    /// </summary>
    public static int ResolveLunarAi075TransformLife(int oldLife,
        int oldMaxLife, int newMaxLife)
    {
        if (oldMaxLife <= 0 || newMaxLife <= 0) return 1;
        int scaled = (int)((long)oldLife * newMaxLife / oldMaxLife);
        return Mathf.Max(1, scaled);
    }

    private bool _lunarAi075Active;
    private LunarAi075State _lunarAi075State;
    private float _lunarAi075Accumulator;
    private LunarEnemy? _lunarAi075Mount;
    private bool _lunarAi075Mounted;
    private int _lunarAi075MountSpawns;
    private int _lunarAi075Transforms;
    private int _lunarAi075DiscourageDespawnTicks;
    private Vector3 _lunarAi075LastMountOffsetPx;

    public bool IsLunarAi075DrakomireRider => _lunarAi075Active;
    public float LunarAi075LocalAi0 => _lunarAi075State.LocalAi0;
    public float LunarAi075MountId => _lunarAi075State.Ai0;
    public int LunarAi075SpriteDirection => _lunarAi075State.SpriteDirection;
    public bool LunarAi075Mounted => _lunarAi075Mounted;
    public bool LunarAi075MountedThisTick => _lunarAi075State.MountedThisTick;
    public bool LunarAi075Transformed => _lunarAi075Transforms > 0;
    public int LunarAi075MountSpawns => _lunarAi075MountSpawns;
    public int LunarAi075Transforms => _lunarAi075Transforms;
    public int LunarAi075DiscourageDespawnRemaining =>
        _lunarAi075DiscourageDespawnTicks;
    public Vector3 LunarAi075LastMountOffsetPx =>
        _lunarAi075LastMountOffsetPx;
    public LunarEnemy? LunarAi075Mount => _lunarAi075Mount;

    private void ConfigureLunarAi075DrakomireRider()
    {
        _lunarAi075Active = TypeId is "SolarDrakomireRider" or
            "LunarEnemy_416";
        if (!_lunarAi075Active) return;
        EnsureLunarNpcRuntimeId();
        IsFlying = false;
        CollisionMask = 1;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        SyncLunarAi075Knockback(main);
        _lunarAi075State = new LunarAi075State
        {
            MountFacingSign = 1,
            SpriteDirection = 1,
        };
        _lunarAi075Accumulator = 0f;
        _lunarAi075Mount = null;
        _lunarAi075Mounted = false;
        _lunarAi075MountSpawns = 0;
        _lunarAi075Transforms = 0;
        _lunarAi075DiscourageDespawnTicks = 0;
        _lunarAi075LastMountOffsetPx = Vector3.Zero;
    }

    private void SyncLunarAi075Knockback(Main? main)
    {
        if (Health == null) return;
        float difficultyMult = main?.WorldDifficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        float resist = LunarAi075BaseKnockbackResist * difficultyMult;
        Health.KnockbackResistance = 1f - resist;
    }

    private bool TryTickLunarAi075DrakomireRider(float dt)
    {
        if (!_lunarAi075Active || IsDead) return false;
        if (dt <= 0f) return true;
        _lunarAi075Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi075Accumulator);
        if (steps <= 0) return true;
        _lunarAi075Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || !_lunarAi075Active || IsQueuedForDeletion())
                return !_lunarAi075Active ? false : true;
            StepLunarAi075RuntimeTick();
        }
        return true;
    }

    private void StepLunarAi075RuntimeTick()
    {
        var main = GetTree()?.CurrentScene as Main;
        bool isClient = main?.Network?.IsClient == true;

        // Vanilla first tick: localAI[0] == 0 && netMode != 1 -> NewNPC(415).
        if (_lunarAi075State.LocalAi0 == 0f && !isClient)
        {
            _lunarAi075State.LocalAi0 = 1f;
            SpawnLunarAi075Mount(main);
        }

        LunarEnemy? mount = FindLunarAi075Mount();
        if (mount != null && !GodotObject.IsInstanceValid(mount))
            mount = null;
        if (mount != null && (mount.IsDead || mount.IsQueuedForDeletion() ||
            mount.TypeId != "SolarDrakomire"))
            mount = null;
        _lunarAi075Mount = mount;

        var ctx = new LunarAi075Context
        {
            IsClient = isClient,
            MountExists = mount != null,
            MountType = mount != null ? LunarAi075MountNpcId : 0,
            MountRuntimeId = mount?.LunarNpcRuntimeId ?? 0,
            SpawnedMountRuntimeId = mount?.LunarNpcRuntimeId ?? 0,
            SpawnedMountType = mount != null ? LunarAi075MountNpcId : 0,
            MountFacingSign = mount?.LunarAi003DrakomireFacingSign ?? 0,
        };
        _lunarAi075State = StepLunarAi075State(_lunarAi075State, in ctx);

        if (_lunarAi075State.MountedThisTick && mount != null &&
            GodotObject.IsInstanceValid(mount))
        {
            _lunarAi075Mounted = true;
            // Inside mount block: DiscourageDespawn(60).
            _lunarAi075DiscourageDespawnTicks =
                LunarAi075DiscourageDespawnTicks;
            RequestLunarDespawnDiscourage(LunarAi075DiscourageDespawnTicks);
            Vector3 mountHeading = mount.LunarAi003DrakomireHeading;
            Vector3 offsetPx = LunarAi075MountOffsetPx(mountHeading);
            _lunarAi075LastMountOffsetPx = offsetPx;
            GlobalPosition = mount.GlobalPosition +
                offsetPx * Enemy.Ai003FighterPixel;
            Velocity = Vector3.Zero;
            // Inherit gfxOffY/direction/spriteDirection; type 416 returns at
            // the type != 392 check so no further AI runs.
            return;
        }

        _lunarAi075Mounted = false;
        if (_lunarAi075State.TransformRequested)
            TransformLunarAi075ToSolarDrakanian(main);
    }

    private void SpawnLunarAi075Mount(Main? main)
    {
        var spawner = main?.SpawnManager;
        if (spawner == null)
        {
            _lunarAi075State.Ai0 = 0f;
            return;
        }
        var mount = spawner.SpawnLunarEnemy("SolarDrakomire",
            GlobalPosition, "SolarPillar");
        if (mount == null)
        {
            _lunarAi075State.Ai0 = 0f;
            return;
        }
        _lunarAi075Mount = mount;
        _lunarAi075State.Ai0 = mount.LunarNpcRuntimeId;
        _lunarAi075MountSpawns++;
    }

    private LunarEnemy? FindLunarAi075Mount()
    {
        if (_lunarAi075Mount != null &&
            GodotObject.IsInstanceValid(_lunarAi075Mount) &&
            !_lunarAi075Mount.IsDead && !_lunarAi075Mount.IsQueuedForDeletion() &&
            _lunarAi075Mount.TypeId == "SolarDrakomire" &&
            _lunarAi075Mount.LunarNpcRuntimeId ==
                (int)_lunarAi075State.Ai0)
            return _lunarAi075Mount;
        int targetId = (int)_lunarAi075State.Ai0;
        if (targetId == 0) return null;
        var nodes = GetTree()?.GetNodesInGroup("lunar_enemy");
        if (nodes == null) return null;
        foreach (Node node in nodes)
        {
            if (node is LunarEnemy candidate &&
                GodotObject.IsInstanceValid(candidate) &&
                !candidate.IsDead && !candidate.IsQueuedForDeletion() &&
                candidate.TypeId == "SolarDrakomire" &&
                candidate.LunarNpcRuntimeId == targetId)
                return candidate;
        }
        return null;
    }

    private void TransformLunarAi075ToSolarDrakanian(Main? main)
    {
        if (!_lunarAi075Active) return;
        int oldLife = Health?.CurrentHealth ?? 0;
        int oldMax = Health?.MaxHealth ?? 1;
        if (oldMax <= 0) oldMax = 1;
        int newMax = 1000;
        int newLife = ResolveLunarAi075TransformLife(oldLife, oldMax, newMax);

        // Vanilla Transform(518): SetDefaults(518) then preserve life ratio.
        var data = EntityRegistry.Get("SolarDrakanian");
        var scaled = NpcDifficultyScaling.ApplyForEntity(
            this, "SolarDrakanian", data);
        TypeId = "SolarDrakanian";
        MoveSpeed = data.MoveSpeed;
        ContactDamage = scaled.Damage;
        AggroRange = data.AggroRange;
        IsFlying = data.IsFlying;
        if (Health != null)
        {
            Health.MaxHealth = scaled.LifeMax;
            Health.Defense = scaled.Defense;
            Health.KnockbackResistance = scaled.KnockbackResistance;
            Health.CurrentHealth = Mathf.Min(
                ResolveLunarAi075TransformLife(oldLife, oldMax, scaled.LifeMax),
                scaled.LifeMax);
        }
        if (Ai != null)
            Ai.AggroRange = AggroRange;

        if (GetNodeOrNull<Node3D>("Enemy3dModel") is { } oldModel)
        {
            RemoveChild(oldModel);
            oldModel.QueueFree();
        }
        if (GetNodeOrNull<Hd2dSprite>("Hd2dSprite") is { } sprite)
        {
            sprite.SuppressMesh = false;
            sprite.SpriteName = "NPC_518";
            sprite.TotalFrames = 10;
            sprite.SheetColumns = 1;
            sprite.SheetRows = 0;
            sprite.IdleFrame = 0;
            sprite.WalkStartFrame = 0;
            sprite.WalkFrameCount = 10;
            sprite.AnimationFps = 10f;
            sprite.PixelWorldSize = 0.024f;
            Image? raw = LocalAssets.RawImage("NPC_518");
            int rows = 10;
            int frameHeight = raw != null
                ? Mathf.Max(1, raw.GetHeight() / rows)
                : 1;
            sprite.BottomOffsetY = -frameHeight * sprite.PixelWorldSize * 0.5f;
            sprite.Rebuild();
        }
        _model3d = null;
        _model3d = EnemyModel3D.TryAttach(this);

        _lunarAi003DrakanianActive = false;
        _lunarAi075Active = false;
        _lunarAi075Transforms++;
        _lunarAi075Mounted = false;
        _lunarAi075DiscourageDespawnTicks = 0;
        ConfigureLunarAi003Drakanian();
    }

    public void ResetLunarAi075StateForTest()
    {
        _lunarAi075State = new LunarAi075State
        {
            MountFacingSign = 1,
            SpriteDirection = 1,
        };
        _lunarAi075Accumulator = 0f;
        _lunarAi075Mount = null;
        _lunarAi075Mounted = false;
        _lunarAi075MountSpawns = 0;
        _lunarAi075Transforms = 0;
        _lunarAi075DiscourageDespawnTicks = 0;
        _lunarAi075LastMountOffsetPx = Vector3.Zero;
    }

    public void SetLunarAi075StateForTest(float localAi0, float ai0)
    {
        _lunarAi075State.LocalAi0 = localAi0;
        _lunarAi075State.Ai0 = ai0;
    }

    public void AdvanceLunarAi075ForTest(int ticks)
    {
        if (!_lunarAi075Active || IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || !_lunarAi075Active || IsQueuedForDeletion()) return;
            StepLunarAi075RuntimeTick();
        }
    }
}
