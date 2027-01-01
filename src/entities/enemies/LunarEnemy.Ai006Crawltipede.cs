using System.Collections.Generic;
using Godot;
using Terraria3D.entities.components;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_006 Solar Crawltipede 412 / 413 / 414 runtime
/// (SetDefaults 12862-12912; spawn 43504-43524: 29 bodies 413 + tail 414;
/// chain integrity 43526-43608; tail localAI[2]/[3] 43735-43751; 412
/// target floor scan/hover + speed clamp + separation 43874-43938;
/// quantized 16 px steering 43940-44189; segment follow 43951-43994 with
/// width+6 = 26 px spacing; realLife shared health / tail takenDamageMultiplier
/// 10; head/body dontTakeDamage).
/// The head spawns the 30-segment chain as child LunarEnemy entities; only
/// the tail takes damage (10x) and propagates it to the shared head life.
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi006CrawltipedeHeadNpcId = 412;
    public const int LunarAi006CrawltipedeBodyNpcId = 413;
    public const int LunarAi006CrawltipedeTailNpcId = 414;
    public const int LunarAi006CrawltipedeSegmentCount = 30;
    public const int LunarAi006CrawltipedeBodyCount = 29;
    public const float LunarAi006CrawltipedeLinkSpacingPx = 26f;
    public const float LunarAi006CrawltipedeHitboxWidthPx = 20f;
    public const float LunarAi006CrawltipedeTailTakenDamageMultiplier = 10f;
    public const float LunarAi006CrawltipedeHeadMaxHealth = 10000f;
    public const int LunarAi006CrawltipedeHeadDefense = 1000;
    public const int LunarAi006CrawltipedeHeadContactDamage = 120;
    public const int LunarAi006CrawltipedeBodyDefense = 1000;
    public const int LunarAi006CrawltipedeBodyContactDamage = 80;
    public const int LunarAi006CrawltipedeTailDefense = 0;
    public const int LunarAi006CrawltipedeTailContactDamage = 50;
    public const float LunarAi006CrawltipedeNormalMaxSpeedPx = 10f;
    public const float LunarAi006CrawltipedeNormalAccelPx = 0.3f;
    public const float LunarAi006CrawltipedeNoFloorMaxSpeedPx = 14f;
    public const float LunarAi006CrawltipedeNoFloorAccelPx = 0.5f;
    public const float LunarAi006CrawltipedeSpeedClampMinFactor = 0.7f;
    public const float LunarAi006CrawltipedeSpeedClampMaxFactor = 1.3f;
    public const float LunarAi006CrawltipedeHoverAboveFloorPx = 800f;
    public const float LunarAi006CrawltipedeHorizontalOffsetThresholdPx = 500f;
    public const float LunarAi006CrawltipedeHorizontalOffsetPx = 600f;
    public const int LunarAi006CrawltipedeFloorScanHalfColumns = 2;
    public const int LunarAi006CrawltipedeFloorScanDepthTiles = 15;
    public const float LunarAi006CrawltipedeSeparationRadiusNearPx = 60f;
    public const float LunarAi006CrawltipedeSeparationPushNearPx = 200f;
    public const float LunarAi006CrawltipedeSeparationRadiusFloorPx = 400f;
    public const float LunarAi006CrawltipedeSeparationPushFloorPx = 1000f;
    public const float LunarAi006CrawltipedeGridStepPx = 16f;
    public const float LunarAi006CrawltipedeTailStepPx = 16f;
    public const float LunarAi006CrawltipedeTailSpanPx = 128f;
    public const float LunarAi006CrawltipedeTailJustHitCharges = 3f;
    public const float LunarAi006CrawltipedeSegmentFollowRotationOffset = 1.57f;

    public struct Ai006CrawltipedeHeadState
    {
        public Vector3 VelocityPx; // Godot world X/Y-up/Z pixels/tick
        public float RotationRadians;
        public float ActiveMaxSpeedPx;
        public float ActiveAccelPx;
        public bool FloorFound;
        public bool HoverTargetActive;
        public bool UsedFloorOffsetTarget;
    }

    public struct Ai006CrawltipedeHeadContext
    {
        public Vector3 HorizontalAxis;
        public bool TargetAvailable;
        public Vector2 SelfCenterScreenPx;
        public Vector2 PlayerCenterScreenPx;
        public float PlayerTopScreenYPx;
        public bool FloorFound;
        public float FloorTopScreenYPx;
        public Vector2[] OtherHeadDeltasScreenPx;
    }

    public struct Ai006CrawltipedeTailState
    {
        public float LocalAi2;
        public float LocalAi3;
    }

    private static Vector3 Ai006CrawlNormalizeHorizontal(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    /// <summary>Vanilla 412 spawn sequence: 29 body 413 + final tail 414.</summary>
    public static string[] BuildLunarAi006CrawltipedeSegmentTypes()
    {
        var result = new string[LunarAi006CrawltipedeSegmentCount];
        for (int i = 0; i < LunarAi006CrawltipedeBodyCount; i++)
            result[i] = "SolarCrawltipedeBody";
        result[^1] = "SolarCrawltipedeTail";
        return result;
    }

    /// <summary>Vanilla AI_006 follower snap: each segment is positioned at 26 px from its parent.</summary>
    public static Vector3 ComputeLunarAi006CrawltipedeSegmentPositionPx(
        Vector3 parentPositionPx, Vector3 selfPositionPx,
        float spacingPx = LunarAi006CrawltipedeLinkSpacingPx)
    {
        Vector3 delta = parentPositionPx - selfPositionPx;
        float distance = delta.Length();
        if (distance <= 0.000001f) return selfPositionPx;
        float factor = (distance - spacingPx) / distance;
        return selfPositionPx + delta * factor;
    }

    /// <summary>Vanilla follower rotation = atan2(parentY-selfY, parentX-selfX)+1.57.</summary>
    public static float ComputeLunarAi006CrawltipedeSegmentRotationRadians(
        Vector2 parentScreenPx, Vector2 selfScreenPx) =>
        Mathf.Atan2(parentScreenPx.Y - selfScreenPx.Y,
            parentScreenPx.X - selfScreenPx.X) +
        LunarAi006CrawltipedeSegmentFollowRotationOffset;

    /// <summary>One fixed 60 Hz vanilla tail 414 localAI[2]/[3] tick (pure).</summary>
    public static Ai006CrawltipedeTailState StepLunarAi006CrawltipedeTailState(
        Ai006CrawltipedeTailState state, bool justHit)
    {
        if (justHit)
            state.LocalAi3 = LunarAi006CrawltipedeTailJustHitCharges;
        if (state.LocalAi2 > 0f)
        {
            state.LocalAi2 -= LunarAi006CrawltipedeTailStepPx;
            if (state.LocalAi2 == 0f)
                state.LocalAi2 = -LunarAi006CrawltipedeTailSpanPx;
        }
        else if (state.LocalAi2 < 0f)
        {
            state.LocalAi2 += LunarAi006CrawltipedeTailStepPx;
        }
        else if (state.LocalAi3 > 0f)
        {
            state.LocalAi2 = LunarAi006CrawltipedeTailSpanPx;
            state.LocalAi3 -= 1f;
        }
        return state;
    }

    /// <summary>
    /// Pure vanilla 412 head tick: optional floor-below-player hover target
    /// (800 px above tile top, horizontal +-600 px offset when within 500 px
    /// and velocity.X sign), no-floor 14/.5 vs floor 10/.3, speed clamp
    /// 0.7..1.3x, nearby head separation (60/200 near vs 400/1000 floor),
    /// 16 px grid quantization and AI_006 steering.
    /// </summary>
    public static Ai006CrawltipedeHeadState StepLunarAi006CrawltipedeHead(
        Ai006CrawltipedeHeadState state,
        in Ai006CrawltipedeHeadContext ctx)
    {
        Vector3 axis = Ai006CrawlNormalizeHorizontal(ctx.HorizontalAxis);
        if (axis.LengthSquared() < 0.000001f) axis = Vector3.Right;
        float num46 = LunarAi006CrawltipedeNormalMaxSpeedPx;
        float num47 = LunarAi006CrawltipedeNormalAccelPx;
        float num49 = ctx.PlayerCenterScreenPx.X;
        float num50 = ctx.PlayerCenterScreenPx.Y;
        state.FloorFound = ctx.FloorFound;
        state.HoverTargetActive = false;
        state.UsedFloorOffsetTarget = false;
        if (ctx.FloorFound)
        {
            float num56 = ctx.FloorTopScreenYPx -
                LunarAi006CrawltipedeHoverAboveFloorPx;
            if (ctx.PlayerTopScreenYPx > num56)
            {
                num50 = num56;
                state.HoverTargetActive = true;
                if (Mathf.Abs(ctx.SelfCenterScreenPx.X -
                        ctx.PlayerCenterScreenPx.X) <
                    LunarAi006CrawltipedeHorizontalOffsetThresholdPx)
                {
                    float vxSign = state.VelocityPx.Dot(axis);
                    num49 = vxSign > 0f
                        ? ctx.PlayerCenterScreenPx.X +
                            LunarAi006CrawltipedeHorizontalOffsetPx
                        : ctx.PlayerCenterScreenPx.X -
                            LunarAi006CrawltipedeHorizontalOffsetPx;
                    state.UsedFloorOffsetTarget = true;
                }
            }
        }
        else
        {
            num46 = LunarAi006CrawltipedeNoFloorMaxSpeedPx;
            num47 = LunarAi006CrawltipedeNoFloorAccelPx;
        }
        state.ActiveMaxSpeedPx = num46;
        state.ActiveAccelPx = num47;

        float vx = state.VelocityPx.Dot(axis);
        float vy = -state.VelocityPx.Y;
        float speed = Mathf.Sqrt(vx * vx + vy * vy);
        float maxClamp = num46 * LunarAi006CrawltipedeSpeedClampMaxFactor;
        float minClamp = num46 * LunarAi006CrawltipedeSpeedClampMinFactor;
        if (speed > 0f)
        {
            if (speed > maxClamp)
            {
                float scale = maxClamp / speed;
                vx *= scale;
                vy *= scale;
            }
            else if (speed < minClamp)
            {
                float scale = minClamp / speed;
                vx *= scale;
                vy *= scale;
            }
        }

        float sepRadius = ctx.FloorFound
            ? LunarAi006CrawltipedeSeparationRadiusFloorPx
            : LunarAi006CrawltipedeSeparationRadiusNearPx;
        float sepPush = ctx.FloorFound
            ? LunarAi006CrawltipedeSeparationPushFloorPx
            : LunarAi006CrawltipedeSeparationPushNearPx;
        if (ctx.OtherHeadDeltasScreenPx != null)
        {
            foreach (Vector2 delta in ctx.OtherHeadDeltasScreenPx)
            {
                float distance = delta.Length();
                if (distance >= sepRadius || distance <= 0.000001f) continue;
                Vector2 push = delta / distance * sepPush;
                num49 -= push.X;
                num50 -= push.Y;
            }
        }

        // quantize target and self to 16 px truncating grid
        static float Snap(float value) =>
            (int)(value / LunarAi006CrawltipedeGridStepPx) *
            LunarAi006CrawltipedeGridStepPx;
        float qx = Snap(num49) - Snap(ctx.SelfCenterScreenPx.X);
        float qy = Snap(num50) - Snap(ctx.SelfCenterScreenPx.Y);
        float num63 = Mathf.Sqrt(qx * qx + qy * qy);
        if (num63 > 0.000001f)
        {
            float num68 = num46 / num63;
            qx *= num68;
            qy *= num68;
        }
        else
        {
            qx = 0f;
            qy = 0f;
        }
        float num66 = Mathf.Abs(qx);
        float num67 = Mathf.Abs(qy);
        bool sameSign =
            (vx > 0f && qx > 0f) ||
            (vx < 0f && qx < 0f) ||
            (vy > 0f && qy > 0f) ||
            (vy < 0f && qy < 0f);
        if (sameSign)
        {
            if (vx < qx) vx += num47;
            else if (vx > qx) vx -= num47;
            if (vy < qy) vy += num47;
            else if (vy > qy) vy -= num47;
            if (Mathf.Abs(qy) < num46 * 0.2f &&
                ((vx > 0f && qx < 0f) ||
                 (vx < 0f && qx > 0f)))
            {
                if (vy > 0f) vy += num47 * 2f;
                else vy -= num47 * 2f;
            }
            if (Mathf.Abs(qx) < num46 * 0.2f &&
                ((vy > 0f && qy < 0f) ||
                 (vy < 0f && qy > 0f)))
            {
                if (vx > 0f) vx += num47 * 2f;
                else vx -= num47 * 2f;
            }
        }
        else if (num66 > num67)
        {
            if (vx < qx) vx += num47 * 1.1f;
            else if (vx > qx) vx -= num47 * 1.1f;
            if (Mathf.Abs(vx) + Mathf.Abs(vy) < num46 * 0.5f)
            {
                if (vy > 0f) vy += num47;
                else vy -= num47;
            }
        }
        else
        {
            if (vy < qy) vy += num47 * 1.1f;
            else if (vy > qy) vy -= num47 * 1.1f;
            if (Mathf.Abs(vx) + Mathf.Abs(vy) < num46 * 0.5f)
            {
                if (vx > 0f) vx += num47;
                else vx -= num47;
            }
        }
        state.VelocityPx = axis * vx + Vector3.Up * (-vy);
        state.RotationRadians = Mathf.Atan2(vy, vx) + Mathf.Pi / 2f;
        return state;
    }

    private bool _lunarAi006CrawltipedeActive;
    private bool _lunarAi006CrawltipedeSegmentActive;
    private bool _lunarAi006CrawltipedeIsTail;
    private int _lunarAi006CrawltipedeSegmentIndex = -1;
    private LunarEnemy? _lunarAi006CrawltipedeHead;
    private Ai006CrawltipedeHeadState _lunarAi006CrawltipedeHeadState;
    private Ai006CrawltipedeTailState _lunarAi006CrawltipedeTailState;
    private float _lunarAi006CrawltipedeAccumulator;
    private float _lunarAi006CrawltipedeTailAccumulator;
    private bool _lunarAi006CrawltipedeTailJustHit;
    private float _lunarAi006CrawltipedeSegmentRotationRadians;
    private bool _lunarAi006CrawltipedeSpawned;
    private Vector3 _lunarAi006CrawltipedeHeading = Vector3.Right;
    private readonly List<LunarEnemy> _lunarAi006CrawltipedeSegments = [];
    private LunarEnemy? _lunarAi006CrawltipedeTail;
    private int _lunarAi006CrawltipedeDamagePropagated;

    public bool IsLunarAi006Crawltipede => _lunarAi006CrawltipedeActive;
    public bool IsLunarAi006CrawltipedeSegment =>
        _lunarAi006CrawltipedeSegmentActive;
    public bool IsLunarAi006CrawltipedeTail =>
        _lunarAi006CrawltipedeSegmentActive &&
        _lunarAi006CrawltipedeIsTail;
    public int LunarAi006CrawltipedeSegmentIndex =>
        _lunarAi006CrawltipedeSegmentIndex;
    public LunarEnemy? LunarAi006CrawltipedeHead =>
        _lunarAi006CrawltipedeHead;
    public LunarEnemy? LunarAi006CrawltipedeTail =>
        _lunarAi006CrawltipedeTail;
    public int LunarAi006CrawltipedeSegmentCountSpawned =>
        _lunarAi006CrawltipedeSegments.Count;
    public int LunarAi006CrawltipedeBodyCountSpawned => Mathf.Max(0,
        _lunarAi006CrawltipedeSegments.Count - 1);
    public bool LunarAi006CrawltipedeChainSpawned =>
        _lunarAi006CrawltipedeSpawned;
    public Vector3 LunarAi006CrawltipedeVelocityPx =>
        _lunarAi006CrawltipedeHeadState.VelocityPx;
    public float LunarAi006CrawltipedeRotationRadians =>
        _lunarAi006CrawltipedeHeadState.RotationRadians;
    public float LunarAi006CrawltipedeActiveMaxSpeedPx =>
        _lunarAi006CrawltipedeHeadState.ActiveMaxSpeedPx;
    public float LunarAi006CrawltipedeActiveAccelPx =>
        _lunarAi006CrawltipedeHeadState.ActiveAccelPx;
    public bool LunarAi006CrawltipedeFloorFound =>
        _lunarAi006CrawltipedeHeadState.FloorFound;
    public bool LunarAi006CrawltipedeHoverTargetActive =>
        _lunarAi006CrawltipedeHeadState.HoverTargetActive;
    public bool LunarAi006CrawltipedeUsedFloorOffsetTarget =>
        _lunarAi006CrawltipedeHeadState.UsedFloorOffsetTarget;
    public Vector3 LunarAi006CrawltipedeHeading =>
        _lunarAi006CrawltipedeHeading;
    public float LunarAi006CrawltipedeSegmentRotationRadians =>
        _lunarAi006CrawltipedeSegmentRotationRadians;
    public float LunarAi006CrawltipedeTailLocalAi2 =>
        _lunarAi006CrawltipedeTailState.LocalAi2;
    public float LunarAi006CrawltipedeTailLocalAi3 =>
        _lunarAi006CrawltipedeTailState.LocalAi3;
    public int LunarAi006CrawltipedeDamagePropagated =>
        _lunarAi006CrawltipedeDamagePropagated;

    private void ConfigureLunarAi006Crawltipede()
    {
        _lunarAi006CrawltipedeActive = TypeId is
            "SolarCrawltipede" or "SolarCrawltipedeHead" or
            "LunarEnemy_412";
        if (!_lunarAi006CrawltipedeActive) return;
        IsFlying = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        DamageImmune = true;
        if (Health != null)
        {
            // Entity._Ready already applied registry stats + difficulty scaling.
            Health.KnockbackResistance = 1f;
        }
        _lunarAi006CrawltipedeHeadState = default;
        _lunarAi006CrawltipedeAccumulator = 0f;
        _lunarAi006CrawltipedeSpawned = false;
        _lunarAi006CrawltipedeSegments.Clear();
        _lunarAi006CrawltipedeTail = null;
        _lunarAi006CrawltipedeDamagePropagated = 0;
        _lunarAi006CrawltipedeHeading = Vector3.Right;
        Player? target = ResolveLunarAi006CrawlPlayer();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                _lunarAi006CrawltipedeHeading = flat.Normalized();
        }
        // The actual 31-entity chain replaces the legacy 7-node visual trail.
        foreach (Node3D trail in _trailNodes)
            trail.Visible = false;
    }

    private void ConfigureLunarAi006CrawltipedeSegment()
    {
        _lunarAi006CrawltipedeSegmentActive = TypeId is
            "SolarCrawltipedeBody" or "SolarCrawltipedeTail" or
            "LunarEnemy_413" or "LunarEnemy_414";
        if (!_lunarAi006CrawltipedeSegmentActive) return;
        _lunarAi006CrawltipedeIsTail =
            TypeId is "SolarCrawltipedeTail" or "LunarEnemy_414";
        IsFlying = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        int npcId = _lunarAi006CrawltipedeIsTail
            ? LunarAi006CrawltipedeTailNpcId
            : LunarAi006CrawltipedeBodyNpcId;
        int baseDefense = _lunarAi006CrawltipedeIsTail
            ? LunarAi006CrawltipedeTailDefense
            : LunarAi006CrawltipedeBodyDefense;
        int baseContact = _lunarAi006CrawltipedeIsTail
            ? LunarAi006CrawltipedeTailContactDamage
            : LunarAi006CrawltipedeBodyContactDamage;
        var main = GetTree()?.CurrentScene as Main;
        var scaled = NpcDifficultyScaling.ApplyForMain(main, npcId,
            (int)LunarAi006CrawltipedeHeadMaxHealth, baseDefense,
            baseContact, 1f);
        if (Health != null)
        {
            Health.MaxHealth = scaled.LifeMax;
            Health.CurrentHealth = scaled.LifeMax;
            Health.Defense = scaled.Defense;
            Health.KnockbackResistance = 1f;
            if (_lunarAi006CrawltipedeIsTail)
                DamageImmune = false;
            else
                DamageImmune = true;
        }
        ContactDamage = scaled.Damage;
        _lunarAi006CrawltipedeTailState = default;
        _lunarAi006CrawltipedeTailAccumulator = 0f;
        _lunarAi006CrawltipedeTailJustHit = false;
        _lunarAi006CrawltipedeSegmentRotationRadians = 0f;
    }

    private Player? ResolveLunarAi006CrawlPlayer()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0
            ? players[0] as Player
            : null;
    }

    private bool TryTickLunarAi006Crawltipede(float dt)
    {
        if (!_lunarAi006CrawltipedeActive || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi006CrawlPlayer();
        if (target == null) return true;
        _lunarAi006CrawltipedeAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi006CrawltipedeAccumulator);
        if (steps <= 0) return true;
        _lunarAi006CrawltipedeAccumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi006CrawltipedeHeadRuntimeTick(target);
        }
        return true;
    }

    private bool TryTickLunarAi006CrawltipedeSegment(float dt)
    {
        if (!_lunarAi006CrawltipedeSegmentActive || IsDead) return false;
        if (!_lunarAi006CrawltipedeIsTail) return true;
        if (dt <= 0f) return true;
        _lunarAi006CrawltipedeTailAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi006CrawltipedeTailAccumulator);
        if (steps <= 0) return true;
        _lunarAi006CrawltipedeTailAccumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            bool justHit = _lunarAi006CrawltipedeTailJustHit && i == 0;
            if (i == 0) _lunarAi006CrawltipedeTailJustHit = false;
            _lunarAi006CrawltipedeTailState =
                StepLunarAi006CrawltipedeTailState(
                    _lunarAi006CrawltipedeTailState, justHit);
        }
        return true;
    }

    private void SpawnLunarAi006CrawltipedeChain()
    {
        string[] types = BuildLunarAi006CrawltipedeSegmentTypes();
        _lunarAi006CrawltipedeSegments.Clear();
        _lunarAi006CrawltipedeTail = null;
        for (int i = 0; i < types.Length; i++)
        {
            LunarEnemy? segment = CreateLunarAi006CrawltipedeSegment(
                types[i], i, GlobalPosition);
            if (segment == null) continue;
            _lunarAi006CrawltipedeSegments.Add(segment);
            if (i == types.Length - 1)
                _lunarAi006CrawltipedeTail = segment;
        }
        _lunarAi006CrawltipedeSpawned = true;
    }

    private LunarEnemy? CreateLunarAi006CrawltipedeSegment(string typeId,
        int index, Vector3 worldPosition)
    {
        if (!LunarEnemyCatalog.TryGet(typeId, out var def)) return null;
        var segment = new LunarEnemy
        {
            Name = typeId,
            TypeId = typeId,
            PillarTypeId = string.Empty,
            SkipRegistryDefaults = true,
            CollisionLayer = 1,
            CollisionMask = 0,
        };
        var collider = new CollisionShape3D
        {
            Name = "HitCollider",
            Shape = new SphereShape3D { Radius = def.ColliderRadius },
        };
        segment.AddChild(collider);
        segment.HitCollider = collider;
        var raw = LocalAssets.RawImage(def.SpriteName);
        int rows = def.Frames > 0 ? def.Frames : 1;
        int frameHeight = raw != null
            ? Mathf.Max(1, raw.GetHeight() / rows)
            : 1;
        var sprite = new Hd2dSprite
        {
            Name = "Hd2dSprite",
            SpriteName = def.SpriteName,
            TotalFrames = def.Frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = def.Frames,
            AnimationFps = 10f,
            PixelWorldSize = def.PixelWorldSize,
            BottomOffsetY = -frameHeight * def.PixelWorldSize * 0.5f,
            AlwaysAnimate = true,
        };
        segment.AddChild(sprite);
        segment.BodyMesh = sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        var health = new HealthComponent { Name = "Health" };
        segment.AddChild(health);
        segment.Health = health;
        var loot = new LootComponent { Name = "Loot", LootTable = [] };
        segment.AddChild(loot);
        segment.Loot = loot;
        segment.DroppedItemScene = DroppedItemScene;
        segment.DropParent = GetParent() as Node3D;
        segment.Player = Player;
        AddChild(segment);
        segment._lunarAi006CrawltipedeHead = this;
        segment._lunarAi006CrawltipedeSegmentIndex = index;
        segment.GlobalPosition = worldPosition;
        return segment;
    }

    private void StepLunarAi006CrawltipedeHeadRuntimeTick(Player target)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (!_lunarAi006CrawltipedeSpawned)
        {
            _lunarAi006CrawltipedeSpawned = true;
            if (main?.Network?.IsClient != true)
                SpawnLunarAi006CrawltipedeChain();
        }
        if (_lunarAi006CrawltipedeSegments.Count > 0 &&
            !LunarAi006CrawltipedeChainIntact())
        {
            KillLunarAi006CrawltipedeHeadFromChainBreak();
            return;
        }
        bool targetAvailable = GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        if (targetAvailable)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                _lunarAi006CrawltipedeHeading = flat.Normalized();
        }
        if (_lunarAi006CrawltipedeHeading.LengthSquared() < 0.000001f)
            _lunarAi006CrawltipedeHeading = Vector3.Right;
        Vector3 axis = _lunarAi006CrawltipedeHeading;
        float pixel = Enemy.Ai003FighterPixel;
        Vector3 selfPx = GlobalPosition / pixel;
        Vector3 targetPx = target.GlobalPosition / pixel;
        float selfH = new Vector3(selfPx.X, 0f, selfPx.Z).Dot(axis);
        float targetH = new Vector3(targetPx.X, 0f, targetPx.Z).Dot(axis);
        Vector2 selfScreen = new(selfH, -selfPx.Y);
        Vector2 playerScreen = new(targetH, -targetPx.Y);
        float playerTopScreenY =
            -(targetPx.Y + target.FeetOffsetY / pixel);

        bool floorFound = false;
        float floorTopScreenY = 0f;
        if (main?.Terrain != null)
        {
            var terrain = main.Terrain;
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3I pcell = FluidSystem.WorldToCell(target.GlobalPosition);
                int bestDy = int.MaxValue;
                int foundCellY = 0;
                int foundCellX = pcell.X;
                int foundCellZ = pcell.Z;
                int half = LunarAi006CrawltipedeFloorScanHalfColumns;
                for (int dx = -half; dx <= half; dx++)
                {
                    for (int dz = -half; dz <= half; dz++)
                    {
                        for (int dy = 0;
                             dy <= LunarAi006CrawltipedeFloorScanDepthTiles;
                             dy++)
                        {
                            var cell = new Vector3I(pcell.X + dx,
                                pcell.Y - dy, pcell.Z + dz);
                            if (!Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                                continue;
                            if (dy < bestDy)
                            {
                                bestDy = dy;
                                foundCellY = cell.Y;
                                foundCellX = cell.X;
                                foundCellZ = cell.Z;
                                floorFound = true;
                            }
                            break;
                        }
                    }
                }
                if (floorFound)
                {
                    Vector3 topWorld = terrain.ToGlobal(new Vector3(
                        foundCellX + 0.5f, foundCellY + 1f,
                        foundCellZ + 0.5f));
                    floorTopScreenY = -(topWorld.Y / pixel);
                }
            }
        }

        var otherDeltas = new List<Vector2>();
        var nodes = GetTree()?.GetNodesInGroup("lunar_enemy");
        if (nodes != null)
        {
            foreach (Node node in nodes)
            {
                if (node is not LunarEnemy other ||
                    ReferenceEquals(other, this) ||
                    !GodotObject.IsInstanceValid(other) ||
                    other.IsQueuedForDeletion() || other.IsDead ||
                    !other.IsLunarAi006Crawltipede)
                    continue;
                Vector3 otherPx = other.GlobalPosition / pixel;
                float otherH = new Vector3(otherPx.X, 0f, otherPx.Z).Dot(axis);
                Vector2 otherScreen = new(otherH, -otherPx.Y);
                otherDeltas.Add(otherScreen - selfScreen);
            }
        }

        var ctx = new Ai006CrawltipedeHeadContext
        {
            HorizontalAxis = axis,
            TargetAvailable = targetAvailable,
            SelfCenterScreenPx = selfScreen,
            PlayerCenterScreenPx = playerScreen,
            PlayerTopScreenYPx = playerTopScreenY,
            FloorFound = floorFound,
            FloorTopScreenYPx = floorTopScreenY,
            OtherHeadDeltasScreenPx = otherDeltas.ToArray(),
        };
        _lunarAi006CrawltipedeHeadState =
            StepLunarAi006CrawltipedeHead(
                _lunarAi006CrawltipedeHeadState, in ctx);
        Vector3 previousHeadPosition = GlobalPosition;
        GlobalPosition += _lunarAi006CrawltipedeHeadState.VelocityPx * pixel;
        Vector3 headDelta = GlobalPosition - previousHeadPosition;
        Velocity = _lunarAi006CrawltipedeHeadState.VelocityPx *
            (pixel * 60f);
        // Segments are child nodes and inherit head translation; undo that
        // inherited delta so follower math uses their previous world position.
        if (headDelta.LengthSquared() > 0.00000001f)
        {
            foreach (LunarEnemy segment in _lunarAi006CrawltipedeSegments)
            {
                if (segment == null ||
                    !GodotObject.IsInstanceValid(segment) ||
                    segment.IsQueuedForDeletion())
                    continue;
                segment.GlobalPosition -= headDelta;
            }
        }
        UpdateLunarAi006CrawltipedeSegments(axis, pixel);
    }

    private bool LunarAi006CrawltipedeChainIntact()
    {
        foreach (LunarEnemy segment in _lunarAi006CrawltipedeSegments)
        {
            if (segment == null || !GodotObject.IsInstanceValid(segment) ||
                segment.IsQueuedForDeletion() || segment.IsDead)
                return false;
        }
        return true;
    }

    private void KillLunarAi006CrawltipedeHeadFromChainBreak()
    {
        if (IsDead || !GodotObject.IsInstanceValid(this)) return;
        _lunarAi006CrawltipedeSegments.Clear();
        _lunarAi006CrawltipedeTail = null;
        Health?.ApplyTrueDamage((int)LunarAi006CrawltipedeHeadMaxHealth);
    }

    private void UpdateLunarAi006CrawltipedeSegments(Vector3 axis,
        float pixel)
    {
        Vector3 parent = GlobalPosition;
        foreach (LunarEnemy segment in _lunarAi006CrawltipedeSegments)
        {
            if (segment == null ||
                !GodotObject.IsInstanceValid(segment) ||
                segment.IsQueuedForDeletion() || segment.IsDead)
                continue;
            Vector3 parentPx = parent / pixel;
            Vector3 selfPx = segment.GlobalPosition / pixel;
            Vector2 parentScreen = new(
                new Vector3(parentPx.X, 0f, parentPx.Z).Dot(axis),
                -parentPx.Y);
            Vector2 selfScreen = new(
                new Vector3(selfPx.X, 0f, selfPx.Z).Dot(axis),
                -selfPx.Y);
            segment._lunarAi006CrawltipedeSegmentRotationRadians =
                ComputeLunarAi006CrawltipedeSegmentRotationRadians(
                    parentScreen, selfScreen);
            Vector3 newPosPx =
                ComputeLunarAi006CrawltipedeSegmentPositionPx(
                    parentPx, selfPx);
            segment.GlobalPosition = newPosPx * pixel;
            segment.Velocity = Vector3.Zero;
            Vector3 linkDirection = parent - segment.GlobalPosition;
            if (linkDirection.LengthSquared() > 0.000001f &&
                segment.GetNodeOrNull<Node3D>("Enemy3dModel") is { } model)
                EnemyModel3D.OrientForwardZ(model, linkDirection);
            parent = segment.GlobalPosition;
        }
    }

    private void ApplyLunarAi006CrawltipedeTailDamage(int actualDamage)
    {
        if (actualDamage <= 0) return;
        LunarEnemy? head = _lunarAi006CrawltipedeHead;
        if (head == null || !GodotObject.IsInstanceValid(head) ||
            head.IsDead || head.Health == null)
            return;
        head._lunarAi006CrawltipedeDamagePropagated += actualDamage;
        int hpBefore = head.Health.CurrentHealth;
        int applied = Mathf.Min(hpBefore, actualDamage);
        head.Health.ApplyTrueDamage(applied);
        int hp = head.Health.CurrentHealth;
        foreach (LunarEnemy segment in head._lunarAi006CrawltipedeSegments)
        {
            if (segment == null ||
                !GodotObject.IsInstanceValid(segment) ||
                segment.Health == null) continue;
            segment.Health.CurrentHealth = hp;
        }
        Health.CurrentHealth = hp;
    }

    public void AdvanceLunarAi006CrawltipedeTailForTest(int ticks)
    {
        if (!_lunarAi006CrawltipedeSegmentActive ||
            !_lunarAi006CrawltipedeIsTail || IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            bool justHit = _lunarAi006CrawltipedeTailJustHit;
            _lunarAi006CrawltipedeTailJustHit = false;
            _lunarAi006CrawltipedeTailState =
                StepLunarAi006CrawltipedeTailState(
                    _lunarAi006CrawltipedeTailState, justHit);
        }
    }

    public void ResetLunarAi006CrawltipedeStateForTest()
    {
        if (_lunarAi006CrawltipedeActive)
        {
            _lunarAi006CrawltipedeHeadState = default;
            _lunarAi006CrawltipedeAccumulator = 0f;
            _lunarAi006CrawltipedeDamagePropagated = 0;
            _lunarAi006CrawltipedeHeading = Vector3.Right;
            return;
        }
        if (_lunarAi006CrawltipedeSegmentActive)
        {
            _lunarAi006CrawltipedeTailState = default;
            _lunarAi006CrawltipedeTailAccumulator = 0f;
            _lunarAi006CrawltipedeTailJustHit = false;
            _lunarAi006CrawltipedeSegmentRotationRadians = 0f;
        }
    }

    public void SetLunarAi006CrawltipedeHeadStateForTest(Vector3 velocityPx)
    {
        _lunarAi006CrawltipedeHeadState.VelocityPx = velocityPx;
        _lunarAi006CrawltipedeHeadState.RotationRadians = 0f;
    }

    public void SetLunarAi006CrawltipedeHeadStateWithHeadingForTest(
        Vector3 velocityPx, float rotationRadians, Vector3 heading)
    {
        _lunarAi006CrawltipedeHeadState.VelocityPx = velocityPx;
        _lunarAi006CrawltipedeHeadState.RotationRadians =
            rotationRadians;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = Ai006CrawlNormalizeHorizontal(heading);
            if (h.LengthSquared() > 0.0001f)
                _lunarAi006CrawltipedeHeading = h;
        }
    }

    public void AdvanceLunarAi006CrawltipedeForTest(int ticks)
    {
        if (!_lunarAi006CrawltipedeActive || IsDead) return;
        var target = ResolveLunarAi006CrawlPlayer();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi006CrawltipedeHeadRuntimeTick(target);
        }
    }
}
