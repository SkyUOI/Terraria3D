using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_002_FloatingEye (NPC.cs 44244-44563). Covers Demon Eye (2),
/// The Hungry II (116), Wandering Eye (133), Pigron (170/171/180), the
/// classic eye variants (190-194, 317, 318). No gravity; bounces off tiles
/// with -0.5 old velocity and minimum 1/2 px bounce; daytime surface eyes
/// (except Pigron and The Hungry II) become encouraged to despawn and steer
/// up/along their current X; Wandering Eye switches to faster limits below
/// 50% life; Pigron alternates solid and 300-tick no-tile-collide ghost mode
/// and only accelerates when separated by the half-size gap; non-Pigron eyes
/// float up in water. 2D X maps to the 3D horizontal heading plane.
/// </summary>
public partial class Enemy
{
    public enum Ai002Kind
    {
        Generic,
        WanderingEye,
        TheHungryII,
        Pigron,
    }

    public const float Ai002Pixel = 0.03125f;
    public const float Ai002PlayerHalfWidthPx = 10f;
    public const float Ai002PlayerHalfHeightPx = 21f;
    public const float Ai002GenericMaxSpeedX = 4f;
    public const float Ai002GenericMaxSpeedY = 1.5f;
    public const float Ai002HorizontalAccel = 0.1f;
    public const float Ai002HorizontalExtra = 0.1f;
    public const float Ai002HorizontalReverseAdjust = -0.05f;
    public const float Ai002VerticalAccelSlow = 0.04f;
    public const float Ai002VerticalExtraSlow = 0.05f;
    public const float Ai002VerticalReverseSlow = -0.03f;
    public const float Ai002HungryMaxSpeedX = 6f;
    public const float Ai002HungryMaxSpeedY = 2.5f;
    public const float Ai002HungryDownConditionMax = 1.5f;
    public const float Ai002HungryReverseAdjust = 0.2f;
    public const float Ai002HungryVerticalReverse = 0.15f;
    public const float Ai002WanderingLowMaxSpeedX = 6f;
    public const float Ai002WanderingLowMaxSpeedY = 4f;
    public const float Ai002WanderingLowReverse = -0.05f;
    public const float Ai002WanderingLowAccel = 0.1f;
    public const float Ai002WanderingLowExtra = 0.1f;
    public const float Ai002PigronMaxSpeedX = 4f;
    public const float Ai002PigronMaxSpeedY = 2.5f;
    public const float Ai002PigronAccelX = 0.08f;
    public const float Ai002PigronExtraX = 0.04f;
    public const float Ai002PigronReverseX = 0.2f;
    public const float Ai002PigronAccelY = 0.1f;
    public const float Ai002PigronExtraY = 0.05f;
    public const float Ai002PigronReverseY = 0.15f;
    public const float Ai002PigronGhostTrigger = 300f;
    public const float Ai002PigronHalfWidthPx = 22f;
    public const float Ai002PigronHalfHeightPx = 18f;
    public const float Ai002PigronGapX = Ai002PigronHalfWidthPx + Ai002PlayerHalfWidthPx;
    public const float Ai002PigronGapY = Ai002PigronHalfHeightPx + Ai002PlayerHalfHeightPx;
    public const float Ai002BounceFactor = -0.5f;
    public const float Ai002MinBounceX = 2f;
    public const float Ai002MinBounceY = 1f;
    public const float Ai002WetFallDamp = 0.95f;
    public const float Ai002WetLiftPx = 0.5f;
    public const float Ai002WetMaxRisePx = 4f;
    public const float Ai002HalfLifeRatio = 0.5f;

    public struct Ai002State
    {
        public float Ai0;              // Pigron blocked line-of-sight counter
        public float Ai1;              // Pigron 0 solid / 1 ghost noTileCollide
        public Vector3 VelocityPx;     // Godot axes, pixels per tick (Y up)
        public Vector3 Heading;        // normalized horizontal heading (XZ)
        public int FacingSign;         // vanilla direction (+1 right / -1 left)
        public int DirectionY;         // vanilla directionY (+1 target below, -1 above)
        public float Rotation;         // Pigron rotation (state only; model not rotated)
        public bool NoTileCollide;     // vanilla noTileCollide (Pigron ghost)
        public bool Discouraged;       // vanilla despawnEncouraged branch active
    }

    private bool _ai002Active;
    private bool _ai002DiscouragedType;
    private Ai002Kind _ai002Kind;
    private Ai002State _ai002State;
    private float _ai002TickAccumulator;
    private bool _ai002PrevCollideX;
    private bool _ai002PrevCollideY;
    private Vector3 _ai002OldPreCollisionVelocityPx;

    public bool IsAi002 => _ai002Active;
    public Ai002Kind Ai002KindValue => _ai002Kind;
    public float Ai002State0 => _ai002State.Ai0;
    public float Ai002State1 => _ai002State.Ai1;
    public Vector3 Ai002VelocityPx => _ai002State.VelocityPx;
    public Vector3 Ai002Heading => _ai002State.Heading;
    public int Ai002FacingSign => _ai002State.FacingSign;
    public int Ai002DirectionY => _ai002State.DirectionY;
    public float Ai002Rotation => _ai002State.Rotation;
    public bool Ai002NoTileCollide => _ai002State.NoTileCollide;
    public bool Ai002Discouraged => _ai002State.Discouraged;

    private void ConfigureAi002()
    {
        _ai002Active = TypeId is "DemonEye" or "WanderingEye" or "CataractEye" or
            "SleepyEye" or "DialatedEye" or "GreenEye" or "PurpleEye" or
            "DemonEyeOwl" or "DemonEyeSpaceship" or "PigronCorruption" or
            "PigronHallow" or "PigronCrimson" or "TheHungryII";
        if (!_ai002Active) return;
        _ai002Kind = TypeId switch
        {
            "WanderingEye" => Ai002Kind.WanderingEye,
            "TheHungryII" => Ai002Kind.TheHungryII,
            "PigronCorruption" or "PigronHallow" or "PigronCrimson" => Ai002Kind.Pigron,
            _ => Ai002Kind.Generic,
        };
        _ai002DiscouragedType = _ai002Kind is not (Ai002Kind.Pigron or Ai002Kind.TheHungryII);
        _ai002State = default;
        _ai002State.Heading = new Vector3(-1f, 0f, 0f);
        _ai002State.FacingSign = -1;
        _ai002State.DirectionY = 1;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceAi002Target(ref _ai002State, (targetCenter - GlobalPosition) / Ai002Pixel);
        }
        _ai002TickAccumulator = 0f;
        _ai002PrevCollideX = false;
        _ai002PrevCollideY = false;
        _ai002OldPreCollisionVelocityPx = Vector3.Zero;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private static void FaceAi002Target(ref Ai002State state, Vector3 toTargetPx)
    {
        Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (horizontal.LengthSquared() > 0.0001f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        state.FacingSign = toTargetPx.X < 0f ? -1 : 1;
        state.DirectionY = toTargetPx.Y > 0f ? -1 : 1;
    }

    public static float SteerAi002Scalar(float q, float conditionMax, float clampMax,
        float accel, float extra, float reverseAdjust)
    {
        if (q < conditionMax)
        {
            q += accel;
            if (q < -clampMax)
                q += extra;
            else if (q < 0f)
                q += reverseAdjust;
            if (q > clampMax)
                q = clampMax;
        }
        return q;
    }

    private static void SteerAi002Horizontal(ref Ai002State state, float conditionMax,
        float clampMax, float accel, float extra, float reverseAdjust)
    {
        if (state.Heading.LengthSquared() < 0.0001f) return;
        float q = state.VelocityPx.X * state.Heading.X +
            state.VelocityPx.Z * state.Heading.Z;
        float next = SteerAi002Scalar(q, conditionMax, clampMax, accel, extra, reverseAdjust);
        float delta = next - q;
        state.VelocityPx.X += state.Heading.X * delta;
        state.VelocityPx.Z += state.Heading.Z * delta;
    }

    private static void SteerAi002Vertical(ref Ai002State state, float conditionMax,
        float clampMax, float accel, float extra, float reverseAdjust)
    {
        float ySign = state.DirectionY == -1 ? 1f : -1f;
        float q = state.VelocityPx.Y * ySign;
        float next = SteerAi002Scalar(q, conditionMax, clampMax, accel, extra, reverseAdjust);
        state.VelocityPx.Y = next * ySign;
    }

    /// <summary>One fixed 60 Hz AI_002 tick (noGravity; terrain collision handled by runtime).</summary>
    public static Ai002State StepAi002State(
        Ai002State state,
        Vector3 toTargetPx,
        Ai002Kind kind,
        bool wet,
        bool collideX,
        bool collideY,
        Vector3 oldVelocityBeforeCollisionPx,
        bool canHitTarget,
        bool boxOverlapsSolid,
        bool discouraged,
        bool lowHealth)
    {
        if (state.Heading.LengthSquared() > 0.0001f)
            state.Heading = state.Heading.Normalized();
        else
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        if (state.FacingSign == 0)
            state.FacingSign = state.Heading.X < 0f ? -1 : 1;

        if (!state.NoTileCollide)
        {
            if (collideX)
            {
                state.VelocityPx.X = oldVelocityBeforeCollisionPx.X * Ai002BounceFactor;
                state.VelocityPx.Z = oldVelocityBeforeCollisionPx.Z * Ai002BounceFactor;
                float q = state.VelocityPx.X * state.Heading.X +
                    state.VelocityPx.Z * state.Heading.Z;
                if (q < 0f && q > -Ai002MinBounceX)
                {
                    state.VelocityPx.X = -state.Heading.X * Ai002MinBounceX;
                    state.VelocityPx.Z = -state.Heading.Z * Ai002MinBounceX;
                }
            }
            if (collideY)
            {
                float newY = oldVelocityBeforeCollisionPx.Y * Ai002BounceFactor;
                if (newY > 0f && newY < Ai002MinBounceY)
                    newY = Ai002MinBounceY;
                if (newY < 0f && newY > -Ai002MinBounceY)
                    newY = -Ai002MinBounceY;
                state.VelocityPx.Y = newY;
            }
        }

        if (discouraged)
        {
            state.Discouraged = true;
            state.DirectionY = -1;
            state.FacingSign = state.VelocityPx.X > 0f ? 1 : -1;
            state.Heading = new Vector3(state.FacingSign, 0f, 0f);
        }
        else
        {
            state.Discouraged = false;
            FaceAi002Target(ref state, toTargetPx);
        }

        if (kind == Ai002Kind.Pigron)
        {
            if (canHitTarget)
            {
                if (state.Ai1 > 0f && !boxOverlapsSolid)
                {
                    state.Ai1 = 0f;
                    state.Ai0 = 0f;
                }
            }
            else if (state.Ai1 == 0f)
            {
                state.Ai0 += 1f;
            }
            if (state.Ai0 >= Ai002PigronGhostTrigger)
            {
                state.Ai1 = 1f;
                state.Ai0 = 0f;
            }
            state.NoTileCollide = state.Ai1 > 0f;
            state.Rotation = -state.VelocityPx.Y * 0.1f * state.FacingSign;
            FaceAi002Target(ref state, toTargetPx);
            float horizontalDistance = new Vector2(toTargetPx.X, toTargetPx.Z).Length();
            if (horizontalDistance > Ai002PigronGapX)
            {
                SteerAi002Horizontal(ref state, Ai002PigronMaxSpeedX, Ai002PigronMaxSpeedX,
                    Ai002PigronAccelX, Ai002PigronExtraX, Ai002PigronReverseX);
            }
            if (state.DirectionY == -1 && toTargetPx.Y > Ai002PigronGapY)
            {
                SteerAi002Vertical(ref state, Ai002PigronMaxSpeedY, Ai002PigronMaxSpeedY,
                    Ai002PigronAccelY, Ai002PigronExtraY, Ai002PigronReverseY);
            }
            else if (state.DirectionY == 1 && toTargetPx.Y < -Ai002PigronGapY)
            {
                SteerAi002Vertical(ref state, Ai002PigronMaxSpeedY, Ai002PigronMaxSpeedY,
                    Ai002PigronAccelY, Ai002PigronExtraY, Ai002PigronReverseY);
            }
            return state;
        }

        if (kind == Ai002Kind.TheHungryII)
        {
            FaceAi002Target(ref state, toTargetPx);
            SteerAi002Horizontal(ref state, Ai002HungryMaxSpeedX, Ai002HungryMaxSpeedX,
                Ai002HorizontalAccel, Ai002HorizontalExtra, Ai002HungryReverseAdjust);
            if (state.DirectionY == -1)
            {
                SteerAi002Vertical(ref state, Ai002HungryMaxSpeedY, Ai002HungryMaxSpeedY,
                    Ai002VerticalAccelSlow, Ai002VerticalExtraSlow, Ai002HungryVerticalReverse);
            }
            else
            {
                SteerAi002Vertical(ref state, Ai002HungryDownConditionMax, Ai002HungryMaxSpeedY,
                    Ai002VerticalAccelSlow, Ai002VerticalExtraSlow, Ai002HungryVerticalReverse);
            }
        }
        else if (kind == Ai002Kind.WanderingEye)
        {
            if (lowHealth)
            {
                SteerAi002Horizontal(ref state, Ai002WanderingLowMaxSpeedX,
                    Ai002WanderingLowMaxSpeedX, Ai002WanderingLowAccel,
                    Ai002WanderingLowExtra, Ai002WanderingLowReverse);
                SteerAi002Vertical(ref state, Ai002WanderingLowMaxSpeedY,
                    Ai002WanderingLowMaxSpeedY, Ai002WanderingLowAccel,
                    Ai002WanderingLowExtra, Ai002WanderingLowReverse);
            }
            else
            {
                SteerAi002Horizontal(ref state, Ai002GenericMaxSpeedX, Ai002GenericMaxSpeedX,
                    Ai002HorizontalAccel, Ai002HorizontalExtra, Ai002HorizontalReverseAdjust);
                SteerAi002Vertical(ref state, Ai002GenericMaxSpeedY, Ai002GenericMaxSpeedY,
                    Ai002VerticalAccelSlow, Ai002VerticalExtraSlow, Ai002VerticalReverseSlow);
            }
        }
        else
        {
            SteerAi002Horizontal(ref state, Ai002GenericMaxSpeedX, Ai002GenericMaxSpeedX,
                Ai002HorizontalAccel, Ai002HorizontalExtra, Ai002HorizontalReverseAdjust);
            SteerAi002Vertical(ref state, Ai002GenericMaxSpeedY, Ai002GenericMaxSpeedY,
                Ai002VerticalAccelSlow, Ai002VerticalExtraSlow, Ai002VerticalReverseSlow);
        }

        if (wet)
        {
            if (state.VelocityPx.Y < 0f)
                state.VelocityPx.Y *= Ai002WetFallDamp;
            state.VelocityPx.Y += Ai002WetLiftPx;
            if (state.VelocityPx.Y > Ai002WetMaxRisePx)
                state.VelocityPx.Y = Ai002WetMaxRisePx;
            FaceAi002Target(ref state, toTargetPx);
        }
        return state;
    }

    private Vector2 Ai002BodyHalfExtentsWorld()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (HitCollider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(0.45f, 0.6f);
    }

    private bool Ai002InWater()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla Collision.WetCollision sets wet across the NPC body for any liquid.
        Vector2 half = Ai002BodyHalfExtentsWorld();
        float hx = Mathf.Max(0.05f, half.X * 0.9f);
        float hy = Mathf.Max(0.05f, half.Y * 0.9f);
        Vector3 center = GlobalPosition;
        if (fluids.GetFluidAt(center) != FluidType.None) return true;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sy = -1; sy <= 1; sy += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 probe = center + new Vector3(sx * hx, sy * hy, sz * hx);
                    if (fluids.GetFluidAt(probe) != FluidType.None) return true;
                }
            }
        }
        return false;
    }

    private bool Ai002CanHit(Player target, Vector3 from, Vector3 to)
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

    private bool Ai002BoxOverlapsSolid()
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        float halfX = Ai002PigronHalfWidthPx * Ai002Pixel;
        float halfY = Ai002PigronHalfHeightPx * Ai002Pixel;
        float[] offsets = [-0.85f, 0f, 0.85f];
        foreach (float ox in offsets)
        {
            foreach (float oy in offsets)
            {
                foreach (float oz in offsets)
                {
                    Vector3 sample = GlobalPosition + new Vector3(
                        ox * halfX, oy * halfY, oz * halfX);
                    Vector3I cell = FluidSystem.WorldToCell(sample);
                    if (Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                        return true;
                }
            }
        }
        return false;
    }

    private bool Ai002IsDiscouraged(Player target)
    {
        if (!_ai002DiscouragedType) return false;
        var main = Player?.MainScene;
        if (main == null) return false;
        if (target.IsInGraveyardZone()) return false;
        if (main.DayCycleNode != null && main.DayCycleNode.IsNight) return false;
        if (main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(GlobalPosition);
        var voxel = new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        if (WorldPlan.RemixTerrainActive)
            return BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) == DepthLayer.Surface;
        int surface = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
        return voxel.Y >= surface;
    }

    private void TickAi002(float dt)
    {
        if (!_ai002Active || IsDead || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        if (!aggroTarget.Found)
        {
            _ai002State.Discouraged = true;
            if (!SpawnedFromStatue)
                EncourageAiDespawn(10);
            _ai002TickAccumulator += dt * 60f;
            int idleSteps = (int)_ai002TickAccumulator;
            if (idleSteps <= 0) return;
            _ai002TickAccumulator -= idleSteps;
            if (idleSteps > 8) idleSteps = 8;
            for (int i = 0; i < idleSteps; i++)
            {
                if (IsDead || IsQueuedForDeletion()) return;
                _ai002State.VelocityPx.Y = Mathf.Min(_ai002State.VelocityPx.Y + 0.05f, 4f);
                GlobalPosition += _ai002State.VelocityPx * Ai002Pixel;
                if (StepAiDespawnClock(null)) return;
            }
            return;
        }
        if (aggroTarget.LocalPlayer != null)
        {
            Player target = aggroTarget.LocalPlayer;
            _ai002TickAccumulator += dt * 60f;
            int steps = (int)_ai002TickAccumulator;
            if (steps <= 0) return;
            _ai002TickAccumulator -= steps;
            if (steps > 8) steps = 8;
            for (int i = 0; i < steps; i++)
            {
                if (IsDead || IsQueuedForDeletion()) return;
                StepAi002Tick(target);
                if (FinalizeAi002Despawn(target)) return;
            }
            return;
        }
        _ai002TickAccumulator += dt * 60f;
        int remoteSteps = (int)_ai002TickAccumulator;
        if (remoteSteps <= 0) return;
        _ai002TickAccumulator -= remoteSteps;
        if (remoteSteps > 8) remoteSteps = 8;
        for (int i = 0; i < remoteSteps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi002RemoteTick(aggroTarget.Position);
            if (FinalizeAi002Despawn(null)) return;
        }
    }

    private void StepAi002RemoteTick(Vector3 targetPos)
    {
        Vector3 targetCenter = targetPos + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Ai002Pixel;
        bool wet = Ai002InWater();
        bool solidOverlap = _ai002Kind == Ai002Kind.Pigron && Ai002BoxOverlapsSolid();
        bool lowHealth = Health != null &&
            Health.CurrentHealth < Health.MaxHealth * Ai002HalfLifeRatio;
        _ai002State = StepAi002State(_ai002State, toTargetPx, _ai002Kind, wet,
            _ai002PrevCollideX, _ai002PrevCollideY, _ai002OldPreCollisionVelocityPx,
            canHitTarget: true, solidOverlap, discouraged: false, lowHealth);
        _ai002PrevCollideX = false;
        _ai002PrevCollideY = false;
        Vector3 preCollisionVelocity = _ai002State.VelocityPx;
        if (_ai002State.NoTileCollide)
        {
            GlobalPosition += preCollisionVelocity * Ai002Pixel;
            _ai002OldPreCollisionVelocityPx = preCollisionVelocity;
            return;
        }
        var collision = MoveAndCollide(preCollisionVelocity * Ai002Pixel);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f && _ai002State.VelocityPx.Y < 0f)
            {
                _ai002State.VelocityPx.Y = 0f;
                _ai002PrevCollideY = true;
            }
            else if (normal.Y < -0.5f && _ai002State.VelocityPx.Y > 0f)
            {
                _ai002State.VelocityPx.Y = 0f;
                _ai002PrevCollideY = true;
            }
            else
            {
                Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                if (flatNormal.LengthSquared() > 0.0001f)
                {
                    flatNormal = flatNormal.Normalized();
                    float into = _ai002State.VelocityPx.X * flatNormal.X +
                        _ai002State.VelocityPx.Z * flatNormal.Z;
                    if (into < 0f)
                    {
                        _ai002State.VelocityPx.X -= into * flatNormal.X;
                        _ai002State.VelocityPx.Z -= into * flatNormal.Z;
                        _ai002PrevCollideX = true;
                    }
                }
            }
        }
        _ai002OldPreCollisionVelocityPx = preCollisionVelocity;
    }

    private bool FinalizeAi002Despawn(Player? target)
    {
        if (_ai002State.Discouraged) EncourageAiDespawn(10);
        return StepAiDespawnClock(target);
    }

    private void StepAi002Tick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Ai002Pixel;
        bool wet = Ai002InWater();
        bool canHit = _ai002Kind == Ai002Kind.Pigron &&
            Ai002CanHit(target, GlobalPosition, targetCenter);
        bool solidOverlap = _ai002Kind == Ai002Kind.Pigron && Ai002BoxOverlapsSolid();
        bool discouraged = Ai002IsDiscouraged(target);
        bool lowHealth = Health != null &&
            Health.CurrentHealth < Health.MaxHealth * Ai002HalfLifeRatio;
        _ai002State = StepAi002State(_ai002State, toTargetPx, _ai002Kind, wet,
            _ai002PrevCollideX, _ai002PrevCollideY, _ai002OldPreCollisionVelocityPx,
            canHit, solidOverlap, discouraged, lowHealth);
        _ai002PrevCollideX = false;
        _ai002PrevCollideY = false;

        Vector3 preCollisionVelocity = _ai002State.VelocityPx;
        if (_ai002State.NoTileCollide)
        {
            GlobalPosition += preCollisionVelocity * Ai002Pixel;
            _ai002OldPreCollisionVelocityPx = preCollisionVelocity;
            return;
        }
        var collision = MoveAndCollide(preCollisionVelocity * Ai002Pixel);
        if (collision != null)
        {
            Vector3 normal = collision.GetNormal();
            if (normal.Y > 0.5f)
            {
                if (_ai002State.VelocityPx.Y < 0f)
                    _ai002State.VelocityPx.Y = 0f;
                _ai002PrevCollideY = true;
            }
            else if (normal.Y < -0.5f)
            {
                if (_ai002State.VelocityPx.Y > 0f)
                    _ai002State.VelocityPx.Y = 0f;
                _ai002PrevCollideY = true;
            }
            else
            {
                Vector3 flatNormal = new(normal.X, 0f, normal.Z);
                if (flatNormal.LengthSquared() > 0.0001f)
                {
                    flatNormal = flatNormal.Normalized();
                    float into = _ai002State.VelocityPx.X * flatNormal.X +
                        _ai002State.VelocityPx.Z * flatNormal.Z;
                    if (into < 0f)
                    {
                        _ai002State.VelocityPx.X -= into * flatNormal.X;
                        _ai002State.VelocityPx.Z -= into * flatNormal.Z;
                        _ai002PrevCollideX = true;
                    }
                }
            }
        }
        _ai002OldPreCollisionVelocityPx = preCollisionVelocity;
    }

    public void ResetAi002StateForTest()
    {
        _ai002State = default;
        _ai002State.Heading = new Vector3(-1f, 0f, 0f);
        _ai002State.FacingSign = -1;
        _ai002State.DirectionY = 1;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceAi002Target(ref _ai002State, (targetCenter - GlobalPosition) / Ai002Pixel);
        }
        _ai002TickAccumulator = 0f;
        _ai002PrevCollideX = false;
        _ai002PrevCollideY = false;
        _ai002OldPreCollisionVelocityPx = Vector3.Zero;
    }

    public void SetAi002PigronStateForTest(float ai0, float ai1)
    {
        _ai002State.Ai0 = ai0;
        _ai002State.Ai1 = ai1;
        _ai002State.NoTileCollide = ai1 > 0f;
    }

    public void SetAi002VelocityForTest(Vector3 velocityPx) =>
        _ai002State.VelocityPx = velocityPx;

    public void SetAi002HeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.0001f) return;
        _ai002State.Heading = flat.Normalized();
        _ai002State.FacingSign = x < 0f ? -1 : 1;
    }

    public void AdvanceAi002ForTest(int ticks)
    {
        if (!_ai002Active) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepAi002Tick(target);
            if (FinalizeAi002Despawn(target)) return;
        }
    }
}
