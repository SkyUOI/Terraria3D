using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla Blood Eel NPC 621 head / 622 body / 623 tail AI_006_Worms
/// (NPC.cs SetDefaults 14452-14505, AI_006 43151-44226).
/// Fixed-Z side-view mapping: screen X -> world X, screen Y down -> -Godot Y.
/// </summary>
public partial class BloodMoonFishingEnemy
{
    public const float Ai006EelPixel = 0.03125f;
    public const float Ai006EelWidthPx = 28f;
    public const float Ai006EelHeightPx = 28f;
    public const float Ai006EelHalfSizePx = 14f;
    public const float Ai006EelMaxSpeedPx = 15f;
    public const float Ai006EelAccelPx = 0.45f;
    public const float Ai006EelGridPx = 16f;
    public const float Ai006EelOppositeBoostRangePx = 120f;
    public const float Ai006EelSegmentSpacingPx = 24f;
    public const float Ai006EelPlayerHalfHeightPx = 21f;
    public const float Ai006EelAlphaStep = 42f;

    public struct Ai006EelState
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYScreenPx;
        public float Rotation;
        public int Direction;
        public int SpriteDirection;
        public float Alpha;
        public bool DontTakeDamage;
        public float LocalAi0;
    }

    public struct Ai006EelContext
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public bool DayTime;
    }

    public struct Ai006EelEvents
    {
        public bool SpawnDust2;
        public bool AmbientDust;
        public bool DayDespawn;

        public void Reset()
        {
            SpawnDust2 = false;
            AmbientDust = false;
            DayDespawn = false;
        }
    }

    public static float Ai006EelSnap16(float value) =>
        (int)(value / Ai006EelGridPx) * Ai006EelGridPx;

    /// <summary>One fixed 60 Hz tick of vanilla AI_006 for Blood Eel head 621.</summary>
    public static Ai006EelState StepAi006EelHead(Ai006EelState state,
        in Ai006EelContext ctx, ref Ai006EelEvents events)
    {
        events.Reset();

        state.DontTakeDamage = state.Alpha > 0f;
        if (state.DontTakeDamage)
            events.SpawnDust2 = true;
        state.Alpha -= Ai006EelAlphaStep;
        if (state.Alpha < 0f) state.Alpha = 0f;
        if (state.Alpha == 0f && Random.Shared.Next(5) == 0)
            events.AmbientDust = true;

        if (ctx.DayTime)
        {
            events.DayDespawn = true;
            state.VelocityYScreenPx += 1f;
        }

        float targetX = ctx.TargetAlive ? ctx.TargetCenterXPx : state.CenterXPx;
        float targetY = ctx.TargetAlive ? ctx.TargetCenterYPx : state.CenterYPx;

        float gridTargetX = Ai006EelSnap16(targetX);
        float gridTargetY = Ai006EelSnap16(targetY);
        float gridSelfX = Ai006EelSnap16(state.CenterXPx);
        float gridSelfY = Ai006EelSnap16(state.CenterYPx);
        float num49 = gridTargetX - gridSelfX;
        float num50 = gridTargetY - gridSelfY;
        float num63 = MathF.Sqrt(num49 * num49 + num50 * num50);
        float num66 = MathF.Abs(num49);
        float num67 = MathF.Abs(num50);

        float num46 = Ai006EelMaxSpeedPx;
        float num47 = Ai006EelAccelPx;

        if (state.VelocityXPx < 0f)
            state.SpriteDirection = 1;
        else if (state.VelocityXPx > 0f)
            state.SpriteDirection = -1;

        // type621-623 always start with flag3=true; terrain flags are bypassed.
        if (num63 > 0.0001f)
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

        bool flag8 = false;
        float absVxVy = MathF.Abs(state.VelocityXPx) +
            MathF.Abs(state.VelocityYScreenPx);
        if (((state.VelocityXPx > 0f && num49 < 0f) ||
             (state.VelocityXPx < 0f && num49 > 0f) ||
             (state.VelocityYScreenPx > 0f && num50 < 0f) ||
             (state.VelocityYScreenPx < 0f && num50 > 0f)) &&
            absVxVy > num47 / 2f && num63 < Ai006EelOppositeBoostRangePx)
        {
            flag8 = true;
            if (absVxVy < num46)
            {
                state.VelocityXPx *= 1.1f;
                state.VelocityYScreenPx *= 1.1f;
            }
        }

        bool belowOrDead = !ctx.TargetAlive ||
            state.CenterYPx - Ai006EelHalfSizePx >
            targetY - Ai006EelPlayerHalfHeightPx;
        if (belowOrDead)
        {
            flag8 = true;
            if (MathF.Abs(state.VelocityXPx) < num46 / 2f)
            {
                if (state.VelocityXPx == 0f)
                    state.VelocityXPx -= state.Direction;
                state.VelocityXPx *= 1.1f;
            }
            else if (state.VelocityYScreenPx > 0f - num46)
            {
                state.VelocityYScreenPx -= num47;
            }
        }

        if (!flag8)
        {
            bool sameSign =
                (state.VelocityXPx > 0f && num49 > 0f) ||
                (state.VelocityXPx < 0f && num49 < 0f) ||
                (state.VelocityYScreenPx > 0f && num50 > 0f) ||
                (state.VelocityYScreenPx < 0f && num50 < 0f);
            if (sameSign)
            {
                if (state.VelocityXPx < num49)
                    state.VelocityXPx += num47;
                else if (state.VelocityXPx > num49)
                    state.VelocityXPx -= num47;
                if (state.VelocityYScreenPx < num50)
                    state.VelocityYScreenPx += num47;
                else if (state.VelocityYScreenPx > num50)
                    state.VelocityYScreenPx -= num47;

                if (MathF.Abs(num50) < num46 * 0.2f &&
                    ((state.VelocityXPx > 0f && num49 < 0f) ||
                     (state.VelocityXPx < 0f && num49 > 0f)))
                {
                    if (state.VelocityYScreenPx > 0f)
                        state.VelocityYScreenPx += num47 * 2f;
                    else
                        state.VelocityYScreenPx -= num47 * 2f;
                }
                if (MathF.Abs(num49) < num46 * 0.2f &&
                    ((state.VelocityYScreenPx > 0f && num50 < 0f) ||
                     (state.VelocityYScreenPx < 0f && num50 > 0f)))
                {
                    if (state.VelocityXPx > 0f)
                        state.VelocityXPx += num47 * 2f;
                    else
                        state.VelocityXPx -= num47 * 2f;
                }
            }
            else if (num66 > num67)
            {
                if (state.VelocityXPx < num49)
                    state.VelocityXPx += num47 * 1.1f;
                else if (state.VelocityXPx > num49)
                    state.VelocityXPx -= num47 * 1.1f;
                if (MathF.Abs(state.VelocityXPx) +
                    MathF.Abs(state.VelocityYScreenPx) < num46 * 0.5f)
                {
                    if (state.VelocityYScreenPx > 0f)
                        state.VelocityYScreenPx += num47;
                    else
                        state.VelocityYScreenPx -= num47;
                }
            }
            else
            {
                if (state.VelocityYScreenPx < num50)
                    state.VelocityYScreenPx += num47 * 1.1f;
                else if (state.VelocityYScreenPx > num50)
                    state.VelocityYScreenPx -= num47 * 1.1f;
                if (MathF.Abs(state.VelocityXPx) +
                    MathF.Abs(state.VelocityYScreenPx) < num46 * 0.5f)
                {
                    if (state.VelocityXPx > 0f)
                        state.VelocityXPx += num47;
                    else
                        state.VelocityXPx -= num47;
                }
            }
        }

        state.Rotation = MathF.Atan2(state.VelocityYScreenPx,
            state.VelocityXPx) + MathF.PI / 2f;
        state.LocalAi0 = 1f; // flag3 is always true for type 621.
        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYScreenPx;
        return state;
    }

    /// <summary>One fixed 60 Hz AI_006 follow tick for a 622/623 segment.</summary>
    public static Ai006EelState StepAi006EelSegment(Ai006EelState seg,
        float predecessorCenterXPx, float predecessorCenterYPx,
        float predecessorAlpha, bool predecessorAlive,
        ref Ai006EelEvents events)
    {
        events.Reset();
        seg.DontTakeDamage = seg.Alpha > 0f;
        if (seg.DontTakeDamage)
            events.SpawnDust2 = true;
        if (predecessorAlpha < 85f)
        {
            seg.Alpha -= Ai006EelAlphaStep;
            if (seg.Alpha < 0f) seg.Alpha = 0f;
        }
        if (seg.Alpha == 0f && Random.Shared.Next(5) == 0)
            events.AmbientDust = true;
        if (!predecessorAlive) return seg;

        float dx = predecessorCenterXPx - seg.CenterXPx;
        float dy = predecessorCenterYPx - seg.CenterYPx;
        seg.Rotation = MathF.Atan2(dy, dx) + 1.57f;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist > 0.0001f)
        {
            float scale = (dist - Ai006EelSegmentSpacingPx) / dist;
            dx *= scale;
            dy *= scale;
            seg.CenterXPx += dx;
            seg.CenterYPx += dy;
            if (dx < 0f) seg.SpriteDirection = 1;
            else if (dx > 0f) seg.SpriteDirection = -1;
        }
        return seg;
    }

    private bool _ai006EelActive;
    private Ai006EelState _ai006EelHead;
    private readonly List<Ai006EelState> _ai006EelSegments = [];
    private Ai006EelEvents _ai006EelEvents;
    private float _ai006EelAccumulator;
    private float _ai006EelAnchorZ;
    private bool _ai006EelDayDespawnRequested;

    public bool IsAi006BloodEel => _ai006EelActive;
    public Ai006EelState Ai006EelHeadSnapshot => _ai006EelHead;
    public float Ai006EelHeadAlpha => _ai006EelHead.Alpha;
    public float Ai006EelHeadCenterXPx => _ai006EelHead.CenterXPx;
    public float Ai006EelHeadCenterYPx => _ai006EelHead.CenterYPx;
    public float Ai006EelHeadVelocityXPx => _ai006EelHead.VelocityXPx;
    public float Ai006EelHeadVelocityYScreenPx => _ai006EelHead.VelocityYScreenPx;
    public int Ai006EelTicksProcessed { get; private set; }
    public bool Ai006EelDayDespawnRequested => _ai006EelDayDespawnRequested;

    private void InitializeAi006BloodEel(Vector3 worldPos)
    {
        _ai006EelActive = NpcId == 621;
        if (!_ai006EelActive) return;
        _ai006EelAnchorZ = worldPos.Z;
        _ai006EelHead = new Ai006EelState
        {
            CenterXPx = worldPos.X / Ai006EelPixel,
            CenterYPx = -worldPos.Y / Ai006EelPixel,
            VelocityXPx = 0f,
            VelocityYScreenPx = 0f,
            Rotation = 0f,
            Direction = 1,
            SpriteDirection = 1,
            Alpha = 255f,
            DontTakeDamage = true,
            LocalAi0 = 0f,
        };
        _ai006EelAccumulator = 0f;
        Ai006EelTicksProcessed = 0;
        _ai006EelDayDespawnRequested = false;
        _ai006EelSegments.Clear();
    }

    private Vector3 Ai006EelPixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai006EelPixel, -yScreenPx * Ai006EelPixel, _ai006EelAnchorZ);

    private void TickAi006BloodEel(float dt)
    {
        if (!_ai006EelActive || IsDead || dt <= 0f) return;
        _ai006EelAccumulator += dt * 60f;
        int steps = (int)_ai006EelAccumulator;
        if (steps <= 0) return;
        _ai006EelAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi006EelRuntimeTick();
        }
    }

    private void StepAi006EelRuntimeTick()
    {
        var main = Player?.MainScene;
        var target = _target ?? Player;
        bool targetAlive = target != null &&
            GodotObject.IsInstanceValid(target) &&
            !(target is Player p && p.IsDead) &&
            !(target is Entity entity && entity.IsDead);
        Vector3 targetWorldCenter = targetAlive
            ? target!.GlobalPosition + Vector3.Up * 0.85f
            : GlobalPosition;
        float targetXPx = targetWorldCenter.X / Ai006EelPixel;
        float targetYPx = -targetWorldCenter.Y / Ai006EelPixel;
        bool dayTime = main?.DayCycleNode?.IsNight != true;
        var ctx = new Ai006EelContext
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = targetXPx,
            TargetCenterYPx = targetYPx,
            DayTime = dayTime,
        };
        _ai006EelHead = StepAi006EelHead(_ai006EelHead, ctx,
            ref _ai006EelEvents);
        Ai006EelTicksProcessed++;
        if (_ai006EelEvents.DayDespawn)
            _ai006EelDayDespawnRequested = true;
        if (_ai006EelEvents.SpawnDust2)
            SpawnDust(2, DustColor(NpcId), 1.0f, 0.075f);
        if (_ai006EelEvents.AmbientDust)
            SpawnDust(1, DustColor(NpcId), 0.7f, 0.07f);

        GlobalPosition = Ai006EelPixelToWorld(
            _ai006EelHead.CenterXPx, _ai006EelHead.CenterYPx);
        Velocity = new Vector3(
            _ai006EelHead.VelocityXPx * Ai006EelPixel * 60f,
            -_ai006EelHead.VelocityYScreenPx * Ai006EelPixel * 60f, 0f);
        _model3d?.SetOpacity(Mathf.Clamp(1f - _ai006EelHead.Alpha / 255f,
            0f, 1f));

        for (int i = 0; i < _ai006EelSegments.Count; i++)
        {
            float predX = i == 0
                ? _ai006EelHead.CenterXPx
                : _ai006EelSegments[i - 1].CenterXPx;
            float predY = i == 0
                ? _ai006EelHead.CenterYPx
                : _ai006EelSegments[i - 1].CenterYPx;
            float predAlpha = i == 0
                ? _ai006EelHead.Alpha
                : _ai006EelSegments[i - 1].Alpha;
            var seg = StepAi006EelSegment(_ai006EelSegments[i], predX, predY,
                predAlpha, true, ref _ai006EelEvents);
            _ai006EelSegments[i] = seg;
            if (_ai006EelEvents.SpawnDust2)
                SpawnDust(2, DustColor(NpcId), 1.0f, 0.075f);
            if (_ai006EelEvents.AmbientDust)
                SpawnDust(1, DustColor(NpcId), 0.7f, 0.07f);
        }
        UpdateBloodEelSegments();
    }

    private void InitializeBloodEelTrail(Vector3 origin)
    {
        if (!_ai006EelActive) return;
        _ai006EelAnchorZ = origin.Z;
        _ai006EelHead.CenterXPx = origin.X / Ai006EelPixel;
        _ai006EelHead.CenterYPx = -origin.Y / Ai006EelPixel;
        _ai006EelHead.Alpha = 255f;
        Vector3 back = _target != null
            ? origin - _target.GlobalPosition
            : Vector3.Back;
        back.Y = 0f;
        back = back.LengthSquared() > 0.001f ? back.Normalized() : Vector3.Back;
        _ai006EelSegments.Clear();
        float spacingWorld = Ai006EelSegmentSpacingPx * Ai006EelPixel;
        for (int i = 0; i < _eelSegments.Count; i++)
        {
            Vector3 pos = origin + back * (spacingWorld * (i + 1));
            var seg = new Ai006EelState
            {
                CenterXPx = pos.X / Ai006EelPixel,
                CenterYPx = -pos.Y / Ai006EelPixel,
                VelocityXPx = 0f,
                VelocityYScreenPx = 0f,
                Rotation = 0f,
                Direction = 1,
                SpriteDirection = 1,
                Alpha = 255f,
                DontTakeDamage = true,
                LocalAi0 = 0f,
            };
            _ai006EelSegments.Add(seg);
        }
        UpdateBloodEelSegments();
    }

    private void UpdateBloodEelSegments()
    {
        for (int i = 0; i < _ai006EelSegments.Count &&
            i < _eelSegments.Count; i++)
        {
            var seg = _eelSegments[i];
            if (!GodotObject.IsInstanceValid(seg)) continue;
            var st = _ai006EelSegments[i];
            seg.GlobalPosition = Ai006EelPixelToWorld(
                st.CenterXPx, st.CenterYPx);
            seg.Visible = st.Alpha < 255f;
        }
        for (int i = 0; i < _eelSegments.Count &&
            i < _eelSegmentModels.Count; i++)
        {
            var seg = _eelSegments[i];
            var model = _eelSegmentModels[i];
            if (model == null || !GodotObject.IsInstanceValid(seg)) continue;
            Vector3 lead = i == 0
                ? GlobalPosition
                : _eelSegments[i - 1].GlobalPosition;
            enemies.EnemyModel3D.OrientForwardZ(model, lead - seg.GlobalPosition);
        }
    }
}
