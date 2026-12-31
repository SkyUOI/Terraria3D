using System;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Phantasm (Item 3540): channeled held Projectile 630 fires
/// four-arrow volleys from any Arrow ammo, and any non-echo arrow hit while
/// phantasmTime is active spawns three Projectile 631 echoes at 0/15/30 update
/// offsets for 30% of the arrow's damage with zero knockback.
/// </summary>
public partial class Player
{
    public int PhantasmChannelUses { get; private set; }
    public int PhantasmVolleysFired { get; private set; }
    public int PhantasmArrowsFired { get; private set; }
    public int PhantasmEchoesSpawned { get; private set; }
    public int PhantasmEchoHits { get; private set; }

    private const float PhantasmEchoBoxHalfWidth = 0.42f;
    private const float PhantasmEchoBoxHalfHeight = 0.65f;
    private long _phantasmTimeMarkFrame = long.MinValue / 2;

    /// <summary>
    /// Vanilla Player.phantasmTime: Projectile 630 sets it to 2 every update;
    /// Player.Update decrements it by 1 per tick. The physics-frame mark models
    /// that cadence without modifying Player.cs.
    /// </summary>
    public int PhantasmTime
    {
        get
        {
            long delta = (long)Engine.GetPhysicsFrames() - _phantasmTimeMarkFrame;
            if (delta <= 0) return 2;
            if (delta == 1) return 1;
            return 0;
        }
    }

    public bool IsPhantasmTimeActive => PhantasmTime > 0;

    public bool IsPhantasmSelected() =>
        Inventory.SelectedItem?.ItemId == PhantasmCatalog.ItemId;

    private bool HasPhantasmArrowAmmo()
    {
        foreach (var stack in Inventory.Ammo)
        {
            if (!stack.IsEmpty &&
                SpecialRangedWeaponCatalog.TryGetAmmo(stack.ItemId, out var info) &&
                info.Kind == "arrow")
                return true;
        }
        foreach (var stack in Inventory.Main)
        {
            if (!stack.IsEmpty &&
                SpecialRangedWeaponCatalog.TryGetAmmo(stack.ItemId, out var info) &&
                info.Kind == "arrow")
                return true;
        }
        return false;
    }

    internal Vector3 GetPhantasmAimDirection(Vector3 fallback)
    {
        if (_camera3D != null)
        {
            Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
            if (forward.LengthSquared() > 0.001f)
                return forward;
        }
        return fallback.LengthSquared() > 0.001f ? fallback.Normalized() : Vector3.Forward;
    }

    internal Vector3 GetPhantasmHeldAnchor(Vector3 aimDirection) =>
        GlobalPosition + Vector3.Up * PhantasmCatalog.HeldUpOffset +
        aimDirection * PhantasmCatalog.HeldForwardOffset;

    internal void NotifyPhantasmChannelTick()
    {
        _phantasmTimeMarkFrame = (long)Engine.GetPhysicsFrames();
    }

    internal bool TryUseVanillaPhantasm(string itemId)
    {
        if (itemId != PhantasmCatalog.ItemId) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.Type == null) return false;

        var prefix = ItemPrefix.Get(selected.PrefixId);
        float useSpeedMult = prefix?.UseSpeedMult ?? 1f;
        float useSeconds = PhantasmCatalog.UseTimeTicks / 60f * useSpeedMult;
        _useCooldown = useSeconds;
        _swingDuration = PhantasmCatalog.UseAnimationTicks / 60f * useSpeedMult;
        _swingTimer = _swingDuration;
        if (_main == null || _camera3D == null) return true;
        if (!HasPhantasmArrowAmmo()) return true;

        Vector3 forward = GetPhantasmAimDirection(Vector3.Forward);
        var held = FindActivePhantasmHeld();
        bool spawnedNew = held == null;
        if (held == null)
        {
            // Player.ItemCheck_Shoot item 3540: gunProj=true, initial use spawns
            // Projectile 630 without consuming ammo.
            held = new PhantasmHeldProjectile
            {
                Name = "PhantasmHeldProjectile",
                OwnerPlayer = this,
                SourceItemId = itemId,
            };
            _main.AddChild(held);
            held.GlobalPosition = GetPhantasmHeldAnchor(forward);
            PhantasmChannelUses++;
        }
        held.RefreshChannel(forward);
        if (spawnedNew)
            PlayItemUseOrBow(selected);
        return true;
    }

    private PhantasmHeldProjectile? FindActivePhantasmHeld()
    {
        if (GetTree() == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("phantasm_held_projectile"))
        {
            if (node is PhantasmHeldProjectile held && held.OwnerPlayer == this &&
                !held.Finished && !held.IsQueuedForDeletion())
                return held;
        }
        return null;
    }

    internal bool CanPhantasmChannelShoot() =>
        IsPhantasmSelected() && !IsDead && HasPhantasmArrowAmmo();

    internal int TryFirePhantasmVolley(PhantasmHeldProjectile held)
    {
        if (_main == null || _camera3D == null) return 0;
        var selected = Inventory.SelectedItem;
        if (selected?.ItemId != PhantasmCatalog.ItemId || selected.Type == null) return 0;
        if (!TryConsumeSpecialRangedAmmo("arrow", PhantasmCatalog.WeaponAmmoSaveChance,
                out var ammo))
            return 0;

        var prefix = ItemPrefix.Get(selected.PrefixId);
        int itemBaseDamage = ItemPrefix.ApplyWeaponDamage(PhantasmCatalog.BaseDamage,
            selected.PrefixId);
        int projectileId = ammo.ProjectileId > 0
            ? ammo.ProjectileId
            : SpecialArrowCatalog.WoodenArrowProjectileId;
        int ammoDamage = ammo.Damage;
        if (Equipment.HasSharpBarb)
            ammoDamage += 1;
        if (Equipment.HasMoltenQuiver &&
            projectileId == SpecialArrowCatalog.WoodenArrowProjectileId)
        {
            projectileId = SpecialArrowCatalog.FlamingArrowProjectileId;
            ammoDamage += 2;
        }
        int damage = ComputeArrowDamageFromParts(itemBaseDamage, ammoDamage);
        bool magicQuiver = Equipment.HasMagicQuiver;
        float knockback = PhantasmCatalog.BaseKnockback * (prefix?.KnockbackMult ?? 1f) *
            (magicQuiver ? 1.1f : 1f) + ammo.Knockback;
        int critChance = RangedCritChance + selected.Type.CritBonus +
            SelectedItemPrefixCritBonus;

        // Projectile 630: speed3 starts at 14, PickAmmo adds prefixed item.shootSpeed
        // (20) and ammo shootSpeed. Magic Quiver multiplies arrow speed by 1.1, and
        // Archery only applies when speed < 20, so normally Phantasm volleys never
        // receive the 1.2x arrow-speed bonus.
        float shootSpeedMult = prefix?.ShootSpeedMult ?? 1f;
        float speedPx = PhantasmCatalog.BaseVolleySpeedPxPerUpdate +
            PhantasmCatalog.ShootSpeedPxPerTick * shootSpeedMult +
            ammo.ShootSpeedPxPerTick;
        if (magicQuiver)
            speedPx *= 1.1f;
        if (Buffs.HasBuff("Archery") && speedPx < 20f)
        {
            speedPx *= ArrowSpeedMultiplier;
            if (speedPx > 20f) speedPx = 20f;
        }

        var spec = SpecialArrowCatalog.GetProjectileSpec(projectileId);
        int effectiveMaxUpdates = Math.Max(spec.MaxUpdates, magicQuiver ? 2 : 1);

        Vector3 forward = GetPhantasmAimDirection(held.AimDirection);
        Vector3 right = _camera3D.GlobalBasis.X.Normalized();
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        Vector3 up = _camera3D.GlobalBasis.Y.Normalized();
        if (up.LengthSquared() < 0.001f) up = Vector3.Up;
        Vector3 origin = _camera3D.GlobalPosition + forward * 0.8f;
        float offset = PhantasmCatalog.VolleySpawnOffsetPx *
            SpecialArrowCatalog.WorldUnitsPerPixel;

        for (int i = 0; i < PhantasmCatalog.VolleyArrowCount; i++)
        {
            // Projectile 630: vector32 = Normalize(velocity) * speed3 *
            // (0.6 + rand*0.8), spawned at center + RandomVector2(-15,15).
            float speedFactor = (float)GD.RandRange(
                PhantasmCatalog.VolleySpeedFactorMin,
                PhantasmCatalog.VolleySpeedFactorMax);
            float speedWorld = SpecialRangedWeaponCatalog.PxPerTickToWorldPerSec(
                speedPx * speedFactor, effectiveMaxUpdates);
            Vector3 velocity = forward * speedWorld;
            float offsetX = (float)GD.RandRange(-offset, offset);
            float offsetY = (float)GD.RandRange(-offset, offset);
            Vector3 spawnPos = origin + right * offsetX + up * offsetY;
            SpawnSpecialArrowProjectile(projectileId, PhantasmCatalog.ItemId, damage,
                critChance, knockback, velocity, spawnPos);
        }
        PhantasmVolleysFired++;
        PhantasmArrowsFired += PhantasmCatalog.VolleyArrowCount;
        return PhantasmCatalog.VolleyArrowCount;
    }

    /// <summary>
    /// Projectile.OnHit arrow branch: while phantasmTime is active, any arrow
    /// except 631 spawns three 631 echoes from one random point in the player's
    /// box toward the victim, each with Damage = int(arrowDamage*0.3), KB 0 and
    /// ai[1] delays 0/15/30 updates.
    /// </summary>
    internal void SpawnPhantasmEchoesForArrowHit(SpecialArrowProjectile arrow, Entity target)
    {
        if (arrow == null || target == null) return;
        if (!arrow.IsVanillaArrowProjectile) return;
        SpawnPhantasmEchoesForLegacyArrowHit(arrow.Damage, arrow.ArmorPenetration, target,
            arrow.Velocity);
    }

    /// <summary>
    /// Legacy ArrowProjectile (Tsunami/Eventide/DD2 normal shots) and arrow-flag
    /// MagicProjectile (Eventide 932 / Aerial Bane 710) hit hook. Projectile 357
    /// Pulse Bow is deliberately not an arrow in vanilla SetDefaults.
    /// </summary>
    internal void SpawnPhantasmEchoesForLegacyArrowHit(int arrowDamage, int armorPenetration,
        Entity target, Vector3 fallbackVelocity = default)
    {
        if (_main == null || target == null) return;
        if (!IsPhantasmTimeActive) return;
        Vector3 spawnPos = GlobalPosition + new Vector3(
            (float)GD.RandRange(-PhantasmEchoBoxHalfWidth, PhantasmEchoBoxHalfWidth),
            (float)GD.RandRange(-PhantasmEchoBoxHalfHeight, PhantasmEchoBoxHalfHeight),
            (float)GD.RandRange(-PhantasmEchoBoxHalfWidth, PhantasmEchoBoxHalfWidth));
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 toTarget = targetCenter - spawnPos;
        if (toTarget.LengthSquared() < 0.0001f)
            toTarget = fallbackVelocity.LengthSquared() > 0.0001f
                ? fallbackVelocity
                : Vector3.Forward;
        Vector3 launchVelocity = toTarget.Normalized() *
            PhantasmCatalog.EchoLaunchSpeedWorldPerSec;
        int echoDamage = (int)(arrowDamage * PhantasmCatalog.EchoDamageFactor);
        foreach (int delay in PhantasmCatalog.EchoDelaysUpdates)
        {
            SpawnPhantasmEcho(target, spawnPos, delay, echoDamage, launchVelocity,
                RangedCritChance, armorPenetration);
            PhantasmEchoesSpawned++;
        }
    }

    private PhantasmEchoProjectile SpawnPhantasmEcho(Entity target, Vector3 spawnPos,
        int delayUpdates, int damage, Vector3 launchVelocity, int critChance,
        int armorPenetration)
    {
        var echo = new PhantasmEchoProjectile
        {
            Name = "PhantasmEchoProjectile",
            OwnerPlayer = this,
            Target = target,
            Damage = damage,
            CritChance = critChance,
            Knockback = 0f,
            ArmorPenetration = armorPenetration,
            InitialDelayUpdates = delayUpdates,
            Velocity = launchVelocity,
        };
        _main!.AddChild(echo);
        echo.GlobalPosition = spawnPos;
        return echo;
    }

    internal void NotifyPhantasmEchoHit()
    {
        PhantasmEchoHits++;
    }

    /// <summary>Test hook: spawn one Projectile 631 directly for deterministic checks.</summary>
    public PhantasmEchoProjectile? SpawnPhantasmEchoForTest(Node targetNode,
        Vector3 spawnPos, int initialDelayUpdates, int damage)
    {
        if (_main == null || targetNode is not Entity target) return null;
        Vector3 toTarget = target.GlobalPosition + Vector3.Up * 0.7f - spawnPos;
        if (toTarget.LengthSquared() < 0.0001f) toTarget = Vector3.Forward;
        var echo = SpawnPhantasmEcho(target, spawnPos, initialDelayUpdates, damage,
            toTarget.Normalized() * PhantasmCatalog.EchoLaunchSpeedWorldPerSec,
            RangedCritChance, 0);
        PhantasmEchoesSpawned++;
        return echo;
    }

    /// <summary>Rendered showcase helper: spawn a frozen held Projectile 630.</summary>
    public PhantasmHeldProjectile SpawnPhantasmHeldForShowcase(Vector3 position)
    {
        var held = new PhantasmHeldProjectile
        {
            Name = "PhantasmHeldShowcase",
            OwnerPlayer = this,
            SourceItemId = PhantasmCatalog.ItemId,
        };
        _main!.AddChild(held);
        held.GlobalPosition = position;
        held.SetPhysicsProcess(false);
        return held;
    }

    /// <summary>Rendered showcase helper: spawn a frozen, visible Projectile 631.</summary>
    public PhantasmEchoProjectile SpawnPhantasmEchoForShowcase(Vector3 position,
        Vector3 direction, int alpha = 0)
    {
        var echo = new PhantasmEchoProjectile
        {
            Name = "PhantasmEchoShowcase",
            OwnerPlayer = this,
            Damage = 15,
            InitialDelayUpdates = 0,
            Velocity = direction,
        };
        _main!.AddChild(echo);
        echo.GlobalPosition = position;
        echo.SetPhysicsProcess(false);
        echo.ConfigureForShowcase(direction, alpha);
        return echo;
    }
}
