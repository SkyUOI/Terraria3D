using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>
/// Vanilla 1.4.6.2 hardmode ore armor set bonuses
/// (Terraria/DataStructures/ArmorSetBonuses.cs 163-221, 499-515 and
/// Terraria/Player.cs 4880-4945, 15430-15545, 19980-19995, 23851-23856):
/// - Cobalt/Mythril/Adamantite class-head stats live in Equipment.cs
///   (manaCost -= 0.14/0.17/0.19, meleeSpeed += 0.15/0.2, meleeCrit += 10,
///   moveSpeed += 0.2, ammoCost80 = 20% save, ammoCost75 = 25% save).
/// - Palladium (any head + 1208 + 1209): onHitRegen -> AddBuff 58 RapidHealing
///   for 300 ticks. Buff 58 sets palladiumRegen which adds +4 lifeRegenCount
///   per tick (120 lifeRegenCount == 1 HP), i.e. +2 HP/s.
/// - Orichalcum (any head + 1213 + 1214): onHitPetal -> when petalTimer == 0 set
///   petalTimer = 20 ticks and spawn Projectile 221 at the screen edge behind the
///   player facing direction, aimed at the struck point with +-5 px jitter and
///   24 px/update speed (extraUpdates 2 => 3 updates/tick, timeLeft 120 updates,
///   damage 36, knockback 0). Projectile 221 pierces (-1), ignores tiles/water,
///   picks one random frame of 3 on its first update, rotates by velocity.X*0.01
///   per update, and applies 10-tick NPC immunity on hit.
/// - Titanium (any head + 1218 + 1219): onHitTitaniumStorm -> ignored for NPC
///   488 TargetDummy / SpawnedFromStatue / while titaniumStormCooldown > 0, else
///   sets 10-tick cooldown, AddBuff 306 TitaniumStorm for 600 ticks, and if fewer
///   than 7 owned Projectile 908 shards exist spawns one at the player center
///   (damage 50, knockback 15). Shards are AI_175 orbiters that die when buff 306
///   expires or the player dies.
/// 3D mapping: Orichalcum screen-edge spawn uses the active Camera3D ray through
/// the vanilla viewport-edge pixel at the target's depth (fallback: target offset
/// horizontally); its 2D +-5px aim jitter maps to camera right/up axes. Titanium
/// AI_175's flat 2D ellipse (x=cos(f)*radius, y=sin(f)*0.05*radius) maps to a
/// horizontal XZ orbit ring of the same radius around the player center plus a
/// small world-Y bob from the 0.05 vertical compression.
/// </summary>
public partial class Player
{
    public const string PalladiumRapidHealingBuffId = "RapidHealing";
    public const float PalladiumRapidHealingSeconds = 300f / 60f;
    public const int OrichalcumPetalCooldownTicks = 20;
    public const int OrichalcumPetalDamage = 36;
    public const string TitaniumStormBuffId = "TitaniumStorm";
    public const float TitaniumStormBuffSeconds = 600f / 60f;
    public const int TitaniumStormCooldownTicks = 10;
    public const int TitaniumStormMaxShards = 7;
    public const int TitaniumStormShardDamage = 50;
    public const float TitaniumStormShardKnockback = 15f;

    private int _orichalcumPetalCooldownTicks;
    private int _titaniumStormCooldownTicks;
    private float _hardmodeArmorTickAccumulator;
    private int _miscCounter;
    private int _nextTitaniumStormShardSerial;

    public bool HasCobaltSetEquipped => Equipment.HasCobaltSet;
    public bool HasMythrilSetEquipped => Equipment.HasMythrilSet;
    public bool HasAdamantiteSetEquipped => Equipment.HasAdamantiteSet;
    public bool HasPalladiumSetEquipped => Equipment.HasPalladiumSet;
    public bool HasOrichalcumSetEquipped => Equipment.HasOrichalcumSet;
    public bool HasTitaniumSetEquipped => Equipment.HasTitaniumSet;
    public bool HasTikiSetEquipped => Equipment.HasTikiSet;
    public bool HasSpookySetEquipped => Equipment.HasSpookySet;
    public bool HasBeeSetEquipped => Equipment.HasBeeSet;
    public bool HasObsidianOutlawSetEquipped => Equipment.HasObsidianOutlawSet;
    public bool HasJungleSetEquipped => Equipment.HasJungleSet;
    public bool HasNecroSetEquipped => Equipment.HasNecroSet;
    public bool HasFossilSetEquipped => Equipment.HasFossilSet;
    public bool HasMiningSetEquipped => Equipment.HasMiningSet;
    public bool HasShadowScaleSetEquipped => Equipment.HasShadowScaleSet;
    public bool HasCrimsonSetEquipped => Equipment.HasCrimsonSet;
    public bool HasMeteorSetEquipped => Equipment.HasMeteorSet;
    public bool HasMoltenSetEquipped => Equipment.HasMoltenSet;
    public bool HasAshWoodSetEquipped => Equipment.HasAshWoodSet;
    public bool HasAnglerSetEquipped => Equipment.HasAnglerSet;
    public bool HasCrystalAssassinSetEquipped => Equipment.HasCrystalAssassinSet;

    public int HardmodeArmorPalladiumProcs { get; private set; }
    public int HardmodeArmorOrichalcumPetalsSpawned { get; private set; }
    public int HardmodeArmorTitaniumProcs { get; private set; }
    public int HardmodeArmorTitaniumShardsSpawned { get; private set; }
    public int HardmodeArmorTitaniumBlockedHits { get; private set; }
    public int HardmodeArmorOrichalcumCooldownRemainingTicks => _orichalcumPetalCooldownTicks;
    public int HardmodeArmorTitaniumCooldownRemainingTicks => _titaniumStormCooldownTicks;
    public int VanillaMiscCounter => _miscCounter;
    public float VanillaMiscCounterNormalized => _miscCounter / 300f;
    public int TitaniumStormShardCount => CountOwnedTitaniumStormShards();

    /// <summary>Test/showcase overrides for deterministic petal spawn geometry.</summary>
    public bool UseHardmodeArmorPetalStartOverrideForTest { get; set; }
    public Vector3 HardmodeArmorPetalStartOverrideForTest { get; set; }
    public bool UseHardmodeArmorPetalTargetOverrideForTest { get; set; }
    public Vector3 HardmodeArmorPetalTargetOverrideForTest { get; set; }
    public Vector3 LastHardmodeArmorPetalStart { get; private set; }
    public Vector3 LastHardmodeArmorPetalTarget { get; private set; }

    public void ResetHardmodeArmorSetStateForTest()
    {
        _orichalcumPetalCooldownTicks = 0;
        _titaniumStormCooldownTicks = 0;
        _hardmodeArmorTickAccumulator = 0f;
        _miscCounter = 0;
        _nextTitaniumStormShardSerial = 0;
        HardmodeArmorPalladiumProcs = 0;
        HardmodeArmorOrichalcumPetalsSpawned = 0;
        HardmodeArmorTitaniumProcs = 0;
        HardmodeArmorTitaniumShardsSpawned = 0;
        HardmodeArmorTitaniumBlockedHits = 0;
        UseHardmodeArmorPetalStartOverrideForTest = false;
        UseHardmodeArmorPetalTargetOverrideForTest = false;
        HardmodeArmorPetalStartOverrideForTest = Vector3.Zero;
        HardmodeArmorPetalTargetOverrideForTest = Vector3.Zero;
        LastHardmodeArmorPetalStart = Vector3.Zero;
        LastHardmodeArmorPetalTarget = Vector3.Zero;
    }

    /// <summary>Deterministic test hook: emulate 60 Hz Player.Update ticks (miscCounter + cooldowns).</summary>
    public void AdvanceHardmodeArmorSetTicksForTest(int ticks)
    {
        if (ticks > 0) AdvanceHardmodeArmorSetTicks(ticks);
    }

    /// <summary>Per-frame tick called from TickAccessoryFollowupEffects.</summary>
    private void TickHardmodeArmorSetEffects(float dt)
    {
        if (dt <= 0f) return;
        _hardmodeArmorTickAccumulator += dt * 60f;
        int ticks = (int)_hardmodeArmorTickAccumulator;
        if (ticks <= 0) return;
        _hardmodeArmorTickAccumulator -= ticks;
        AdvanceHardmodeArmorSetTicks(ticks);
    }

    private void AdvanceHardmodeArmorSetTicks(int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            // Vanilla Player.UpdateMiscCounter: miscCounter wraps 0..299.
            _miscCounter++;
            if (_miscCounter >= 300) _miscCounter = 0;
            if (_orichalcumPetalCooldownTicks > 0) _orichalcumPetalCooldownTicks--;
            if (_titaniumStormCooldownTicks > 0) _titaniumStormCooldownTicks--;
        }
    }

    /// <summary>
    /// Vanilla Player.OnHit (Player.cs 4880-4945) for the hardmode ore set
    /// triggers. Called from Entity.ReceiveDamage on player-owned damage with
    /// target life &gt; 5, excluding the vanilla OnHit-exempt projectiles.
    /// </summary>
    internal void NotifyHardmodeArmorSetOnHit(bool titaniumBlockedTarget, Vector3 hitCenter)
    {
        if (!GodotObject.IsInstanceValid(this)) return;

        if (Equipment.OnHitTitaniumStorm)
        {
            if (titaniumBlockedTarget || _titaniumStormCooldownTicks > 0)
            {
                HardmodeArmorTitaniumBlockedHits++;
            }
            else
            {
                _titaniumStormCooldownTicks = TitaniumStormCooldownTicks;
                ApplyBuff(TitaniumStormBuffId, TitaniumStormBuffSeconds);
                if (CountOwnedTitaniumStormShards() < TitaniumStormMaxShards)
                    SpawnTitaniumStormShard();
                HardmodeArmorTitaniumProcs++;
            }
        }

        if (Equipment.OnHitRegen)
        {
            ApplyBuff(PalladiumRapidHealingBuffId, PalladiumRapidHealingSeconds);
            HardmodeArmorPalladiumProcs++;
        }

        if (Equipment.OnHitPetal && _orichalcumPetalCooldownTicks <= 0)
        {
            _orichalcumPetalCooldownTicks = OrichalcumPetalCooldownTicks;
            SpawnOrichalcumPetal(hitCenter);
        }
    }

    private Main? GetHardmodeArmorMain() =>
        _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);

    private Vector3 ComputeOrichalcumPetalStart(Vector3 targetCenter)
    {
        Vector3 aim = AimDirection;
        float horizontal = aim.X;
        if (Mathf.Abs(horizontal) < 0.001f)
            horizontal = LastMoveDirection.X;
        int facing = horizontal < -0.001f ? -1 : 1;

        Camera3D? camera = GetViewport()?.GetCamera3D();
        if (camera == null)
        {
            float halfWidthWorld = 640f * OrichalcumPetalProjectile.PxWorld;
            return targetCenter - new Vector3(facing * halfWidthWorld, 0f, 0f);
        }

        Vector2 viewSize = GetViewport().GetVisibleRect().Size;
        if (viewSize.X < 1f || viewSize.Y < 1f)
            viewSize = new Vector2(1280f, 720f);
        // Vanilla: num2 = screenPosition.X; if (direction < 0) num2 += screenWidth.
        float edgeX = facing > 0 ? 0f : viewSize.X;
        float screenY = GD.Randf() * viewSize.Y;
        Vector2 screenPoint = new(edgeX, screenY);
        Vector3 origin = camera.ProjectRayOrigin(screenPoint);
        Vector3 normal = camera.ProjectRayNormal(screenPoint);
        Vector3 forward = -camera.GlobalBasis.Z.Normalized();
        float denominator = normal.Dot(forward);
        float depth = (targetCenter - origin).Dot(forward);
        if (Mathf.Abs(denominator) > 1e-4f && depth > 0f)
        {
            float t = depth / denominator;
            if (t > 0f)
                return origin + normal * t;
        }
        return origin;
    }

    private void SpawnOrichalcumPetal(Vector3 hitCenter)
    {
        var main = GetHardmodeArmorMain();
        if (main == null) return;

        Vector3 target = UseHardmodeArmorPetalTargetOverrideForTest
            ? HardmodeArmorPetalTargetOverrideForTest
            : hitCenter;
        Vector3 start = UseHardmodeArmorPetalStartOverrideForTest
            ? HardmodeArmorPetalStartOverrideForTest
            : ComputeOrichalcumPetalStart(target);

        Camera3D? camera = GetViewport()?.GetCamera3D();
        Vector3 deltaPx = (target - start) / OrichalcumPetalProjectile.PxWorld;
        // Vanilla: Main.rand.Next(-50, 51) * 0.1f on both axes (+-5 px).
        float jitterX = GD.RandRange(-50, 50) * 0.1f;
        float jitterY = GD.RandRange(-50, 50) * 0.1f;
        Vector3 screenRight = camera != null
            ? camera.GlobalBasis.X.Normalized()
            : Vector3.Right;
        Vector3 screenUp = camera != null
            ? camera.GlobalBasis.Y.Normalized()
            : Vector3.Up;
        deltaPx += screenRight * jitterX + screenUp * jitterY;
        Vector3 velocityPx = deltaPx.LengthSquared() > 1e-6f
            ? deltaPx.Normalized() * OrichalcumPetalProjectile.SpeedPxPerUpdate
            : Vector3.Forward * OrichalcumPetalProjectile.SpeedPxPerUpdate;

        var petal = new OrichalcumPetalProjectile
        {
            Name = "OrichalcumPetal221",
            OwnerPlayer = this,
            Damage = OrichalcumPetalDamage,
            Knockback = 0f,
            VelocityPxPerUpdate = velocityPx,
        };
        main.AddChild(petal);
        petal.GlobalPosition = start;
        LastHardmodeArmorPetalStart = start;
        LastHardmodeArmorPetalTarget = target;
        HardmodeArmorOrichalcumPetalsSpawned++;
    }

    internal int AllocateTitaniumStormShardSerial() => _nextTitaniumStormShardSerial++;

    private int CountOwnedTitaniumStormShards()
    {
        int count = 0;
        var tree = GetTree();
        if (tree == null) return 0;
        foreach (Node node in tree.GetNodesInGroup(TitaniumStormShardProjectile.GroupName))
        {
            if (node is TitaniumStormShardProjectile shard &&
                shard.OwnerPlayer == this && !shard.Finished &&
                !shard.IsQueuedForDeletion())
                count++;
        }
        return count;
    }

    private void SpawnTitaniumStormShard()
    {
        var main = GetHardmodeArmorMain();
        if (main == null) return;
        var shard = new TitaniumStormShardProjectile
        {
            Name = "TitaniumStormShard908",
            OwnerPlayer = this,
            Damage = TitaniumStormShardDamage,
            Knockback = TitaniumStormShardKnockback,
            CreationSerial = AllocateTitaniumStormShardSerial(),
        };
        main.AddChild(shard);
        shard.GlobalPosition = GlobalPosition + Vector3.Up * 0.7f;
        HardmodeArmorTitaniumShardsSpawned++;
    }
}
