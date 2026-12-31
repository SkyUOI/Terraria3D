using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Brain of Confusion (item 3223):
/// - Player.Hurt dodge: 1/6 roll when buff 321 is not active -> BrainOfConfusionDodge:
///   immune time 80 ticks (120 with longInvince) and Buff 321 for 240 ticks.
/// - Buff 321 Cerebral Mindtrick: +10 melee/ranged/magic crit and +10% minion damage.
/// - Player.Hurt retaliation: chance (300 + damage*2)/500 to Confuse nearby NPCs and spawn
///   cosmetic Projectile 565 cloud.
/// </summary>
public partial class Player
{
    public const string BrainOfConfusionBuffId = "BrainOfConfusionBuff";
    public const float BrainOfConfusionBuffDurationSeconds = 240f / 60f;
    public const int BrainOfConfusionDodgeImmunityTicks = 80;
    public const int BrainOfConfusionLongInvinceImmunityTicks = 120;
    public const float BrainOfConfusionWorldUnitsPerPixel = 1f / 32f;

    /// <summary>Test override for dodge roll: -1 random 0..5, 0 = dodge, 1..5 = no dodge.</summary>
    public int BrainOfConfusionDodgeRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for retaliation confuse roll: -1 random 0..499.</summary>
    public int BrainOfConfusionConfuseRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for Confused debuff duration in ticks: -1 random vanilla range.</summary>
    public int BrainOfConfusionDurationTicksOverrideForTest { get; set; } = -1;

    public bool HasBrainOfConfusion => Equipment.HasAccessory("BrainOfConfusion");
    public bool BrainOfConfusionBuffActive => Buffs.HasBuff(BrainOfConfusionBuffId);
    public int BrainOfConfusionDodges { get; private set; }
    public int BrainOfConfusionRetaliations { get; private set; }
    public int BrainOfConfusionConfusedTargets { get; private set; }
    public int BrainOfConfusionCloudsSpawned { get; private set; }
    public int BrainOfConfusionDodgeAnimationCounter { get; private set; }
    public float BrainOfConfusionLastDodgeImmunitySeconds { get; private set; }

    public void ResetBrainOfConfusionStateForTest()
    {
        BrainOfConfusionDodges = 0;
        BrainOfConfusionLastDodgeImmunitySeconds = 0f;
        BrainOfConfusionRetaliations = 0;
        BrainOfConfusionConfusedTargets = 0;
        BrainOfConfusionCloudsSpawned = 0;
        BrainOfConfusionDodgeAnimationCounter = 0;
        BrainOfConfusionDodgeRollOverrideForTest = -1;
        BrainOfConfusionConfuseRollOverrideForTest = -1;
        BrainOfConfusionDurationTicksOverrideForTest = -1;
    }

    private void TickBrainOfConfusion(float dt)
    {
        if (BrainOfConfusionDodgeAnimationCounter > 0)
            BrainOfConfusionDodgeAnimationCounter = Math.Max(0,
                BrainOfConfusionDodgeAnimationCounter - Math.Max(1, (int)MathF.Round(dt * 60f)));
    }

    /// <summary>Vanilla Player.Hurt pre-damage Brain of Confusion dodge roll.</summary>
    private bool TryBrainOfConfusionDodge()
    {
        if (!HasBrainOfConfusion || Buffs.HasBuff(BrainOfConfusionBuffId)) return false;
        int roll = BrainOfConfusionDodgeRollOverrideForTest >= 0
            ? BrainOfConfusionDodgeRollOverrideForTest
            : GD.RandRange(0, 5);
        if (roll != 0) return false;
        BrainOfConfusionDodges++;
        BrainOfConfusionDodgeAnimationCounter = 300;
        BrainOfConfusionLastDodgeImmunitySeconds = (HasLongInvince
            ? BrainOfConfusionLongInvinceImmunityTicks
            : BrainOfConfusionDodgeImmunityTicks) / 60f;
        _invincibilityTimer = BrainOfConfusionLastDodgeImmunitySeconds;
        ApplyBuff(BrainOfConfusionBuffId, BrainOfConfusionBuffDurationSeconds);
        return true;
    }

    /// <summary>Vanilla Player.Hurt retaliation block for brainOfConfusionItem.</summary>
    private void TriggerBrainOfConfusionRetaliation(int netDamage)
    {
        if (!HasBrainOfConfusion || netDamage <= 0) return;
        BrainOfConfusionRetaliations++;

        int chance = 300 + netDamage * 2;
        int roll = BrainOfConfusionConfuseRollOverrideForTest >= 0
            ? BrainOfConfusionConfuseRollOverrideForTest
            : GD.RandRange(0, 499);
        if (roll < chance)
        {
            foreach (Entity entity in PlayerSentry.EnumerateHostiles(this, this))
            {
                if (entity == null || entity.IsDead) continue;
                float distancePx = GlobalPosition.DistanceTo(entity.GlobalPosition) /
                    BrainOfConfusionWorldUnitsPerPixel;
                int range = GD.RandRange(200 + netDamage / 2, 301 + netDamage * 2);
                if (range > 500) range = 500 + (range - 500) * 3 / 4;
                if (range > 700) range = 700 + (range - 700) / 2;
                if (range > 900) range = 900 + (range - 900) / 4;
                if (distancePx >= range) continue;
                int ticks = BrainOfConfusionDurationTicksOverrideForTest >= 0
                    ? BrainOfConfusionDurationTicksOverrideForTest
                    : GD.RandRange(90 + netDamage / 3, 300 + netDamage / 2);
                entity.ApplyEntityDebuff("Confused", ticks / 60f);
                BrainOfConfusionConfusedTargets++;
            }
        }

        SpawnBrainOfConfusionCloud();
    }

    private void SpawnBrainOfConfusionCloud()
    {
        if (_main == null) return;
        Vector3 offset = new(
            GD.RandRange(-40, 40) * BrainOfConfusionWorldUnitsPerPixel,
            GD.RandRange(20, 60) * BrainOfConfusionWorldUnitsPerPixel,
            GD.RandRange(-20, 20) * BrainOfConfusionWorldUnitsPerPixel);
        Vector3 position = GlobalPosition + offset;
        var cloud = new MagicProjectile
        {
            Name = "BrainOfConfusionCloud",
            Position = position,
            Velocity = Velocity * 0.3f,
            Damage = 0,
            CritChance = 0,
            ApplyDamageVariance = false,
            OwnerPlayer = this,
            Kind = DamageType.Magic,
            SpriteName = "Projectile_565",
            SpriteFrames = 4,
            SpriteColumns = 1,
            SpriteRows = 4,
            SpritePixelWorldSize = BrainOfConfusionWorldUnitsPerPixel,
            SpriteFps = 8f,
            LifeSeconds = 3f,
            CollisionRadius = 0.2f,
            PierceRemaining = int.MaxValue,
            DieOnTerrain = false,
            BoltColor = new Color(0.78f, 0.58f, 0.92f),
            TrailColor = Colors.Transparent,
            SourceItemId = "BrainOfConfusion",
        };
        _main.AddChild(cloud);
        cloud.GlobalPosition = position;
        cloud.AddToGroup("brain_of_confusion_cloud");
        BrainOfConfusionCloudsSpawned++;
    }
}
