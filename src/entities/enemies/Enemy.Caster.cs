using System;
using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D.entities.enemies;

/// <summary>
/// Vanilla NPC 24 Fire Imp, NPC 32 Dark Caster and NPC 45 Tim AI_008
/// (NPC.cs 17741-18380 with AI_AttemptToFindTeleportSpot 16191-16252).
/// The 2D screen pixel state (X right, Y down) maps to world +X / -Y with a
/// fixed spawn Z plane; gravity/tile collision remain on the engine body.
/// Per tick: TargetClosest direction, velocity.X *= 0.93 (stop dead-zone
/// 0.1), ai[0] default 500, pending teleport ai[2..3] executes at the start
/// of the next tick, ai[0]++ with GetGoodWorld Fire Imp even-step and Red Hat
/// Dark Caster even-step adjustments, firing check against 910x550 px around
/// target center, cast trigger at ai[0] 100/200/300 sets ai[1]=30, teleport
/// trigger at ai[0]>=650 sets ai[0]=1 and searches a valid ground spot around
/// the player (20 tiles; 5 for Fire Imp) with ai[1]=20 (5 Fire Imp).
/// ai[1] decrements every tick; at 10 Fire Imp spawns NPC 25 Burning Sphere;
/// at 25 Dark Caster spawns NPC 33 Water Sphere and Tim spawns NPC 665 Chaos
/// Ball Tim (Item8 sound).
/// 3D mapping/deviation notes: the 2D tile above the floor maps to the same
/// voxel column; the dungeon-wall test uses the player's active Dungeon biome
/// while inside the 3D wall-face world; the 50-per-burst teleport dust and
/// ambient light/particles are approximated with VanillaDustBurst puffs.
/// </summary>
public partial class Enemy
{
    public enum CasterAiKind
    {
        None,
        DarkCaster,
        Tim,
        FireImp,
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
        public float LocalAi3;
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
        public bool AnyNpc35RedHat;
        public bool RedHatSkeletronAdjustments;
        public bool GoodWorldAndNpc113;
        public bool HostAiEnabled;
        public Func<int, int, bool>? IsActiveTile;
        public Func<int, int, bool>? IsSolidTile;
        public Func<int, int, bool>? IsLavaTile;
        public Func<int, int, bool>? IsDungeonWallTile;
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
    public float CasterLocalAi3 => _casterState.LocalAi3;

    public static bool IsCasterAttackTick(int attackTimer) =>
        attackTimer == CasterFirstAttackTick ||
        attackTimer == CasterFirstAttackTick + CasterAttackStep ||
        attackTimer == CasterFirstAttackTick + 2 * CasterAttackStep;

    public static string? CasterSummonAt(CasterAiKind kind, int castTimer) => kind switch
    {
        CasterAiKind.DarkCaster when castTimer == CasterSummonTick => "WaterSphere",
        CasterAiKind.Tim when castTimer == CasterSummonTick => "ChaosBallTim",
        CasterAiKind.FireImp when castTimer == FireImpSummonTick => "BurningSphere",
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
                if (kind == CasterAiKind.DarkCaster &&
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
            state.Ai0 = CasterDefaultTicket;

        if (state.Ai2 != 0f && state.Ai3 != 0f)
        {
            events.TeleportSoundCount += 2;
            events.TeleportDustBursts += 2;
            events.Teleported = true;
            state.CenterXPx = state.Ai2 * 16f + 8f;
            state.CenterYPx = state.Ai3 * 16f - 20f;
            state.VelocityXPx = 0f;
            state.Ai2 = 0f;
            state.Ai3 = 0f;
        }

        state.Ai0 += 1f;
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

        bool flag5 = Ai008InFiringDistance(state.CenterXPx, state.CenterYPx,
            ctx.PlayerCenterXPx, ctx.PlayerCenterYPx);
        if (kind is CasterAiKind.DarkCaster or CasterAiKind.Tim or CasterAiKind.FireImp)
        {
            if (flag5 && (state.Ai0 == CasterFirstAttackTick ||
                state.Ai0 == CasterFirstAttackTick + CasterAttackStep ||
                state.Ai0 == CasterLastAttackTick))
            {
                state.Ai1 = CasterCastWindupTicks;
                events.NetUpdate = true;
            }
        }

        if (state.Ai0 >= CasterTeleportTick && ctx.HostAiEnabled)
        {
            state.Ai0 = CasterTeleportResetTicket;
            int fireImpDelay = kind == CasterAiKind.FireImp
                ? FireImpTeleportRange : CasterTeleportDelayTicks;
            bool found = false;
            int destX = 0;
            int destY = 0;
            if (ctx.IsActiveTile != null && ctx.IsSolidTile != null &&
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
                state.Ai1 = fireImpDelay;
                state.Ai2 = destX;
                state.Ai3 = destY;
            }
            events.NetUpdate = true;
        }

        if (state.Ai1 > 0f)
        {
            state.Ai1 -= 1f;
            if (kind == CasterAiKind.FireImp)
            {
                if (state.Ai1 == FireImpSummonTick)
                {
                    events.CastSoundCount++;
                    events.SpawnSummon = true;
                    events.SummonTypeId = "BurningSphere";
                    events.SummonCenterXPx = state.CenterXPx +
                        state.Direction * FireImpSummonHorizontalOffsetPx;
                    events.SummonCenterYPx = state.CenterYPx -
                        FireImpSummonCenterUpPx;
                }
            }
            else if (state.Ai1 == CasterSummonTick)
            {
                events.CastSoundCount++;
                events.SpawnSummon = true;
                if (kind == CasterAiKind.DarkCaster)
                {
                    events.SummonTypeId = "WaterSphere";
                    events.SummonCenterXPx = state.CenterXPx;
                    events.SummonCenterYPx = state.CenterYPx - SummonCenterUpPx;
                }
                else if (kind == CasterAiKind.Tim)
                {
                    events.SummonTypeId = "ChaosBallTim";
                    events.SummonCenterXPx = state.CenterXPx;
                    events.SummonCenterYPx = state.CenterYPx - SummonCenterUpPx;
                }
            }
        }
        return state;
    }

    private void ConfigureCaster()
    {
        _casterActive = true;
        _casterKind = TypeId switch
        {
            "DarkCaster" => CasterAiKind.DarkCaster,
            "Tim" => CasterAiKind.Tim,
            "FireImp" => CasterAiKind.FireImp,
            _ => CasterAiKind.None,
        };
        _casterState = default;
        _casterState.Direction = 1;
        _casterAnchorZ = GlobalPosition.Z;
        _casterTickAccumulator = 0f;
        _casterSkipBasePhysicsThisTick = false;
        _casterTestDestinationPending = false;
        _casterTestDestination = Vector3.Zero;
        ResetCasterTelemetry();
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
    }

    private void TickCaster(float dt)
    {
        _casterSkipBasePhysicsThisTick = false;
        if (!_casterActive || IsDead || dt <= 0f) return;
        Player? target = Player;
        if (target == null || !GodotObject.IsInstanceValid(target) || target.IsDead) return;
        _casterTickAccumulator += dt * 60f;
        int steps = (int)_casterTickAccumulator;
        if (steps <= 0) return;
        _casterTickAccumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (IsDead) return;
            StepCasterTick(target);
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

    private void StepCasterTick(Player target)
    {
        var main = Player?.MainScene;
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

        Vector3 targetCenterWorld = target.GlobalPosition + Vector3.Up * 0.85f;
        float playerXPx = targetCenterWorld.X / CasterPixel;
        float playerYPx = -targetCenterWorld.Y / CasterPixel;
        float playerVelXPx = target.Velocity.X / (CasterPixel * 60f);
        float playerVelYPx = -target.Velocity.Y / (CasterPixel * 60f);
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

        var ctx = new CasterAi008Context
        {
            TargetValid = true,
            PlayerCenterXPx = playerXPx,
            PlayerCenterYPx = playerYPx,
            AnyNpc35RedHat = anyNpc35RedHat,
            RedHatSkeletronAdjustments = redHatAdjustments,
            GoodWorldAndNpc113 = goodWorldAndNpc113,
            HostAiEnabled = main?.Network?.IsClient != true,
            IsActiveTile = activeCell,
            IsSolidTile = solidCell,
            IsLavaTile = lavaCell,
            IsDungeonWallTile = dungeonWallCell,
            TeleportPlayers = teleportPlayers,
        };
        _casterState = StepAi008State(_casterState, _casterKind, ctx,
            NextCasterInt, _casterEvents);
        CasterTicksProcessed++;
        if (_casterEvents.TeleportSoundCount > 0)
        {
            CasterTeleportSoundCount += _casterEvents.TeleportSoundCount;
            for (int i = 0; i < _casterEvents.TeleportSoundCount; i++)
                SoundManager.PlayAt("Item_8", GlobalPosition, -5f, 0.06f);
        }
        if (_casterEvents.TeleportDustBursts > 0)
        {
            CasterTeleportDustCount += _casterEvents.TeleportDustBursts;
            if (main != null && main.Network?.IsClient != true)
            {
                int dustId = _casterKind switch
                {
                    CasterAiKind.DarkCaster => 172,
                    CasterAiKind.Tim => 27,
                    _ => 6,
                };
                float dustScale = _casterKind == CasterAiKind.DarkCaster ? 1.5f : 2.5f;
                for (int i = 0; i < _casterEvents.TeleportDustBursts; i++)
                    VanillaDustBurst.Spawn(main, GlobalPosition, dustId, 50,
                        1.6f, 0.6f, 0.45f, dustScale, "caster_dust", true);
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
                SoundManager.PlayAt("Item_8", GlobalPosition, -5f, 0.06f);
        }
        if (_casterEvents.SpawnSummon)
            SpawnCasterSummonAt(_casterEvents.SummonTypeId,
                _casterEvents.SummonCenterXPx, _casterEvents.SummonCenterYPx);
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
