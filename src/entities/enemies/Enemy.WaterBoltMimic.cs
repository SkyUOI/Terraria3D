using Godot;
using Terraria3D.audio;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 694 Water Bolt Mimic (NPC.cs SetDefaults 15159-15172, AI_010
/// type==694 branch 18393-18715). Starts dormant (ai[3]=3) until hit; wakes
/// with ai[3]=4 for 80 ticks (invulnerable), then becomes active. Active AI
/// chases in 3D with the Cursed Skull speed/accel tiers, near-distance
/// oscillator, 600-tick boost, &lt;100 px retreat (ai[1]=-60), and a two-mode
/// attack cycle: ai[3]=1 windup 120 ticks then 30-tick weave spawning NPC 33
/// WaterSphere at ai[2]==17 with Item_8; ai[3]=2 charge 60 ticks (speed 14
/// after ai[2]>=10).
/// </summary>
public partial class Enemy
{
    public const float WaterBoltMimicPixel = 0.03125f;
    public const float WaterBoltMimicBoostStartTicks = 600f;
    public const float WaterBoltMimicBoostResetTicks = 650f;
    public const float WaterBoltMimicAttackRangeClosePx = 100f;
    public const float WaterBoltMimicAttackRangeChargeFarPx = 300f;
    public const float WaterBoltMimicAttackRangeMaxPx = 500f;
    public const float WaterBoltMimicAttackWindupTicks = 120f;
    public const float WaterBoltMimicAttackWeaveTicks = 30f;
    public const float WaterBoltMimicAttackChargeTicks = 60f;
    public const float WaterBoltMimicRetreatTimer = -300f;
    public const float WaterBoltMimicSpawnWaterSphereTick = 17f;
    public const int WaterBoltMimicWakeTicks = 80;

    public struct WaterBoltMimicState
    {
        public float Ai0; // near-range oscillator
        public float Ai1; // lifetime/retreat timer
        public float Ai2; // attack cycle timer
        public float Ai3; // 3 dormant, 4 waking, 0 active, 1 weave, 2 charge
        public float RotationRadians;
        public float SpriteDirection;
        public int FacingSign; // vanilla direction retained across dead/inactive target
        public Vector3 VelocityPx;
        public bool SpawnWaterSphere;
        public bool PlayCastSound;
    }

    private bool _waterBoltMimicActive;
    private WaterBoltMimicState _waterBoltMimicState;
    private float _waterBoltMimicTickAccumulator;
    private bool _waterBoltMimicJustHit;

    public bool IsWaterBoltMimic => _waterBoltMimicActive;
    public WaterBoltMimicState WaterBoltMimicSnapshot => _waterBoltMimicState;
    public float WaterBoltMimicAi1 => _waterBoltMimicState.Ai1;
    public float WaterBoltMimicAi2 => _waterBoltMimicState.Ai2;
    public float WaterBoltMimicAi3 => _waterBoltMimicState.Ai3;
    public float WaterBoltMimicRotationRadians => _waterBoltMimicState.RotationRadians;
    public Vector3 WaterBoltMimicVelocityPx => _waterBoltMimicState.VelocityPx;
    public int WaterBoltMimicWaterSpheresSpawned { get; private set; }
    public int WaterBoltMimicCastSoundCount { get; private set; }

    private void ConfigureWaterBoltMimic()
    {
        _waterBoltMimicActive = TypeId == "WaterBoltMimic";
        if (!_waterBoltMimicActive) return;
        _waterBoltMimicState = new WaterBoltMimicState
        {
            Ai3 = 3f,
            SpriteDirection = 1f,
            FacingSign = 0,
        };
        _waterBoltMimicTickAccumulator = 0f;
        _waterBoltMimicJustHit = false;
        WaterBoltMimicWaterSpheresSpawned = 0;
        WaterBoltMimicCastSoundCount = 0;
        IsFlying = true;
        CollisionMask = 0; // vanilla noGravity + noTileCollide
        DamageImmune = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private void SyncWaterBoltMimicKnockback()
    {
        if (Health == null) return;
        // Vanilla AI_010 type 694: knockBackResist 0 dormant (ai[3]==3),
        // 1 during wake (ai[3]==4), 0.2 active; Health stores 1 - knockBackResist.
        float kbResist = _waterBoltMimicState.Ai3 == 3f ? 0f
            : _waterBoltMimicState.Ai3 == 4f ? 1f : 0.2f;
        Health.KnockbackResistance = 1f - kbResist;
    }

    private static float AccelerateComponent(float current, float target, float accel)
    {
        if (current < target) return current + accel;
        if (current > target) return current - accel;
        return current;
    }

    /// <summary>One fixed 60 Hz Water Bolt Mimic AI_010 tick (pure).</summary>
    public static WaterBoltMimicState StepWaterBoltMimicState(WaterBoltMimicState state,
        Vector3 toTargetPx, Vector3 toAttackTargetPx, bool targetValid, bool justHit,
        bool chooseChargeBranch)
    {
        state.SpawnWaterSphere = false;
        state.PlayCastSound = false;

        if (state.Ai3 != 3f)
            state.Ai1 += 1f;
        if (targetValid && Mathf.Abs(toTargetPx.X) > 0.0001f)
            state.FacingSign = toTargetPx.X >= 0f ? 1 : -1;
        else if (state.FacingSign == 0)
            state.FacingSign = 1;

        if (state.Ai3 == 3f)
        {
            state.VelocityPx = Vector3.Zero;
            state.RotationRadians = 0f;
            state.SpriteDirection = 1f;
            if (justHit)
                state.Ai3 = 4f;
            return state;
        }

        if (state.Ai3 == 4f)
        {
            state.VelocityPx = Vector3.Zero;
            state.RotationRadians = 0f;
            state.SpriteDirection = 1f;
            if (state.Ai1 > WaterBoltMimicWakeTicks)
            {
                state.Ai1 = 0f;
                state.Ai3 = 0f;
            }
            return state;
        }

        float distance = toTargetPx.Length();
        bool flag14 = state.Ai2 >= 0f && state.Ai3 == 2f;
        bool flag15 = state.Ai2 >= 0f && state.Ai3 == 1f;
        bool flag16 = state.Ai1 > WaterBoltMimicBoostStartTicks;
        bool flag17 = state.Ai1 < -30f;
        bool flag18 = !flag14 && !flag15 && !flag16 && flag17;

        float speed = 1f;
        float accel = 0.011f;

        if (!flag14)
        {
            if (flag16)
            {
                accel *= 8f;
                speed = 4f;
                if (state.Ai1 > WaterBoltMimicBoostResetTicks)
                    state.Ai1 = 0f;
            }
            else if (distance < 100f && state.Ai1 >= 0f)
            {
                state.Ai1 = -60f;
            }
            else if (distance < 250f)
            {
                state.Ai0 += 0.9f;
                if (state.Ai0 > 0f)
                    state.VelocityPx.Y -= 0.019f; // Terraria Y-down +0.019
                else
                    state.VelocityPx.Y += 0.019f;
                if (state.Ai0 < -100f || state.Ai0 > 100f)
                    state.VelocityPx.X += 0.019f;
                else
                    state.VelocityPx.X -= 0.019f;
                if (state.Ai0 > 200f)
                    state.Ai0 = -200f;
            }
        }

        if (flag18)
        {
            speed = 8f;
            accel = 0.25f;
        }
        else if (distance > 350f)
        {
            speed = 5f;
            accel = 0.3f;
        }
        else if (distance > 300f)
        {
            speed = 3f;
            accel = 0.2f;
        }
        else if (distance > 250f)
        {
            speed = 1.5f;
            accel = 0.1f;
        }

        Vector3 desired = distance > 0.0001f ? toTargetPx / distance * speed : Vector3.Zero;
        Vector3 savedDesired = desired;
        if (flag18)
            desired = -desired;
        // Vanilla dead/inactive target override happens after flag18 reversal:
        // desired = (direction*num145/2, +num145/2 up in Godot Y-up).
        if (!targetValid)
            desired = new Vector3(state.FacingSign * speed * 0.5f, speed * 0.5f, 0f);

        if (flag14)
        {
            float num156 = state.Ai2;
            if (num156 < 10f)
            {
                state.VelocityPx *= 0.5f;
            }
            else
            {
                accel = 14f;
                Vector3 v = state.VelocityPx.Length() < 0.1f ? toTargetPx : state.VelocityPx;
                state.VelocityPx = v.LengthSquared() > 0.0001f
                    ? v.Normalized() * 14f
                    : Vector3.Zero;
            }
        }
        else
        {
            state.VelocityPx = new Vector3(
                AccelerateComponent(state.VelocityPx.X, desired.X, accel),
                AccelerateComponent(state.VelocityPx.Y, desired.Y, accel),
                AccelerateComponent(state.VelocityPx.Z, desired.Z, accel));
        }

        if (!flag14)
        {
            if (savedDesired.X > 0f)
            {
                state.SpriteDirection = 1f; // vanilla flag13 (type 694) flips spriteDirection
                state.RotationRadians = Mathf.Atan2(0f - savedDesired.Y, savedDesired.X);
            }
            else if (savedDesired.X < 0f)
            {
                state.SpriteDirection = -1f;
                state.RotationRadians = Mathf.Atan2(0f - savedDesired.Y, savedDesired.X) +
                    Mathf.Pi;
            }
        }

        if (justHit)
        {
            state.Ai2 = 0f;
            state.Ai3 = 0f;
        }

        float attackDistance = toAttackTargetPx.Length();
        bool flag19 = attackDistance >= WaterBoltMimicAttackRangeClosePx &&
            attackDistance <= WaterBoltMimicAttackRangeChargeFarPx &&
            state.Ai2 >= 0f && (state.Ai3 == 0f || state.Ai3 == 2f);
        bool flag20 = attackDistance <= WaterBoltMimicAttackRangeMaxPx &&
            state.Ai2 >= 0f && (state.Ai3 == 0f || state.Ai3 == 1f);

        if (flag19 && (!flag20 || chooseChargeBranch))
        {
            state.Ai2++;
            if (state.Ai3 == 0f)
            {
                if (state.Ai2 > WaterBoltMimicAttackWindupTicks)
                {
                    state.Ai2 = 0f;
                    state.Ai3 = 2f;
                }
            }
            else if (state.Ai3 == 2f && state.Ai2 > WaterBoltMimicAttackChargeTicks)
            {
                state.Ai2 = WaterBoltMimicRetreatTimer;
                state.Ai3 = 0f;
            }
        }
        else if (flag20)
        {
            state.Ai2++;
            if (state.Ai3 == 0f)
            {
                if (state.Ai2 > WaterBoltMimicAttackWindupTicks)
                {
                    state.Ai2 = 0f;
                    state.Ai3 = 1f;
                }
            }
            else
            {
                if (state.Ai3 != 1f)
                    return state;
                if (state.Ai2 > WaterBoltMimicAttackWeaveTicks)
                {
                    state.Ai2 = 0f;
                    state.Ai3 = 0f;
                }
                if (state.Ai2 == WaterBoltMimicSpawnWaterSphereTick)
                {
                    state.PlayCastSound = true;
                    state.SpawnWaterSphere = true;
                }
            }
        }
        else
        {
            state.Ai2++;
            if (state.Ai2 > 0f)
                state.Ai2 = 0f;
            state.Ai3 = 0f;
        }
        return state;
    }

    private void TickWaterBoltMimic(float dt)
    {
        if (!_waterBoltMimicActive || IsDead || dt <= 0f) return;
        _waterBoltMimicTickAccumulator += dt * 60f;
        int steps = (int)_waterBoltMimicTickAccumulator;
        if (steps <= 0) return;
        _waterBoltMimicTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepWaterBoltMimicRuntimeTick();
            GlobalPosition += _waterBoltMimicState.VelocityPx * WaterBoltMimicPixel;
            DamageImmune = false;
            SyncWaterBoltMimicKnockback();
        }
        DamageImmune = false;
        SyncWaterBoltMimicKnockback();
    }

    private void StepWaterBoltMimicRuntimeTick()
    {
        Player? target = Player;
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        Vector3 toAttackPx = Vector3.Zero;
        if (targetValid && target != null)
        {
            Vector3 playerCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            toTargetPx = (playerCenter - GlobalPosition) / WaterBoltMimicPixel;
            Vector3 attackCenter = GlobalPosition + Vector3.Down * (10f * WaterBoltMimicPixel);
            toAttackPx = (playerCenter - attackCenter) / WaterBoltMimicPixel;
        }
        bool justHit = _waterBoltMimicJustHit;
        _waterBoltMimicJustHit = false;
        bool chooseCharge = GD.RandRange(0, 2) == 0;
        _waterBoltMimicState = StepWaterBoltMimicState(_waterBoltMimicState, toTargetPx,
            toAttackPx, targetValid, justHit, chooseCharge);
        if (_waterBoltMimicState.PlayCastSound)
        {
            WaterBoltMimicCastSoundCount++;
            SoundManager.PlayMagic(GlobalPosition);
        }
        if (_waterBoltMimicState.SpawnWaterSphere)
        {
            var spawner = target?.MainScene?.SpawnManager ?? Player?.MainScene?.SpawnManager;
            if (spawner != null)
            {
                Vector3 spawnPos = GlobalPosition + Vector3.Down * (10f * WaterBoltMimicPixel);
                spawner.SpawnMinion("WaterSphere", spawnPos);
                WaterBoltMimicWaterSpheresSpawned++;
            }
        }
        DamageImmune = false;
        SyncWaterBoltMimicKnockback();
    }

    public void ResetWaterBoltMimicStateForTest(bool dormant, float ai1, float ai2)
    {
        _waterBoltMimicState = new WaterBoltMimicState
        {
            Ai1 = ai1,
            Ai2 = ai2,
            Ai3 = dormant ? 3f : 0f,
            SpriteDirection = 1f,
        };
        _waterBoltMimicTickAccumulator = 0f;
        _waterBoltMimicJustHit = false;
        WaterBoltMimicWaterSpheresSpawned = 0;
        WaterBoltMimicCastSoundCount = 0;
        DamageImmune = false;
        SyncWaterBoltMimicKnockback();
    }

    public void TriggerWaterBoltMimicHitForTest() => _waterBoltMimicJustHit = true;

    public void AdvanceWaterBoltMimicForTest(int ticks)
    {
        if (!_waterBoltMimicActive) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepWaterBoltMimicRuntimeTick();
        }
    }
}
