using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_022 hovering flyers for NPC 75 Pixie, NPC 182 Floaty Gross,
/// NPC 316 Ghost and NPC 253 Reaper (NPC.cs aiStyle 22 block 20875-21333).
/// noGravity flight with an anchor-based ai[2] cycle (60 ticks near anchor,
/// then -200..0 retreat), collision bounce -0.4 X / -0.25 Y, forward tile
/// column scan for ground/wall flags, per-type horizontal caps (Pixie 3,
/// Floaty/Ghost 2, Reaper 4), Pixie water lift, Reaper non-eclipse idle drift
/// and Ghost far-distance/despawn branch.
/// </summary>
public partial class Enemy
{
    public enum Ai022Kind
    {
        Pixie,
        FloatyGross,
        Ghost,
        Reaper,
    }

    public const float Ai022Pixel = 0.03125f;
    public const float Ai022AnchorHorizontalPx = 16f;
    public const float Ai022AnchorVerticalPx = 40f;
    public const float Ai022CycleFlip = 60f;
    public const float Ai022CycleReset = -200f;
    public const float Ai022IdleSpeedPx = 1.5f;
    public const float Ai022BounceXFactor = -0.4f;
    public const float Ai022BounceYFactor = -0.25f;
    public const float Ai022MinBouncePx = 1f;
    public const float Ai022PixieMaxHorizontalPx = 3f;
    public const float Ai022DefaultMaxHorizontalPx = 2f;
    public const float Ai022ReaperMaxHorizontalPx = 4f;
    public const float Ai022HorizontalAccel = 0.1f;
    public const float Ai022HorizontalExtra = 0.1f;
    public const float Ai022HorizontalReverse = -0.05f;
    public const float Ai022VerticalMaxSpeedPx = 1.5f;
    public const float Ai022VerticalAccel = 0.04f;
    public const float Ai022VerticalExtra = 0.05f;
    public const float Ai022VerticalReverse = -0.03f;
    public const float Ai022PixieLiftAccel = 0.2f;
    public const float Ai022PixieFallCap = 2f;
    public const float Ai022DefaultFallAccel = 0.1f;
    public const float Ai022DefaultFallCap = 3f;
    public const float Ai022GhostIdleFallCap = 6f;
    public const float Ai022GroundLift = 0.1f;
    public const float Ai022PixieGroundLift = 0.2f;
    public const float Ai022PixieLiftCap = 2f;
    public const float Ai022UpCap = 4f;
    public const float Ai022PixieWetLift = 0.2f;
    public const float Ai022PixieWetCap = 2f;
    public const float Ai022GhostFadeStep = 0.025f;
    public const float Ai022GhostFarPx = 3000f;
    public const float Ai022PlayerHalfHeightPx = 21f;
    public const float Ai022PixieHalfHeightPx = 10f;
    public const float Ai022FloatyGrossHalfHeightPx = 31f;
    public const float Ai022GhostHalfHeightPx = 22f;
    public const float Ai022ReaperHalfHeightPx = 22f;

    public struct Ai022State
    {
        public Vector3 Anchor;          // vanilla ai[0]/ai[1] anchor position (world)
        public float Cycle;             // vanilla ai[2] (0..60, then -200..0)
        public float Ai3;               // vanilla ai[3] (Ghost fade flag)
        public Vector3 VelocityPx;      // Godot axes, pixels per tick (Y up)
        public Vector3 Heading;         // normalized horizontal heading (XZ)
        public int FacingSign;          // vanilla direction (+1 right / -1 left)
        public int DirectionY;          // vanilla directionY (+1 below, -1 above)
        public bool NoSolidAhead;       // vanilla flag34 (true = no ground/obstacle)
        public bool ImmediateSolidAhead;// vanilla flag35
        public bool IdleFlag31;         // vanilla flag31
        public bool Flag30;             // vanilla flag30
        public float Opacity;           // Ghost fade 1 -> 0
        public bool Finished;
        public bool ResetAnchorThisTick;
    }

    private bool _ai022Active;
    private bool _ai022NoTileCollide;
    private Ai022Kind _ai022Kind;
    private Ai022State _ai022State;
    private float _ai022HalfHeightPx;
    private float _ai022TickAccumulator;
    private bool _ai022PrevCollideX;
    private bool _ai022PrevCollideY;
    private Vector3 _ai022OldPreCollisionVelocityPx;

    public bool IsAi022 => _ai022Active;
    public Ai022Kind Ai022KindValue => _ai022Kind;
    public float Ai022Cycle => _ai022State.Cycle;
    public float Ai022Ai3 => _ai022State.Ai3;
    public Vector3 Ai022VelocityPx => _ai022State.VelocityPx;
    public Vector3 Ai022Heading => _ai022State.Heading;
    public int Ai022FacingSign => _ai022State.FacingSign;
    public int Ai022DirectionY => _ai022State.DirectionY;
    public bool Ai022NoSolidAhead => _ai022State.NoSolidAhead;
    public bool Ai022ImmediateSolidAhead => _ai022State.ImmediateSolidAhead;
    public bool Ai022Idle => _ai022State.IdleFlag31;
    public bool Ai022Flag30 => _ai022State.Flag30;
    public bool Ai022NoTileCollide => _ai022NoTileCollide;
    public float Ai022Opacity => _ai022State.Opacity;
    public bool Ai022Finished => _ai022State.Finished;

    private void ConfigureAi022()
    {
        _ai022Active = TypeId is "Pixie" or "FloatyGross" or "Ghost" or "Reaper";
        if (!_ai022Active) return;
        _ai022Kind = TypeId switch
        {
            "Pixie" => Ai022Kind.Pixie,
            "FloatyGross" => Ai022Kind.FloatyGross,
            "Ghost" => Ai022Kind.Ghost,
            "Reaper" => Ai022Kind.Reaper,
            _ => Ai022Kind.Pixie,
        };
        _ai022NoTileCollide = _ai022Kind is not Ai022Kind.Pixie;
        _ai022HalfHeightPx = _ai022Kind switch
        {
            Ai022Kind.Pixie => Ai022PixieHalfHeightPx,
            Ai022Kind.FloatyGross => Ai022FloatyGrossHalfHeightPx,
            Ai022Kind.Ghost => Ai022GhostHalfHeightPx,
            _ => Ai022ReaperHalfHeightPx,
        };
        _ai022State = default;
        _ai022State.Anchor = GlobalPosition;
        _ai022State.Heading = new Vector3(-1f, 0f, 0f);
        _ai022State.FacingSign = -1;
        _ai022State.DirectionY = 1;
        _ai022State.Opacity = 1f;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceAi022Target(ref _ai022State, (targetCenter - GlobalPosition) / Ai022Pixel);
        }
        _ai022TickAccumulator = 0f;
        _ai022PrevCollideX = false;
        _ai022PrevCollideY = false;
        _ai022OldPreCollisionVelocityPx = Vector3.Zero;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void FaceAi022Target(ref Ai022State state, Vector3 toTargetPx)
    {
        Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (horizontal.LengthSquared() > 0.0001f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        state.FacingSign = toTargetPx.X < 0f ? -1 : 1;
        state.DirectionY = toTargetPx.Y > 0f ? -1 : 1;
    }

    private static float SteerAi022Scalar(float q, float maxSpeed, float accel,
        float extra, float reverseAdjust)
    {
        if (q < maxSpeed)
        {
            q += accel;
            if (q < -maxSpeed)
                q += extra;
            else if (q < 0f)
                q += reverseAdjust;
            if (q > maxSpeed)
                q = maxSpeed;
        }
        return q;
    }

    private static void SteerAi022Horizontal(ref Ai022State state, float maxSpeed)
    {
        if (state.Heading.LengthSquared() < 0.0001f) return;
        float q = state.VelocityPx.X * state.Heading.X +
            state.VelocityPx.Z * state.Heading.Z;
        float next = SteerAi022Scalar(q, maxSpeed, Ai022HorizontalAccel,
            Ai022HorizontalExtra, Ai022HorizontalReverse);
        float delta = next - q;
        state.VelocityPx.X += state.Heading.X * delta;
        state.VelocityPx.Z += state.Heading.Z * delta;
    }

    private static void SteerAi022Vertical(ref Ai022State state)
    {
        float ySign = state.DirectionY == -1 ? 1f : -1f;
        float q = state.VelocityPx.Y * ySign;
        float next = SteerAi022Scalar(q, Ai022VerticalMaxSpeedPx,
            Ai022VerticalAccel, Ai022VerticalExtra, Ai022VerticalReverse);
        state.VelocityPx.Y = next * ySign;
    }

    private static void FaceAi022Away(ref Ai022State state, Vector3 toTargetPx)
    {
        state.FacingSign = toTargetPx.X > 0f ? -1 : 1;
        Vector3 away = new(-toTargetPx.X, 0f, -toTargetPx.Z);
        state.Heading = away.LengthSquared() > 0.0001f
            ? away.Normalized()
            : new Vector3(state.FacingSign, 0f, 0f);
    }

    /// <summary>One fixed 60 Hz AI_022 logic tick (no gravity; terrain probe flags external).</summary>
    public static Ai022State StepAi022State(
        Ai022State state,
        Vector3 toTargetPx,
        Vector3 anchorDeltaPx,
        Ai022Kind kind,
        bool eclipseActive,
        bool wet,
        bool collideX,
        bool collideY,
        Vector3 oldVelocityBeforeCollisionPx,
        bool solidAheadInRange,
        bool immediateSolidAhead,
        int idleRandomSign,
        bool ghostFarOrDead)
    {
        state.ResetAnchorThisTick = false;
        state.Flag30 = false;
        state.IdleFlag31 = kind == Ai022Kind.Reaper && !eclipseActive;
        if (state.Heading.LengthSquared() > 0.0001f)
            state.Heading = state.Heading.Normalized();
        else
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        if (state.FacingSign == 0)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;

        if (kind == Ai022Kind.Ghost && ghostFarOrDead)
        {
            if (state.Ai3 == 1f)
            {
                state.IdleFlag31 = true;
                state.Opacity -= Ai022GhostFadeStep;
                if (state.Opacity <= 0f)
                    state.Finished = true;
            }
            else
            {
                FaceAi022Target(ref state, toTargetPx);
                state.Flag30 = true;
                state.IdleFlag31 = true;
            }
        }
        if (state.Finished)
            return state;

        if (state.IdleFlag31)
        {
            if (Mathf.Abs(state.VelocityPx.X) < 0.0001f)
                state.VelocityPx.X = idleRandomSign * Ai022IdleSpeedPx;
        }
        else if (state.Cycle >= 0f)
        {
            bool flag32 = new Vector2(anchorDeltaPx.X, anchorDeltaPx.Z).Length() <=
                Ai022AnchorHorizontalPx;
            if (!flag32 &&
                ((state.VelocityPx.X < 0f && state.FacingSign > 0) ||
                 (state.VelocityPx.X > 0f && state.FacingSign < 0)))
                flag32 = true;
            bool flag33 = Mathf.Abs(anchorDeltaPx.Y) <= Ai022AnchorVerticalPx;
            if (flag32 && flag33)
            {
                state.Cycle += 1f;
                if (state.Cycle >= Ai022CycleFlip)
                {
                    state.Cycle = Ai022CycleReset;
                    state.FacingSign *= -1;
                    state.VelocityPx.X *= -1f;
                    state.VelocityPx.Z *= -1f;
                    state.Heading = -state.Heading;
                }
            }
            else
            {
                state.ResetAnchorThisTick = true;
                state.Cycle = 0f;
            }
            FaceAi022Target(ref state, toTargetPx);
        }
        else if (kind == Ai022Kind.Reaper)
        {
            FaceAi022Target(ref state, toTargetPx);
            state.Cycle += 2f;
        }
        else
        {
            state.Cycle += 1f;
            FaceAi022Away(ref state, toTargetPx);
        }

        state.NoSolidAhead = !solidAheadInRange;
        state.ImmediateSolidAhead = immediateSolidAhead;
        if (state.Flag30)
        {
            state.ImmediateSolidAhead = false;
            state.NoSolidAhead = true;
        }

        if (state.NoSolidAhead)
        {
            if (kind == Ai022Kind.Pixie)
            {
                state.VelocityPx.Y -= Ai022PixieLiftAccel;
                if (state.VelocityPx.Y < -Ai022PixieFallCap)
                    state.VelocityPx.Y = -Ai022PixieFallCap;
            }
            else
            {
                state.VelocityPx.Y -= Ai022DefaultFallAccel;
                if (kind == Ai022Kind.Ghost && state.IdleFlag31)
                {
                    state.VelocityPx.Y += 0.05f;
                    if (state.VelocityPx.Y < -Ai022GhostIdleFallCap)
                        state.VelocityPx.Y = -Ai022GhostIdleFallCap;
                }
                else if (state.VelocityPx.Y < -Ai022DefaultFallCap)
                {
                    state.VelocityPx.Y = -Ai022DefaultFallCap;
                }
            }
        }
        else
        {
            if (kind == Ai022Kind.Pixie)
            {
                if ((state.DirectionY < 0 && state.VelocityPx.Y < 0f) ||
                    state.ImmediateSolidAhead)
                    state.VelocityPx.Y += Ai022PixieGroundLift;
            }
            else if (state.DirectionY < 0 && state.VelocityPx.Y < 0f)
            {
                state.VelocityPx.Y += Ai022GroundLift;
            }
            if (state.VelocityPx.Y > Ai022UpCap)
                state.VelocityPx.Y = Ai022UpCap;
        }

        if (kind == Ai022Kind.Pixie && wet)
        {
            state.VelocityPx.Y += Ai022PixieWetLift;
            if (state.VelocityPx.Y > Ai022PixieWetCap)
                state.VelocityPx.Y = Ai022PixieWetCap;
        }

        if (collideX)
        {
            state.VelocityPx.X = oldVelocityBeforeCollisionPx.X * Ai022BounceXFactor;
            state.VelocityPx.Z = oldVelocityBeforeCollisionPx.Z * Ai022BounceXFactor;
            float q = state.VelocityPx.X * state.Heading.X +
                state.VelocityPx.Z * state.Heading.Z;
            if (q < 0f && q > -Ai022MinBouncePx)
            {
                state.VelocityPx.X = -state.Heading.X * Ai022MinBouncePx;
                state.VelocityPx.Z = -state.Heading.Z * Ai022MinBouncePx;
            }
        }

        if (collideY)
        {
            float newY = oldVelocityBeforeCollisionPx.Y * Ai022BounceYFactor;
            if (newY > 0f && newY < Ai022MinBouncePx)
                newY = Ai022MinBouncePx;
            if (newY < 0f && newY > -Ai022MinBouncePx)
                newY = -Ai022MinBouncePx;
            state.VelocityPx.Y = newY;
        }

        float maxHorizontal = kind switch
        {
            Ai022Kind.Pixie => Ai022PixieMaxHorizontalPx,
            Ai022Kind.Reaper => Ai022ReaperMaxHorizontalPx,
            _ => Ai022DefaultMaxHorizontalPx,
        };
        SteerAi022Horizontal(ref state, maxHorizontal);
        SteerAi022Vertical(ref state);
        return state;
    }

    private float Ai022FeetOffsetWorld() =>
        _ai022HalfHeightPx * Ai022Pixel - 0.05f;

    private bool ProbeAi022Ground(Vector3 toTargetPx, out bool solidAheadInRange,
        out bool immediateSolidAhead)
    {
        solidAheadInRange = false;
        immediateSolidAhead = false;
        if (toTargetPx.Y <= -(_ai022HalfHeightPx + Ai022PlayerHalfHeightPx))
            return false;
        int scanTiles = _ai022Kind == Ai022Kind.Pixie ? 4 : 3;
        Vector3 aheadDir = new(_ai022State.Heading.X, 0f, _ai022State.Heading.Z);
        if (aheadDir.LengthSquared() < 0.0001f)
            aheadDir = new Vector3(_ai022State.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        aheadDir = aheadDir.Normalized();
        Vector3 start = GlobalPosition - Vector3.Up * Ai022FeetOffsetWorld() +
            aheadDir * (2f * Constants.BlockSize);
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids != null)
        {
            for (int i = 0; i < scanTiles; i++)
            {
                Vector3 sample = start - Vector3.Up * (i * Constants.BlockSize);
                if (fluids.GetFluidAt(sample) == FluidType.None) continue;
                solidAheadInRange = true;
                if (i <= 1)
                    immediateSolidAhead = true;
                break;
            }
        }
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return solidAheadInRange;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            start, start + Vector3.Down * (scanTiles * Constants.BlockSize),
            1, exclude));
        if (hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity)
        {
            solidAheadInRange = true;
            float hitDistance = start.DistanceTo((Vector3)hit["position"]);
            if (hitDistance <= 2f * Constants.BlockSize + 0.1f)
                immediateSolidAhead = true;
        }
        return solidAheadInRange;
    }

    private void TickAi022(float dt)
    {
        if (!_ai022Active || IsDead || dt <= 0f) return;
        Player? target = Player;
        bool targetDead = target == null || !GodotObject.IsInstanceValid(target) || target.IsDead;
        if (targetDead && _ai022Kind != Ai022Kind.Ghost) return;
        _ai022TickAccumulator += dt * 60f;
        int steps = (int)_ai022TickAccumulator;
        if (steps <= 0) return;
        _ai022TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || _ai022State.Finished) return;
            StepAi022Tick(target, targetDead);
        }
    }

    private void StepAi022Tick(Player? target, bool targetDead)
    {
        Vector3 targetCenter = target != null && GodotObject.IsInstanceValid(target)
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Ai022Pixel;
        Vector3 anchorDeltaPx = (GlobalPosition - _ai022State.Anchor) / Ai022Pixel;
        bool eclipse = Player?.MainScene?.WorldEvents?.IsSolarEclipse == true;
        bool wet = Ai022InWater();
        bool ghostFar = _ai022Kind == Ai022Kind.Ghost &&
            (targetDead || toTargetPx.Length() > Ai022GhostFarPx);
        ProbeAi022Ground(toTargetPx, out bool solidAhead, out bool immediateSolid);
        int randomSign = GD.RandRange(-1, 1);
        _ai022State = StepAi022State(_ai022State, toTargetPx, anchorDeltaPx,
            _ai022Kind, eclipse, wet,
            _ai022PrevCollideX, _ai022PrevCollideY, _ai022OldPreCollisionVelocityPx,
            solidAhead, immediateSolid, randomSign, ghostFar);
        _ai022PrevCollideX = false;
        _ai022PrevCollideY = false;
        if (_ai022State.ResetAnchorThisTick)
            _ai022State.Anchor = GlobalPosition;
        if (_ai022State.Finished)
        {
            QueueFree();
            return;
        }

        Vector3 preCollisionVelocity = _ai022State.VelocityPx;
        if (_ai022NoTileCollide)
        {
            GlobalPosition += preCollisionVelocity * Ai022Pixel;
            _ai022OldPreCollisionVelocityPx = preCollisionVelocity;
            return;
        }
        var collision = MoveAndCollide(preCollisionVelocity * Ai022Pixel);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f)
            {
                if (_ai022State.VelocityPx.Y < 0f)
                    _ai022State.VelocityPx.Y = 0f;
                _ai022PrevCollideY = true;
            }
            else if (normal.Y < -0.5f)
            {
                if (_ai022State.VelocityPx.Y > 0f)
                    _ai022State.VelocityPx.Y = 0f;
                _ai022PrevCollideY = true;
            }
            else
            {
                Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                if (flatNormal.LengthSquared() > 0.0001f)
                {
                    flatNormal = flatNormal.Normalized();
                    float into = _ai022State.VelocityPx.X * flatNormal.X +
                        _ai022State.VelocityPx.Z * flatNormal.Z;
                    if (into < 0f)
                    {
                        _ai022State.VelocityPx.X -= into * flatNormal.X;
                        _ai022State.VelocityPx.Z -= into * flatNormal.Z;
                        _ai022PrevCollideX = true;
                    }
                }
            }
        }
        _ai022OldPreCollisionVelocityPx = preCollisionVelocity;
    }

    private bool Ai022InWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.25f) == FluidType.Water;
    }

    public void ResetAi022StateForTest()
    {
        _ai022State = default;
        _ai022State.Anchor = GlobalPosition;
        _ai022State.Heading = new Vector3(-1f, 0f, 0f);
        _ai022State.FacingSign = -1;
        _ai022State.DirectionY = 1;
        _ai022State.Opacity = 1f;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceAi022Target(ref _ai022State, (targetCenter - GlobalPosition) / Ai022Pixel);
        }
        _ai022TickAccumulator = 0f;
        _ai022PrevCollideX = false;
        _ai022PrevCollideY = false;
        _ai022OldPreCollisionVelocityPx = Vector3.Zero;
    }

    public void SetAi022CycleForTest(float cycle) => _ai022State.Cycle = cycle;

    public void SetAi022AnchorForTest(Vector3 worldAnchor) => _ai022State.Anchor = worldAnchor;

    public void SetAi022VelocityForTest(Vector3 velocityPx) =>
        _ai022State.VelocityPx = velocityPx;

    public void SetAi022HeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.0001f) return;
        _ai022State.Heading = flat.Normalized();
        _ai022State.FacingSign = x < 0f ? -1 : 1;
    }

    public void AdvanceAi022ForTest(int ticks)
    {
        if (!_ai022Active) return;
        Player? target = Player;
        bool targetDead = target == null || !GodotObject.IsInstanceValid(target) || target.IsDead;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || _ai022State.Finished) return;
            StepAi022Tick(target, targetDead);
        }
    }
}
