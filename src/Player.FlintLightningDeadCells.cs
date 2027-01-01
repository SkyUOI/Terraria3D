using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Dead Cells / post-1.4.5 weapon batch:
/// - Dead Cells Flint (Item 5462 / Projectile 1040 1041 1043): useStyle 1, autoReuse,
///   channel, noMelee melee, useTime/useAnimation 15, damage 70, KB 5, shootSpeed 4,
///   shoot 1040, glowMask 355. Player.ItemCheck_Shoot 5462 spawns held Projectile 1040
///   and sets itemAnimation = useAnimation - 10. AI_198 charges ai1 while channeled
///   (charge sound at 30, Dust228 every 10 ticks), and on release spawns Projectile
///   1043 (damage * 1.78, ai0 = direction, ai1 = 6, ai2 = 1) plus, when ai1 >= 30,
///   up to 13 ground Projectile 1041 spikes (ai0 = -2*i, ai1 = 1 + 0.04*i + rand*0.2).
/// - Lightning Strike (Item 6155 / Projectile 1117): DefaultToStaff(1117, 8, 55, 30)
///   + SetWeaponValues(150, 10, 10); magic, mana 30, useTime/useAnimation 55,
///   shootSpeed 8, damage 150, crit 10, KB 10, autoReuse, UseSound Item43. The
///   stationary Projectile 1117 is placed at the reachable cursor avoiding solid
///   tiles with a random 24-bit seed; AI_203 locks the first enemy within 12 px,
///   homes 32 px/tick, lives 30 ticks and on death calls LightningGenerator.
///   LightningStrikeWeapon (length 750, SolidTileCollision false) for a vertical bolt
///   with a 64 px centered explosion hitbox, damage * 0.8 and 4-7s OnFire3 + BlueLightning.
/// - Mushroom Staff (Item 5456 / Projectile 1022, Buff 355 Mushroom Boi!): summon
///   damage 8, useTime/useAnimation 36, shootSpeed 10, KB 2, autoReuse, reuseDelay 2;
///   AI_067 ground minion (800 px scan, 18-tick local immunity) that leaps at targets
///   and explodes into Projectile 1044 (damage * 1.33, KB * 3) before returning to owner.
/// - Clay Bud Staff (Item 6161 / Projectile 1118, Buff 393 Clay Bud): summon damage 5,
///   useTime/useAnimation 36, shootSpeed 10, KB 2, autoReuse, reuseDelay 2; AI_067
///   ground minion (500 px scan, 30-tick local immunity, 20x20 attack hitbox offset
///   direction * 8 px while ai0 == 2).
/// 3D mapping: 2D screen X/Y directions map to the horizontal aim plane/world vertical;
/// projectile/ground collisions use voxel terrain queries and authentic sprite sheets.
/// </summary>
public partial class Player
{
    public const string DeadCellsFlintItemId = "DeadCellsFlint";
    public const string LightningStrikeItemId = "LightningStrike";
    public const string DeadCellsMushroomStaffItemId = "DeadCellsMushroomBoiSummonItem";
    public const string ClayBudStaffItemId = "ClayPotMinion";

    public const int DeadCellsFlintHeldProjectileId = 1040;
    public const int DeadCellsFlintSpikeProjectileId = 1041;
    public const int DeadCellsFlintSlashProjectileId = 1043;
    public const int DeadCellsMushroomBoiProjectileId = 1022;
    public const int DeadCellsMushroomExplosionProjectileId = 1044;
    public const int ClayPotProjectileId = 1118;
    public const int LightningStrikeProjectileId = 1117;

    public const int DeadCellsFlintUseTimeTicks = 15;
    public const int DeadCellsFlintUseAnimationTicks = 15;
    public const int DeadCellsFlintChargeSoundTick = 30;
    public const float DeadCellsFlintSlashDamageMultiplier = 1.78f;
    public const float DeadCellsFlintPxWorld = 0.5f / 16f;
    public const int DeadCellsFlintSpikeMaxIndex = 12;
    public const int DeadCellsFlintSpikeStepTiles = 2;
    public const int LightningStrikeUseTimeTicks = 55;
    public const int LightningStrikeManaCost = 30;
    public const float LightningStrikeShootSpeedPxPerTick = 8f;
    public const float LightningStrikeReachableHalfWidthWorld = 30f;
    public const float LightningStrikeReachableHalfHeightWorld = 16.875f;
    public const string DeadCellsMushroomBuffId = "DeadCellsMushroomBoiMinion";
    public const string ClayPotBuffId = "ClayPotMinion";

    public int DeadCellsFlintHeldSpawnedForTest { get; private set; }
    public int DeadCellsFlintChargesReleasedForTest { get; private set; }
    public int DeadCellsFlintChargedReleasesForTest { get; private set; }
    public int DeadCellsFlintSlashesSpawnedForTest { get; private set; }
    public int DeadCellsFlintSpikesSpawnedForTest { get; private set; }
    public int DeadCellsFlintReleaseSoundsForTest { get; private set; }
    public int LightningStrikeCastsForTest { get; private set; }
    public int LastLightningStrikeSeedForTest { get; private set; }
    public int DeadCellsMushroomStaffCastsForTest { get; private set; }
    public int ClayBudStaffCastsForTest { get; private set; }
    public int DeadCellsMinionBuffSyncsForTest { get; private set; }
    public bool LightningStrikeSpawnPointOverrideEnabledForTest { get; set; }
    public Vector3 LightningStrikeSpawnPointOverrideForTest { get; set; }
    public int LightningSeedOverrideForTest { get; set; } = -1;
    public float DeadCellsFlintSpikeScaleRollOverrideForTest { get; set; } = -1f;

    public void ResetFlintLightningDeadCellsForTest()
    {
        DeadCellsFlintHeldSpawnedForTest = 0;
        DeadCellsFlintChargesReleasedForTest = 0;
        DeadCellsFlintChargedReleasesForTest = 0;
        DeadCellsFlintSlashesSpawnedForTest = 0;
        DeadCellsFlintSpikesSpawnedForTest = 0;
        DeadCellsFlintReleaseSoundsForTest = 0;
        LightningStrikeCastsForTest = 0;
        LastLightningStrikeSeedForTest = 0;
        DeadCellsMushroomStaffCastsForTest = 0;
        ClayBudStaffCastsForTest = 0;
        DeadCellsMinionBuffSyncsForTest = 0;
        LightningStrikeSpawnPointOverrideEnabledForTest = false;
        LightningStrikeSpawnPointOverrideForTest = Vector3.Zero;
        LightningSeedOverrideForTest = -1;
        DeadCellsFlintSpikeScaleRollOverrideForTest = -1f;
    }

    public DeadCellsFlintHeldProjectile? ActiveDeadCellsFlintHeldForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("deadcells_flint_held"))
        {
            if (node is DeadCellsFlintHeldProjectile held && held.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(held) && !held.Finished)
                return held;
        }
        return null;
    }

    public LightningStrikeProjectile? ActiveLightningStrikeForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("lightning_strike_projectile"))
        {
            if (node is LightningStrikeProjectile projectile && projectile.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(projectile) && !projectile.Finished)
                return projectile;
        }
        return null;
    }

    /// <summary>
    /// Vanilla Player.UpdateBuffs 355/393: the minion buff is maintained while an owned
    /// Projectile 1022/1118 exists and removed when none remain (buffTime forced 18000
    /// ticks; permanent while active, matching the project's minion-buff convention).
    /// </summary>
    public void SyncDeadCellsMinionBuffs()
    {
        SyncDeadCellsMinionBuff(DeadCellsMushroomBuffId, "MushroomBoi");
        SyncDeadCellsMinionBuff(ClayPotBuffId, "ClayPot");
        DeadCellsMinionBuffSyncsForTest++;
    }

    private void SyncDeadCellsMinionBuff(string buffId, string kind)
    {
        bool has = false;
        foreach (SummonMinion minion in EnumerateActiveMinions())
        {
            if (minion.MinionKind == kind)
            {
                has = true;
                break;
            }
        }
        if (has && !IsDead)
        {
            if (!HasBuff(buffId))
                ApplyBuff(buffId, 0f);
        }
        else if (HasBuff(buffId))
        {
            RemoveBuff(buffId);
        }
    }

    public void SyncDeadCellsMinionBuffsForTest() => SyncDeadCellsMinionBuffs();

    internal bool TryUseDeadCellsFlintHeld(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        DeadCellsFlintHeldProjectile? existing = ActiveDeadCellsFlintHeldForTest();
        if (existing != null)
        {
            existing.RefreshChannel();
            return false;
        }
        Vector3 forward = AimDirection;
        forward.Y = 0f;
        if (forward.LengthSquared() < 1e-5f)
        {
            forward = -_camera3D.GlobalBasis.Z;
            forward.Y = 0f;
            if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        }
        forward = forward.Normalized();
        int rawDamage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedWeaponCritChance(weaponCritBonus) + 4;
        float knockback = ApplySelectedPrefixKnockback(selected.Type.KnockBack ?? 5f);
        int armorPenetration = SelectedItemPrefixArmorPenetration;
        var held = new DeadCellsFlintHeldProjectile
        {
            Name = "DeadCellsFlint1040",
            OwnerPlayer = this,
            SourceItemId = DeadCellsFlintItemId,
            BaseDamage = rawDamage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            UseAnimationTicks = DeadCellsFlintUseAnimationTicks,
            FlatDirection = forward,
            DirectionSign = 1,
        };
        _main.AddChild(held);
        held.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        DeadCellsFlintHeldSpawnedForTest++;
        return true;
    }

    internal void SpawnDeadCellsFlintSlashFromHeld(DeadCellsFlintHeldProjectile held, int slashDamage)
    {
        if (_main == null || held == null) return;
        Vector3 flat = held.FlatDirection;
        flat.Y = 0f;
        if (flat.LengthSquared() < 1e-5f) flat = Vector3.Forward;
        flat = flat.Normalized();
        var slash = new DeadCellsFlintSlashProjectile
        {
            Name = "DeadCellsFlintSlash1043",
            OwnerPlayer = this,
            Damage = slashDamage,
            CritChance = held.CritChance,
            Knockback = held.Knockback,
            ArmorPenetration = held.ArmorPenetration,
            AimDirection = flat,
            DirectionSign = held.DirectionSign,
            DurationTicks = 6,
            ScaleMultiplier = 1f,
        };
        _main.AddChild(slash);
        slash.GlobalPosition = GlobalPosition + Vector3.Up * 0.95f;
        DeadCellsFlintChargesReleasedForTest++;
        if (held.ReleasedWithFullCharge)
            DeadCellsFlintChargedReleasesForTest++;
        DeadCellsFlintSlashesSpawnedForTest++;
    }

    internal void EmitDeadCellsFlintSpikes(DeadCellsFlintHeldProjectile held)
    {
        if (_main == null || held == null) return;
        Vector3 flat = held.FlatDirection;
        flat.Y = 0f;
        if (flat.LengthSquared() < 1e-5f) flat = Vector3.Forward;
        flat = flat.Normalized();
        Vector3 start = GlobalPosition + Vector3.Up * 0.95f + flat * (30f * DeadCellsFlintPxWorld);
        float scanY = start.Y;
        Vector3 cursor = start;
        int spawned = 0;
        for (int num3 = 0; num3 <= DeadCellsFlintSpikeMaxIndex; num3++)
        {
            if (!TryFindDeadCellsFlintGroundPoint(cursor.X, cursor.Z, scanY,
                    out Vector3 surface, out float foundTopY))
                break;
            float roll = DeadCellsFlintSpikeScaleRollOverrideForTest >= 0f
                ? DeadCellsFlintSpikeScaleRollOverrideForTest
                : GD.Randf();
            float ai1 = 1f + num3 * 0.04f + roll * 0.2f;
            float tiltRoll = DeadCellsFlintSpikeScaleRollOverrideForTest >= 0f
                ? (DeadCellsFlintSpikeScaleRollOverrideForTest - 0.5f) * 2f
                : GD.Randf() * 2f - 1f;
            float tiltRadians = tiltRoll * (Mathf.Tau * 0.025f);
            Vector3 baseDir = (flat * held.DirectionSign + Vector3.Up * 10f).Normalized();
            Vector3 sideAxis = flat.Cross(Vector3.Up);
            if (sideAxis.LengthSquared() < 1e-4f) sideAxis = Vector3.Right;
            sideAxis = sideAxis.Normalized();
            Vector3 spikeDir = baseDir.Rotated(sideAxis, tiltRadians).Normalized();
            var spike = new DeadCellsFlintSpikeProjectile
            {
                Name = $"DeadCellsFlintSpike1041_{num3}",
                OwnerPlayer = this,
                BasePosition = surface,
                SpikeDirection = spikeDir,
                InitialAi0 = -(num3 * 2),
                Ai1Scale = ai1,
                Damage = held.BaseDamage,
                CritChance = held.CritChance,
                Knockback = held.Knockback,
                ArmorPenetration = held.ArmorPenetration,
            };
            _main.AddChild(spike);
            spike.GlobalPosition = surface;
            spawned++;
            cursor = surface + flat * (DeadCellsFlintSpikeStepTiles * Constants.BlockSize);
            scanY = foundTopY;
        }
        DeadCellsFlintSpikesSpawnedForTest += spawned;
        if (spawned > 0)
        {
            SoundManager.PlaySoundIdStyle("DeadCellsFlintRelease", start);
            DeadCellsFlintReleaseSoundsForTest++;
            VanillaDustBurst.Spawn(_main, start, 228, 30, 2.4f, 0.8f, 0.6f, 1.15f,
                "deadcells_flint_dust", noGravity: true);
        }
    }

    /// <summary>
    /// 3D form of AI_198_Flint_EmitSpikes' FindBlockSurface(p.X, ref p.Y, 10, 10):
    /// scans from startY up/down over at most 10 blocks and returns the top surface of
    /// the first walkable solid voxel (top of solid block whose cell above is empty).
    /// </summary>
    internal bool TryFindDeadCellsFlintGroundPoint(float worldX, float worldZ,
        float startWorldY, out Vector3 surface, out float topWorldY)
    {
        surface = default;
        topWorldY = startWorldY;
        if (_main == null || _main.Terrain == null) return false;
        float cell = Constants.BlockSize;
        int cx = Mathf.FloorToInt(worldX / cell);
        int cz = Mathf.FloorToInt(worldZ / cell);
        int cy = Mathf.FloorToInt(startWorldY / cell);
        // FindBlockSurface first loop: while SolidTile(x, y) y-- (screen up = world +Y).
        for (int i = 0; i < 10; i++)
        {
            if (!IsDeadCellsSolidVoxel(cx, cy, cz)) break;
            cy++;
        }
        // Second loop: while !ActiveAndWalkableTile y++ (screen down = world -Y).
        bool found = false;
        for (int j = 0; j < 10; j++)
        {
            if (IsDeadCellsSolidVoxel(cx, cy, cz))
            {
                found = true;
                break;
            }
            cy--;
        }
        if (!found) return false;
        topWorldY = (cy + 1) * cell;
        surface = new Vector3(worldX, topWorldY, worldZ);
        return true;
    }

    internal bool IsDeadCellsSolidVoxel(int cx, int cy, int cz)
    {
        if (_main?.Terrain == null) return false;
        int model = _main.GetVoxelModel(new Vector3I(cx, cy, cz));
        return model != 0 && Blocks.IsSolidModel(model);
    }

    internal bool IsDeadCellsSolidAtWorld(Vector3 worldPos)
    {
        float cell = Constants.BlockSize;
        int cx = Mathf.FloorToInt(worldPos.X / cell);
        int cy = Mathf.FloorToInt(worldPos.Y / cell);
        int cz = Mathf.FloorToInt(worldPos.Z / cell);
        return IsDeadCellsSolidVoxel(cx, cy, cz);
    }

    internal bool TryCastLightningStrike(int baseDamage, int weaponCritBonus)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null) return false;
        int manaCost = ApplySelectedItemManaCost(LightningStrikeManaCost);
        if (Mana < manaCost) return false;
        Mana -= manaCost;
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        Vector3 spawnPoint;
        if (LightningStrikeSpawnPointOverrideEnabledForTest)
        {
            spawnPoint = LightningStrikeSpawnPointOverrideForTest;
        }
        else
        {
            Vector3 center = GlobalPosition + Vector3.Up * 0.95f;
            Vector3 target;
            var hit = RaycastTerrain(60f);
            if (hit != null)
                target = _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f);
            else
                target = center + forward * 20f;
            Vector3 delta = target - center;
            delta.X = Mathf.Clamp(delta.X, -LightningStrikeReachableHalfWidthWorld,
                LightningStrikeReachableHalfWidthWorld);
            delta.Z = Mathf.Clamp(delta.Z, -LightningStrikeReachableHalfWidthWorld,
                LightningStrikeReachableHalfWidthWorld);
            delta.Y = Mathf.Clamp(delta.Y, -LightningStrikeReachableHalfHeightWorld,
                LightningStrikeReachableHalfHeightWorld);
            spawnPoint = center + delta;
            // Player.cs 40961-40967: retreat up to 16 steps of 1 px along the shoot
            // direction while the cursor tile is solid (no platforms).
            Vector3 retreatDir = forward;
            if (retreatDir.LengthSquared() < 1e-5f) retreatDir = Vector3.Forward;
            retreatDir = retreatDir.Normalized();
            int guard = 16;
            while (guard > 0 && IsDeadCellsSolidAtWorld(spawnPoint))
            {
                guard--;
                spawnPoint -= retreatDir * DeadCellsFlintPxWorld;
            }
        }
        int damage = ComputeMagicDamage(baseDamage);
        int critChance = MagicCritChance + SelectedItemCriticalBonus;
        float knockback = (selected.Type.KnockBack ?? 10f) * SelectedItemPrefixKnockbackMult;
        int seed = LightningSeedOverrideForTest >= 0
            ? LightningSeedOverrideForTest
            : GD.RandRange(0, 16777216);
        var projectile = new LightningStrikeProjectile
        {
            Name = "LightningStrike1117",
            OwnerPlayer = this,
            SourceItemId = LightningStrikeItemId,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            Knockback = knockback,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Seed = (uint)seed,
            SideAxis = Vector3.Right,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPoint;
        LightningStrikeCastsForTest++;
        LastLightningStrikeSeedForTest = seed;
        return true;
    }
}
