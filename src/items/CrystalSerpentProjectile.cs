using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Crystal Serpent (Item 3209) Projectile 521 + shard Projectile 522:
/// - Item 3209: magic mana 9, useStyle 5, damage 40, useTime/useAnimation 29,
///   shoot 521, shootSpeed 8.5, knockBack 4.4, autoReuse.
/// - Projectile 521: width/height 14, aiStyle 29, alpha 255 -> 0 by -50/update,
///   extraUpdates 1, magic, penetrate 1. It dies on its first enemy or tile hit or
///   timeout; OnKill plays SoundID.Item110 and spawns Main.rand.Next(3, 6) = 3-5
///   Projectile 522 with random direction (rand(-100,101) per axis normalized),
///   speed Next(70,101) * 0.1 = 7.0..10.0 px/update, damage (int)(damage * 0.8),
///   knockBack * 0.8.
/// - Projectile 522: width/height 8, aiStyle 29, penetrate 1, no extraUpdates;
///   ai[1] < 0 -> increments each update and kills when > 40; velocity.Y += 0.2,
///   capped at 18 px/update, velocity.X *= 0.98; terrain collision reverses the
///   changed axis with no damping; OnKill plays SoundID.Item118 and spawns dust 254/255.
///   The vanilla sprite alpha stays 255 (the projectile itself is invisible; its
///   visible trail is the 254/255 dust emitted every update).
/// 3D mapping: 2D X maps to the horizontal plane / camera right, 2D Y to world
/// vertical; shards burst in the camera right/up plane; pulse sprite uses the
/// authentic 16x16 Projectile_521.png as a fixed-Y HD2D billboard with vanilla alpha
/// fade, shards emit authentic 254/255 vanilla dust puffs.
/// </summary>
public partial class CrystalSerpentProjectile : Node3D
{
    public const int VanillaPulseProjectileId = 521;
    public const int VanillaShardProjectileId = 522;
    public const float PxWorld = 0.5f / 16f;
    public const int PulseWidthPx = 14;
    public const int PulseHeightPx = 14;
    public const int PulseExtraUpdates = 1;
    public const int PulsePierce = 1;
    public const int PulseAlphaStep = 50;
    public const float PulseShootSpeedPxPerUpdate = 8.5f;
    public const int PulseLifetimeTicks = 3600;
    public const int ShardWidthPx = 8;
    public const int ShardHeightPx = 8;
    public const int ShardPierce = 1;
    public const int ShardMaxUpdates = 40;
    public const float ShardGravityPxPerUpdate = 0.2f;
    public const float ShardMaxFallPxPerUpdate = 18f;
    public const float ShardHorizontalDragPerUpdate = 0.98f;
    public const float ShardMinSpeedPxPerUpdate = 7f;
    public const float ShardMaxSpeedPxPerUpdate = 10f;
    public const float ShardDamageMultiplier = 0.8f;
    public const float ShardKnockbackMultiplier = 0.8f;
    public const int ShardMinCount = 3;
    public const int ShardMaxCount = 5;
    public const string PulseKillSoundName = "Item_110";
    public const string ShardKillSoundName = "Item_118";
    public const float TargetHitRadiusWorld = 0.55f;

    public Player OwnerPlayer { get; set; } = null!;
    public int ProjectileId { get; set; } = VanillaPulseProjectileId;
    public int Damage { get; set; }
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; }
    public int ArmorPenetration { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int PierceRemaining { get; private set; }
    public int Alpha { get; private set; } = 255;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TimeLeftTicks { get; private set; } = PulseLifetimeTicks;
    public int HitsRegistered { get; private set; }
    public int BounceCount { get; private set; }
    public int TotalShardsSpawned { get; private set; }
    public int DustPuffsSpawned { get; private set; }
    public bool Finished { get; private set; }
    public bool IsShard => ProjectileId == VanillaShardProjectileId;
    public bool IsPulse => ProjectileId == VanillaPulseProjectileId;
    public int ExtraUpdates => IsShard ? 0 : PulseExtraUpdates;
    public float CurrentOpacity => IsShard ? 0f : Mathf.Clamp((255 - Alpha) / 255f, 0f, 1f);
    public float HitRadiusWorld => (IsShard ? ShardWidthPx : PulseWidthPx) * 0.5f * PxWorld;

    /// <summary>Test override for OnKill shard count (3..5 normally).</summary>
    public int ShardCountOverrideForTest { get; set; } = -1;
    /// <summary>Test override for OnKill shard speed in px/update (7..10 normally).</summary>
    public float ShardSpeedPxOverrideForTest { get; set; } = -1f;
    /// <summary>Test override for shard direction; Vector3.Zero keeps the random 2D direction.</summary>
    public Vector3 ShardDirectionOverrideForTest { get; set; } = Vector3.Zero;

    private double _tickAccumulator;
    private bool _shardsSpawned;
    private bool _killSoundPlayed;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _quadMaterial;
    private OmniLight3D? _light;
    private readonly System.Collections.Generic.HashSet<ulong> _hitIds = new();

    public static CrystalSerpentProjectile CreatePulse(Player owner, Vector3 origin,
        Vector3 aimDirection, float shootSpeedPxPerUpdate, int damage, int critChance,
        float knockback, int armorPenetration)
    {
        if (aimDirection.LengthSquared() < 1e-5f) aimDirection = Vector3.Forward;
        var pulse = new CrystalSerpentProjectile
        {
            Name = "CrystalSerpent521",
            OwnerPlayer = owner,
            ProjectileId = VanillaPulseProjectileId,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            VelocityPxPerUpdate = aimDirection.Normalized() * shootSpeedPxPerUpdate,
            PierceRemaining = PulsePierce,
        };
        return pulse;
    }

    public static CrystalSerpentProjectile CreateShard(Player owner, Vector3 origin,
        Vector3 directionPxPerUpdate, int damage, int critChance, float knockback,
        int armorPenetration)
    {
        var shard = new CrystalSerpentProjectile
        {
            Name = "CrystalSerpent522",
            OwnerPlayer = owner,
            ProjectileId = VanillaShardProjectileId,
            Damage = damage,
            CritChance = critChance,
            Knockback = knockback,
            ArmorPenetration = armorPenetration,
            VelocityPxPerUpdate = directionPxPerUpdate,
            PierceRemaining = ShardPierce,
            Alpha = 255,
        };
        return shard;
    }

    public override void _Ready()
    {
        AddToGroup("crystal_serpent_projectile");
        if (PierceRemaining <= 0)
            PierceRemaining = IsShard ? ShardPierce : PulsePierce;
        if (IsShard)
            Alpha = 255;
        BuildVisual();
    }

    private void BuildVisual()
    {
        if (IsShard)
        {
            // Projectile 522 alpha remains 255 in vanilla AI_029, so the projectile
            // sprite is invisible; only its authentic dust trail is rendered.
            return;
        }
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_521", 1);
        if (frames.Length == 0) return;
        _quadMaterial = new StandardMaterial3D
        {
            AlbedoTexture = frames[0].Albedo,
            AlbedoColor = new Color(1f, 1f, 1f, CurrentOpacity),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            EmissionEnabled = true,
            Emission = new Color(0.55f, 0.85f, 1f),
            EmissionEnergyMultiplier = 1.5f,
        };
        _quad = new MeshInstance3D
        {
            Name = "CrystalSerpentPulseQuad",
            Mesh = new QuadMesh
            {
                Size = new Vector2(16f * PxWorld, 16f * PxWorld),
            },
            MaterialOverride = _quadMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = CurrentOpacity > 0.01f,
        };
        AddChild(_quad);
        _light = new OmniLight3D
        {
            Name = "CrystalSerpentPulseLight",
            LightColor = new Color(0.62f, 0.88f, 1f),
            LightEnergy = 1.1f,
            OmniRange = 3.2f,
            ShadowEnabled = false,
        };
        AddChild(_light);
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

    public void ForceFinishForTest()
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        QueueFree();
    }

    private void StepTick()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish(skipShardBurst: true);
            return;
        }
        TicksProcessed++;
        if (IsPulse)
        {
            TimeLeftTicks--;
            if (TimeLeftTicks <= 0)
            {
                Finish();
                return;
            }
        }
        for (int update = 0; update <= ExtraUpdates && !Finished; update++)
            StepUpdate();
        UpdatePulseVisual();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        UpdatesProcessed++;
        if (IsPulse)
        {
            // AI_029 type 521: alpha -= 50 per update, clamped to 0.
            Alpha = Mathf.Max(0, Alpha - PulseAlphaStep);
        }
        else
        {
            // AI_029 type 522: ai[1] increments; die once > 40; gravity + drag.
            if (UpdatesProcessed > ShardMaxUpdates)
            {
                Finish();
                return;
            }
            VelocityPxPerUpdate = new Vector3(
                VelocityPxPerUpdate.X * ShardHorizontalDragPerUpdate,
                VelocityPxPerUpdate.Y - ShardGravityPxPerUpdate,
                VelocityPxPerUpdate.Z * ShardHorizontalDragPerUpdate);
            if (VelocityPxPerUpdate.Y < -ShardMaxFallPxPerUpdate)
                VelocityPxPerUpdate = new Vector3(
                    VelocityPxPerUpdate.X, -ShardMaxFallPxPerUpdate,
                    VelocityPxPerUpdate.Z);
            EmitShardDust();
        }

        Vector3 previous = GlobalPosition;
        Vector3 stepWorld = VelocityPxPerUpdate * PxWorld;
        Vector3 next = previous + stepWorld;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;

        if (main?.Terrain != null && stepWorld.LengthSquared() > 1e-9f)
        {
            using var tool = main.Terrain.GetVoxelTool();
            if (tool != null)
            {
                float dist = stepWorld.Length();
                Vector3 dir = stepWorld / dist;
                var hit = tool.Raycast(GlobalPosition, dir, dist + HitRadiusWorld);
                if (hit != null)
                {
                    if (IsShard)
                    {
                        // Projectile 522 tile bounce reverses the changed axis with no
                        // damping (Projectile.cs HandleMovement type 522).
                        Vector3 normal = hit.Normal.LengthSquared() > 0.01f
                            ? hit.Normal.Normalized()
                            : -dir;
                        float dot = VelocityPxPerUpdate.Dot(normal);
                        if (dot < 0f)
                            VelocityPxPerUpdate -= 2f * dot * normal;
                        GlobalPosition = GlobalPosition + dir *
                            Mathf.Max(0f, hit.Distance - 0.04f) + normal * 0.01f;
                        BounceCount++;
                        return;
                    }
                    GlobalPosition = GlobalPosition + dir *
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
            {
                Finish();
                return;
            }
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
            if (!_hitIds.Add(hostile.GetInstanceId())) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float t = abLenSq > 1e-6f
                ? Mathf.Clamp((targetCenter - lineStart).Dot(ab) / abLenSq, 0f, 1f)
                : 0f;
            Vector3 closest = lineStart + ab * t;
            if (targetCenter.DistanceTo(closest) > HitRadiusWorld + TargetHitRadiusWorld)
            {
                _hitIds.Remove(hostile.GetInstanceId());
                continue;
            }
            Vector3 kb = VelocityPxPerUpdate.LengthSquared() > 1e-5f
                ? VelocityPxPerUpdate.Normalized()
                : Vector3.Forward;
            hostile.ReceiveDamage(Damage, kb, Knockback, DamageType.Magic,
                playerAttack: true, respectInvincibility: true,
                crit: DamageCalculator.RollHitCrit(false, CritChance),
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            HitsRegistered++;
            hitAny = true;
            PierceRemaining--;
            OwnerPlayer.OnMagicProjectileHit(targetCenter);
            OwnerPlayer.TrySpawnManaCloakStarProc(targetCenter);
            if (PierceRemaining <= 0)
                break;
        }
        return hitAny;
    }

    private void EmitShardDust()
    {
        if (UpdatesProcessed % 2 != 0) return;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer?.MainScene;
        if (main == null) return;
        // AI_029 type 522 spawns 2 dust 254 + 1 dust 255 per update; one authentic
        // vanilla dust puff every other update keeps the 3D trail readable.
        VanillaDustBurst.Spawn(main, GlobalPosition, 254, 1,
            0.5f, 0.28f, 1.0f, 1.15f, "crystal_shard_dust", noGravity: true);
        VanillaDustBurst.Spawn(main, GlobalPosition, 255, 1,
            0.5f, 0.28f, 1.0f, 0.9f, "crystal_shard_dust", noGravity: true);
        DustPuffsSpawned += 2;
    }

    private void UpdatePulseVisual()
    {
        if (_quad == null || !GodotObject.IsInstanceValid(_quad)) return;
        if (_quadMaterial != null)
            _quadMaterial.AlbedoColor = new Color(1f, 1f, 1f, CurrentOpacity);
        _quad.Visible = CurrentOpacity > 0.01f;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.Visible = CurrentOpacity > 0.01f;
    }

    private void Finish(bool skipShardBurst = false)
    {
        if (Finished) return;
        Finished = true;
        HideVisual();
        if (IsPulse && !skipShardBurst)
            SpawnShardsOnKill();
        QueueFree();
    }

    private void SpawnShardsOnKill()
    {
        if (_shardsSpawned) return;
        _shardsSpawned = true;
        if (!_killSoundPlayed)
        {
            audio.SoundManager.PlayLegacyNamedCue(PulseKillSoundName, GlobalPosition);
            _killSoundPlayed = true;
        }
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return;
        var main = GetTree()?.CurrentScene as Main ?? OwnerPlayer.MainScene;
        if (main == null) return;

        int count = ShardCountOverrideForTest > 0
            ? ShardCountOverrideForTest
            : GD.RandRange(ShardMinCount, ShardMaxCount);
        int shardDamage = Mathf.Max(1, (int)((double)Damage * ShardDamageMultiplier));
        float shardKnockback = Knockback * ShardKnockbackMultiplier;
        Vector3 right = Vector3.Right;
        Vector3 up = Vector3.Up;
        Camera3D? cam = OwnerPlayer.GetViewport()?.GetCamera3D();
        if (cam != null)
        {
            right = cam.GlobalBasis.X.Normalized();
            up = cam.GlobalBasis.Y.Normalized();
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 direction;
            if (ShardDirectionOverrideForTest.LengthSquared() > 1e-6f)
            {
                direction = ShardDirectionOverrideForTest.Normalized();
            }
            else
            {
                float rx;
                float ry;
                do
                {
                    rx = GD.RandRange(-100, 101);
                    ry = GD.RandRange(-100, 101);
                } while (Mathf.Abs(rx) < 0.001f && Mathf.Abs(ry) < 0.001f);
                Vector2 planar = new Vector2(rx, ry).Normalized();
                direction = (right * planar.X + up * planar.Y).Normalized();
            }
            float speedPx = ShardSpeedPxOverrideForTest >= 0f
                ? ShardSpeedPxOverrideForTest
                : (float)GD.RandRange(70, 101) * 0.1f;
            var shard = CreateShard(OwnerPlayer, GlobalPosition,
                direction * speedPx, shardDamage, CritChance, shardKnockback,
                ArmorPenetration);
            main.AddChild(shard);
            shard.GlobalPosition = GlobalPosition;
            TotalShardsSpawned++;
        }
        OwnerPlayer.NotifyCrystalSerpentShardsSpawned(TotalShardsSpawned);
    }

    private void HideVisual()
    {
        if (_quad != null && GodotObject.IsInstanceValid(_quad))
            _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light))
            _light.Visible = false;
    }
}
