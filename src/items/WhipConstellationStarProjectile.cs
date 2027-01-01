using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Constellation (ConstellationWhip 5479) whip-proc star,
/// Projectile 1039 (aiStyle 171 HallowBossRainbowStreak):
/// - SetDefaults: width/height 30, aiStyle 171, alpha 255, friendly, timeLeft
///   240, tileCollide true, ignoreWater, extraUpdates 1 (2 updates/tick),
///   usesLocalNPCImmunity with localNPCHitCooldown -1, penetrate 1; sprite
///   Projectile_1039 is a single 36x36 frame tinted by GetConstellationColor.
/// - Spawned by ConstellationWhip_SpawnConstellationStarsTowards along the whip
///   control points (segments 20, loop i=2,5,8,11,14,17 -> 6 stars), initial
///   velocity perpendicular to the whip tangent * (1 + rand(-3..3)) px/update,
///   damage (int)((damage * 2) * 0.22f), knockback = whip knockback, ai1 = hue
///   (0.02 + 0.09 * rand), ai0 = target NPC.
/// - AI_171 (type 1039): timeLeft>180 => velocity *= 0.97 and rotate by
///   cos(whoAmI%6/6 + x/320 + y/160) * 2PI * 0.125 / 30; timeLeft in 21..180 =>
///   acquire target within 1600 px with LOS when invalid; desired velocity toward
///   target * 30 px/update; SmoothStep with amount Lerp(0.075, 0.125,
///   GetLerpValue(180, 30, timeLeft)); then velocity *= Lerp(0.85, 1,
///   GetLerpValue(0, 90, timeLeft)); timeLeft = 240..221 fades Opacity via
///   GetLerpValue(240, 220, timeLeft); spawn dust 267 x3 at timeLeft == 238.
/// - OnHit: re-targets nearest valid NPC with LOS; StardustPunch particles at
///   midpoint; normal projectile damage.
/// - Kill: Sound Item10 + dust 267 trail/impact.
/// 3D mapping: 2D whip plane maps to a horizontal/vertical arc from the player's
/// hand toward the target center; initial perpendicular velocity maps to a
/// lateral horizontal vector; AI drift rotation maps to rotation around world Up;
/// homing uses 3D distance to target center; 30 px hit rect approximates a 15 px
/// sphere + 0.45 target body radius; authentic sprite is a fixed-Y HD2D billboard
/// tinted by the ai1 hue (HSL -> Godot HSV approximation) with matching light;
/// terrain collision / LOS use voxel raycasts.
/// </summary>
public partial class WhipConstellationStarProjectile : Node3D
{
    public const int VanillaProjectileId = 1039;
    public const float PxWorld = 0.5f / 16f;
    public const int WidthPx = 30;
    public const int HeightPx = 30;
    public const int ExtraUpdates = 1;
    public const int MaxUpdatesPerTick = ExtraUpdates + 1;
    public const int VanillaTimeLeftUpdates = 240;
    public const float HomingRangePx = 1600f;
    public const float HomingSpeedPx = 30f;
    public const float HomingAmountMin = 0.075f;
    public const float HomingAmountMax = 0.125f;
    public const float SpeedDecay = 0.97f;
    public const float HomingSpeedDecayMin = 0.85f;
    public const int FrameWidthPx = 36;
    public const int FrameHeightPx = 36;
    public const int FrameCount = 1;
    public const string ProjectileSpriteName = "Projectile_1039";
    public const string KillSoundName = "Item10";
    public const float HitRadiusWorld = WidthPx * 0.5f * PxWorld + 0.45f;

    public Player OwnerPlayer { get; set; } = null!;
    public int Damage { get; set; }
    public float Knockback { get; set; }
    public Entity? InitialTarget { get; set; }
    public Vector3 VelocityPxPerUpdate { get; set; }
    public float Ai1 { get; set; } = 0.02f;
    public int ProjectileId => VanillaProjectileId;
    public string SpriteName => ProjectileSpriteName;
    public int TicksProcessed { get; private set; }
    public int UpdatesProcessed { get; private set; }
    public int TimeLeftUpdatesRemaining { get; private set; } = VanillaTimeLeftUpdates;
    public int HitsRegistered { get; private set; }
    public string LastHitTypeId { get; private set; } = string.Empty;
    public string TargetTypeId => ResolveTargetTypeId();
    public int SoundCount { get; private set; }
    public int DustBurstsSpawned { get; private set; }
    public float Opacity { get; private set; }
    public bool Finished { get; private set; }
    public string FinishReason { get; private set; } = string.Empty;
    public bool HomingPhaseActive =>
        TimeLeftUpdatesRemaining <= 180 && TimeLeftUpdatesRemaining > 20;
    public float HitRadius => HitRadiusWorld;
    public Color VisualColor => ComputeColor();

    private double _tickAccumulator;
    private Entity? _currentTarget;
    private string _lastTargetTypeId = string.Empty;
    private Hd2dSprite? _sprite;
    private OmniLight3D? _light;
    private StandardMaterial3D? _spriteMaterial;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("whip_constellation_star");
        AddToGroup("whip_tag_proc");
        _currentTarget = InitialTarget;
        BuildVisual();
        UpdateVisual();
    }

    private void BuildVisual()
    {
        var frames = Hd2dSprite.GetOrBuildSheet(ProjectileSpriteName, FrameCount, 1, 1);
        if (frames.Length > 0)
        {
            _sprite = new Hd2dSprite
            {
                Name = "WhipConstellationStarSprite",
                SpriteName = ProjectileSpriteName,
                TotalFrames = FrameCount,
                SheetColumns = 1,
                SheetRows = 1,
                IdleFrame = 0,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = PxWorld,
                BottomOffsetY = -frames[0].Height * PxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_sprite);
            _sprite.SetProcess(false);
            _sprite.ShowFrame(0);
            _spriteMaterial = _sprite.GetNodeOrNull<MeshInstance3D>("Hd2dQuad")
                ?.MaterialOverride as StandardMaterial3D;
            if (_spriteMaterial != null)
            {
                _spriteMaterial.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                _spriteMaterial.EmissionEnabled = true;
                _spriteMaterial.Emission = ComputeColor();
                _spriteMaterial.EmissionEnergyMultiplier = 2.0f;
            }
        }
        _light = new OmniLight3D
        {
            Name = "WhipConstellationStarLight",
            LightColor = ComputeColor(),
            LightEnergy = 0f,
            OmniRange = 5.0f,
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
            Finish(playKillEffects: false, reason: "owner_invalid");
            return;
        }
        UpdatesProcessed++;
        TimeLeftUpdatesRemaining--;
        if (TimeLeftUpdatesRemaining == VanillaTimeLeftUpdates - 2)
            SpawnBirthDust();
        Opacity = Mathf.Clamp(
            (VanillaTimeLeftUpdates - TimeLeftUpdatesRemaining) / 20f, 0f, 1f);
        UpdateVisual();

        bool driftPhase = TimeLeftUpdatesRemaining > 180;
        bool homingPhase = !driftPhase && TimeLeftUpdatesRemaining > 20;
        if (driftPhase)
        {
            VelocityPxPerUpdate *= SpeedDecay;
            ulong id = GetInstanceId();
            float phase = (float)(id % 6UL) / 6f +
                GlobalPosition.X / (320f * PxWorld) +
                GlobalPosition.Z / (160f * PxWorld);
            float angle = Mathf.Cos(phase) * Mathf.Tau * 0.125f / 30f;
            VelocityPxPerUpdate = VelocityPxPerUpdate.Rotated(Vector3.Up, angle);
        }
        if (homingPhase)
        {
            Entity? target = ResolveTarget();
            Vector3 desired = VelocityPxPerUpdate;
            if (target != null)
            {
                _currentTarget = target;
                _lastTargetTypeId = target.TypeId;
                Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
                Vector3 delta = targetCenter - GlobalPosition;
                if (delta.LengthSquared() > 1e-8f)
                    desired = delta.Normalized() * HomingSpeedPx;
            }
            else
            {
                // AI_171 friendly branch when no valid target: extra timeLeft--.
                TimeLeftUpdatesRemaining--;
            }
            float lerpValue = Mathf.Clamp(
                (180f - TimeLeftUpdatesRemaining) / 150f, 0f, 1f);
            float amount = Mathf.Lerp(HomingAmountMin, HomingAmountMax, lerpValue);
            VelocityPxPerUpdate = SmoothStepVelocity(VelocityPxPerUpdate, desired, amount);
            float speedFactor = Mathf.Lerp(HomingSpeedDecayMin, 1f,
                Mathf.Clamp(TimeLeftUpdatesRemaining / 90f, 0f, 1f));
            VelocityPxPerUpdate *= speedFactor;
        }

        Vector3 prev = GlobalPosition;
        Vector3 step = VelocityPxPerUpdate * PxWorld;
        if (step.LengthSquared() > 1e-10f)
            GlobalPosition += step;
        if (step.LengthSquared() > 1e-10f && HasTerrainBlockingSegment(prev, GlobalPosition))
        {
            GlobalPosition = prev;
            Finish(playKillEffects: true, reason: "terrain");
            return;
        }
        Entity? hit = FindHostileInHitRadius();
        if (hit != null)
        {
            Vector3 dir = hit.GlobalPosition + Vector3.Up * 0.7f - GlobalPosition;
            if (dir.LengthSquared() < 1e-6f) dir = Vector3.Forward;
            dir = dir.Normalized();
            hit.ReceiveDamage(Damage, dir, Knockback, DamageType.Summon,
                playerAttack: true, respectInvincibility: false, crit: false,
                rollDamageVariance: true, armorPenetration: 0);
            HitsRegistered++;
            LastHitTypeId = hit.TypeId;
            SpawnHitParticle(hit);
            Finish(playKillEffects: true, reason: "hit");
            return;
        }
        if (TimeLeftUpdatesRemaining <= 0)
        {
            Finish(playKillEffects: true, reason: "timeout");
            return;
        }
    }

    private static Vector3 SmoothStepVelocity(Vector3 from, Vector3 to, float weight)
    {
        // XNA Vector2.SmoothStep: interpolate with smoothstep(weight), i.e.
        // from + (to - from) * weight^2 * (3 - 2*weight). Godot's Mathf.SmoothStep
        // is GLSL edge-based smoothstep(edge0, edge1, x), so apply the curve here.
        weight = Mathf.Clamp(weight, 0f, 1f);
        float t = weight * weight * (3f - 2f * weight);
        return from.Lerp(to, t);
    }

    private Entity? ResolveTarget()
    {
        if (_currentTarget != null && GodotObject.IsInstanceValid(_currentTarget) &&
            !_currentTarget.IsDead && !_currentTarget.IsQueuedForDeletion() &&
            !_currentTarget.DamageImmune)
            return _currentTarget;
        _currentTarget = FindTargetWithLineOfSight();
        return _currentTarget;
    }

    private Entity? FindTargetWithLineOfSight()
    {
        Entity? best = null;
        float bestDist = HomingRangePx * PxWorld;
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            float dist = GlobalPosition.DistanceTo(center);
            if (dist >= bestDist) continue;
            if (!HasClearTerrainLine(GlobalPosition, center)) continue;
            best = hostile;
            bestDist = dist;
        }
        return best;
    }

    private Entity? FindHostileInHitRadius()
    {
        foreach (Entity hostile in PlayerSentry.EnumerateHostiles(this, OwnerPlayer))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            if (center.DistanceTo(GlobalPosition) <= HitRadiusWorld)
                return hostile;
        }
        return null;
    }

    private string ResolveTargetTypeId()
    {
        if (_currentTarget != null && GodotObject.IsInstanceValid(_currentTarget) &&
            !_currentTarget.IsQueuedForDeletion())
            return _currentTarget.TypeId;
        return _lastTargetTypeId;
    }

    private bool HasTerrainBlockingSegment(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist <= 0.0001f) return false;
        if (GetTree()?.CurrentScene is not Main main || main.Terrain == null) return false;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return tool.Raycast(from, delta / dist, dist + 0.03f) != null;
    }

    private bool HasClearTerrainLine(Vector3 from, Vector3 to) =>
        !HasTerrainBlockingSegment(from, to);

    private void SpawnBirthDust()
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        VanillaDustBurst.Spawn(main, GlobalPosition, 267, 3, 1.2f, 0.35f, 0.4f,
            1.2f, "whip_constellation_spawn_dust", noGravity: true);
        DustBurstsSpawned++;
    }

    private void SpawnHitParticle(Entity hit)
    {
        if (GetTree()?.CurrentScene is not Main main) return;
        Vector3 hitCenter = hit.GlobalPosition + Vector3.Up * 0.7f;
        Vector3 midpoint = GlobalPosition.Lerp(hitCenter, 0.5f);
        // Vanilla OnHit 1039 requests StardustPunch particles at the midpoint.
        entities.bosses.DeerclopsDustBurst.Spawn(main, midpoint, 5, ComputeColor(),
            2.0f, 0.45f, 0.28f, 0.045f, "whip_constellation_hit_dust");
        DustBurstsSpawned++;
    }

    private Color ComputeColor()
    {
        // Vanilla GetConstellationColor: HSL((ai1 + 0.5) % 1, 1, 0.5).
        // Godot HSV approximation preserves the rainbow hue rotation.
        float hue = Mathf.PosMod(Ai1 + 0.5f, 1f);
        return Color.FromHsv(hue, 1f, 0.72f);
    }

    private void UpdateVisual()
    {
        Color color = ComputeColor();
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite))
        {
            _sprite.Visible = Opacity > 0.01f;
            if (_spriteMaterial != null)
            {
                _spriteMaterial.AlbedoColor = new Color(
                    color.R, color.G, color.B, Mathf.Clamp(Opacity, 0f, 1f));
                _spriteMaterial.Emission = color;
            }
        }
        if (_light != null && GodotObject.IsInstanceValid(_light))
        {
            _light.Visible = Opacity > 0.01f;
            _light.LightColor = color;
            _light.LightEnergy = 1.8f * Opacity;
        }
    }

    private void Finish(bool playKillEffects, string reason = "")
    {
        if (Finished) return;
        Finished = true;
        FinishReason = reason;
        if (playKillEffects)
        {
            if (SoundManager.PlaySoundIdStyle(KillSoundName, GlobalPosition))
                SoundCount++;
            else
            {
                SoundManager.PlayLegacyNamedCue("Item_10", GlobalPosition);
                SoundCount++;
            }
            if (GetTree()?.CurrentScene is Main main)
            {
                VanillaDustBurst.Spawn(main, GlobalPosition, 267, 6, 1.5f, 0.4f,
                    0.45f, 1.1f, "whip_constellation_kill_dust", noGravity: true);
                DustBurstsSpawned++;
            }
        }
        if (_sprite != null && GodotObject.IsInstanceValid(_sprite)) _sprite.Visible = false;
        if (_light != null && GodotObject.IsInstanceValid(_light)) _light.Visible = false;
        QueueFree();
    }
}
