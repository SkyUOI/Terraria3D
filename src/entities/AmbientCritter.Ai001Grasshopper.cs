using Godot;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities;

/// <summary>
/// Vanilla AI_001_Slimes movement for critter NPC 377 Grasshopper and
/// 446 GoldGrasshopper (NPC.cs SetDefaults aiStyle 1, AI_001_Slimes block
/// 51423-51992). Reuses Enemy.StepAi001SlimeState with Ai001SlimeKind.Grasshopper:
/// - flag3 chase is forced true when a live player is within 200 px and !wet
///   (NPC.cs 51458-51459), in addition to general slime night/hurt/rain/depth rules.
/// - Ground hop charge ai[0] adds +3/tick on top of base 1 + chase 1 (51888).
/// - Jump bands scale velocity.Y *= 0.9 and horizontal *= 0.6; on flag3 flip
///   direction and horizontal sign (51962-51968); solid ceiling one tile above
///   center clamps up speed to 6 px/tick (51970-51973).
/// - Generic slime gravity 0.3 cap 10, ground friction 0.8, wet bounce/buoyancy,
///   landing-at-anchor flip ai[2]=200 and collision wall reflection.
/// 2D screen X maps to 3D world XZ heading, screen Y to Godot Y-up.
/// </summary>
public partial class AmbientCritter
{
    public const float GrasshopperPlayerFleeRangePx = 200f;
    public const float GrasshopperWidthPx = 14f;
    public const float GrasshopperHeightPx = 10f;

    private bool _isGrasshopper;
    private Enemy.Ai001SlimeState _grasshopperState;
    private float _grasshopperTickAccumulator;

    public bool IsGrasshopperForTest => _isGrasshopper;
    public float GrasshopperAi0 => _grasshopperState.Ai0;
    public float GrasshopperAi1 => _grasshopperState.Ai1;
    public float GrasshopperAi2 => _grasshopperState.Ai2;
    public float GrasshopperLocalAi0 => _grasshopperState.LocalAi0;
    public Vector3 GrasshopperVelocityPx => _grasshopperState.VelocityPx;
    public Vector3 GrasshopperHeading => _grasshopperState.Heading;
    public int GrasshopperFacingSign => _grasshopperState.FacingSign;
    public int GrasshopperTicks { get; private set; }
    public int GrasshopperJumps { get; private set; }
    public int GrasshopperWallBounces { get; private set; }
    public bool GrasshopperOnFloor { get; private set; }

    public static bool IsGrasshopperType(string typeId) =>
        typeId is "Grasshopper" or "GoldGrasshopper";

    private void InitializeGrasshopperRuntime()
    {
        _isGrasshopper = IsGrasshopperType(TypeId);
        if (!_isGrasshopper) return;
        _grasshopperState = new Enemy.Ai001SlimeState
        {
            Ai0 = 0f,
            Ai1 = 0f,
            Ai2 = 0f,
            LocalAi0 = 0f,
            VelocityPx = Vector3.Zero,
            Heading = Vector3.Right,
            FacingSign = 1,
        };
        _grasshopperTickAccumulator = 0f;
        GrasshopperTicks = 0;
        GrasshopperJumps = 0;
        GrasshopperWallBounces = 0;
        GrasshopperOnFloor = false;
        Player? target = Player;
        if (target != null && GodotObject.IsInstanceValid(target))
        {
            Vector3 delta = target.GlobalPosition + Vector3.Up * 0.8f - GlobalPosition;
            Vector3 flat = new(delta.X, 0f, delta.Z);
            if (flat.LengthSquared() > 0.000001f)
            {
                Vector3 dir = flat.Normalized();
                _grasshopperState.Heading = dir;
                _grasshopperState.FacingSign = dir.X < 0f ? -1 : 1;
            }
        }
    }

    private static Vector3 GrasshopperHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    private bool ProbeGrasshopperGrounded(Main? main)
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfH = GrasshopperHeightPx * 0.5f * Enemy.Ai001SlimePixel;
        Vector3 origin = GlobalPosition + Vector3.Down * (halfH - 0.02f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.16f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool ProbeGrasshopperHeadBlocked(Main? main)
    {
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        Vector3I cell = new(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int model = (int)tool.GetVoxel(cell + Vector3I.Up);
        return Blocks.IsSolidModel(model);
    }

    private bool GrasshopperChaseAllowed(Main? main, bool targetValid,
        float distanceToTargetPx, bool wet)
    {
        bool chase = false;
        if (main == null)
        {
            chase = true;
        }
        else
        {
            if (main.DayCycleNode?.IsNight == true) chase = true;
            if (Health != null && Health.CurrentHealth != Health.MaxHealth) chase = true;
            if (main.WorldEvents?.IsSlimeRain == true) chase = true;
            if (!chase && main.Terrain != null)
            {
                Vector3 local = main.Terrain.ToLocal(GlobalPosition);
                var voxel = new Vector3I(
                    Mathf.FloorToInt(local.X),
                    Mathf.FloorToInt(local.Y),
                    Mathf.FloorToInt(local.Z));
                if (BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) != DepthLayer.Surface)
                    chase = true;
            }
        }
        if (!chase && targetValid && !wet &&
            distanceToTargetPx <= GrasshopperPlayerFleeRangePx)
            chase = true;
        return chase;
    }

    private void AdvanceGrasshopperRuntime(float delta)
    {
        if (!_isGrasshopper || IsDead || delta <= 0f) return;
        _grasshopperTickAccumulator += delta * 60f;
        int steps = (int)_grasshopperTickAccumulator;
        if (steps <= 0) return;
        _grasshopperTickAccumulator -= steps;
        if (steps > 4) steps = 4;
        for (int i = 0; i < steps && !IsDead; i++)
            StepGrasshopperRuntimeTick();
    }

    private void StepGrasshopperRuntimeTick()
    {
        if (IsDead || !_isGrasshopper) return;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        Player? target = Player;
        if (target == null)
        {
            var players = GetTree()?.GetNodesInGroup("player");
            if (players != null && players.Count > 0)
                target = players[0] as Player;
        }
        bool targetValid = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 targetHeading = Vector3.Zero;
        bool targetAbove = false;
        float distanceToTargetPx = float.MaxValue;
        if (targetValid && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 delta = targetCenter - GlobalPosition;
            Vector3 flat = GrasshopperHorizontal(delta);
            if (flat.LengthSquared() > 0.000001f)
                targetHeading = flat.Normalized();
            targetAbove = targetCenter.Y > GlobalPosition.Y;
            distanceToTargetPx = delta.Length() / Enemy.Ai001SlimePixel;
        }
        bool onFloor = ProbeGrasshopperGrounded(main);
        bool wet = IsWet();
        var ctx = new Enemy.Ai001SlimeContext
        {
            SelfPositionPx = GlobalPosition / Enemy.Ai001SlimePixel,
            TargetHeading = targetHeading,
            TargetValid = targetValid,
            OnFloor = onFloor,
            Wet = wet,
            ChaseAllowed = GrasshopperChaseAllowed(main, targetValid,
                distanceToTargetPx, wet),
            TargetAbove = targetAbove,
            ExpertMode = false,
            DistanceToTargetPx = distanceToTargetPx,
            LineOfSight = false,
            ExpandedLineOfSight = false,
            LifeFraction = Health != null && Health.MaxHealth > 0
                ? Mathf.Clamp((float)Health.CurrentHealth / Health.MaxHealth, 0f, 1f)
                : 1f,
            HeadBlocked = ProbeGrasshopperHeadBlocked(main),
            NextInt = null,
        };
        _grasshopperState = Enemy.StepAi001SlimeState(_grasshopperState,
            Enemy.Ai001SlimeKind.Grasshopper, ctx);
        GrasshopperTicks++;
        if (_grasshopperState.JumpedThisTick)
            GrasshopperJumps++;
        ResolveGrasshopperMovement(main);
        GrasshopperOnFloor = ProbeGrasshopperGrounded(main);
        // Keep CharacterBody3D physics motion under AI_001 control only.
        Velocity = Vector3.Zero;
        float headingLen = GrasshopperHorizontal(_grasshopperState.Heading).Length();
        if (headingLen > 0.0001f)
            _heading = _grasshopperState.Heading;
    }

    private void ResolveGrasshopperMovement(Main? main)
    {
        float px = Enemy.Ai001SlimePixel;
        Vector3 motion = _grasshopperState.VelocityPx * px;
        Vector3 pos = GlobalPosition;
        if (Mathf.Abs(motion.X) > 1e-7f)
        {
            Vector3 next = pos + new Vector3(motion.X, 0f, 0f);
            if (Ai024BoxHitsSolid(main, next, GrasshopperWidthPx, GrasshopperHeightPx))
            {
                _grasshopperState.VelocityPx.X = 0f;
                Vector3 heading = _grasshopperState.Heading;
                heading.X = -heading.X;
                if (GrasshopperHorizontal(heading).LengthSquared() < 0.000001f)
                    heading = -_grasshopperState.Heading;
                _grasshopperState.Heading = GrasshopperHorizontal(heading).Normalized();
                _grasshopperState.FacingSign =
                    _grasshopperState.Heading.X < 0f ? -1 : 1;
                _grasshopperState.Ai2 = Enemy.Ai001FlipCooldownTicks;
                _grasshopperState.HasAnchor = false;
                GrasshopperWallBounces++;
            }
            else
            {
                pos = next;
            }
        }
        if (Mathf.Abs(motion.Z) > 1e-7f)
        {
            Vector3 next = pos + new Vector3(0f, 0f, motion.Z);
            if (Ai024BoxHitsSolid(main, next, GrasshopperWidthPx, GrasshopperHeightPx))
            {
                _grasshopperState.VelocityPx.Z = 0f;
                Vector3 heading = _grasshopperState.Heading;
                heading.Z = -heading.Z;
                if (GrasshopperHorizontal(heading).LengthSquared() < 0.000001f)
                    heading = -_grasshopperState.Heading;
                _grasshopperState.Heading = GrasshopperHorizontal(heading).Normalized();
                _grasshopperState.FacingSign =
                    _grasshopperState.Heading.X < 0f ? -1 : 1;
                _grasshopperState.Ai2 = Enemy.Ai001FlipCooldownTicks;
                _grasshopperState.HasAnchor = false;
                GrasshopperWallBounces++;
            }
            else
            {
                pos = next;
            }
        }
        if (Mathf.Abs(motion.Y) > 1e-7f)
        {
            Vector3 next = pos + new Vector3(0f, motion.Y, 0f);
            if (Ai024BoxHitsSolid(main, next, GrasshopperWidthPx, GrasshopperHeightPx))
            {
                if (motion.Y < 0f && _grasshopperState.VelocityPx.Y < 0f)
                    _grasshopperState.VelocityPx.Y = 0f;
                else if (motion.Y > 0f && _grasshopperState.VelocityPx.Y > 0f)
                    _grasshopperState.VelocityPx.Y = 0f;
            }
            else
            {
                pos = next;
            }
        }
        GlobalPosition = pos;
    }

    public void ResetGrasshopperRuntimeForTest()
    {
        _grasshopperState = new Enemy.Ai001SlimeState
        {
            Ai0 = 0f,
            Ai1 = 0f,
            Ai2 = 0f,
            LocalAi0 = 0f,
            VelocityPx = Vector3.Zero,
            Heading = Vector3.Right,
            FacingSign = 1,
        };
        _grasshopperTickAccumulator = 0f;
        GrasshopperJumps = 0;
        GrasshopperWallBounces = 0;
        GrasshopperTicks = 0;
        GrasshopperOnFloor = false;
    }

    public void SetGrasshopperAi0ForTest(float ai0) => _grasshopperState.Ai0 = ai0;
    public void SetGrasshopperAi2ForTest(float ai2) => _grasshopperState.Ai2 = ai2;
    public void SetGrasshopperVelocityForTest(Vector3 velocityPx) =>
        _grasshopperState.VelocityPx = velocityPx;
    public void SetGrasshopperHeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.000001f) return;
        _grasshopperState.Heading = flat.Normalized();
        _grasshopperState.FacingSign = flat.X < 0f ? -1 : 1;
    }

    public void AdvanceGrasshopperForTest(int ticks)
    {
        if (!_isGrasshopper) return;
        for (int i = 0; i < Mathf.Max(0, ticks) && !IsDead; i++)
            StepGrasshopperRuntimeTick();
    }
}
