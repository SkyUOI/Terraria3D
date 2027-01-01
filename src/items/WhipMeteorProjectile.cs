using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Starcrash (MeteorWhip 5476) tag proc meteor, Projectile 1037
/// (aiStyle 5 / FallingStar-like impact):
/// - SetDefaults: width/height 24, aiStyle 5, friendly, usesLocalNPCImmunity with
///   localNPCHitCooldown -1, scale 0.8, extraUpdates 1 (2 updates/tick), alpha 254,
///   tileCollide false; sprite Projectile_1037 is a single 36x36 frame.
/// - WhipTagEffect_Starcrash.SpawnMeteorWhipMeteorOn spawns it 8*35 = 280 px above
///   the target rotated +-45 degrees, velocity toward the target at 8 px/update,
///   damage (int)(calcDamage * 1.33f), knockback copied from the triggering
///   projectile, ai0 = rand(3), ai1 = target.position.Y (target top Y).
/// - aiStyle 5: tileCollide becomes true once Bottom.Y >= ai1; alpha decreases
///   10/update from 254 to 0 (fade-in), rotation follows velocity - PI/2; 1037
///   plays no fall sound; no gravity/acceleration beyond the initial velocity.
/// - Kill_Inner: Sound Item89, expands then resizes the damaging hitbox to 64x64
///   and calls Damage() on nearby enemies, Dust31 x6 + Dust6 x24 (no gore in 3D).
/// 3D mapping: the 280 px spawn offset maps to a random azimuth around world Up
/// with 45-degree lateral/vertical components (distance 280 px = 8.75 world
/// units); travel direction is directly toward the target center; terrain
/// collision is a voxel raycast once the meteor drops below target top height;
/// the 64x64 explosion hitbox maps to a 32 px sphere + 0.45 target body radius;
/// authentic sprite is a fixed-Y HD2D billboard with warm emission and orange
/// light. Explosion dust patterns are approximated with VanillaDustBurst.
/// </summary>
public partial class WhipMeteorProjectile : Node3D
{
    public const int VanillaProjectileId = 1037;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 24;
    public const int HeightPx = 24;
    public const int ExtraUpdates = 1;
    public const int MaxUpdatesPerTick = ExtraUpdates + 1;
    public const float SpeedPxPerUpdate = 8f;
    public const float VanillaScale = 0.8f;
    public const int FrameWidthPx = 36;
    public const int FrameHeightPx = 36;
    public const int FrameCount = 1;
    public const int InitialAlpha = 254;
    public const int AlphaDecrementPerUpdate = 10;
    public const int VanillaSpawnDistancePx = 280;
    public const int MaxLifetimeUpdates = 120;
    public const float ExplosionRadiusPx = 32f; // Resize(64, 64) half-extent
    public const float ExplosionRadiusWorld = ExplosionRadiusPx * PxWorld + 0.45f;
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld + 0.45f;
    public const int ArmorPenetration = 0;
    public const string ProjectileSpriteName = "Projectile_1037";
    public const string ExplosionSoundName = "Item89";
    public const string ExplosionDustGroup = "whip_meteor_explosion_dust";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public float Knockback { get; set; }
    public Entity? TargetEntity { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public string SpriteName => ProjectileSpriteName;
    public float VisualScale => VanillaScale;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TimeLeftUpdatesRemaining { get; private set; } = MaxLifetimeUpdates;
    public int ExplosionCount { get; private set; }
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int SoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public float Opacity { get; private set; }
    public bool TileCollideEnabled { get; private set; }
    public bool Finished { get; private set; }
    public float HitRadius => HitRadiusWorld;
    public float ExplosionRadius => ExplosionRadiusWorld;
    public string TargetTypeId => TargetEntity != null &&
        GodotObject.IsInstanceValid(TargetEntity) && !TargetEntity.IsQueuedForDeletion()
        ? TargetEntity.TypeId : string.Empty;

    private double _tickAccumulator;
    private int _alpha = InitialAlpha;
    private readonly HashSet<ulong> _hitIds = new();
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_meteor");
        AddToGroup("whip_tag_proc");
        Opacity = Mathf.Clamp(1f - _alpha / 255f, 0f, 1f);
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(ProjectileSpriteName, FrameCount, 1, 1);
        if (frames.Length > 0)
        {
            float pixelWorld = PxWorld * VanillaScale;
            _sprite = new Hd2dSprite
            {
                Name = "WhipMeteorSprite",
                SpriteName = ProjectileSpriteName,
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = pixelWorld,
                BottomOffsetY = -frames[0].Height * pixelWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
            {
                mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                mat.AlbedoColor = new Color(1f, 0.88f, 0.72f, Opacity);
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.62f, 0.24f, 0.06f);
                mat.EmissionEnergyMultiplier = 0.65f;
            }
        }
        _light = new OmniLight3D
        {
            Name = "WhipMeteorLight",
            LightColor = new Color(1f, 0.54f, 0.2f),
            LightEnergy = 0f,
            OmniRange = 5.5f,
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
        if (ticks > 4) ticks = 4;
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    public void StepTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !Finished; i++)
            StepTick();
    }

    private void StepTick()
    {
        if (Finished) return;
        TicksProcessed++;
        for (int u = 0; u < MaxUpdatesPerTick && !Finished; u++)
            StepUpdate();
    }

    private void StepUpdate()
    {
        if (Finished) return;
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Finish();
            return;
        }
        UpdatesProcessed++;
        TimeLeftUpdatesRemaining--;
        _alpha = Mathf.Max(0, _alpha - AlphaDecrementPerUpdate);
        Opacity = Mathf.Clamp(1f - _alpha / 255f, 0f, 1f);
        UpdateVisual();

        Vector3 prev = GlobalPosition;
        Vector3 step = VelocityPxPerUpdate * PxWorld;
        if (step.LengthSquared() > 1e-10f)
            GlobalPosition += step;
        if (TargetEntity != null && GodotObject.IsInstanceValid(TargetEntity) &&
            !TargetEntity.IsDead && !TargetEntity.IsQueuedForDeletion() &&
            GlobalPosition.Y <= TargetEntity.GlobalPosition.Y + 1.2f)
            TileCollideEnabled = true;
        if (TileCollideEnabled && TryTerrainCollision(prev, step))
        {
            Explode(prev);
            return;
        }
        if (IsTouchingHostile())
        {
            Explode(GlobalPosition);
            return;
        }
        if (TimeLeftUpdatesRemaining <= 0)
        {
            Explode(GlobalPosition);
            return;
        }
    }

    private bool IsTouchingHostile()
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= HitRadiusWorld)
                return true;
        }
        return false;
    }

    private bool TryTerrainCollision(Vector3 from, Vector3 step)
    {
        float dist = step.Length();
        if (dist <= 0.0001f) return false;
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return tool.Raycast(from, step / dist, dist + 0.03f) != null;
    }

    private void Explode(Vector3 position)
    {
        if (Finished) return;
        GlobalPosition = position;
        ExplosionCount++;
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent != null)
        {
            if (SoundManager.PlaySoundIdStyle(ExplosionSoundName, GlobalPosition))
                SoundCount++;
            else
            {
                SoundManager.PlayLegacyNamedCue("Item_89", GlobalPosition);
                SoundCount++;
            }
            // Vanilla 1037 Kill_Inner: Dust31 x6, gore x3, Dust6 x24 (wet guard ignored
            // in 3D); spawn equivalent radial Dust31/Dust6 bursts.
            VanillaDustBurst.Spawn(parent, GlobalPosition, 31, 6, 2.4f, 0.9f, 0.45f,
                1.25f, ExplosionDustGroup, noGravity: true);
            VanillaDustBurst.Spawn(parent, GlobalPosition, 6, 12, 2.8f, 0.85f, 0.5f,
                1.5f, ExplosionDustGroup, noGravity: true);
            DustBurstsSpawned += 2;
        }
        if (OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
            {
                if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                    hostile.DamageImmune)
                    continue;
                ulong id = hostile.GetInstanceId();
                if (!_hitIds.Add(id)) continue;
                Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
                if (targetCenter.DistanceTo(GlobalPosition) > ExplosionRadiusWorld)
                    continue;
                Vector3 dir = targetCenter - GlobalPosition;
                dir.Y = 0f;
                if (dir.LengthSquared() < 1e-5f) dir = Vector3.Forward;
                dir = dir.Normalized();
                // Vanilla Kill_Inner calls Damage() with the resized 64x64 hitbox:
                // standard friendly projectile damage with variance, no crit.
                hostile.ReceiveDamage(Damage, dir, Knockback, DamageType.Summon,
                    playerAttack: true, respectInvincibility: false, crit: false,
                    rollDamageVariance: true, armorPenetration: ArmorPenetration);
                HitsRegistered++;
                LastHitTypeId = hostile.TypeId;
            }
        }
        Finish();
    }

    private void UpdateVisual()
    {
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Visible = Opacity > 0.01f;
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
                mat.AlbedoColor = new Color(1f, 0.88f, 0.72f, Mathf.Clamp(Opacity, 0f, 1f));
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = Opacity > 0.01f;
            _light.LightEnergy = 2.4f * Opacity;
        }
    }

    private void Finish()
    {
        if (Finished) return;
        Finished = true;
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite)) _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
