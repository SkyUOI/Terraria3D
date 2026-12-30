using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla aiStyle 1 AI_001_Slimes movement core (Terraria 1.4.6.2 NPC.cs
/// 50860-52000; called at NPC.cs 17020-17025). Covers every non-Slimer slime:
/// - Ground hop charge ai[0] resets to -100 and ai[2] to 1 when ai[2] reaches 0.
/// - While grounded: horizontal friction *0.8 (snap below 0.1), charge +1,
///   +1 when flag3 chase is allowed, plus type bonuses (Lava 59 +2, Dungeon 71
///   +3, Corrupt 81 +4, Illuminant 138 +2, Crimslime 183 +1, Rainbow 244 +2,
///   Golden 667 +3). Toxic Sludge (141) scales jump velocity *1.3 and *1.2.
/// - Jump bands for num54 = -1000 (Golden -400): 1 at ai[0] >= 0 (vy 6,
///   horizontal +2*dir, ai[0] = -120 + num54), 2 in [num54, num54/2] (same
///   jump, ai[0] = -120 + num54*2), 3 in [num54*2, num54*1.5] (vy 8,
///   horizontal +3*dir, ai[0] = -200). Lava Slime adds 0.5/2 horizontal and
///   2 vertical on the big/small hops.
/// - Airborne: while moving slower than 3 px/tick along facing, accelerate
///   0.2 px/tick toward facing when not moving opposite faster than 0.01,
///   otherwise damp horizontal *0.93.
/// - Gravity 0.3 px/tick^2 (max fall 10) is applied after AI like NPC.Update.
/// - Wet: floor bounce to 2 px/tick upward, ceiling/anchor collision flips
///   direction and sets ai[2]=200, buoyancy +0.5/tick capped 4 (Lava 10 plus
///   0.8 when the player is above), fast-fall *0.9.
/// - Landing exactly at the launch X/Z flips direction and sets ai[2]=200.
/// 2D X maps to the 3D XZ heading; horizontal collisions bounce the heading.
/// Item-in-body generation, spiked slime projectile volleys and visual dust are
/// separate vanilla blocks and remain follow-up work.
/// </summary>
public partial class Enemy
{
    public enum Ai001SlimeKind
    {
        None,
        Basic,
        Lava,
        Dungeon,
        Corrupt,
        Illuminant,
        Toxic,
        Crimslime,
        SpikedIce,
        SpikedJungle,
        Umbrella,
        Rainbow,
        Masked,
        Ribbon,
        Sand,
        SlimeSpiked,
        Golden,
        Shimmer,
    }

    public struct Ai001SlimeState
    {
        public float Ai0;
        public float Ai2;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading;    // normalized horizontal XZ
        public Vector3 AnchorPx;   // vanilla ai[3] launch/stuck horizontal position
        public bool HasAnchor;
        public int FacingSign;
        public bool JumpedThisTick;
        public int JumpBand;
        public bool FlippedThisTick;
        public bool NeedsTarget;
    }

    public struct Ai001SlimeContext
    {
        public Vector3 SelfPositionPx;
        public Vector3 TargetHeading;
        public bool TargetValid;
        public bool OnFloor;
        public bool Wet;
        public bool ChaseAllowed;
        public bool TargetAbove;
    }

    public const float Ai001SlimePixel = 0.03125f;
    public const float Ai001GravityPxPerTickSq = 0.3f;
    public const float Ai001MaxFallSpeedPx = 10f;
    public const float Ai001GroundFriction = 0.8f;
    public const float Ai001GroundStopPx = 0.1f;
    public const float Ai001JumpLowSpeedUpPx = 6f;
    public const float Ai001JumpHighSpeedUpPx = 8f;
    public const float Ai001JumpAirCapPx = 3f;
    public const float Ai001JumpAirAccelPx = 0.2f;
    public const float Ai001WetBounceUpPx = 2f;
    public const float Ai001WetBuoyancyPx = 0.5f;
    public const float Ai001WetLavaBuoyancyPx = 0.8f;
    public const float Ai001WetMaxRisePx = 4f;
    public const float Ai001WetLavaMaxRisePx = 10f;
    public const float Ai001GoldenJumpThreshold = -400f;
    public const float Ai001DefaultJumpThreshold = -1000f;
    public const float Ai001FlipCooldownTicks = 200f;

    private bool _ai001Active;
    private Ai001SlimeKind _ai001Kind;
    private Ai001SlimeState _ai001State;
    private float _ai001TickAccumulator;

    public bool IsAi001Slime => _ai001Active;
    public Ai001SlimeKind Ai001Kind => _ai001Kind;
    public Ai001SlimeState Ai001Snapshot => _ai001State;
    public Vector3 Ai001VelocityPx => _ai001State.VelocityPx;
    public Vector3 Ai001Heading => _ai001State.Heading;
    public float Ai001Ai0 => _ai001State.Ai0;
    public float Ai001Ai2 => _ai001State.Ai2;
    public int Ai001FacingSign => _ai001State.FacingSign;
    public int Ai001Jumps { get; private set; }
    public int Ai001LastJumpBand { get; private set; }
    public int Ai001WallBounces { get; private set; }
    public int Ai001WetBounces { get; private set; }
    public int Ai001Ticks { get; private set; }

    public static Ai001SlimeKind ResolveAi001SlimeKind(string typeId) => typeId switch
    {
        "GreenSlime" or "BlueSlime" or "Pinky" or "PurpleSlime" or "RedSlime" or
            "YellowSlime" or "BlackSlime" or "JungleSlime" or "BabySlime" or
            "MotherSlime" or "IceSlime" => Ai001SlimeKind.Basic,
        "LavaSlime" => Ai001SlimeKind.Lava,
        "DungeonSlime" => Ai001SlimeKind.Dungeon,
        "CorruptSlime" => Ai001SlimeKind.Corrupt,
        "IlluminantSlime" => Ai001SlimeKind.Illuminant,
        "ToxicSludge" => Ai001SlimeKind.Toxic,
        "Crimslime" => Ai001SlimeKind.Crimslime,
        "SpikedIceSlime" => Ai001SlimeKind.SpikedIce,
        "SpikedJungleSlime" => Ai001SlimeKind.SpikedJungle,
        "UmbrellaSlime" => Ai001SlimeKind.Umbrella,
        "RainbowSlime" => Ai001SlimeKind.Rainbow,
        "SlimeMasked" => Ai001SlimeKind.Masked,
        "SlimeRibbonWhite" or "SlimeRibbonYellow" or "SlimeRibbonGreen" or
            "SlimeRibbonRed" => Ai001SlimeKind.Ribbon,
        "SandSlime" => Ai001SlimeKind.Sand,
        "SlimeSpiked" => Ai001SlimeKind.SlimeSpiked,
        "GoldenSlime" => Ai001SlimeKind.Golden,
        "ShimmerSlime" => Ai001SlimeKind.Shimmer,
        _ => Ai001SlimeKind.None,
    };

    /// <summary>Vanilla type blocks that force flag3 (chase) true even in daytime at full life.</summary>
    public static bool Ai001AlwaysChases(Ai001SlimeKind kind) =>
        kind is Ai001SlimeKind.Corrupt or Ai001SlimeKind.Crimslime or
            Ai001SlimeKind.Rainbow or Ai001SlimeKind.Golden;

    /// <summary>Extra ai[0] charge per grounded tick on top of base 1 + chase 1.</summary>
    public static float Ai001GroundChargeBonus(Ai001SlimeKind kind) => kind switch
    {
        Ai001SlimeKind.Lava => 2f,
        Ai001SlimeKind.Dungeon => 3f,
        Ai001SlimeKind.Corrupt => 4f,
        Ai001SlimeKind.Illuminant => 2f,
        Ai001SlimeKind.Crimslime => 1f,
        Ai001SlimeKind.Rainbow => 2f,
        Ai001SlimeKind.Golden => 3f,
        _ => 0f,
    };

    public static float Ai001JumpThreshold(Ai001SlimeKind kind) =>
        kind == Ai001SlimeKind.Golden ? Ai001GoldenJumpThreshold : Ai001DefaultJumpThreshold;

    private static Vector3 Horizontal(Vector3 value) => new(value.X, 0f, value.Z);

    private static Vector3 NormalizeHeading(Vector3 value)
    {
        Vector3 horizontal = Horizontal(value);
        return horizontal.LengthSquared() > 0.000001f
            ? horizontal.Normalized()
            : Vector3.Zero;
    }

    private static bool HorizontalNear(Vector3 a, Vector3 b) =>
        Mathf.Abs(a.X - b.X) <= 0.001f && Mathf.Abs(a.Z - b.Z) <= 0.001f;

    private static void FlipAi001Heading(ref Ai001SlimeState state)
    {
        Vector3 flipped = -NormalizeHeading(state.Heading);
        state.Heading = flipped.LengthSquared() > 0.000001f ? flipped : Vector3.Right;
        state.FacingSign = state.Heading.X < -0.0001f ? -1 : state.Heading.X > 0.0001f ? 1 : -state.FacingSign;
        state.FlippedThisTick = true;
    }

    /// <summary>One fixed 60 Hz AI_001_Slimes movement tick (pure; collision probes from runtime).</summary>
    public static Ai001SlimeState StepAi001SlimeState(
        Ai001SlimeState state, Ai001SlimeKind kind, Ai001SlimeContext ctx)
    {
        state.JumpedThisTick = false;
        state.JumpBand = 0;
        state.FlippedThisTick = false;
        state.NeedsTarget = false;
        if (kind == Ai001SlimeKind.None) return state;

        Vector3 targetHeading = NormalizeHeading(ctx.TargetHeading);
        Vector3 heading = NormalizeHeading(state.Heading);
        if (heading.LengthSquared() < 0.000001f)
            heading = targetHeading.LengthSquared() > 0.000001f ? targetHeading : Vector3.Right;
        state.Heading = heading;
        if (state.FacingSign == 0)
            state.FacingSign = state.Heading.X < -0.0001f ? -1 : 1;

        if (ctx.OnFloor && !ctx.Wet)
            state.VelocityPx.Y = 0f;
        if (state.Ai2 > 1f)
            state.Ai2 -= 1f;

        Vector3 pos = ctx.SelfPositionPx;
        bool grounded = ctx.OnFloor;
        if (ctx.Wet)
        {
            if (ctx.OnFloor)
                state.VelocityPx.Y = Ai001WetBounceUpPx;
            if (state.VelocityPx.Y > 0f && state.HasAnchor &&
                HorizontalNear(state.AnchorPx, pos))
            {
                FlipAi001Heading(ref state);
                state.Ai2 = Ai001FlipCooldownTicks;
                state.HasAnchor = false;
            }
            if (state.VelocityPx.Y < 0f)
            {
                state.AnchorPx = pos;
                state.HasAnchor = true;
            }
            bool lava = kind == Ai001SlimeKind.Lava;
            if (state.VelocityPx.Y < -2f)
                state.VelocityPx.Y *= 0.9f;
            if (lava && ctx.TargetAbove)
                state.VelocityPx.Y += Ai001WetLavaBuoyancyPx;
            state.VelocityPx.Y += Ai001WetBuoyancyPx;
            float maxRise = lava ? Ai001WetLavaMaxRisePx : Ai001WetMaxRisePx;
            if (state.VelocityPx.Y > maxRise)
                state.VelocityPx.Y = maxRise;
            if (state.Ai2 == 1f && ctx.ChaseAllowed && targetHeading.LengthSquared() > 0.000001f)
            {
                state.Heading = targetHeading;
                state.NeedsTarget = true;
            }
            grounded = false;
        }

        if (state.Ai2 == 0f)
        {
            state.Ai0 = -100f;
            state.Ai2 = 1f;
            if (targetHeading.LengthSquared() > 0.000001f)
            {
                state.Heading = targetHeading;
                state.NeedsTarget = true;
            }
        }

        Vector3 horizontal = Horizontal(state.VelocityPx);
        if (grounded)
        {
            if (state.HasAnchor && HorizontalNear(state.AnchorPx, pos))
            {
                if (state.Heading.LengthSquared() < 0.000001f)
                    state.Heading = Vector3.Right;
                FlipAi001Heading(ref state);
                state.Ai2 = Ai001FlipCooldownTicks;
            }
            state.HasAnchor = false;

            horizontal *= Ai001GroundFriction;
            if (Mathf.Abs(horizontal.X) < Ai001GroundStopPx) horizontal.X = 0f;
            if (Mathf.Abs(horizontal.Z) < Ai001GroundStopPx) horizontal.Z = 0f;

            float increment = 1f + (ctx.ChaseAllowed ? 1f : 0f) + Ai001GroundChargeBonus(kind);
            state.Ai0 += increment;

            float num54 = Ai001JumpThreshold(kind);
            int band = 0;
            if (state.Ai0 >= 0f) band = 1;
            if (state.Ai0 >= num54 && state.Ai0 <= num54 * 0.5f) band = 2;
            if (state.Ai0 >= num54 * 2f && state.Ai0 <= num54 * 1.5f) band = 3;

            if (band > 0)
            {
                if (ctx.ChaseAllowed && state.Ai2 == 1f && targetHeading.LengthSquared() > 0.000001f)
                {
                    state.Heading = targetHeading;
                    state.NeedsTarget = true;
                }
                bool lava = kind == Ai001SlimeKind.Lava;
                if (band == 3)
                {
                    state.VelocityPx.Y = lava ? 10f : Ai001JumpHighSpeedUpPx;
                    horizontal += state.Heading * (lava ? 3.5f : 3f);
                    state.Ai0 = -200f;
                }
                else
                {
                    state.VelocityPx.Y = Ai001JumpLowSpeedUpPx;
                    horizontal += state.Heading * (lava ? 4f : 2f);
                    state.Ai0 = -120f + (band == 1 ? num54 : num54 * 2f);
                }
                if (kind == Ai001SlimeKind.Toxic)
                {
                    state.VelocityPx.Y *= 1.3f;
                    horizontal *= 1.2f;
                }
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
                state.AnchorPx = pos;
                state.HasAnchor = true;
                state.JumpedThisTick = true;
                state.JumpBand = band;
            }
            else
            {
                state.VelocityPx.X = horizontal.X;
                state.VelocityPx.Z = horizontal.Z;
            }
        }
        else
        {
            if (ctx.TargetValid)
            {
                float along = horizontal.Dot(state.Heading);
                if (along < Ai001JumpAirCapPx)
                {
                    if (along > -0.01f)
                        horizontal += state.Heading * Ai001JumpAirAccelPx;
                    else
                        horizontal *= 0.93f;
                    state.VelocityPx.X = horizontal.X;
                    state.VelocityPx.Z = horizontal.Z;
                }
            }
        }

        // NPC.Update adds gravity after AI (NPC.cs 75955), except when resting on
        // a floor with zero vertical speed because tile collision cancels it.
        if (!ctx.OnFloor || state.VelocityPx.Y > 0f)
        {
            state.VelocityPx.Y -= Ai001GravityPxPerTickSq;
            if (state.VelocityPx.Y < -Ai001MaxFallSpeedPx)
                state.VelocityPx.Y = -Ai001MaxFallSpeedPx;
        }
        if (grounded && !state.JumpedThisTick)
            state.VelocityPx.Y = 0f;

        if (Mathf.Abs(state.Heading.X) > 0.0001f)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;
        return state;
    }

    private void ConfigureAi001Slime()
    {
        _ai001Kind = ResolveAi001SlimeKind(TypeId);
        _ai001Active = _ai001Kind != Ai001SlimeKind.None;
        if (!_ai001Active) return;
        _ai001State = new Ai001SlimeState
        {
            Ai0 = 0f,
            Ai2 = 0f,
            VelocityPx = Vector3.Zero,
            Heading = new Vector3(1f, 0f, 0f),
            FacingSign = 1,
        };
        _ai001TickAccumulator = 0f;
        Ai001Jumps = 0;
        Ai001LastJumpBand = 0;
        Ai001WallBounces = 0;
        Ai001WetBounces = 0;
        Ai001Ticks = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private float Ai001ColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.4f;
    }

    private bool ProbeAi001Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = Ai001ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Up * (-halfHeight + 0.03f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.08f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool Ai001ComputeChaseAllowed()
    {
        if (Ai001AlwaysChases(_ai001Kind)) return true;
        var main = Player?.MainScene;
        if (main == null) return true;
        bool night = main.DayCycleNode?.IsNight == true;
        if (night) return true;
        if (Health != null && Health.CurrentHealth != Health.MaxHealth) return true;
        if (main.WorldEvents?.IsSlimeRain == true) return true;
        var terrain = main.Terrain;
        if (terrain == null) return true;
        Vector3 local = terrain.ToLocal(GlobalPosition);
        var voxel = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) != DepthLayer.Surface;
    }

    private bool Ai001IsWet()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        return fluids != null && fluids.GetFluidAt(GlobalPosition) != FluidType.None;
    }

    private void TickAi001Slime(float dt)
    {
        if (!_ai001Active || IsDead || dt <= 0f) return;
        _ai001TickAccumulator += dt * 60f;
        int steps = (int)_ai001TickAccumulator;
        if (steps <= 0) return;
        _ai001TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi001RuntimeTick();
        }
    }

    private void StepAi001RuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAbove = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            targetHeading = NormalizeHeading(targetCenter - GlobalPosition);
            targetAbove = targetCenter.Y > GlobalPosition.Y;
        }
        bool onFloor = ProbeAi001Grounded();
        bool wet = Ai001IsWet();
        var ctx = new Ai001SlimeContext
        {
            SelfPositionPx = GlobalPosition / Ai001SlimePixel,
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            ChaseAllowed = Ai001ComputeChaseAllowed(),
            TargetAbove = targetAbove,
        };
        _ai001State = StepAi001SlimeState(_ai001State, _ai001Kind, ctx);
        Ai001Ticks++;
        if (wet && onFloor)
            Ai001WetBounces++;
        if (_ai001State.JumpedThisTick)
        {
            Ai001Jumps++;
            Ai001LastJumpBand = _ai001State.JumpBand;
        }
        Vector3 motion = _ai001State.VelocityPx * Ai001SlimePixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f && _ai001State.VelocityPx.Y <= 0f)
        {
            _ai001State.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f && _ai001State.VelocityPx.Y > 0f)
        {
            _ai001State.VelocityPx.Y = 0f;
        }
        Vector3 normalHorizontal = Horizontal(normal);
        if (normalHorizontal.LengthSquared() > 0.01f)
        {
            normalHorizontal = normalHorizontal.Normalized();
            Vector3 horizontal = Horizontal(_ai001State.VelocityPx);
            float into = horizontal.Dot(normalHorizontal);
            if (into < 0f)
            {
                horizontal -= normalHorizontal * into;
                _ai001State.VelocityPx.X = horizontal.X;
                _ai001State.VelocityPx.Z = horizontal.Z;
                if (_ai001State.Heading.Dot(normalHorizontal) < 0f)
                {
                    Vector3 reflected = _ai001State.Heading -
                        normalHorizontal * (2f * _ai001State.Heading.Dot(normalHorizontal));
                    reflected = NormalizeHeading(reflected);
                    if (reflected.LengthSquared() > 0.000001f)
                        _ai001State.Heading = reflected;
                    _ai001State.FacingSign = _ai001State.Heading.X < 0f ? -1 : 1;
                    _ai001State.Ai2 = Ai001FlipCooldownTicks;
                    _ai001State.HasAnchor = false;
                    Ai001WallBounces++;
                }
            }
        }
    }

    public void ResetAi001StateForTest(Vector3 heading, float ai0 = -100f, float ai2 = 1f)
    {
        if (!_ai001Active) return;
        Vector3 normalized = NormalizeHeading(heading);
        _ai001State = new Ai001SlimeState
        {
            Ai0 = ai0,
            Ai2 = ai2,
            Heading = normalized.LengthSquared() > 0.000001f ? normalized : Vector3.Right,
            FacingSign = heading.X < 0f ? -1 : 1,
        };
        _ai001TickAccumulator = 0f;
        Ai001Jumps = 0;
        Ai001LastJumpBand = 0;
        Ai001WallBounces = 0;
        Ai001WetBounces = 0;
        Ai001Ticks = 0;
    }

    public void SetAi001StateForTest(float ai0, float ai2, Vector3 velocityPx,
        Vector3 heading, Vector3 anchorPx, bool hasAnchor)
    {
        Vector3 normalized = NormalizeHeading(heading);
        _ai001State.Ai0 = ai0;
        _ai001State.Ai2 = ai2;
        _ai001State.VelocityPx = velocityPx;
        _ai001State.Heading = normalized.LengthSquared() > 0.000001f ? normalized : Vector3.Right;
        _ai001State.FacingSign = _ai001State.Heading.X < 0f ? -1 : 1;
        _ai001State.HasAnchor = hasAnchor;
        _ai001State.AnchorPx = anchorPx;
    }

    /// <summary>Test hook: run the runtime probe/collision tick loop with physics processing disabled.</summary>
    public void AdvanceAi001ForTest(int ticks)
    {
        if (!_ai001Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepAi001RuntimeTick();
        }
    }
}
