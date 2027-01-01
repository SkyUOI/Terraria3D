using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 Spore Sac (item 3336) / Player.SporeSac:
/// - Every tick 1/15 chance; count owned 567/568 spores; second roll 1/15 &lt; count or
///   count &gt;= 10 aborts; up to 50 placement attempts at 200-400 px around the player near
///   solid tiles and line of sight; spawns Projectile 567/568 damage 70, knockback 1.5,
///   pierce 1, static immunity group 567 (10 ticks), Poisoned 5-10s, timeLeft 3600 (60s).
/// - AI_105: homes nearest hostile within 340 px with velocity = (v*40 + dir*4)/41.
/// - Removed Spore Sac makes spores fade out quickly (vanilla ai[0] += 100/tick).
/// </summary>
public partial class Player
{
    public const int SporeSacBaseDamage = 70;
    public const float SporeSacKnockback = 1.5f;
    public const int SporeSacMaxActive = 10;
    public const float SporeSacLifetimeSeconds = 3600f / 60f;
    public const float SporeSacHomingRangePx = 340f;
    public const float SporeSacHomingSpeedPxPerTick = 4f;
    public const float SporeSacHomingTurnPerTick = 1f / 41f;
    public const float SporeSacStaticImmunityTicks = 10f;
    public const float SporeSacWorldUnitsPerPixel = 1f / 32f;
    public const float SporeSacUnequipFadeTicks = 54f;
    public const float SporeSacPoisonMinSeconds = 5f;
    public const float SporeSacPoisonMaxSeconds = 10f;

    private readonly List<MagicProjectile?> _sporeSacSpores = new();
    private float _sporeSacTickAccumulator;
    private float _sporeSacUnequipTicks;

    public int SporeSacFirstRollOverrideForTest { get; set; } = -1;
    public int SporeSacSecondRollOverrideForTest { get; set; } = -1;
    public int SporeSacSpawnRolls { get; private set; }
    public int SporeSacSpawnAttempts { get; private set; }
    public int SporeSacSporesSpawned { get; private set; }
    public int SporeSacTicksProcessed { get; private set; }
    public int SporeSacActiveSporeCount
    {
        get
        {
            PruneSporeSacSpores();
            return _sporeSacSpores.Count;
        }
    }
    public bool HasSporeSac => Equipment.HasAccessory("SporeSac");

    public void ResetSporeSacStateForTest()
    {
        foreach (var spore in _sporeSacSpores)
        {
            if (spore != null && GodotObject.IsInstanceValid(spore))
                spore.QueueFree();
        }
        _sporeSacSpores.Clear();
        _sporeSacTickAccumulator = 0f;
        _sporeSacUnequipTicks = 0f;
        SporeSacFirstRollOverrideForTest = -1;
        SporeSacSecondRollOverrideForTest = -1;
        SporeSacSpawnRolls = 0;
        SporeSacSpawnAttempts = 0;
        SporeSacSporesSpawned = 0;
        SporeSacTicksProcessed = 0;
    }

    private void PruneSporeSacSpores()
    {
        for (int i = _sporeSacSpores.Count - 1; i >= 0; i--)
        {
            var spore = _sporeSacSpores[i];
            if (spore == null || !GodotObject.IsInstanceValid(spore) || spore.Finished)
                _sporeSacSpores.RemoveAt(i);
        }
    }

    private void TickSporeSac(float dt)
    {
        if (dt <= 0f) return;
        PruneSporeSacSpores();
        if (!HasSporeSac)
        {
            if (_sporeSacSpores.Count > 0)
            {
                _sporeSacUnequipTicks += dt * 60f;
                if (_sporeSacUnequipTicks >= SporeSacUnequipFadeTicks)
                {
                    foreach (var spore in _sporeSacSpores)
                    {
                        if (spore != null && GodotObject.IsInstanceValid(spore))
                            spore.QueueFree();
                    }
                    _sporeSacSpores.Clear();
                    _sporeSacUnequipTicks = 0f;
                }
            }
            else
            {
                _sporeSacUnequipTicks = 0f;
            }
            _sporeSacTickAccumulator = 0f;
            return;
        }

        _sporeSacUnequipTicks = 0f;
        _sporeSacTickAccumulator = Mathf.Min(_sporeSacTickAccumulator + dt, 0.25f);
        const float tick = 1f / 60f;
        while (_sporeSacTickAccumulator >= tick)
        {
            _sporeSacTickAccumulator -= tick;
            SporeSacTicksProcessed++;
            TickSporeSacOneTick();
        }
    }

    private void TickSporeSacOneTick()
    {
        if (!HasSporeSac) return;
        int firstRoll = SporeSacFirstRollOverrideForTest >= 0
            ? SporeSacFirstRollOverrideForTest
            : GD.RandRange(0, 14);
        SporeSacSpawnRolls++;
        if (firstRoll != 0) return;

        int active = SporeSacActiveSporeCount;
        int secondRoll = SporeSacSecondRollOverrideForTest >= 0
            ? SporeSacSecondRollOverrideForTest
            : GD.RandRange(0, 14);
        if (secondRoll < active || active >= SporeSacMaxActive) return;
        SporeSacSpawnAttempts++;
        if (!TryFindSporeSacSpawnPosition(out Vector3 position)) return;
        SpawnSporeSacSpore(position);
    }

    private bool TryFindSporeSacSpawnPosition(out Vector3 position)
    {
        position = default;
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.9f;
        const float minPx = 150f;
        const float maxPx = 400f;
        for (int attempt = 0; attempt < 50; attempt++)
        {
            float yaw = GD.Randf() * Mathf.Tau;
            float z = GD.Randf() * 2f - 1f;
            float planar = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            Vector3 dir = new(Mathf.Cos(yaw) * planar, z, Mathf.Sin(yaw) * planar);
            float distance = Mathf.Lerp(200f, maxPx, GD.Randf()) * SporeSacWorldUnitsPerPixel;
            var hit = tool.Raycast(origin, dir, distance + 0.4f);
            if (hit == null) continue;
            float hitDistance = hit.Distance;
            if (hitDistance < minPx * SporeSacWorldUnitsPerPixel) continue;
            Vector3 candidate = origin + dir * Mathf.Max(0.15f, hitDistance - 0.35f);
            if (_main.FluidSystem != null &&
                _main.FluidSystem.GetFluidAt(candidate) != FluidType.None)
                continue;
            position = candidate;
            return true;
        }
        return false;
    }

    private void SpawnSporeSacSpore(Vector3 position, int typeOverride = 0)
    {
        if (_main == null) return;
        int type = typeOverride == 567 || typeOverride == 568
            ? typeOverride
            : GD.RandRange(567, 568);
        var spore = new MagicProjectile
        {
            Name = "SporeSacSpore",
            Position = position,
            Velocity = Vector3.Zero,
            Damage = ComputeSummonDamage(SporeSacBaseDamage),
            CritChance = 0,
            ApplyDamageVariance = true,
            OwnerPlayer = this,
            Kind = DamageType.Summon,
            SpriteName = "Projectile_" + type,
            SpriteFrames = 1,
            SpriteColumns = 1,
            SpriteRows = 1,
            SpritePixelWorldSize = SporeSacWorldUnitsPerPixel,
            SpriteFps = 8f,
            LifeSeconds = SporeSacLifetimeSeconds,
            HomingRange = SporeSacHomingRangePx * SporeSacWorldUnitsPerPixel,
            HomingSpeed = SporeSacHomingSpeedPxPerTick * PlayerMovementRules.PxPerTickToWorldPerSec,
            HomingTurn = SporeSacHomingTurnPerTick,
            CollisionRadius = 0.28f,
            // Vanilla WhipTagEffect.CanRunHitEffects requires minion, MinionShot,
            // sentry or SentryShot; Spore Sac projectiles 567/568 are none of these.
            AppliesWhipTagOnHit = false,
            Knockback = SporeSacKnockback,
            PierceRemaining = 1,
            UsesStaticNPCImmunity = true,
            ImmunityKey = "SporeSac567",
            StaticHitCooldownSeconds = SporeSacStaticImmunityTicks / 60f,
            HitBuffId = "Poisoned",
            HitBuffSeconds = SporeSacPoisonMinSeconds,
            HitBuffSecondsMax = SporeSacPoisonMaxSeconds,
            DieOnTerrain = false,
            BoltColor = new Color(0.55f, 0.78f, 0.32f),
            TrailColor = new Color(0.55f, 0.78f, 0.32f, 0.3f),
            SourceItemId = "SporeSac",
        };
        _main.AddChild(spore);
        spore.GlobalPosition = position;
        spore.AddToGroup("spore_sac_spore");
        _sporeSacSpores.Add(spore);
        SporeSacSporesSpawned++;
    }

    /// <summary>Test/showcase hook: spawn one spore at an explicit position respecting the 10 cap.</summary>
    public bool ForceSporeSacSpawnAtForTest(Vector3 position, int typeOverride = 0)
    {
        PruneSporeSacSpores();
        if (_main == null || SporeSacActiveSporeCount >= SporeSacMaxActive) return false;
        SpawnSporeSacSpore(position, typeOverride);
        return true;
    }

    /// <summary>Deterministic test hook: advance Spore Sac tick logic by exact seconds.</summary>
    public void AdvanceSporeSacForTest(float seconds)
    {
        if (seconds <= 0f) return;
        TickSporeSac(seconds);
    }
}
