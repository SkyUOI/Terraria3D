using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.audio;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.bosses;
using Terraria3D.entities.npcs;
using Terraria3D.items;
using Terraria3D.modding.hooks;
using Terraria3D.world;

namespace Terraria3D;

public partial class Player : CharacterBody3D, IDamageable
{
    [Export]
    public int Speed = 3;
    [Export]
    public float RotateSenY = 0.14f;
    [Export]
    public float RotateSenX = 0.14f;
    [Export]
    public string PlayerName = "guest";

    internal PlrData Profile { get; set; }
    internal double SessionSeconds { get; private set; }

    [Export] public Node3D PlayerModel { get; set; }
    [Export] public VoxelViewer Viewer { get; set; }
    [Export] public CollisionShape3D BodyShape { get; set; }

    [Export]
    Main _main;
    [Export]
    ui.main_game_ui.MainGameUi _mainGameUi;

    [Export]
    public int Health = 100;
    [Export]
    public int HealthMax = 100;
    [Export]
    public int Mana = 20;
    [Export]
    public int ManaMax = 20;
    /// <summary>Vanilla jumpSpeed 5.01 px/tick at 16 px = 0.5 world units and 60 ticks/s.</summary>
    [Export]
    public float JumpVelocity = PlayerMovementRules.DefaultJumpSpeedWorld;

    [Export]
    Camera3D _camera3D;

    [Export]
    public bool Enable;

    public const float MaxBreath = 200f;
    public float Breath { get; set; } = MaxBreath;
    public bool Godmode { get; set; }
    public SpecialEquipmentController? SpecialEquip { get; private set; }
    public RainbowBoulderPetCompanion? RainbowBoulderPet { get; private set; }
    private readonly List<SummonMinion> _activeMinions = new();
    private readonly List<PlayerSentry> _activeSentries = new();
    private readonly List<Dd2SentryTower> _activeDd2Towers = new();
    private StardustGuardian? _stardustGuardian;

    // ── Comm/non-Solar lunar armor set effects ──────────────────────────
    public const int BaseMaxMinions = 3;
    public const int BaseMaxSentries = 1;
    private bool _vortexStealthActive;
    private float _stealth = 1f;
    private float _downTapWindow;
    private float _nebulaDropCooldown;
    private float _nebulaLifeCounter;
    private float _nebulaManaCounter;

    // ── Combat ──────────────────────────────────────────────────────────

    [Export]
    public float InvincibilityTime { get; set; } = 0.66f;

    private float _invincibilityTimer;
    private int _tileContactDamageTicks;
    private int _suffocateDelay;
    private int _suffocationRegenCount;
    private MeshInstance3D? _heldItemMesh;
    private StandardMaterial3D? _heldItemMat;
    private StandardMaterial3D? _heldVoxelMat;
    private QuadMesh? _heldItemQuad;
    private bool _heldItemVoxelActive;
    private bool _heldTorchActive;
    private int _heldTorchStyle = -1;
    private bool _heldTorchLit;
    private ShaderMaterial? _heldTorchShaftMat;
    private ShaderMaterial? _heldTorchFlameMat;
    private OmniLight3D? _handTorchLight;
    private string _lastHeldItemId = string.Empty;
    private string _lastHeldIconItemId = string.Empty;
    private bool _lastHeldTorchLit;
    private MeshInstance3D? _playerHd2dQuad;
    private bool _playerHd2dQuadLookedUp;
    private int _cachedBiomeTorchStyle = -1;
    private float _torchBiomeStyleTimer;
    private float _swingTimer;
    private float _swingDuration = SwingDuration;
    private const float SwingDuration = 0.22f;
    private float _useCooldown;
    private float _statusBuffVfxTimer;
    public float UseCooldownRemaining => _useCooldown;
    /// <summary>Vanilla Player.ItemTimeIsZero proxy: no active item use-time cooldown.</summary>
    public bool ItemTimeIsZero => _useCooldown <= 0f;
    public bool ItemTimeIsZeroForTest => ItemTimeIsZero;
    public void SetUseCooldownForTest(float seconds) => _useCooldown = Mathf.Max(0f, seconds);
    private int _shieldParryTicks;
    public bool ShieldRaised { get; private set; }
    public int ShieldParryTimeLeft => _shieldParryTicks;
    private int _phoenixShotCounter;
    public int PhantomPhoenixCounter => _phoenixShotCounter;
    public float LastSwingDuration => _swingDuration;
    public int SelectedItemBaseDamage => Inventory.SelectedItem?.Type?.Damage ?? 0;
    public int SelectedItemCritBonus => SelectedItemCriticalBonus;
    private float _walkAnimClock;
    private int _lastWalkFrame = -1;
    private bool _canDoubleJump;
    private bool _wasAirborne;
    private float _fallStartY;
    private bool _gravityFlipped;
    private SightHighlighter? _sightHighlighter;
    private Vector3? _wormholeTargetOverrideForTest;
    private Vector3? _potionOfReturnOriginalPosition;
    private Vector3? _potionOfReturnHomePosition;
    private PotionOfReturnPortal? _portalOfReturnHome;
    private PotionOfReturnPortal? _portalOfReturnExit;
    // Vanilla RecallPotion/PotionOfReturn: ItemTimeIsZero -> Item_3 + ApplyItemTime(30);
    // itemTime == 20 (10 ticks later) -> Item_6 + teleport + consume.
    private const float PotionUseTimeSeconds = 30f / 60f;
    private const float PotionTeleportDelaySeconds = 10f / 60f;
    private string _pendingPotionUseItemId = string.Empty;
    private int _pendingPotionUseSlot = -1;
    private float _pendingPotionUseRemaining;
    private float _hpRegenTimer;
    private float _armorLifeRegenAccumulator;
    private float _manaRegenTimer;
    private OmniLight3D? _buffLight;
    private float _torchBlessingTimer;
    private OmniLight3D? _infernoLight;
    private Node3D? _infernoRing;
    private float _infernoDamageTimer = 1f;
    // Vanilla slowFall caps fall speed at maxFallSpeed/3, or /10 while holding Up.
    private const float FeatherfallBaseFallSpeedCap = PlayerMovementRules.DefaultMaxFallSpeedWorld / 3f;
    private const float FeatherfallGlideFallSpeedCap = PlayerMovementRules.DefaultMaxFallSpeedWorld / 10f;
    public int StrangeBrewHealOverrideForTest { get; set; } = -1;
    public int StrangeBrewDelayTicksOverrideForTest { get; set; } = -1;
    public float StrangeBrewImmuneRollOverrideForTest { get; set; } = -1f;
    /// <summary>Test override for WorldGen.KillTile_ShouldDropSeeds Next(2): -1 random, 0 success branch, 1 failure.</summary>
    public int PlantSeedRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for vanilla Sickle cut Hay Next(1,3): -1 random, 0/1 -> 1/2 Hay.</summary>
    public int SickleHayRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for JungleRose tile 61 Next(20): -1 random, 0 success, >0 fail.</summary>
    public int JungleRoseRollOverrideForTest { get; set; } = -1;
    /// <summary>Test overrides for MushroomPlants tile 71 Next(40) seed / Next(2) mushroom rolls.</summary>
    public int MushroomPlantSeedRollOverrideForTest { get; set; } = -1;
    public int MushroomPlantMushroomRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for AshPlants tile 637 Next(100) seed roll: -1 random, 0 success.</summary>
    public int AshPlantsSeedRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for Vines + CordageGuide Next(2): -1 random, 0 success, 1 fail.</summary>
    public int VineCordageRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for cracked dungeon brick cascade rolls: -1 random, 0 break, 1 save.</summary>
    public int CrackedBrickCascadeRollOverrideForTest { get; set; } = -1;
    private bool _supportCascadeActive;
    /// <summary>Test override for Hallowed Plants tile 73 Lucky Clover Next(1000): -1 random, 0 success.</summary>
    public int LuckyCloverRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for NPC.SpawnNPC BlueSlime -> Pinky RollLuck(180): -1 random, 0 converts to Pinky.</summary>
    public int PinkySpawnRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for Staff of Regrowth fallback SelectRandom(182,180,179,183,181): -1 random, 0..4 index.</summary>
    public int StaffOfRegrowthMossRollOverrideForTest { get; set; } = -1;
    /// <summary>Test override for Paint Scraper LongMoss Main.rand.Next(9): -1 random, 0..8 forced.</summary>
    public int PaintScraperLongMossRollOverrideForTest { get; set; } = -1;
    /// <summary>Test overrides for herb harvest Next(1,3)/Next(1,6)/Next(1,4): -1 random.</summary>
    public int HerbHarvestCountRollOverrideForTest { get; set; } = -1;
    public int HerbSeedCountRollOverrideForTest { get; set; } = -1;
    /// <summary>Test overrides for Main.DamageVar: int.MinValue = random, NaN = random float.</summary>
    public int DamageVarFirstRollOverrideForTest { get; set; } = int.MinValue;
    public int DamageVarBonusRollOverrideForTest { get; set; } = int.MinValue;
    public float DamageVarLuckProcOverrideForTest { get; set; } = float.NaN;
    public float InvincibilityTimeRemaining => _invincibilityTimer;
    public int TorchesConvertedByBlessing { get; private set; }
    public bool HasFeatherfallBuff => Buffs.HasBuff("Featherfall");
    public bool WaterWalkingActive => SupportsWaterWalkingSurface;
    public bool GravitationActive => Buffs.HasBuff("Gravitation");
    public bool GravityFlipped => _gravityFlipped;
    public int GravityDirection => _gravityFlipped ? -1 : 1;
    public bool OnLiquidSurface { get; private set; }
    public FluidType SurfaceLiquidType { get; private set; } = FluidType.None;
    public bool SpelunkerActive => Buffs.HasBuff("Spelunker");
    public bool HunterActive => Buffs.HasBuff("Hunter");
    public bool DangersenseActive => Buffs.HasBuff("Dangersense");
    public bool BiomeSightActive => Buffs.HasBuff("BiomeSight");
    public int SightOreHighlightCount => _sightHighlighter?.OreMarkerCount ?? 0;
    public int SightHazardHighlightCount => _sightHighlighter?.HazardMarkerCount ?? 0;
    public int SightInfectedHighlightCount => _sightHighlighter?.InfectedMarkerCount ?? 0;
    public int SightEnemyHighlightCount => _sightHighlighter?.EnemyMarkerCount ?? 0;
    public int SightHighlightRefreshCount => _sightHighlighter?.RefreshCount ?? 0;
    public Node? SightHighlighterNode => _sightHighlighter;
    public bool IsMale => Profile?.Male ?? true;
    /// <summary>Vanilla Player.team: 0 None, 1 Red, 2 Green, 3 Blue, 4 Yellow, 5 Pink.</summary>
    public int Team
    {
        get => Profile?.Team ?? 0;
        set { if (Profile != null) Profile.Team = Math.Clamp(value, 0, 5); }
    }
    /// <summary>Vanilla Player.numberOfDeathsPVE.</summary>
    public int DeathsPve { get; private set; }
    /// <summary>Vanilla Player.numberOfDeathsPVP.</summary>
    public int DeathsPvp { get; private set; }
    public void SetDeathCountersForLoad(int pve, int pvp)
    {
        DeathsPve = Math.Max(0, pve);
        DeathsPvp = Math.Max(0, pvp);
    }
    public void IncrementDeathCounter(bool pvp)
    {
        if (pvp) DeathsPvp++;
        else DeathsPve++;
        if (Profile != null)
        {
            Profile.DeathsPve = DeathsPve;
            Profile.DeathsPvp = DeathsPvp;
        }
    }
    // ── Multiplayer remote avatar action state accessors ────────────
    public string SyncedHeldItemId => Inventory.SelectedItem?.ItemId ?? string.Empty;
    public bool IsSwingingForSync => _swingTimer > 0f;
    public float SwingPhaseForSync => _swingTimer > 0f ? Mathf.Clamp(1f - _swingTimer / Mathf.Max(0.01f, _swingDuration), 0f, 1f) : 0f;
    public string MountKindForSync => SpecialEquip is { IsMounted: true } special ? special.ActiveMountKind : string.Empty;
    public bool HasGrappleForSync => SpecialEquip?.IsGrappling == true;
    public Vector3 GrappleAnchorForSync => SpecialEquip?.GrappleAnchor ?? Vector3.Zero;
    public List<string> ActiveMinionKindsForSync()
    {
        var kinds = new List<string>();
        foreach (var minion in _activeMinions)
            if (minion != null && GodotObject.IsInstanceValid(minion))
                kinds.Add(minion.MinionKind);
        return kinds;
    }

    /// <summary>Vanilla Player.hostile (PvP toggle).</summary>
    public bool PvpEnabled { get; set; }
    public bool Hostile => PvpEnabled;

    public bool RequestTogglePvp()
    {
        if (_main?.Network != null && _main.Network.SessionActive)
        {
            if (_main.Network.IsClient && !_main.Network.IsHandshakeComplete) return false;
            _main.Network.RequestLocalTeamAndPvp(Team, !PvpEnabled);
            return true;
        }
        PvpEnabled = !PvpEnabled;
        return true;
    }

    public bool RequestSetTeam(int team)
    {
        team = Math.Clamp(team, 0, 5);
        if (team == Team) return false;
        if (_main?.Network != null && _main.Network.SessionActive)
        {
            _main.Network.RequestLocalTeamAndPvp(team, PvpEnabled);
            return true;
        }
        Team = team;
        return true;
    }

    public void ApplyNetworkTeamAndPvp(int team, bool hostile)
    {
        int clamped = Math.Clamp(team, 0, 5);
        bool changed = clamped != Team;
        Team = clamped;
        PvpEnabled = hostile;
        if (changed) RefreshAppearance();
    }
    public void SetTeamForTest(int team) => Team = team;
    public int GetTeamForTest() => Team;
    public int GenderChangeUses { get; private set; }
    private Vector3? _teleportationTargetOverrideForTest;
    public int TeleportationPotionUses { get; private set; }
    public Vector3 LastTeleportDestination { get; private set; }
    public void SetTeleportationTargetForTest(Vector3 target) => _teleportationTargetOverrideForTest = target;
    public void ClearTeleportationTargetForTest() => _teleportationTargetOverrideForTest = null;
    public bool PotionOfReturnActive => _potionOfReturnOriginalPosition.HasValue && _potionOfReturnHomePosition.HasValue;
    public Vector3 PotionOfReturnOriginalPositionForTest => _potionOfReturnOriginalPosition ?? Vector3.Zero;
    public Vector3 PotionOfReturnHomePositionForTest => _potionOfReturnHomePosition ?? Vector3.Zero;
    public int PotionOfReturnPortalCount =>
        (GodotObject.IsInstanceValid(_portalOfReturnHome) ? 1 : 0) +
        (GodotObject.IsInstanceValid(_portalOfReturnExit) ? 1 : 0);
    public int PotionOfReturnUses { get; private set; }
    public int PotionOfReturnReturns { get; private set; }
    public int RecallPotionUses { get; private set; }
    public string PendingPotionUseItemId => _pendingPotionUseItemId;
    public float PendingPotionUseRemaining => _pendingPotionUseRemaining;
    public bool PendingRecallPotionUse => _pendingPotionUseItemId == "RecallPotion";
    public bool PendingPotionOfReturnUse => _pendingPotionUseItemId == "PotionOfReturn";
    public int WormholePotionUses { get; private set; }
    public Vector3 LastWormholeDestination { get; private set; }
    public void SetWormholeTargetForTest(Vector3 target) => _wormholeTargetOverrideForTest = target;
    public void ClearWormholeTargetForTest() => _wormholeTargetOverrideForTest = null;
    public int RedPotionUses { get; private set; }
    public bool IsInvisible => Buffs.HasBuff("Invisibility");
    public bool ShineActive => Buffs.HasBuff("Shine");
    public bool NightOwlActive => Buffs.HasBuff("NightOwl");
    public bool BuffLightActive => _buffLight?.Visible == true;
    public float BuffLightRange => _buffLight?.OmniRange ?? 0f;
    public bool PlayerModelVisible => PlayerModel?.Visible == true;
    public bool ThirdPersonModelUpright => ThirdPersonView && PlayerModel != null && PlayerModel.Visible &&
        Mathf.Abs(PlayerModel.Rotation.X) < 0.001f && Mathf.Abs(PlayerModel.Rotation.Y) < 0.001f &&
        Mathf.Abs(PlayerModel.Rotation.Z) < 0.001f && PlayerModel.Scale.Y > 0f;
    public Vector3 PlayerModelRotationDegrees => PlayerModel?.RotationDegrees ?? Vector3.Zero;
    public bool InfernoActive => Buffs.HasBuff("Inferno");
    public bool InfernoVisualActive => _infernoRing?.Visible == true;
    public int InfernoDamageTicks { get; private set; }
    public float InfernoRadius => 200f * 0.03125f;
    public bool BuilderActive => Buffs.HasBuff("Builder");

    // Vanilla Player.DefaultTileRangeX/Y and TileReachCheckSettings.Simple limit.
    public const int DefaultTileRangeX = 5;
    public const int DefaultTileRangeY = 3;
    public const int TileReachLimit = 20;

    /// <summary>
    /// Vanilla tileRangeX/Y equipment bonuses (Player.UpdateEquips):
    /// Toolbox (ItemID 1923) adds +1 X/+1 Y; Extendo Grip / Architect Gizmo Pack /
    /// Hand Of Creation set equippedAnyTileRangeAcc once for +3 X/+2 Y (not stacking).
    /// </summary>
    public int TileRangeXBonusBlocks =>
        (Equipment.HasAccessory("Toolbox") ? 1 : 0) +
        (Equipment.HasAccessory("ExtendoGrip") ||
         Equipment.HasAccessory("ArchitectGizmoPack") ||
         Equipment.HasAccessory("HandOfCreation") ? 3 : 0);
    public int TileRangeYBonusBlocks =>
        (Equipment.HasAccessory("Toolbox") ? 1 : 0) +
        (Equipment.HasAccessory("ExtendoGrip") ||
         Equipment.HasAccessory("ArchitectGizmoPack") ||
         Equipment.HasAccessory("HandOfCreation") ? 2 : 0);

    /// <summary>Vanilla Player.tileRangeX/Y after accessory bonuses, capped at TileReachLimit before TB.</summary>
    public int TileRangeX => Math.Min(DefaultTileRangeX + TileRangeXBonusBlocks, TileReachLimit);
    public int TileRangeY => Math.Min(DefaultTileRangeY + TileRangeYBonusBlocks, TileReachLimit);

    /// <summary>Vanilla Player.blockRange: Builder buff +1 and Toolbelt accessory +1.</summary>
    public int BlockRangeBlocks =>
        (Buffs.HasBuff("Builder") ? 1 : 0) +
        (Equipment.HasAccessory("Toolbelt") ? 1 : 0);

    /// <summary>Backward-compatible X-axis tile/tool range bonus accessor.</summary>
    public float ToolRangeBonusBlocks => TileRangeXBonusBlocks;
    public float ToolRangeYBonusBlocks => TileRangeYBonusBlocks;
    /// <summary>
    /// Placement reach bonus: Builder potion blockRange + Toolbelt blockRange + the
    /// tileRangeX accessory bonuses (Toolbox +1, Extendo/Architect/Hand +3).
    /// </summary>
    public float PlacementRangeBonusBlocks =>
        (Buffs.HasBuff("Builder") ? 1f : 0f) +
        (Equipment.HasAccessory("Toolbelt") ? 1f : 0f) +
        TileRangeXBonusBlocks;

    /// <summary>Vanilla Item.tileBoost for the held item (tools and non-tool placeables).</summary>
    public static int ItemTileBoost(string? itemId) => MiningSystem.GetItemTileBoost(itemId);

    /// <summary>
    /// Vanilla IsInTileInteractionRange TB argument: held item.tileBoost, plus Player.blockRange
    /// for tile/wall placement interactions (not mining tools or buckets).
    /// </summary>
    public int TileInteractionBoost(string? itemId, bool placement) =>
        ItemTileBoost(itemId) + (placement ? BlockRangeBlocks : 0);

    /// <summary>
    /// Vanilla TileReachCheckSettings.Simple.GetTileRegion mapped to the 3D player body:
    /// the player's occupied voxel AABB expanded by tileRangeX/Y (+TB) in every axis.
    /// </summary>
    public void GetTileInteractionRegion(int tileBoost, out Vector3I min, out Vector3I max)
    {
        Vector3 local = _main?.Terrain != null
            ? _main.Terrain.ToLocal(GlobalPosition)
            : GlobalPosition / Constants.BlockSize;
        float radiusBlocks = GetBodyRadius() / Constants.BlockSize;
        float halfHeightBlocks = GetFeetOffsetY() / Constants.BlockSize;
        int bodyMinX = Mathf.FloorToInt(local.X - radiusBlocks);
        int bodyMaxX = Mathf.Max(bodyMinX, Mathf.CeilToInt(local.X + radiusBlocks) - 1);
        int bodyMinZ = Mathf.FloorToInt(local.Z - radiusBlocks);
        int bodyMaxZ = Mathf.Max(bodyMinZ, Mathf.CeilToInt(local.Z + radiusBlocks) - 1);
        int bodyMinY = Mathf.FloorToInt(local.Y - halfHeightBlocks);
        int bodyMaxY = Mathf.Max(bodyMinY, Mathf.CeilToInt(local.Y + halfHeightBlocks) - 1);
        int xReach = TileRangeX + tileBoost;
        int yReach = TileRangeY + tileBoost;
        min = new Vector3I(bodyMinX - xReach, bodyMinY - yReach, bodyMinZ - xReach);
        max = new Vector3I(bodyMaxX + xReach, bodyMaxY + yReach, bodyMaxZ + xReach);
    }

    /// <summary>Vanilla Player.IsInTileInteractionRange(targetX/Y, Simple, TB) in 3D.</summary>
    public bool IsInTileInteractionRange(Vector3I cell, int tileBoost = 0)
    {
        GetTileInteractionRegion(tileBoost, out Vector3I min, out Vector3I max);
        return cell.X >= min.X && cell.X <= max.X &&
               cell.Y >= min.Y && cell.Y <= max.Y &&
               cell.Z >= min.Z && cell.Z <= max.Z;
    }

    /// <summary>
    /// Distance along the current camera ray to the edge of the vanilla tile interaction
    /// region, in blocks. Using the region exit keeps first-person aiming inside the same
    /// per-axis box as vanilla instead of a spherical/invented ray length.
    /// </summary>
    public float TileInteractionRayDistanceBlocks(int tileBoost)
    {
        GetTileInteractionRegion(tileBoost, out Vector3I min, out Vector3I max);
        if (_camera3D == null) return Mathf.Max(1f, TileRangeX + tileBoost);
        Vector3 originLocal = _main?.Terrain != null
            ? _main.Terrain.ToLocal(_camera3D.GlobalPosition)
            : _camera3D.GlobalPosition / Constants.BlockSize;
        Vector3 forwardWorld = -_camera3D.GlobalBasis.Z;
        if (forwardWorld.LengthSquared() < 1e-8f) return 1f;
        forwardWorld = forwardWorld.Normalized();
        Vector3 dirLocal = _main?.Terrain != null
            ? (_main.Terrain.ToLocal(_camera3D.GlobalPosition + forwardWorld) - originLocal).Normalized()
            : forwardWorld;
        float tMin = 0f;
        float tMax = float.PositiveInfinity;
        bool intersects =
            ClipRayAabbAxis(originLocal.X, dirLocal.X, min.X, max.X + 1, ref tMin, ref tMax) &&
            ClipRayAabbAxis(originLocal.Y, dirLocal.Y, min.Y, max.Y + 1, ref tMin, ref tMax) &&
            ClipRayAabbAxis(originLocal.Z, dirLocal.Z, min.Z, max.Z + 1, ref tMin, ref tMax);
        if (!intersects || tMax < 0f) return 0.5f;
        return MathF.Max(0.5f, tMax + 0.01f);
    }

    private static bool ClipRayAabbAxis(float origin, float dir, float lo, float hi,
        ref float tMin, ref float tMax)
    {
        if (MathF.Abs(dir) < 1e-6f)
            return origin >= lo && origin <= hi;
        float t1 = (lo - origin) / dir;
        float t2 = (hi - origin) / dir;
        if (t1 > t2) (t1, t2) = (t2, t1);
        tMin = MathF.Max(tMin, t1);
        tMax = MathF.Min(tMax, t2);
        return tMin <= tMax;
    }

    /// <summary>
    /// Vanilla tileRangeX + Item.tileBoost horizontal reach for mining tools
    /// (CopperPickaxe -1 -> 4, Laser Drill +11 -> 16, The Axe +1 -> 6).
    /// </summary>
    public float MiningRayReachBlocks(string? toolId) => TileRangeX + ItemTileBoost(toolId);

    /// <summary>Smart Cursor / vanilla IsInTileInteractionRange X radius (cap 20 before TB).</summary>
    public int SmartCursorReachX(string? toolId) => TileRangeX + ItemTileBoost(toolId);

    /// <summary>Smart Cursor / vanilla IsInTileInteractionRange Y radius (cap 20 before TB).</summary>
    public int SmartCursorReachY(string? toolId) => TileRangeY + ItemTileBoost(toolId);

    /// <summary>Vanilla pickaxe itemTime ticks: int(useTime * pickSpeed), axes/hammers unaffected.</summary>
    public int ToolUseTicks(string? toolId)
    {
        ToolStats stats = VanillaToolStats.Get(toolId);
        float speed = stats.Pick > 0 ? PickSpeedMultiplier : 1f;
        return Mathf.Max(1, (int)(stats.UseTime * speed));
    }

    /// <summary>Vanilla ApplyItemAnimation/SetItemAnimation ticks using tool useAnimation and pickSpeed.</summary>
    public int ToolAnimationTicks(string? toolId)
    {
        ToolStats stats = VanillaToolStats.Get(toolId);
        float speed = stats.Pick > 0 ? PickSpeedMultiplier : 1f;
        return Mathf.Max(1, (int)(stats.UseAnimation * speed));
    }

    /// <summary>Vanilla PickWall hit cooldown: itemTime = sItem.useTime / 2 (integer division).</summary>
    public int WallHammerUseTicks(string? toolId)
    {
        ToolStats stats = VanillaToolStats.Get(toolId);
        return Mathf.Max(1, stats.UseTime / 2);
    }

    /// <summary>Vanilla Player.canFloatInWater: Inner Tube (ItemID 4404) equipped in an accessory slot.</summary>
    public bool CanFloatInWater => Equipment.HasAccessory("FloatingTube");

    /// <summary>Vanilla Player.accFlipper (buff 109, Flipper/Frog Flipper/Diving Gear accessories):
    /// allows starting a liquid jump mid-water on a fresh jump press.</summary>
    public bool HasFlipperSwim =>
        Buffs.HasBuff("Flipper") ||
        Equipment.HasAccessory("Flipper") ||
        Equipment.HasAccessory("FrogFlipper") ||
        Equipment.HasAccessory("FrogGear") ||
        Equipment.HasAccessory("DivingGear") ||
        Equipment.HasAccessory("JellyfishDivingGear") ||
        Equipment.HasAccessory("ArcticDivingGear");
    public float TilePlacementSpeedMultiplier =>
        1f + (Buffs.HasBuff("Builder") ? 0.25f : 0f) + PermanentTileSpeedBonus;
    public float PlacementCooldownSeconds => 0.12f / TilePlacementSpeedMultiplier;
    public bool HasWeaponImbueBuff =>
        Buffs.HasBuff("WeaponImbueVenom") || Buffs.HasBuff("WeaponImbueCursedFlames") ||
        Buffs.HasBuff("WeaponImbueFire") || Buffs.HasBuff("WeaponImbueGold") ||
        Buffs.HasBuff("WeaponImbueIchor") || Buffs.HasBuff("WeaponImbueNanites") ||
        Buffs.HasBuff("WeaponImbueConfetti") || Buffs.HasBuff("WeaponImbuePoison");
    public string ActiveWeaponImbueId => Buffs.HasBuff("WeaponImbueVenom") ? "WeaponImbueVenom" :
        Buffs.HasBuff("WeaponImbueCursedFlames") ? "WeaponImbueCursedFlames" :
        Buffs.HasBuff("WeaponImbueFire") ? "WeaponImbueFire" :
        Buffs.HasBuff("WeaponImbueGold") ? "WeaponImbueGold" :
        Buffs.HasBuff("WeaponImbueIchor") ? "WeaponImbueIchor" :
        Buffs.HasBuff("WeaponImbueNanites") ? "WeaponImbueNanites" :
        Buffs.HasBuff("WeaponImbueConfetti") ? "WeaponImbueConfetti" :
        Buffs.HasBuff("WeaponImbuePoison") ? "WeaponImbuePoison" : string.Empty;
    public float FeatherfallVelocityCap(bool tryingToHoverUp) =>
        tryingToHoverUp ? -FeatherfallGlideFallSpeedCap : -FeatherfallBaseFallSpeedCap;

    private const float FirstPersonEyeHeight = 0.40f;

    private float GetFeetOffsetY() =>
        BodyShape?.Shape is CapsuleShape3D capsule ? capsule.Height * 0.5f : 0.725f;

    /// <summary>Capsule half-height (world units) from node origin down to the player's feet.</summary>
    public float FeetOffsetY => GetFeetOffsetY();

    private float GetBodyRadius() =>
        BodyShape?.Shape is CapsuleShape3D capsule ? capsule.Radius : 0.45f;

    private void SetGravityFlipped(bool flipped)
    {
        if (_gravityFlipped == flipped) return;
        _gravityFlipped = flipped;
        UpDirection = flipped ? Vector3.Down : Vector3.Up;
        EnsureThirdPersonModelUpright();
    }

    private void ToggleGravityFlip()
    {
        // Vanilla Player.Update: gravControl && controlUp && releaseUp flips gravDir, resets
        // fallStart/jump, and plays SoundID.Item8.
        SetGravityFlipped(!_gravityFlipped);
        _fallStartY = GlobalPosition.Y;
        RefreshDoubleJumpOptions();
        SoundManager.PlayLegacyNamedCue("Item_8");
    }

    private void ResetGravityFlipIfNeeded()
    {
        if (_gravityFlipped)
            SetGravityFlipped(false);
    }

    /// <summary>Test/showcase helper: perform the Gravitation buff / Gravity Globe reverse-gravity toggle.</summary>
    public bool ToggleGravityFlipForTest()
    {
        if (!Buffs.HasBuff("Gravitation") && !Equipment.HasAccessory("GravityGlobe")) return false;
        ToggleGravityFlip();
        return true;
    }

    public void TakeDamage(int amount, Vector3 knockbackDir, float knockbackForce, DamageType type)
    {
        if (Godmode || _invincibilityTimer > 0 || IsDead) return;
        if (type == DamageType.Lava && IsLavaImmune) return;
        if (TryBrainOfConfusionDodge()) return;
        if (ShouldRollIncomingDamageVariance(type))
            amount = RollIncomingDamageVariance(amount);
        if (type == DamageType.Cold && HasBuff("Warmth"))
            amount = Math.Max(1, (int)(amount * 0.7f));
        ResetPsychoStealthOnHitOrHurt();
        BeginDamageCause(type);
        ApplyDamageAmount(amount, knockbackDir, knockbackForce, applyKnockback: true, setInvincibility: true);
        ClearPendingDeathCause();
    }

    private int ApplyDamageAmount(int amount, Vector3 knockbackDir, float knockbackForce,
        bool applyKnockback, bool setInvincibility)
    {
        if (Godmode || IsDead || amount <= 0) return 0;
        if (TryBlackBeltDodge()) return 0;
        int defense = EffectiveDefense;
        float reduction = Mathf.Clamp(Buffs.GetCombinedEffects().DamageReduction, 0f, 0.99f);
        // Vanilla Main.CalculateDamagePlayersTake + Player.Hurt:
        // Classic 0.5 / Expert 0.75 / Master 1.0 defense, then endurance, then floor 1.
        int netDamage = DamageCalculator.CalculatePlayerHit(
            amount, defense, _main?.WorldDifficulty ?? "Classic", reduction);
        netDamage = ShareDamageWithPaladinShield(netDamage);
        RestoreManaFromMagicCuffs(amount);
        Health -= netDamage;
        DamageTakenSerial++;
        if (Buffs.HasBuff("Invisibility")) Buffs.RemoveBuff("Invisibility");
        ResetPsychoStealthOnHitOrHurt();
        ResetShroomiteStealth();
        if (setInvincibility)
            _invincibilityTimer = EffectiveInvincibilityTimeForDamage(netDamage);
        TriggerDamageRetaliationAccessories(netDamage);
        if (applyKnockback && !NoKnockbackActive)
            Velocity += knockbackDir * knockbackForce;
        PlayPlayerHurtVoiceSound();
        FloatingDamageText.Spawn(_main, GlobalPosition, netDamage, isPlayerHit: true);
        if (HasSquireT2Set && BuffRegistry.Exists("BallistaPanic"))
            ApplyBuff("BallistaPanic", 5f);

        if (Health <= 0)
            OnPlayerDeath();
        return netDamage;
    }

    /// <summary>
    /// Vanilla CheckDrowning suffocation tick: once Breath reaches 0, lose 2 HP directly
    /// (bypasses defense and damage invincibility; acid/water/mud drowning).
    /// </summary>
    public void ApplyDrowningDamage(int amount = 2) =>
        ApplyDirectHealthDamage(amount, VanillaDeathOtherDrowned);

    /// <summary>Vanilla UpdateLifeRegen suffocation HurtLifeRegen(5): true direct damage.</summary>
    public void ApplySuffocationDamage(int amount = 5) =>
        ApplyDirectHealthDamage(amount, VanillaDeathOtherSuffocated);

    private bool ApplyDirectHealthDamage(int amount, int deathCause = VanillaDeathOtherSlain)
    {
        if (Godmode || IsDead || amount <= 0) return false;
        SetPendingDeathCause(deathCause);
        Health = Math.Max(0, Health - amount);
        FloatingDamageText.Spawn(_main, GlobalPosition, amount, isPlayerHit: true);
        if (Health <= 0)
            OnPlayerDeath();
        ClearPendingDeathCause();
        return true;
    }

    /// <summary>
    /// Vanilla shield raise (Brand of the Inferno 3823 + a shield-granting accessory): +20 defense
    /// and movement slowed while guarding; raising grants a 20-tick parry window.
    /// </summary>
    public void TryTogglingShield(bool shouldGuard)
    {
        bool canGuard = shouldGuard && Equipment.HasRaisableShield &&
            Inventory.SelectedItem?.ItemId == "DD2SquireDemonSword";
        if (!canGuard) shouldGuard = false;
        if (shouldGuard == ShieldRaised) return;
        ShieldRaised = shouldGuard;
        if (ShieldRaised)
        {
            _shieldParryTicks = 20;
        }
        else
        {
            _shieldParryTicks = 0;
            _useCooldown = Math.Max(_useCooldown, 20f / 60f);
        }
    }

    /// <summary>Vanilla Player.DropTombstone test hooks: -1 uses randomized rolls.</summary>
    public int DeathTombstoneRoll6ForTest { get; set; } = -1;
    public int DeathTombstoneRichRollForTest { get; set; } = -1;
    /// <summary>Vanilla WorldGen.ShakeTree Jungle wand test hooks: -1 uses Next(200).</summary>
    public int TreeShakeFirstRollForTest { get; set; } = -1;
    public int TreeShakeSecondRollForTest { get; set; } = -1;
    /// <summary>Vanilla KillTile_GetTreeDrops test hooks: -1 uses randomized rolls.</summary>
    public int TreeBonusWoodRoll35ForTest { get; set; } = -1;
    public int TreeBonusWoodRoll3ForTest { get; set; } = -1;
    public int TreeAcornRollForTest { get; set; } = -1;
    public int TreeMushroomRollForTest { get; set; } = -1;
    public int TreePalmTenthExtraRollForTest { get; set; } = -1;
    /// <summary>Vanilla SetGemTreeDrops test hooks: -1 uses randomized rolls.</summary>
    public int TreeGemRoll10ForTest { get; set; } = -1;
    public int TreeGemStackRollForTest { get; set; } = -1;
    public int TreeGemSeedRollForTest { get; set; } = -1;

    private void OnPlayerDeath()
    {
        if (IsDead) return;
        IsDead = true;
        Health = 0;
        Enable = false;
        Velocity = Vector3.Zero;
        DeathEpoch++;
        LastDeathWasPvp = false;
        LastDeathWasBossFight = !LastDeathWasPvp && AnyBossHindersRespawnTime();
        RespawnTimerSeconds = ComputeRespawnSeconds(LastDeathWasPvp);
        RespawnTimerTotalSeconds = RespawnTimerSeconds;
        DeadElapsedSeconds = 0f;

        PlayPlayerDeathVoiceSound();
        GD.Print($"[Player] {PlayerName} died — respawning in {RespawnTimerSeconds:0.##}s");
        IncrementDeathCounter(LastDeathWasPvp);
        SitUp();
        ResetPsychoStealthOnHitOrHurt();
        ResetShroomiteStealth();
        if (Buffs.HasBuff("Invisibility")) Buffs.RemoveBuff("Invisibility");
        if (PlayerModel != null) PlayerModel.Visible = false;
        if (_heldItemMesh != null) _heldItemMesh.Visible = false;
        if (_handTorchLight != null) _handTorchLight.Visible = false;
        // Vanilla KillMe captures coinsOwned before DropItems/DropCoins; the gravestone
        // rich-grave roll uses that pre-death total, not the post-drop purse.
        long coinsOwned = TotalCopperCoins;
        LastDeathCoinsOwned = coinsOwned;
        bool gemsOnly = PlayerDeathDropRules.UsesGemsOnlyDrop(Profile?.Difficulty);
        DropDeathItems(gemsOnly);
        LastDeathLostCoins = gemsOnly ? DropDeathCoins() : 0;
        if (!Inventory.Held.IsEmpty)
            Inventory.StowHeld();
        DropDeathTombstone(coinsOwned);
        SpecialEquip?.ReleaseHook();
        if (SpecialEquip?.IsMounted == true)
            SpecialEquip.ToggleMount();
        _main?.TorchGod?.EndOngoingTorchGodEvent();
        AggroSystem.NotifyPlayerDied(_main, this);
        if (RespawnTimerSeconds <= 0f)
            CompleteRespawn();
    }

    /// <summary>
    /// Vanilla Player.DropTombstone: every death drops a gravestone projectile that lands
    /// and places tile 85. The 3D world places the matching gravestone furniture at the
    /// nearest valid floor cell below the death position; if none is valid the gravestone
    /// item is dropped at the death position so the vanilla item source is never lost.
    /// coinsOwned &lt;= 100000 picks Tombstone/GraveMarker/CrossGraveMarker/Headstone/Gravestone/Obelisk;
    /// richer purses pick RichGravestone1..5 (WorldGen tile 85 break drops those item IDs).
    /// </summary>
    private void DropDeathTombstone(long coinsOwned)
    {
        if (_main?.Terrain == null) return;
        int roll6 = DeathTombstoneRoll6ForTest >= 0 ? DeathTombstoneRoll6ForTest : GD.RandRange(0, 5);
        int richRoll5 = 0;
        if (coinsOwned > TombstoneDropRules.RichGravestoneCoinThreshold)
            richRoll5 = DeathTombstoneRichRollForTest >= 0 ? DeathTombstoneRichRollForTest : GD.RandRange(0, 4);
        string itemId = TombstoneDropRules.PickGravestone(coinsOwned, roll6, richRoll5);
        var cells = PlacedHouseItem.FloorSize(itemId);
        if (cells != Vector2I.Zero)
        {
            Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
            var baseCell = new Vector3I(
                Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            for (int dy = 0; dy <= 64; dy++)
            {
                var origin = baseCell + Vector3I.Down * dy;
                if (!PlacedHouseItem.FloorFits(_main, origin, cells)) continue;
                Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)origin + new Vector3(0.5f, 0.0f, 0.5f));
                if (cells.X % 2 == 0) worldPos.X += Constants.BlockSize / 2f;
                var tombstone = new PlacedHouseItem
                {
                    FurnitureId = itemId,
                    Position = worldPos,
                    VoxelPos = origin,
                };
                _main.AddChild(tombstone);
                return;
            }
        }
        _main.SpawnManager?.SpawnDroppedItem(itemId, 1, GlobalPosition);
    }

    /// <summary>Character style with active hair dye applied (TeamHairDye uses Main.teamColor).</summary>
    public CharacterStyle EffectiveCharacterStyle() =>
        PlayerAppearance.ApplyHairDye(Profile?.ToCharacterStyle() ?? new CharacterStyle(), HairDyeId, Team);

    public string GetHairDyeIdForTest() => HairDyeId;
    public Color GetEffectiveHairColorForTest() => EffectiveCharacterStyle().HairColor ?? PlayerAppearance.DefaultHair;
    public string TeamColorHexForTest(int team) => PlayerAppearance.TeamColor(team).ToHtml(false);
    public string GetHairColorHexForTest() => Profile?.HairColorHex ?? string.Empty;

    public Color? DyeTint =>
        !string.IsNullOrEmpty(AppliedDyeId) && PlayerAppearance.TryGetDyeColor(AppliedDyeId, out var color)
            ? color : null;

    // ── Inventory & Equipment ─────────────────────────────────────────

    /// <summary>Player inventory (50 main + coins + ammo).</summary>
    public Inventory Inventory { get; private set; } = new();

    /// <summary>Player equipment (armor, accessories, vanity, etc.).</summary>
    internal Equipment[] Loadouts { get; } = [new(), new(), new()];
    public int ActiveLoadout { get; internal set; }
    public Equipment Equipment => Loadouts[ActiveLoadout];

    public void ChangeLoadout(int index)
    {
        if (index < 0 || index >= Loadouts.Length || index == ActiveLoadout) return;
        var old = Equipment;
        ActiveLoadout = index;
        // Pets, mounts and utility equipment are shared between armor sets.
        Equipment.Pet = old.Pet;
        Equipment.LightPet = old.LightPet;
        Equipment.Mount = old.Mount;
        Equipment.Minecart = old.Minecart;
        Equipment.Hook = old.Hook;
        Health = Math.Min(Health, EffectiveMaxHealth);
        Mana = Math.Min(Mana, EffectiveMaxMana);
        RefreshAppearance();
        UpdateLunarArmorState(0f);
    }

    public override void _Ready()
    {
        base._Ready();
        Buffs.OwnerPlayer = this;
        _camera3D.Current = true;
        _camera3D.Position = Vector3.Up * FirstPersonEyeHeight;
        _camera3D.RotationDegrees = new Vector3(-12, 0, 0);
        InitializeScopePanCamera();
        SpecialEquip = new SpecialEquipmentController { Name = "SpecialEquipmentController", Player = this };
        AddChild(SpecialEquip);
        RainbowBoulderPet = new RainbowBoulderPetCompanion { Name = "RainbowBoulderPet", OwnerPlayer = this };
        AddChild(RainbowBoulderPet);
        SetupHeldItemViewModel();
        SyncAccessorySlotUsability();
        RefreshAppearance();
    }

    public void PrepareSpawn()
    {
        if (!_recallTeleportInProgress) CancelPendingRecallItemUse();
        CancelPendingPotionUse();
        StopPettingAnimal();
        SetGravityFlipped(false);
        ResetRopeClimbState();
        ClearPotionOfReturnPortals();
        ResetLavaProtectionState();
        OnLiquidSurface = false;
        SurfaceLiquidType = FluidType.None;
        Enable = false;
        Velocity = Vector3.Zero;
        int surface = WorldFeatures.GetSpawnGroundHeight(0, 0);
        GlobalPosition = _main.Terrain.ToGlobal(new Vector3(0.5f, surface + 1, 0.5f)) + Vector3.Up * 1.5f;
    }

    public void StartRunning()
    {
        // Voxel data arrives before its physics mesh. Keep the viewer near the
        // surface while the first collision shape is being built.
        if (!Enable && TestMove(GlobalTransform, Vector3.Down * 4))
            Enable = true;
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        float dt = (float)delta;
        if (Enable) SessionSeconds += delta;
        Buffs.Process(delta, this);
        UpdatePettingAnimal();
        UpdateStonedTransition();
        UpdateBannerBuff(dt);
        if (_downTapWindow > 0f) _downTapWindow = Math.Max(0f, _downTapWindow - dt);
        UpdateLunarArmorState(dt);
        UpdateScopePan(dt);
        if (_useCooldown > 0f) _useCooldown = Math.Max(0f, _useCooldown - dt);
        TickClockworkAssaultRifle(dt);
        TickBiomeChestWeapons(dt);
        if (IsDead)
        {
            CancelPendingPotionUse();
            CancelPendingRecallItemUse();
        }
        else
        {
            AdvancePendingPotionUse(dt);
            AdvancePendingRecallItemUse(dt);
        }
        if (_shieldParryTicks > 0) _shieldParryTicks--;
        if (ShieldRaised && (Inventory.SelectedItem?.ItemId != "DD2SquireDemonSword" ||
            !Equipment.HasRaisableShield || (_mainGameUi != null && _mainGameUi.BlocksWorldInput)))
            TryTogglingShield(false);
        if (_invincibilityTimer > 0)
            _invincibilityTimer -= dt;
        TickRetaliationAccessoryCooldowns(dt);
        TickAccessoryFollowupEffects(dt);
        SyncSanguineStaffBuff();
        SyncDeadCellsMinionBuffs();
        SyncForbiddenMinionBuff();

        // Band of Regeneration (+1 HP/s) & vanilla passive Mana regen
        if (Enable && !IsDead)
        {
            TickNaturalHealthAndManaRegen(dt);
            UpdateVolatileGelatin(dt);
            UpdateBoneHelm(dt);
            TickBoneGloveTimer(dt);
            UpdateMusicBoxRecording(dt);
        }

        if (_main?.WorldEvents?.ActiveInvasion != "OldOnesArmy")
            PurgeEtherianMana();
        if (IsDead)
        {
            if (_heldItemMesh != null) _heldItemMesh.Visible = false;
            if (_handTorchLight != null) _handTorchLight.Visible = false;
        }
        else
        {
            UpdateHeldItemVisual(dt);
        }
        UpdateBuffVisuals(dt);
        UpdateInferno(dt);
        UpdateSoulDrainRegen(dt);
        UpdateThirdPersonWalkAnim(dt);
        UpdateAutoSelect();
        UpdateSmartCursor();
        ProcessHeldUse();
    }

    /// <summary>
    /// Vanilla Player.ItemCheck use-while-held loop: Smart Cursor repeats its resolved step,
    /// <c>Item.autoReuse</c> items repeat while left-click is held, and with Autofire On any
    /// item with positive damage repeats (Main.SettingsEnabled_AutoReuseAllItems).
    /// </summary>
    private bool ProcessHeldUse(bool heldOverride = false)
    {
        if (!Enable || IsDead || _useCooldown > 0f || HasBuff("Stoned")) return false;
        if (_mainGameUi != null && _mainGameUi.BlocksWorldInput) return false;
        bool held = heldOverride ||
            (DisplayServer.GetName() != "headless" && Input.IsMouseButtonPressed(MouseButton.Left));
        if (!held) return false;
        // Do not leak a held button over HUD widgets (hearts/stars, buff bar, minimap) into world use.
        if (!heldOverride && _mainGameUi != null && Input.MouseMode != Input.MouseModeEnum.Captured)
        {
            Vector2 pointer = GetViewport().GetMousePosition();
            if (_mainGameUi.PointInUi(pointer)) return false;
        }
        if (!SmartCursorWanted && !AutoReuseRules.AllowsHeldUse(Inventory.SelectedItem,
                GameSettings.AutoReuseAllItems, HasAutoReuseGlove, SelectedItemGloveAutoswingEligible))
            return false;
        PerformAttack(freshClick: false);
        if (_useCooldown <= 0f)
            _useCooldown = AutoReuseRules.HeldUseFallbackCooldownSeconds;
        return true;
    }

    /// <summary>Deterministic held-use tick for regression tests (bypasses OS mouse state).</summary>
    public bool ProcessHeldUseForTest() => ProcessHeldUse(heldOverride: true);

    /// <summary>Vanilla PurgeDD2EnergyCrystals: leftover Etherian Mana vanishes when no invasion is active.</summary>
    public void PurgeEtherianMana()
    {
        bool changed = false;
        for (int i = 0; i < Inventory.MainSlots; i++)
        {
            if (Inventory.Main[i].ItemId != "DD2EnergyCrystal") continue;
            Inventory.Main[i].Clear();
            changed = true;
        }
        if (!Inventory.Held.IsEmpty && Inventory.Held.ItemId == "DD2EnergyCrystal")
        {
            Inventory.Held = ItemStack.Empty;
            changed = true;
        }
        if (!Inventory.Trash.IsEmpty && Inventory.Trash.ItemId == "DD2EnergyCrystal")
        {
            Inventory.Trash = ItemStack.Empty;
            changed = true;
        }
        if (changed && _mainGameUi != null) _mainGameUi.RefreshAllHud();
    }

    private float _boneHelmCooldownTicks;
    public int BoneHelmShadowHandsSpawned { get; private set; }

    private void UpdateBoneHelm(float dt)
    {
        if (!Equipment.HasAccessory("BoneHelm"))
        {
            _boneHelmCooldownTicks = 0f;
            return;
        }
        _boneHelmCooldownTicks = Mathf.Max(0f, _boneHelmCooldownTicks - dt * 60f);
        if (_boneHelmCooldownTicks > 0f) return;
        // Vanilla SpawnHallucination sets cooldown Main.rand.Next(20, 101) ticks before
        // checking targets, so empty attempts still consume the roll.
        _boneHelmCooldownTicks = GD.RandRange(20, 100);
        if (_main == null) return;
        Entity? target = null;
        float bestDistance = 500f * 0.03125f;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, this))
        {
            float distance = entity.GlobalPosition.DistanceTo(GlobalPosition);
            if (distance <= bestDistance && distance > 0.1f)
            {
                bestDistance = distance;
                target = entity;
            }
        }
        if (target == null) return;
        Vector3 targetCenter = target.GlobalPosition + Vector3.Up * 0.7f;
        float side = GD.RandRange(0, 1) == 0 ? 1f : -1f;
        float angle = (float)GD.RandRange(-0.35, 0.35);
        Vector3 offsetDir = Vector3.Right.Rotated(Vector3.Up, angle) * side;
        var hand = new BoneHelmShadowHand
        {
            Name = "BoneHelmShadowHand",
            OwnerPlayer = this,
            SpawnPosition = targetCenter + offsetDir * 3.2f,
            TargetPoint = targetCenter,
            Damage = 18,
            PierceRemaining = 3,
            ArmorPenetration = 20,
        };
        _main.AddChild(hand);
        hand.GlobalPosition = hand.SpawnPosition;
        BoneHelmShadowHandsSpawned++;
    }

    private float _musicBoxRecordAccumulator;
    public int MusicBoxesRecorded { get; private set; }
    public int CurrentMusicCueForTest => SoundManager.CurrentMusicCue(_main);

    /// <summary>
    /// Vanilla Player.UpdateEquips music box recording: 60 Hz ticks, 1/540 chance while a blank
    /// MusicBox is selected and the audible music cue is recordable.
    /// </summary>
    private void UpdateMusicBoxRecording(float dt)
    {
        const float TickSeconds = 1f / 60f;
        _musicBoxRecordAccumulator = Mathf.Min(_musicBoxRecordAccumulator + Mathf.Max(0f, dt), 0.25f);
        while (_musicBoxRecordAccumulator >= TickSeconds)
        {
            _musicBoxRecordAccumulator -= TickSeconds;
            if (Inventory.SelectedItem?.ItemId != MusicBoxRecording.BlankBoxItemId) continue;
            int cue = SoundManager.CurrentMusicCue(_main);
            if (!MusicBoxRecording.CanBeRecorded(cue)) continue;
            TryRecordMusicBoxAt(cue, force: false);
        }
    }

    /// <summary>Deterministic recording helper for regression tests (cueOverride &lt; 0 = current cue).</summary>
    public bool TryRecordMusicBoxForTest(int cueOverride = -1, bool forceRoll = true)
    {
        int cue = cueOverride >= 0 ? cueOverride : SoundManager.CurrentMusicCue(_main);
        return TryRecordMusicBoxAt(cue, forceRoll);
    }

    /// <summary>Deterministic 1/540 roll helper: roll 0 records, any other value misses.</summary>
    public bool TryRecordMusicBoxRollForTest(int cue, int roll) =>
        TryRecordMusicBoxAt(cue, force: false, roll: _ => roll);

    private bool TryRecordMusicBoxAt(int cue, bool force = false, Func<int, int>? roll = null)
    {
        if (!MusicBoxRecording.TryRecord(this, cue, force, roll)) return false;
        MusicBoxesRecorded++;
        _mainGameUi?.RefreshAllHud();
        return true;
    }

    private float _volatileGelatinTicks;

    private void UpdateVolatileGelatin(float dt)
    {
        // Vanilla Player.VolatileGelatin: volatileGelatinCounter persists while unequipped;
        // it only increments on ticks where the accessory is equipped.
        if (!Equipment.HasAccessory("VolatileGelatin"))
            return;
        _volatileGelatinTicks += dt * 60f;
        if (_volatileGelatinTicks <= 40f) return;
        _volatileGelatinTicks = 0f;
        if (_main == null) return;

        Vector3 playerCenter = GlobalPosition + Vector3.Up * 0.7f;
        Entity? target = null;
        float bestDistancePx = VolatileGelatinRangePx;
        if (VolatileGelatinForcedTargetForTest != null &&
            GodotObject.IsInstanceValid(VolatileGelatinForcedTargetForTest) &&
            !VolatileGelatinForcedTargetForTest.IsDead)
        {
            target = VolatileGelatinForcedTargetForTest;
        }
        else
        {
            using var tool = _main.Terrain?.GetVoxelTool();
            foreach (var entity in PlayerSentry.EnumerateHostiles(this, this))
            {
                if (entity == null || !GodotObject.IsInstanceValid(entity) || entity.IsDead)
                    continue;
                Vector3 targetCenter = entity.GlobalPosition + Vector3.Up * 0.7f;
                float distancePx = targetCenter.DistanceTo(playerCenter) / VolatileGelatinWorldUnitsPerPixel;
                if (distancePx >= bestDistancePx) continue;
                if (VolatileGelatinLosRequiredForTest && tool != null)
                {
                    Vector3 delta = targetCenter - playerCenter;
                    float dist = delta.Length();
                    if (dist > 0.001f)
                    {
                        var hit = tool.Raycast(playerCenter, delta / dist, dist);
                        bool blocked = hit != null;
                        hit?.Dispose();
                        if (blocked) continue;
                    }
                }
                bestDistancePx = distancePx;
                target = entity;
            }
        }
        if (target == null) return;
        SpawnVolatileGelatinBall(playerCenter, target.GlobalPosition + Vector3.Up * 0.7f);
    }

    public bool UsesVoxelModel => PlayerVoxelAppearance.HasVoxelModel(PlayerModel);
    public Color GetVoxelMaterialColorForTest(string materialName) =>
        PlayerVoxelAppearance.TryGetMaterialColor(PlayerModel, materialName, out var color) ? color : Colors.Transparent;
    public void ApplyVoxelPoseForTest(float walkPhase, bool moving, bool sitting) =>
        PlayerVoxelAppearance.ApplyPose(PlayerModel, walkPhase, moving, sitting);
    public void SetCharacterStyleColorsForTest(
        string hairHex, string eyeHex, string skinHex, string shirtHex,
        string undershirtHex, string pantsHex, string shoesHex)
    {
        if (Profile == null) return;
        Profile.HairColorHex = hairHex;
        Profile.EyeColorHex = eyeHex;
        Profile.SkinColorHex = skinHex;
        Profile.ShirtColorHex = shirtHex;
        Profile.UndershirtColorHex = undershirtHex;
        Profile.PantsColorHex = pantsHex;
        Profile.ShoesColorHex = shoesHex;
        RefreshAppearance();
    }
    public void SetHairStyleForTest(int hairStyleId)
    {
        if (Profile == null) return;
        Profile.HairStyle = Math.Clamp(
            hairStyleId, PlayerVoxelAppearance.MinHairStyleId, PlayerVoxelAppearance.MaxHairStyleId);
        RefreshAppearance();
    }
    public int LoadedHairStyleIdForTest => PlayerVoxelAppearance.GetLoadedHairStyleId(PlayerModel);
    public bool HasCustomHairForTest => PlayerVoxelAppearance.HasCustomHair(PlayerModel);
    public bool IsDefaultHairVisibleForTest => PlayerVoxelAppearance.IsDefaultHairVisible(PlayerModel);

    private void UpdateThirdPersonWalkAnim(float delta)
    {
        if (!ThirdPersonView) return;
        bool moving = (Velocity.X * Velocity.X + Velocity.Z * Velocity.Z) > 0.1f;
        if (PlayerVoxelAppearance.HasVoxelModel(PlayerModel))
        {
            if (moving && !IsSitting)
                _walkAnimClock += delta * 10f;
            else
                _walkAnimClock = 0f;
            PlayerVoxelAppearance.ApplyPose(PlayerModel, _walkAnimClock, moving, IsSitting);
            if (PlayerVoxelAppearance.IsAnimatedDyeActive(PlayerModel))
            {
                int animFrame = moving ? PlayerAppearance.GetWalkFrame(_walkAnimClock) : (int)((Time.GetTicksMsec() / 50UL) % 20UL);
                if (animFrame != _lastWalkFrame)
                {
                    _lastWalkFrame = animFrame;
                    PlayerAppearance.ApplyEquipment(PlayerModel, Equipment, animFrame, EffectiveCharacterStyle(), DyeTint, AppliedDyeId, sitting: IsSitting);
                }
            }
            return;
        }
        int frame = 0;
        if (moving)
        {
            _walkAnimClock += delta * 14f;
            frame = PlayerAppearance.GetWalkFrame(_walkAnimClock);
        }
        else
        {
            _walkAnimClock = 0f;
        }
        if (frame != _lastWalkFrame)
        {
            _lastWalkFrame = frame;
            PlayerAppearance.ApplyEquipment(PlayerModel, Equipment, frame, EffectiveCharacterStyle(), DyeTint, AppliedDyeId, sitting: IsSitting);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsDead)
        {
            TickRespawnTimer((float)delta);
            return;
        }
        if (PostDeathAggroGraceTimer > 0f)
        {
            if (IsUsingItemForAggro)
                ClearPostDeathAggroGrace();
            else
                PostDeathAggroGraceTimer = MathF.Max(0f, PostDeathAggroGraceTimer - (float)delta);
        }
        if (!Enable)
        {
            StartRunning();
            return;
        }
        Move(delta);
        UpdateWingVisuals();
        UpdatePsychoKnifeStealth((float)delta);
        if (_tileContactDamageTicks > 0) _tileContactDamageTicks--;
        using var physicsVoxelTool = _main?.Terrain?.GetVoxelTool();
        UpdateTileSuffocation(physicsVoxelTool);
        UpdateThornContact(physicsVoxelTool);
        UpdateHotTileContact(physicsVoxelTool);
        // GD.Print(Utils.GetChunk(Position));
    }

    public bool TryToggleGemLockAt(Vector3I air)
    {
        if (_main.Walls.MountedAt(air) is not { Kind: "GemLock" } socket ||
            socket.WallNormal == Vector3I.Zero ||
            GlobalPosition.DistanceTo(socket.GlobalPosition) > TalkRange) return false;
        var net = _main.Network;
        bool inserting = !socket.GemInserted;
        if (net is { SessionActive: true, IsClient: true })
        {
            if (inserting && !Inventory.ConsumeItem(socket.GemId, 1))
                return false;
            if (!net.RequestGemLockToggle(socket, inserting, socket.GemId))
            {
                if (inserting) Inventory.AddItem(socket.GemId, 1);
                return false;
            }
            return true;
        }
        if (inserting)
        {
            if (!Inventory.ConsumeItem(socket.GemId, 1))
                return false;
        }
        else if (_main.SpawnManager.SpawnDroppedItem(socket.GemId, 1, socket.DropPosition) == null)
        {
            return false;
        }
        socket.SetGemInserted(inserting);
        _main.Wiring.TriggerGemLock(socket.VoxelPos, socket.WallNormal);
        if (net is { SessionActive: true, IsHosting: true })
            net.NotifyHostGemLockChanged(socket);
        return true;
    }

    public bool TryToggleFixture(Vector2 point)
    {
        if (!Enable || _main?.Terrain == null || _mainGameUi.BlocksWorldInput ||
            _mainGameUi.PointInUi(point)) return false;
        var camera = GetViewport().GetCamera3D();
        if (camera == null) return false;
        Vector3 from = camera.ProjectRayOrigin(point);
        Vector3 direction = camera.ProjectRayNormal(point);
        float range = TalkRange + from.DistanceTo(GlobalPosition);
        using var tool = _main.Terrain.GetVoxelTool();
        using var hit = tool.Raycast(from, direction, range);
        float chestReach = Mathf.Min(range, hit?.Distance / Constants.BlockSize ?? range);
        var end = from + direction * chestReach;
        if (TryInteractDisplayFurnitureAt(from, direction, chestReach))
            return true;
        if (TryToggleMoneyTroughAt(from, direction, chestReach))
            return true;
        if (TryToggleVoidLensAt(from, direction, chestReach))
            return true;
        var targetChest = TargetStorage(from, end);
        if (TargetDoor(from, end) is { } door && GlobalPosition.DistanceTo(door.GlobalPosition) <= TalkRange &&
            (targetChest == null || from.DistanceSquaredTo(door.DoorBounds.GetCenter()) < from.DistanceSquaredTo(targetChest.Bounds.GetCenter())))
        {
            door.UseDoor(_main);
            return true;
        }
        if (targetChest is { } chest &&
            GlobalPosition.DistanceTo(chest.GlobalPosition) <= 4.5f)
        {
            // Player.TileInteractionsUse, tile 88: upper row stores items, lower row edits clothes.
            float t = Mathf.Abs(direction.Z) > 0.0001f
                ? (chest.GlobalPosition.Z - from.Z) / direction.Z : from.DistanceTo(chest.Bounds.GetCenter());
            if (chest.IsDresser && (from + direction * Mathf.Clamp(t, 0f, chestReach)).Y < chest.GlobalPosition.Y + Constants.BlockSize)
            {
                _mainGameUi.OpenDresser(chest);
                return true;
            }
            return _mainGameUi.OpenChest(chest);
        }
        if (hit != null)
            range = Mathf.Min(range, hit.Distance);
        float closest = float.PositiveInfinity;
        Action? activate = null;
        void Consider(MeshInstance3D visual, Action action)
        {
            if (GlobalPosition.DistanceTo(visual.GlobalPosition) > TalkRange) return;
            var bounds = visual.GetAabb();
            if (!bounds.IntersectsSegment(visual.ToLocal(from), visual.ToLocal(from + direction * range))) return;
            float distance = from.DistanceSquaredTo(visual.ToGlobal(bounds.GetCenter()));
            if (distance >= closest) return;
            closest = distance;
            activate = action;
        }
        foreach (var node in GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem bankFurniture || bankFurniture.IsQueuedForDeletion() ||
                bankFurniture.GetParent() != _main ||
                !PlacedChest.TryGetBankContainerForChestKey(bankFurniture.FurnitureId, out int bankIndex) ||
                bankFurniture.InteractionVisual is not { } bankMesh)
                continue;
            Consider(bankMesh, () => TogglePlayerBank(bankIndex, bankFurniture));
        }
        foreach (var node in GetTree().GetNodesInGroup("trapped_chests"))
            if (node is PlacedChest trapped && !trapped.IsQueuedForDeletion() &&
                trapped.GetParent() == _main && trapped.Visual is { } trappedMesh)
                Consider(trappedMesh, () => trapped.TriggerTrappedChest(_main));
        foreach (var node in GetTree().GetNodesInGroup("switchable_furniture"))
            if (node is PlacedHouseItem fixture && !fixture.IsQueuedForDeletion() &&
                fixture.GetParent() == _main && fixture.Fixture is { } mesh)
                Consider(mesh, () =>
                {
                    fixture.ToggleFixture();
                    if (fixture.MusicCue >= 0) SoundManager.PlayLegacyNamedCue("Mech_0");
                    else SoundManager.PlayLegacyNamedCue("Menu_Tick");
                });
        foreach (var device in _main.Wiring.Devices)
            if (device.DeviceType is "Switch" or "Lever" && device.Visual is MeshInstance3D lever)
                Consider(lever, () => _main.Wiring.TriggerAt(device.VoxelPos));
        if (activate == null && hit != null &&
            _main.Walls.MountedAt(hit.PreviousPosition) is { Kind: "GemLock" } socket &&
            socket.WallNormal == hit.PreviousPosition - hit.Position)
            return TryToggleGemLockAt(hit.PreviousPosition);
        activate?.Invoke();
        return activate != null;
    }

    public override void _Input(InputEvent @event)
    {
        base._Input(@event);
        if (@event is InputEventMouseMotion mouseMotion && Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            if (IsScopePanCapturingMouse())
            {
                AddScopePanPointerMotion(mouseMotion.Relative);
                return;
            }
            float yawDelta = Mathf.DegToRad(-mouseMotion.Relative.X * RotateSenX * GameSettings.Sensitivity);
            // While seated the body faces the chair; mouse yaw turns the camera in place
            // and is folded back into player yaw on SitUp.
            if (IsSitting && _camera3D != null)
                RotateCameraBaseYawRadians(yawDelta);
            else
                RotateY(yawDelta);
            RotateCameraBasePitchRadians(
                Mathf.DegToRad(-mouseMotion.Relative.Y * RotateSenY * GameSettings.Sensitivity));
        }
        else if (@event is InputEventMouseButton mouseButton)
        {
            bool rightButton = mouseButton.ButtonIndex == MouseButton.Right;
            if (rightButton)
            {
                if (mouseButton.Pressed)
                    _scopePanRightSuppressed = true;
                else
                {
                    _scopePanRightSuppressed = false;
                    _scopePanPointer = Vector2.Zero;
                }
            }
            if (_mainGameUi.BlocksWorldInput) return;
            if (HasBuff("Stoned") &&
                mouseButton.ButtonIndex is MouseButton.Left or MouseButton.Right)
            {
                if (mouseButton.ButtonIndex == MouseButton.Right &&
                    !mouseButton.Pressed && ShieldRaised)
                    TryTogglingShield(false);
                return;
            }
            // Brand of the Inferno guard: hold right-click with a shield accessory equipped.
            if (mouseButton.ButtonIndex == MouseButton.Right &&
                Inventory.SelectedItem?.ItemId == "DD2SquireDemonSword")
            {
                if (mouseButton.Pressed && _mainGameUi.PointInUi(mouseButton.Position)) return;
                TryTogglingShield(mouseButton.Pressed);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (!mouseButton.Pressed)
            {
                if (mouseButton.ButtonIndex == MouseButton.Right && ShieldRaised)
                    TryTogglingShield(false);
                return;
            }
            // HUD controls (e.g. right-clickable buff icons) consume their clicks before world actions.
            if (_mainGameUi.PointInUi(mouseButton.Position)) return;
            var point = Input.MouseMode == Input.MouseModeEnum.Captured
                ? GetViewport().GetVisibleRect().Size * 0.5f : mouseButton.Position;
            if (mouseButton.ButtonIndex is MouseButton.Left or MouseButton.Right && _mainGameUi.TryTalkAt(point))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && SmartInteractShowing && TryActivateSmartInteract())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && TryUseChairAt(point))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && TryPetAt(point))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && Inventory.SelectedItem?.ItemId == "PortalGun")
            {
                if (_useCooldown <= 0f)
                    UsePortalGunAlternate();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && UseAlternateItem())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && TryToggleFixture(point))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && TryUsePotionOfReturnPortal())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && TryUseWarTableNearby())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right &&
                TrySkipOldOnesArmyWaveByInteraction())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (mouseButton.ButtonIndex == MouseButton.Right && TryPlayDrumStickRightClick())
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            if (rightButton)
                _scopePanRightSuppressed = false;
            if (mouseButton.ButtonIndex == MouseButton.Left && !_mainGameUi.PointInUi(point) && _useCooldown <= 0f)
            {
                _main.MouseInGame();
                PerformAttack(freshClick: true);
            }
            // Scroll wheel → cycle hotbar
            else if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.WheelUp)
            {
                Inventory.SelectedIndex = (Inventory.SelectedIndex + 9) % Inventory.HotbarSize;
            }
            else if (mouseButton.Pressed && mouseButton.ButtonIndex == MouseButton.WheelDown)
            {
                Inventory.SelectedIndex = (Inventory.SelectedIndex + 1) % Inventory.HotbarSize;
            }
        }
        // Smart Cursor key (Left/Right Ctrl): handle both press and release for Toggle and Hold modes.
        else if (@event is InputEventKey ctrlKey && ctrlKey.Keycode == Key.Ctrl)
        {
            if (_mainGameUi != null && _mainGameUi.BlocksWorldInput) return;
            bool isUsingItem = DisplayServer.GetName() != "headless" && Input.IsMouseButtonPressed(MouseButton.Left);
            HandleSmartCursorKey(ctrlKey.Pressed, ctrlKey.Echo, isUsingItem);
        }
        // Auto-Select key (Left/Right Shift): vanilla Player.SmartSelectLookup.
        else if (@event is InputEventKey shiftKey && shiftKey.Keycode == Key.Shift)
        {
            if (!shiftKey.Pressed)
                HandleAutoSelectKey(false);
            else if (!shiftKey.Echo && (_mainGameUi == null || !_mainGameUi.BlocksWorldInput))
                HandleAutoSelectKey(true);
        }
        // Number keys 1-9,0 → select hotbar slot
        else if (@event is InputEventKey keyEvent && keyEvent.Pressed)
        {
            if (_mainGameUi.BlocksWorldInput) return;
            if (!keyEvent.Echo)
                HandleArmorSetBonusTap(keyEvent);
            switch (keyEvent.Keycode)
            {
                case Key.Key1: Inventory.SelectedIndex = 0; break;
                case Key.Key2: Inventory.SelectedIndex = 1; break;
                case Key.Key3: Inventory.SelectedIndex = 2; break;
                case Key.Key4: Inventory.SelectedIndex = 3; break;
                case Key.Key5: Inventory.SelectedIndex = 4; break;
                case Key.Key6: Inventory.SelectedIndex = 5; break;
                case Key.Key7: Inventory.SelectedIndex = 6; break;
                case Key.Key8: Inventory.SelectedIndex = 7; break;
                case Key.Key9: Inventory.SelectedIndex = 8; break;
                case Key.Key0: Inventory.SelectedIndex = 9; break;
                case Key.V: if (!keyEvent.Echo) ToggleCameraView(); break;
                case Key.H: if (!keyEvent.Echo) QuickHeal(); break;
                case Key.Q: if (!keyEvent.Echo) QuickMana(); break;
                case Key.B: if (!keyEvent.Echo) QuickBuff(); break;
                case Key.G: if (!keyEvent.Echo) FireGrapplingHook(); break;
                case Key.R: if (!keyEvent.Echo) ToggleMount(); break;
            }
        }
    }


    /// <summary>
    /// Vanilla Terraria world-edge barrier (Player.cs leftWorld/rightWorld/topWorld/bottomWorld):
    /// on bounded Small/Medium/Large worlds, smoothly stop the player at the world boundary so
    /// they cannot walk off into empty void past the outer Ocean, Sky ceiling, or Underworld floor.
    /// Infinite worlds leave movement completely unbounded.
    /// </summary>
    private void ClampToWorldBounds()
    {
        if (!WorldPlan.IsBounded || _main?.Terrain == null) return;
        const float margin = 2f;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        float minX = WorldPlan.MinWorldX + margin;
        float maxX = WorldPlan.MaxWorldX - margin;
        float minY = WorldPlan.MinWorldY + margin;
        float maxY = WorldPlan.SkyCeilingY - margin;
        float minZ = WorldPlan.MinWorldZ + margin;
        float maxZ = WorldPlan.MaxWorldZ - margin;

        // Vanilla Player.BordersMovement: Remix/forced gravity kills at the top edge
        // (DeathText.Space_1..5, ByOther 19); Skyblock kills at the bottom edge
        // (DeathText.Underground_1..5, ByOther 21).
        if (local.Y >= maxY && (WorldPlan.RemixWorld || GravityFlipped) &&
            KillByVanillaOtherCause(VanillaDeathOtherSpace))
            return;
        if (local.Y <= minY && WorldPlan.SkyblockWorld &&
            KillByVanillaOtherCause(VanillaDeathOtherUnderground))
            return;
        float cx = Mathf.Clamp(local.X, minX, maxX);
        float cy = Mathf.Clamp(local.Y, minY, maxY);
        float cz = Mathf.Clamp(local.Z, minZ, maxZ);
        if (Mathf.IsEqualApprox(cx, local.X) && Mathf.IsEqualApprox(cy, local.Y) && Mathf.IsEqualApprox(cz, local.Z))
            return;

        Vector3 vel = Velocity;
        if ((cx != local.X) && ((local.X < minX && vel.X < 0f) || (local.X > maxX && vel.X > 0f)))
            vel.X = 0f;
        if ((cy != local.Y) && ((local.Y < minY && vel.Y < 0f) || (local.Y > maxY && vel.Y > 0f)))
            vel.Y = 0f;
        if ((cz != local.Z) && ((local.Z < minZ && vel.Z < 0f) || (local.Z > maxZ && vel.Z > 0f)))
            vel.Z = 0f;
        Velocity = vel;
        GlobalPosition = _main.Terrain.ToGlobal(new Vector3(cx, cy, cz));
    }
}
