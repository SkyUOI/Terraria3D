using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Possession (MoonLordWhip 5480) tag proc, Projectile 1045
/// (aiStyle 152 SuperStarSlash):
/// - SetDefaults: width/height 20, aiStyle 152, friendly, tileCollide false,
///   ignoreWater, penetrate 1, usesLocalNPCImmunity localNPCHitCooldown -1,
///   scale 1 + rand(0..0.29), extraUpdates 1 (MaxUpdates 2), timeLeft
///   24 * MaxUpdates = 48 updates, alpha 255, armorPenetration 50.
/// - SpawnMoonLordWhipProc picks a random point in the target hitbox inflated by
///   30x16 shifted up 8, aims at target center at speed 7..15 px/update rotated
///   by 45 degrees, back-simulates 16 updates along the curl path and spawns
///   1045 with ai0 = curl angle and ai1 = chain counter (0 initial, child +1);
///   ai1 < 2 children spawn recursively on hit -> 3 hits per Possession proc.
/// - AI_152: alpha decreases 50/update to 0; Sound Item1 on spawn; velocity
///   rotated by ai0 / (24 * MaxUpdates) each update; velocity *= 0.96/update;
///   Dust229 trail chance 1/8; lifetime 48 updates.
/// - On hit 1045, if ai1 < 2, spawn another 1045 at the target with ai1 + 1.
/// 3D mapping: 2D curl plane maps to world horizontal XZ rotation around Up;
/// spawn point is a random horizontal/vertical offset around the target; the
/// authentic 4-frame Projectile_1045 sheet renders as a fixed-Y HD2D billboard;
/// extraUpdates 1 is modeled as two updates per 60 Hz tick.
/// </summary>
public partial class WhipMoonLordProcProjectile : Node3D
{
    public const int VanillaProjectileId = 1045;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 20;
    public const int HeightPx = 20;
    public const int ExtraUpdates = 1;
    public const int MaxUpdatesPerTick = ExtraUpdates + 1;
    public const int VanillaTimeLeftUpdates = 48;
    public const float InitialSpeedMinPx = 7f;
    public const float InitialSpeedMaxPx = 15f;
    public const float CurlHalfAngleMax = Mathf.Pi * 0.5f;
    public const float DragPerUpdate = 0.96f;
    public const float CollisionRadiusPx = 10f;
    public const float HitRadiusWorld = CollisionRadiusPx * PxWorld + 0.45f;
    public const int ArmorPenetration = 50;
    public const int FrameCount = 4;
    public const string SoundSpawnName = "Item1";

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; } = 20;
    public int Ai1 { get; set; }
    public float SpinAngle { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public int ProjectileId => VanillaProjectileId;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TimeLeftUpdatesRemaining { get; private set; } = VanillaTimeLeftUpdates;
    public int HitsRegistered { get; private set; }
    public int ChainSpawned { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public int SoundCount { get; private set; }
    public int TrailDustCount { get; private set; }
    public float Opacity { get; private set; }
    public float VisualScale { get; private set; }
    public bool Finished { get; private set; }

    private double _tickAccumulator;
    private int _alpha = 255;
    private bool _initialized;
    private bool _hitAny;
    private int _frame;
    private int _frameCounter;
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_tag_possession_proc");
        AddToGroup("whip_tag_proc");
        VisualScale = 1f + (float)GD.RandRange(0, 29) * 0.01f;
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_1045", FrameCount);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "MoonLordWhipProcSprite",
                SpriteName = "Projectile_1045",
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = FrameCount,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = 0.035f,
                BottomOffsetY = -18f * 0.035f * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
            _sprite.Scale = Vector3.One * VisualScale;
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
            {
                mat.AlbedoColor = new Color(0.96f, 0.88f, 1f);
                mat.EmissionEnabled = true;
                mat.Emission = new Color(0.82f, 0.58f, 1f);
                mat.EmissionEnergyMultiplier = 1.9f;
            }
        }
        _light = new OmniLight3D
        {
            Name = "MoonLordWhipProcLight",
            LightColor = new Color(0.95f, 0.78f, 1f),
            LightEnergy = 1.8f,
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
        if (!_initialized)
        {
            _initialized = true;
            if (SoundManager.PlaySoundIdStyle(SoundSpawnName, GlobalPosition))
                SoundCount++;
            else
            {
                SoundManager.PlayLegacyNamedCue("Item_1", GlobalPosition);
                SoundCount++;
            }
        }
        UpdatesProcessed++;
        TimeLeftUpdatesRemaining--;
        // AI_152 type 1045 fade-in: alpha -= 50 per update, min 0.
        _alpha = Mathf.Max(0, _alpha - 50);
        Opacity = 1f - _alpha / 255f;
        _frameCounter++;
        if (_frameCounter >= 4)
        {
            _frameCounter = 0;
            _frame = (_frame + 1) % FrameCount;
            if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
                _sprite.ShowFrame(_frame);
        }
        if (SpinAngle != 0f)
        {
            float axisAngle = SpinAngle / VanillaTimeLeftUpdates;
            Vector3 axis = Mathf.Abs(VelocityPxPerUpdate.Dot(Vector3.Up)) > 0.98f
                ? Vector3.Right
                : Vector3.Up;
            VelocityPxPerUpdate = VelocityPxPerUpdate.Rotated(axis, axisAngle);
        }
        VelocityPxPerUpdate *= DragPerUpdate;
        GlobalPosition += VelocityPxPerUpdate * PxWorld;
        if (UpdatesProcessed % 8 == 0)
            SpawnTrailDust();
        if (TryHitHostile())
        {
            Finish();
            return;
        }
        if (TimeLeftUpdatesRemaining <= 0)
            Finish();
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Visible = Opacity > 0.01f;
            var mat = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (mat != null)
                mat.AlbedoColor = new Color(1f, 1f, 1f, Mathf.Clamp(Opacity, 0.15f, 1f));
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = Opacity > 0.01f;
            _light.LightEnergy = 1.8f * Mathf.Clamp(Opacity, 0f, 1f);
        }
    }

    private void SpawnTrailDust()
    {
        Node? parent = GetTree()?.CurrentScene as Node ?? GetParent();
        if (parent == null) return;
        VanillaDustBurst.Spawn(parent, GlobalPosition, 229, 1, 0.8f, 0.25f, 0.35f,
            0.9f, "whip_moonlord_proc_dust", noGravity: true);
        TrailDustCount++;
    }

    private bool TryHitHostile()
    {
        if (_hitAny || OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
            return false;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 targetCenter = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (targetCenter.DistanceTo(GlobalPosition) > HitRadiusWorld) continue;
            Vector3 dir = VelocityPxPerUpdate.LengthSquared() > 1e-8f
                ? VelocityPxPerUpdate.Normalized() : Vector3.Forward;
            hostile.ReceiveDamage(Damage, dir, 0f, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true, armorPenetration: ArmorPenetration);
            _hitAny = true;
            HitsRegistered++;
            LastHitTypeId = hostile.TypeId;
            OwnerPlayer.NotifyMoonLordWhipProcHit();
            if (Ai1 < 2)
            {
                // Projectile.cs 12164: ai[1] < 2 spawns SpawnMoonLordWhipProc(this,
                // targetNPC, damage, (int)ai[1] + 1). The parent projectile is still
                // valid during the hit callback.
                var child = OwnerPlayer.SpawnMoonLordWhipProc(hostile, Damage, Ai1 + 1);
                if (child != null) ChainSpawned++;
            }
            return true;
        }
        return false;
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
