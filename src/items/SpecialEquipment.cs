using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D.items;

/// <summary>
/// Implements vanilla Terraria special equipment mechanics in 3D:
/// - Multi-hook grappling (latched hooks pull toward their average anchor, verify supports,
///   release on jump/support loss and respect each hook's reach/force/max-latch rules)
/// - Mounts (Slime, Bee, Unicorn, Goat, Horses, UFO, Witch Broom, Scutlix, Pirate Ship,
///   Reindeer, Spooky Wood, Santank, carts) with vanilla run/acceleration/jump/flight stats
/// - Minecart rails (track blocks auto-snap/accelerate carts, boosters add speed, pressure
///   tracks pulse wiring)
/// - Shadow Orb Light Pet and Radio Thing sepia filter
/// </summary>
public partial class SpecialEquipmentController : Node3D
{
    public Player Player { get; set; } = null!;

    // ── Grappling hook catalog & state (vanilla Projectile.AI_007_GrapplingHooks) ──
    public sealed record HookSpec(string ItemId, string Kind, float ReachCells, float PullSpeed, int MaxLatched, bool Teleports);

    private static readonly Dictionary<string, HookSpec> HookSpecs = new()
    {
        ["GrapplingHook"] = new("GrapplingHook", "Standard", 18.75f, 11f, 3, false),
        ["IvyWhip"] = new("IvyWhip", "Standard", 25f, 11f, 3, false),
        ["DualHook"] = new("DualHook", "Standard", 27.5f, 12.5f, 1, false),
        ["WebSlinger"] = new("WebSlinger", "Standard", 23.5f, 11f, 8, false),
        ["AmethystHook"] = new("AmethystHook", "Standard", 18.75f, 11f, 3, false),
        ["TopazHook"] = new("TopazHook", "Standard", 20.625f, 11f, 3, false),
        ["SapphireHook"] = new("SapphireHook", "Standard", 22.5f, 11f, 3, false),
        ["EmeraldHook"] = new("EmeraldHook", "Standard", 24.375f, 11f, 3, false),
        ["RubyHook"] = new("RubyHook", "Standard", 26.25f, 11f, 3, false),
        ["DiamondHook"] = new("DiamondHook", "Standard", 28.125f, 11f, 3, false),
        ["SkeletronHand"] = new("SkeletronHand", "Standard", 26.5f, 11f, 2, false),
        ["BatHook"] = new("BatHook", "Standard", 31.25f, 14f, 3, false),
        ["SpookyHook"] = new("SpookyHook", "Standard", 34.4f, 11f, 3, false),
        ["CandyCaneHook"] = new("CandyCaneHook", "Standard", 25f, 11f, 3, false),
        ["ChristmasHook"] = new("ChristmasHook", "Standard", 34.4f, 11f, 3, false),
        ["SlimeHook"] = new("SlimeHook", "Standard", 18.75f, 11f, 3, false),
        ["AntiGravityHook"] = new("AntiGravityHook", "AntiGravity", 31.25f, 11f, 3, false),
        ["TendonHook"] = new("TendonHook", "Standard", 30f, 11f, 3, false),
        ["ThornHook"] = new("ThornHook", "Standard", 30f, 11f, 3, false),
        ["IlluminantHook"] = new("IlluminantHook", "Standard", 30f, 11f, 3, false),
        ["WormHook"] = new("WormHook", "Standard", 30f, 11f, 3, false),
        ["LunarHook"] = new("LunarHook", "Standard", 34.4f, 16f, 4, false),
        ["StaticHook"] = new("StaticHook", "Standard", 37.5f, 11f, 1, false),
        ["AmberHook"] = new("AmberHook", "Standard", 26.25f, 11f, 3, false),
        ["SquirrelHook"] = new("SquirrelHook", "Standard", 18.75f, 11f, 3, false),
        ["QueenSlimeHook"] = new("QueenSlimeHook", "QueenSlime", 31.25f, 11f, 1, true),
    };

    private static readonly string[] HookInventoryOrder =
    [
        "GrapplingHook", "AmethystHook", "TopazHook", "SapphireHook", "EmeraldHook",
        "RubyHook", "DiamondHook", "AmberHook", "IvyWhip", "SlimeHook", "SkeletronHand",
        "DualHook", "WebSlinger", "SquirrelHook", "BatHook", "CandyCaneHook", "SpookyHook",
        "ChristmasHook", "TendonHook", "ThornHook", "IlluminantHook", "WormHook",
        "StaticHook", "AntiGravityHook", "LunarHook", "QueenSlimeHook",
    ];

    private sealed class HookLatch
    {
        public string ItemId = string.Empty;
        public string Kind = "Standard";
        public Vector3I Cell;
        public Vector3 Anchor;
        public float PullSpeed = 11f;
        public int MaxLatched = 3;
        public bool IsAntiGravity;
    }

    private readonly List<HookLatch> _hookLatches = new();
    private readonly List<MeshInstance3D> _extraHookChains = new();
    private readonly List<MeshInstance3D> _extraHookTips = new();
    public bool IsGrappling => _hookLatches.Count > 0;
    public Vector3 GrappleAnchor { get; private set; }
    public string ActiveHookKind { get; private set; } = "Standard";
    public string ActiveHookItemId { get; private set; } = string.Empty;
    public int ActiveHookCount => _hookLatches.Count;
    public bool AntiGravityHookActive => _hookLatches.Any(h => h.Kind == "AntiGravity");
    public bool AntiGravityHookTipVisible => _antiGravityHookTipSprite != null && _antiGravityHookTipSprite.Visible;
    public string AntiGravityHookTipSpriteName => _antiGravityHookTipSprite?.SpriteName ?? string.Empty;
    private MeshInstance3D _hookChainMesh = null!;
    private MeshInstance3D _hookTipMesh = null!;
    private Hd2dSprite? _antiGravityHookTipSprite;

    // ── Mount stats from vanilla Mount.Initialize ───────────────────────────────
    public sealed record MountStats(
        float RunSpeed, float DashSpeed, float Acceleration, float JumpSpeed,
        float FallDamage = 1f, int ExtraFall = 0, bool ConstantJump = false,
        bool BlockExtraJumps = false, bool Hover = false, int FlightTimeMax = 0,
        bool IgnoresHoverFatigue = false, bool IsMinecart = false, bool CanRideTracks = false,
        bool Additive = false, float AllDamageBonus = 0f);

    private static readonly Dictionary<string, MountStats> MountStatsByKind = new()
    {
        ["Slime"] = new(4f, 4f, 0.18f, 8.25f, 0.5f, 10, ConstantJump: true),
        ["Pillion"] = new(5.5f, 5.5f, 0.2f, 7.25f, 0.5f, 0, ConstantJump: true, FlightTimeMax: 80),
        ["Bee"] = new(2f, 2f, 0.16f, 4f, 0f, 0, BlockExtraJumps: true, Hover: true, FlightTimeMax: 320),
        ["UFO"] = new(8f, 8f, 0.16f, 4f, 0f, 0, BlockExtraJumps: true, Hover: true, FlightTimeMax: 320, IgnoresHoverFatigue: true),
        ["WitchBroom"] = new(9f, 9f, 0.16f, 4f, 0f, 0, BlockExtraJumps: true, Hover: true, FlightTimeMax: 320, IgnoresHoverFatigue: true),
        ["PirateShip"] = new(3f, 6f, 0.12f, 1f, 0f, 0, BlockExtraJumps: true, FlightTimeMax: 320, IgnoresHoverFatigue: true),
        ["Reindeer"] = new(5.5f, 12f, 0.09f, 5.31f, 0f, 0, FlightTimeMax: 160),
        ["Scutlix"] = new(8f, 8f, 0.4f, 10.01f, 0f),
        ["Unicorn"] = new(4f, 12f, 0.3f, 8.01f, 0.2f),
        ["Goat"] = new(4f, 12f, 0.3f, 8.01f, 0.2f),
        ["PaintedHorse"] = new(3f, 9f, 0.25f, 7.01f, 0.5f),
        ["MajesticHorse"] = new(3f, 9f, 0.25f, 7.01f, 0.5f),
        ["DarkHorse"] = new(3f, 9f, 0.25f, 7.01f, 0.5f),
        ["SpookyWood"] = new(12f, 16f, 0.5f, 7f, 0.1f),
        ["Santank"] = new(8f, 8f, 0.4f, 9.01f, 0f),
        ["GolfCart"] = new(8f, 8f, 0.25f, 8.01f, 0.2f),
        ["Wolf"] = new(9.5f, 9.5f, 0.18f, 9.01f, 0.1f),
        ["Rat"] = new(4.5f, 7.5f, 0.15f, 6.01f, 0.1f),
        ["Minecart"] = new(13f, 13f, 0.04f, 5.15f, 1f, 0, BlockExtraJumps: true, IsMinecart: true, CanRideTracks: true),
        ["PirateMinecart"] = new(13f, 13f, 0.04f, 5.15f, 1f, 0, BlockExtraJumps: true, IsMinecart: true, CanRideTracks: true),
        ["RollerSkates"] = new(1f, 1f, 0.1f, 1f, 1f, 0, Additive: true, CanRideTracks: true),
        ["RollerSkatesGreen"] = new(1f, 1f, 0.1f, 1f, 1f, 0, Additive: true, CanRideTracks: true),
        ["RollerSkatesWhite"] = new(1f, 1f, 0.1f, 1f, 1f, 0, Additive: true, CanRideTracks: true),
        ["RollerSkatesPink"] = new(1f, 1f, 0.1f, 1f, 1f, 0, Additive: true, CanRideTracks: true),
        // Vanilla Mount.SetAsChillet: runSpeed 3, acceleration 0.32, fallDamage 0.5,
        // jumpSpeed 8.01 (Chillet/Chillet Ignis) or 8.1 (Trusty), dash 6.5 or 9,
        // and Mount.UpdateEffects grants +10% to all damage classes.
        ["Chillet"] = new(3f, 6.5f, 0.32f, 8.01f, 0.5f, AllDamageBonus: 0.1f),
        ["ChilletIgnis"] = new(3f, 6.5f, 0.32f, 8.01f, 0.5f, AllDamageBonus: 0.1f),
        ["TrustyChillet"] = new(3f, 9f, 0.32f, 8.1f, 0.5f, AllDamageBonus: 0.1f),
        ["TrustyChilletIgnis"] = new(3f, 9f, 0.32f, 8.1f, 0.5f, AllDamageBonus: 0.1f),
        // Vanilla Mount.Initialize mounts[12] Cute Fishron (Shrimpy Truffle):
        // runSpeed 2, dashSpeed 1, acceleration 0.2, jumpSpeed 3, fallDamage 0,
        // usesHover, flightTimeMax/fatigueMax 320, blockExtraJumps; +15% damage and
        // doubled speed only while MountFishronSpecial is active.
        ["CuteFishron"] = new(2f, 1f, 0.2f, 3f, 0f, 0, BlockExtraJumps: true, Hover: true, FlightTimeMax: 320),
        // Vanilla Mount.Initialize mounts[48] DarkMageBook: runSpeed 8, dashSpeed 8,
        // acceleration 0.2, jumpHeight 5/jumpSpeed 6, fallDamage 0, usesHover with
        // 320-tick flight budget, 6-frame Extra_170 sheet.
        ["DarkMageBook"] = new(8f, 8f, 0.2f, 6f, 0f, 0, BlockExtraJumps: true, Hover: true, FlightTimeMax: 320),
    };

    private static readonly Dictionary<string, string> MountItemKinds = new()
    {
        ["SlimySaddle"] = "Slime",
        ["HoneyedGoggles"] = "Bee",
        ["BlessedApple"] = "Unicorn",
        ["CosmicCarKey"] = "UFO",
        ["BrainScrambler"] = "Scutlix",
        ["WitchBroom"] = "WitchBroom",
        ["ReindeerBells"] = "Reindeer",
        ["PirateShipMountItem"] = "PirateShip",
        ["SpookyWoodMountItem"] = "SpookyWood",
        ["SantankMountItem"] = "Santank",
        ["QueenSlimeMountSaddle"] = "Pillion",
        ["ShrimpyTruffle"] = "CuteFishron",
        ["WallOfFleshGoatMountItem"] = "Goat",
        ["GolfCart"] = "GolfCart",
        ["PaintedHorseSaddle"] = "PaintedHorse",
        ["MajesticHorseSaddle"] = "MajesticHorse",
        ["DarkHorseSaddle"] = "DarkHorse",
        ["WolfMountItem"] = "Wolf",
        ["RatMountItem"] = "Rat",
        ["RollerSkatesBlueMountItem"] = "RollerSkates",
        ["RollerSkatesGreenMountItem"] = "RollerSkatesGreen",
        ["RollerSkatesClassicMountItem"] = "RollerSkatesWhite",
        ["RollerSkatesPartyMountItem"] = "RollerSkatesPink",
        ["PalworldPetChillet"] = "Chillet",
        ["PalworldPetChilletIgnis"] = "ChilletIgnis",
        ["PalworldMountTrustyChillet"] = "TrustyChillet",
        ["PalworldMountTrustyChilletIgnis"] = "TrustyChilletIgnis",
        ["DarkMageBookMountItem"] = "DarkMageBook",
    };

    private static readonly HashSet<string> MinecartItemIds = new()
    {
        "Minecart", "PirateMinecart", "MinecartMech", "DesertMinecart", "FishMinecart",
        "BeeMinecart", "LadybugMinecart", "PigronMinecart", "SunflowerMinecart", "HellMinecart",
        "ShroomMinecart", "AmethystMinecart", "TopazMinecart", "SapphireMinecart", "EmeraldMinecart",
        "RubyMinecart", "DiamondMinecart", "AmberMinecart", "BeetleMinecart", "MeowmereMinecart",
        "PartyMinecart", "SteampunkMinecart", "CoffinMinecart", "DiggingMoleMinecart",
        "FartMinecart", "TerraFartMinecart",
    };

    private static readonly Dictionary<string, (string Sprite, int Frames, float FrameHeightPx)> MinecartVisuals = new()
    {
        ["MinecartMech"] = ("Mount_MinecartMech", 3, 38f),
        ["MinecartWood"] = ("Mount_MinecartWood", 3, 34f),
        ["DesertMinecart"] = ("Mount_MinecartDesert", 3, 34f),
        ["FishMinecart"] = ("Mount_MinecartMineCarp", 3, 34f),
    };

    // Mount state
    public const float PirateShipFlightMaxTicks = 320f;
    public const float UfoSpeedMultiplier = 1.25f;
    public const float ScutlixSpeedMultiplier = 1.55f;
    public bool IsMounted { get; private set; }
    public string ActiveMountKind { get; private set; } = "Slime";
    public string ActiveMountItemId { get; private set; } = string.Empty;
    public MountStats CurrentMountStats =>
        IsMounted && MountStatsByKind.TryGetValue(ActiveMountKind, out var stats) ? stats : MountStatsByKind["Slime"];
    public bool IsFlyingMount => IsMounted && (CurrentMountStats.Hover || CurrentMountStats.FlightTimeMax > 0);
    public bool IsHoverMount => IsMounted && CurrentMountStats.Hover;
    public bool IsPoweredFlightMount => IsMounted && ActiveMountKind is "PirateShip" or "Reindeer";
    public bool IsUfoMount => IsMounted && ActiveMountKind == "UFO";
    public bool IsScutlixMount => IsMounted && ActiveMountKind == "Scutlix";
    public bool IsBeeMount => IsMounted && ActiveMountKind == "Bee";
    public bool IsUnicornMount => IsMounted && ActiveMountKind == "Unicorn";
    public bool IsGoatMount => IsMounted && ActiveMountKind == "Goat";
    public bool IsSlimeMount => IsMounted && ActiveMountKind is "Slime" or "Pillion";
    public bool IsPillionMount => IsMounted && ActiveMountKind == "Pillion";
    public int ActiveMountType => !IsMounted ? -1 : ActiveMountKind switch
    {
        "CuteFishron" => CuteFishronMountId,
        "DarkMageBook" => 48,
        "Chillet" => 62,
        "ChilletIgnis" => 63,
        "TrustyChillet" => 64,
        "TrustyChilletIgnis" => 65,
        _ => -1,
    };
    public bool IsChilletMount => ActiveMountType is >= 62 and <= 65;
    public bool IsMinecartMount => IsMounted && CurrentMountStats.IsMinecart;
    public float MountJumpScale => IsMounted ? CurrentMountStats.JumpSpeed / 5.01f : 1f;
    public float MountAccelerationMetersPerSecond2 => IsMounted
        ? CurrentMountStats.Acceleration * 60f *
            (ActiveMountKind == "CuteFishron" && !IsCuteFishronSpecial ? 0.5f : 1f)
        : 4.8f;
    public float MountFallDamageMultiplier => IsMounted ? CurrentMountStats.FallDamage : 1f;
    public float MountAllDamageBonus => IsMounted
        ? (ActiveMountKind == "CuteFishron"
            ? (IsCuteFishronSpecial ? CuteFishronSpecialDamageBonus : 0f)
            : CurrentMountStats.AllDamageBonus)
        : 0f;
    public int MountExtraFallBlocks => IsMounted ? CurrentMountStats.ExtraFall : 0;
    public bool MountConstantJump => IsMounted && CurrentMountStats.ConstantJump;
    public bool MountBlocksExtraJumps => IsMounted && CurrentMountStats.BlockExtraJumps;
    public float MountFatigue { get; private set; }
    public bool MountHoverThrusting { get; private set; }
    public float PirateShipFlightTicks { get; private set; } = PirateShipFlightMaxTicks;
    public bool PirateShipThrusting { get; private set; }
    public bool PirateShipMountVisible => _pirateShipMountSprite != null && _pirateShipMountSprite.Visible;
    public string PirateShipMountSpriteName => _pirateShipMountSprite?.SpriteName ?? string.Empty;
    public int PirateShipMountFrameCount => _pirateShipMountSprite?.TotalFrames ?? 0;
    public const float PirateMinecartSpeedMultiplier = 1.55f;
    public bool PirateMinecartMountVisible => _pirateMinecartSprite != null && _pirateMinecartSprite.Visible;
    public string PirateMinecartMountSpriteName => _pirateMinecartSprite?.SpriteName ?? string.Empty;
    public int PirateMinecartMountFrameCount => _pirateMinecartSprite?.TotalFrames ?? 0;
    public bool MinecartMountVisible => _minecartMountSprite != null && _minecartMountSprite.Visible;
    public string MinecartMountSpriteName => _minecartMountSprite?.SpriteName ?? string.Empty;
    public int MinecartMountFrameCount => _minecartMountSprite?.TotalFrames ?? 0;
    public bool UfoMountVisible => _ufoMountSprite != null && _ufoMountSprite.Visible;
    public string UfoMountSpriteName => _ufoMountSprite?.SpriteName ?? string.Empty;
    public int UfoMountFrameCount => _ufoMountSprite?.TotalFrames ?? 0;
    public bool ScutlixMountVisible => _scutlixMountSprite != null && _scutlixMountSprite.Visible;
    public string ScutlixMountSpriteName => _scutlixMountSprite?.SpriteName ?? string.Empty;
    public int ScutlixMountFrameCount => _scutlixMountSprite?.TotalFrames ?? 0;
    public bool SlimeMountVisible => _slimeMountSprite != null && _slimeMountSprite.Visible;
    public string SlimeMountSpriteName => _slimeMountSprite?.SpriteName ?? string.Empty;
    public int SlimeMountFrameCount => _slimeMountSprite?.TotalFrames ?? 0;
    public bool PillionMountVisible => _pillionMountSprite != null && _pillionMountSprite.Visible;
    public string PillionMountSpriteName => _pillionMountSprite?.SpriteName ?? string.Empty;
    public int PillionMountFrameCount => _pillionMountSprite?.TotalFrames ?? 0;
    public bool BeeMountVisible => _beeMountSprite != null && _beeMountSprite.Visible;
    public bool BeeWingsVisible => _beeWingsSprite != null && _beeWingsSprite.Visible;
    public string BeeMountSpriteName => _beeMountSprite?.SpriteName ?? string.Empty;
    public string BeeWingsSpriteName => _beeWingsSprite?.SpriteName ?? string.Empty;
    public int BeeMountFrameCount => _beeMountSprite?.TotalFrames ?? 0;
    public bool UnicornMountVisible => _unicornMountSprite != null && _unicornMountSprite.Visible;
    public string UnicornMountSpriteName => _unicornMountSprite?.SpriteName ?? string.Empty;
    public int UnicornMountFrameCount => _unicornMountSprite?.TotalFrames ?? 0;
    public bool GoatMountVisible => _goatMountSprite != null && _goatMountSprite.Visible;
    public string GoatMountSpriteName => _goatMountSprite?.SpriteName ?? string.Empty;
    public int GoatMountFrameCount => _goatMountSprite?.TotalFrames ?? 0;
    public bool ChilletMountVisible => _chilletMountSprite != null && _chilletMountSprite.Visible;
    public string ChilletMountSpriteName => _chilletMountSprite?.SpriteName ?? string.Empty;
    public int ChilletMountFrameCount => _chilletMountSprite?.TotalFrames ?? 0;
    public bool ChilletIgnisMountVisible => _chilletIgnisMountSprite != null && _chilletIgnisMountSprite.Visible;
    public string ChilletIgnisMountSpriteName => _chilletIgnisMountSprite?.SpriteName ?? string.Empty;
    public int ChilletIgnisMountFrameCount => _chilletIgnisMountSprite?.TotalFrames ?? 0;
    public bool IsDarkMageBookMount => IsMounted && ActiveMountKind == "DarkMageBook";
    public bool DarkMageBookMountVisible => _darkMageBookMountSprite != null && _darkMageBookMountSprite.Visible;
    public string DarkMageBookMountSpriteName => _darkMageBookMountSprite?.SpriteName ?? string.Empty;
    public int DarkMageBookMountFrameCount => _darkMageBookMountSprite?.TotalFrames ?? 6;
    private MeshInstance3D _slimeMountMesh = null!;
    private Hd2dSprite? _slimeMountSprite;
    private Hd2dSprite? _pillionMountSprite;
    private Hd2dSprite? _beeMountSprite;
    private Hd2dSprite? _beeWingsSprite;
    private Hd2dSprite? _unicornMountSprite;
    private Hd2dSprite? _goatMountSprite;
    private Hd2dSprite? _pirateShipMountSprite;
    private Hd2dSprite? _pirateMinecartSprite;
    private Hd2dSprite? _minecartMountSprite;
    private Hd2dSprite? _ufoMountSprite;
    private Hd2dSprite? _scutlixMountSprite;
    private Hd2dSprite? _chilletMountSprite;
    private Hd2dSprite? _chilletIgnisMountSprite;
    private Hd2dSprite? _darkMageBookMountSprite;

    // ── Minecart track state ────────────────────────────────────────────────────
    public const float TrackSurfaceLocalY = 0.145f;
    public bool IsOnMinecartTrack { get; private set; }
    public bool IsOnBackTrackLayer => IsOnMinecartTrack && _trackActiveBack;
    public Vector3I CurrentTrackCell { get; private set; }
    public string CurrentTrackBlockId { get; private set; } = string.Empty;

    // Test/debug accessors for the 36-frame track state encoded in voxel model IDs.
    public int TrackFrameAtForTest(Vector3I cell)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        if (tool == null) return -1;
        return Blocks.TrackFrameOf((int)tool.GetVoxel(cell));
    }

    public int TrackBackFrameAtForTest(Vector3I cell)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        if (tool == null) return -1;
        return Blocks.TrackBackFrameOf((int)tool.GetVoxel(cell));
    }

    public bool TrackAlongZAtForTest(Vector3I cell)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        if (tool == null) return false;
        int model = (int)tool.GetVoxel(cell);
        if (Blocks.TryGetTrackFrame(model, out bool alongZ, out _)) return alongZ;
        return Blocks.TryGetTrackCornerInfo(model, out _, out bool cornerAlongZ, out _, out _, out _) &&
            cornerAlongZ;
    }

    public int TrackCornerMaskAtForTest(Vector3I cell)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        return tool == null ? 0 : Blocks.TrackCornerMaskOf((int)tool.GetVoxel(cell));
    }

    public bool HasTrackCornerPairedAtForTest(Vector3I cell)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        return tool != null && Blocks.IsTrackCornerPairedModel((int)tool.GetVoxel(cell));
    }

    public int TrackCornerPairedModelForTest(string blockId, bool alongZ, int cornerMask,
        int front, int back) =>
        Blocks.TrackCornerPairedModel(blockId, alongZ, cornerMask, front, back);

    public int TrackFrameModelForTest(string blockId, bool alongZ, int frame) =>
        Blocks.TrackFrameModel(blockId, alongZ, frame);

    public int TrackPairedFrameModelForTest(string blockId, bool alongZ, int front, int back) =>
        Blocks.TrackPairedFrameModel(blockId, alongZ, front, back);

    public bool FlipTrackSwitchAtForTest(Vector3I cell)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        return tool != null &&
            MinecartTrackSystem.TryFlipSwitchTrack(Player?.MainScene, tool, cell, out _);
    }

    public float TrackSurfaceAtForTest(Vector3I cell, float localX, float localZ)
    {
        using var tool = Player?.MainScene?.Terrain?.GetVoxelTool();
        return tool == null ? float.NaN : TrackSurfaceAt(tool, cell, localX, localZ, 0);
    }
    public int TrackBoostsTriggered { get; private set; }
    public int TrackPressurePulses { get; private set; }
    public bool TrackJumpedOffThisTick { get; private set; }
    public bool TrackRampLaunchedThisTick { get; private set; }
    public bool TrackBumperStoppedThisTick { get; private set; }
    public bool TrackBumperBouncedThisTick { get; private set; }
    public int TrackRegularBumperHits { get; private set; }
    public int TrackBouncyBumperHits { get; private set; }
    public int TrackRampLaunches { get; private set; }
    public int TrackOpenEndsLeft { get; private set; }
    public float TrackSpeed { get; private set; }
    /// <summary>Current rail pitch in radians from wheel samples (positive rises toward +axis).</summary>
    public float TrackSlopeRadians { get; private set; }
    public int TrackMagnetStepCount { get; private set; }
    public int TrackLastMagnetColumn { get; private set; } = -1;
    public int TrackLastMagnetTileX { get; private set; } = int.MinValue;
    /// <summary>Vanilla screen-space TrackRotation radians from pure wheel probes (0 when unused).</summary>
    public float TrackWheelRotationRadians { get; private set; }
    /// <summary>Visible screen-space cart roll applied from the wheel-sampled rail slope.</summary>
    public float MinecartVisualRollRadians { get; private set; }
    public bool MinecartVisualSlopeActive { get; private set; }
    public bool MinecartVisualBillboardEnabled => _minecartMountSprite?.BillboardEnabled ?? true;
    public float RiderVisualRollRadians { get; private set; }
    public bool RiderVisualSlopeActive { get; private set; }
    public bool RiderVisualBillboardEnabled =>
        !(Player?.PlayerModel != null && PlayerVoxelAppearance.HasVoxelModel(Player.PlayerModel)) &&
        (_riderTiltMaterial == null || !GodotObject.IsInstanceValid(_riderTiltMaterial) ||
        _riderTiltMaterial.BillboardMode == BaseMaterial3D.BillboardModeEnum.FixedY);
    private ulong _riderTiltModelId;
    private Transform3D _riderOriginalLocalTransform;
    private StandardMaterial3D? _riderTiltMaterial;
    private float _trackReattachCooldown;
    private Vector3I? _lastTrackCell;
    private int _trackAxis;
    private bool _trackActiveBack;
    private float _trackTurnInputDir;
    private int _trackTurnAxis;
    private Vector3I _trackTurnCell;
    private Vector2 _trackMagnetLastBoost;
    private const int TrackMagnetBiasTileX = 1024;
    private const int TrackMagnetBiasTileY = 4096;
    // 3D rail local height at TileHeight 0 in pixels: (RailBaseY + 6/16) * 16 = 8.24.
    // Screen-down y = 8.24 - localY * 16 maps 3D voxel rails to vanilla tile pixels.
    private const float TrackMagnetScreenBasePixels = 8.24f;

    // Light Pet state
    private Node3D _lightPetNode = null!;
    private float _petClock;
    private Node3D _tentacleLightPetNode = null!;
    private Hd2dSprite? _tentacleLightPetSprite;
    private bool _tentacleLightPetPlaced;
    private int _tentacleLightPetFrame;
    private float _tentacleLightPetFrameCounter;
    public bool TentacleLightPetVisible => _tentacleLightPetSprite?.Visible == true;
    public string TentacleLightPetSpriteName => _tentacleLightPetSprite?.SpriteName ?? string.Empty;
    public int TentacleLightPetFrameCount => _tentacleLightPetSprite?.TotalFrames ?? 4;
    public int TentacleLightPetFrame => _tentacleLightPetFrame;
    public Vector3 TentacleLightPetPosition => _tentacleLightPetNode?.GlobalPosition ?? Vector3.Zero;

    // Radio Thing (vanilla monolith 733 shader) viewport overlay.
    private CanvasLayer? _radioOverlay;
    public bool RadioThingEffectActive => _radioOverlay?.Visible == true;

    public override void _Ready()
    {
        base._Ready();

        // 1. Grappling Hook 3D chain & claw
        _hookChainMesh = new MeshInstance3D
        {
            Name = "GrappleChain",
            Visible = false,
            Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 1.0f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.64f), Metallic = 0.7f, Roughness = 0.35f },
        };
        _hookTipMesh = new MeshInstance3D
        {
            Name = "GrappleTip",
            Visible = false,
            Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.85f, 0.90f), Metallic = 0.8f, Roughness = 0.25f },
        };
        AddChild(_hookChainMesh);
        AddChild(_hookTipMesh);
        // Anti-Gravity Hook (item 2800) authentic Projectile_446 claw at the latch point.
        _antiGravityHookTipSprite = new Hd2dSprite
        {
            Name = "AntiGravityHookTipSprite",
            SpriteName = "Projectile_446",
            TotalFrames = 1,
            SheetColumns = 1,
            SheetRows = 1,
            IdleFrame = 0,
            WalkFrameCount = 0,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -26f * 0.032f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        AddChild(_antiGravityHookTipSprite);

        // 2. Slime Mount visual
        _slimeMountMesh = new MeshInstance3D
        {
            Name = "SlimeMount",
            Visible = false,
            Mesh = new SphereMesh { Radius = 0.65f, Height = 0.95f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.18f, 0.58f, 0.98f, 0.76f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.14f,
            },
        };
        AddChild(_slimeMountMesh);

        // The Black Spot (MountID.PirateShip = 44): vanilla Extra_166 sheet, 10 frames
        // (92x78 per frame, running frame delay 8 ticks -> 7.5 fps).
        _pirateShipMountSprite = new Hd2dSprite
        {
            Name = "PirateShipMount",
            SpriteName = "Extra_166",
            TotalFrames = 10,
            SheetColumns = 1,
            SheetRows = 10,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 10,
            AnimationFps = 7.5f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -78f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        AddChild(_pirateShipMountSprite);

        // Pirate Minecart (MountID.PirateMinecart = 35): vanilla Extra_127 sheet, 3 frames
        // (50x34 per frame, runningFrameDelay 12 ticks).
        _pirateMinecartSprite = new Hd2dSprite
        {
            Name = "PirateMinecartMount",
            SpriteName = "Extra_127",
            TotalFrames = 3,
            SheetColumns = 1,
            SheetRows = 3,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 3,
            AnimationFps = 8f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -34f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        AddChild(_pirateMinecartSprite);

        // Cosmic Car Key (MountID.UFO = 7): vanilla Mount_UFO 78x368 sheet, 8 frames
        // (78x46 per frame, 4-tick frame delay -> 15 fps), infinite hover flight.
        _ufoMountSprite = new Hd2dSprite
        {
            Name = "UfoMount",
            SpriteName = "Mount_UFO",
            TotalFrames = 8,
            SheetColumns = 1,
            SheetRows = 8,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 8,
            AnimationFps = 15f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -46f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        _ufoMountSprite.AddChild(new OmniLight3D
        {
            Name = "UfoMountLight",
            LightColor = new Color(0.58f, 0.86f, 1f),
            LightEnergy = 1.4f,
            OmniRange = 6.5f,
            ShadowEnabled = false,
        });
        AddChild(_ufoMountSprite);

        // Brain Scrambler (MountID.Scutlix = 9): vanilla Mount_Scutlix 90x648 sheet, 12
        // frames (90x54 per frame); frames 0-5 form the running cycle.
        _scutlixMountSprite = new Hd2dSprite
        {
            Name = "ScutlixMount",
            SpriteName = "Mount_Scutlix",
            TotalFrames = 12,
            SheetColumns = 1,
            SheetRows = 12,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 6,
            AnimationFps = 8f,
            PixelWorldSize = 0.032f,
            BottomOffsetY = -54f * 0.032f * 0.5f,
            AlwaysAnimate = true,
            Visible = false,
        };
        AddChild(_scutlixMountSprite);

        // Slime / Gelatinous Pillion, Bee (+ wings), Unicorn, Goat and generic Minecart mounts.
        _slimeMountSprite = CreateMoonMountSprite("SlimeMountSprite", "Mount_Slime", 4, 48f, 10f);
        AddChild(_slimeMountSprite);
        _pillionMountSprite = CreateMoonMountSprite("PillionMount", "Extra_204", 8, 72f, 10f);
        AddChild(_pillionMountSprite);
        _beeMountSprite = CreateMoonMountSprite("BeeMount", "Mount_Bee", 12, 58f, 16f);
        AddChild(_beeMountSprite);
        _beeWingsSprite = CreateMoonMountSprite("BeeMountWings", "Mount_BeeWings", 12, 58f, 20f);
        AddChild(_beeWingsSprite);
        _unicornMountSprite = CreateMoonMountSprite("UnicornMount", "Mount_Unicorn", 16, 82f, 12f);
        AddChild(_unicornMountSprite);
        _goatMountSprite = CreateMoonMountSprite("GoatMount", "Extra_169", 16, 86f, 12f);
        AddChild(_goatMountSprite);
        _minecartMountSprite = CreateMoonMountSprite("MinecartMount", "Mount_Minecart", 3, 34f, 8f);
        AddChild(_minecartMountSprite);
        // Palworld Chillet mounts (MountID 62-65): vanilla Extra_301/Extra_302 sheets,
        // 130x988 with 13 frames of 130x76 pixels.
        _chilletMountSprite = CreateMoonMountSprite("ChilletMount", "Extra_301", 13, 76f, 8f);
        AddChild(_chilletMountSprite);
        _chilletIgnisMountSprite = CreateMoonMountSprite("ChilletIgnisMount", "Extra_302", 13, 76f, 8f);
        AddChild(_chilletIgnisMountSprite);
        // Dark Mage's Tome (MountID.DarkMageBook = 48): vanilla Extra_170 sheet 62x180,
        // 6 frames of 62x30 (runningFrameDelay 8 ticks).
        _darkMageBookMountSprite = CreateMoonMountSprite("DarkMageBookMount", "Extra_170", 6, 30f, 8f);
        AddChild(_darkMageBookMountSprite);

        // 3. Shadow Orb Light Pet
        _lightPetNode = new Node3D { Name = "ShadowOrbPet", Visible = false };
        _lightPetNode.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.44f },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.66f, 0.36f, 0.96f, 0.85f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                EmissionEnabled = true,
                Emission = new Color(0.62f, 0.30f, 0.98f),
                EmissionEnergyMultiplier = 2.2f,
            },
        });
        _lightPetNode.AddChild(new OmniLight3D
        {
            LightColor = new Color(0.75f, 0.52f, 1.0f),
            LightEnergy = 2.4f,
            OmniRange = 11.0f,
            ShadowEnabled = false,
        });
        AddChild(_lightPetNode);

        // 3b. Suspicious Looking Tentacle Light Pet (vanilla Projectile 650, AI_124,
        // 4-frame Projectile_650 sheet 32x42, 4-tick frame delay when speed > 6 px/tick).
        SetupTentacleLightPet();

        // 4. Radio Thing (TileID 733 monolith) vanilla Sepia screen filter.
        _radioOverlay = new CanvasLayer
        {
            Name = "RadioThingOverlay",
            Layer = 2,
            Visible = false,
        };
        _radioFilterRect = new ColorRect
        {
            Name = "RadioThingFilter",
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _radioFilterRect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _radioFilterMaterial = CreateRadioThingShaderMaterial(LocalAssets.Image("DSTNoise"));
        _radioFilterRect.Material = _radioFilterMaterial;
        _radioOverlay.AddChild(_radioFilterRect);
        AddChild(_radioOverlay);
        SetupDeerclopsParity();
        SetupMoonEventCompanions();
        SetupCuteFishronMount();
        SetupBetsyPet();
        SetupJunimoPet();
        SetupBossPets();
        SetupDeadCellsSwarmPet();
        SetupMoneyTrough();
        SetupVoidLens();
        SetupVanillaPets();
    }

    public bool IsHookItemId(string? itemId) => itemId != null && HookSpecs.ContainsKey(itemId);

    public bool IsMountItemId(string? itemId) =>
        itemId != null && (MountItemKinds.ContainsKey(itemId) || MinecartItemIds.Contains(itemId));

    private HookSpec? ResolveHookSpec(string? selectedItemId)
    {
        if (selectedItemId != null && HookSpecs.TryGetValue(selectedItemId, out var selectedSpec))
            return selectedSpec;
        if (Player != null)
        {
            string slotId = Player.Equipment.Hook.IsEmpty ? string.Empty : Player.Equipment.Hook.ItemId ?? string.Empty;
            if (HookSpecs.TryGetValue(slotId, out var slotSpec)) return slotSpec;
            foreach (string itemId in HookInventoryOrder)
                if (Player.Inventory.HasItem(itemId, 1)) return HookSpecs[itemId];
        }
        return null;
    }

    private static bool IsLatchableModel(int model)
    {
        if (model <= 0) return false;
        string id = Blocks.Id(model);
        if (string.IsNullOrEmpty(id) || id == "Air") return false;
        if (BlockPalette.IsCutoutPlant(id)) return false;
        if (BlockPalette.IsTrackBlock(id)) return true;
        return Blocks.IsSolidModel(model) || Blocks.IsPlatformModel(model);
    }

    private void EnsureExtraHookVisuals(int extraCount)
    {
        while (_extraHookChains.Count < extraCount)
        {
            var chain = new MeshInstance3D
            {
                Name = $"GrappleChainExtra{_extraHookChains.Count}",
                Visible = false,
                Mesh = new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 1.0f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.55f, 0.58f, 0.64f), Metallic = 0.7f, Roughness = 0.35f },
            };
            var tip = new MeshInstance3D
            {
                Name = $"GrappleTipExtra{_extraHookTips.Count}",
                Visible = false,
                Mesh = new SphereMesh { Radius = 0.14f, Height = 0.28f },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.82f, 0.85f, 0.90f), Metallic = 0.8f, Roughness = 0.25f },
            };
            AddChild(chain);
            AddChild(tip);
            _extraHookChains.Add(chain);
            _extraHookTips.Add(tip);
        }
    }

    private void UpdateHookVisuals()
    {
        if (_hookChainMesh == null) return;
        int count = _hookLatches.Count;
        EnsureExtraHookVisuals(Mathf.Max(0, count - 1));
        Vector3 origin = Player != null && GodotObject.IsInstanceValid(Player)
            ? Player.GlobalPosition + Vector3.Up * 0.2f : Vector3.Zero;

        void PlaceChain(MeshInstance3D chain, Vector3 anchor)
        {
            Vector3 delta = anchor - origin;
            float dist = Mathf.Max(0.001f, delta.Length());
            Vector3 mid = (origin + anchor) * 0.5f;
            Vector3 yAxis = delta / dist;
            Vector3 xAxis = Math.Abs(yAxis.Dot(Vector3.Up)) > 0.95f
                ? Vector3.Right
                : Vector3.Up.Cross(yAxis).Normalized();
            Vector3 zAxis = xAxis.Cross(yAxis).Normalized();
            chain.GlobalTransform = new Transform3D(new Basis(xAxis, yAxis * dist, zAxis), mid);
            chain.Visible = true;
        }

        HookLatch? primary = count > 0 ? _hookLatches[0] : null;
        _hookChainMesh.Visible = primary != null;
        bool primaryAnti = primary?.IsAntiGravity == true;
        if (primary != null)
        {
            PlaceChain(_hookChainMesh, primary.Anchor);
            if (!primaryAnti)
            {
                _hookTipMesh.Visible = true;
                _hookTipMesh.GlobalPosition = primary.Anchor;
            }
            else
            {
                _hookTipMesh.Visible = false;
            }
        }
        else
        {
            _hookTipMesh.Visible = false;
        }

        HookLatch? anyAnti = _hookLatches.FirstOrDefault(l => l.IsAntiGravity);
        if (_antiGravityHookTipSprite != null)
        {
            _antiGravityHookTipSprite.Visible = anyAnti != null;
            if (anyAnti != null)
                _antiGravityHookTipSprite.GlobalPosition = anyAnti.Anchor;
        }

        for (int i = 1; i < count; i++)
        {
            var latch = _hookLatches[i];
            var chain = _extraHookChains[i - 1];
            var tip = _extraHookTips[i - 1];
            PlaceChain(chain, latch.Anchor);
            tip.Visible = true;
            tip.GlobalPosition = latch.Anchor;
        }
        for (int i = Mathf.Max(0, count - 1); i < _extraHookChains.Count; i++)
        {
            _extraHookChains[i].Visible = false;
            _extraHookTips[i].Visible = false;
        }
    }

    private bool ValidateHookLatches(VoxelTool? tool)
    {
        if (_hookLatches.Count == 0) return false;
        if (tool == null)
        {
            _hookLatches.Clear();
            UpdateHookVisuals();
            return false;
        }
        bool changed = false;
        for (int i = _hookLatches.Count - 1; i >= 0; i--)
        {
            var latch = _hookLatches[i];
            int model = (int)tool.GetVoxel(latch.Cell);
            if (IsLatchableModel(model)) continue;
            _hookLatches.RemoveAt(i);
            changed = true;
        }
        if (changed)
        {
            if (_hookLatches.Count == 0)
            {
                ActiveHookKind = "Standard";
                ActiveHookItemId = string.Empty;
                GrappleAnchor = Vector3.Zero;
            }
            else
            {
                GrappleAnchor = _hookLatches[0].Anchor;
                ActiveHookKind = _hookLatches[^1].Kind;
                ActiveHookItemId = _hookLatches[^1].ItemId;
            }
            UpdateHookVisuals();
        }
        return _hookLatches.Count > 0;
    }

    /// <summary>Compute and apply the vanilla averaged multi-hook pull velocity.</summary>
    public bool ApplyGrappleVelocity(Player player, Vector3 inputWorldDir, float dt)
    {
        var terrain = player.MainScene?.Terrain;
        if (terrain == null) { ReleaseHook(); return false; }
        using var tool = terrain.GetVoxelTool();
        if (!ValidateHookLatches(tool)) return false;

        Vector3 sum = Vector3.Zero;
        int antiCount = 0;
        foreach (var latch in _hookLatches)
        {
            sum += latch.Anchor;
            if (latch.IsAntiGravity) antiCount++;
        }
        Vector3 target = sum / _hookLatches.Count;
        if (antiCount > 0)
            target += inputWorldDir * (1.2f * antiCount);

        Vector3 toTarget = target - player.GlobalPosition;
        float dist = toTarget.Length();
        if (dist < 0.05f)
        {
            player.Velocity = Vector3.Zero;
            return true;
        }
        // Vanilla GetGrapplingForces uses (target - center) in px/tick, clamped to the hook's
        // pull speed. Our 16 px = 0.5 m -> 1 m = 32 px, with speed stats mapped 1:1 to m/s.
        float pullSpeed = _hookLatches[0].PullSpeed;
        Vector3 desired = toTarget * (16f / Constants.BlockSize);
        if (desired.Length() > pullSpeed)
            desired = desired.Normalized() * pullSpeed;
        player.Velocity = desired;
        return true;
    }

    public bool TryFireHook(Camera3D camera, VoxelTerrain? terrain, string? selectedItemId = null)
    {
        if (Player == null || camera == null) return false;
        HookSpec? spec = ResolveHookSpec(selectedItemId);
        if (spec == null) return false;

        // Vanilla MountID.Sets.CanUseHooks: hooks dismount all mounts except roller skates
        // (and Velociraptor, which is not a supported mount here).
        if (IsMounted && !ActiveMountKind.StartsWith("RollerSkates", StringComparison.Ordinal))
            ToggleMount();

        Vector3 origin = camera.GlobalPosition;
        Vector3 dir = -camera.GlobalBasis.Z.Normalized();
        Vector3? hitPoint = null;
        Vector3I hitCell = default;

        if (terrain != null)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool != null)
            {
                // VoxelToolTerrain.Raycast takes world-space origin/direction/distance and
                // reports hit voxel cells in terrain-local integer coordinates.
                Vector3 worldOrigin = origin;
                Vector3 worldDir = dir.Normalized();
                float remainingWorld = spec.ReachCells * Constants.BlockSize;
                for (int attempt = 0; attempt < 8 && remainingWorld > 0.02f; attempt++)
                {
                    using var hit = tool.Raycast(worldOrigin, worldDir, remainingWorld);
                    if (hit == null) break;
                    Vector3I cell = hit.Position;
                    int model = (int)tool.GetVoxel(cell);
                    if (IsLatchableModel(model))
                    {
                        hitCell = cell;
                        Vector3 anchorLocal = (Vector3)cell + Vector3.One * 0.5f;
                        Vector3 normal = hit.Normal;
                        if (normal.LengthSquared() > 0.001f)
                            anchorLocal += normal.Normalized() * 0.5f;
                        hitPoint = terrain.ToGlobal(anchorLocal);
                        break;
                    }
                    // Pass through non-latchable cells (cutout plants, cobwebs) and continue.
                    Vector3 cellCenterWorld = terrain.ToGlobal((Vector3)cell + Vector3.One * 0.5f);
                    float used = worldOrigin.DistanceTo(cellCenterWorld);
                    float advance = used + Constants.BlockSize * 0.95f;
                    worldOrigin += worldDir * advance;
                    remainingWorld -= advance;
                }
            }
        }

        if (hitPoint == null) return false;

        if (spec.Teleports)
        {
            // Hook of Dissonance (Queen Slime Hook): instantly teleports to the latch point.
            ReleaseHook();
            Player.GlobalPosition = hitPoint.Value + Vector3.Up * 1.35f;
            Player.Velocity = Vector3.Zero;
            ActiveHookKind = "QueenSlime";
            ActiveHookItemId = spec.ItemId;
            SoundManager.PlayMagic();
            return true;
        }

        bool antiGravity = spec.Kind == "AntiGravity";
        while (_hookLatches.Count >= spec.MaxLatched)
        {
            _hookLatches.RemoveAt(0);
        }
        var latch = new HookLatch
        {
            ItemId = spec.ItemId,
            Kind = spec.Kind,
            Cell = hitCell,
            Anchor = hitPoint.Value,
            PullSpeed = spec.PullSpeed,
            MaxLatched = spec.MaxLatched,
            IsAntiGravity = antiGravity,
        };
        _hookLatches.Add(latch);
        GrappleAnchor = latch.Anchor;
        ActiveHookKind = spec.Kind;
        ActiveHookItemId = spec.ItemId;
        UpdateHookVisuals();
        SoundManager.PlayLegacyNamedCue(antiGravity ? "Item_1" : "Tink_0");
        return true;
    }

    public void ReleaseHook()
    {
        _hookLatches.Clear();
        ActiveHookKind = "Standard";
        ActiveHookItemId = string.Empty;
        GrappleAnchor = Vector3.Zero;
        if (_hookChainMesh != null) _hookChainMesh.Visible = false;
        if (_hookTipMesh != null) _hookTipMesh.Visible = false;
        if (_antiGravityHookTipSprite != null) _antiGravityHookTipSprite.Visible = false;
        foreach (var chain in _extraHookChains) chain.Visible = false;
        foreach (var tip in _extraHookTips) tip.Visible = false;
    }

    private string _resolvedMountItemId = string.Empty;

    public bool ToggleMount()
    {
        if (Player == null) return false;
        if (IsMounted)
        {
            if (Player?.IsPettingMount == true)
                Player.StopPettingAnimal();
            IsMounted = false;
            ActiveMountKind = string.Empty;
            ActiveMountItemId = string.Empty;
            PirateShipThrusting = false;
            MountHoverThrusting = false;
            MountFatigue = 0f;
            if (IsOnMinecartTrack) DetachTrack();
            IsOnMinecartTrack = false;
            _lastTrackCell = null;
            _trackAxis = 0;
            TrackSpeed = 0f;
            ApplyMountVisuals();
            SoundManager.PlayLegacyNamedCue("Menu_Close");
            return false;
        }
        string kind = ResolveMountKind();
        if (string.IsNullOrEmpty(kind)) return false;
        ActiveMountKind = kind;
        ActiveMountItemId = _resolvedMountItemId;
        IsMounted = true;
        MountStats stats = CurrentMountStats;
        PirateShipFlightTicks = stats.FlightTimeMax > 0 ? stats.FlightTimeMax : 320f;
        MountFatigue = 0f;
        MountHoverThrusting = false;
        IsOnMinecartTrack = false;
        _lastTrackCell = null;
        _trackAxis = 0;
        _trackReattachCooldown = 0f;
        TrackSpeed = 0f;
        ApplyMountVisuals();
        if (kind is "Chillet" or "ChilletIgnis" or "TrustyChillet" or "TrustyChilletIgnis")
        {
            SoundManager.PlayTrackedSoundIdStyle("PalChillet", Player.GlobalPosition);
        }
        else
        {
            string mountSound = kind switch
            {
                "UFO" or "WitchBroom" or "Reindeer" or "SpookyWood" or "Santank" or "Bee" or "CuteFishron" or "DarkMageBook" => "Item_25",
                "Scutlix" => "Item_90",
                _ => "Double_Jump",
            };
            SoundManager.PlayLegacyNamedCue(mountSound);
        }
        UpdateCuteFishronMount(0f);
        return true;
    }

    private static readonly Dictionary<string, string> MountKindItemIds = new()
    {
        ["Slime"] = "SlimySaddle",
        ["Bee"] = "HoneyedGoggles",
        ["Unicorn"] = "BlessedApple",
        ["UFO"] = "CosmicCarKey",
        ["Scutlix"] = "BrainScrambler",
        ["WitchBroom"] = "WitchBroom",
        ["Reindeer"] = "ReindeerBells",
        ["PirateShip"] = "PirateShipMountItem",
        ["SpookyWood"] = "SpookyWoodMountItem",
        ["Santank"] = "SantankMountItem",
        ["Pillion"] = "QueenSlimeMountSaddle",
        ["Goat"] = "WallOfFleshGoatMountItem",
        ["GolfCart"] = "GolfCart",
        ["PaintedHorse"] = "PaintedHorseSaddle",
        ["MajesticHorse"] = "MajesticHorseSaddle",
        ["DarkHorse"] = "DarkHorseSaddle",
        ["Wolf"] = "WolfMountItem",
        ["Rat"] = "RatMountItem",
        ["RollerSkates"] = "RollerSkatesBlueMountItem",
        ["RollerSkatesGreen"] = "RollerSkatesGreenMountItem",
        ["RollerSkatesWhite"] = "RollerSkatesClassicMountItem",
        ["RollerSkatesPink"] = "RollerSkatesPartyMountItem",
        ["Chillet"] = "PalworldPetChillet",
        ["ChilletIgnis"] = "PalworldPetChilletIgnis",
        ["TrustyChillet"] = "PalworldMountTrustyChillet",
        ["TrustyChilletIgnis"] = "PalworldMountTrustyChilletIgnis",
        ["CuteFishron"] = "ShrimpyTruffle",
        ["DarkMageBook"] = "DarkMageBookMountItem",
    };

    private string KindForMountItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) return string.Empty;
        if (MountItemKinds.TryGetValue(itemId, out string? kind)) return kind;
        if (MinecartItemIds.Contains(itemId))
            return itemId == "PirateMinecart" ? "PirateMinecart" : "Minecart";
        return string.Empty;
    }

    private string ResolveMountKind()
    {
        _resolvedMountItemId = string.Empty;
        if (Player == null) return string.Empty;
        ItemStack selected = Player.Inventory.SelectedItem ?? ItemStack.Empty;
        string selectedId = selected.IsEmpty ? string.Empty : selected.ItemId ?? string.Empty;
        string mountSlotId = Player.Equipment.Mount.IsEmpty ? string.Empty : Player.Equipment.Mount.ItemId ?? string.Empty;
        string minecartSlotId = Player.Equipment.Minecart.IsEmpty ? string.Empty : Player.Equipment.Minecart.ItemId ?? string.Empty;

        // Selecting a mount item directly always takes priority over equipped accessories/inventory.
        string selectedKind = KindForMountItem(selectedId);
        if (!string.IsNullOrEmpty(selectedKind))
        {
            _resolvedMountItemId = selectedId;
            return selectedKind;
        }

        string moonMount = ResolveMoonEventMountKindFromEquipment(selectedId, mountSlotId);
        if (!string.IsNullOrEmpty(moonMount))
        {
            string moonItem = MountKindItemIds.TryGetValue(moonMount, out string? mapped) ? mapped : string.Empty;
            if (mountSlotId == moonItem)
                _resolvedMountItemId = moonItem;
            else if (!string.IsNullOrEmpty(moonItem) &&
                (Player.Equipment.HasAccessory(moonItem) || Player.Inventory.HasItem(moonItem, 1)))
                _resolvedMountItemId = moonItem;
            return moonMount;
        }

        string slotKind = KindForMountItem(mountSlotId);
        if (!string.IsNullOrEmpty(slotKind))
        {
            _resolvedMountItemId = mountSlotId;
            return slotKind;
        }
        string cartSlotKind = KindForMountItem(minecartSlotId);
        if (!string.IsNullOrEmpty(cartSlotKind))
        {
            _resolvedMountItemId = minecartSlotId;
            return cartSlotKind;
        }

        string[] accessoryOrder =
        [
            "PirateShipMountItem", "PirateMinecart", "CosmicCarKey", "BrainScrambler",
            "QueenSlimeMountSaddle", "ShrimpyTruffle", "SlimySaddle", "HoneyedGoggles", "BlessedApple",
            "WitchBroom", "ReindeerBells", "SpookyWoodMountItem", "SantankMountItem",
            "DarkMageBookMountItem",
            "WallOfFleshGoatMountItem", "GolfCart", "PaintedHorseSaddle", "MajesticHorseSaddle",
            "DarkHorseSaddle", "WolfMountItem", "RatMountItem", "RollerSkatesBlueMountItem",
            "RollerSkatesGreenMountItem", "RollerSkatesClassicMountItem", "RollerSkatesPartyMountItem",
            "PalworldPetChillet", "PalworldPetChilletIgnis",
            "PalworldMountTrustyChillet", "PalworldMountTrustyChilletIgnis",
        ];
        foreach (string itemId in accessoryOrder)
        {
            if (!Player.Equipment.HasAccessory(itemId)) continue;
            _resolvedMountItemId = itemId;
            return KindForMountItem(itemId);
        }
        foreach (string itemId in accessoryOrder)
        {
            if (!Player.Inventory.HasItem(itemId, 1)) continue;
            _resolvedMountItemId = itemId;
            return KindForMountItem(itemId);
        }
        foreach (string itemId in MinecartItemIds)
        {
            if (!Player.Inventory.HasItem(itemId, 1)) continue;
            _resolvedMountItemId = itemId;
            return KindForMountItem(itemId);
        }
        return string.Empty;
    }

    private void ConfigureGenericMinecartSprite()
    {
        if (_minecartMountSprite == null) return;
        (string spriteName, int frames, float frameHeight) =
            MinecartVisuals.TryGetValue(ActiveMountItemId, out var visual)
                ? visual
                : ("Mount_Minecart", 3, 34f);
        if (_minecartMountSprite.SpriteName == spriteName && _minecartMountSprite.TotalFrames == frames)
            return;
        _minecartMountSprite.SpriteName = spriteName;
        _minecartMountSprite.TotalFrames = frames;
        _minecartMountSprite.SheetRows = frames;
        _minecartMountSprite.WalkFrameCount = frames;
        _minecartMountSprite.BottomOffsetY = -frameHeight * 0.032f * 0.5f;
        _minecartMountSprite.Rebuild();
    }

    private void ApplyMountVisuals()
    {
        bool slime = IsMounted && ActiveMountKind == "Slime";
        bool pillion = IsMounted && ActiveMountKind == "Pillion";
        bool bee = IsMounted && ActiveMountKind == "Bee";
        bool unicorn = IsMounted && ActiveMountKind == "Unicorn";
        bool goat = IsMounted && ActiveMountKind == "Goat";
        bool pirate = IsMounted && ActiveMountKind == "PirateShip";
        bool pirateCart = IsMounted && ActiveMountKind == "PirateMinecart";
        bool genericCart = IsMounted && ActiveMountKind == "Minecart";
        bool ufo = IsMounted && ActiveMountKind == "UFO";
        bool scutlix = IsMounted && ActiveMountKind == "Scutlix";
        bool chillet = IsMounted && ActiveMountKind is "Chillet" or "TrustyChillet";
        bool chilletIgnis = IsMounted && ActiveMountKind is "ChilletIgnis" or "TrustyChilletIgnis";
        bool cuteFishron = IsMounted && ActiveMountKind == "CuteFishron";
        bool darkMageBook = IsMounted && ActiveMountKind == "DarkMageBook";
        if (_slimeMountMesh != null)
            _slimeMountMesh.Visible = false;
        if (_slimeMountSprite != null) _slimeMountSprite.Visible = slime;
        if (_pillionMountSprite != null) _pillionMountSprite.Visible = pillion;
        if (_beeMountSprite != null) _beeMountSprite.Visible = bee;
        if (_beeWingsSprite != null) _beeWingsSprite.Visible = bee;
        if (_unicornMountSprite != null) _unicornMountSprite.Visible = unicorn;
        if (_goatMountSprite != null) _goatMountSprite.Visible = goat;
        if (_pirateShipMountSprite != null) _pirateShipMountSprite.Visible = pirate;
        if (_pirateMinecartSprite != null) _pirateMinecartSprite.Visible = pirateCart;
        if (genericCart) ConfigureGenericMinecartSprite();
        if (_minecartMountSprite != null) _minecartMountSprite.Visible = genericCart;
        if (_ufoMountSprite != null) _ufoMountSprite.Visible = ufo;
        if (_scutlixMountSprite != null) _scutlixMountSprite.Visible = scutlix;
        if (_chilletMountSprite != null) _chilletMountSprite.Visible = chillet;
        if (_chilletIgnisMountSprite != null) _chilletIgnisMountSprite.Visible = chilletIgnis;
        if (_cuteFishronMountSprite != null) _cuteFishronMountSprite.Visible = cuteFishron;
        if (_darkMageBookMountSprite != null) _darkMageBookMountSprite.Visible = darkMageBook;
        UpdateMountVisualPositions();
        ApplyMoonEventMountVisuals();
    }

    private Vector3 MountSpritePosition(Vector3 playerPos, float frameHeightPx, float sink = 0.06f)
    {
        float spriteHeight = frameHeightPx * 0.032f;
        return new Vector3(playerPos.X, playerPos.Y - Player.FeetOffsetY + spriteHeight * 0.5f - sink, playerPos.Z);
    }

    private void UpdateMountVisualPositions()
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        Vector3 p = Player.GlobalPosition;
        if (_slimeMountSprite?.Visible == true) _slimeMountSprite.GlobalPosition = MountSpritePosition(p, 48f, 0.07f);
        if (_pillionMountSprite?.Visible == true) _pillionMountSprite.GlobalPosition = MountSpritePosition(p, 72f, 0.07f);
        if (_beeMountSprite?.Visible == true) _beeMountSprite.GlobalPosition = MountSpritePosition(p, 58f, 0.08f);
        if (_beeWingsSprite?.Visible == true) _beeWingsSprite.GlobalPosition = MountSpritePosition(p, 58f, 0.08f);
        if (_unicornMountSprite?.Visible == true) _unicornMountSprite.GlobalPosition = MountSpritePosition(p, 82f, 0.08f);
        if (_goatMountSprite?.Visible == true) _goatMountSprite.GlobalPosition = MountSpritePosition(p, 86f, 0.08f);
        if (_pirateShipMountSprite?.Visible == true) _pirateShipMountSprite.GlobalPosition = MountSpritePosition(p, 78f, 0.08f);
        if (_pirateMinecartSprite?.Visible == true) _pirateMinecartSprite.GlobalPosition = MountSpritePosition(p, 34f, 0.05f);
        if (_minecartMountSprite?.Visible == true)
            _minecartMountSprite.GlobalPosition = MountSpritePosition(p, _minecartMountSprite.TotalFrames > 0 && ActiveMountItemId == "MinecartMech" ? 38f : 34f, 0.05f);
        if (_ufoMountSprite?.Visible == true) _ufoMountSprite.GlobalPosition = MountSpritePosition(p, 46f, 0.06f);
        if (_scutlixMountSprite?.Visible == true) _scutlixMountSprite.GlobalPosition = MountSpritePosition(p, 54f, 0.06f);
        if (_chilletMountSprite?.Visible == true) _chilletMountSprite.GlobalPosition = MountSpritePosition(p, 76f, 0.06f);
        if (_chilletIgnisMountSprite?.Visible == true) _chilletIgnisMountSprite.GlobalPosition = MountSpritePosition(p, 76f, 0.06f);
        if (_cuteFishronMountSprite?.Visible == true) _cuteFishronMountSprite.GlobalPosition = MountSpritePosition(p, 78f, 0.08f);
        if (_darkMageBookMountSprite?.Visible == true) _darkMageBookMountSprite.GlobalPosition = MountSpritePosition(p, 30f, 0.06f);
        UpdateMinecartSlopeVisual();
    }

    /// <summary>
    /// Vanilla Player.Update rotates the whole minecart/passenger draw by Minecart.TrackRotation.
    /// In 3D the cart is a camera-facing sprite, so apply the wheel-sampled slope as a
    /// screen-space roll weighted by how much the track axis projects onto camera-right.
    /// The quad uses the camera's rotation-only basis (billboard disabled) and is restored to
    /// FixedY billboarding as soon as the cart leaves a sloped rail.
    /// </summary>
    public float MinecartScreenRollForTest(float slopeRadians, int trackAxis, Basis cameraBasis) =>
        ComputeMinecartScreenRoll(slopeRadians, trackAxis, cameraBasis);

    public static float ComputeMinecartScreenRoll(float slopeRadians, int trackAxis, Basis cameraBasis)
    {
        if (Mathf.Abs(slopeRadians) <= 0.0001f) return 0f;
        Vector3 axisWorld = trackAxis == 2 ? Vector3.Back : Vector3.Right;
        Vector3 cameraRight = cameraBasis.X.Normalized();
        float alignment = axisWorld.Dot(cameraRight);
        if (Mathf.Abs(alignment) < 0.12f) return 0f;
        return Mathf.Clamp(slopeRadians * Mathf.Sign(alignment) * Mathf.Abs(alignment), -1.1f, 1.1f);
    }

    private void UpdateMinecartSlopeVisual()
    {
        Hd2dSprite? activeCart = IsMounted
            ? (ActiveMountKind == "PirateMinecart" ? _pirateMinecartSprite
                : ActiveMountKind == "Minecart" ? _minecartMountSprite : null)
            : null;
        bool ridingSlope = activeCart != null && IsOnMinecartTrack &&
            Mathf.Abs(TrackSlopeRadians) > 0.001f && (_trackAxis is 1 or 2);
        if (!ridingSlope)
        {
            RestoreCartBillboard(_pirateMinecartSprite);
            RestoreCartBillboard(_minecartMountSprite);
            RestoreRiderSlopeVisual();
            MinecartVisualRollRadians = 0f;
            MinecartVisualSlopeActive = false;
            return;
        }
        var camera = Player.GetViewport().GetCamera3D();
        if (camera == null)
        {
            RestoreCartBillboard(_pirateMinecartSprite);
            RestoreCartBillboard(_minecartMountSprite);
            RestoreRiderSlopeVisual();
            MinecartVisualRollRadians = 0f;
            MinecartVisualSlopeActive = false;
            return;
        }
        float roll = ComputeMinecartScreenRoll(TrackSlopeRadians, _trackAxis, camera.GlobalBasis);
        if (Mathf.Abs(roll) <= 0.001f)
        {
            RestoreCartBillboard(_pirateMinecartSprite);
            RestoreCartBillboard(_minecartMountSprite);
            RestoreRiderSlopeVisual();
            MinecartVisualRollRadians = 0f;
            MinecartVisualSlopeActive = false;
            return;
        }
        Hd2dSprite? otherCart = ReferenceEquals(activeCart, _pirateMinecartSprite)
            ? _minecartMountSprite : _pirateMinecartSprite;
        RestoreCartBillboard(otherCart);
        if (activeCart == null) return;
        activeCart.SetBillboardEnabled(false);
        Basis cameraBasis = camera.GlobalBasis.Orthonormalized();
        Basis rolled = cameraBasis * new Basis(Vector3.Back, roll);
        activeCart.GlobalTransform = new Transform3D(rolled, activeCart.GlobalPosition);
        ApplyRiderSlopeVisual(cameraBasis, rolled, roll);
        MinecartVisualRollRadians = roll;
        MinecartVisualSlopeActive = true;
    }

    /// <summary>Rotate the third-person rider PlayerModel around the player's feet pivot with the
    /// same camera-space roll as the cart, disabling its FixedY billboard for the tilt.</summary>
    private void ApplyRiderSlopeVisual(Basis cameraBasis, Basis rolledWorld, float roll)
    {
        var model = Player?.PlayerModel;
        if (model == null || !GodotObject.IsInstanceValid(model) || !Player!.ThirdPersonView ||
            !Player.PlayerModelVisible)
        {
            RestoreRiderSlopeVisual();
            return;
        }
        bool hasVoxel = PlayerVoxelAppearance.HasVoxelModel(model);
        var quad = model.GetNodeOrNull<MeshInstance3D>("PlayerHd2dQuad");
        StandardMaterial3D? material = !hasVoxel ? quad?.MaterialOverride as StandardMaterial3D : null;
        if (!hasVoxel && material == null)
        {
            RestoreRiderSlopeVisual();
            return;
        }
        ulong modelId = model.GetInstanceId();
        if (_riderTiltModelId != modelId)
        {
            _riderOriginalLocalTransform = model.Transform;
            _riderTiltModelId = modelId;
        }
        Basis playerBasis = Player.GlobalBasis.Orthonormalized();
        Basis localRolled = playerBasis.Inverse() * rolledWorld;
        Vector3 pivot = Vector3.Down * Player.FeetOffsetY;
        Transform3D original = _riderOriginalLocalTransform;
        Basis newBasis = localRolled * original.Basis;
        Vector3 newPosition = pivot + localRolled * (original.Origin - pivot);
        model.Transform = new Transform3D(newBasis, newPosition);
        if (material != null)
        {
            material.BillboardMode = BaseMaterial3D.BillboardModeEnum.Disabled;
            _riderTiltMaterial = material;
        }
        else
        {
            _riderTiltMaterial = null;
        }
        RiderVisualRollRadians = roll;
        RiderVisualSlopeActive = true;
    }

    private void RestoreRiderSlopeVisual()
    {
        if (_riderTiltMaterial != null && GodotObject.IsInstanceValid(_riderTiltMaterial))
        {
            _riderTiltMaterial.BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY;
        }
        _riderTiltMaterial = null;
        var model = Player?.PlayerModel;
        if (model != null && GodotObject.IsInstanceValid(model) && _riderTiltModelId != 0 &&
            _riderTiltModelId == model.GetInstanceId())
        {
            model.Transform = _riderOriginalLocalTransform;
            _riderTiltModelId = 0;
        }
        RiderVisualRollRadians = 0f;
        RiderVisualSlopeActive = false;
    }

    private static void RestoreCartBillboard(Hd2dSprite? cart)
    {
        if (cart == null) return;
        cart.SetBillboardEnabled(true);
        if (!cart.GlobalBasis.IsEqualApprox(Basis.Identity))
            cart.GlobalTransform = new Transform3D(Basis.Identity, cart.GlobalPosition);
    }

    /// <summary>
    /// Vanilla 320-tick flight fuel (ground refills); holding jump thrusts upward and consumes
    /// fuel. Reindeer has a 160-tick budget, Pillion 80. Returns true while thrusting.
    /// </summary>
    public bool UpdatePirateShipFlight(float dt, bool onFloor, bool jumpHeld)
    {
        if (!IsFlyingMount)
        {
            PirateShipThrusting = false;
            return false;
        }
        float maxFlight = CurrentMountStats.FlightTimeMax > 0
            ? CurrentMountStats.FlightTimeMax
            : (ActiveMountKind == "Reindeer" ? ReindeerFlightMaxTicks : PirateShipFlightMaxTicks);
        if (onFloor)
            PirateShipFlightTicks = maxFlight;
        bool thrust = jumpHeld && PirateShipFlightTicks > 0f;
        if (thrust)
            PirateShipFlightTicks = Mathf.Max(0f, PirateShipFlightTicks - dt * 60f);
        PirateShipThrusting = thrust;
        return thrust;
    }

    /// <summary>Test helper: set remaining flight fuel for deterministic fatigue tests.</summary>
    public void SetMountFlightTicksForTest(float ticks)
    {
        PirateShipFlightTicks = Mathf.Max(0f, ticks);
    }

    /// <summary>Hover flight for Bee / UFO / Witch Broom / Cute Fishron (vanilla Mount.Hover).</summary>
    public void UpdateMountHover(float dt, bool onFloor, bool jumpHeld, bool downHeld, ref Vector3 velocity)
    {
        if (!IsHoverMount) return;
        MountStats stats = CurrentMountStats;
        bool ignoreFatigue = stats.IgnoresHoverFatigue;
        float maxFuel = stats.FlightTimeMax > 0 ? stats.FlightTimeMax : 320f;
        if (onFloor)
        {
            PirateShipFlightTicks = maxFuel;
            MountFatigue = 0f;
        }
        // Vanilla Mount.Hover: type 12 non-special halves hover acceleration.
        float hoverAccelScale = ActiveMountKind == "CuteFishron" && !IsCuteFishronSpecial ? 0.5f : 1f;
        bool canThrust = ignoreFatigue || PirateShipFlightTicks > 0f;
        if (jumpHeld && canThrust)
        {
            velocity.Y = Mathf.MoveToward(velocity.Y, 5.6f, 30f * hoverAccelScale * dt);
            MountHoverThrusting = true;
            if (!ignoreFatigue)
                PirateShipFlightTicks = Mathf.Max(0f, PirateShipFlightTicks - dt * 60f);
        }
        else if (downHeld)
        {
            velocity.Y = Mathf.MoveToward(velocity.Y, -6f, 30f * hoverAccelScale * dt);
            MountHoverThrusting = false;
        }
        else if (!ignoreFatigue && PirateShipFlightTicks <= 0f)
        {
            MountFatigue = Mathf.Min(320f, MountFatigue + dt * 60f);
            velocity.Y = Mathf.MoveToward(velocity.Y, -2.2f, 12f * hoverAccelScale * dt);
            MountHoverThrusting = false;
        }
        else
        {
            velocity.Y = Mathf.MoveToward(velocity.Y, 0f, 36f * hoverAccelScale * dt);
            MountHoverThrusting = false;
        }
    }

    private float MountEffectiveRawRun(bool airborne)
    {
        if (!IsMounted) return 3f;
        MountStats stats = CurrentMountStats;
        float raw = stats.RunSpeed;
        if (airborne)
        {
            if (ActiveMountKind == "Bee")
                raw += 4f * (1f - Mathf.Clamp(MountFatigue / 320f, 0f, 1f));
            else if (ActiveMountKind == "PirateShip")
                raw += 4f;
            else if (ActiveMountKind == "Pillion")
                raw += 2f;
        }
        if (ActiveMountKind == "CuteFishron" && !IsCuteFishronSpecial)
            raw *= 0.5f;
        return raw;
    }

    public float MountRunSpeedMeters(bool airborne)
    {
        if (!IsMounted) return Player?.EffectiveSpeed ?? 3f;
        float baseSpeed = Player?.EffectiveSpeed ?? 3f;
        MountStats stats = CurrentMountStats;
        float raw = MountEffectiveRawRun(airborne);
        return stats.Additive ? baseSpeed * (1f + raw / 3f) : baseSpeed * (raw / 3f);
    }

    public float MountDashSpeedMeters(bool airborne)
    {
        if (!IsMounted) return Player?.EffectiveSpeed ?? 3f;
        float baseSpeed = Player?.EffectiveSpeed ?? 3f;
        MountStats stats = CurrentMountStats;
        float raw = Mathf.Max(stats.DashSpeed, MountEffectiveRawRun(airborne));
        if (airborne)
        {
            if (ActiveMountKind == "Bee")
                raw = stats.RunSpeed + 4f * (1f - Mathf.Clamp(MountFatigue / 320f, 0f, 1f));
            else if (ActiveMountKind == "PirateShip")
                raw = Mathf.Max(raw, stats.RunSpeed + 4f);
            else if (ActiveMountKind == "Pillion")
                raw = Mathf.Max(raw, stats.RunSpeed + 2f);
        }
        return stats.Additive ? baseSpeed * (1f + raw / 3f) : baseSpeed * (raw / 3f);
    }

    private static string VoxelBlockIdAt(VoxelTool tool, Vector3I cell)
    {
        int model = (int)tool.GetVoxel(cell);
        return model > 0 ? Blocks.Id(model) : string.Empty;
    }

    private static bool IsTrackCell(VoxelTool tool, Vector3I cell) =>
        BlockPalette.IsTrackBlock(VoxelBlockIdAt(tool, cell));

    private static int TrackNeighborDeltaY(VoxelTool tool, Vector3I cell, Vector3I dir)
    {
        if (IsTrackCell(tool, cell + dir)) return 0;
        if (IsTrackCell(tool, cell + dir + Vector3I.Up)) return 1;
        if (IsTrackCell(tool, cell + dir + Vector3I.Down)) return -1;
        return int.MinValue;
    }

    /// <summary>
    /// Maps the pure vanilla 2D tile grid onto 3D track voxels along one axis:
    /// logical 2D tile row = -cellY, so vanilla screen-up/down connection offsets
    /// (num6--/num6++) hit 3D cellY+1 / cellY-1 neighbors.
    /// </summary>
    private sealed class VoxelMinecartTrackLookup : IMinecartTrackTileSource
    {
        public VoxelTool Tool = null!;
        public int Axis; // 1 = X, 2 = Z
        public int LateralX;
        public int LateralZ;
        private readonly Dictionary<(Vector3I Cell, bool AlongZ), MinecartTrackTile> _synthesized = new();

        public bool TryGetTrackTile(int tileX, int tileY, out MinecartTrackTile tile)
        {
            int along = tileX - TrackMagnetBiasTileX;
            int cellY = -(tileY - TrackMagnetBiasTileY);
            Vector3I cell = Axis == 1
                ? new Vector3I(along, cellY, LateralZ)
                : new Vector3I(LateralX, cellY, along);
            int model = (int)Tool.GetVoxel(cell);
            bool alongZRequested = Axis == 2;
            if (Blocks.TryGetTrackFrameInfo(model, out _, out bool alongZ, out int front, out int back))
            {
                if (alongZ != alongZRequested || front < 0)
                {
                    tile = default;
                    return false;
                }
                tile = new MinecartTrackTile(front, back);
                return true;
            }
            if (Blocks.TryGetTrackCornerInfo(model, out _, out bool cornerAlongZ, out _,
                out int cornerFront, out int cornerBack))
            {
                if (cornerAlongZ == alongZRequested)
                {
                    tile = new MinecartTrackTile(cornerFront, cornerBack);
                    return true;
                }
            }
            // Legacy 3D connectivity-mask models and corner-paired cells on the
            // perpendicular axis carry no 36-frame ID. Synthesize the vanilla
            // FrameTrack result from their axis neighbor mask for the requested axis.
            string blockId = Blocks.Id(model);
            int trackType = MinecartTrackRules.TrackTypeForBlockId(blockId);
            if (trackType < 0)
            {
                tile = default;
                return false;
            }
            var key = (cell, alongZRequested);
            if (_synthesized.TryGetValue(key, out tile))
                return tile.FrontFrame >= 0;
            int mask = MinecartTrackSystem.BuildMaskAlongAxis(Tool, cell,
                alongZRequested ? TrackAxis.Z : TrackAxis.X);
            MinecartTrackRules.FrameTrack(mask, MinecartTrackRules.InitialFrameForTrackType(trackType),
                -1, trackType, pound: false, out var result);
            tile = new MinecartTrackTile(result.FrontFrame, result.BackFrame);
            _synthesized[key] = tile;
            return tile.FrontFrame >= 0 && tile.FrontFrame < MinecartTrackRules.FrameCount;
        }
    }

    private static float TrackSurfaceAt(VoxelTool tool, Vector3I cell, float localX, float localZ,
        int axis, int overrideFrame = -1)
    {
        float baseY = cell.Y + TrackSurfaceLocalY;
        int model = (int)tool.GetVoxel(cell);
        if (Blocks.TryGetTrackFrameInfo(model, out _, out bool alongZ, out int frame, out _))
        {
            int useFrame = overrideFrame >= 0 ? overrideFrame : frame;
            float s = alongZ ? localZ - cell.Z : localX - cell.X;
            if (MinecartTrackRules.TryFrameRailHeightAt(useFrame, s, out float frameHeight))
                return cell.Y + frameHeight;
            axis = alongZ ? 2 : 1;
        }
        if (axis == 0)
            axis = Mathf.Abs(localX - (cell.X + 0.5f)) >= Mathf.Abs(localZ - (cell.Z + 0.5f)) ? 1 : 2;
        if (axis == 1)
        {
            float dx = localX - (cell.X + 0.5f);
            if (dx > 0f)
            {
                int dy = TrackNeighborDeltaY(tool, cell, Vector3I.Right);
                if (dy != int.MinValue && dy != 0)
                    return baseY + dy * Mathf.Clamp(dx, 0f, 1f);
            }
            else if (dx < 0f)
            {
                int dy = TrackNeighborDeltaY(tool, cell, Vector3I.Left);
                if (dy != int.MinValue && dy != 0)
                    return baseY + dy * Mathf.Clamp(-dx, 0f, 1f);
            }
        }
        else
        {
            float dz = localZ - (cell.Z + 0.5f);
            if (dz > 0f)
            {
                int dy = TrackNeighborDeltaY(tool, cell, Vector3I.Back);
                if (dy != int.MinValue && dy != 0)
                    return baseY + dy * Mathf.Clamp(dz, 0f, 1f);
            }
            else if (dz < 0f)
            {
                int dy = TrackNeighborDeltaY(tool, cell, Vector3I.Forward);
                if (dy != int.MinValue && dy != 0)
                    return baseY + dy * Mathf.Clamp(-dz, 0f, 1f);
            }
        }
        return baseY;
    }

    /// <summary>
    /// Sample the rail height at an arbitrary along-axis coordinate using neighboring track
    /// cells (wheel geometry spans 24px = 1.5 tiles in vanilla TrackCollision).
    /// </summary>
    private static bool TrySampleTrackSurfaceAlong(VoxelTool tool, Vector3I originCell, int axis,
        float alongCoord, bool useBackLayer, out float height)
    {
        height = 0f;
        if (axis is not (1 or 2)) return false;
        int alongCell = Mathf.FloorToInt(alongCoord);
        float s = alongCoord - alongCell;
        int[] yOffsets = [0, 1, -1, 2, -2];
        foreach (int dy in yOffsets)
        {
            Vector3I cell = axis == 1
                ? new Vector3I(alongCell, originCell.Y + dy, originCell.Z)
                : new Vector3I(originCell.X, originCell.Y + dy, alongCell);
            int model = (int)tool.GetVoxel(cell);
            if (!Blocks.TryGetTrackFrameInfo(model, out _, out bool alongZ, out int front, out int back))
                continue;
            if (alongZ != (axis == 2)) continue;
            int frame = useBackLayer && back >= 0 ? back : front;
            if (!MinecartTrackRules.TryFrameRailHeightAt(frame, s, out float localHeight)) continue;
            height = cell.Y + localHeight;
            return true;
        }
        return false;
    }

    private static float ComputeTrackSlopeRadians(VoxelTool tool, Vector3I cell, int axis,
        float localCenterX, float localCenterZ, bool useBackLayer)
    {
        if (axis is not (1 or 2)) return 0f;
        const float halfWheel = 12f / 16f; // vanilla WheelOffset.X = 12px; 16px per tile
        float centerAlong = axis == 1 ? localCenterX : localCenterZ;
        if (TrySampleTrackSurfaceAlong(tool, cell, axis, centerAlong - halfWheel, useBackLayer, out float leftHeight) &&
            TrySampleTrackSurfaceAlong(tool, cell, axis, centerAlong + halfWheel, useBackLayer, out float rightHeight))
            return Mathf.Atan2(rightHeight - leftHeight, halfWheel * 2f);
        int model = (int)tool.GetVoxel(cell);
        if (!Blocks.TryGetTrackFrameInfo(model, out _, out bool alongZ, out int front, out int back))
            return 0f;
        if (alongZ != (axis == 2)) return 0f;
        int frame = useBackLayer && back >= 0 ? back : front;
        float s = centerAlong - (axis == 1 ? cell.X : cell.Z);
        float s0 = Mathf.Clamp(s - 0.25f, 0f, 1f);
        float s1 = Mathf.Clamp(s + 0.25f, 0f, 1f);
        if (s1 <= s0 + 0.0001f ||
            !MinecartTrackRules.TryFrameRailHeightAt(frame, s0, out float h0) ||
            !MinecartTrackRules.TryFrameRailHeightAt(frame, s1, out float h1))
            return 0f;
        return Mathf.Atan2(h1 - h0, s1 - s0);
    }

    private void DetachTrack()
    {
        IsOnMinecartTrack = false;
        CurrentTrackBlockId = string.Empty;
        TrackSpeed = 0f;
        _lastTrackCell = null;
        _trackTurnInputDir = 0f;
        _trackAxis = 0;
        _trackActiveBack = false;
        _trackMagnetLastBoost = Vector2.Zero;
        TrackSlopeRadians = 0f;
        if (Player != null && GodotObject.IsInstanceValid(Player))
            Player.FloorSnapLength = 0.1f;
    }

    /// <summary>
    /// Minecart rail physics: auto-magnet snap, centerline alignment, low-friction rail
    /// acceleration (vanilla 0.04 px/tick^2), Booster Track +4 speed impulse and Pressure
    /// Track wiring pulse. Returns true while riding a rail.
    /// </summary>
    public bool UpdateMinecartTrackPhysics(Player player, float dt, Vector3 inputWorldDir,
        bool jumpPressed, ref Vector3 velocity, bool followDown = false, bool followUp = false)
    {
        TrackJumpedOffThisTick = false;
        TrackRampLaunchedThisTick = false;
        TrackBumperStoppedThisTick = false;
        TrackBumperBouncedThisTick = false;
        if (_trackReattachCooldown > 0f)
            _trackReattachCooldown = Mathf.Max(0f, _trackReattachCooldown - dt);
        var terrain = player.MainScene?.Terrain;
        if (terrain == null || !IsMounted || !CurrentMountStats.CanRideTracks)
        {
            if (IsOnMinecartTrack) DetachTrack();
            return false;
        }
        using var tool = terrain.GetVoxelTool();
        if (tool == null)
        {
            if (IsOnMinecartTrack) DetachTrack();
            return false;
        }

        if (IsOnMinecartTrack && jumpPressed)
        {
            velocity = new Vector3(velocity.X, player.JumpVelocity * MountJumpScale, velocity.Z);
            DetachTrack();
            _trackReattachCooldown = 0.28f;
            TrackJumpedOffThisTick = true;
            SoundManager.PlayLegacyNamedCue("Double_Jump");
            return false;
        }

        Vector3 localCenter = terrain.ToLocal(player.GlobalPosition);
        float feetOffsetLocal = player.FeetOffsetY / Constants.BlockSize;
        float feetY = localCenter.Y - feetOffsetLocal;
        int cx = Mathf.FloorToInt(localCenter.X);
        int cz = Mathf.FloorToInt(localCenter.Z);
        int cy = IsOnMinecartTrack ? CurrentTrackCell.Y : Mathf.FloorToInt(feetY + 0.05f);
        Vector3I? found = null;
        float bestScore = float.MaxValue;
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = -2; dy <= 2; dy++)
                {
                    var cell = new Vector3I(cx + dx, cy + dy, cz + dz);
                    string bid = VoxelBlockIdAt(tool, cell);
                    if (!BlockPalette.IsTrackBlock(bid)) continue;
                    float hx = localCenter.X - (cell.X + 0.5f);
                    float hz = localCenter.Z - (cell.Z + 0.5f);
                    if (Mathf.Abs(hx) > 0.62f || Mathf.Abs(hz) > 0.62f) continue;
                    int axisGuess = _trackAxis;
                    if (axisGuess == 0)
                        axisGuess = Mathf.Abs(velocity.X) >= Mathf.Abs(velocity.Z) ? 1 : 2;
                    float surf = TrackSurfaceAt(tool, cell, localCenter.X, localCenter.Z, axisGuess);
                    float delta = feetY - surf;
                    if (IsOnMinecartTrack)
                    {
                        if (Mathf.Abs(delta) > 1.2f) continue;
                    }
                    else
                    {
                        if (_trackReattachCooldown > 0f) continue;
                        if (delta < -0.4f || delta > 0.95f) continue;
                    }
                    float score = Mathf.Abs(delta) + Mathf.Abs(hx) * 0.2f + Mathf.Abs(hz) * 0.2f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        found = cell;
                    }
                }
        if (found == null)
        {
            if (IsOnMinecartTrack) DetachTrack();
            return false;
        }

        Vector3I trackCell = found.Value;
        string trackId = VoxelBlockIdAt(tool, trackCell);
        bool newlyAttached = !IsOnMinecartTrack;
        if (newlyAttached)
        {
            IsOnMinecartTrack = true;
            _trackAxis = 0;
            _trackActiveBack = false;
            _trackMagnetLastBoost = Vector2.Zero;
            _lastTrackCell = null;
            _trackTurnInputDir = 0f;
            // The capsule rides slightly above the terrain floor; disable floor snapping
            // so CharacterBody3D does not pull the cart down onto the ground under the rails.
            player.FloorSnapLength = 0f;
        }
        CurrentTrackCell = trackCell;
        CurrentTrackBlockId = trackId;
        bool enteredNewCell = _lastTrackCell != trackCell;
        bool modelHasFrame = Blocks.TryGetTrackFrameInfo((int)tool.GetVoxel(trackCell),
            out _, out _, out int frontFrame, out int backFrame);
        bool paired = modelHasFrame && backFrame >= 0;
        if (!paired)
            _trackActiveBack = false;
        int activeFrame = modelHasFrame
            ? (_trackActiveBack && paired ? backFrame : frontFrame)
            : -1;
        bool enteredBooster = false;
        int boosterFrameSign = 0;
        if (enteredNewCell)
        {
            _lastTrackCell = trackCell;
            if (trackId == "PressureTrack")
            {
                TrackPressurePulses++;
                player.MainScene?.Wiring?.TriggerAt(trackCell);
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
            }
            else if (trackId == "BoosterTrack")
            {
                // Vanilla TrackCollision only reports boost flags while the front layer is active.
                enteredBooster = !_trackActiveBack;
                // Vanilla Minecart._boostLeft: frame 30 boosts right (+axis), frame 31 left (-axis).
                if (enteredBooster && modelHasFrame)
                    boosterFrameSign = MinecartTrackRules.BoostLeftOfFrame(frontFrame) ? -1 : 1;
            }
        }

        bool posX = TrackNeighborDeltaY(tool, trackCell, Vector3I.Right) != int.MinValue;
        bool negX = TrackNeighborDeltaY(tool, trackCell, Vector3I.Left) != int.MinValue;
        bool posZ = TrackNeighborDeltaY(tool, trackCell, Vector3I.Back) != int.MinValue;
        bool negZ = TrackNeighborDeltaY(tool, trackCell, Vector3I.Forward) != int.MinValue;
        bool hasX = posX || negX;
        bool hasZ = posZ || negZ;

        float dirX = inputWorldDir.X;
        float dirZ = inputWorldDir.Z;
        int axis = _trackAxis;
        if (Mathf.Abs(dirX) > 0.15f && ((dirX > 0f && posX) || (dirX < 0f && negX))) axis = 1;
        else if (Mathf.Abs(dirZ) > 0.15f && ((dirZ > 0f && posZ) || (dirZ < 0f && negZ))) axis = 2;
        else if (axis == 1 && !hasX) axis = hasZ ? 2 : 0;
        else if (axis == 2 && !hasZ) axis = hasX ? 1 : 0;
        if (axis == 0)
        {
            if (Mathf.Abs(velocity.X) > 0.2f && Mathf.Abs(velocity.X) >= Mathf.Abs(velocity.Z) && hasX) axis = 1;
            else if (Mathf.Abs(velocity.Z) > 0.2f && hasZ) axis = 2;
            else if (hasX && Mathf.Abs(dirX) >= Mathf.Abs(dirZ) && Mathf.Abs(dirX) > 0.05f) axis = 1;
            else if (hasZ) axis = 2;
            else if (hasX) axis = 1;
        }

        // 3D legacy mask corner: when the cart reaches a cell where its current axis has
        // no connected neighbor ahead but the perpendicular axis does, follow the curved
        // rail by transferring momentum magnitude onto the new axis.
        float TurnSign(bool pos, bool neg, float dir, float vel)
        {
            if (pos && !neg) return 1f;
            if (neg && !pos) return -1f;
            if (Mathf.Abs(dir) > 0.05f) return Mathf.Sign(dir);
            if (Mathf.Abs(vel) > 0.05f) return Mathf.Sign(vel);
            return 1f;
        }
        float turnInputDir = 0f;
        if (_trackTurnInputDir != 0f && _trackTurnAxis == axis &&
            _trackTurnCell == trackCell && Mathf.Abs(axis == 1 ? dirX : dirZ) <= 0.05f)
            turnInputDir = _trackTurnInputDir;
        else if (_trackTurnInputDir != 0f && (axis != _trackTurnAxis || trackCell != _trackTurnCell))
            _trackTurnInputDir = 0f;
        if (axis == 1 && Mathf.Abs(velocity.X) > 0.05f && hasZ)
        {
            bool aheadX = velocity.X > 0f ? posX : negX;
            if (!aheadX)
            {
                float speed = Mathf.Abs(velocity.X);
                float zSign = TurnSign(posZ, negZ, dirZ, velocity.Z);
                velocity = new Vector3(0f, 0f, zSign * speed);
                if (Mathf.Abs(dirX) > 0.05f)
                {
                    turnInputDir = zSign;
                    _trackTurnInputDir = zSign;
                    _trackTurnAxis = 2;
                    _trackTurnCell = trackCell;
                }
                axis = 2;
            }
        }
        else if (axis == 2 && Mathf.Abs(velocity.Z) > 0.05f && hasX)
        {
            bool aheadZ = velocity.Z > 0f ? posZ : negZ;
            if (!aheadZ)
            {
                float speed = Mathf.Abs(velocity.Z);
                float xSign = TurnSign(posX, negX, dirX, velocity.X);
                velocity = new Vector3(xSign * speed, 0f, 0f);
                if (Mathf.Abs(dirZ) > 0.05f)
                {
                    turnInputDir = xSign;
                    _trackTurnInputDir = xSign;
                    _trackTurnAxis = 1;
                    _trackTurnCell = trackCell;
                }
                axis = 1;
            }
        }
        _trackAxis = axis;

        float trackMaxSpeed = MountRunSpeedMeters(false);
        float accel = MountAccelerationMetersPerSecond2;
        if (axis == 1)
        {
            float s = velocity.X;
            float input = turnInputDir != 0f ? turnInputDir : dirX;
            float target = Mathf.Abs(input) > 0.05f ? Mathf.Sign(input) * trackMaxSpeed : 0f;
            float rate = Mathf.Abs(input) > 0.05f && Mathf.Abs(s) > 0.05f && Mathf.Sign(s) != Mathf.Sign(input)
                ? accel * 2f : accel;
            s = Mathf.MoveToward(s, target, rate * dt);
            if (enteredBooster)
            {
                float boostDir = boosterFrameSign != 0
                    ? boosterFrameSign
                    : Mathf.Abs(s) > 0.1f ? Mathf.Sign(s) : (Mathf.Abs(input) > 0.05f ? Mathf.Sign(input) : 1f);
                s += boostDir * 4f;
                TrackBoostsTriggered++;
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
            }
            float centerErr = (trackCell.Z + 0.5f) - localCenter.Z;
            float lateral = Mathf.Clamp(centerErr * Constants.BlockSize * 10f, -2.2f, 2.2f);
            velocity = new Vector3(s, 0f, lateral);
            TrackSpeed = Mathf.Abs(s);
        }
        else if (axis == 2)
        {
            float s = velocity.Z;
            float input = turnInputDir != 0f ? turnInputDir : dirZ;
            float target = Mathf.Abs(input) > 0.05f ? Mathf.Sign(input) * trackMaxSpeed : 0f;
            float rate = Mathf.Abs(input) > 0.05f && Mathf.Abs(s) > 0.05f && Mathf.Sign(s) != Mathf.Sign(input)
                ? accel * 2f : accel;
            s = Mathf.MoveToward(s, target, rate * dt);
            if (enteredBooster)
            {
                float boostDir = boosterFrameSign != 0
                    ? boosterFrameSign
                    : Mathf.Abs(s) > 0.1f ? Mathf.Sign(s) : (Mathf.Abs(input) > 0.05f ? Mathf.Sign(input) : 1f);
                s += boostDir * 4f;
                TrackBoostsTriggered++;
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
            }
            float centerErr = (trackCell.X + 0.5f) - localCenter.X;
            float lateral = Mathf.Clamp(centerErr * Constants.BlockSize * 10f, -2.2f, 2.2f);
            velocity = new Vector3(lateral, 0f, s);
            TrackSpeed = Mathf.Abs(s);
        }
        else
        {
            velocity.X = Mathf.MoveToward(velocity.X, 0f, accel * 2f * dt);
            velocity.Z = Mathf.MoveToward(velocity.Z, 0f, accel * 2f * dt);
            velocity.Y = 0f;
            TrackSpeed = 0f;
        }

        bool magnetApplied = false;
        bool hasPureWheelSlope = false;
        float pureWheelSlopeRadians = 0f;
        float magnetFeetLocalY = 0f;
        if (activeFrame >= 0 && (axis == 1 || axis == 2))
        {
            var lookup = new VoxelMinecartTrackLookup
            {
                Tool = tool,
                Axis = axis,
                LateralX = trackCell.X,
                LateralZ = trackCell.Z,
            };
            float alongLocal = axis == 1 ? localCenter.X : localCenter.Z;
            int alongPx = Mathf.FloorToInt(alongLocal * 16f);
            int column = ((alongPx % 16) + 16) % 16 / 2;
            float inputFeetLocalY = feetY;
            if (newlyAttached && frontFrame >= 0)
            {
                // Vanilla GetOnTrack snaps the magnet onto the front track frame's
                // quantized TileHeight column when first mounting onto a rail.
                int columnPixels = VanillaTrackFrames.TileHeight[frontFrame][column];
                if (columnPixels >= 0)
                    inputFeetLocalY = trackCell.Y + MinecartTrackRules.RailHeightForPixels(columnPixels);
            }
            float inputMagnetX = alongLocal * 16f + TrackMagnetBiasTileX * 16f;
            float inputMagnetY = TrackMagnetScreenBasePixels - inputFeetLocalY * 16f +
                TrackMagnetBiasTileY * 16f;
            var syntheticPos = new Vector2(inputMagnetX - 10f, inputMagnetY - 47f);
            float alongSpeedWorld = axis == 1 ? velocity.X : velocity.Z;
            var syntheticVel = new Vector2(
                alongSpeedWorld * 16f / (Constants.BlockSize * 60f),
                -velocity.Y * 16f / (Constants.BlockSize * 60f));
            Vector2 lastBoost = _trackMagnetLastBoost;
            var magnetResult = MinecartTrackCollision.Process(lookup,
                ref syntheticPos, ref syntheticVel, ref lastBoost,
                MinecartTrackCollision.DefaultWidth, MinecartTrackCollision.DefaultHeight,
                followDown, followUp, fallStart: 0, trackOnly: false);
            _trackMagnetLastBoost = magnetResult.LastBoost;
            float pxTickToWorld = 60f * Constants.BlockSize / 16f;
            if (magnetResult.UsedRamp)
            {
                float alongWorld = magnetResult.Velocity.X * pxTickToWorld;
                float verticalWorld = -magnetResult.Velocity.Y * pxTickToWorld;
                velocity = axis == 1
                    ? new Vector3(alongWorld, verticalWorld, 0f)
                    : new Vector3(0f, verticalWorld, alongWorld);
                DetachTrack();
                _trackReattachCooldown = 0.25f;
                TrackRampLaunchedThisTick = true;
                TrackRampLaunches++;
                SoundManager.PlayLegacyNamedCue("Menu_Tick");
                return false;
            }
            if (magnetResult.HitOpenEnd)
            {
                float alongWorld = magnetResult.Velocity.X * pxTickToWorld;
                float verticalWorld = -magnetResult.Velocity.Y * pxTickToWorld;
                velocity = axis == 1
                    ? new Vector3(alongWorld, verticalWorld, velocity.Z)
                    : new Vector3(velocity.X, verticalWorld, alongWorld);
                DetachTrack();
                _trackReattachCooldown = 0.2f;
                TrackOpenEndsLeft++;
                return false;
            }
            if (magnetResult.OnTrack)
            {
                float newAlong = magnetResult.Velocity.X * pxTickToWorld;
                float deltaPx = magnetResult.Position.X - (inputMagnetX - 10f);
                if (Mathf.Abs(deltaPx) > 0.0001f)
                {
                    float deltaWorld = deltaPx / 16f * Constants.BlockSize;
                    player.GlobalPosition += axis == 1
                        ? new Vector3(deltaWorld, 0f, 0f)
                        : new Vector3(0f, 0f, deltaWorld);
                }
                if (magnetResult.HitRegularBumper)
                {
                    newAlong = 0f;
                    TrackBumperStoppedThisTick = true;
                    TrackRegularBumperHits++;
                    SoundManager.PlayLegacyNamedCue("Menu_Tick");
                }
                else if (magnetResult.BouncyBumper)
                {
                    TrackBumperBouncedThisTick = true;
                    TrackBouncyBumperHits++;
                    SoundManager.PlayLegacyNamedCue("Menu_Tick");
                }
                velocity = axis == 1
                    ? new Vector3(newAlong, 0f, velocity.Z)
                    : new Vector3(velocity.X, 0f, newAlong);
                TrackSpeed = Mathf.Abs(newAlong);
                if (paired)
                {
                    _trackActiveBack = magnetResult.FinalState switch
                    {
                        MinecartTrackState.OnBack => true,
                        MinecartTrackState.OnFront => false,
                        _ => _trackActiveBack,
                    };
                    activeFrame = _trackActiveBack ? backFrame : frontFrame;
                }
                magnetFeetLocalY =
                    (TrackMagnetScreenBasePixels - (magnetResult.MagnetPosition.Y -
                        TrackMagnetBiasTileY * 16f)) / 16f;
                magnetApplied = true;
                TrackMagnetStepCount++;
                TrackLastMagnetColumn = magnetResult.FinalColumn;
                TrackLastMagnetTileX = magnetResult.FinalTileX - TrackMagnetBiasTileX;
                var wheelGeometry = MinecartTrackCollision.ComputeWheelGeometry(
                    lookup, syntheticPos + syntheticVel,
                    MinecartTrackCollision.DefaultWidth, MinecartTrackCollision.DefaultHeight,
                    followDown, followUp);
                TrackWheelRotationRadians = wheelGeometry.RotationRadians;
                pureWheelSlopeRadians = -wheelGeometry.RotationRadians;
                hasPureWheelSlope = true;
            }
            else
            {
                // Pure port found no valid 36-frame tile (e.g. legacy mask corner).
                // Fall back to the existing 3D heuristic path below.
                _trackMagnetLastBoost = Vector2.Zero;
            }
        }

        if (!magnetApplied && activeFrame >= 0 && (axis == 1 || axis == 2))
        {
            float alongSpeed = axis == 1 ? velocity.X : velocity.Z;
            if (Mathf.Abs(alongSpeed) > 0.05f &&
                MinecartTrackRules.TryGetApproachEndMarker(activeFrame, alongSpeed > 0f,
                    out int marker, out float thresholdS))
            {
                float alongLocal = axis == 1 ? localCenter.X : localCenter.Z;
                float cellAlong = axis == 1 ? trackCell.X : trackCell.Z;
                float sAlong = alongLocal - cellAlong;
                bool reached = alongSpeed > 0f ? sAlong >= thresholdS : sAlong <= thresholdS;
                if (reached)
                {
                    if (marker == -3)
                    {
                        float speed = Mathf.Abs(alongSpeed);
                        bool movingPositive = alongSpeed > 0f;
                        int entryConnection = movingPositive
                            ? MinecartTrackRules.LeftConnection(activeFrame)
                            : MinecartTrackRules.RightConnection(activeFrame);
                        bool launchUp = entryConnection == 2;
                        float vertical = (launchUp ? 1f : -1f) * speed * 0.70710678f;
                        velocity = axis == 1
                            ? new Vector3(alongSpeed, vertical, 0f)
                            : new Vector3(0f, vertical, alongSpeed);
                        DetachTrack();
                        _trackReattachCooldown = 0.25f;
                        TrackRampLaunchedThisTick = true;
                        TrackRampLaunches++;
                        SoundManager.PlayLegacyNamedCue("Menu_Tick");
                        return false;
                    }
                    if (marker == -4)
                    {
                        DetachTrack();
                        _trackReattachCooldown = 0.2f;
                        TrackOpenEndsLeft++;
                        return false;
                    }
                    float inset = 0.02f;
                    float clampedS = alongSpeed > 0f ? thresholdS - inset : thresholdS + inset;
                    float deltaLocal = cellAlong + clampedS - alongLocal;
                    if (Mathf.Abs(deltaLocal) > 0.0001f)
                    {
                        float deltaWorld = deltaLocal * Constants.BlockSize;
                        player.GlobalPosition += axis == 1
                            ? new Vector3(deltaWorld, 0f, 0f)
                            : new Vector3(0f, 0f, deltaWorld);
                    }
                    if (marker == -2)
                    {
                        float bounced = -alongSpeed;
                        velocity = axis == 1
                            ? new Vector3(bounced, 0f, velocity.Z)
                            : new Vector3(velocity.X, 0f, bounced);
                        TrackSpeed = Mathf.Abs(bounced);
                        TrackBumperBouncedThisTick = true;
                        TrackBouncyBumperHits++;
                        SoundManager.PlayLegacyNamedCue("Menu_Tick");
                    }
                    else
                    {
                        velocity = axis == 1
                            ? new Vector3(0f, 0f, velocity.Z)
                            : new Vector3(velocity.X, 0f, 0f);
                        TrackSpeed = 0f;
                        TrackBumperStoppedThisTick = true;
                        TrackRegularBumperHits++;
                        SoundManager.PlayLegacyNamedCue("Menu_Tick");
                    }
                }
            }
        }
        if (activeFrame >= 0 && (axis == 1 || axis == 2))
        {
            TrackSlopeRadians = hasPureWheelSlope
                ? pureWheelSlopeRadians
                : ComputeTrackSlopeRadians(tool, trackCell, axis,
                    localCenter.X, localCenter.Z, _trackActiveBack);
        }
        else
        {
            TrackSlopeRadians = 0f;
            TrackWheelRotationRadians = 0f;
        }
        float surface = magnetApplied
            ? magnetFeetLocalY
            : TrackSurfaceAt(tool, trackCell, localCenter.X, localCenter.Z,
                _trackAxis, activeFrame);
        float targetCenterLocalY = surface + feetOffsetLocal;
        float targetWorldY = terrain.ToGlobal(new Vector3(0f, targetCenterLocalY, 0f)).Y;
        player.GlobalPosition = new Vector3(player.GlobalPosition.X, targetWorldY, player.GlobalPosition.Z);
        if (newlyAttached) SoundManager.PlayLegacyNamedCue("Menu_Tick");
        return true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Player == null || !GodotObject.IsInstanceValid(Player)) return;
        float dt = (float)delta;

        // 1. Validate latched hooks against removed supports & update multi-hook chain visuals.
        if (_hookLatches.Count > 0)
        {
            using var tool = Player.MainScene?.Terrain?.GetVoxelTool();
            ValidateHookLatches(tool);
            if (_hookLatches.Count > 0)
            {
                GrappleAnchor = _hookLatches[0].Anchor;
                UpdateHookVisuals();
            }
        }

        // 2. Update Mount visuals and Cute Fishron special counter.
        UpdateCuteFishronMount(dt);
        if (IsMounted)
            UpdateMountVisualPositions();

        // 3. Update Shadow Orb and Suspicious Looking Tentacle Light Pets
        bool hasLightPet = HasItemOrEquip(Player.Equipment.LightPet, "ShadowOrb");
        _lightPetNode.Visible = hasLightPet;
        if (hasLightPet)
        {
            _petClock += dt;
            Vector3 target = Player.GlobalPosition + new Vector3(Mathf.Cos(_petClock * 1.4f) * 1.3f, 1.25f + Mathf.Sin(_petClock * 2.5f) * 0.18f, Mathf.Sin(_petClock * 1.4f) * 1.3f);
            if (_lightPetNode.GlobalPosition.DistanceSquaredTo(target) > 400f)
                _lightPetNode.GlobalPosition = target;
            else
                _lightPetNode.GlobalPosition = _lightPetNode.GlobalPosition.Lerp(target, dt * 5f);
        }
        UpdateTentacleLightPet(dt);

        // 4. Deerclops parity companions, Eyebrella rain, Radio Thing monolith + sepia.
        UpdateDeerclopsParity(dt);
        UpdateSentryBackpack(dt);
        UpdateMoonEventCompanions(dt);
        UpdateBetsyPet(dt);
        UpdateJunimoPet(dt);
        UpdateBossPets(dt);
        UpdateDeadCellsSwarmPet(dt);
        UpdateMoneyTrough(dt);
        UpdateVoidLens(dt);
        UpdateVanillaPets(dt);
    }

    private void SetupTentacleLightPet()
    {
        _tentacleLightPetNode = new Node3D { Name = "SuspiciousTentaclePet", Visible = false };
        _tentacleLightPetSprite = new Hd2dSprite
        {
            Name = "SuspiciousTentacleSprite",
            SpriteName = "Projectile_650",
            TotalFrames = 4,
            SheetColumns = 1,
            SheetRows = 4,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 4,
            AnimationFps = 15f,
            PixelWorldSize = 0.03125f,
            BottomOffsetY = -42f * 0.03125f * 0.5f,
            AlwaysAnimate = false,
            Visible = false,
        };
        _tentacleLightPetSprite.AddChild(new OmniLight3D
        {
            Name = "TentacleLight",
            LightColor = new Color(0.5f, 0.9f, 1.0f),
            LightEnergy = 2.4f,
            OmniRange = 11.0f,
            ShadowEnabled = false,
        });
        _tentacleLightPetNode.AddChild(_tentacleLightPetSprite);
        AddChild(_tentacleLightPetNode);
        _tentacleLightPetNode.TopLevel = true;
        _tentacleLightPetSprite.SetProcess(false);
    }

    private void UpdateTentacleLightPet(float dt)
    {
        if (Player == null || _tentacleLightPetNode == null || _tentacleLightPetSprite == null) return;
        bool active = HasItemOrEquip(Player.Equipment.LightPet, "SuspiciousLookingTentacle");
        if (_tentacleLightPetSprite.Visible != active)
        {
            _tentacleLightPetSprite.Visible = active;
            _tentacleLightPetSprite.SetProcess(false);
        }
        _tentacleLightPetNode.Visible = active;
        if (!active)
        {
            _tentacleLightPetFrame = 0;
            _tentacleLightPetFrameCounter = 0f;
            _tentacleLightPetPlaced = false;
            _tentacleLightPetSprite.ShowFrame(0);
            return;
        }

        Vector3 right = Player.GlobalTransform.Basis.X;
        if (right.LengthSquared() < 0.001f) right = Vector3.Right;
        right = right.Normalized();
        // Vanilla AI_124 Projectile 650 target: MountedCenter + (30*direction, -20) px.
        Vector3 target = Player.GlobalPosition + right * (30f * 0.03125f) + Vector3.Up * (20f * 0.03125f);
        float ticks = Mathf.Clamp(dt * 60f, 0f, 4f);
        Vector3 current = _tentacleLightPetNode.GlobalPosition;
        float dist = target.DistanceTo(current);
        float stepSpeedPx = 0f;
        if (!_tentacleLightPetPlaced || dist > 31.25f)
        {
            current = target;
            _tentacleLightPetPlaced = true;
        }
        else if (dist > 0.125f)
        {
            current += (target - current) * (1f - Mathf.Pow(0.9f, ticks));
            stepSpeedPx = dist / 0.03125f * 0.1f;
        }
        else
        {
            current = target;
        }
        _tentacleLightPetNode.GlobalPosition = current;
        if (stepSpeedPx > 6f)
        {
            _tentacleLightPetFrameCounter += ticks;
            while (_tentacleLightPetFrameCounter >= 4f)
            {
                _tentacleLightPetFrameCounter -= 4f;
                _tentacleLightPetFrame = (_tentacleLightPetFrame + 1) % 4;
            }
        }
        _tentacleLightPetSprite.ShowFrame(_tentacleLightPetFrame);
    }

    private bool HasItemOrEquip(ItemStack equipSlot, string itemId) =>
        (!equipSlot.IsEmpty && equipSlot.ItemId == itemId) || Player.Inventory.HasItem(itemId, 1);
}
