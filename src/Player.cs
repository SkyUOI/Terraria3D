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
    [Export]
    public float JumpVelocity = 8f;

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
    private const float FeatherfallBaseFallSpeedCap = 3.0f;
    private const float FeatherfallGlideFallSpeedCap = 1.8f;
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
    public bool WaterWalkingActive => Buffs.HasBuff("WaterWalking") && !_gravityFlipped;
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
    public float TilePlacementSpeedMultiplier => Buffs.HasBuff("Builder") ? 1.25f : 1f;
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
    public float FeatherfallVelocityCap(bool holdingJump) =>
        holdingJump ? -FeatherfallGlideFallSpeedCap : -FeatherfallBaseFallSpeedCap;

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
        _canDoubleJump = Equipment.HasAccessory("CloudInABottle");
        SoundManager.Play("Item_8", -5f, 0.1f);
    }

    private void ResetGravityFlipIfNeeded()
    {
        if (_gravityFlipped)
            SetGravityFlipped(false);
    }

    /// <summary>Test/showcase helper: perform the Gravitation buff reverse-gravity toggle.</summary>
    public bool ToggleGravityFlipForTest()
    {
        if (!Buffs.HasBuff("Gravitation")) return false;
        ToggleGravityFlip();
        return true;
    }

    public bool IsDead => Health <= 0;

    public void TakeDamage(int amount, Vector3 knockbackDir, float knockbackForce, DamageType type)
    {
        if (Godmode || _invincibilityTimer > 0 || IsDead) return;
        if (type == DamageType.Lava && IsLavaImmune) return;
        if (ShouldRollIncomingDamageVariance(type))
            amount = RollIncomingDamageVariance(amount);
        if (type == DamageType.Cold && HasBuff("Warmth"))
            amount = Math.Max(1, (int)(amount * 0.7f));
        BeginDamageCause(type);
        ApplyDamageAmount(amount, knockbackDir, knockbackForce, applyKnockback: true, setInvincibility: true);
        ClearPendingDeathCause();
    }

    private int ApplyDamageAmount(int amount, Vector3 knockbackDir, float knockbackForce,
        bool applyKnockback, bool setInvincibility)
    {
        if (Godmode || IsDead || amount <= 0) return 0;
        int defense = EffectiveDefense;
        float reduction = Mathf.Clamp(Buffs.GetCombinedEffects().DamageReduction, 0f, 0.99f);
        // Vanilla Main.CalculateDamagePlayersTake + Player.Hurt:
        // Classic 0.5 / Expert 0.75 / Master 1.0 defense, then endurance, then floor 1.
        int netDamage = DamageCalculator.CalculatePlayerHit(
            amount, defense, _main?.WorldDifficulty ?? "Classic", reduction);
        netDamage = ShareDamageWithPaladinShield(netDamage);
        Health -= netDamage;
        DamageTakenSerial++;
        if (Buffs.HasBuff("Invisibility")) Buffs.RemoveBuff("Invisibility");
        if (setInvincibility)
            _invincibilityTimer = InvincibilityTime;
        if (applyKnockback)
            Velocity += knockbackDir * knockbackForce;
        SoundManager.PlayPlayerHit(GlobalPosition);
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
        GD.Print($"[Player] {PlayerName} died — respawning at world spawn");
        IncrementDeathCounter(false);
        SitUp();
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
        Health = EffectiveMaxHealth;
        Mana = EffectiveMaxMana;
        _invincibilityTimer = InvincibilityTime * 2f;
        PrepareSpawn();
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

    /// <summary>Use the selected hotbar item — weapon swing, tool, or consumable.</summary>
    // ── Vanilla Item.UseSound playback helpers ────────────────────────

    /// <summary>
    /// Play the item's vanilla <c>Item.UseSound</c> (with its source volume,
    /// pitch variance and random Item_1/18/19 or trackable variant roll).
    /// Returns false when the item has no UseSound or playback is unavailable.
    /// </summary>
    private bool TryPlayItemUseSound(string? itemId, float volumeDb = -4f, float pitchOffset = 0f) =>
        !string.IsNullOrEmpty(itemId) &&
        SoundManager.PlayItemUse(itemId!, GlobalPosition, 1f, pitchOffset, volumeDb);

    private void PlayItemUseOrSound(
        string? itemId,
        string fallbackSound,
        float fallbackVolumeDb = -4f,
        float fallbackPitchJitter = 0.08f,
        float useVolumeDb = -4f)
    {
        if (TryPlayItemUseSound(itemId, useVolumeDb)) return;
        SoundManager.Play(fallbackSound, fallbackVolumeDb, fallbackPitchJitter);
    }

    /// <summary>Positional variant of <see cref="PlayItemUseOrSound"/> for teleports that emit at two points.</summary>
    private void PlayItemUseOrSoundAt(
        string? itemId,
        Vector3 position,
        string fallbackSound,
        float fallbackPitchJitter = 0.08f,
        float useVolumeDb = -4f)
    {
        if (!string.IsNullOrEmpty(itemId) &&
            SoundManager.PlayItemUse(itemId!, position, 1f, 0f, useVolumeDb)) return;
        SoundManager.PlayAt(fallbackSound, position, useVolumeDb, fallbackPitchJitter);
    }

    private bool PlayItemUseOrSwing(items.ItemStack selected, float useVolumeDb = -6f, float pitchOffset = 0f)
    {
        if (TryPlayItemUseSound(selected.ItemId, useVolumeDb, pitchOffset)) return true;
        SoundManager.PlaySwing();
        return false;
    }

    private bool PlayItemUseOrBow(items.ItemStack selected, float useVolumeDb = -5f, float pitchOffset = 0f)
    {
        if (TryPlayItemUseSound(selected.ItemId, useVolumeDb, pitchOffset)) return true;
        SoundManager.PlayBow();
        return false;
    }

    private bool PlayItemUseOrMagic(items.ItemStack selected, float useVolumeDb = -5f, float pitchOffset = 0f)
    {
        if (TryPlayItemUseSound(selected.ItemId, useVolumeDb, pitchOffset)) return true;
        SoundManager.PlayMagic();
        return false;
    }

    private void PerformAttack()
    {
        if (HasBuff("Stoned")) return;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty) return;
        var type = selected.Type;
        if (type == null) return;
        string? selectedId = selected.ItemId;

        // Smart Cursor item steps that use the resolved highlight instead of the camera ray
        // (Staff of Regrowth, grass seeds, Lawn Mower, Actuation Rod, paint tools).
        if (TryUseSmartCursorSpecialAction(selected)) return;

        // Vanilla WorldGen.PlaceTile staffOfRegrowthBonus: Staff of Regrowth / Acorn Axe
        // aimed directly at Dirt, Stone or GrayBrick converts it in place.
        if (selected.ItemId != null && SmartCursorHelper.IsStaffOfRegrowth(selected.ItemId))
        {
            int staffBoost = TileInteractionBoost(selected.ItemId, placement: true);
            using var staffHit = RaycastTerrain(TileInteractionRayDistanceBlocks(staffBoost));
            if (staffHit != null && IsInTileInteractionRange(staffHit.Position, staffBoost))
            {
                if (Blocks.IsHerbModel(_main.GetVoxelModel(staffHit.Position)))
                {
                    using var harvestTool = _main.Terrain.GetVoxelTool();
                    if (harvestTool != null && CutPlant(harvestTool, staffHit.Position))
                    {
                        _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
                        return;
                    }
                }
                if (TryApplyStaffOfRegrowth(staffHit.Position))
                {
                    SoundManager.Play("Dig_0", -5f);
                    _useCooldown = Mathf.Max(_useCooldown, 0.20f);
                    return;
                }
            }
        }

        // Alchemy herb seeds (Items 307..312, 2357) are Material items in this registry,
        // so route direct place attempts before category dispatch.
        if (selected.ItemId != null && SmartCursorHelper.IsHerbSeedItem(selected.ItemId))
        {
            if (TryPlaceBlock()) _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
            return;
        }
        // Rope-family items are Material/Block entries without createTile metadata in
        // items.json; route placement and Vanilla aiStyle 35 rope coil throws explicitly.
        if (selected.ItemId != null && RopeRules.IsRopeItem(selected.ItemId))
        {
            if (TryPlaceBlock()) _useCooldown = Mathf.Max(_useCooldown, 8f / 60f);
            return;
        }
        if (selected.ItemId != null && RopeRules.IsRopeCoilItem(selected.ItemId))
        {
            if (TryUseRopeCoil(selected.ItemId)) _useCooldown = Mathf.Max(_useCooldown, 20f / 60f);
            return;
        }

        // Vanilla PlaceThing_PaintScraper_LongMoss also works on directly aimed LongMoss,
        // independent of Smart Cursor targeting.
        if (selected.ItemId != null && SmartCursorHelper.IsPaintScraper(selected.ItemId) &&
            TryScrapePaintDirectAim(selected.ItemId))
        {
            _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
            return;
        }

        // Special tools / equipment activated directly from hotbar
        if (selected.ItemId != null && _main?.Wiring != null &&
            WiringSystem.IsWiringToolItem(selected.ItemId))
        {
            int wiringBoost = TileInteractionBoost(selected.ItemId, placement: true);
            using var wiringHit = RaycastTerrain(TileInteractionRayDistanceBlocks(wiringBoost));
            if (wiringHit != null)
            {
                Vector3I wiringTarget = selected.ItemId == "ActuationRod"
                    ? wiringHit.Position : wiringHit.PreviousPosition;
                bool wiringUsed = IsInTileInteractionRange(wiringTarget, wiringBoost) &&
                    TryPlaceWiringItemAt(wiringTarget, selected.ItemId);
                if (!wiringUsed && selected.ItemId == "WireCutter" && wiringTarget != wiringHit.Position &&
                    IsInTileInteractionRange(wiringHit.Position, wiringBoost))
                    wiringUsed = TryPlaceWiringItemAt(wiringHit.Position, selected.ItemId);
                if (wiringUsed)
                    _useCooldown = Mathf.Max(_useCooldown, 0.12f);
            }
            return;
        }
        if (selected.ItemId == "WoodFishingPole")
        {
            _main?.Fishing?.CastOrReel(this, _camera3D, _main.FluidSystem);
            return;
        }
        if (selected.ItemId is "BugNet" or "GoldenBugNet" or "FireproofBugNet")
        {
            _swingDuration = SwingDuration;
            _swingTimer = _swingDuration;
            PlayItemUseOrSwing(selected);
            bool caught = TryCatchAmbientCritter(selected.ItemId);
            _useCooldown = Mathf.Max(_useCooldown, caught ? 0.35f : 0.30f);
            return;
        }
        if (SpecialEquip?.IsHookItemId(selected.ItemId) == true)
        {
            FireGrapplingHook();
            return;
        }
        if (SpecialEquip?.IsMountItemId(selected.ItemId) == true)
        {
            ToggleMount();
            return;
        }
        if (selected.ItemId == "MechdusaSummon")
        {
            if (WorldPlan.Mechdusa && _main?.SpawnManager != null && !_main.SpawnManager.AnyMechdusaTargetAlive())
            {
                bool summoned = _main.Network?.IsClient == true
                    ? RequestMechdusaSpawn()
                    : _main.SpawnManager.SpawnMechdusaNearPlayer() != null;
                if (summoned)
                {
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    SoundManager.PlayBossRoar();
                    _useCooldown = Mathf.Max(_useCooldown, 0.5f);
                }
            }
            return;
        }
        if (selected.ItemId is "TeamHairDye" or "HairDyeRemover")
        {
            HairDyeId = selected.ItemId == "TeamHairDye" ? "TeamHairDye" : string.Empty;
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            RefreshAppearance();
            PlayItemUseOrSound(selectedId, "Menu_Tick", -4f, 0.04f);
            return;
        }
        if (selected.ItemId == "GoodieBag")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenGoodieBag();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "Present")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenPresent();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "HerbBag")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenHerbBag();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "CanOfWorms")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenCanOfWorms();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "Oyster")
        {
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            OpenOyster();
            SoundManager.PlayCoins();
            return;
        }
        if (selected.ItemId == "Bottle")
        {
            if (TryFillBottleWithHoney()) return;
        }
        // Recall/travel items are registered as materials/accessories in this project,
        // so handle them before category-specific weapon/block/consumable branches.
        if (selected.ItemId == "RodofDiscord")
        {
            TryUseRodOfDiscord();
            return;
        }
        if (selected.ItemId == "CellPhone")
        {
            UseCellPhoneTeleport();
            return;
        }
        if (selected.ItemId is "Shellphone" or "ShellphoneSpawn" or "ShellphoneOcean" or
            "ShellphoneHell" or "ShellphoneDummy")
        {
            UseShellphoneTeleport(selected.ItemId);
            return;
        }
        if (selected.ItemId == "MagicConch")
        {
            UseMagicConch();
            return;
        }
        if (selected.ItemId == "DemonConch")
        {
            UseDemonConch();
            return;
        }
        var selectedPrefix = ItemPrefix.Get(selected.PrefixId);
        float prefixSpeed = selectedPrefix?.SpeedBonus ?? 0f;
        int baseDamage = ComputeSelectedWeaponBaseDamage(type);
        int weaponCritBonus = SelectedItemCriticalBonus;
        int weaponArmorPenetration = selectedPrefix?.ArmorPenetration ?? 0;

        if (selected.ItemId is "SlimeStaff" or "ImpStaff" or "OpticStaff" or "PygmyStaff" or "TempestStaff" or "EmpressBlade" or "Smolstar" or "RavenStaff" or "PirateStaff" or "XenoStaff")
        {
            // Vanilla summon staff useTime: 28 ticks for Slime/Pygmy/Raven, 36 ticks for the rest.
            float summonUseTime = selected.ItemId is "SlimeStaff" or "PygmyStaff" or "RavenStaff"
                ? 28f / 60f : 36f / 60f;
            _useCooldown = Mathf.Max(_useCooldown, summonUseTime);
            SpawnPlayerMinionCore(selected.ItemId, ComputeSummonDamage(baseDamage), playSound: true);
            return;
        }
        if (selected.ItemId is "MoonlordTurretStaff" or "RainbowCrystalStaff" or "HoundiusShootius")
        {
            // Vanilla sentry staff useTime 30 ticks.
            _useCooldown = Mathf.Max(_useCooldown, 30f / 60f);
            SpawnPlayerSentry(selected.ItemId, ComputeSummonDamage(baseDamage));
            PlayItemUseOrMagic(selected);
            return;
        }
        if (selected.ItemId != null && Dd2SentryTower.ItemSpecs.ContainsKey(selected.ItemId))
        {
            // Vanilla DD2 sentry staff useTime 30 ticks.
            _useCooldown = Mathf.Max(_useCooldown, 30f / 60f);
            TryUseDd2SentryTower(selected.ItemId, ComputeSummonDamage(baseDamage));
            return;
        }
        if (selected.ItemId is "EmptyBucket" or "WaterBucket" or "LavaBucket" or "HoneyBucket"
            or "BottomlessBucket" or "BottomlessLavaBucket" or "BottomlessHoneyBucket" or "BottomlessShimmerBucket")
        {
            // Vanilla bucket useTime 10 ticks.
            _useCooldown = Mathf.Max(_useCooldown, 10f / 60f);
            UseBucket(selected);
            return;
        }
        if (selected.ItemId == "PortalGun")
        {
            FirePortalGun(false);
            _useCooldown = 0.25f;
            return;
        }
        if (selected.ItemId is "PumpkinMoonMedallion" or "NaughtyPresent")
        {
            TryUseMoonEventSummon(selected);
            return;
        }
        if (selected.ItemId == "PirateMap")
        {
            TryUsePirateMap(selected);
            return;
        }
        if (selected.ItemId == "SnowGlobe")
        {
            TryUseSnowGlobe(selected);
            return;
        }
        if (selected.ItemId == "TorchGodsFavor")
        {
            TryUseTorchGodsFavor();
            return;
        }
        if (selected.ItemId is "Clentaminator" or "Clentaminator2")
        {
            if (TryUseClentaminator(selected.ItemId == "Clentaminator2"))
                _useCooldown = Mathf.Max(_useCooldown, 5f / 60f);
            return;
        }

        if (type.Category == ItemCategory.Weapon || type.Category == ItemCategory.Tool)
        {
            // Vanilla ItemCheck_PayMana_GetManaCostToPay gates magic items before
            // ApplyItemTime/UseSound: insufficient mana does not swing, cast, or play sound.
            if (selected.ItemId != null)
            {
                int magicManaCost = GetMagicManaCost(selected.ItemId);
                if (magicManaCost >= 0 &&
                    (_camera3D == null || _main == null || Mana < magicManaCost))
                    return;
            }
            float scytheWhipSpeed = selected.ItemId == "ScytheWhip" && Buffs.HasBuff("ScytheWhip") ? 1.35f : 1f;
            bool isShovel = MiningSystem.IsShovelTool(selected.ItemId);
            bool isMiningTool = isShovel || (type.Category == ItemCategory.Tool &&
                VanillaToolStats.TryGet(selected.ItemId, out ToolStats swingMiningStats) &&
                swingMiningStats.IsMiningTool);
            float meleeSpeed = UsesMeleeSpeedBonus(selected.ItemId, type) ? MeleeSpeedMultiplier : 1f;
            if (isMiningTool)
            {
                // Tool animation uses vanilla useAnimation; pickSpeed applies to pickaxes.
                // Gravedigger's Shovel (ItemID 4711) uses useTime 14 / useAnimation 22.
                _swingDuration = (isShovel
                    ? Mathf.Max(1, (int)(MiningSystem.GravediggerShovelAnimationTicks * PickSpeedMultiplier))
                    : ToolAnimationTicks(selected.ItemId)) / 60f;
            }
            else
            {
                // Vanilla Player.ApplyItemAnimation: meleeSpeed multiplies melee weapon animation/use
                // time; mining tools use their own useAnimation above.
                _swingDuration = SwingDuration / Math.Max(0.25f, (1f + prefixSpeed) * scytheWhipSpeed * meleeSpeed);
            }
            _swingTimer = _swingDuration;
            float baseCooldown = selected.ItemId switch
            {
                "SDMG" => 0.085f,
                "Celeb2" => 0.10f,
                "LastPrism" or "LunarFlareBook" => 10f / 60f,
                "Terrarian" or "Kraken" or "Flairon" or "FlaironFlail" => 0.42f,
                "RedsYoyo" or "ValkyrieYoyo" => 25f / 60f,
                "BubbleGun" => 9f / 60f,
                "RazorbladeTyphoon" => 40f / 60f,
                "PiercingStarlight" => 0.12f,
                "FairyQueenMagicItem" => 2f / 60f,
                "FairyQueenRangedItem" => 0.28f,
                "SparkleGuitar" => 6f / 60f,
                "EmpressBlade" => 0.36f,
                "PewMaticHorn" => 0.25f,
                "WeatherPain" => 45f / 60f,
                "LucyTheAxe" => 0.25f,
                "DD2SquireBetsySword" => 0.33f,
                "DD2BetsyBow" => 0.5f,
                "ApprenticeStaffT3" => 20f / 60f,
                "MonkStaffT3" => 0.5f,
                "DD2SquireDemonSword" => 0.33f,
                "MonkStaffT1" => 0.5f,
                "MonkStaffT2" => 0.45f,
                "DD2PhoenixBow" => 0.3f,
                "BookStaff" => 3f / 60f,
                // MagicWeaponSpec fallback items: vanilla Item.useTime / 60.
                "WandOfSparking" => 26f / 60f,
                "WaterBolt" => 17f / 60f,
                "BeeGun" => 12f / 60f,
                "WaspGun" => 18f / 60f,
                "LaserRifle" => 12f / 60f,
                "HeatRay" => 10f / 60f,
                "StaffofEarth" => 24f / 60f,
                "NettleBurst" => 25f / 60f,
                "LeafBlower" => 5f / 60f,
                // Pirate drops: vanilla useTime / 60.
                "Cutlass" => 16f / 60f,
                "CoinGun" => 8f / 60f,
                "DeadCellsBarrelLauncher" => 40f / 60f,
                // Martian drops: vanilla useTime / 60.
                "LaserMachinegun" => 20f / 60f,
                "ElectrosphereLauncher" => 12f / 60f,
                "Xenopopper" => 21f / 60f,
                "LaserDrill" => 6f / 60f,
                "ChargedBlasterCannon" => 20f / 60f,
                "InfluxWaver" => 20f / 60f,
                "ArcSurge" => 6f / 60f,
                // Moon event weapons: vanilla useTime / 60.
                "CandyCornRifle" => 0.15f,
                "JackOLanternLauncher" => 25f / 60f,
                "StakeLauncher" => 0.20f,
                "ChainGun" => 4f / 60f,
                "ElfMelter" => 0.10f,
                "SnowmanCannon" => 0.25f,
                "BatScepter" => 0.20f,
                "Razorpine" => 8f / 60f,
                "BlizzardStaff" => 5f / 60f,
                "TheHorsemansBlade" => 26f / 60f,
                "ChristmasTreeSword" => 23f / 60f,
                "NorthPole" => 0.50f,
                "ScytheWhip" => 27f / 60f,
                // Guided/homing core magic staves: vanilla useTime / 60.
                "MagicMissile" => 22f / 60f,
                "RainbowRod" => 25f / 60f,
                "Flamelash" => 30f / 60f,
                "SpiritFlame" => 22f / 60f,
                "MeteorStaff" => 10f / 60f,
                "NebulaArcanum" => 30f / 60f,
                "NebulaBlaze" => 12f / 60f,
                _ => 0.28f,
            };
            if (MagicWeaponCatalog.TryGetUseTimeSeconds(selected.ItemId, out float catalogUseCooldown))
                baseCooldown = catalogUseCooldown;
            if (selected.ItemId == "ScytheWhip")
                baseCooldown /= scytheWhipSpeed;
            bool rapidWeapon = selected.ItemId is "SDMG" or "Celeb2" or "LastPrism" or "LunarFlareBook" or "BubbleGun" or "FairyQueenMagicItem" or "SparkleGuitar" or "ChainGun" or "Razorpine" or "BlizzardStaff" or "ElfMelter" or "LaserMachinegun" or "LaserDrill" or "ArcSurge" or "MeteorStaff" or "NebulaBlaze";
            if (isMiningTool)
            {
                // Vanilla Player.ItemCheck_UseMiningTools: pickaxe branch uses
                // itemTime = (int)(useTime * pickSpeed); axe/hammer branches ApplyItemTime(useTime).
                // Gravedigger's Shovel UseShovel sets itemTime = (int)(useTime * pickSpeed).
                // Do not apply the generic 0.12s weapon floor to mining tools.
                int miningUseTicks = isShovel
                    ? Mathf.Max(1, (int)(MiningSystem.GravediggerShovelUseTicks * PickSpeedMultiplier))
                    : ToolUseTicks(selected.ItemId);
                _useCooldown = Math.Max(1f / 60f, miningUseTicks / 60f);
            }
            else
            {
                float useCooldown = baseCooldown / Math.Max(0.25f, 1f + prefixSpeed);
                if (type.Category == ItemCategory.Tool)
                    useCooldown *= PickSpeedMultiplier;
                else if (meleeSpeed != 1f)
                    useCooldown /= meleeSpeed;
                _useCooldown = Math.Max(rapidWeapon ? 0.08f : 0.12f, useCooldown);
                if (MagicWeaponCatalog.Exists(selected.ItemId) || MagicWeaponSpec(selected.ItemId).BaseCost >= 0)
                    _useCooldown = Math.Max(1f / 60f, useCooldown);
            }

            // Vanilla Player.ItemCheck_CutTiles Sickle (1786) branch: cut the targeted
            // plant first, then fall through to normal melee if no cuttable plant was hit.
            if (selected.ItemId == PlantDropRules.SickleItemId && TryUseSickleCut()) return;

            // Moon event ranged weapons (CandyCornRifle, JackOLanternLauncher, StakeLauncher,
            // ChainGun, SnowmanCannon, ElfMelter) consume their vanilla ammo.
            if (selected.ItemId != null && IsMoonEventGun(selected.ItemId))
            {
                if (TryFireMoonEventGun(selected.ItemId, baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Pirate drops: Coin Gun fires 158/159/160/161 from coins; Dead Cells Barrel
            // Launcher fires Projectile 1023 bouncing explosive barrels.
            if (selected.ItemId == "CoinGun")
            {
                if (TryFireCoinGun(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            if (selected.ItemId == "DeadCellsBarrelLauncher")
            {
                if (TryFireBarrelLauncher(baseDamage))
                    PlayItemUseOrSound(selected.ItemId, "Item_14", -3f, 0.08f);
                return;
            }
            // Martian drops: ElectrosphereLauncher consumes Rockets (Projectile 442 -> 443),
            // Xenopopper consumes Bullets (4-5 Projectile 444 bubbles that burst into shots).
            if (selected.ItemId == "ElectrosphereLauncher")
            {
                if (TryFireElectrosphereLauncher(baseDamage))
                    PlayItemUseOrSound(selected.ItemId, "Item_92", -4f, 0.06f);
                return;
            }
            if (selected.ItemId == "Xenopopper")
            {
                if (TryFireXenopopper(baseDamage, weaponCritBonus))
                    PlayItemUseOrSound(selected.ItemId, "Item_95", -4f, 0.06f);
                return;
            }
            // Ranged guns: SDMG consumes bullet ammo, Celebration Mk2 fires explosive rockets,
            // Pew-matic Horn converts bullets into Projectile 968 shots.
            if (selected.ItemId is "SDMG" or "Celeb2" or "PewMaticHorn")
            {
                if (TryFireGun(selected.ItemId, baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Thrown Melee yoyo/flail: flies out with authentic projectile sprite, hits and returns.
            if (selected.ItemId is "Terrarian" or "Kraken" or "Flairon" or "FlaironFlail" or "RedsYoyo" or "ValkyrieYoyo")
            {
                FireTerrarianYoyo(baseDamage, selected.ItemId);
                PlayItemUseOrSwing(selected);
                return;
            }

            // Flying Dragon (3827): swings and launches Projectile 684 energy forward.
            if (selected.ItemId == "DD2SquireBetsySword")
            {
                FireFlyingDragon(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Aerial Bane (3859): one arrow -> six Projectile 710 arrows; splits on hit.
            if (selected.ItemId == "DD2BetsyBow")
            {
                if (TryFireAerialBane(baseDamage, weaponCritBonus)) PlayItemUseOrBow(selected);
                return;
            }
            // Sky Dragon's Fury (3858): channeled melee sweep projectile 707.
            if (selected.ItemId == "MonkStaffT3")
            {
                FireSkyDragonsFury(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Sleepy Octopod (3835): spin attack + delayed ground smash Projectile 698 (3x damage, +25 crit).
            if (selected.ItemId == "MonkStaffT1")
            {
                FireSleepyOctopod(baseDamage, weaponCritBonus);
                PlayItemUseOrSwing(selected);
                return;
            }
            // Phantom Phoenix (3854): alternating arrows; every 3rd shot is a 2x damage phoenix projectile.
            if (selected.ItemId == "DD2PhoenixBow")
            {
                if (TryFirePhantomPhoenix(baseDamage, weaponCritBonus)) PlayItemUseOrBow(selected);
                return;
            }
            // Tsunami: vanilla bow that fires five arrows at once for one arrow consumed.
            if (selected.ItemId == "Tsunami")
            {
                if (TryFireBow(baseDamage, 5)) PlayItemUseOrBow(selected);
                return;
            }
            // Eventide (FairyQueenRangedItem 4953): five-arrow fan with a double-damage piercing middle shot (932).
            if (selected.ItemId == "FairyQueenRangedItem")
            {
                if (TryFireEventide(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }
            // Ranged Bows: consume an arrow from Ammo slots first, then main inventory
            if (selected.ItemId != null && selected.ItemId.EndsWith("Bow", StringComparison.OrdinalIgnoreCase))
            {
                if (TryFireBow(baseDamage)) PlayItemUseOrBow(selected);
                return;
            }

            // Lunar Flare Book: three Projectile_645 flares fall from the sky onto the aimed point,
            // each exploding in a magic AoE when it lands.
            if (selected.ItemId == "LunarFlareBook")
            {
                int flareCost = ApplySelectedItemManaCost(9);
                bool fired = false;
                if (_main != null && Mana >= flareCost)
                {
                    Mana -= flareCost;
                    FireLunarFlares(baseDamage);
                    fired = true;
                }
                if (fired) PlayItemUseOrMagic(selected);
                return;
            }

            // Martian magic weapons: Laser Machinegun (2 Projectile 440 bolts), Charged Blaster
            // Cannon (Projectile 459 orb) and Arc Surge (instant Projectile 1122 lightning arcs).
            if (selected.ItemId is "LaserMachinegun" or "ChargedBlasterCannon" or "ArcSurge")
            {
                bool fired = selected.ItemId switch
                {
                    "LaserMachinegun" => TryFireLaserMachinegun(baseDamage),
                    "ChargedBlasterCannon" => TryFireChargedBlasterCannon(baseDamage),
                    _ => TryFireArcSurge(baseDamage),
                };
                if (fired)
                {
                    string sound = selected.ItemId switch
                    {
                        "LaserMachinegun" => "Item_91",
                        "ChargedBlasterCannon" => "Item_75",
                        _ => "Item_15",
                    };
                    PlayItemUseOrSound(selected.ItemId, sound, -4f, 0.06f);
                }
                return;
            }

            // Magic Weapons: consume Mana and launch glowing 3D magic bolt!
            if (selected.ItemId != null)
            {
                if (TryCastMagicWeapon(selected.ItemId, baseDamage))
                {
                    if (selected.ItemId != "HiveWand") PlayItemUseOrMagic(selected);
                    return;
                }
                // A recognized magic weapon that failed to cast must not fall through
                // into melee swing/sound (e.g. insufficient mana).
                if (GetMagicManaCost(selected.ItemId) >= 0)
                    return;
            }

            // Moon event melee projectiles: Horseman's Blade (997 -> pumpkins), Christmas Tree
            // Sword (907 -> 335 shards), North Pole (342 -> 344 snowflakes).
            if (selected.ItemId is "TheHorsemansBlade" or "ChristmasTreeSword" or "NorthPole")
            {
                if (TryFireMoonEventMelee(selected.ItemId, baseDamage, weaponCritBonus))
                    PlayItemUseOrSwing(selected);
                return;
            }

            // Boomerang / chakram melee weapons (Projectile.cs aiStyle 3).
            if (selected.ItemId != null &&
                TryThrowBoomerangWeapon(selected.ItemId, baseDamage, weaponCritBonus))
            {
                PlayItemUseOrSwing(selected);
                return;
            }

            // Spear / jousting-lance melee weapons (Projectile.cs aiStyle 19 AI_019_Spears).
            // TryUseSpearWeapon handles PlayItemUseOrSwing itself so channeled lances do not
            // replay the use sound on held-use repeats.
            if (selected.ItemId != null &&
                TryUseSpearWeapon(selected.ItemId, baseDamage, weaponCritBonus))
                return;

            PlayItemUseOrSwing(selected);

            bool isWhip = selected.ItemId != null && selected.ItemId.EndsWith("Whip", StringComparison.Ordinal);
            // Legendary Beam Swords (Starfury / TerraBlade / Meowmere / StarWrath) also launch a bonus 3D energy projectile!
            if (selected.ItemId is "Starfury" or "TerraBlade" or "Meowmere" or "StarWrath")
                FireSwordBeam(selected.ItemId, ComputeMeleeDamage(baseDamage),
                    weaponCritBonus + MeleeCritChance);
            // Influx Waver (2880): launches Projectile 451 that teleports between nearby foes.
            if (selected.ItemId == "InfluxWaver")
                FireInfluxWaverProjectile(baseDamage, weaponCritBonus);

            // Melee: sphere cast in front of the camera
            bool hitEntity = false;
            IDamageable? meleeHitTarget = null;
            var spaceState = GetWorld3D().DirectSpaceState;
            var origin = _camera3D.GlobalPosition;
            float range = isWhip ? 4.2f * WhipRangeMultiplier : (selected.ItemId == "PiercingStarlight" ? 3.1f : 2.5f);

            var sphere = new SphereShape3D { Radius = 1.0f };
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = sphere,
                Transform = new Transform3D(Basis.Identity, origin - _camera3D.GlobalBasis.Z * range),
                CollisionMask = 1,
            };
            var results = spaceState.IntersectShape(query);
            int whipHitsThisSwing = 0;
            var whipHitIds = new System.Collections.Generic.HashSet<ulong>();

            foreach (var result in results)
            {
                var collider = result["collider"].As<Node>();
                if (collider is not entities.npcs.Npc && collider is IDamageable target && target != this && !target.IsDead)
                {
                    if (isWhip && !whipHitIds.Add(collider.GetInstanceId()))
                        continue;
                    bool crit = !isWhip && RollCritical(weaponCritBonus + MeleeCritChance);
                    int damage = isWhip ? ComputeSummonDamage(baseDamage) : ComputeMeleeDamage(baseDamage);
                    Vector3 knockbackDir = (target.GlobalPosition - GlobalPosition).Normalized();
                    float meleeKnockback = ApplySelectedPrefixKnockback(
                        type.KnockBack ?? 5f);
                    DamageType dmgKind = isWhip ? DamageType.Summon : DamageType.Melee;

                    // Hook: allow mods to modify item damage
                    if (selected.ItemId != null)
                        damage = HookManager.FireWithReturn<int>(
                            "ModifyItemDamage", selected.ItemId, damage, dmgKind, damage);

                    if (isWhip)
                    {
                        var tagInfo = GetWhipTagInfo(selected.ItemId!);
                        collider.SetMeta("whip_tagged", true);
                        collider.SetMeta("whip_tag_bonus", tagInfo.Damage);
                        collider.SetMeta("whip_tag_crit", tagInfo.CritChance);
                        collider.SetMeta("whip_tag_item", selected.ItemId!);
                        // Vanilla TagEffectStack: default tag duration 240 ticks (4s);
                        // Constellation Whip keeps its tag for 480 ticks (8s).
                        collider.SetMeta("whip_tag_expire", Time.GetTicksMsec() * 0.001 + tagInfo.DurationSeconds);
                        WhipTagsAppliedTotal++;
                        whipHitsThisSwing++;
                        if (selected.ItemId == "ScytheWhip")
                        {
                            // Dark Harvest (item 4680): 15 tag damage, 3s Harvest Time whip-speed buff
                            // (vanilla buff 311), and minion hits proc Projectile 916 black lightning.
                            collider.SetMeta("scythe_whip_tagged", true);
                            if (BuffRegistry.Exists("ScytheWhip"))
                                ApplyBuff("ScytheWhip", 3f);
                        }
                    }

                    if (target is Entity flaskTarget)
                        damage = ApplyFlaskImbueToEntity(flaskTarget, damage, applyNaniteDamageBoost: !isWhip);
                    if (isWhip && target is Entity whipVictim)
                    {
                        // Vanilla whip Projectile uses local NPC immunity (-1 cooldown); each swing
                        // is a fresh projectile and bypasses the target's global 0.66s i-frame.
                        whipVictim.ReceiveDamage(damage, knockbackDir, meleeKnockback, dmgKind, playerAttack: true,
                            respectInvincibility: false, crit: false, rollDamageVariance: true,
                            armorPenetration: weaponArmorPenetration);
                    }
                    else
                    {
                        target.TakeDamage(damage, knockbackDir, meleeKnockback, dmgKind, crit, rollDamageVariance: true,
                            armorPenetration: weaponArmorPenetration);
                    }

                    // Hook: notify mods of item hit
                    if (selected.ItemId != null)
                        HookManager.Fire("OnHitEntity", selected.ItemId, target, damage, dmgKind);

                    GD.Print($"[Player] Hit {collider.Name} for {damage} damage");
                    hitEntity = true;
                    meleeHitTarget ??= target;
                    // Vanilla whips sweep their arc and can tag multiple enemies in one swing.
                    if (!isWhip)
                        break;
                    continue;
                }
                if (!isWhip)
                    continue;
            }
            if (isWhip)
                WhipTargetsHitLastSwing = whipHitsThisSwing;
            // Ghastly Glaive (3836): striking an enemy summons a homing monk ghast (Projectile 700).
            if (hitEntity && selected.ItemId == "MonkStaffT2" && meleeHitTarget is Node3D ghastTarget &&
                _main != null && _camera3D != null)
            {
                Vector3 ghastOrigin = ghastTarget.GlobalPosition - _camera3D.GlobalBasis.Z.Normalized() * 1.2f +
                    _camera3D.GlobalBasis.X.Normalized() * (GD.Randf() < 0.5f ? -1.2f : 1.2f) + Vector3.Up * 0.9f;
                Vector3 ghastAim = (ghastTarget.GlobalPosition + Vector3.Up * 0.6f - ghastOrigin).Normalized();
                var ghast = new MagicProjectile
                {
                    Name = "MonkStaffGhast",
                    OwnerPlayer = this,
                    Position = ghastOrigin,
                    Velocity = ghastAim * 12f,
                    Damage = ComputeMeleeDamage(baseDamage),
                    CritChance = weaponCritBonus + MeleeCritChance,
                    ApplyDamageVariance = true,
                    ArmorPenetration = weaponArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(7f),
                    PierceRemaining = 999,
                    BoltColor = new Color(0.62f, 0.86f, 1f),
                    Kind = DamageType.Melee,
                    SpriteName = "Projectile_700",
                    SpriteFrames = 4,
                    SpritePixelWorldSize = 0.03125f,
                    SpriteFps = 12f,
                    LifeSeconds = 1.0f,
                    CollisionRadius = 0.75f,
                };
                _main.AddChild(ghast);
                ghast.GlobalPosition = ghastOrigin;
            }

            if (!hitEntity && isShovel)
                TryUseGravediggerShovel();
            if (!hitEntity && type.Category == ItemCategory.Tool)
            {
                // Any tool with hammer power strikes walls (and altars) inside TryMineOrChop;
                // wall strikes override the cooldown to vanilla sItem.useTime / 2 there.
                TryMineOrChop();
            }
        }
        // Several explicit definitions (e.g. golden pirate furniture, UltrabrightTorch) are materials.
        // The placed mesh / torch registries determine whether their world action is placement.
        else if (type.Category == ItemCategory.Block || PlacedHouseItem.HasModel(selected.ItemId) ||
            MoonBossTrophyCatalog.TryGet(selected.ItemId, out _) ||
            TorchGodCatalog.IsTorchItem(selected.ItemId))
        {
            if (TryPlaceBlock())
                _useCooldown = Mathf.Max(_useCooldown, PlacementCooldownSeconds);
        }
        else if (type.Category == ItemCategory.Armor && !string.IsNullOrEmpty(selected.ItemId))
        {
            EquipSelectedArmor(selected.ItemId);
        }
        else if (type.Category == ItemCategory.Accessory && !string.IsNullOrEmpty(selected.ItemId))
        {
            EquipAccessory(selected.ItemId);
        }
        else if (type.Category == ItemCategory.Consumable)
        {
            if (selected.ItemId == "SuspiciousLookingEye")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer("EyeOfCthulhu");
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId == "SlimeCrown")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer("KingSlime");
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId == "ClothierVoodooDoll")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer("Skeletron");
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId == "GuideVoodooDoll")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer("WallOfFlesh");
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId == "CelestialSigil")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer("MoonLord");
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId == "WormFood")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer("EaterOfWorlds");
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId != null && BossCatalog.BossForSummonItem(selected.ItemId) is { } comBossId &&
                selected.ItemId is "BloodySpine" or "Abeemination" or "MechanicalEye" or "MechanicalWorm" or "MechanicalSkull" or "LihzahrdPowerCell" or "TruffleWorm" or "EmpressButterfly")
            {
                _main?.SpawnManager?.SpawnBossNearPlayer(comBossId!);
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId != null && BossCatalog.IsBossBag(selected.ItemId))
            {
                string bagId = selected.ItemId;
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                BossCatalog.OpenBossBag(bagId, this);
                SoundManager.PlayCoins();
                return;
            }
            if (selected.ItemId == "LifeCrystal")
            {
                if (HealthMax < 400)
                {
                    HealthMax = Math.Min(400, HealthMax + 20);
                    Health = Math.Min(EffectiveMaxHealth, Health + 20);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    PlayItemUseOrSound(selectedId, "Item_4", -4f, 0.06f);
                }
                return;
            }
            if (selected.ItemId == "ManaCrystal")
            {
                if (ManaMax < 200)
                {
                    ManaMax = Math.Min(200, ManaMax + 20);
                    Mana = Math.Min(EffectiveMaxMana, Mana + 20);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    PlayItemUseOrSound(selectedId, "Item_29", -4f, 0.06f);
                }
                return;
            }
            if (selected.ItemId == "QueenSlimeCrystal")
            {
                if (IsInHallowZone())
                {
                    _main?.SpawnManager?.SpawnBossNearPlayer("QueenSlime");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    PlayItemUseOrMagic(selected);
                }
                return;
            }
            if (selected.ItemId == "DeerThing")
            {
                if (IsInSnowZone())
                {
                    _main?.SpawnManager?.SpawnBossNearPlayer("Deerclops");
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    PlayItemUseOrMagic(selected);
                }
                return;
            }
            if (selected.ItemId == "DD2ElderCrystal")
            {
                // Vanilla tile 466 interaction: place the carried crystal on a nearby stand.
                TryPlaceEterniaCrystal();
                return;
            }
            if (selected.ItemId == "ChumBucket")
            {
                // Vanilla ItemID 4608: consumable throw (Projectile 820, shootSpeed 7, useTime 19).
                ThrowChumBucket();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 19f / 60f);
                return;
            }
            if (selected.ItemId == "GelBalloon")
            {
                ThrowGelBalloon();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                return;
            }
            if (selected.ItemId is "LovePotion" or "StinkPotion")
            {
                // Vanilla ItemID 2352/2353: throw Projectile 370/371 (useTime 15 ticks).
                ThrowAffectionPotion(selected.ItemId);
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 15f / 60f);
                return;
            }
            if (selected.ItemId == "MagicMirror")
            {
                PrepareSpawn();
                Enable = true;
                return;
            }
            if (selected.ItemId == "RecallPotion")
            {
                // Vanilla ItemID 2350: one-shot teleport home, no Potion Sickness.
                BeginRecallPotionUse("RecallPotion", Inventory.SelectedIndex);
                return;
            }
            if (selected.ItemId == "TeleportationPotion")
            {
                // Vanilla ItemID 2351: random-location teleport, no buff.
                UseTeleportationPotion();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                return;
            }
            if (selected.ItemId == "PotionOfReturn")
            {
                // Vanilla ItemID 4870: recall home and create a one-round-trip return portal.
                BeginRecallPotionUse("PotionOfReturn", Inventory.SelectedIndex);
                return;
            }
            if (selected.ItemId == "GenderChangePotion")
            {
                // Vanilla ItemID 2756: toggle male/female character flag.
                UseGenderChangePotion();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                return;
            }
            if (selected.ItemId == "WormholePotion")
            {
                // Vanilla ItemID 2997: teleport to a multiplayer teammate; unusable/unconsumed without one.
                if (TryUseWormholePotion())
                {
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                }
                return;
            }
            if (selected.ItemId == "RedPotion")
            {
                // Vanilla ItemID 678 (normal world): 11 debuffs for 216000 ticks = 3600s.
                UseRedPotion();
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                _useCooldown = Mathf.Max(_useCooldown, 17f / 60f);
                return;
            }
            if (selected.ItemId == "StrangeBrew")
            {
                // Vanilla ItemID 3001: random 70-120 heal, 40-70s Potion Sickness and
                // 60/120/240-tick invulnerability roll (10%/20%/30%).
                if (!Buffs.HasBuff("PotionSickness"))
                {
                    ApplyStrangeBrewEffect();
                    PlayItemUseOrSound(selectedId, "Item_3", -4f, 0.04f);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (type.HealAmount > 0)
            {
                // Vanilla ItemCheck + ApplyPotionDelay: healing consumables are blocked while
                // their Potion Sickness buff (21) is active and consume immediately when used.
                bool potionSicknessActive = !string.IsNullOrEmpty(type.BuffOnUse) && Buffs.HasBuff(type.BuffOnUse);
                if (!potionSicknessActive)
                {
                    Health = Math.Min(EffectiveMaxHealth, Health + type.HealAmount);
                    if (!string.IsNullOrEmpty(type.BuffOnUse))
                        Buffs.ApplyBuff(type.BuffOnUse, type.BuffDuration);
                    PlayItemUseOrSound(selectedId, "Item_3", -4f, 0.04f);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (type.ManaAmount > 0)
            {
                if (Mana < EffectiveMaxMana)
                {
                    Mana = Math.Min(EffectiveMaxMana, Mana + type.ManaAmount);
                    if (!string.IsNullOrEmpty(type.BuffOnUse))
                        Buffs.ApplyBuff(type.BuffOnUse, type.BuffDuration);
                    PlayItemUseOrSound(selectedId, "Item_3", -4f, 0.04f);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId is "Bomb" or "Dynamite")
            {
                if (DetonateExplosive(selected.ItemId == "Dynamite" ? 3 : 2))
                {
                    PlayItemUseOrSound(selectedId, "Item_1", -6f, 0.08f);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId == "PurificationPowder")
            {
                if (UsePurificationPowder())
                {
                    PlayItemUseOrSound(selectedId, "Item_1", -6f, 0.08f);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                }
                return;
            }
            if (selected.ItemId != null && PlayerAppearance.IsDyeItem(selected.ItemId))
            {
                AppliedDyeId = selected.ItemId;
                Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                RefreshAppearance();
                PlayItemUseOrSound(selectedId, "Menu_Tick", -4f, 0.04f);
                return;
            }
            if (type.BuffOnUse != null)
                Buffs.ApplyBuff(type.BuffOnUse, type.BuffDuration);
            PlayItemUseOrSound(selectedId, "Item_3", -4f, 0.04f);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        }
    }

    /// <summary>Bomb/Dynamite: break a cube-ish sphere of voxels around the camera target.</summary>
    private bool DetonateExplosive(int radius)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        var hit = RaycastTerrain(14f);
        Vector3I center;
        if (hit != null)
        {
            center = hit.Position;
        }
        else
        {
            Vector3 ahead = _camera3D.GlobalPosition - _camera3D.GlobalBasis.Z * 2.5f;
            center = (Vector3I)_main.Terrain.ToLocal(ahead).Floor();
        }
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int radiusSq = radius * radius;
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (dx * dx + dy * dy + dz * dz > radiusSq) continue;
                    Vector3I cell = center + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    string blockId = Blocks.Id(model);
                    if (string.IsNullOrEmpty(blockId) || blockId == "Air") continue;
                    RemoveTerrainCell(tool, cell);
                }
        SoundManager.Play("Item_14", -3f, 0.08f);
        return true;
    }

    private static readonly (string Id, string Mode)[] ClentaminatorSolutions =
    [
        ("GreenSolution", "Purify"),
        ("BlueSolution", "Hallow"),
        ("PurpleSolution", "Corruption"),
        ("DarkBlueSolution", "Mushroom"),
        ("RedSolution", "Crimson"),
        ("SandSolution", "Sand"),
        ("SnowSolution", "Snow"),
        ("DirtSolution", "Dirt"),
    ];

    /// <summary>
    /// Clentaminator / Terraformer (Item 779 / 5134): consumes one Solution ammo item and sprays
    /// a 2-block (Terraformer 4-block) conversion sphere at the terrain target. Green Solution
    /// purifies Hallow/Corruption/Crimson blocks; Blue/Purple/Red spread their respective biome.
    /// </summary>
    private bool TryUseClentaminator(bool terraformer)
    {
        if (_main?.Terrain == null) return false;
        string solutionId = string.Empty;
        string mode = string.Empty;
        foreach (var (id, conversion) in ClentaminatorSolutions)
        {
            if (Inventory.CountItem(id) <= 0) continue;
            solutionId = id;
            mode = conversion;
            break;
        }
        if (string.IsNullOrEmpty(solutionId)) return false;
        using var hit = RaycastTerrain(terraformer ? 24f : 18f);
        if (hit == null) return false;
        var progress = _main.GetNodeOrNull<WorldProgress>("WorldProgress");
        if (progress == null) return false;
        progress.ConvertArea(hit.Position, terraformer ? 4 : 2, mode);
        Inventory.ConsumeItem(solutionId, 1);
        PlayItemUseOrSound(terraformer ? "Clentaminator2" : "Clentaminator", "Item_16", -5f, 0.06f);
        return true;
    }

    /// <summary>Purification Powder: cleanse Corruption/Crimson/Hallow blocks near the target.</summary>
    private bool UsePurificationPowder()
    {
        if (_main?.Terrain == null) return false;
        var hit = RaycastTerrain(12f);
        if (hit == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        const int radius = 4;
        int converted = 0;
        for (int dx = -radius; dx <= radius; dx++)
            for (int dy = -radius; dy <= radius; dy++)
                for (int dz = -radius; dz <= radius; dz++)
                {
                    if (dx * dx + dy * dy + dz * dz > radius * radius) continue;
                    Vector3I cell = hit.Position + new Vector3I(dx, dy, dz);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    int next = WorldConvertRules.ConvertModel(model, WorldConvertRules.Purify);
                    if (next == model) continue;
                    tool.SetVoxel(cell, (ulong)next);
                    _main.Persistence?.RecordVoxelEdit(cell, next);
                    _main.Network?.NotifyLocalVoxelEdit(cell, next);
                    _main.MossSystem?.NotifyBlockChanged(cell, next);
                    converted++;
                }
        if (converted == 0) return false;
        SoundManager.Play("Item_16", -4f, 0.05f);
        return true;
    }

    private bool TryCatchAmbientCritter(string itemId)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        Vector3 from = _camera3D.GlobalPosition;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        float reach = itemId == "GoldenBugNet" ? 7.5f : 6.0f;
        float limit = reach;
        var wallHit = RaycastTerrain(reach);
        if (wallHit != null) limit = Mathf.Clamp(wallHit.Distance / Constants.BlockSize + 0.5f, 1.0f, reach);
        Vector3 end = from + forward * limit;
        AmbientCritter? best = null;
        float bestPath = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("ambient_critters"))
        {
            if (node is not AmbientCritter critter || critter.IsQueuedForDeletion() || critter.IsDead) continue;
            if (!critter.Catchable) continue;
            if (critter.GlobalPosition.DistanceTo(GlobalPosition) > 8.0f) continue;
            Vector3 center = critter.GlobalPosition + Vector3.Up * 0.12f;
            Vector3 closest = Geometry3D.GetClosestPointToSegment(center, from, end);
            float radius = 0.85f;
            var collider = critter.HitCollider?.Shape as BoxShape3D;
            if (collider != null) radius = Mathf.Max(0.55f, Mathf.Max(collider.Size.X, collider.Size.Z) * 0.9f);
            if (center.DistanceTo(closest) > radius) continue;
            float path = from.DistanceTo(closest);
            if (path >= bestPath) continue;
            best = critter;
            bestPath = path;
        }
        if (best == null) return false;
        // Vanilla NPC.CatchNPC special-cases the Mystic Frog (687): it teleports away
        // instead of dropping a caught item, or poofs if no teleport spot is available.
        if (best.TypeId == "BoundTownSlimeYellow")
        {
            bool escaped = false;
            if (_main?.Terrain != null)
            {
                using var tool = _main.Terrain.GetVoxelTool();
                if (tool != null)
                {
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        float angle = (float)GD.RandRange(0.0, Mathf.Tau);
                        float distance = (float)GD.RandRange(7.0, 12.0);
                        Vector3 target = best.GlobalPosition +
                            new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                        using var hit = tool.Raycast(target + Vector3.Up * 8f, Vector3.Down, 16f);
                        if (hit == null) continue;
                        Vector3 candidate = _main.Terrain.ToGlobal(
                            (Vector3)hit.Position + new Vector3(0.5f, 1.1f, 0.5f));
                        if (candidate.DistanceTo(GlobalPosition) < 4.0f) continue;
                        best.GlobalPosition = candidate;
                        best.Velocity = Vector3.Zero;
                        escaped = true;
                        break;
                    }
                }
            }
            if (!escaped) best.QueueFree();
            SoundManager.Play("Item_10", -5f, 0.08f);
            return true;
        }
        string catchItem = best.CatchItemId;
        best.QueueFree();
        if (!string.IsNullOrEmpty(catchItem))
            _main.SpawnManager?.SpawnDroppedItem(catchItem, 1, GlobalPosition + Vector3.Up * 0.8f);
        SoundManager.Play("Item_10", -5f, 0.08f);
        return true;
    }

    public bool TryCatchAmbientCritterWithNetForTest(string itemId) => TryCatchAmbientCritter(itemId);

    private bool TryFillBottleWithHoney()
    {
        var hit = RaycastTerrain(6f);
        if (hit == null || _main?.Terrain == null) return false;
        string blockId = _main.GetVoxelBlockId(hit.Position);
        if (blockId is not ("HoneyBlock" or "CrispyHoneyBlock")) return false;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        Inventory.AddItem("BottledHoney", 1);
        SoundManager.PlaySplash();
        return true;
    }

    private VoxelRaycastResult? RaycastTerrain(float maxBlocks = DefaultTileRangeX)
    {
        if (_main?.Terrain == null || _camera3D == null) return null;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return null;

        // VoxelToolTerrain.Raycast takes world-space origin/direction and converts internally.
        Vector3 origin = _camera3D.GlobalPosition;
        Vector3 dir = -_camera3D.GlobalBasis.Z;
        return tool.Raycast(origin, dir, maxBlocks * Constants.BlockSize);
    }

    private bool TryMineOrChop()
    {
        string? toolId = Inventory.SelectedItem?.ItemId;
        ToolStats toolStats = VanillaToolStats.Get(toolId);
        if (SmartCursorShowing)
        {
            var smart = SmartCursorTarget;
            if (smart.Kind == SmartCursorTargetKind.HammerWall)
            {
                if (toolStats.Hammer > 0 && TryStrikeWall(smart.VoxelPos, smart.WallNormal, toolId))
                    return true;
            }
            else if (smart.Kind == SmartCursorTargetKind.HammerBlock)
            {
                if (toolStats.Hammer > 0)
                    return HammerVoxelAtWithTool(smart.VoxelPos, toolId);
            }
            else if (smart.Kind == SmartCursorTargetKind.ChopTree)
            {
                if (!string.IsNullOrEmpty(toolId) && _main?.MiningSystem != null)
                    return HitVoxelWithTool(smart.VoxelPos, toolId);
                return MineVoxelAt(smart.VoxelPos, isAxe: true);
            }
            else if (smart.Kind == SmartCursorTargetKind.MineBlock)
            {
                if (toolId == "LaserDrill" && _main?.Terrain != null)
                    SpawnLaserDrillBeam(_main.Terrain.ToGlobal((Vector3)smart.VoxelPos + Vector3.One * 0.5f));
                if (!string.IsNullOrEmpty(toolId) && _main?.MiningSystem != null)
                    return HitVoxelWithTool(smart.VoxelPos, toolId);
                return MineVoxelAt(smart.VoxelPos, isAxe: false);
            }
        }
        if (toolStats.Hammer > 0 && TryHammerTargetedAltar(toolId))
            return true;
        // Vanilla target reach = TileReachCheckSettings.Simple (tileRangeX/Y + Item.tileBoost),
        // mapped to the 3D player body box; the camera ray stops at the box exit.
        int toolBoost = ItemTileBoost(toolId);
        float reach = TileInteractionRayDistanceBlocks(toolBoost);
        using var rawHit = RaycastTerrain(reach);
        VoxelRaycastResult? hit = rawHit != null && IsInTileInteractionRange(rawHit.Position, toolBoost)
            ? rawHit : null;
        // Pinned Voxel Tools raycast_generic_world multiplies local distance
        // by the squared scale. Undo the extra factor for a world-space segment.
        float segmentWorld = hit != null
            ? hit.Distance / Constants.BlockSize
            : reach * Constants.BlockSize;
        if (toolStats.Hammer > 0 && toolStats.Pick <= 0 &&
            TryHammerTargetedReplicaFurniture(toolId, reach))
            return true;
        if (toolStats.Hammer > 0 && toolStats.Pick <= 0 &&
            TryPoundDisplayDoll(segmentWorld))
            return true;
        if (toolStats.Pick > 0 &&
            TryMineFurniture(segmentWorld))
            return true;
        if (hit == null) return false;
        // Hammering an exposed wall face on the aimed solid voxel takes priority over
        // pounding the backing block shape; every hammer power works (PickWall).
        if (toolStats.Hammer > 0)
        {
            Vector3I wallNormal = hit.PreviousPosition - hit.Position;
            if (_main?.Walls?.HasWall(hit.Position, wallNormal) == true &&
                TryStrikeWall(hit.Position, wallNormal, toolId))
                return true;
        }
        if (toolStats.Pick > 0 &&
            TryMineWallDecoration(hit.Position, hit.PreviousPosition - hit.Position, toolId))
        {
            SoundManager.Play("Dig_1", -5f);
            return true;
        }
        if (toolId == "LaserDrill")
            SpawnLaserDrillBeam(_main!.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f));
        if (!string.IsNullOrEmpty(toolId) && _main?.MiningSystem != null)
            return HitVoxelWithTool(hit.Position, toolId);
        return MineVoxelAt(hit.Position, isAxe: toolStats.Axe > 0);
    }

    /// <summary>
    /// Apply one hammer strike to a wall face. Returns true when the wall strike was
    /// handled (cracking or breaking), and sets the vanilla PickWall cooldown
    /// itemTime = sItem.useTime / 2 (integer division). Any hammer power is valid.
    /// </summary>
    private bool TryStrikeWall(Vector3I solidCell, Vector3I normal, string? toolId, out bool broke)
    {
        broke = false;
        if (_main?.Walls == null || _main.MiningSystem == null || _main.Terrain == null ||
            string.IsNullOrEmpty(toolId))
            return false;
        if (MiningSystem.GetHammerPower(toolId) <= 0) return false;
        if (!_main.Walls.HasWall(solidCell, normal) || !_main.Walls.CanPlayerSmashWall(solidCell, normal))
            return false;
        if (!_main.MiningSystem.StrikeWall(_main.Terrain, _main.Walls, solidCell, normal, toolId, out broke))
            return false;
        _useCooldown = Math.Max(1f / 60f, WallHammerUseTicks(toolId) / 60f);
        if (broke)
            TryRemoveWall(solidCell, normal);
        return true;
    }

    private bool TryStrikeWall(Vector3I solidCell, Vector3I normal, string? toolId) =>
        TryStrikeWall(solidCell, normal, toolId, out _);

    private readonly Queue<int> _crateRollQueueForTest = new();

    /// <summary>Deterministic crate-loot roll queue for regression tests.</summary>
    public void SetCrateRollQueueForTest(int[]? rolls)
    {
        _crateRollQueueForTest.Clear();
        if (rolls == null) return;
        foreach (int roll in rolls) _crateRollQueueForTest.Enqueue(roll);
    }

    internal int NextCrateRoll(int minValue, int maxValue)
    {
        if (maxValue <= minValue) return minValue;
        if (_crateRollQueueForTest.Count > 0)
            return Math.Clamp(_crateRollQueueForTest.Dequeue(), minValue, maxValue - 1);
        return FishingCrateLoot.DefaultNext(minValue, maxValue);
    }

    /// <summary>Vanilla Player.OpenFishingCrate: right-click opens all 26 vanilla crates.</summary>
    internal void OpenLegacyCrate(int index) => TryOpenCrate(index);

    internal bool TryOpenCrate(int index)
    {
        if (index < 0 || index >= Inventory.Main.Length) return false;
        string? id = Inventory.Main[index].ItemId;
        if (string.IsNullOrEmpty(id) || !FishingCrateLoot.IsFishingCrate(id)) return false;
        if (_main?.Network?.IsClient == true)
            return _main.Network.RequestCrateOpen(index, id);

        Inventory.RemoveItem(index, 1);
        var drops = FishingCrateLoot.Open(id, NextCrateRoll);
        GrantCrateDrops(drops);
        SoundManager.PlayCoins();
        return true;
    }

    /// <summary>Apply host-authoritative crate loot on a client after server verification.</summary>
    internal bool ApplyRemoteCrateOpen(int index, string crateItemId, IReadOnlyList<(string ItemId, int Amount)> drops)
    {
        if (index < 0 || index >= Inventory.Main.Length) return false;
        var slot = Inventory.Main[index];
        if (slot.IsEmpty || slot.ItemId != crateItemId || !FishingCrateLoot.IsFishingCrate(crateItemId))
            return false;
        Inventory.RemoveItem(index, 1);
        GrantCrateDrops(drops);
        SoundManager.PlayCoins();
        return true;
    }

    private void GrantCrateDrops(IReadOnlyList<(string ItemId, int Amount)> drops)
    {
        foreach (var (itemId, amount) in drops)
        {
            if (amount <= 0 || string.IsNullOrEmpty(itemId)) continue;
            int left = Inventory.AddItem(itemId, amount);
            if (left > 0) SpawnCrateOverflowDrop(itemId, left);
        }
    }

    internal void ReturnCrateToInventory(string crateItemId)
    {
        if (string.IsNullOrEmpty(crateItemId) || !FishingCrateLoot.IsFishingCrate(crateItemId)) return;
        int left = Inventory.AddItem(crateItemId, 1);
        if (left > 0) SpawnCrateOverflowDrop(crateItemId, left);
    }

    private void SpawnCrateOverflowDrop(string itemId, int amount)
    {
        if (_main == null || amount <= 0) return;
        if (_main.Network?.IsClient == true)
        {
            var scene = _main.SpawnManager?.DroppedItemScene;
            if (scene != null)
            {
                var localDrop = scene.Instantiate<DroppedItem>();
                localDrop.ItemId = itemId;
                localDrop.Amount = amount;
                localDrop.Target = this;
                _main.Entities.AddChild(localDrop);
                localDrop.GlobalPosition = GlobalPosition;
                return;
            }
        }
        _main.SpawnManager?.SpawnDroppedItem(itemId, amount, GlobalPosition);
    }

    private PlacedHouseItem? TargetCrate(float distance)
    {
        var from = _camera3D.GlobalPosition;
        var end = from - _camera3D.GlobalBasis.Z * distance;
        PlacedHouseItem? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("fishing_crates"))
        {
            if (node is not PlacedHouseItem crate || crate.GetParent() != _main || crate.IsQueuedForDeletion()) continue;
            var bounds = crate.CrateBounds;
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = crate;
        }
        return closest;
    }

    private PlacedMoonBossTrophy? TargetRelic(Vector3 from, Vector3 end)
    {
        if (_main?.GetTree() == null) return null;
        PlacedMoonBossTrophy? closest = null;
        float best = float.PositiveInfinity;
        foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
        {
            if (node is not PlacedMoonBossTrophy relic || !relic.IsRelic || relic.IsQueuedForDeletion() ||
                relic.GetParent() != _main) continue;
            var bounds = new Aabb(relic.GlobalPosition + Vector3.Up * 0.15f - Vector3.One * 0.45f,
                new Vector3(0.9f, 1.25f, 0.9f));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(bounds.GetCenter());
            if (distance >= best) continue;
            best = distance;
            closest = relic;
        }
        return closest;
    }

    private PlacedHouseItem? TargetDoor(Vector3 from, Vector3 end)
    {
        PlacedHouseItem? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("placed_doors"))
        {
            if (node is not PlacedHouseItem door || door.GetParent() != _main || door.IsQueuedForDeletion()) continue;
            var bounds = door.DoorBounds;
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = door;
        }
        return closest;
    }

    private OceanCoralNode? TargetOceanCoral(Vector3 from, Vector3 end)
    {
        var tree = GetTree();
        if (tree == null) return null;
        OceanCoralNode? closest = null;
        float best = float.PositiveInfinity;
        foreach (Node node in tree.GetNodesInGroup(OceanCoralNode.GroupName))
        {
            if (node is not OceanCoralNode coral || coral.GetParent() != _main || coral.IsQueuedForDeletion()) continue;
            var bounds = coral.InteractionBounds;
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = coral;
        }
        return closest;
    }

    /// <summary>Nearest visible wiring mechanism intersected by the camera mining ray.</summary>
    private WiringSystem.WiredDevice? TargetWiringDevice(Vector3 from, Vector3 end)
    {
        if (_main?.Wiring == null || _main.Terrain == null) return null;
        WiringSystem.WiredDevice? closest = null;
        float best = float.PositiveInfinity;
        foreach (var dev in _main.Wiring.Devices)
        {
            if (dev.Disabled) continue;
            Vector3 center = _main.Terrain.ToGlobal((Vector3)dev.VoxelPos + Vector3.One * 0.5f);
            var bounds = new Aabb(center - Vector3.One * 0.3f, Vector3.One * 0.6f);
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(center);
            if (d >= best) continue;
            best = d;
            closest = dev;
        }
        return closest;
    }

    private PlacedTorch? TargetPlacedTorch(Vector3 from, Vector3 end)
    {
        if (_main == null) return null;
        PlacedTorch? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("placed_torch"))
        {
            if (node is not PlacedTorch torch || torch.GetParent() != _main || torch.IsQueuedForDeletion())
                continue;
            Vector3 center = torch.GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.5f);
            var bounds = new Aabb(
                center - new Vector3(0.25f, 0.28f, 0.25f),
                new Vector3(0.50f, 0.56f, 0.50f));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(center);
            if (d >= best) continue;
            best = d;
            closest = torch;
        }
        return closest;
    }

    private bool TryMineFurniture(float distance)
    {
        var from = _camera3D.GlobalPosition;
        var end = from - _camera3D.GlobalBasis.Z * distance;
        if (TargetWiringDevice(from, end) is { } device)
        {
            // A mechanism occupies the aimed tile even while its HitTile damage is still
            // accumulating or when pick power is insufficient, so do not mine terrain behind it.
            TryBreakWiringDeviceAt(device.VoxelPos, Inventory.SelectedItem?.ItemId);
            return true;
        }
        if (TargetOceanCoral(from, end) is { } oceanCoral)
        {
            oceanCoral.Harvest(_main!);
            return true;
        }
        var targetedTorch = TargetPlacedTorch(from, end);
        float torchDistSq = targetedTorch != null
            ? from.DistanceSquaredTo(targetedTorch.GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.5f))
            : float.PositiveInfinity;
        PlacedHouseItem? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("hanging_banners"))
        {
            if (node is not PlacedHouseItem banner || banner.GetParent() != _main || banner.IsQueuedForDeletion()) continue;
            var top = _main.Terrain.ToGlobal((Vector3)banner.VoxelPos + Vector3.Up);
            var bounds = new Aabb(top + Vector3.Down * (3 * Constants.BlockSize),
                new Vector3(Constants.BlockSize, banner.GlobalPosition.Y - top.Y + 3 * Constants.BlockSize, Constants.BlockSize));
            if (!bounds.IntersectsSegment(from, end)) continue;
            float d = from.DistanceSquaredTo(bounds.GetCenter());
            if (d >= best) continue;
            best = d;
            closest = banner;
        }
        var box = TargetCrate(distance);
        var storage = TargetStorage(from, end);
        if (TargetRelic(from, end) is { } relic)
        {
            TryMinePlacedRelic(relic, Inventory.SelectedItem?.ItemId);
            return true;
        }
        PlacedStation? station = TargetPlacedStation(from, end, ref best);
        var floor = PlacedHouseItem.TargetFloorModel(_main, from, end, best);
        if (floor != null) best = from.DistanceSquaredTo(floor.ModelBounds.GetCenter());
        var statue = PlacedHouseItem.TargetSmallDecor(_main, from, end, best);
        if (statue != null) best = from.DistanceSquaredTo(statue.GlobalPosition);
        PlacedPylon? pylon = TargetPylon(from, end, ref best);
        var eterniaStand = TargetEterniaStand(from, end, ref best);
        var door = TargetDoor(from, end);
        if (targetedTorch != null && torchDistSq < best &&
            (box == null || torchDistSq < from.DistanceSquaredTo(box.CrateBounds.GetCenter())) &&
            (storage == null || torchDistSq < from.DistanceSquaredTo(storage.Bounds.GetCenter())) &&
            (door == null || torchDistSq < from.DistanceSquaredTo(door.DoorBounds.GetCenter())))
        {
            targetedTorch.BreakAndDrop(_main);
            return true;
        }
        if (door != null)
        {
            float d = from.DistanceSquaredTo(door.DoorBounds.GetCenter());
            if (d < best && (box == null || d < from.DistanceSquaredTo(box.CrateBounds.GetCenter())) &&
                (storage == null || d < from.DistanceSquaredTo(storage.Bounds.GetCenter())))
            {
                TryMinePlacedDoor(door, Inventory.SelectedItem?.ItemId);
                return true;
            }
        }
        if (storage != null && from.DistanceSquaredTo(storage.Bounds.GetCenter()) < best &&
            (box == null || from.DistanceSquaredTo(storage.Bounds.GetCenter()) < from.DistanceSquaredTo(box.CrateBounds.GetCenter())))
        {
            TryMinePlacedChest(storage, Inventory.SelectedItem?.ItemId);
            return true; // Occupied chests also block the mining ray.
        }
        if (box != null && from.DistanceSquaredTo(box.CrateBounds.GetCenter()) < best)
        {
            // A placed object occupies the aimed tile; never fall through to terrain behind
            // when the current tool cannot damage or remove it.
            MinePlaceable(box, Inventory.SelectedItem?.ItemId, crate: true);
            return true;
        }
        else if (statue != null && (floor == null ||
            from.DistanceSquaredTo(statue.GlobalPosition) <= from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            MineFurniture(statue, Inventory.SelectedItem?.ItemId, smallDecor: true);
            return true;
        }
        else if (station != null && (floor == null ||
            from.DistanceSquaredTo(station.MiningBounds(_main!).GetCenter()) <=
            from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            if (!TryMinePlacedStation(station, Inventory.SelectedItem?.ItemId)) return true;
        }
        else if (pylon != null && (floor == null ||
            from.DistanceSquaredTo(pylon.GlobalPosition + Vector3.Up * 0.75f) <=
            from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            TryMinePlacedPylon(pylon, Inventory.SelectedItem?.ItemId);
            return true;
        }
        else if (eterniaStand != null && (floor == null ||
            from.DistanceSquaredTo(eterniaStand.GlobalPosition + Vector3.Up * 1.1f) <=
            from.DistanceSquaredTo(floor.ModelBounds.GetCenter())))
        {
            TryMinePlacedEterniaStand(eterniaStand, Inventory.SelectedItem?.ItemId);
            return true;
        }
        else if (floor != null)
        {
            MineFurniture(floor, Inventory.SelectedItem?.ItemId, smallDecor: false);
            return true;
        }
        else
        {
            if (closest == null)
                return false;
            MinePlaceable(closest, Inventory.SelectedItem?.ItemId, crate: false);
            return true;
        }
        SoundManager.Play("Dig_1", -5f);
        return true;
    }

    /// <summary>Find a Demon/Crimson Altar station in hammer reach in front of the camera.</summary>
    public PlacedStation? FindTargetedDemonAltar(float maxDistance = 5.5f)
    {
        var tree = GetTree();
        if (tree == null) return null;
        Vector3 origin = _camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up;
        Vector3 forward = _camera3D != null ? -_camera3D.GlobalBasis.Z.Normalized() : -GlobalBasis.Z;
        PlacedStation? best = null;
        float bestScore = float.MaxValue;
        foreach (var node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is not PlacedStation st || !GodotObject.IsInstanceValid(st) ||
                !PlacedStation.IsAltarStation(st.StationId))
                continue;
            Vector3 center = st.GlobalPosition + Vector3.Up * 0.75f;
            Vector3 to = center - origin;
            float dist = to.Length();
            if (dist > maxDistance) continue;
            float dot = dist > 0.001f ? to.Normalized().Dot(forward) : 1f;
            if (dot < 0.25f && dist > 1.4f) continue;
            float score = dist * (1.6f - dot);
            if (score < bestScore)
            {
                bestScore = score;
                best = st;
            }
        }
        return best;
    }

    public PlacedStation? FindDemonAltarAt(Vector3I voxelPos)
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (var node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st) &&
                PlacedStation.IsAltarStation(st.StationId) && st.VoxelPos == voxelPos)
                return st;
        }
        return null;
    }

    private bool TryHammerTargetedAltar(string toolId)
    {
        if (_main == null) return false;
        var altar = FindTargetedDemonAltar();
        if (altar == null) return false;
        // Swinging at an altar targets that altar even when the Hardmode/hammer gate
        // rejects the hit; never fall through and hammer a wall or block behind it.
        HammerAltarNetworkAware(altar, toolId);
        return true;
    }

    private bool HammerAltarStation(PlacedStation altar, string? toolIdOverride = null)
    {
        string? toolId = toolIdOverride ?? Inventory.SelectedItem?.ItemId;
        if (_main == null || string.IsNullOrEmpty(toolId)) return false;
        return HammerAltarNetworkAware(altar, toolId);
    }

    private bool HammerAltarNetworkAware(PlacedStation altar, string toolId)
    {
        if (_main == null) return false;
        if (_main.Network is { SessionActive: true, IsClient: true })
            return _main.Network.RequestAltarHammer(altar.VoxelPos, toolId);
        return _main.HammerDemonAltar(altar, this, toolId);
    }

    /// <summary>Progressive Terraria-style tool strike with pickaxe power gating and 3D crack feedback.</summary>
    /// <summary>
    /// Vanilla tile 135/137/411/etc wiring mechanism mining: pick damage uses the device's
    /// vanilla TileID rules and accumulates in a separate HitTile state (TTL 60 + strike
    /// decay). The mechanism is removed and drops its matching item only when damage reaches
    /// 100. Tile 137 styles 1..4 keep their 210 pick-power gate. Natural Jungle Temple traps
    /// are marked harvested so they never respawn.
    /// </summary>
    private bool TryBreakWiringDeviceAt(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Wiring == null || _main.Terrain == null || _main.MiningSystem == null ||
            _main.Network?.IsClient == true)
            return false;
        int pickPower = MiningSystem.GetPickaxePower(toolId);
        if (pickPower <= 0) return false;
        string wiredType = _main.Wiring.GetDeviceTypeAt(voxelPos);
        if (string.IsNullOrEmpty(wiredType)) return false;
        bool hit = _main.MiningSystem.StrikeWiringDevice(
            _main.Terrain, voxelPos, wiredType, pickPower, out bool broke, out _);
        if (!hit || !broke) return false;
        string removed = _main.Wiring.RemoveDeviceAt(voxelPos);
        if (string.IsNullOrEmpty(removed)) return false;
        _main.MiningSystem.ClearDeviceDamage(voxelPos);
        if (Main.IsTempleTrapSite(voxelPos) || Main.IsDetonatorSite(voxelPos))
            _main.Persistence?.MarkWiringDeviceHarvested(voxelPos);
        string dropId = MiningSystem.DropItemIdForWiringDevice(removed);
        Vector3 dropPos = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SpawnWorldDrop(dropId, 1, dropPos);
        SoundManager.PlayDig(dropId, dropPos);
        // Vanilla WorldGen.KillTile tile 419: breaking a logic gate lamp pokes the gate below.
        if (MiningKillTileRules.IsLogicGateLampType(removed))
            _main.Wiring.PokeLogicGateAfterLampRemoved(voxelPos);
        // Host mirrors the authoritative topology snapshot to connected clients.
        _main.Network?.NotifyHostWiringStateChanged();
        return true;
    }

    public bool HitVoxelWithTool(Vector3I voxelPos, string toolId)
    {
        if (_main?.Terrain == null || _main.MiningSystem == null) return false;
        ToolStats stats = VanillaToolStats.Get(toolId);
        if (_main.Wiring != null && stats.Hammer > 0 && stats.Pick <= 0 &&
            HammerRotationRules.IsRotatableDevice(_main.Wiring.GetDeviceTypeAt(voxelPos)))
            return TryHammerWiringDevice(voxelPos, toolId);
        if (_main.Wiring != null && stats.Pick > 0 &&
            !string.IsNullOrEmpty(_main.Wiring.GetDeviceTypeAt(voxelPos)))
            return TryBreakWiringDeviceAt(voxelPos, toolId);
        if (stats.Pick > 0 && _main.OceanCoralAt(voxelPos) is { } coral)
            return coral.Harvest(_main);
        if (PlacedHouseItem.DoorAt(_main, voxelPos) is { } door)
            return stats.Pick > 0 && TryMinePlacedDoor(door, toolId);
        if (stats.Pick > 0 && FloorRelicAt(voxelPos) is { } relic &&
            TryMinePlacedRelic(relic, toolId))
            return true;
        if (stats.Pick > 0 && PylonAt(voxelPos) is { } pylon)
            return TryMinePlacedPylon(pylon, toolId);
        if (stats.Pick > 0 && FindEterniaStandAt(voxelPos) is { } eterniaStandAt)
            return TryMinePlacedEterniaStand(eterniaStandAt, toolId);
        if (stats.Hammer > 0 && FindDemonAltarAt(voxelPos) is { } altarStation)
            return HammerAltarStation(altarStation, toolId);
        // LihzahrdAltar station (tile 237): pickaxe mining requires 210 pick power
        // (Vanilla Player.GetPickaxeDamage tile 226/237 gate) and returns the altar item.
        if (FindStationAt(voxelPos, "LihzahrdAltar") is { } lihzahrdAltar)
            return TryTakeLihzahrdAltarStation(lihzahrdAltar, stats);
        if (FindStationAt(voxelPos) is { } placedStation &&
            PlacedStation.IsPickMineableStation(placedStation.StationId))
            return TryMinePlacedStation(placedStation, toolId);
        // Hanging banners occupy a single cell column; prioritize their exact cells over
        // an overlapping floor-model footprint left by independent world-site generation.
        if (stats.Pick > 0 && PlacedHouseItem.BannerAt(_main, voxelPos) is { } flag)
            return TryMinePlacedBanner(flag, toolId);
        if (PlacedHouseItem.FloorAt(_main, voxelPos) is { } floor)
        {
            // Vanilla hammer pound on tile 470 calls TEDisplayDoll.TryChangePose.
            if (floor.IsDisplayDollFurniture && stats.Hammer > 0 && stats.Pick <= 0)
            {
                if (!floor.ChangeDisplayDollPose()) return false;
                SoundManager.Play("Dig_1", -5f);
                return true;
            }
            if (MiningSystem.IsHammerOnlyFurniture(floor.FurnitureId))
                return TryHammerPlacedFloorFurniture(floor, toolId);
            if (stats.Pick <= 0) return false;
            FloorFurnitureMiningOutcome outcome = MineFurniture(floor, toolId, smallDecor: false);
            return outcome is FloorFurnitureMiningOutcome.InProgress or
                FloorFurnitureMiningOutcome.Removed;
        }
        if (stats.Pick > 0 && PlacedHouseItem.SmallDecorAt(_main, voxelPos) is { } statue)
        {
            FloorFurnitureMiningOutcome outcome = MineFurniture(statue, toolId, smallDecor: true);
            return outcome is FloorFurnitureMiningOutcome.InProgress or
                FloorFurnitureMiningOutcome.Removed;
        }
        if (PlacedChest.At(_main, voxelPos) is { } chest)
            return stats.Pick > 0 && TryMinePlacedChest(chest, toolId);
        if (stats.Pick > 0 && PlacedHouseItem.CrateAt(_main, voxelPos) is { } crate)
            return TryMinePlacedCrate(crate, toolId);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;

        int modelId = (int)tool.GetVoxel(voxelPos);
        if (modelId == 0) return false;
        string blockId = Blocks.Id(modelId);
        if (blockId == "Air") return false;

        // Vanilla tile 231 Larva is in Main.tileCut: a pickaxe removes it in one hit and
        // Queen Bee spawns from the hive larva stand.
        if (blockId == "Larva")
        {
            if (stats.Pick <= 0) return false;
            Vector3 larvaCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
            RemoveTerrainCell(tool, voxelPos);
            SoundManager.PlayTileImpact(231, true, larvaCenter);
            MiningDust.Spawn(_main, larvaCenter, 231, true, blockId);
            _main.SpawnManager?.SpawnBossNearPlayer("QueenBee");
            return true;
        }

        if (Blocks.IsSaplingModel(modelId))
            return CutSaplingAt(tool, voxelPos);
        if (Blocks.IsCuttableModel(modelId))
            return CutPlant(tool, voxelPos);

        int tileId = Blocks.TileId(blockId);
        bool isTreeTrunk = Blocks.IsTreeTrunk(blockId);
        // Vanilla Main.tileAxe targets (tree trunks/cacti and other axe tiles): only axes
        // damage them; picks/hammers cannot mine them. Hammer pounding still applies when
        // holding a hammer without an axe (e.g. WoodenHammer on a CactusBlock).
        if (isTreeTrunk || MiningSystem.IsAxeTile(tileId))
        {
            if (stats.Axe > 0)
            {
                bool broke = _main.MiningSystem.StrikeAxe(_main.Terrain, voxelPos, blockId, toolId, out _);
                if (!broke)
                {
                    if (isTreeTrunk) TryShakeTree(tool, voxelPos);
                    return false;
                }
                if (isTreeTrunk)
                    return ChopTreeFrom(tool, voxelPos);
                RemoveTerrainCell(tool, voxelPos);
                string? axeDrop = Blocks.DropItemId(blockId);
                if (!string.IsNullOrEmpty(axeDrop))
                    SpawnTileDrop(axeDrop, 1, voxelPos);
                return true;
            }
            if (stats.Hammer > 0 && stats.Pick == 0)
                return HammerVoxelAtWithTool(voxelPos, toolId);
            return false;
        }

        // Vanilla Main.tileHammer targets (altars/orbs) are hammered, never picked.
        if (MiningSystem.IsHammerTile(tileId))
        {
            if (stats.Hammer > 0)
                return HammerVoxelAtWithTool(voxelPos, toolId);
            return false;
        }

        if (stats.Pick <= 0)
        {
            if (stats.Hammer > 0)
                return HammerVoxelAtWithTool(voxelPos, toolId);
            return false;
        }

        bool picked = _main.MiningSystem.StrikeBlock(
            _main.Terrain, voxelPos, blockId, toolId, out _, out string? transformedBlockId);
        if (!picked)
        {
            if (!string.IsNullOrEmpty(transformedBlockId))
                ApplyPickKillTransform(tool, voxelPos, modelId, transformedBlockId);
            return false;
        }

        RemoveTerrainCell(tool, voxelPos);
        HandleMinedBlockDropsAndSpecials(tool, voxelPos, blockId);
        if (Blocks.IsCrackedDungeonBrick(blockId))
            TriggerCrackedBrickCascade(tool, voxelPos, Blocks.TileId(blockId));
        return true;
    }

    /// <summary>
    /// Apply vanilla KillTile(fail:true) grass/moss block conversion (Grass->Dirt,
    /// JungleGrass/MushroomGrass->Mud, AshGrass->AshBlock) preserving hammer shape when
    /// available and refreshing supports/plants above the transformed cell.
    /// </summary>
    private void ApplyPickKillTransform(VoxelTool tool, Vector3I voxelPos, int oldModel, string transformedBlockId)
    {
        int shape = Blocks.ShapeOf(oldModel);
        int newModel = Blocks.Model(transformedBlockId, shape);
        if (newModel <= 0) newModel = Blocks.Model(transformedBlockId);
        if (newModel <= 0) return;
        tool.SetVoxel(voxelPos, (ulong)newModel);
        PlacedHouseItem.SupportChanged(_main, voxelPos, newModel);
        PlacedHouseItem.CrateSupportChanged(_main, voxelPos);
        PlacedHouseItem.FloorSupportChanged(_main, voxelPos);
        _main?.Persistence?.RecordVoxelEdit(voxelPos, newModel);
        _main?.Network?.NotifyLocalVoxelEdit(voxelPos, newModel);
        _main?.MossSystem?.NotifyBlockChanged(voxelPos, newModel);
        CascadeUnsupportedAbove(tool, voxelPos);
    }

    /// <summary>Test-only spawner for a LihzahrdAltar crafting station at a voxel cell.</summary>
    public PlacedStation AddLihzahrdAltarStationForTest(Vector3I voxelPos)
    {
        var station = new PlacedStation
        {
            StationId = "LihzahrdAltar",
            VoxelPos = voxelPos,
            Position = _main!.Terrain != null
                ? _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f))
                : Vector3.Zero,
        };
        _main.AddChild(station);
        return station;
    }

    /// <summary>Find a host/local PlacedStation at a voxel cell, optionally matching StationId.</summary>
    private PlacedStation? FindStationAt(Vector3I voxelPos, string? stationId = null)
    {
        if (_main == null) return null;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation station && GodotObject.IsInstanceValid(station) &&
                !station.IsQueuedForDeletion() && station.GetParent() == _main &&
                station.VoxelPos == voxelPos &&
                (stationId == null || station.StationId == stationId))
                return station;
        }
        return null;
    }

    /// <summary>
    /// Vanilla tile 237 LihzahrdAltar mining: requires pick power 210 and returns the
    /// LihzahrdAltar item. Host-authoritative when networked; clients request removal.
    /// </summary>
    private bool TryTakeLihzahrdAltarStation(PlacedStation station, ToolStats stats)
    {
        if (_main == null) return false;
        if (stats.Pick <= 0) return false;
        if (MiningSystem.GetPickaxeDamage(237, stats.Pick, MiningSystem.MiningHitContext.ForVoxel(station.VoxelPos)) <= 0)
            return false;
        var net = _main.Network;
        if (net is { SessionActive: true, IsClient: true })
            return net.RequestStationRemove(station.VoxelPos, station.StationId);
        Vector3 center = _main.Terrain != null
            ? _main.Terrain.ToGlobal((Vector3)station.VoxelPos + Vector3.One * 0.5f)
            : station.GlobalPosition;
        _main.MiningSystem?.ClearStationDamage(station.VoxelPos, station.StationId);
        station.RemoveFromGroup("placed_station");
        station.QueueFree();
        if (net is { SessionActive: true, IsHosting: true })
            net.NotifyHostStationRemoved(station.VoxelPos, station.StationId);
        SpawnWorldDrop("LihzahrdAltar", 1, center);
        SoundManager.PlayTileImpact(237, true, center);
        MiningDust.Spawn(_main, center, 237, true);
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile cracked dungeon brick cascade (tiles 481..483): each
    /// broken cracked brick rolls its 6 face neighbours; upward neighbour uses 1/3 chance
    /// (vanilla num16 /= 2 for y-1) and the other 5 use 1/6. 2D 8-neighbourhood maps to
    /// the 3D 6 face neighbours. Chain-broken bricks are removed with no item drops
    /// (vanilla KillTile(..., noItem:true)) and each applies sound/dust and persistence.
    /// Every removed cracked brick spawns its vanilla projectile 736..738 debris entity.
    /// </summary>
    private void TriggerCrackedBrickCascade(VoxelTool tool, Vector3I origin, int originTileId)
    {
        if (_main == null) return;
        var debris = FallingBlockSystem.Ensure(_main);
        debris.SpawnCrackedBrickDebris(origin, originTileId);
        var queue = new Queue<Vector3I>();
        queue.Enqueue(origin);
        int removed = 0;
        const int maxCascade = 512;
        Vector3I[] dirs =
        [
            Vector3I.Up, Vector3I.Down, Vector3I.Left, Vector3I.Right,
            Vector3I.Forward, Vector3I.Back,
        ];
        while (queue.Count > 0 && removed < maxCascade)
        {
            Vector3I cur = queue.Dequeue();
            foreach (Vector3I dir in dirs)
            {
                if (removed >= maxCascade) break;
                Vector3I next = cur + dir;
                int model = (int)tool.GetVoxel(next);
                if (model <= 0) continue;
                string id = Blocks.Id(model);
                if (!Blocks.IsCrackedDungeonBrick(id)) continue;
                bool up = dir == Vector3I.Up;
                bool breaks;
                if (CrackedBrickCascadeRollOverrideForTest >= 0)
                    breaks = CrackedBrickCascadeRollOverrideForTest == 0;
                else
                    breaks = GD.RandRange(0, up ? 2 : 5) == 0;
                if (!breaks) continue;

                int tileId = Blocks.TileId(id);
                Vector3I worldCenter = next;
                RemoveTerrainCell(tool, next);
                debris.SpawnCrackedBrickDebris(next, tileId);
                Vector3 center = _main.Terrain.ToGlobal((Vector3)worldCenter + Vector3.One * 0.5f);
                SoundManager.PlayTileImpact(tileId, true, center);
                MiningDust.Spawn(_main, center, tileId, true, id);
                queue.Enqueue(next);
                removed++;
            }
        }
    }

    /// <summary>
    /// Vanilla Projectile.Kill for debris 736..738: when a debris projectile dies with a
    /// cracked dungeon brick directly below it, Mob.rand.Next(2)==0 breaks that brick via
    /// WorldGen.KillTile (default noItem:false, so its item drops in the world). This runs
    /// the same cascade/debris path as direct mining.
    /// </summary>
    public bool BreakCrackedBrickFromDebris(Vector3I cell)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (!Blocks.IsCrackedDungeonBrick(blockId)) return false;
        int tileId = Blocks.TileId(blockId);
        Vector3 center = _main.Terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
        RemoveTerrainCell(tool, cell);
        string? dropId = Blocks.DropItemId(blockId);
        if (!string.IsNullOrEmpty(dropId))
            _main.SpawnManager?.SpawnDroppedItem(dropId, 1, center);
        SoundManager.PlayTileImpact(tileId, true, center);
        MiningDust.Spawn(_main, center, tileId, true, blockId);
        TriggerCrackedBrickCascade(tool, cell, tileId);
        return true;
    }

    /// <summary>
    /// Cascade plant/vine/cactus support when the supporting block below changes or is
    /// removed. Cutout plants use Vanilla PlantCheck/CheckVines-style support validity;
    /// CactusBlock columns collapse when their sand/cactus support disappears. Existing
    /// plant/sickle/Abigail/Vines drop rules in CutPlant are reused unchanged.
    /// </summary>
    private void CascadeUnsupportedAbove(VoxelTool tool, Vector3I changedCell)
    {
        if (_supportCascadeActive || _main?.Terrain == null) return;
        _supportCascadeActive = true;
        try
        {
            Vector3I cell = changedCell + Vector3I.Up;
            int guard = 0;
            while (guard++ < 256)
            {
                int model = (int)tool.GetVoxel(cell);
                if (model <= 0) break;
                string blockId = Blocks.Id(model);
                if (Blocks.IsSaplingModel(model))
                {
                    if (!IsSaplingSupportValid(tool, cell, model))
                        CutSaplingAt(tool, cell);
                    break;
                }
                if (Blocks.RequiresPlantSupport(blockId))
                {
                    int supportModel = (int)tool.GetVoxel(cell + Vector3I.Down);
                    string supportId = supportModel <= 0 ? string.Empty : Blocks.Id(supportModel);
                    bool supported = Blocks.IsHerbModel(model)
                        ? PlacedHouseItem.IsHerbPlanterOrPotAt(_main, changedCell) ||
                          Blocks.IsValidPlantSupport(blockId, supportId, supportModel)
                        : Blocks.IsValidPlantSupport(blockId, supportId, supportModel);
                    if (!supported)
                    {
                        CutPlant(tool, cell);
                        cell += Vector3I.Up;
                        continue;
                    }
                }
                break;
            }
            // Cactus column collapse: bottom cactus requires sand family below (vanilla
            // CheckCactus); removing support collapses the vertical stack.
            Vector3I cactusCell = changedCell + Vector3I.Up;
            while (guard++ < 512)
            {
                int model = (int)tool.GetVoxel(cactusCell);
                if (model <= 0) break;
                string blockId = Blocks.Id(model);
                if (blockId == "CactusBlock")
                {
                    int belowModel = (int)tool.GetVoxel(cactusCell + Vector3I.Down);
                    string belowId = belowModel <= 0 ? string.Empty : Blocks.Id(belowModel);
                    bool supported = belowId is "Sand" or "EbonsandBlock" or "CrimsandBlock" or
                        "Pearlsand" or "CactusBlock";
                    if (!supported)
                    {
                        RemoveTerrainCell(tool, cactusCell);
                        Vector3 center = _main.Terrain.ToGlobal((Vector3)cactusCell + Vector3.One * 0.5f);
                        SoundManager.PlayTileImpact(80, true, center);
                        MiningDust.Spawn(_main, center, 80, true, "CactusBlock");
                        SpawnWorldDrop("Cactus", 1, center);
                        cactusCell += Vector3I.Up;
                        continue;
                    }
                }
                break;
            }
        }
        finally
        {
            _supportCascadeActive = false;
        }
        FallingBlockSystem.Ensure(_main).NotifyTerrainChanged(tool, changedCell);
    }

    /// <summary>
    /// Vanilla ItemID 4711 Gravedigger's Shovel special tool action (Player.UseShovel):
    /// loops a 3x3 area around the aimed tile and runs DamageTileWithShovel on each cell.
    /// 3D mapping: the 3x3 plane is perpendicular to the aimed voxel face normal (vanilla
    /// 2D x/y becomes the world-facing face plane).
    /// </summary>
    private bool TryUseGravediggerShovel()
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        int shovelBoost = ItemTileBoost(MiningSystem.GravediggerShovelId);
        using var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(shovelBoost));
        if (hit == null || !IsInTileInteractionRange(hit.Position, shovelBoost)) return false;
        Vector3I normal = hit.PreviousPosition - hit.Position;
        Vector3I axisA;
        Vector3I axisB;
        if (normal.X != 0)
        {
            axisA = Vector3I.Up;
            axisB = new Vector3I(0, 0, 1);
        }
        else if (normal.Y != 0)
        {
            axisA = Vector3I.Right;
            axisB = new Vector3I(0, 0, 1);
        }
        else
        {
            axisA = Vector3I.Right;
            axisB = Vector3I.Up;
        }
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        bool any = false;
        for (int a = -1; a <= 1; a++)
        {
            for (int b = -1; b <= 1; b++)
            {
                Vector3I cell = hit.Position + axisA * a + axisB * b;
                if (DigShovelCell(tool, cell)) any = true;
            }
        }
        return any;
    }

    /// <summary>Vanilla Player.DamageTileWithShovel for one voxel cell.</summary>
    private bool DigShovelCell(VoxelTool tool, Vector3I cell)
    {
        if (_main?.Terrain == null || _main.MiningSystem == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (model <= 0) return false;
        string blockId = Blocks.Id(model);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        int tileId = Blocks.TileId(blockId);
        if (!MiningSystem.CanBeDugByShovel(tileId)) return false;

        // UseShovel: Grass/JungleGrass/MushroomGrass/AshGrass first get PickTile(x,y,100)
        // to strip the grass layer to its base block, then the normal PickTile(x,y,30).
        if (MiningSystem.IsShovelGrassTile(tileId))
        {
            bool stripped = _main.MiningSystem.StrikeBlockWithPickPower(
                _main.Terrain, cell, blockId, MiningSystem.GravediggerShovelId, 100,
                out _, out string? strippedBlockId);
            if (!stripped && !string.IsNullOrEmpty(strippedBlockId))
            {
                ApplyPickKillTransform(tool, cell, model, strippedBlockId);
                model = (int)tool.GetVoxel(cell);
                if (model <= 0) return true;
                blockId = Blocks.Id(model);
                tileId = Blocks.TileId(blockId);
                if (!MiningSystem.CanBeDugByShovel(tileId)) return true;
            }
            else if (stripped)
            {
                RemoveTerrainCell(tool, cell);
                HandleMinedBlockDropsAndSpecials(tool, cell, blockId);
                return true;
            }
            else
            {
                return true;
            }
        }

        bool picked = _main.MiningSystem.StrikeBlockWithPickPower(
            _main.Terrain, cell, blockId, MiningSystem.GravediggerShovelId,
            MiningSystem.GravediggerShovelPickPower, out _, out string? transformedBlockId);
        if (!picked)
        {
            if (!string.IsNullOrEmpty(transformedBlockId))
                ApplyPickKillTransform(tool, cell, model, transformedBlockId);
            return true;
        }
        RemoveTerrainCell(tool, cell);
        HandleMinedBlockDropsAndSpecials(tool, cell, blockId);
        if (Blocks.IsCrackedDungeonBrick(blockId))
            TriggerCrackedBrickCascade(tool, cell, tileId);
        return true;
    }

    /// <summary>
    /// Vanilla hammer pound: full block -> half block -> four slopes -> full block, choosing
    /// slope orientation from left/right and ceiling support like Player.ItemCheck_UseMiningTools.
    /// </summary>
    public bool HammerVoxelAt(Vector3I voxelPos) =>
        HammerVoxelAtWithTool(voxelPos, Inventory.SelectedItem?.ItemId);

    private bool HammerVoxelAtWithTool(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Terrain == null || PlacedChest.At(_main, voxelPos + Vector3I.Up) != null) return false;
        if (MiningSystem.GetHammerPower(toolId) <= 0) return false;
        if (TryHammerWiringDevice(voxelPos, toolId)) return true;
        if (FindDemonAltarAt(voxelPos) is { } altar)
            return HammerAltarStation(altar, toolId);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation table && GodotObject.IsInstanceValid(table) &&
                table.VoxelPos == voxelPos && table.StationId is "WarTable" or "WarTableBanner")
            {
                var stationNet = _main.Network;
                if (stationNet is { SessionActive: true, IsClient: true })
                    return stationNet.RequestStationRemove(voxelPos, table.StationId);
                _main.MiningSystem?.ClearStationDamage(table.VoxelPos, table.StationId);
                table.RemoveFromGroup("placed_station");
                table.QueueFree();
                if (stationNet is { SessionActive: true, IsHosting: true })
                    stationNet.NotifyHostStationRemoved(voxelPos, table.StationId);
                SpawnTileDrop(table.StationId, 1, voxelPos);
                SoundManager.Play("Menu_Tick", -4f, 0.04f);
                return true;
            }
        }
        int modelId = (int)tool.GetVoxel(voxelPos);
        if (modelId <= 0) return false;
        string blockId = Blocks.Id(modelId);
        if (string.IsNullOrEmpty(blockId) || blockId == "Air") return false;
        if (Blocks.IsSaplingModel(modelId))
            return CutSaplingAt(tool, voxelPos);
        if (Blocks.IsCuttableModel(modelId))
            return CutPlant(tool, voxelPos);
        // Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile tile 314 branch:
        // hammering cycles the track through Minecart.FrameTrack(pound: true).
        if (BlockPalette.IsTrackBlock(blockId))
        {
            if (!MinecartTrackSystem.TryHammerFrameTrack(_main, tool, voxelPos, out bool trackChanged))
                return false;
            if (trackChanged)
                SoundManager.PlayDig(blockId, _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f));
            return true;
        }
        // Vanilla TryPoundingTile: locked doors directly above/below set damageAmount=0.
        if (PlacedHouseItem.DoorAt(_main, voxelPos + Vector3I.Up) is { IsDoorLocked: true } ||
            PlacedHouseItem.DoorAt(_main, voxelPos + Vector3I.Down) is { IsDoorLocked: true })
            return false;
        if (!MiningSystem.CanPoundTileAt(_main, tool, voxelPos, blockId))
            return false;
        int currentShape = Blocks.ShapeOf(modelId);
        int nextShape = Blocks.IsPlatformModel(modelId)
            ? NextPlatformShape(tool, voxelPos, currentShape)
            : NextHammerShape(tool, voxelPos, currentShape);
        if (nextShape == currentShape) return false;
        int nextModel = Blocks.Model(blockId, nextShape);
        if (nextModel <= 0) return false;

        // Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile calls
        // ClearMiningCacheAt(x, y, 1) before changing the tile shape, discarding any
        // HitTile partial damage/crack overlay on that cell.
        _main.MiningSystem?.ClearBlockDamage(voxelPos);
        tool.SetVoxel(voxelPos, (ulong)nextModel);
        PlacedHouseItem.SupportChanged(_main, voxelPos, nextModel);
        PlacedHouseItem.CrateSupportChanged(_main, voxelPos);
        PlacedHouseItem.FloorSupportChanged(_main, voxelPos);
        _main.Persistence?.RecordVoxelEdit(voxelPos, nextModel);
        _main.Network?.NotifyLocalVoxelEdit(voxelPos, nextModel);
        _main.MossSystem?.NotifyBlockChanged(voxelPos, nextModel);
        CascadeUnsupportedAbove(tool, voxelPos);
        SoundManager.PlayDig(blockId, _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f));
        return true;
    }

    /// <summary>
    /// Vanilla Player.ItemCheck_UseMiningTools_TryPoundingTile hammer rotation for wiring
    /// mechanisms (tile 137 traps, tile 424 wire pipe/junction box, tile 442 projectile
    /// pressure pad). Clients submit a host-authoritative rotate request; host/single-player
    /// applies the frame transition, clears mining damage and syncs connected peers.
    /// </summary>
    private bool TryHammerWiringDevice(Vector3I voxelPos, string? toolId)
    {
        if (_main?.Wiring == null || MiningSystem.GetHammerPower(toolId) <= 0) return false;
        string deviceType = _main.Wiring.GetDeviceTypeAt(voxelPos);
        if (!HammerRotationRules.IsRotatableDevice(deviceType)) return false;
        var net = _main.Network;
        if (net is { SessionActive: true, IsClient: true })
        {
            net.RequestWiringOperation("rotate", voxelPos, 0, string.Empty);
            return true;
        }
        if (!_main.Wiring.RotateDeviceWithHammer(voxelPos)) return false;
        // Vanilla clears the HitTile mining cache after the 100-point pound succeeds.
        _main.MiningSystem?.ClearDeviceDamage(voxelPos);
        _main.MiningSystem?.ClearBlockDamage(voxelPos);
        SoundManager.Play("Dig_1", -5f, 0.04f);
        return true;
    }

    /// <summary>Clear a terrain cell on behalf of FallingBlockSystem (full support/persistence effects).</summary>
    internal void RemoveTerrainCellForFalling(VoxelTool tool, Vector3I cell) => RemoveTerrainCell(tool, cell);

    /// <summary>Deterministic falling-block tick advance for tests.</summary>
    public void AdvanceFallingBlocksForTest(int ticks) =>
        FallingBlockSystem.Ensure(_main).AdvanceTicksForTest(ticks);

    public int ActiveFallingBlockCountForTest() =>
        FallingBlockSystem.Ensure(_main).ActiveFallCount;

    /// <summary>Number of vanilla HurtLifeRegen(5) suffocation damage applications.</summary>
    public int SuffocationDamageEvents { get; private set; }
    public int SuffocationDelayTicks => _suffocateDelay;
    public bool InSuffocatingBlockForTest => IsInsideSuffocatingBlock();

    /// <summary>Vanilla tile-contact damage diagnostics (ImmunityCooldownID.TileContactDamage).</summary>
    public int TileContactDamageEvents { get; private set; }
    public int ThornsDestroyedByTouch { get; private set; }
    public int TileContactCooldownTicks => _tileContactDamageTicks;

    public void ResetTileContactCooldownForTest() => _tileContactDamageTicks = 0;

    /// <summary>Deterministic fixed 60Hz thorn touch-contact tick advance for tests.</summary>
    public void AdvanceThornContactForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            if (_tileContactDamageTicks > 0) _tileContactDamageTicks--;
            UpdateThornContact();
        }
    }

    /// <summary>
    /// Deterministic fixed 60Hz suffocation tick advance for tests (also ticks buff timers
    /// so the one-tick vanilla tile Suffocation refresh expires after leaving the block).
    /// </summary>
    public void AdvanceTileSuffocationForTest(int ticks)
    {
        for (int i = 0; i < Math.Max(0, ticks); i++)
        {
            UpdateTileSuffocation();
            Buffs.Process(1.0 / 60.0, this);
        }
    }

    /// <summary>
    /// Vanilla Collision.HurtTiles for TileID.Sets.Suffocate (the six falling blocks):
    /// checks block cells overlapping the player's vertical capsule inset by 2px
    /// (0.125 voxel) on all sides, skipping hammered slopes. Shape 1 (half block) uses
    /// its lower-half [y, y+0.5] AABB instead of the full voxel cube.
    /// </summary>
    private bool IsInsideSuffocatingBlock(VoxelTool? sharedTool = null)
    {
        if (_main?.Terrain == null || IsDead) return false;
        if (_main.FluidSystem?.PlayerShimmering == true) return false;
        var shapeNode = BodyShape;
        if (shapeNode == null || !GodotObject.IsInstanceValid(shapeNode)) return false;

        Vector3 center = _main.Terrain.ToLocal(shapeNode.GlobalPosition);
        float radius = 0.45f;
        float halfHeight = FeetOffsetY;
        if (shapeNode.Shape is CapsuleShape3D capsule)
        {
            radius = capsule.Radius;
            halfHeight = capsule.Height * 0.5f;
        }
        const float insetVoxels = 2f / 16f;
        float capsuleRadius = Mathf.Max(0f, radius / Constants.BlockSize - insetVoxels);
        float capsuleHalfHeight = Mathf.Max(0f, halfHeight / Constants.BlockSize - insetVoxels);
        // CapsuleShape3D height includes hemispherical caps: vertical segment half-length.
        float segmentHalf = Mathf.Max(0f, capsuleHalfHeight - capsuleRadius);
        float axisMinY = center.Y - segmentHalf;
        float axisMaxY = center.Y + segmentHalf;
        float radiusSq = capsuleRadius * capsuleRadius;

        bool ownsTool = sharedTool == null;
        var tool = sharedTool ?? _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        try
        {
            int minX = Mathf.FloorToInt(center.X - capsuleRadius) - 1;
            int maxX = Mathf.FloorToInt(center.X + capsuleRadius) + 1;
            int minY = Mathf.FloorToInt(axisMinY - capsuleRadius) - 1;
            int maxY = Mathf.FloorToInt(axisMaxY + capsuleRadius) + 1;
            int minZ = Mathf.FloorToInt(center.Z - capsuleRadius) - 1;
            int maxZ = Mathf.FloorToInt(center.Z + capsuleRadius) + 1;
            for (int x = minX; x <= maxX; x++)
                for (int y = minY; y <= maxY; y++)
                    for (int z = minZ; z <= maxZ; z++)
                    {
                        var cell = new Vector3I(x, y, z);
                        int model = (int)tool.GetVoxel(cell);
                        if (model <= 0) continue;
                        string id = Blocks.Id(model);
                        if (!FallingBlockSystem.IsFallingBlockId(id)) continue;
                        // Vanilla HurtTiles ignores slopes when num6 > 0 for Suffocate tiles.
                        int shape = Blocks.ShapeOf(model);
                        if (shape >= 2) continue;
                        float cellMaxY = y + (shape == 1 ? 0.5f : 1f);
                        float dx = Math.Max(0f, Math.Max(x - center.X, center.X - (x + 1f)));
                        float dz = Math.Max(0f, Math.Max(z - center.Z, center.Z - (z + 1f)));
                        float gapY = 0f;
                        if (axisMaxY < y)
                            gapY = y - axisMaxY;
                        else if (axisMinY > cellMaxY)
                            gapY = axisMinY - cellMaxY;
                        if (dx * dx + gapY * gapY + dz * dz <= radiusSq)
                            return true;
                    }
            return false;
        }
        finally
        {
            if (ownsTool) tool.Dispose();
        }
    }

    /// <summary>
    /// Vanilla Player ApplyTouchDamage/UpdateLifeRegen suffocation: after 5 consecutive ticks
    /// inside a suffocating block, refresh buff 68; while suffocating lifeRegenCount loses 40
    /// per tick and every <= -600 deals 5 direct damage (bypasses defense/i-frames).
    /// </summary>
    private void UpdateTileSuffocation(VoxelTool? sharedTool = null)
    {
        if (IsDead) return;
        bool inside = IsInsideSuffocatingBlock(sharedTool);
        bool appliedThisTick = false;
        if (inside)
        {
            if (_suffocateDelay < 5)
            {
                _suffocateDelay++;
            }
            else
            {
                // Just over one 60Hz tick: refresh survives BuffManager.Process (<1 tick later)
                // and expires on the next tick after leaving, without landing on the 0f
                // permanent-buff sentinel.
                Buffs.ApplyBuff("Suffocation", 1f / 60f + 0.0001f, log: false);
                appliedThisTick = true;
            }
        }
        else
        {
            _suffocateDelay = 0;
        }

        // Vanilla only starts UpdateLifeRegen suffocation damage once AddBuff(68, 1)
        // actually fires (tick 6), not on the tick suffocateDelay reaches 5.
        bool suffocating = appliedThisTick || Buffs.HasBuff("Suffocation");
        if (suffocating)
        {
            _suffocationRegenCount -= 40;
            while (_suffocationRegenCount <= -600)
            {
                _suffocationRegenCount += 600;
                if (ApplyDirectHealthDamage(5, VanillaDeathOtherSuffocated))
                    SuffocationDamageEvents++;
            }
        }
        else
        {
            // Vanilla UpdateLifeRegen non-suffocating negative lifeRegenCount branch:
            // drain chunks of at most 4 HP (lifeRegenCount / -120 capped at 4) while
            // count <= -120, carrying the remainder across subsequent ticks/entries.
            while (_suffocationRegenCount <= -120)
            {
                int damage = Math.Min(-_suffocationRegenCount / 120, 4);
                if (damage <= 0) break;
                _suffocationRegenCount += 120 * damage;
                // Vanilla UpdateLifeRegen fallback KillMe(PlayerDeathReason.ByOther(8)).
                ApplyDirectHealthDamage(damage, VanillaDeathOtherBurned);
            }
        }
    }

    /// <summary>
    /// Vanilla Player.GetHurtTile + ApplyTouchDamage for thorn tiles:
    /// TouchDamageImmediate (32=10, 69=17, 352=10, 655=100), ImmunityCooldownID
    /// TileContactDamage 40-tick cooldown (20 when final damage is 1), and
    /// TileID.Sets.TouchDamageDestroyTile kills the touched thorn with no item drop.
    /// </summary>
    private void UpdateThornContact(VoxelTool? sharedTool = null)
    {
        if (_main?.Terrain == null || IsDead) return;
        bool ownsTool = sharedTool == null;
        var tool = sharedTool ?? _main.Terrain.GetVoxelTool();
        if (tool == null) return;
        try
        {
            if (!TryFindTouchingThorn(tool, out Vector3I cell, out int tileId)) return;

            int rawDamage = ThornRules.TouchDamage(tileId);
            if (rawDamage > 0)
            {
                // Vanilla ApplyTouchDamage rolls Main.DamageVar(num, 0f - luck) before Hurt,
                // so the variance roll is consumed even while TileContactDamage is cooling down.
                int rollCount = 0;
                int NextDamageVarInt(int min, int maxExclusive)
                {
                    int forced = rollCount++ == 0
                        ? DamageVarFirstRollOverrideForTest
                        : DamageVarBonusRollOverrideForTest;
                    if (forced != int.MinValue)
                        return Math.Clamp(forced, min, maxExclusive - 1);
                    return GD.RandRange(min, maxExclusive - 1);
                }
                float NextDamageVarFloat()
                {
                    if (!float.IsNaN(DamageVarLuckProcOverrideForTest))
                        return Mathf.Clamp(DamageVarLuckProcOverrideForTest, 0f, 1f);
                    return GD.Randf();
                }
                int damage = DamageVariance.Roll(rawDamage, 0f - Luck, NextDamageVarInt, NextDamageVarFloat);
                if (_tileContactDamageTicks <= 0)
                {
                    // Vanilla Collision.HurtTiles / ApplyTouchDamage -> ByOther(3) DeathText.Default.
                    int netDamage = ApplyThornContactDamage(damage);
                    if (netDamage > 0)
                    {
                        _tileContactDamageTicks = netDamage == 1 ? 20 : 40;
                        TileContactDamageEvents++;
                    }
                }
            }
            if (ThornRules.DestroysTileOnTouch(tileId))
            {
                bool destroyed = _main.Thorns?.DestroyThornByTouch(tool, cell) == true;
                if (!destroyed)
                {
                    RemoveTerrainCell(tool, cell);
                    destroyed = true;
                }
                if (destroyed) ThornsDestroyedByTouch++;
            }
        }
        finally
        {
            if (ownsTool) tool.Dispose();
        }
    }

    /// <summary>
    /// 3D mapping of Collision.HurtTiles for thorn tiles: the player's vertical capsule
    /// (without the 2px suffocation inset) overlapping a voxel cell containing a thorn.
    /// </summary>
    private bool TryFindTouchingThorn(VoxelTool tool, out Vector3I foundCell, out int foundTileId)
    {
        foundCell = default;
        foundTileId = -1;
        if (_main?.Terrain == null || IsDead) return false;
        if (_main.FluidSystem?.PlayerShimmering == true) return false;
        var shapeNode = BodyShape;
        if (shapeNode == null || !GodotObject.IsInstanceValid(shapeNode)) return false;

        Vector3 center = _main.Terrain.ToLocal(shapeNode.GlobalPosition);
        float radiusWorld = 0.45f;
        float halfHeightWorld = GetFeetOffsetY();
        if (shapeNode.Shape is CapsuleShape3D capsule)
        {
            radiusWorld = capsule.Radius;
            halfHeightWorld = capsule.Height * 0.5f;
        }
        float radius = Math.Max(0.05f, radiusWorld / Constants.BlockSize);
        float halfHeight = Math.Max(radius, halfHeightWorld / Constants.BlockSize);
        float segmentHalf = Math.Max(0f, halfHeight - radius);
        float segMinY = center.Y - segmentHalf;
        float segMaxY = center.Y + segmentHalf;
        const float epsilon = 0.001f;
        int minX = Mathf.FloorToInt(center.X - radius - epsilon);
        int maxX = Mathf.FloorToInt(center.X + radius + epsilon);
        int minY = Mathf.FloorToInt(center.Y - halfHeight - epsilon);
        int maxY = Mathf.FloorToInt(center.Y + halfHeight + epsilon);
        int minZ = Mathf.FloorToInt(center.Z - radius - epsilon);
        int maxZ = Mathf.FloorToInt(center.Z + radius + epsilon);
        float radiusSq = radius * radius + 1e-4f;

        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                for (int z = minZ; z <= maxZ; z++)
                {
                    var cell = new Vector3I(x, y, z);
                    int model = (int)tool.GetVoxel(cell);
                    if (model <= 0) continue;
                    int tileId = Blocks.TileId(Blocks.Id(model));
                    if (ThornRules.TouchDamage(tileId) <= 0) continue;
                    float dx = Math.Max(0f, Math.Max(x - center.X, center.X - (x + 1f)));
                    float dz = Math.Max(0f, Math.Max(z - center.Z, center.Z - (z + 1f)));
                    float dy = Math.Max(0f, Math.Max(segMinY - (y + 1f), y - segMaxY));
                    if (dx * dx + dy * dy + dz * dz <= radiusSq)
                    {
                        foundCell = cell;
                        foundTileId = tileId;
                        return true;
                    }
                }
        return false;
    }

    private void RemoveTerrainCell(VoxelTool tool, Vector3I cell) =>
        RemoveTerrainCell(tool, cell, replicate: true);

    private void RemoveTerrainCell(VoxelTool tool, Vector3I cell, bool replicate)
    {
        _main?.MiningSystem?.ClearBlockDamage(cell);
        _main?.Wiring?.ClearInactiveBlock(cell);
        if (PlacedHouseItem.DoorAt(_main, cell, support: true) is { } supportDoor)
        {
            _main?.MiningSystem?.ClearFurnitureDamage(supportDoor.VoxelPos, supportDoor.FurnitureId);
            supportDoor.TakeDoor(_main);
        }
        tool.SetVoxel(cell, 0);
        PlacedHouseItem.SupportChanged(_main, cell, 0);
        PlacedHouseItem.CrateSupportChanged(_main, cell);
        PlacedHouseItem.FloorSupportChanged(_main, cell);
        bool hadBlockPaint = WorldPaint.GetBlock(_main, cell) != default;
        WorldPaint.ClearBlock(_main, cell);
        if (hadBlockPaint && _main.Network is { IsHosting: true } paintNet)
            paintNet.NotifyHostPaintBlockChanged(cell);
        if (_main.Walls != null)
        {
            var removedWalls = _main.Walls.RemoveBacking(cell);
            if (_main.Network is { SessionActive: true } net)
                foreach (var (solid, normal) in removedWalls)
                    net.NotifyHostWallRemoved(solid, normal);
        }
        _main.Persistence?.RecordVoxelEdit(cell, 0);
        if (replicate)
            _main.Network?.NotifyLocalVoxelEdit(cell, 0);
        _main.MossSystem?.NotifyBlockChanged(cell, 0);
        _main.Trees?.NotifyBlockChanged(cell, 0);
        CascadeUnsupportedAbove(tool, cell);
        RefreshTrackConnectivity(cell);
    }

    /// <summary>Re-frame the modified track cell and affected neighbors using vanilla 36-frame state.</summary>
    private void RefreshTrackConnectivity(Vector3I origin)
    {
        if (_main?.Terrain == null) return;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return;
        MinecartTrackSystem.RefreshAround(_main, tool, origin);
    }

    private bool CutPlant(VoxelTool tool, Vector3I voxelPos)
    {
        int model = (int)tool.GetVoxel(voxelPos);
        string blockId = Blocks.Id(model);
        if (Blocks.TryGetHerbVariant(model, out int herbStyle, out int herbStage))
            return CutHerb(tool, voxelPos, blockId, herbStyle, herbStage);
        if (blockId == MiningKillTileRules.CobwebBlockId)
            return CutCobweb(tool, voxelPos);
        // Vanilla WorldGen.KillTile_GetItemDrops case 624: Abigail's Flower always drops 5114.
        if (blockId == world.AbigailFlowerRules.PlantBlockId)
        {
            RemoveTerrainCell(tool, voxelPos);
            Vector3 flowerPos = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
            SoundManager.PlayDig("Grass", flowerPos);
            _main.Graveyard?.NotifyAbigailFlowerRemoved(voxelPos);
            SpawnWorldDrop(world.AbigailFlowerRules.FlowerItemId, 1, flowerPos);
            return true;
        }
        // Vanilla WorldGen.KillTile_GetItemDrops case 3/73 with KillTile_ShouldDropSeeds.
        bool dropSeed = PlantDropRules.ShouldDropSeeds(blockId, PlantSeedRollOverrideForTest,
            Inventory.HasItem(PlantDropRules.BlowpipeItemId), Inventory.HasItem(PlantDropRules.BlowgunItemId));
        // Vanilla WorldGen.KillTile_GetItemDrops case 227 (dye flower self drop) and
        // case 61 frameX 108..126 (Jungle Rose 1/20).
        int skyBlueFlowerCount = PlantDropRules.SkyBlueFlowerDropCount(blockId);
        int jungleRoseCount = PlantDropRules.JungleRoseDropCount(blockId, JungleRoseRollOverrideForTest);
        int vineRopeCount = PlantDropRules.VineRopeDropCount(blockId, VineCordageRollOverrideForTest,
            Equipment.HasAccessory(PlantDropRules.CordageGuideItemId));
        bool hallowedFlowerFrame = blockId == PlantDropRules.HallowedPlantsBlockId &&
            Blocks.IsHallowedPlantsFlowerModel(model);
        int luckyCloverCount = PlantDropRules.LuckyCloverDropCount(blockId, LuckyCloverRollOverrideForTest,
            hallowedFlowerFrame);
        var mushroomPlantDrops = PlantDropRules.MushroomPlantDrops(blockId,
            MushroomPlantSeedRollOverrideForTest, MushroomPlantMushroomRollOverrideForTest);
        int ashPlantsSeedCount = PlantDropRules.AshPlantsSeedDropCount(blockId, AshPlantsSeedRollOverrideForTest);
        // Vanilla Player.ItemCheck_CutTiles Sickle branch: cutting wild plants yields Hay.
        int hayCount = 0;
        if (Inventory.SelectedItem?.ItemId == PlantDropRules.SickleItemId)
        {
            int maxRoll = blockId == PlantDropRules.HallowedPlantsBlockId ? 2 : 1;
            int roll = SickleHayRollOverrideForTest >= 0 ? SickleHayRollOverrideForTest : GD.RandRange(0, maxRoll);
            hayCount = PlantDropRules.SickleHayDropCount(blockId, roll);
        }
        RemoveTerrainCell(tool, voxelPos);
        Vector3 cutCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SoundManager.PlayDig("Grass", cutCenter);
        ProcessTileBreakBait(blockId, model, voxelPos, cutCenter);
        if (blockId == "LongMoss" && Blocks.TryGetLongMossVariant(model, out var longMossVariant))
            MiningDust.Spawn(_main, cutCenter, BlockPalette.LongMossTileId, true, "LongMoss", longMossVariant.Style);
        if (dropSeed)
            SpawnWorldDrop(PlantDropRules.SeedItemId, 1, cutCenter);
        if (skyBlueFlowerCount > 0)
            SpawnWorldDrop(PlantDropRules.SkyBlueFlowerItemId, skyBlueFlowerCount, cutCenter);
        if (jungleRoseCount > 0)
            SpawnWorldDrop(PlantDropRules.JungleRoseItemId, jungleRoseCount, cutCenter);
        if (vineRopeCount > 0)
            SpawnWorldDrop(PlantDropRules.VineRopeItemId, vineRopeCount, cutCenter);
        if (luckyCloverCount > 0)
            SpawnWorldDrop(PlantDropRules.LuckyCloverItemId, luckyCloverCount, cutCenter);
        if (mushroomPlantDrops.Seeds > 0)
            SpawnWorldDrop(PlantDropRules.MushroomGrassSeedsItemId, mushroomPlantDrops.Seeds, cutCenter);
        if (mushroomPlantDrops.Mushrooms > 0)
            SpawnWorldDrop(PlantDropRules.GlowingMushroomItemId, mushroomPlantDrops.Mushrooms, cutCenter);
        if (ashPlantsSeedCount > 0)
            SpawnWorldDrop(PlantDropRules.AshGrassSeedsItemId, ashPlantsSeedCount, cutCenter);
        if (hayCount > 0)
            SpawnWorldDrop(PlantDropRules.HayItemId, hayCount, cutCenter);
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile_GetItemDrops case 83/84 plus tile 82 empty drops.
    /// Staff of Regrowth / Acorn Axe boosts herb 1..2 and seeds 1..5.
    /// </summary>
    private bool CutHerb(VoxelTool tool, Vector3I voxelPos, string blockId, int style, int stage)
    {
        if (_main == null) return false;
        var env = HerbGrowthSystem.EnvironmentAt(_main, voxelPos);
        bool harvestableWithSeed = HerbRules.IsHarvestableWithSeed(stage, style, env, voxelPos.Y);
        bool staffBonus = Inventory.SelectedItem?.ItemId is { } held &&
            SmartCursorHelper.IsStaffOfRegrowth(held);
        int Next(int min, int max)
        {
            if (max <= 3 && HerbHarvestCountRollOverrideForTest >= 0)
                return min + (HerbHarvestCountRollOverrideForTest % Math.Max(1, max - min));
            if (max > 3 && HerbSeedCountRollOverrideForTest >= 0)
                return min + (HerbSeedCountRollOverrideForTest % Math.Max(1, max - min));
            return GD.RandRange(min, max - 1);
        }
        var harvest = HerbRules.GetHarvest(stage, style, harvestableWithSeed, staffBonus, Next);
        int tileId = Blocks.TileId(blockId);
        RemoveTerrainCell(tool, voxelPos);
        Vector3 center = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SoundManager.PlayDig("Grass", center);
        MiningDust.Spawn(_main, center, tileId, true, blockId, style);
        if (!string.IsNullOrEmpty(harvest.HerbItemId) && harvest.HerbCount > 0)
            SpawnWorldDrop(harvest.HerbItemId!, harvest.HerbCount, center);
        if (!string.IsNullOrEmpty(harvest.SeedItemId) && harvest.SeedCount > 0)
            SpawnWorldDrop(harvest.SeedItemId!, harvest.SeedCount, center);
        return true;
    }

    private bool TryUseSickleCut()
    {
        if (_main?.Terrain == null) return false;
        int boost = ItemTileBoost(PlantDropRules.SickleItemId);
        using var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(boost));
        if (hit == null || !IsInTileInteractionRange(hit.Position, boost)) return false;
        int model = _main.GetVoxelModel(hit.Position);
        if (!Blocks.IsCuttableModel(model)) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        return CutPlant(tool, hit.Position);
    }

    /// <summary>
    /// Vanilla platform hammer cycle (Player.ItemCheck_UseMiningTools_TryPoundingTile):
    /// flat -> oriented stair slope -> opposite stair slope -> half platform -> flat.
    /// Platform diagonal neighbors follow Terraria y-down coordinates mirrored to Y-up.
    /// </summary>
    private static int NextPlatformShape(VoxelTool tool, Vector3I pos, int current)
    {
        if (current == 1) return 0;
        bool platformRightUp = Blocks.IsPlatformModel((int)tool.GetVoxel(pos + new Vector3I(1, 1, 0)));
        bool platformLeftDown = Blocks.IsPlatformModel((int)tool.GetVoxel(pos + new Vector3I(-1, -1, 0)));
        bool solidRight = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Right));
        bool solidLeft = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Left));
        int num = 1;
        int slope = 2;
        if (platformRightUp || platformLeftDown || (solidRight && !solidLeft))
        {
            num = 2;
            slope = 1;
        }
        // BlockShape: Half=1, Slope1=2, Slope2=3.
        if (current == 0) return num + 1;
        if (current == num + 1) return slope + 1;
        return 1;
    }

    private static int NextHammerShape(VoxelTool tool, Vector3I pos, int current)
    {
        if (current == 0) return 1; // full block -> half block (PoundTile)

        bool solidRight = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Right));
        bool solidLeft = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Left));
        bool solidUp = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Up));
        bool solidDown = Blocks.IsFullSolidModel((int)tool.GetVoxel(pos + Vector3I.Down));

        int num12 = 1;
        int num13 = 2;
        if (solidRight && !solidLeft)
        {
            num12 = 2;
            num13 = 1;
        }
        bool ceiling = solidUp && !solidDown;
        // BlockShape: Half=1, Slope1..4=2..5.
        if (!ceiling)
        {
            if (current == 1) return num12 + 1;
            if (current == num12 + 1) return num13 + 1;
            if (current == num13 + 1) return num12 + 3;
            if (current == num12 + 3) return num13 + 3;
            return 0;
        }
        if (current == 1) return num12 + 3;
        if (current == num12 + 3) return num13 + 3;
        if (current == num13 + 3) return num12 + 1;
        if (current == num12 + 1) return num13 + 1;
        return 0;
    }

    /// <summary>Mine a single block or chop a Terraria-style tree trunk chain.</summary>
    public bool MineVoxelAt(Vector3I voxelPos, bool isAxe)
    {
        if (_main?.Terrain == null) return false;
        if (!isAxe && _main.OceanCoralAt(voxelPos) is { } coral) return coral.Harvest(_main);
        if (PlacedHouseItem.DoorAt(_main, voxelPos) is { } door)
            return !isAxe && TryMinePlacedDoor(door, Inventory.SelectedItem?.ItemId);
        if (!isAxe && FloorRelicAt(voxelPos) is { } relic)
            return TryMinePlacedRelic(relic, Inventory.SelectedItem?.ItemId);
        if (!isAxe && PylonAt(voxelPos) is { } pylon)
            return TryMinePlacedPylon(pylon, Inventory.SelectedItem?.ItemId);
        if (!isAxe && FindEterniaStandAt(voxelPos) is { } eterniaStand)
            return TryMinePlacedEterniaStand(eterniaStand, Inventory.SelectedItem?.ItemId);
        if (!isAxe && PlacedHouseItem.BannerAt(_main, voxelPos) is { } flag)
            return TryMinePlacedBanner(flag, Inventory.SelectedItem?.ItemId);
        if (PlacedHouseItem.FloorAt(_main, voxelPos) is { } floor)
        {
            if (isAxe) return false;
            if (MiningSystem.IsHammerOnlyFurniture(floor.FurnitureId))
                return TryHammerPlacedFloorFurniture(floor, Inventory.SelectedItem?.ItemId);
            return MineFurniture(floor, Inventory.SelectedItem?.ItemId, smallDecor: false) ==
                FloorFurnitureMiningOutcome.Removed;
        }
        if (PlacedHouseItem.SmallDecorAt(_main, voxelPos) is { } statue)
            return !isAxe && MineFurniture(statue, Inventory.SelectedItem?.ItemId,
                smallDecor: true) == FloorFurnitureMiningOutcome.Removed;
        if (PlacedChest.At(_main, voxelPos) is { } chest)
            return !isAxe && TryMinePlacedChest(chest, Inventory.SelectedItem?.ItemId);
        if (PlacedChest.At(_main, voxelPos + Vector3I.Up) != null) return false;
        if (!isAxe && PlacedHouseItem.CrateAt(_main, voxelPos) is { } crate)
            return TryMinePlacedCrate(crate, Inventory.SelectedItem?.ItemId);
        if (!isAxe && FindStationAt(voxelPos, "LihzahrdAltar") is { } lihzahrdAltar)
            return TryTakeLihzahrdAltarStation(lihzahrdAltar,
                VanillaToolStats.Get(Inventory.SelectedItem?.ItemId));
        if (!isAxe && FindStationAt(voxelPos) is { } placedStation &&
            PlacedStation.IsPickMineableStation(placedStation.StationId))
            return TryMinePlacedStation(placedStation, Inventory.SelectedItem?.ItemId);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;

        int modelId = (int)tool.GetVoxel(voxelPos);
        if (modelId == 0) return false;

        string blockId = Blocks.Id(modelId);
        if (blockId == "Air") return false;

        if (Blocks.IsSaplingModel(modelId))
            return CutSaplingAt(tool, voxelPos);
        if (Blocks.IsCuttableModel(modelId))
            return CutPlant(tool, voxelPos);

        if (Blocks.IsTreeTrunk(blockId))
        {
            if (!isAxe) return false;
            return ChopTreeFrom(tool, voxelPos);
        }

        if (isAxe && !Blocks.IsTreeFoliage(blockId) && blockId != "Wood")
            return false;

        RemoveTerrainCell(tool, voxelPos);
        HandleMinedBlockDropsAndSpecials(tool, voxelPos, blockId);
        if (Blocks.IsCrackedDungeonBrick(blockId))
            TriggerCrackedBrickCascade(tool, voxelPos, Blocks.TileId(blockId));
        return true;
    }

    /// <summary>
    /// Spawn a vanilla WorldGen.KillTile_DropItems world drop at a broken voxel's center.
    /// Multiplayer clients defer drop creation to the authoritative host.
    /// </summary>
    private void SpawnTileDrop(string? itemId, int amount, Vector3I voxelPos)
    {
        if (_main?.Terrain == null || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        SpawnWorldDrop(itemId, amount, worldPos);
    }

    /// <summary>
    /// Spawn a physical world drop (vanilla Item.NewItem). Falls back to direct inventory add
    /// only in isolated scenes without a SpawnManager/DroppedItemScene (never on net clients).
    /// </summary>
    private void SpawnWorldDrop(string? itemId, int amount, Vector3 worldPos, int prefixId = 0)
    {
        if (_main == null || string.IsNullOrEmpty(itemId) || amount <= 0) return;
        if (_main.Network is { SessionActive: true, IsClient: true }) return;
        if (_main.SpawnManager?.DroppedItemScene != null)
        {
            _main.SpawnManager.SpawnDroppedItem(itemId, amount, worldPos, prefixId);
            return;
        }
        Inventory.AddItem(itemId, amount, prefixId);
    }

    /// <summary>
    /// Vanilla Player.DropSelectedItem (T key): throws the currently selected hotbar stack
    /// forward with vanilla's 100-tick grab delay.
    /// </summary>
    public bool DropSelectedItem()
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId)) return false;
        string itemId = selected.ItemId;
        int amount = selected.Amount;
        int prefixId = selected.PrefixId;
        if (!ThrowItemStack(itemId, amount, prefixId)) return false;
        Inventory.Main[Inventory.SelectedIndex] = ItemStack.Empty;
        return true;
    }

    /// <summary>
    /// Vanilla Player.DropSelectedItem(58) (T key or right-click outside UI while holding a
    /// cursor stack): throws the cursor-held stack forward with vanilla's 100-tick grab delay.
    /// </summary>
    public bool DropCursorItem()
    {
        var held = Inventory.Held;
        if (held == null || held.IsEmpty || string.IsNullOrEmpty(held.ItemId)) return false;
        string itemId = held.ItemId;
        int amount = held.Amount;
        int prefixId = held.PrefixId;
        if (!ThrowItemStack(itemId, amount, prefixId)) return false;
        Inventory.Held = ItemStack.Empty;
        return true;
    }

    /// <summary>Spawn a player-thrown DroppedItem forward from chest height with vanilla grab delay.</summary>
    public bool ThrowItemStack(string itemId, int amount, int prefixId = 0)
    {
        if (_main == null || string.IsNullOrEmpty(itemId) || amount <= 0 || !ItemRegistry.Exists(itemId))
            return false;
        Vector3 forward = _camera3D != null
            ? -_camera3D.GlobalBasis.Z.Normalized()
            : -GlobalBasis.Z.Normalized();
        if (forward.LengthSquared() < 0.001f) forward = Vector3.Forward;
        Vector3 spawnPos = GlobalPosition + Vector3.Up * 1.05f + forward * 0.45f;
        Vector3 throwVel = forward * 5.2f + Vector3.Up * 2.0f + Velocity * 0.4f;

        if (_main.Network is { SessionActive: true, IsClient: true })
        {
            _main.Network.RequestPlayerDrop(itemId, amount, prefixId, spawnPos, throwVel);
        }
        else if (_main.SpawnManager?.SpawnDroppedItem(
            itemId, amount, spawnPos, prefixId, DroppedItem.PlayerThrowPickupDelay, throwVel) == null)
        {
            return false;
        }
        SoundManager.Play("Item_1", -6f, 0.08f);
        return true;
    }

    /// <summary>Test helpers for cursor-held stack inspection/setup from GDScript suites.</summary>
    public void SetCursorHeldForTest(string itemId, int amount, int prefixId = 0) =>
        Inventory.Held = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);

    public bool HasCursorHeldForTest() => !Inventory.Held.IsEmpty;

    /// <summary>
    /// Test helper: collect all currently spawned DroppedItem nodes into the player's inventory
    /// (useful for tests asserting loot tables after world-drop spawning).
    /// </summary>
    public int CollectAllWorldDropsForTest()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int collected = 0;
        foreach (Node node in tree.GetNodesInGroup("dropped_item"))
        {
            if (node is DroppedItem drop && GodotObject.IsInstanceValid(drop) &&
                !drop.IsQueuedForDeletion())
            {
                int before = drop.Amount;
                drop.PickupForTest();
                if (drop.IsQueuedForDeletion() || drop.Amount < before)
                    collected++;
            }
        }
        return collected;
    }

    private bool ChopTreeFrom(VoxelTool tool, Vector3I startPos)
    {
        int startModel = (int)tool.GetVoxel(startPos);
        string startBlock = Blocks.Id(startModel);
        if (!Blocks.IsTreeTrunk(startBlock)) return false;
        int trunkModel = startModel;
        string foliageId = Blocks.TreeFoliageForTrunk(startBlock) ?? "Leaves";
        int leavesModel = Blocks.Model(foliageId);
        var visited = new HashSet<Vector3I>();
        var queue = new Queue<Vector3I>();
        var trunkCells = new List<Vector3I>();
        queue.Enqueue(startPos);
        visited.Add(startPos);

        int leavesRemoved = 0;
        const int maxTreeBlocks = 512;

        bool IsTreePart(int id) =>
            id == trunkModel || (leavesModel > 0 && id == leavesModel);

        while (queue.Count > 0 && visited.Count < maxTreeBlocks)
        {
            var pos = queue.Dequeue();
            int id = (int)tool.GetVoxel(pos);
            if (!IsTreePart(id)) continue;

            RemoveTerrainCell(tool, pos);
            if (id == trunkModel)
                trunkCells.Add(pos);
            else
                leavesRemoved++;

            // Propagate upward and sideways (never below the cut point, matching Terraria)
            Vector3I[] neighbors =
            [
                pos + Vector3I.Up,
                pos + Vector3I.Left,
                pos + Vector3I.Right,
                pos + Vector3I.Forward,
                pos + Vector3I.Back,
            ];
            foreach (var next in neighbors)
            {
                if (next.Y < startPos.Y || visited.Contains(next)) continue;
                int nid = (int)tool.GetVoxel(next);
                if (IsTreePart(nid))
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        if (trunkCells.Count > 0)
        {
            Vector3I bottomCell = trunkCells[0];
            foreach (Vector3I cell in trunkCells)
            {
                if (cell.Y < bottomCell.Y ||
                    (cell.Y == bottomCell.Y && cell.X == startPos.X && cell.Z == startPos.Z))
                    bottomCell = cell;
            }
            int groundTileId = -1;
            Vector3I probe = bottomCell + Vector3I.Down;
            for (int guard = 0; guard < 64; guard++, probe += Vector3I.Down)
            {
                int groundModel = (int)tool.GetVoxel(probe);
                if (groundModel <= 0) continue;
                string groundId = Blocks.Id(groundModel);
                if (Blocks.IsTreeTrunk(groundId)) continue;
                groundTileId = Blocks.TileId(groundId);
                break;
            }
            TreeKind kind = TreeDropRules.ResolveTreeKind(startBlock, groundTileId);
            if (TreeDropRules.IsGemTreeKind(kind))
            {
                // Vanilla KillTile_GetItemDrops cases 583..589: SetGemTreeDrops directly
                // (1/10 gem stack1 else StoneBlock stack1-2, no axe bonus/extra wood) plus
                // 1/2 seed secondary drop on the bottom root cell only.
                string? gemSeedId = TreeDropRules.GemSeedItemId(kind);
                for (int i = 0; i < trunkCells.Count; i++)
                {
                    Vector3I cell = trunkCells[i];
                    bool rootCell = cell == bottomCell;
                    int gemRoll = NextTreeDropRoll(10, TreeGemRoll10ForTest);
                    int stackRoll = 1;
                    if (gemRoll != 0)
                        stackRoll = 1 + NextTreeDropRoll(2, TreeGemStackRollForTest);
                    TreeDropRules.GemTreeCellDrop drop =
                        TreeDropRules.RollGemTreeCellDrop(kind, gemRoll, stackRoll);
                    if (!string.IsNullOrEmpty(drop.ItemId))
                        SpawnTileDrop(drop.ItemId, drop.Stack, cell);
                    if (rootCell && !string.IsNullOrEmpty(gemSeedId) &&
                        TreeDropRules.ShouldDropGemTreeSeed(true,
                            NextTreeDropRoll(2, TreeGemSeedRollForTest)))
                        SpawnTileDrop(gemSeedId, 1, cell);
                }
                if (startBlock == TreeShakeRules.JungleTrunkBlockId && leavesRemoved > 0)
                    RollJungleTreeShake(trunkCells[^1]);
                return trunkCells.Count > 0;
            }
            string? woodDropId = TreeDropRules.WoodItemId(kind);
            bool isPalm = startBlock == "PalmTrunk";
            int axePower = MiningSystem.GetAxePower(Inventory.SelectedItem?.ItemId);
            bool extraSeedWood = TreeDropRules.ShouldDropExtraWood(
                WorldPlan.TenthAnniversaryWorld, WorldPlan.DrunkWorld,
                WorldPlan.RemixTerrainActive, WorldPlan.NotTheBeesWorld);
            var cellAmounts = new int[trunkCells.Count];
            int totalWood = 0;
            bool anyWood = false;
            for (int i = 0; i < trunkCells.Count; i++)
            {
                string? dropId = woodDropId;
                if (kind == TreeKind.Mushroom &&
                    NextTreeDropRoll(2, TreeMushroomRollForTest) != 0)
                    dropId = null;
                if (string.IsNullOrEmpty(dropId)) continue;
                int amount = 1;
                if (isPalm)
                {
                    if (WorldPlan.TenthAnniversaryWorld)
                        amount += TreeDropRules.PalmTenthAnniversaryExtra(
                            NextTreeDropRoll(3, TreePalmTenthExtraRollForTest));
                    if (extraSeedWood) amount *= 3;
                }
                else
                {
                    bool bonus = NextTreeDropRoll(35, TreeBonusWoodRoll35ForTest) <= axePower;
                    if (!bonus)
                        bonus = NextTreeDropRoll(3, TreeBonusWoodRoll3ForTest) == 0;
                    if (bonus) amount++;
                    if (extraSeedWood) amount *= 2;
                }
                cellAmounts[i] = amount;
                totalWood += amount;
                anyWood = true;
            }
            const int maxTreeDropNodes = 20;
            if (anyWood && trunkCells.Count <= maxTreeDropNodes)
            {
                for (int i = 0; i < trunkCells.Count; i++)
                    if (cellAmounts[i] > 0)
                        SpawnTileDrop(woodDropId, cellAmounts[i], trunkCells[i]);
            }
            else if (anyWood)
            {
                int baseAmt = totalWood / maxTreeDropNodes;
                int extra = totalWood % maxTreeDropNodes;
                for (int i = 0; i < maxTreeDropNodes; i++)
                {
                    int cellIdx = i * trunkCells.Count / maxTreeDropNodes;
                    int amt = baseAmt + (i < extra ? 1 : 0);
                    if (amt > 0) SpawnTileDrop(woodDropId, amt, trunkCells[cellIdx]);
                }
            }
            bool baseChopped = !Blocks.IsTreeTrunk(
                Blocks.Id((int)tool.GetVoxel(bottomCell + Vector3I.Down)));
            if (baseChopped && TreeDropRules.ShouldDropAcorn(
                    kind, NextTreeDropRoll(2, TreeAcornRollForTest)))
                SpawnTileDrop(TreeDropRules.AcornItemId, 1, bottomCell);
            if (startBlock == TreeShakeRules.JungleTrunkBlockId && leavesRemoved > 0)
                RollJungleTreeShake(trunkCells[^1]);
        }
        return trunkCells.Count > 0;
    }

    private static int NextTreeDropRoll(int maxExclusive, int forced)
    {
        if (maxExclusive <= 1) return 0;
        if (forced >= 0) return forced % maxExclusive;
        return GD.RandRange(0, maxExclusive - 1);
    }

    /// <summary>
    /// Vanilla WorldGen.ShakeTree Jungle tree branch: first Next(200)==0 drops
    /// LivingMahoganyWand 3360; otherwise a second Next(200)==0 drops
    /// LivingMahoganyLeafWand 3361.
    /// </summary>
    private void RollJungleTreeShake(Vector3I canopyCell)
    {
        int first = TreeShakeFirstRollForTest >= 0
            ? TreeShakeFirstRollForTest
            : GD.RandRange(0, TreeShakeRules.WandDropDenominator - 1);
        int second = -1;
        if (first != 0)
            second = TreeShakeSecondRollForTest >= 0
                ? TreeShakeSecondRollForTest
                : GD.RandRange(0, TreeShakeRules.WandDropDenominator - 1);
        string? drop = TreeShakeRules.PickJungleTreeShakeDrop(first, second);
        if (drop != null)
            SpawnTileDrop(drop, 1, canopyCell);
    }

    private void UseBucket(ItemStack selected)
    {
        if (_main?.FluidSystem == null || _main.Terrain == null || _camera3D == null || string.IsNullOrEmpty(selected.ItemId))
            return;

        string itemId = selected.ItemId;
        bool bottomless = itemId is "BottomlessBucket" or "BottomlessLavaBucket" or
            "BottomlessHoneyBucket" or "BottomlessShimmerBucket";
        bool scooping = itemId == "EmptyBucket";
        bool pouring = itemId is "WaterBucket" or "LavaBucket" or "HoneyBucket" || bottomless;
        if (!scooping && !pouring) return;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        // Vanilla ItemCheck_UseBuckets: tile range uses Item.tileBoost only (no blockRange).
        int bucketBoost = ItemTileBoost(itemId);
        if (scooping)
        {
            if (TryScoopSmartCursorBucket(selected))
                return;
            // Vanilla ItemCheck_UseBuckets: fill from a reachable liquid cell; Water/Lava/Honey
            // become their bucket, Shimmer refuses a normal bucket, and tiny puddles (<100 units)
            // are too small to scoop.
            float maxScoopDistance = TileInteractionRayDistanceBlocks(bucketBoost) * Constants.BlockSize;
            for (float d = 0.8f; d <= maxScoopDistance; d += 0.35f)
            {
                Vector3 probe = _camera3D.GlobalPosition + forward * d;
                Vector3I probeCell = FluidSystem.WorldToCell(probe);
                if (!IsInTileInteractionRange(probeCell, bucketBoost)) continue;
                if (!_main.FluidSystem.TryScoopLiquid(probe, out FluidType fluid)) continue;
                if (!FluidSystem.IsBucketableFluid(fluid)) continue;
                selected.ItemId = fluid switch
                {
                    FluidType.Water => "WaterBucket",
                    FluidType.Lava => "LavaBucket",
                    FluidType.Honey => "HoneyBucket",
                    _ => "EmptyBucket",
                };
                SoundManager.PlaySplash();
                return;
            }
            return;
        }

        FluidType pourType = itemId switch
        {
            "LavaBucket" or "BottomlessLavaBucket" => FluidType.Lava,
            "HoneyBucket" or "BottomlessHoneyBucket" => FluidType.Honey,
            "BottomlessShimmerBucket" => FluidType.Shimmer,
            _ => FluidType.Water,
        };

        Vector3? worldCenter = null;
        var hit = RaycastTerrain(TileInteractionRayDistanceBlocks(bucketBoost));
        if (hit != null)
        {
            Vector3I preferred = hit.PreviousPosition;
            if (_main.GetVoxelModel(preferred) != 0)
                preferred = hit.Position + Vector3I.Up;
            if (IsInTileInteractionRange(preferred, bucketBoost) && _main.GetVoxelModel(preferred) == 0)
                worldCenter = _main.Terrain.ToGlobal((Vector3)preferred + Vector3.One * 0.5f);
        }
        if (worldCenter == null)
        {
            Vector3 probe = _camera3D.GlobalPosition + forward * 2.5f;
            Vector3I probeCell = FluidSystem.WorldToCell(probe);
            if (IsInTileInteractionRange(probeCell, bucketBoost) && _main.GetVoxelModel(probeCell) == 0)
                worldCenter = probe;
        }
        if (worldCenter == null) return;

        if (_main.FluidSystem.AddSimulationSource(worldCenter.Value, pourType, FluidSystem.MaxCellLevel))
        {
            if (!bottomless)
                selected.ItemId = "EmptyBucket";
            SoundManager.PlaySplash();
        }
    }

    /// <summary>
    /// Hammer the background wall mounted on a specific solid voxel face using the selected
    /// tool. Any hammer power is accepted and follows vanilla PickWall accumulation; returns
    /// true only on the strike that reaches 100 damage and removes/requests removal of the wall.
    /// </summary>
    public bool RemoveWallWithHammer(Vector3I solidCell, Vector3I normal)
    {
        if (_main?.Walls == null) return false;
        string? toolId = Inventory.SelectedItem?.ItemId;
        if (MiningSystem.GetHammerPower(toolId) <= 0) return false;
        if (!_main.Walls.HasWall(solidCell, normal) || !_main.Walls.CanPlayerSmashWall(solidCell, normal))
            return false;
        bool handled = TryStrikeWall(solidCell, normal, toolId, out bool broke);
        return handled && broke;
    }

    /// <summary>
    /// Host-authoritative wall removal helper. Host removes locally and broadcasts the
    /// authoritative removal; a client submits a removal request and waits for the host
    /// broadcast so both replicas converge on the same wall state.
    /// </summary>
    private bool TryRemoveWall(Vector3I solidCell, Vector3I normal)
    {
        if (_main?.Walls == null) return false;
        if (_main.Network is { SessionActive: true } net)
        {
            if (net.IsClient)
                return _main.Walls.HasWall(solidCell, normal) && net.RequestWallRemove(solidCell, normal);
            if (!_main.Walls.RemoveWallAndDrop(solidCell, normal)) return false;
            net.NotifyHostWallRemoved(solidCell, normal);
            return true;
        }
        return _main.Walls.RemoveWallAndDrop(solidCell, normal);
    }

    public bool BlockSwap { get; set; }

    /// <summary>Last dye applied to equipped armor via a Dye Trader dye (cosmetic).</summary>
    public string AppliedDyeId { get; internal set; } = string.Empty;

    public string HairDyeId
    {
        get => Profile?.HairDyeId ?? string.Empty;
        internal set { if (Profile != null) Profile.HairDyeId = value ?? string.Empty; }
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

    public Vector3I? TargetDisplacement()
    {
        var hit = RaycastTerrain(80);
        if (hit == null) return null;
        return hit.Position - (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
    }

    /// <summary>
    /// Vanilla Staff of Regrowth / Acorn Axe tile cultivation at a targeted cell:
    /// Dirt -> Grass (createTile 2), Stone -> moss, GrayBrick -> moss brick using the
    /// Player.PlaceThing_Tiles_PlaceIt_StaffOfRegrowthCheck 50x50 moss/moss-brick scan.
    /// Returns false when the targeted block is not a valid staff target.
    /// </summary>
    public bool UseStaffOfRegrowthAtForTest(Vector3I cell) => TryApplyStaffOfRegrowth(cell);

    private bool TryApplyStaffOfRegrowth(Vector3I cell)
    {
        if (_main?.Terrain == null) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int current = (int)tool.GetVoxel(cell);
        if (current <= 0) return false;
        string currentId = Blocks.Id(current);
        int shape = Blocks.ShapeOf(current);
        string? replacementId;
        if (currentId == "Dirt")
        {
            replacementId = "Grass";
            // Vanilla placeable Grass resets half-brick/slope framing.
            shape = 0;
        }
        else if (currentId is "Stone" or "GrayBrick")
        {
            Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
            var center = new Vector3I(
                Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            replacementId = MossConversionSystem.ResolveStaffOfRegrowthMoss(
                currentId, tool, center, StaffOfRegrowthMossRollOverrideForTest);
        }
        else
        {
            return false;
        }
        if (string.IsNullOrEmpty(replacementId)) return false;
        int model = shape == 0 ? Blocks.Model(replacementId) : Blocks.Model(replacementId, shape);
        if (model <= 0) model = Blocks.Model(replacementId);
        if (model <= 0) return false;
        tool.SetVoxel(cell, (ulong)model);
        _main.MiningSystem?.ClearBlockDamage(cell);
        _main.Persistence?.RecordVoxelEdit(cell, model);
        _main.Network?.NotifyLocalVoxelEdit(cell, model);
        _main.MossSystem?.NotifyBlockChanged(cell, model);
        return true;
    }

    private bool TryPlaceBlock()
    {
        if (SmartCursorShowing)
        {
            var smart = SmartCursorTarget;
            if (smart.Kind == SmartCursorTargetKind.PlaceWall &&
                Inventory.SelectedItem?.ItemId is { } wallItemId && _main?.Walls != null)
            {
                if (_main.Walls.PlaceWall(smart.VoxelPos, smart.WallNormal, wallItemId))
                {
                    _main.Network?.NotifyWallPlaced(smart.VoxelPos, smart.WallNormal, wallItemId);
                    Inventory.RemoveItem(Inventory.SelectedIndex, 1);
                    SoundManager.Play("Dig_0", -5f);
                    return true;
                }
                return false;
            }
            if (smart.Kind is SmartCursorTargetKind.PlacePlatform or SmartCursorTargetKind.PlaceTorch
                or SmartCursorTargetKind.PlaceBlock or SmartCursorTargetKind.PlaceWire
                or SmartCursorTargetKind.PlantMoss)
            {
                if (!_smartCursor.TileTargetDesired(smart.VoxelPos))
                    return false;
                return PlaceSelectedBlockAt(smart.VoxelPos);
            }
        }
        string? heldId = Inventory.SelectedItem?.ItemId;
        int tileBoost = TileInteractionBoost(heldId, placement: true);
        float reachBlocks = TileInteractionRayDistanceBlocks(tileBoost);
        using var hit = RaycastTerrain(reachBlocks);
        float hitWorldDistance = hit != null
            ? hit.Distance / Constants.BlockSize
            : reachBlocks * Constants.BlockSize;
        if (heldId is { } crateId && PlacedHouseItem.IsFishingCrate(crateId) &&
            TargetCrate(hitWorldDistance) is { } support)
        {
            Vector3I crateTarget = support.VoxelPos + Vector3I.Up * 2;
            return IsInTileInteractionRange(crateTarget, tileBoost) &&
                PlaceSelectedBlockAt(crateTarget);
        }
        if (hit == null) return false;
        // Background walls mount on the hit solid face; the air-side cell is the target.
        if (WallCatalog.IsWallItem(heldId) && _main.Walls != null)
        {
            if (!IsInTileInteractionRange(hit.PreviousPosition, tileBoost)) return false;
            return PlaceSelectedBlockAt(hit.PreviousPosition, hit.PreviousPosition - hit.Position);
        }
        // Vanilla WorldGen.PlaceTile moss branch: moss items replace the aimed Stone or
        // GrayBrick tile itself instead of placing into the adjacent air cell.
        if (MossConversionSystem.IsMossItem(heldId))
            return IsInTileInteractionRange(hit.Position, tileBoost) &&
                PlaceSelectedBlockAt(hit.Position);
        // Actuators attach to the aimed solid block tile (vanilla tile.actuator()).
        if (heldId == "Actuator")
            return IsInTileInteractionRange(hit.Position, tileBoost) &&
                PlaceSelectedBlockAt(hit.Position);
        if (MoonBossTrophyCatalog.TryGet(heldId, out var info) && !info.IsRelic)
            return IsInTileInteractionRange(hit.PreviousPosition, tileBoost) &&
                PlaceSelectedDecorationOnWall(hit.Position, hit.PreviousPosition - hit.Position);
        if (BlockSwap && heldId is { } id && !RopeRules.IsRopeItem(id) && Blocks.BlockIdFromItem(id) != null)
            return IsInTileInteractionRange(hit.Position, tileBoost) &&
                ReplaceBlockAt(hit.Position);
        int hitModel = _main.GetVoxelModel(hit.Position);
        Vector3I target = Blocks.IsCuttableModel(hitModel) ? hit.Position : hit.PreviousPosition;
        Vector3I preferredNormal = Blocks.IsCuttableModel(hitModel)
            ? Vector3I.Up
            : hit.PreviousPosition - hit.Position;
        if (!IsInTileInteractionRange(target, tileBoost)) return false;
        return PlaceSelectedBlockAt(target, preferredNormal);
    }

    public bool ReplaceBlockAt(Vector3I voxel)
    {
        if (_main?.Wiring?.IsCellInactive(voxel) == true) return false;
        if (PlacedChest.At(_main, voxel + Vector3I.Up) != null) return false;
        var held = Inventory.SelectedItem;
        if (held?.ItemId == null || held.IsEmpty || Blocks.BlockIdFromItem(held.ItemId) is not { } replacement) return false;
        if (RopeRules.IsRopeBlockId(replacement)) return false;
        using var tool = _main.Terrain.GetVoxelTool();
        string old = Blocks.Id((int)tool.GetVoxel(voxel));
        string? drop = Blocks.DropItemId(old);
        int model = Blocks.Model(replacement);
        if (model <= 0 || old == replacement || Blocks.IsTreeTrunk(old) || drop == null || !ItemRegistry.Exists(drop)) return false;
        if (!Inventory.Main.Any(s => MiningSystem.GetPickaxePower(s.ItemId) > 0)) return false;
        tool.SetVoxel(voxel, (ulong)model);
        PlacedHouseItem.SupportChanged(_main, voxel, model);
        PlacedHouseItem.CrateSupportChanged(_main, voxel);
        PlacedHouseItem.FloorSupportChanged(_main, voxel);
        _main.Persistence.RecordVoxelEdit(voxel, model);
        _main.Network?.NotifyLocalVoxelEdit(voxel, model);
        _main.MossSystem?.NotifyBlockChanged(voxel, model);
        if (BlockPalette.IsTrackBlock(old) || BlockPalette.IsTrackBlock(replacement))
            RefreshTrackConnectivity(voxel);
        CascadeUnsupportedAbove(tool, voxel);
        FallingBlockSystem.Ensure(_main).NotifyPlacedBlock(tool, voxel);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SpawnTileDrop(drop, 1, voxel);
        return true;
    }

    public bool IsWallDecoration(string id) =>
        MoonBossTrophyCatalog.TryGet(id, out var info) && !info.IsRelic;

    /// <summary>Mine a floor-mounted Master Relic at the exact voxel position with the held tool.</summary>
    public bool TryRemoveRelicAt(Vector3I voxelPos) =>
        FloorRelicAt(voxelPos) is { } relic &&
        TryMinePlacedRelic(relic, Inventory.SelectedItem?.ItemId);

    public bool PlaceSelectedTrophyOnWall(Vector3I solid, Vector3I normal) =>
        PlaceSelectedDecorationOnWall(solid, normal);

    public bool PlaceSelectedDecorationOnWall(Vector3I solid, Vector3I normal)
    {
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || !MoonBossTrophyCatalog.TryGet(selected.ItemId, out var info) ||
            info.IsRelic || !_main.Walls.CanMount(solid, normal, info.Footprint)) return false;
        int variant = info.ItemId == "StrangeGrowth" ? GD.RandRange(0, 3) : 0;
        var trophy = PlacedMoonBossTrophy.SpawnWall(_main, info.ItemId, solid, normal, variant, false);
        if (trophy == null) return false;
        _main.Network?.NotifyWallDecorationPlaced(trophy);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        SoundManager.Play("Menu_Tick", -4f, 0.04f);
        return true;
    }

    /// <summary>Detach the wall-mounted trophy/painting/Gem Lock covering the target air cell.</summary>
    public bool TryDetachWallDecoration(Vector3I solid, Vector3I normal)
    {
        if (_main?.Walls == null) return false;
        if (_main.Walls.MountedAt(solid + normal) is not { IsRelic: false } trophy ||
            trophy.WallNormal != normal) return false;
        var net = _main.Network;
        if (net is { SessionActive: true })
        {
            if (net.IsClient)
                return net.RequestWallDecorationRemove(solid, normal);
            var origin = trophy.VoxelPos;
            var wallNormal = trophy.WallNormal;
            if (!_main.Walls.DetachAt(solid, normal)) return false;
            net.NotifyHostWallDecorationRemoved(origin, wallNormal);
            return true;
        }
        return _main.Walls.DetachAt(solid, normal);
    }

    /// <summary>Multicolor Wrench / Grand Design cycles through four wire colors on successful placements.</summary>
    public int MulticolorWrenchColorIndex { get; private set; }

    public void SetMulticolorWrenchColorForTest(int colorIndex) =>
        MulticolorWrenchColorIndex = ((colorIndex % 4) + 4) % 4;

    /// <summary>Place/cut wire, place a wiring device, or use an Actuation Rod at the target cell.</summary>
    private bool TryPlaceWiringItemAt(Vector3I voxelPos, string itemId)
    {
        var wiring = _main?.Wiring;
        if (wiring == null) return false;
        if (itemId == "Wire")
        {
            if (!wiring.PlaceWireColor(voxelPos, WiringSystem.WireRed)) return false;
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            _main.Network?.NotifyPlayerWiringOperation("wire", voxelPos, WiringSystem.WireRed, string.Empty);
            SoundManager.Play("Menu_Tick", -3f);
            return true;
        }
        if (WiringSystem.IsWiringDeviceItem(itemId))
        {
            if (!wiring.PlaceDeviceItem(voxelPos, itemId)) return false;
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            _main.Network?.NotifyPlayerWiringOperation("device", voxelPos, 0, itemId);
            SoundManager.Play("Menu_Tick", -3f);
            return true;
        }
        if (itemId == "WireCutter")
        {
            int cut = wiring.CutWiresAt(voxelPos);
            if (cut <= 0) return false;
            _main.Network?.NotifyPlayerWiringOperation("cut", voxelPos, 0, string.Empty);
            SoundManager.Play("Menu_Tick", -3f);
            return true;
        }
        if (itemId == "ActuationRod")
        {
            int toggled = wiring.ActuateNear(voxelPos, 2);
            if (toggled <= 0) return false;
            SoundManager.Play("Mech_0", -4f, 0.08f);
            return true;
        }
        int color = WiringSystem.WrenchColorIndex(itemId);
        if (color < 0 && itemId is "MulticolorWrench" or "WireKite")
            color = MulticolorWrenchColorIndex & 3;
        if (color >= 0)
        {
            if (Inventory.CountItem("Wire") <= 0) return false;
            if (!wiring.PlaceWireColor(voxelPos, color)) return false;
            Inventory.ConsumeItem("Wire", 1);
            if (itemId is "MulticolorWrench" or "WireKite")
                MulticolorWrenchColorIndex = (color + 1) & 3;
            _main.Network?.NotifyPlayerWiringOperation("wire", voxelPos, color, string.Empty);
            SoundManager.Play("Menu_Tick", -3f);
            return true;
        }
        return false;
    }

    /// <summary>Place the currently selected block item at the target voxel coordinate.</summary>
    public bool PlaceSelectedBlockAt(Vector3I voxelPos) =>
        PlaceSelectedBlockAt(voxelPos, Vector3I.Zero);

    /// <summary>Place the currently selected block or torch item at the target voxel coordinate with an optional aimed face normal.</summary>
    public bool PlaceSelectedBlockAt(Vector3I voxelPos, Vector3I preferredNormal)
    {
        if (_main?.Terrain == null) return false;
        var selected = Inventory.SelectedItem;
        if (selected == null || selected.IsEmpty || string.IsNullOrEmpty(selected.ItemId)) return false;
        if (!WiringSystem.IsWiringPlacementItem(selected.ItemId) &&
            _main.Wiring?.IsCellInactive(voxelPos) == true)
            return false;

        if (selected.ItemId != null && SmartCursorHelper.IsHerbSeedItem(selected.ItemId))
            return TryPlantHerbAt(voxelPos, selected.ItemId);
        if (selected.ItemId != null && SmartCursorHelper.IsSaplingItem(selected.ItemId))
            return TryPlantSaplingAt(voxelPos, selected.ItemId);

        if (selected.ItemId != "Wire" && PlacedHouseItem.DoorAt(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedHouseItem.FloorAt(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedChest.At(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedHouseItem.CrateAt(_main, voxelPos) != null) return false;
        if (selected.ItemId != "Wire" && PlacedHouseItem.BannerAt(_main, voxelPos) != null) return false;
        if (_main.Walls.MountedAt(voxelPos) is { } mount && !(selected.ItemId == "Wire" && mount.Kind == "GemLock")) return false;
        if (MoonBossTrophyCatalog.TryGet(selected.ItemId, out var info) && !info.IsRelic)
        {
            foreach (var normal in WallSystem.HorizontalNormals)
                if (PlaceSelectedDecorationOnWall(voxelPos - normal, normal)) return true;
            return false;
        }

        // Rope-family items (non-solid climbable tiles) use face-adjacent supported placement.
        if (selected.ItemId != null && RopeRules.IsRopeItem(selected.ItemId))
            return TryPlaceSelectedRopeAt(voxelPos);

        // Special case: Teleportation Pylons (one persistent 3D pylon per family)
        if (PylonTypes.TypeForItem(selected.ItemId) is { } pylonType)
        {
            if (!PlacedPylon.CanPlaceAt(_main, voxelPos, pylonType)) return false;
            Vector3 pylonWorld = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
            var pylon = new PlacedPylon
            {
                PylonType = pylonType,
                VoxelPos = voxelPos,
                Position = pylonWorld,
            };
            _main.AddChild(pylon);
            _main.Network?.NotifyPylonPlaced(pylon);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.Play("Menu_Tick", -4f, 0.04f);
            return true;
        }

        // Special case: all 24 vanilla torches place a sculpted 3D dual-state PlacedTorch node.
        if (TorchGodCatalog.TryGetStyleFromItemId(selected.ItemId, out int rawTorchStyle))
        {
            using var tTool = _main.Terrain.GetVoxelTool();
            if (tTool == null || tTool.GetVoxel(voxelPos) != 0) return false;
            if (PlacedTorch.FindAtCell(_main, voxelPos) != null) return false;
            Vector3 torchWorld = PlacedTorch.CellWorldPosition(_main, voxelPos);
            int torchStyle = rawTorchStyle == TorchGodCatalog.StyleTorch && UnlockedBiomeTorches && UsingBiomeTorches
                ? TorchGodCatalog.ResolveBiomeStyle(_main, torchWorld)
                : rawTorchStyle;

            // Vanilla TileObjectData WaterPlacement / LavaPlacement: only Cursed (8), Ichor (11),
            // and Coral (17) torches may be placed inside liquids.
            FluidType cellFluid = _main.FluidSystem?.GetFluidAt(torchWorld + Vector3.Up * 0.22f) ?? FluidType.None;
            if (cellFluid != FluidType.None && !TorchGodCatalog.IsWaterTorch(torchStyle))
                return false;

            // Resolve floor / side-wall / back-wall support (vanilla WorldGen.CheckTorch).
            // Interactive raycast placements (preferredNormal != Zero) require valid support;
            // direct headless coord calls (preferredNormal == Zero) keep legacy fallback when
            // placed into an empty air cell for compatibility with network sync tests.
            bool hasSupport = PlacedTorch.TryResolveSupport(
                _main, voxelPos, preferredNormal, out var mountNormal, out _);
            if (!hasSupport)
            {
                if (preferredNormal != Vector3I.Zero)
                    return false;
                mountNormal = Vector3I.Up;
            }

            var torch = new PlacedTorch
            {
                Position = torchWorld,
                TorchStyle = torchStyle,
                MountNormal = mountNormal,
            };
            torch.AddToGroup("placed_torch");
            _main.AddChild(torch);
            _main.Network?.NotifyTorchPlaced(voxelPos, torchStyle);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.Play("Dig_0", -6f, 0.08f);
            return true;
        }

        // Floor-mounted Master relics (tile 617 / Extra_198 frames 0-27).
        if (MoonBossTrophyCatalog.TryGet(selected.ItemId, out var relicInfo) && relicInfo.IsRelic)
        {
            using var trophyTool = _main.Terrain.GetVoxelTool();
            if (trophyTool == null || trophyTool.GetVoxel(voxelPos) != 0) return false;
            if (trophyTool.GetVoxel(voxelPos + new Vector3I(0, -1, 0)) == 0) return false;
            foreach (Node node in GetTree().GetNodesInGroup("placed_moon_boss_trophy"))
            {
                if (node is PlacedMoonBossTrophy existing && GodotObject.IsInstanceValid(existing) &&
                    existing.VoxelPos == voxelPos)
                    return false;
            }
            var trophy = PlacedMoonBossTrophy.SpawnRelic(_main, selected.ItemId, voxelPos, false);
            if (trophy == null) return false;
            _main.Network?.NotifyRelicPlaced(trophy);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.Play("Menu_Tick", -4f, 0.04f);
            return true;
        }

        // Special case: War Table (tile 464) / War Table Banner (tile 465) boss-drop furniture.
        if (selected.ItemId is "WarTable" or "WarTableBanner")
        {
            using var wTool = _main.Terrain.GetVoxelTool();
            if (wTool == null || wTool.GetVoxel(voxelPos) != 0) return false;
            if (selected.ItemId == "WarTable")
            {
                if (!PlacedStation.CanPlaceAt(_main, "WarTable", voxelPos)) return false;
            }
            else if (wTool.GetVoxel(voxelPos + new Vector3I(0, -1, 0)) == 0) return false;
            foreach (Node node in GetTree().GetNodesInGroup("placed_station"))
            {
                if (node is PlacedStation s && GodotObject.IsInstanceValid(s) && s.VoxelPos == voxelPos &&
                    s.StationId is "WarTable" or "WarTableBanner")
                    return false;
            }
            Vector3 worldPos = PlacedStation.CanonicalWorldPosition(_main, selected.ItemId, voxelPos);
            var table = new PlacedStation
            {
                StationId = selected.ItemId,
                Position = worldPos,
                VoxelPos = voxelPos,
            };
            _main.AddChild(table);
            _main.Network?.NotifyStationPlaced(table);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.Play("Menu_Tick", -4f, 0.04f);
            return true;
        }

        // Special case: Eternia Crystal Stand (vanilla tile 466 / item 3816)
        if (selected.ItemId == "DD2ElderCrystalStand")
        {
            if (FindEterniaStandAt(voxelPos) != null) return false;
            using var eTool = _main.Terrain.GetVoxelTool();
            if (eTool == null || eTool.GetVoxel(voxelPos) != 0) return false;
            if (eTool.GetVoxel(voxelPos + new Vector3I(0, -1, 0)) == 0) return false;
            Vector3 standWorld = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0f, 0.5f));
            var stand = new PlacedEterniaCrystalStand
            {
                Name = "EterniaCrystalStand",
                VoxelPos = voxelPos,
                Position = standWorld,
            };
            _main.AddChild(stand);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.Play("Menu_Tick", -4f, 0.04f);
            return true;
        }

        // Special case: Crafting Stations (WorkBench, Furnace, IronAnvil, LunarCraftingStation, ...)
        if (selected.ItemId is "WorkBench" or "Furnace" or "IronAnvil" or "DemonAltar" or "CrimsonAltar" or "MythrilAnvil" or "OrichalcumAnvil" or "LunarCraftingStation" or "AdamantiteForge" or "TitaniumForge")
        {
            if (!PlacedStation.CanPlaceAt(_main, selected.ItemId, voxelPos)) return false;
            Vector3 worldPos = PlacedStation.CanonicalWorldPosition(_main, selected.ItemId, voxelPos);
            var station = new PlacedStation
            {
                StationId = selected.ItemId,
                Position = worldPos,
                VoxelPos = voxelPos,
            };
            _main.AddChild(station);
            _main.Network?.NotifyStationPlaced(station);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        if (PlacedChest.IsTrappedChestItem(selected.ItemId))
        {
            using var fTool = _main.Terrain.GetVoxelTool();
            if (fTool == null || fTool.GetVoxel(voxelPos) != 0) return false;
            if (!PlacedChest.CanPlace(_main, voxelPos, true)) return false;
            Vector3 trapPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(1f, 0f, 1f));
            var trappedChest = new PlacedChest
            {
                ChestKey = selected.ItemId,
                Position = trapPos,
                VoxelPos = voxelPos,
                Facing = ChestPlacementFacing(),
            };
            _main.AddChild(trappedChest);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        bool storage = PlacedChest.IsStorage(selected.ItemId);
        if (storage || selected.ItemId is "Chest" or "DefendersForge" or "GoldenChest")
        {
            using var cTool = _main.Terrain.GetVoxelTool();
            if (cTool == null || cTool.GetVoxel(voxelPos) != 0) return false;
            bool dresser = PlacedChest.IsDresserItem(selected.ItemId);
            if (selected.ItemId == "DefendersForge")
            {
                if (!PlacedChest.CanPlaceDefendersForge(_main, voxelPos)) return false;
            }
            else if (dresser ? !PlacedChest.CanPlaceDresser(_main, voxelPos) :
                storage && !PlacedChest.CanPlace(_main, voxelPos, true)) return false;
            float offset = storage && !dresser ? 1f : 0.5f;
            Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(offset, 0, offset));
            var chest = new PlacedChest
            {
                ChestKey = selected.ItemId == "GoldenChest" ? "Golden" :
                    storage ? selected.ItemId : selected.ItemId switch
                    {
                        "DefendersForge" => "DefendersForge",
                        _ => string.Empty,
                    },
                Position = worldPos,
                VoxelPos = voxelPos,
                Facing = dresser || selected.ItemId == "DefendersForge" ? 0 : ChestPlacementFacing(),
            };
            _main.AddChild(chest);
            _main.Network?.NotifyChestPlaced(chest);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        if (_main?.Wiring != null && (selected.ItemId == "Wire" || WiringSystem.IsWiringPlacementItem(selected.ItemId)))
            return TryPlaceWiringItemAt(voxelPos, selected.ItemId);

        // Special case: Background Walls mounted on the air-facing side of solid voxels.
        if (WallCatalog.IsWallItem(selected.ItemId) && _main.Walls != null)
        {
            Vector3I solidCell;
            Vector3I wallNormal;
            if (preferredNormal != Vector3I.Zero)
            {
                wallNormal = preferredNormal;
                solidCell = voxelPos - preferredNormal;
            }
            else
            {
                int wallBoost = TileInteractionBoost(selected.ItemId, placement: true);
                using var wallHit = RaycastTerrain(TileInteractionRayDistanceBlocks(wallBoost));
                if (wallHit == null || !IsInTileInteractionRange(wallHit.Position, wallBoost))
                    return false;
                solidCell = wallHit.Position;
                wallNormal = wallHit.PreviousPosition - wallHit.Position;
            }
            if (!_main.Walls.PlaceWallFromHit(solidCell, solidCell + wallNormal, selected.ItemId))
                return false;
            _main.Network?.NotifyWallPlaced(solidCell, wallNormal, selected.ItemId);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            SoundManager.Play("Dig_0", -5f);
            return true;
        }

        // Special case: Housing and decorative furniture. Platforms are hammerable voxels;
        // GoldenChest is routed to the 40-slot PlacedChest branch above.
        if (PlacedHouseItem.HasModel(selected.ItemId) || selected.ItemId is "WoodenTable" or "WoodenChair" or "WoodenDoor" or
            "GoldenChair" or "GoldenToilet" or "GoldenDoor" or "GoldenTable" or "GoldenBed" or
            "GoldenPiano" or "GoldenDresser" or "GoldenSofa" or "GoldenSink" or "GoldenBathtub" or
            "GoldenWorkbench" or "GoldenClock" or "GoldenLamp" or "GoldenBookcase" or
            "GoldenChandelier" or "GoldenLantern" or "GoldenCandelabra" or "GoldenCandle")
        {
            using var fTool = _main.Terrain.GetVoxelTool();
            if (fTool == null || fTool.GetVoxel(voxelPos) != 0) return false;
            Vector3 worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(0.5f, 0.0f, 0.5f));
            var cells = PlacedHouseItem.FloorSize(selected.ItemId);
            if (cells != Vector2I.Zero)
            {
                if (!PlacedHouseItem.FloorFits(_main, voxelPos, cells)) return false;
                if (cells.X % 2 == 0) worldPos.X += Constants.BlockSize / 2;
                SoundManager.Play("Dig_1", -5f);
            }
            else if (!PlacedHouseItem.CanPlaceSmallDecor(_main, voxelPos, selected.ItemId))
            {
                return false;
            }
            if (PlacedHouseItem.IsPanel(selected.ItemId) && !PlacedHouseItem.CanPlaceDoor(_main, voxelPos)) return false;
            if (PlacedHouseItem.IsFishingCrate(selected.ItemId))
            {
                if (!PlacedChest.CanPlace(_main, voxelPos, false)) return false;
                worldPos = _main.Terrain.ToGlobal((Vector3)voxelPos + new Vector3(1, 0, 1));
            }
            if (PlacedHouseItem.MeshFor(selected.ItemId)?.HasMeta("hanging_banner") == true)
            {
                if (!PlacedHouseItem.CanHang(_main, voxelPos)) return false;
                worldPos = PlacedHouseItem.Attachment(_main, voxelPos, _main.GetVoxelModel(voxelPos + Vector3I.Up));
            }
            var furn = new PlacedHouseItem
            {
                FurnitureId = selected.ItemId,
                Position = worldPos,
                VoxelPos = voxelPos,
            };
            _main.AddChild(furn);
            if (furn.FurnitureId == "EchoMonolith")
                _main.Network?.NotifyEchoMonolithPlaced(furn);
            if (PlacedHouseItem.IsFishingCrate(furn.FurnitureId))
                _main.Network?.NotifyCratePlaced(furn.VoxelPos, furn.FurnitureId);
            if (PlacedHouseItem.IsPanel(furn.FurnitureId))
                _main.Network?.NotifyDoorPlaced(furn);
            if (PlacedHouseItem.IsSyncedFurniture(furn.FurnitureId))
                _main.Network?.NotifyFurniturePlaced(furn);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        // Vanilla moss items convert an existing Stone/GrayBrick tile in place instead of
        // occupying an empty voxel cell (WorldGen.PlaceTile Main.tileMoss branch).
        if (MossConversionSystem.IsMossItem(selected.ItemId))
        {
            using var mossTool = _main.Terrain.GetVoxelTool();
            if (mossTool == null) return false;
            int mossTargetModel = (int)mossTool.GetVoxel(voxelPos);
            if (mossTargetModel <= 0) return false;
            string existingBlockId = Blocks.Id(mossTargetModel);
            if (!MossConversionSystem.TryGetMossPlacement(selected.ItemId, existingBlockId, out string mossBlockId))
                return false;
            int mossModel = Blocks.Model(mossBlockId);
            if (mossModel <= 0) return false;
            mossTool.SetVoxel(voxelPos, (ulong)mossModel);
            _main.MiningSystem?.ClearBlockDamage(voxelPos);
            _main.Persistence?.RecordVoxelEdit(voxelPos, mossModel);
            _main.Network?.NotifyLocalVoxelEdit(voxelPos, mossModel);
            _main.MossSystem?.NotifyBlockChanged(voxelPos, mossModel);
            Inventory.RemoveItem(Inventory.SelectedIndex, 1);
            return true;
        }

        string? blockId = Blocks.BlockIdFromItem(selected.ItemId);
        if (string.IsNullOrEmpty(blockId)) return false;

        int modelId = Blocks.Model(blockId);
        if (modelId <= 0) return false;

        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        int existingModel = (int)tool.GetVoxel(voxelPos);
        if (existingModel != 0 && !Blocks.IsCuttableModel(existingModel)) return false;

        // Avoid placing a block inside the player's own body (2x2x3 block collider)
        Vector3 worldCenter = _main.Terrain.ToGlobal((Vector3)voxelPos + Vector3.One * 0.5f);
        Vector3 delta = worldCenter - GlobalPosition;
        float halfW = GetBodyRadius() + 0.1f;
        float halfH = GetFeetOffsetY() + 0.05f;
        if (Mathf.Abs(delta.X) < halfW && Mathf.Abs(delta.Z) < halfW && delta.Y > -halfH && delta.Y < halfH)
            return false;

        tool.SetVoxel(voxelPos, (ulong)modelId);
        _main.Persistence?.RecordVoxelEdit(voxelPos, modelId);
        _main.Network?.NotifyLocalVoxelEdit(voxelPos, modelId);
        _main.MossSystem?.NotifyBlockChanged(voxelPos, modelId);
        if (BlockPalette.IsTrackBlock(blockId))
            RefreshTrackConnectivity(voxelPos);
        FallingBlockSystem.Ensure(_main).NotifyPlacedBlock(tool, voxelPos);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        return true;
    }

    public Main? MainScene => _main;

    /// <summary>Test override: when enabled, guided weapons steer toward AimOverrideForTest.</summary>
    public bool UseAimOverrideForTest { get; set; }
    public Vector3 AimOverrideForTest { get; set; } = Vector3.Back;
    /// <summary>Current 3D aim direction used by guided magic projectiles (Magic Missile/Rainbow Rod/Flamelash).</summary>
    public Vector3 AimDirection
    {
        get
        {
            if (UseAimOverrideForTest && AimOverrideForTest.LengthSquared() > 0.0001f)
                return AimOverrideForTest.Normalized();
            if (_camera3D != null)
                return -_camera3D.GlobalBasis.Z.Normalized();
            return -GlobalBasis.Z.Normalized();
        }
    }
    public Vector3 AimOrigin => _camera3D != null ? _camera3D.GlobalPosition : GlobalPosition + Vector3.Up * 1.5f;
    /// <summary>Test override for holding the use button (yoyo hover / continuous use).</summary>
    public bool UseHeldOverrideForTest { get; set; }
    public bool UseInputHeld => UseHeldOverrideForTest || Input.IsMouseButtonPressed(MouseButton.Left);
    /// <summary>Script-accessible bridge for the in-game Autofire option (GameSettings.AutoReuseAllItems).</summary>
    public bool AutoReuseAllItemsForTest
    {
        get => GameSettings.AutoReuseAllItems;
        set => GameSettings.AutoReuseAllItems = value;
    }
    /// <summary>Whether the currently selected item would repeat while the use button is held.</summary>
    public bool SelectedItemAllowsHeldUse => AutoReuseRules.AllowsHeldUse(Inventory.SelectedItem, GameSettings.AutoReuseAllItems);
    public static void ResetWeaponHitImmunity() => items.WeaponHitImmunity.Reset();
    public void ClearWeaponHitImmunityForTest() => items.WeaponHitImmunity.Reset();
    public void ResetUseCooldownForTest() => _useCooldown = 0f;

    public HashSet<string> GetNearbyStations(float maxDistance = 6.5f)
    {
        var result = new HashSet<string>();
        var tree = GetTree();
        if (tree == null) return result;
        foreach (var node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation st && GodotObject.IsInstanceValid(st)
                && st.GlobalPosition.DistanceTo(GlobalPosition) <= maxDistance)
            {
                result.Add(st.StationId);
                // Vanilla tile 26 styles (Demon/Crimson Altar) both satisfy DemonAltar recipes.
                if (PlacedStation.IsAltarStation(st.StationId)) result.Add("DemonAltar");
            }
        }
        // Tile 18 styles share the vanilla WorkBench recipe adjacency.
        foreach (var node in tree.GetNodesInGroup("placed_workbench"))
        {
            if (node is PlacedHouseItem bench && bench.GlobalPosition.DistanceTo(GlobalPosition) <= maxDistance)
            {
                result.Add("WorkBench");
                break;
            }
        }
        return result;
    }

    public bool HasNearbyStation(string stationId) => GetNearbyStations().Contains(stationId);

    public PlacedEterniaCrystalStand? FindNearbyEterniaStand(float maxDistance = 8f)
    {
        var tree = GetTree();
        if (tree == null) return null;
        PlacedEterniaCrystalStand? best = null;
        float bestSquared = maxDistance * maxDistance;
        foreach (var node in tree.GetNodesInGroup("placed_eternia_stand"))
        {
            if (node is not PlacedEterniaCrystalStand stand || !GodotObject.IsInstanceValid(stand)) continue;
            float d = stand.GlobalPosition.DistanceSquaredTo(GlobalPosition);
            if (d <= bestSquared)
            {
                bestSquared = d;
                best = stand;
            }
        }
        return best;
    }

    public PlacedEterniaCrystalStand? FindEterniaStandAt(Vector3I voxelPos)
    {
        var tree = GetTree();
        if (tree == null) return null;
        foreach (var node in tree.GetNodesInGroup("placed_eternia_stand"))
        {
            if (node is PlacedEterniaCrystalStand stand && GodotObject.IsInstanceValid(stand) &&
                stand.VoxelPos == voxelPos)
                return stand;
        }
        return null;
    }

    /// <summary>
    /// Vanilla tile 464 interaction: using a placed War Table grants the Strategist buff
    /// (buff 348, 108000 ticks = 1800 s, +1 max sentry). Interacting again refreshes it.
    /// </summary>
    public bool TryUseWarTableNearby() => TryUseWarTableNearby(3.5f);

    public bool TryUseWarTableNearby(float maxDistance)
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("placed_station"))
        {
            if (node is PlacedStation table && GodotObject.IsInstanceValid(table) &&
                table.StationId == "WarTable" &&
                table.GlobalPosition.DistanceTo(GlobalPosition) <= maxDistance)
            {
                ApplyBuff("WarTable", 1800f);
                SoundManager.Play("Menu_Tick", -4f, 0.04f);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Eternia Crystal Stand interaction during the Old One's Army between-wave wait:
    /// cuts the remaining countdown to 1 second when within melee interaction range of the
    /// crystal or stand (vanilla DD2Event.RequestToSkipWaitTime / AttemptToSkipWaitTime).
    /// </summary>
    public bool TrySkipOldOnesArmyWaveByInteraction()
    {
        var events = _main?.WorldEvents;
        if (events == null || events.ActiveInvasion != "OldOnesArmy" || !events.OldOnesArmyBetweenWaves)
            return false;
        bool near = false;
        foreach (Node node in GetTree().GetNodesInGroup("eternia_crystal"))
        {
            if (node is Node3D crystal && GodotObject.IsInstanceValid(crystal) &&
                crystal.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= 5.0f * 5.0f)
            {
                near = true;
                break;
            }
        }
        if (!near)
        {
            foreach (Node node in GetTree().GetNodesInGroup("placed_eternia_stand"))
            {
                if (node is PlacedEterniaCrystalStand stand && GodotObject.IsInstanceValid(stand) &&
                    stand.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= 5.0f * 5.0f)
                {
                    near = true;
                    break;
                }
            }
        }
        if (!near) return false;
        if (!events.TrySkipOldOnesArmyWaveDelay()) return false;
        SoundManager.PlayMagic();
        return true;
    }

    /// <summary>
    /// Place the selected Eternia Crystal on a nearby Eternia Crystal Stand, starting the
    /// Old One's Army event. Requires Golem defeated (Tier 3 entry preserved from COM-17).
    /// </summary>
    public bool TryPlaceEterniaCrystal()
    {
        if (_main == null || !IsInsideTree()) return false;
        if (Inventory.SelectedItem?.ItemId != "DD2ElderCrystal") return false;
        var events = _main.WorldEvents;
        if (events == null || !string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return false;
        if (GetTree().GetNodesInGroup("eternia_crystal").Count > 0) return false;
        var stand = FindNearbyEterniaStand();
        if (stand == null) return false;
        if (!events.IsOldOnesArmyArenaValid(stand.VoxelPos))
        {
            string warning = TranslationServer.Translate("Main.DungeonDefenders2.BartenderWarning").ToString();
            _main.MainGameUi?.PushStatusMessage(warning, new Color("ffff00"));
            return false;
        }

        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        var crystal = new EterniaCrystal
        {
            Name = "EterniaCrystal",
            Stand = stand,
        };
        _main.AddChild(crystal);
        crystal.GlobalPosition = stand.CrystalAnchor;
        events.StartInvasion("OldOnesArmy");
        SoundManager.PlayMagic();
        return true;
    }

    private int ChestPlacementFacing()
    {
        Vector3 lookForward = _camera3D != null ? -_camera3D.GlobalBasis.Z : -GlobalBasis.Z;
        Vector3 towardPlayer = new Vector3(-lookForward.X, 0f, -lookForward.Z);
        if (towardPlayer.LengthSquared() < 1e-4f)
            towardPlayer = new Vector3(GlobalBasis.Z.X, 0f, GlobalBasis.Z.Z);
        return PlacedChest.CardinalFacingToward(towardPlayer);
    }

    private PlacedChest? TargetStorage(Vector3 from, Vector3 end)
    {
        PlacedChest? closest = null;
        float best = float.PositiveInfinity;
        foreach (var node in GetTree().GetNodesInGroup("storage_chests"))
        {
            if (node is not PlacedChest chest || chest.GetParent() != _main || chest.IsQueuedForDeletion()) continue;
            if (!chest.Bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(chest.Bounds.GetCenter());
            if (distance >= best) continue;
            closest = chest;
            best = distance;
        }
        return closest;
    }

    public PlacedChest? FindNearestChest(float maxDistance = 4.5f)
    {
        var tree = GetTree();
        if (tree == null) return null;
        PlacedChest? best = null;
        float bestDist = maxDistance;
        foreach (var node in tree.GetNodesInGroup("placed_chest"))
        {
            if (node is PlacedChest ch && GodotObject.IsInstanceValid(ch) && !ch.IsQueuedForDeletion() && ch.GetParent() == _main)
            {
                float d = ch.GlobalPosition.DistanceTo(GlobalPosition);
                if (d <= bestDist)
                {
                    bestDist = d;
                    best = ch;
                }
            }
        }
        return best;
    }

    public const float TalkRange = 6.5f;

    // Both camera modes pick the first physical object under the pointer. A second
    // check from the character prevents a raised third-person camera talking over walls.
    public entities.npcs.Npc? NpcAtScreenPoint(Vector2 point)
    {
        if (!Enable || _camera3D == null || !IsInsideTree()) return null;
        var origin = _camera3D.ProjectRayOrigin(point);
        var end = origin + _camera3D.ProjectRayNormal(point) * (TalkRange + origin.DistanceTo(GlobalPosition) + 1f);
        var hit = RayTarget(origin, end) as entities.npcs.Npc;
        return CanTalkTo(hit) ? hit : null;
    }

    /// <summary>
    /// Convert a screen-space click to the first air voxel cell along the camera ray
    /// (used by the Equipment menu Housing query/assign cursor).
    /// </summary>
    public bool TryGetHousingCellAtScreen(Vector2 point, out Vector3I cell, float maxBlocks = 80f)
    {
        cell = Vector3I.Zero;
        if (!Enable || _main?.Terrain == null || _camera3D == null) return false;
        Vector3 from = _camera3D.ProjectRayOrigin(point);
        Vector3 direction = _camera3D.ProjectRayNormal(point);
        using var tool = _main.Terrain.GetVoxelTool();
        if (tool == null) return false;
        using var hit = tool.Raycast(from, direction, maxBlocks * Constants.BlockSize);
        if (hit != null)
        {
            cell = hit.PreviousPosition;
            return true;
        }
        Vector3 fallback = from + direction * 12f;
        cell = (Vector3I)_main.Terrain.ToLocal(fallback).Floor();
        return true;
    }

    private GodotObject? RayTarget(Vector3 from, Vector3 to)
    {
        var query = PhysicsRayQueryParameters3D.Create(from, to, uint.MaxValue, [GetRid()]);
        var result = GetWorld3D().DirectSpaceState.IntersectRay(query);
        return result.TryGetValue("collider", out var collider) ? collider.AsGodotObject() : null;
    }

    public bool CanTalkTo(entities.npcs.Npc? npc)
    {
        if (npc == null || !GodotObject.IsInstanceValid(npc) || npc.IsQueuedForDeletion() ||
            npc.IsDead || !npc.IsInsideTree() || !IsInsideTree() ||
            GlobalPosition.DistanceSquaredTo(npc.GlobalPosition) > TalkRange * TalkRange) return false;
        var eye = GlobalPosition + Vector3.Up * FirstPersonEyeHeight;
        var target = npc.GlobalPosition + Vector3.Up * 0.35f;
        return RayTarget(eye, target) == npc || eye.DistanceSquaredTo(target) < 0.25f;
    }

    public bool BuyItem(string itemId, long copperPrice)
    {
        if (copperPrice <= 0 || !Inventory.CanAdd(itemId) || !Inventory.SpendCopperValue(copperPrice)) return false;
        Inventory.AddItem(itemId, 1);
        return true;
    }

    public long NurseCost => Health >= EffectiveMaxHealth ? 0 : Math.Max(50, (EffectiveMaxHealth - Health) * 2L);

    public bool HealAtNurse()
    {
        if (NurseCost == 0 || !Inventory.SpendCopperValue(NurseCost)) return false;
        Health = EffectiveMaxHealth;
        return true;
    }

    public long TotalCopperCoins => Inventory.GetTotalCopperValue();
    public void SetCoinPurseCopper(long totalCopper) => Inventory.SetTotalCopperValue(totalCopper);

    public int SelectedSlot => Inventory.SelectedIndex;
    public void SelectHotbarSlot(int index) => Inventory.SelectedIndex = Math.Clamp(index, 0, Inventory.HotbarSize - 1);

    public bool SelectItemById(string itemId)
    {
        for (int i = 0; i < Inventory.HotbarSize; i++)
        {
            if (Inventory.Main[i]?.ItemId == itemId)
            {
                Inventory.SelectedIndex = i;
                return true;
            }
        }
        for (int i = Inventory.HotbarSize; i < Inventory.MainSlots; i++)
        {
            if (Inventory.Main[i]?.ItemId == itemId)
            {
                Inventory.SwapSlots(i, 0);
                Inventory.SelectedIndex = 0;
                return true;
            }
        }
        return false;
    }

    /// <summary>True when the item is routed through the generic placed-furniture model path.</summary>
    public bool HasPlacedFurnitureModel(string itemId) => PlacedHouseItem.HasModel(itemId);

    public int CountInventoryItem(string itemId) => Inventory.CountItem(itemId);

    public bool CraftItem(string resultItemId) =>
        CraftingSystem.TryCraftById(Inventory, resultItemId, IsInGraveyardZone());

    /// <summary>Test helper preserving old recipe-craft assertions inside the Ecto Mist environment condition.</summary>
    public bool CraftItemInGraveyardForTest(string resultItemId) =>
        CraftingSystem.TryCraftById(Inventory, resultItemId, true);

    /// <summary>Localized station + environment requirement text for the given recipe.</summary>
    public string RecipeRequirementText(string resultItemId)
    {
        foreach (var recipe in CraftingSystem.AllRecipes())
            if (recipe.ResultItemId == resultItemId)
                return CraftingSystem.RequirementsText(recipe);
        return string.Empty;
    }

    public void GiveItem(string itemId, int amount) => Inventory.AddItem(itemId, amount);

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 1774: Player.OpenGoodieBag rewards.</summary>
    public void OpenGoodieBag()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in GoodieBagLoot.Roll(Next))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 1869: Player.OpenPresent rewards.</summary>
    public void OpenPresent()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        bool hardmode = _main?.IsHardmode == true;
        foreach (var (itemId, amount) in PresentLoot.Roll(Next, hardmode))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 3093: Player.OpenHerbBag.</summary>
    public void OpenHerbBag()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in ContainerLoot.RollHerbBag(Next))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 4345: Player.OpenCanofWorms.</summary>
    public void OpenCanOfWorms()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in ContainerLoot.RollCanOfWorms(Next))
            Inventory.AddItem(itemId, amount);
    }

    /// <summary>Vanilla ItemSlot.TryOpenContainer item 4410: Player.OpenOyster.</summary>
    public void OpenOyster()
    {
        int Next(int max) => max <= 1 ? 0 : GD.RandRange(0, max - 1);
        foreach (var (itemId, amount) in ContainerLoot.RollOyster(Next))
            Inventory.AddItem(itemId, amount);
    }

    // ── Torch God's Favor (player .plr flags UnlockedBiomeTorches / UsingBiomeTorches) ──
    public bool UnlockedBiomeTorches => Profile?.UnlockedBiomeTorches ?? false;
    public bool UsingBiomeTorches
    {
        get => Profile?.UsingBiomeTorches ?? false;
        set
        {
            if (Profile != null) Profile.UsingBiomeTorches = value;
        }
    }

    /// <summary>
    /// Vanilla ItemCheck_UseTorchGodsFavor (item 5043): consumes the favor once, unlocks the
    /// biome torch swap toggle to the left of the inventory, enables it, unlocks the Torch God
    /// achievement and refreshes held torch visuals.
    /// </summary>
    public bool IsAchievementUnlocked(string id) => achievements.AchievementManager.IsUnlocked(id);

    /// <summary>Round-trip the additive .plr UnlockedBiomeTorches/UsingBiomeTorches fields through PlrFile.</summary>
    public bool VerifyTorchGodSaveRoundTripForTest(string playerName)
    {
        var file = new PlrFile();
        try
        {
            file.Save(playerName, this);
            if (Profile != null)
            {
                Profile.UnlockedBiomeTorches = false;
                Profile.UsingBiomeTorches = false;
            }
            file.Load(playerName, this);
            return UnlockedBiomeTorches && UsingBiomeTorches;
        }
        finally
        {
            PlrFile.DeletePlayer(playerName);
        }
    }

    public bool TryUseTorchGodsFavor()
    {
        if (UnlockedBiomeTorches || Profile == null) return false;
        Profile.UnlockedBiomeTorches = true;
        Profile.UsingBiomeTorches = true;
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        achievements.AchievementManager.Unlock("GAIN_TORCH_GODS_FAVOR");
        ResetHeldTorchStyleCache();
        _mainGameUi?.RefreshAllHud();
        PlayItemUseOrSound("TorchGodsFavor", "Menu_Tick", -3f, 0.04f);
        return true;
    }

    public void ResetHeldTorchStyleCache()
    {
        _lastHeldItemId = string.Empty;
        _lastHeldIconItemId = string.Empty;
        _lastHeldTorchLit = false;
        _cachedBiomeTorchStyle = -1;
        _torchBiomeStyleTimer = 0f;
    }

    /// <summary>Empty every main inventory slot (used by tests and character reset flows).</summary>
    public void ClearMainInventory()
    {
        for (int i = 0; i < Inventory.MainSlots; i++)
            Inventory.Main[i].Clear();
    }

    private bool RequestMechdusaSpawn()
    {
        if (_main?.Network == null) return false;
        _main.Network.RequestBossSpawn("Mechdusa");
        return true;
    }

    public void UseSelectedItem() => PerformAttack();
    public bool TryCastMagicWeaponForTest(string itemId, int baseDamage) =>
        TryCastMagicWeapon(itemId, baseDamage);

    /// <summary>Right-click Portal Gun alternate fire: shoots a blue (form 1) portal bolt.</summary>
    public bool UsePortalGunAlternate()
    {
        if (Inventory.SelectedItem?.ItemId != "PortalGun") return false;
        bool fired = FirePortalGun(true);
        _useCooldown = 0.25f;
        return fired;
    }

    /// <summary>
    /// Fires the vanilla Portal Gun bolt (projectile 601) at the voxel surface under the
    /// camera crosshair. On arrival the bolt requests portal placement (projectile 602):
    /// form 0 orange (left click) or form 1 blue (right click).
    /// </summary>
    public bool FirePortalGun(bool bluePortal)
    {
        if (_main?.Terrain == null || _camera3D == null) return false;
        var hit = RaycastTerrain(24f);
        if (hit == null) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (!PortalGate.TryResolveSurface(_main, hit.Position, _camera3D.GlobalPosition, forward,
                out Vector3 localSurfacePoint, out Vector3 normal, out _))
            return false;
        Vector3 faceWorld = _main.Terrain.ToGlobal((Vector3)hit.Position + localSurfacePoint);
        Vector3 start = _camera3D.GlobalPosition + forward * 0.85f;
        Vector3 target = faceWorld + normal * 0.08f;
        var bolt = new PortalBoltProjectile
        {
            Name = bluePortal ? "PortalBoltBlue" : "PortalBoltOrange",
            OwnerPlayer = this,
            StartPosition = start,
            TargetPosition = target,
            SupportCell = hit.Position,
            SurfaceNormal = normal,
            LocalSurfacePoint = localSurfacePoint,
            Form = bluePortal ? 1 : 0,
        };
        _main.AddChild(bolt);
        bolt.GlobalPosition = start;
        SoundManager.PlayMagic();
        return true;
    }

    /// <summary>Called by the portal bolt on arrival; routes through host-authoritative networking.</summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form)
    {
        Vector3 axis = PortalGate.CoerceAxisNormal(normal);
        RequestPortalPlacement(supportCell, axis, form, PortalGate.DefaultLocalPoint(axis));
    }

    /// <summary>Places a portal on an exact support-cell local surface point (hammered shapes/slopes).</summary>
    public void RequestPortalPlacement(Vector3I supportCell, Vector3 normal, int form, Vector3 localSurfacePoint)
    {
        if (_main == null) return;
        if (_main.Network != null)
            _main.Network.RequestPortalPlacement(supportCell, normal, form, localSurfacePoint);
        else
            PortalGate.Spawn(_main, 1, form, supportCell, normal, localSurfacePoint, false, -1);
    }

    public bool FireGrapplingHook() =>
        !HasBuff("Stoned") && SpecialEquip != null &&
        SpecialEquip.TryFireHook(_camera3D, _main?.Terrain, Inventory.SelectedItem?.ItemId);

    /// <summary>Block-counting biome resolved around the player's current position.</summary>
    public string GetPlayerBiome()
    {
        if (_main?.Graveyard?.ZoneActive == true) return "Graveyard";
        if (_main?.Terrain == null) return "Forest";
        try
        {
            using var tool = _main.Terrain.GetVoxelTool();
            if (tool == null) return "Forest";
            var voxel = (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
            return BiomeDetector.GetBiome(voxel, tool);
        }
        catch
        {
            return "Forest";
        }
    }

    /// <summary>
    /// Vanilla SceneMetrics zone set: independent biomes can overlap (e.g. ZoneSnow stays
    /// true in a Hardmode corrupted snow biome because tiles 163/164/200 count toward Snow),
    /// unlike GetPlayerBiome's single priority winner used for spawn tables and music.
    /// </summary>
    public HashSet<string> GetActiveBiomes()
    {
        if (_main?.Graveyard?.ZoneActive == true) return new HashSet<string> { "Graveyard" };
        if (_main?.Terrain == null) return new HashSet<string> { "Forest" };
        try
        {
            using var tool = _main.Terrain.GetVoxelTool();
            if (tool == null) return new HashSet<string> { "Forest" };
            var voxel = (Vector3I)_main.Terrain.ToLocal(GlobalPosition).Floor();
            return BiomeDetector.GetBiomeSet(voxel, tool);
        }
        catch
        {
            return new HashSet<string> { "Forest" };
        }
    }

    /// <summary>GDScript/test marshallable view of GetActiveBiomes in biome priority order.</summary>
    public string[] GetActiveBiomeIds()
    {
        var active = GetActiveBiomes();
        var ordered = new List<string>();
        foreach (var biome in BiomeRegistry.PriorityOrder)
            if (active.Contains(biome)) ordered.Add(biome);
        if (ordered.Count == 0)
            foreach (var biome in active) ordered.Add(biome);
        return ordered.ToArray();
    }

    /// <summary>Vanilla Player.ZoneGraveyard (SceneMetrics.ZoneGraveyard).</summary>
    public bool IsInGraveyardZone() => _main?.Graveyard?.ZoneActive == true;

    /// <summary>True when the block-counting biome scan around the player resolves to Hallow.</summary>
    public bool IsInHallowZone() => GetPlayerBiome() == "Hallow";

    /// <summary>True when the block-counting biome scan around the player resolves to Snow.</summary>
    public bool IsInSnowZone() => GetPlayerBiome() == "Snow";

    private void ThrowGelBalloon()
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var balloon = new MagicProjectile
        {
            Position = _camera3D.GlobalPosition + forward * 0.8f,
            Velocity = forward * 12f + Vector3.Up * 1.6f,
            Damage = 0,
            PierceRemaining = 1,
            GravityScale = 0.35f,
            BoltColor = new Color(1f, 0.54f, 0.9f),
            Kind = DamageType.Ranged,
            OwnerPlayer = this,
            SpriteName = "Projectile_936",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.04f,
            SpriteFps = 8f,
        };
        _main.AddChild(balloon);
        PlayItemUseOrSound("GelBalloon", "Item_1", -6f, 0.08f);
    }

    private void ThrowAffectionPotion(string itemId)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var projectile = CreateAffectionPotionProjectile(itemId,
            _camera3D.GlobalPosition + forward * 0.8f,
            forward * (9f * 0.03125f * 60f));
        _main.AddChild(projectile);
        PlayItemUseOrSound(itemId, "Item_1", -6f, 0.08f);
    }

    private MagicProjectile CreateAffectionPotionProjectile(string itemId, Vector3 origin, Vector3 velocity)
    {
        bool love = itemId == "LovePotion";
        return new MagicProjectile
        {
            Name = love ? "LovePotionProjectile" : "StinkPotionProjectile",
            Position = origin,
            Velocity = velocity,
            Damage = 0,
            Kind = DamageType.Ranged,
            PierceRemaining = 1,
            // Vanilla Projectile 370/371 (aiStyle 2): shootSpeed 9 px/tick, no gravity for first 15 ticks,
            // then velocity.Y += 0.3 px/tick^2 and velocity.X *= 0.98 (cap 32 px/tick).
            GravityScale = 0.3f * 3600f / 32f / 9.8f,
            GravityDelaySeconds = 15f / 60f,
            AirDragPerTick = 0.98f,
            MaxFallSpeed = 32f * 0.03125f * 60f,
            LifeSeconds = 60f, // vanilla Projectile.timeLeft = 3600 ticks
            CollisionRadius = 7f * 0.03125f, // 14x14 px hitbox
            SpriteName = love ? "Projectile_370" : "Projectile_371",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            OwnerPlayer = this,
            ShatterStatusBuffId = love ? "Lovestruck" : "Stinky",
            ShatterRadius = 80f * 0.03125f, // vanilla 80 px
            ShatterDuration = 1800f / 60f, // vanilla 1800 ticks = 30 s
            ShatterOnTerrain = true,
        };
    }

    private void ThrowChumBucket()
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        ThrowChumBucketAt(_camera3D.GlobalPosition + forward * 0.8f,
            forward * ChumBucketProjectile.ShootSpeed);
        PlayItemUseOrSound("ChumBucket", "Item_1", -6f, 0.08f);
    }

    private ChumBucketProjectile? ThrowChumBucketAt(Vector3 origin, Vector3 velocity)
    {
        if (_main == null) return null;
        var projectile = new ChumBucketProjectile
        {
            Name = "ChumBucketProjectile",
            Velocity = velocity,
            OwnerPlayer = this,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = origin;
        return projectile;
    }

    /// <summary>Test/showcase helper: spawn a thrown Chum Bucket projectile with explicit origin/velocity.</summary>
    public ChumBucketProjectile? ThrowChumBucketForTest(Vector3 origin, Vector3 velocity) =>
        ThrowChumBucketAt(origin, velocity);

    /// <summary>Test/showcase helper: spawn a thrown Love/Stink potion with explicit origin and velocity.</summary>
    public MagicProjectile? ThrowAffectionPotionForTest(string itemId, Vector3 origin, Vector3 velocity)
    {
        if (_main == null || itemId is not ("LovePotion" or "StinkPotion")) return null;
        var projectile = CreateAffectionPotionProjectile(itemId, origin, velocity);
        _main.AddChild(projectile);
        return projectile;
    }

    public bool ToggleMount()
    {
        if (HasBuff("Stoned")) return false;
        SitUp();
        return SpecialEquip != null && SpecialEquip.ToggleMount();
    }

    public SummonMinion? SpawnPlayerMinion(string staffId, int baseDamage) =>
        SpawnPlayerMinionCore(staffId, baseDamage, true);

    private SummonMinion? SpawnPlayerMinionCore(string staffId, int baseDamage, bool playSound)
    {
        if (_main == null) return null;
        _activeMinions.RemoveAll(m => !GodotObject.IsInstanceValid(m));
        int maxMinions = Math.Max(1, MaxMinionCount);
        while (_activeMinions.Count >= maxMinions && _activeMinions.Count > 0)
        {
            _activeMinions[0].QueueFree();
            _activeMinions.RemoveAt(0);
        }
        string kind = staffId switch
        {
            "ImpStaff" => "Imp",
            "OpticStaff" => "MiniTwin",
            "PygmyStaff" => "Pygmy",
            "TempestStaff" => "Sharknado",
            "EmpressBlade" => "Terraprisma",
            "Smolstar" => "EnchantedDagger",
            "RavenStaff" => "Raven",
            "PirateStaff" => "Pirate",
            "XenoStaff" => "Xeno",
            _ => "BabySlime",
        };
        var minion = new SummonMinion
        {
            Name = $"Minion_{kind}_{_activeMinions.Count}",
            OwnerPlayer = this,
            MinionKind = kind,
            BaseDamage = baseDamage,
            SlotIndex = _activeMinions.Count,
            Position = GlobalPosition + new Vector3(1.2f, 1.0f, 0f),
        };
        _main.AddChild(minion);
        _activeMinions.Add(minion);
        if (playSound && !TryPlayItemUseSound(staffId, -5f))
            SoundManager.PlayMagic();
        return minion;
    }

    /// <summary>Classic Terraria Goblin Tinkerer Reforge: spends 50 copper and rolls a new prefix on the selected item.</summary>
    public int ReforgeSelectedItem(bool requireCoins = true) =>
        ReforgeStack(Inventory.SelectedItem, requireCoins);

    /// <summary>Reforge an arbitrary weapon/tool/accessory stack (used by the Goblin Tinkerer UI).</summary>
    public int ReforgeStack(ItemStack? stack, bool requireCoins = true)
    {
        if (stack == null || stack.IsEmpty || stack.Type == null) return 0;
        var type = stack.Type;
        if (!ItemPrefix.CanReforge(type)) return 0;
        var cat = type.Category;
        if (requireCoins && !Inventory.SpendCopperValue(ItemPrefix.ReforgeCostCopper)) return 0;

        int next = ItemPrefix.RollDifferent(cat, stack.PrefixId, type, stack.ItemId);
        stack.PrefixId = next;
        SoundManager.PlayCoins();
        return next;
    }

    public int GetSelectedPrefixId() => Inventory.SelectedItem?.PrefixId ?? 0;

    public int GetInventoryItemPrefix(string itemId)
    {
        foreach (var stack in Inventory.Main)
            if (!stack.IsEmpty && stack.ItemId == itemId) return stack.PrefixId;
        return 0;
    }

    public void SetHeldCursorForTest(string? itemId, int amount = 1, int prefixId = 0) =>
        Inventory.Held = string.IsNullOrEmpty(itemId) || amount <= 0
            ? ItemStack.Empty
            : new ItemStack(itemId, amount, prefixId);

    public string HeldCursorItemIdForTest => Inventory.Held.ItemId ?? string.Empty;
    public int HeldCursorAmountForTest => Inventory.Held.IsEmpty ? 0 : Inventory.Held.Amount;
    public int HeldCursorPrefixForTest => Inventory.Held.IsEmpty ? 0 : Inventory.Held.PrefixId;

    public string MainSlotItemForTest(int slot) =>
        slot >= 0 && slot < Inventory.MainSlots ? Inventory.Main[slot].ItemId ?? string.Empty : string.Empty;

    public int MainSlotPrefixForTest(int slot) =>
        slot >= 0 && slot < Inventory.MainSlots && !Inventory.Main[slot].IsEmpty ? Inventory.Main[slot].PrefixId : -1;

    public bool MainSlotFavoriteForTest(int slot) =>
        slot >= 0 && slot < Inventory.MainSlots && !Inventory.Main[slot].IsEmpty && Inventory.Main[slot].IsFavorite;

    public void SetMainSlotFavoriteForTest(int slot, bool favorite)
    {
        if (slot >= 0 && slot < Inventory.MainSlots && !Inventory.Main[slot].IsEmpty)
            Inventory.Main[slot].IsFavorite = favorite;
    }

    public void GiveFavoriteItemForTest(string itemId, int amount, int prefixId)
    {
        Inventory.AddItem(itemId, amount, prefixId, isFavorite: true);
    }

    public string EquippedArmorItemForTest(int row, bool vanity = false)
    {
        var stack = vanity
            ? (row >= 0 && row < Equipment.VanityArmor.Length ? Equipment.VanityArmor[row] : ItemStack.Empty)
            : (row == 0 ? Equipment.HeadArmor : row == 1 ? Equipment.BodyArmor : row == 2 ? Equipment.LegsArmor : ItemStack.Empty);
        return stack.IsEmpty ? string.Empty : stack.ItemId ?? string.Empty;
    }

    public int EquippedArmorPrefixForTest(int row, bool vanity = false)
    {
        var stack = vanity
            ? (row >= 0 && row < Equipment.VanityArmor.Length ? Equipment.VanityArmor[row] : ItemStack.Empty)
            : (row == 0 ? Equipment.HeadArmor : row == 1 ? Equipment.BodyArmor : row == 2 ? Equipment.LegsArmor : ItemStack.Empty);
        return stack.IsEmpty ? -1 : stack.PrefixId;
    }

    public string EquippedAccessoryItemForTest(int slot, bool vanity = false)
    {
        var array = vanity ? Equipment.VanityAccessories : Equipment.Accessories;
        return slot >= 0 && slot < array.Length && !array[slot].IsEmpty
            ? array[slot].ItemId ?? string.Empty : string.Empty;
    }

    public int EquippedAccessoryPrefixForTest(int slot, bool vanity = false)
    {
        var array = vanity ? Equipment.VanityAccessories : Equipment.Accessories;
        return slot >= 0 && slot < array.Length && !array[slot].IsEmpty
            ? array[slot].PrefixId : -1;
    }

    public bool EquipAccessoryWithPrefix(string accessoryId, int prefixId)
    {
        if (!EquipAccessory(accessoryId)) return false;
        for (int i = 0; i < Equipment.Accessories.Length; i++)
        {
            if (Equipment.Accessories[i].ItemId == accessoryId)
            {
                Equipment.Accessories[i].PrefixId = prefixId;
                break;
            }
        }
        return true;
    }

    public bool IsLightPetVisible() => SpecialEquip?.GetNodeOrNull<Node3D>("ShadowOrbPet")?.Visible == true;

    private float QuiverVelocityMultiplier => Equipment.HasMagicQuiver ? 1.1f : 1f;
    private float QuiverKnockbackMultiplier => Equipment.HasMagicQuiver ? 1.1f : 1f;
    private int ArrowAmmoFlatDamageBonus =>
        (Equipment.HasMoltenQuiver ? 2 : 0) + (Equipment.HasSharpBarb ? 1 : 0);

    private bool ConsumeArrow()
    {
        float saveChance = Equipment.GetAmmoSaveChanceForAmmo("arrow");
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        for (int i = 0; i < Inventory.Ammo.Length; i++)
        {
            var stack = Inventory.Ammo[i];
            if (!stack.IsEmpty && stack.ItemId == "WoodenArrow")
            {
                if (!saved)
                {
                    stack.Amount--;
                    if (stack.Amount <= 0) Inventory.Ammo[i] = ItemStack.Empty;
                }
                return true;
            }
        }
        if (Inventory.CountItem("WoodenArrow") <= 0) return false;
        if (saved) return true;
        return Inventory.ConsumeItem("WoodenArrow", 1);
    }

    private bool TryConsumeAmmo(string ammoKind, float weaponSaveChance, out int ammoDamage)
    {
        ammoDamage = 0;
        string? ammoId = ammoKind switch
        {
            "bullet" => "MusketBall",
            "rocket" => "RocketI",
            "candyCorn" => "CandyCorn",
            "jackOLantern" => "ExplosiveJackOLantern",
            "stake" => "Stake",
            "gel" => "Gel",
            _ => null,
        };
        if (ammoId == null) return false;
        // Independent vanilla no-consume rolls: armor/accessory (plus quiver for
        // Arrow/Stake only) ammo save + weapon-specific chance.
        float equipmentSave = Equipment.GetAmmoSaveChanceForAmmo(ammoKind);
        float saveChance = 1f - (1f - Mathf.Clamp(equipmentSave, 0f, 1f)) *
            (1f - Mathf.Clamp(weaponSaveChance, 0f, 1f));
        bool saved = saveChance > 0f && GD.Randf() < saveChance;
        for (int i = 0; i < Inventory.Ammo.Length; i++)
        {
            var stack = Inventory.Ammo[i];
            if (stack.IsEmpty || stack.ItemId != ammoId) continue;
            ammoDamage = ItemRegistry.Get(ammoId).Damage;
            if (!saved)
            {
                stack.Amount--;
                if (stack.Amount <= 0) Inventory.Ammo[i] = ItemStack.Empty;
            }
            return true;
        }
        if (Inventory.CountItem(ammoId) <= 0) return false;
        ammoDamage = ItemRegistry.Get(ammoId).Damage;
        if (!saved)
            Inventory.ConsumeItem(ammoId, 1);
        return true;
    }

    private bool TryFireGun(string itemId, int baseDamage)
    {
        if (_camera3D == null || _main == null) return false;
        (string ammoKind, float weaponSaveChance, float speed, string sprite, int frames,
            float pixel, float fps, float explosionRadius, Color color, int critBonus, float knockback, float life) = itemId switch
            {
                "SDMG" => ("bullet", 2f / 3f, 34f, "", 1, 0.03f, 12f, 0f,
                    new Color(1.0f, 0.86f, 0.35f), 10, 2.5f, 2.0f),
                "Celeb2" => ("rocket", 0.5f, 22f, "Projectile_714", 7, 0.03f, 14f, 2.8f,
                    new Color(1.0f, 0.58f, 0.22f), 0, 6.0f, 4.0f),
                // Vanilla Pew-matic Horn: useAmmo Bullet, shoot 968, shootSpeed 14, knockBack 1.
                "PewMaticHorn" => ("bullet", 0f, 26.25f, "Projectile_968", 24, 0.03125f, 30f, 0f,
                    new Color(0.95f, 0.86f, 0.55f), 0, 1.0f, 1.6f),
                _ => ("", 0f, 0f, "", 1, 0.03f, 8f, 0f, Colors.White, 0, 3.5f, 2.0f),
            };
        if (ammoKind.Length == 0) return false;
        if (!TryConsumeAmmo(ammoKind, weaponSaveChance, out int ammoDamage)) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        if (itemId == "SDMG")
        {
            // Vanilla SDMG ±40/2000 = ±0.02 rad horizontal/vertical inaccuracy.
            forward = forward.Rotated(Vector3.Up, (GD.Randf() - 0.5f) * 0.02f);
        }
        var projectile = new GunProjectile
        {
            Name = itemId switch
            {
                "SDMG" => "SDMGBullet",
                "PewMaticHorn" => "PewMaticHornShot",
                _ => "CelebrationRocket",
            },
            Position = _camera3D.GlobalPosition + forward * 0.9f,
            Velocity = forward * speed,
            Damage = ComputeRangedDamage(baseDamage + ammoDamage),
            CritChance = RangedCritChance + critBonus + SelectedItemPrefixCritBonus,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            OwnerPlayer = this,
            Kind = DamageType.Ranged,
            Knockback = ApplySelectedPrefixKnockback(knockback),
            BoltColor = color,
            ExplosionRadius = explosionRadius,
            SpriteName = sprite,
            SpriteFrames = frames,
            SpritePixelWorldSize = pixel,
            SpriteFps = fps,
            LifeSeconds = life,
        };
        _main.AddChild(projectile);
        return true;
    }

    public TerrarianYoyo? ActiveYoyo { get; private set; }
    private void FireTerrarianYoyo(int baseDamage, string itemId = "Terrarian")
    {
        if (_camera3D == null || _main == null) return;
        if (ActiveYoyo != null && GodotObject.IsInstanceValid(ActiveYoyo) && !ActiveYoyo.IsReturning)
            return;
        Vector3 forward = -_camera3D.GlobalBasis.Z;
        forward.Y = 0f;
        if (forward.LengthSquared() > 0.001f)
            forward = forward.Normalized();
        else
            forward = -GlobalBasis.Z;
        bool flairon = itemId is "Flairon" or "FlaironFlail";
        string sprite = itemId switch
        {
            "Kraken" => "Projectile_554",
            "Flairon" => "Projectile_404",
            "FlaironFlail" => "Projectile_1058",
            "RedsYoyo" => "Projectile_550",
            "ValkyrieYoyo" => "Projectile_551",
            _ => "Projectile_603",
        };
        float pixel = itemId switch
        {
            "Kraken" => 0.06f,
            _ => 0.045f,
        };
        int damage = ComputeMeleeDamage(baseDamage);
        int critChance = SelectedItemCriticalBonus + MeleeCritChance;
        var yoyo = new TerrarianYoyo
        {
            Name = itemId switch
            {
                "Kraken" => "KrakenYoyo",
                "Flairon" => "FlaironProjectile",
                "FlaironFlail" => "FlaironFlailProjectile",
                "RedsYoyo" => "RedsYoyoProjectile",
                "ValkyrieYoyo" => "ValkyrieYoyoProjectile",
                _ => "TerrarianYoyo",
            },
            OwnerPlayer = this,
            Direction = forward,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(itemId switch
            {
                "Terrarian" => 6.5f,
                "Flairon" or "FlaironFlail" => 4.5f,
                _ => 2.5f,
            }),
            SpriteName = sprite,
            SpriteFrames = 1,
            PixelWorldSize = pixel,
            OutRange = flairon ? 7.0f : 8.0f,
            OutSpeed = flairon ? 15.0f : 17.0f,
            ReturnSpeed = flairon ? 20.0f : 24.0f,
            LightColor = itemId switch
            {
                "Kraken" => new Color(0.72f, 0.45f, 1.0f),
                "RedsYoyo" => new Color(1.0f, 0.32f, 0.32f),
                "ValkyrieYoyo" => new Color(1.0f, 0.86f, 0.35f),
                _ => new Color(0.35f, 1.0f, 0.55f),
            },
            SourceItemId = itemId,
            IsFlail = flairon,
            HoverWhileHeld = !flairon,
            LocalHitCooldownSeconds = flairon ? 10f / 60f : 0.25f,
            SpawnBubblesOnHit = flairon,
        };
        ActiveYoyo = yoyo;
        _main.AddChild(yoyo);
    }

    private void FireFlyingDragon(int baseDamage, int critBonus = 0)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var projectile = new MagicProjectile
        {
            Name = "FlyingDragonShot",
            Position = _camera3D.GlobalPosition + forward * 0.9f,
            Velocity = forward * 31.875f,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = critBonus + MeleeCritChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(4f),
            PierceRemaining = 5,
            BoltColor = new Color(0.95f, 0.95f, 1.0f),
            Kind = DamageType.Melee,
            OwnerPlayer = this,
            SpriteName = "Projectile_684",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.03125f,
            SpriteFps = 8f,
            LifeSeconds = 1.6f,
            CollisionRadius = 0.95f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = projectile.Position;
    }

    private bool TryFireAerialBane(int bowDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        int damage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
        // 38 + 5 (Wooden Arrow) = 43; vanilla 3859 fires 6 Projectile 710 arrows.
        float[] angles = [-0.14f, -0.084f, -0.028f, 0.028f, 0.084f, 0.14f];
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = forward.Rotated(Vector3.Up, angles[i]).Normalized();
            var arrow = new MagicProjectile
            {
                Name = "AerialBaneArrow",
                Position = _camera3D.GlobalPosition + dir * 0.85f,
                Velocity = dir * 16.5f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                Damage = damage,
                CritChance = RangedCritChance + critBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = ApplySelectedPrefixKnockback(4.5f) * QuiverKnockbackMultiplier,
                PierceRemaining = 1,
                GravityScale = 1.4f,
                BoltColor = new Color(1.0f, 0.78f, 0.45f),
                Kind = DamageType.Ranged,
                OwnerPlayer = this,
                TriggersPhantasmEcho = true,
                SpriteName = "Projectile_710",
                SpriteFrames = 1,
                SpritePixelWorldSize = 0.03125f,
                SpriteFps = 8f,
                LifeSeconds = 5.0f,
                CollisionRadius = 0.5f,
                AirborneDamageMultiplier = 1.5f,
                SplitOnHitCount = 5,
                SplitDamage = damage,
                SplitSpreadRadians = Mathf.Pi / 2f,
                SplitSpeed = 11.25f * ArrowSpeedMultiplier,
                SplitSpriteName = "Projectile_710",
                SplitSpriteFrames = 1,
                SplitPixelWorldSize = 0.03125f,
                SplitGravityScale = 1.4f,
                SplitLifeSeconds = 4.0f,
            };
            _main.AddChild(arrow);
            arrow.GlobalPosition = arrow.Position;
        }
        return true;
    }

    private void FireSkyDragonsFury(int baseDamage, int critBonus = 0)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        var projectile = new MagicProjectile
        {
            Name = "SkyDragonsFury",
            Position = _camera3D.GlobalPosition + forward * 0.9f,
            Velocity = forward * 26.25f,
            Damage = ComputeMeleeDamage(baseDamage),
            CritChance = critBonus + MeleeCritChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(5f),
            PierceRemaining = 8,
            BoltColor = new Color(0.75f, 0.85f, 1.0f),
            Kind = DamageType.Melee,
            OwnerPlayer = this,
            SpriteName = "Projectile_707",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.02f,
            SpriteFps = 12f,
            LifeSeconds = 0.45f,
            CollisionRadius = 0.85f,
        };
        _main.AddChild(projectile);
        projectile.GlobalPosition = projectile.Position;
    }

    /// <summary>Sleepy Octopod (3835) special: immediate spin hit + delayed 3x Projectile 698 ground smash (+25 crit).</summary>
    private void FireSleepyOctopod(int baseDamage, int weaponCritBonus)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 center = _camera3D.GlobalPosition + forward * 1.9f;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var query = new PhysicsShapeQueryParameters3D
            {
                Shape = new SphereShape3D { Radius = 1.25f },
                Transform = new Transform3D(Basis.Identity, center),
                CollisionMask = 1,
            };
            foreach (var hit in space.IntersectShape(query))
            {
                var collider = hit["collider"].As<Node>();
                if (collider is entities.npcs.Npc || collider is not IDamageable target || target == this || target.IsDead)
                    continue;
                Vector3 kb = (target.GlobalPosition - GlobalPosition);
                kb.Y = 0f;
                kb = kb.LengthSquared() > 0.001f ? kb.Normalized() : forward;
                target.TakeDamage(ComputeMeleeDamage(baseDamage), kb, ApplySelectedPrefixKnockback(7f), DamageType.Melee,
                    RollCritical(weaponCritBonus + MeleeCritChance), rollDamageVariance: true,
                    armorPenetration: SelectedItemPrefixArmorPenetration);
                break;
            }
        }
        Vector3 targetPoint;
        var terrainHit = RaycastTerrain(9f);
        if (terrainHit != null && _main.Terrain != null)
            targetPoint = _main.Terrain.ToGlobal((Vector3)terrainHit.Position + new Vector3(0.5f, 1.0f, 0.5f));
        else
        {
            Vector3 flat = forward; flat.Y = 0f;
            if (flat.LengthSquared() < 0.001f) flat = Vector3.Forward;
            flat = flat.Normalized();
            targetPoint = GlobalPosition + flat * 3.0f;
            targetPoint.Y = GlobalPosition.Y - 0.9f;
        }
        var shockwave = new Dd2Shockwave
        {
            Name = "SleepyOctopodSmash",
            OwnerPlayer = this,
            Damage = ComputeMeleeDamage(baseDamage * 3),
            CritChance = weaponCritBonus + MeleeCritChance + 25,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(6.5f),
            // Vanilla Projectile 698 hitbox width 75 px -> 2.34375 m explosion radius.
            Radius = 2.34375f,
            Delay = 0.4f,
        };
        _main.AddChild(shockwave);
        shockwave.GlobalPosition = targetPoint;
    }

    /// <summary>
    /// Phantom Phoenix (3854), vanilla Projectile 705/706: each shot consumes one arrow and
    /// fires two arrows; every third shot instead fires a 2x damage phoenix (Projectile 706,
    /// 120-tick lifetime, 10-tick local hit cooldown, infinite pierce).
    /// </summary>
    private bool TryFirePhantomPhoenix(int bowDamage, int critBonus)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        _phoenixShotCounter++;
        if (_phoenixShotCounter >= 3)
        {
            _phoenixShotCounter = 0;
            var phoenix = new MagicProjectile
            {
                Name = "PhantomPhoenixBird",
                OwnerPlayer = this,
                Position = _camera3D.GlobalPosition + forward * 0.9f,
                Velocity = forward * 30f * ArrowSpeedMultiplier,
                Damage = ComputeArrowDamageFromParts(bowDamage * 2,
                    (5 + ArrowAmmoFlatDamageBonus) * 2),
                CritChance = RangedCritChance + critBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                PierceRemaining = 999,
                RepeatHitCooldownSeconds = 10f / 60f,
                BoltColor = new Color(1f, 0.55f, 0.18f),
                Kind = DamageType.Ranged,
                SpriteName = "Projectile_706",
                SpriteFrames = 8,
                SpritePixelWorldSize = 0.03125f,
                SpriteFps = 12f,
                LifeSeconds = 2.0f,
                CollisionRadius = 0.95f,
            };
            _main.AddChild(phoenix);
            phoenix.GlobalPosition = phoenix.Position;
        }
        else
        {
            int damage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
            foreach (float spread in new[] { -0.025f, 0.025f })
            {
                Vector3 dir = forward.Rotated(Vector3.Up, spread);
                var arrow = new ArrowProjectile
                {
                    Position = _camera3D.GlobalPosition + forward * 0.8f,
                    Velocity = dir * 22.5f * ArrowSpeedMultiplier * QuiverVelocityMultiplier, // vanilla 12 px/tick
                    Damage = damage,
                    CritChance = RangedCritChance + critBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                    OwnerPlayer = this,
                };
                _main.AddChild(arrow);
            }
        }
        return true;
    }

    /// <summary>Right-click alternate weapon actions (currently Tome of Infinite Wisdom's 704 tornado).</summary>
    /// <summary>Vanilla HasItemSwap pair 2611 Flairon (Flairoon) &lt;-&gt; 5526 FlaironFlail.</summary>
    public static string? ToggledFlaironForm(string? itemId) => itemId switch
    {
        "Flairon" => "FlaironFlail",
        "FlaironFlail" => "Flairon",
        _ => null,
    };

    public static bool TryToggleFlaironForm(ItemStack? stack)
    {
        if (stack == null || stack.IsEmpty) return false;
        string? next = ToggledFlaironForm(stack.ItemId);
        if (next == null) return false;
        stack.ItemId = next;
        return true;
    }

    public bool UseAlternateItem()
    {
        if (Inventory.SelectedItem?.ItemId is "Shellphone" or "ShellphoneSpawn" or "ShellphoneOcean" or
            "ShellphoneHell" or "ShellphoneDummy")
            return TryCycleShellphoneSelected();
        if (TryToggleFlaironForm(Inventory.SelectedItem))
        {
            SoundManager.Play("Menu_Tick", -4f, 0.04f);
            return true;
        }
        if (Inventory.SelectedItem?.ItemId != "BookStaff" || _main == null || _camera3D == null) return false;
        if (_useCooldown <= 0f)
            TryFireTomeTornado();
        return true;
    }

    /// <summary>
    /// Tome of Infinite Wisdom alternate fire (vanilla Projectile 704): 1.75x damage stationary
    /// tornado cloud lasting several seconds and hitting enemies repeatedly.
    /// </summary>
    public bool TryFireTomeTornado()
    {
        if (Inventory.SelectedItem?.ItemId != "BookStaff" || _main == null || _camera3D == null) return false;
        var type = Inventory.SelectedItem.Type;
        if (type == null) return false;
        // Vanilla ItemCheck_PayMana_GetManaCostToPay doubles Tome of Infinite Wisdom's 20 mana on alt fire.
        int manaCost = ApplySelectedItemManaCost(40);
        if (Mana < manaCost) return false;
        Mana -= manaCost;
        int baseDamage = ComputeSelectedWeaponBaseDamage(type);
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 flat = forward; flat.Y = 0f;
        if (flat.LengthSquared() < 0.001f) flat = Vector3.Forward;
        flat = flat.Normalized();
        Vector3 spawnPoint = GlobalPosition + flat * 0.7f;
        spawnPoint.Y += 0.02f;
        var tornado = new Dd2Tornado
        {
            Name = "TomeOfInfiniteWisdomTornado",
            OwnerPlayer = this,
            Direction = flat,
            Damage = ComputeMagicDamage(baseMathDamage(baseDamage)),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = SelectedMagicKnockback("BookStaff"),
            Kind = DamageType.Magic,
            LifeSeconds = 5f,
            Speed = 5.5f, // vanilla Projectile 704 moves at 11 px/tick
            RepeatHitCooldownSeconds = 0.5f,
        };
        _main.AddChild(tornado);
        tornado.GlobalPosition = spawnPoint;
        _useCooldown = Mathf.Max(_useCooldown, 0.35f);
        return true;
    }

    private static int baseMathDamage(int baseDamage) => Mathf.Max(1, Mathf.RoundToInt(baseDamage * 1.75f));

    private void FireLunarFlares(int baseDamage)
    {
        if (_camera3D == null || _main == null) return;
        var hit = RaycastTerrain(30f);
        Vector3 target;
        if (hit != null)
        {
            target = _main.Terrain.ToGlobal((Vector3)hit.Position + Vector3.One * 0.5f + Vector3.Up * 0.25f);
        }
        else
        {
            Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
            target = _camera3D.GlobalPosition + forward * 12f;
        }
        for (int i = 0; i < 3; i++)
        {
            Vector3 spread = new((GD.Randf() - 0.5f) * 3.0f, 0f, (GD.Randf() - 0.5f) * 3.0f);
            Vector3 targetPos = target + spread;
            Vector3 start = targetPos + Vector3.Up * (10f + i * 1.1f);
            var flare = new LunarFlareProjectile
            {
                Name = "LunarFlare",
                OwnerPlayer = this,
                StartPosition = start,
                TargetPosition = targetPos,
                Damage = ComputeMagicDamage(baseDamage),
                CritChance = MagicCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = SelectedMagicKnockback("LunarFlareBook"),
            };
            _main.AddChild(flare);
        }
    }

    private bool TryCastMagicWeapon(string itemId, int baseDamage)
    {
        if (TryCastMissingMagicWeapon(itemId, baseDamage))
            return true;
        if (itemId is "BatScepter" or "Razorpine" or "BlizzardStaff")
            return TryCastMoonEventMagic(itemId, baseDamage);
        var spec = MagicWeaponSpec(itemId);
        if (spec.BaseCost < 0) return false;
        int manaCost = ApplySelectedItemManaCost(spec.BaseCost);
        if (_camera3D == null || _main == null || Mana < manaCost) return false;

        Mana -= manaCost;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        (string spriteName, int spriteFrames, float pixel, float fps) = itemId switch
        {
            // Authentic vanilla projectile sprites (vertical frame strips).
            "MagicMissile" => ("Projectile_16", 1, 0.035f, 8f),
            "RainbowRod" => ("Projectile_79", 1, 0.035f, 8f),
            "Flamelash" => ("Projectile_34", 8, 0.032f, 12f),
            "SpiritFlame" => ("Projectile_659", 6, 0.035f, 10f),
            "MeteorStaff" => ("Projectile_424", 1, 0.035f, 8f),
            "NebulaArcanum" => ("Projectile_617", 1, 0.035f, 8f),
            "NebulaBlaze" => ("Projectile_634", 4, 0.035f, 12f),
            "BubbleGun" => ("Projectile_410", 1, 0.055f, 12f),
            "RazorbladeTyphoon" => ("Projectile_409", 3, 0.04f, 14f),
            "FairyQueenMagicItem" => ("Projectile_931", 1, 0.045f, 8f),
            "SparkleGuitar" => ("Projectile_856", 1, 0.045f, 8f),
            "WeatherPain" => ("Projectile_969", 8, 0.03125f, 12f),
            "ApprenticeStaffT3" => ("Projectile_711", 1, 0.025f, 8f),
            "BookStaff" => ("Projectile_712", 8, 0.025f, 12f),
            _ => ("", 1, 0.03f, 8f),
        };
        float magicKnockback = SelectedMagicKnockback(itemId);
        if (itemId == "ApprenticeStaffT3")
        {
            // Vanilla item 3870 spawns three Projectile 711 shots in a small fan.
            int apprenticeDamage = ComputeMagicDamage(baseDamage);
            for (int i = 0; i < 3; i++)
            {
                Vector3 dir = forward.Rotated(Vector3.Up, (i - 1) * 0.10f);
                var shot = new MagicProjectile
                {
                    Name = "BetsysWrathShot",
                    Position = _camera3D.GlobalPosition + forward * 1.3f,
                    Velocity = dir * spec.Speed,
                    Damage = apprenticeDamage,
                    CritChance = MagicCritChance + SelectedItemCriticalBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = magicKnockback,
                    PierceRemaining = spec.Pierce,
                    BoltColor = spec.Color,
                    Kind = DamageType.Magic,
                    OwnerPlayer = this,
                    SpriteName = spriteName,
                    SpriteFrames = spriteFrames,
                    SpritePixelWorldSize = pixel,
                    SpriteFps = fps,
                    LifeSeconds = 2.5f,
                    CollisionRadius = 0.7f,
                };
                _main.AddChild(shot);
                shot.GlobalPosition = shot.Position;
            }
            return true;
        }
        var bolt = new MagicProjectile
        {
            Position = _camera3D.GlobalPosition + forward * 0.85f,
            Velocity = forward * spec.Speed,
            Damage = ComputeMagicDamage(baseDamage),
            CritChance = MagicCritChance + SelectedItemCriticalBonus,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = magicKnockback,
            PierceRemaining = spec.Pierce,
            BoltColor = spec.Color,
            Kind = DamageType.Magic,
            OwnerPlayer = this,
            SpriteName = spriteName,
            SpriteFrames = spriteFrames,
            SpritePixelWorldSize = pixel,
            SpriteFps = fps,
        };
        bolt.SourceItemId = itemId;
        if (itemId is "MagicMissile" or "RainbowRod" or "Flamelash")
        {
            // Vanilla channeled guided staves: projectiles steer toward the cursor aim;
            // Magic Missile/Flame Lash use 6 px/tick speed with strong steering.
            bolt.GuidedByOwner = true;
            bolt.GuidedSpeed = spec.Speed;
            bolt.GuidedTurnRate = itemId == "RainbowRod" ? 0.22f : 0.30f;
            bolt.LifeSeconds = 2.0f;
            bolt.CollisionRadius = 0.45f;
        }
        else if (itemId == "SpiritFlame")
        {
            // Spirit Flame (Projectile 659): slow homing spirit flame, 120-tick lifetime.
            bolt.HomingRange = 20f;
            bolt.HomingSpeed = 16f;
            bolt.HomingTurn = 0.14f;
            bolt.LifeSeconds = 2.5f;
            bolt.CollisionRadius = 0.55f;
        }
        else if (itemId == "NebulaArcanum")
        {
            // Nebula Arcanum (Projectile 617): slow piercing orb with local repeat-hit immunity.
            bolt.UsesLocalNPCImmunity = true;
            bolt.LocalHitCooldownSeconds = 0.25f;
            bolt.PierceRemaining = spec.Pierce;
            bolt.LifeSeconds = 4.0f;
            bolt.CollisionRadius = 0.9f;
        }
        else if (itemId == "NebulaBlaze")
        {
            // Nebula Blaze (Projectile 634): fast homing star.
            bolt.HomingRange = 18f;
            bolt.HomingSpeed = 20f;
            bolt.HomingTurn = 0.10f;
            bolt.LifeSeconds = 2.0f;
            bolt.CollisionRadius = 0.5f;
        }
        else if (itemId == "MeteorStaff")
        {
            // Meteor Staff (Projectile 424): piercing meteor with static immunity (17 ticks).
            bolt.UsesStaticNPCImmunity = true;
            bolt.ImmunityKey = "MeteorStaff";
            bolt.StaticHitCooldownSeconds = 17f / 60f;
            bolt.LifeSeconds = 2.5f;
            bolt.CollisionRadius = 0.7f;
        }
        else if (itemId == "WeatherPain")
        {
            // Vanilla Projectile 969: homes within 400 px at 8 px/tick, 15 pierce,
            // ignores 10 defense, 25-tick local NPC immunity, 570-tick lifetime.
            bolt.LifeSeconds = 570f / 60f;
            bolt.HomingRange = 400f * 0.03125f;
            bolt.HomingSpeed = 8f * 0.03125f * 60f;
            bolt.HomingTurn = 0.075f;
            bolt.RepeatHitCooldownSeconds = 25f / 60f;
            bolt.UsesLocalNPCImmunity = true;
            bolt.LocalHitCooldownSeconds = 25f / 60f;
            bolt.ArmorPenetration += 10;
            bolt.CollisionRadius = 0.8f;
        }
        _main.AddChild(bolt);
        return true;
    }

    private void FireSwordBeam(string itemId, int damage, int critChance = 0)
    {
        if (_camera3D == null || _main == null) return;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        (Color col, int pierce) = itemId switch
        {
            "Starfury" => (new Color(1f, 0.82f, 0.96f), 2),
            "TerraBlade" => (new Color(0.24f, 1.0f, 0.42f), 3),
            "StarWrath" => (new Color(1.0f, 0.78f, 0.25f), 4),
            _ => (new Color(1f, 0.42f, 0.88f), 4), // Meowmere
        };
        var beam = new MagicProjectile
        {
            Position = _camera3D.GlobalPosition + forward * 1.0f,
            Velocity = forward * 28f,
            Damage = damage,
            CritChance = critChance,
            ApplyDamageVariance = true,
            ArmorPenetration = SelectedItemPrefixArmorPenetration,
            Knockback = ApplySelectedPrefixKnockback(itemId == "Starfury" ? 5f : 6.5f),
            PierceRemaining = pierce,
            BoltColor = col,
            Kind = DamageType.Melee,
            OwnerPlayer = this,
        };
        _main.AddChild(beam);
    }

    private bool TryFireBow(int bowDamage, int arrowCount = 1)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;

        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spreadAxis = _camera3D.GlobalBasis.Y.Normalized();
        if (spreadAxis.LengthSquared() < 0.001f) spreadAxis = Vector3.Up;
        int arrowDamage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
        for (int i = 0; i < arrowCount; i++)
        {
            float offset = arrowCount <= 1 ? 0f : (i - (arrowCount - 1) * 0.5f) * 0.075f;
            Vector3 dir = offset == 0f ? forward : forward.Rotated(spreadAxis, offset).Normalized();
            var arrow = new ArrowProjectile
            {
                Position = _camera3D.GlobalPosition + dir * 0.8f,
                Velocity = dir * 26.0f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                Damage = arrowDamage, // WoodenArrow adds +5 vanilla ranged damage
                CritChance = RangedCritChance + SelectedItemCriticalBonus,
                ApplyDamageVariance = true,
                ArmorPenetration = SelectedItemPrefixArmorPenetration,
                Knockback = ApplySelectedPrefixKnockback(3.5f) * QuiverKnockbackMultiplier,
                OwnerPlayer = this,
            };
            _main.AddChild(arrow);
        }
        return true;
    }

    /// <summary>
    /// Eventide (FairyQueenRangedItem 4953): fires a five-arrow fan for one arrow; the middle
    /// arrow is vanilla Projectile 932 FairyQueenRangedItemShot with double damage and pierce 5.
    /// </summary>
    private bool TryFireEventide(int bowDamage)
    {
        if (_camera3D == null || _main == null) return false;
        if (!ConsumeArrow()) return false;
        Vector3 forward = -_camera3D.GlobalBasis.Z.Normalized();
        Vector3 spreadAxis = _camera3D.GlobalBasis.Y.Normalized();
        if (spreadAxis.LengthSquared() < 0.001f) spreadAxis = Vector3.Up;
        float[] angles = [-0.22f, -0.11f, 0f, 0.11f, 0.22f];
        int normalDamage = ComputeArrowDamageFromParts(bowDamage, 5 + ArrowAmmoFlatDamageBonus);
        int middleDamage = ComputeArrowDamageFromParts(bowDamage * 2,
            (5 + ArrowAmmoFlatDamageBonus) * 2);
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = forward.Rotated(spreadAxis, angles[i]).Normalized();
            if (i == 2)
            {
                var special = new MagicProjectile
                {
                    Position = _camera3D.GlobalPosition + dir * 0.8f,
                    Velocity = dir * 30f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                    Damage = middleDamage,
                    CritChance = RangedCritChance + SelectedItemCriticalBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                    PierceRemaining = 5,
                    BoltColor = new Color(1f, 0.72f, 0.95f),
                    Kind = DamageType.Ranged,
                    OwnerPlayer = this,
                    SpriteName = "Projectile_932",
                    TriggersPhantasmEcho = true,
                    SpriteFrames = 1,
                    SpritePixelWorldSize = 0.05f,
                    SpriteFps = 8f,
                };
                _main.AddChild(special);
            }
            else
            {
                var arrow = new ArrowProjectile
                {
                    Position = _camera3D.GlobalPosition + dir * 0.8f,
                    Velocity = dir * 26f * ArrowSpeedMultiplier * QuiverVelocityMultiplier,
                    Damage = normalDamage,
                    CritChance = RangedCritChance + SelectedItemCriticalBonus,
                    ApplyDamageVariance = true,
                    ArmorPenetration = SelectedItemPrefixArmorPenetration,
                    Knockback = ApplySelectedPrefixKnockback(2f) * QuiverKnockbackMultiplier,
                    OwnerPlayer = this,
                };
                _main.AddChild(arrow);
            }
        }
        return true;
    }

    /// <summary>
    /// Vanilla Terraria H-key Quick Heal: chooses the best healing potion in the inventory
    /// (minimizing overheal; Restoration Potion gets its vanilla -30 under-heal adjustment).
    /// </summary>
    public bool QuickHeal()
    {
        if (HasBuff("Stoned")) return false;
        if (Health >= EffectiveMaxHealth || Buffs.HasBuff("PotionSickness")) return false;
        int lifeDifference = EffectiveMaxHealth - Health;
        int bestSlot = -1;
        int bestDifference = -EffectiveMaxHealth;
        ItemType? bestType = null;
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || stack.Type is not { HealAmount: > 0 } type) continue;
            int num = type.HealAmount - lifeDifference;
            if (stack.ItemId == "RestorationPotion" && num < 0)
            {
                num += 30;
                if (num > 0) num = 0;
            }
            if (bestDifference < 0)
            {
                if (num > bestDifference)
                {
                    bestSlot = i;
                    bestDifference = num;
                    bestType = type;
                }
            }
            else if (num < bestDifference && num >= 0)
            {
                bestSlot = i;
                bestDifference = num;
                bestType = type;
            }
        }
        if (bestSlot < 0 || bestType == null) return false;
        string? bestItemId = Inventory.Main[bestSlot].ItemId;
        Inventory.RemoveItem(bestSlot, 1);
        if (bestItemId == "StrangeBrew")
        {
            ApplyStrangeBrewEffect();
            PlayItemUseOrSound(bestItemId, "Item_3", -4f, 0.04f);
            return true;
        }
        Health = Math.Min(EffectiveMaxHealth, Health + bestType.HealAmount);
        if (!string.IsNullOrEmpty(bestType.BuffOnUse))
            Buffs.ApplyBuff(bestType.BuffOnUse, bestType.BuffDuration);
        PlayItemUseOrSound(bestItemId, "Item_3", -4f, 0.04f);
        return true;
    }

    private void ApplyStrangeBrewEffect()
    {
        int heal = StrangeBrewHealOverrideForTest >= 0 ? StrangeBrewHealOverrideForTest : GD.RandRange(70, 120);
        Health = Math.Min(EffectiveMaxHealth, Health + heal);
        int delayTicks = StrangeBrewDelayTicksOverrideForTest >= 0
            ? StrangeBrewDelayTicksOverrideForTest : GD.RandRange(2400, 4200);
        Buffs.ApplyBuff("PotionSickness", delayTicks / 60f);
        float roll = StrangeBrewImmuneRollOverrideForTest >= 0f ? StrangeBrewImmuneRollOverrideForTest : GD.Randf();
        int immuneTicks = roll <= 0.1f ? 240 : roll <= 0.3f ? 120 : roll <= 0.6f ? 60 : 0;
        if (immuneTicks > 0)
            _invincibilityTimer = Math.Max(_invincibilityTimer, immuneTicks / 60f);
    }

    /// <summary>
    /// Vanilla Player.StatusToNPC weapon-imbue effects (buff 71/73-79): Venom applies Acid Venom 5-9s +
    /// Potent Acid 1s; Cursed Flames 3-6s; Fire 3-6s; Gold Midas 2s; Ichor 10-19s; Nanites Confused 1-3s
    /// and +5% damage; Poison 5-9s; Party spawns confetti.
    /// </summary>
    private int ApplyFlaskImbueToEntity(Entity target, int damage, bool applyNaniteDamageBoost = true)
    {
        if (target == null || target.IsDead) return damage;
        if (Buffs.HasBuff("WeaponImbueVenom"))
        {
            target.ApplyEntityDebuff("Venom", GD.RandRange(5, 9));
            target.ApplyEntityDebuff("PotentAcid", 1f);
        }
        else if (Buffs.HasBuff("WeaponImbueCursedFlames"))
            target.ApplyEntityDebuff("CursedInferno", GD.RandRange(3, 6));
        else if (Buffs.HasBuff("WeaponImbueFire"))
            target.ApplyEntityDebuff("OnFire", GD.RandRange(3, 6));
        else if (Buffs.HasBuff("WeaponImbueGold"))
            target.ApplyEntityDebuff("Midas", 2f);
        else if (Buffs.HasBuff("WeaponImbueIchor"))
            target.ApplyEntityDebuff("Ichor", GD.RandRange(10, 19));
        else if (Buffs.HasBuff("WeaponImbueNanites"))
        {
            target.ApplyEntityDebuff("Confused", GD.RandRange(1, 3));
            // Vanilla Player.cs applies GetNanoFlaskDamageBoost (1.05) only on direct melee hits,
            // not on whip / thrown-melee projectile status application.
            if (applyNaniteDamageBoost)
                damage = Math.Max(1, (int)(damage * 1.05f));
        }
        else if (Buffs.HasBuff("WeaponImbuePoison"))
            target.ApplyEntityDebuff("Poisoned", GD.RandRange(5, 9));
        else if (Buffs.HasBuff("WeaponImbueConfetti"))
            SpawnFlaskConfetti(target);
        return damage;
    }

    private void SpawnFlaskConfetti(Entity target)
    {
        var main = _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);
        if (main == null) return;
        Color[] palette =
        [
            new Color(1f, 0.35f, 0.45f), new Color(1f, 0.82f, 0.25f),
            new Color(0.35f, 0.85f, 1f), new Color(0.55f, 1f, 0.45f),
            new Color(0.85f, 0.45f, 1f),
        ];
        Color color = palette[GD.RandRange(0, palette.Length - 1)];
        entities.bosses.DeerclopsDustBurst.Spawn(
            main, target.GlobalPosition + Vector3.Up * 0.6f, 8, color, 1.6f, 0.45f, 0.45f, 0.075f,
            "party_flask_confetti");
    }

    /// <summary>Test/showcase helper: apply melee flask imbue to a target and return adjusted damage.</summary>
    public int ApplyFlaskImbueForTest(Entity target, int damage) => ApplyFlaskImbueToEntity(target, damage);

    /// <summary>
    /// Vanilla Terraria Quick Mana (Q here, since J is Journey Powers): restores mana from the
    /// first mana potion in the inventory and applies vanilla Mana Sickness.
    /// </summary>
    public bool QuickMana()
    {
        if (HasBuff("Stoned")) return false;
        if (Mana >= EffectiveMaxMana) return false;
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || stack.Type is not { ManaAmount: > 0 } type) continue;
            string? itemId = stack.ItemId;
            Inventory.RemoveItem(i, 1);
            Mana = Math.Min(EffectiveMaxMana, Mana + type.ManaAmount);
            if (!string.IsNullOrEmpty(type.BuffOnUse))
                Buffs.ApplyBuff(type.BuffOnUse, type.BuffDuration);
            PlayItemUseOrSound(itemId, "Item_3", -4f, 0.04f);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla Terraria Quick Buff (B): consumes one of each beneficial buff-granting item in the
    /// inventory, skipping buffs already active or replaced by the same buff group.
    /// </summary>
    public bool QuickBuff()
    {
        if (HasBuff("Stoned")) return false;
        bool consumed = false;
        string? lastUsedItemId = null;
        for (int i = 0; i < Inventory.Main.Length; i++)
        {
            var stack = Inventory.Main[i];
            if (stack.IsEmpty || string.IsNullOrEmpty(stack.ItemId)) continue;
            string itemId = stack.ItemId!;
            var type = ItemRegistry.Get(itemId);
            string? buffId = type.BuffOnUse;
            if (string.IsNullOrEmpty(buffId) || !BuffRegistry.Exists(buffId)) continue;
            var data = BuffRegistry.Get(buffId);
            if (data.Category != BuffCategory.Buff) continue;
            if (Buffs.HasBuff(buffId)) continue;
            bool sameGroupActive = false;
            if (!string.IsNullOrEmpty(data.Group))
            {
                foreach (var active in Buffs.ActiveBuffs)
                {
                    if (BuffRegistry.Get(active.BuffId).Group == data.Group)
                    {
                        sameGroupActive = true;
                        break;
                    }
                }
            }
            if (sameGroupActive) continue;
            Buffs.ApplyBuff(buffId, type.BuffDuration);
            Inventory.RemoveItem(i, 1);
            lastUsedItemId = itemId;
            consumed = true;
        }
        if (consumed)
            PlayItemUseOrSound(lastUsedItemId, "Item_3", -4f, 0.04f);
        return consumed;
    }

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

    // ── Buff system ────────────────────────────────────────────────────

    /// <summary>Active buffs and debuffs on this player.</summary>
    public BuffManager Buffs { get; private set; } = new();

    public bool HasBuff(string buffId) => Buffs.HasBuff(buffId);
    public void ApplyBuff(string buffId, float duration = -1f)
    {
        if (buffId == "OnFire" && IsLavaImmune) return;
        float? customDuration = duration >= 0f ? duration : null;
        if (HasBuff("Warmth") && buffId is "Chilled" or "Frozen")
        {
            float baseDuration = customDuration ?? BuffRegistry.Get(buffId).DefaultDuration;
            customDuration = buffId == "Frozen" ? baseDuration / 2f : baseDuration / 4f;
        }
        Buffs.ApplyBuff(buffId, customDuration);
    }
    public void RemoveBuff(string buffId) => Buffs.RemoveBuff(buffId);
    public void ClearAllBuffsForTest() => Buffs.ClearAll();
    public float GetBuffRemainingTime(string buffId) => Buffs.GetRemainingTime(buffId);

    public bool IsStoned => Buffs.HasBuff("Stoned");
    private bool _lastStoned;
    public int StonedTransitions { get; private set; }

    /// <summary>Vanilla Player.Update stoned transition (buff 156).</summary>
    private void UpdateStonedTransition()
    {
        bool stoned = Buffs.HasBuff("Stoned");
        if (stoned == _lastStoned) return;
        if (stoned)
        {
            StonedTransitions++;
            int damage = StonedBurstDamage(_main?.WorldDifficulty ?? "Classic");
            if (!Godmode && !IsDead && _invincibilityTimer <= 0f && damage > 0)
            {
                // Vanilla Player.cs stoned transition: Hurt(PlayerDeathReason.ByOther(5), damage, 0).
                SetPendingDeathCause(VanillaDeathOtherPetrified);
                ApplyDamageAmount(damage, Vector3.Zero, 0f,
                    applyKnockback: false, setInvincibility: true);
                ClearPendingDeathCause();
            }
        }
        _lastStoned = stoned;
    }

    public static int StonedBurstDamage(string? difficulty)
    {
        double multiplier = difficulty switch
        {
            "Journey" => 0.5,
            "Expert" => 2.0,
            "Master" => 3.0,
            "Legendary" => 5.3333335,
            _ => 1.0,
        };
        return (int)(20.0 * multiplier);
    }

    public static int StonedFallDamage(int fallBlocks)
    {
        int damage = (fallBlocks - 2) * 20;
        return damage > 0 ? damage : 0;
    }

    /// <summary>Vanilla Obsidian Skin (buff 1): lavaImmune + buffImmune[OnFire].</summary>
    public bool IsLavaImmune => Buffs.HasBuff("ObsidianSkin");

    /// <summary>Vanilla Warmth (buff 124): resistCold (Frozen/Chilled shorter, cold damage x0.7).</summary>
    public bool ResistColdActive => Buffs.HasBuff("Warmth");

    /// <summary>Vanilla Thorns (buff 14) and Titan (buff 108) combat flags.</summary>
    public bool ThornsActive => Buffs.HasBuff("Thorns");
    public bool TitanActive => Buffs.HasBuff("Titan");
    public float KnockbackMultiplier => Buffs.HasBuff("Titan") ? 1.5f : 1f;
    public int DamageTakenSerial { get; private set; }

    /// <summary>Vanilla Item.lifeGrabRange (250 px) granted to hearts/mana stars by Heartreach (buff 105).</summary>
    public const float HeartreachGrabRangeBonus = 250f * 0.03125f;
    public float HeartPickupRangeBonus => Buffs.HasBuff("Heartreach") ? HeartreachGrabRangeBonus : 0f;

    /// <summary>Vanilla Archery (buff 16): arrowDamage *= 1.1, arrow speed * 1.2.</summary>
    public float ArrowDamageMultiplier => 1f + Buffs.GetCombinedEffects().ArrowDamageBonus;
    public float ArrowSpeedMultiplier => Buffs.HasBuff("Archery") ? 1.2f : 1f;

    /// <summary>Vanilla Flipper (buff 109): ignoreWater = normal liquid movement speed.</summary>
    public float WaterMovementSpeedMultiplier => Buffs.HasBuff("Flipper") ? 1f : 0.68f;
    public float HoneyMovementSpeedMultiplier => Buffs.HasBuff("Flipper") ? 1f : 0.45f;

    /// <summary>Effective max HP (base + equipment + buffs, including Lifeforce +20%).</summary>
    public int EffectiveMaxHealth
    {
        get
        {
            var effects = Buffs.GetCombinedEffects();
            int lifeForceBonus = 0;
            if (effects.MaxHealthPercentBonus > 0f)
            {
                int baseStep = HealthMax / 5 / 20 * 20;
                lifeForceBonus = (int)Math.Round(baseStep * (effects.MaxHealthPercentBonus / 0.20f));
            }
            return HealthMax + Equipment.TotalHealthBonus + effects.MaxHealthBonus + lifeForceBonus;
        }
    }

    /// <summary>Effective max MP (base + equipment + buffs).</summary>
    public int EffectiveMaxMana =>
        ManaMax + Equipment.TotalManaBonus + Buffs.GetCombinedEffects().MaxManaBonus;

    /// <summary>Effective defense (base + equipment + buffs). Vanilla clamps statDefense at 0.</summary>
    public int EffectiveDefense =>
        Math.Max(0, Equipment.TotalDefense + Buffs.GetCombinedEffects().DefenseBonus + (ShieldRaised ? 20 : 0));

    /// <summary>Effective movement speed (base × (1 + equipment% + buffs%)).</summary>
    public float EffectiveSpeed =>
        Speed * (1f + Equipment.TotalSpeedBonus + Buffs.GetCombinedEffects().SpeedMultiplier) *
        (Equipment.HasVortexSet && _vortexStealthActive ? 0.3f : 1f) *
        (ShieldRaised ? 2f / 3f : 1f);

    // ── Non-Solar lunar armor set effects (vanilla 1.4.6.2) ────────────

    public bool VortexStealthActive => _vortexStealthActive;
    public float Stealth => _stealth;
    public float VortexStealthDamageBonus =>
        Equipment.HasVortexSet && _vortexStealthActive ? (1f - _stealth) * 0.8f : 0f;
    public int VortexStealthCritBonus =>
        Equipment.HasVortexSet && _vortexStealthActive ? (int)((1f - _stealth) * 20f) : 0;
    public int NebulaLifeLevel => BuffLevel("NebulaLife");
    public int NebulaManaLevel => BuffLevel("NebulaMana");
    public int NebulaDamageLevel => BuffLevel("NebulaDamage");
    public float NebulaDamageBonus => 0.15f * NebulaDamageLevel;
    public int NebulaLifeRegenBonus => 6 * NebulaLifeLevel;
    /// <summary>Vanilla Tipsy buff 25 special case: HeldItem.type == 3821 (Ale Tosser).</summary>
    public bool TipsyAleTosserBonus =>
        Buffs.HasBuff("Tipsy") &&
        Inventory.SelectedItem is ItemStack { IsEmpty: false } held &&
        held.ItemId == "AleThrowingGlove";
    public float RangedDamageMultiplier =>
        1f + Equipment.TotalRangedDamageBonus + Equipment.TotalDamageBonus +
        VortexStealthDamageBonus + NebulaDamageBonus + (TipsyAleTosserBonus ? 0.10f : 0f);
    public int RangedCritChance =>
        Equipment.TotalRangedCritBonus + VortexStealthCritBonus + (TipsyAleTosserBonus ? 5 : 0);
    /// <summary>Vanilla Mana Sickness (buff 94): magicDamage *= 1 - 0.25 * remaining/300 ticks.</summary>
    public float ManaSicknessMagicMultiplier
    {
        get
        {
            if (!Buffs.HasBuff("ManaSickness")) return 1f;
            float remaining = Mathf.Clamp(Buffs.GetRemainingTime("ManaSickness") / 5f, 0f, 1f);
            return 1f - 0.25f * remaining;
        }
    }
    public float MagicDamageMultiplier =>
        (1f + Equipment.TotalMagicDamageBonus + Equipment.TotalDamageBonus + NebulaDamageBonus) *
        ManaSicknessMagicMultiplier;
    public int MagicCritChance => Equipment.TotalMagicCritBonus;
    public float SummonDamageMultiplier =>
        1f + Equipment.TotalSummonDamageBonus + Equipment.TotalDamageBonus + NebulaDamageBonus;
    public float MeleeDamageMultiplier =>
        1f + Equipment.TotalMeleeDamageBonus + Equipment.TotalDamageBonus + NebulaDamageBonus;
    public int MeleeCritChance => Equipment.TotalMeleeCritBonus;
    public float MeleeSpeedMultiplier => 1f + Equipment.TotalMeleeSpeedBonus;
    public float LifeRegenBonus => Equipment.TotalLifeRegenBonus;
    public float ManaCostMultiplier => Mathf.Max(0.05f, 1f - Equipment.TotalManaCostReduction);
    public int MaxMinionCount => BaseMaxMinions + Equipment.TotalMaxMinionsBonus;
    public int MaxSentryCount => BaseMaxSentries + Equipment.TotalMaxTurretsBonus +
        (Buffs?.HasBuff("WarTable") == true ? 1 : 0);
    public bool HasApprenticeT2Set => Equipment.HasApprenticeSet || Equipment.HasApprenticeAltSet;
    public bool HasApprenticeT3Set => Equipment.HasApprenticeAltSet;
    public bool HasSquireT2Set => Equipment.HasSquireSet || Equipment.HasSquireAltSet;
    public bool HasSquireT3Set => Equipment.HasSquireAltSet;
    public bool HasHuntressT2Set => Equipment.HasHuntressSet || Equipment.HasHuntressAltSet;
    public bool HasHuntressT3Set => Equipment.HasHuntressAltSet;
    public bool HasMonkT2Set => Equipment.HasMonkSet || Equipment.HasMonkAltSet;
    public bool HasMonkT3Set => Equipment.HasMonkAltSet;
    public int ActiveSentryCount
    {
        get
        {
            PruneSentries();
            return _activeSentries.Count;
        }
    }
    public int SentriesSummoned { get; private set; }
    public int ActiveDd2TowerCount
    {
        get
        {
            PruneDd2Towers();
            return _activeDd2Towers.Count;
        }
    }
    public int Dd2TowersSummoned { get; private set; }
    public float WhipRangeMultiplier => 1f + Equipment.TotalWhipRangeBonus;
    public int WhipTagsAppliedTotal { get; private set; }
    public int WhipTargetsHitLastSwing { get; private set; }
    private readonly record struct WhipTagSpec(int Damage, int CritChance, float DurationSeconds);
    private static WhipTagSpec GetWhipTagInfo(string itemId) => itemId switch
    {
        // ItemID.Sets.UniqueTagEffects vanilla TagDamage / TagDuration (default 240 ticks).
        "SlimeWhip" => new(3, 0, 4f),
        "CobWhip" => new(3, 0, 4f),
        "BlandWhip" or "LeatherWhip" => new(4, 0, 4f),
        "CorruptWhip" => new(5, 0, 4f),
        "CrimsonWhip" => new(5, 0, 4f),
        "MeteorWhip" => new(2, 0, 4f),
        "ThornWhip" => new(6, 0, 4f),
        "BoneWhip" => new(7, 0, 4f),
        "CoolWhip" => new(6, 0, 4f),
        "SwordWhip" => new(9, 0, 4f),
        "FlowerWhip" => new(9, 0, 4f),
        "ScytheWhip" => new(15, 0, 4f),
        "MaceWhip" => new(8, 10, 4f),
        "EelWhip" => new(12, 5, 4f),
        "ConstellationWhip" => new(15, 15, 8f),
        "RainbowWhip" => new(20, 10, 4f),
        "MoonLordWhip" => new(25, 10, 4f),
        "FireWhip" => new(0, 0, 4f), // Firecracker tag is an explosion proc, no flat tag damage.
        _ => new(6, 0, 4f),
    };
    public float AmmoSaveChance => Equipment.TotalAmmoSaveChance;
    public float ArrowDamageAdditiveStack => Equipment.ArrowDamageAdditiveStack;
    public int EquippedQuiverCount => Equipment.EquippedQuiverCount;
    public bool HasMagicQuiver => Equipment.HasMagicQuiver;
    public bool HasMoltenQuiver => Equipment.HasMoltenQuiver;
    public bool HasSharpBarb => Equipment.HasSharpBarb;
    public float GetAmmoSaveChanceForAmmo(string ammoKind) =>
        Equipment.GetAmmoSaveChanceForAmmo(ammoKind);
    public void EquipAccessoryForTest(string itemId, int prefixId = 0) =>
        Equipment.EquipAccessoryForTest(itemId, prefixId);
    public float DamageBonus => Equipment.TotalDamageBonus;
    public bool HasStardustGuardian =>
        _stardustGuardian != null && GodotObject.IsInstanceValid(_stardustGuardian) &&
        !_stardustGuardian.IsQueuedForDeletion();

    private int BuffLevel(string family) =>
        Buffs.HasBuff($"{family}3") ? 3 : Buffs.HasBuff($"{family}2") ? 2 : Buffs.HasBuff($"{family}1") ? 1 : 0;

    public void ToggleVortexStealth()
    {
        if (!Equipment.HasVortexSet)
        {
            _vortexStealthActive = false;
            return;
        }
        _vortexStealthActive = !_vortexStealthActive;
    }

    private static bool RollCritical(int chance) => chance > 0 && GD.RandRange(1, 100) <= chance;

    public int ComputeRangedDamage(int baseDamage, bool forceCrit = false)
    {
        // Vanilla Player.GetWeaponDamage truncates floor(damage * multiplier + 5E-06).
        int damage = Mathf.Max(1, (int)(baseDamage * RangedDamageMultiplier + 5e-6f));
        return forceCrit ? damage * 2 : damage;
    }

    /// <summary>Vanilla archery arrowDamage multiplier applied to bow arrows (1.1x with Archery buff 16).</summary>
    public int ComputeArrowDamage(int baseDamage, bool forceCrit = false) =>
        ComputeArrowDamageFromParts(baseDamage, 0, forceCrit);

    /// <summary>
    /// Vanilla bowEffectiveDamage: (rangedDamage + arrowDamageAdditiveStack) * arrowDamage.
    /// Player.GetWeaponDamage(fractionally) scales the weapon damage and PickAmmo scales the
    /// ammo damage separately, so keep two integer floors like vanilla.
    /// </summary>
    public int ComputeArrowDamageFromParts(int weaponBaseDamage, int ammoBaseDamage,
        bool forceCrit = false)
    {
        float bowMultiplier = (RangedDamageMultiplier + Equipment.ArrowDamageAdditiveStack) *
            ArrowDamageMultiplier;
        int weaponDamage = weaponBaseDamage > 0
            ? (int)(weaponBaseDamage * bowMultiplier + 5e-6f)
            : 0;
        int ammoDamage = ammoBaseDamage > 0
            ? (int)(ammoBaseDamage * bowMultiplier)
            : 0;
        int damage = Mathf.Max(1, weaponDamage + ammoDamage);
        return forceCrit ? damage * 2 : damage;
    }

    public int ComputeMagicDamage(int baseDamage, bool forceCrit = false)
    {
        int damage = Mathf.Max(1, (int)(baseDamage * MagicDamageMultiplier + 5e-6f));
        return forceCrit ? damage * 2 : damage;
    }

    public int ComputeSummonDamage(int baseDamage) =>
        Mathf.Max(1, (int)(baseDamage * SummonDamageMultiplier + 5e-6f));

    public int ComputeMeleeDamage(int baseDamage, bool forceCrit = false)
    {
        int damage = Mathf.Max(1, (int)(baseDamage * MeleeDamageMultiplier + 5e-6f));
        return forceCrit ? damage * 2 : damage;
    }

    /// <summary>
    /// Vanilla meleeSpeed applies to melee weapons (not bows/guns/magic/summon staves/whips).
    /// Used only to scale melee swing/use cooldown; tools use PickSpeedMultiplier instead.
    /// </summary>
    private static bool UsesMeleeSpeedBonus(string? itemId, ItemType type)
    {
        if (type.Category != ItemCategory.Weapon || string.IsNullOrEmpty(itemId)) return false;
        if (itemId.EndsWith("Staff", StringComparison.Ordinal) ||
            itemId.EndsWith("Whip", StringComparison.Ordinal)) return false;
        if (itemId.EndsWith("Bow", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Gun", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Launcher", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Cannon", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Rifle", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Repeater", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Blaster", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Laser", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Scepter", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Wand", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Rod", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Book", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("Tome", StringComparison.OrdinalIgnoreCase) ||
            itemId.Contains("FairyQueen", StringComparison.OrdinalIgnoreCase)) return false;
        if (itemId is "SDMG" or "Celeb2" or "PewMaticHorn" or "CoinGun" or "DeadCellsBarrelLauncher" or
            "ElectrosphereLauncher" or "Xenopopper" or "ChargedBlasterCannon" or "ArcSurge" or
            "WeatherPain" or "LastPrism" or "Razorpine" or "BlizzardStaff" or "BatScepter" or
            "CandyCornRifle" or "ElfMelter" or "StakeLauncher" or "JackOLanternLauncher" or
            "ChainGun" or "SnowmanCannon") return false;
        if (MagicWeaponCatalog.Exists(itemId)) return false;
        return MagicWeaponSpec(itemId).BaseCost < 0;
    }

    private static (int BaseCost, Color Color, int Pierce, float Speed) MagicWeaponSpec(string itemId) => itemId switch
    {
        // Values from Item.cs SetDefaults: mana, projectile penetrate, and
        // shootSpeed * (extraUpdates + 1) converted to world units/s.
        "WandOfSparking" => (2, new Color(1f, 0.52f, 0.12f), 2, 13.125f),
        "AmethystStaff" => (7, new Color(0.76f, 0.28f, 1.0f), 1, 11.25f),
        "DiamondStaff" => (9, new Color(0.76f, 0.96f, 1.0f), 2, 17.8125f),
        "WaterBolt" => (10, new Color(0.18f, 0.58f, 1.0f), 10, 8.4375f),
        "LastPrism" => (12, new Color(1.0f, 0.92f, 0.72f), int.MaxValue, 56.25f),
        "LunarFlareBook" => (9, new Color(0.78f, 0.42f, 1.0f), int.MaxValue, 112.5f),
        "BeeGun" => (5, new Color(1.0f, 0.82f, 0.25f), 3, 11.25f),
        "WaspGun" => (10, new Color(1.0f, 0.78f, 0.20f), 3, 16.875f),
        "LaserRifle" => (8, new Color(0.40f, 0.90f, 1.0f), 3, 159.375f),
        // Projectile 260 uses extraUpdates 100 for a near-instant beam: approximated
        // with the raw 15 px/tick speed (28.125 world/s).
        "HeatRay" => (8, new Color(1.0f, 0.45f, 0.15f), 1, 28.125f),
        "StaffofEarth" => (18, new Color(0.75f, 0.55f, 0.30f), 6, 45f),
        "NettleBurst" => (12, new Color(0.40f, 0.90f, 0.30f), int.MaxValue, 60f),
        "LeafBlower" => (5, new Color(0.45f, 0.95f, 0.35f), 1, 28.125f),
        "BubbleGun" => (5, new Color(0.35f, 0.85f, 1.0f), 1, 28.125f),
        "RazorbladeTyphoon" => (20, new Color(0.35f, 0.90f, 0.95f), int.MaxValue, 33.75f),
        "FairyQueenMagicItem" => (23, new Color(1.0f, 0.55f, 0.95f), 3, 63.75f),
        "SparkleGuitar" => (12, new Color(1.0f, 0.42f, 0.85f), 1, 5.625f),
        // Vanilla Weather Pain: mana 30, useTime 45, shootSpeed 1, shoot 969, pierce 15.
        "WeatherPain" => (30, new Color(0.72f, 0.78f, 0.9f), 15, 1f * 0.03125f * 60f),
        "ApprenticeStaffT3" => (14, new Color(0.95f, 0.72f, 0.25f), 1, 52.5f),
        "BookStaff" => (20, new Color(0.85f, 0.78f, 0.45f), 1, 41.25f),
        // Moon event magic weapons: vanilla item.mana 6/5/9.
        "BatScepter" => (6, new Color(0.72f, 0.5f, 1f), 1, 18.75f),
        "Razorpine" => (5, new Color(0.4f, 0.95f, 0.65f), 1, 45f),
        "BlizzardStaff" => (9, new Color(0.55f, 0.88f, 1f), 1, 37.5f),
        // Guided/homing magic staves (vanilla mana / shootSpeed * 0.03125 * 60).
        "MagicMissile" => (14, new Color(0.45f, 0.78f, 1.0f), 1, 11.25f),
        "RainbowRod" => (21, new Color(1.0f, 0.62f, 0.95f), 3, 11.25f),
        "Flamelash" => (21, new Color(1.0f, 0.48f, 0.18f), 2, 11.25f),
        "SpiritFlame" => (14, new Color(0.62f, 0.92f, 1.0f), int.MaxValue, 5.625f),
        "MeteorStaff" => (9, new Color(1.0f, 0.56f, 0.2f), 3, 18.75f),
        "NebulaArcanum" => (30, new Color(0.68f, 0.4f, 1.0f), 3, 13.125f),
        "NebulaBlaze" => (12, new Color(1.0f, 0.42f, 0.92f), 1, 33.75f),
        _ => (-1, Colors.White, 0, 0f),
    };

    public int GetMagicManaCost(string itemId)
    {
        int baseMana;
        if (MagicWeaponCatalog.TryGet(itemId, out var catalogMagicWeapon))
            baseMana = catalogMagicWeapon.ManaCost;
        else
        {
            var spec = MagicWeaponSpec(itemId);
            if (spec.BaseCost < 0) return -1;
            baseMana = spec.BaseCost;
        }
        int prefixId = Inventory.SelectedItem?.ItemId == itemId
            ? Inventory.SelectedItem?.PrefixId ?? 0
            : 0;
        int prefixed = (int)Math.Round((float)baseMana *
            (ItemPrefix.Get(prefixId)?.ManaCostMult ?? 1f));
        return Math.Max(1, (int)(prefixed * ManaCostMultiplier));
    }

    /// <summary>True while Moon Bite blocks healing-absorb effects (vanilla buff 145).</summary>
    public bool MoonLeechActive => Buffs.HasBuff("MoonBite");

    /// <summary>Applies Moon Bite for the vanilla duration (840 ticks Classic, 960 Expert/Master).</summary>
    public float ApplyMoonBite(bool expertMode)
    {
        float duration = expertMode ? 16f : 14f;
        if (BuffRegistry.Exists("MoonBite"))
            ApplyBuff("MoonBite", duration);
        return duration;
    }

    public void CollectNebulaBooster(int kind)
    {
        string family = kind switch { 0 => "NebulaLife", 1 => "NebulaMana", _ => "NebulaDamage" };
        int current = kind switch { 0 => NebulaLifeLevel, 1 => NebulaManaLevel, _ => NebulaDamageLevel };
        int next = Mathf.Clamp(current + 1, 1, 3);
        for (int i = 1; i <= 3; i++)
            Buffs.RemoveBuff($"{family}{i}");
        string buffId = $"{family}{next}";
        if (BuffRegistry.Exists(buffId))
            ApplyBuff(buffId, 8f);
    }

    /// <summary>
    /// Spawns a dropped Nebula booster if the full Nebula set is active, the vanilla
    /// 30-tick cooldown is ready and the 1/3 magic-hit roll succeeds.
    /// </summary>
    public bool TrySpawnNebulaBooster(Vector3 position, int forcedKind = -1, bool forceChance = false)
    {
        if (!Equipment.HasNebulaSet || _nebulaDropCooldown > 0f) return false;
        if (!forceChance && (int)(GD.Randi() % 3) != 0) return false;
        _nebulaDropCooldown = 30f / 60f;
        int kind = forcedKind >= 0 ? Mathf.Clamp(forcedKind, 0, 2) : GD.RandRange(0, 2);
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return false;
        var pickup = new NebulaBoosterPickup
        {
            Name = "NebulaBooster",
            Kind = kind,
            OwnerPlayer = this,
        };
        main.AddChild(pickup);
        pickup.GlobalPosition = position;
        return true;
    }

    public void OnMagicProjectileHit(Vector3 position)
    {
        TrySpawnNebulaBooster(position);
    }

    private void PruneSentries() =>
        _activeSentries.RemoveAll(s => s == null || !GodotObject.IsInstanceValid(s) || s.IsQueuedForDeletion());

    private void PruneDd2Towers() =>
        _activeDd2Towers.RemoveAll(t => t == null || !GodotObject.IsInstanceValid(t) || t.IsQueuedForDeletion());

    /// <summary>Evict the oldest sentry (largest remaining lifetime) until a slot is free.</summary>
    private void EnsureSentrySlotAvailable()
    {
        PruneSentries();
        PruneDd2Towers();
        int cap = Math.Max(1, MaxSentryCount);
        while (_activeSentries.Count + _activeDd2Towers.Count >= cap)
        {
            float leastRemaining = float.MaxValue;
            PlayerSentry? oldestSentry = null;
            Dd2SentryTower? oldestTower = null;
            foreach (var s in _activeSentries)
                if (s.RemainingLifetime < leastRemaining)
                {
                    leastRemaining = s.RemainingLifetime;
                    oldestSentry = s;
                    oldestTower = null;
                }
            foreach (var t in _activeDd2Towers)
                if (t.RemainingLifetime < leastRemaining)
                {
                    leastRemaining = t.RemainingLifetime;
                    oldestSentry = null;
                    oldestTower = t;
                }
            if (oldestTower != null)
            {
                _activeDd2Towers.Remove(oldestTower);
                if (GodotObject.IsInstanceValid(oldestTower)) oldestTower.QueueFree();
            }
            else if (oldestSentry != null)
            {
                _activeSentries.Remove(oldestSentry);
                if (GodotObject.IsInstanceValid(oldestSentry)) oldestSentry.QueueFree();
            }
            else
            {
                break;
            }
        }
    }

    private Vector3 FindDd2TowerPlacementPosition()
    {
        Vector3 forward = Vector3.Forward;
        if (_camera3D != null)
        {
            forward = -_camera3D.GlobalBasis.Z;
            forward.Y = 0f;
            if (forward.LengthSquared() > 0.001f)
                forward = forward.Normalized();
        }
        Vector3 horizontal = GlobalPosition + forward * 4.2f;
        var space = GetWorld3D()?.DirectSpaceState;
        if (space != null)
        {
            var query = PhysicsRayQueryParameters3D.Create(
                horizontal + Vector3.Up * 2.6f,
                horizontal + Vector3.Down * 4.6f,
                uint.MaxValue,
                [GetRid()]);
            var hit = space.IntersectRay(query);
            if (hit.Count > 0 && hit.TryGetValue("collider", out var collider) &&
                collider.AsGodotObject() is not Entity)
                return hit["position"].AsVector3();
        }
        return new Vector3(horizontal.X, GlobalPosition.Y, horizontal.Z);
    }

    private void TryUseDd2SentryTower(string itemId, int damage)
    {
        if (!Dd2SentryTower.ItemSpecs.ContainsKey(itemId)) return;
        bool defendingCrystal = _main?.WorldEvents?.ActiveInvasion == "OldOnesArmy";
        if (defendingCrystal && Inventory.CountItem("DD2EnergyCrystal") < 10)
            return;
        Vector3 position = FindDd2TowerPlacementPosition();
        var tower = SpawnDd2SentryTowerAt(itemId, damage, position);
        if (tower == null) return;
        if (defendingCrystal)
            Inventory.ConsumeItem("DD2EnergyCrystal", 10);
        if (!TryPlayItemUseSound(itemId, -5f))
            SoundManager.PlayMagic();
    }

    /// <summary>
    /// Vanilla item 1844 / 1958: at night (and outside Old One's Army) consume the
    /// Pumpkin Moon Medallion or Naughty Present to start the corresponding moon event.
    /// </summary>
    private void TryUseMoonEventSummon(ItemStack selected)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (events == null || selected.ItemId == null) return;
        bool night = main!.DayCycleNode?.IsNight == true;
        bool blocked = events.MoonEventActive || events.ActiveInvasion == "OldOnesArmy";
        if (!night || blocked) return;
        string kind = selected.ItemId == "PumpkinMoonMedallion" ? "PumpkinMoon" : "FrostMoon";
        events.StartMoonEvent(kind);
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        PlayItemUseOrMagic(selected);
    }

    /// <summary>
    /// Vanilla item 1315 Pirate Map: consume the map to start the Pirate Invasion when no
    /// other invasion or moon event is active (Player.cs use branch for sItem.type 1315).
    /// </summary>
    private void TryUsePirateMap(ItemStack selected)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (main == null || events == null || selected.ItemId != "PirateMap") return;
        if (main.Network?.IsClient == true) return;
        if (!string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return;
        events.StartPirateInvasion();
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        PlayItemUseOrMagic(selected);
    }

    /// <summary>
    /// Vanilla item 602 Snow Globe: consume the globe to start the Frost Legion when no
    /// other invasion or moon event is active (Player.ItemCheck_UseEventItems:
    /// CanStartInvasion(2, ignoreDelay: true), useTime/useAnimation 45, SoundID 15).
    /// </summary>
    private void TryUseSnowGlobe(ItemStack selected)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        if (main == null || events == null || selected.ItemId != "SnowGlobe") return;
        if (main.Network?.IsClient == true) return;
        if (!string.IsNullOrEmpty(events.ActiveInvasion) || events.MoonEventActive) return;
        // Main.CanStartInvasion(2) needs an active player with statLifeMax >= 200.
        if (HealthMax < 200) return;
        events.StartFrostLegion();
        Inventory.RemoveItem(Inventory.SelectedIndex, 1);
        _useCooldown = Mathf.Max(_useCooldown, 45f / 60f);
        PlayItemUseOrSound(selected.ItemId, "Roar_0", -4f, 0.04f);
    }

    /// <summary>Place an Old One's Army sentry tower in front of the player on the ground.</summary>
    public Dd2SentryTower? SpawnDd2SentryTower(string itemId, int damage) =>
        SpawnDd2SentryTowerInternal(itemId, damage, null);

    /// <summary>Test/showcase variant with an explicit world position.</summary>
    public Dd2SentryTower? SpawnDd2SentryTowerAt(string itemId, int damage, Vector3 position) =>
        SpawnDd2SentryTowerInternal(itemId, damage, position);

    private Dd2SentryTower? SpawnDd2SentryTowerInternal(string itemId, int damage, Vector3? position)
    {
        if (!Dd2SentryTower.ItemSpecs.TryGetValue(itemId, out var spec)) return null;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        if (main.Network?.IsClient == true) return null;
        EnsureSentrySlotAvailable();
        Vector3 spawnPosition = position ?? FindDd2TowerPlacementPosition();
        var tower = new Dd2SentryTower
        {
            Name = $"Dd2Tower_{spec.Kind}T{spec.Tier}",
            ItemId = itemId,
            OwnerPlayer = this,
            BaseDamage = Math.Max(1, damage),
        };
        main.AddChild(tower);
        tower.GlobalPosition = spawnPosition;
        _activeDd2Towers.Add(tower);
        Dd2TowersSummoned++;
        return tower;
    }

    private Vector3 FindSentrySpawnPosition()
    {
        Vector3 forward = Vector3.Forward;
        if (_camera3D != null)
        {
            forward = -_camera3D.GlobalBasis.Z;
            forward.Y = 0f;
            if (forward.LengthSquared() > 0.001f)
                forward = forward.Normalized();
        }
        return GlobalPosition + forward * 4.2f + Vector3.Up * 1.6f;
    }

    /// <summary>
    /// Summons a vanilla sentry (Lunar Portal Staff projectile 641 / Rainbow Crystal Staff
    /// projectile 643). Sentries use separate sentry slots (base 1 + Stardust Helmet +1),
    /// evict the oldest sentry when over cap, and attack with Summon damage.
    /// </summary>
    public PlayerSentry? SpawnPlayerSentry(string itemId, int damage) =>
        SpawnPlayerSentryInternal(itemId, damage, null);

    /// <summary>GDScript/test-friendly variant with an explicit world position.</summary>
    public PlayerSentry? SpawnPlayerSentryAt(string itemId, int damage, Vector3 position) =>
        SpawnPlayerSentryInternal(itemId, damage, position);

    /// <summary>Register a locally owned sentry (host spawn or client mirror of its own summon).</summary>
    internal void AdoptSentry(PlayerSentry sentry)
    {
        PruneSentries();
        if (sentry == null || !GodotObject.IsInstanceValid(sentry) || sentry.IsQueuedForDeletion()) return;
        _activeSentries.Add(sentry);
        SentriesSummoned++;
    }

    private PlayerSentry? SpawnPlayerSentryInternal(string itemId, int damage, Vector3? position)
    {
        if (itemId is not ("MoonlordTurretStaff" or "RainbowCrystalStaff" or "HoundiusShootius")) return null;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return null;
        string kind = itemId switch
        {
            "RainbowCrystalStaff" => "RainbowCrystal",
            "HoundiusShootius" => "HoundiusShootius",
            _ => "LunarPortal",
        };
        int normalizedDamage = Math.Max(1, damage);
        Vector3 spawnPosition = position ?? FindSentrySpawnPosition();
        if (main.Network?.SessionActive == true)
            return main.Network.RequestSentrySummon(kind, normalizedDamage, spawnPosition, Math.Max(1, MaxSentryCount));
        EnsureSentrySlotAvailable();
        var sentry = new PlayerSentry
        {
            Name = kind switch
            {
                "RainbowCrystal" => "RainbowCrystalSentry",
                "HoundiusShootius" => "HoundiusShootiusSentry",
                _ => "LunarPortalSentry",
            },
            OwnerPlayer = this,
            OwnerPeerId = 1,
            SentryKind = kind,
            BaseDamage = normalizedDamage,
        };
        main.AddChild(sentry);
        sentry.GlobalPosition = spawnPosition;
        _activeSentries.Add(sentry);
        SentriesSummoned++;
        return sentry;
    }

    private void SyncStardustGuardian()
    {
        if (Equipment.HasStardustSet)
        {
            if (_stardustGuardian != null && GodotObject.IsInstanceValid(_stardustGuardian) &&
                !_stardustGuardian.IsQueuedForDeletion())
                return;
            var main = _main ?? GetTree()?.CurrentScene as Main;
            if (main == null) return;
            _stardustGuardian = new StardustGuardian
            {
                Name = "StardustGuardian",
                OwnerPlayer = this,
            };
            main.AddChild(_stardustGuardian);
            _stardustGuardian.GlobalPosition = GlobalPosition + new Vector3(-1.7f, 1.0f, 0.85f);
            if (!Buffs.HasBuff("StardustGuardian") && BuffRegistry.Exists("StardustGuardian"))
                ApplyBuff("StardustGuardian", 60f);
        }
        else
        {
            if (_stardustGuardian != null)
            {
                if (GodotObject.IsInstanceValid(_stardustGuardian))
                    _stardustGuardian.QueueFree();
                _stardustGuardian = null;
            }
            Buffs.RemoveBuff("StardustGuardian");
        }
    }

    private void UpdateStealthVisual()
    {
        if (PlayerModel == null) return;
        if (!_playerHd2dQuadLookedUp)
        {
            _playerHd2dQuadLookedUp = true;
            _playerHd2dQuad = PlayerModel.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad");
        }
        if (_playerHd2dQuad?.MaterialOverride is StandardMaterial3D mat)
        {
            bool active = Equipment.HasVortexSet && _vortexStealthActive && _stealth < 0.999f;
            mat.Transparency = active ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.AlphaScissor;
            mat.AlbedoColor = active ? new Color(0.74f, 0.95f, 1f, Mathf.Lerp(1f, 0.42f, 1f - _stealth)) : Colors.White;
            mat.EmissionEnabled = active;
            mat.Emission = active ? new Color(0.25f, 0.68f, 1.0f) : Colors.Black;
            mat.EmissionEnergyMultiplier = active ? 0.45f * (1f - _stealth) : 0f;
        }
    }

    private void UpdateBuffVisuals(float dt)
    {
        if (PlayerModel != null)
            PlayerModel.Visible = ThirdPersonView && (!IsInvisible || _swingTimer > 0f);
        UpdateBuffLight();
        UpdateTorchBlessing(dt);
        UpdateLoveStinkVfx(dt);
        UpdateSightHighlights(dt);
    }

    private void UpdateLoveStinkVfx(float dt)
    {
        bool love = Buffs.HasBuff("Lovestruck");
        bool stinky = Buffs.HasBuff("Stinky");
        if (!love && !stinky)
        {
            _statusBuffVfxTimer = 0f;
            return;
        }
        _statusBuffVfxTimer -= dt;
        if (_statusBuffVfxTimer > 0f) return;
        _statusBuffVfxTimer = 0.28f;
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return;
        if (love)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.4f, 3,
                new Color(1f, 0.35f, 0.55f), 1.2f, 0.45f, 0.6f, 0.06f, "flask_lovestruck_vfx");
        if (stinky)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.2f, 4,
                new Color(0.45f, 0.78f, 0.25f), 0.9f, 0.5f, 0.65f, 0.065f, "flask_stinky_vfx");
    }

    private void EnsureInfernoVisuals()
    {
        if (_infernoRing == null)
        {
            var flame = new StandardMaterial3D
            {
                AlbedoColor = new Color(1f, 0.62f, 0.18f),
                EmissionEnabled = true,
                Emission = new Color(1f, 0.32f, 0.06f),
                EmissionEnergyMultiplier = 1.9f,
                Roughness = 0.45f,
            };
            _infernoRing = new Node3D { Name = "InfernoRing", Visible = false };
            for (int i = 0; i < 12; i++)
            {
                float angle = i / 12f * Mathf.Tau;
                float radius = 1.45f + (i % 2) * 0.14f;
                float height = 0.14f + (i % 4) * 0.15f;
                float orbRadius = 0.03f + (i % 3) * 0.012f;
                _infernoRing.AddChild(new MeshInstance3D
                {
                    Name = $"InfernoOrb_{i}",
                    Mesh = new SphereMesh { Radius = orbRadius, Height = orbRadius * 2f },
                    MaterialOverride = flame,
                    Position = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }
            AddChild(_infernoRing);
        }
        if (_infernoLight == null)
        {
            _infernoLight = new OmniLight3D
            {
                Name = "InfernoLight",
                Position = Vector3.Up * 0.8f,
                LightColor = new Color(1f, 0.45f, 0.14f),
                LightEnergy = 1.3f,
                OmniRange = InfernoRadius,
                ShadowEnabled = false,
                Visible = false,
            };
            AddChild(_infernoLight);
        }
    }

    private void UpdateInferno(float dt)
    {
        bool active = InfernoActive;
        if (!active)
        {
            if (_infernoRing != null) _infernoRing.Visible = false;
            if (_infernoLight != null) _infernoLight.Visible = false;
            _infernoDamageTimer = 1f;
            return;
        }
        EnsureInfernoVisuals();
        if (_infernoRing != null)
        {
            _infernoRing.Visible = true;
            float seconds = (float)Time.GetTicksMsec() * 0.001f;
            _infernoRing.Rotation = new Vector3(0f, seconds * 2.4f, 0f);
            float pulse = 1f + 0.035f * Mathf.Sin(seconds * 6f);
            _infernoRing.Scale = new Vector3(pulse, 1f, pulse);
        }
        if (_infernoLight != null) _infernoLight.Visible = true;
        _infernoDamageTimer -= dt;
        if (_infernoDamageTimer > 0f) return;
        _infernoDamageTimer += 1f;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, this))
        {
            if (entity == null || entity.IsDead || !GodotObject.IsInstanceValid(entity)) continue;
            if (entity.GlobalPosition.DistanceTo(GlobalPosition) > InfernoRadius) continue;
            entity.TakeDamage(20, Vector3.Zero, 0f, DamageType.Contact);
            InfernoDamageTicks++;
        }
    }

    private void UpdateBuffLight()
    {
        if (!ShineActive && !NightOwlActive)
        {
            if (_buffLight != null) _buffLight.Visible = false;
            return;
        }
        if (_buffLight == null)
        {
            _buffLight = new OmniLight3D
            {
                Name = "BuffLight",
                Position = Vector3.Up * 0.9f,
                ShadowEnabled = false,
            };
            AddChild(_buffLight);
        }
        _buffLight.Visible = true;
        _buffLight.LightColor = new Color(0.8f, 0.93f, 1f);
        _buffLight.LightEnergy = NightOwlActive ? 1.3f : 1.1f;
        _buffLight.OmniRange = NightOwlActive ? 18f : 9f;
    }

    private void UpdateTorchBlessing(float dt)
    {
        if (!Buffs.HasBuff("TorchGodPotion"))
        {
            _torchBlessingTimer = 0f;
            return;
        }
        _torchBlessingTimer += dt;
        if (_torchBlessingTimer < 0.5f) return;
        _torchBlessingTimer = 0f;
        ConvertNearbyTorches();
    }

    /// <summary>Vanilla Torch God's Flavor (buff 376): convert nearby mismatched biome torches to the player's biome style.</summary>
    public int ConvertNearbyTorches()
    {
        var main = _main ?? (IsInsideTree() ? GetTree()?.CurrentScene as Main : null);
        if (main?.Terrain == null || !IsInsideTree()) return 0;
        int expectedStyle = TorchGodCatalog.ResolveBiomeStyle(main, GlobalPosition);
        Vector3 localPlayer = main.Terrain.ToLocal(GlobalPosition);
        PlacedTorch? candidate = null;
        float bestDistanceSq = float.MaxValue;
        foreach (Node node in GetTree().GetNodesInGroup("placed_torch"))
        {
            if (node is not PlacedTorch torch || !GodotObject.IsInstanceValid(torch)) continue;
            if (torch.TorchStyle == expectedStyle) continue;
            Vector3 local = main.Terrain.ToLocal(torch.GlobalPosition);
            if (Mathf.Abs(local.X - localPlayer.X) > 60f || Mathf.Abs(local.Z - localPlayer.Z) > 60f ||
                Mathf.Abs(local.Y - localPlayer.Y) > 37.5f) continue;
            float distanceSq = local.DistanceSquaredTo(localPlayer);
            if (distanceSq < bestDistanceSq)
            {
                bestDistanceSq = distanceSq;
                candidate = torch;
            }
        }
        if (candidate == null) return 0;
        var torchCell = (Vector3I)main.Terrain.ToLocal(candidate.Position).Floor();
        if (main.Network is { SessionActive: true, IsClient: true } clientNet)
            clientNet.RequestTorchState(torchCell, expectedStyle, candidate.IsLit);
        candidate.SetTorchStyle(expectedStyle);
        if (main.Network is { SessionActive: true, IsHosting: true } hostNet)
            hostNet.NotifyHostTorchStateChanged(candidate);
        TorchesConvertedByBlessing++;
        main.Lighting?.MarkDirty();
        return 1;
    }

    private void UpdateLunarArmorState(float dt)
    {
        bool hasVortex = Equipment.HasVortexSet;
        if (!hasVortex)
        {
            _vortexStealthActive = false;
            _stealth = 1f;
        }
        else if (_vortexStealthActive)
            _stealth = Mathf.Max(0f, _stealth - 0.04f * 60f * dt);
        else
            _stealth = Mathf.Min(1f, _stealth + 0.04f * 60f * dt);

        // Vanilla Nebula boosters keep working for their 8s timer even if the set is removed,
        // and downgrade 3 -> 2 -> 1 on expiry via BuffData.DowngradeTo.
        if (dt > 0f)
        {
            int lifeLevel = NebulaLifeLevel;
            if (lifeLevel > 0 && Enable && !IsDead)
            {
                _nebulaLifeCounter += 6f * lifeLevel * 60f * dt;
                while (_nebulaLifeCounter >= 120f)
                {
                    _nebulaLifeCounter -= 120f;
                    if (Health < EffectiveMaxHealth) Health++;
                }
            }
            else if (lifeLevel == 0) _nebulaLifeCounter = 0f;
            int manaLevel = NebulaManaLevel;
            if (manaLevel > 0)
            {
                _nebulaManaCounter += manaLevel * 60f * dt;
                while (_nebulaManaCounter >= 6f)
                {
                    _nebulaManaCounter -= 6f;
                    Mana = Mathf.Min(EffectiveMaxMana, Mana + 1);
                }
            }
            else if (manaLevel == 0) _nebulaManaCounter = 0f;
        }
        _nebulaDropCooldown = Mathf.Max(0f, _nebulaDropCooldown - Mathf.Max(0f, dt));
        SyncStardustGuardian();
        UpdateStealthVisual();
    }

    public override void _Ready()
    {
        base._Ready();
        _camera3D.Current = true;
        _camera3D.Position = Vector3.Up * FirstPersonEyeHeight;
        _camera3D.RotationDegrees = new Vector3(-12, 0, 0);
        SpecialEquip = new SpecialEquipmentController { Name = "SpecialEquipmentController", Player = this };
        AddChild(SpecialEquip);
        RainbowBoulderPet = new RainbowBoulderPetCompanion { Name = "RainbowBoulderPet", OwnerPlayer = this };
        AddChild(RainbowBoulderPet);
        SetupHeldItemViewModel();
        RefreshAppearance();
    }

    private void SetupHeldItemViewModel()
    {
        if (_camera3D == null) return;
        _heldItemMat = new StandardMaterial3D
        {
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor,
            AlphaScissorThreshold = 0.5f,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _heldVoxelMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        _heldItemQuad = new QuadMesh { Size = new Vector2(0.36f, 0.36f) };
        _heldItemMesh = new MeshInstance3D
        {
            Name = "HeldItemViewModel",
            Mesh = _heldItemQuad,
            MaterialOverride = _heldItemMat,
            Position = new Vector3(0.34f, -0.24f, -0.58f),
            RotationDegrees = new Vector3(0f, -18f, -12f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        _camera3D.AddChild(_heldItemMesh);

        _handTorchLight = new OmniLight3D
        {
            Name = "HandTorchLight",
            Position = new Vector3(0f, 0.4f, 0f),
            LightColor = new Color(1f, 0.72f, 0.36f),
            LightEnergy = 2.2f,
            OmniRange = 8.5f,
            Visible = false,
        };
        AddChild(_handTorchLight);
    }

    private void ClearHeldItemSurfaceOverrides()
    {
        if (_heldItemMesh == null) return;
        _heldItemMesh.MaterialOverride = null;
        int slots = _heldItemMesh.GetSurfaceOverrideMaterialCount();
        for (int i = 0; i < slots; i++)
            _heldItemMesh.SetSurfaceOverrideMaterial(i, null);
    }

    private void ApplyHeldTorchMaterials(ArrayMesh activeMesh, int style, bool isLit)
    {
        if (_heldItemMesh == null) return;
        ClearHeldItemSurfaceOverrides();
        var shader = PlacedTorch.LoadTorchShader();
        if (shader == null)
        {
            _heldItemMesh.MaterialOverride = _heldVoxelMat;
            return;
        }

        _heldTorchShaftMat ??= new ShaderMaterial { Shader = shader };
        _heldTorchFlameMat ??= new ShaderMaterial { Shader = shader };

        int shaftIdx = 0;
        int flameIdx = -1;
        int surfaceCount = activeMesh.GetSurfaceCount();
        for (int i = 0; i < surfaceCount; i++)
        {
            var mat = activeMesh.SurfaceGetMaterial(i) as StandardMaterial3D;
            bool isFlame = mat != null && (mat.ResourceName == "Flame" || mat.EmissionEnabled);
            if (isFlame && flameIdx < 0) flameIdx = i;
            else if (!isFlame) shaftIdx = i;
        }

        Color baseLight = TorchGodCatalog.StyleLightColor(style);
        if (isLit)
        {
            Vector3 warmShaftTint = new(
                Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.R, 0.72f, 1.15f), 0.30f),
                Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.G, 0.72f, 1.15f), 0.30f),
                Mathf.Lerp(0.92f, Mathf.Clamp(baseLight.B, 0.72f, 1.15f), 0.30f));
            _heldTorchShaftMat.SetShaderParameter("light_tint", warmShaftTint);
            _heldTorchShaftMat.SetShaderParameter("shade_strength", 0.28f);
            _heldTorchShaftMat.SetShaderParameter("emissive_boost", 0.0f);
            _heldTorchShaftMat.SetShaderParameter("is_flame", 0.0f);
            if (shaftIdx >= 0 && shaftIdx < surfaceCount)
                _heldItemMesh.SetSurfaceOverrideMaterial(shaftIdx, _heldTorchShaftMat);

            if (flameIdx >= 0 && flameIdx < surfaceCount)
            {
                float flameBaseY = activeMesh.HasMeta("flame_base_y")
                    ? (float)activeMesh.GetMeta("flame_base_y").AsDouble()
                    : 10f;
                _heldTorchFlameMat.SetShaderParameter("shade_strength", 0.14f);
                _heldTorchFlameMat.SetShaderParameter("emissive_boost", 0.14f);
                _heldTorchFlameMat.SetShaderParameter("is_flame", 1.0f);
                _heldTorchFlameMat.SetShaderParameter("flame_base_y", flameBaseY);
                _heldTorchFlameMat.SetShaderParameter("phase_seed", 0.5f);
                _heldItemMesh.SetSurfaceOverrideMaterial(flameIdx, _heldTorchFlameMat);
            }
        }
        else
        {
            _heldTorchShaftMat.SetShaderParameter("light_tint", new Vector3(0.56f, 0.58f, 0.64f));
            _heldTorchShaftMat.SetShaderParameter("shade_strength", 0.32f);
            _heldTorchShaftMat.SetShaderParameter("emissive_boost", 0.0f);
            _heldTorchShaftMat.SetShaderParameter("is_flame", 0.0f);
            if (surfaceCount > 0)
                _heldItemMesh.SetSurfaceOverrideMaterial(0, _heldTorchShaftMat);
        }
    }

    private void UpdateHeldTorchDynamicAnimation(int style, bool isLit)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (_handTorchLight != null)
        {
            _handTorchLight.Visible = isLit;
            if (isLit)
            {
                Color c = TorchGodCatalog.StyleDynamicLightColor(style, now);
                _handTorchLight.LightColor = new Color(
                    Mathf.Clamp(c.R, 0.08f, 1.0f),
                    Mathf.Clamp(c.G, 0.08f, 1.0f),
                    Mathf.Clamp(c.B, 0.08f, 1.0f));
            }
        }
        if (!isLit || _heldTorchFlameMat == null) return;

        float t = (float)now + 0.5f;
        float flicker = 1.04f + 0.07f * Mathf.Sin(t * 14.5f) + 0.04f * Mathf.Sin(t * 23.2f);
        if (style == TorchGodCatalog.StyleRainbow)
        {
            Color dyn = TorchGodCatalog.StyleDynamicLightColor(style, now);
            Vector3 tint = new(
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dyn.R, 0f, 1f)) * flicker,
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dyn.G, 0f, 1f)) * flicker,
                Mathf.Lerp(0.28f, 1.15f, Mathf.Clamp(dyn.B, 0f, 1f)) * flicker);
            _heldTorchFlameMat.SetShaderParameter("light_tint", tint);
            _heldTorchShaftMat?.SetShaderParameter("light_tint", new Vector3(
                Mathf.Lerp(0.84f, tint.X, 0.25f),
                Mathf.Lerp(0.84f, tint.Y, 0.25f),
                Mathf.Lerp(0.84f, tint.Z, 0.25f)));
        }
        else if (style is TorchGodCatalog.StyleDemon or TorchGodCatalog.StyleShimmer)
        {
            Color dyn = TorchGodCatalog.StyleDynamicLightColor(style, now);
            Vector3 tint = new(
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dyn.R, 0f, 1f)) * flicker,
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dyn.G, 0f, 1f)) * flicker,
                Mathf.Lerp(0.78f, 1.18f, Mathf.Clamp(dyn.B, 0f, 1f)) * flicker);
            _heldTorchFlameMat.SetShaderParameter("light_tint", tint);
        }
        else
        {
            _heldTorchFlameMat.SetShaderParameter("light_tint", Vector3.One * flicker);
        }
    }

    private void UpdateHeldItemVisual(float delta)
    {
        if (_heldItemMesh == null || _heldItemMat == null) return;

        var selected = Inventory.SelectedItem;
        string itemId = (selected != null && !selected.IsEmpty && !string.IsNullOrEmpty(selected.ItemId))
            ? selected.ItemId
            : string.Empty;

        // Vanilla BiomeTorchHoldStyle + underwater / Torch God held torch states (Player.cs:41593).
        bool isTorch = TorchGodCatalog.TryGetStyleFromItemId(itemId, out int heldTorchStyle);
        string iconItemId = itemId;
        bool heldTorchLit = false;
        if (isTorch)
        {
            if (heldTorchStyle == TorchGodCatalog.StyleTorch && UnlockedBiomeTorches && UsingBiomeTorches)
            {
                _torchBiomeStyleTimer -= delta;
                if (_cachedBiomeTorchStyle < 0 || _torchBiomeStyleTimer <= 0f)
                {
                    _cachedBiomeTorchStyle = TorchGodCatalog.ResolveBiomeStyle(_main, GlobalPosition);
                    _torchBiomeStyleTimer = 0.5f;
                }
                heldTorchStyle = _cachedBiomeTorchStyle;
            }
            else
            {
                _cachedBiomeTorchStyle = -1;
                _torchBiomeStyleTimer = 0f;
            }
            iconItemId = TorchGodCatalog.StyleItemId(heldTorchStyle);

            FluidType heldFluid = _main?.FluidSystem?.GetFluidAt(GlobalPosition + Vector3.Up * Constants.BlockSize) ?? FluidType.None;
            if (heldFluid == FluidType.None)
                heldFluid = _main?.FluidSystem?.GetFluidAt(GlobalPosition) ?? FluidType.None;
            bool submerged = heldFluid != FluidType.None;
            bool happyFunTorchTime = _main?.TorchGod?.IsEventActive == true;
            heldTorchLit = (!submerged || TorchGodCatalog.IsWaterTorch(heldTorchStyle)) && !happyFunTorchTime;
        }
        else
        {
            _cachedBiomeTorchStyle = -1;
            _torchBiomeStyleTimer = 0f;
        }

        bool heldChanged = itemId != _lastHeldItemId || iconItemId != _lastHeldIconItemId ||
            (isTorch && heldTorchLit != _lastHeldTorchLit);
        if (heldChanged)
        {
            _lastHeldItemId = itemId;
            _lastHeldIconItemId = iconItemId;
            _lastHeldTorchLit = isTorch && heldTorchLit;
            ClearHeldItemSurfaceOverrides();
            _heldTorchActive = false;
            _heldTorchStyle = -1;
            _heldTorchLit = false;

            ArrayMesh? voxelMesh = null;
            if (isTorch)
            {
                ArrayMesh? litMesh = DropVisual.ModelFor(iconItemId) ?? DropVisual.ModelFor("Torch");
                ArrayMesh? offMesh = litMesh != null && litMesh.HasMeta("off_mesh")
                    ? litMesh.GetMeta("off_mesh").As<ArrayMesh>()
                    : null;
                voxelMesh = heldTorchLit ? litMesh : (offMesh ?? litMesh);
                if (voxelMesh != null)
                {
                    _heldTorchActive = true;
                    _heldTorchStyle = heldTorchStyle;
                    _heldTorchLit = heldTorchLit;
                }
            }
            else if (!string.IsNullOrEmpty(itemId) && ItemRegistry.Exists(itemId) &&
                ItemRegistry.Get(itemId).Category is ItemCategory.Weapon or ItemCategory.Tool)
            {
                voxelMesh = DropVisual.ModelFor(itemId);
            }

            _heldItemVoxelActive = voxelMesh != null;
            if (_heldTorchActive && voxelMesh != null)
            {
                _heldItemMesh.Mesh = voxelMesh;
                ApplyHeldTorchMaterials(voxelMesh, heldTorchStyle, heldTorchLit);
                var size = voxelMesh.GetAabb().Size;
                float longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
                _heldItemMesh.Scale = Vector3.One * (longest > 0.001f ? 0.21f / longest : 0.012f);
            }
            else if (voxelMesh != null && _heldVoxelMat != null)
            {
                _heldItemMesh.Mesh = voxelMesh;
                _heldItemMesh.MaterialOverride = _heldVoxelMat;
                var size = voxelMesh.GetAabb().Size;
                float longest = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
                _heldItemMesh.Scale = Vector3.One * (longest > 0.001f ? 0.38f / longest : 0.02f);
            }
            else if (_heldItemQuad != null)
            {
                _heldItemMesh.Mesh = _heldItemQuad;
                _heldItemMesh.MaterialOverride = _heldItemMat;
                _heldItemMesh.Scale = Vector3.One;
            }
            var tex = !string.IsNullOrEmpty(iconItemId) ? ItemArt.Icon(iconItemId) ?? ItemArt.Icon(itemId) : null;
            _heldItemMat.AlbedoTexture = tex;
            _heldItemMesh.Visible = !ThirdPersonView && (_heldItemVoxelActive || tex != null);
            if (_handTorchLight != null && !isTorch)
                _handTorchLight.Visible = false;
        }
        else if (ThirdPersonView && _heldItemMesh.Visible)
        {
            _heldItemMesh.Visible = false;
        }
        else if (!ThirdPersonView && (_heldItemVoxelActive || _heldItemMat.AlbedoTexture != null) && !_heldItemMesh.Visible)
        {
            _heldItemMesh.Visible = true;
        }

        if (_heldTorchActive)
            UpdateHeldTorchDynamicAnimation(_heldTorchStyle, _heldTorchLit);

        if (_heldTorchActive)
        {
            // Keep the held 3D torch inside the 0.45m player capsule radius so real depth-testing
            // renders crisp sconces & flames without ever clipping into adjacent walls.
            if (_swingTimer > 0f)
            {
                _swingTimer = MathF.Max(0f, _swingTimer - delta);
                float t = 1f - (_swingTimer / Math.Max(0.01f, _swingDuration));
                float arc = Mathf.Sin(t * Mathf.Pi);
                _heldItemMesh.Position = new Vector3(0.24f - arc * 0.08f, -0.24f - arc * 0.05f, -0.36f - arc * 0.08f);
                _heldItemMesh.RotationDegrees = new Vector3(-8f - arc * 36f, -20f + arc * 16f, 6f + arc * 28f);
            }
            else
            {
                _heldItemMesh.Position = new Vector3(0.24f, -0.24f, -0.36f);
                _heldItemMesh.RotationDegrees = new Vector3(-8f, -20f, 6f);
            }
        }
        else if (_swingTimer > 0f)
        {
            _swingTimer = MathF.Max(0f, _swingTimer - delta);
            float t = 1f - (_swingTimer / Math.Max(0.01f, _swingDuration));
            float arc = Mathf.Sin(t * Mathf.Pi);
            _heldItemMesh.Position = new Vector3(0.34f - arc * 0.14f, -0.24f - arc * 0.08f, -0.58f - arc * 0.16f);
            _heldItemMesh.RotationDegrees = new Vector3(-arc * 55f, -18f + arc * 22f, -12f + arc * 65f);
        }
        else
        {
            _heldItemMesh.Position = new Vector3(0.34f, -0.24f, -0.58f);
            _heldItemMesh.RotationDegrees = new Vector3(0f, -18f, -12f);
        }
    }

    public bool HeldItemUsesVoxelModel => _heldItemVoxelActive;
    public bool HeldItemViewModelVisible => _heldItemMesh?.Visible == true;
    public string HeldItemViewModelMeshPath => _heldItemMesh?.Mesh?.ResourcePath ?? string.Empty;
    public string HeldItemViewModelMeshName => _heldItemMesh?.Mesh?.ResourceName ?? string.Empty;
    public bool HeldTorchIsLit => _heldTorchActive && _heldTorchLit;
    public bool HandTorchLightVisible => _handTorchLight?.Visible == true;
    public Color HandTorchLightColor => _handTorchLight?.LightColor ?? Colors.Black;

    public bool ThirdPersonView { get; private set; }

    public void ToggleCameraView() => SetThirdPersonView(!ThirdPersonView);

    public void ApplyZoom()
    {
        if (_camera3D == null) return;
        _camera3D.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(37.5f)) / GameSettings.CameraZoom));
    }

    private void EnsureThirdPersonModelUpright()
    {
        if (PlayerModel == null) return;
        PlayerModel.Rotation = Vector3.Zero;
        PlayerModel.Scale = Vector3.One;
        if (PlayerModel.GetNodeOrNull<Node3D>("PlayerHd2dQuad") is { } quad)
            quad.Rotation = Vector3.Zero;
    }

    public void SetThirdPersonView(bool thirdPerson)
    {
        ThirdPersonView = thirdPerson;
        var model = PlayerModel;
        if (model != null)
        {
            model.Visible = thirdPerson;
            if (thirdPerson)
                EnsureThirdPersonModelUpright();
        }
        if (_camera3D != null)
        {
            ApplySittingView();
            _camera3D.RotationDegrees = new Vector3(thirdPerson ? -14f : -12f, _camera3D.RotationDegrees.Y, 0f);
        }
        if (thirdPerson)
            RefreshAppearance();
    }

    private int FindInventorySlotForItem(string itemId, int preferredSlot = -1)
    {
        if (preferredSlot >= 0 && preferredSlot < Inventory.MainSlots &&
            !Inventory.Main[preferredSlot].IsEmpty && Inventory.Main[preferredSlot].ItemId == itemId)
            return preferredSlot;
        if (Inventory.SelectedItem is { IsEmpty: false } selected && selected.ItemId == itemId)
            return Inventory.SelectedIndex;
        for (int i = 0; i < Inventory.MainSlots; i++)
            if (!Inventory.Main[i].IsEmpty && Inventory.Main[i].ItemId == itemId)
                return i;
        return -1;
    }

    public bool EquipSelectedArmor(string armorId)
    {
        int slot = FindInventorySlotForItem(armorId);
        return slot >= 0 && EquipArmorFromInventorySlot(slot);
    }

    /// <summary>Equip one armor piece from an exact main-inventory slot, preserving PrefixId.</summary>
    public bool EquipArmorFromInventorySlot(int slot)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) ||
            source.Type?.Category != ItemCategory.Armor) return false;
        string armorId = source.ItemId!;
        int row = Equipment.ArmorRow(armorId);
        int prefixId = source.PrefixId;
        ItemStack previous;
        var equipped = new ItemStack(armorId, 1, prefixId);
        if (row == 0)
        {
            previous = Equipment.HeadArmor;
            Equipment.HeadArmor = equipped;
        }
        else if (row == 1)
        {
            previous = Equipment.BodyArmor;
            Equipment.BodyArmor = equipped;
        }
        else if (row == 2)
        {
            previous = Equipment.LegsArmor;
            Equipment.LegsArmor = equipped;
        }
        else
        {
            return false;
        }

        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        UpdateLunarArmorState(0f);
        return true;
    }

    public bool EquipAccessory(string accessoryId)
    {
        if (string.IsNullOrEmpty(accessoryId) || !ItemRegistry.Exists(accessoryId)) return false;
        if (ItemRegistry.Get(accessoryId).Category != ItemCategory.Accessory && accessoryId != "EchoMonolith") return false;
        if (!Inventory.HasItem(accessoryId) || Equipment.HasAccessory(accessoryId)) return false;
        int slot = FindInventorySlotForItem(accessoryId);
        return slot >= 0 && EquipAccessoryFromInventorySlot(slot);
    }

    /// <summary>Equip one accessory from an exact main-inventory slot, preserving PrefixId.</summary>
    public bool EquipAccessoryFromInventorySlot(int slot)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) || source.Type == null) return false;
        string accessoryId = source.ItemId!;
        if (source.Type.Category != ItemCategory.Accessory && accessoryId != "EchoMonolith") return false;
        if (Equipment.HasAccessory(accessoryId)) return false;

        int targetSlot = -1;
        for (int i = 0; i < Equipment.Accessories.Length; i++)
        {
            if (Equipment.Accessories[i].IsEmpty)
            {
                targetSlot = i;
                break;
            }
        }
        if (targetSlot < 0) targetSlot = 0;

        var previous = Equipment.Accessories[targetSlot];
        Equipment.Accessories[targetSlot] = new ItemStack(accessoryId, 1, source.PrefixId);
        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        return true;
    }

    /// <summary>Equip an armor/vanity piece into the social (vanity) armor column.</summary>
    public bool EquipVanityArmor(string armorId)
    {
        if (string.IsNullOrEmpty(armorId) || !Inventory.HasItem(armorId)) return false;
        int slot = FindInventorySlotForItem(armorId);
        return slot >= 0 && EquipVanityArmorFromInventorySlot(slot);
    }

    public bool EquipVanityArmorFromInventorySlot(int slot)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) || source.Type == null) return false;
        if (source.Type.Category is not (ItemCategory.Armor or ItemCategory.Vanity)) return false;
        string armorId = source.ItemId!;
        int row = Equipment.ArmorRow(armorId);
        if (row < 0 || row > 2) return false;
        ItemStack previous = Equipment.VanityArmor[row];
        Equipment.VanityArmor[row] = new ItemStack(armorId, 1, source.PrefixId);
        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        return true;
    }

    /// <summary>Equip an accessory into a social (vanity) accessory slot (visual-only override).</summary>
    public bool EquipVanityAccessory(string accessoryId) => EquipVanityAccessory(accessoryId, -1);

    public bool EquipVanityAccessory(string accessoryId, int targetSlot)
    {
        if (string.IsNullOrEmpty(accessoryId) || !Inventory.HasItem(accessoryId)) return false;
        if (!ItemRegistry.Exists(accessoryId) ||
            (ItemRegistry.Get(accessoryId).Category != ItemCategory.Accessory && accessoryId != "EchoMonolith"))
            return false;
        int slot = FindInventorySlotForItem(accessoryId);
        return slot >= 0 && EquipVanityAccessoryFromInventorySlot(slot, targetSlot);
    }

    public bool EquipVanityAccessoryFromInventorySlot(int slot, int targetSlot = -1)
    {
        if (slot < 0 || slot >= Inventory.MainSlots) return false;
        var source = Inventory.Main[slot];
        if (source.IsEmpty || string.IsNullOrEmpty(source.ItemId) || source.Type == null) return false;
        string accessoryId = source.ItemId!;
        if (source.Type.Category != ItemCategory.Accessory && accessoryId != "EchoMonolith") return false;
        if (targetSlot < 0)
        {
            targetSlot = 0;
            for (int i = 0; i < Equipment.VanityAccessories.Length; i++)
            {
                if (Equipment.VanityAccessories[i].IsEmpty)
                {
                    targetSlot = i;
                    break;
                }
            }
        }
        targetSlot = Math.Clamp(targetSlot, 0, Equipment.VanityAccessories.Length - 1);
        ItemStack previous = Equipment.VanityAccessories[targetSlot];
        Equipment.VanityAccessories[targetSlot] = new ItemStack(accessoryId, 1, source.PrefixId);
        Inventory.RemoveItem(slot, 1);
        if (!previous.IsEmpty && !string.IsNullOrEmpty(previous.ItemId))
            Inventory.AddItem(previous.ItemId, previous.Amount, previous.PrefixId);
        RefreshAppearance();
        return true;
    }

    public bool SetAccessoryHidden(int slot, bool hidden)
    {
        if (slot < 0 || slot >= Equipment.HiddenAccessories.Length) return false;
        Equipment.HiddenAccessories[slot] = hidden;
        RefreshAppearance();
        return true;
    }

    public void ClearAppliedDye()
    {
        AppliedDyeId = string.Empty;
        RefreshAppearance();
    }

    /// <summary>Unequip all gear and applied dye (character reset / display harness helper).</summary>
    public void ClearEquippedGear()
    {
        foreach (var eq in Loadouts)
        {
            eq.HeadArmor = ItemStack.Empty;
            eq.BodyArmor = ItemStack.Empty;
            eq.LegsArmor = ItemStack.Empty;
            for (int i = 0; i < eq.Accessories.Length; i++) eq.Accessories[i] = ItemStack.Empty;
            for (int i = 0; i < eq.VanityArmor.Length; i++) eq.VanityArmor[i] = ItemStack.Empty;
            for (int i = 0; i < eq.VanityAccessories.Length; i++) eq.VanityAccessories[i] = ItemStack.Empty;
            for (int i = 0; i < eq.HiddenAccessories.Length; i++) eq.HiddenAccessories[i] = false;
        }
        AppliedDyeId = string.Empty;
        RefreshAppearance();
    }

    public bool EchoSightActiveForTest => EchoVisibility.ShouldShowInvisibleBlocksAndWalls(_main);
    public bool EchoBlocksShaderVisibleForTest => BlockPalette.EchoBlocksVisible;

    public bool PaintOverlayBlockVisibleForTest(Vector3I cell) =>
        _main?.PaintOverlay?.IsBlockOverlayVisibleForTest(cell) ?? false;

    public bool PaintOverlayWallVisibleForTest(Vector3I solid, Vector3I normal) =>
        _main?.PaintOverlay?.IsWallOverlayVisibleForTest(solid, normal) ?? false;

    public void RefreshAppearance()
    {
        PlayerAppearance.ApplyEquipment(PlayerModel, Equipment, 0, EffectiveCharacterStyle(), DyeTint, AppliedDyeId, sitting: IsSitting);
        EchoVisibility.Refresh(_main);
    }

    /// <summary>Test/showcase helper: grant a full developer set by index (0..20).</summary>
    public int GrantDeveloperArmorSet(int setIndex) => BossCatalog.GrantDeveloperArmorSet(this, setIndex);

    public string GetEquippedArmorId(int row) => row switch
    {
        0 => Equipment.HeadArmor?.ItemId ?? string.Empty,
        1 => Equipment.BodyArmor?.ItemId ?? string.Empty,
        2 => Equipment.LegsArmor?.ItemId ?? string.Empty,
        _ => string.Empty,
    };

    public bool HasArmorSet(string setKey) => setKey switch
    {
        "Vortex" => Equipment.HasVortexSet,
        "Nebula" => Equipment.HasNebulaSet,
        "Stardust" => Equipment.HasStardustSet,
        "Apprentice" => Equipment.HasApprenticeSet,
        "Squire" => Equipment.HasSquireSet,
        "Huntress" => Equipment.HasHuntressSet,
        "Monk" => Equipment.HasMonkSet,
        "ApprenticeAlt" => Equipment.HasApprenticeAltSet,
        "SquireAlt" => Equipment.HasSquireAltSet,
        "HuntressAlt" => Equipment.HasHuntressAltSet,
        "MonkAlt" => Equipment.HasMonkAltSet,
        _ => false,
    };

    /// <summary>
    /// Full-screen map teammate click: requires a Wormhole Potion and the same non-zero team,
    /// consumes one potion and teleports beside the selected remote teammate.
    /// </summary>
    public bool TryWormholeTeleportToPeer(long peerId)
    {
        var network = _main?.Network;
        if (network == null || !network.SessionActive) return false;
        if (peerId == network.Multiplayer.GetUniqueId()) return false;
        if (Team <= 0) return false;
        var (remoteTeam, _) = network.GetPeerTeamAndPvp(peerId);
        if (remoteTeam != Team) return false;
        if (Inventory.CountItem("WormholePotion") < 1) return false;
        if (!network.HasRemotePlayer(peerId) && peerId != 1) return false;
        Vector3 target = network.GetRemotePosition(peerId);
        if (target == Vector3.Zero) return false;
        if (!Inventory.ConsumeItem("WormholePotion", 1)) return false;
        TeleportToPosition(target, waitForTerrain: true);
        WormholePotionUses++;
        LastWormholeDestination = GlobalPosition;
        PlayItemUseOrSound("WormholePotion", "Item_6", -4f, 0.04f);
        return true;
    }

    private bool TryUseWormholePotion()
    {
        Vector3 target;
        if (_wormholeTargetOverrideForTest is { } forced)
            target = forced;
        else
        {
            var network = _main?.Network;
            if (network == null || !network.SessionActive) return false;
            long peerId = network.GetFirstRemotePeerId();
            if (peerId == 0 || !network.HasRemotePlayer(peerId)) return false;
            target = network.GetRemotePosition(peerId);
            if (target == Vector3.Zero) return false;
        }
        TeleportToPosition(target, waitForTerrain: true);
        WormholePotionUses++;
        LastWormholeDestination = GlobalPosition;
        PlayItemUseOrSound("WormholePotion", "Item_6", -4f, 0.04f);
        return true;
    }

    private void UseRedPotion()
    {
        foreach (string buffId in new[]
        {
            "Poisoned", "Darkness", "Cursed", "OnFire", "Bleeding", "Confused",
            "Slow", "Weak", "Silenced", "BrokenArmor", "Suffocation",
        })
            Buffs.ApplyBuff(buffId, 3600f);
        RedPotionUses++;
        PlayItemUseOrSound("RedPotion", "Item_3", -4f, 0.04f);
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main != null)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.1f, 14,
                new Color(0.85f, 0.12f, 0.14f), 1.6f, 0.55f, 0.5f, 0.06f, "red_potion_effect");
    }

    private void UseGenderChangePotion()
    {
        if (Profile != null)
            Profile.Male = !Profile.Male;
        GenderChangeUses++;
        RefreshAppearance();
        PlayItemUseOrSound("GenderChangePotion", "Item_6", -4f, 0.04f);
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main != null)
            entities.bosses.DeerclopsDustBurst.Spawn(main, GlobalPosition + Vector3.Up * 1.1f, 14,
                new Color(1f, 0.55f, 0.78f), 1.9f, 0.65f, 0.55f, 0.065f, "gender_change_sparkle");
    }

    /// <summary>Test/showcase helper: toggle gender via the same path as GenderChangePotion.</summary>
    public void ToggleGenderForTest() => UseGenderChangePotion();

    private void TeleportToPosition(Vector3 target, bool waitForTerrain)
    {
        Velocity = Vector3.Zero;
        GlobalPosition = target;
        _wasAirborne = false;
        _fallStartY = target.Y;
        _canDoubleJump = Equipment.HasAccessory("CloudInABottle");
        OnLiquidSurface = false;
        SurfaceLiquidType = FluidType.None;
        if (waitForTerrain)
        {
            Enable = false;
            StartRunning();
        }
    }

    private void UseTeleportationPotion()
    {
        if (_main?.Terrain == null) return;
        Vector3 destination = GlobalPosition;
        if (_teleportationTargetOverrideForTest is { } forced)
            destination = forced;
        else if (TryChooseRandomTeleportDestination(out var chosen))
            destination = chosen;
        TeleportToPosition(destination, waitForTerrain: true);
        TeleportationPotionUses++;
        LastTeleportDestination = GlobalPosition;
        _main?.Network?.NotifyLocalTeleportationPotion(GlobalPosition);
        PlayItemUseOrSound("TeleportationPotion", "Item_6", -4f, 0.04f);
    }

    private bool TryChooseRandomTeleportDestination(out Vector3 target)
    {
        target = GlobalPosition;
        if (_main?.Terrain == null) return false;
        Vector3 local = _main.Terrain.ToLocal(GlobalPosition);
        int cx = Mathf.RoundToInt(local.X);
        int cz = Mathf.RoundToInt(local.Z);
        for (int attempt = 0; attempt < 32; attempt++)
        {
            int x = cx + GD.RandRange(-140, 140);
            int z = cz + GD.RandRange(-140, 140);
            if (Math.Abs(x - cx) < 16 && Math.Abs(z - cz) < 16) continue;
            int surface = WorldFeatures.GetPlayableSurfaceY(x, z);
            Vector3 candidate = _main.Terrain.ToGlobal(new Vector3(x + 0.5f, surface + 1, z + 0.5f)) + Vector3.Up * 1.5f;
            if (_main.FluidSystem != null && _main.FluidSystem.GetFluidAt(candidate) != FluidType.None)
                continue;
            target = candidate;
            return true;
        }
        return false;
    }

    private void BeginRecallPotionUse(string itemId, int slot)
    {
        if (_pendingPotionUseItemId.Length > 0) return;
        _pendingPotionUseItemId = itemId;
        _pendingPotionUseSlot = slot;
        _pendingPotionUseRemaining = PotionTeleportDelaySeconds;
        _useCooldown = Mathf.Max(_useCooldown, PotionUseTimeSeconds);
        // Vanilla Player.ItemCheck item 2350/4870 ItemTimeIsZero branch:
        // ApplyItemTime(item) then SoundEngine.PlaySound(SoundID.Item3).
        if (SoundManager.Instance != null)
            SoundManager.Instance.PlayLegacy(2, 3, GlobalPosition);
        else
            SoundManager.Play("Item_3", -4f, 0.06f);
    }

    private void CancelPendingPotionUse()
    {
        _pendingPotionUseItemId = string.Empty;
        _pendingPotionUseSlot = -1;
        _pendingPotionUseRemaining = 0f;
    }

    /// <summary>Deterministic test hook: advance pending Recall/Potion of Return item time.</summary>
    public void AdvancePotionUseForTest(float seconds) => AdvancePendingPotionUse(seconds);

    private void AdvancePendingPotionUse(float delta)
    {
        if (_pendingPotionUseItemId.Length == 0) return;
        _pendingPotionUseRemaining -= Math.Max(0f, delta);
        if (_pendingPotionUseRemaining > 0f) return;
        string itemId = _pendingPotionUseItemId;
        int slot = _pendingPotionUseSlot;
        CancelPendingPotionUse();
        if (slot < 0 || slot >= Inventory.MainSlots) return;
        var stack = Inventory.Main[slot];
        if (stack.IsEmpty || stack.ItemId != itemId) return;

        // Vanilla itemTime == 20 branch: play HeldItem.UseSound (Item_6), teleport,
        // then consume one item.
        PlayItemUseOrSound(itemId, "Item_6", -4f, 0.04f);
        if (itemId == "RecallPotion")
        {
            PrepareSpawn();
            Enable = true;
            Inventory.RemoveItem(slot, 1);
            RecallPotionUses++;
        }
        else if (itemId == "PotionOfReturn")
        {
            UsePotionOfReturn();
            Inventory.RemoveItem(slot, 1);
        }
    }

    private void UsePotionOfReturn()
    {
        if (_main?.Terrain == null) return;
        Vector3 original = GlobalPosition;
        ClearPotionOfReturnPortals();
        PrepareSpawn();
        Enable = true;
        _potionOfReturnOriginalPosition = original;
        _potionOfReturnHomePosition = GlobalPosition;
        SpawnPotionOfReturnPortals(original, GlobalPosition);
        PotionOfReturnUses++;
    }

    private void SpawnPotionOfReturnPortals(Vector3 original, Vector3 home)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main == null) return;
        Vector3 forward = -Transform.Basis.Z;
        forward.Y = 0f;
        forward = forward.LengthSquared() > 0.001f ? forward.Normalized() : Vector3.Forward;
        Vector3 offset = forward * 2.0f + Vector3.Up * 0.45f;
        _portalOfReturnExit = new PotionOfReturnPortal { Name = "PotionOfReturnExitPortal", IsHomePortal = false };
        main.AddChild(_portalOfReturnExit);
        _portalOfReturnExit.GlobalPosition = original + offset;
        _portalOfReturnHome = new PotionOfReturnPortal { Name = "PotionOfReturnHomePortal", IsHomePortal = true };
        main.AddChild(_portalOfReturnHome);
        _portalOfReturnHome.GlobalPosition = home + offset;
    }

    private void ClearPotionOfReturnPortals()
    {
        if (_portalOfReturnHome != null && GodotObject.IsInstanceValid(_portalOfReturnHome))
            _portalOfReturnHome.QueueFree();
        if (_portalOfReturnExit != null && GodotObject.IsInstanceValid(_portalOfReturnExit))
            _portalOfReturnExit.QueueFree();
        _portalOfReturnHome = null;
        _portalOfReturnExit = null;
        _potionOfReturnOriginalPosition = null;
        _potionOfReturnHomePosition = null;
    }

    /// <summary>Return through the home Potion of Return portal (vanilla gate interaction; right-click nearby in 3D).</summary>
    public bool TryUsePotionOfReturnPortal()
    {
        if (_potionOfReturnHomePosition is not { } home || _potionOfReturnOriginalPosition is not { } original)
            return false;
        if (_portalOfReturnHome == null || !GodotObject.IsInstanceValid(_portalOfReturnHome))
            return false;
        if (GlobalPosition.DistanceTo(home) > 4.5f)
            return false;
        Vector3 fromPosition = GlobalPosition;
        ClearPotionOfReturnPortals();
        TeleportToPosition(original, waitForTerrain: true);
        Vector3 toPosition = GlobalPosition;
        PotionOfReturnReturns++;
        // Vanilla Player.Teleport Style=8 plays SoundID.Item6 at both the old
        // position (vector) and the destination (newPos).
        PlayItemUseOrSoundAt("PotionOfReturn", fromPosition, "Item_6");
        PlayItemUseOrSoundAt("PotionOfReturn", toPosition, "Item_6");
        return true;
    }

    private SightHighlighter EnsureSightHighlighter()
    {
        if (_sightHighlighter != null && GodotObject.IsInstanceValid(_sightHighlighter))
            return _sightHighlighter;
        _sightHighlighter = new SightHighlighter { Name = "SightHighlights", PlayerOwner = this };
        var parent = _main ?? GetTree()?.CurrentScene as Main;
        if (parent != null)
            parent.AddChild(_sightHighlighter);
        else
            AddChild(_sightHighlighter);
        return _sightHighlighter;
    }

    private void UpdateSightHighlights(float dt)
    {
        if (!SpelunkerActive && !HunterActive && !DangersenseActive && !BiomeSightActive)
        {
            if (_sightHighlighter != null && GodotObject.IsInstanceValid(_sightHighlighter))
                _sightHighlighter.UpdateHighlights(this, dt);
            return;
        }
        EnsureSightHighlighter().UpdateHighlights(this, dt);
    }

    /// <summary>Test/showcase helper: force an immediate sight highlight scan/clear.</summary>
    public void RefreshSightHighlightsForTest() =>
        EnsureSightHighlighter().UpdateHighlights(this, 0f, force: true);

    public void PrepareSpawn()
    {
        CancelPendingPotionUse();
        SetGravityFlipped(false);
        ResetRopeClimbState();
        ClearPotionOfReturnPortals();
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
        UpdateStonedTransition();
        UpdateBannerBuff(dt);
        if (_downTapWindow > 0f) _downTapWindow = Math.Max(0f, _downTapWindow - dt);
        UpdateLunarArmorState(dt);
        if (_useCooldown > 0f) _useCooldown = Math.Max(0f, _useCooldown - dt);
        if (IsDead) CancelPendingPotionUse();
        else AdvancePendingPotionUse(dt);
        if (_shieldParryTicks > 0) _shieldParryTicks--;
        if (ShieldRaised && (Inventory.SelectedItem?.ItemId != "DD2SquireDemonSword" ||
            !Equipment.HasRaisableShield || (_mainGameUi != null && _mainGameUi.BlocksWorldInput)))
            TryTogglingShield(false);
        if (_invincibilityTimer > 0)
            _invincibilityTimer -= dt;

        // Band of Regeneration (+1 HP/s) & vanilla passive Mana regen
        if (Enable && !IsDead)
        {
            if (Health < EffectiveMaxHealth)
            {
                float hpInterval = NaturalHealthRegenInterval;
                _hpRegenTimer += dt;
                if (_hpRegenTimer >= hpInterval)
                {
                    _hpRegenTimer = 0f;
                    Health = Math.Min(EffectiveMaxHealth, Health + 1);
                }
            }
            if (Health < EffectiveMaxHealth && Equipment.TotalLifeRegenBonus > 0f)
            {
                // Old One's Army armor lifeRegen stat: +1 HP per 2 lifeRegen points per second.
                _armorLifeRegenAccumulator += dt * Equipment.TotalLifeRegenBonus * 0.5f;
                int heal = (int)_armorLifeRegenAccumulator;
                if (heal > 0)
                {
                    _armorLifeRegenAccumulator -= heal;
                    Health = Math.Min(EffectiveMaxHealth, Health + heal);
                }
            }
            if (Mana < EffectiveMaxMana)
            {
                _manaRegenTimer += dt;
                if (_manaRegenTimer >= 0.45f)
                {
                    _manaRegenTimer = 0f;
                    Mana = Math.Min(EffectiveMaxMana, Mana + 1);
                }
            }
            UpdateVolatileGelatin(dt);
            UpdateBoneHelm(dt);
            UpdateMusicBoxRecording(dt);
        }

        if (_main?.WorldEvents?.ActiveInvasion != "OldOnesArmy")
            PurgeEtherianMana();
        UpdateHeldItemVisual(dt);
        UpdateBuffVisuals(dt);
        UpdateInferno(dt);
        UpdateSoulDrainRegen(dt);
        UpdateThirdPersonWalkAnim(dt);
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
        if (!SmartCursorWanted && !AutoReuseRules.AllowsHeldUse(Inventory.SelectedItem, GameSettings.AutoReuseAllItems))
            return false;
        PerformAttack();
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
        if (!Equipment.HasAccessory("VolatileGelatin"))
        {
            _volatileGelatinTicks = 0f;
            return;
        }
        _volatileGelatinTicks += dt * 60f;
        if (_volatileGelatinTicks <= 40f) return;
        _volatileGelatinTicks = 0f;
        Entity? target = null;
        float bestDistance = 20f;
        foreach (var entity in PlayerSentry.EnumerateHostiles(this, this))
        {
            float distance = entity.GlobalPosition.DistanceTo(GlobalPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                target = entity;
            }
        }
        if (target == null || _main == null) return;
        Vector3 origin = GlobalPosition + Vector3.Up * 0.9f;
        Vector3 dir = target.GlobalPosition + Vector3.Up * 0.7f - origin;
        if (dir.LengthSquared() < 0.001f) return;
        dir = dir.Normalized();
        _main.AddChild(new MagicProjectile
        {
            Position = origin,
            Velocity = dir * 12f,
            Damage = 65,
            PierceRemaining = 3,
            BoltColor = new Color(0.42f, 0.72f, 1f),
            Kind = DamageType.Ranged,
            OwnerPlayer = this,
            SpriteName = "Projectile_937",
            SpriteFrames = 1,
            SpritePixelWorldSize = 0.045f,
            SpriteFps = 8f,
        });
    }

    private void UpdateThirdPersonWalkAnim(float delta)
    {
        if (!ThirdPersonView) return;
        bool moving = (Velocity.X * Velocity.X + Velocity.Z * Velocity.Z) > 0.1f;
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
        if (!Enable)
        {
            StartRunning();
            return;
        }
        Move(delta);
        if (_tileContactDamageTicks > 0) _tileContactDamageTicks--;
        using var physicsVoxelTool = _main?.Terrain?.GetVoxelTool();
        UpdateTileSuffocation(physicsVoxelTool);
        UpdateThornContact(physicsVoxelTool);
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
                _mainGameUi.OpenDresser(chest);
            else
                _mainGameUi.OpenChest(chest);
            return true;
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
                    if (fixture.MusicCue >= 0) SoundManager.Play("Mech_0", pitchJitter: 0.1f);
                    else SoundManager.Play("Menu_Tick", -3f);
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
            float yawDelta = Mathf.DegToRad(-mouseMotion.Relative.X * RotateSenX * GameSettings.Sensitivity);
            // While seated the body faces the chair; mouse yaw turns the camera in place
            // and is folded back into player yaw on SitUp.
            if (IsSitting && _camera3D != null)
                _camera3D.RotateY(yawDelta);
            else
                RotateY(yawDelta);
            _camera3D.RotateX(Mathf.DegToRad(-mouseMotion.Relative.Y * RotateSenY * GameSettings.Sensitivity));
            var tmpX = Mathf.Clamp(_camera3D.Rotation.X, Mathf.DegToRad(-89), Mathf.DegToRad(89));
            _camera3D.Rotation = new Vector3(tmpX, _camera3D.Rotation.Y, 0);
        }
        else if (@event is InputEventMouseButton mouseButton)
        {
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
            if (mouseButton.ButtonIndex == MouseButton.Left && !_mainGameUi.PointInUi(point) && _useCooldown <= 0f)
            {
                _main.MouseInGame();
                PerformAttack();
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


    /// <summary>Horizontal move intent sampled at the start of the last Move tick (auto-door direction).</summary>
    public Vector3 LastMoveDirection { get; private set; }

    private void Move(double delta)
    {
        float dt = (float)delta;
        bool movementBlocked = _mainGameUi.BlocksMovement || HasBuff("Stoned");
        if (IsSitting)
        {
            _ropeClimbing = false;
            UpdateSitting(dt);
            if (IsSitting) return;
        }
        var fluid = _main?.FluidSystem?.ProcessPlayerFluid(this, dt) ?? FluidType.None;
        bool inFluid = fluid != FluidType.None;
        OnLiquidSurface = false;
        SurfaceLiquidType = FluidType.None;

        // Read movement intent early (needed by grapple, minecart rails and mount physics).
        Vector2 inputDir = movementBlocked ? Vector2.Zero : Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        Vector3 direction = (Transform.Basis * new Vector3(inputDir.X, 0, inputDir.Y)).Normalized();
        if (Buffs.HasBuff("Confused")) direction = -direction;
        LastMoveDirection = new Vector3(direction.X, 0f, direction.Z);
        bool jumpHeld = !movementBlocked && Input.IsActionPressed("jump");
        bool jumpPressed = !movementBlocked && Input.IsActionJustPressed("jump");
        bool holdingDown = !movementBlocked && Input.IsActionPressed("move_back");

        // While latched to one or more grappling hooks, Space releases them; otherwise the
        // averaged anchor pull (vanilla Player.GetGrapplingForces + GrappleMovement) moves us.
        if (SpecialEquip?.IsGrappling == true)
        {
            if (jumpPressed)
            {
                SpecialEquip.ReleaseHook();
                Velocity = new Vector3(Velocity.X, JumpVelocity * 0.85f, Velocity.Z);
            }
            else
            {
                SpecialEquip.ApplyGrappleVelocity(this, direction, dt);
            }
            _ropeClimbing = false;
            MoveAndSlide();
            ClampToWorldBounds();
            return;
        }

        Vector3 velocity = Velocity;
        bool hoverMount = SpecialEquip?.IsHoverMount == true;
        bool flightMount = SpecialEquip?.IsPoweredFlightMount == true;
        bool specialFlight = hoverMount || flightMount;
        bool ufoMount = SpecialEquip?.IsUfoMount == true;
        bool shipMount = specialFlight;

        // Minecart rails auto-magnet snap, centerline alignment, acceleration and boosters.
        bool wasOnTrack = SpecialEquip?.IsOnMinecartTrack == true;
        bool trackRiding = false;
        bool trackHandled = false;
        if (SpecialEquip != null && SpecialEquip.IsMounted)
        {
            bool followUp = !movementBlocked && Input.IsActionPressed("move_forward");
            if (SpecialEquip.UpdateMinecartTrackPhysics(this, dt, direction, jumpPressed,
                    ref velocity, holdingDown, followUp))
            {
                trackRiding = true;
                trackHandled = true;
            }
            else if (wasOnTrack && (SpecialEquip.TrackJumpedOffThisTick ||
                SpecialEquip.TrackRampLaunchedThisTick))
            {
                trackHandled = true;
            }
        }

        // Gravitation buff (buff 18): fresh Up key press (reverse_gravity, arrow Up) flips gravity;
        // buff expiry / mounting resets gravDir to +1 like vanilla gravControl / flag18 handling.
        if (!Buffs.HasBuff("Gravitation") || ufoMount || shipMount || trackRiding)
            ResetGravityFlipIfNeeded();
        else if (!movementBlocked && Input.IsActionJustPressed("reverse_gravity"))
            ToggleGravityFlip();

        // Water Walking buff (buff 15): stand on the top surface of water/honey/lava (vanilla
        // Collision.WaterCollision with waterWalk=true) unless holding DOWN (move_back) to enter.
        bool onLiquidSurface = false;
        FluidType surfaceFluid = FluidType.None;
        bool waterWalking = Buffs.HasBuff("WaterWalking") && !_gravityFlipped && !specialFlight && !trackRiding;
        if (waterWalking && !holdingDown && !inFluid && _main?.FluidSystem != null)
        {
            float feetOffset = GetFeetOffsetY();
            float feetY = GlobalPosition.Y - feetOffset;
            float nextFeetY = feetY + velocity.Y * dt;
            if (_main.FluidSystem.TryGetWaterWalkingSurface(GlobalPosition, feetY, nextFeetY, 0.4f,
                out float surfaceY, out FluidType surfaceType))
            {
                onLiquidSurface = true;
                surfaceFluid = surfaceType;
                GlobalPosition = new Vector3(GlobalPosition.X, surfaceY + feetOffset, GlobalPosition.Z);
                if (velocity.Y < 0f) velocity.Y = 0f;
            }
        }
        OnLiquidSurface = onLiquidSurface;
        SurfaceLiquidType = surfaceFluid;
        bool onFloor = IsOnFloor() || onLiquidSurface || trackRiding;
        float gravitySign = GravityDirection;

        bool specialRopeMovement = trackHandled || specialFlight || SpecialEquip?.IsMounted == true;
        if (UpdateRopeClimbing(dt, inputDir, jumpHeld, jumpPressed,
                _mainGameUi.BlocksMovement, specialRopeMovement))
        {
            MoveAndSlide();
            ClampToWorldBounds();
            return;
        }

        if (trackHandled)
        {
            // Rail physics owns vertical position; jumping off keeps the launch velocity.
            _wasAirborne = false;
            _canDoubleJump = false;
            _fallStartY = GlobalPosition.Y;
            if (trackRiding) velocity.Y = 0f;
        }
        else if (hoverMount)
        {
            // Bee / UFO / Witch Broom hover flight (vanilla Mount.Hover).
            _wasAirborne = false;
            _canDoubleJump = false;
            _fallStartY = GlobalPosition.Y;
            ApplyHoverControlForMount(onFloor, jumpHeld, holdingDown, velocity, out bool hoverUp, out bool hoverDown);
            SpecialEquip!.UpdateMountHover(dt, onFloor, hoverUp, hoverDown, ref velocity);
        }
        else if (flightMount)
        {
            // The Black Spot / Reindeer flight: finite fuel refilled on ground; holding jump
            // thrusts upward while fuel remains, otherwise the mount gently descends/falls.
            _wasAirborne = false;
            _canDoubleJump = false;
            _fallStartY = GlobalPosition.Y;
            bool thrust = SpecialEquip!.UpdatePirateShipFlight(dt, onFloor, jumpHeld);
            if (thrust)
                velocity.Y = Mathf.MoveToward(velocity.Y, 5.2f, 32f * dt);
            else if (SpecialEquip.PirateShipFlightTicks > 0f)
            {
                if (!onFloor)
                    velocity.Y = Mathf.MoveToward(velocity.Y, -1.4f, 20f * dt);
                else if (velocity.Y > 0f)
                    velocity.Y = 0f;
            }
            else if (!onFloor)
            {
                velocity.Y += GetGravity().Y * dt;
            }
        }
        else if (onFloor || inFluid)
        {
            // Classic Terraria fall damage (> 25 blocks = 12.5m fall distance; water/liquid
            // surface negates fall damage). Mounts scale damage and add safe fall distance.
            if (_wasAirborne && !inFluid && !onLiquidSurface)
            {
                float fallBlocks = (_fallStartY - GlobalPosition.Y) * gravitySign / Constants.BlockSize;
                if (HasBuff("Stoned"))
                {
                    int dropBlocks = (int)MathF.Floor(MathF.Max(0f, fallBlocks));
                    int stonedFall = StonedFallDamage(dropBlocks);
                    if (stonedFall > 0)
                    {
                        // Vanilla Player fall check: stoned falls use PlayerDeathReason.ByOther(5).
                        TakeDamage(stonedFall, Vector3.Zero, 0f, DamageType.Fall,
                            PlayerDeathSource.ByOther(VanillaDeathOtherPetrified));
                        _invincibilityTimer = 0f; // vanilla immune=false after stoned fall Hurt
                    }
                }
                else
                {
                    float safeBlocks = 25f + (SpecialEquip?.MountExtraFallBlocks ?? 0);
                    if (fallBlocks > safeBlocks)
                    {
                        float fallScale = SpecialEquip?.MountFallDamageMultiplier ?? 1f;
                        int fallDmg = Mathf.RoundToInt((fallBlocks - safeBlocks) * 10f * fallScale);
                        if (fallDmg > 0)
                            TakeDamage(fallDmg, Vector3.Zero, 0f, DamageType.Fall);
                    }
                }
            }
            _wasAirborne = false;
            // Vanilla RefreshDoubleJumps only fires when resting/grounded (velocity.Y == 0),
            // not every tick while swimming mid-water.
            if (onFloor)
                _canDoubleJump = Equipment.HasAccessory("CloudInABottle") && !(SpecialEquip?.MountBlocksExtraJumps == true);
            if (inFluid)
            {
                // Vanilla Player.Update liquid gravity ratios (water/lava 0.2/0.4, honey 0.1/0.4,
                // shimmer 0.15/0.4) and reduced terminal sink speed.
                float gravityFactor = fluid switch
                {
                    FluidType.Honey => 0.25f,
                    FluidType.Shimmer => 0.375f,
                    _ => 0.5f,
                };
                velocity += GetGravity() * gravitySign * gravityFactor * dt;
                float maxSink = fluid == FluidType.Honey ? 3.0f : fluid == FluidType.Shimmer ? 5.0f : 6.0f;
                if (velocity.Y * gravitySign > maxSink)
                    velocity.Y = maxSink * gravitySign;
            }
            else if (onLiquidSurface)
                velocity.Y = 0f;
        }
        else
        {
            if (!_wasAirborne)
            {
                _wasAirborne = true;
                _fallStartY = GlobalPosition.Y;
            }
            else if ((GlobalPosition.Y - _fallStartY) * gravitySign > 0f)
            {
                _fallStartY = GlobalPosition.Y;
            }
            velocity += GetGravity() * gravitySign * dt;
        }

        // Handle Jump, Swimming & Cloud in a Bottle Double-Jump. Vanilla Player.Update /
        // controlJump: a liquid jump starts only on a fresh press from rest/grounded
        // (velocity.Y == 0) or anywhere in liquid with Flipper (accFlipper), and holding JUMP
        // never swims upward continuously. Dry jumps keep their fresh-press rule (mounts with
        // constantJump like Slime/Pillion bounce repeatedly while JUMP is held).
        if (!trackHandled && !specialFlight)
        {
            bool accFlipper = HasFlipperSwim || (CanFloatInWater && inFluid && !holdingDown);
            bool flipperKick = inFluid && accFlipper && SpecialEquip?.IsMinecartMount != true;
            bool constantMountHeld = onFloor && SpecialEquip?.MountConstantJump == true && jumpHeld;
            bool liquidJumpStart = inFluid && ((jumpPressed && (onFloor || flipperKick)) || constantMountHeld);
            if (liquidJumpStart)
            {
                float liquidScale = SpecialEquip?.IsMounted == true
                    ? (SpecialEquip?.MountJumpScale ?? 1f)
                    : FluidJumpVelocityScale(fluid);
                velocity.Y = JumpVelocity * liquidScale * gravitySign;
            }
            else if (onFloor && (jumpPressed || constantMountHeld))
            {
                velocity.Y = JumpVelocity * (SpecialEquip?.MountJumpScale ?? 1f) * gravitySign;
            }
            else if (jumpPressed && _canDoubleJump && !(SpecialEquip?.MountBlocksExtraJumps == true) &&
                Equipment.HasAccessory("CloudInABottle"))
            {
                _canDoubleJump = false;
                float doubleJumpScale = inFluid
                    ? (SpecialEquip?.IsMounted == true
                        ? (SpecialEquip?.MountJumpScale ?? 1f)
                        : FluidJumpVelocityScale(fluid)) * 0.92f
                    : 0.92f;
                velocity.Y = JumpVelocity * doubleJumpScale * gravitySign;
                _fallStartY = GlobalPosition.Y; // Cloud jump resets fall distance!
                SoundManager.PlayDoubleJump();
            }
        }
        else if (specialFlight)
        {
            _canDoubleJump = false;
        }

        float fluidSpeedMult = fluid switch
        {
            FluidType.Honey => HoneyMovementSpeedMultiplier,
            FluidType.Water or FluidType.Lava => WaterMovementSpeedMultiplier,
            _ => 1.0f,
        };

        if (!trackHandled)
        {
            if (SpecialEquip?.IsMounted == true)
            {
                // Vanilla mount movement: RunSpeed caps normal acceleration, DashSpeed is
                // reached via the slow secondary acceleration branch (Unicorn, Goat, Horses).
                float accel = SpecialEquip.MountAccelerationMetersPerSecond2 * Mathf.Max(0.5f, fluidSpeedMult);
                bool airborne = !onFloor;
                float runSpeed = SpecialEquip.MountRunSpeedMeters(airborne) * fluidSpeedMult;
                float dashSpeed = Mathf.Max(runSpeed, SpecialEquip.MountDashSpeedMeters(airborne) * fluidSpeedMult);
                if (direction != Vector3.Zero)
                {
                    Vector3 d = new Vector3(direction.X, 0f, direction.Z);
                    if (d.LengthSquared() > 0.0001f) d = d.Normalized();
                    Vector3 horiz = new Vector3(velocity.X, 0f, velocity.Z);
                    float parallel = horiz.Dot(d);
                    bool aboveRun = parallel >= runSpeed - 0.12f;
                    float targetSpeed = aboveRun ? dashSpeed : runSpeed;
                    float rate = aboveRun ? accel * 0.2f : accel;
                    if (parallel < 0f && targetSpeed > 0f) rate = Mathf.Max(rate, accel);
                    float newParallel = Mathf.MoveToward(parallel, targetSpeed, rate * dt);
                    Vector3 perp = horiz - d * parallel;
                    perp = perp.MoveToward(Vector3.Zero, accel * dt);
                    velocity.X = d.X * newParallel + perp.X;
                    velocity.Z = d.Z * newParallel + perp.Z;
                }
                else
                {
                    float decel = onFloor ? Mathf.Max(accel * 2f, 8f) : Mathf.Max(accel, 2.4f);
                    velocity.X = Mathf.MoveToward(velocity.X, 0f, decel * dt);
                    velocity.Z = Mathf.MoveToward(velocity.Z, 0f, decel * dt);
                }
            }
            else
            {
                float speed = EffectiveSpeed * fluidSpeedMult;
                if (direction != Vector3.Zero)
                {
                    velocity.X = direction.X * speed;
                    velocity.Z = direction.Z * speed;
                }
                else
                {
                    velocity.X = Mathf.MoveToward(Velocity.X, 0, speed);
                    velocity.Z = Mathf.MoveToward(Velocity.Z, 0, speed);
                }
            }
        }

        if (Buffs.HasBuff("Featherfall") && !onFloor && !inFluid && !specialFlight && !trackRiding && velocity.Y * gravitySign < 0f)
        {
            float cap = FeatherfallVelocityCap(jumpHeld);
            if (velocity.Y * gravitySign < cap) velocity.Y = cap * gravitySign;
            _fallStartY = GlobalPosition.Y; // slowFall resets fall start every tick (no fall damage).
        }

        Velocity = velocity;
        MoveAndSlide();
        ClampToWorldBounds();
    }

    /// <summary>Vanilla jump peak estimate in pixels: hold speed (jumpSpeed - gravity) for
    /// jumpHeight + 1 ticks (trigger + held frames), then ballistic deceleration.</summary>
    private static float VanillaJumpPeakPixels(float jumpSpeedPx, int jumpHeightTicks, float gravityPx)
    {
        float holdSpeed = jumpSpeedPx - gravityPx;
        return holdSpeed * (jumpHeightTicks + 1) + holdSpeed * holdSpeed / (2f * gravityPx);
    }

    /// <summary>
    /// Vanilla Player.Update liquid jump parameters (water/lava jumpSpeed 6.01, jumpHeight 30,
    /// gravity 0.2; shimmer 5.51/23/0.15; honey 5.01/15/0.1) give peak-height ratios vs dry
    /// (5.01/15/0.4) of ~2.64 / ~2.24 / ~1.98. The 3D dry jump is a single impulse, so scale
    /// the liquid launch velocity by sqrt(heightRatio * projectGravityFactor) to preserve those
    /// relative arcs under the project's reduced liquid gravity factors (0.5 / 0.375 / 0.25).
    /// </summary>
    private static float FluidJumpVelocityScale(FluidType fluid)
    {
        if (fluid == FluidType.None) return 1f;
        float dryPeak = VanillaJumpPeakPixels(5.01f, 15, 0.4f);
        (float peak, float gravityFactor) = fluid switch
        {
            FluidType.Water or FluidType.Lava => (VanillaJumpPeakPixels(6.01f, 30, 0.2f), 0.5f),
            FluidType.Shimmer => (VanillaJumpPeakPixels(5.51f, 23, 0.15f), 0.375f),
            FluidType.Honey => (VanillaJumpPeakPixels(5.01f, 15, 0.1f), 0.25f),
            _ => (dryPeak, 1f),
        };
        return Mathf.Sqrt(peak / dryPeak * gravityFactor);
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
