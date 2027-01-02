using Godot;

namespace Terraria3D.entities.enemies;

/// <summary>Enemy-side runtime binding for the vanilla CheckActive despawn clock.</summary>
public partial class Enemy
{
    private readonly AiDespawnClock _aiDespawnClock = new();

    public int AiDespawnTimeLeft => _aiDespawnClock.TimeLeft;
    public bool AiDespawnEncouraged => _aiDespawnClock.DespawnEncouraged;
    public bool AiDespawnRemoved { get; private set; }

    public void EncourageAiDespawn(int despawnTime) => _aiDespawnClock.Encourage(despawnTime);

    public void DiscourageAiDespawn(int despawnTime) => _aiDespawnClock.Discourage(despawnTime);

    public void SetAiDespawnClockForTest(int timeLeft, bool encouraged)
    {
        _aiDespawnClock.SetState(timeLeft, encouraged);
        AiDespawnRemoved = false;
    }

    public void ResetAiDespawnClockForTest()
    {
        _aiDespawnClock.Reset();
        AiDespawnRemoved = false;
    }

    private Vector2 AiDespawnColliderHalfExtentsWorld()
    {
        if (HitCollider?.Shape is CapsuleShape3D capsule)
            return new Vector2(capsule.Radius, capsule.Height * 0.5f);
        if (HitCollider?.Shape is BoxShape3D box)
            return new Vector2(Mathf.Max(box.Size.X, box.Size.Z) * 0.5f, box.Size.Y * 0.5f);
        if (HitCollider?.Shape is SphereShape3D sphere)
            return new Vector2(sphere.Radius, sphere.Radius);
        return new Vector2(0.45f, 0.6f);
    }

    /// <summary>One fixed 60 Hz vanilla CheckActive tick; QueueFree on removal.</summary>
    protected bool StepAiDespawnClock(Player? target)
    {
        if (AiDespawnRemoved) return true;
        bool hasTarget = target != null && GodotObject.IsInstanceValid(target);
        Vector3 playerCenter = hasTarget
            ? target!.GlobalPosition + Vector3.Up * 0.8f
            : GlobalPosition + new Vector3(10000f, 0f, 0f);
        Vector2 half = AiDespawnColliderHalfExtentsWorld();
        if (!_aiDespawnClock.Step(GlobalPosition, playerCenter, half.X, half.Y))
            return false;
        AiDespawnRemoved = true;
        QueueFree();
        return true;
    }
}
