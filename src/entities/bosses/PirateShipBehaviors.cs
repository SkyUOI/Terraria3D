using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.entities.bosses;

/// <summary>
/// Flying Dutchman (vanilla NPC 491 PirateShip, aiStyle 93): invulnerable ghost ship that
/// mounts four NPC 492 cannon ports along its hull. Cannons fire Projectile 240 cannonballs
/// every 240 ticks; the ship drifts over the player and spawns extra pirates during the
/// invasion. Destroying all four cannons kills the ship and awards RegisterPirateDrops /
/// Master relic + The Black Spot (no boss health bar, matching vanilla).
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

    private bool _pirateShipInitialized;
    private int _pirateShipState;
    private bool _pirateShipDying;
    private readonly float[] _pirateCannonTimers = new float[4];
    private readonly List<(Hd2dSprite Sprite, float ScreenX, float ScreenY)> _pirateOverlays = new();
    private float _pirateSpawnTimer = 7f;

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
        ResetPirateShipAudioCounters();
        _pirateSpawnTimer = 7f;
        if (Health != null)
            Health.KnockbackResistance = 1f;
        // Vanilla draws NPC_491 with origin (208,460) at the NPC center and every Extra
        // overlay / cannon port in screen space relative to that origin. The mannequin is
        // billboarded, so keep the art/pivot and all mounted points in the active camera's
        // horizontal billboard plane (right vector from the viewport camera).
        if (MainSprite != null)
        {
            MainSprite.AlwaysAnimate = false;
            MainSprite.WalkFrameCount = 0;
            MainSprite.ShowFrame(0);
        }
        SetupPirateShipExtras();
        var spawner = MainScene?.SpawnManager;
        if (spawner != null)
        {
            const float px = 0.03125f;
            var (right, toward) = PirateCameraBasis();
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = right * ((-122f + 68f * i) * px) + Vector3.Up * (30f * px) + toward * 0.35f;
                spawner.SpawnPirateShipCannon(this, i, GlobalPosition + offset);
                _pirateCannonTimers[i] = 1.4f + 0.85f * i;
            }
        }
        UpdatePirateShipBillboard();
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
    /// Convert a vanilla screen-space pixel offset from the ship's NPC center (origin
    /// 208,460) plus a depth offset toward the camera into a world offset from boss origin.
    /// </summary>
    public Vector3 PirateShipWorldOffset(float screenXpx, float screenYpx, float towardCameraDepth = 0f)
    {
        var (right, toward) = PirateCameraBasis();
        return right * (screenXpx * 0.03125f) + Vector3.Up * (screenYpx * 0.03125f) +
            toward * towardCameraDepth;
    }

    /// <summary>Keep the billboarded hull pivot, Extra overlays and NPC 492 ports aligned.</summary>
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
        foreach (var part in _parts)
        {
            if (part is PirateShipCannon cannon && GodotObject.IsInstanceValid(cannon) &&
                !cannon.IsDead && !cannon.IsQueuedForDeletion())
            {
                Vector3 offset = right * ((-122f + 68f * cannon.CannonIndex) * px) +
                    Vector3.Up * (30f * px) + toward * 0.35f;
                cannon.GlobalPosition = GlobalPosition + offset;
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
    /// Screen offsets are relative to the NPC_491 frame pivot (208,460): right positive.
    /// </summary>
    private void SetupPirateShipExtras()
    {
        // Extra[40] 56x44 x4 frames: origin bottom-center at (102, -384) screen.
        AddPirateShipOverlay("Extra_40", 4, 44f, 102f, 406f);
        // Extra[41] 60x88 x8 frames: five copies at x = -96 + 34*i, y = +40 screen.
        for (int i = 0; i < 5; i++)
            AddPirateShipOverlay("Extra_41", 8, 88f, -96f + 34f * i, -74f);
        // Extra[42] 72x160 x4 frames: two copies at x = 158 - 106*i, y = -302 screen.
        for (int i = 0; i < 2; i++)
            AddPirateShipOverlay("Extra_42", 4, 160f, 158f - 106f * i, 222f);
        // Extra[43] 48x90 x4 frames: two copies at x = 42 - 178*i, y = -444 screen.
        for (int i = 0; i < 2; i++)
            AddPirateShipOverlay("Extra_43", 4, 90f, 42f - 178f * i, 399f);
        // Extra[44] 52x112 x4 frames at (-134, -302); Extra[45] 142x152 x4 at (-60, -330).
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

    private PirateShipCannon? FindPirateShipCannon(int index)
    {
        foreach (var part in _parts)
        {
            if (part is PirateShipCannon cannon && cannon.CannonIndex == index &&
                GodotObject.IsInstanceValid(cannon) && !cannon.IsDead && !cannon.IsQueuedForDeletion())
                return cannon;
        }
        return null;
    }

    public void NotifyPirateShipCannonDestroyed(PirateShipCannon part)
    {
        // Each destroyed cannon is NPC 492 (GetNPCInvasionGroup 3): -1 invasion size.
        MainScene?.WorldEvents?.NotifyPirateEnemyKilled(492);
    }

    private void MovePirateShipToward(Vector3 target, float speed, float dt)
    {
        Vector3 to = target - GlobalPosition;
        if (to.LengthSquared() > 0.0001f)
            GlobalPosition += to.Normalized() * Mathf.Min(speed, to.Length() * 3f) * dt;
        Velocity = Vector3.Zero;
    }

    private void FirePirateShipCannon(PirateShipCannon cannon)
    {
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true) return;
        Vector3 origin = cannon.GlobalPosition + new Vector3(0f, 0f, 0.25f);
        Vector3 target = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.8f
            : origin + Vector3.Down * 6f;
        Vector3 to = target - origin;
        float dist = to.Length();
        const float gravity = 12f;
        float flight = Mathf.Clamp(dist / 22f, 0.55f, 1.8f);
        float vx = to.X / flight;
        float vz = to.Z / flight;
        float vy = (to.Y + 0.5f * gravity * flight * flight) / flight;
        var proj = new BossHazardProjectile
        {
            Name = "PirateShipCannonball",
            Velocity = new Vector3(vx, vy, vz),
            Damage = PirateProjectileDamage(30),
            Radius = 0.45f,
            LifeSeconds = 5.5f,
            TargetPlayer = Player,
            BoltColor = new Color(0.42f, 0.42f, 0.45f),
            SpriteName = "Projectile_240",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.06f,
            DisableTerrainCollision = true,
            ArcGravity = gravity,
        };
        proj.AddToGroup("pirate_projectile");
        main.AddChild(proj);
        proj.GlobalPosition = origin;
        main.Network?.TrackHostBossProjectile(proj);
        PirateShipCannonsFired++;
        LastPirateShipAttack = "Cannonball";
        PlayPirateShipAttackCue();
    }

    private void CheckPirateShipParts()
    {
        if (_pirateShipDying || _pirateShipState != 0) return;
        if (PirateShipPartsAlive > 0) return;
        if (MainScene?.Network?.IsClient == true) return;
        // Vanilla AI_093: when all four NPC 492 cannons are gone the ship calls
        // StrikeNPCNoInteraction(9999) and dies, dropping NPC 491 loot.
        _pirateShipDying = true;
        _pirateShipState = 1;
        DamageImmune = false;
        if (Health != null && !Health.IsDead)
            Health.Kill();
    }

    private int CountAlivePiratesForShip()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("pirate_enemy"))
            if (node is PirateEnemy enemy && GodotObject.IsInstanceValid(enemy) && !enemy.IsDead &&
                !enemy.IsQueuedForDeletion())
                count++;
        return count;
    }

    private void TickPirateShip(float dt)
    {
        if (!_pirateShipInitialized) InitializePirateShip();
        if (IsDead) return;
        CheckPirateShipParts();
        if (IsDead || _pirateShipDying) return;

        Vector3 playerPos = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition : GlobalPosition - Vector3.Up * 8f;
        Vector3 target = playerPos + new Vector3(
            Mathf.Sin(_specialTimer * 0.35f) * 3.0f,
            8.8f + Mathf.Sin(_specialTimer * 1.2f) * 0.4f,
            -4.5f);
        MovePirateShipToward(target, 6.0f, dt);

        // Each cannon fires every 240 ticks (4 seconds), staggered by initial timers.
        for (int i = 0; i < 4; i++)
        {
            var cannon = FindPirateShipCannon(i);
            if (cannon == null) continue;
            _pirateCannonTimers[i] -= dt;
            if (_pirateCannonTimers[i] > 0f) continue;
            _pirateCannonTimers[i] += 4.0f;
            FirePirateShipCannon(cannon);
        }

        // Vanilla AI_093: random pirate drops out of the ship (Main.rand.Next(300) == 0).
        _pirateSpawnTimer -= dt;
        if (_pirateSpawnTimer > 0f) return;
        _pirateSpawnTimer = 8.0f;
        var main = MainScene;
        if (main == null || main.Network?.IsClient == true || main.WorldEvents?.PirateInvasionActive != true)
            return;
        if (CountAlivePiratesForShip() >= 12) return;
        int[] ids = [212, 213, 214, 215];
        int npcId = ids[GD.RandRange(0, ids.Length - 1)];
        Vector3 pos = GlobalPosition + new Vector3((float)GD.RandRange(-3.5, 3.5), -0.5f,
            (float)GD.RandRange(-1.5, 1.5));
        if (PirateEnemy.Spawn(main, npcId, pos) != null)
            PirateShipSpawnedPirates++;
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
                    FirePirateShipCannon(cannon);
                    any = true;
                }
            }
            if (any)
            {
                LastPirateShipAttack = "Cannonball";
                PirateShipAttackCount++;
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
