using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 174 Herpling, NPC 177 Derpling and NPC 378 Chattering Teeth
/// Bomb (NPC.cs SetDefaults 9071-9083 / 9112-9124 / 11513-11525, AI_041
/// 25191-25407). Ground hopper with an ai[0] jump windup, ai[1] jump-cycle
/// counter (Derpling big hop after 2 normal hops; Herpling/Bomb after 3),
/// ai[2] cooldown/explosion timer, ai[3] stuck-at-origin direction flip,
/// Herpling wet bounce, Derpling air ceiling slowdown, and Chattering Teeth
/// Bomb proximity/water 160x160 self-detonation over 9 ticks.
/// 2D X maps to the 3D horizontal plane through a normalized heading vector.
/// </summary>
public partial class Enemy
{
    public const float Ai041Pixel = 0.03125f;
    public const float Ai041GravityPxPerTickSq = 0.3f;
    public const float Ai041MaxFallSpeedPx = 10f;
    public const float Ai041HerplingJumpSpeedPx = 5f;
    public const float Ai041HerplingBigJumpSpeedPx = 9f;
    public const float Ai041HerplingJumpHorizPx = 5f;
    public const float Ai041HerplingBigJumpHorizPx = 3f;
    public const int Ai041HerplingBigJumpCycle = 3;
    public const float Ai041DerplingJumpSpeedPx = 7.5f;
    public const float Ai041DerplingBigJumpSpeedPx = 11.5f;
    public const float Ai041DerplingJumpHorizPx = 4f;
    public const float Ai041DerplingBigJumpHorizPx = 2f;
    public const int Ai041DerplingBigJumpCycle = 2;
    public const float Ai041FarJumpScale = 400f;
    public const float Ai041HerplingJumpBonusScale = 10f;
    public const float Ai041DerplingJumpBonusScale = 5f;
    public const float Ai041MaxJumpBonus = 30f;
    public const float Ai041WindupActionThreshold = -30f;
    public const float Ai041MidRangeMinPx = 200f;
    public const float Ai041MidRangeMaxPx = 350f;
    public const float Ai041HerplingAirMaxSpeedPx = 3f;
    public const float Ai041DerplingAirMaxSpeedPx = 4f;
    public const float Ai041AirAccelPx = 0.2f;
    public const float Ai041AirDamp = 0.93f;
    public const float Ai041DerplingAboveDamp = 0.92f;
    public const float Ai041DerplingAboveVerticalDamp = 0.9f;
    public const float Ai041DerplingAboveVerticalDropPx = 0.1f;
    public const float Ai041GroundDamp = 0.8f;
    public const float Ai041GroundStopPx = 0.1f;
    public const float Ai041HerplingGroundGain = 5f;
    public const float Ai041DerplingGroundGain = 2f;
    public const float Ai041StuckCooldown = 300f;
    public const float Ai041NormalJumpReset = -120f;
    public const float Ai041BigJumpReset = -200f;
    public const float Ai041InitialJumpTimer = -100f;
    public const float Ai041WetRiseAccelPx = 0.3f;
    public const float Ai041WetRiseCapPx = 4f;
    public const float Ai041WetFallCapPx = 4f;
    public const float Ai041WetFallDamp = 0.95f;
    public const float Ai041WetCeilingKickPx = 2f;
    public const float Ai041WetFloorBouncePx = 5f;
    public const float Ai041BombTriggerRangePx = 64f;
    public const int Ai041BombTriggerCycle = 5;
    public const float Ai041BombTriggerCooldown = 10f;
    public const float Ai041BombExplosionHalfExtentPx = 80f;
    public const float Ai041PlayerHalfWidthPx = 10f;
    public const float Ai041PlayerHalfHeightPx = 21f;
    public const float Ai041HerplingHalfHeightPx = 13f;
    public const float Ai041HerplingHalfWidthPx = 26f;
    public const float Ai041DerplingHalfHeightPx = 22f;
    public const float Ai041DerplingHalfWidthPx = 29f;
    public const float Ai041ChatteringHalfHeightPx = 13f;
    public const float Ai041ChatteringHalfWidthPx = 10f;
    public const int Ai041NoseDustId = 6;
    public const int Ai041BlastDust31Id = 31;
    public const int Ai041BlastDust6Id = 6;
    public const int Ai041LeapSoundType = 29;
    public const int Ai041LeapSoundStyle = 124;

    public struct Ai041State
    {
        public float JumpTimer;        // vanilla ai[0]
        public int JumpCycle;          // vanilla ai[1]
        public float Cooldown;         // vanilla ai[2]
        public Vector3 VelocityPx;     // Godot axes, pixels per tick (Y up)
        public Vector3 Heading;        // normalized horizontal heading (XZ)
        public int FacingSign;         // vanilla direction (+1 right / -1 left)
        public bool HasJumpAnchor;     // vanilla ai[3] == position.X anchor present
        public Vector3 JumpAnchor;     // 3D anchor XZ in world units
        public bool Invulnerable;      // vanilla dontTakeDamage during 378 blast
        public bool Finished;          // vanilla life = -1 self-destruct tick
        public bool StartedSpecialJump;
        public bool ClearJumpAnchorThisTick;
        public int Action;             // vanilla aiAction (1 = jump windup walk)
        public bool NoseDustThisTick;
        public bool ExplosionDustThisTick;
        public bool PlayLeapSound;
        public bool PlayExplosionSound;
    }

    private bool _ai041Active;
    private bool _ai041IsDerpling;
    private bool _ai041IsChattering;
    private Ai041State _ai041State;
    private float _ai041TickAccumulator;
    private bool _ai041PrevCollideX;
    private bool _ai041PrevCollideY;
    private float _ai041OldPreCollisionVelocityY;
    private int _ai041NoseDustTicks;
    private int _ai041BlastDustTicks;
    private int _ai041ExplosionSoundsPlayed;
    private int _ai041LeapSoundsPlayed;

    public bool IsAi041 => _ai041Active;
    public bool IsAi041Derpling => _ai041IsDerpling;
    public bool IsAi041Chattering => _ai041IsChattering;
    public float Ai041JumpTimer => _ai041State.JumpTimer;
    public int Ai041JumpCycle => _ai041State.JumpCycle;
    public float Ai041Cooldown => _ai041State.Cooldown;
    public Vector3 Ai041VelocityPx => _ai041State.VelocityPx;
    public Vector3 Ai041Heading => _ai041State.Heading;
    public int Ai041FacingSign => _ai041State.FacingSign;
    public int Ai041Action => _ai041State.Action;
    public bool Ai041Invulnerable => _ai041State.Invulnerable;
    public bool Ai041Finished => _ai041State.Finished;
    public bool Ai041HasJumpAnchor => _ai041State.HasJumpAnchor;
    public int Ai041NoseDustSpawned => _ai041NoseDustTicks;
    public int Ai041BlastDustTicks => _ai041BlastDustTicks;
    public int Ai041ExplosionSoundsPlayed => _ai041ExplosionSoundsPlayed;
    public int Ai041LeapSoundsPlayed => _ai041LeapSoundsPlayed;

    /// <summary>Test hook: -1 uses vanilla 1/3 random nose-dust roll; 0..2 forces the roll.</summary>
    public int Ai041NoseDustRollOverride { get; set; } = -1;

    private void ConfigureAi041()
    {
        _ai041Active = TypeId is "Herpling" or "Derpling" or "ChatteringTeethBomb";
        if (!_ai041Active) return;
        _ai041IsDerpling = TypeId == "Derpling";
        _ai041IsChattering = TypeId == "ChatteringTeethBomb";
        _ai041State = default;
        _ai041State.Heading = new Vector3(-1f, 0f, 0f);
        _ai041State.FacingSign = -1;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceAi041Target(ref _ai041State, (targetCenter - GlobalPosition) / Ai041Pixel);
        }
        _ai041TickAccumulator = 0f;
        _ai041PrevCollideX = false;
        _ai041PrevCollideY = false;
        _ai041OldPreCollisionVelocityY = 0f;
        _ai041NoseDustTicks = 0;
        _ai041BlastDustTicks = 0;
        _ai041ExplosionSoundsPlayed = 0;
        _ai041LeapSoundsPlayed = 0;
        Ai041NoseDustRollOverride = -1;
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void FaceAi041Target(ref Ai041State state, Vector3 toTargetPx)
    {
        Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (horizontal.LengthSquared() > 0.0001f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        state.FacingSign = toTargetPx.X < 0f ? -1 : 1;
    }

    private static void ApplyAi041Gravity(ref Ai041State state)
    {
        state.VelocityPx.Y -= Ai041GravityPxPerTickSq;
        if (state.VelocityPx.Y < -Ai041MaxFallSpeedPx)
            state.VelocityPx.Y = -Ai041MaxFallSpeedPx;
    }

    private static float Ai041ForwardSpeed(Ai041State state) =>
        state.VelocityPx.X * state.Heading.X + state.VelocityPx.Z * state.Heading.Z;

    private static void Ai041SteerAir(ref Ai041State state, float maxForward)
    {
        float forward = Ai041ForwardSpeed(state);
        if (forward >= maxForward) return;
        if (forward > -0.1f)
        {
            state.VelocityPx.X += state.Heading.X * Ai041AirAccelPx;
            state.VelocityPx.Z += state.Heading.Z * Ai041AirAccelPx;
        }
        else
        {
            state.VelocityPx.X *= Ai041AirDamp;
            state.VelocityPx.Z *= Ai041AirDamp;
        }
    }

    /// <summary>One fixed 60 Hz AI_041 tick including vanilla 0.3 px/tick^2 gravity.</summary>
    public static Ai041State StepAi041State(
        Ai041State state,
        Vector3 toTargetPx,
        bool isDerpling,
        bool isChattering,
        bool wet,
        bool collideX,
        bool collideY,
        float oldVelocityYBeforeCollisionPx,
        bool stuckAtJumpOrigin,
        bool noseDustRoll = false)
    {
        state.StartedSpecialJump = false;
        state.ClearJumpAnchorThisTick = false;
        state.Action = 0;
        state.NoseDustThisTick = false;
        state.ExplosionDustThisTick = false;
        state.PlayLeapSound = false;
        state.PlayExplosionSound = false;
        if (state.Heading.LengthSquared() > 0.0001f)
            state.Heading = state.Heading.Normalized();
        else
            FaceAi041Target(ref state, toTargetPx);
        if (state.FacingSign == 0)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;

        if (state.Cooldown > 1f)
            state.Cooldown -= 1f;
        if (state.Cooldown == 0f)
        {
            state.JumpTimer = Ai041InitialJumpTimer;
            state.Cooldown = 1f;
            FaceAi041Target(ref state, toTargetPx);
        }

        // NPC.cs 25207-25218: type 378 non-armed nose dust 1/3 roll.
        if (isChattering && state.JumpCycle != Ai041BombTriggerCycle && noseDustRoll)
            state.NoseDustThisTick = true;

        if (isChattering)
        {
            if (state.JumpCycle == Ai041BombTriggerCycle)
            {
                state.VelocityPx = Vector3.Zero;
                state.Invulnerable = true;
                // NPC.cs 25230-25256: armed blast dust while ai[2] > 7 and
                // Item14 sound at ai[2] == 9 (after the per-tick decrement).
                if (state.Cooldown > 7f)
                {
                    state.ExplosionDustThisTick = true;
                    if (state.Cooldown == 9f)
                        state.PlayExplosionSound = true;
                }
                if (state.Cooldown <= 1f)
                    state.Finished = true;
                ApplyAi041Gravity(ref state);
                return state;
            }
            if (wet || toTargetPx.Length() < Ai041BombTriggerRangePx)
            {
                state.JumpCycle = Ai041BombTriggerCycle;
                state.Cooldown = Ai041BombTriggerCooldown;
                ApplyAi041Gravity(ref state);
                return state;
            }
        }
        else if (wet && !isDerpling)
        {
            if (collideX)
            {
                // NPC.cs 25279: direction *= -direction always yields -1 for ±1.
                state.Heading = new Vector3(-1f, 0f, 0f);
                state.FacingSign = -1;
            }
            if (collideY)
            {
                FaceAi041Target(ref state, toTargetPx);
                if (oldVelocityYBeforeCollisionPx > 0f)
                    state.VelocityPx.Y = -Ai041WetFloorBouncePx;
                else
                    state.VelocityPx.Y += Ai041WetCeilingKickPx;
            }
            if (state.VelocityPx.Y < -Ai041WetFallCapPx)
                state.VelocityPx.Y *= Ai041WetFallDamp;
            state.VelocityPx.Y += Ai041WetRiseAccelPx;
            if (state.VelocityPx.Y > Ai041WetRiseCapPx)
                state.VelocityPx.Y = Ai041WetRiseCapPx;
        }

        bool grounded = Mathf.Abs(state.VelocityPx.Y) <= 0.0001f;
        if (grounded)
        {
            if (stuckAtJumpOrigin)
            {
                state.Heading = -state.Heading;
                state.FacingSign *= -1;
                state.Cooldown = Ai041StuckCooldown;
            }
            state.ClearJumpAnchorThisTick = true;
            state.VelocityPx.X *= Ai041GroundDamp;
            state.VelocityPx.Z *= Ai041GroundDamp;
            float horizontalSpeed = new Vector2(state.VelocityPx.X, state.VelocityPx.Z).Length();
            if (horizontalSpeed < Ai041GroundStopPx)
            {
                state.VelocityPx.X = 0f;
                state.VelocityPx.Z = 0f;
            }
            state.JumpTimer += isDerpling ? Ai041DerplingGroundGain : Ai041HerplingGroundGain;
            float distance = toTargetPx.Length();
            float bonus = Ai041FarJumpScale / distance *
                (isDerpling ? Ai041DerplingJumpBonusScale : Ai041HerplingJumpBonusScale);
            if (bonus > Ai041MaxJumpBonus)
                bonus = Ai041MaxJumpBonus;
            state.JumpTimer += (int)bonus;
            if (state.JumpTimer >= 0f)
            {
                if (state.Cooldown == 1f)
                    FaceAi041Target(ref state, toTargetPx);
                bool midRange = distance < Ai041MidRangeMaxPx && distance > Ai041MidRangeMinPx;
                float extraHoriz = midRange ? 1f : 0f;
                if (isDerpling)
                {
                    if (state.JumpCycle == Ai041DerplingBigJumpCycle)
                    {
                        state.VelocityPx.Y = Ai041DerplingBigJumpSpeedPx;
                        state.VelocityPx.X += (Ai041DerplingBigJumpHorizPx + extraHoriz) * state.Heading.X;
                        state.VelocityPx.Z += (Ai041DerplingBigJumpHorizPx + extraHoriz) * state.Heading.Z;
                        state.JumpTimer = Ai041BigJumpReset;
                        state.JumpCycle = 0;
                        state.StartedSpecialJump = true;
                    }
                    else
                    {
                        state.VelocityPx.Y = Ai041DerplingJumpSpeedPx;
                        state.VelocityPx.X += (Ai041DerplingJumpHorizPx + extraHoriz) * state.Heading.X;
                        state.VelocityPx.Z += (Ai041DerplingJumpHorizPx + extraHoriz) * state.Heading.Z;
                        state.JumpTimer = Ai041NormalJumpReset;
                        state.JumpCycle += 1;
                    }
                }
                else
                {
                    // NPC.cs 25354: Chattering Teeth Bomb jump plays legacy (29,124).
                    if (isChattering)
                        state.PlayLeapSound = true;
                    if (state.JumpCycle == Ai041HerplingBigJumpCycle)
                    {
                        state.VelocityPx.Y = Ai041HerplingBigJumpSpeedPx;
                        state.VelocityPx.X += (Ai041HerplingBigJumpHorizPx + extraHoriz) * state.Heading.X;
                        state.VelocityPx.Z += (Ai041HerplingBigJumpHorizPx + extraHoriz) * state.Heading.Z;
                        state.JumpTimer = Ai041BigJumpReset;
                        state.JumpCycle = 0;
                        state.StartedSpecialJump = true;
                    }
                    else
                    {
                        state.VelocityPx.Y = Ai041HerplingJumpSpeedPx;
                        state.VelocityPx.X += (Ai041HerplingJumpHorizPx + extraHoriz) * state.Heading.X;
                        state.VelocityPx.Z += (Ai041HerplingJumpHorizPx + extraHoriz) * state.Heading.Z;
                        state.JumpTimer = Ai041NormalJumpReset;
                        state.JumpCycle += 1;
                    }
                }
            }
            else if (state.JumpTimer >= Ai041WindupActionThreshold)
            {
                state.Action = 1;
            }
        }
        else if (isDerpling)
        {
            bool abovePlayer = toTargetPx.Y <
                    -(Ai041DerplingHalfHeightPx + Ai041PlayerHalfHeightPx) &&
                Mathf.Abs(toTargetPx.X) < Ai041DerplingHalfWidthPx + Ai041PlayerHalfWidthPx &&
                Mathf.Abs(toTargetPx.Z) < Ai041DerplingHalfWidthPx + Ai041PlayerHalfWidthPx;
            if (abovePlayer)
            {
                state.VelocityPx.X *= Ai041DerplingAboveDamp;
                state.VelocityPx.Z *= Ai041DerplingAboveDamp;
                if (state.VelocityPx.Y > 0f)
                {
                    state.VelocityPx.Y *= Ai041DerplingAboveVerticalDamp;
                    state.VelocityPx.Y -= Ai041DerplingAboveVerticalDropPx;
                }
            }
            else
            {
                Ai041SteerAir(ref state, Ai041DerplingAirMaxSpeedPx);
            }
        }
        else
        {
            Ai041SteerAir(ref state, Ai041HerplingAirMaxSpeedPx);
        }

        ApplyAi041Gravity(ref state);
        return state;
    }

    private float Ai041ColliderHalfHeight()
    {
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f * Mathf.Abs(HitCollider.Scale.Y);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius * Mathf.Abs(HitCollider.Scale.Y);
        return 0.5f;
    }

    private bool Ai041InWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        float halfHeight = Ai041ColliderHalfHeight();
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * (halfHeight * 0.8f)) == FluidType.Water;
    }

    private static float Ai041AnchorDistance(Vector3 a, Vector3 b)
    {
        float dx = a.X - b.X;
        float dz = a.Z - b.Z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private void TryAi041ExplosionContact(Player target, Vector3 toTargetPx)
    {
        float horizontalReach = Ai041BombExplosionHalfExtentPx + Ai041PlayerHalfWidthPx;
        float verticalReach = Ai041BombExplosionHalfExtentPx + Ai041PlayerHalfHeightPx;
        if (Mathf.Abs(toTargetPx.X) > horizontalReach) return;
        if (Mathf.Abs(toTargetPx.Z) > horizontalReach) return;
        if (Mathf.Abs(toTargetPx.Y) > verticalReach) return;
        DealContactDamageToPlayerForTest(target, 3f);
    }

    private void TickAi041(float dt)
    {
        if (!_ai041Active || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _ai041TickAccumulator += dt * 60f;
        int steps = (int)_ai041TickAccumulator;
        if (steps <= 0) return;
        _ai041TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi041Tick(target);
        }
    }

    private void SpawnAi041NoseDust()
    {
        _ai041NoseDustTicks++;
        var main = Player?.MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        float spriteDir = _ai041State.FacingSign < 0 ? -1f : 1f;
        Vector3 offset = new(-6f * spriteDir * Ai041Pixel, 10f * Ai041Pixel, 0f);
        VanillaDustBurst.Spawn(main, GlobalPosition + offset, Ai041NoseDustId, 1,
            0.3f, 0.12f, 0.35f, 1.5f, "ai041_chattering_nose_dust", noGravity: true);
    }

    private void SpawnAi041BlastDust()
    {
        _ai041BlastDustTicks++;
        var main = Player?.MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        VanillaDustBurst.Spawn(main, GlobalPosition, Ai041BlastDust31Id, 8,
            1.4f, 2.5f, 0.65f, 1.5f, "ai041_chattering_blast_dust");
        VanillaDustBurst.Spawn(main, GlobalPosition, Ai041BlastDust6Id, 32,
            3.0f, 2.5f, 0.65f, 2.5f, "ai041_chattering_blast_dust", noGravity: true);
        VanillaDustBurst.Spawn(main, GlobalPosition, Ai041BlastDust6Id, 32,
            2.0f, 2.5f, 0.65f, 1.5f, "ai041_chattering_blast_dust", noGravity: true);
    }

    private void StepAi041Tick(Player target)
    {
        if (_ai041State.Finished) return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Ai041Pixel;
        bool wet = Ai041InWater();
        bool stuckAtOrigin = _ai041State.HasJumpAnchor &&
            Ai041AnchorDistance(GlobalPosition, _ai041State.JumpAnchor) <= 0.001f;
        bool noseDustRoll = _ai041IsChattering &&
            (Ai041NoseDustRollOverride >= 0
                ? Ai041NoseDustRollOverride == 0
                : GD.RandRange(0, 2) == 0);
        _ai041State = StepAi041State(_ai041State, toTargetPx,
            _ai041IsDerpling, _ai041IsChattering, wet,
            _ai041PrevCollideX, _ai041PrevCollideY,
            _ai041OldPreCollisionVelocityY, stuckAtOrigin, noseDustRoll);
        _ai041PrevCollideX = false;
        _ai041PrevCollideY = false;

        if (_ai041State.ClearJumpAnchorThisTick)
            _ai041State.HasJumpAnchor = false;
        if (_ai041State.StartedSpecialJump)
        {
            _ai041State.JumpAnchor = new Vector3(GlobalPosition.X, 0f, GlobalPosition.Z);
            _ai041State.HasJumpAnchor = true;
        }
        DamageImmune = _ai041State.Invulnerable;
        if (_ai041State.NoseDustThisTick)
            SpawnAi041NoseDust();
        if (_ai041State.PlayLeapSound)
        {
            _ai041LeapSoundsPlayed++;
            SoundManager.Instance?.PlayLegacy(Ai041LeapSoundType, Ai041LeapSoundStyle,
                GlobalPosition);
        }
        if (_ai041State.ExplosionDustThisTick)
            SpawnAi041BlastDust();
        if (_ai041State.PlayExplosionSound)
        {
            _ai041ExplosionSoundsPlayed++;
            SoundManager.PlaySoundIdStyle("Item14", GlobalPosition);
        }

        if (_ai041State.Finished)
        {
            QueueFree();
            return;
        }
        if (_ai041IsChattering && _ai041State.Invulnerable)
            TryAi041ExplosionContact(target, toTargetPx);

        Vector3 preCollisionVelocity = _ai041State.VelocityPx;
        Vector3 motion = preCollisionVelocity * Ai041Pixel;
        var collision = MoveAndCollide(motion);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f)
            {
                if (_ai041State.VelocityPx.Y < 0f)
                    _ai041State.VelocityPx.Y = 0f;
                _ai041PrevCollideY = true;
            }
            else if (normal.Y < -0.5f)
            {
                if (_ai041State.VelocityPx.Y > 0f)
                    _ai041State.VelocityPx.Y = 0f;
                _ai041PrevCollideY = true;
            }
            else
            {
                Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                if (flatNormal.LengthSquared() > 0.0001f)
                {
                    flatNormal = flatNormal.Normalized();
                    float into = _ai041State.VelocityPx.X * flatNormal.X +
                        _ai041State.VelocityPx.Z * flatNormal.Z;
                    if (into < 0f)
                    {
                        _ai041State.VelocityPx.X -= into * flatNormal.X;
                        _ai041State.VelocityPx.Z -= into * flatNormal.Z;
                        _ai041PrevCollideX = true;
                    }
                }
            }
        }
        _ai041OldPreCollisionVelocityY = preCollisionVelocity.Y;
    }

    public void ResetAi041StateForTest()
    {
        bool invulnerable = _ai041State.Invulnerable;
        _ai041State = default;
        _ai041State.Heading = new Vector3(-1f, 0f, 0f);
        _ai041State.FacingSign = -1;
        _ai041State.Invulnerable = invulnerable;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceAi041Target(ref _ai041State, (targetCenter - GlobalPosition) / Ai041Pixel);
        }
        _ai041TickAccumulator = 0f;
        _ai041PrevCollideX = false;
        _ai041PrevCollideY = false;
        _ai041OldPreCollisionVelocityY = 0f;
        _ai041NoseDustTicks = 0;
        _ai041BlastDustTicks = 0;
        _ai041ExplosionSoundsPlayed = 0;
        _ai041LeapSoundsPlayed = 0;
        Ai041NoseDustRollOverride = -1;
        DamageImmune = invulnerable;
    }

    public void SetAi041StateForTest(float jumpTimer, int jumpCycle, float cooldown)
    {
        _ai041State.JumpTimer = jumpTimer;
        _ai041State.JumpCycle = jumpCycle;
        _ai041State.Cooldown = cooldown;
    }

    public void SetAi041VelocityForTest(Vector3 velocityPx) =>
        _ai041State.VelocityPx = velocityPx;

    public void SetAi041HeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.0001f) return;
        _ai041State.Heading = flat.Normalized();
        _ai041State.FacingSign = x < 0f ? -1 : 1;
    }

    public void AdvanceAi041ForTest(int ticks)
    {
        if (!_ai041Active) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion() || _ai041State.Finished) return;
            StepAi041Tick(target);
        }
    }
}
