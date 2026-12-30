using System.Collections.Generic;
using Godot;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 195 Lost Girl (NPC.cs SetDefaults 9346-9358, aiStyle 42
/// 25409-25431, Transform 67647-67692). Stands still until the player is
/// within 200 px with line of sight, or until moved/jumped/fast-falling or
/// damaged; then ai[0] counts to 21 and transforms into NPC 196 Nymph while
/// preserving the current health ratio.
/// </summary>
public partial class Enemy
{
    public const float LostGirlPixel = 0.03125f;
    public const float LostGirlTriggerDistancePx = 200f;
    public const float LostGirlFastFallThresholdPx = 2f;
    public const float LostGirlTransformTicks = 21f;

    public struct LostGirlState
    {
        public float Ai0;
        public bool Transformed;
    }

    private bool _lostGirlActive;
    private LostGirlState _lostGirlState;
    private float _lostGirlTickAccumulator;
    private bool _lostGirlTransformed;

    public bool IsLostGirl => _lostGirlActive;
    public float LostGirlAi0 => _lostGirlState.Ai0;
    public bool LostGirlTransformed => _lostGirlTransformed;
    public int LostGirlTransformCount { get; private set; }

    private void ConfigureLostGirl()
    {
        _lostGirlActive = TypeId == "LostGirl";
        if (!_lostGirlActive) return;
        _lostGirlState = default;
        _lostGirlTickAccumulator = 0f;
        _lostGirlTransformed = false;
        LostGirlTransformCount = 0;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    /// <summary>One fixed 60 Hz AI_042 tick (pure; target collision and velocity flags supplied by runtime).</summary>
    public static LostGirlState StepLostGirlState(LostGirlState state, Vector3 toTargetPx,
        bool hasTarget, bool canHitTarget, bool movedOrJumped, bool damaged)
    {
        state.Transformed = false;
        if (state.Ai0 == 0f)
        {
            if (hasTarget && toTargetPx.Length() < LostGirlTriggerDistancePx && canHitTarget)
                state.Ai0 = 1f;
            if (movedOrJumped || damaged)
                state.Ai0 = 1f;
        }
        else
        {
            state.Ai0 += 1f;
            if (state.Ai0 >= LostGirlTransformTicks)
            {
                state.Ai0 = LostGirlTransformTicks;
                state.Transformed = true;
            }
        }
        return state;
    }

    private bool LostGirlCanHit(Vector3 from, Vector3 to)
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

    private void TickLostGirl(float dt)
    {
        if (!_lostGirlActive || IsDead || dt <= 0f) return;
        _lostGirlTickAccumulator += dt * 60f;
        int steps = (int)_lostGirlTickAccumulator;
        if (steps <= 0) return;
        _lostGirlTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLostGirlTick();
        }
    }

    private void StepLostGirlTick()
    {
        Player? target = Player;
        bool hasTarget = target != null && GodotObject.IsInstanceValid(target) && !target.IsDead;
        Vector3 toTargetPx = Vector3.Zero;
        bool canHit = false;
        if (hasTarget && target != null)
        {
            Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.85f;
            toTargetPx = (targetCenter - GlobalPosition) / LostGirlPixel;
            if (toTargetPx.Length() < LostGirlTriggerDistancePx)
                canHit = LostGirlCanHit(GlobalPosition, targetCenter);
        }
        float pxScale = LostGirlPixel * 60f;
        bool movedOrJumped = Mathf.Abs(Velocity.X) > 0.0001f ||
            Mathf.Abs(Velocity.Z) > 0.0001f ||
            Velocity.Y > 0.0001f ||
            Velocity.Y < -LostGirlFastFallThresholdPx * pxScale;
        bool damaged = Health != null && Health.CurrentHealth < Health.MaxHealth;

        _lostGirlState = StepLostGirlState(_lostGirlState, toTargetPx, hasTarget, canHit,
            movedOrJumped, damaged);
        Velocity = Vector3.Zero;
        if (_lostGirlState.Transformed)
            TryTransformLostGirlIntoNymph();
    }

    private bool TryTransformLostGirlIntoNymph()
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var spawner = main?.SpawnManager;
        if (spawner == null || main?.Network?.IsClient == true) return false;
        int oldHp = Mathf.Max(1, Health?.CurrentHealth ?? 1);
        int oldMax = Mathf.Max(1, Health?.MaxHealth ?? 1);
        var before = new HashSet<ulong>();
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
            if (node is Enemy existing)
                before.Add(existing.GetInstanceId());
        spawner.SpawnMinion("Nymph", GlobalPosition);
        Enemy? nymph = null;
        foreach (Node node in GetTree().GetNodesInGroup("enemy"))
        {
            if (node is Enemy candidate && candidate.TypeId == "Nymph" &&
                !before.Contains(candidate.GetInstanceId()))
            {
                nymph = candidate;
                break;
            }
        }
        if (nymph == null) return false;
        if (nymph.Health != null)
        {
            int newMax = Mathf.Max(1, nymph.Health.MaxHealth);
            int scaled = Mathf.Max(1, Mathf.RoundToInt(oldHp * (float)newMax / oldMax));
            nymph.Health.CurrentHealth = Mathf.Min(newMax, scaled);
        }
        _lostGirlTransformed = true;
        LostGirlTransformCount++;
        _lostGirlActive = false;
        QueueFree();
        return true;
    }

    public void ResetLostGirlStateForTest()
    {
        _lostGirlState = default;
        _lostGirlTickAccumulator = 0f;
        _lostGirlTransformed = false;
        LostGirlTransformCount = 0;
    }

    public void AdvanceLostGirlForTest(int ticks)
    {
        if (!_lostGirlActive || IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead || IsQueuedForDeletion()) return;
            StepLostGirlTick();
        }
    }
}
