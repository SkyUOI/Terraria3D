using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_022 hovering flyers for NPC 75 Pixie, NPC 182 Floaty Gross,
/// NPC 316 Ghost, NPC 253 Reaper and NPC 82 Wraith (NPC.cs aiStyle 22 block
/// 20880-21338).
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
        Gastropod,
        IceElemental,
        IchorSticker,
        Poltergeist,
        Wraith,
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
    public const float Ai022GastropodHalfHeightPx = 10f;
    public const float Ai022IceElementalHalfHeightPx = 20f;
    public const float Ai022IchorStickerHalfHeightPx = 28f;
    public const float Ai022WraithHalfHeightPx = 22f;
    public const float Ai022GastropodChargeThreshold = 120f;
    public const float Ai022GastropodFireCycle = 32f;
    public const float Ai022GastropodCooldownEnd = 64f;
    public const float Ai022IceElementalFireCycle = 16f;
    public const float Ai022IceCooldownEnd = 64f;
    public const float Ai022IchorMinInterval = 60f;
    public const float Ai022IchorRandomInterval = 60f;
    public const float Ai022IchorJustHitReset = -45f;
    public const float Ai022IchorOverheadFallPx = 2f;
    public const float Ai022GastropodProjectileSpeedPx = 7f;
    public const float Ai022GastropodProjectileDamage = 25f;
    public const float Ai022GastropodProjectileJitter = 0.0125f;
    public const int Ai022MaxUpdatesExtra2 = 3;
    public const float Ai022IceProjectileSpeedPx = 5f;
    public const int Ai022IceProjectileDamage = 45;
    public const float Ai022IchorProjectileSpeedPx = 10f;
    public const int Ai022IchorProjectileDamage = 40;
    public const float Ai022IchorGravityPxPerTickSq = 0.075f;
    public const float Ai022IchorOriginOffsetXpx = -4f;
    public const float Ai022IchorOriginHeightFraction = 0.2f;
    public const float Ai022PoltergeistHalfHeightPx = 22f;
    public const float Ai022PoltergeistTargetHalfHeightPx = 21f;
    public const float Ai022PoltergeistMaxHorizontalPx = 4f;
    public const float Ai022PoltergeistCycleStep = 0.1f;
    public const float Ai022PoltergeistIdleSpeedPx = 1.5f;
    public const float Ai022IchorLeadFactor = 0.1f;
    public const float Ai022IchorScaleShrinkPerUpdate = 0.002f;
    public const int Ai022MaxViewWidthPx = 1920;
    public const int Ai022MaxViewHeightPx = 1200;
    public const int Ai022FiringMarginPx = 50;

    public struct Ai022State
    {
        public Vector3 Anchor;          // vanilla ai[0]/ai[1] anchor position (world)
        public float Cycle;             // vanilla ai[2] (0..60, then -200..0)
        public float Ai3;               // vanilla ai[3] (Ghost fade / attack cycle)
        public float LocalAi1;          // vanilla localAI[1] (charge before cast)
        public Vector3 VelocityPx;      // Godot axes, pixels per tick (Y up)
        public Vector3 Heading;         // normalized horizontal heading (XZ)
        public int FacingSign;          // vanilla direction (+1 right / -1 left)
        public int DirectionY;          // vanilla directionY (+1 below, -1 above)
        public bool NoSolidAhead;       // vanilla flag34 (true = no ground/obstacle)
        public bool ImmediateSolidAhead;// vanilla flag35
        public bool IdleFlag31;         // vanilla flag31
        public bool Flag30;             // vanilla flag30
        public bool EncourageDespawn;   // vanilla EncourageDespawn(10) request
        public float Opacity;           // Ghost fade 1 -> 0
        public float Rotation;          // IceElemental/IchorSticker display rotation
        public bool FireProjectileThisTick;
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
    private bool _ai022JustHit;
    private Vector3 _ai022OldPreCollisionVelocityPx;

    public bool IsAi022 => _ai022Active;
    public Ai022Kind Ai022KindValue => _ai022Kind;
    public float Ai022Cycle => _ai022State.Cycle;
    public float Ai022Ai3 => _ai022State.Ai3;
    public float Ai022LocalAi1 => _ai022State.LocalAi1;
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
    public float Ai022Rotation => _ai022State.Rotation;
    public bool Ai022FireProjectileThisTick => _ai022State.FireProjectileThisTick;
    public bool Ai022Finished => _ai022State.Finished;
    public int Ai022ShotsFired { get; private set; }
    public string Ai022LastShotSprite { get; private set; } = string.Empty;
    public int Ai022LastShotDamage { get; private set; }
    public Vector3 Ai022LastShotVelocityWorld { get; private set; }

    private void ConfigureAi022()
    {
        _ai022Active = TypeId is "Pixie" or "FloatyGross" or "Ghost" or "Reaper" or
            "Gastropod" or "IceElemental" or "IchorSticker" or "Wraith";
        if (!_ai022Active) return;
        _ai022Kind = TypeId switch
        {
            "Pixie" => Ai022Kind.Pixie,
            "FloatyGross" => Ai022Kind.FloatyGross,
            "Ghost" => Ai022Kind.Ghost,
            "Reaper" => Ai022Kind.Reaper,
            "Gastropod" => Ai022Kind.Gastropod,
            "IceElemental" => Ai022Kind.IceElemental,
            "IchorSticker" => Ai022Kind.IchorSticker,
            "Wraith" => Ai022Kind.Wraith,
            _ => Ai022Kind.Pixie,
        };
        _ai022NoTileCollide = _ai022Kind is Ai022Kind.FloatyGross or Ai022Kind.Ghost or
            Ai022Kind.Reaper or Ai022Kind.Wraith;
        _ai022HalfHeightPx = _ai022Kind switch
        {
            Ai022Kind.Pixie => Ai022PixieHalfHeightPx,
            Ai022Kind.FloatyGross => Ai022FloatyGrossHalfHeightPx,
            Ai022Kind.Ghost => Ai022GhostHalfHeightPx,
            Ai022Kind.Reaper => Ai022ReaperHalfHeightPx,
            Ai022Kind.Gastropod => Ai022GastropodHalfHeightPx,
            Ai022Kind.IceElemental => Ai022IceElementalHalfHeightPx,
            Ai022Kind.Wraith => Ai022WraithHalfHeightPx,
            _ => Ai022IchorStickerHalfHeightPx,
        };
        Ai022ShotsFired = 0;
        Ai022LastShotSprite = string.Empty;
        Ai022LastShotDamage = 0;
        Ai022LastShotVelocityWorld = Vector3.Zero;
        _ai022JustHit = false;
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
        bool ghostFarOrDead,
        bool justHit = false,
        bool canHitTarget = true,
        bool firingRange = true,
        bool overheadSolid = false,
        int ichorThresholdRoll = 0)
    {
        state.ResetAnchorThisTick = false;
        state.FireProjectileThisTick = false;
        state.Flag30 = false;
        state.EncourageDespawn = false;
        // For Reaper this parameter is Main.eclipse; for Poltergeist it is
        // Main.pumpkinMoon (both gate the AI_022 idle flag31 branch).
        state.IdleFlag31 = (kind == Ai022Kind.Reaper || kind == Ai022Kind.Poltergeist) &&
            !eclipseActive;
        if (kind == Ai022Kind.Poltergeist && state.IdleFlag31)
            state.EncourageDespawn = true;
        if (justHit)
            state.Cycle = 0f;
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
                state.EncourageDespawn = true;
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
            state.Cycle += kind == Ai022Kind.Poltergeist
                ? Ai022PoltergeistCycleStep
                : 1f;
            FaceAi022Away(ref state, toTargetPx);
        }

        if (kind == Ai022Kind.Gastropod)
        {
            if (justHit)
            {
                state.Ai3 = 0f;
                state.LocalAi1 = 0f;
            }
            if (state.Ai3 == Ai022GastropodFireCycle)
                state.FireProjectileThisTick = true;
            if (state.Ai3 > 0f)
            {
                state.Ai3 += 1f;
                if (state.Ai3 >= Ai022GastropodCooldownEnd)
                    state.Ai3 = 0f;
            }
            if (state.Ai3 == 0f)
            {
                state.LocalAi1 += 1f;
                if (state.LocalAi1 > Ai022GastropodChargeThreshold)
                {
                    state.LocalAi1 = 0f;
                    if (firingRange && canHitTarget)
                        state.Ai3 = 1f;
                }
            }
        }
        else if (kind == Ai022Kind.IceElemental)
        {
            if (justHit)
            {
                state.Ai3 = 0f;
                state.LocalAi1 = 0f;
            }
            Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
            if (horizontal.LengthSquared() > 0.0001f)
                state.Heading = horizontal.Normalized();
            state.FacingSign = toTargetPx.X > 0f ? 1 : -1;
            float aimHorizontal = horizontal.Length();
            state.Rotation = state.FacingSign < 0
                ? Mathf.Atan2(-toTargetPx.Y, -aimHorizontal)
                : Mathf.Atan2(toTargetPx.Y, aimHorizontal);
            if (state.Ai3 == Ai022IceElementalFireCycle)
                state.FireProjectileThisTick = true;
            if (state.Ai3 > 0f)
            {
                state.Ai3 += 1f;
                if (state.Ai3 >= Ai022IceCooldownEnd)
                    state.Ai3 = 0f;
            }
            if (state.Ai3 == 0f)
            {
                state.LocalAi1 += 1f;
                if (state.LocalAi1 > Ai022GastropodChargeThreshold && canHitTarget)
                {
                    state.LocalAi1 = 0f;
                    state.Ai3 = 1f;
                }
            }
        }
        else if (kind == Ai022Kind.IchorSticker)
        {
            state.Rotation = state.VelocityPx.X * 0.1f;
            state.Ai3 += 1f;
            if (justHit)
            {
                state.Ai3 = Ai022IchorJustHitReset;
                state.LocalAi1 = 0f;
            }
            if (state.Ai3 >= Ai022IchorMinInterval + ichorThresholdRoll)
            {
                state.Ai3 = 0f;
                if (firingRange && canHitTarget)
                    state.FireProjectileThisTick = true;
            }
        }

        if (kind == Ai022Kind.Poltergeist)
        {
            // Vanilla AI_022 type 330: when the ghost's bottom is below the player's
            // top edge, flag34 is forced false (solid ground below) without tile scan.
            // toTargetPx is Godot Y-up (target - self); screen self-target = +Y.
            solidAheadInRange = toTargetPx.Y >
                -(Ai022PoltergeistHalfHeightPx + Ai022PoltergeistTargetHalfHeightPx);
            immediateSolidAhead = false;
        }
        state.NoSolidAhead = !solidAheadInRange;
        state.ImmediateSolidAhead = immediateSolidAhead;
        if ((kind is Ai022Kind.IceElemental or Ai022Kind.IchorSticker) && overheadSolid)
        {
            state.ImmediateSolidAhead = false;
            state.Flag30 = true;
        }
        if (state.Flag30)
        {
            state.ImmediateSolidAhead = false;
            state.NoSolidAhead = true;
            if (kind == Ai022Kind.IchorSticker)
                state.VelocityPx.Y -= Ai022IchorOverheadFallPx;
        }

        if (state.NoSolidAhead)
        {
            if (kind is Ai022Kind.Pixie or Ai022Kind.IceElemental)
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
            if (kind is Ai022Kind.Pixie or Ai022Kind.IceElemental)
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

        if (kind == Ai022Kind.Poltergeist)
        {
            // Vanilla type 330 facing-turn damping immediately before steering.
            if (state.FacingSign < 0 && state.VelocityPx.X > 0f)
                state.VelocityPx.X *= 0.9f;
            if (state.FacingSign > 0 && state.VelocityPx.X < 0f)
                state.VelocityPx.X *= 0.9f;
        }

        float maxHorizontal = kind switch
        {
            Ai022Kind.Pixie => Ai022PixieMaxHorizontalPx,
            Ai022Kind.Reaper => Ai022ReaperMaxHorizontalPx,
            Ai022Kind.Poltergeist => Ai022PoltergeistMaxHorizontalPx,
            _ => Ai022DefaultMaxHorizontalPx,
        };
        SteerAi022Horizontal(ref state, maxHorizontal);
        SteerAi022Vertical(ref state);
        return state;
    }

    private float Ai022FeetOffsetWorld() =>
        _ai022HalfHeightPx * Ai022Pixel - 0.05f;

    private bool ProbeAi022Ground(Vector3 toTargetPx, out bool solidAheadInRange,
        out bool immediateSolidAhead, out bool overheadSolid)
    {
        solidAheadInRange = false;
        immediateSolidAhead = false;
        overheadSolid = false;
        if (toTargetPx.Y <= -(_ai022HalfHeightPx + Ai022PlayerHalfHeightPx))
            return false;
        int scanTiles = _ai022Kind switch
        {
            Ai022Kind.Pixie => 4,
            Ai022Kind.Gastropod => 8,
            Ai022Kind.IceElemental => 10,
            Ai022Kind.IchorSticker => toTargetPx.Y > 0f ? 12 : 6,
            _ => 3,
        };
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
        if (space != null)
        {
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
        }
        if (_ai022Kind is Ai022Kind.IceElemental or Ai022Kind.IchorSticker)
            overheadSolid = ProbeAi022Overhead(start, aheadDir);
        return solidAheadInRange;
    }

    private bool ProbeAi022Overhead(Vector3 columnFeet, Vector3 aheadDir)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        var fluids = main.FluidSystem;
        for (int i = 0; i < 3; i++)
        {
            Vector3 sample = columnFeet + Vector3.Up * (0.25f + i * Constants.BlockSize);
            if (fluids != null && fluids.GetFluidAt(sample) != FluidType.None)
                return true;
            Vector3I cell = FluidSystem.WorldToCell(sample);
            int model = (int)tool.GetVoxel(cell);
            if (Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                return true;
        }
        return false;
    }

    private bool Ai022CanHit(Player target, Vector3 from, Vector3 to)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private static bool Ai022FiringRangeCheck(Vector3 from, Vector3 to)
    {
        Vector3 deltaPx = (from - to) / Ai022Pixel;
        float horizontal = new Vector2(deltaPx.X, deltaPx.Z).Length();
        float maxHorizontal = (Ai022MaxViewWidthPx * 0.5f) - Ai022FiringMarginPx;
        float maxVertical = (Ai022MaxViewHeightPx * 0.5f) - Ai022FiringMarginPx;
        return horizontal <= maxHorizontal && Mathf.Abs(deltaPx.Y) <= maxVertical;
    }

    private void FireAi022Projectile(Player target, Vector3 targetCenter)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null) return;
        string sprite = string.Empty;
        int damage = 0;
        BossHazardProjectile? projectile = null;
        switch (_ai022Kind)
        {
            case Ai022Kind.Gastropod:
                {
                    Vector3 aim = targetCenter - GlobalPosition;
                    aim = aim.LengthSquared() > 0.0001f ? aim.Normalized() : Vector3.Forward;
                    float angle = (float)GD.RandRange(-1.0, 1.0) *
                        (Ai022GastropodProjectileJitter * Mathf.Tau);
                    aim = aim.Rotated(Vector3.Up, angle);
                    float speedWorld = Ai022GastropodProjectileSpeedPx *
                        Ai022MaxUpdatesExtra2 * Ai022Pixel * 60f;
                    projectile = spawner.SpawnHostileProjectile(GlobalPosition,
                        aim * speedWorld, new Color(1f, 0.42f, 0.86f),
                        (int)Ai022GastropodProjectileDamage, 0.25f,
                        600f / Ai022MaxUpdatesExtra2 / 60f, target,
                        "Projectile_84", 1, 0.03f, 8f, false, TypeId, this);
                    sprite = "Projectile_84";
                    damage = (int)Ai022GastropodProjectileDamage;
                    break;
                }
            case Ai022Kind.IceElemental:
                {
                    Vector3 aim = targetCenter - GlobalPosition;
                    aim = aim.LengthSquared() > 0.0001f ? aim.Normalized() : Vector3.Forward;
                    float speedWorld = Ai022IceProjectileSpeedPx * Ai022Pixel * 60f;
                    projectile = spawner.SpawnHostileProjectile(GlobalPosition,
                        aim * speedWorld, new Color(0.55f, 0.85f, 1f),
                        Ai022IceProjectileDamage, 0.28f, 60f, target,
                        "Projectile_128", 1, 0.04f, 8f, false, TypeId, this);
                    if (projectile != null)
                    {
                        projectile.HitDamageType = DamageType.Cold;
                        // Vanilla Projectile 128: 1/3 chance Frostburn (buff 44) for 360 ticks.
                        projectile.HitBuffId = "Frostburn";
                        projectile.HitBuffDurationSeconds = 6f;
                        projectile.HitBuffChance = 1f / 3f;
                    }
                    sprite = "Projectile_128";
                    damage = Ai022IceProjectileDamage;
                    break;
                }
            case Ai022Kind.IchorSticker:
                {
                    float halfHeightWorld = _ai022HalfHeightPx * Ai022Pixel;
                    Vector3 origin = GlobalPosition + new Vector3(
                        Ai022IchorOriginOffsetXpx * Ai022Pixel,
                        -halfHeightWorld * 2f * Ai022IchorOriginHeightFraction,
                        0f);
                    Vector3 aimPx = (targetCenter - origin) / Ai022Pixel;
                    float horizontal = new Vector2(aimPx.X, aimPx.Z).Length();
                    aimPx.Y += horizontal * Ai022IchorLeadFactor;
                    aimPx.X += GD.RandRange(-10, 10);
                    aimPx.Y += GD.RandRange(-20, 30);
                    Vector3 aim = aimPx.LengthSquared() > 0.0001f
                        ? aimPx.Normalized()
                        : Vector3.Forward;
                    float speedWorld = Ai022IchorProjectileSpeedPx *
                        Ai022MaxUpdatesExtra2 * Ai022Pixel * 60f;
                    projectile = spawner.SpawnHostileProjectile(origin,
                        aim * speedWorld, new Color(1f, 0.78f, 0.15f),
                        Ai022IchorProjectileDamage, 0.4f,
                        500f / Ai022MaxUpdatesExtra2 / 60f, target,
                        "Projectile_288", 1, 0.04f, 8f, false, TypeId, this);
                    if (projectile != null)
                    {
                        projectile.ArcGravity = Ai022IchorGravityPxPerTickSq *
                            Ai022MaxUpdatesExtra2 * Ai022Pixel * 3600f;
                        // Vanilla Projectile 288: guaranteed Ichor (buff 69) for 900 ticks.
                        projectile.HitBuffId = "Ichor";
                        projectile.HitBuffDurationSeconds = 15f;
                        projectile.HitBuffChance = 1f;
                    }
                    sprite = "Projectile_288";
                    damage = Ai022IchorProjectileDamage;
                    break;
                }
        }
        if (projectile == null) return;
        Ai022ShotsFired++;
        Ai022LastShotSprite = sprite;
        Ai022LastShotDamage = damage;
        Ai022LastShotVelocityWorld = projectile.Velocity;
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
            if (IsDead || IsQueuedForDeletion() || _ai022State.Finished) return;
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
        ProbeAi022Ground(toTargetPx, out bool solidAhead, out bool immediateSolid,
            out bool overheadSolid);
        int randomSign = GD.RandRange(-1, 1);
        bool justHit = _ai022JustHit;
        _ai022JustHit = false;
        bool canHitTarget = target != null && !targetDead &&
            Ai022CanHit(target, GlobalPosition, targetCenter);
        bool firingRange = target != null && !targetDead &&
            Ai022FiringRangeCheck(GlobalPosition, targetCenter);
        int ichorRoll = GD.RandRange(0, (int)Ai022IchorRandomInterval - 1);
        _ai022State = StepAi022State(_ai022State, toTargetPx, anchorDeltaPx,
            _ai022Kind, eclipse, wet,
            _ai022PrevCollideX, _ai022PrevCollideY, _ai022OldPreCollisionVelocityPx,
            solidAhead, immediateSolid, randomSign, ghostFar,
            justHit, canHitTarget, firingRange, overheadSolid, ichorRoll);
        _ai022PrevCollideX = false;
        _ai022PrevCollideY = false;
        if (_ai022State.ResetAnchorThisTick)
            _ai022State.Anchor = GlobalPosition;
        if (_ai022State.Finished)
        {
            QueueFree();
            return;
        }
        if (_ai022State.FireProjectileThisTick && target != null && !targetDead)
            FireAi022Projectile(target, targetCenter);

        Vector3 preCollisionVelocity = _ai022State.VelocityPx;
        if (_ai022NoTileCollide)
        {
            GlobalPosition += preCollisionVelocity * Ai022Pixel;
            _ai022OldPreCollisionVelocityPx = preCollisionVelocity;
            FinalizeAi022Despawn(target);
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
        FinalizeAi022Despawn(target);
    }

    private void FinalizeAi022Despawn(Player? target)
    {
        // Vanilla CheckActive applies to every AI_022 type; only Ghost/Poltergeist
        // branches set EncourageDespawn, the rest age out of active range normally.
        if (_ai022State.EncourageDespawn) EncourageAiDespawn(10);
        StepAiDespawnClock(target);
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
        _ai022JustHit = false;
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

    public void SetAi022Ai3ForTest(float ai3) => _ai022State.Ai3 = ai3;

    public void SetAi022LocalAi1ForTest(float localAi1) => _ai022State.LocalAi1 = localAi1;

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
            if (IsDead || IsQueuedForDeletion() || _ai022State.Finished) return;
            StepAi022Tick(target, targetDead);
        }
    }
}
