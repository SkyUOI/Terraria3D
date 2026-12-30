using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_016 fish enemies (NPC.cs 19929-20337): NPC 57/58/157/241/465
/// Piranha / Goldfish / Arapaima / Blood Feeder and NPC 65/102 Shark /
/// Angler Fish. In water, visible wet players are chased with per-type
/// acceleration/caps; otherwise fish bounce off collisions and swim with
/// vertical oscillation. Out of water they fall under 0.3 px/tick^2 gravity
/// (max 10 px/tick); Shark/Angler Fish slide to a stop, other fish randomly
/// flop upward.
/// </summary>
public partial class Enemy
{
    public enum FishAi016Kind
    {
        None,
        Default,
        SharkAngler,
        Arapaima,
    }

    public const float FishAi016Pixel = 0.03125f;
    public const float FishAi016ArapaimaAccelHoriz = 0.25f;
    public const float FishAi016ArapaimaAccelVert = 0.2f;
    public const float FishAi016ArapaimaMaxHoriz = 8f;
    public const float FishAi016ArapaimaSetHoriz = 7f;
    public const float FishAi016ArapaimaMaxVert = 5f;
    public const float FishAi016ArapaimaSetVert = 4f;
    public const float FishAi016SharkAccel = 0.15f;
    public const float FishAi016SharkMaxHoriz = 5f;
    public const float FishAi016SharkMaxVert = 3f;
    public const float FishAi016DefaultAccel = 0.1f;
    public const float FishAi016DefaultMaxHoriz = 3f;
    public const float FishAi016DefaultMaxVert = 2f;
    public const float FishAi016DryGravity = 0.3f;
    public const float FishAi016DryMaxFall = 10f;

    public struct FishAi016State
    {
        public float Ai0;
        public Vector3 VelocityPx; // Godot X, Y-up, Z
    }

    private bool _fish016Active;
    private FishAi016Kind _fish016Kind;
    private FishAi016State _fish016State;
    private float _fish016TickAccumulator;
    private bool _fish016CollideHorizontal;
    private bool _fish016CollideVertical;

    public bool IsFishAi016 => _fish016Active;
    public FishAi016Kind Fish016Variant => _fish016Kind;
    public FishAi016State Fish016Snapshot => _fish016State;
    public float Fish016Ai0 => _fish016State.Ai0;
    public Vector3 Fish016VelocityPx => _fish016State.VelocityPx;

    private void ConfigureFishAi016()
    {
        _fish016Kind = TypeId switch
        {
            "Piranha" or "CorruptGoldfish" or "CrimsonGoldfish" or "BloodFeeder" =>
                FishAi016Kind.Default,
            "Shark" or "AnglerFish" => FishAi016Kind.SharkAngler,
            "Arapaima" => FishAi016Kind.Arapaima,
            _ => FishAi016Kind.None,
        };
        _fish016Active = _fish016Kind != FishAi016Kind.None;
        if (!_fish016Active) return;
        _fish016State = default;
        _fish016TickAccumulator = 0f;
        _fish016CollideHorizontal = false;
        _fish016CollideVertical = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_016 fish tick (pure).</summary>
    public static FishAi016State StepFishAi016State(FishAi016State state, FishAi016Kind kind,
        Vector3 toTargetPx, bool targetValid, bool wet, bool playerWet, bool canHit,
        bool collideHorizontal, bool collideVertical, Vector3 flopImpulsePx)
    {
        if (kind == FishAi016Kind.None) return state;
        Vector3 horiz = new(state.VelocityPx.X, 0f, state.VelocityPx.Z);

        if (wet)
        {
            Vector3 targetHorizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
            Vector3 dirH = targetHorizontal.LengthSquared() > 0.0001f
                ? targetHorizontal.Normalized()
                : new Vector3(1f, 0f, 0f);
            float dirV = toTargetPx.Y > 0f ? 1f : -1f;
            bool chase = targetValid && playerWet && canHit;

            if (!chase)
            {
                if (collideHorizontal)
                    horiz = -horiz;
                if (collideVertical)
                {
                    if (state.VelocityPx.Y < 0f)
                    {
                        state.VelocityPx.Y = Mathf.Abs(state.VelocityPx.Y);
                        state.Ai0 = 1f;
                    }
                    else if (state.VelocityPx.Y > 0f)
                    {
                        state.VelocityPx.Y = -Mathf.Abs(state.VelocityPx.Y);
                        state.Ai0 = -1f;
                    }
                }
            }

            if (chase)
            {
                state.Ai0 = 0f;
                if (kind == FishAi016Kind.Arapaima)
                {
                    if (horiz.Dot(dirH) < 0f)
                        horiz *= 0.95f;
                    horiz += dirH * FishAi016ArapaimaAccelHoriz;
                    float horizLength = horiz.Length();
                    if (horizLength > FishAi016ArapaimaMaxHoriz)
                        horiz = horiz / horizLength * FishAi016ArapaimaSetHoriz;
                    state.VelocityPx.Y += dirV * FishAi016ArapaimaAccelVert;
                    if (state.VelocityPx.Y > FishAi016ArapaimaMaxVert)
                        state.VelocityPx.Y = FishAi016ArapaimaSetVert;
                    if (state.VelocityPx.Y < -FishAi016ArapaimaMaxVert)
                        state.VelocityPx.Y = -FishAi016ArapaimaSetVert;
                }
                else if (kind == FishAi016Kind.SharkAngler)
                {
                    horiz += dirH * FishAi016SharkAccel;
                    float horizLength = horiz.Length();
                    if (horizLength > FishAi016SharkMaxHoriz)
                        horiz = horiz / horizLength * FishAi016SharkMaxHoriz;
                    state.VelocityPx.Y += dirV * FishAi016SharkAccel;
                    if (state.VelocityPx.Y > FishAi016SharkMaxVert)
                        state.VelocityPx.Y = FishAi016SharkMaxVert;
                    if (state.VelocityPx.Y < -FishAi016SharkMaxVert)
                        state.VelocityPx.Y = -FishAi016SharkMaxVert;
                }
                else
                {
                    horiz += dirH * FishAi016DefaultAccel;
                    float horizLength = horiz.Length();
                    if (horizLength > FishAi016DefaultMaxHoriz)
                        horiz = horiz / horizLength * FishAi016DefaultMaxHoriz;
                    state.VelocityPx.Y += dirV * FishAi016DefaultAccel;
                    if (state.VelocityPx.Y > FishAi016DefaultMaxVert)
                        state.VelocityPx.Y = FishAi016DefaultMaxVert;
                    if (state.VelocityPx.Y < -FishAi016DefaultMaxVert)
                        state.VelocityPx.Y = -FishAi016DefaultMaxVert;
                }
            }
            else
            {
                if (state.Ai0 == 0f)
                    state.Ai0 = 1f;
                if (kind == FishAi016Kind.Arapaima)
                {
                    horiz += dirH * 0.2f;
                    if (horiz.Length() > 2f)
                        horiz *= 0.95f;
                    if (state.Ai0 == -1f)
                    {
                        float limitUp = dirV > 0f ? 1.0f : (dirV < 0f ? 0.2f : 0.6f);
                        state.VelocityPx.Y += 0.02f;
                        if (state.VelocityPx.Y > limitUp)
                            state.Ai0 = 1f;
                    }
                    else
                    {
                        float limitDown = dirV > 0f ? 0.2f : (dirV < 0f ? 1.0f : 0.6f);
                        state.VelocityPx.Y -= 0.02f;
                        if (state.VelocityPx.Y < -limitDown)
                            state.Ai0 = -1f;
                    }
                }
                else
                {
                    horiz += dirH * 0.1f;
                    if (horiz.Length() > 1f)
                        horiz *= 0.95f;
                    if (state.Ai0 == -1f)
                    {
                        state.VelocityPx.Y += 0.01f;
                        if (state.VelocityPx.Y > 0.3f)
                            state.Ai0 = 1f;
                    }
                    else
                    {
                        state.VelocityPx.Y -= 0.01f;
                        if (state.VelocityPx.Y < -0.3f)
                            state.Ai0 = -1f;
                    }
                    if (Mathf.Abs(state.VelocityPx.Y) > 0.4f)
                        state.VelocityPx.Y *= 0.95f;
                }
            }

            state.VelocityPx.X = horiz.X;
            state.VelocityPx.Z = horiz.Z;
            return state;
        }

        // Dry land: on-floor flop/slide, then 0.3 px/tick^2 gravity to 10 px/tick max.
        if (Mathf.Abs(state.VelocityPx.Y) < 0.0001f)
        {
            if (kind == FishAi016Kind.SharkAngler)
            {
                horiz *= 0.94f;
                if (Mathf.Abs(horiz.X) < 0.2f && Mathf.Abs(horiz.Z) < 0.2f)
                    horiz = Vector3.Zero;
            }
            else
            {
                state.VelocityPx = flopImpulsePx;
                horiz = new Vector3(state.VelocityPx.X, 0f, state.VelocityPx.Z);
            }
        }
        state.VelocityPx.X = horiz.X;
        state.VelocityPx.Z = horiz.Z;
        state.VelocityPx.Y -= FishAi016DryGravity;
        if (state.VelocityPx.Y < -FishAi016DryMaxFall)
            state.VelocityPx.Y = -FishAi016DryMaxFall;
        state.Ai0 = 1f;
        return state;
    }

    private bool Fish016CanHit(Vector3 from, Vector3 to)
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

    private void TickFishAi016(float dt)
    {
        if (!_fish016Active || IsDead || dt <= 0f) return;
        _fish016TickAccumulator += dt * 60f;
        int steps = (int)_fish016TickAccumulator;
        if (steps <= 0) return;
        _fish016TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepFish016RuntimeTick();
            Vector3 motion = _fish016State.VelocityPx * FishAi016Pixel;
            if (motion.LengthSquared() <= 0.0000001f)
                continue;
            var collision = MoveAndCollide(motion);
            _fish016CollideHorizontal = false;
            _fish016CollideVertical = false;
            if (collision == null) continue;
            Vector3 normal = collision.GetNormal();
            if (Mathf.Abs(normal.X) > 0.1f || Mathf.Abs(normal.Z) > 0.1f)
                _fish016CollideHorizontal = true;
            if (Mathf.Abs(normal.Y) > 0.1f)
                _fish016CollideVertical = true;
            var main = Player?.MainScene;
            bool wet = main?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
            if (!wet)
            {
                if (normal.Y > 0.5f && _fish016State.VelocityPx.Y < 0f)
                    _fish016State.VelocityPx.Y = 0f;
                else if (normal.Y < -0.5f && _fish016State.VelocityPx.Y > 0f)
                    _fish016State.VelocityPx.Y = 0f;
            }
        }
    }

    private void StepFish016RuntimeTick()
    {
        var main = Player?.MainScene;
        bool wet = main?.FluidSystem?.GetFluidAt(GlobalPosition) != FluidType.None;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        bool playerWet = false;
        bool canHit = false;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            toTargetPx = (targetCenter - GlobalPosition) / FishAi016Pixel;
            playerWet = main?.FluidSystem?.GetFluidAt(targetCenter) != FluidType.None;
            canHit = Fish016CanHit(GlobalPosition, targetCenter);
        }
        Vector3 flopImpulse = Vector3.Zero;
        if (!wet && _fish016Kind != FishAi016Kind.SharkAngler)
        {
            float vyTerraria = GD.RandRange(-50, -20) * 0.1f;
            float vx = GD.RandRange(-20, 19) * 0.1f;
            flopImpulse = new Vector3(vx, -vyTerraria, 0f);
        }
        _fish016State = StepFishAi016State(_fish016State, _fish016Kind, toTargetPx,
            targetValid, wet, playerWet, canHit, _fish016CollideHorizontal,
            _fish016CollideVertical, flopImpulse);
    }

    public void ResetFish016StateForTest(Vector3 velocityPx)
    {
        _fish016State = new FishAi016State { VelocityPx = velocityPx };
        _fish016TickAccumulator = 0f;
        _fish016CollideHorizontal = false;
        _fish016CollideVertical = false;
    }

    public void SetFish016VelocityForTest(Vector3 velocityPx)
    {
        _fish016State.VelocityPx = velocityPx;
    }

    public void AdvanceFish016ForTest(int ticks, bool wet, bool playerWet, bool canHit,
        bool collideHorizontal, bool collideVertical)
    {
        if (!_fish016Active) return;
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        if (targetValid && target != null)
            toTargetPx = (target.GlobalPosition + Vector3.Up * 0.8f - GlobalPosition) / FishAi016Pixel;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            Vector3 flop = Vector3.Zero;
            if (!wet && _fish016Kind != FishAi016Kind.SharkAngler)
            {
                float vyTerraria = GD.RandRange(-50, -20) * 0.1f;
                float vx = GD.RandRange(-20, 19) * 0.1f;
                flop = new Vector3(vx, -vyTerraria, 0f);
            }
            _fish016State = StepFishAi016State(_fish016State, _fish016Kind, toTargetPx,
                targetValid, wet, playerWet, canHit, collideHorizontal, collideVertical, flop);
        }
    }
}
