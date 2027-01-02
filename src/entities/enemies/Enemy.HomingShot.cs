using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 25 Burning Sphere, 33 Water Sphere, 30 Chaos Ball and 665 Chaos Ball
/// (Tim) use aiStyle 9 (NPC.cs 18220-18460). They ignore gravity and tiles, acquire
/// the player once, then fly in a straight line at 5 px/tick (Burning Sphere) or
/// 6 px/tick (the rest) while spinning at 0.4 rad/tick.
/// </summary>
public partial class Enemy
{
    public const float HomingShotPixel = 0.03125f;
    public const float BurningSphereSpeedPxPerTick = 5f;
    public const float HomingShotDefaultSpeedPxPerTick = 6f;
    public const float HomingShotSpinRadiansPerTick = 0.4f;

    private bool _homingShotActive;
    private bool _homingShotAimed;
    private float _homingShotSpeedPxPerTick = HomingShotDefaultSpeedPxPerTick;
    private float _homingShotTickAccumulator;
    private Vector3 _homingShotVelocityPxPerTick;
    private int _homingShotDirection = 1;
    private float _homingShotRotationRadians;

    public bool IsHomingShot => _homingShotActive;
    public bool HomingShotAimed => _homingShotAimed;
    public float HomingShotSpeedPxPerTick => _homingShotSpeedPxPerTick;
    public Vector3 HomingShotVelocityPxPerTick => _homingShotVelocityPxPerTick;
    public float HomingShotRotationRadians => _homingShotRotationRadians;

    private void ConfigureHomingShot()
    {
        _homingShotActive = true;
        _homingShotAimed = false;
        _homingShotSpeedPxPerTick = TypeId == "BurningSphere"
            ? BurningSphereSpeedPxPerTick
            : HomingShotDefaultSpeedPxPerTick;
        _homingShotTickAccumulator = 0f;
        _homingShotVelocityPxPerTick = Vector3.Zero;
        _homingShotDirection = 1;
        _homingShotRotationRadians = 0f;
        IsFlying = true;
        // Vanilla NPC.SetDefaults cases 25/30/33/665: noGravity + noTileCollide.
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>Vanilla AI_009 target acquisition: constant speed toward target center.</summary>
    public static Vector3 AimHomingShotVelocity(Vector3 toTargetPx, float speedPxPerTick)
    {
        float distance = toTargetPx.Length();
        if (distance <= 0.0001f || speedPxPerTick <= 0f)
            return Vector3.Zero;
        return toTargetPx / distance * speedPxPerTick;
    }

    private void TickHomingShot(float dt)
    {
        if (!_homingShotActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead)
        {
            _homingShotAimed = false;
            return;
        }
        _homingShotTickAccumulator += dt * 60f;
        int steps = (int)_homingShotTickAccumulator;
        if (steps <= 0) return;
        _homingShotTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepHomingShotTick(target);
        }
    }

    private void StepHomingShotTick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 center = GlobalPosition + Vector3.Up * 0.5f;
        if (!_homingShotAimed)
        {
            Vector3 toTargetPx = (targetCenter - center) / HomingShotPixel;
            _homingShotVelocityPxPerTick = AimHomingShotVelocity(toTargetPx, _homingShotSpeedPxPerTick);
            _homingShotDirection = toTargetPx.X < 0f ? -1 : 1;
            _homingShotAimed = true;
        }

        // Vanilla AI_009 applies position += velocity every tick; with noTileCollide it
        // passes straight through terrain, and the velocity is never recomputed after
        // the initial target acquisition.
        GlobalPosition += _homingShotVelocityPxPerTick * HomingShotPixel;
        _homingShotRotationRadians += HomingShotSpinRadiansPerTick * _homingShotDirection;
        // Vanilla AI_009 line 18322: EncourageDespawn(100) every tick.
        EncourageAiDespawn(100);
        StepAiDespawnClock(target);
    }

    public void ResetHomingShotStateForTest()
    {
        _homingShotAimed = false;
        _homingShotTickAccumulator = 0f;
        _homingShotVelocityPxPerTick = Vector3.Zero;
        _homingShotDirection = 1;
        _homingShotRotationRadians = 0f;
    }

    public void AdvanceHomingShotForTest(int ticks)
    {
        if (!_homingShotActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepHomingShotTick(target);
        }
    }
}
