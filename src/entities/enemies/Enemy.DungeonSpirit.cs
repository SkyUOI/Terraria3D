using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 288 Dungeon Spirit (NPC.cs SetDefaults 10503-10516, aiStyle 56
/// block 27574-27594). noGravity/noTileCollide flyer: each tick the desired
/// velocity is the normalized direction to the player center at 12 px/tick and
/// velocity = (velocity * 100 + desired) / 101, giving smooth homing; rotation
/// is atan2(dy, dx) - pi/2.
/// </summary>
public partial class Enemy
{
    public const float DungeonSpiritPixel = 0.03125f;
    public const float DungeonSpiritMaxSpeedPx = 12f;
    public const float DungeonSpiritVelocityWeight = 100f;
    public const float DungeonSpiritSmoothingDivisor = 101f;

    public struct DungeonSpiritState
    {
        public Vector3 VelocityPx;   // Godot X/Y-up/Z pixels per tick
        public float RotationRadians;
    }

    private bool _dungeonSpiritActive;
    private DungeonSpiritState _dungeonSpiritState;
    private float _dungeonSpiritTickAccumulator;

    public bool IsDungeonSpirit => _dungeonSpiritActive;
    public Vector3 DungeonSpiritVelocityPx => _dungeonSpiritState.VelocityPx;
    public float DungeonSpiritRotationRadians => _dungeonSpiritState.RotationRadians;

    private void ConfigureDungeonSpirit()
    {
        _dungeonSpiritActive = TypeId == "DungeonSpirit";
        if (!_dungeonSpiritActive) return;
        _dungeonSpiritState = default;
        _dungeonSpiritTickAccumulator = 0f;
        IsFlying = true;
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_056 Dungeon Spirit homing tick.</summary>
    public static DungeonSpiritState StepDungeonSpiritState(DungeonSpiritState state,
        Vector3 toTargetPx)
    {
        float distance = toTargetPx.Length();
        Vector3 desired = distance > 0.0001f
            ? toTargetPx / distance * DungeonSpiritMaxSpeedPx
            : Vector3.Zero;
        state.VelocityPx = (state.VelocityPx * DungeonSpiritVelocityWeight + desired) /
            DungeonSpiritSmoothingDivisor;
        // Vanilla Terraria Y-down atan2(dy, dx) - pi/2 converted to Godot Y-up.
        state.RotationRadians = Mathf.Atan2(-toTargetPx.Y, toTargetPx.X) - Mathf.Pi / 2f;
        return state;
    }

    private void TickDungeonSpirit(float dt)
    {
        if (!_dungeonSpiritActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        _dungeonSpiritTickAccumulator += dt * 60f;
        int steps = (int)_dungeonSpiritTickAccumulator;
        if (steps <= 0) return;
        _dungeonSpiritTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepDungeonSpiritTick(target);
        }
    }

    private void StepDungeonSpiritTick(Player target)
    {
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.8f;
        Vector3 toTargetPx = (targetCenter - GlobalPosition) / DungeonSpiritPixel;
        _dungeonSpiritState = StepDungeonSpiritState(_dungeonSpiritState, toTargetPx);
        // Vanilla noTileCollide: direct per-tick position integration.
        GlobalPosition += _dungeonSpiritState.VelocityPx * DungeonSpiritPixel;
    }

    public void ResetDungeonSpiritStateForTest()
    {
        _dungeonSpiritState = default;
        _dungeonSpiritTickAccumulator = 0f;
    }

    public void SetDungeonSpiritVelocityForTest(Vector3 velocityPx) =>
        _dungeonSpiritState.VelocityPx = velocityPx;

    public void AdvanceDungeonSpiritForTest(int ticks)
    {
        if (!_dungeonSpiritActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target)) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepDungeonSpiritTick(target);
        }
    }
}
