using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 82 Wraith (NPC.cs SetDefaults 7826-7849: 160 HP / 16 DEF /
/// 65 DMG / 24x44 / aiStyle 22 / noGravity / noTileCollide /
/// knockBackResist .7 / alpha 100; AI_022 block 20880-21338) ported onto
/// WraithEnemy using the shared pure Enemy.StepAi022State with
/// Ai022Kind.Wraith: anchor ai[0]/ai[1] ±16x±40 px cycle 0..60 -> -200,
/// negative-cycle retreat facing away, default 2 px/tick horizontal and
/// 1.5 px/tick vertical steering, 3-tile ahead ground/liquid probe, fall
/// 0.1 cap 3, ground lift 0.1, up cap 4, hit cycle reset + knockback fold
/// and direct noTileCollide movement.
/// </summary>
public partial class WraithEnemy : Entity
{
    public const int WraithNpcId = 82;
    public const float WraithBaseKnockbackResist = 0.7f;
    public const float WraithAlpha = 100f;
    public const float WraithHalfHeightPx = 22f;
    public const int WraithGroundScanTiles = 3;
    public const int WraithPlayerHalfHeightPx = 21;
    public const float WraithPixel = Enemy.Ai022Pixel;

    private float _clock;
    private EnemyModel3D? _model3d;
    private bool _wraithAi022Active;
    private Enemy.Ai022State _wraithState;
    private float _wraithAccumulator;
    private bool _wraithJustHit;

    public static float ResolveWraithKnockbackResist(string? difficulty)
    {
        float difficultyMult = difficulty switch
        {
            "Expert" => 0.9f,
            "Master" or "Legendary" => 0.8f,
            _ => 1f,
        };
        return WraithBaseKnockbackResist * difficultyMult;
    }

    public bool IsWraithAi022 => _wraithAi022Active;
    public float WraithAi022Cycle => _wraithState.Cycle;
    public Vector3 WraithAi022Anchor => _wraithState.Anchor;
    public bool WraithAi022NoSolidAhead => _wraithState.NoSolidAhead;
    public bool WraithAi022ImmediateSolidAhead =>
        _wraithState.ImmediateSolidAhead;
    public bool WraithAi022Idle => _wraithState.IdleFlag31;
    public bool WraithAi022Flag30 => _wraithState.Flag30;
    public Vector3 WraithAi022VelocityPx => _wraithState.VelocityPx;
    public Vector3 WraithAi022Heading => _wraithState.Heading;
    public int WraithAi022FacingSign => _wraithState.FacingSign;
    public int WraithAi022DirectionY => _wraithState.DirectionY;

    public override void _Ready()
    {
        if (Health == null)
        {
            Health = new components.HealthComponent { Name = "Health" };
            AddChild(Health);
        }
        base._Ready();
        AddToGroup("enemy");
        AddToGroup("wraith");
        _model3d = EnemyModel3D.TryAttach(this,
            string.IsNullOrEmpty(TypeId) ? "Wraith" : TypeId);
        ConfigureWraithAi022();
    }

    private void ConfigureWraithAi022()
    {
        _wraithAi022Active = true;
        IsFlying = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        var main = GetTree()?.CurrentScene as Main;
        if (Health != null)
        {
            // Repository Health.KnockbackResistance is inverted: 1 - vanilla
            // knockBackResist (.7 scaled by difficulty).
            float resist = ResolveWraithKnockbackResist(
                main?.WorldDifficulty);
            Health.KnockbackResistance = 1f - resist;
        }
        _wraithState = default;
        _wraithState.Anchor = GlobalPosition;
        _wraithState.Heading = new Vector3(-1f, 0f, 0f);
        _wraithState.FacingSign = -1;
        _wraithState.DirectionY = 1;
        _wraithState.Opacity = 1f;
        _wraithAccumulator = 0f;
        _wraithJustHit = false;
        Player? target = Player;
        if (target != null && GodotObject.IsInstanceValid(target))
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 toTargetPx = (targetCenter - GlobalPosition) / WraithPixel;
            FaceWraithTarget(ref _wraithState, toTargetPx);
        }
        _clock = 0f;
    }

    private static void FaceWraithTarget(ref Enemy.Ai022State state,
        Vector3 toTargetPx)
    {
        Vector3 horizontal = new(toTargetPx.X, 0f, toTargetPx.Z);
        if (horizontal.LengthSquared() > 0.0001f)
            state.Heading = horizontal.Normalized();
        else if (state.Heading.LengthSquared() < 0.0001f)
            state.Heading = new Vector3(
                state.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        state.FacingSign = toTargetPx.X < 0f ? -1 : 1;
        state.DirectionY = toTargetPx.Y > 0f ? -1 : 1;
    }

    private static Vector3 WraithHorizontal(Vector3 value) =>
        new(value.X, 0f, value.Z);

    public override void OnDamage(int amount, Vector3 knockbackDir,
        float knockbackForce)
    {
        if (_wraithAi022Active)
        {
            float scale = Enemy.Ai022Pixel * 60f;
            _wraithState.VelocityPx += Velocity / scale;
            _wraithState.Cycle = 0f;
            _wraithJustHit = true;
            Velocity = Vector3.Zero;
        }
        base.OnDamage(amount, knockbackDir, knockbackForce);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!TickEntityBaseStatus((float)delta)) return;
        float dt = (float)delta;
        _clock += dt;
        if (!_wraithAi022Active || IsDead)
        {
            _model3d?.Update(dt);
            return;
        }
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) ||
            target.IsDead)
        {
            Velocity = Vector3.Zero;
            _model3d?.Update(dt);
            return;
        }
        TickWraithAi022(dt, target);
        Velocity = Vector3.Zero;
        _model3d?.Update(dt);
    }

    private void TickWraithAi022(float dt, Player target)
    {
        if (dt <= 0f) return;
        _wraithAccumulator += dt * 60f;
        int steps = Mathf.Min(8, (int)_wraithAccumulator);
        if (steps <= 0) return;
        _wraithAccumulator -= steps;
        bool justHit = _wraithJustHit;
        _wraithJustHit = false;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepWraithAi022RuntimeTick(target, justHit && i == 0);
        }
    }

    private bool ProbeWraithGround(Vector3 toTargetPx,
        out bool solidAheadInRange, out bool immediateSolidAhead)
    {
        solidAheadInRange = false;
        immediateSolidAhead = false;
        if (toTargetPx.Y <=
            -(WraithHalfHeightPx + WraithPlayerHalfHeightPx))
            return false;
        Vector3 aheadDir = WraithHorizontal(_wraithState.Heading);
        if (aheadDir.LengthSquared() < 0.0001f)
            aheadDir = new Vector3(
                _wraithState.FacingSign < 0 ? -1f : 1f, 0f, 0f);
        aheadDir = aheadDir.Normalized();
        float feetOffset = WraithHalfHeightPx * WraithPixel - 0.05f;
        Vector3 start = GlobalPosition - Vector3.Up * feetOffset +
            aheadDir * (2f * Constants.BlockSize);
        var fluids = (GetTree()?.CurrentScene as Main)?.FluidSystem;
        if (fluids != null)
        {
            for (int i = 0; i < WraithGroundScanTiles; i++)
            {
                Vector3 sample = start - Vector3.Up * (i * Constants.BlockSize);
                if (fluids.GetFluidAt(sample) == FluidType.None) continue;
                solidAheadInRange = true;
                if (i <= 1)
                    immediateSolidAhead = true;
                break;
            }
        }
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var exclude = new Godot.Collections.Array<Rid> { GetRid() };
            var hit = space.IntersectRay(PhysicsRayQueryParameters3D.Create(
                start, start + Vector3.Down *
                    (WraithGroundScanTiles * Constants.BlockSize),
                1, exclude));
            if (hit.Count > 0 &&
                hit["collider"].AsGodotObject() is not Entity)
            {
                solidAheadInRange = true;
                float hitDistance = start.DistanceTo(
                    (Vector3)hit["position"]);
                if (hitDistance <= 2f * Constants.BlockSize + 0.1f)
                    immediateSolidAhead = true;
            }
        }
        return solidAheadInRange;
    }

    private void StepWraithAi022RuntimeTick(Player target, bool justHit)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / WraithPixel;
        Vector3 anchorDeltaPx =
            (GlobalPosition - _wraithState.Anchor) / WraithPixel;
        ProbeWraithGround(toTargetPx, out bool solidAhead,
            out bool immediateSolid);
        int randomSign = GD.RandRange(-1, 1);
        _wraithState = Enemy.StepAi022State(_wraithState, toTargetPx,
            anchorDeltaPx, Enemy.Ai022Kind.Wraith, eclipseActive: false,
            wet: false, collideX: false, collideY: false,
            oldVelocityBeforeCollisionPx: Vector3.Zero,
            solidAheadInRange: solidAhead,
            immediateSolidAhead: immediateSolid,
            idleRandomSign: randomSign, ghostFarOrDead: false,
            justHit: justHit, canHitTarget: true, firingRange: true,
            overheadSolid: false, ichorThresholdRoll: 0);
        if (_wraithState.ResetAnchorThisTick)
            _wraithState.Anchor = GlobalPosition;
        if (_wraithState.Finished) return;
        // Vanilla 82 noTileCollide=true: direct position integration, no
        // terrain collision response.
        GlobalPosition += _wraithState.VelocityPx * WraithPixel;
    }

    public void ResetWraithAi022StateForTest()
    {
        _wraithState = default;
        _wraithState.Anchor = GlobalPosition;
        _wraithState.Heading = new Vector3(-1f, 0f, 0f);
        _wraithState.FacingSign = -1;
        _wraithState.DirectionY = 1;
        _wraithState.Opacity = 1f;
        _wraithAccumulator = 0f;
        _wraithJustHit = false;
        Player? target = Player;
        if (target != null && GodotObject.IsInstanceValid(target))
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
            Vector3 toTargetPx = (targetCenter - GlobalPosition) / WraithPixel;
            FaceWraithTarget(ref _wraithState, toTargetPx);
        }
    }

    public void SetWraithAi022CycleForTest(float cycle) =>
        _wraithState.Cycle = cycle;

    public void SetWraithAi022AnchorForTest(Vector3 worldAnchor) =>
        _wraithState.Anchor = worldAnchor;

    public void SetWraithAi022VelocityForTest(Vector3 velocityPx) =>
        _wraithState.VelocityPx = velocityPx;

    public void SetWraithAi022DirectionYForTest(int directionY) =>
        _wraithState.DirectionY = directionY == -1 ? -1 : 1;

    public void SetWraithAi022HeadingForTest(float x, float z)
    {
        Vector3 flat = new(x, 0f, z);
        if (flat.LengthSquared() < 0.0001f) return;
        _wraithState.Heading = flat.Normalized();
        _wraithState.FacingSign = x < 0f ? -1 : 1;
    }

    public void AdvanceWraithAi022ForTest(int ticks)
    {
        if (!_wraithAi022Active || IsDead) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target))
            return;
        bool justHit = _wraithJustHit;
        _wraithJustHit = false;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepWraithAi022RuntimeTick(target, justHit && i == 0);
        }
    }
}
