using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Barnacle Staff sentry, Projectile 1025 (aiStyle 197
/// CeilingAndHoverTurret) + Projectile 1026 shot (aiStyle 28):
/// - Item 5463 (DeadCellsBarnacleSummonItem): summon damage 33, KB 7.5,
///   useTime/useAnimation 30, shootSpeed 14, UseSound Item78; Player.cs
///   40024-40045 spawns at the mouse world position with zero initial velocity
///   (<see cref="Player.ResolveBarnacleSpawnPosition"/>).
/// - SetDefaults 1025: width/height 42x38, aiStyle 197, timeLeft 36000 ticks,
///   sentry, ignoreWater, netImportant; 4 frames 46x62 (Projectile_1025).
/// - AI_197: frame 3 while airborne; first tick emits 40 Dust 2 around its
///   20x20 box. flag2 scans 15 tiles downward from Top for solid tiles.
///   flag2 && ai0==0 => velocity.Y -= 0.1 px/tick (cap -12, i.e. upward in 3D);
///   flag2 && ai0==1 => velocity zero; otherwise velocity *= 0.9.
///   Attached (ai0==1) while a solid ceiling remains 2 px above; when support is
///   gone owner-side sets ai0=0. Tile collision: Sound 0 + Item167, ai0=1,
///   30 Dust 2 around Top - 22 px (and 3D-approximated gib dust); attached
///   frames randomize across 0..2.
/// - Every 50 ticks localAI0 fires Projectile 1026 from center + 10 px downward
///   at 12 px/update toward the nearest hostile within 1000 + 15*16 = 1240 px
///   (AI_053_HandleSentryNPCTargeting, straightLine=false). With no target
///   localAI0 stays at 50.
/// - Projectile 1026: width/height 14, aiStyle 28, friendly, extraUpdates 2,
///   4 frames 30x18 (Projectile_1026), OnFire 300-600 ticks on hit, spawn
///   DeadCellsBarnacleShotFiring (Item95 + 15 Dust2 + 5 Dust267), Kill sound
///   Item167 + 20 Dust2.
/// 3D mapping: 2D Y-down maps to world -Y, so the 10 px firing offset is world
/// Down and upward flight is +Y. Ceiling checks use voxel solidity; firing uses
/// a 3x-speed MagicProjectile (extraUpdates 2) with OnFire 5-10 s. Sentry slot,
/// lifetime, despawn, sentry backpack and network RPC hooks remain shared with
/// the existing PlayerSentry base.
/// </summary>
public partial class PlayerSentry
{
    public const float BarnaclePxWorld = 0.5f / 16f;
    public const int BarnacleWidthPx = 42;
    public const int BarnacleHeightPx = 38;
    public const int BarnacleTotalFrames = 4;
    public const int BarnacleFrameWidthPx = 46;
    public const int BarnacleFrameHeightPx = 62;
    public const int BarnacleShotProjectileId = 1026;
    public const int BarnacleProjectileId = 1025;
    public const int BarnacleFireIntervalTicks = 50;
    public const int BarnacleUpdraftScanTiles = 15;
    public const int BarnacleShotExtraUpdates = 2;
    public const float BarnacleShotSpeedPxPerUpdate = 12f;
    public const float BarnacleFiringOffsetDownPx = 10f;
    public const float BarnacleTargetingRangePx = 1000f + 15f * 16f;

    private Hd2dSprite? _barnacleSprite;
    private OmniLight3D? _barnacleLight;
    private double _barnacleTickAccumulator;
    private Vector3 _barnacleVelocityPx;
    private int _barnacleAi0;
    private int _barnacleLocalAi0;
    private int _barnacleLocalAi1;
    private int _barnacleFrame = 3;
    private bool _barnacleInitialized;

    public bool BarnacleInitialized => _barnacleInitialized;
    public bool BarnacleAttached => _barnacleAi0 == 1;
    public int BarnacleAi0 => _barnacleAi0;
    public int BarnacleFrame => _barnacleFrame;
    public int BarnacleLocalAi0 => _barnacleLocalAi0;
    public int BarnacleLocalAi1 => _barnacleLocalAi1;
    public Vector3 BarnacleVelocityPx => _barnacleVelocityPx;
    public int BarnacleShotsFired { get; private set; }
    public int BarnacleAttachCount { get; private set; }
    public int BarnacleDetachCount { get; private set; }
    public int BarnacleDustBursts { get; private set; }
    public int BarnacleSoundCount { get; private set; }
    public bool BarnacleSolidWithin15Tiles { get; private set; }
    public int BarnacleTicksProcessed { get; private set; }
    public int BarnacleAttachedFrameRollOverrideForTest { get; set; } = -1;
    public int BarnacleLastAttachedFrameForTest { get; private set; }

    private void SetupBarnacleSentry()
    {
        var frames = Hd2dSprite.GetOrBuildSheet("Projectile_1025", BarnacleTotalFrames);
        if (frames.Length > 0)
        {
            _barnacleSprite = new Hd2dSprite
            {
                Name = "BarnacleSentrySprite",
                SpriteName = "Projectile_1025",
                TotalFrames = BarnacleTotalFrames,
                SheetColumns = 1,
                SheetRows = BarnacleTotalFrames,
                IdleFrame = 3,
                WalkStartFrame = 0,
                WalkFrameCount = 0,
                AnimationFps = 0f,
                PixelWorldSize = BarnaclePxWorld,
                BottomOffsetY = -BarnacleFrameHeightPx * BarnaclePxWorld * 0.5f,
                AlwaysAnimate = false,
            };
            AddChild(_barnacleSprite);
            _barnacleSprite.SetProcess(false);
            _barnacleSprite.ShowFrame(3);
        }
        _barnacleLight = new OmniLight3D
        {
            Name = "SentryLight",
            LightColor = new Color(0.56f, 0.92f, 0.78f),
            LightEnergy = 1.7f,
            OmniRange = 6.5f,
            ShadowEnabled = false,
        };
        AddChild(_barnacleLight);
        _barnacleFrame = 3;
        _barnacleAi0 = 0;
        _barnacleLocalAi0 = 0;
        _barnacleLocalAi1 = 0;
        _barnacleInitialized = false;
    }

    private void TickBarnaclePhysics(float delta)
    {
        _barnacleTickAccumulator += delta * 60.0;
        int ticks = (int)_barnacleTickAccumulator;
        _barnacleTickAccumulator -= ticks;
        if (ticks <= 0) return;
        if (ticks > 6) ticks = 6;
        for (int i = 0; i < ticks; i++)
            StepBarnacleTick();
    }

    public void StepBarnacleTicksForTest(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            StepBarnacleTick();
        UpdateBarnacleVisual();
    }

    private void StepBarnacleTick()
    {
        if (SentryKind != "Barnacle") return;
        BarnacleTicksProcessed++;
        if (!_barnacleInitialized)
        {
            _barnacleInitialized = true;
            _barnacleLocalAi1 = 1;
            _barnacleFrame = 3;
            SpawnBarnacleDust(40, GlobalPosition, 2, "barnacle_spawn_dust");
            UpdateBarnacleVisual();
        }
        var main = GetTree()?.CurrentScene as Main;
        bool carried = IsCarriedBySentryBackpack;
        BarnacleSolidWithin15Tiles = main != null &&
            AnySolidWithin15TilesBelowTop(main, GlobalPosition);

        // Attached support check: Collision.SolidCollision(position + (0,-2)).
        if (_barnacleAi0 == 1 && !carried)
        {
            bool flag3 = IsBarnacleCeilingSolidAt(main, GlobalPosition + Vector3.Up * (2f * BarnaclePxWorld));
            if (!flag3 && !IsNetworkProxy)
            {
                _barnacleAi0 = 0;
                _barnacleFrame = 3;
                _barnacleVelocityPx = Vector3.Zero;
                BarnacleDetachCount++;
            }
        }

        // AI_197 ceil/hover velocity rules.
        if (carried)
        {
            _barnacleVelocityPx = Vector3.Zero;
        }
        else if (BarnacleSolidWithin15Tiles)
        {
            if (_barnacleAi0 == 1)
            {
                _barnacleVelocityPx = Vector3.Zero;
            }
            else
            {
                // Vanilla velocity.Y -= 0.1 (2D down) -> world Up +0.1 px/tick.
                _barnacleVelocityPx.Y = Mathf.Min(12f, _barnacleVelocityPx.Y + 0.1f);
            }
        }
        else
        {
            _barnacleVelocityPx *= 0.9f;
            if (_barnacleVelocityPx.Length() < 0.01f)
                _barnacleVelocityPx = Vector3.Zero;
        }

        // Move upward and attach on ceiling collision (AI_197_HandleTileCollision).
        if (_barnacleAi0 == 0 && !carried && _barnacleVelocityPx.LengthSquared() > 0.000001f)
        {
            Vector3 delta = _barnacleVelocityPx * BarnaclePxWorld;
            Vector3 next = GlobalPosition + delta;
            if (delta.Y > 0f && IsBarnacleCeilingSolidAt(main, next))
            {
                HandleBarnacleTileCollision(main);
                _barnacleAi0 = 1;
                _barnacleVelocityPx = Vector3.Zero;
                ChooseBarnacleAttachedFrame();
            }
            else
            {
                GlobalPosition = next;
            }
        }

        // Frame choice.
        if (_barnacleAi0 == 1)
        {
            if (_barnacleFrame < 0 || _barnacleFrame >= 3)
                ChooseBarnacleAttachedFrame();
        }
        else
        {
            _barnacleFrame = 3;
        }

        // Targeting/firing: localAI0++ every tick, fires at 50 and holds at 50 without target.
        if (!IsNetworkProxy && OwnerPlayer != null && GodotObject.IsInstanceValid(OwnerPlayer))
        {
            Vector3 firingOffset = carried
                ? Vector3.Zero
                : Vector3.Down * (BarnacleFiringOffsetDownPx * BarnaclePxWorld);
            Vector3 fireOrigin = GlobalPosition + firingOffset;
            Entity? target = FindBarnacleTarget(fireOrigin, OwnerPlayer,
                BarnacleTargetingRangePx * BarnaclePxWorld);
            _barnacleLocalAi0++;
            if (_barnacleLocalAi0 >= BarnacleFireIntervalTicks)
            {
                if (target == null)
                {
                    _barnacleLocalAi0 = BarnacleFireIntervalTicks;
                }
                else
                {
                    _barnacleLocalAi0 = 0;
                    Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
                    FireBarnacleShotAt(targetCenter, visualOnly: false);
                }
            }
        }

        UpdateBarnacleVisual();
    }

    private void ChooseBarnacleAttachedFrame()
    {
        int roll = BarnacleAttachedFrameRollOverrideForTest >= 0
            ? Mathf.Clamp(BarnacleAttachedFrameRollOverrideForTest, 0, 2)
            : (int)(GD.Randi() % 3);
        _barnacleFrame = roll;
        BarnacleLastAttachedFrameForTest = roll;
    }

    private void HandleBarnacleTileCollision(Main? main)
    {
        if (main != null)
        {
            SoundManager.PlayLegacyNamedCue("Item_1", GlobalPosition);
            if (SoundManager.PlaySoundIdStyle("Item167", GlobalPosition))
                BarnacleSoundCount++;
            else
            {
                SoundManager.PlayLegacyNamedCue("Item_167", GlobalPosition);
                BarnacleSoundCount++;
            }
            Vector3 dustPos = GlobalPosition + Vector3.Up * (22f * BarnaclePxWorld);
            SpawnBarnacleDust(30, dustPos, 2, "barnacle_attach_dust");
        }
        BarnacleAttachCount++;
    }

    private void SpawnBarnacleDust(int count, Vector3 position, int dustId, string group)
    {
        var main = GetTree()?.CurrentScene as Main ?? (OwnerPlayer?.GetTree()?.CurrentScene as Main);
        if (main == null) return;
        VanillaDustBurst.Spawn(main, position, dustId, count, 2.2f, 0.55f, 0.5f, 1.15f,
            group, noGravity: dustId == 2);
        BarnacleDustBursts++;
    }

    private static bool AnySolidWithin15TilesBelowTop(Main main, Vector3 centerWorld)
    {
        if (main.Terrain == null) return false;
        // Top edge is center + half height (38 px tall -> 19 px).
        Vector3 topWorld = centerWorld + Vector3.Up * (BarnacleHeightPx * 0.5f * BarnaclePxWorld);
        Vector3 local = main.Terrain.ToLocal(topWorld);
        int cx = Mathf.FloorToInt(local.X);
        int cz = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y);
        for (int j = 0; j < BarnacleUpdraftScanTiles; j++)
        {
            int cy = startY - j;
            int model = main.GetVoxelModel(new Vector3I(cx, cy, cz));
            if (model != 0 && Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                return true;
        }
        return false;
    }

    private static bool IsBarnacleCeilingSolidAt(Main? main, Vector3 centerWorld)
    {
        if (main?.Terrain == null) return false;
        float halfW = BarnacleWidthPx * 0.5f * BarnaclePxWorld;
        float topY = centerWorld.Y + (BarnacleHeightPx * 0.5f - 2f) * BarnaclePxWorld;
        foreach (Vector2 offset in new[]
        {
            new Vector2(0f, 0f),
            new Vector2(-halfW * 0.8f, 0f), new Vector2(halfW * 0.8f, 0f),
            new Vector2(0f, 0.12f), new Vector2(0f, -0.12f),
        })
        {
            Vector3 p = new(centerWorld.X + offset.X, topY, centerWorld.Z + offset.Y);
            Vector3 local = main.Terrain.ToLocal(p);
            var cell = new Vector3I(
                Mathf.FloorToInt(local.X),
                Mathf.FloorToInt(local.Y),
                Mathf.FloorToInt(local.Z));
            int model = main.GetVoxelModel(cell);
            if (model != 0 && Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model))
                return true;
        }
        return false;
    }

    private Entity? FindBarnacleTarget(Vector3 firingCenter, Player? owner, float maxRangeWorld)
    {
        if (owner == null) return null;
        Entity? best = null;
        float bestManhattan = maxRangeWorld / BarnaclePxWorld;
        foreach (Entity hostile in EnumerateHostiles(this, owner))
        {
            if (hostile == null || hostile.IsDead || hostile.IsQueuedForDeletion() ||
                hostile.DamageImmune)
                continue;
            Vector3 center = hostile.GlobalPosition + Vector3.Up * 0.7f;
            Vector3 d = center - firingCenter;
            float manhattan = Mathf.Abs(d.X) + Mathf.Abs(d.Y) + Mathf.Abs(d.Z);
            if (manhattan >= bestManhattan) continue;
            if (!HasBarnacleClearLine(firingCenter, center)) continue;
            bestManhattan = manhattan;
            best = hostile;
        }
        return best;
    }

    private bool HasBarnacleClearLine(Vector3 from, Vector3 to)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        var hit = tool.Raycast(from, delta / dist, dist);
        return hit == null;
    }

    private void FireBarnacleShotAt(Vector3 targetCenter, bool visualOnly)
    {
        var main = GetTree()?.CurrentScene as Main;
        if (main == null) return;
        bool carried = IsCarriedBySentryBackpack;
        Vector3 firingOffset = carried
            ? Vector3.Zero
            : Vector3.Down * (BarnacleFiringOffsetDownPx * BarnaclePxWorld);
        Vector3 origin = GlobalPosition + firingOffset;
        Vector3 aim = targetCenter - origin;
        if (aim.LengthSquared() < 0.0001f) aim = Vector3.Forward;
        aim = aim.Normalized();

        if (!visualOnly)
        {
            if (SoundManager.PlaySoundIdStyle("Item95", origin))
                BarnacleSoundCount++;
            else
            {
                SoundManager.PlayLegacyNamedCue("Item_95", origin);
                BarnacleSoundCount++;
            }
            SpawnBarnacleDust(15, origin, 2, "barnacle_shot_firing_dust");
            SpawnBarnacleDust(5, origin, 267, "barnacle_shot_firing_smoke");
        }

        const float px = BarnaclePxWorld;
        float worldSpeed = BarnacleShotSpeedPxPerUpdate * px * 60f *
            (BarnacleShotExtraUpdates + 1);
        var shot = new MagicProjectile
        {
            Name = "BarnacleShot1026",
            Position = origin,
            Velocity = aim * worldSpeed,
            Damage = visualOnly ? 0 : BaseDamage,
            CritChance = visualOnly ? 0 : SentryCritChancePercent,
            ApplyDamageVariance = !visualOnly,
            OwnerPlayer = visualOnly ? null : OwnerPlayer,
            Kind = DamageType.Summon,
            SpriteName = "Projectile_1026",
            SpriteFrames = 4,
            SpriteColumns = 1,
            SpriteRows = 4,
            SpritePixelWorldSize = px,
            SpriteFps = 100f,
            LifeSeconds = 3600f / (60f * (BarnacleShotExtraUpdates + 1)),
            CollisionRadius = 0.42f,
            PierceRemaining = 1,
            Knockback = 7.5f,
            HitBuffId = "OnFire",
            HitBuffSeconds = 5f,
            HitBuffSecondsMax = 10f,
            DieOnTerrain = true,
            FinishDustId = 2,
            FinishDustCount = 20,
            FinishSoundName = "Item_167",
            TrailColor = new Color(0.62f, 0.94f, 0.78f, 0.75f),
            TrailIntervalSeconds = 2f / 60f,
            DustGroupName = "barnacle_shot_dust",
            BoltColor = new Color(0.62f, 0.95f, 0.82f),
            SourceItemId = "DeadCellsBarnacleShot1026",
            SkipLegacySpecDefaults = true,
        };
        main.AddChild(shot);
        shot.GlobalPosition = origin;
        shot.AddToGroup("barnacle_shot");
        shot.AddToGroup("deadcells_barnacle_shot");
        if (!visualOnly)
        {
            BarnacleShotsFired++;
            AttacksPerformed++;
        }
    }

    private void UpdateBarnacleVisual()
    {
        if (_barnacleSprite != null && GodotObject.IsInstanceValid(_barnacleSprite))
        {
            _barnacleSprite.ShowFrame(Mathf.Clamp(_barnacleFrame, 0, BarnacleTotalFrames - 1));
        }
        if (_barnacleLight != null && GodotObject.IsInstanceValid(_barnacleLight))
        {
            _barnacleLight.Visible = true;
            _barnacleLight.Position = Vector3.Up * 0.25f;
        }
    }
}
