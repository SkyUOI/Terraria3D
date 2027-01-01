using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Flying Dutchman (vanilla NPC 491 PirateShip, aiStyle 93) and its four NPC 492 cannon
/// ports (aiStyle 75 type-492 branch). Fixed-60Hz AI state machines live in
/// Boss.Ai093PirateShip.cs and PirateShipCannon.Ai075.cs.
/// </summary>
public partial class Boss
{
    public bool IsPirateShipBoss => TypeId == "PirateShip";
    public int PirateShipState => _pirateShipState;
    public string LastPirateShipAttack { get; private set; } = string.Empty;
    public int PirateShipAttackCount { get; private set; }
    public int PirateShipCannonsFired { get; private set; }
    public int PirateShipSpawnedPirates { get; private set; }
    public int PirateShipCannonCount => CountBossParts("PirateShipCannon");

    public int PirateShipPartsAlive
    {
        get
        {
            int count = 0;
            foreach (var part in _parts)
            {
                if (part is PirateShipCannon && GodotObject.IsInstanceValid(part) &&
                    !part.IsDead && !part.IsQueuedForDeletion())
                    count++;
            }
            return count;
        }
    }

    public int PirateShipAi093TicksProcessed { get; private set; }
    public int PirateShipAi093DustBursts { get; private set; }
    public int PirateShipAi093PirateSpawnEvents { get; private set; }
    public int PirateShipAi093SpawnedCannons { get; private set; }
    public float PirateShipAi093VelocityXPx => _ai093State.VelocityXPx;
    public float PirateShipAi093VelocityYScreenPx => _ai093State.VelocityYScreenPx;
    public float PirateShipAi093Rotation => _ai093State.Rotation;
    public int PirateShipAi093SpriteDirection => _ai093State.SpriteDirection;
    public float PirateShipAi093LocalAi3 => _ai093State.LocalAI3;
    public float PirateShipAi093CenterXPx => _ai093State.CenterXPx;
    public float PirateShipAi093CenterYScreenPx => _ai093State.CenterYScreenPx;
    public Ai093State PirateShipAi093Snapshot => _ai093State;

    private bool _pirateShipInitialized;
    private int _pirateShipState;
    private bool _pirateShipDying;
    private readonly List<(Hd2dSprite Sprite, float ScreenX, float ScreenY)> _pirateOverlays = [];
    private Ai093State _ai093State;
    private Ai093Events _ai093Events;
    private float _ai093Accumulator;
    private float _ai093ZLock;
    private bool _ai093StateInitialized;

    private int Ai093RuntimeNextInt(int minInclusive, int maxExclusive) =>
        maxExclusive <= minInclusive ? minInclusive : GD.RandRange(minInclusive, maxExclusive - 1);

    private float Ai093RuntimeNextFloat() => GD.Randf();

    private void InitializePirateShip()
    {
        if (_pirateShipInitialized) return;
        _pirateShipInitialized = true;
        CollisionMask = 0;
        CollisionLayer = 1;
        IsFlying = true;
        Velocity = Vector3.Zero;
        _pirateShipState = 0;
        _pirateShipDying = false;
        // NPC 491 SetDefaults: dontTakeDamage = true until all four cannons are destroyed.
        DamageImmune = true;
        LastPirateShipAttack = string.Empty;
        PirateShipAttackCount = 0;
        PirateShipCannonsFired = 0;
        PirateShipSpawnedPirates = 0;
        PirateShipAi093TicksProcessed = 0;
        PirateShipAi093DustBursts = 0;
        PirateShipAi093PirateSpawnEvents = 0;
        PirateShipAi093SpawnedCannons = 0;
        ResetPirateShipAudioCounters();
        if (Health != null)
            Health.KnockbackResistance = 1f;
        // Vanilla draws NPC_491 with origin (208,460) at the NPC center and every Extra
        // overlay in screen space relative to that origin.
        if (MainSprite != null)
        {
            MainSprite.AlwaysAnimate = false;
            MainSprite.WalkFrameCount = 0;
            MainSprite.ShowFrame(0);
        }
        SetupPirateShipExtras();
        InitializeAi093State();
        UpdatePirateShipBillboard();
    }

    private void InitializeAi093State()
    {
        _ai093ZLock = GlobalPosition.Z;
        _ai093State = CreateAi093State(GlobalPosition);
        _ai093State.Ai0 = -1f;
        _ai093State.Ai1 = -1f;
        _ai093State.Ai2 = -1f;
        _ai093State.Ai3 = -1f;
        _ai093Events = default;
        _ai093Accumulator = 0f;
        _ai093StateInitialized = true;
    }

    private (Vector3 Right, Vector3 TowardCamera) PirateCameraBasis()
    {
        Vector3 right = Vector3.Right;
        Vector3 towardCamera = Vector3.Back;
        var cam = GetViewport()?.GetCamera3D();
        if (cam != null && GodotObject.IsInstanceValid(cam))
        {
            right = cam.GlobalTransform.Basis.X;
            right.Y = 0f;
            right = right.LengthSquared() > 0.0001f ? right.Normalized() : Vector3.Right;
            towardCamera = cam.GlobalPosition - GlobalPosition;
            towardCamera.Y = 0f;
            towardCamera = towardCamera.LengthSquared() > 0.0001f ? towardCamera.Normalized() : Vector3.Back;
        }
        return (right, towardCamera);
    }

    /// <summary>
    /// Convert a vanilla screen-space pixel offset (screen Y positive down) from the
    /// ship's NPC center plus a depth offset toward the camera into a world offset.
    /// </summary>
    public Vector3 PirateShipWorldOffset(float screenXpx, float screenYpx, float towardCameraDepth = 0f)
    {
        var (right, toward) = PirateCameraBasis();
        return right * (screenXpx * Ai093Pixel) + Vector3.Up * (-screenYpx * Ai093Pixel) +
            toward * towardCameraDepth;
    }

    public Vector3 PirateCannonWorldPosition(float cannonCenterXPx, float cannonCenterYScreenPx)
    {
        float dx = cannonCenterXPx - _ai093State.CenterXPx;
        float dyScreen = cannonCenterYScreenPx - _ai093State.CenterYScreenPx;
        var (right, toward) = PirateCameraBasis();
        return GlobalPosition + right * (dx * Ai093Pixel) +
            Vector3.Up * (-dyScreen * Ai093Pixel) + toward * 0.35f;
    }

    /// <summary>Keep the billboarded hull pivot and Extra overlays aligned.</summary>
    public void UpdatePirateShipBillboard()
    {
        if (!_pirateShipInitialized) return;
        var (right, toward) = PirateCameraBasis();
        const float px = 0.03125f;
        if (MainSprite != null)
            MainSprite.Position = right * (87f * px) + Vector3.Up * (193f * px);
        foreach (var overlay in _pirateOverlays)
        {
            if (overlay.Sprite != null && GodotObject.IsInstanceValid(overlay.Sprite))
            {
                overlay.Sprite.Position = right * (overlay.ScreenX * px) +
                    Vector3.Up * (overlay.ScreenY * px) + toward * 0.08f;
            }
        }
    }

    private void AddPirateShipOverlay(string spriteName, int frames, float frameHeightPx,
        float screenXpx, float screenYpx)
    {
        const float px = 0.03125f;
        var overlay = new Hd2dSprite
        {
            Name = $"PirateShip_{spriteName}",
            SpriteName = spriteName,
            TotalFrames = frames,
            SheetColumns = 1,
            SheetRows = frames,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = frames,
            AnimationFps = 8f,
            PixelWorldSize = px,
            BottomOffsetY = -frameHeightPx * px * 0.5f,
            AlwaysAnimate = frames > 1,
        };
        if (GetNodeOrNull<Node3D>("Model/Model3D") != null)
            overlay.SuppressMesh = true;
        AddChild(overlay);
        _pirateOverlays.Add((overlay, screenXpx, screenYpx));
    }

    /// <summary>
    /// Vanilla Main.DrawNPC overlays TextureAssets.Extra[40..45] (flags, banners and
    /// tattered sails) on NPC 491 with a shared 4-frame animation counter localAI[3]/8.
    /// </summary>
    private void SetupPirateShipExtras()
    {
        AddPirateShipOverlay("Extra_40", 4, 44f, 102f, 406f);
        for (int i = 0; i < 5; i++)
            AddPirateShipOverlay("Extra_41", 8, 88f, -96f + 34f * i, -74f);
        for (int i = 0; i < 2; i++)
            AddPirateShipOverlay("Extra_42", 4, 160f, 158f - 106f * i, 222f);
        for (int i = 0; i < 2; i++)
            AddPirateShipOverlay("Extra_43", 4, 90f, 42f - 178f * i, 399f);
        AddPirateShipOverlay("Extra_44", 4, 112f, -134f, 246f);
        AddPirateShipOverlay("Extra_45", 4, 152f, -60f, 254f);
    }

    private int PirateProjectileDamage(int classicDamage)
    {
        string diff = MainScene?.WorldDifficulty ?? "Classic";
        float mult = diff switch
        {
            "Journey" => 0.5f,
            "Expert" => 2f,
            "Master" or "Legendary" => 3f,
            _ => 1f,
        };
        return Math.Max(1, (int)(classicDamage * mult));
    }

    public void NotifyPirateShipCannonDestroyed(PirateShipCannon part)
    {
        // Each destroyed cannon is NPC 492 (GetNPCInvasionGroup 3): -1 invasion size.
        MainScene?.WorldEvents?.NotifyPirateEnemyKilled(492);
    }

    private void FirePirateShipCannon(PirateShipCannon cannon, float velocityXPx, float velocityYScreenPx)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        Vector3 origin = cannon.GlobalPosition;
        var proj = new BossHazardProjectile
        {
            Name = "PirateShipCannonball",
            Velocity = new Vector3(velocityXPx * Ai093Pixel * 60f,
                -velocityYScreenPx * Ai093Pixel * 60f, 0f),
            Damage = PirateProjectileDamage(PirateShipCannon.Ai075ClassicDamage),
            Radius = 0.45f,
            LifeSeconds = 10f,
            TargetPlayer = Player,
            BoltColor = new Color(0.42f, 0.42f, 0.45f),
            SpriteName = "Projectile_240",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.06f,
            DisableTerrainCollision = true,
            ArcGravity = 0.18f * Ai093Pixel * 60f * 60f,
            ArcGravityDelaySeconds = 16f / 60f,
            DragPerSecond = -MathF.Log(0.991f) * 60f,
            DragStartSeconds = 16f / 60f,
        };
        proj.AddToGroup("pirate_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        PirateShipCannonsFired++;
        PirateShipAttackCount++;
        LastPirateShipAttack = "Cannonball";
        PlayPirateShipAttackCue();
    }

    private void FirePirateShipCannonAtPlayer(PirateShipCannon cannon)
    {
        Vector3 origin = cannon.GlobalPosition;
        Vector3 target = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.75f
            : origin + Vector3.Down * 6f;
        Vector3 to = target - origin;
        float length = to.Length();
        float dirX = length > 0.0001f ? to.X / length : 0f;
        float dirYScreen = length > 0.0001f ? -to.Y / length : 1f;
        float velocityX = dirX * PirateShipCannon.Ai075ProjectileDirSpeed;
        float velocityYScreen = dirYScreen * PirateShipCannon.Ai075ProjectileDirSpeed - PirateShipCannon.Ai075ProjectileDropYPx;
        FirePirateShipCannon(cannon, velocityX, velocityYScreen);
    }

    private int PirateCannonsAliveMask()
    {
        int mask = 0;
        foreach (var part in _parts)
        {
            if (part is PirateShipCannon cannon && GodotObject.IsInstanceValid(cannon) &&
                !cannon.IsDead && !cannon.IsQueuedForDeletion())
            {
                int slot = Mathf.Clamp(cannon.CannonIndex, 0, Ai093CannonCount - 1);
                mask |= 1 << slot;
            }
        }
        return mask;
    }

    private void SpawnAi093Cannon(int slot)
    {
        var spawner = MainScene?.SpawnManager;
        if (spawner == null) return;
        Vector2 initialCenter = Ai093InitialCannonCenterPx(_ai093State, slot);
        Vector3 world = new(initialCenter.X * Ai093Pixel, -initialCenter.Y * Ai093Pixel, _ai093ZLock);
        if (spawner.SpawnPirateShipCannon(this, slot, world) != null)
            PirateShipAi093SpawnedCannons++;
    }

    /// <summary>Voxel z row of the fixed spawn plane for the vertical terrain probe.</summary>
    private int Ai093VoxelZ()
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null) return 0;
        Vector3 local = terrain.ToLocal(new Vector3(0f, 0f, _ai093ZLock));
        return Mathf.FloorToInt(local.Z);
    }

    private float Ai093ComputeGroundGapPixels(in Ai093State state, VoxelTool tool, int voxelZ)
    {
        float centerWorldX = state.CenterXPx * Ai093Pixel;
        float bottomWorldY = -(state.CenterYScreenPx + Ai093HeightPx * 0.5f) * Ai093Pixel;
        int direction = Math.Sign(state.VelocityXPx);
        int tileX = Mathf.FloorToInt(centerWorldX / 0.5f) + direction * 10;
        int startVoxelY = Mathf.FloorToInt(bottomWorldY / 0.5f);
        bool Solid(int x, int y)
        {
            int model = (int)tool.GetVoxel(new Vector3I(x, y, voxelZ));
            return Blocks.IsSolidModel(model) && !Blocks.IsPlatformModel(model);
        }
        int gapTiles;
        if (Solid(tileX, startVoxelY))
        {
            gapTiles = 1;
        }
        else
        {
            gapTiles = 150;
            for (int k = 0; k < 150; k++)
            {
                if (Solid(tileX, startVoxelY - k))
                {
                    gapTiles = k - 1;
                    break;
                }
            }
            if (gapTiles < 0) gapTiles = 0;
        }
        return gapTiles * 16f;
    }

    private Vector3 Ai093PixelToWorld(float xPx, float yScreenPx)
    {
        return new Vector3(xPx * Ai093Pixel, -yScreenPx * Ai093Pixel, _ai093ZLock);
    }

    private void TickPirateShip(float dt)
    {
        if (!_pirateShipInitialized) InitializePirateShip();
        if (IsDead) return;
        if (!_ai093StateInitialized) InitializeAi093State();
        _ai093Accumulator += dt * 60f;
        int steps = (int)_ai093Accumulator;
        if (steps <= 0) return;
        _ai093Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead || _pirateShipDying || IsQueuedForDeletion()) return;
            StepAi093RuntimeTick();
        }
        Velocity = Vector3.Zero;
    }

    private void StepAi093RuntimeTick()
    {
        var main = MainScene;
        using var tool = main?.Terrain?.GetVoxelTool();
        bool targetAvailable = Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead;
        Vector3 targetWorld = targetAvailable
            ? Player!.GlobalPosition + Vector3.Up * 0.75f
            : GlobalPosition;
        float targetXPx = targetWorld.X / Ai093Pixel;
        float targetYScreenPx = -targetWorld.Y / Ai093Pixel;
        float gapPx = 800f;
        if (tool != null)
            gapPx = Ai093ComputeGroundGapPixels(_ai093State, tool, Ai093VoxelZ());
        var ctx = new Ai093Context
        {
            TargetAvailable = targetAvailable,
            TargetCenterXPx = targetXPx,
            TargetCenterYScreenPx = targetYScreenPx,
            GroundGapPx = gapPx,
            CannonsAliveMask = PirateCannonsAliveMask(),
            IsServerSide = main?.Network?.IsClient != true,
        };
        var ev = _ai093Events;
        _ai093State = StepAi093PirateShip(_ai093State, ctx,
            Ai093RuntimeNextInt, Ai093RuntimeNextFloat, ref ev);
        _ai093Events = ev;
        PirateShipAi093TicksProcessed++;
        ApplyAi093Events(ev);
        if (IsDead || _pirateShipDying) return;
        GlobalPosition = new Vector3(_ai093State.CenterXPx * Ai093Pixel,
            -_ai093State.CenterYScreenPx * Ai093Pixel, _ai093ZLock);
    }

    private void ApplyAi093Events(Ai093Events ev)
    {
        if (ev.SpawnCannons)
        {
            int existing = 0;
            foreach (var part in _parts)
                if (part is PirateShipCannon && GodotObject.IsInstanceValid(part) && !part.IsQueuedForDeletion())
                    existing++;
            if (existing == 0)
                for (int slot = 0; slot < Ai093CannonCount; slot++)
                    SpawnAi093Cannon(slot);
        }
        if (ev.Die)
        {
            _pirateShipDying = true;
            _pirateShipState = 1;
            DamageImmune = false;
            if (Health != null && !Health.IsDead)
                Health.Kill();
            return;
        }
        if (ev.SpawnPirate)
        {
            var main = MainScene;
            if (main != null && main.Network?.IsClient != true)
            {
                Vector3 origin = Ai093PixelToWorld(ev.PirateOriginXPx, ev.PirateOriginYScreenPx);
                var enemy = PirateEnemy.Spawn(main, ev.PirateNpcId, origin);
                if (enemy != null)
                {
                    enemy.Velocity = new Vector3(ev.PirateVelocityXPx * Ai093Pixel * 60f,
                        -ev.PirateVelocityYScreenPx * Ai093Pixel * 60f, 0f);
                    PirateShipSpawnedPirates++;
                    PirateShipAi093PirateSpawnEvents++;
                }
            }
        }
        if (ev.Dust228Count > 0)
        {
            var main = MainScene;
            if (main != null && main.Network?.IsClient != true)
            {
                SpawnInvasionBossDust(GlobalPosition + Vector3.Up * 0.35f, 228,
                    Math.Min(ev.Dust228Count, 2), 1.4f, 0.5f, false, true);
                PirateShipAi093DustBursts++;
            }
        }
    }

    public bool PirateCannonCanHitTarget(float cannonCenterXPx, float cannonCenterYScreenPx)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player) || Player.IsDead)
            return false;
        var terrain = MainScene?.Terrain;
        if (terrain == null) return true;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return true;
        Vector3 from = new(cannonCenterXPx * Ai093Pixel, -cannonCenterYScreenPx * Ai093Pixel, _ai093ZLock);
        Vector3 to = Player.GlobalPosition + Vector3.Up * 0.75f;
        Vector3 delta = to - from;
        float dist = delta.Length();
        if (dist < 0.05f) return true;
        using var hit = tool.Raycast(from, delta / dist, dist - 0.05f);
        return hit == null;
    }

    public PirateShipCannon.Ai075Context BuildPirateCannonContext(bool canHitTarget)
    {
        bool targetAlive = Player != null && GodotObject.IsInstanceValid(Player) && !Player.IsDead;
        Vector3 targetWorld = targetAlive
            ? Player!.GlobalPosition + Vector3.Up * 0.75f
            : GlobalPosition;
        return new PirateShipCannon.Ai075Context
        {
            ShipAlive = !IsDead && !_pirateShipDying && _ai093StateInitialized,
            ShipCenterXPx = _ai093State.CenterXPx,
            ShipCenterYScreenPx = _ai093State.CenterYScreenPx,
            ShipRotation = _ai093State.Rotation,
            ShipScale = 1f,
            ShipSpriteDirection = _ai093State.SpriteDirection,
            ShipDirection = _ai093State.Direction,
            ShipTimeLeft = 3600f,
            ShipVelocityXPx = _ai093State.VelocityXPx,
            ShipVelocityYScreenPx = _ai093State.VelocityYScreenPx,
            TargetCenterXPx = targetWorld.X / Ai093Pixel,
            TargetCenterYScreenPx = -targetWorld.Y / Ai093Pixel,
            TargetAlive = targetAlive,
            CanHitTarget = canHitTarget,
            IsServerSide = MainScene?.Network?.IsClient != true,
        };
    }

    public void FirePirateShipCannonFromAi075(PirateShipCannon cannon,
        in PirateShipCannon.Ai075Events ev)
    {
        if (!ev.FireCannonball) return;
        FirePirateShipCannon(cannon, ev.VelocityXPx, ev.VelocityYScreenPx);
    }

    /// <summary>Test/showcase helper: fire one volley from every surviving cannon now.</summary>
    public void ForcePirateShipAttack(string kind)
    {
        if (!IsPirateShipBoss || IsDead) return;
        EnsureComInitialized();
        if (!_pirateShipInitialized) InitializePirateShip();
        string k = (kind ?? string.Empty).ToLowerInvariant();
        if (k is "cannonball" or "cannon" or "fire" or "")
        {
            bool any = false;
            foreach (var part in _parts)
            {
                if (part is PirateShipCannon cannon && GodotObject.IsInstanceValid(cannon) &&
                    !cannon.IsDead && !cannon.IsQueuedForDeletion())
                {
                    FirePirateShipCannonAtPlayer(cannon);
                    any = true;
                }
            }
            if (any)
            {
                LastPirateShipAttack = "Cannonball";
                if (PirateShipAttackCount == 0)
                    PirateShipAttackCount = 1;
            }
        }
    }

    private void SpawnPirateShipDrops(Main main)
    {
        int NextRoll(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        var drops = PirateDropCatalog.RollShipDrops(main.WorldDifficulty ?? "Classic", NextRoll);
        foreach (var drop in drops)
            SpawnItemDrop(drop.ItemId, drop.Amount, TypeId);
    }
}
