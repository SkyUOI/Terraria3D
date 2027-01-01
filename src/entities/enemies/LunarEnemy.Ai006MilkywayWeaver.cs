using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC.cs AI_006_Worms Milkyway Weaver 402 runtime (SetDefaults
/// 12620-12635: 1200 HP / 10 DEF / 80 DMG / knockBackResist 0, 32x32,
/// aiStyle 6, noGravity, noTileCollide, netAlways; type 402 timer
/// 43207-43252; worm steering 43900-44220; SpawnStardustMark_StardustWorm
/// 37118-37188) and Projectile 540 Stardust Mark AI_103
/// (Projectile.cs 28746-28775). NPC 403/404 Stardust Worm Body/Tail have no
/// vanilla 1.4.6.2 spawn path (the head 402 is a single entity); the existing
/// visual trail nodes remain a presentation approximation driven by the
/// head's movement path.
/// </summary>
public partial class LunarEnemy
{
    public const int LunarAi006MilkywayWeaverNpcId = 402;
    public const int LunarAi006StardustCellBigNpcId = 405;
    public const int LunarAi006StardustFlowInvaderNpcId = 407;
    public const float LunarAi006MaxSpeedPx = 9f;
    public const float LunarAi006AccelPx = 0.3f;
    public const float LunarAi006TimerMax = 600f;
    public const float LunarAi006SlowStartTick = 570f;
    public const float LunarAi006SlowMidTick = 285f;
    public const float LunarAi006SlowMaxFactor = 0.5f;
    public const float LunarAi006MarkResetSpeedPx = 6f;
    public const float LunarAi006GridStepPx = 16f;
    public const float LunarAi006PlayerCenterUpPx = 0f;
    public const int LunarAi006MarkTierMin = 3;
    public const int LunarAi006MarkTierMaxExclusive = 6;
    public const int LunarAi006BranchBudgetMin = 0;
    public const int LunarAi006BranchBudgetMaxExclusive = 4;
    public const float LunarAi006MarkBaseSpeedPx = 100f;
    public const float LunarAi006MarkExtraSpeedPx = 50f;
    public const float LunarAi006MarkFirstExtraSpeedPx = 100f;
    public const float LunarAi006MarkFanAngleRadians = MathF.PI / 4f;
    public const int LunarAi006MarkDepthTickStep = 10;
    public const float LunarAi006MarkScaleMin = 0.5f;
    public const float LunarAi006MarkScaleRange = 0.5f;

    public struct Ai006MilkywayState
    {
        public float Ai2;
        public Vector3 VelocityPx; // Godot world X/Y-up/Z pixels per tick
        public float RotationRadians;
        public bool SpawnMarkTriggered;
        public bool TimerReset;
    }

    public struct Ai006MilkywayStepContext
    {
        public bool TargetAvailable;
        public Vector3 HorizontalAxis; // normalized horizontal XZ axis
        public Vector2 QuantizedTargetDeltaPx; // x along axis, y screen-down
    }

    public sealed class LunarAi006Rng
    {
        public Func<int, int, int> Next = (min, _) => min;
        public Func<float> NextFloat = () => 0f;
    }

    public sealed class LunarAi006MarkSpec
    {
        public Vector2 PositionPx { get; set; }
        public Vector2 VelocityPx { get; set; }
        public float Ai0 { get; set; }
        public float Scale { get; set; }
        public bool SpawnsSelectedEnemy { get; set; }
    }

    public sealed class LunarAi006MarkPlan
    {
        public string SelectedEnemyTypeId { get; set; } = string.Empty;
        public List<LunarAi006MarkSpec> Marks { get; } = [];
    }

    private static Vector3 Ai006NormalizeHorizontal(Vector3 value)
    {
        value.Y = 0f;
        return value.LengthSquared() > 0.000001f
            ? value.Normalized()
            : Vector3.Zero;
    }

    /// <summary>
    /// Vanilla 402 timer block (NPC.cs 43207-43252): ai[2]++ each tick;
    /// velocity >= 1 and ai2 <= 570 multiplies velocity by
    /// Remap(ai2, 285, 570, 1, 0.5); at ai2 == 570 requests Stardust Marks
    /// and resets velocity to SafeNormalize(v)*6; ai2 >= 600 resets to 0.
    /// </summary>
    public static Ai006MilkywayState StepLunarAi006MilkywayTimer(
        Ai006MilkywayState state)
    {
        state.SpawnMarkTriggered = false;
        state.TimerReset = false;
        state.Ai2 += 1f;
        float num3 = LunarAi006TimerMax;
        float num4 = LunarAi006SlowStartTick;
        if (state.VelocityPx.Length() >= 1f && state.Ai2 <= num4)
        {
            float t = Mathf.Clamp(
                (state.Ai2 - num4 * 0.5f) /
                    (num4 - num4 * 0.5f),
                0f, 1f);
            float factor = Mathf.Lerp(1f,
                LunarAi006SlowMaxFactor, t);
            state.VelocityPx *= factor;
        }
        if (state.Ai2 == num4)
        {
            state.SpawnMarkTriggered = true;
            Vector3 velocity = state.VelocityPx;
            state.VelocityPx = velocity.LengthSquared() > 0.000001f
                ? velocity.Normalized() * LunarAi006MarkResetSpeedPx
                : Vector3.Zero;
        }
        if (state.Ai2 >= num3)
            state.Ai2 = 0f;
        return state;
    }

    /// <summary>
    /// Vanilla AI_006 head steering for type 402 (NPC.cs 43839-44220).
    /// 2D screen X maps onto the horizontal XZ axis toward the target and
    /// screen Y-down maps to -Godot Y; the quantized 16 px grid delta is
    /// supplied by the caller. Steering uses 9 px/tick max and 0.3 accel.
    /// </summary>
    public static Ai006MilkywayState StepLunarAi006MilkywaySteering(
        Ai006MilkywayState state, in Ai006MilkywayStepContext ctx)
    {
        Vector3 axis = Ai006NormalizeHorizontal(ctx.HorizontalAxis);
        if (axis.LengthSquared() < 0.000001f) axis = Vector3.Right;
        float num46 = LunarAi006MaxSpeedPx;
        float num47 = LunarAi006AccelPx;
        float num49 = ctx.QuantizedTargetDeltaPx.X;
        float num50 = ctx.QuantizedTargetDeltaPx.Y;
        float vx = state.VelocityPx.Dot(axis);
        float vy = -state.VelocityPx.Y; // Terraria screen Y-down
        float num66 = Mathf.Abs(num49);
        float num67 = Mathf.Abs(num50);
        float num63 = Mathf.Sqrt(num49 * num49 + num50 * num50);
        if (num63 > 0.000001f)
        {
            float num68 = num46 / num63;
            num49 *= num68;
            num50 *= num68;
        }
        else
        {
            num49 = 0f;
            num50 = 0f;
        }
        num66 = Mathf.Abs(num49);
        num67 = Mathf.Abs(num50);

        bool sameSign =
            (vx > 0f && num49 > 0f) ||
            (vx < 0f && num49 < 0f) ||
            (vy > 0f && num50 > 0f) ||
            (vy < 0f && num50 < 0f);
        if (sameSign)
        {
            if (vx < num49) vx += num47;
            else if (vx > num49) vx -= num47;
            if (vy < num50) vy += num47;
            else if (vy > num50) vy -= num47;
            if (Mathf.Abs(num50) < num46 * 0.2f &&
                ((vx > 0f && num49 < 0f) ||
                 (vx < 0f && num49 > 0f)))
            {
                if (vy > 0f) vy += num47 * 2f;
                else vy -= num47 * 2f;
            }
            if (Mathf.Abs(num49) < num46 * 0.2f &&
                ((vy > 0f && num50 < 0f) ||
                 (vy < 0f && num50 > 0f)))
            {
                if (vx > 0f) vx += num47 * 2f;
                else vx -= num47 * 2f;
            }
        }
        else if (num66 > num67)
        {
            if (vx < num49) vx += num47 * 1.1f;
            else if (vx > num49) vx -= num47 * 1.1f;
            if (Mathf.Abs(vx) + Mathf.Abs(vy) < num46 * 0.5f)
            {
                if (vy > 0f) vy += num47;
                else vy -= num47;
            }
        }
        else
        {
            if (vy < num50) vy += num47 * 1.1f;
            else if (vy > num50) vy -= num47 * 1.1f;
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

    public static Ai006MilkywayState StepLunarAi006MilkywayTick(
        Ai006MilkywayState state, in Ai006MilkywayStepContext ctx)
    {
        state = StepLunarAi006MilkywayTimer(state);
        return StepLunarAi006MilkywaySteering(state, in ctx);
    }

    /// <summary>Vanilla 16 px truncating grid snap on a 2D self/target delta.</summary>
    public static Vector2 QuantizeLunarAi006TargetDeltaPx(
        Vector2 selfCenterPx, Vector2 targetCenterPx)
    {
        static float Snap(float value) =>
            (int)(value / LunarAi006GridStepPx) * LunarAi006GridStepPx;
        return new Vector2(
            Snap(targetCenterPx.X) - Snap(selfCenterPx.X),
            Snap(targetCenterPx.Y) - Snap(selfCenterPx.Y));
    }

    /// <summary>
    /// Vanilla SpawnStardustMark_StardustWorm (NPC.cs 37118-37188): selects
    /// one of 405/402/407 by live caps, then builds the BFS branching pattern
    /// of stationary Projectile 540 markers. Only the final spawned marker
    /// receives localAI[0] = selected NPC id.
    /// </summary>
    public static LunarAi006MarkPlan BuildLunarAi006StardustMarkPlan(
        int count405, int count406, int count402, int count407,
        LunarAi006Rng rng)
    {
        var plan = new LunarAi006MarkPlan();
        var candidates = new List<string>();
        if (count405 + count406 < 2)
            candidates.Add("StardustCellBig");
        if (count402 < 3)
            candidates.Add("StardustMilkywayWeaver");
        if (count407 < 1)
            candidates.Add("StardustFlowInvader");
        if (candidates.Count == 0) return plan;

        int selectedIndex = rng.Next(0, candidates.Count);
        selectedIndex = Math.Clamp(selectedIndex, 0,
            candidates.Count - 1);
        string selected = candidates[selectedIndex];
        plan.SelectedEnemyTypeId = selected;

        int num2 = rng.Next(LunarAi006MarkTierMin,
            LunarAi006MarkTierMaxExclusive);
        int num3 = rng.Next(LunarAi006BranchBudgetMin,
            LunarAi006BranchBudgetMaxExclusive);
        num2 = Math.Max(1, num2);
        num3 = Math.Max(0, num3);
        var list2 = new List<(Vector2 Item, int Remaining, int Sign)>
        {
            (Vector2.Zero, num2, 0),
        };
        int num5 = 0;
        int num6 = list2.Count;
        int safety = 0;
        while (list2.Count > 0 && safety++ < 4096)
        {
            var node = list2[0];
            int num7 = 1;
            int num8 = 1;
            if (num5 > 0 && num3 > 0 &&
                (rng.Next(0, 3) != 0 || num5 == 1))
            {
                num8 = rng.Next(0, Math.Max(1, node.Remaining));
                num7++;
                num3--;
            }
            for (int i = 0; i < num7; i++)
            {
                int num9 = node.Sign;
                if (num5 == 0)
                    num9 = rng.Next(0, 2) == 0 ? -1 : 1;
                else if (i == 1)
                    num9 *= -1;
                bool evenLevel = num5 % 2 == 0;
                float num10 = (evenLevel ? 0f : MathF.PI) +
                    (0.5f - rng.NextFloat()) *
                        LunarAi006MarkFanAngleRadians +
                    (float)num9 * LunarAi006MarkFanAngleRadians *
                        (evenLevel ? 1f : -1f);
                float num11 = LunarAi006MarkBaseSpeedPx +
                    LunarAi006MarkExtraSpeedPx * rng.NextFloat();
                int num12 = node.Remaining;
                if (i != 0) num12 = num8;
                if (num5 == 0)
                {
                    num10 = (0.5f - rng.NextFloat()) *
                        LunarAi006MarkFanAngleRadians;
                    num11 = LunarAi006MarkBaseSpeedPx +
                        LunarAi006MarkFirstExtraSpeedPx *
                            rng.NextFloat();
                }
                Vector2 vector = new Vector2(0f, -1f)
                    .Rotated(num10) * num11;
                if (num12 - 1 < 0)
                    vector = Vector2.Zero;
                plan.Marks.Add(new LunarAi006MarkSpec
                {
                    PositionPx = node.Item,
                    VelocityPx = vector,
                    Ai0 = -(float)num5 * LunarAi006MarkDepthTickStep,
                    Scale = LunarAi006MarkScaleMin +
                        rng.NextFloat() * LunarAi006MarkScaleRange,
                });
                if (num5 < num2 && node.Remaining > 0)
                {
                    list2.Add((node.Item + vector, num12 - 1, num9));
                }
            }
            list2.RemoveAt(0);
            if (--num6 == 0)
            {
                num6 = list2.Count;
                num5++;
            }
        }
        if (plan.Marks.Count > 0)
        {
            plan.Marks[^1].SpawnsSelectedEnemy = true;
        }
        else
        {
            plan.SelectedEnemyTypeId = string.Empty;
        }
        return plan;
    }

    private bool _lunarAi006Active;
    private Ai006MilkywayState _lunarAi006State;
    private float _lunarAi006Accumulator;
    private Vector3 _lunarAi006Heading = Vector3.Right;
    private int _lunarAi006MarkBursts;
    private int _lunarAi006MarkProjectilesSpawned;
    private string _lunarAi006LastMarkEnemyType = string.Empty;

    public bool IsLunarAi006MilkywayWeaver => _lunarAi006Active;
    public float LunarAi006Ai2 => _lunarAi006State.Ai2;
    public Vector3 LunarAi006VelocityPx => _lunarAi006State.VelocityPx;
    public float LunarAi006RotationRadians =>
        _lunarAi006State.RotationRadians;
    public Vector3 LunarAi006Heading => _lunarAi006Heading;
    public int LunarAi006MarkBursts => _lunarAi006MarkBursts;
    public int LunarAi006MarkProjectilesSpawned =>
        _lunarAi006MarkProjectilesSpawned;
    public string LunarAi006LastMarkEnemyType =>
        _lunarAi006LastMarkEnemyType;

    private void ConfigureLunarAi006MilkywayWeaver()
    {
        _lunarAi006Active = TypeId is
            "StardustMilkywayWeaver" or "StardustWormHead" or
            "LunarEnemy_402";
        if (!_lunarAi006Active) return;
        IsFlying = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        if (Health != null)
        {
            // Repository Health.KnockbackResistance is inverted: 1 - vanilla
            // knockBackResist 0 => 1 (immune to knockback displacement).
            Health.KnockbackResistance = 1f;
        }
        _lunarAi006State = default;
        _lunarAi006Accumulator = 0f;
        _lunarAi006Heading = Vector3.Right;
        _lunarAi006MarkBursts = 0;
        _lunarAi006MarkProjectilesSpawned = 0;
        _lunarAi006LastMarkEnemyType = string.Empty;
        Player? target = ResolveLunarAi006Player();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                _lunarAi006Heading = flat.Normalized();
            else if (_lunarAi006Heading.LengthSquared() < 0.0001f)
                _lunarAi006Heading = Vector3.Right;
        }
    }

    private Player? ResolveLunarAi006Player()
    {
        if (Player != null && GodotObject.IsInstanceValid(Player))
            return Player;
        var players = GetTree()?.GetNodesInGroup("player");
        return players != null && players.Count > 0
            ? players[0] as Player
            : null;
    }

    private bool TryTickLunarAi006MilkywayWeaver(float dt)
    {
        if (!_lunarAi006Active || IsDead) return false;
        if (dt <= 0f) return true;
        var target = ResolveLunarAi006Player();
        if (target == null) return true;
        _lunarAi006Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi006Accumulator);
        if (steps <= 0) return true;
        _lunarAi006Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return true;
            StepLunarAi006RuntimeTick(target);
        }
        _definition ??= LunarEnemyCatalog.Find(TypeId);
        UpdateTrail(_definition);
        return true;
    }

    private Vector2 LunarAi006QuantizedDeltaForTarget(Player target)
    {
        float pixel = Enemy.Ai003FighterPixel;
        Vector3 selfPx = GlobalPosition / pixel;
        Vector3 targetPx = target.GlobalPosition / pixel;
        Vector3 axis = _lunarAi006Heading;
        if (axis.LengthSquared() < 0.000001f)
            axis = Vector3.Right;
        float selfH = new Vector3(selfPx.X, 0f, selfPx.Z).Dot(axis);
        float targetH = new Vector3(targetPx.X, 0f, targetPx.Z).Dot(axis);
        Vector2 selfScreen = new(selfH, -selfPx.Y);
        Vector2 targetScreen = new(targetH, -targetPx.Y);
        return QuantizeLunarAi006TargetDeltaPx(selfScreen, targetScreen);
    }

    private void StepLunarAi006RuntimeTick(Player target)
    {
        var main = GetTree()?.CurrentScene as Main;
        bool targetAvailable = GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        if (targetAvailable)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                _lunarAi006Heading = flat.Normalized();
        }
        if (_lunarAi006Heading.LengthSquared() < 0.000001f)
            _lunarAi006Heading = Vector3.Right;
        Vector3 axis = _lunarAi006Heading;
        Vector2 quantized = targetAvailable
            ? LunarAi006QuantizedDeltaForTarget(target)
            : Vector2.Zero;
        var ctx = new Ai006MilkywayStepContext
        {
            TargetAvailable = targetAvailable,
            HorizontalAxis = axis,
            QuantizedTargetDeltaPx = quantized,
        };
        _lunarAi006State = StepLunarAi006MilkywayTick(
            _lunarAi006State, in ctx);
        if (_lunarAi006State.SpawnMarkTriggered)
            SpawnLunarAi006StardustMarks(main);
        GlobalPosition += _lunarAi006State.VelocityPx *
            Enemy.Ai003FighterPixel;
        Velocity = _lunarAi006State.VelocityPx *
            (Enemy.Ai003FighterPixel * 60f);
    }

    private int LunarAi006CountActiveTypeId(string typeId)
    {
        int count = 0;
        var nodes = GetTree()?.GetNodesInGroup("lunar_enemy");
        if (nodes == null) return 0;
        foreach (Node node in nodes)
        {
            if (!GodotObject.IsInstanceValid(node) ||
                node.IsQueuedForDeletion())
                continue;
            if (node is LunarEnemy enemy && !enemy.IsDead &&
                enemy.TypeId == typeId)
                count++;
        }
        return count;
    }

    private void SpawnLunarAi006StardustMarks(Main? main)
    {
        if (main?.Network?.IsClient == true) return;
        if (main == null) return;
        int count405 = LunarAi006CountActiveTypeId("StardustCellBig");
        int count406 = LunarAi006CountActiveTypeId("StardustCellSmall");
        int count402 = LunarAi006CountActiveTypeId(
            "StardustMilkywayWeaver");
        int count407 = LunarAi006CountActiveTypeId(
            "StardustFlowInvader");
        var rng = new LunarAi006Rng
        {
            Next = (min, max) => max > min
                ? GD.RandRange(min, max - 1)
                : min,
            NextFloat = () => GD.Randf(),
        };
        LunarAi006MarkPlan plan =
            BuildLunarAi006StardustMarkPlan(
                count405, count406, count402, count407, rng);
        if (plan.Marks.Count == 0) return;
        Vector3 heading = Ai006NormalizeHorizontal(_lunarAi006Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = Vector3.Right;
        // Map 2D pattern screen X/Y onto the vertical plane perpendicular to
        // the worm's horizontal heading (x right, y screen-down -> -Godot Y).
        Vector3 right = new(heading.Z, 0f, -heading.X);
        if (right.LengthSquared() < 0.000001f) right = Vector3.Right;
        right = right.Normalized();
        float pixel = Enemy.Ai003FighterPixel;
        int spawned = 0;
        foreach (LunarAi006MarkSpec mark in plan.Marks)
        {
            Vector3 worldCenter = GlobalPosition +
                right * (mark.PositionPx.X * pixel) +
                Vector3.Up * (-mark.PositionPx.Y * pixel);
            var marker = StardustMarkProjectile.Spawn(main, worldCenter,
                mark.VelocityPx, mark.Ai0, mark.Scale,
                mark.SpawnsSelectedEnemy
                    ? plan.SelectedEnemyTypeId
                    : string.Empty);
            if (marker != null) spawned++;
        }
        _lunarAi006MarkBursts++;
        _lunarAi006MarkProjectilesSpawned += spawned;
        _lunarAi006LastMarkEnemyType = plan.SelectedEnemyTypeId;
    }

    public void ResetLunarAi006MilkywayStateForTest()
    {
        _lunarAi006State = default;
        _lunarAi006Accumulator = 0f;
        _lunarAi006MarkBursts = 0;
        _lunarAi006MarkProjectilesSpawned = 0;
        _lunarAi006LastMarkEnemyType = string.Empty;
        _lunarAi006Heading = Vector3.Right;
        Player? target = ResolveLunarAi006Player();
        if (target != null)
        {
            Vector3 flat = target.GlobalPosition - GlobalPosition;
            flat.Y = 0f;
            if (flat.LengthSquared() > 0.0001f)
                _lunarAi006Heading = flat.Normalized();
        }
    }

    public void SetLunarAi006MilkywayStateForTest(float ai2,
        Vector3 velocityPx) =>
        SetLunarAi006MilkywayStateWithHeadingForTest(
            ai2, velocityPx, 0f, Vector3.Zero);

    public void SetLunarAi006MilkywayStateWithHeadingForTest(float ai2,
        Vector3 velocityPx, float rotationRadians, Vector3 heading)
    {
        _lunarAi006State.Ai2 = ai2;
        _lunarAi006State.VelocityPx = velocityPx;
        _lunarAi006State.RotationRadians = rotationRadians;
        if (heading.LengthSquared() > 0.0001f)
        {
            Vector3 h = Ai006NormalizeHorizontal(heading);
            if (h.LengthSquared() > 0.0001f)
                _lunarAi006Heading = h;
        }
    }

    public void AdvanceLunarAi006MilkywayForTest(int ticks)
    {
        if (!_lunarAi006Active || IsDead) return;
        var target = ResolveLunarAi006Player();
        if (target == null) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLunarAi006RuntimeTick(target);
        }
    }
}
