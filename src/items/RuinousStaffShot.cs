using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Ruinous Staff shot, Projectile 1120 (aiStyle 29 GemStaffs):
/// - SetDefaults: width/height 10, aiStyle 29, alpha 255, friendly,
///   usesLocalNPCImmunity localNPCHitCooldown 60, timeLeft 75, extraUpdates 1.
///   Spawned by AI_206_ForbiddenMinion at ai[0] == 120 with velocity
///   Vector2.Zero.MoveTowards(target.Center - minion.Center, 32f) and
///   GemStaffFeatures { FastThenSlow = true }.
/// - AI_029 type 1120: soundDelay 0 plays SoundID.Item72 and emits four Dust 170
///   in a cross pattern; every update emits 1 Dust 170 (DustID 170 = 86 + 84
///   via type == 1120 ? num = 170); FastThenSlow multiplies velocity by 0.97 while
///   speed > 0.1 px/update, otherwise scale -= 0.005 and dies below 0.1; when
///   slow (<1 px/update) Kill emits 15 + 30 Dust 170.
/// - Draw uses GemStaffShotDrawer "RainbowRod" with Orange color/trail.
/// 3D mapping: two vanilla updates per 60 Hz tick (extraUpdates 1); 2D per-update
/// velocity maps to 3D world velocity in px/update; collision uses a 5 px radius
/// capsule against hostile centers with the vanilla 60-update local immunity and
/// on-hit whip tag damage; sprite Projectile_1120 is a camera-facing emissive
/// billboard with an additive orange trail beam.
/// </summary>
public partial class RuinousStaffShot : Node3D
{
    public const int VanillaProjectileId = 1120;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 10;
    public const int HeightPx = 10;
    public const int ExtraUpdates = 1;
    public const int MaxUpdatesPerTick = ExtraUpdates + 1;
    public const int VanillaTimeLeftUpdates = 75;
    public const int LocalImmunityUpdates = 60;
    public const float InitialSpeedCapPxPerUpdate = 32f;
    public const float FastThenSlowDragPerUpdate = 0.97f;
    public const float ScaleDecayPerUpdate = 0.005f;
    public const float MinScale = 0.1f;
    public const float SlowVelocityThresholdPx = 0.1f;
    public const int CollisionRadiusPx = 5;
    public const float KillBurstHalfExtentPx = 56f;
    public const string SoundSpawnName = "Item72";

    public Player OwnerPlayer { get; set; } = null!;
    public string SourceItemId { get; set; } = "ForbiddenMinion";
    public int ProjectileId => VanillaProjectileId;
    public int Damage { get; set; } = 40;
    public float Knockback { get; set; } = 4f;
    public int ArmorPenetration { get; set; }
    public bool ApplyDamageVariance { get; set; } = true;
    public bool FastThenSlow { get; set; } = true;
    public Vector3 VelocityPxPerUpdate { get; set; }
    public float ShotScale { get; private set; } = 1f;
    public float CurrentOpacity => Mathf.Clamp(ShotScale, 0f, 1f);
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int UpdatesRemaining => Mathf.Max(0, VanillaTimeLeftUpdates - UpdatesProcessed);
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int DustBurstsSpawned { get; private set; }
    public int SoundCount { get; private set; }
    public int WhipTagDamageApplied { get; private set; }
    public int KillBursts { get; private set; }
    public int KillBurstHits { get; private set; }
    public string LastKillBurstHitTypeId { get; private set; } = string.Empty;
    public float KillBurstRadiusWorld => KillBurstHalfExtentPx * PxWorld;
    public bool Finished { get; private set; }
    public int ActiveTargetImmunities => _immunityUpdates.Count;

    private double _tickAccumulator;
    private readonly Dictionary<ulong, int> _immunityUpdates = new();
    private MeshInstance3D? _spriteQuad;
    private StandardMaterial3D? _spriteMaterial;
    private OmniLight3D? _light;
    private bool _spawnBurstDone;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("ruinous_staff_shot");
        AddToGroup("forbidden_minion_shot");
        AddToGroup("magic_projectile");
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        Texture2D? sheet = LocalAssets.Image("Projectile_1120");
        _spriteMaterial = new StandardMaterial3D
        {
            AlbedoTexture = sheet,
            AlbedoColor = new Color(1f, 0.62f, 0.22f, 0.95f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.5f, 0.15f),
            EmissionEnergyMultiplier = 2.4f,
        };
        _spriteQuad = new MeshInstance3D
        {
            Name = "RuinousStaffShotQuad",
            Mesh = new QuadMesh { Size = new Vector2(72f * PxWorld, 72f * PxWorld) },
            MaterialOverride = _spriteMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(_spriteQuad);
        _light = new OmniLight3D
        {
            Name = "RuinousStaffShotLight",
            LightColor = new Color(1f, 0.52f, 0.18f),
            LightEnergy = 1.6f,
            OmniRange = 4.5f,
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
        if (ticks > 6) ticks = 6;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
        UpdateVisual();
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        for (int u = 0; u < MaxUpdatesPerTick && !Finished; u++)
            StepUpdate();
        UpdateVisual();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        if (!_spawnBurstDone)
        {
            _spawnBurstDone = true;
            SoundManager.PlaySoundIdStyle(SoundSpawnName, GlobalPosition);
            SoundCount++;
            SpawnDust(5, "RuinousShotDust", 1.7f);
        }
        DecrementImmunities();
        UpdatesProcessed++;

        if (FastThenSlow)
        {
            if (VelocityPxPerUpdate.Length() > SlowVelocityThresholdPx)
            {
                VelocityPxPerUpdate *= FastThenSlowDragPerUpdate;
            }
            else
            {
                ShotScale -= ScaleDecayPerUpdate;
                if (ShotScale < MinScale)
                {
                    Finish();
                    return;
                }
            }
        }

        Vector3 nextPos = GlobalPosition + VelocityPxPerUpdate * PxWorld;
        if (IsSolidVoxelAt(nextPos))
        {
            Finish();
            return;
        }
        GlobalPosition = nextPos;
        if (UpdatesProcessed % 3 == 1)
        {
            SpawnDust(1, "RuinousShotDust", 1.35f);
        }
        bool hitTarget = TryHitHostiles();
        if (hitTarget)
        {
            // Default penetrate 1: a direct hit decrements penetrate to 0 and
            // Projectile.Update immediately calls Kill -> 112 px burst.
            Finish();
            return;
        }
        if (UpdatesProcessed >= VanillaTimeLeftUpdates)
            Finish();
    }

    private void DecrementImmunities()
    {
        if (_immunityUpdates.Count == 0) return;
        var keys = new List<ulong>(_immunityUpdates.Keys);
        foreach (ulong key in keys)
        {
            int next = _immunityUpdates[key] - 1;
            if (next <= 0) _immunityUpdates.Remove(key);
            else _immunityUpdates[key] = next;
        }
    }

    private bool TryHitHostiles()
    {
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return false;
        float radius = CollisionRadiusPx * PxWorld + 0.55f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion()) continue;
            ulong id = hostile.GetInstanceId();
            if (_immunityUpdates.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > radius) continue;
            _immunityUpdates[id] = LocalImmunityUpdates;
            int tagBonus = 0;
            bool crit = false;
            WhipTagProcPlan? procPlan = null;
            int totalDamage = Damage;
            if (OwnerPlayer != null)
            {
                totalDamage = OwnerPlayer.PrepareWhipTagHit(hostile, Damage, this,
                    out tagBonus, out crit, out procPlan);
                WhipTagDamageApplied = tagBonus;
            }
            Vector3 kb = VelocityPxPerUpdate;
            kb.Y = 0f;
            if (kb.LengthSquared() < 1e-5f) kb = hostile.GlobalPosition - GlobalPosition;
            if (kb.LengthSquared() < 1e-5f) kb = Vector3.Forward;
            kb = kb.Normalized();
            float knockback = Knockback + OwnerPlayer.MinionKnockbackBonus;
            hostile.ReceiveDamage(totalDamage, kb, knockback, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            if (procPlan != null && OwnerPlayer != null)
                OwnerPlayer.ApplyWhipTagHitEffects(hostile, this, Damage, procPlan);
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            return true;
        }
        return false;
    }

    private void SpawnDust(int count, string group, float scale)
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        DustBurstsSpawned++;
        VanillaDustBurst.Spawn(parent, GlobalPosition, 170, count, 3.2f, 0.45f, 0.42f,
            scale, group, noGravity: true);
    }

    private void UpdateVisual()
    {
        if (_spriteQuad == null || !GodotObject.IsInstanceValid(_spriteQuad)) return;
        GlobalPosition = GlobalPosition;
        float s = Mathf.Max(0.01f, ShotScale);
        _spriteQuad.Scale = Vector3.One * s;
        _spriteQuad.Visible = ShotScale > 0.02f && !Finished;
        if (_spriteMaterial != null)
        {
            float opacity = Mathf.Clamp(ShotScale * 1.05f, 0f, 1f);
            _spriteMaterial.AlbedoColor = new Color(1f, 0.64f + 0.25f * opacity,
                0.22f + 0.25f * opacity, opacity);
            _spriteMaterial.EmissionEnergyMultiplier = 1.2f + opacity * 2.2f;
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = !Finished;
            _light.LightEnergy = 1.6f * Mathf.Clamp(ShotScale, 0f, 1f);
        }
    }

    /// <summary>
    /// Vanilla Projectile.Kill type 1120 branch (64906-64960): Sound 0, 15 + 30
    /// Dust 170 lines/burst, Resize(112,112), maxPenetrate/penetrate = -1, clear
    /// local immunities except hit targets, Damage(), Resize(22,22). The hitbox
    /// maps to a 56 px radius sphere in 3D (square 112x112 in 2D).
    /// </summary>
    private void ApplyKillAoE()
    {
        KillBursts++;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer)) return;
        float radius = KillBurstHalfExtentPx * PxWorld + 0.45f;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            ulong id = hostile.GetInstanceId();
            if (_immunityUpdates.ContainsKey(id)) continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > radius) continue;
            int tagBonus = 0;
            bool crit = false;
            WhipTagProcPlan? procPlan = null;
            int totalDamage = OwnerPlayer.PrepareWhipTagHit(hostile, Damage, this,
                out tagBonus, out crit, out procPlan);
            WhipTagDamageApplied = tagBonus;
            Vector3 kb = targetCenter - GlobalPosition;
            kb.Y = 0f;
            if (kb.LengthSquared() < 1e-5f) kb = Vector3.Forward;
            kb = kb.Normalized();
            float knockback = Knockback + OwnerPlayer.MinionKnockbackBonus;
            hostile.ReceiveDamage(totalDamage, kb, knockback, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: crit,
                rollDamageVariance: ApplyDamageVariance,
                armorPenetration: ArmorPenetration);
            if (procPlan != null)
                OwnerPlayer.ApplyWhipTagHitEffects(hostile, this, Damage, procPlan);
            KillBurstHits++;
            HitsRegistered++;
            LastKillBurstHitTypeId = hostile.TypeId;
            LastHitTypeId = hostile.TypeId;
            _immunityUpdates[id] = LocalImmunityUpdates;
        }
    }

    private bool IsSolidVoxelAt(Vector3 worldPos)
    {
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        Vector3 local = main.Terrain.ToLocal(worldPos);
        var voxel = new Vector3I(
            Mathf.FloorToInt(local.X),
            Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        int model = main.GetVoxelModel(voxel);
        return model != 0 && Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model);
    }

    private void Finish()
    {
        if (Finished) return;
        // Kill branch AoE happens before QueueFree; the direct-hit target stays
        // immune (localNPCHitCooldown 60 entry) while others in 112x112 are hit.
        ApplyKillAoE();
        Finished = true;
        SpawnDust(15, "RuinousShotKillDust", 1.5f);
        SpawnDust(30, "RuinousShotKillDust", 1.0f);
        if (_spriteQuad != null && GodotObject.IsInstanceValid(_spriteQuad)) _spriteQuad.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
