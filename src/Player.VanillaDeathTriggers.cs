using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 <c>PlayerDeathReason.ByOther</c> trigger mechanics driven by buffs or
/// world state rather than one damage call: Constant hunger (Starved 18), Electrified (10),
/// Spored (23), Vampire sunlight (22), Wall of Flesh tongue (TriedToEscape 11 / WasLicked 12),
/// Rod of Discord Chaos State (13/14/15), world boundaries (Space 19 / Underground 21) and
/// Paladin's Shield (TeamTank 20).
///
/// 3D mappings are documented where the 2D pixel geometry has no direct voxel equivalent:
/// <list type="bullet">
/// <item>Electrified movement checks horizontal movement inputs instead of <c>controlLeft/Right</c>.</item>
/// <item>Vampire sunlight scans voxel ceilings above the feet instead of 2D background walls.</item>
/// <item>Wall of Flesh tongue uses 3D distance to the wall plane and world X/Z borders.</item>
/// <item>Paladin's Shield resolves the nearest qualifying teammate at hit time instead of the
/// 2D teammate buff aura.</item>
/// </list>
/// </summary>
public partial class Player
{
    private const float PixelWorldScale = Constants.BlockSize / 16f;
    private const float TongueEscapeWorldDistance = 3000f * PixelWorldScale;
    private const float TongueTargetOffsetWorld = 200f * PixelWorldScale;
    private const float TongueReleaseWorldDistance = 11f * PixelWorldScale;
    private const float TongueBehindOffsetWorld = 40f * PixelWorldScale;
    private const float TongueBiteSlabHalfWidthWorld = 70f * PixelWorldScale;
    private const float PaladinsShieldWorldRange = 800f * PixelWorldScale;

    private bool _vampireBurningInSunlight;
    private float _electrifiedMovementAccumulator;
    private float _vampireBurnAccumulator;
    private float _tongueDrainAccumulator;
    private bool _inPaladinShieldTransfer;

    public bool VampireBurningInSunlight => _vampireBurningInSunlight;
    public float SunScorchCounter { get; private set; }
    public float StarvationDamageTimer { get; private set; }
    public int StarvationDamageEvents { get; private set; }
    public int ElectrifiedMovementDamageEvents { get; private set; }
    public int VampireBurnDamageEvents { get; private set; }
    public int PaladinShieldRedirectCount { get; private set; }
    public int RodOfDiscordUses { get; private set; }
    public int ChaosStateDamageUses { get; private set; }

    /// <summary>Test exposure override: -1 computes from world state, 0 forces false, 1 forces true.</summary>
    public int VampireExposureOverrideModeForTest { get; set; } = -1;
    /// <summary>Test override for Chaos State teleport damage roll: 0 = Teleport_1, 1 = gendered Teleport_2.</summary>
    public int ChaosStateGenderRollOverrideForTest { get; set; } = -1;

    /// <summary>Called once per frame by <see cref="buffs.BuffManager.Process"/>.</summary>
    internal void UpdateVanillaBuffMechanics(float dt)
    {
        UpdateHungerMechanics(dt);
        UpdateElectrifiedMovementMechanics(dt);
        UpdateVampireSunlightMechanics(dt);
        UpdateTongueMechanics(dt);
    }

    // ── The Constant hunger chain (Player.UpdateStarvingState / UpdateLifeRegen) ──

    private static bool IsWellFedBuff(string id) => id is "WellFed1" or "WellFed2" or "WellFed3";

    private void UpdateHungerMechanics(float dt)
    {
        if (!WorldPlan.DontStarveWorld)
        {
            RemoveHungerBuffs();
            StarvationDamageTimer = 0f;
            return;
        }

        // BuffID.Sets.IsFedState includes WellFed1/2/3 and the three hunger states.
        if (HasBuff("WellFed1") || HasBuff("WellFed2") || HasBuff("WellFed3"))
        {
            RemoveHungerBuffs();
            StarvationDamageTimer = 0f;
            return;
        }

        bool hasNeutral = HasBuff("NeutralHunger");
        bool hasHungry = HasBuff("Hunger");
        bool hasStarving = HasBuff("Starving");
        if (!hasNeutral && !hasHungry && !hasStarving)
        {
            float duration = WorldPlan.RemixWorld ? 28800f / 60f : 18000f / 60f;
            ApplyBuff("NeutralHunger", duration);
            return;
        }

        // BuffManager processes mechanics before decrementing durations, so <= 2 ticks remaining
        // here matches vanilla UpdateHungerBuffs checking buffTime <= 2 after its tick decrement.
        const float transitionThreshold = 2f / 60f;
        if (hasNeutral && GetBuffRemainingTime("NeutralHunger") <= transitionThreshold)
        {
            float duration = WorldPlan.RemixWorld ? 28800f / 60f : 18000f / 60f;
            ApplyBuff("Hunger", duration);
            return;
        }
        if (hasHungry && GetBuffRemainingTime("Hunger") <= transitionThreshold)
        {
            // Vanilla AddBuff(334, 5) is permanent via TimeLeftDoesNotDecrease[334].
            ApplyBuff("Starving", 0f);
            return;
        }
        if (!hasStarving)
        {
            StarvationDamageTimer = 0f;
            return;
        }

        // Vanilla UpdateLifeRegen starving branch:
        //   damage = max(2, maxLife / 50), doubled in Desert/Snow;
        //   lifeRegen = -max(4, maxLife / 25) per tick, triggering every 120*damage
        //   negative lifeRegen (one second, since the rate is always 2*damage).
        StarvationDamageTimer += dt;
        if (StarvationDamageTimer < 1f) return;
        StarvationDamageTimer -= 1f;
        int damage = Math.Max(2, EffectiveMaxHealth / 50);
        if (IsInDesertOrSnowZone()) damage *= 2;
        if (ApplyDirectHealthDamage(damage, VanillaDeathOtherStarved))
            StarvationDamageEvents++;
    }

    private void RemoveHungerBuffs()
    {
        if (Buffs.HasBuff("NeutralHunger")) Buffs.RemoveBuff("NeutralHunger");
        if (Buffs.HasBuff("Hunger")) Buffs.RemoveBuff("Hunger");
        if (Buffs.HasBuff("Starving")) Buffs.RemoveBuff("Starving");
    }

    public bool IsInDesertOrSnowZone()
    {
        if (_main?.Terrain == null) return false;
        var active = GetActiveBiomes();
        return active.Contains("Desert") || active.Contains("Snow");
    }

    // ── Electrified (Player.UpdateLifeRegen) ──

    private void UpdateElectrifiedMovementMechanics(float dt)
    {
        if (!Buffs.HasBuff("Electrified"))
        {
            _electrifiedMovementAccumulator = 0f;
            return;
        }
        // Vanilla adds lifeRegen -= 32/tick (16 HP/s) while controlLeft || controlRight.
        // In the 3D binding any horizontal movement input maps to that condition.
        bool moving = Input.IsActionPressed("move_left") || Input.IsActionPressed("move_right") ||
            Input.IsActionPressed("move_forward") || Input.IsActionPressed("move_back");
        if (!moving)
        {
            _electrifiedMovementAccumulator = 0f;
            return;
        }
        _electrifiedMovementAccumulator += 16f * dt;
        int whole = (int)_electrifiedMovementAccumulator;
        if (whole <= 0) return;
        _electrifiedMovementAccumulator -= whole;
        ElectrifiedMovementDamageEvents++;
        ApplyBuffDamage(whole);
    }

    // ── Vampire seed sunlight (Player.UpdateSunScorch / VampireSeedSunlightExposure) ──

    private void UpdateVampireSunlightMechanics(float dt)
    {
        if (!WorldPlan.VampireWorld)
        {
            _vampireBurningInSunlight = false;
            SunScorchCounter = Mathf.Max(0f, SunScorchCounter - 6f * dt * 60f);
            _vampireBurnAccumulator = 0f;
            return;
        }

        if (IsDead)
        {
            _vampireBurningInSunlight = false;
            SunScorchCounter = Mathf.Max(0f, SunScorchCounter - 2f * dt * 60f);
            _vampireBurnAccumulator = 0f;
            return;
        }

        _vampireBurningInSunlight = VampireExposureOverrideModeForTest >= 0
            ? VampireExposureOverrideModeForTest == 1
            : ComputeVampireSunlightExposure();
        float deltaTicks = dt * 60f;
        SunScorchCounter = Mathf.Clamp(
            SunScorchCounter + (_vampireBurningInSunlight ? deltaTicks : -6f * deltaTicks),
            0f, 300f);

        if (!_vampireBurningInSunlight || SunScorchCounter < 120f)
        {
            _vampireBurnAccumulator = 0f;
            return;
        }

        // Vanilla UpdateSunScorch AddBuff(24, 3), AddBuff(23, 3), AddBuff(32, 3).
        Buffs.ApplyBuff("OnFire", 3f / 60f + 0.001f, log: false);
        Buffs.ApplyBuff("Cursed", 3f / 60f + 0.001f, log: false);
        Buffs.ApplyBuff("Slow", 3f / 60f + 0.001f, log: false);

        // Main.vampireSeed applies -100 lifeRegen/tick to On Fire! (= 50 HP/s).
        // OnFire's data-driven 4 HP/s is processed by BuffManager; add the remaining 46 HP/s.
        _vampireBurnAccumulator += 46f * dt;
        int whole = (int)_vampireBurnAccumulator;
        if (whole <= 0) return;
        _vampireBurnAccumulator -= whole;
        VampireBurnDamageEvents++;
        ApplyBuffDamage(whole);
    }

    private bool ComputeVampireSunlightExposure()
    {
        if (_main == null) return false;
        if (_main.IsNight) return false;
        if (_main.WorldEvents != null &&
            (_main.WorldEvents.IsRaining || _main.WorldEvents.IsSolarEclipse))
            return false;
        if (IsInGraveyardZone()) return false;
        if (GetActiveBiomes().Contains("GlowingMushroom")) return false;
        if (_main.FluidSystem != null &&
            _main.FluidSystem.GetFluidAt(GlobalPosition) != FluidType.None)
            return false;
        if (Inventory.SelectedItem?.ItemId is "Umbrella" or "TragicUmbrella")
            return false;
        if (_main.Terrain == null) return true;

        Vector3 local = _main.Terrain.ToLocal(GlobalPosition - Vector3.Up * GetFeetOffsetY());
        int x = Mathf.FloorToInt(local.X);
        int feetY = Mathf.FloorToInt(local.Y);
        int z = Mathf.FloorToInt(local.Z);
        int surface = BiomeDetector.GetSurfaceHeight(x, z);
        if (feetY < surface) return false; // underground / below the surface line

        // 2D vanilla scans up to 15 tiles of background walls/blocks; in the voxel mapping
        // any solid block in the 15-cell column above the feet blocks direct sunlight.
        for (int dy = 1; dy <= 15; dy++)
        {
            if (Blocks.IsSolidModel(_main.GetVoxelModel(new Vector3I(x, feetY + dy, z))))
                return false;
        }
        return true;
    }

    // ── Wall of Flesh tongue (Player.WOFTongue / Player.Update tongued pull) ──

    private Boss? FindActiveWallOfFlesh()
    {
        if (!IsInsideTree() || GetTree() is not { } tree) return null;
        foreach (Node node in tree.GetNodesInGroup("boss"))
        {
            if (node is Boss boss && boss.TypeId == "WallOfFlesh" &&
                GodotObject.IsInstanceValid(boss) && !boss.IsDead)
                return boss;
        }
        return null;
    }

    private void UpdateTongueMechanics(float dt)
    {
        Boss? wof = FindActiveWallOfFlesh();
        if (wof == null)
        {
            if (Buffs.HasBuff("TheTongue")) Buffs.RemoveBuff("TheTongue");
            if (Buffs.HasBuff("Horrified")) Buffs.RemoveBuff("Horrified");
            _tongueDrainAccumulator = 0f;
            return;
        }
        if (!Buffs.HasBuff("TheTongue"))
        {
            _tongueDrainAccumulator = 0f;
            return;
        }

        // Vanilla UpdateLifeRegen: tongued && expertMode adds -100 lifeRegen/tick
        // (= 50 HP/s) and its fatal branch reports WasLicked (ByOther 12).
        if (_main?.IsExpertOrMaster == true)
        {
            _tongueDrainAccumulator += 50f * dt;
            int wholeTongue = (int)_tongueDrainAccumulator;
            if (wholeTongue > 0)
            {
                _tongueDrainAccumulator -= wholeTongue;
                ApplyBuffDamage(wholeTongue);
                if (!Buffs.HasBuff("TheTongue")) return;
            }
        }

        Vector3 mouth = wof.GlobalPosition + wof.WallOfFleshDirection * TongueTargetOffsetWorld;
        float wallDistance = wof.GlobalPosition.DistanceTo(GlobalPosition);
        float mouthDistance = mouth.DistanceTo(GlobalPosition);

        // Release runs before WOFTongue in vanilla Player.Update (<= 11 px of the target).
        if (mouthDistance <= TongueReleaseWorldDistance)
        {
            Buffs.RemoveBuff("TheTongue");
            _tongueDrainAccumulator = 0f;
            return;
        }

        if (wallDistance > TongueEscapeWorldDistance)
        {
            KillByVanillaOtherCause(VanillaDeathOtherTriedToEscape);
            return;
        }

        if (_main?.Terrain != null && WorldPlan.IsBounded)
        {
            // Vanilla: wall position.X < 608 px or > (maxTilesX - 38) * 16.
            // 3D mapping uses the 38-tile margin on both horizontal axes of the bounded world.
            const float edgeMargin = 38f;
            Vector3 wallLocal = _main.Terrain.ToLocal(wof.GlobalPosition);
            if (wallLocal.X < WorldPlan.MinWorldX + edgeMargin ||
                wallLocal.X > WorldPlan.MaxWorldX - edgeMargin ||
                wallLocal.Z < WorldPlan.MinWorldZ + edgeMargin ||
                wallLocal.Z > WorldPlan.MaxWorldZ - edgeMargin)
            {
                KillByVanillaOtherCause(VanillaDeathOtherWasLicked);
                return;
            }
        }

        // Vanilla Player.Update tongued: move toward wall center + direction * 200 px at
        // 11 px/tick (22 in Expert when the wall is moving at full speed).
        float maxSpeedPerTick = _main?.IsExpertOrMaster == true ? 22f : 11f;
        float maxSpeed = maxSpeedPerTick * 60f * PixelWorldScale;
        Vector3 dir = (mouth - GlobalPosition).Normalized();
        Velocity = dir * Math.Min(maxSpeed, mouthDistance / Math.Max(dt, 0.0001f));
    }

    private bool KillByVanillaOtherCause(int other)
    {
        if (Godmode || IsDead) return false;
        SetPendingDeathCause(other);
        Health = 0;
        OnPlayerDeath();
        ClearPendingDeathCause();
        return true;
    }

    // ── Paladin's Shield (Player.CanDefendWithPaladinsShield / Hurt team share) ──

    private int ShareDamageWithPaladinShield(int netDamage)
    {
        if (_inPaladinShieldTransfer || netDamage <= 0 || !IsInsideTree() || GetTree() is not { } tree)
            return netDamage;
        Player? defender = null;
        float bestDistance = float.MaxValue;
        foreach (Node node in tree.GetNodesInGroup("player"))
        {
            if (node is not Player other || ReferenceEquals(other, this)) continue;
            if (!other.CanDefendWithPaladinsShield(Team)) continue;
            float distance = other.GlobalPosition.DistanceTo(GlobalPosition);
            if (distance > PaladinsShieldWorldRange || distance >= bestDistance) continue;
            defender = other;
            bestDistance = distance;
        }
        if (defender == null) return netDamage;
        int transferred = (int)(netDamage * 0.25f);
        if (transferred <= 0) return netDamage;
        PaladinShieldRedirectCount++;
        defender.ApplyPaladinShieldTransferredDamage(transferred);
        return (int)(netDamage * 0.75f);
    }

    public bool CanDefendWithPaladinsShield(int teammateTeam)
    {
        return !IsDead && Team > 0 && Team == teammateTeam &&
            HasPaladinShieldEffect &&
            Health > EffectiveMaxHealth * 0.25f;
    }

    public void ApplyPaladinShieldTransferredDamage(int rawDamage)
    {
        if (Godmode || IsDead || rawDamage <= 0 || _inPaladinShieldTransfer) return;
        _inPaladinShieldTransfer = true;
        SetPendingDeathCause(VanillaDeathOtherTeamTank);
        ApplyDamageAmount(rawDamage, Vector3.Zero, 0f, applyKnockback: false, setInvincibility: true);
        ClearPendingDeathCause();
        _inPaladinShieldTransfer = false;
    }

    // ── Rod of Discord (Player.ItemCheck_UseTeleportRod) ──

    private bool TryUseRodOfDiscord()
    {
        if (_main?.Terrain == null || IsDead) return false;
        Vector3 destination = _teleportationTargetOverrideForTest ?? ResolveRodOfDiscordDestination();
        if (!IsValidRodOfDiscordDestination(destination)) return false;
        bool hadChaosState = Buffs.HasBuff("ChaosState");
        TeleportToPosition(destination, waitForTerrain: true);
        LastTeleportDestination = GlobalPosition;
        RodOfDiscordUses++;
        PlayItemUseOrSound("RodofDiscord", "Item_8", -4f, 0.04f);
        _useCooldown = Mathf.Max(_useCooldown, 20f / 60f);

        if (hadChaosState)
        {
            ChaosStateDamageUses++;
            // Vanilla: statLife -= statLifeMax2 / 7; KillMe(ByOther(13|14|15)).
            int damage = EffectiveMaxHealth / 7;
            if (damage > 0)
            {
                Health = Math.Max(0, Health - damage);
                if (_main != null)
                    FloatingDamageText.Spawn(_main, GlobalPosition, damage, isPlayerHit: true);
            }
            if (Health <= 0)
            {
                bool genderVariant = ChaosStateGenderRollOverrideForTest >= 0
                    ? ChaosStateGenderRollOverrideForTest == 1
                    : GD.Randi() % 2u == 0u;
                int cause = genderVariant
                    ? (IsMale ? VanillaDeathOtherTeleportMale : VanillaDeathOtherTeleportFemale)
                    : VanillaDeathOtherTeleport;
                SetPendingDeathCause(cause);
                OnPlayerDeath();
                ClearPendingDeathCause();
            }
        }
        // Vanilla AddBuff(88, 360): Chaos State lasts 6 seconds and is refreshed on every use.
        Buffs.ApplyBuff("ChaosState", 360f / 60f);
        return true;
    }

    private Vector3 ResolveRodOfDiscordDestination()
    {
        if (_main?.Terrain == null || _camera3D == null) return GlobalPosition;
        const float maxTeleportBlocks = 14f;
        float maxWorld = maxTeleportBlocks * Constants.BlockSize;
        Vector3 origin = _camera3D.GlobalPosition;
        Vector3 dir = -_camera3D.GlobalBasis.Z.Normalized();
        float distance = maxWorld;
        var hit = RaycastTerrain(maxTeleportBlocks);
        if (hit != null)
            distance = Mathf.Clamp(hit.Distance - 0.35f, 0.25f, maxWorld);
        return origin + dir * distance;
    }

    private bool IsValidRodOfDiscordDestination(Vector3 destination)
    {
        if (_main?.Terrain == null) return false;
        if (_teleportationTargetOverrideForTest == null && WorldPlan.IsBounded)
        {
            Vector3 localBound = _main.Terrain.ToLocal(destination);
            if (!WorldPlan.IsWithinWorldBounds(
                    Mathf.FloorToInt(localBound.X), Mathf.FloorToInt(localBound.Y),
                    Mathf.FloorToInt(localBound.Z)))
                return false;
        }
        Vector3 local = _main.Terrain.ToLocal(destination);
        int x = Mathf.FloorToInt(local.X);
        int y = Mathf.FloorToInt(local.Y);
        int z = Mathf.FloorToInt(local.Z);
        for (int dy = 0; dy <= 2; dy++)
        {
            if (Blocks.IsSolidModel(_main.GetVoxelModel(new Vector3I(x, y + dy, z))))
                return false;
        }
        return true;
    }

    /// <summary>Test hook: run the buff/state mechanics for a fixed number of 60 Hz ticks.</summary>
    public void AdvanceVanillaDeathTriggersForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            Buffs.Process(1f / 60f, this);
    }

    // Public helpers for deterministic tests of the tongue/paladin paths.
    public void ForceTongueForTest(float seconds = 10f / 60f) => ApplyBuff("TheTongue", seconds);
    public void KillByOtherForTest(int other) => KillByVanillaOtherCause(other);
    public void ClampToWorldBoundsForTest() => ClampToWorldBounds();
}
