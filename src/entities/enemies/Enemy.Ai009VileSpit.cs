using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 112 Vile Spit and NPC 666 Vile Spit (Eater of Worlds) AI_009
/// branch (NPC.cs 18220-18410, 42551-43095 spawn source). noGravity/noTileCollide
/// projectile NPC with 1 HP, 65 contact damage: acquires the player once when it
/// has no target and launches straight toward player center at 7 px/tick;
/// ai[0] increments and caps at 3, with ai[0] == 2 applying an extra
/// position += velocity step that tick; rotation += 0.4 * direction each tick;
/// entering a solid tile kills it (StrikeNPCNoInteraction 9999).
/// 2D X maps to 3D horizontal X/Z and Y to Godot Y-up.
/// </summary>
public partial class Enemy
{
    public const float VileSpitPixel = 0.03125f;
    public const float VileSpitSpeedPxPerTick = 7f;
    public const float VileSpitSpinRadiansPerTick = 0.4f;
    public const float VileSpitExtraStepAi0 = 2f;
    public const float VileSpitMaxAi0 = 3f;

    public struct VileSpitState
    {
        public float Ai0;
        public Vector3 VelocityPx; // Godot X/Y-up/Z pixels/tick
        public int Direction;
        public float Rotation;
        public bool Aimed;
        public bool ExtraStep;
    }

    public struct VileSpitStepContext
    {
        public Vector3 SelfCenterPx;
        public Vector3 TargetCenterPx;
        public bool TargetAvailable;
    }

    private bool _vileSpitActive;
    private VileSpitState _vileSpitState;
    private float _vileSpitTickAccumulator;

    public bool IsVileSpitAi009 => _vileSpitActive;
    public bool VileSpitAimed => _vileSpitState.Aimed;
    public float VileSpitAi0 => _vileSpitState.Ai0;
    public Vector3 VileSpitVelocityPxPerTick => _vileSpitState.VelocityPx;
    public int VileSpitDirection => _vileSpitState.Direction;
    public float VileSpitRotationRadians => _vileSpitState.Rotation;
    public int VileSpitExtraSteps { get; private set; }
    public int VileSpitSolidKills { get; private set; }

    private void ConfigureAi009VileSpit()
    {
        _vileSpitActive = TypeId is "VileSpit" or "VileSpitEaterOfWorlds";
        if (!_vileSpitActive) return;
        _vileSpitState = new VileSpitState { Direction = 1 };
        _vileSpitTickAccumulator = 0f;
        VileSpitExtraSteps = 0;
        VileSpitSolidKills = 0;
        IsFlying = true;
        CollisionMask = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_009 tick for Vile Spit (pure aiming/ai[0]/rotation).</summary>
    public static VileSpitState StepVileSpitState(VileSpitState state,
        VileSpitStepContext ctx)
    {
        state.ExtraStep = false;
        if (!state.Aimed && ctx.TargetAvailable)
        {
            Vector3 delta = ctx.TargetCenterPx - ctx.SelfCenterPx;
            float distance = delta.Length();
            state.VelocityPx = distance > 0.0001f
                ? delta / distance * VileSpitSpeedPxPerTick
                : Vector3.Zero;
            state.Direction = delta.X < 0f ? -1 : 1;
            state.Aimed = true;
        }
        state.Ai0 = Mathf.Min(state.Ai0 + 1f, VileSpitMaxAi0);
        if (Mathf.Abs(state.Ai0 - VileSpitExtraStepAi0) < 0.0001f)
            state.ExtraStep = true;
        state.Rotation += VileSpitSpinRadiansPerTick * state.Direction;
        return state;
    }

    private void TickAi009VileSpit(float dt)
    {
        if (!_vileSpitActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target != null && !GodotObject.IsInstanceValid(target))
            target = null;
        _vileSpitTickAccumulator += dt * 60f;
        int steps = (int)_vileSpitTickAccumulator;
        if (steps <= 0) return;
        _vileSpitTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepVileSpitRuntimeTick(target);
            if (IsQueuedForDeletion() || !IsInsideTree()) return;
        }
    }

    private void StepVileSpitRuntimeTick(Player? target)
    {
        bool targetAvailable = target != null && GodotObject.IsInstanceValid(target) &&
            !target.IsDead;
        Vector3 targetCenter = targetAvailable && target != null
            ? target.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition;
        var ctx = new VileSpitStepContext
        {
            SelfCenterPx = GlobalPosition / VileSpitPixel,
            TargetCenterPx = targetCenter / VileSpitPixel,
            TargetAvailable = targetAvailable,
        };
        _vileSpitState = StepVileSpitState(_vileSpitState, ctx);
        if (_vileSpitState.ExtraStep)
        {
            GlobalPosition += _vileSpitState.VelocityPx * VileSpitPixel;
            VileSpitExtraSteps++;
        }
        if (VileSpitSolidAt(GlobalPosition))
        {
            VileSpitSolidKills++;
            QueueFree();
            return;
        }
        GlobalPosition += _vileSpitState.VelocityPx * VileSpitPixel;
    }

    private bool VileSpitSolidAt(Vector3 position)
    {
        var main = Player?.MainScene;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3I cell = FluidSystem.WorldToCell(position);
        return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
    }

    public void ResetVileSpitStateForTest()
    {
        _vileSpitState = new VileSpitState { Direction = 1 };
        _vileSpitTickAccumulator = 0f;
        VileSpitExtraSteps = 0;
        VileSpitSolidKills = 0;
    }

    public void SetVileSpitStateForTest(float ai0, Vector3 velocityPx, int direction,
        bool aimed)
    {
        _vileSpitState = new VileSpitState
        {
            Ai0 = ai0,
            VelocityPx = velocityPx,
            Direction = direction == 0 ? 1 : direction,
            Aimed = aimed,
        };
        _vileSpitTickAccumulator = 0f;
    }

    public void AdvanceVileSpitForTest(int ticks)
    {
        if (!_vileSpitActive) return;
        Player? target = Player;
        if (target != null && !GodotObject.IsInstanceValid(target))
            target = null;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepVileSpitRuntimeTick(target);
            if (IsQueuedForDeletion() || !IsInsideTree()) return;
        }
    }
}
