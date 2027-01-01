using Godot;
using Terraria3D.audio;
using Terraria3D.entities.bosses;

namespace Terraria3D;

/// <summary>
/// Vanilla Projectiles 672 (AI_132 CrystalDestructionVortex) and 713 (AI_146 DD2Victory).
/// Both vanilla sprites are fully transparent 16x16 event markers; 672 drives the defeat
/// scene sound/vortex and 713 is an empty visual marker. Kept as lightweight lifecycle
/// nodes in the dd2_projectile group with the exact 900-tick vanilla timeLeft.
/// </summary>
public partial class Dd2CrystalSceneProjectile : Node3D
{
    public int ProjectileId { get; set; } = 672;
    public int AgeTicks { get; private set; }
    public int LifetimeTicks { get; } = 900;
    public bool SoundPlayed { get; private set; }
    public bool GoreBurstSpawned { get; private set; }
    public int ScreenStage { get; private set; }

    private float _accumulator;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_projectile");
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            if (IsQueuedForDeletion()) return;
            StepTick();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (ProjectileId != 672)
        {
            StepTicksForTest(1);
            return;
        }
        _accumulator += (float)delta * 60f;
        int steps = (int)_accumulator;
        if (steps <= 0) return;
        _accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsQueuedForDeletion()) return;
            StepTick();
        }
    }

    private void StepTick()
    {
        if (ProjectileId == 672)
        {
            if (AgeTicks == 0)
                SoundPlayed = SoundManager.PlayTrackedSoundIdStyle("DD2_DefeatScene", GlobalPosition);
            if (AgeTicks < 120) ScreenStage = 0;
            else if (AgeTicks < 420) ScreenStage = 1;
            else if (AgeTicks < 480) ScreenStage = 2;
            else ScreenStage = 3;
            if (AgeTicks == 105 && !GoreBurstSpawned)
            {
                var main = GetTree()?.CurrentScene as Main;
                if (main != null && main.Network?.IsClient != true)
                {
                    DeerclopsDustBurst.Spawn(main, GlobalPosition, 20, new Color(0.86f, 0.48f, 1f, 0.95f),
                        2.2f, 1.1f, 0.5f, 0.14f, "dd2_crystal_dust");
                }
                GoreBurstSpawned = true;
            }
            if (AgeTicks >= 480)
            {
                QueueFree();
                return;
            }
        }
        AgeTicks++;
        if (AgeTicks >= LifetimeTicks)
            QueueFree();
    }
}
