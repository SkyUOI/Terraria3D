using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Phaseblade/Phasesaber batch (18 items):
/// - Phaseblades: Blue(198/1059), Red(199/1060), Green(200/1061), Purple(201/1062),
///   White(202/1063), Yellow(203/1064), Orange(4258/1071), Pink(5535/1075),
///   Rainbow(5670/1101). useStyle 1, useTime/useAnimation 18, damage 26, KB 3,
///   shootSpeed 14, autoReuse, melee, ShootsOnUseRelease.
/// - Phasesabers: Blue(3764/1065), Red(3765/1066), Green(3766/1067),
///   Purple(3767/1068), White(3768/1069), Yellow(3769/1070), Orange(4259/1072),
///   Pink(5536/1076), Rainbow(5671/1102). useTime/useAnimation 16, damage 50,
///   KB 3, shootSpeed 14.
/// - Player.ItemCheck_Shoot: all except Keybrand multiply damage and knockback
///   by 1.25 (phaseblades, default) or 1.5 (phasesaber shoot IDs 1065-1070,1072,
///   1076,1102); melee speed divides shootSpeed 14; single active projectile of the
///   selected shoot type blocks a new swing; releasing Use while swinging throws.
/// Shared projectile AI lives in KeybrandProjectile.
/// </summary>
public partial class Player
{
    internal sealed record PhasebladeWeaponSpec(
        string ItemId, int ProjectileId, int UseTimeTicks, int UseAnimationTicks,
        float DamageMultiplier, float KnockbackMultiplier);

    private static readonly Dictionary<string, PhasebladeWeaponSpec> PhasebladeSpecs = BuildPhasebladeSpecs();

    public int PhasebladeSwingsForTest { get; private set; }
    public int PhasebladeProjectilesSpawnedForTest { get; private set; }
    public int PhasebladeProjectileRecallsForTest { get; private set; }
    public int LastPhasebladeProjectileIdForTest { get; private set; }

    private static Dictionary<string, PhasebladeWeaponSpec> BuildPhasebladeSpecs()
    {
        PhasebladeWeaponSpec Blade(string itemId, int projectileId) =>
            new(itemId, projectileId, 18, 18, 1.25f, 1.25f);
        PhasebladeWeaponSpec Saber(string itemId, int projectileId) =>
            new(itemId, projectileId, 16, 16, 1.5f, 1.5f);
        return new Dictionary<string, PhasebladeWeaponSpec>(18)
        {
            ["BluePhaseblade"] = Blade("BluePhaseblade", 1059),
            ["RedPhaseblade"] = Blade("RedPhaseblade", 1060),
            ["GreenPhaseblade"] = Blade("GreenPhaseblade", 1061),
            ["PurplePhaseblade"] = Blade("PurplePhaseblade", 1062),
            ["WhitePhaseblade"] = Blade("WhitePhaseblade", 1063),
            ["YellowPhaseblade"] = Blade("YellowPhaseblade", 1064),
            ["OrangePhaseblade"] = Blade("OrangePhaseblade", 1071),
            ["PinkPhaseblade"] = Blade("PinkPhaseblade", 1075),
            ["RainbowPhaseblade"] = Blade("RainbowPhaseblade", 1101),
            ["BluePhasesaber"] = Saber("BluePhasesaber", 1065),
            ["RedPhasesaber"] = Saber("RedPhasesaber", 1066),
            ["GreenPhasesaber"] = Saber("GreenPhasesaber", 1067),
            ["PurplePhasesaber"] = Saber("PurplePhasesaber", 1068),
            ["WhitePhasesaber"] = Saber("WhitePhasesaber", 1069),
            ["YellowPhasesaber"] = Saber("YellowPhasesaber", 1070),
            ["OrangePhasesaber"] = Saber("OrangePhasesaber", 1072),
            ["PinkPhasesaber"] = Saber("PinkPhasesaber", 1076),
            ["RainbowPhasesaber"] = Saber("RainbowPhasesaber", 1102),
        };
    }

    internal static bool TryGetPhasebladeSpec(string? itemId, out PhasebladeWeaponSpec spec)
    {
        if (string.IsNullOrEmpty(itemId))
        {
            spec = null!;
            return false;
        }
        return PhasebladeSpecs.TryGetValue(itemId!, out spec!);
    }

    public static bool IsPhasebladeWeaponForTest(string? itemId) =>
        TryGetPhasebladeSpec(itemId, out _);

    public static Color PhasebladeColorForTest(int projectileId, int miscCounter) =>
        KeybrandProjectile.PhaseColorForProjectileForTest(projectileId, miscCounter);

    public static int PhasebladeDustIdForTest(int projectileId) =>
        KeybrandProjectile.EmbedDustIdForProjectile(projectileId);

    public void ResetPhasebladesForTest()
    {
        PhasebladeSwingsForTest = 0;
        PhasebladeProjectilesSpawnedForTest = 0;
        PhasebladeProjectileRecallsForTest = 0;
        LastPhasebladeProjectileIdForTest = 0;
        _throwableSwordSwingPending = false;
        if (_throwableSwordReleaseTimer != null &&
            GodotObject.IsInstanceValid(_throwableSwordReleaseTimer))
        {
            _throwableSwordReleaseTimer.Stop();
            _throwableSwordReleaseTimer.QueueFree();
        }
        _throwableSwordReleaseTimer = null;
    }

    internal void NotifyThrowableSwordSwingStarted()
    {
        var itemId = Inventory.SelectedItem?.ItemId;
        if (itemId == KeybrandItemId)
            KeybrandSwingsForTest++;
        else if (TryGetPhasebladeSpec(itemId, out _))
            PhasebladeSwingsForTest++;
        _throwableSwordSwingPending = true;
        if (!IsInsideTree()) return;
        if (_throwableSwordReleaseTimer == null ||
            !GodotObject.IsInstanceValid(_throwableSwordReleaseTimer))
        {
            _throwableSwordReleaseTimer = new Timer
            {
                Name = "ThrowableSwordReleaseTimer",
                WaitTime = 1f / 60f,
                OneShot = false,
                ProcessCallback = Timer.TimerProcessCallback.Physics,
            };
            AddChild(_throwableSwordReleaseTimer);
            _throwableSwordReleaseTimer.Timeout += OnKeybrandReleaseTimerTimeout;
            _throwableSwordReleaseTimer.Start();
        }
    }

    /// <summary>
    /// AI_003 phaseblade recall header: pressing Use while holding any
    /// phaseblade-family item recalls every active non-returning projectile of
    /// the family. Vanilla ItemCheck_CanUseItem only blocks a new swing when an
    /// active projectile has the selected item's exact shoot type.
    /// </summary>
    internal bool TryInterceptThrowableSwordRecall(string? itemId)
    {
        int selectedProjectileId;
        if (itemId == KeybrandItemId)
        {
            selectedProjectileId = KeybrandProjectileId;
        }
        else if (TryGetPhasebladeSpec(itemId, out var spec))
        {
            selectedProjectileId = spec.ProjectileId;
        }
        else
        {
            return false;
        }

        bool sameTypeActive = false;
        if (!IsInsideTree()) return false;
        foreach (Node node in GetTree().GetNodesInGroup("keybrand_projectile"))
        {
            if (node is not KeybrandProjectile projectile ||
                projectile.OwnerPlayer != this ||
                !GodotObject.IsInstanceValid(projectile) ||
                projectile.Finished)
                continue;
            if (projectile.ProjectileId == selectedProjectileId)
                sameTypeActive = true;
            if (projectile.Returning) continue;
            projectile.RequestRecall();
            if (projectile.ProjectileId == KeybrandProjectileId)
                KeybrandProjectileRecallsForTest++;
            else
                PhasebladeProjectileRecallsForTest++;
        }
        return sameTypeActive;
    }

    internal bool TickThrowableSwordReleaseThrow()
    {
        if (!_throwableSwordSwingPending) return false;
        var selected = Inventory.SelectedItem;
        string? itemId = selected?.ItemId;
        bool keybrand = itemId == KeybrandItemId;
        PhasebladeWeaponSpec? spec = null;
        if (TryGetPhasebladeSpec(itemId, out var found))
            spec = found;
        if ((!keybrand && spec == null) || IsDead || HasBuff("Stoned"))
        {
            _throwableSwordSwingPending = false;
            return false;
        }
        if (UseInputHeld)
            return false;
        if (_swingTimer <= 0f)
        {
            _throwableSwordSwingPending = false;
            return false;
        }
        _throwableSwordSwingPending = false;
        if (keybrand)
            return SpawnKeybrandProjectile();
        return SpawnPhasebladeProjectile(spec!);
    }

    public bool ProcessPhasebladeReleaseForTest() => TickThrowableSwordReleaseThrow();

    public KeybrandProjectile? ActivePhasebladeProjectileForTest()
    {
        if (!IsInsideTree()) return null;
        foreach (Node node in GetTree().GetNodesInGroup("keybrand_projectile"))
        {
            if (node is KeybrandProjectile projectile &&
                projectile.OwnerPlayer == this &&
                GodotObject.IsInstanceValid(projectile) &&
                !projectile.Finished &&
                !projectile.IsKeybrand &&
                KeybrandProjectile.IsPhasebladeFamilyProjectileId(projectile.ProjectileId))
                return projectile;
        }
        return null;
    }

    private bool SpawnPhasebladeProjectile(PhasebladeWeaponSpec spec)
    {
        if (_main == null || _camera3D == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected?.Type == null ||
            !TryGetPhasebladeSpec(selected.ItemId, out var check) ||
            check.ProjectileId != spec.ProjectileId)
            return false;
        var prefix = ItemPrefix.Get(selected.PrefixId);
        Vector3 forward = AimDirection;
        if (forward.LengthSquared() < 1e-5f) forward = -_camera3D.GlobalBasis.Z;
        if (forward.LengthSquared() < 1e-5f) forward = Vector3.Forward;
        forward = forward.Normalized();
        float meleeSpeed = Mathf.Max(0.25f, MeleeSpeedMultiplier);
        float shootSpeedPx = 14f * (prefix?.ShootSpeedMult ?? 1f) / meleeSpeed;
        int baseDamage = ComputeSelectedWeaponBaseDamage(selected.Type);
        int damage = (int)(ComputeMeleeDamage(baseDamage) * spec.DamageMultiplier);
        if (damage < 1) damage = 1;
        float rawKnockback = (selected.Type.KnockBack ?? 3f) * spec.KnockbackMultiplier;
        Vector3 spawnPos = AimOrigin + forward * 0.85f;
        var projectile = new KeybrandProjectile
        {
            Name = $"Phaseblade{spec.ProjectileId}",
            OwnerPlayer = this,
            SourceItemId = selected.ItemId ?? spec.ItemId,
            ProjectileId = spec.ProjectileId,
            Damage = damage,
            // Vanilla Player.meleeCrit base 4 + Item.crit 0 + prefix/equipment crit.
            CritChance = SelectedWeaponCritChance() + 4,
            ApplyDamageVariance = true,
            Knockback = ApplySelectedPrefixKnockback(rawKnockback),
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            VelocityPxPerUpdate = forward * shootSpeedPx,
            SpinDirection = 1f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = spawnPos;
        _swingTimer = 0f;
        LastPhasebladeProjectileIdForTest = spec.ProjectileId;
        PhasebladeProjectilesSpawnedForTest++;
        return true;
    }

    internal void EmitPhasebladeDirectHitDust(Entity target, int projectileId)
    {
        if (_main == null) return;
        int dustId = KeybrandProjectile.EmbedDustIdForProjectile(projectileId);
        if (dustId < 0) return;
        VanillaDustBurst.Spawn(_main, target.GlobalPosition + Vector3.Up * 0.75f,
            dustId, 4, 1.1f, 0.4f, 0.4f, 0.8f, "phaseblade_hit_dust", noGravity: true);
    }
}
