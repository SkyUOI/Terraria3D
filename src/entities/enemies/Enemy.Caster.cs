using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla AI_008 casters (NPC.cs 17741-18380 with AI_AttemptToFindTeleportSpot
/// 16191-16252): NPC 24 Fire Imp, 29 Goblin Sorcerer, 32 Dark Caster, 45 Tim,
/// 172 Rune Wizard, 281/282 Ragged Caster, 283/284 Necromancer, 285/286
/// Diabolist, 533 Desert Djinn and 693 Librarian Skeleton.
/// The 2D screen pixel state (X right, Y down) maps to world +X / -Y with a
/// fixed spawn Z plane; gravity/tile collision remain on the engine body.
/// Per tick: TargetClosest direction, velocity.X *= 0.93 (stop dead-zone
/// 0.1), ai[0] default 500, pending teleport ai[2..3] executes at the start
/// of the next tick, StrikeNPC_Inner timer resets (172 -> 450; 283/284 50%
/// -> 390; 533 2/3 -> 181; others -> 400), ai[0]++ with per-type cast
/// schedules, AI_GlobalFiringDistanceCheck 910x550 px around target center,
/// per-type teleport clamps (283/284 >=450 -> 700, 281/282 >=540 -> 700,
/// 285/286 >400 -> 650, 533 >=360 -> 650), teleport trigger at ai[0]>=650
/// sets ai[0]=1 and searches a valid ground spot around the player (20 tiles;
/// 5 for Fire Imp; dungeon wall required for 32/281-286 unless AnyNPCs(35)),
/// ai[1] decrements every tick, then the type-specific spawn: Fire Imp at 10
/// spawns NPC 25 Burning Sphere; 29/32/45 at 25 spawn NPC 30 Chaos Ball /
/// 33 Water Sphere / 665 Chaos Ball Tim; 172 fires Projectile 129; 281-286
/// fire Projectiles 293/290/291; 533 fires Projectile 596 waves every 30
/// ticks while ai1/30 < 5; 693 teleports near Books tiles (TileID 50) via
/// AI_AttemptToFindTeleportSpotNearBooks or falls back to the normal search,
/// and fires Projectile 1092 at a nearby book tile center or a 30x15 px
/// random ellipse offset.
/// 3D mapping/deviation notes: the 2D tile above the floor maps to the same
/// voxel column; the dungeon-wall test uses the player's active Dungeon biome
/// while inside the 3D wall-face world; teleport dust uses 50-puff
/// VanillaDustBurst approximations (ids 6/27/172/106/173/174/175) and ambient
/// dust/lighting is omitted; hostile projectiles use BossHazardProjectile with
/// vanilla spawn position/velocity/damage/lifetime while projectile-specific
/// AIs (290 extraUpdates beam, 291 stop-at-target, 596 end-of-life burst/alpha,
/// 1092 visuals/book sprite) are approximated; tile 50 Books is not present in
/// the 3D voxel layer so runtime 693 runs use the random-offset fallback while
/// pure tests cover book-tile selection.
/// </summary>
public partial class Enemy
{
    public enum CasterAiKind
    {
        None,
        DarkCaster,
        Tim,
        FireImp,
        GoblinSorcerer,
        RuneWizard,
        RaggedCaster,
        RaggedCasterOpenCoat,
        Necromancer,
        NecromancerArmored,
        DiabolistRed,
        DiabolistWhite,
        DesertDjinn,
        LibrarianSkeleton,
    }

    public const float CasterPixel = 0.03125f;
    public const float CasterPlanarDamp = 0.93f;
    public const float CasterStopThresholdPxPerTick = 0.1f;
    public const int CasterFirstAttackTick = 100;
    public const int CasterAttackStep = 100;
    public const int CasterLastAttackTick = 300;
    public const int CasterTeleportTick = 650;
    public const int CasterCastWindupTicks = 30;
    public const int CasterSummonTick = 25;
    public const int FireImpSummonTick = 10;
    public const int CasterTeleportDelayTicks = 20;
    public const int FireImpTeleportDelayTicks = 5;
    public const int CasterWidthPx = 18;
    public const int CasterHeightPx = 40;
    public const float CasterFiringHalfWidthPx = 910f;
    public const float CasterFiringHalfHeightPx = 550f;
    public const float CasterViewWidthPx = 1920f;
    public const float CasterViewHeightPx = 1200f;
    public const float CasterViewInflationPx = 50f;
    public const int CasterTeleportSearchRange = 20;
    public const int CasterTeleportMaxAttempts = 100;
    public const int CasterTeleportTelefragTiles = 5;
    public const int FireImpTeleportRange = 5;
    public const int CasterDefaultTicket = 500;
    public const int CasterTeleportResetTicket = 1;
    public const float CasterVelocityDamp = 0.93f;
    public const int CasterNpcWidth = 18;
    public const int CasterNpcHeight = 40;
    public const int FireImpSummonHorizontalOffsetPx = 8;
    public const int FireImpSummonCenterUpPx = 8;
    public const int SummonCenterUpPx = 36;
    public const int GoblinSorcererHeightPx = 38;
    public const int DesertDjinnWidthPx = 28;
    public const int DesertDjinnHeightPx = 62;
    public const int RuneWizardCastFirstTick = 75;
    public const int RuneWizardCastStep = 75;
    public const int RuneWizardProjectileDamage = 40;
    public const float RuneWizardProjectileSpeedPxPerTick = 10f;
    public const int RuneWizardProjectileLifeTicks = 300;
    public const int NecromancerFirstAttackTick = 100;
    public const int NecromancerAttackStep = 50;
    public const int NecromancerLastAttackTick = 300;
    public const int NecromancerTeleportClampTick = 450;
    public const int NecromancerTeleportClampTo = 700;
    public const int RaggedCasterTeleportClampTick = 540;
    public const int RaggedCasterTeleportClampTo = 700;
    public const int DiabolistTeleportOverTick = 400;
    public const int DesertDjinnCastTick = 180;
    public const int DesertDjinnCastWindup = 181;
    public const int DesertDjinnTeleportClampTick = 360;
    public const int DesertDjinnWaveStep = 30;
    public const int DesertDjinnWaveCount = 5;
    public const int DesertDjinnSearchRange = 6;
    public const int DesertDjinnSolidCheckRadius = 2;
    public const int DesertDjinnMaxAttempts = 50;
    public const float DesertDjinnMaxDistancePx = 2000f;
    public const int DesertDjinnProjectileLifeTicks = 180;
    public const int ShadowBeamProjectileLifeTicks = 100;
    public const int InfernoBoltProjectileLifeTicks = 600;
    public const int LostSoulProjectileLifeTicks = 600;
    public const float NecromancerProjectileSpeedPxPerTick = 6f;
    public const float RaggedCasterProjectileSpeedPxPerTick = 4f;
    public const float DiabolistProjectileSpeedPxPerTick = 8f;
    public const int NecromancerAimJitterPx = 30;
    public const float NecromancerPlayerVelocityLeadTicks = 10f;
    public const int LibrarianBookScanWidth = 20;
    public const int LibrarianBookScanHeight = 30;
    public const int LibrarianBookScanXOffset = 10;
    public const int LibrarianBookScanYOffset = 20;
    public const int LibrarianBookMaxNearby = 20;
    public const int LibrarianTeleportBookRange = 30;
    public const int LibrarianTeleportBookAttempts = 100;
    public const int LibrarianTeleportMaxDistanceTiles = 125;
    public const int LibrarianBookHitboxInflatePx = 80;
    public const int LibrarianLocalAi1OnSpawn = 150;
    public const int LibrarianLocalAi1OnTeleport = 650;
    public const int LibrarianLocalAi2OnHit = 10;
    public const int LibrarianBookProjectileId = 1092;
    public const int LibrarianBookProjectileDamage = 13;
    public const int LibrarianBookProjectileLifeTicks = 420;
    public const float LibrarianBookProjectileAi1 = 45f;
    public const int LibrarianProjectileHoverTicks = 45;
    public const float LibrarianProjectileLaunchSpeedPxPerTick = 9f;
    public const float LibrarianProjectileInitialUpPxPerTick = 3f;
    public const float LibrarianFallbackRadiusXPx = 30f;
    public const float LibrarianFallbackRadiusYPx = 15f;
    public const float LibrarianFallbackAngleSteps = 360f;
    public const float LibrarianFallbackMagnitudeSteps = 1000f;
    public const int LibrarianDustId = 269;
    public const int DefaultWorldMaxTilesX = 8400;
    public const int DefaultWorldMaxTilesY = 2400;

    public struct CasterAi008State
    {
        public float CenterXPx;
        public float CenterYPx;
        public float VelocityXPx;
        public int Direction;
        public float Ai0;
        public float Ai1;
        public float Ai2;
        public float Ai3;
        public float LocalAi0;
        public float LocalAi1;
        public float LocalAi2;
        public float LocalAi3;
        public float Alpha;
    }

    public struct CasterAi008PlayerRect
    {
        public float Left;
        public float Top;
        public float Width;
        public float Height;
        public float VelocityXPx;
        public float VelocityYPx;
    }

    public struct CasterAi008Context
    {
        public bool TargetValid;
        public float PlayerCenterXPx;
        public float PlayerCenterYPx;
        public float PlayerVelocityXPx;
        public float PlayerVelocityYPx;
        public string? Difficulty;
        public bool JustHitThisTick;
        public bool AnyNpc35RedHat;
        public bool RedHatSkeletronAdjustments;
        public bool GoodWorldAndNpc113;
        public bool HostAiEnabled;
        public Func<int, int, bool>? IsActiveTile;
        public Func<int, int, bool>? IsSolidTile;
        public Func<int, int, bool>? IsLavaTile;
        public Func<int, int, bool>? IsDungeonWallTile;
        public Func<int, int, bool>? IsBookTile;
        public Func<int, int, bool>? InWorldTile;
        public int WorldMaxTilesX;
        public int WorldMaxTilesY;
        public IReadOnlyList<CasterAi008PlayerRect>? TeleportPlayers;
    }

    public sealed class CasterAi008Events
    {
        public bool NetUpdate;
        public bool Teleported;
        public int TeleportSoundCount;
        public int TeleportDustBursts;
        public int CastSoundCount;
        public bool SpawnSummon;
        public string SummonTypeId = string.Empty;
        public float SummonCenterXPx;
        public float SummonCenterYPx;
        public bool SpawnProjectile;
        public int SpawnProjectileId;
        public float SpawnProjectileXPx;
        public float SpawnProjectileYPx;
        public float SpawnProjectileVelocityXPxPerTick;
        public float SpawnProjectileVelocityYPxPerTick;
        public int SpawnProjectileDamage;
        public int SpawnProjectileLifeTicks;

        public void Reset()
        {
            NetUpdate = false;
            Teleported = false;
            TeleportSoundCount = 0;
            TeleportDustBursts = 0;
            CastSoundCount = 0;
            SpawnSummon = false;
            SummonTypeId = string.Empty;
            SummonCenterXPx = 0f;
            SummonCenterYPx = 0f;
            SpawnProjectile = false;
            SpawnProjectileId = 0;
            SpawnProjectileXPx = 0f;
            SpawnProjectileYPx = 0f;
            SpawnProjectileVelocityXPxPerTick = 0f;
            SpawnProjectileVelocityYPxPerTick = 0f;
            SpawnProjectileDamage = 0;
            SpawnProjectileLifeTicks = 0;
        }
    }

    public delegate int CasterAi008NextInt(int minInclusive, int maxExclusive);

    private bool _casterActive;
    private CasterAiKind _casterKind;
    private CasterAi008State _casterState;
    private readonly CasterAi008Events _casterEvents = new();
    private float _casterTickAccumulator;
    private float _casterAnchorZ;
    private bool _casterSkipBasePhysicsThisTick;
    private bool _casterTestDestinationPending;
    private Vector3 _casterTestDestination;
    private bool _casterHitResetPending;
    private bool _casterJustHit;

    public bool IsCaster => _casterActive;
    public CasterAiKind CasterKind => _casterKind;
    public int CasterAttackTimer => (int)_casterState.Ai0;
    public int CasterCastTimer => (int)_casterState.Ai1;
    public bool CasterDestinationPending =>
        _casterTestDestinationPending ||
        (_casterState.Ai2 != 0f && _casterState.Ai3 != 0f);
    public int CasterSummonsSpawned { get; private set; }
    public CasterAi008State CasterSnapshot => _casterState;
    public float CasterCenterXPx => _casterState.CenterXPx;
    public float CasterCenterYPx => _casterState.CenterYPx;
    public int CasterDirection => _casterState.Direction;
    public int CasterPendingTileX => (int)_casterState.Ai2;
    public int CasterPendingTileY => (int)_casterState.Ai3;
    public bool CasterTeleportedThisTick => _casterSkipBasePhysicsThisTick;
    public int CasterTeleportCount { get; private set; }
    public int CasterTeleportSoundCount { get; private set; }
    public int CasterTeleportDustCount { get; private set; }
    public int CasterCastSoundCount { get; private set; }
    public int CasterTicksProcessed { get; private set; }
    public int CasterProjectilesSpawned { get; private set; }
    public int CasterLastProjectileId { get; private set; }
    public float CasterLastProjectileXPx { get; private set; }
    public float CasterLastProjectileYPx { get; private set; }
    public float CasterAlpha => _casterState.Alpha;
    public float CasterLocalAi0 => _casterState.LocalAi0;
    public float CasterLocalAi1 => _casterState.LocalAi1;
    public float CasterLocalAi2 => _casterState.LocalAi2;
    public float CasterLocalAi3 => _casterState.LocalAi3;

    public static int GetAi008HeightPx(CasterAiKind kind) => kind switch
    {
        CasterAiKind.GoblinSorcerer => GoblinSorcererHeightPx,
        CasterAiKind.DesertDjinn => DesertDjinnHeightPx,
        _ => CasterHeightPx,
    };

    public static int GetAi008WidthPx(CasterAiKind kind) =>
        kind == CasterAiKind.DesertDjinn ? DesertDjinnWidthPx : CasterWidthPx;

    public static bool Ai008RequiresDungeonWall(CasterAiKind kind) =>
        kind is CasterAiKind.DarkCaster or CasterAiKind.RaggedCaster or
            CasterAiKind.RaggedCasterOpenCoat or CasterAiKind.Necromancer or
            CasterAiKind.NecromancerArmored or CasterAiKind.DiabolistRed or
            CasterAiKind.DiabolistWhite or CasterAiKind.LibrarianSkeleton;

    public static int CasterTeleportDustId(CasterAiKind kind) => kind switch
    {
        CasterAiKind.DarkCaster => 172,
        CasterAiKind.Tim or CasterAiKind.GoblinSorcerer or CasterAiKind.DesertDjinn => 27,
        CasterAiKind.FireImp => 6,
        CasterAiKind.RuneWizard => 106,
        CasterAiKind.RaggedCaster or CasterAiKind.RaggedCasterOpenCoat => 175,
        CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored => 173,
        CasterAiKind.DiabolistRed or CasterAiKind.DiabolistWhite => 174,
        CasterAiKind.LibrarianSkeleton => LibrarianDustId,
        _ => 6,
    };

    public static float CasterTeleportDustScale(CasterAiKind kind) => kind switch
    {
        CasterAiKind.DarkCaster => 1.5f,
        CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored => 1.4f,
        CasterAiKind.DiabolistRed or CasterAiKind.DiabolistWhite => 1.5f,
        CasterAiKind.RaggedCaster or CasterAiKind.RaggedCasterOpenCoat => 1.5f,
        CasterAiKind.LibrarianSkeleton => 1.5f,
        _ => 2.5f,
    };

    public static int ResolveCasterProjectileDamage(CasterAiKind kind, string? difficulty)
    {
        bool expertPlus = difficulty is "Expert" or "Master" or "Legendary";
        return kind switch
        {
            CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored =>
                expertPlus ? 24 : 30,
            CasterAiKind.RaggedCaster or CasterAiKind.RaggedCasterOpenCoat or
                CasterAiKind.DiabolistRed or CasterAiKind.DiabolistWhite =>
                expertPlus ? 32 : 40,
            CasterAiKind.RuneWizard => RuneWizardProjectileDamage,
            _ => 0,
        };
    }

    public static void ApplyAi008OnHitReset(ref CasterAi008State state,
        CasterAiKind kind, CasterAi008NextInt nextInt)
    {
        switch (kind)
        {
            case CasterAiKind.RuneWizard:
                state.Ai0 = 450f;
                break;
            case CasterAiKind.Necromancer:
            case CasterAiKind.NecromancerArmored:
                if (nextInt(0, 2) == 0)
                    state.Ai0 = 390f;
                break;
            case CasterAiKind.DesertDjinn:
                if (nextInt(0, 3) != 0)
                    state.Ai0 = 181f;
                break;
            default:
                state.Ai0 = 400f;
                break;
        }
        if (kind == CasterAiKind.LibrarianSkeleton)
        {
            state.LocalAi1 = state.LocalAi0 + 250f;
            state.LocalAi2 = LibrarianLocalAi2OnHit;
        }
    }

    public static bool IsCasterAttackTick(int attackTimer) =>
        attackTimer == CasterFirstAttackTick ||
        attackTimer == CasterFirstAttackTick + CasterAttackStep ||
        attackTimer == CasterFirstAttackTick + 2 * CasterAttackStep;

    public static string? CasterSummonAt(CasterAiKind kind, int castTimer) => kind switch
    {
        CasterAiKind.DarkCaster when castTimer == CasterSummonTick => "WaterSphere",
        CasterAiKind.Tim when castTimer == CasterSummonTick => "ChaosBallTim",
        CasterAiKind.FireImp when castTimer == FireImpSummonTick => "BurningSphere",
        CasterAiKind.GoblinSorcerer when castTimer == CasterSummonTick => "ChaosBall",
        _ => null,
    };

    public static bool Ai008InFiringDistance(float shootXPx, float shootYPx,
        float targetXPx, float targetYPx)
    {
        int sx = (int)shootXPx;
        int sy = (int)shootYPx;
        int tx = (int)targetXPx;
        int ty = (int)targetYPx;
        return sx >= tx - (int)CasterFiringHalfWidthPx &&
            sx < tx + (int)CasterFiringHalfWidthPx &&
            sy >= ty - (int)CasterFiringHalfHeightPx &&
            sy < ty + (int)CasterFiringHalfHeightPx;
    }

    public static bool TryFindAi008TeleportSpot(float selfCenterXPx,
        float selfCenterYPx, float targetCenterXPx, float targetCenterYPx,
        CasterAiKind kind, bool anyNpc35,
        IReadOnlyList<CasterAi008PlayerRect>? players,
        Func<int, int, bool> isActiveTile, Func<int, int, bool> isSolidTile,
        Func<int, int, bool> isLavaTile, Func<int, int, bool> isDungeonWallTile,
        CasterAi008NextInt nextInt, out int destinationTileX,
        out int destinationTileY)
    {
        destinationTileX = 0;
        destinationTileY = 0;
        int selfTileX = (int)selfCenterXPx / 16;
        int selfTileY = (int)selfCenterYPx / 16;
        int targetTileX = (int)targetCenterXPx / 16;
        int targetTileY = (int)targetCenterYPx / 16;
        // Vanilla aborts immediately when the caster is more than 2000 px
        // (Manhattan, tile-aligned) away from the target.
        if (Math.Abs(selfTileX * 16 - targetTileX * 16) +
            Math.Abs(selfTileY * 16 - targetTileY * 16) > 2000)
            return false;
        bool found = false;
        int attempts = 0;
        while (!found && attempts < CasterTeleportMaxAttempts)
        {
            attempts++;
            int tileX = nextInt(targetTileX - CasterTeleportSearchRange,
                targetTileX + CasterTeleportSearchRange + 1);
            int startY = nextInt(targetTileY - CasterTeleportSearchRange,
                targetTileY + CasterTeleportSearchRange + 1);
            for (int tileY = startY;
                 tileY < targetTileY + CasterTeleportSearchRange; tileY++)
            {
                bool nearSelf = tileY >= selfTileY - 1 && tileY <= selfTileY + 1 &&
                    tileX >= selfTileX - 1 && tileX <= selfTileX + 1;
                if (nearSelf || !isActiveTile(tileX, tileY))
                    continue;
                bool valid = true;
                if (Ai008RequiresDungeonWall(kind) &&
                    !isDungeonWallTile(tileX, tileY - 1))
                {
                    if (!anyNpc35)
                        valid = false;
                }
                else if (isLavaTile(tileX, tileY - 1))
                {
                    valid = false;
                }
                if (!valid || !isSolidTile(tileX, tileY))
                    continue;
                bool solidAbove = false;
                for (int yy = tileY - 4; yy <= tileY - 1 && !solidAbove; yy++)
                {
                    for (int xx = tileX - 1; xx <= tileX + 1; xx++)
                    {
                        if (isSolidTile(xx, yy))
                        {
                            solidAbove = true;
                            break;
                        }
                    }
                }
                if (solidAbove)
                    continue;
                float rectLeft = tileX * 16f - CasterTeleportTelefragTiles * 16f;
                float rectTop = tileY * 16f - CasterTeleportTelefragTiles * 16f;
                float rectRight = tileX * 16f + 16f +
                    CasterTeleportTelefragTiles * 16f;
                float rectBottom = tileY * 16f + 16f +
                    CasterTeleportTelefragTiles * 16f;
                if (players != null)
                {
                    foreach (CasterAi008PlayerRect player in players)
                    {
                        float pLeft = player.Left;
                        float pTop = player.Top;
                        float pRight = pLeft + player.Width;
                        float pBottom = pTop + player.Height;
                        int modX = (int)(player.VelocityXPx * 20f);
                        int modY = (int)(player.VelocityYPx * 20f);
                        float uLeft = MathF.Min(pLeft, pLeft + modX);
                        float uTop = MathF.Min(pTop, pTop + modY);
                        float uRight = MathF.Max(pRight, pRight + modX);
                        float uBottom = MathF.Max(pBottom, pBottom + modY);
                        if (uLeft < rectRight && uRight > rectLeft &&
                            uTop < rectBottom && uBottom > rectTop)
                        {
                            valid = false;
                            break;
                        }
                    }
                }
                if (valid)
                {
                    destinationTileX = tileX;
                    destinationTileY = tileY;
                    found = true;
                }
                break;
            }
        }
        return found;
    }

    private static bool PlayerRectHitsBox(float boxLeft, float boxTop,
        float boxRight, float boxBottom,
        IReadOnlyList<CasterAi008PlayerRect>? players)
    {
        if (players == null) return false;
        foreach (CasterAi008PlayerRect player in players)
        {
            float pLeft = player.Left;
            float pTop = player.Top;
            float pRight = pLeft + player.Width;
            float pBottom = pTop + player.Height;
            int modX = (int)(player.VelocityXPx * 20f);
            int modY = (int)(player.VelocityYPx * 20f);
            float uLeft = MathF.Min(pLeft, pLeft + modX);
            float uTop = MathF.Min(pTop, pTop + modY);
            float uRight = MathF.Max(pRight, pRight + modX);
            float uBottom = MathF.Max(pBottom, pBottom + modY);
            if (uLeft < boxRight && uRight > boxLeft &&
                uTop < boxBottom && uBottom > boxTop)
                return true;
        }
        return false;
    }

    /// <summary>Vanilla AI_FindNearbyBook (NPC.cs 52511-52560): row-major scan
    /// clamped to world bounds; collects active Books tiles (TileID 50) and
    /// returns one chosen by Main.rand.Next(count).</summary>
    public static bool TryFindAi008NearbyBook(int searchTileX, int searchTileY,
        int searchWidth, int searchHeight, int worldMaxTilesX,
        int worldMaxTilesY, Func<int, int, bool> isBookTile,
        CasterAi008NextInt nextInt, out int bookTileX, out int bookTileY)
    {
        bookTileX = 0;
        bookTileY = 0;
        int maxX = worldMaxTilesX > 0 ? worldMaxTilesX : DefaultWorldMaxTilesX;
        int maxY = worldMaxTilesY > 0 ? worldMaxTilesY : DefaultWorldMaxTilesY;
        int minX = Math.Max(0, searchTileX);
        int endX = Math.Min(searchTileX + searchWidth, maxX);
        int minY = Math.Max(0, searchTileY);
        int endY = Math.Min(searchTileY + searchHeight, maxY);
        Span<(int X, int Y)> books = stackalloc (int, int)[LibrarianBookMaxNearby];
        int count = 0;
        for (int y = minY; y < endY && count < LibrarianBookMaxNearby; y++)
        {
            for (int x = minX; x < endX; x++)
            {
                if (!isBookTile(x, y)) continue;
                books[count++] = (x, y);
                if (count >= LibrarianBookMaxNearby) break;
            }
        }
        if (count == 0) return false;
        int pick = nextInt(0, count);
        if (pick < 0 || pick >= count) pick = 0;
        bookTileX = books[pick].X;
        bookTileY = books[pick].Y;
        return true;
    }

    private static bool TrySearchWallForBook(int x, int startY, bool downwards,
        int worldMaxTilesY, Func<int, int, bool> isActiveTile,
        Func<int, int, bool> isSolidTile, Func<int, int, bool> isBookTile,
        IReadOnlyList<CasterAi008PlayerRect>? players, out int bookX,
        out int bookY, out bool outOfBounds)
    {
        bookX = 0;
        bookY = 0;
        outOfBounds = false;
        int maxY = worldMaxTilesY > 0 ? worldMaxTilesY : DefaultWorldMaxTilesY;
        int step = downwards ? 1 : -1;
        int y = startY;
        while (true)
        {
            y += step;
            if (y < 0 || y >= maxY)
            {
                outOfBounds = true;
                return false;
            }
            bool active = isActiveTile(x, y);
            if (!active || !isBookTile(x, y))
            {
                // do/while condition: loop while tile is inactive or non-solid
                if (!active || !isSolidTile(x, y)) continue;
                return false;
            }
            float left = x * 16f - LibrarianBookHitboxInflatePx;
            float top = y * 16f - LibrarianBookHitboxInflatePx;
            float right = x * 16f + 16f + LibrarianBookHitboxInflatePx;
            float bottom = y * 16f + 16f + LibrarianBookHitboxInflatePx;
            if (PlayerRectHitsBox(left, top, right, bottom, players))
                return false;
            bookX = x;
            bookY = y;
            return true;
        }
    }

    /// <summary>Vanilla AI_AttemptToFindTeleportSpotNearBooks (NPC.cs
    /// 16254-16420). Returns the final teleport tile (book tile shifted by
    /// -stepX on X and +1 on Y) after walking along dungeon walls to find an
    /// active Books tile whose ±80 px box does not intersect any player.</summary>
    public static bool TryFindAi008TeleportSpotNearBooks(
        float selfCenterXPx, float selfCenterYPx, float targetCenterXPx,
        float targetCenterYPx, int maxRangeInTiles, int worldMaxTilesX,
        int worldMaxTilesY, IReadOnlyList<CasterAi008PlayerRect>? players,
        Func<int, int, bool> isActiveTile, Func<int, int, bool> isSolidTile,
        Func<int, int, bool> isDungeonWallTile, Func<int, int, bool> isBookTile,
        Func<int, int, bool> inWorldTile, CasterAi008NextInt nextInt,
        out int destinationTileX, out int destinationTileY)
    {
        destinationTileX = 0;
        destinationTileY = 0;
        int selfTileX = (int)selfCenterXPx / 16;
        int selfTileY = (int)selfCenterYPx / 16;
        int targetTileX = (int)targetCenterXPx / 16;
        int targetTileY = (int)targetCenterYPx / 16;
        int ddx = selfTileX - targetTileX;
        int ddy = selfTileY - targetTileY;
        if (Math.Sqrt(ddx * ddx + ddy * ddy) >
            LibrarianTeleportMaxDistanceTiles)
            return false;
        int maxXWorld = worldMaxTilesX > 0 ? worldMaxTilesX : DefaultWorldMaxTilesX;
        int maxYWorld = worldMaxTilesY > 0 ? worldMaxTilesY : DefaultWorldMaxTilesY;
        int stepX = nextInt(0, 2) * 2 - 1;
        for (int attempt = 0; attempt < LibrarianTeleportBookAttempts; attempt++)
        {
            int tileX = nextInt(targetTileX - maxRangeInTiles,
                targetTileX + maxRangeInTiles + 1);
            int tileY = nextInt(targetTileY - maxRangeInTiles,
                targetTileY + maxRangeInTiles + 1);
            if (!inWorldTile(tileX, tileY))
                return false;
            if (!isDungeonWallTile(tileX, tileY) ||
                isActiveTile(tileX, tileY))
                continue;

            stepX *= -1;
            bool outOfBounds = false;
            int minX = Math.Max(0, targetTileX - maxRangeInTiles);
            int maxX = Math.Min(maxXWorld - 1, targetTileX + maxRangeInTiles);
            bool foundWall = false;
            while (true)
            {
                tileX += stepX;
                if (tileX < minX || tileX > maxX)
                {
                    outOfBounds = true;
                    break;
                }
                if (isActiveTile(tileX, tileY) && isSolidTile(tileX, tileY))
                {
                    foundWall = true;
                    break;
                }
            }
            if (outOfBounds || !foundWall)
                continue;
            tileX -= stepX;
            int searchY = tileY;
            while (TrySearchWallForBook(tileX, searchY, true, maxYWorld,
                isActiveTile, isSolidTile, isBookTile, players,
                out int bookX, out int bookY, out outOfBounds))
            {
                if (Math.Abs(bookX - selfTileX) <= 1 &&
                    Math.Abs(bookY - selfTileY) <= 1)
                {
                    searchY = bookY;
                    continue;
                }
                destinationTileX = bookX - stepX;
                destinationTileY = bookY + 1;
                return true;
            }
            if (outOfBounds)
                continue;
            searchY = tileY;
            while (TrySearchWallForBook(tileX, searchY, false, maxYWorld,
                isActiveTile, isSolidTile, isBookTile, players,
                out int bookX, out int bookY, out outOfBounds))
            {
                if (Math.Abs(bookX - selfTileX) <= 1 &&
                    Math.Abs(bookY - selfTileY) <= 1)
                {
                    searchY = bookY;
                    continue;
                }
                destinationTileX = bookX - stepX;
                destinationTileY = bookY + 1;
                return true;
            }
        }
        return false;
    }

    /// <summary>One fixed 60 Hz AI_008 caster tick (pure).</summary>
    public static CasterAi008State StepAi008State(CasterAi008State state,
        CasterAiKind kind, in CasterAi008Context ctx,
        CasterAi008NextInt nextInt, CasterAi008Events events)
    {
        events.Reset();
        bool flag4 = ctx.RedHatSkeletronAdjustments;
        if (kind == CasterAiKind.DarkCaster && ctx.AnyNpc35RedHat)
        {
            state.LocalAi3 = 1f;
            flag4 = true;
        }

        if (ctx.TargetValid)
            state.Direction = ctx.PlayerCenterXPx < state.CenterXPx ? -1 : 1;

        state.VelocityXPx *= CasterVelocityDamp;
        if (state.VelocityXPx > -CasterStopThresholdPxPerTick &&
            state.VelocityXPx < CasterStopThresholdPxPerTick)
            state.VelocityXPx = 0f;

        if (state.Ai0 == 0f)
        {
            state.Ai0 = CasterDefaultTicket;
            if (kind == CasterAiKind.LibrarianSkeleton)
                state.LocalAi1 = LibrarianLocalAi1OnSpawn;
        }

        if (kind == CasterAiKind.RuneWizard)
        {
            if (state.Alpha < 255f)
                state.Alpha += 1f;
            if (ctx.JustHitThisTick)
                state.Alpha = 0f;
        }

        if (state.Ai2 != 0f && state.Ai3 != 0f)
        {
            events.TeleportSoundCount += 2;
            events.TeleportDustBursts += 2;
            events.Teleported = true;
            if (kind == CasterAiKind.RuneWizard)
                state.Alpha = 255f;
            state.CenterXPx = state.Ai2 * 16f + 8f;
            state.CenterYPx = state.Ai3 * 16f - GetAi008HeightPx(kind) * 0.5f;
            state.VelocityXPx = 0f;
            state.Ai2 = 0f;
            state.Ai3 = 0f;
        }

        state.Ai0 += 1f;
        if (kind == CasterAiKind.LibrarianSkeleton)
        {
            state.LocalAi0 += 1f;
            if (state.LocalAi2 > 0f)
                state.LocalAi2 -= 1f;
            if (state.LocalAi3 == 0f && state.LocalAi0 > 1f)
                state.LocalAi3 = state.Direction;
        }

        bool flag5 = Ai008InFiringDistance(state.CenterXPx, state.CenterYPx,
            ctx.PlayerCenterXPx, ctx.PlayerCenterYPx);
        if (kind == CasterAiKind.GoblinSorcerer)
            flag5 = true;

        if (kind is CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored)
        {
            if (flag5 && (state.Ai0 == NecromancerFirstAttackTick ||
                state.Ai0 == 150f || state.Ai0 == 200f ||
                state.Ai0 == 250f || state.Ai0 == NecromancerLastAttackTick))
            {
                state.Ai1 = CasterCastWindupTicks;
                events.NetUpdate = true;
            }
            if (state.Ai0 >= NecromancerTeleportClampTick)
                state.Ai0 = NecromancerTeleportClampTo;
        }
        else if (kind == CasterAiKind.RuneWizard)
        {
            if (flag5 && (state.Ai0 == RuneWizardCastFirstTick ||
                state.Ai0 == 150f || state.Ai0 == 225f ||
                state.Ai0 == 300f || state.Ai0 == 375f || state.Ai0 == 450f))
            {
                state.Ai1 = CasterCastWindupTicks;
                events.NetUpdate = true;
            }
        }
        else if (kind == CasterAiKind.DesertDjinn)
        {
            if (flag5 && state.Ai0 == DesertDjinnCastTick)
            {
                state.Ai1 = DesertDjinnCastWindup;
                events.NetUpdate = true;
            }
        }
        else if (kind is CasterAiKind.RaggedCaster or CasterAiKind.RaggedCasterOpenCoat)
        {
            if (flag5 && (state.Ai0 == 100f || state.Ai0 == 120f ||
                state.Ai0 == 140f || state.Ai0 == 200f ||
                state.Ai0 == 220f || state.Ai0 == 240f ||
                state.Ai0 == 300f || state.Ai0 == 320f || state.Ai0 == 340f))
            {
                state.Ai1 = CasterCastWindupTicks;
                events.NetUpdate = true;
            }
            if (state.Ai0 >= RaggedCasterTeleportClampTick)
                state.Ai0 = RaggedCasterTeleportClampTo;
        }
        else
        {
            if (kind == CasterAiKind.FireImp && ctx.GoodWorldAndNpc113)
            {
                state.Ai0 += 1f;
                if (state.Ai0 % 2f == 1f)
                    state.Ai0 -= 1f;
            }
            if (flag4)
            {
                state.Ai0 += 1f;
                if (state.Ai0 % 2f == 1f)
                    state.Ai0 -= 1f;
            }
            if (flag5 && (state.Ai0 == 100f || state.Ai0 == 200f ||
                state.Ai0 == 300f))
            {
                state.Ai1 = CasterCastWindupTicks;
                events.NetUpdate = true;
            }
        }

        if (kind is CasterAiKind.DiabolistRed or CasterAiKind.DiabolistWhite &&
            state.Ai0 > DiabolistTeleportOverTick)
            state.Ai0 = CasterTeleportTick;
        if (kind == CasterAiKind.DesertDjinn &&
            state.Ai0 >= DesertDjinnTeleportClampTick)
            state.Ai0 = CasterTeleportTick;

        if (state.Ai0 >= CasterTeleportTick && ctx.HostAiEnabled)
        {
            state.Ai0 = CasterTeleportResetTicket;
            int delay = kind == CasterAiKind.FireImp
                ? FireImpTeleportRange : CasterTeleportDelayTicks;
            bool found = false;
            int destX = 0;
            int destY = 0;
            if (kind == CasterAiKind.LibrarianSkeleton &&
                ctx.IsActiveTile != null && ctx.IsSolidTile != null &&
                ctx.IsDungeonWallTile != null && ctx.IsBookTile != null &&
                ctx.InWorldTile != null)
            {
                found = TryFindAi008TeleportSpotNearBooks(
                    state.CenterXPx, state.CenterYPx,
                    ctx.PlayerCenterXPx, ctx.PlayerCenterYPx,
                    LibrarianTeleportBookRange,
                    ctx.WorldMaxTilesX > 0 ? ctx.WorldMaxTilesX : DefaultWorldMaxTilesX,
                    ctx.WorldMaxTilesY > 0 ? ctx.WorldMaxTilesY : DefaultWorldMaxTilesY,
                    ctx.TeleportPlayers, ctx.IsActiveTile, ctx.IsSolidTile,
                    ctx.IsDungeonWallTile, ctx.IsBookTile, ctx.InWorldTile,
                    nextInt, out destX, out destY);
            }
            if (!found && ctx.IsActiveTile != null && ctx.IsSolidTile != null &&
                ctx.IsLavaTile != null && ctx.IsDungeonWallTile != null)
            {
                found = TryFindAi008TeleportSpot(
                    state.CenterXPx, state.CenterYPx,
                    ctx.PlayerCenterXPx, ctx.PlayerCenterYPx, kind,
                    ctx.AnyNpc35RedHat || ctx.RedHatSkeletronAdjustments,
                    ctx.TeleportPlayers, ctx.IsActiveTile, ctx.IsSolidTile,
                    ctx.IsLavaTile, ctx.IsDungeonWallTile, nextInt,
                    out destX, out destY);
            }
            if (found)
            {
                state.Ai1 = delay;
                state.Ai2 = destX;
                state.Ai3 = destY;
            }
            events.NetUpdate = true;
            if (kind == CasterAiKind.LibrarianSkeleton)
            {
                state.LocalAi0 = 0f;
                state.LocalAi1 = LibrarianLocalAi1OnTeleport;
                state.LocalAi3 = 0f;
            }
        }

        if (state.Ai1 > 0f)
        {
            state.Ai1 -= 1f;
            if (kind == CasterAiKind.DesertDjinn)
            {
                if (state.Ai1 % DesertDjinnWaveStep == 0f &&
                    state.Ai1 / DesertDjinnWaveStep < DesertDjinnWaveCount)
                {
                    events.CastSoundCount++;
                    if (ctx.HostAiEnabled &&
                        ctx.IsActiveTile != null && ctx.IsSolidTile != null &&
                        ctx.IsLavaTile != null)
                    {
                        TryPlanDesertDjinnCurse(ref state, in ctx, nextInt, events);
                    }
                }
            }
            else if (kind == CasterAiKind.FireImp)
            {
                if (state.Ai1 == FireImpSummonTick)
                {
                    events.CastSoundCount++;
                    if (ctx.HostAiEnabled)
                    {
                        events.SpawnSummon = true;
                        events.SummonTypeId = "BurningSphere";
                        events.SummonCenterXPx = state.CenterXPx +
                            state.Direction * FireImpSummonHorizontalOffsetPx;
                        events.SummonCenterYPx = state.CenterYPx -
                            GetAi008HeightPx(kind) * 0.5f + 20f - 8f;
                    }
                }
            }
            else if (state.Ai1 == CasterSummonTick)
            {
                if (kind == CasterAiKind.RuneWizard)
                {
                    if (ctx.HostAiEnabled)
                        PlanRuneWizardBlast(ref state, in ctx, nextInt, events);
                }
                else
                {
                    events.CastSoundCount++;
                    if (ctx.HostAiEnabled)
                    {
                        if (kind is CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored or
                            CasterAiKind.RaggedCaster or CasterAiKind.RaggedCasterOpenCoat or
                            CasterAiKind.DiabolistRed or CasterAiKind.DiabolistWhite)
                        {
                            PlanDungeonCasterBolt(ref state, kind, in ctx, nextInt, events);
                        }
                        else if (kind == CasterAiKind.LibrarianSkeleton)
                        {
                            PlanLibrarianBook(ref state, in ctx, nextInt, events);
                        }
                        else if (kind == CasterAiKind.GoblinSorcerer)
                        {
                            events.SpawnSummon = true;
                            events.SummonTypeId = "ChaosBall";
                            events.SummonCenterXPx = state.CenterXPx;
                            events.SummonCenterYPx = state.CenterYPx -
                                GetAi008HeightPx(kind) * 0.5f - 16f;
                        }
                        else if (kind == CasterAiKind.DarkCaster)
                        {
                            events.SpawnSummon = true;
                            events.SummonTypeId = "WaterSphere";
                            events.SummonCenterXPx = state.CenterXPx;
                            events.SummonCenterYPx = state.CenterYPx -
                                SummonCenterUpPx;
                        }
                        else if (kind == CasterAiKind.Tim)
                        {
                            events.SpawnSummon = true;
                            events.SummonTypeId = "ChaosBallTim";
                            events.SummonCenterXPx = state.CenterXPx;
                            events.SummonCenterYPx = state.CenterYPx -
                                SummonCenterUpPx;
                        }
                    }
                }
            }
        }
        return state;
    }

    private static void PlanRuneWizardBlast(ref CasterAi008State state,
        in CasterAi008Context ctx, CasterAi008NextInt nextInt,
        CasterAi008Events events)
    {
        // Vanilla type 172: spawn at base center, aim at player center with
        // +/-10 px jitter, speed 10 px/tick, damage 40, timeLeft 300.
        float dx = ctx.PlayerCenterXPx - state.CenterXPx + nextInt(-10, 11);
        float dy = ctx.PlayerCenterYPx - state.CenterYPx + nextInt(-10, 11);
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float scale = len > 0f ? RuneWizardProjectileSpeedPxPerTick / len : 0f;
        state.LocalAi0 = 0f;
        events.SpawnProjectile = true;
        events.SpawnProjectileId = 129;
        events.SpawnProjectileXPx = state.CenterXPx;
        events.SpawnProjectileYPx = state.CenterYPx;
        events.SpawnProjectileVelocityXPxPerTick = dx * scale;
        events.SpawnProjectileVelocityYPxPerTick = dy * scale;
        events.SpawnProjectileDamage = RuneWizardProjectileDamage;
        events.SpawnProjectileLifeTicks = RuneWizardProjectileLifeTicks;
    }

    private static void PlanDungeonCasterBolt(ref CasterAi008State state,
        CasterAiKind kind, in CasterAi008Context ctx,
        CasterAi008NextInt nextInt, CasterAi008Events events)
    {
        // Vanilla 281-286: spawn at (position.X + width/2, position.Y) i.e.
        // top-center in our center-origin state. 283/284 add +/-30 jitter and
        // subtract player velocity * 10 px; the rest aim straight at center.
        float spawnX = state.CenterXPx;
        float spawnY = state.CenterYPx - GetAi008HeightPx(kind) * 0.5f;
        float dx = ctx.PlayerCenterXPx - spawnX;
        float dy = ctx.PlayerCenterYPx - spawnY;
        float speed;
        int projectileId;
        int lifeTicks;
        if (kind is CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored)
        {
            dx += nextInt(-NecromancerAimJitterPx, NecromancerAimJitterPx + 1);
            dy += nextInt(-NecromancerAimJitterPx, NecromancerAimJitterPx + 1);
            dx -= ctx.PlayerVelocityXPx * NecromancerPlayerVelocityLeadTicks;
            dy -= ctx.PlayerVelocityYPx * NecromancerPlayerVelocityLeadTicks;
            speed = NecromancerProjectileSpeedPxPerTick;
            projectileId = 290;
            lifeTicks = ShadowBeamProjectileLifeTicks;
        }
        else if (kind is CasterAiKind.RaggedCaster or CasterAiKind.RaggedCasterOpenCoat)
        {
            speed = RaggedCasterProjectileSpeedPxPerTick;
            projectileId = 293;
            lifeTicks = LostSoulProjectileLifeTicks;
        }
        else
        {
            speed = DiabolistProjectileSpeedPxPerTick;
            projectileId = 291;
            lifeTicks = InfernoBoltProjectileLifeTicks;
        }
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float scale = len > 0f ? speed / len : 0f;
        state.LocalAi0 = 0f;
        events.SpawnProjectile = true;
        events.SpawnProjectileId = projectileId;
        events.SpawnProjectileXPx = spawnX;
        events.SpawnProjectileYPx = spawnY;
        events.SpawnProjectileVelocityXPxPerTick = dx * scale;
        events.SpawnProjectileVelocityYPxPerTick = dy * scale;
        events.SpawnProjectileDamage = ResolveCasterProjectileDamage(kind, ctx.Difficulty);
        events.SpawnProjectileLifeTicks = lifeTicks;
    }

    private static void TryPlanDesertDjinnCurse(ref CasterAi008State state,
        in CasterAi008Context ctx, CasterAi008NextInt nextInt,
        CasterAi008Events events)
    {
        // Vanilla type 533: skip entirely when farther than 2000 px from the
        // player; otherwise up to 50 random tiles in a +/-6 tile box around the
        // player, excluding the player's own tile and the 6-tile box around the
        // caster, non-active, non-lava, no solid tiles within +/-2 tiles.
        float ddx = ctx.PlayerCenterXPx - state.CenterXPx;
        float ddy = ctx.PlayerCenterYPx - state.CenterYPx;
        if (ddx * ddx + ddy * ddy > DesertDjinnMaxDistancePx * DesertDjinnMaxDistancePx)
            return;
        int selfTileX = (int)state.CenterXPx / 16;
        int selfTileY = (int)state.CenterYPx / 16;
        int targetTileX = (int)ctx.PlayerCenterXPx / 16;
        int targetTileY = (int)ctx.PlayerCenterYPx / 16;
        var isActive = ctx.IsActiveTile!;
        var isSolid = ctx.IsSolidTile!;
        var isLava = ctx.IsLavaTile!;
        for (int attempt = 0; attempt < DesertDjinnMaxAttempts; attempt++)
        {
            int tx = nextInt(targetTileX - DesertDjinnSearchRange,
                targetTileX + DesertDjinnSearchRange + 1);
            int ty = nextInt(targetTileY - DesertDjinnSearchRange,
                targetTileY + DesertDjinnSearchRange + 1);
            bool outsidePlayerTile = ty < targetTileY || ty > targetTileY ||
                tx < targetTileX || tx > targetTileX;
            bool outsideSelfBox = ty < selfTileY - DesertDjinnSearchRange ||
                ty > selfTileY + DesertDjinnSearchRange ||
                tx < selfTileX - DesertDjinnSearchRange ||
                tx > selfTileX + DesertDjinnSearchRange;
            if (!outsidePlayerTile || !outsideSelfBox)
                continue;
            if (isActive(tx, ty))
                continue;
            if (isLava(tx, ty))
                continue;
            bool solidNear = false;
            for (int yy = ty - DesertDjinnSolidCheckRadius;
                 yy <= ty + DesertDjinnSolidCheckRadius && !solidNear; yy++)
            {
                for (int xx = tx - DesertDjinnSolidCheckRadius;
                     xx <= tx + DesertDjinnSolidCheckRadius; xx++)
                {
                    if (isSolid(xx, yy))
                    {
                        solidNear = true;
                        break;
                    }
                }
            }
            if (solidNear)
                continue;
            events.SpawnProjectile = true;
            events.SpawnProjectileId = 596;
            events.SpawnProjectileXPx = tx * 16f + 8f;
            events.SpawnProjectileYPx = ty * 16f + 8f;
            events.SpawnProjectileVelocityXPxPerTick = 0f;
            events.SpawnProjectileVelocityYPxPerTick = 0f;
            events.SpawnProjectileDamage = 0;
            events.SpawnProjectileLifeTicks = DesertDjinnProjectileLifeTicks;
            return;
        }
    }

    private static void PlanLibrarianBook(ref CasterAi008State state,
        in CasterAi008Context ctx, CasterAi008NextInt nextInt,
        CasterAi008Events events)
    {
        // Vanilla type 693: search (centerTileX-10, centerTileY-20) 20x30 for
        // an active Books tile (TileID 50), spawn at its tile center; otherwise
        // spawn at center + Main.rand.NextVector2Circular(30, 15).
        int searchX = (int)state.CenterXPx / 16 - LibrarianBookScanXOffset;
        int searchY = (int)state.CenterYPx / 16 - LibrarianBookScanYOffset;
        bool foundBook = false;
        int bookX = 0;
        int bookY = 0;
        if (ctx.IsBookTile != null)
        {
            int maxX = ctx.WorldMaxTilesX > 0
                ? ctx.WorldMaxTilesX : DefaultWorldMaxTilesX;
            int maxY = ctx.WorldMaxTilesY > 0
                ? ctx.WorldMaxTilesY : DefaultWorldMaxTilesY;
            foundBook = TryFindAi008NearbyBook(searchX, searchY,
                LibrarianBookScanWidth, LibrarianBookScanHeight, maxX, maxY,
                ctx.IsBookTile, nextInt, out bookX, out bookY);
        }
        float spawnX;
        float spawnY;
        if (foundBook)
        {
            spawnX = bookX * 16f + 8f;
            spawnY = bookY * 16f + 8f;
        }
        else
        {
            // Deterministic stand-in for Main.rand.NextVector2Circular using
            // nextInt steps: uniform angle in [0,360) and radius fraction in
            // [0,1] on an ellipse 30x15 px.
            int angleSteps = nextInt(0, (int)LibrarianFallbackAngleSteps);
            int magnitudeSteps = nextInt(0,
                (int)LibrarianFallbackMagnitudeSteps + 1);
            float angle = angleSteps * (MathF.PI / 180f);
            float magnitude = magnitudeSteps / LibrarianFallbackMagnitudeSteps;
            spawnX = state.CenterXPx +
                MathF.Cos(angle) * LibrarianFallbackRadiusXPx * magnitude;
            spawnY = state.CenterYPx +
                MathF.Sin(angle) * LibrarianFallbackRadiusYPx * magnitude;
        }
        events.SpawnProjectile = true;
        events.SpawnProjectileId = LibrarianBookProjectileId;
        events.SpawnProjectileXPx = spawnX;
        events.SpawnProjectileYPx = spawnY;
        events.SpawnProjectileVelocityXPxPerTick = 0f;
        events.SpawnProjectileVelocityYPxPerTick = 0f;
        events.SpawnProjectileDamage = LibrarianBookProjectileDamage;
        events.SpawnProjectileLifeTicks = LibrarianBookProjectileLifeTicks;
    }

    private void ConfigureCaster()
    {
        _casterActive = true;
        _casterKind = TypeId switch
        {
            "DarkCaster" => CasterAiKind.DarkCaster,
            "Tim" => CasterAiKind.Tim,
            "FireImp" => CasterAiKind.FireImp,
            "GoblinSorcerer" => CasterAiKind.GoblinSorcerer,
            "RuneWizard" => CasterAiKind.RuneWizard,
            "RaggedCaster" => CasterAiKind.RaggedCaster,
            "RaggedCasterOpenCoat" => CasterAiKind.RaggedCasterOpenCoat,
            "Necromancer" => CasterAiKind.Necromancer,
            "NecromancerArmored" => CasterAiKind.NecromancerArmored,
            "DiabolistRed" => CasterAiKind.DiabolistRed,
            "DiabolistWhite" => CasterAiKind.DiabolistWhite,
            "DesertDjinn" => CasterAiKind.DesertDjinn,
            "LibrarianSkeleton" => CasterAiKind.LibrarianSkeleton,
            _ => CasterAiKind.None,
        };
        _casterState = default;
        _casterState.Direction = 1;
        _casterAnchorZ = GlobalPosition.Z;
        _casterTickAccumulator = 0f;
        _casterSkipBasePhysicsThisTick = false;
        _casterTestDestinationPending = false;
        _casterTestDestination = Vector3.Zero;
        _casterHitResetPending = false;
        _casterJustHit = false;
        ResetCasterTelemetry();
        ApplyCasterVisualAlpha();
        IsFlying = false;
        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
    }

    private void ResetCasterTelemetry()
    {
        CasterSummonsSpawned = 0;
        CasterTeleportCount = 0;
        CasterTeleportSoundCount = 0;
        CasterTeleportDustCount = 0;
        CasterCastSoundCount = 0;
        CasterTicksProcessed = 0;
        CasterProjectilesSpawned = 0;
        CasterLastProjectileId = 0;
        CasterLastProjectileXPx = 0f;
        CasterLastProjectileYPx = 0f;
    }

    private void TickCaster(float dt)
    {
        _casterSkipBasePhysicsThisTick = false;
        if (!_casterActive || IsDead || dt <= 0f) return;
        AggroTarget aggroTarget = ResolveAggroTarget(isBoss: false, hasOldTarget: true);
        if (!aggroTarget.Found) return;
        _casterTickAccumulator += dt * 60f;
        int steps = (int)_casterTickAccumulator;
        if (steps <= 0) return;
        _casterTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        Vector3 targetVel = aggroTarget.LocalPlayer != null
            ? aggroTarget.LocalPlayer.Velocity
            : Vector3.Zero;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepCasterTick(aggroTarget.Position, targetVel, aggroTarget.LocalPlayer);
        }
        if (_casterEvents.Teleported)
            _casterSkipBasePhysicsThisTick = true;
        if (!_casterSkipBasePhysicsThisTick)
        {
            Velocity = new Vector3(
                _casterState.VelocityXPx * CasterPixel * 60f,
                Velocity.Y, 0f);
        }
    }

    private void StepCasterTick(Player target) =>
        StepCasterTick(target.GlobalPosition, target.Velocity, target);

    private void StepCasterTick(Vector3 targetPos, Vector3 targetVelocity, Player? target)
    {
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        using var tool = terrain?.GetVoxelTool();
        int cellZ = 0;
        if (terrain != null)
            cellZ = Mathf.FloorToInt(terrain.ToLocal(GlobalPosition).Z);

        if (_casterTestDestinationPending)
        {
            GlobalPosition = _casterTestDestination;
            Velocity = Vector3.Zero;
            _casterTestDestinationPending = false;
        }

        _casterState.CenterXPx = GlobalPosition.X / CasterPixel;
        _casterState.CenterYPx = -GlobalPosition.Y / CasterPixel;

        Vector3 targetCenterWorld = targetPos + Vector3.Up * 0.85f;
        float playerXPx = targetCenterWorld.X / CasterPixel;
        float playerYPx = -targetCenterWorld.Y / CasterPixel;
        float playerVelXPx = targetVelocity.X / (CasterPixel * 60f);
        float playerVelYPx = -targetVelocity.Y / (CasterPixel * 60f);
        var teleportPlayers = new List<CasterAi008PlayerRect>(1)
        {
            new()
            {
                Left = playerXPx - 10f,
                Top = playerYPx - 21f,
                Width = 20f,
                Height = 42f,
                VelocityXPx = playerVelXPx,
                VelocityYPx = playerVelYPx,
            },
        };

        bool anyNpc35RedHat = false;
        bool redHatAdjustments = false;
        if (GetTree() != null)
        {
            foreach (Node node in GetTree().GetNodesInGroup("boss"))
            {
                if (node is not entities.bosses.Boss boss ||
                    !GodotObject.IsInstanceValid(boss) || boss.IsQueuedForDeletion() ||
                    boss.IsDead)
                    continue;
                if (boss.TypeId == "Skeletron" && boss.RedHatSkeletronMode)
                {
                    anyNpc35RedHat = true;
                    redHatAdjustments = true;
                }
            }
        }
        bool goodWorldAndNpc113 = false;
        if (WorldPlan.GetGoodWorld && GetTree() != null)
        {
            foreach (string group in new[] { "boss", "enemy" })
            {
                foreach (Node node in GetTree().GetNodesInGroup(group))
                {
                    if (node is Entity entity && GodotObject.IsInstanceValid(entity) &&
                        !entity.IsQueuedForDeletion() && !entity.IsDead &&
                        entity.TypeId == "WallOfFlesh")
                    {
                        goodWorldAndNpc113 = true;
                        break;
                    }
                }
                if (goodWorldAndNpc113) break;
            }
        }

        bool dungeonWall = Player != null &&
            Player.GetActiveBiomes().Contains("Dungeon");
        bool solidCell(int tileX, int tileY)
        {
            if (tool == null) return false;
            return Blocks.IsFullSolidModel((int)tool.GetVoxel(
                new Vector3I(tileX, -tileY - 1, cellZ)));
        }
        bool activeCell(int tileX, int tileY)
        {
            if (tool == null) return false;
            return (int)tool.GetVoxel(new Vector3I(tileX, -tileY - 1, cellZ)) != 0;
        }
        bool lavaCell(int tileX, int tileY)
        {
            if (terrain == null || main?.FluidSystem == null) return false;
            Vector3 world = terrain.ToGlobal(new Vector3(
                tileX + 0.5f, -tileY - 0.5f, cellZ + 0.5f));
            return main.FluidSystem.GetFluidAt(world) == FluidType.Lava;
        }
        bool dungeonWallCell(int tileX, int tileY) => dungeonWall;
        // TileID.Books (50) is a dungeon decoration tile with no voxel-layer
        // representation in Terraria3D; the book search falls back to the
        // vanilla random-offset spawn, while pure C# tests cover book hits.
        bool bookCell(int tileX, int tileY) => false;
        bool inWorldCell(int tileX, int tileY) =>
            tileX >= 0 && tileY >= 0 &&
            tileX < DefaultWorldMaxTilesX && tileY < DefaultWorldMaxTilesY;

        if (_casterHitResetPending)
        {
            _casterHitResetPending = false;
            ApplyAi008OnHitReset(ref _casterState, _casterKind, NextCasterInt);
            _casterJustHit = true;
        }

        var ctx = new CasterAi008Context
        {
            TargetValid = true,
            PlayerCenterXPx = playerXPx,
            PlayerCenterYPx = playerYPx,
            PlayerVelocityXPx = playerVelXPx,
            PlayerVelocityYPx = playerVelYPx,
            Difficulty = main?.WorldDifficulty,
            JustHitThisTick = _casterJustHit,
            AnyNpc35RedHat = anyNpc35RedHat,
            RedHatSkeletronAdjustments = redHatAdjustments,
            GoodWorldAndNpc113 = goodWorldAndNpc113,
            HostAiEnabled = main?.Network?.IsClient != true,
            IsActiveTile = activeCell,
            IsSolidTile = solidCell,
            IsLavaTile = lavaCell,
            IsDungeonWallTile = dungeonWallCell,
            IsBookTile = bookCell,
            InWorldTile = inWorldCell,
            WorldMaxTilesX = DefaultWorldMaxTilesX,
            WorldMaxTilesY = DefaultWorldMaxTilesY,
            TeleportPlayers = teleportPlayers,
        };
        _casterState = StepAi008State(_casterState, _casterKind, ctx,
            NextCasterInt, _casterEvents);
        _casterJustHit = false;
        CasterTicksProcessed++;
        if (_casterEvents.TeleportSoundCount > 0)
        {
            CasterTeleportSoundCount += _casterEvents.TeleportSoundCount;
            for (int i = 0; i < _casterEvents.TeleportSoundCount; i++)
                SoundManager.PlayLegacyNamedCue("Item_8", GlobalPosition);
        }
        if (_casterEvents.TeleportDustBursts > 0)
        {
            CasterTeleportDustCount += _casterEvents.TeleportDustBursts;
            if (main != null && main.Network?.IsClient != true)
            {
                int dustId = CasterTeleportDustId(_casterKind);
                float dustScale = CasterTeleportDustScale(_casterKind);
                bool dustNoGravity = _casterKind is not
                    (CasterAiKind.Necromancer or CasterAiKind.NecromancerArmored);
                for (int i = 0; i < _casterEvents.TeleportDustBursts; i++)
                    VanillaDustBurst.Spawn(main, GlobalPosition, dustId, 50,
                        1.6f, 0.6f, 0.45f, dustScale, "caster_dust",
                        dustNoGravity);
            }
        }
        if (_casterEvents.Teleported)
        {
            Vector3 destWorld = new(
                _casterState.CenterXPx * CasterPixel,
                -_casterState.CenterYPx * CasterPixel,
                _casterAnchorZ);
            GlobalPosition = destWorld;
            Velocity = Vector3.Zero;
            CasterTeleportCount++;
        }
        if (_casterEvents.CastSoundCount > 0)
        {
            CasterCastSoundCount += _casterEvents.CastSoundCount;
            for (int i = 0; i < _casterEvents.CastSoundCount; i++)
                SoundManager.PlayLegacyNamedCue("Item_8", GlobalPosition);
        }
        if (_casterEvents.SpawnSummon)
            SpawnCasterSummonAt(_casterEvents.SummonTypeId,
                _casterEvents.SummonCenterXPx, _casterEvents.SummonCenterYPx);
        if (_casterEvents.SpawnProjectile)
            SpawnCasterProjectileFromEvent(target);
        ApplyCasterVisualAlpha();
    }

    private void SpawnCasterProjectileFromEvent(Player? target)
    {
        CasterProjectilesSpawned++;
        CasterLastProjectileId = _casterEvents.SpawnProjectileId;
        CasterLastProjectileXPx = _casterEvents.SpawnProjectileXPx;
        CasterLastProjectileYPx = _casterEvents.SpawnProjectileYPx;
        var main = Player?.MainScene ?? GetTree()?.CurrentScene as Main;
        if (main == null || main.Network?.IsClient == true) return;
        var spawner = main.SpawnManager;
        if (spawner == null) return;
        Vector3 origin = new(
            _casterEvents.SpawnProjectileXPx * CasterPixel,
            -_casterEvents.SpawnProjectileYPx * CasterPixel,
            _casterAnchorZ);
        Vector3 velocity = new(
            _casterEvents.SpawnProjectileVelocityXPxPerTick * CasterPixel * 60f,
            -_casterEvents.SpawnProjectileVelocityYPxPerTick * CasterPixel * 60f,
            0f);
        string sprite = string.Empty;
        int frames = 1;
        float pixelSize = CasterPixel;
        Color color;
        float radius;
        bool disableTerrain;
        switch (_casterEvents.SpawnProjectileId)
        {
            case 129:
                sprite = "Projectile_129";
                color = new Color(0.62f, 0.32f, 0.95f);
                radius = 0.22f;
                disableTerrain = true;
                break;
            case 290:
                color = new Color(0.60f, 0.25f, 0.85f);
                radius = 0.15f;
                disableTerrain = false;
                break;
            case 291:
                color = new Color(1.0f, 0.38f, 0.15f);
                radius = 0.20f;
                disableTerrain = true;
                break;
            case 293:
                color = new Color(0.55f, 0.85f, 0.55f);
                radius = 0.18f;
                disableTerrain = true;
                break;
            case 596:
                sprite = "Projectile_596";
                frames = 4;
                color = new Color(1.0f, 0.4f, 0.65f);
                radius = 0.25f;
                disableTerrain = true;
                break;
            case 1092:
                // Vanilla type 1092: initial upward -3 px/tick, 45-tick hover,
                // then 9 px/tick straight at the target with tile collision.
                color = new Color(0.85f, 0.35f, 0.75f);
                radius = 0.22f;
                disableTerrain = false;
                velocity = new Vector3(0f,
                    LibrarianProjectileInitialUpPxPerTick * CasterPixel * 60f,
                    0f);
                break;
            default:
                color = new Color(0.8f, 0.4f, 0.8f);
                radius = 0.2f;
                disableTerrain = false;
                break;
        }
        float lifeSeconds = Mathf.Max(0.05f,
            _casterEvents.SpawnProjectileLifeTicks / 60f);
        var proj = spawner.SpawnHostileProjectile(origin, velocity, color,
            _casterEvents.SpawnProjectileDamage, radius, lifeSeconds, target,
            sprite, frames, pixelSize, 8f, disableTerrain, TypeId, this);
        if (_casterEvents.SpawnProjectileId == 293)
        {
            // Vanilla AI_51 LostSoulHostile blends toward the player at speed 3
            // px/tick with weight 1/101 per tick; approximate via linear homing.
            proj.HomingDelaySeconds = 0f;
            proj.HomingTurnRatePerSecond = 60f / 101f;
            proj.HomingTargetSpeed = 3f * CasterPixel * 60f;
        }
        else if (_casterEvents.SpawnProjectileId == LibrarianBookProjectileId)
        {
            // Vanilla AI_18 type 1092: hover for ai1=45 ticks then snap to
            // 9 px/tick toward the player after the hover expires.
            proj.HomingDelaySeconds = LibrarianProjectileHoverTicks / 60f;
            proj.HomingTurnRatePerSecond = 60f;
            proj.HomingTargetSpeed =
                LibrarianProjectileLaunchSpeedPxPerTick * CasterPixel * 60f;
            proj.HomingMinDistance = 0f;
        }
    }

    private void ApplyCasterVisualAlpha()
    {
        if (_casterKind != CasterAiKind.RuneWizard) return;
        float opacity = Mathf.Clamp(1f - _casterState.Alpha / 255f, 0f, 1f);
        _model3d?.SetOpacity(opacity);
        var quad = GetNodeOrNull<Hd2dSprite>("Hd2dSprite")?
            .GetNodeOrNull<MeshInstance3D>("Hd2dQuad");
        if (quad != null)
            quad.Transparency = 1f - opacity;
    }

    private int NextCasterInt(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, maxExclusive - 1);

    private void SpawnCasterSummonAt(string typeId, float centerXPx, float centerYPx)
    {
        var spawner = Player?.MainScene?.SpawnManager;
        if (spawner == null || string.IsNullOrEmpty(typeId)) return;
        if (Player?.MainScene?.Network?.IsClient == true) return;
        Vector3 worldPos = new(
            centerXPx * CasterPixel, -centerYPx * CasterPixel, _casterAnchorZ);
        spawner.SpawnMinion(typeId, worldPos);
        CasterSummonsSpawned++;
    }

    public void ResetCasterStateForTest()
    {
        _casterState = default;
        _casterState.Direction = 1;
        _casterState.Ai0 = CasterDefaultTicket;
        _casterTickAccumulator = 0f;
        _casterSkipBasePhysicsThisTick = false;
        _casterTestDestinationPending = false;
        CasterSummonsSpawned = 0;
        CasterTeleportCount = 0;
        CasterTeleportSoundCount = 0;
        CasterTeleportDustCount = 0;
        CasterCastSoundCount = 0;
        CasterTicksProcessed = 0;
        CasterProjectilesSpawned = 0;
        CasterLastProjectileId = 0;
        CasterLastProjectileXPx = 0f;
        CasterLastProjectileYPx = 0f;
        _casterHitResetPending = false;
        _casterJustHit = false;
        ApplyCasterVisualAlpha();
    }

    public void NotifyCasterHitForTest()
    {
        if (_casterActive)
            _casterHitResetPending = true;
    }

    public void SetCasterStateForTest(int attackTimer, int castTimer)
    {
        _casterState.Ai0 = attackTimer;
        _casterState.Ai1 = castTimer;
        _casterTickAccumulator = 0f;
    }

    public void SetCasterDestinationForTest(Vector3 worldDestination)
    {
        _casterTestDestination = worldDestination;
        _casterTestDestinationPending = true;
    }

    public void AdvanceCasterForTest(int ticks)
    {
        if (!_casterActive) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        for (int i = 0; i < Mathf.Max(0, ticks); i++)
        {
            if (IsDead) return;
            StepCasterTick(target);
        }
    }
}
