using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 417 Solar Sroller AI_039 runtime (NPC.cs 12946-12958 SetDefaults,
/// 24577-25006 AI_039 type 417 branches): walking 400-tick charge counter,
/// 30-tick windup into a 32px-tall rolling state 6 with random ai[2] 2..4,
/// 16/10 px/tick aim (12px blind lift), overlap 0.9 damping, 1200-tick roll
/// limit, rotation clamp, and 1.8x/1.4x contact damage + 2x defense.
/// The pure state machine lives in Enemy.StepTortoiseState(..., isSolarSroller:true).
/// </summary>
public partial class LunarEnemy
{
    private bool _lunarAi039Active;
    private Enemy.TortoiseState _lunarAi039State;
    private float _lunarAi039Accumulator;
    private bool _lunarAi039JustHit;
    private bool _lunarAi039WallHitNext;
    private int _lunarAi039BaseContactDamage;
    private int _lunarAi039BaseDefense;

    public bool IsLunarAi039 => _lunarAi039Active;
    public float LunarAi039StateNumber => _lunarAi039State.State;
    public float LunarAi039Timer => _lunarAi039State.Timer;
    public float LunarAi039Spin => _lunarAi039State.Spin;
    public Vector3 LunarAi039VelocityPx => _lunarAi039State.VelocityPx;
    public Vector3 LunarAi039Heading => _lunarAi039State.Heading;
    public int LunarAi039FacingSign => _lunarAi039State.FacingSign;
    public int LunarAi039DirectionY => _lunarAi039State.DirectionY;
    public float LunarAi039RotationRadians => _lunarAi039State.RotationRadians;
    public bool LunarAi039Grounded => _lunarAi039State.Grounded;

    private Main? LunarAi039Main => GetTree()?.CurrentScene as Main;

    private void ConfigureLunarAi039()
    {
        _lunarAi039Active = TypeId == "SolarSroller";
        if (!_lunarAi039Active) return;
        CollisionMask = 1;
        CollisionLayer = 1;
        IsFlying = false;
        _lunarAi039BaseContactDamage = ContactDamage;
        _lunarAi039BaseDefense = Health?.Defense ?? 0;
        if (EntityRegistry.Exists(TypeId))
        {
            var data = EntityRegistry.Get(TypeId);
            _lunarAi039BaseContactDamage = data.ContactDamage;
            _lunarAi039BaseDefense = data.Defense;
        }
        _lunarAi039State = default;
        _lunarAi039State.State = 0f;
        _lunarAi039State.Timer = 0f;
        _lunarAi039State.Spin = 0f;
        _lunarAi039State.Heading = new Vector3(-1f, 0f, 0f);
        _lunarAi039State.FacingSign = -1;
        _lunarAi039State.DirectionY = 1;
        _lunarAi039State.Grounded = true;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 toTargetPx = (targetCenter - GlobalPosition) / Enemy.TortoisePixel;
            FaceLunarAi039Target(ref _lunarAi039State, toTargetPx);
        }
        _lunarAi039Accumulator = 0f;
        _lunarAi039JustHit = false;
        _lunarAi039WallHitNext = false;
    }

    private static void FaceLunarAi039Target(ref Enemy.TortoiseState state, Vector3 toTargetPx)
    {
        Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (horizontal.LengthSquared() > 0.0001f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        state.FacingSign = toTargetPx.X < 0f ? -1 : 1;
        state.DirectionY = toTargetPx.Y < 0f ? 1 : -1;
    }

    private bool TryTickLunarAi039(float dt)
    {
        if (!_lunarAi039Active || IsDead) return false;
        if (dt <= 0f) return true;
        var target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
            return true;
        _lunarAi039Accumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_lunarAi039Accumulator);
        if (steps <= 0) return true;
        _lunarAi039Accumulator -= steps;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return true;
            bool justHit = _lunarAi039JustHit && i == 0;
            if (i == 0) _lunarAi039JustHit = false;
            StepLunarAi039RuntimeTick(target, justHit);
        }
        return true;
    }

    private float LunarAi039ColliderHalfHeight()
    {
        if (HitCollider?.Shape is SphereShape3D sphere)
            return sphere.Radius;
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return capsule.Height * 0.5f;
        if (HitCollider?.Shape is BoxShape3D box)
            return box.Size.Y * 0.5f;
        return 0.95f;
    }

    private bool ProbeLunarAi039Grounded()
    {
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        float halfHeight = LunarAi039ColliderHalfHeight();
        Vector3 origin = GlobalPosition + Vector3.Down * (halfHeight - 0.08f);
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            origin, origin + Vector3.Down * 0.16f, uint.MaxValue, exclude));
        return hit.Count > 0 && hit["collider"].AsGodotObject() is not Entity;
    }

    private bool LunarAi039CliffAhead(Vector3 heading)
    {
        Vector3 flat = new(heading.X, 0f, heading.Z);
        if (flat.LengthSquared() < 0.0001f) return false;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space == null) return false;
        flat = flat.Normalized();
        float halfHeight = LunarAi039ColliderHalfHeight();
        Vector3 start = GlobalPosition + Vector3.Down * (halfHeight - 0.1f) +
            flat * (3f * Constants.BlockSize);
        Vector3 end = start + Vector3.Down * (4f * Constants.BlockSize);
        var exclude = new Godot.Collections.Array<Rid> { GetRid() };
        var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
            start, end, uint.MaxValue, exclude));
        if (hit.Count == 0) return true;
        return hit["collider"].AsGodotObject() is Entity;
    }

    private bool LunarAi039InWater()
    {
        var fluids = LunarAi039Main?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) == FluidType.Water) return true;
        float halfHeightPx = _lunarAi039State.State == 6f
            ? Enemy.TortoiseSolarSrollerRollHalfHeightPx
            : Enemy.TortoiseSolarSrollerHalfHeightPx;
        return fluids.GetFluidAt(GlobalPosition -
            Vector3.Up * (halfHeightPx * 0.8f * Enemy.TortoisePixel)) == FluidType.Water;
    }

    private bool LunarAi039CanHit(Vector3 from, Vector3 to)
    {
        var terrain = LunarAi039Main?.Terrain;
        if (terrain == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.35f) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        float castDist = Mathf.Max(0.05f, dist - Constants.BlockSize * 0.55f);
        using var hit = tool.Raycast(from, delta / dist, castDist);
        return hit == null;
    }

    private static bool LunarAi039OverlapsPlayer(Vector3 toTargetPx, bool rolledUp)
    {
        float halfHeight = rolledUp
            ? Enemy.TortoiseSolarSrollerRollHalfHeightPx
            : Enemy.TortoiseSolarSrollerHalfHeightPx;
        const float halfWidth = Enemy.TortoiseHalfWidthPx;
        float horizontalReach = halfWidth + Enemy.TortoisePlayerHalfWidthPx;
        if (Mathf.Abs(toTargetPx.X) >= horizontalReach) return false;
        if (Mathf.Abs(toTargetPx.Z) >= horizontalReach) return false;
        return toTargetPx.Y < halfHeight + Enemy.TortoisePlayerHalfHeightPx;
    }

    private void ApplyLunarAi039CombatStats(float preStepState,
        string difficulty)
    {
        bool expert = difficulty is "Expert" or "Master" or "Legendary";
        if (preStepState == 0f)
        {
            ContactDamage = _lunarAi039BaseContactDamage;
            if (Health != null)
            {
                Health.Defense = _lunarAi039BaseDefense;
                float vanillaResist = Enemy.TortoiseScaledKnockbackResist(
                    0.3f, difficulty);
                Health.KnockbackResistance = 1f - vanillaResist;
            }
        }
        else if (preStepState == 3f)
        {
            ContactDamage = Enemy.TortoiseChargeContactDamage(
                _lunarAi039BaseContactDamage, isShelly: false, expert);
            if (Health != null) Health.Defense = _lunarAi039BaseDefense * 2;
        }
        else if (preStepState == 6f)
        {
            ContactDamage = Enemy.TortoiseRollContactDamage(
                _lunarAi039BaseContactDamage, expert);
            if (Health != null)
            {
                Health.Defense = _lunarAi039BaseDefense * 2;
                Health.KnockbackResistance = 1f; // vanilla knockBackResist = 0
            }
        }
    }

    private void StepLunarAi039RuntimeTick(Player target, bool justHit)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / Enemy.TortoisePixel;
        bool wet = LunarAi039InWater();
        bool canHit = LunarAi039CanHit(GlobalPosition, targetCenter);
        bool grounded = ProbeLunarAi039Grounded();
        bool overlap = LunarAi039OverlapsPlayer(toTargetPx, _lunarAi039State.State == 6f);
        string difficulty = LunarAi039Main?.WorldDifficulty ?? "Classic";
        bool expert = difficulty is "Expert" or "Master" or "Legendary";

        float preStepState = _lunarAi039State.State;
        Vector3 effectiveHeading = _lunarAi039State.Heading;
        if (effectiveHeading.LengthSquared() < 0.0001f)
            effectiveHeading = new Vector3(toTargetPx.X, 0f, toTargetPx.Z);
        if (effectiveHeading.LengthSquared() < 0.0001f)
            effectiveHeading = new Vector3(_lunarAi039State.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        if (preStepState == 0f || justHit)
        {
            Vector3 horizontalVelocity = new(_lunarAi039State.VelocityPx.X, 0f,
                _lunarAi039State.VelocityPx.Z);
            if (horizontalVelocity.LengthSquared() > 0.0001f)
                effectiveHeading = horizontalVelocity;
        }
        if (effectiveHeading.LengthSquared() > 0.0001f)
            effectiveHeading = effectiveHeading.Normalized();
        if (!justHit && preStepState == 0f && _lunarAi039WallHitNext)
            effectiveHeading = -effectiveHeading;
        bool cliffAhead = LunarAi039CliffAhead(effectiveHeading);
        bool wallHit = _lunarAi039WallHitNext;
        _lunarAi039WallHitNext = false;

        Enemy.TortoiseState next = Enemy.StepTortoiseState(
            _lunarAi039State, toTargetPx,
            isShelly: false, canHit: canHit, wet: wet, expert: expert,
            justHit: justHit, wallHit: wallHit, cliffAhead: cliffAhead,
            grounded: grounded, overlapPlayer: overlap,
            isSolarSroller: true,
            nextInt: (min, maxExclusive) => maxExclusive <= min
                ? min
                : GD.RandRange(min, maxExclusive - 1));
        _lunarAi039State = next;
        bool rolledUp = _lunarAi039State.State == 6f;
        bool wasRolled = preStepState == 6f;
        if (!wasRolled && rolledUp)
            GlobalPosition += Vector3.Down * (10f * Enemy.TortoisePixel);
        else if (wasRolled && !rolledUp)
            GlobalPosition += Vector3.Up * (10f * Enemy.TortoisePixel);
        ApplyLunarAi039CombatStats(preStepState, difficulty);
        _model3d?.SetRollRadians(-_lunarAi039State.RotationRadians);

        Vector3 motion = _lunarAi039State.VelocityPx * Enemy.TortoisePixel;
        var collision = MoveAndCollide(motion);
        if (collision == null) return;
        Vector3 normal = collision.GetNormal();
        if (normal.Y > 0.5f)
        {
            if (_lunarAi039State.VelocityPx.Y < 0f)
                _lunarAi039State.VelocityPx.Y = 0f;
        }
        else if (normal.Y < -0.5f)
        {
            if (_lunarAi039State.VelocityPx.Y > 0f)
                _lunarAi039State.VelocityPx.Y = 0f;
        }
        else
        {
            Vector3 flatNormal = new(normal.X, 0f, normal.Z);
            if (flatNormal.LengthSquared() > 0.0001f)
            {
                flatNormal = flatNormal.Normalized();
                float into = _lunarAi039State.VelocityPx.X * flatNormal.X +
                    _lunarAi039State.VelocityPx.Z * flatNormal.Z;
                if (into < 0f)
                {
                    _lunarAi039State.VelocityPx.X -= into * flatNormal.X;
                    _lunarAi039State.VelocityPx.Z -= into * flatNormal.Z;
                    _lunarAi039WallHitNext = true;
                }
            }
        }
    }

    public void ResetLunarAi039StateForTest()
    {
        _lunarAi039State = default;
        _lunarAi039State.State = 0f;
        _lunarAi039State.Heading = new Vector3(-1f, 0f, 0f);
        _lunarAi039State.FacingSign = -1;
        _lunarAi039State.DirectionY = 1;
        if (Player != null && GodotObject.IsInstanceValid(Player))
        {
            Vector3 targetCenter = Player.GlobalPosition + Vector3.Up * 0.8f;
            FaceLunarAi039Target(ref _lunarAi039State, (targetCenter - GlobalPosition) / Enemy.TortoisePixel);
        }
        _lunarAi039Accumulator = 0f;
        _lunarAi039JustHit = false;
        _lunarAi039WallHitNext = false;
        _model3d?.SetRollRadians(0f);
    }

    public void SetLunarAi039StateForTest(float state, float timer, float spin)
    {
        _lunarAi039State.State = state;
        _lunarAi039State.Timer = timer;
        _lunarAi039State.Spin = spin;
    }

    public void SetLunarAi039VelocityForTest(Vector3 velocityPx) =>
        _lunarAi039State.VelocityPx = velocityPx;

    public void SetLunarAi039HeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.0001f) return;
        _lunarAi039State.Heading = flat.Normalized();
        _lunarAi039State.FacingSign = x < 0f ? -1 : 1;
    }

    public void AdvanceLunarAi039ForTest(int ticks)
    {
        if (!_lunarAi039Active) return;
        var target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepLunarAi039RuntimeTick(target, false);
        }
        _lunarAi039WallHitNext = false;
    }
}
