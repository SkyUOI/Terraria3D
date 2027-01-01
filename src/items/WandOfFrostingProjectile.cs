using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Projectile 979 (Wand of Frosting, Item 5147) frost bolt:
/// - SetDefaults: width/height 10, aiStyle 2, friendly, magic, magic penetrate 2,
///   alpha 255, coldDamage, noEnchantmentVisuals, default timeLeft 3600.
/// - AI_002 type 979: ai[0] increments once per update; from update 21 onward
///   velocity.X *= 0.99 and velocity.Y += 0.1 px/update^2 (gravity); alpha stays 255
///   and the projectile is killed once ai[0] - 20 >= 20 (update 40).
/// - OnHit type 979: 1/2 chance to apply buff 44 Frostburn (or 324 in Remix worlds,
///   mapped to the project's shared Frostburn debuff); 1/3 chance duration 60-240
///   ticks (1-4s), otherwise 60-120 ticks (1-2s).
/// 3D mapping: 2D X velocity maps to horizontal XZ and 2D Y to world vertical; tile
/// collision kills the bolt; the authentic 40x40 Projectile_979 sprite is rendered
/// as a fixed-Y HD2D billboard while the 10x10 px hitbox maps to a 3D sphere.
/// </summary>
public partial class WandOfFrostingProjectile : Node3D
{
    public const int VanillaProjectileId = 979;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 10;
    public const int HeightPx = 10;
    public const float HitRadius = WidthPx * 0.5f * PxWorld;
    public const int HitPierce = 2;
    public const int LifeUpdates = 40;
    public const int GravityStartUpdate = 20;
    public const float GravityPxPerUpdate = 0.1f;
    public const float HorizontalDragPerUpdate = 0.99f;
    public const int FrostburnBuffId = 44;
    public const string FrostburnDebuffId = "Frostburn";
    public const float FrostburnChance = 0.5f;
    public const int FrostburnShortMinTicks = 60;
    public const int FrostburnShortMaxTicks = 120;
    public const int FrostburnLongMinTicks = 60;
    public const int FrostburnLongMaxTicks = 240;
    public const string HitSoundName = "Item_110";
    public const float TargetHitRadiusWorld = 0.55f;

    public Player OwnerPlayer { get; set; } = null!;
    public StringName SourceItemId { get; set; } = new("WandofFrosting");
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public int PierceRemaining { get; private set; } = HitPierce;
    public int Ai0 { get; private set; }
    public int TicksProcessed { get; private set; }
    public int GravityUpdatesApplied { get; private set; }
    public int HorizontalDragUpdatesApplied { get; private set; }
    public int HitsRegistered { get; private set; }
    public int FrostburnProcs { get; private set; }
    public int DustPuffsSpawned { get; private set; }
    public string LastAppliedBuffId { get; private set; } = string.Empty;
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool Finished { get; private set; }

    /// <summary>Test override for the 1/2 Frostburn roll (0 succeeds, 1 fails, -1 random).</summary>
    public int FrostburnChanceRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for the 1/3 long-duration roll (0 succeeds, -1 random).</summary>
    public int FrostburnLongRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for the 60..N duration roll in ticks (-1 random).</summary>
    public int FrostburnDurationRollOverrideForTest { get; set; } = -1;

    private double _tickAccumulator;
    private readonly System.Collections.Generic.HashSet<ulong> _hitIds = new();

    public override void _Ready()
    {
        AddToGroup("wand_of_frosting_projectile");
        BuildVisual();
    }

    private void BuildVisual()
    {
        // Vanilla AI_002 keeps type 979 alpha at 255 (sprite fully transparent) and
        // renders only the pale-blue DustID 135 trail; the 40x40 Projectile_979
        // texture is retained as an authentic asset reference for modding/tests.
        AddChild(new OmniLight3D
        {
            Name = "WandOfFrostingLight",
            LightColor = new Color(0.55f, 0.82f, 1f),
            LightEnergy = 0.9f,
            OmniRange = 2.8f,
            ShadowEnabled = false,
        });
    }

    private void EmitFrostDust()
    {
        if (Ai0 <= 3) return;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        VanillaDustBurst.Spawn(main, GlobalPosition, 135, 1,
            0.8f, 0.35f, 0.9f, 1.0f, "wand_of_frosting_dust", noGravity: true);
        DustPuffsSpawned++;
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

    public void ForceFinishForTest() => Finish();

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }

        TicksProcessed++;
        Ai0++;
        if (Ai0 >= GravityStartUpdate)
        {
            // AI_002 type 979: velocity.X *= 0.99 and velocity.Y += 0.1 (downward)
            // after the 20-update hover window. The 2D X horizontal axis maps to the
            // 3D horizontal plane; vertical Y maps to world Y.
            VelocityPxPerUpdate = new Vector3(
                VelocityPxPerUpdate.X * HorizontalDragPerUpdate,
                VelocityPxPerUpdate.Y - GravityPxPerUpdate,
                VelocityPxPerUpdate.Z * HorizontalDragPerUpdate);
            if (VelocityPxPerUpdate.Y < -18f)
                VelocityPxPerUpdate = new Vector3(
                    VelocityPxPerUpdate.X, -18f, VelocityPxPerUpdate.Z);
            GravityUpdatesApplied++;
            HorizontalDragUpdatesApplied++;
        }
        if (Ai0 >= LifeUpdates)
        {
            Finish();
            return;
        }
        EmitFrostDust();

        Vector3 previous = GlobalPosition;
        Vector3 stepWorld = VelocityPxPerUpdate * PxWorld;
        Vector3 next = previous + stepWorld;

        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer.MainScene;
        if (main?.Terrain != null && stepWorld.LengthSquared() > 1e-9f)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = stepWorld.Length();
                var hit = tool.Raycast(GlobalPosition, stepWorld / dist, dist + HitRadius);
                if (hit != null)
                {
                    GlobalPosition = previous + stepWorld / dist *
                        Mathf.Max(0f, hit.Distance - 0.04f);
                    Finish();
                    return;
                }
            }
        }

        if (TryHitHostiles(previous, next))
        {
            GlobalPosition = next;
            if (PierceRemaining <= 0)
                Finish();
            return;
        }
        GlobalPosition = next;
    }

    private bool TryHitHostiles(Vector3 lineStart, Vector3 lineEnd)
    {
        if (OwnerPlayer == null) return false;
        Vector3 ab = lineEnd - lineStart;
        float abLenSq = ab.LengthSquared();
        bool hitAny = false;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            if (hostile.Health != null && hostile.Health.IsInvincible) continue;
            ulong id = hostile.GetInstanceId();
            if (_hitIds.Contains(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > HitRadius + TargetHitRadiusWorld)
                continue;
            _hitIds.Add(id);
            Vector3 kb = VelocityPxPerUpdate.LengthSquared() > 1e-5f
                ? VelocityPxPerUpdate.Normalized()
                : Vector3.Forward;
            hostile.ReceiveDamage(Damage, kb, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true,
                crit: DamageCalculator.RollHitCrit(false, CritChance),
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            hitAny = true;

            if (hostile is Entity victim)
                RollAndApplyFrostburn(victim);
            OwnerPlayer.OnMagicProjectileHit(targetCenter);
            OwnerPlayer.TrySpawnManaCloakStarProc(targetCenter);

            PierceRemaining--;
        }
        return hitAny;
    }

    private void RollAndApplyFrostburn(Entity victim)
    {
        int chanceRoll = FrostburnChanceRollOverrideForTest >= 0
            ? FrostburnChanceRollOverrideForTest
            : GD.RandRange(0, 1);
        if (chanceRoll != 0) return;
        int longRoll = FrostburnLongRollOverrideForTest >= 0
            ? FrostburnLongRollOverrideForTest
            : GD.RandRange(0, 2);
        int durationTicks;
        if (FrostburnDurationRollOverrideForTest >= 0)
        {
            durationTicks = FrostburnDurationRollOverrideForTest;
        }
        else if (longRoll == 0)
        {
            durationTicks = GD.RandRange(FrostburnLongMinTicks, FrostburnLongMaxTicks - 1);
        }
        else
        {
            durationTicks = GD.RandRange(FrostburnShortMinTicks, FrostburnShortMaxTicks - 1);
        }
        victim.ApplyEntityDebuff(FrostburnDebuffId, durationTicks / 60f);
        FrostburnProcs++;
        LastAppliedBuffId = FrostburnDebuffId;
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        QueueFree();
    }
}
