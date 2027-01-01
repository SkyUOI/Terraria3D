using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Inferno Fork lingering field (Projectile 296, aiStyle 50):
/// - Defaults: 150x150 hitbox, friendly magic, penetrate -1, tileCollide false,
///   stationary; spawned by Projectile 295 Kill at Center with damage*0.75 and the
///   same knockback/owner.
/// - AI: plays SoundID.Item74 on first update, adds 4 to ai[0] every update (1 base
///   + 3 type-296 bonus), kills once ai[0] > 540 (136 ticks), and emits a ring of
///   Dust 174 around its center every update (25*0.7 = 17.5 -> 18 puffs).
/// - Hits touching enemies for the configured magic damage and applies OnFire3
///   (buff 323) for 8-16 seconds; penetrate -1 means the stationary field can hit
///   again once target invincibility expires.
/// 3D mapping: 150x150 px maps to a 2.34375-unit radius sphere; the dust ring uses
/// 8 puffs/tick through the shared 3D particle budget instead of vanilla's ~18.
/// </summary>
public partial class InfernoForkField : Node3D
{
    public const int VanillaProjectileId = 296;
    public const float PxWorld = 0.5f / 16f;
    public const float WidthPx = 150f;
    public const float HeightPx = 150f;
    public const float DefaultRadius = WidthPx * 0.5f * PxWorld;
    public const int LifetimeTicks = 136;
    public const float Ai0PerTick = 4f;
    public const float Ai0KillThreshold = 540f;
    public const int DustPuffsPerTick = 8;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "InfernoForkField";
    public int Damage { get; set; }
    public float Knockback { get; set; } = 5f;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public int ArmorPenetration { get; set; }
    public float Radius { get; set; } = DefaultRadius;
    public string BuffId { get; set; } = "OnFire3";
    public float BuffSecondsMin { get; set; } = 8f;
    public float BuffSecondsMax { get; set; } = 16f;
    public Color DustColor { get; set; } = new(1f, 0.34f, 0.08f, 0.9f);

    public int TicksProcessed { get; private set; }
    public float Ai0 { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public bool SoundPlayed { get; private set; }
    public int SoundCount { get; private set; }
    public int HitsApplied { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }

    private double _tickAccumulator;

    public override void _Ready()
    {
        AddToGroup("inferno_fork_field");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Finished) return;
        _tickAccumulator += delta * 60.0;
        int ticks = (int)_tickAccumulator;
        _tickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        if (!SoundPlayed)
        {
            SoundPlayed = true;
            if (SoundManager.PlaySoundIdStyle("Item74", GlobalPosition) ||
                SoundManager.TryPlayLegacyNamedCue("Item_74", GlobalPosition))
                SoundCount++;
        }
        Ai0 += Ai0PerTick;
        if (Ai0 > Ai0KillThreshold)
        {
            Finish();
            return;
        }
        SpawnDustRing();
        TryHitTargets();
    }

    private void SpawnDustRing()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        DustBurstsSpawned++;
        entities.bosses.DeerclopsDustBurst.Spawn(parent, GlobalPosition, DustPuffsPerTick,
            DustColor, 2.2f, 0.8f, 0.45f, 0.075f, "inferno_fork_field_dust");
    }

    private void TryHitTargets()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        float reach = Mathf.Max(0.1f, Radius) + 0.3f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (GlobalPosition.DistanceTo(targetCenter) > reach) continue;
            int before = hostile.Health?.CurrentHealth ?? 0;
            Vector3 kb = targetCenter - GlobalPosition;
            if (kb.LengthSquared() < 1e-4f) kb = Vector3.Up;
            kb = kb.Normalized();
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            hostile.ReceiveDamage(Damage, kb, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true, crit: crit,
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            int after = hostile.Health?.CurrentHealth ?? before;
            if (after >= before) continue;
            HitsApplied++;
            LastHitTypeId = hostile.TypeId;
            if (!string.IsNullOrEmpty(BuffId) && BuffSecondsMin > 0f)
            {
                float seconds = BuffSecondsMax > BuffSecondsMin
                    ? Mathf.Lerp(BuffSecondsMin, BuffSecondsMax, GD.Randf())
                    : BuffSecondsMin;
                hostile.ApplyEntityDebuff(BuffId, seconds);
            }
            OwnerPlayer.OnMagicProjectileHit(targetCenter);
            OwnerPlayer.TrySpawnManaCloakStarProc(targetCenter);
        }
    }

    public void Finish()
    {
        if (Finished) return;
        Finished = true;
        QueueFree();
    }
}
