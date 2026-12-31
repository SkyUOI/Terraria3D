using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

/// <summary>
/// Vanilla Projectile 584 (Nurse heal, aiStyle 110) for AI_007 Nurse state 13.
/// SetDefaults: friendly 10x10, penetrate 3, scale .8, timeLeft 3600.
/// Pure AI_110: localAI[1] initializes to velocity.Length(); invalid target
/// kills; within speed distance or hitbox overlap heals target up to 20 HP and
/// kills; otherwise target vector normalized*speed, Y=max(vecY,velY), Y+=1,
/// velocity=lerp(velocity,vec,0.04), rotation+=vx*0.05. Tile bounce type 584:
/// X collision vx=lastVx*-0.75; Y collision (lastVy>2 or vy==0)
/// vy=lastVy*-0.75; speed rescaled to last length and penetrate--.
/// 2D X maps world X and screen Y down to -world Y; fixed Z plane.
/// </summary>
public partial class TownHealProjectile : Node3D
{
    public const int VanillaProjectileId = 584;
    public const float PixelWorldSize = 1f / 32f;
    public const float WidthPx = 10f;
    public const float HeightPx = 10f;
    public const int InitialPenetrate = 3;
    public const float InitialSpeedPx = 8f;
    public const float BounceFactor = -0.75f;
    public const float MinBounceVyThresholdPx = 2f;
    public const float SteerLerp = 0.04f;
    public const float RotationFromVx = 0.05f;
    public const int MaxHeal = 20;
    public const int LifetimeTicks = 3600;
    public const string SpriteName = "Projectile_584";
    public const int SpriteFrames = 3;

    public struct State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float SpeedPx;
        public float PreMoveVelocityXPx;
        public float PreMoveVelocityYPx;
        public float Rotation;
        public int Penetrate;
        public int Ticks;
        public bool Finished;
        public bool Healed;
        public int HealAmount;
        public bool BouncedThisTick;
    }

    public struct StepTarget
    {
        public bool Valid;
        public float CenterXPx;
        public float CenterYPx;
        public bool Overlaps;
        public int MissingHealth;
    }

    public State ProjectileState { get; private set; }
    public Npc? Target { get; set; }
    public bool Finished => ProjectileState.Finished;
    public bool Healed => ProjectileState.Healed;
    public int HealAmount => ProjectileState.HealAmount;
    public int Bounces { get; private set; }

    private float _accumulator;

    public static State InitialState(float centerXPx, float centerYPx,
        float velocityXPx, float velocityYPx) => new()
        {
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            VelocityXPx = velocityXPx,
            VelocityYPx = velocityYPx,
            Penetrate = InitialPenetrate,
        };

    public static State InitialStateFromStep(float centerXPx,
        float centerYPx, float velocityXPx, float velocityYPx)
    {
        var state = InitialState(centerXPx, centerYPx, velocityXPx, velocityYPx);
        state.SpeedPx = 0f;
        return state;
    }

    /// <summary>AI phase + center movement for one fixed 60 Hz tick.</summary>
    public static State StepAiAndMove(State state, in StepTarget target)
    {
        state.BouncedThisTick = false;
        if (state.Finished) return state;
        state.Ticks++;
        if (state.Ticks > LifetimeTicks)
        {
            state.Finished = true;
            return state;
        }
        if (state.SpeedPx <= 0f)
            state.SpeedPx = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
                state.VelocityYPx * state.VelocityYPx);
        if (!target.Valid)
        {
            state.Finished = true;
            return state;
        }
        float dx = target.CenterXPx - state.CenterXPx;
        float dy = target.CenterYPx - state.CenterYPx;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < state.SpeedPx || target.Overlaps)
        {
            state.Finished = true;
            int missing = Math.Max(0, target.MissingHealth);
            state.HealAmount = Math.Min(MaxHeal, missing);
            state.Healed = state.HealAmount > 0;
            return state;
        }
        if (dist > 0.00001f)
        {
            float nx = dx / dist * state.SpeedPx;
            float ny = dy / dist * state.SpeedPx;
            if (ny < state.VelocityYPx) ny = state.VelocityYPx;
            ny += 1f;
            state.VelocityXPx += (nx - state.VelocityXPx) * SteerLerp;
            state.VelocityYPx += (ny - state.VelocityYPx) * SteerLerp;
            state.Rotation += state.VelocityXPx * RotationFromVx;
        }
        state.PreMoveVelocityXPx = state.VelocityXPx;
        state.PreMoveVelocityYPx = state.VelocityYPx;
        state.CenterXPx += state.VelocityXPx;
        state.CenterYPx += state.VelocityYPx;
        return state;
    }

    /// <summary>Type 584 tile bounce after collision flags are known.</summary>
    public static State ApplyTileBounce(State state, bool collideX,
        bool collideY)
    {
        if (state.Finished) return state;
        bool bounced = false;
        if (collideX)
        {
            state.VelocityXPx = state.PreMoveVelocityXPx * BounceFactor;
            bounced = true;
        }
        if (collideY)
        {
            // Collision zeroes velocity.Y in vanilla; the type 584 bounce then
            // restores lastVy*-0.75 (lastVy>2 or velocity.Y==0 branch).
            state.VelocityYPx = state.PreMoveVelocityYPx * BounceFactor;
            bounced = true;
        }
        if (!bounced) return state;
        state.BouncedThisTick = true;
        float lastLen = MathF.Sqrt(
            state.PreMoveVelocityXPx * state.PreMoveVelocityXPx +
            state.PreMoveVelocityYPx * state.PreMoveVelocityYPx);
        float newLen = MathF.Sqrt(state.VelocityXPx * state.VelocityXPx +
            state.VelocityYPx * state.VelocityYPx);
        if (newLen > 0.00001f && lastLen > 0f)
        {
            float scale = lastLen / newLen;
            state.VelocityXPx /= scale;
            state.VelocityYPx /= scale;
        }
        state.Penetrate--;
        if (state.Penetrate < 0) state.Penetrate = 0;
        return state;
    }

    public static TownHealProjectile? Spawn(Main? main, Npc? target,
        Vector3 originWorld, float velocityXPx, float velocityYPx)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) ||
            !main.IsInsideTree())
            return null;
        var projectile = new TownHealProjectile
        {
            Name = "TownHealProjectile584",
            Target = target,
            ProjectileState = InitialState(originWorld.X / PixelWorldSize,
                -originWorld.Y / PixelWorldSize, velocityXPx, velocityYPx),
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = originWorld;
        return projectile;
    }

    public override void _Ready()
    {
        AddToGroup("town_heal_projectile");
        var frames = Hd2dSprite.GetOrBuildSheet(SpriteName, SpriteFrames);
        if (frames.Length > 0)
        {
            AddChild(new Hd2dSprite
            {
                Name = "HealSprite",
                SpriteName = SpriteName,
                TotalFrames = SpriteFrames,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = SpriteFrames,
                AnimationFps = 12f,
                PixelWorldSize = PixelWorldSize,
                BottomOffsetY = -frames[0].Height * PixelWorldSize * 0.5f,
                AlwaysAnimate = true,
            });
        }
        AddChild(new OmniLight3D
        {
            Name = "HealLight",
            LightColor = new Color(1f, 0.45f, 0.7f),
            LightEnergy = 0.8f,
            OmniRange = 2.5f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished || IsQueuedForDeletion()) return;
        float dt = (float)delta;
        if (dt <= 0f) return;
        _accumulator += dt * 60f;
        int steps = Mathf.Min(10, (int)_accumulator);
        if (steps <= 0) return;
        _accumulator -= steps;
        for (int i = 0; i < steps && !Finished; i++)
            StepOneTick();
    }

    private void StepOneTick()
    {
        if (Finished) return;
        var main = Target?.Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        bool targetValid = Target != null &&
            GodotObject.IsInstanceValid(Target) && !Target.IsDead &&
            Target.Health != null && Target.Health.MaxHealth > 0 &&
            Target.IsInsideTree();
        var targetInfo = new StepTarget { Valid = targetValid };
        if (targetValid && Target != null && Target.Health != null)
        {
            float tx = Target.GlobalPosition.X / PixelWorldSize;
            float ty = -Target.GlobalPosition.Y / PixelWorldSize;
            targetInfo.CenterXPx = tx;
            targetInfo.CenterYPx = ty;
            targetInfo.MissingHealth = Math.Max(0,
                Target.Health.MaxHealth - Target.Health.CurrentHealth);
            float dx = MathF.Abs(tx - ProjectileState.CenterXPx);
            float dy = MathF.Abs(ty - ProjectileState.CenterYPx);
            targetInfo.Overlaps = dx <= (WidthPx + 18f) * 0.5f &&
                dy <= (HeightPx + 40f) * 0.5f;
        }
        var before = ProjectileState;
        var next = StepAiAndMove(ProjectileState, targetInfo);
        Vector3 oldWorld = new(ProjectileState.CenterXPx * PixelWorldSize,
            -ProjectileState.CenterYPx * PixelWorldSize, GlobalPosition.Z);
        Vector3 newWorld = new(next.CenterXPx * PixelWorldSize,
            -next.CenterYPx * PixelWorldSize, GlobalPosition.Z);
        float w = WidthPx * PixelWorldSize;
        // Resolve tile collision per axis like Terraria's TileCollision: a
        // blocked axis stays at the pre-move coordinate while the free axis
        // still advances.
        bool collideX = SolidBox(main, new Vector3(newWorld.X,
            oldWorld.Y, GlobalPosition.Z), w);
        bool collideY = SolidBox(main, new Vector3(oldWorld.X,
            newWorld.Y, GlobalPosition.Z), w);
        if (collideX || collideY)
        {
            float resolvedXPx = collideX ? before.CenterXPx : next.CenterXPx;
            float resolvedYPx = collideY ? before.CenterYPx : next.CenterYPx;
            next.CenterXPx = resolvedXPx;
            next.CenterYPx = resolvedYPx;
            next = ApplyTileBounce(next, collideX, collideY);
            if (next.BouncedThisTick) Bounces++;
            GlobalPosition = new(resolvedXPx * PixelWorldSize,
                -resolvedYPx * PixelWorldSize, GlobalPosition.Z);
        }
        else
        {
            GlobalPosition = newWorld;
        }
        ProjectileState = next;
        if (next.Finished)
        {
            if (next.Healed && targetValid && Target != null &&
                Target.Health != null)
                Target.Health.Heal(next.HealAmount);
            QueueFree();
        }
    }

    private static bool SolidBox(Main? main, Vector3 centerWorld,
        float sizeWorld)
    {
        if (main?.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(centerWorld);
        float half = sizeWorld / Constants.BlockSize * 0.5f;
        int x0 = Mathf.FloorToInt(local.X - half + 0.001f);
        int x1 = Mathf.FloorToInt(local.X + half - 0.001f);
        int y0 = Mathf.FloorToInt(local.Y - half + 0.001f);
        int y1 = Mathf.FloorToInt(local.Y + half - 0.001f);
        int z0 = Mathf.FloorToInt(local.Z - half + 0.001f);
        int z1 = Mathf.FloorToInt(local.Z + half - 0.001f);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(
                        new Vector3I(x, y, z)))) return true;
        return false;
    }

    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished && !IsDead(); i++)
            StepOneTick();
    }

    private bool IsDead() => IsQueuedForDeletion();
}
