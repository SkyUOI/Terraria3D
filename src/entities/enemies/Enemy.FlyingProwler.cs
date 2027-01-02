using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 224 Flying Fish, 509 Giant Flying Antlion, 581 Flying Antlion
/// and 587 Eyeball Flying Fish (NPC.cs SetDefaults and aiStyle 44 block
/// 25984-26193). Flying Fish/Antlions: noGravity tile-colliding
/// flyers: ai[0] hover timer resets to 90 when the target is invalid/dead, the
/// player is wet, or line of sight exists, otherwise counts down to 0; at 0 it
/// retreats (maxX*0.8, accelX*0.7, horizontal direction follows velocity,
/// vertical target center + directionY*1000). Horizontal acceleration runs only
/// beyond the deadzone (30 px fish, 40 px antlions); vertical steering uses
/// double accel while moving opposite, clamped to maxY; distances beyond
/// maxDistance shift the vertical target upward; wet gives +0.5 up lift (damp
/// downward 0.95) capped 4; antlions rotate with vx*0.1 and push same-type
/// neighbors apart by 0.05; collisions bounce to 1 px/tick along the normal.
/// Eyeball Flying Fish 587 adds alpha 255 spawn fade (-15/tick to 0) with an
/// upward 6 px/tick burst, ignores player wetness for the 90-tick target
/// reset, skips wet lift, uses 0.13/0.09 accel &amp; 6.5/3.5 caps with zero
/// horizontal deadzone and 250 px far-distance shift, tracks player top vs
/// self top, and during daytime flips horizontal direction and targets upward.
/// </summary>
public partial class Enemy
{
    public enum FlyingProwlerArchetype
    {
        None,
        FlyingFish,
        FlyingAntlion,
        GiantFlyingAntlion,
        EyeballFlyingFish,
    }

    public readonly record struct FlyingProwlerSpec(
        float AccelX,
        float AccelY,
        float MaxX,
        float MaxY,
        float HorizontalDeadzonePx,
        float MaxDistancePx,
        float SeparationWidthPx,
        bool RotatesWithVx)
    {
        public bool IgnorePlayerWet { get; init; }
        public bool SkipWetLift { get; init; }
        public bool IsEyeball { get; init; }
        public bool RotatesWithVerticalVelocity { get; init; }
    }

    public struct FlyingProwlerState
    {
        public Vector3 VelocityPx;      // Godot X/Y-up/Z pixels per tick
        public float Timer;             // vanilla ai[0] (0..90)
        public int DirectionX;          // vanilla direction (±1)
        public int DirectionY;          // vanilla directionY (-1 up, +1 down)
        public float RotationRadians;
        public float Alpha;             // Eyeball Flying Fish spawn fade 255 -> 0
        public bool LaunchBurst;        // Eyeball first-tick upward launch burst
    }

    public const float FlyingProwlerPixel = 0.03125f;
    public const float FlyingProwlerTimerMax = 90f;
    public const float FlyingProwlerHiddenMaxXScale = 0.8f;
    public const float FlyingProwlerHiddenAccelScale = 0.7f;
    public const float FlyingProwlerWetDamp = 0.95f;
    public const float FlyingProwlerWetLiftPx = 0.5f;
    public const float FlyingProwlerWetMaxRisePx = 4f;
    public const float FlyingProwlerSeparationPushPx = 0.05f;
    public const float EyeballFlyingFishSpawnAlpha = 255f;
    public const float EyeballFlyingFishAlphaFadePerTick = 15f;
    public const float EyeballFlyingFishLaunchVelocityUpPx = 6f;
    public const float FlyingProwlerPlayerHalfHeightPx = 21f;
    public const float FlyingProwlerFishPitchPerVy = 0.2f;
    public const float EyeballFlyingFishPlayerHalfHeightPx = FlyingProwlerPlayerHalfHeightPx;
    public const float EyeballFlyingFishHalfHeightPx = 9f;
    public const float EyeballFlyingFishDaytimeTargetDeltaPx = 1000f;
    public const int EyeballFlyingFishBurstDustCount = 15;
    public const int EyeballFlyingFishFadeDustCount = 2;

    private bool _flyingProwlerActive;
    private FlyingProwlerArchetype _flyingProwlerKind;
    private FlyingProwlerSpec _flyingProwlerSpec;
    private FlyingProwlerState _flyingProwlerState;
    private float _flyingProwlerTickAccumulator;
    private int _flyingProwlerLaunchBursts;

    public bool IsFlyingProwler => _flyingProwlerActive;
    public FlyingProwlerArchetype FlyingProwlerKind => _flyingProwlerKind;
    public float FlyingProwlerAlpha => _flyingProwlerState.Alpha;
    public int FlyingProwlerLaunchBursts => _flyingProwlerLaunchBursts;
    public float FlyingProwlerTimer => _flyingProwlerState.Timer;
    public Vector3 FlyingProwlerVelocityPx => _flyingProwlerState.VelocityPx;
    public int FlyingProwlerDirectionX => _flyingProwlerState.DirectionX;
    public int FlyingProwlerDirectionY => _flyingProwlerState.DirectionY;
    public float FlyingProwlerRotationRadians => _flyingProwlerState.RotationRadians;

    public static FlyingProwlerSpec GetFlyingProwlerSpec(FlyingProwlerArchetype kind) => kind switch
    {
        FlyingProwlerArchetype.FlyingFish => new(0.05f, 0.01f, 3f, 1f, 30f, 100f, 0f, false)
        {
            RotatesWithVerticalVelocity = true,
        },
        FlyingProwlerArchetype.FlyingAntlion => new(0.06f, 0.02f, 4f, 2f, 40f, 150f, 30f, true),
        FlyingProwlerArchetype.GiantFlyingAntlion => new(0.08f, 0.03f, 4.5f, 2f, 40f, 150f, 40f, true),
        FlyingProwlerArchetype.EyeballFlyingFish => new(0.13f, 0.09f, 6.5f, 3.5f, 0f, 250f, 0f, false)
        {
            IgnorePlayerWet = true,
            SkipWetLift = true,
            IsEyeball = true,
            RotatesWithVerticalVelocity = true,
        },
        _ => default,
    };

    private void ConfigureFlyingProwler()
    {
        _flyingProwlerKind = TypeId switch
        {
            "FlyingFish" => FlyingProwlerArchetype.FlyingFish,
            "FlyingAntlion" => FlyingProwlerArchetype.FlyingAntlion,
            "GiantFlyingAntlion" => FlyingProwlerArchetype.GiantFlyingAntlion,
            "EyeballFlyingFish" => FlyingProwlerArchetype.EyeballFlyingFish,
            _ => FlyingProwlerArchetype.None,
        };
        _flyingProwlerActive = _flyingProwlerKind != FlyingProwlerArchetype.None;
        if (!_flyingProwlerActive) return;
        _flyingProwlerSpec = GetFlyingProwlerSpec(_flyingProwlerKind);
        _flyingProwlerState = new FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Alpha = _flyingProwlerSpec.IsEyeball ? EyeballFlyingFishSpawnAlpha : 0f,
        };
        _flyingProwlerLaunchBursts = 0;
        _flyingProwlerTickAccumulator = 0f;
        IsFlying = true;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_044 flight tick for Flying Fish / Flying Antlions.</summary>
    public static FlyingProwlerState StepFlyingProwlerState(FlyingProwlerState state,
        Vector3 toTargetPx, FlyingProwlerSpec spec, bool wet, bool playerWet, bool canHit,
        bool targetDeadOrInvalid, bool daytime = false,
        Vector3 separationPx = default)
    {
        state.LaunchBurst = false;
        if (spec.IsEyeball)
        {
            if (state.Alpha >= EyeballFlyingFishSpawnAlpha)
            {
                state.VelocityPx.Y = EyeballFlyingFishLaunchVelocityUpPx;
                state.LaunchBurst = true;
            }
            state.Alpha = Mathf.Max(0f, state.Alpha - EyeballFlyingFishAlphaFadePerTick);
        }
        bool resetTimer = targetDeadOrInvalid ||
            (!spec.IgnorePlayerWet && playerWet) || canHit;
        bool targetCalled = resetTimer || state.Timer > 0f;
        if (resetTimer)
            state.Timer = FlyingProwlerTimerMax;
        else if (state.Timer > 0f)
            state.Timer -= 1f;
        if (targetCalled)
        {
            state.DirectionX = toTargetPx.X >= 0f ? 1 : -1;
            state.DirectionY = toTargetPx.Y > 0f ? -1 : 1;
        }
        if (spec.IsEyeball && daytime)
            state.DirectionX *= -1;
        bool hidden = state.Timer <= 0f;
        if (hidden)
        {
            if (state.VelocityPx.X < 0f) state.DirectionX = -1;
            else if (state.VelocityPx.X > 0f || state.DirectionX == 0) state.DirectionX = 1;
        }

        // Vanilla AI_044 type 509/581: rotation is assigned from the incoming
        // velocity.X BEFORE the same-type separation push and acceleration
        // (NPC.cs 26084/26107, then 26085-26121).
        if (spec.RotatesWithVx)
            state.RotationRadians = state.VelocityPx.X * 0.1f;
        if (separationPx.LengthSquared() > 0.000001f)
            state.VelocityPx += separationPx;

        float accelX = spec.AccelX;
        float maxX = spec.MaxX;
        Vector3 targetHorizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        float horizontalDistance = targetHorizontal.Length();
        Vector3 desiredDir;
        if (hidden)
        {
            maxX *= FlyingProwlerHiddenMaxXScale;
            accelX *= FlyingProwlerHiddenAccelScale;
            Vector3 currentHorizontal = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            desiredDir = currentHorizontal.LengthSquared() > 0.0001f
                ? currentHorizontal.Normalized()
                : new Vector3(state.DirectionX, 0f, 0f);
        }
        else
        {
            if (spec.IsEyeball && daytime)
            {
                desiredDir = new Vector3(state.DirectionX, 0f, 0f);
            }
            else
            {
                desiredDir = horizontalDistance > 0.0001f
                    ? targetHorizontal / horizontalDistance
                    : new Vector3(state.DirectionX, 0f, 0f);
                state.DirectionX = desiredDir.X >= 0f ? 1 : -1;
            }
        }

        if (horizontalDistance > spec.HorizontalDeadzonePx)
        {
            float along = state.VelocityPx.X * desiredDir.X + state.VelocityPx.Z * desiredDir.Z;
            if (along < maxX)
            {
                along += accelX;
                if (along < -maxX)
                    along += accelX;
                else if (along < 0f)
                    along += accelX * 0.5f;
                if (along > maxX)
                    along = maxX;
            }
            state.VelocityPx.X = desiredDir.X * along;
            state.VelocityPx.Z = desiredDir.Z * along;
        }

        float targetDeltaY;
        if (hidden)
            targetDeltaY = -state.DirectionY * 1000f;
        else if (spec.IsEyeball && daytime)
            targetDeltaY = EyeballFlyingFishDaytimeTargetDeltaPx;
        else
            targetDeltaY = toTargetPx.Y;
        if (horizontalDistance > spec.MaxDistancePx)
            targetDeltaY += spec.MaxDistancePx * 0.5f;
        if (targetDeltaY < 0f)
        {
            state.VelocityPx.Y -= spec.AccelY;
            if (state.VelocityPx.Y > 0f)
                state.VelocityPx.Y -= spec.AccelY;
        }
        else
        {
            state.VelocityPx.Y += spec.AccelY;
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y += spec.AccelY;
        }
        if (state.VelocityPx.Y < -spec.MaxY) state.VelocityPx.Y = -spec.MaxY;
        if (state.VelocityPx.Y > spec.MaxY) state.VelocityPx.Y = spec.MaxY;

        if (wet && !spec.SkipWetLift)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= FlyingProwlerWetDamp;
            state.VelocityPx.Y += FlyingProwlerWetLiftPx;
            if (state.VelocityPx.Y > FlyingProwlerWetMaxRisePx)
                state.VelocityPx.Y = FlyingProwlerWetMaxRisePx;
        }
        // Vanilla FindFrame NPC.cs 62414-62423 (types 224/587): rotation uses
        // the finalized vertical velocity while moving horizontally
        // (rotation = +-velocity.Y*0.2 in Terraria Y-down, retained when
        // velocity.X == 0). state.VelocityPx.Y is Godot Y-up.
        if (spec.RotatesWithVerticalVelocity && state.VelocityPx.X != 0f)
        {
            state.RotationRadians = -Mathf.Sign(state.VelocityPx.X) *
                state.VelocityPx.Y * FlyingProwlerFishPitchPerVy;
        }
        return state;
    }

    private bool FlyingProwlerInWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * 0.25f) == FluidType.Water;
    }

    private bool FlyingProwlerPlayerInWater(Player target)
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(target.GlobalPosition) == FluidType.Water) return true;
        return fluids.GetFluidAt(target.GlobalPosition + Vector3.Up * 0.8f) == FluidType.Water;
    }

    private bool FlyingProwlerCanHit(Player target, Vector3 from, Vector3 to)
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

    private Vector3 ComputeFlyingProwlerSeparation()
    {
        float widthPx = _flyingProwlerSpec.SeparationWidthPx;
        if (widthPx <= 0f) return Vector3.Zero;
        var tree = GetTree();
        if (tree == null) return Vector3.Zero;
        Vector3 pushTotal = Vector3.Zero;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node == this || node is not Enemy other || !GodotObject.IsInstanceValid(other) ||
                other.IsDead || other.TypeId != TypeId)
                continue;
            Vector3 delta = GlobalPosition - other.GlobalPosition;
            float manhattanPx = (Mathf.Abs(delta.X) + Mathf.Abs(delta.Y) + Mathf.Abs(delta.Z)) /
                FlyingProwlerPixel;
            if (manhattanPx >= widthPx) continue;
            const float push = FlyingProwlerSeparationPushPx;
            pushTotal.X += delta.X < 0f ? -push : push;
            pushTotal.Y += delta.Y > 0f ? push : -push;
            pushTotal.Z += delta.Z < 0f ? -push : push;
        }
        return pushTotal;
    }

    private void TickFlyingProwler(float dt)
    {
        if (!_flyingProwlerActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _flyingProwlerTickAccumulator += dt * 60f;
        int steps = (int)_flyingProwlerTickAccumulator;
        if (steps <= 0) return;
        _flyingProwlerTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepFlyingProwlerTick(target);
        }
    }

    private void StepFlyingProwlerTick(Player target)
    {
        Vector3 separation = ComputeFlyingProwlerSeparation();
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / FlyingProwlerPixel;
        bool daytime = false;
        if (_flyingProwlerKind == FlyingProwlerArchetype.FlyingFish)
        {
            // NPC.cs 26075 default: num717 = player.position.Y - height/2
            // compared against self position.Y -> player top vs self center.
            float playerTopY = targetCenter.Y +
                FlyingProwlerPlayerHalfHeightPx * FlyingProwlerPixel;
            toTargetPx.Y = (playerTopY - GlobalPosition.Y) / FlyingProwlerPixel;
        }
        if (_flyingProwlerSpec.IsEyeball)
        {
            var cycle = Player?.MainScene?.DayCycleNode;
            daytime = cycle != null && !cycle.IsNight;
            // NPC.cs 26102/26129 compares player top (position.Y) for 587.
            float selfTopPx = GlobalPosition.Y / FlyingProwlerPixel +
                EyeballFlyingFishHalfHeightPx;
            float playerTopPx = targetCenter.Y / FlyingProwlerPixel +
                EyeballFlyingFishPlayerHalfHeightPx;
            toTargetPx.Y = playerTopPx - selfTopPx;
        }
        bool wet = FlyingProwlerInWater();
        bool playerWet = FlyingProwlerPlayerInWater(target);
        bool canHit = FlyingProwlerCanHit(target, GlobalPosition, targetCenter);
        float alphaBefore = _flyingProwlerState.Alpha;
        _flyingProwlerState = StepFlyingProwlerState(_flyingProwlerState, toTargetPx,
            _flyingProwlerSpec, wet, playerWet, canHit, target.IsDead, daytime,
            separation);
        if (_flyingProwlerSpec.RotatesWithVx ||
            _flyingProwlerSpec.RotatesWithVerticalVelocity)
            _model3d?.SetRollRadians(-_flyingProwlerState.RotationRadians);
        if (_flyingProwlerSpec.IsEyeball)
        {
            if (alphaBefore >= EyeballFlyingFishSpawnAlpha)
            {
                _flyingProwlerLaunchBursts++;
                SpawnFlyingProwlerDust(EyeballFlyingFishBurstDustCount, 2.0f, 1.2f);
            }
            if (_flyingProwlerState.Alpha > 0f)
                SpawnFlyingProwlerDust(EyeballFlyingFishFadeDustCount, 1.2f, 1.0f);
            if (GD.RandRange(0, 2) == 0)
                SpawnFlyingProwlerDust(1, 0.6f, 0.9f);
            ApplyFlyingProwlerVisualAlpha();
        }

        Vector3 motion = _flyingProwlerState.VelocityPx * FlyingProwlerPixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (Mathf.Abs(normal.Y) > 0.5f)
        {
            float bouncedY = normal.Y > 0f ? 1f : -1f;
            _flyingProwlerState.VelocityPx.Y = bouncedY;
            _flyingProwlerState.DirectionY = bouncedY > 0f ? -1 : 1;
        }
        Vector3 normalXZ = new(normal.X, 0f, normal.Z);
        if (normalXZ.LengthSquared() > 0.01f)
        {
            normalXZ = normalXZ.Normalized();
            _flyingProwlerState.VelocityPx.X = normalXZ.X;
            _flyingProwlerState.VelocityPx.Z = normalXZ.Z;
            if (Mathf.Abs(normalXZ.X) > 0.1f)
                _flyingProwlerState.DirectionX = normalXZ.X >= 0f ? 1 : -1;
        }
    }

    private void SpawnFlyingProwlerDust(int count, float speed, float scale)
    {
        var main = Player?.MainScene;
        if (main == null) return;
        VanillaDustBurst.Spawn(main, GlobalPosition, 5, count, speed, 0.6f,
            0.4f, scale, "eyeball_fish_dust", true);
    }

    private void ApplyFlyingProwlerVisualAlpha()
    {
        if (!_flyingProwlerSpec.IsEyeball) return;
        float opacity = Mathf.Clamp(
            1f - _flyingProwlerState.Alpha / EyeballFlyingFishSpawnAlpha, 0f, 1f);
        _model3d?.SetOpacity(opacity);
        var quad = GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?
            .GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (quad != null)
            quad.Transparency = 1f - opacity;
    }

    public void ResetFlyingProwlerStateForTest()
    {
        _flyingProwlerState = new FlyingProwlerState
        {
            DirectionX = 1,
            DirectionY = 1,
            Alpha = _flyingProwlerSpec.IsEyeball ? EyeballFlyingFishSpawnAlpha : 0f,
        };
        _flyingProwlerLaunchBursts = 0;
        _flyingProwlerTickAccumulator = 0f;
        _model3d?.SetRollRadians(0f);
    }

    public void SetFlyingProwlerStateForTest(float timer, Vector3 velocityPx, int directionX,
        int directionY)
    {
        _flyingProwlerState.Timer = timer;
        _flyingProwlerState.VelocityPx = velocityPx;
        _flyingProwlerState.DirectionX = directionX;
        _flyingProwlerState.DirectionY = directionY;
    }

    public void AdvanceFlyingProwlerForTest(int ticks)
    {
        if (!_flyingProwlerActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepFlyingProwlerTick(target);
        }
    }
}
