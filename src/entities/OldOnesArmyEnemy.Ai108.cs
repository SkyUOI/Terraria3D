using System;
using Godot;
using Terraria3D.audio;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_108_DivingFlyer (NPC.cs 55073-55413) for Old One's Army
/// Etherian Wyverns 558/559/560 and Kobold Flyers 574/575.
/// 2D screen pixels (+X right, +Y down) map to world +X / -Y at a fixed
/// spawn Z plane, matching Ai111/Ai005/Ai117 runtime conventions.
/// </summary>
public partial class OldOnesArmyEnemy
{
    public const float Ai108Pixel = 0.03125f;
    public const float Ai108WidthPx = 38f;
    public const float Ai108HeightPx = 38f;
    public const int Ai108SpawnFadeTicks = 60;
    public const int Ai108PortalSoundTick = 30;
    public const float Ai108AlphaStep = 5f;
    public const float Ai108SiblingPushPx = 0.05f;
    public const float Ai108HoverUpPx = 400f;
    public const float Ai108HoverRangePx = 500f;
    public const float Ai108DriftSmoothing = 90f;
    public const float Ai108DiveRangePx = 150f;
    public const float Ai108DiveMaxTicks = 30f;
    public const float Ai108StuckTicks = 120f;
    public const float Ai108DiveSpeedPx = 8f;
    public const float Ai108JitterScale = 0.04f;
    public const float Ai108ExplosionRadiusPx = 96f;
    public const float Ai108ExplosionDamageClassic = 80f;

    public struct Ai108Profile
    {
        public float NormalKnockbackMultiplier;
        public float MaxSpeedPx;
        public float WindupTicks;
        public float WindupDamp;
        public int JitterRange;
        public float DiveSmoothDivisor;
        public float DiveAccelPx;
        public float MinDiveSpeedPx;
        public float WindupGravityScreenPx;
        public bool ExplodesOnSolidOrNear;
        public bool IgnoreDiveRangeExit;
    }

    public static bool IsAi108Npc(int npcId) =>
        npcId is 558 or 559 or 560 or 574 or 575;

    public static Ai108Profile ResolveAi108Profile(int npcId)
    {
        if (npcId is 558 or 559 or 560)
        {
            return new Ai108Profile
            {
                NormalKnockbackMultiplier = npcId == 560 ? 0.2f
                    : npcId == 559 ? 0.5f : 0.7f,
                MaxSpeedPx = 3f,
                WindupTicks = 20f,
                WindupDamp = 0.95f,
                JitterRange = 0,
                DiveSmoothDivisor = 60f,
                DiveAccelPx = 0.05f,
                MinDiveSpeedPx = 6f,
                WindupGravityScreenPx = 0f,
                ExplodesOnSolidOrNear = false,
                IgnoreDiveRangeExit = false,
            };
        }
        return new Ai108Profile
        {
            NormalKnockbackMultiplier = npcId == 575 ? 0.4f : 0.6f,
            MaxSpeedPx = 4f,
            WindupTicks = 30f,
            WindupDamp = 0.95f,
            JitterRange = 3,
            DiveSmoothDivisor = 10f,
            DiveAccelPx = 0.05f,
            MinDiveSpeedPx = 0f,
            WindupGravityScreenPx = -0.1f,
            ExplodesOnSolidOrNear = true,
            IgnoreDiveRangeExit = true,
        };
    }

    public struct Ai108State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Rotation;
        public int SpriteDirection;
        public int Direction;
        public int Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float Alpha;
    }

    public struct Ai108Context
    {
        public bool TargetAlive;
        public float TargetCenterXPx;
        public float TargetCenterYPx;
        public bool CanHit;
        public bool SolidCollision;
        public float SiblingPushXPx;
        public float SiblingPushYPx;
        public int JitterX;
        public int JitterYScreen;
    }

    public struct Ai108Events
    {
        public bool PortalSoundAt30;
        public int FadeDustCount;
        public bool WindupSound;
        public bool DiveStarted;
        public bool ExplosionDust;
        public bool ExplosionFinished;

        public void Reset()
        {
            PortalSoundAt30 = false;
            FadeDustCount = 0;
            WindupSound = false;
            DiveStarted = false;
            ExplosionDust = false;
            ExplosionFinished = false;
        }
    }

    /// <summary>One fixed 60 Hz tick of vanilla AI_108_DivingFlyer.</summary>
    public static Ai108State StepAi108State(Ai108State state,
        in Ai108Context ctx, in Ai108Profile profile, ref Ai108Events events)
    {
        events.Reset();

        float rotation = state.VelocityXPx == 0f && state.VelocityYPx == 0f
            ? 0f
            : MathF.Atan2(state.VelocityYPx, state.VelocityXPx);

        if (state.LocalAi0 == 0f)
            state.Alpha = 255f;
        if (state.LocalAi0 == Ai108PortalSoundTick)
            events.PortalSoundAt30 = true;
        if (state.LocalAi0 < Ai108SpawnFadeTicks)
        {
            state.LocalAi0 += 1f;
            state.Alpha -= Ai108AlphaStep;
            if (state.Alpha < 0f) state.Alpha = 0f;
            events.FadeDustCount = (int)state.LocalAi0 / 10;
        }

        state.VelocityXPx += ctx.SiblingPushXPx;
        state.VelocityYPx += ctx.SiblingPushYPx;

        if (MathF.Sign(state.VelocityXPx) != 0f)
            state.SpriteDirection = -(int)MathF.Sign(state.VelocityXPx);

        state.Rotation = rotation;
        if (state.Rotation < -MathF.PI / 2f)
            state.Rotation += MathF.PI;
        if (state.Rotation > MathF.PI / 2f)
            state.Rotation -= MathF.PI;

        float effectiveAccel = profile.DiveAccelPx * profile.DiveSmoothDivisor;

        if (state.Ai0 == 0)
        {
            float vectorX = ctx.TargetCenterXPx - state.CenterXPx;
            float vectorY = ctx.TargetCenterYPx - state.CenterYPx;
            float vector2X = vectorX;
            float vector2Y = vectorY - Ai108HoverUpPx;
            float num20 = MathF.Sqrt(vectorX * vectorX + vectorY * vectorY);
            float len = num20;
            if (len > 0.0001f)
            {
                vectorX = vectorX / len * profile.MaxSpeedPx;
                vectorY = vectorY / len * profile.MaxSpeedPx;
            }
            float len2 = MathF.Sqrt(vector2X * vector2X + vector2Y * vector2Y);
            if (len2 > 0.0001f)
            {
                vector2X = vector2X / len2 * profile.MaxSpeedPx;
                vector2Y = vector2Y / len2 * profile.MaxSpeedPx;
            }

            bool flag6 = ctx.CanHit;
            if (state.Ai3 >= Ai108StuckTicks)
                flag6 = true;
            float angle = vectorX == 0f && vectorY == 0f
                ? 0f
                : MathF.Atan2(vectorY, vectorX);
            flag6 = flag6 &&
                angle > MathF.PI / 8f && angle < MathF.PI - MathF.PI / 8f;

            if (num20 > Ai108HoverRangePx || !flag6)
            {
                state.VelocityXPx = (state.VelocityXPx *
                    (Ai108DriftSmoothing - 1f) + vector2X) / Ai108DriftSmoothing;
                state.VelocityYPx = (state.VelocityYPx *
                    (Ai108DriftSmoothing - 1f) + vector2Y) / Ai108DriftSmoothing;
                if (ctx.TargetAlive && ctx.TargetCenterYPx < state.CenterYPx)
                {
                    state.VelocityYPx -= 0.2f;
                    if (state.VelocityYPx < -10f)
                        state.VelocityYPx = -10f;
                }
                if (!flag6)
                {
                    state.Ai3 += 1f;
                    if (state.Ai3 == Ai108StuckTicks)
                    {
                        // netUpdate flag only in vanilla.
                    }
                }
                else
                {
                    state.Ai3 = 0f;
                }
            }
            else
            {
                state.Ai0 = 1;
                state.Ai2 = vectorX;
                state.Ai3 = vectorY;
            }
        }
        else if (state.Ai0 == 1)
        {
            state.VelocityXPx *= profile.WindupDamp;
            state.VelocityYPx *= profile.WindupDamp;
            state.VelocityYPx += profile.WindupGravityScreenPx;
            state.Ai1 += 1f;
            if (state.Ai1 == profile.WindupTicks)
                events.WindupSound = true;
            if (state.Ai1 >= profile.WindupTicks)
            {
                state.Ai0 = 2;
                state.Ai1 = 0f;
                events.DiveStarted = true;
                float vx = state.Ai2 + ctx.JitterX * Ai108JitterScale;
                float vy = state.Ai3 + ctx.JitterYScreen * Ai108JitterScale;
                float diveLen = MathF.Sqrt(vx * vx + vy * vy);
                if (diveLen > 0.0001f)
                {
                    vx = vx / diveLen * Ai108DiveSpeedPx;
                    vy = vy / diveLen * Ai108DiveSpeedPx;
                }
                state.VelocityXPx = vx;
                state.VelocityYPx = vy;
            }
        }
        else if (state.Ai0 == 2)
        {
            state.Ai1 += 1f;
            float dx = ctx.TargetCenterXPx - state.CenterXPx;
            float dy = ctx.TargetCenterYPx - state.CenterYPx;
            float dist = MathF.Sqrt(dx * dx + dy * dy);
            bool flag7 = dist > Ai108DiveRangePx &&
                state.CenterYPx > ctx.TargetCenterYPx;
            if (profile.IgnoreDiveRangeExit)
                flag7 = false;
            float speed = MathF.Sqrt(
                state.VelocityXPx * state.VelocityXPx +
                state.VelocityYPx * state.VelocityYPx);
            if ((state.Ai1 >= Ai108DiveMaxTicks && flag7) ||
                speed < profile.MinDiveSpeedPx)
            {
                state.Ai0 = 0;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
                state.VelocityXPx *= 0.5f;
                state.VelocityYPx *= 0.5f;
                state.Ai1 = 45f;
                state.Ai0 = 4;
            }
            else
            {
                float vx = dx;
                float vy = dy;
                float len = MathF.Sqrt(vx * vx + vy * vy);
                if (len > 0.0001f)
                {
                    vx /= len;
                    vy /= len;
                }
                else
                {
                    vx = state.Direction;
                    vy = 0f;
                }
                float scale = speed + effectiveAccel;
                state.VelocityXPx = (state.VelocityXPx *
                    (profile.DiveSmoothDivisor - 1f) + vx * scale) /
                    profile.DiveSmoothDivisor;
                state.VelocityYPx = (state.VelocityYPx *
                    (profile.DiveSmoothDivisor - 1f) + vy * scale) /
                    profile.DiveSmoothDivisor;
            }

            if (profile.ExplodesOnSolidOrNear && ctx.SolidCollision)
            {
                state.Ai0 = 3;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
        }
        else if (state.Ai0 == 4)
        {
            state.Ai1 -= 3f;
            if (state.Ai1 <= 0f)
            {
                state.Ai0 = 0;
                state.Ai1 = 0f;
            }
            state.VelocityXPx *= 0.95f;
            state.VelocityYPx *= 0.95f;
        }

        if (profile.ExplodesOnSolidOrNear && state.Ai0 != 3 &&
            ctx.TargetAlive)
        {
            float dx = ctx.TargetCenterXPx - state.CenterXPx;
            float dy = ctx.TargetCenterYPx - state.CenterYPx;
            if (MathF.Sqrt(dx * dx + dy * dy) < 64f)
            {
                state.Ai0 = 3;
                state.Ai1 = 0f;
                state.Ai2 = 0f;
                state.Ai3 = 0f;
            }
        }

        if (state.Ai0 != 3)
        {
            state.CenterXPx += state.VelocityXPx;
            state.CenterYPx += state.VelocityYPx;
            return state;
        }

        state.VelocityXPx = 0f;
        state.VelocityYPx = 0f;
        state.Alpha = 255f;
        if (state.Ai1 == 0f && profile.ExplodesOnSolidOrNear)
            events.ExplosionDust = true;
        state.Ai1 += 1f;
        if (state.Ai1 >= 3f)
            events.ExplosionFinished = true;
        return state;
    }

    private bool _ai108Active;
    private Ai108State _ai108State;
    private Ai108Events _ai108Events;
    private float _ai108Accumulator;
    private float _ai108AnchorZ;

    public bool IsAi108DivingFlyer => _ai108Active;
    public Ai108State Ai108Snapshot => _ai108State;
    public int Ai108Ai0 => _ai108State.Ai0;
    public float Ai108Ai1 => _ai108State.Ai1;
    public float Ai108LocalAi0 => _ai108State.LocalAi0;
    public float Ai108Alpha => _ai108State.Alpha;
    public float Ai108CenterXPx => _ai108State.CenterXPx;
    public float Ai108CenterYPx => _ai108State.CenterYPx;
    public float Ai108VelocityXPx => _ai108State.VelocityXPx;
    public float Ai108VelocityYPx => _ai108State.VelocityYPx;
    public float Ai108Rotation => _ai108State.Rotation;
    public int Ai108TicksProcessed { get; private set; }

    private void InitializeAi108(Vector3 worldPos)
    {
        _ai108Active = IsAi108Npc(NpcId);
        if (!_ai108Active) return;
        _ai108State = new Ai108State
        {
            CenterXPx = worldPos.X / Ai108Pixel,
            CenterYPx = -worldPos.Y / Ai108Pixel,
            VelocityXPx = 0f,
            VelocityYPx = 0f,
            Rotation = 0f,
            SpriteDirection = 1,
            Direction = 1,
            Ai0 = 0,
            Ai1 = 0f,
            Ai2 = 0f,
            Ai3 = 0f,
            LocalAi0 = 0f,
            Alpha = 255f,
        };
        _ai108AnchorZ = worldPos.Z;
        _ai108Accumulator = 0f;
        Ai108TicksProcessed = 0;
    }

    private Vector3 Ai108PixelToWorld(float xPx, float yScreenPx) =>
        new(xPx * Ai108Pixel, -yScreenPx * Ai108Pixel, _ai108AnchorZ);

    private void TickAi108DivingFlyer(float dt)
    {
        if (!_ai108Active || IsDead || dt <= 0f) return;
        _ai108Accumulator += dt * 60f;
        int steps = (int)_ai108Accumulator;
        if (steps <= 0) return;
        _ai108Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi108RuntimeTick();
            if (IsDead || IsQueuedForDeletion()) return;
        }
    }

    private void StepAi108RuntimeTick()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        var profile = ResolveAi108Profile(NpcId);
        Vector3 targetWorldCenter = _target != null && GodotObject.IsInstanceValid(_target)
            ? _target.GlobalPosition + Vector3.Up * 0.85f
            : GlobalPosition;
        bool targetAlive = _target != null && GodotObject.IsInstanceValid(_target) &&
            !(_target is Player p && p.IsDead) &&
            !(_target is Entity e && e.IsDead);
        float tx = targetWorldCenter.X / Ai108Pixel;
        float ty = -targetWorldCenter.Y / Ai108Pixel;
        Vector3 selfWorld = Ai108PixelToWorld(
            _ai108State.CenterXPx, _ai108State.CenterYPx);
        bool canHit = true;
        bool solid = false;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                canHit = Ai111TerrainCanHit(tool, selfWorld, targetWorldCenter);
                solid = Ai108BoxSolidAt(tool, terrain, selfWorld);
            }
        }
        if (targetAlive)
            _ai108State.Direction = tx >= _ai108State.CenterXPx ? 1 : -1;
        float siblingPushX = 0f;
        float siblingPushY = 0f;
        var tree = GetTree();
        if (tree != null)
        {
            foreach (Node node in tree.GetNodesInGroup("dd2_enemy"))
            {
                if (node is not OldOnesArmyEnemy other || ReferenceEquals(other, this) ||
                    !GodotObject.IsInstanceValid(other) || other.IsDead ||
                    other.IsQueuedForDeletion() || other.NpcId != NpcId ||
                    !other._ai108Active)
                    continue;
                float dx = _ai108State.CenterXPx - other._ai108State.CenterXPx;
                float dy = _ai108State.CenterYPx - other._ai108State.CenterYPx;
                if (MathF.Abs(dx) + MathF.Abs(dy) < Ai108WidthPx)
                {
                    siblingPushX += dx < 0f
                        ? -Ai108SiblingPushPx : Ai108SiblingPushPx;
                    siblingPushY += dy < 0f
                        ? -Ai108SiblingPushPx : Ai108SiblingPushPx;
                }
            }
        }
        var ctx = new Ai108Context
        {
            TargetAlive = targetAlive,
            TargetCenterXPx = tx,
            TargetCenterYPx = ty,
            CanHit = canHit,
            SolidCollision = solid,
            SiblingPushXPx = siblingPushX,
            SiblingPushYPx = siblingPushY,
            JitterX = profile.JitterRange == 0 ? 0
                : GD.RandRange(-profile.JitterRange, profile.JitterRange),
            JitterYScreen = profile.JitterRange == 0 ? 0
                : GD.RandRange(-profile.JitterRange, profile.JitterRange),
        };
        _ai108State = StepAi108State(_ai108State, ctx, profile,
            ref _ai108Events);
        Ai108TicksProcessed++;

        if (_ai108Events.PortalSoundAt30)
            PlayProfileSound("spawn");
        if (_ai108Events.FadeDustCount > 0 && GD.RandRange(0, 4) == 0)
            SpawnEnemyDust(1, 0.7f);
        if (_ai108Events.WindupSound)
        {
            PlayProfileSound("dive");
            AttackSoundCount++;
            if (NpcId is 558 or 559 or 560 && GD.RandRange(0, 4) == 0)
            {
                PlayProfileSound("attack");
                AttackSoundCount++;
            }
            if (NpcId is 574 or 575)
                PlayProfileSound("ignite");
        }
        if (_ai108Events.DiveStarted)
        {
            DiveCount++;
            AttacksPerformed++;
            LastAttackName = NpcId is 574 or 575
                ? "KoboldDivebomb" : "WyvernDive";
        }
        if (_ai108Events.ExplosionDust)
            SpawnEnemyDust(8, 1.8f);
        if (_ai108Events.ExplosionFinished)
        {
            ApplyAi108Explosion();
            return;
        }

        _diveState = _ai108State.Ai0 switch
        {
            1 => 1,
            2 => 2,
            3 => 3,
            _ => 0,
        };
        GlobalPosition = Ai108PixelToWorld(
            _ai108State.CenterXPx, _ai108State.CenterYPx);
        Velocity = new Vector3(
            _ai108State.VelocityXPx * Ai108Pixel * 60f,
            -_ai108State.VelocityYPx * Ai108Pixel * 60f, 0f);
        _model3d?.SetOpacity(Mathf.Clamp(1f - _ai108State.Alpha / 255f, 0f, 1f));
    }

    private static bool Ai108BoxSolidAt(VoxelTool tool, VoxelTerrain terrain,
        Vector3 worldCenter)
    {
        Vector3 local = terrain.ToLocal(worldCenter);
        float halfW = Ai108WidthPx * 0.5f * Ai108Pixel;
        float halfH = Ai108HeightPx * 0.5f * Ai108Pixel;
        int minX = Mathf.FloorToInt(local.X - halfW + 0.0001f);
        int maxX = Mathf.FloorToInt(local.X + halfW - 0.0001f);
        int minY = Mathf.FloorToInt(local.Y - halfH + 0.0001f);
        int maxY = Mathf.FloorToInt(local.Y + halfH - 0.0001f);
        int minZ = Mathf.FloorToInt(local.Z - 0.2f);
        int maxZ = Mathf.FloorToInt(local.Z + 0.2f);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                        return true;
        return false;
    }

    private void ApplyAi108Explosion()
    {
        if (_exploded) return;
        _exploded = true;
        ExplosionCount++;
        LastAttackName = "KoboldExplosion";
        PlayProfileSound("explode");
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main != null && main.Network?.IsClient != true)
        {
            float damageMult = main.WorldDifficulty switch
            {
                "Journey" => 0.5f,
                "Expert" => 2f,
                "Master" or "Legendary" => 3f,
                _ => 1f,
            };
            int damage = Math.Max(1, Mathf.RoundToInt(
                Ai108ExplosionDamageClassic * damageMult));
            float radiusWorld = Ai108ExplosionRadiusPx * Ai108Pixel;
            if (Player != null && GodotObject.IsInstanceValid(Player) &&
                !Player.IsDead &&
                Player.GlobalPosition.DistanceTo(GlobalPosition) < radiusWorld)
            {
                Vector3 dir = Player.GlobalPosition - GlobalPosition;
                if (dir.LengthSquared() < 0.0001f) dir = Vector3.Up;
                Player.TakeDamage(Player.BannerDamage(TypeId, damage, incoming: true),
                    dir.Normalized(), 4f, DamageType.Contact,
                    VanillaDeathMessages.ForEntity(this));
            }
            if (_target is IDamageable damageable && _target is Node3D targetNode &&
                !targetNode.IsQueuedForDeletion() &&
                targetNode.GlobalPosition.DistanceTo(GlobalPosition) < radiusWorld)
            {
                damageable.TakeDamage(damage, Vector3.Zero, 0f, DamageType.Contact);
            }
        }
        if (Health != null && !Health.IsDead)
            Health.Kill();
        else
            QueueFree();
    }

    public void SetAi108StateForTest(float cx, float cy, float vx, float vy,
        int ai0, float ai1)
    {
        if (!_ai108Active) return;
        _ai108State.CenterXPx = cx;
        _ai108State.CenterYPx = cy;
        _ai108State.VelocityXPx = vx;
        _ai108State.VelocityYPx = vy;
        _ai108State.Ai0 = ai0;
        _ai108State.Ai1 = ai1;
        _ai108Accumulator = 0f;
    }

    public void AdvanceAi108ForTest(int ticks)
    {
        if (!_ai108Active) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi108RuntimeTick();
            if (IsDead || IsQueuedForDeletion()) return;
        }
    }
}
