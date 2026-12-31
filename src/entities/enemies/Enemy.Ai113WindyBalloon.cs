using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 594 Windy Balloon AI_113 (Terraria 1.4.6.2 NPC.cs 40604-40760,
/// SetDefaults 14211-14225, negative slime variants 5741-5816, death slave
/// release 68251-68280):
/// - On first tick TargetClosest, pick color frame ai[2] = rand(7)+1 (1..7),
///   spawn a tethered BlueSlime-family NPC 1 variant: 1/180 Pinky (-4, scale
///   0.6, 150 HP / 5 DEF / 5 DMG), else 1/10 Purple (-7, scale 1.2, 40/6/12),
///   else 1/3 Green (-3, scale 0.9, 14/0/6), else Blue (scale 1, 25/2/7).
///   The slave is frozen (ai[0] = -999), its ai[1] = scale, balloon ai[1] =
///   slave scale, and its center is anchored at balloon bottom + (0,-8+56*scale)
///   in Terraria Y-down (Godot bottom + (8-56*scale)).
/// - Balloon size = 20*scale, rotation = velocity.X*0.05.
/// - With live slave: wet/slave wet/side collision/ceiling collision while
///   rising pops the balloon (shifts both by oldVelocity.X+direction*8,
///   reverses direction, sets vx=direction*2, releases slave with -10px Y).
///   Downward collision sets vy=+1 (Terraria Y-down) / -1 in Godot Y-up.
/// - Horizontal speed target = 2 + 2*abs(windSpeedTarget); accelerates 0.01
///   toward direction, reverses with 0.1 if moving opposite faster than cap
///   else 0.05, clamps to cap.
/// - Ahead probe at center cell + direction scans 8+num3 rows down from
///   bottom (num3 = floor(playerCenterAbottom/16) when same side X): any solid
///   or liquid sets flag=false; near rows <5+num3 set flag2=true.
/// - If player bottom distance <400 and LOS: vertical speed nudges +/-0.035
///   (double when moving opposite) toward player height quarter / balloon
///   height quarter; otherwise flag true applies +0.05 down (Godot -0.05),
///   flag false applies -0.1 up (Godot +0.1), flag2 extra -0.2 up (Godot +0.2),
///   clamped Terraria [-4,2] = Godot [-2,4].
/// - Without live slave: vy += 0.2 upward (Godot clamp -8..8), vx +=
///   windSpeedTarget*0.3 clamp -4..4, and any collision pops balloon.
/// 2D X maps to 3D world X; the hanging slave follows in X/Z; Y maps to
/// Godot Y-up as noted. Pure state uses pixel/tick units.
/// </summary>
public partial class Enemy
{
    public struct Ai113WindyBalloonState
    {
        public float LocalAi0;
        public float Ai1; // tethered slave scale
        public float Ai2; // color index 1..7
        public int Direction;
        public float Rotation;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public bool Pop;
        public float PopShiftXPx;
    }

    public struct Ai113WindyBalloonContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public Vector3 PlayerQuarterPx;
        public bool TargetValid;
        public bool SlavePresent;
        public bool SelfWet;
        public bool SlaveWet;
        public bool CollideX;
        public bool CollideY;
        public Vector3 OldVelocityPx;
        public bool AheadClear;
        public bool AheadNearObstacle;
        public bool CanHit;
        public float WindSpeedTarget;
        public int InitialColorIndex;
        public float InitialSlaveScale;
    }

    public const float Ai113Pixel = 0.03125f;
    public const float Ai113WidthPx = 20f;
    public const float Ai113HeightPx = 20f;
    public const float Ai113AheadBaseRows = 8f;
    public const float Ai113AheadNearBaseRows = 5f;
    public const float Ai113HorizontalBaseSpeed = 2f;
    public const float Ai113HorizontalWindScale = 2f;
    public const float Ai113HorizontalAccel = 0.01f;
    public const float Ai113HorizontalCounterFast = 0.1f;
    public const float Ai113HorizontalCounterSlow = 0.05f;
    public const float Ai113PlayerApproachRangePx = 400f;
    public const float Ai113ApproachMaxSpeed = 2f;
    public const float Ai113ApproachAccel = 0.035f;
    public const float Ai113NoLosDownAccel = 0.05f;
    public const float Ai113BlockedUpAccel = 0.1f;
    public const float Ai113NearBlockUpAccel = 0.2f;
    public const float Ai113NoLosMinVY = -2f;
    public const float Ai113NoLosMaxVY = 4f;
    public const float Ai113NoSlaveGravity = 0.2f;
    public const float Ai113NoSlaveMaxSpeed = 8f;
    public const float Ai113NoSlaveWindScale = 0.3f;
    public const float Ai113NoSlaveMaxWind = 4f;
    public const float Ai113PopPushPx = 8f;
    public const float Ai113PopBounceX = 2f;
    public const float Ai113SlaveBelowOffsetBiasPx = 8f;
    public const float Ai113SlaveBelowOffsetScalePx = 66f;
    public const float Ai113SlaveReleaseUpPx = 10f;
    public const float Ai113PlayerQuarterHeightPx = 10.5f;

    public const int Ai113VariantBlue = 0;
    public const int Ai113VariantPinky = -4;
    public const int Ai113VariantPurple = -7;
    public const int Ai113VariantGreen = -3;

    private bool _ai113Active;
    private Ai113WindyBalloonState _ai113State;
    private float _ai113TickAccumulator;
    private bool _ai113CollidedX;
    private bool _ai113CollidedY;
    private Vector3 _ai113OldVelocityPx;
    private Enemy? _ai113Slave;
    private int _ai113SlaveVariant;
    private int _ai113AppliedColor = -1;
    private float _ai113AppliedScale = -1f;
    private Hd2dSprite? _ai113Sprite;
    private Node3D? _ai113Model;

    private bool _ai113BalloonSlave;
    private int _ai113SlaveVariantValue;
    private Color? _slimeTintOverride;
    private float? _slimeScaleOverride;

    public bool IsAi113WindyBalloon => _ai113Active;
    public Ai113WindyBalloonState Ai113Snapshot => _ai113State;
    public float Ai113LocalAi0 => _ai113State.LocalAi0;
    public float Ai113Ai1 => _ai113State.Ai1;
    public float Ai113Ai2 => _ai113State.Ai2;
    public int Ai113Direction => _ai113State.Direction;
    public float Ai113Rotation => _ai113State.Rotation;
    public Vector3 Ai113VelocityPx => _ai113State.VelocityPx;
    public bool Ai113PopRequested => _ai113State.Pop;
    public Enemy? Ai113SlaveNode => _ai113Slave;
    public int Ai113SlaveVariant => _ai113SlaveVariant;
    public bool Ai113SlaveActive =>
        _ai113Slave != null && GodotObject.IsInstanceValid(_ai113Slave) &&
        !_ai113Slave.IsDead && _ai113Slave.IsAi113BalloonSlave;
    public bool IsAi113BalloonSlave => _ai113BalloonSlave;
    public int Ai113BalloonSlaveVariant => _ai113SlaveVariantValue;
    public int Ai113ForcedVariantForTest { get; set; } = int.MinValue;
    public int Ai113ForcedColorForTest { get; set; } = -1;
    public int Ai113SpawnAttempts { get; private set; }
    public int Ai113SlavesSpawned { get; private set; }
    public int Ai113PopsByCollision { get; private set; }
    public int Ai113PopsByWet { get; private set; }

    private void ConfigureAi113WindyBalloon()
    {
        _ai113Active = TypeId == "WindyBalloon";
        if (!_ai113Active) return;
        _ai113State = new Ai113WindyBalloonState
        {
            LocalAi0 = 0f,
            Ai1 = 1f,
            Ai2 = 1f,
            Direction = 1,
        };
        _ai113TickAccumulator = 0f;
        _ai113CollidedX = false;
        _ai113CollidedY = false;
        _ai113OldVelocityPx = Vector3.Zero;
        _ai113Slave = null;
        _ai113SlaveVariant = Ai113VariantBlue;
        _ai113AppliedColor = -1;
        _ai113AppliedScale = -1f;
        _ai113Sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        _ai113Model = GetNodeOrNull<Node3D>("Enemy3dModel");
        Ai113ForcedVariantForTest = int.MinValue;
        Ai113ForcedColorForTest = -1;
        Ai113SpawnAttempts = 0;
        Ai113SlavesSpawned = 0;
        Ai113PopsByCollision = 0;
        Ai113PopsByWet = 0;
        IsFlying = true;
        CollisionMask = 1;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    public static int ResolveAi113SlaveVariant(int roll180, int roll10, int roll3) =>
        roll180 == 0 ? Ai113VariantPinky
        : roll10 == 0 ? Ai113VariantPurple
        : roll3 == 0 ? Ai113VariantGreen
        : Ai113VariantBlue;

    public static float Ai113SlaveScale(int variant) => variant switch
    {
        Ai113VariantPinky => 0.6f,
        Ai113VariantPurple => 1.2f,
        Ai113VariantGreen => 0.9f,
        _ => 1f,
    };

    /// <summary>Godot Y offset from balloon center to tethered slave center (px).</summary>
    public static float Ai113SlaveCenterOffsetYPx(float scale) =>
        Ai113SlaveBelowOffsetBiasPx -
        Ai113SlaveBelowOffsetScalePx * scale;

    public static int Ai113SlaveLifeMax(int variant) => variant switch
    {
        Ai113VariantPinky => 150,
        Ai113VariantPurple => 40,
        Ai113VariantGreen => 14,
        _ => 25,
    };

    public static int Ai113SlaveDefense(int variant) => variant switch
    {
        Ai113VariantPinky => 5,
        Ai113VariantPurple => 6,
        Ai113VariantGreen => 0,
        _ => 2,
    };

    public static int Ai113SlaveContactDamage(int variant) => variant switch
    {
        Ai113VariantPinky => 5,
        Ai113VariantPurple => 12,
        Ai113VariantGreen => 6,
        _ => 7,
    };

    public static float Ai113SlaveKnockbackResistance(int variant)
    {
        float vanillaMultiplier = variant switch
        {
            Ai113VariantPinky => 1.4f,
            Ai113VariantPurple => 0.9f,
            Ai113VariantGreen => 1.2f,
            _ => 1f,
        };
        return Mathf.Clamp(1f - vanillaMultiplier, 0f, 1f);
    }

    /// <summary>One fixed 60 Hz AI_113 tick (pure).</summary>
    public static Ai113WindyBalloonState StepAi113WindyBalloonState(
        Ai113WindyBalloonState state, Ai113WindyBalloonContext ctx)
    {
        state.Pop = false;
        state.PopShiftXPx = 0f;

        if (state.LocalAi0 == 0f)
        {
            state.LocalAi0 = 1f;
            state.Ai1 = ctx.InitialSlaveScale > 0f ? ctx.InitialSlaveScale : 1f;
            state.Ai2 = Mathf.Clamp(ctx.InitialColorIndex, 1, 7);
            if (ctx.TargetValid)
                state.Direction =
                    ctx.PlayerCenterPx.X < ctx.SelfCenterPx.X ? -1 : 1;
        }
        if (state.Direction == 0) state.Direction = 1;
        if (state.Ai1 <= 0f) state.Ai1 = 1f;
        if (state.Ai2 < 1f || state.Ai2 > 7f) state.Ai2 = 1f;

        state.Rotation = state.VelocityPx.X * 0.05f;

        if (ctx.SlavePresent)
        {
            Vector3 bottom = ctx.SelfCenterPx -
                new Vector3(0f, Ai113HeightPx * 0.5f * state.Ai1, 0f);
            Vector3 zero = ctx.PlayerCenterPx - bottom;

            if (ctx.SelfWet || ctx.SlaveWet || ctx.CollideX ||
                (ctx.CollideY && ctx.OldVelocityPx.Y > 0f))
            {
                float push = ctx.OldVelocityPx.X + state.Direction * Ai113PopPushPx;
                state.PopShiftXPx = push;
                state.Direction *= -1;
                state.VelocityPx.X = state.Direction * Ai113PopBounceX;
                state.Pop = true;
                return state;
            }

            if (ctx.CollideY)
            {
                // Terraria oldVelocity.Y > 0 (falling down) -> +1 down = -1 Godot;
                // oldVelocity.Y <= 0 -> -1 up = +1 Godot.
                state.VelocityPx.Y = ctx.OldVelocityPx.Y < 0f ? -1f : 1f;
            }

            float maxHorizontal = Ai113HorizontalBaseSpeed +
                Mathf.Abs(ctx.WindSpeedTarget) * Ai113HorizontalWindScale;
            if (Mathf.Sign(state.VelocityPx.X) != state.Direction ||
                Mathf.Abs(state.VelocityPx.X) < maxHorizontal)
            {
                state.VelocityPx.X += state.Direction * Ai113HorizontalAccel;
                if (state.VelocityPx.X * state.Direction < 0f)
                {
                    if (Mathf.Abs(state.VelocityPx.X) > maxHorizontal)
                        state.VelocityPx.X += state.Direction *
                            Ai113HorizontalCounterFast;
                    else
                        state.VelocityPx.X += state.Direction *
                            Ai113HorizontalCounterSlow;
                }
                else if (Mathf.Abs(state.VelocityPx.X) > maxHorizontal)
                {
                    state.VelocityPx.X = state.Direction * maxHorizontal;
                }
            }

            float heightQuarter = Ai113HeightPx * 0.25f * state.Ai1;
            float balloonQuarterY = ctx.SelfCenterPx.Y - heightQuarter;
            if (ctx.TargetValid && zero.Length() < Ai113PlayerApproachRangePx &&
                ctx.CanHit)
            {
                if (balloonQuarterY < ctx.PlayerQuarterPx.Y &&
                    state.VelocityPx.Y < Ai113ApproachMaxSpeed)
                {
                    state.VelocityPx.Y += Ai113ApproachAccel;
                    if (state.VelocityPx.Y < 0f)
                        state.VelocityPx.Y += Ai113ApproachAccel;
                }
                else if (balloonQuarterY > ctx.PlayerQuarterPx.Y &&
                    state.VelocityPx.Y > -Ai113ApproachMaxSpeed)
                {
                    state.VelocityPx.Y -= Ai113ApproachAccel;
                    if (state.VelocityPx.Y > 0f)
                        state.VelocityPx.Y -= Ai113ApproachAccel;
                }
            }
            else
            {
                if (ctx.AheadClear)
                    state.VelocityPx.Y -= Ai113NoLosDownAccel;
                else
                    state.VelocityPx.Y += Ai113BlockedUpAccel;
                if (ctx.AheadNearObstacle)
                    state.VelocityPx.Y += Ai113NearBlockUpAccel;
                state.VelocityPx.Y = Mathf.Clamp(state.VelocityPx.Y,
                    Ai113NoLosMinVY, Ai113NoLosMaxVY);
            }
        }
        else
        {
            state.VelocityPx.Y = Mathf.Clamp(
                state.VelocityPx.Y + Ai113NoSlaveGravity,
                -Ai113NoSlaveMaxSpeed, Ai113NoSlaveMaxSpeed);
            state.VelocityPx.X = Mathf.Clamp(
                state.VelocityPx.X + ctx.WindSpeedTarget * Ai113NoSlaveWindScale,
                -Ai113NoSlaveMaxWind, Ai113NoSlaveMaxWind);
            if (ctx.CollideX || ctx.CollideY)
            {
                float push = ctx.OldVelocityPx.X + state.Direction * Ai113PopPushPx;
                state.PopShiftXPx = push;
                state.Direction *= -1;
                state.VelocityPx.X = state.Direction * Ai113PopBounceX;
                state.Pop = true;
                return state;
            }
        }

        return state;
    }

    private void ConfigureAi113SlaveVariant(int variant)
    {
        _ai113BalloonSlave = true;
        _ai113SlaveVariantValue = variant;
        _slimeTintOverride = variant switch
        {
            Ai113VariantPinky => new Color(250f / 255f, 30f / 255f, 90f / 255f, 0.82f),
            Ai113VariantPurple => new Color(0.74f, 0.24f, 0.96f, 0.82f),
            Ai113VariantGreen => new Color(0.14f, 0.88f, 0.26f, 0.82f),
            _ => new Color(0.16f, 0.56f, 0.98f, 0.82f),
        };
        _slimeScaleOverride = Ai113SlaveScale(variant);
        var stats = NpcDifficultyScaling.ApplyForMain(
            Player?.MainScene, variant,
            Ai113SlaveLifeMax(variant), Ai113SlaveDefense(variant),
            Ai113SlaveContactDamage(variant), Ai113SlaveKnockbackResistance(variant));
        if (Health != null)
        {
            Health.MaxHealth = stats.LifeMax;
            Health.CurrentHealth = stats.LifeMax;
            Health.Defense = stats.Defense;
            Health.KnockbackResistance = stats.KnockbackResistance;
        }
        ContactDamage = stats.Damage;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
        ApplySlimeTint();
    }

    internal void ReleaseAi113BalloonSlave(float shiftXPx, float shiftYUpPx)
    {
        if (!_ai113BalloonSlave) return;
        _ai113BalloonSlave = false;
        if (Mathf.Abs(shiftXPx) > 0f || Mathf.Abs(shiftYUpPx) > 0f)
        {
            GlobalPosition += new Vector3(
                -shiftXPx * Ai113Pixel, shiftYUpPx * Ai113Pixel, 0f);
        }
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(true);
            Ai.SetProcess(true);
        }
        IsFlying = false;
    }

    private void ReleaseAi113Slave(bool shiftX, bool releaseUp)
    {
        var slave = _ai113Slave;
        _ai113Slave = null;
        if (slave == null || !GodotObject.IsInstanceValid(slave) || slave.IsDead)
            return;
        slave.ReleaseAi113BalloonSlave(shiftX ? _ai113State.PopShiftXPx : 0f,
            releaseUp ? Ai113SlaveReleaseUpPx : 0f);
    }

    private void ReleaseAi113SlaveOnDeath()
    {
        var slave = _ai113Slave;
        _ai113Slave = null;
        if (slave != null && GodotObject.IsInstanceValid(slave) && !slave.IsDead)
            slave.ReleaseAi113BalloonSlave(0f, Ai113SlaveReleaseUpPx);
    }

    private void ReleaseAi113SlaveOnExitTree()
    {
        var slave = _ai113Slave;
        _ai113Slave = null;
        if (slave != null && GodotObject.IsInstanceValid(slave) &&
            !slave.IsDead && slave.IsAi113BalloonSlave)
            slave.ReleaseAi113BalloonSlave(0f, 0f);
    }

    private Enemy? SpawnAi113Slave(Vector3 position, int variant)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return null;
        Ai113SpawnAttempts++;
        var before = new System.Collections.Generic.HashSet<ulong>();
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && enemy.TypeId == "BlueSlime")
                before.Add(enemy.GetInstanceId());
        }
        spawner.SpawnMinion("BlueSlime", position);
        Enemy? spawned = null;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is Enemy enemy && enemy.TypeId == "BlueSlime" &&
                !before.Contains(enemy.GetInstanceId()))
            {
                spawned = enemy;
                break;
            }
        }
        if (spawned == null) return null;
        spawned.ConfigureAi113SlaveVariant(variant);
        Ai113SlavesSpawned++;
        return spawned;
    }

    private bool Ai113WorldCanHit(Vector3 fromWorld, Vector3 toWorld)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = toWorld - fromWorld;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(fromWorld, delta / dist, castDist);
        return hit == null;
    }

    private bool Ai113CellBlocked(VoxelTool tool, int x, int y, int z,
        FluidSystem? fluids)
    {
        int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
        if (model > 0 && Blocks.IsSolidModel(model)) return true;
        if (fluids == null) return false;
        Vector3 cellCenter = new(
            (x + 0.5f) * FluidSystem.CellSize,
            (y + 0.5f) * FluidSystem.CellSize,
            (z + 0.5f) * FluidSystem.CellSize);
        return fluids.GetFluidAt(cellCenter) != FluidType.None;
    }

    private (bool aheadClear, bool nearObstacle) ProbeAi113Ahead(
        Player? target, bool targetValid)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return (true, false);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return (true, false);
        Vector3 self = GlobalPosition;
        Vector3 selfPx = self / Ai113Pixel;
        Vector3 bottom = self -
            Vector3.Up * (Ai113HeightPx * 0.5f * _ai113State.Ai1 * Ai113Pixel);
        Vector3I bottomCell = FluidSystem.WorldToCell(bottom);
        int aheadX = FluidSystem.WorldToCell(self).X + _ai113State.Direction;
        int num3 = 0;
        if (targetValid && target != null)
        {
            Vector3 playerCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 playerPx = playerCenter / Ai113Pixel;
            Vector3 zero = playerPx - bottom / Ai113Pixel;
            if (zero.Y > 0f)
                num3 = (int)(zero.Y / 16f);
            if (_ai113State.Direction != Mathf.Sign(zero.X))
                num3 = 0;
        }
        int rows = (int)(Ai113AheadBaseRows + num3);
        bool aheadClear = true;
        bool nearObstacle = false;
        for (int i = 0; i < rows; i++)
        {
            if (!Ai113CellBlocked(tool, aheadX, bottomCell.Y - i,
                bottomCell.Z, main.FluidSystem))
                continue;
            if (i < (int)(Ai113AheadNearBaseRows + num3))
                nearObstacle = true;
            aheadClear = false;
            break;
        }
        return (aheadClear, nearObstacle);
    }

    private static Color Ai113BalloonTint(int colorIndex) => colorIndex switch
    {
        2 => new Color(0.86f, 0.45f, 0.40f, 1f),
        3 => new Color(0.85f, 0.55f, 0.16f, 1f),
        4 => new Color(0.82f, 0.66f, 0.16f, 1f),
        5 => new Color(0.44f, 0.67f, 0.37f, 1f),
        6 => new Color(0.34f, 0.52f, 0.82f, 1f),
        7 => new Color(0.52f, 0.38f, 0.78f, 1f),
        _ => new Color(0.80f, 0.80f, 0.78f, 1f),
    };

    private void ApplyAi113Visuals()
    {
        // Enemy._Ready attaches Hd2dSprite / Enemy3dModel after Configure runs.
        _ai113Sprite ??= GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        _ai113Model ??= GetNodeOrNull<Node3D>("Enemy3dModel");
        int color = Mathf.Clamp((int)_ai113State.Ai2, 1, 7);
        float scale = _ai113State.Ai1;
        if (_ai113Sprite != null && GodotObject.IsInstanceValid(_ai113Sprite))
        {
            _ai113Sprite.ShowFrame(color);
            _ai113Sprite.Scale = Vector3.One * scale;
            _ai113Sprite.Rotation = new Vector3(0f, 0f, -_ai113State.Rotation);
        }
        if (_ai113Model != null && GodotObject.IsInstanceValid(_ai113Model))
        {
            _ai113Model.Scale = Vector3.One * scale;
            if (color != _ai113AppliedColor)
            {
                Color tint = Ai113BalloonTint(color);
                foreach (Node node in _ai113Model.FindChildren(
                    "*", "MeshInstance3D", true, false))
                {
                    if (node is not MeshInstance3D mesh) continue;
                    StandardMaterial3D? source = mesh.MaterialOverride as StandardMaterial3D;
                    if (source == null && mesh.Mesh != null &&
                        mesh.Mesh.GetSurfaceCount() > 0)
                        source = mesh.GetActiveMaterial(0) as StandardMaterial3D;
                    if (source == null) continue;
                    var copy = (StandardMaterial3D)source.Duplicate();
                    copy.AlbedoColor = tint;
                    copy.VertexColorUseAsAlbedo = false;
                    copy.Roughness = 0.82f;
                    mesh.MaterialOverride = copy;
                }
            }
        }
        _ai113AppliedColor = color;
        _ai113AppliedScale = scale;
    }

    private void StepAi113RuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null &&
            GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 self = GlobalPosition;
        Vector3 playerCenter = targetValid && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : self;
        Vector3 selfPx = self / Ai113Pixel;
        Vector3 playerCenterPx = playerCenter / Ai113Pixel;
        Vector3 playerQuarterPx = playerCenterPx +
            new Vector3(0f, Ai113PlayerQuarterHeightPx, 0f);

        if (_ai113State.LocalAi0 == 0f)
        {
            int variant;
            if (Ai113ForcedVariantForTest != int.MinValue)
            {
                variant = Ai113ForcedVariantForTest;
            }
            else
            {
                int roll180 = GD.RandRange(0, 179);
                if (roll180 == 0)
                {
                    variant = Ai113VariantPinky;
                }
                else
                {
                    int roll10 = GD.RandRange(0, 9);
                    if (roll10 == 0)
                    {
                        variant = Ai113VariantPurple;
                    }
                    else
                    {
                        int roll3 = GD.RandRange(0, 2);
                        variant = roll3 == 0
                            ? Ai113VariantGreen : Ai113VariantBlue;
                    }
                }
            }
            _ai113SlaveVariant = variant;
            if (targetValid)
                _ai113State.Direction =
                    playerCenter.X < self.X ? -1 : 1;
            _ai113Slave = SpawnAi113Slave(self,
                variant);
            if (targetValid)
                _ai113State.Direction =
                    playerCenter.X < self.X ? -1 : 1;
        }

        bool slaveActive = Ai113SlaveActive;
        if (!slaveActive && _ai113Slave != null &&
            (!GodotObject.IsInstanceValid(_ai113Slave) || _ai113Slave.IsDead))
            _ai113Slave = null;
        int colorIndex = Ai113ForcedColorForTest is >= 1 and <= 7
            ? Ai113ForcedColorForTest
            : (int)_ai113State.Ai2;
        var main = Player?.MainScene;
        var fluids = main?.FluidSystem;
        bool selfWet = fluids != null &&
            fluids.GetFluidAt(self) != FluidType.None;
        bool slaveWet = false;
        if (slaveActive && _ai113Slave != null)
        {
            Vector3 slavePos = _ai113Slave.GlobalPosition;
            slaveWet = fluids != null &&
                fluids.GetFluidAt(slavePos) != FluidType.None;
        }
        bool canHit = targetValid && Ai113WorldCanHit(self, playerCenter);
        var ahead = ProbeAi113Ahead(target, targetValid);

        var ctx = new Ai113WindyBalloonContext
        {
            SelfCenterPx = selfPx,
            PlayerCenterPx = playerCenterPx,
            PlayerQuarterPx = playerQuarterPx,
            TargetValid = targetValid,
            SlavePresent = slaveActive,
            SelfWet = selfWet,
            SlaveWet = slaveWet,
            CollideX = _ai113CollidedX,
            CollideY = _ai113CollidedY,
            OldVelocityPx = _ai113OldVelocityPx,
            AheadClear = ahead.aheadClear,
            AheadNearObstacle = ahead.nearObstacle,
            CanHit = canHit,
            WindSpeedTarget = main?.WorldEvents?.WindSpeedTarget ?? 0f,
            InitialColorIndex = colorIndex,
            InitialSlaveScale = Ai113SlaveScale(_ai113SlaveVariant),
        };
        _ai113State = StepAi113WindyBalloonState(_ai113State, ctx);

        if (_ai113State.Pop)
        {
            if (selfWet || slaveWet)
                Ai113PopsByWet++;
            else
                Ai113PopsByCollision++;
            ReleaseAi113Slave(shiftX: true, releaseUp: true);
            QueueFree();
            return;
        }

        ApplyAi113Visuals();

        if (slaveActive && _ai113Slave != null &&
            GodotObject.IsInstanceValid(_ai113Slave))
        {
            Vector3 b = GlobalPosition;
            _ai113Slave.GlobalPosition = new Vector3(
                b.X,
                b.Y + Ai113SlaveCenterOffsetYPx(_ai113State.Ai1) * Ai113Pixel,
                b.Z);
            _ai113Slave.Velocity = _ai113State.VelocityPx * (Ai113Pixel * 60f);
        }

        MoveAi113BalloonTick();
    }

    private void MoveAi113BalloonTick()
    {
        Vector3 preVelocity = _ai113State.VelocityPx;
        _ai113OldVelocityPx = preVelocity;
        _ai113CollidedX = false;
        _ai113CollidedY = false;
        Vector3 motion = preVelocity * Ai113Pixel;
        if (motion.LengthSquared() < 0.0000000001f) return;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            _ai113CollidedY = true;
            if ((normal.Y > 0f && preVelocity.Y <= 0f) ||
                (normal.Y < 0f && preVelocity.Y >= 0f))
                _ai113State.VelocityPx.Y = 0f;
        }
        else
        {
            _ai113CollidedX = true;
            if (Mathf.Abs(normal.X) > 0.5f)
                _ai113State.VelocityPx.X = 0f;
            if (Mathf.Abs(normal.Z) > 0.5f)
                _ai113State.VelocityPx.Z = 0f;
        }
    }

    private void TickAi113WindyBalloon(float dt)
    {
        if (!_ai113Active || IsDead || dt <= 0f) return;
        _ai113TickAccumulator += dt * 60f;
        int steps = (int)_ai113TickAccumulator;
        if (steps <= 0) return;
        _ai113TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi113RuntimeTick();
            if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
                return;
        }
    }

    public void ResetAi113WindyBalloonForTest()
    {
        _ai113State = new Ai113WindyBalloonState
        {
            LocalAi0 = 0f,
            Ai1 = 1f,
            Ai2 = 1f,
            Direction = 1,
        };
        _ai113TickAccumulator = 0f;
        _ai113CollidedX = false;
        _ai113CollidedY = false;
        _ai113OldVelocityPx = Vector3.Zero;
        _ai113Slave = null;
        _ai113SlaveVariant = Ai113VariantBlue;
        _ai113AppliedColor = -1;
        _ai113AppliedScale = -1f;
        _ai113Sprite = GetNodeOrNull<Hd2dSprite>("Hd2dSprite");
        _ai113Model = GetNodeOrNull<Node3D>("Enemy3dModel");
        Ai113SpawnAttempts = 0;
        Ai113SlavesSpawned = 0;
        Ai113PopsByCollision = 0;
        Ai113PopsByWet = 0;
    }

    public void SetAi113WindyBalloonStateForTest(float localAi0, float ai1,
        float ai2, Vector3 velocityPx, int direction = 1)
    {
        _ai113State.LocalAi0 = localAi0;
        _ai113State.Ai1 = ai1;
        _ai113State.Ai2 = ai2;
        _ai113State.VelocityPx = velocityPx;
        _ai113State.Direction = direction == 0 ? 1 : direction;
        _ai113State.Pop = false;
        _ai113State.PopShiftXPx = 0f;
        _ai113CollidedX = false;
        _ai113CollidedY = false;
        _ai113OldVelocityPx = Vector3.Zero;
    }

    public void AdvanceAi113WindyBalloonForTest(int ticks)
    {
        if (!_ai113Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi113RuntimeTick();
        }
    }
}
