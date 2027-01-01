using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 971 (Tentacle Spike, Item 5094) attached spike:
/// - SetDefaults: width/height 16, aiStyle 113, friendly, melee, penetrate -1,
///   alpha 255, drawLayer 3, extraUpdates 0.
/// - Spawned by Player.TentacleSpike_TrySpiking on the first melee hit of a swing:
///   point is the target's hitbox closest point toward the player and velocity is
///   (target.Center - point) * 0.8, with ai[0] = 1 (attached state), ai[1] = target
///   index. StatusNPC immediately applies buff 337 TentacleSpike for 540 ticks (9s).
/// - AI_113 while ai[0] == 1: ignoreWater/tileCollide false; localAI[0] increments
///   every update and kills the spike after 60 * 9 = 540 updates; the spike center
///   is pinned to target.Center - velocity * 2 each update and target.HitEffect is
///   called every 30 updates; if target disappears or becomes immune it dies.
/// - Damage: Damage_CanDealDamage returns false while type 971 has ai[0] == 1, so
///   the spike never deals an impact hit. Instead NPC.UpdateNPC_BuffApplyDOTs sees
///   buff 337 and calls DOTTally.AddStackedProjectile(971, 3, 1): each live attached
///   971 contributes lifeRegen loss 6/tick, which is 1 true damage every 20 ticks
///   (3 DPS exact, independent of defense). KillOldestJavelin caps live spikes at
///   5 per target and kills the oldest when a 6th is attached.
/// 3D mapping: attached spike follows the target center (+0.6 world capsule aim
/// point) at a fixed offset toward the owner (vanilla's hitbox point * 1.6 mapping);
/// 3 DPS is accumulated as an exact integer 1/20 tick cadence; fixed-Y HD2D
/// billboard uses the authentic 10x22 Projectile_971 sprite.
/// </summary>
public partial class TentacleSpikeProjectile : Node3D
{
    public const int VanillaProjectileId = 971;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 16;
    public const int HeightPx = 16;
    public const int LifetimeTicks = 540;
    public const int DamagePerSecond = 3;
    public const int MaxPerTarget = 5;
    public const string DebuffId = "TentacleSpike";
    public const float DebuffSeconds = 9f;
    public const int HitEffectIntervalTicks = 30;

    public Player OwnerPlayer { get; set; } = null!;
    public Entity Target { get; set; } = null!;
    public string SourceItemId { get; set; } = "TentacleSpike";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; }
    public float Knockback { get; set; }
    public Vector3 AttachOffset { get; set; } = new(0f, 0.05f, 0.55f);
    public long AttachOrder { get; private set; }
    public int TicksProcessed { get; private set; }
    public int TicksRemaining { get; private set; } = LifetimeTicks;
    public int TotalDamageDealt { get; private set; }
    public int DamageTicks { get; private set; }
    public int HitEffectPulses { get; private set; }
    public bool Finished { get; private set; }

    private static long _nextAttachOrder;
    private int _damageNumerator;
    private double _tickAccumulator;
    private Hd2dSprite? _sprite;

    public override void _Ready()
    {
        AddToGroup("tentacle_spike_projectile");
        if (Target == null || !GodotObject.IsInstanceValid(Target) || Target.IsDead ||
            Target.IsQueuedForDeletion())
        {
            Finish();
            return;
        }
        AttachOrder = ++_nextAttachOrder;
        BuildVisual();
        GlobalPosition = TargetCenter() + AttachOffset;
        Target.ApplyEntityDebuff(DebuffId, DebuffSeconds);
        EnforcePerTargetLimit();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_971", 1);
        if (frames.Length == 0) return;
        _sprite = new Hd2dSprite
        {
            Name = "TentacleSpikeSprite",
            SpriteName = "Projectile_971",
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 0,
            AnimationFps = 1f,
            PixelWorldSize = PxWorld,
            BottomOffsetY = -frames[0].Height * PxWorld * 0.5f,
            AlwaysAnimate = false,
        };
        AddChild(_sprite);
        _sprite.SetProcess(false);
        _sprite.ShowFrame(0);
    }

    private Vector3 TargetCenter() => Target.GlobalPosition + Vector3.Up * 0.6f;

    private void EnforcePerTargetLimit()
    {
        if (AttachOrder == 0 || GetTree() == null) return;
        var attached = new List<TentacleSpikeProjectile>();
        foreach (Node node in GetTree().GetNodesInGroup("tentacle_spike_projectile"))
        {
            if (node is not TentacleSpikeProjectile spike || spike == this ||
                !GodotObject.IsInstanceValid(spike) || spike.IsQueuedForDeletion() ||
                spike.Finished || spike.Target != Target || spike.OwnerPlayer != OwnerPlayer)
                continue;
            attached.Add(spike);
        }
        attached.Sort((a, b) => a.AttachOrder.CompareTo(b.AttachOrder));
        while (attached.Count >= MaxPerTarget)
        {
            TentacleSpikeProjectile oldest = attached[0];
            attached.RemoveAt(0);
            oldest.Finish();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void ForceFinishForTest() => Finish();

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer) ||
            Target == null || !GodotObject.IsInstanceValid(Target) ||
            Target.IsDead || Target.IsQueuedForDeletion())
        {
            Finish();
            return;
        }

        GlobalPosition = TargetCenter() + AttachOffset;

        // DOTTally.AddStackedProjectile(971, 3, 1): 3 DPS = 1 true damage per 20 ticks.
        _damageNumerator += DamagePerSecond;
        int whole = _damageNumerator / 60;
        _damageNumerator %= 60;
        if (whole > 0 && Target.Health != null)
        {
            int before = Target.Health.CurrentHealth;
            Target.Health.ApplyTrueDamage(whole);
            int dealt = Math.Max(0, before - Target.Health.CurrentHealth);
            if (dealt > 0)
            {
                TotalDamageDealt += dealt;
                DamageTicks++;
                BossDamageTracker.RecordDamage(Target, dealt, null, playerAttack: true);
            }
        }

        TicksProcessed++;
        TicksRemaining--;
        if (TicksProcessed % HitEffectIntervalTicks == 0)
            HitEffectPulses++;
        if (Target.IsDead || TicksRemaining <= 0)
            Finish();
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
            _sprite.Visible = false;
        QueueFree();
    }
}
