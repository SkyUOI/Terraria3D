using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Scourge of the Corruptor Projectile 306 (Eater):
/// - SetDefaults: width/height 14, aiStyle 2, friendly, penetrate 1, melee, alpha 255,
///   ignoreWater, extraUpdates 1 (2 updates per 60 Hz tick), timeLeft 3600.
/// - AI_002 type 306: fade alpha -= 50 each update (floor 0), rotation = velocity
///   angle + PI/4. Penetrate 1 (no local/static immunity) bypasses the generic player
///   target immunity (vanilla flag3) and is removed on impact.
/// - Kill (enemy hit, tile hit, timeout): plays sound 3, then when owner == myPlayer
///   spawns 2..4 Projectile 307 tiny eaters (1% chance of 15) with damage * 0.75 and
///   (int)(knockBack * 0.35), random burst velocity ±35*0.02*10 = ±7 px/update per axis.
/// 3D mapping: 2D aim-plane burst components map to the camera right/up axes; the main
/// eater flies along the 3D aim direction with 14 * 2 updates = 28 px/tick effective.
/// </summary>
public partial class ScourgeProjectile : Node3D
{
    public const int VanillaProjectileId = 306;
    public const int TinyEaterProjectileId = 307;
    public const float PxWorld = 0.5f / 16f;
    public const int DefaultExtraUpdates = 1;
    public const int DefaultTimeLeftUpdates = 3600;
    public const float DefaultShootSpeedPxPerUpdate = 14f;
    public const float TinyEaterDamageMultiplier = 0.75f;
    public const float TinyEaterKnockbackMultiplier = 0.35f;
    public const int TinyEaterMinCount = 2;
    public const int TinyEaterMaxCount = 4;
    public const int TinyEaterJackpotCount = 15;
    public const int TinyEaterJackpotChancePercent = 1;
    public const int BurstRollMin = -35;
    public const int BurstRollMax = 35;
    public const float BurstVelocityFactor = 0.02f * 10f;

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "ScourgeoftheCorruptor";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; } = 70;
    public int CritChance { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public float Knockback { get; set; } = 5f;
    public int ArmorPenetration { get; set; }
    public Vector3 InitialDirection { get; set; } = Vector3.Forward;
    public float InitialSpeedPxPerUpdate { get; set; } = DefaultShootSpeedPxPerUpdate;
    public Vector3 VelocityPxPerUpdate { get; private set; }
    public int ExtraUpdates { get; private set; } = DefaultExtraUpdates;
    public int RemainingUpdates { get; private set; } = DefaultTimeLeftUpdates;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public float Alpha { get; private set; } = 255f;
    public float RotationRadians { get; private set; }
    public bool Finished { get; private set; }
    public int HitsRegistered { get; private set; }
    public int SpawnedTinyEaters { get; private set; }
    public int LastTinyEaterDamage { get; private set; }
    public float LastTinyEaterKnockback { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public bool FinishedByTimeout { get; private set; }
    public bool FinishedByTerrain { get; private set; }
    public bool FinishedByEnemy { get; private set; }

    /// <summary>Test override: &gt;0 forces the burst count (including 15 for jackpot).</summary>
    public int BurstCountOverrideForTest { get; set; } = -1;
    /// <summary>Test override for each ±35 burst velocity roll; int.MinValue = random.</summary>
    public int BurstVelocityRollOverrideForTest { get; set; } = int.MinValue;

    private double _tickAccumulator;
    private MeshInstance3D? _quad;
    private StandardMaterial3D? _material;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        AddToGroup("scourge_projectile");
        if (InitialDirection.LengthSquared() < 0.0001f) InitialDirection = Vector3.Forward;
        InitialDirection = InitialDirection.Normalized();
        VelocityPxPerUpdate = InitialDirection * Math.Max(0f, InitialSpeedPxPerUpdate);
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        Texture2D? texture = LocalAssets.Image("Projectile_306");
        if (texture != null)
        {
            _material = new StandardMaterial3D
            {
                AlbedoTexture = texture,
                AlbedoColor = new Color(1f, 1f, 1f, 0f),
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
                EmissionEnabled = true,
                Emission = new Color(0.25f, 0.42f, 0.1f),
                EmissionEnergyMultiplier = 0.7f,
            };
            _quad = new MeshInstance3D
            {
                Name = "ScourgeEaterQuad",
                Mesh = new QuadMesh { Size = new Vector2(34f * PxWorld, 34f * PxWorld) },
                MaterialOverride = _material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(_quad);
        }
        _light = new OmniLight3D
        {
            Name = "ScourgeEaterLight",
            LightColor = new Color(0.55f, 0.78f, 0.3f),
            LightEnergy = 0.5f,
            OmniRange = 2.4f,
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
        if (ticks > 8) ticks = 8;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisual();
    }

    public void ForceKillForTest(bool spawnBurst = true) => Finish(spawnBurst);

    public void SetRemainingUpdatesForTest(int updates) =>
        RemainingUpdates = Math.Max(1, updates);

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        int updates = ExtraUpdates + 1;
        for (int i = 0; i < updates && !Finished; i++)
            StepUpdate();
        if (!Finished) UpdateVisual();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish(false);
            return;
        }

        if (Alpha <= 200f)
        {
            // Vanilla spawns 4 trailing dust puffs per update while alpha <= 200.
        }
        Alpha = Mathf.Max(0f, Alpha - 50f);
        float vy2D = -VelocityPxPerUpdate.Y;
        RotationRadians = Mathf.Atan2(vy2D, VelocityPxPerUpdate.X) + 0.785f;

        Vector3 step = VelocityPxPerUpdate * PxWorld;
        float dist = step.Length();
        bool terrainHit = false;
        if (dist > 0.00001f)
        {
            Vector3 dir = step / dist;
            terrainHit = RaycastsTerrain(GlobalPosition, dir, dist + 14f * 0.5f * PxWorld + 0.05f);
        }
        if (terrainHit)
        {
            FinishedByTerrain = true;
            Finish(true);
            return;
        }
        GlobalPosition += step;

        if (TryHitHostile())
        {
            FinishedByEnemy = true;
            Finish(true);
            return;
        }

        UpdatesProcessed++;
        RemainingUpdates--;
        if (RemainingUpdates <= 0)
        {
            FinishedByTimeout = true;
            Finish(true);
        }
        UpdateVisual();
    }

    private bool RaycastsTerrain(Vector3 start, Vector3 dir, float distance)
    {
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return tool.Raycast(start, dir, distance) != null;
    }

    private bool TryHitHostile()
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.6f;
            float radius = 14f * 0.5f * PxWorld + 0.35f;
            if (targetCenter.DistanceTo(GlobalPosition) > radius) continue;

            int damage = Damage;
            if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
                damage = OwnerPlayer.ApplyMeleeProjectileEffects(hostile, damage);
            bool crit = DamageCalculator.RollHitCrit(false, CritChance);
            Vector3 dir = VelocityPxPerUpdate.LengthSquared() > 0.0001f
                ? VelocityPxPerUpdate.Normalized()
                : Vector3.Up;
            if (targetCenter.DistanceTo(GlobalPosition) > 0.001f)
                dir = (targetCenter - GlobalPosition).Normalized();
            hostile.ReceiveDamage(damage, dir, Knockback, DamageType.Melee,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance, armorPenetration: ArmorPenetration);
            LastHitTypeId = hostile.TypeId;
            HitsRegistered++;
            return true;
        }
        return false;
    }

    private void Finish(bool spawnBurst)
    {
        if (Finished) return;
        Finished = true;
        if (spawnBurst && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
            SpawnTinyEaters();
        if (_quad != null && GodotObject.IsInstanceValid(_quad)) _quad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }

    private void SpawnTinyEaters()
    {
        Main? main = OwnerPlayer?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null) return;
        int count;
        if (BurstCountOverrideForTest > 0)
            count = BurstCountOverrideForTest;
        else
        {
            count = GD.RandRange(TinyEaterMinCount, TinyEaterMaxCount);
            if (GD.RandRange(1, 100) == 100)
                count = TinyEaterJackpotCount;
        }
        int tinyDamage = (int)(Damage * TinyEaterDamageMultiplier);
        float tinyKnockback = (int)(Knockback * TinyEaterKnockbackMultiplier);
        LastTinyEaterDamage = tinyDamage;
        LastTinyEaterKnockback = tinyKnockback;
        Camera3D? cam = OwnerPlayer?.GetViewport()?.GetCamera3D();
        Vector3 right = cam != null ? cam.GlobalBasis.X.Normalized() : Vector3.Right;
        Vector3 up = cam != null ? cam.GlobalBasis.Y.Normalized() : Vector3.Up;
        for (int i = 0; i < count; i++)
        {
            float rollX = NextBurstRoll();
            float rollY = NextBurstRoll();
            Vector3 velocityPx = right * (rollX * BurstVelocityFactor) +
                up * (rollY * BurstVelocityFactor);
            var tiny = new ScourgeTinyEaterProjectile
            {
                Name = "ScourgeTinyEater307",
                OwnerPlayer = OwnerPlayer,
                SourceItemId = SourceItemId,
                Damage = tinyDamage,
                CritChance = CritChance,
                ApplyDamageVariance = ApplyDamageVariance,
                Knockback = tinyKnockback,
                ArmorPenetration = ArmorPenetration,
                VelocityPxPerUpdate = velocityPx,
            };
            main.AddChild(tiny);
            tiny.GlobalPosition = GlobalPosition;
            SpawnedTinyEaters++;
        }
    }

    private float NextBurstRoll()
    {
        if (BurstVelocityRollOverrideForTest != int.MinValue)
            return Math.Clamp(BurstVelocityRollOverrideForTest, BurstRollMin, BurstRollMax);
        return GD.RandRange(BurstRollMin, BurstRollMax);
    }

    private void UpdateVisual()
    {
        float opacity = 1f - Mathf.Clamp(Alpha / 255f, 0f, 1f);
        if (_material != null)
            _material.AlbedoColor = new Color(1f, 1f, 1f, opacity);
        if (_light != null)
            _light.LightEnergy = 0.5f * opacity;
    }
}
