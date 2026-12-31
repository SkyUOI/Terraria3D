using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

public partial class Boss
{
    // ===== Deerclops (NPC 668), vanilla 1.4.6.2 AI_123_Deerclops =====
    private static readonly int[] DeerclopsAttack1Frames =
        [12, 13, 14, 13, 14, 13, 14, 13, 14, 15, 16, 17];
    private static readonly int[] DeerclopsAttack2Frames =
        [12, 15, 16, 17, 17, 17, 17, 13, 18, 18, 18, 18, 12];
    private static readonly int[] DeerclopsAttack3Frames =
        [19, 20, 21, 22, 21, 22, 21, 22, 23, 24, 23, 24, 23, 24, 20, 19];

    private const float DeerPixelMeters = 0.03125f; // 16 px tile = 0.5 m
    private const float DeerHorizSpeedScale = DeerPixelMeters * 60f; // px/tick -> m/s

    private void CaptureDeerclopsBaseStats()
    {
        if (_deerStatsCaptured) return;
        _deerStatsCaptured = true;
        _deerBaseDamage = ContactDamage;
        _deerBaseDefense = Health?.Defense ?? 0;
        if (BossCatalog.TryGet(TypeId, out var def))
            _deerHalfHeight = 240f * def.PixelWorldSize * 0.5f;
        _deerTimeLeftTicks = 86400f;
    }

    // Extra terrain/VFX/pet-gap fields for COM-21 Deerclops parity.
    private MeshInstance3D? _deerAuraMesh;
    private StandardMaterial3D? _deerAuraMaterial;
    private readonly Dictionary<int, ImageTexture> _deerAuraFrameCache = new();
    private bool _deerGrounded;
    private float _deerGroundTopWorldY;
    private float _deerAirTime;
    private float _deerShakeTrauma;
    private Camera3D? _deerShakeCamera;
    private float _deerIceSoundCooldown;
    private bool _deerStartShakeDone;
    private bool _deerSecondScreamDone;
    private bool _deerLateScreamDone;
    private bool _deerRubbleSoundDone;
    private bool _deerShadowHandsDone;
    private bool _deerTeleportedDone;
    private const float DeerGravity = 38f;
    private const float DeerJumpSpeed = 13.5f;
    private const float DeerMaxFallSpeed = 24f;
    private const float DeerBodyHalfWidth = 0.72f;

    public bool DeerclopsGrounded => _deerGrounded;
    public int DeerclopsJumps { get; private set; }
    public int DeerclopsTerrainCollisionHits { get; private set; }
    public float DeerclopsLastGroundY => _deerGroundTopWorldY;
    public float DeerclopsLastSpikeOriginY { get; private set; }
    public int DeerclopsDustBurstsSpawned { get; private set; }
    public int DeerclopsScreamCount { get; private set; }
    public int DeerclopsRubbleSoundCount { get; private set; }
    public int DeerclopsStepSoundCount { get; private set; }
    public int DeerclopsIceSoundCount { get; private set; }
    public int DeerclopsHitSoundCount { get; private set; }
    public int DeerclopsDeathSoundCount { get; private set; }
    public int DeerclopsShakeEvents { get; private set; }
    public float DeerclopsShakeTrauma => _deerShakeTrauma;
    public bool DeerclopsAuraVisible => _deerAuraMesh != null && _deerAuraMesh.Visible;
    public string DeerclopsAuraSpriteName => "Extra_245";
    public int DeerclopsAuraFrame { get; private set; }

    /// <summary>Force the fade-charge value (0..30) for deterministic tests/showcases.</summary>
    public void ForceDeerclopsFadeCharge(float value) => _deerFadeCharge = Mathf.Clamp(value, 0f, 30f);

    private void SetupDeerclopsAura()
    {
        if (_deerAuraMesh != null || MainSprite == null) return;
        float pixel = BossCatalog.TryGet(TypeId, out var def) ? def.PixelWorldSize : 0.023f;
        _deerAuraMaterial = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.16f, 0.16f, 0f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            NoDepthTest = true,
            RenderPriority = 2,
            EmissionEnabled = true,
            Emission = new Color(1f, 0.12f, 0.12f),
            EmissionEnergyMultiplier = 0.8f,
        };
        _deerAuraMesh = new MeshInstance3D
        {
            Name = "DeerclopsEyeAura",
            Mesh = new QuadMesh { Size = new Vector2(218f * pixel, 240f * pixel) },
            MaterialOverride = _deerAuraMaterial,
            Position = MainSprite.Position,
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        MainSprite.GetParent()?.AddChild(_deerAuraMesh);
        DeerclopsAuraFrame = -1;
    }

    private ImageTexture? GetDeerclopsAuraTexture(int frame)
    {
        if (_deerAuraFrameCache.TryGetValue(frame, out var cached)) return cached;
        var raw = LocalAssets.RawImage("Extra_245");
        if (raw == null) return null;
        int cellW = raw.GetWidth() / 5;
        int cellH = raw.GetHeight() / 5;
        if (cellW <= 0 || cellH <= 0) return null;
        // NPC_668 / Extra_245 draw rectangles use 5 columns x 5 rows row-major indexing:
        // rectangle = value.Frame(5, 5, frame / 5, frame % 5).
        int col = frame / 5;
        int row = frame % 5;
        if (col < 0 || col >= 5 || row < 0 || row >= 5) return null;
        var region = raw.GetRegion(new Rect2I(col * cellW, row * cellH, cellW, cellH));
        var tex = ImageTexture.CreateFromImage(region);
        _deerAuraFrameCache[frame] = tex;
        return tex;
    }

    private void PlayDeerclopsScreamSfx()
    {
        SoundManager.PlaySoundIdStyle("DeerclopsScream", GlobalPosition);
        DeerclopsScreamCount++;
    }

    private void PlayDeerclopsRubbleSfx()
    {
        SoundManager.PlaySoundIdStyle("DeerclopsRubbleAttack", GlobalPosition);
        DeerclopsRubbleSoundCount++;
    }

    private void PlayDeerclopsStepSfx()
    {
        SoundManager.PlaySoundIdStyle("DeerclopsStep", GlobalPosition);
        DeerclopsStepSoundCount++;
    }

    private void PlayDeerclopsIceSfx()
    {
        SoundManager.PlaySoundIdStyle("DeerclopsIceAttack", GlobalPosition);
        DeerclopsIceSoundCount++;
    }

    private void PlayDeerclopsHitSfx()
    {
        SoundManager.PlaySoundIdStyle("DeerclopsHit", GlobalPosition);
        DeerclopsHitSoundCount++;
    }

    private void PlayDeerclopsDeathSfx()
    {
        SoundManager.PlaySoundIdStyle("DeerclopsDeath", GlobalPosition);
        DeerclopsDeathSoundCount++;
    }

    private void SpawnDeerclopsDust(Vector3 worldPosition, int count, Color color,
        float speed = 1.8f, float spread = 0.65f, float duration = 0.5f, float scale = 0.12f)
    {
        var main = MainScene;
        if (main == null) return;
        DeerclopsDustBurst.Spawn(main, worldPosition, count, color, speed, spread, duration, scale);
        DeerclopsDustBurstsSpawned++;
    }

    private void AddDeerclopsShake(float amount)
    {
        if (TypeId != "Deerclops") return;
        float clamped = Mathf.Clamp(amount, 0f, 1f);
        if (clamped <= _deerShakeTrauma) return;
        _deerShakeTrauma = clamped;
        DeerclopsShakeEvents++;
    }

    private void UpdateDeerclopsShake(float dt)
    {
        if (TypeId != "Deerclops") return;
        if (_deerShakeTrauma > 0f)
        {
            _deerShakeTrauma = Mathf.Max(0f, _deerShakeTrauma - dt * 2.4f);
            var cam = GetViewport()?.GetCamera3D();
            if (cam != null)
            {
                if (_deerShakeCamera != null && _deerShakeCamera != cam &&
                    GodotObject.IsInstanceValid(_deerShakeCamera))
                {
                    _deerShakeCamera.HOffset = 0f;
                    _deerShakeCamera.VOffset = 0f;
                }
                _deerShakeCamera = cam;
                float s = _deerShakeTrauma * _deerShakeTrauma;
                cam.HOffset = ((float)GD.RandRange(-1.0, 1.0)) * 0.18f * s;
                cam.VOffset = ((float)GD.RandRange(-1.0, 1.0)) * 0.16f * s;
            }
        }
        else
        {
            ResetDeerclopsShakeCamera();
        }
    }

    private void ResetDeerclopsShakeCamera()
    {
        if (_deerShakeCamera != null && GodotObject.IsInstanceValid(_deerShakeCamera))
        {
            _deerShakeCamera.HOffset = 0f;
            _deerShakeCamera.VOffset = 0f;
        }
        _deerShakeCamera = null;
        _deerShakeTrauma = 0f;
    }

    private static float DeerclopsTerrainScale(VoxelTerrain terrain)
    {
        float scale = Mathf.Abs(terrain.GlobalTransform.Basis.Y.Y);
        return scale > 0.001f ? scale : Constants.BlockSize;
    }

    private static bool DeerclopsCellIsSolidBlock(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        return model != 0 && Blocks.IsSolidModel(model);
    }

    private static float? DeerclopsFindGroundTopWorld(VoxelTerrain terrain, VoxelTool tool,
        Vector3 worldPoint, float bottomWorldY, float maxDownBlocks = 95f)
    {
        Vector3 local = terrain.ToLocal(new Vector3(worldPoint.X, bottomWorldY, worldPoint.Z));
        int cellX = Mathf.FloorToInt(local.X);
        int cellZ = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y + 0.12f);
        int minY = startY - Mathf.CeilToInt(maxDownBlocks);
        for (int y = startY; y >= minY; y--)
        {
            if (!DeerclopsCellIsSolidBlock(tool, new Vector3I(cellX, y, cellZ))) continue;
            Vector3 topLocal = new(local.X, y + 1f, local.Z);
            return terrain.ToGlobal(topLocal).Y;
        }
        return null;
    }

    private bool DeerclopsBodyBlocked(VoxelTerrain terrain, VoxelTool tool, Vector3 center)
    {
        float scale = DeerclopsTerrainScale(terrain);
        Vector3 local = terrain.ToLocal(center);
        float halfLocal = DeerBodyHalfWidth / scale;
        float bottomLocal = local.Y - _deerHalfHeight / scale;
        float[] heights = [0.35f, 1.35f, 2.5f];
        for (int xIndex = -1; xIndex <= 1; xIndex++)
        {
            for (int zIndex = -1; zIndex <= 1; zIndex++)
            {
                float sx = local.X + xIndex * halfLocal;
                float sz = local.Z + zIndex * halfLocal;
                int cx = Mathf.FloorToInt(sx);
                int cz = Mathf.FloorToInt(sz);
                foreach (float hWorld in heights)
                {
                    int cy = Mathf.FloorToInt(bottomLocal + hWorld / scale);
                    if (DeerclopsCellIsSolidBlock(tool, new Vector3I(cx, cy, cz)))
                        return true;
                }
            }
        }
        return false;
    }

    private float DeerclopsGroundCenterY()
    {
        var terrain = MainScene?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null && DeerclopsFindGroundTopWorld(terrain, tool, GlobalPosition,
                    GlobalPosition.Y - _deerHalfHeight + 2f, 95f) is { } ground)
                return ground + _deerHalfHeight;
        }
        return GlobalPosition.Y;
    }

    private bool DeerclopsExpertMode() =>
        (MainScene?.WorldDifficulty ?? "Classic") is "Expert" or "Master" or "Legendary";

    private int DeerclopsHazardDamage(int classicBase)
    {
        float scale = (MainScene?.WorldDifficulty ?? "Classic") switch
        {
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            "Journey" => 0.5f,
            _ => 1f,
        };
        return System.Math.Max(1, (int)System.Math.Round(classicBase * scale));
    }

    private static string DeerclopsStateName(int state) => state switch
    {
        0 => "Idle",
        1 => "ForwardSpikes",
        2 => "GroundSlam",
        3 => "SlowRoar",
        4 => "BothSidesSpikes",
        5 => "ShadowHands",
        6 => "GoHome",
        7 => "TeleportHome",
        8 => "Despawn",
        _ => "Idle",
    };

    private void EnterDeerState(int state, string attackName = "")
    {
        _deerState = state;
        _deerStateTimer = 0f;
        _deerStartShakeDone = false;
        _deerSecondScreamDone = false;
        _deerLateScreamDone = false;
        _deerRubbleSoundDone = false;
        _deerShadowHandsDone = false;
        _deerTeleportedDone = false;
        if (state is 2 or 3 or 5 or 6 or 7 or 8)
            _deerCloseSpikeCount = 0;
        if (state is 1 or 2 or 4)
        {
            _deerFacing = FlatTowardPlayer();
            _deerFacing.Y = 0f;
            if (_deerFacing.LengthSquared() < 0.0001f) _deerFacing = Vector3.Right;
            _deerFacing = _deerFacing.Normalized();
        }
        if (MainSprite != null)
            MainSprite.Scale = Vector3.One;
        if (!string.IsNullOrEmpty(attackName))
        {
            LastDeerclopsAttack = attackName;
            DeerclopsAttackCount++;
        }
        if (state is 1 or 2 or 4)
            PlayDeerclopsScreamSfx();
    }

    /// <summary>Force a Deerclops AI_123 state (tests/showcase).</summary>
    public void ForceDeerclopsAttack(string kind)
    {
        if (TypeId != "Deerclops" || IsDead) return;
        if (!_deerStatsCaptured) CaptureDeerclopsBaseStats();
        switch (kind)
        {
            case "Idle": EnterDeerState(0); break;
            case "ForwardSpikes":
                _deerCloseSpikeCount = 1;
                EnterDeerState(1, "ForwardSpikes");
                break;
            case "GroundSlam": EnterDeerState(2, "GroundSlam"); break;
            case "SlowRoar": EnterDeerState(3, "SlowRoar"); break;
            case "BothSidesSpikes":
                _deerCloseSpikeCount = 2;
                EnterDeerState(4, "BothSidesSpikes");
                break;
            case "ShadowHands": EnterDeerState(5, "ShadowHands"); break;
            case "GoHome": EnterDeerState(6, "GoHome"); break;
            case "TeleportHome": EnterDeerState(7, "TeleportHome"); break;
            case "Despawn": EnterDeerState(8, "Despawn"); break;
        }
    }

    private DeerclopsBossProjectile? SpawnDeerclopsProjectile(string kind, Vector3 origin, int damage,
        float radius, float lifeSeconds, string spriteName, int spriteFrames,
        System.Action<DeerclopsBossProjectile>? configure = null)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return null;
        var projectile = new DeerclopsBossProjectile
        {
            Name = $"Deerclops{kind}",
            Kind = kind,
            Damage = damage,
            Radius = radius,
            LifeSeconds = lifeSeconds,
            TargetPlayer = Player,
            BoltColor = new Color(0.72f, 0.92f, 1f),
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            DisableTerrainCollision = true,
        };
        configure?.Invoke(projectile);
        main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(projectile);
        return projectile;
    }

    private void SpawnDeerclopsSpike(Vector3 basePos, Vector3 direction, float distance, Vector3? explicitOrigin = null)
    {
        Vector3 dir = direction; dir.Y = 0f;
        if (dir.LengthSquared() < 0.0001f) dir = Vector3.Right;
        dir = dir.Normalized();
        Vector3 targetXZ = basePos + dir * distance;
        Vector3 origin = explicitOrigin ?? targetXZ;
        if (!explicitOrigin.HasValue)
        {
            // Vanilla FindBestY: scan the column at the target X for the walkable surface
            // near the encounter ground plane instead of using the boss/player flat Y.
            float fallbackGround = basePos.Y - _deerHalfHeight;
            float groundY = fallbackGround;
            var terrain = MainScene?.Terrain;
            if (terrain != null)
            {
                using var tool = terrain.GetVoxelTool();
                if (tool != null && DeerclopsFindGroundTopWorld(terrain, tool, targetXZ,
                        fallbackGround + 3f, 95f) is { } ground)
                    groundY = ground;
            }
            origin = new Vector3(targetXZ.X, groundY + 0.08f, targetXZ.Z);
        }
        DeerclopsLastSpikeOriginY = origin.Y;
        var projectile = SpawnDeerclopsProjectile("IceSpike", origin, DeerclopsHazardDamage(13), 0.45f, 20f / 60f,
            "Projectile_961", 1, p => p.Velocity = Vector3.Zero);
        if (projectile != null)
        {
            DeerclopsSpikesSpawned++;
            SpawnDeerclopsDust(origin + Vector3.Up * 0.1f, 2, new Color(0.72f, 0.90f, 1f),
                1.3f, 0.4f, 0.32f, 0.075f);
            if (_deerIceSoundCooldown <= 0f)
            {
                PlayDeerclopsIceSfx();
                _deerIceSoundCooldown = 0.06f;
            }
        }
    }

    private void SpawnDeerclopsChunk(int offset)
    {
        Vector3 flat = _deerFacing;
        flat.Y = 0f;
        if (flat.LengthSquared() < 0.0001f) flat = FlatTowardPlayer();
        flat = flat.Normalized();
        Vector3 origin = Vector3.Zero;
        bool foundGround = false;
        var terrain = MainScene?.Terrain;
        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                // Vanilla ShootRubbleUp: source = boss.Top tile, X += direction*3, Y -= 10;
                // scan downward 35 rows for the first solid tile in each column (whichOne = offset).
                float scale = DeerclopsTerrainScale(terrain);
                Vector3 bossLocal = terrain.ToLocal(GlobalPosition);
                Vector3 probeWorld = GlobalPosition + flat * ((3 + offset) * Constants.BlockSize);
                Vector3 probeLocal = terrain.ToLocal(probeWorld);
                int cellX = Mathf.FloorToInt(probeLocal.X);
                int cellZ = Mathf.FloorToInt(probeLocal.Z);
                int topCellY = Mathf.FloorToInt(bossLocal.Y + _deerHalfHeight / scale);
                int startY = topCellY - 10;
                for (int i = 0; i < 35; i++)
                {
                    int cellY = startY + i;
                    if (!DeerclopsCellIsSolidBlock(tool, new Vector3I(cellX, cellY, cellZ))) continue;
                    Vector3 topWorld = terrain.ToGlobal(new Vector3(cellX + 0.5f, cellY + 1f, cellZ + 0.5f));
                    origin = topWorld + Vector3.Up * 0.05f;
                    foundGround = true;
                    break;
                }
            }
        }
        if (!foundGround)
        {
            Vector3 fallbackBase = new(GlobalPosition.X, GlobalPosition.Y - _deerHalfHeight + 0.30f, GlobalPosition.Z);
            origin = fallbackBase + flat * ((3 + offset) * 0.5f);
        }
        // Vanilla: (0,-1).RotatedBy(whichOne * direction * 0.7 * PI/4 / 20).
        float angle = offset * 0.7f * Mathf.Pi / 4f / 20f;
        Vector3 direction = (Vector3.Up * Mathf.Cos(angle) + flat * Mathf.Sin(angle)).Normalized();
        float speed = (8f + GD.Randf() * 8f) * DeerHorizSpeedScale;
        var projectile = SpawnDeerclopsProjectile("IceChunk", origin, DeerclopsHazardDamage(18), 0.55f, 220f / 60f,
            "Projectile_962", 1, p =>
            {
                p.Velocity = direction * speed;
                p.Gravity = 0.15f * 60f * 60f * DeerPixelMeters; // 0.15 px/tick^2
            });
        if (projectile != null)
        {
            DeerclopsChunksSpawned++;
            SpawnDeerclopsDust(origin, 2, new Color(0.88f, 0.95f, 1f), 1.5f, 0.45f, 0.36f, 0.085f);
        }
    }

    private void SpawnDeerclopsShadowHand(int slot = -1)
    {
        if (Player == null || MainScene?.Network?.IsClient == true) return;
        Vector3 target = Player.GlobalPosition + Vector3.Up * 0.85f;
        // Vanilla RandomizeInsanityShadowFor places hostile Insanity Shadows around the
        // target at 200 px; spread the six state-5 hands evenly around the ring in 3D.
        float angle = slot >= 0
            ? slot * Mathf.Tau / 6f + (float)GD.RandRange(-0.22, 0.22)
            : (float)GD.RandRange(0.0, Mathf.Tau);
        Vector3 dir = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        Vector3 origin = target + dir * (200f * DeerPixelMeters);
        Vector3 dash = -dir;
        var projectile = SpawnDeerclopsProjectile("ShadowHand", origin, DeerclopsHazardDamage(10), 0.9f, 2.2f,
            "Projectile_965", 1, p =>
            {
                p.WaitSeconds = 0.45f + GD.Randf() * 0.2f;
                p.TelegraphDirection = dash;
                p.DashSpeed = 8f * 1.875f; // variation 2 max 8 px/tick
                p.Velocity = Vector3.Zero;
            });
        if (projectile != null) DeerclopsShadowHandsSpawned++;
    }

    private void DeerclopsMoveToward(VoxelTool tool, VoxelTerrain terrain, float dt, bool haltMovement, bool goHome)
    {
        if (Player == null) return;
        float hpFrac = Health != null && Health.MaxHealth > 0
            ? (float)Health.CurrentHealth / Health.MaxHealth
            : 1f;
        // Vanilla: speed 3.5 + 1*(1-lifePercent) px/tick, accel lerp 1/4 per tick,
        // stop decel *0.9 per tick, stop when |dx| < 80px (2.5 m).
        float speed = (3.5f + 1f * (1f - hpFrac)) * DeerHorizSpeedScale;
        Vector3 target = goHome ? _deerHome : Player.GlobalPosition;
        Vector3 delta = target - GlobalPosition;
        delta.Y = 0f;
        float distance = delta.Length();
        float ticks = dt * 60f;
        Vector3 horizontal = new(_deerVelocity.X, 0f, _deerVelocity.Z);
        bool flag = distance < 80f * DeerPixelMeters;
        if (haltMovement || flag)
        {
            horizontal *= Mathf.Pow(0.9f, Mathf.Clamp(ticks, 0f, 4f));
            if (horizontal.Length() < 0.1f) horizontal = Vector3.Zero;
        }
        else if (distance > 0.001f)
        {
            Vector3 desired = delta / distance * speed;
            horizontal = horizontal.Lerp(desired, 1f - Mathf.Pow(0.75f, Mathf.Clamp(ticks, 0f, 4f)));
        }
        Vector3 pos = GlobalPosition;
        bool blocked = false;
        if (Mathf.Abs(horizontal.X) > 0.001f)
        {
            Vector3 cand = pos + new Vector3(horizontal.X * dt, 0f, 0f);
            if (DeerclopsBodyBlocked(terrain, tool, cand))
            {
                blocked = true;
                horizontal.X = 0f;
                DeerclopsTerrainCollisionHits++;
            }
            else pos = cand;
        }
        if (Mathf.Abs(horizontal.Z) > 0.001f)
        {
            Vector3 cand = pos + new Vector3(0f, 0f, horizontal.Z * dt);
            if (DeerclopsBodyBlocked(terrain, tool, cand))
            {
                blocked = true;
                horizontal.Z = 0f;
                DeerclopsTerrainCollisionHits++;
            }
            else pos = cand;
        }
        bool wasGroundedBefore = _deerGrounded;
        float vertical = _deerVelocity.Y;
        if (blocked && wasGroundedBefore && vertical <= 21.0f)
        {
            // Real terrain jump: when the boss's voxel body is blocked by a hill/block step,
            // launch upward toward vanilla's -8 px/tick lift (scaled for 3D mass).
            vertical = DeerJumpSpeed;
            DeerclopsJumps++;
            wasGroundedBefore = false;
            SpawnDeerclopsDust(new Vector3(pos.X, pos.Y - _deerHalfHeight + 0.15f, pos.Z), 5,
                new Color(0.90f, 0.96f, 1f), 1.7f, 0.65f, 0.42f, 0.10f);
        }
        bool groundedNow = false;
        float bottomBefore = pos.Y - _deerHalfHeight;
        float? ground = DeerclopsFindGroundTopWorld(terrain, tool, pos, bottomBefore, 95f);
        if (vertical <= 0f)
        {
            if (ground.HasValue && wasGroundedBefore && bottomBefore <= ground.Value + 0.12f &&
                bottomBefore >= ground.Value - 0.35f)
            {
                pos.Y = ground.Value + _deerHalfHeight;
                vertical = 0f;
                groundedNow = true;
                _deerGroundTopWorldY = ground.Value;
            }
            else
            {
                vertical = Mathf.Max(-DeerMaxFallSpeed, vertical - DeerGravity * dt);
                float nextBottom = pos.Y - _deerHalfHeight + vertical * dt;
                if (ground.HasValue && vertical < 0f && nextBottom <= ground.Value)
                {
                    pos.Y = ground.Value + _deerHalfHeight;
                    vertical = 0f;
                    groundedNow = true;
                    _deerGroundTopWorldY = ground.Value;
                }
                else
                {
                    pos.Y += vertical * dt;
                    if (ground.HasValue) _deerGroundTopWorldY = ground.Value;
                }
            }
        }
        else
        {
            vertical = Mathf.Max(-DeerMaxFallSpeed, vertical - DeerGravity * dt);
            pos.Y += vertical * dt;
            if (ground.HasValue) _deerGroundTopWorldY = ground.Value;
        }
        bool wasGrounded = wasGroundedBefore;
        _deerGrounded = groundedNow;
        if (groundedNow && !wasGrounded && _deerAirTime > 0.12f)
        {
            SpawnDeerclopsDust(new Vector3(pos.X, _deerGroundTopWorldY + 0.12f, pos.Z), 6,
                new Color(0.90f, 0.96f, 1f), 2.0f, 0.8f, 0.45f, 0.11f);
            AddDeerclopsShake(0.35f);
            PlayDeerclopsStepSfx();
        }
        _deerAirTime = groundedNow ? 0f : _deerAirTime + dt;
        GlobalPosition = pos;
        _deerVelocity = new Vector3(horizontal.X, vertical, horizontal.Z);
        _deerHorizontal = new Vector2(horizontal.X, horizontal.Z);
    }

    private Vector2 _deerHorizontal;
    private float _deerWalkCounter;

    private void TickDeerclops(float dt)
    {
        if (!_deerStatsCaptured) CaptureDeerclopsBaseStats();
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        if (!_deerHomeSet)
        {
            _deerHome = GlobalPosition;
            _deerHomeSet = true;
        }
        _deerTimeLeftTicks = Mathf.Max(0f, _deerTimeLeftTicks - dt * 60f);
        _deerIceSoundCooldown = Mathf.Max(0f, _deerIceSoundCooldown - dt);
        float ticks = dt * 60f;

        float hpFrac = Health != null && Health.MaxHealth > 0
            ? (float)Health.CurrentHealth / Health.MaxHealth
            : 1f;
        Vector3 playerCenter = Player.GlobalPosition + Vector3.Up * 0.85f;
        float distanceToPlayer = GlobalPosition.DistanceTo(playerCenter);
        bool far = distanceToPlayer >= 450f * DeerPixelMeters;
        _deerFadeCharge = Mathf.Clamp(_deerFadeCharge + (far ? ticks : -ticks), 0f, 30f);
        bool immune = _deerFadeCharge >= 30f;

        // Expert/Master SpawnPassiveShadowHands: 80 ticks at full HP down to 40 at 0% HP.
        if (DeerclopsExpertMode())
        {
            _deerShadowClock += ticks;
            float interval = 40f + 40f * hpFrac;
            if (_deerShadowClock >= interval)
            {
                _deerShadowClock = 0f;
                SpawnDeerclopsShadowHand();
            }
        }
        else
        {
            _deerShadowClock = 0f;
        }

        bool haltMovement = false;
        bool goHome = false;
        _deerStateTimer += dt;
        int tick = Mathf.FloorToInt(_deerStateTimer * 60f + 0.0001f);

        switch (_deerState)
        {
            case 0:
                {
                    // Vanilla ShouldRunAway(isChasing:true): dead player or >= 2400 px (75 m).
                    if (Player.IsDead || distanceToPlayer >= 2400f * DeerPixelMeters)
                    {
                        EnterDeerState(6, "GoHome");
                        break;
                    }
                    bool grounded = _deerGrounded;
                    float hdist = new Vector2(Player.GlobalPosition.X - GlobalPosition.X,
                        Player.GlobalPosition.Z - GlobalPosition.Z).Length();
                    float vdiff = Mathf.Abs(playerCenter.Y - GlobalPosition.Y);
                    bool flag4 = hdist >= vdiff * 0.6f || Mathf.Sqrt(hdist * hdist + vdiff * vdiff) < 48f * DeerPixelMeters;
                    bool flag5 = vdiff <= 4.5f;
                    if (grounded && hdist < 120f * DeerPixelMeters && flag5 && _deerCloseSpikeCount >= 2)
                    {
                        EnterDeerState(4, "BothSidesSpikes");
                        break;
                    }
                    if (grounded && hdist < 120f * DeerPixelMeters && flag5 && flag4)
                    {
                        _deerCloseSpikeCount++;
                        EnterDeerState(1, "ForwardSpikes");
                        break;
                    }
                    bool moving = _deerHorizontal.Length() > 0.05f;
                    if (grounded && moving && tick >= 240)
                    {
                        EnterDeerState(2, "GroundSlam");
                        break;
                    }
                    if (grounded && !moving && tick >= 90)
                    {
                        EnterDeerState(5, "ShadowHands");
                        break;
                    }
                    if (grounded && tick >= 120 && !Player.HasBuff("Slow") &&
                        hdist > 100f * DeerPixelMeters)
                    {
                        EnterDeerState(3, "SlowRoar");
                        break;
                    }
                    break;
                }
            case 1:
                {
                    haltMovement = true;
                    // Vanilla MakeSpikesForward: starts at tick 36, 4 spikes per 4 ticks,
                    // xOffset 0..19 placed 3 tiles in front of the boss.
                    if (tick >= 36 && !_deerStartShakeDone)
                    {
                        _deerStartShakeDone = true;
                        AddDeerclopsShake(0.65f);
                    }
                    if (tick >= 36 && tick < 80 && (tick - 36) % 4 == 0)
                    {
                        int groupStart = (tick - 36) / 4 * 4;
                        for (int i = groupStart; i < groupStart + 4 && i < 20; i++)
                            SpawnDeerclopsSpike(GlobalPosition, _deerFacing, (3 + i) * 0.5f);
                    }
                    if (tick >= 80)
                        EnterDeerState(0);
                    break;
                }
            case 2:
                {
                    haltMovement = true;
                    // Vanilla ShootRubbleUp: 20 chunks, one per tick from tick 32..51;
                    // screams at tick 0 and tick 12, rubble sound + downward camera punch at tick 32.
                    if (tick >= 12 && !_deerSecondScreamDone)
                    {
                        _deerSecondScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    if (tick >= 32 && !_deerRubbleSoundDone)
                    {
                        _deerRubbleSoundDone = true;
                        PlayDeerclopsRubbleSfx();
                        AddDeerclopsShake(0.8f);
                    }
                    if (tick >= 32 && tick < 52)
                        SpawnDeerclopsChunk(tick - 32);
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 3:
                {
                    haltMovement = true;
                    if (tick >= 30 && !_deerLateScreamDone)
                    {
                        _deerLateScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    // Vanilla: ticks 28..60 step 4 apply Slow (buff 32) for 720 ticks (12 s) within 800 px.
                    if (tick >= 28 && tick <= 60 && tick % 4 == 0)
                    {
                        AddDeerclopsShake(0.5f);
                        if (GlobalPosition.DistanceTo(playerCenter) < 800f * DeerPixelMeters &&
                            !Player.HasBuff("Slow"))
                        {
                            Player.ApplyBuff("Slow", 12f);
                            DeerclopsSlowApplications++;
                        }
                    }
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 4:
                {
                    haltMovement = true;
                    // Vanilla MakeSpikesBothSides: from tick 56, pairs of xOffset 0..14 on each side.
                    if (tick >= 56 && !_deerStartShakeDone)
                    {
                        _deerStartShakeDone = true;
                        AddDeerclopsShake(0.65f);
                    }
                    if (tick >= 56)
                    {
                        int num4 = tick - 56;
                        if (num4 >= 0 && num4 < 30 && num4 % 2 == 0)
                        {
                            for (int i = num4; i < num4 + 2 && i < 15; i++)
                            {
                                SpawnDeerclopsSpike(GlobalPosition, _deerFacing, i * 0.5f);
                                SpawnDeerclopsSpike(GlobalPosition, -_deerFacing, i * 0.5f);
                            }
                        }
                    }
                    if (tick >= 90)
                        EnterDeerState(0);
                    break;
                }
            case 5:
                {
                    haltMovement = true;
                    if (tick >= 30 && !_deerLateScreamDone)
                    {
                        _deerLateScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    if (tick >= 28 && tick <= 60 && tick % 4 == 0)
                        AddDeerclopsShake(0.45f);
                    if (tick >= 30 && !_deerShadowHandsDone)
                    {
                        _deerShadowHandsDone = true;
                        for (int i = 0; i < 6; i++)
                            SpawnDeerclopsShadowHand(i);
                    }
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 6:
                {
                    // Vanilla ShouldRunAway(isChasing:false): player alive, within 2400 px, and in
                    // Snow or within 480 px of the boss home -> return to idle/chase.
                    bool playerNear = !Player.IsDead && distanceToPlayer < 2400f * DeerPixelMeters;
                    bool snowOrNearHome = Player.IsInSnowZone() ||
                        Player.GlobalPosition.DistanceTo(_deerHome) <= 480f * DeerPixelMeters;
                    if (playerNear && snowOrNearHome)
                    {
                        EnterDeerState(0);
                        break;
                    }
                    if (_deerTimeLeftTicks <= 0f)
                    {
                        EnterDeerState(8, "Despawn");
                        break;
                    }
                    goHome = true;
                    float homeDist3 = GlobalPosition.DistanceTo(_deerHome);
                    if (homeDist3 < 1020f * DeerPixelMeters &&
                        (_deerStateTimer * 60f % 600f) < 420f)
                        haltMovement = true;
                    if (homeDist3 >= 1020f * DeerPixelMeters && tick >= 1500)
                        EnterDeerState(7, "TeleportHome");
                    break;
                }
            case 7:
                {
                    haltMovement = true;
                    if (tick >= 30 && !_deerLateScreamDone)
                    {
                        _deerLateScreamDone = true;
                        PlayDeerclopsScreamSfx();
                    }
                    if (tick >= 28 && tick <= 60 && tick % 4 == 0)
                        AddDeerclopsShake(0.45f);
                    if (tick >= 40 && !_deerTeleportedDone)
                    {
                        _deerTeleportedDone = true;
                        float centerY = _deerHome.Y;
                        var terrain = MainScene?.Terrain;
                        if (terrain != null)
                        {
                            using var tool = terrain.GetVoxelTool();
                            if (tool != null && DeerclopsFindGroundTopWorld(terrain, tool, _deerHome,
                                    _deerHome.Y - _deerHalfHeight + 2f, 95f) is { } ground)
                                centerY = ground + _deerHalfHeight;
                        }
                        GlobalPosition = new Vector3(_deerHome.X, centerY, _deerHome.Z);
                        _deerVelocity = Vector3.Zero;
                        _deerHorizontal = Vector2.Zero;
                        _deerGrounded = true;
                        DeerclopsTeleports++;
                    }
                    if (tick >= 60)
                        EnterDeerState(0);
                    break;
                }
            case 8:
                {
                    haltMovement = true;
                    float progress = Mathf.Clamp(tick / 40f, 0f, 1f);
                    if (MainSprite != null)
                        MainSprite.Scale = Vector3.One * Mathf.Lerp(1f, 0.05f, progress);
                    if (tick >= 40)
                    {
                        SpawnDeerclopsDust(GlobalPosition, 8, new Color(0.9f, 0.96f, 1f),
                            2.0f, 0.8f, 0.5f, 0.13f);
                        // Vanilla state 8 despawns without death drops or a boss-defeat flag.
                        QueueFree();
                        return;
                    }
                    break;
                }
        }

        if (!IsQueuedForDeletion() && _deerState != 8)
        {
            var terrain = MainScene?.Terrain;
            if (terrain != null)
            {
                using var tool = terrain.GetVoxelTool();
                if (tool != null)
                    DeerclopsMoveToward(tool, terrain, dt, haltMovement, goHome);
            }
        }
        if (IsQueuedForDeletion()) return;
        DamageImmune = immune;
        Velocity = Vector3.Zero;
        UpdateDeerclopsPresentation(dt);
    }

    private void UpdateDeerclopsPresentation(float dt)
    {
        if (MainSprite == null) return;
        _deerAnimClock += dt;
        int tick = Mathf.FloorToInt(_deerStateTimer * 60f + 0.0001f);
        int frame;
        switch (_deerState)
        {
            case 1:
            case 4:
                frame = DeerclopsAttack1Frames[Mathf.Min(DeerclopsAttack1Frames.Length - 1, tick / 4)];
                break;
            case 2:
                frame = DeerclopsAttack2Frames[Mathf.Min(DeerclopsAttack2Frames.Length - 1, tick / 4)];
                break;
            case 3:
            case 5:
            case 7:
            case 8:
                frame = DeerclopsAttack3Frames[Mathf.Min(DeerclopsAttack3Frames.Length - 1, tick / 4)];
                break;
            default:
                float speed = _deerHorizontal.Length();
                if (!_deerGrounded || _deerVelocity.Y > 0.5f)
                {
                    _deerWalkCounter = 0f;
                    frame = 1;
                }
                else if (speed < 0.15f)
                {
                    _deerWalkCounter = 0f;
                    frame = 0;
                }
                else
                {
                    // Vanilla frameCounter += |velocity.X| each tick, /15 -> frames 2..9.
                    _deerWalkCounter += speed / DeerPixelMeters * dt;
                    if (_deerWalkCounter < 0f || _deerWalkCounter >= 150f)
                        _deerWalkCounter = 0f;
                    frame = 2 + Mathf.Min(7, (int)(_deerWalkCounter / 15f));
                }
                break;
        }
        if (frame != _deerLastFrame)
        {
            int previousFrame = _deerLastFrame;
            _deerLastFrame = frame;
            MainSprite.ShowFrame(frame);
            if ((frame == 4 || frame == 9) && previousFrame != frame)
            {
                PlayDeerclopsStepSfx();
                SpawnDeerclopsDust(new Vector3(GlobalPosition.X, GlobalPosition.Y - _deerHalfHeight + 0.12f,
                    GlobalPosition.Z), 3, new Color(0.90f, 0.96f, 1f), 1.5f, 0.55f, 0.4f, 0.095f);
            }
        }
        if (_deerAuraMesh != null)
        {
            bool showAura = _deerFadeCharge > 0.01f && _deerState != 8;
            _deerAuraMesh.Visible = showAura;
            if (showAura)
            {
                if (DeerclopsAuraFrame != frame)
                {
                    DeerclopsAuraFrame = frame;
                    if (_deerAuraMaterial != null && GetDeerclopsAuraTexture(frame) is { } tex)
                        _deerAuraMaterial.AlbedoTexture = tex;
                }
                if (_deerAuraMaterial != null)
                {
                    float remap = Mathf.Clamp(_deerFadeCharge / 20f, 0f, 1f);
                    _deerAuraMaterial.AlbedoColor = new Color(1f, 0.16f, 0.16f, 0.65f * remap);
                }
            }
        }
    }

    /// <summary>
    /// Vanilla 1.4.6.2 RegisterBoss_Deerclops + RegisterBossTrophies normal drops:
    /// 1/10 trophy all modes; Classic/Journey 1/7 mask, 1/3 Eye Bone, 1/3 Eyebrella,
    /// 1/3 Radio Thing, 1/14 Dizzy's Rare Gecko Chester, and one of Pew-matic Horn /
    /// Weather Pain / Houndius Shootius / Lucy the Axe. Expert/Master use bag 5111.
    /// </summary>
    private void SpawnDeerclopsDrops(Main main)
    {
        if (GD.Randi() % 10 == 0)
            SpawnItemDrop("DeerclopsTrophy", 1, "Deerclops");
        if (main.WorldDifficulty is "Expert" or "Master" or "Legendary") return;
        if (GD.Randi() % 7 == 0) SpawnItemDrop("DeerclopsMask", 1, "Deerclops");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("ChesterPetItem", 1, "Deerclops");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("Eyebrella", 1, "Deerclops");
        if (GD.Randi() % 3 == 0) SpawnItemDrop("DontStarveShaderItem", 1, "Deerclops");
        if (GD.Randi() % 14 == 0) SpawnItemDrop("DizzyHat", 1, "Deerclops");
        string[] pool = ["PewMaticHorn", "WeatherPain", "HoundiusShootius", "LucyTheAxe"];
        SpawnItemDrop(pool[GD.RandRange(0, pool.Length - 1)], 1, "Deerclops");
    }
}
