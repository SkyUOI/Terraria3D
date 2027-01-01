using System;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_086 (NPC.cs 31426-31640) for NPC 472 Shadowflame Apparition and
/// NPC 521 Ancient Vision (Ancient Cultist Squidhead). noGravity/noTileCollide
/// flyers with 0 knockback resistance: same-type neighbors within 50 px push
/// apart at 0.4 px/tick each. The first 120 ticks (localAI[0]) play Item_8 and
/// add 2 px/tick horizontally toward the player. State 0 faces the player and
/// enters state 1; state 1 accelerates along its horizontal heading by type
/// accel (472 0.3 / max 7; 521 0.7 / max 14), smooths vertical velocity toward
/// the player clamped to +/-4 (472) or +/-6 (521) with divisor 4/3 (15 when
/// beyond the clamp), and turns to state 2 when the player lies opposite the
/// heading beyond 660/500 px. State 2 accelerates vertically by the stored
/// +/-1 sign (0.4/max 5/damp .95 for 472; 0.3/max 7/damp .9 for 521); once
/// horizontal speed < 1 it faces the player and enters state 3. State 3
/// accelerates along the heading and vertically toward the player (472
/// 0.4/0.2 max 5 damp .95; 521 0.6/0.3 max 7 damp .9); once vertical speed
/// magnitude < 1 it returns to state 0. 2D X maps to a 3D horizontal heading
/// vector in XZ and Y maps to Godot Y-up.
/// </summary>
public partial class Enemy
{
    public enum Ai086Kind
    {
        None,
        ShadowFlameApparition,
        AncientCultistSquidhead,
    }

    public struct Ai086State
    {
        public float Ai0;
        public float Ai1;
        public float LocalAi0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels per tick
        public Vector3 Heading;    // horizontal XZ unit vector
        public int Direction;      // vanilla direction +1/-1
        public bool PlayIntroSound;
        public float Alpha;
        public int Dust228Count;
        public int Dust27Count;
        public int Dust27Attempts;
    }

    public struct Ai086StepContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 PlayerCenterPx;
        public bool TargetAvailable;
        public Vector3 SeparationDeltaPx;
    }

    public const float Ai086Pixel = 0.03125f;
    public const float Ai086IntroTicks = 120f;
    public const float Ai086IntroBoostPx = 2f;
    public const float Ai086SeparationDistancePx = 50f;
    public const float Ai086SeparationPushPx = 0.4f;
    public const float Ai086VerticalTurnOffsetPx = 20f;
    public const float Ai086FarSmoothDivisor = 15f;
    public const float Ai086AlphaFadePerTick = 30f;
    public const int Ai086IntroDust228Count = 2;
    public const int Ai086PerTickDust228Count = 1;
    public const int Ai086FirstBurstDust27 = 20;
    public const int Ai086IntroDust27PerCycle = 20;
    public const int Ai086Dust27 = 27;

    public readonly record struct Ai086Spec(
        float AccelX,
        float MaxHorizSpeedPx,
        float VerticalSnapPx,
        float TurnDistancePx,
        float VerticalSmoothDivisor,
        float State2AccelY,
        float State2MaxSpeedPx,
        float State2Damp,
        float State3AccelX,
        float State3AccelY,
        float State3MaxSpeedPx,
        float State3Damp);

    private bool _ai086Active;
    private Ai086Kind _ai086Kind;
    private Ai086State _ai086State;
    private float _ai086TickAccumulator;

    public bool IsAi086 => _ai086Active;
    public Ai086Kind Ai086KindValue => _ai086Kind;
    public Ai086State Ai086Snapshot => _ai086State;
    public float Ai086Ai0 => _ai086State.Ai0;
    public float Ai086Ai1 => _ai086State.Ai1;
    public float Ai086LocalAi0 => _ai086State.LocalAi0;
    public Vector3 Ai086VelocityPx => _ai086State.VelocityPx;
    public Vector3 Ai086Heading => _ai086State.Heading;
    public int Ai086Direction => _ai086State.Direction;
    public int Ai086IntroSoundsPlayed { get; private set; }
    public float Ai086Alpha => _ai086State.Alpha;
    public int Ai086Dust228SpawnedTotal { get; private set; }
    public int Ai086DustBurstTicks { get; private set; }
    public int Ai086Dust27SpawnedTotal { get; private set; }
    public int Ai086Dust27BurstTicks { get; private set; }

    public static Ai086Spec GetAi086Spec(Ai086Kind kind) => kind switch
    {
        Ai086Kind.ShadowFlameApparition => new(
            AccelX: 0.3f, MaxHorizSpeedPx: 7f, VerticalSnapPx: 4f, TurnDistancePx: 660f,
            VerticalSmoothDivisor: 4f, State2AccelY: 0.4f, State2MaxSpeedPx: 5f,
            State2Damp: 0.95f, State3AccelX: 0.4f, State3AccelY: 0.2f,
            State3MaxSpeedPx: 5f, State3Damp: 0.95f),
        Ai086Kind.AncientCultistSquidhead => new(
            AccelX: 0.7f, MaxHorizSpeedPx: 14f, VerticalSnapPx: 6f, TurnDistancePx: 500f,
            VerticalSmoothDivisor: 3f, State2AccelY: 0.3f, State2MaxSpeedPx: 7f,
            State2Damp: 0.9f, State3AccelX: 0.6f, State3AccelY: 0.3f,
            State3MaxSpeedPx: 7f, State3Damp: 0.9f),
        _ => default,
    };

    private void ConfigureAi086()
    {
        _ai086Kind = TypeId switch
        {
            "ShadowFlameApparition" => Ai086Kind.ShadowFlameApparition,
            "AncientCultistSquidhead" => Ai086Kind.AncientCultistSquidhead,
            _ => Ai086Kind.None,
        };
        _ai086Active = _ai086Kind != Ai086Kind.None;
        if (!_ai086Active) return;
        _ai086State = new Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            Alpha = 255f,
        };
        _ai086TickAccumulator = 0f;
        Ai086IntroSoundsPlayed = 0;
        Ai086Dust228SpawnedTotal = 0;
        Ai086DustBurstTicks = 0;
        Ai086Dust27SpawnedTotal = 0;
        Ai086Dust27BurstTicks = 0;
        IsFlying = true;
        CollisionMask = 0; // noTileCollide
        if (Health != null)
            Health.KnockbackResistance = 1f; // vanilla knockBackResist = 0f
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void Ai086FaceTarget(ref Ai086State state, Vector3 toPlayer,
        bool targetAvailable)
    {
        if (!targetAvailable) return;
        Vector3 horizontal = new(toPlayer.X, 0f, toPlayer.Z);
        if (horizontal.LengthSquared() > 1e-8f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 1e-8f)
            state.Heading = new Vector3(state.Direction < 0 ? -1f : 1f, 0f, 0f);
        state.Direction = toPlayer.X < 0f ? -1 : 1;
    }

    /// <summary>One fixed 60 Hz AI_086 tick (pure).</summary>
    public static Ai086State StepAi086State(Ai086State state, Ai086Kind kind,
        Ai086StepContext ctx, Func<int, int, int>? nextInt = null)
    {
        state.PlayIntroSound = false;
        state.Dust228Count = 0;
        state.Dust27Count = 0;
        state.Dust27Attempts = 0;
        if (kind == Ai086Kind.None) return state;
        if (state.Alpha > 0f)
            state.Alpha = Mathf.Max(0f, state.Alpha - Ai086AlphaFadePerTick);
        Ai086Spec spec = GetAi086Spec(kind);
        Vector3 toPlayer = ctx.PlayerCenterPx - ctx.SelfCenterPx;

        if (state.Heading.LengthSquared() < 1e-8f)
            state.Heading = new Vector3(state.Direction < 0 ? -1f : 1f, 0f, 0f);
        if (state.Direction == 0)
            state.Direction = 1;

        state.VelocityPx += ctx.SeparationDeltaPx;

        if (state.LocalAi0 < Ai086IntroTicks)
        {
            if (state.LocalAi0 == 0f)
            {
                state.PlayIntroSound = true;
                Ai086FaceTarget(ref state, toPlayer, ctx.TargetAvailable);
                state.VelocityPx += state.Heading * Ai086IntroBoostPx;
                if (kind == Ai086Kind.ShadowFlameApparition)
                    state.Dust27Count += Ai086FirstBurstDust27;
            }
            state.LocalAi0 += 1f;
            if (kind == Ai086Kind.AncientCultistSquidhead)
                state.Dust228Count += Ai086IntroDust228Count;
            else if (kind == Ai086Kind.ShadowFlameApparition)
            {
                float num1275 = 1f - state.LocalAi0 / Ai086IntroTicks;
                float num1276 = num1275 * Ai086IntroDust27PerCycle;
                if (num1276 > 0f)
                {
                    int attempts = (int)MathF.Ceiling(num1276);
                    state.Dust27Attempts += attempts;
                    if (nextInt != null)
                    {
                        for (int i = 0; i < attempts; i++)
                        {
                            if (nextInt(0, 5) == 0)
                                state.Dust27Count++;
                        }
                    }
                }
            }
        }

        if (state.Ai0 == 0f)
        {
            Ai086FaceTarget(ref state, toPlayer, ctx.TargetAvailable);
            state.Ai0 = 1f;
            state.Ai1 = state.Direction;
        }
        else if (state.Ai0 == 1f)
        {
            if (ctx.TargetAvailable)
                state.Direction = toPlayer.X < 0f ? -1 : 1;
            state.VelocityPx += state.Heading * spec.AccelX;
            float horizontalSpeed = new Vector2(state.VelocityPx.X, state.VelocityPx.Z).Length();
            if (horizontalSpeed > spec.MaxHorizSpeedPx)
            {
                float scale = spec.MaxHorizSpeedPx / horizontalSpeed;
                state.VelocityPx.X *= scale;
                state.VelocityPx.Z *= scale;
            }

            float dy = toPlayer.Y;
            float smooth = Mathf.Abs(dy) > spec.VerticalSnapPx
                ? Ai086FarSmoothDivisor
                : spec.VerticalSmoothDivisor;
            dy = Mathf.Clamp(dy, -spec.VerticalSnapPx, spec.VerticalSnapPx);
            state.VelocityPx.Y =
                (state.VelocityPx.Y * (smooth - 1f) + dy) / smooth;

            Vector3 toHoriz = new(toPlayer.X, 0f, toPlayer.Z);
            float along = toHoriz.Dot(state.Heading);
            if (along < -spec.TurnDistancePx)
            {
                state.Ai0 = 2f;
                state.Ai1 = ctx.SelfCenterPx.Y - Ai086VerticalTurnOffsetPx <
                    ctx.PlayerCenterPx.Y ? -1f : 1f;
            }
        }
        else if (state.Ai0 == 2f)
        {
            // Terraria Y-down vertical acceleration sign maps to -sign in Y-up.
            state.VelocityPx.Y -= state.Ai1 * spec.State2AccelY;
            if (state.VelocityPx.Length() > spec.State2MaxSpeedPx)
                state.VelocityPx *= spec.State2Damp;
            float horizontalSpeed = new Vector2(state.VelocityPx.X, state.VelocityPx.Z).Length();
            if (horizontalSpeed < 1f)
            {
                Ai086FaceTarget(ref state, toPlayer, ctx.TargetAvailable);
                state.Ai0 = 3f;
                state.Ai1 = state.Direction;
            }
        }
        else if (state.Ai0 == 3f)
        {
            state.VelocityPx += state.Heading * spec.State3AccelX;
            if (ctx.SelfCenterPx.Y < ctx.PlayerCenterPx.Y)
                state.VelocityPx.Y += spec.State3AccelY;
            else
                state.VelocityPx.Y -= spec.State3AccelY;
            if (state.VelocityPx.Length() > spec.State3MaxSpeedPx)
                state.VelocityPx *= spec.State3Damp;
            if (Mathf.Abs(state.VelocityPx.Y) < 1f)
            {
                Ai086FaceTarget(ref state, toPlayer, ctx.TargetAvailable);
                state.Ai0 = 0f;
                state.Ai1 = state.Direction;
            }
        }
        if (kind == Ai086Kind.AncientCultistSquidhead)
            state.Dust228Count += Ai086PerTickDust228Count;
        return state;
    }

    private Vector3 ComputeAi086SeparationDelta()
    {
        Vector3 delta = Vector3.Zero;
        if (!IsInsideTree()) return delta;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node == this || node is not Enemy other || other.IsDead) continue;
            if (other.TypeId != TypeId) continue;
            Vector3 diffPx = (other.GlobalPosition - GlobalPosition) / Ai086Pixel;
            if (diffPx.Length() >= Ai086SeparationDistancePx) continue;
            Vector3 dir;
            if (diffPx.LengthSquared() < 1e-8f)
            {
                float sign = other.GetInstanceId() > GetInstanceId() ? 1f : -1f;
                dir = new Vector3(sign, 0f, 0f);
            }
            else
            {
                dir = diffPx.Normalized();
            }
            Vector3 push = dir * Ai086SeparationPushPx;
            delta -= push;
            if (other._ai086Active)
                other._ai086State.VelocityPx += push;
        }
        return delta;
    }

    private void TickAi086(float dt)
    {
        if (!_ai086Active || IsDead || dt <= 0f) return;
        _ai086TickAccumulator += dt * 60f;
        int steps = (int)_ai086TickAccumulator;
        if (steps <= 0) return;
        _ai086TickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepAi086RuntimeTick();
        }
    }

    private void StepAi086RuntimeTick()
    {
        Player? target = Player;
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 self = GlobalPosition;
        Vector3 playerCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : self;
        Vector3 separation = ComputeAi086SeparationDelta();
        var ctx = new Ai086StepContext
        {
            SelfCenterPx = self / Ai086Pixel,
            PlayerCenterPx = playerCenter / Ai086Pixel,
            TargetAvailable = targetAvailable,
            SeparationDeltaPx = separation,
        };
        _ai086State = StepAi086State(_ai086State, _ai086Kind, ctx,
            (min, max) => GD.RandRange(min, max - 1));
        if (_ai086State.PlayIntroSound)
        {
            SoundManager.PlayMagic(GlobalPosition);
            Ai086IntroSoundsPlayed++;
        }
        ApplyAi086VisualAlpha();
        if (_ai086State.Dust228Count > 0)
        {
            Ai086Dust228SpawnedTotal += _ai086State.Dust228Count;
            Ai086DustBurstTicks++;
            var main = Player?.MainScene;
            if (main != null && main.Network?.IsClient != true)
            {
                Terraria3D.entities.VanillaDustBurst.Spawn(main, GlobalPosition,
                    228, _ai086State.Dust228Count, 1.4f, 0.8f, 0.7f, 2f,
                    "ancient_vision_dust", true);
            }
        }
        if (_ai086State.Dust27Count > 0)
        {
            Ai086Dust27SpawnedTotal += _ai086State.Dust27Count;
            Ai086Dust27BurstTicks++;
            var main = Player?.MainScene;
            if (main != null && main.Network?.IsClient != true)
            {
                Terraria3D.entities.VanillaDustBurst.Spawn(main, GlobalPosition,
                    Ai086Dust27, _ai086State.Dust27Count, 1.8f, 0.8f, 0.7f, 1f,
                    "shadowflame_apparition_dust", true);
            }
        }
        GlobalPosition += _ai086State.VelocityPx * Ai086Pixel;
    }

    private void ApplyAi086VisualAlpha()
    {
        float opacity = Mathf.Clamp(1f - _ai086State.Alpha / 255f, 0f, 1f);
        _model3d?.SetOpacity(opacity);
        var quad = GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?
            .GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (quad != null)
            quad.Transparency = 1f - opacity;
    }

    public void ResetAi086StateForTest()
    {
        _ai086State = new Ai086State
        {
            Heading = new Vector3(1f, 0f, 0f),
            Direction = 1,
            Alpha = 255f,
        };
        _ai086TickAccumulator = 0f;
        Ai086IntroSoundsPlayed = 0;
        Ai086Dust228SpawnedTotal = 0;
        Ai086DustBurstTicks = 0;
        Ai086Dust27SpawnedTotal = 0;
        Ai086Dust27BurstTicks = 0;
    }

    public void SetAi086StateForTest(float ai0, float ai1, float localAi0,
        Vector3 velocityPx, Vector3 heading)
    {
        _ai086State = new Ai086State
        {
            Ai0 = ai0,
            Ai1 = ai1,
            LocalAi0 = localAi0,
            VelocityPx = velocityPx,
            Heading = heading.LengthSquared() > 1e-8f
                ? new Vector3(heading.X, 0f, heading.Z).Normalized()
                : new Vector3(1f, 0f, 0f),
            Direction = heading.X < 0f ? -1 : 1,
            Alpha = 255f,
        };
    }

    public void AdvanceAi086ForTest(int ticks)
    {
        if (!_ai086Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi086RuntimeTick();
        }
    }
}
