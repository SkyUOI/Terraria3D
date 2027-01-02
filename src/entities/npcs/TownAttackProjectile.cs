using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

/// <summary>
/// AI_007 town NPC ranged attack projectile (vanilla Projectile IDs spawned
/// by NPC.cs 45924-46522). Pure State/StepAi mirror the relevant SetDefaults
/// metadata and AI styles 1/2/8/14/16/68/109/111/112/149/183/186; the node
/// supplies 3D voxel collision, enemy hit AABB checks, bomb AOE and sprites.
/// 2D screen X maps to world +X, screen Y down maps to world -Y.
/// </summary>
public partial class TownAttackProjectile : Node3D
{
    public const float Pixel = 1f / 32f;
    public const int BombExplosionSizePx = 128;

    public struct State
    {
        public int Id;
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public float VelocityYPx;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float LocalAi0;
        public float LocalAi1;
        public int TimeLeft;
        public int Penetrate;
        public int WidthPx;
        public int HeightPx;
        public float Rotation;
        public int Direction;
        public float Scale;
        public bool TileCollide;
        public bool Resting;
        public bool Finished;
    }

    public struct AIContext
    {
        public bool OwnerValid;
        public float OwnerCenterXPx;
        public float OwnerCenterYPx;
        public int OwnerNpcId;
        public float OwnerAi0;
    }

    public int VanillaProjectileId { get; private set; }
    public Npc? OwnerNpc { get; private set; }
    public State ProjectileState;
    public int Damage { get; private set; }
    public float Knockback { get; private set; }
    public bool Finished => ProjectileState.Finished;
    public int EnemyHits { get; private set; }
    public bool Exploded { get; private set; }

    private float _accumulator;
    private float _zLock;
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    private static bool IsBombId(int id) =>
        id is 30 or 588 or 133 or 134 or 135;

    public static bool IsBombProjectile(int id) => IsBombId(id);

    public static int ExtraUpdatesFor(int id) => id switch
    {
        14 => 1,
        357 => 2,
        242 => 7,
        _ => 0,
    };

    public static State CreateState(int id, float centerXPx, float centerYPx,
        float velocityXPx, float velocityYPx, int timeLeftOverride = 0,
        float extraAi1 = 0f)
    {
        int width = 10, height = 10, penetrate = 1, timeLeft = 3600;
        bool tileCollide = true;
        switch (id)
        {
            case 30: width = 14; height = 14; penetrate = -1; tileCollide = true; break;
            case 880:
            case 929:
                width = 32; height = 32; penetrate = -1; timeLeft = 18;
                tileCollide = false; break;
            case 669:
                width = 14; height = 14; penetrate = -1; tileCollide = true; break;
            case 721:
                width = 7; height = 7; penetrate = -1; tileCollide = false; break;
            case 588: width = 14; height = 14; penetrate = -1; tileCollide = true; break;
            case 48: width = 12; height = 12; penetrate = 2; tileCollide = true; break;
            case 520: width = 22; height = 22; penetrate = 3; tileCollide = true; break;
            case 21: width = 16; height = 16; penetrate = 1; tileCollide = true; break;
            case 24: width = 14; height = 14; penetrate = 7; timeLeft = 4800; tileCollide = true; break;
            case 582: width = 20; height = 20; penetrate = -1; tileCollide = false; break;
            case 583: width = 10; height = 10; penetrate = 1; tileCollide = true; break;
            case 589: width = 10; height = 10; penetrate = 1; tileCollide = true; break;
            case 14: width = 4; height = 4; penetrate = 1; timeLeft = 600; tileCollide = true; break;
            case 587: width = 10; height = 10; penetrate = 1; tileCollide = true; break;
            case 357: width = 4; height = 4; penetrate = 6; timeLeft = 600; tileCollide = true; break;
            case 1: width = 10; height = 10; penetrate = 1; timeLeft = 1200; tileCollide = true; break;
            case 2: width = 10; height = 10; penetrate = 1; timeLeft = 1200; tileCollide = true; break;
            case 267: width = 14; height = 14; penetrate = 1; tileCollide = true; break;
            case 242: width = 4; height = 4; penetrate = 3; timeLeft = 600; tileCollide = true; break;
            case 162: width = 16; height = 16; penetrate = 4; tileCollide = true; break;
            case 134: width = 14; height = 14; penetrate = -1; tileCollide = true; break;
            case 133: width = 14; height = 14; penetrate = -1; timeLeft = 180; tileCollide = true; break;
            case 135: width = 14; height = 14; penetrate = -1; tileCollide = true; break;
            case 585: width = 26; height = 26; penetrate = 3; tileCollide = true; break;
            case 15: width = 16; height = 16; penetrate = 1; tileCollide = true; break;
            case 590: width = 14; height = 14; penetrate = 1; timeLeft = 900; tileCollide = false; break;
            case 950: width = 104; height = 104; penetrate = -1; timeLeft = 180; tileCollide = false; break;
            case 586: width = 26; height = 26; penetrate = -1; tileCollide = true; break;
        }
        if (timeLeftOverride > 0) timeLeft = timeLeftOverride;
        int dir = velocityXPx < 0f ? -1 : 1;
        return new State
        {
            Id = id,
            CenterXPx = centerXPx,
            CenterYPx = centerYPx,
            VelocityXPx = velocityXPx,
            VelocityYPx = velocityYPx,
            Ai1 = id == 589 ? extraAi1 : 0f,
            TimeLeft = timeLeft,
            Penetrate = penetrate,
            WidthPx = width,
            HeightPx = height,
            Direction = dir,
            Scale = id == 950 ? 0.4f : 1f,
            TileCollide = tileCollide,
        };
    }

    /// <summary>One vanilla AI update for the supported town projectiles.</summary>
    public static void StepAi(ref State s, in AIContext ctx)
    {
        if (s.Finished) return;
        int id = s.Id;
        int aiStyle = id switch
        {
            880 or 929 => 183,
            669 => 68,
            721 => 149,
            30 or 588 or 133 or 134 or 135 => 16,
            582 => 109,
            585 or 586 => 111,
            15 => 8,
            24 => 14,
            590 => 112,
            950 => 186,
            48 or 520 or 21 or 583 or 589 or 162 => 2,
            _ => 1,
        };
        switch (aiStyle)
        {
            case 1:
                {
                    bool flag3 = id is not (14 or 242 or 585);
                    if (flag3) s.Ai0 += 1f;
                    if (id == 267)
                    {
                        s.LocalAi0 += 1f;
                        if (s.Ai0 >= 20f)
                        {
                            s.Ai0 = 20f;
                            s.VelocityYPx += 0.075f;
                        }
                    }
                    else if (flag3 && s.Ai0 >= 15f)
                    {
                        s.Ai0 = 15f;
                        s.VelocityYPx += 0.1f;
                    }
                    s.Rotation = id == 585
                        ? (s.Direction < 0
                            ? MathF.Atan2(-s.VelocityYPx, -s.VelocityXPx)
                            : MathF.Atan2(s.VelocityYPx, s.VelocityXPx))
                        : MathF.Atan2(s.VelocityYPx, s.VelocityXPx) + 1.5707964f;
                    if (s.VelocityYPx > 16f) s.VelocityYPx = 16f;
                    break;
                }
            case 2:
                {
                    s.Rotation += (MathF.Abs(s.VelocityXPx) +
                        MathF.Abs(s.VelocityYPx)) * 0.03f * s.Direction;
                    if (id == 162)
                    {
                        if (s.Ai1 == 0f) s.Ai1 = 1f;
                        s.Ai0 += 1f;
                        if (s.Ai0 >= 18f)
                        {
                            s.VelocityYPx += 0.28f;
                            s.VelocityXPx *= 0.99f;
                        }
                    }
                    else
                    {
                        s.Ai0 += 1f;
                        if (s.Ai0 >= 20f)
                        {
                            s.VelocityYPx += 0.4f;
                            s.VelocityXPx *= 0.97f;
                        }
                        else if (id is 48 or 520)
                        {
                            s.Rotation = MathF.Atan2(s.VelocityYPx,
                                s.VelocityXPx) + 1.5707964f;
                        }
                    }
                    if (s.VelocityYPx > 32f) s.VelocityYPx = 32f;
                    break;
                }
            case 8:
                {
                    s.Rotation += 0.3f * s.Direction;
                    s.Ai1 += 1f;
                    if (s.Ai1 >= 20f) s.VelocityYPx += 0.2f;
                    if (s.VelocityYPx > 16f) s.VelocityYPx = 16f;
                    break;
                }
            case 14:
                {
                    s.Ai0 += 1f;
                    if (s.Ai0 > 5f)
                    {
                        s.Ai0 = 5f;
                        if (s.VelocityYPx == 0f && s.VelocityXPx != 0f)
                        {
                            s.VelocityXPx *= 0.97f;
                            if (MathF.Abs(s.VelocityXPx) <= 0.01f)
                                s.VelocityXPx = 0f;
                        }
                        s.VelocityYPx += 0.2f;
                    }
                    s.Rotation += s.VelocityXPx * 0.1f;
                    break;
                }
            case 16:
                {
                    switch (id)
                    {
                        case 30:
                        case 588:
                            s.Ai0 += 1f;
                            if (s.Ai0 > 10f)
                            {
                                s.Ai0 = 10f;
                                if (s.VelocityYPx == 0f &&
                                    s.VelocityXPx != 0f)
                                {
                                    s.VelocityXPx *= 0.97f;
                                    if (s.VelocityXPx > -0.01f &&
                                        s.VelocityXPx < 0.01f)
                                        s.VelocityXPx = 0f;
                                }
                                s.VelocityYPx += 0.2f;
                            }
                            s.Rotation += s.VelocityXPx * 0.1f;
                            break;
                        case 133:
                            s.Ai0 += 1f;
                            if (s.Ai0 > 15f)
                            {
                                if (s.VelocityYPx == 0f)
                                    s.VelocityXPx *= 0.95f;
                                s.VelocityYPx += 0.2f;
                            }
                            break;
                        case 134:
                            if (MathF.Abs(s.VelocityXPx) < 15f &&
                                MathF.Abs(s.VelocityYPx) < 15f)
                            {
                                s.VelocityXPx *= 1.1f;
                                s.VelocityYPx *= 1.1f;
                            }
                            s.Ai0 += 1f;
                            if (s.VelocityXPx != 0f || s.VelocityYPx != 0f)
                                s.Rotation = MathF.Atan2(s.VelocityYPx,
                                    s.VelocityXPx) + 1.5707964f;
                            break;
                        case 135:
                            s.Ai0 += 1f;
                            s.VelocityYPx += 0.2f;
                            s.VelocityXPx *= 0.97f;
                            s.VelocityYPx *= 0.97f;
                            if (s.VelocityXPx > -0.1f &&
                                s.VelocityXPx < 0.1f) s.VelocityXPx = 0f;
                            if (s.VelocityYPx > -0.1f &&
                                s.VelocityYPx < 0.1f) s.VelocityYPx = 0f;
                            break;
                    }
                    break;
                }
            case 68:
                {
                    s.Rotation += 0.25f * s.Direction;
                    s.Ai0 += 1f;
                    if (s.Ai0 >= 15f)
                    {
                        s.VelocityYPx += 0.2f;
                        if (s.VelocityYPx > 16f) s.VelocityYPx = 16f;
                        s.VelocityXPx *= 0.99f;
                    }
                    break;
                }
            case 109:
                {
                    if (s.LocalAi1 == 0f)
                    {
                        s.LocalAi1 = MathF.Sqrt(s.VelocityXPx * s.VelocityXPx +
                            s.VelocityYPx * s.VelocityYPx);
                    }
                    if (s.Ai0 == 0f)
                    {
                        s.LocalAi0 += 1f;
                        if (s.LocalAi0 > 30f)
                        {
                            s.Ai0 = 1f;
                            s.LocalAi0 = 0f;
                            break;
                        }
                    }
                    else
                    {
                        if (!ctx.OwnerValid || ctx.OwnerNpcId != 124)
                        {
                            s.Finished = true;
                            break;
                        }
                        s.TileCollide = false;
                        float dx = ctx.OwnerCenterXPx - s.CenterXPx;
                        float dy = ctx.OwnerCenterYPx - s.CenterYPx;
                        float dist = MathF.Sqrt(dx * dx + dy * dy);
                        float speed = s.LocalAi1;
                        if (dist < speed)
                        {
                            s.Finished = true;
                            break;
                        }
                        if (dist > 0.00001f)
                        {
                            float nvx = dx / dist * speed;
                            float nvy = dy / dist * speed;
                            s.VelocityXPx += (nvx - s.VelocityXPx) * 0.04f;
                            s.VelocityYPx += (nvy - s.VelocityYPx) * 0.04f;
                        }
                    }
                    s.Rotation += MathF.PI / 10f;
                    break;
                }
            case 111:
                {
                    if (!ctx.OwnerValid || ctx.OwnerNpcId != 20 ||
                        ctx.OwnerAi0 != 14f)
                    {
                        s.Finished = true;
                        break;
                    }
                    s.Ai0 += 1f;
                    s.Rotation += MathF.PI / 300f;
                    s.Scale = MathF.Min(1f, s.Ai0 / 100f);
                    if (s.Ai0 >= 500f)
                        s.Rotation += MathF.PI / 300f;
                    if (s.Ai0 >= 570f) s.Finished = true;
                    break;
                }
            case 112:
                {
                    s.Ai0 += 1f;
                    s.VelocityXPx = 0f;
                    s.VelocityYPx = MathF.Sin(MathF.PI * 2f * s.Ai0 / 180f) * 0.15f;
                    if (s.Ai0 >= 180f) s.Ai0 = 0f;
                    break;
                }
            case 149:
                // Golf ball physics are integrated by the runtime node.
                break;
            case 183:
                {
                    s.VelocityXPx *= 0.2f;
                    s.VelocityYPx = 0f;
                    s.Direction = s.VelocityXPx < 0f ? -1 : 1;
                    break;
                }
            case 186:
                {
                    s.Ai0 += 1f;
                    if (s.Ai0 >= 60f)
                    {
                        s.Finished = true;
                        break;
                    }
                    float t = s.Ai0 / 60f;
                    float u = 1f - (1f - t) * (1f - t);
                    float u2 = 1f - (1f - u) * (1f - u);
                    float fade = Math.Clamp((60f - s.Ai0) / 15f, 0f, 1f);
                    float noFade = 1f - fade * fade;
                    s.Scale = (0.4f + 0.6f * u2) * noFade;
                    break;
                }
        }
    }

    /// <summary>
    /// Vanilla AI_111_DryadsWard radius (Projectile.cs 35304-35315):
    /// 300 px for ai0 &lt; 100, lerp 300..600 over 100..300, clamp 600, then
    /// lerp 600..1200 over ai0 500..600.
    /// </summary>
    public static float DryadsWardRadiusPx(float ai0)
    {
        float radius = 300f;
        if (ai0 >= 100f)
            radius = Mathf.Lerp(300f, 600f, (ai0 - 100f) / 200f);
        if (radius > 600f) radius = 600f;
        if (ai0 >= 500f)
            radius = Mathf.Lerp(600f, 1200f, (ai0 - 500f) / 100f);
        return radius;
    }

    public static bool ShouldPulseDryadsWard(float ai0) =>
        ai0 >= 30f && MathF.Abs(ai0 % 10f) < 0.001f;

    public static TownAttackProjectile? Spawn(Main? main, Npc owner, int id,
        int damage, float knockback, Vector3 originWorld, float velocityXPx,
        float velocityYPx, int timeLeftOverride = 0, float extraAi1 = 0f)
    {
        if (main == null || !GodotObject.IsInstanceValid(main) ||
            !main.IsInsideTree()) return null;
        var projectile = new TownAttackProjectile
        {
            VanillaProjectileId = id,
            OwnerNpc = owner,
            Damage = damage,
            Knockback = knockback,
            ProjectileState = CreateState(id,
                originWorld.X / Pixel, -originWorld.Y / Pixel,
                velocityXPx, velocityYPx, timeLeftOverride, extraAi1),
            _zLock = originWorld.Z,
        };
        main.AddChild(projectile);
        projectile.GlobalPosition = originWorld;
        return projectile;
    }

    public override void _Ready()
    {
        AddToGroup("town_attack_projectile");
        int id = ProjectileState.Id;
        _zLock = GlobalPosition.Z;
        var frames = Hd2dSprite.GetOrBuildSheet($"Projectile_{id}",
            FrameCountFor(id));
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "TownProjectileSprite",
                SpriteName = $"Projectile_{id}",
                TotalFrames = frames.Length,
                SheetColumns = 1,
                SheetRows = id is 880 or 929 ? 8 : frames.Length,
                ColumnMajorFrames = true,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = frames.Length,
                AnimationFps = 12f,
                PixelWorldSize = Pixel,
                BottomOffsetY = 0f,
                AlwaysAnimate = true,
            };
            AddChild(_sprite);
        }
        if (id is 2 or 14 or 15 or 585 or 587 or 880 or 929 or 950)
        {
            _light = new OmniLight3D
            {
                Name = "TownProjectileLight",
                LightColor = id is 15 or 14 ? new Color(1f, 0.55f, 0.2f)
                    : new Color(0.85f, 0.55f, 1f),
                LightEnergy = 0.8f,
                OmniRange = 2.5f,
                ShadowEnabled = false,
            };
            AddChild(_light);
        }
    }

    private static int FrameCountFor(int id) => id switch
    {
        880 or 929 => 8,
        585 => 4,
        586 => 4,
        242 => 8,
        48 => 2,
        _ => 1,
    };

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

    public void AdvanceForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepOneTick();
    }

    private void StepOneTick()
    {
        var main = OwnerNpc?.Player?.MainScene ??
            GetTree()?.CurrentScene as Main;
        int id = ProjectileState.Id;
        int subUpdates = ExtraUpdatesFor(id);
        for (int sub = 0; sub <= subUpdates && !Finished; sub++)
        {
            var aiCtx = new AIContext();
            if (OwnerNpc != null && GodotObject.IsInstanceValid(OwnerNpc) &&
                !OwnerNpc.IsDead)
            {
                aiCtx.OwnerValid = true;
                aiCtx.OwnerCenterXPx = OwnerNpc.GlobalPosition.X / Pixel;
                aiCtx.OwnerCenterYPx = -OwnerNpc.GlobalPosition.Y / Pixel;
                aiCtx.OwnerNpcId = OwnerNpc.TypeId switch
                {
                    "Mechanic" => 124,
                    "Dryad" => 20,
                    _ => 0,
                };
                aiCtx.OwnerAi0 = OwnerNpc.Ai007Ai0;
            }
            var tickState = ProjectileState;
            StepAi(ref tickState, aiCtx);
            ProjectileState = tickState;
            if (id == 586) ApplyDryadsWardPulse(main);
            if (Finished) break;
            if (id == 721)
                MoveGolfBall(main);
            else
                MoveProjectile(main);
        }
        if (!Finished)
        {
            ProjectileState.TimeLeft -= 1;
            if (id == 669 && ProjectileState.TimeLeft <= 3)
            {
                ProjectileState.WidthPx = 80;
                ProjectileState.HeightPx = 80;
                Knockback = 8f;
                ProjectileState.TileCollide = false;
            }
            if (ProjectileState.TimeLeft <= 0)
            {
                if (IsBombId(id)) ExplodeBomb(main);
                ProjectileState.Finished = true;
            }
        }
        SyncNode();
        if (Finished) QueueFree();
    }

    public void SetStateForTest(State state) => ProjectileState = state;

    private void SyncNode()
    {
        var s = ProjectileState;
        GlobalPosition = new Vector3(s.CenterXPx * Pixel, -s.CenterYPx * Pixel,
            _zLock);
        Scale = s.Scale > 0.01f ? Vector3.One * s.Scale : Vector3.One * 0.01f;
        if (_sprite != null)
        {
            _sprite.AnimationFps = s.Id is 880 or 929 ? 18f : 12f;
            _sprite.Visible = !s.Finished;
        }
    }

    private bool SolidBox(Main? main, float cxPx, float cyPx)
    {
        if (main?.Terrain == null) return false;
        Vector3 world = new(cxPx * Pixel, -cyPx * Pixel, _zLock);
        Vector3 local = main.Terrain.ToLocal(world);
        float half = MathF.Max(StateHelperWidth(), StateHelperHeight()) *
                    Pixel * 0.5f / Constants.BlockSize;
        int x0 = Mathf.FloorToInt(local.X - half + 0.001f);
        int x1 = Mathf.FloorToInt(local.X + half - 0.001f);
        int y0 = Mathf.FloorToInt(local.Y - half + 0.001f);
        int y1 = Mathf.FloorToInt(local.Y + half - 0.001f);
        int z = Mathf.FloorToInt(local.Z);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                if (Blocks.IsSolidModel((int)tool.GetVoxel(new Vector3I(x, y, z))))
                    return true;
        return false;
    }

    private float StateHelperWidth() => ProjectileState.WidthPx > 0
        ? ProjectileState.WidthPx : 10f;
    private float StateHelperHeight() => ProjectileState.HeightPx > 0
        ? ProjectileState.HeightPx : 10f;

    private void ApplyDryadsWardPulse(Main? main)
    {
        if (main == null) return;
        var s = ProjectileState;
        if (!ShouldPulseDryadsWard(s.Ai0)) return;
        float radiusPx = DryadsWardRadiusPx(s.Ai0);
        Vector3 center = new(s.CenterXPx * Pixel, -s.CenterYPx * Pixel,
            _zLock);
        var tree = GetTree();
        if (tree == null) return;

        float RadiusWorldSq = radiusPx * Pixel * (radiusPx * Pixel);
        bool InRange(Vector3 pos)
        {
            Vector3 d = pos - center;
            return d.X * d.X + d.Y * d.Y <= RadiusWorldSq;
        }

        // Vanilla Projectile.cs 35357-35361: local player gains buff 165 for
        // 120 ticks (2 s) when missing.
        var players = tree.GetNodesInGroup("player");
        foreach (Node node in players)
        {
            if (node is not Player player || !GodotObject.IsInstanceValid(player) ||
                player.IsDead || !InRange(player.GlobalPosition) ||
                player.HasBuff("DryadsWard")) continue;
            player.ApplyBuff("DryadsWard", 2f);
        }

        // Vanilla 35363-35368: town NPCs within radius refresh buff 165 when
        // missing or <=20 ticks remaining.
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc npc || !GodotObject.IsInstanceValid(npc) ||
                npc.IsQueuedForDeletion() || npc.IsDead ||
                !npc.IsAi007Active || !InRange(npc.GlobalPosition)) continue;
            if (!npc.DryadWardActive ||
                npc.DryadWardBuffRemaining <= 20f / 60f)
                npc.ApplyTownBuff(165, 2f);
        }

        // Vanilla 35369-35370: hostile NPCs with lifeMax > 5 gain Dryad's Bane
        // (buff 186) for 120 ticks when missing / <=20 ticks left and in
        // line of sight (or already afflicted).
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not Enemy enemy ||
                !GodotObject.IsInstanceValid(enemy) ||
                enemy.IsQueuedForDeletion() || enemy.IsDead ||
                enemy.DamageImmune || enemy.Health == null ||
                enemy.Health.MaxHealth <= 5 ||
                !InRange(enemy.GlobalPosition)) continue;
            bool active = enemy.HasDebuff("DryadsBane");
            if (active && enemy.GetDebuffRemaining("DryadsBane") > 20f / 60f)
                continue;
            if (active || DryadsWardCanHit(main, center,
                    enemy.GlobalPosition))
                enemy.ApplyEntityDebuff("DryadsBane", 2f);
        }
    }

    private static bool DryadsWardCanHit(Main? main, Vector3 from,
        Vector3 to)
    {
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.01f) return true;
        var hit = tool.Raycast(from, delta / dist, dist);
        return hit == null || hit.Distance >= dist - 0.05f;
    }

    private void MoveProjectile(Main? main)
    {
        var s = ProjectileState;
        float ox = s.CenterXPx, oy = s.CenterYPx;
        float nx = ox + s.VelocityXPx;
        float ny = oy + s.VelocityYPx;
        if (!s.TileCollide)
        {
            s.CenterXPx = nx;
            s.CenterYPx = ny;
            ProjectileState = s;
            CheckEnemyOverlaps(main);
            return;
        }
        bool hitX = SolidBox(main, nx, oy);
        bool hitY = SolidBox(main, ox, ny);
        if (hitX || hitY)
        {
            if (IsBombId(s.Id))
            {
                if (hitX)
                {
                    if (s.Id == 134) s.VelocityXPx = -s.VelocityXPx;
                    else if (s.Id == 133) s.VelocityXPx = 0f;
                    else s.VelocityXPx = -s.VelocityXPx * 0.5f;
                }
                if (hitY)
                {
                    if (s.Id == 134) s.VelocityYPx = -s.VelocityYPx;
                    else s.VelocityYPx = 0f;
                }
                s.CenterXPx = hitX ? ox : nx;
                s.CenterYPx = hitY ? oy : ny;
                ProjectileState = s;
                CheckEnemyOverlaps(main);
                return;
            }
            if (s.Id == 133 || s.Id == 669)
                s.VelocityXPx = s.VelocityYPx = 0f;
            ProjectileState = s;
            ProjectileState.Finished = true;
            return;
        }
        s.CenterXPx = nx;
        s.CenterYPx = ny;
        ProjectileState = s;
        CheckEnemyOverlaps(main);
    }

    private void MoveGolfBall(Main? main)
    {
        var s = ProjectileState;
        if (s.Resting) return;
        s.VelocityXPx *= 0.99f;
        s.VelocityYPx *= 0.99f;
        s.VelocityYPx += 0.3f;
        float speed = MathF.Sqrt(s.VelocityXPx * s.VelocityXPx +
            s.VelocityYPx * s.VelocityYPx);
        if (speed < 0.05f)
        {
            s.VelocityXPx = s.VelocityYPx = 0f;
            s.Resting = true;
            ProjectileState = s;
            return;
        }
        float nx = s.CenterXPx + s.VelocityXPx;
        float ny = s.CenterYPx + s.VelocityYPx;
        if (SolidBox(main, nx, s.CenterYPx))
        {
            s.VelocityXPx = -s.VelocityXPx * 0.5f;
            nx = s.CenterXPx;
        }
        if (SolidBox(main, nx, ny))
        {
            s.VelocityYPx = -s.VelocityYPx * 0.5f;
            ny = s.CenterYPx;
            s.VelocityXPx *= 0.9f;
        }
        s.CenterXPx = nx;
        s.CenterYPx = ny;
        s.Rotation += s.VelocityXPx * 0.1f + s.VelocityYPx * 0.1f;
        ProjectileState = s;
        CheckEnemyOverlaps(main);
    }

    private void CheckEnemyOverlaps(Main? main)
    {
        if (main == null || ProjectileState.Id == 586) return;
        var s = ProjectileState;
        var tree = GetTree();
        if (tree == null) return;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not Enemy enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.IsQueuedForDeletion() || enemy.IsDead ||
                enemy.DamageImmune || enemy.ContactDamage <= 0 ||
                enemy.Health == null) continue;
            if (MathF.Abs(enemy.GlobalPosition.Z - _zLock) > 1.5f) continue;
            float halfW = 0.45f, halfH = 0.95f;
            if (enemy.HitCollider?.Shape is CapsuleShape3D cap)
            {
                halfW = cap.Radius; halfH = cap.Height * 0.5f;
            }
            else if (enemy.HitCollider?.Shape is BoxShape3D box)
            {
                halfW = box.Size.X * 0.5f; halfH = box.Size.Y * 0.5f;
            }
            float ex = enemy.GlobalPosition.X / Pixel;
            float ey = -enemy.GlobalPosition.Y / Pixel;
            float ew = halfW * 2f / Pixel;
            float eh = halfH * 2f / Pixel;
            float hw = s.WidthPx * 0.5f;
            float hh = s.HeightPx * 0.5f;
            if (MathF.Abs(ex - s.CenterXPx) > hw + ew * 0.5f ||
                MathF.Abs(ey - s.CenterYPx) > hh + eh * 0.5f)
                continue;
            if (enemy.Health.IsInvincible) continue;
            OnHitEnemy(main, enemy);
            if (Finished) return;
            s = ProjectileState;
        }
    }

    private void OnHitEnemy(Main? main, Enemy enemy)
    {
        var s = ProjectileState;
        if (enemy.Health == null) return;
        if (s.Id == 669)
        {
            Damage = (int)(Damage * 0.8f);
            s.WidthPx = 80;
            s.HeightPx = 80;
            Knockback = 8f;
            s.TileCollide = false;
            s.TimeLeft = Math.Min(s.TimeLeft, 3);
        }
        int damage = Damage;
        if (damage > 0)
        {
            float dirX = MathF.Abs(s.VelocityXPx) > 0.001f
                ? MathF.Sign(s.VelocityXPx) : s.Direction;
            int hpBefore = enemy.Health.CurrentHealth;
            enemy.ReceiveDamage(damage, new Vector3(dirX, 0f, 0f),
                Knockback, DamageType.Ranged, playerAttack: false,
                respectInvincibility: true, crit: false,
                rollDamageVariance: false, armorPenetration: 0,
                attackerName: null);
            if (enemy.IsDead || enemy.Health.CurrentHealth < hpBefore)
                EnemyHits++;
        }
        if (IsBombId(s.Id))
        {
            s.TimeLeft = Math.Min(s.TimeLeft, 3);
            ProjectileState = s;
            return;
        }
        if (s.Penetrate > 0)
        {
            s.Penetrate -= 1;
            if (s.Penetrate <= 0) s.Finished = true;
        }
        ProjectileState = s;
    }

    private void ExplodeBomb(Main? main)
    {
        if (Exploded) return;
        Exploded = true;
        var tree = GetTree();
        if (tree == null || main == null) return;
        var s = ProjectileState;
        float half = BombExplosionSizePx * 0.5f;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not Enemy enemy || !GodotObject.IsInstanceValid(enemy) ||
                enemy.IsQueuedForDeletion() || enemy.IsDead ||
                enemy.DamageImmune || enemy.ContactDamage <= 0 ||
                enemy.Health == null || enemy.Health.IsInvincible) continue;
            if (MathF.Abs(enemy.GlobalPosition.Z - _zLock) > 1.5f) continue;
            float ex = enemy.GlobalPosition.X / Pixel;
            float ey = -enemy.GlobalPosition.Y / Pixel;
            float ew = 0.9f / Pixel, eh = 1.9f / Pixel;
            if (enemy.HitCollider?.Shape is CapsuleShape3D cap)
            {
                ew = cap.Radius * 2f / Pixel;
                eh = cap.Height / Pixel;
            }
            if (MathF.Abs(ex - s.CenterXPx) > half + ew * 0.5f ||
                MathF.Abs(ey - s.CenterYPx) > half + eh * 0.5f)
                continue;
            float dx = ex - s.CenterXPx;
            float dy = ey - s.CenterYPx;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            Vector3 kb = len > 0.001f
                ? new Vector3(dx / len, -dy / len, 0f) : Vector3.Right;
            enemy.ReceiveDamage(Damage, kb, 8f, DamageType.Ranged,
                playerAttack: false, respectInvincibility: true,
                crit: false, rollDamageVariance: false, armorPenetration: 0,
                attackerName: null);
        }
    }
}
