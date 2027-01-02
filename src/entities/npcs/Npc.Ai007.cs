using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using Terraria3D.entities;
using Terraria3D.entities.enemies;
using Terraria3D.world;

namespace Terraria3D.entities.npcs;

public partial class Npc
{
    private Ai007Town.Profile _ai007Profile;
    private Ai007Town.State _ai007State;
    private bool _ai007Active;
    private bool _ai007Initialized;
    private string _ai007ConfiguredType = string.Empty;
    private float _ai007TickAccumulator;
    private float _ai007HalfHeightWorld = 0.95f;
    private float _ai007WidthWorld = 0.9f;
    private float _ai007ZLock;
    private Vector3 _ai007HomeWorld;
    private Vector3 _ai007HomeStandWorld;
    private bool _ai007HasHomeFloor;
    private int _ai007HomeFloorX;
    private int _ai007HomeFloorY;
    private float _ai007LastHomeWorldResolved;
    private bool _ai007HasPrevPosition;
    private Vector3 _ai007PrevPosition;
    private float _ai007PrevVelocityXPx;
    private float _ai007PrevVelocityYPx;
    private Terraria3D.PlacedHouseItem? _ai007DoorToClose;
    private Npc? _ai007SocialPartnerCandidate;
    private Npc? _ai007SocialPartnerNonPetCandidate;
    private Terraria3D.PlacedHouseItem? _ai007HomeChair;
    private Terraria3D.PlacedHouseItem? _ai007SittingChair;
    private bool _ai007StatsBaseCaptured;
    private int _ai007BaseMaxHealth;
    private int _ai007BaseDefense;
    private int _ai007AppliedCombatBooks;
    private Npc? _ai007HealTargetCandidate;
    private int _ai007FriendlyRegen;
    private bool _ai007ShimmerImmuneActive;
    private Ai007Town.DangerScanResult _ai007LastDangerScan;
    private readonly List<Ai007Town.ThreatCandidate> _ai007ThreatCandidates = new();
    private readonly List<Ai007Town.StinkyPlayerCandidate> _ai007StinkyPlayers = new();

    public bool IsAi007Active => _ai007Active;
    public float Ai007Ai0 => _ai007State.Ai0;
    public float Ai007Ai1 => _ai007State.Ai1;
    public float Ai007Ai2 => _ai007State.Ai2;
    public float Ai007LocalAi3 => _ai007State.LocalAi3;
    public int Ai007Direction => _ai007State.Direction;
    public float Ai007VelocityXPx => _ai007State.VelocityXPx;
    public float Ai007VelocityYPx => _ai007State.VelocityYPx;
    public bool Ai007OnFloor => _ai007State.OnFloor;
    public bool Ai007HasHomeFloor => _ai007HasHomeFloor;
    public int Ai007HomeFloorX => _ai007HomeFloorX;
    public int Ai007HomeFloorY => _ai007HomeFloorY;
    public int Ai007TeleportHomeCount { get; private set; }
    public int Ai007WalkStarts { get; private set; }
    public int Ai007Jumps { get; private set; }
    public int Ai007DoorInteractions { get; private set; }
    public int Ai007TicksProcessed { get; private set; }
    public int Ai007NextIntOverrideForTest { get; set; } = -1;
    public int Ai007ShimmerTeleports { get; private set; }
    public int Ai007ShimmerTransforms { get; private set; }
    public float Ai007ShimmerTransparency => _ai007State.ShimmerTransparency;
    public int Ai007HealProjectilesFired { get; private set; }
    public bool Ai007HealProjectileRequested =>
        _ai007State.HealProjectileRequested;
    public bool Ai007ThreatNearby => _ai007LastDangerScan.ThreatNearby;
    public int Ai007ThreatDirection => _ai007LastDangerScan.Direction;
    public int Ai007MeleeSwings { get; private set; }
    public int Ai007MeleeHits { get; private set; }
    public int Ai007AttackStarts { get; private set; }
    public int Ai007RangedShots { get; private set; }
    public int Ai007LastSpawnedDamage { get; private set; }
    public int Ai007CombatBooksApplied => _ai007AppliedCombatBooks;
    public float Ai007CombatDamageScale { get; private set; } = 1f;
    public float Ai007CombatChanceScale { get; private set; } = 2f;
    public int Ai007FriendlyRegenHeals { get; private set; }
    public bool Ai007AttackSwingActive => _ai007State.AttackSwingActive;
    public Npc? Ai007SocialPartnerCandidate => _ai007SocialPartnerCandidate;
    public Npc? Ai007SocialPartnerNonPetCandidate =>
        _ai007SocialPartnerNonPetCandidate;

    private void ConfigureAi007()
    {
        _ai007ConfiguredType = TypeId;
        _ai007Profile = Ai007Town.ResolveProfile(TypeId);
        _ai007Active = _ai007Profile.Valid &&
            !IsBoundTownNpc && TypeId != "BartenderUnconscious";
        _ai007Initialized = false;
        _ai007HasPrevPosition = false;
        _ai007DoorToClose = null;
        if (!_ai007Active) return;
        if (!_ai007StatsBaseCaptured && Health != null)
        {
            _ai007StatsBaseCaptured = true;
            _ai007BaseMaxHealth = Health.MaxHealth;
            _ai007BaseDefense = Health.Defense;
            _ai007AppliedCombatBooks = 0;
        }

        if (Ai != null)
        {
            Ai.SetPhysicsProcess(false);
            Ai.SetProcess(false);
        }
        ReadAi007ColliderExtents();
        _ai007ZLock = GlobalPosition.Z;
        float px = Ai007Town.Pixel;
        _ai007State = Ai007Town.InitialState(1,
            GlobalPosition.X / px, -GlobalPosition.Y / px);
        _ai007State.PositionXPx = GlobalPosition.X / px;
        _ai007State.PositionYPx = -GlobalPosition.Y / px;
        _ai007Initialized = true;
        _ai007TickAccumulator = 0f;
        ResolveAi007Home();
    }

    private void ReadAi007ColliderExtents()
    {
        _ai007HalfHeightWorld = 0.95f;
        _ai007WidthWorld = 0.9f;
        if (HitCollider?.Shape is CapsuleShape3D capsule)
        {
            _ai007HalfHeightWorld = MathF.Max(0.1f, capsule.Height * 0.5f);
            _ai007WidthWorld = MathF.Max(0.1f, capsule.Radius * 2f);
        }
        else if (HitCollider?.Shape is BoxShape3D box)
        {
            _ai007HalfHeightWorld = MathF.Max(0.1f, box.Size.Y * 0.5f);
            _ai007WidthWorld = MathF.Max(0.1f, box.Size.X);
        }
        else if (HitCollider?.Shape is SphereShape3D sphere)
        {
            _ai007HalfHeightWorld = MathF.Max(0.1f, sphere.Radius);
            _ai007WidthWorld = MathF.Max(0.1f, sphere.Radius * 2f);
        }
    }

    private void ResolveAi007Home()
    {
        _ai007HasHomeFloor = false;
        if (_ai007Profile.NpcId == 0) return;
        var main = Player?.MainScene;
        Vector3 home = HomePosition == Vector3.Zero ? GlobalPosition : HomePosition;
        _ai007HomeWorld = home;
        _ai007LastHomeWorldResolved = home.X * 31.7f + home.Y * 17.3f + home.Z * 13.1f;
        if (main?.Terrain == null)
        {
            _ai007HomeStandWorld = home;
            return;
        }
        Vector3 local = main.Terrain.ToLocal(home);
        int tileX = Mathf.FloorToInt(local.X);
        int tileZ = Mathf.FloorToInt(local.Z);
        int startY = Mathf.FloorToInt(local.Y);
        int floorCellY = int.MinValue;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool != null)
        {
            for (int y = startY + 2; y >= startY - 24; y--)
            {
                int model = (int)tool.GetVoxel(new Vector3I(tileX, y, tileZ));
                if (Blocks.IsSolidModel(model))
                {
                    floorCellY = y;
                    break;
                }
            }
        }
        if (floorCellY == int.MinValue)
        {
            _ai007HomeStandWorld = home;
            return;
        }
        _ai007HasHomeFloor = true;
        _ai007HomeFloorX = tileX;
        _ai007HomeFloorY = -floorCellY - 1;
        _ai007HomeStandWorld = main.Terrain.ToGlobal(new Vector3(
            tileX + 0.5f, floorCellY + 1f, tileZ + 0.5f)) +
            Vector3.Up * (_ai007HalfHeightWorld + 0.01f);
    }

    private void RefreshAi007HomeIfChanged()
    {
        Vector3 home = HomePosition == Vector3.Zero ? GlobalPosition : HomePosition;
        float signature = home.X * 31.7f + home.Y * 17.3f + home.Z * 13.1f;
        if (MathF.Abs(signature - _ai007LastHomeWorldResolved) > 0.0001f ||
            !_ai007HasHomeFloor)
            ResolveAi007Home();
    }

    private static bool Ai007IsSolid(Main? main, VoxelTool? tool, int x, int y, int z)
    {
        if (main?.Terrain == null || tool == null) return false;
        int model = (int)tool.GetVoxel(new Vector3I(x, y, z));
        return Blocks.IsSolidModel(model);
    }

    private static bool Ai007IsLiquid(Main? main, int x, int y, int z)
    {
        var fluids = main?.FluidSystem;
        if (fluids == null || main?.Terrain == null) return false;
        Vector3 world = main.Terrain.ToGlobal(new Vector3(
            x + 0.5f, y + 0.5f, z + 0.5f));
        return fluids.GetFluidAt(world) != FluidType.None;
    }

    private static bool Ai007IsLava(Main? main, int x, int y, int z)
    {
        var fluids = main?.FluidSystem;
        if (fluids == null || main?.Terrain == null) return false;
        Vector3 world = main.Terrain.ToGlobal(new Vector3(
            x + 0.5f, y + 0.5f, z + 0.5f));
        return fluids.GetFluidAt(world) == FluidType.Lava;
    }

    private static bool Ai007RegionClear(Main? main, VoxelTool? tool,
        int x0, int x1, int y0, int y1, int z)
    {
        int minX = Math.Min(x0, x1);
        int maxX = Math.Max(x0, x1);
        int minY = Math.Min(y0, y1);
        int maxY = Math.Max(y0, y1);
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
                if (Ai007IsSolid(main, tool, x, y, z)) return false;
        return true;
    }

    private bool Ai007IsWet()
    {
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(GlobalPosition) != FluidType.None) return true;
        return fluids.GetFluidAt(GlobalPosition - Vector3.Up * _ai007HalfHeightWorld * 0.6f) !=
            FluidType.None;
    }

    private bool Ai007Drowning()
    {
        if (_ai007Profile.CanBreathUnderWater) return false;
        var fluids = Player?.MainScene?.FluidSystem;
        if (fluids == null) return false;
        // Vanilla Collision.DrownCollision counts water/honey only; lava and
        // shimmer never trigger the AI_007 drown branch.
        bool Drownable(Vector3 pos)
        {
            FluidType fluid = fluids.GetFluidAt(pos);
            return fluid == FluidType.Water || fluid == FluidType.Honey;
        }
        return Drownable(GlobalPosition) &&
            Drownable(GlobalPosition + Vector3.Up * _ai007HalfHeightWorld * 0.7f);
    }

    private bool Ai007CanTeleportHome(Player? player)
    {
        if (player == null || !GodotObject.IsInstanceValid(player) ||
            player.IsDead) return true;
        Vector3 p = player.GlobalPosition;
        float dxCurrent = Mathf.Abs(p.X - GlobalPosition.X);
        float dzCurrent = Mathf.Abs(p.Z - GlobalPosition.Z);
        float dyCurrent = Mathf.Abs(p.Y - GlobalPosition.Y);
        if (dxCurrent < 2.5f && dzCurrent < 2.5f && dyCurrent < 3f)
            return false;
        Vector3 home = _ai007HomeStandWorld;
        float dxHome = Mathf.Abs(p.X - home.X);
        float dzHome = Mathf.Abs(p.Z - home.Z);
        float dyHome = Mathf.Abs(p.Y - home.Y);
        if (dxHome < 2.5f && dzHome < 2.5f && dyHome < 3f)
            return false;
        // Vanilla also rejects teleport when the player is inside the NPC's
        // current screen-sized safe rectangle; 3D uses the home/current proximity
        // check above and documented approximation.
        return true;
    }

    private void StepAi007RuntimeTick()
    {
        if (!_ai007Active || !_ai007Initialized || IsDead) return;
        // External placement (Teleport APIs, rescue, tests) may move the NPC
        // to a new Z plane; adopt it before locking the 2D X/Y plane.
        if (Mathf.Abs(GlobalPosition.Z - _ai007ZLock) > 0.001f)
            _ai007ZLock = GlobalPosition.Z;
        var main = Player?.MainScene;
        TickTownBuffTimers(1f / 60f);
        ApplyAi007ProgressionStats(main);
        TickAi007FriendlyRegen();
        if (ShimmerTownNpcIds.ContainsKey(TypeId))
            _shimmerTransformCooldown = 2f;
        if (_ai007State.Ai0 == 25f)
        {
            StepAi007ShimmerTick(main);
            return;
        }
        if (_ai007ShimmerImmuneActive)
        {
            DamageImmune = false;
            _ai007ShimmerImmuneActive = false;
        }
        var player = Player;
        float px = Ai007Town.Pixel;
        Vector3 worldPos = GlobalPosition;
        float cx = worldPos.X / px;
        float cy = -worldPos.Y / px;
        _ai007State.PositionXPx = cx;
        _ai007State.PositionYPx = cy;
        _ai007State.OnFloor = Ai007IsOnFloorProbe();
        bool wet = Ai007IsWet();
        _ai007State.Wet = wet;

        bool isNight = main?.IsNight == true;
        bool raining = main?.WorldEvents?.IsRaining == true ||
            main?.DayCycleNode?.RainActive == true;
        bool eclipse = main?.WorldEvents?.IsSolarEclipse == true;
        bool slimeRain = main?.WorldEvents?.IsSlimeRain == true;
        bool flag = isNight || raining || eclipse || slimeRain;

        bool playerAlive = player != null && GodotObject.IsInstanceValid(player) &&
            !player.IsDead;
        int talkingDirection = 0;
        if (playerAlive && player != null)
            talkingDirection = player.GlobalPosition.X < worldPos.X ? -1 : 1;
        bool talking = Talking && playerAlive;
        bool stinky = playerAlive && player != null && player.HasBuff("Stinky");
        bool drowning = Ai007Drowning();

        _ai007SocialPartnerCandidate = null;
        _ai007SocialPartnerNonPetCandidate = null;
        _ai007HomeChair = null;
        _ai007SittingChair = null;
        _ai007HealTargetCandidate = null;
        var ctx = new Ai007Town.Context
        {
            Flag = flag,
            IsNight = isNight,
            Homeless = !HasMovedIn || VanillaHomelessDespawn,
            HasHome = _ai007HasHomeFloor,
            AtGoodRestingSpot = false,
            CanTeleportHome = Ai007CanTeleportHome(player),
            Talking = talking,
            TalkingDirection = talkingDirection,
            Stinky = stinky,
            ThreatNearby = false,
            DrowningCurrently = drowning,
            WillDrownAtFeet = drowning,
            LifeFraction = Health != null && Health.MaxHealth > 0
                ? Mathf.Clamp((float)Health.CurrentHealth / Health.MaxHealth, 0f, 1f)
                : 1f,
            HasSitFurnitureAtHome = false,
            SitDirection = 1,
            HomeFloorX = _ai007HomeFloorX,
            HomeFloorY = _ai007HomeFloorY,
            SocialEnabled = true,
            CanTalk = _ai007Profile.IsTownNpc && !_ai007Profile.IsTownPet,
            PartyActive = main?.WorldEvents?.IsPartyActive == true,
            PartyRoleAllowed = Ai007AttackTypeZero(_ai007Profile.NpcId),
        };

        // Placed chair/bed furniture near home or feet (AI_007 sitting scan).
        if (main != null && _ai007HasHomeFloor)
        {
            var homeChair = FindAi007Chair(main, _ai007HomeStandWorld,
                out int homeChairDir);
            _ai007HomeChair = homeChair;
            if (homeChair != null && !_ai007Profile.IsTownPet &&
                !_ai007Profile.IsTownSlime)
            {
                ctx.HasSitFurnitureAtHome = true;
                ctx.SitDirection = homeChairDir;
            }
        }
        if (main != null)
        {
            var feetChair = FindAi007Chair(main, GlobalPosition,
                out int feetChairDir);
            if (feetChair != null)
            {
                _ai007SittingChair = feetChair;
                ctx.SittingSpotAtFeet = true;
                ctx.SittingDirection = feetChairDir;
            }
        }

        // Nearby town NPC candidate for ai0=3/4 chatter and ai0=16/17 emote.
        var socialPartner = FindAi007SocialPartner(main, false,
            out bool partnerIsPet, out int partnerDir);
        if (socialPartner != null)
        {
            _ai007SocialPartnerCandidate = socialPartner;
            ctx.NearbyTownPartnerAvailable = true;
            ctx.NearbyTownPartnerIsPet = partnerIsPet;
            ctx.NearbyTownPartnerSlot = 0;
            ctx.NearbyTownPartnerDirection = partnerDir;
        }
        var nonPetPartner = FindAi007SocialPartner(main, true,
            out _, out int nonPetDir);
        if (nonPetPartner != null)
        {
            _ai007SocialPartnerNonPetCandidate = nonPetPartner;
            ctx.NearbyTownPartnerNonPetAvailable = true;
            ctx.NearbyTownPartnerNonPetSlot = 1;
            ctx.NearbyTownPartnerNonPetDirection = nonPetDir;
        }
        if (playerAlive && player != null)
        {
            float playerDistPx = player.GlobalPosition.DistanceTo(GlobalPosition) / px;
            bool near150 = playerDistPx < 150f &&
                Ai007HasLineOfSight(main, player.GlobalPosition);
            int playerDir = player.GlobalPosition.X < GlobalPosition.X ? -1 : 1;
            if (near150)
            {
                ctx.PartyPlayerAvailable = true;
                ctx.PartyPlayerSlot = 0;
                ctx.PartyPlayerDirection = playerDir;
                ctx.TavernPlayerAvailable = true;
                ctx.TavernPlayerSlot = 0;
                ctx.TavernPlayerDirection = playerDir;
                ctx.FacePlayerAvailable = true;
                ctx.FacePlayerSlot = 0;
                ctx.FacePlayerDirection = playerDir;
            }
        }
        if (_ai007Profile.NpcId == 18)
        {
            // Vanilla breath > 0: 3D Npc has no breath meter yet, so any
            // non-drowning state maps to positive breath.
            ctx.NurseBreathPositive = !Ai007Drowning();
            var injured = FindAi007InjuredTownNpc(main,
                out int injuredDir);
            if (injured != null)
            {
                _ai007HealTargetCandidate = injured;
                ctx.NurseHealTargetAvailable = true;
                ctx.NurseHealTargetSlot = 0;
                ctx.NurseHealTargetDirection = injuredDir;
            }
        }

        Vector3 local = main?.Terrain != null
            ? main.Terrain.ToLocal(worldPos) : Vector3.Zero;
        int tileX = Mathf.FloorToInt(local.X);
        int tileZ = Mathf.FloorToInt(local.Z);
        float halfHeightLocal = _ai007HalfHeightWorld / Constants.BlockSize;
        int floorCellY = Mathf.FloorToInt(local.Y - halfHeightLocal - 0.05f);
        int feetCellY = floorCellY + 1;
        ctx.MyTileX = tileX;
        ctx.MyTileY = -floorCellY - 1;
        ctx.AtMyHomeFloor = ctx.MyTileX == ctx.HomeFloorX &&
            ctx.MyTileY == ctx.HomeFloorY;
        ctx.AtGoodRestingSpot = _ai007HasHomeFloor &&
            Ai007Town.IsInAGoodRestingSpot(!isNight, _ai007State.Ai0,
                ctx.MyTileX, ctx.MyTileY, ctx.HomeFloorX, ctx.HomeFloorY);
        ctx.CanHomeLeash = !flag || ctx.AtGoodRestingSpot;

        using var tool = main?.Terrain?.GetVoxelTool();
        int dir = _ai007State.Direction == 0 ? 1 : _ai007State.Direction;
        int aheadTileX = Mathf.FloorToInt(local.X + dir * 0.9375f);
        ctx.AheadHeadSolid = Ai007IsSolid(main, tool, aheadTileX,
            feetCellY + 2, tileZ);
        ctx.AheadMidSolid = Ai007IsSolid(main, tool, aheadTileX,
            feetCellY + 1, tileZ);
        ctx.AheadFeetSolid = Ai007IsSolid(main, tool, aheadTileX,
            feetCellY, tileZ);
        ctx.AheadFeetTopSlope = false;
        ctx.JumpSixClear =
            Ai007RegionClear(main, tool, aheadTileX - dir * 2,
                aheadTileX - dir, feetCellY + 1, feetCellY + 5, tileZ) &&
            Ai007RegionClear(main, tool, aheadTileX, aheadTileX,
                feetCellY + 3, feetCellY + 5, tileZ);
        ctx.JumpFiveClear =
            Ai007RegionClear(main, tool, aheadTileX - dir * 2,
                aheadTileX - dir, feetCellY + 1, feetCellY + 4, tileZ) &&
            Ai007RegionClear(main, tool, aheadTileX, aheadTileX,
                feetCellY + 2, feetCellY + 4, tileZ);
        ctx.JumpLowClear = Ai007RegionClear(main, tool,
            aheadTileX - dir * 2, aheadTileX, feetCellY + 1,
            feetCellY + 3, tileZ);

        float bottomScreenPx = cy + (_ai007HalfHeightWorld / px);
        int num26 = Mathf.FloorToInt((bottomScreenPx - 16f) / 16f);
        ctx.BottomAboveTileTopOver20 =
            bottomScreenPx - num26 * 16f > 20f;

        int supportCount = 0;
        int supportY = Mathf.FloorToInt(local.Y - halfHeightLocal - 0.05f);
        for (int dx = -1; dx <= 1; dx++)
            if (Ai007IsSolid(main, tool, tileX + dx, supportY, tileZ))
                supportCount++;
        ctx.FloorSupportCount = supportCount;

        ctx.LiquidAboveFeetTiles = 0;
        for (int i = 0; i <= 10; i++)
        {
            if (!Ai007IsLiquid(main, aheadTileX - dir,
                feetCellY + i, tileZ)) break;
            ctx.LiquidAboveFeetTiles++;
        }

        ctx.AvoidFallingAhead = ComputeAi007AvoidFalling(main, tool,
            tileX, tileZ, aheadTileX, feetCellY, dir, ctx.HomeFloorX,
            profile: _ai007Profile);
        ctx.KeepWalkingAhead = false;
        ctx.InteractableAheadAvailable =
            FindAi007InteractableAhead(main, dir);
        ctx.InteractableAheadClear = true;

        if (Ai007IsTalkState(_ai007State.Ai0))
        {
            bool valid = playerAlive && player != null &&
                player.GlobalPosition.DistanceTo(GlobalPosition) <
                    Ai007Town.PlayerTalkRangePx * px &&
                Ai007HasLineOfSight(main, player.GlobalPosition);
            ctx.TalkTargetValid = valid;
            ctx.TalkTargetDirection = talkingDirection;
        }

        if (main != null)
        {
            var door = FindAi007DoorAhead(main, worldPos, dir);
            if (door != null && !door.IsOpen)
            {
                if ((ctx.AheadHeadSolid || ctx.AheadMidSolid ||
                     ctx.AheadFeetSolid) && !door.IsDoorLocked)
                {
                    bool opened = door.TryOpenDoor(main,
                        Terraria3D.PlacedHouseItem.DoorDirBack, false,
                        checkEntities: false, ignoreBody: this) ||
                        door.TryOpenDoor(main,
                            Terraria3D.PlacedHouseItem.DoorDirForward, false,
                            checkEntities: false, ignoreBody: this);
                    ctx.AheadHeadIsDoor = true;
                    ctx.DoorOpenedAhead = opened;
                    if (opened)
                    {
                        _ai007DoorToClose = door;
                        Ai007DoorInteractions++;
                    }
                }
            }
        }

        if (_ai007HasPrevPosition)
        {
            bool unchanged = _ai007PrevPosition.DistanceSquaredTo(worldPos) <
                0.0000005f;
            ctx.StuckCondition = unchanged &&
                Mathf.Abs(_ai007PrevVelocityXPx - _ai007State.VelocityXPx) < 0.001f;
        }
        ctx.TownSlimeInAirNoSupport = false;
        if (_ai007Profile.IsTownSlime && !_ai007State.OnFloor && !wet)
        {
            int count = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = 1; dy <= 6; dy++)
                    if (Ai007IsSolid(main, tool, tileX + dx,
                            floorCellY - dy, tileZ) ||
                        Ai007IsLiquid(main, tileX + dx, floorCellY - dy,
                            tileZ))
                        count++;
            ctx.TownSlimeInAirNoSupport = count <= 2;
        }

        // Danger scan (NPC.cs 45210-45295) runs every tick before the main
        // AI_007 state branches.
        var dangerScan = ScanAi007Danger(main, cx, cy, talking);
        _ai007LastDangerScan = dangerScan;
        ctx.ThreatNearby = dangerScan.ThreatNearby;
        ctx.ThreatStinky = dangerScan.ThreatStinky;
        ctx.ThreatDirection = dangerScan.Direction;
        ctx.ThreatLeftSlot = dangerScan.LeftSlot;
        ctx.ThreatRightSlot = dangerScan.RightSlot;
        ctx.ThreatLeftReachable = dangerScan.LeftReachable;
        ctx.ThreatRightReachable = dangerScan.RightReachable;
        ctx.ThreatNearestAbsDxPx = dangerScan.NearestAbsDxPx;
        ctx.CombatDamageScale = Ai007CombatDamageScale;
        ctx.CombatAttackChanceScale = Ai007CombatChanceScale;
        ctx.TownNpcDifficultyMultiplier =
            Ai007Town.TownNpcDamageMultiplier(main?.WorldDifficulty);
        ctx.GivenNameIsAndrew = string.Equals(GivenName, "Andrew",
            StringComparison.Ordinal);
        ctx.HardMode = main?.IsHardmode == true;
        bool bloodMoon = main?.WorldEvents?.IsBloodMoon == true;
        bool dayTime = main?.IsNight == false;
        int moonPhase = main?.DayCycleNode?.MoonPhase ?? 0;
        ctx.BestiaryGirlLycantrope = (!bloodMoon || dayTime)
            ? (moonPhase == 0 && !dayTime)
            : true;
        ctx.ThreatLeftCenterXPx = dangerScan.LeftCenterXPx;
        ctx.ThreatLeftCenterYPx = dangerScan.LeftCenterYPx;
        ctx.ThreatRightCenterXPx = dangerScan.RightCenterXPx;
        ctx.ThreatRightCenterYPx = dangerScan.RightCenterYPx;
        ctx.ThreatLeftWidthPx = dangerScan.LeftWidthPx;
        ctx.ThreatLeftHeightPx = dangerScan.LeftHeightPx;
        ctx.ThreatRightWidthPx = dangerScan.RightWidthPx;
        ctx.ThreatRightHeightPx = dangerScan.RightHeightPx;
        ctx.ThreatAwayPathClear = true;
        if (dangerScan.ThreatNearby && dangerScan.Direction != 0)
        {
            Vector3 awayTarget = GlobalPosition +
                new Vector3(-dangerScan.Direction, 0f, 0f);
            ctx.ThreatAwayPathClear = Ai007HasLineOfSight(main, awayTarget);
        }

        float previousAi0 = _ai007State.Ai0;
        float previousAi1 = _ai007State.Ai1;
        _ai007State = Ai007Town.Step(_ai007State, _ai007Profile, ctx,
            (min, maxExclusive) => Ai007NextIntOverrideForTest >= 0
                ? Mathf.Clamp(Ai007NextIntOverrideForTest, min, maxExclusive - 1)
                : GD.RandRange(min, maxExclusive - 1));
        Ai007TicksProcessed++;
        if (previousAi0 != 1f && _ai007State.Ai0 == 1f)
            Ai007WalkStarts++;
        if (previousAi0 != 15f && _ai007State.Ai0 == 15f)
            Ai007AttackStarts++;
        if (_ai007State.Jumped)
            Ai007Jumps++;
        if (_ai007State.ThreatPartnerWakeRequested)
        {
            var wakePartner = _ai007State.ThreatPartnerWakeSlot == 1
                ? _ai007SocialPartnerNonPetCandidate
                : _ai007SocialPartnerCandidate;
            if (wakePartner != null &&
                GodotObject.IsInstanceValid(wakePartner))
            {
                wakePartner._ai007State.Ai0 = 1f;
                wakePartner._ai007State.Ai1 =
                    _ai007State.ThreatPartnerWakeAi1;
                wakePartner._ai007State.Ai2 = 0f;
                wakePartner._ai007State.LocalAi3 = 0f;
                wakePartner._ai007State.Direction =
                    _ai007State.ThreatPartnerWakeDirection;
                wakePartner._ai007State.SpriteDirection =
                    wakePartner._ai007State.Direction;
            }
        }
        if (_ai007State.AttackSwingActive)
            ApplyAi007MeleeSwing(main);
        if (_ai007State.AttackProjectileSpawnRequested)
            SpawnAi007RangedAttack(main);
        if (_ai007State.HealProjectileRequested &&
            _ai007HealTargetCandidate != null &&
            GodotObject.IsInstanceValid(_ai007HealTargetCandidate))
            SpawnAi007HealProjectile(main, _ai007HealTargetCandidate);
        if (_ai007State.SocialPartnerSignalRequested)
        {
            var signalPartner = _ai007State.SocialPartnerSlot == 1
                ? _ai007SocialPartnerNonPetCandidate
                : _ai007SocialPartnerCandidate;
            if (signalPartner != null &&
                GodotObject.IsInstanceValid(signalPartner))
            {
                ApplyAi007SocialPartnerSignal(signalPartner,
                    _ai007State.SocialPartnerSignalAi0,
                    _ai007State.SocialPartnerTimer,
                    _ai007State.SocialPartnerDirection,
                    _ai007State.SocialPartnerLocalAi2,
                    _ai007State.SocialPartnerLocalAi3);
            }
        }

        if (_ai007State.TeleportHomeRequested && _ai007HasHomeFloor)
        {
            GlobalPosition = new Vector3(_ai007HomeStandWorld.X,
                _ai007HomeStandWorld.Y, _ai007ZLock);
            _ai007State.VelocityXPx = 0f;
            _ai007State.VelocityYPx = 0f;
            _ai007State.CollideX = false;
            _ai007State.CollideY = false;
            _ai007State.LocalAi3 = 180f;
            _ai007State.PositionXPx = GlobalPosition.X / px;
            _ai007State.PositionYPx = -GlobalPosition.Y / px;
            Ai007TeleportHomeCount++;
            Velocity = Vector3.Zero;
            _ai007PrevPosition = GlobalPosition;
            _ai007PrevVelocityXPx = 0f;
            _ai007PrevVelocityYPx = 0f;
            _ai007HasPrevPosition = true;
            UpdateAi007ShimmerCharge();
            return;
        }

        // Sitting visual snap: vanilla AI_007_TryForcingSitting/IsInAGoodRestingSpot
        // seats the NPC at chair center + 2px in facing direction.
        if (_ai007State.SittingTriggered || _ai007State.SittingForced)
        {
            var sitChair = _ai007State.SittingTriggered
                ? _ai007SittingChair : _ai007HomeChair;
            if (sitChair != null && GodotObject.IsInstanceValid(sitChair) &&
                sitChair.GetParent() == main)
            {
                int sitDir = _ai007State.Direction == 0
                    ? 1 : _ai007State.Direction;
                float snapX = sitChair.GlobalPosition.X +
                    sitDir * 2f * px;
                GlobalPosition = new Vector3(snapX, GlobalPosition.Y,
                    GlobalPosition.Z);
                _ai007State.VelocityXPx = 0f;
                _ai007State.VelocityYPx = 0f;
                _ai007State.PositionXPx = snapX / px;
                _ai007State.PositionYPx = -GlobalPosition.Y / px;
                Velocity = Vector3.Zero;
                if (_ai007HasPrevPosition)
                {
                    _ai007PrevPosition = GlobalPosition;
                    _ai007PrevVelocityXPx = 0f;
                    _ai007PrevVelocityYPx = 0f;
                }
            }
        }

        // ---- Move one fixed 60 Hz tick with the 3D capsule ----
        // Vanilla AI_007 calls Collision.StepUp before horizontal movement when
        // grounded and velocity.Y >= 0. A one-tile step (feet solid, mid/head
        // clear) lifts the capsule by one block and then lands on it.
        bool movingForward = _ai007State.VelocityXPx > 0.001f ||
            _ai007State.VelocityXPx < -0.001f;
        bool stepUp = _ai007State.OnFloor && _ai007State.VelocityYPx <= 0.05f &&
            movingForward && ctx.AheadFeetSolid && !ctx.AheadMidSolid &&
            !ctx.AheadHeadSolid;
        if (stepUp)
        {
            var lift = MoveAndCollide(Vector3.Up * (Constants.BlockSize + 0.02f));
            if (lift != null)
                stepUp = false;
        }
        bool landed = false;
        bool collidedX = false;
        Vector3 horizontalMotion = new(_ai007State.VelocityXPx * px, 0f, 0f);
        if (horizontalMotion.LengthSquared() > 0.0000000001f)
        {
            var collision = MoveAndCollide(horizontalMotion);
            if (collision != null && MathF.Abs(collision.GetNormal().X) > 0.5f)
            {
                collidedX = true;
                _ai007State.VelocityXPx = 0f;
                _ai007State.CollideX = true;
            }
        }
        float moveVy = _ai007State.VelocityYPx;
        // Gravity always adds +0.3 to a grounded state during Step; do not feed
        // that tiny downward penetration into the same collision pass as the
        // horizontal motion or MoveAndCollide stops on the floor and loses X.
        if (_ai007State.OnFloor && moveVy > 0f)
            moveVy = 0f;
        if (stepUp)
        {
            var land = MoveAndCollide(Vector3.Down * (Constants.BlockSize + 0.04f));
            if (land != null && land.GetNormal().Y > 0.5f)
            {
                landed = true;
                _ai007State.VelocityYPx = 0f;
            }
        }
        else if (MathF.Abs(moveVy) > 0.00001f)
        {
            Vector3 verticalMotion = new(0f, -moveVy * px, 0f);
            var collision = MoveAndCollide(verticalMotion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (normal.Y > 0.5f)
                {
                    landed = true;
                    _ai007State.VelocityYPx = 0f;
                    _ai007State.CollideY = true;
                }
                else if (normal.Y < -0.5f)
                {
                    _ai007State.VelocityYPx = 0f;
                    _ai007State.CollideY = true;
                }
            }
        }
        bool floorProbe = landed || TestMove(GlobalTransform,
            Vector3.Down * 0.05f);
        if (floorProbe && _ai007State.VelocityYPx >= 0f)
        {
            _ai007State.OnFloor = true;
            _ai007State.VelocityYPx = 0f;
            _ai007State.CollideY = true;
        }
        else
        {
            _ai007State.OnFloor = false;
        }
        if (collidedX && _ai007State.VelocityXPx != 0f)
            _ai007State.VelocityXPx = 0f;

        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y,
            _ai007ZLock);
        _ai007State.PositionXPx = GlobalPosition.X / px;
        _ai007State.PositionYPx = -GlobalPosition.Y / px;

        Velocity = new Vector3(_ai007State.VelocityXPx * px * 60f,
            -_ai007State.VelocityYPx * px * 60f, 0f);
        _ai007PrevPosition = GlobalPosition;
        _ai007PrevVelocityXPx = _ai007State.VelocityXPx;
        _ai007PrevVelocityYPx = _ai007State.VelocityYPx;
        _ai007HasPrevPosition = true;

        if (_ai007DoorToClose != null &&
            (!GodotObject.IsInstanceValid(_ai007DoorToClose) ||
             _ai007DoorToClose.IsQueuedForDeletion()))
            _ai007DoorToClose = null;
        if (_ai007DoorToClose != null && main != null &&
            Mathf.Abs(_ai007DoorToClose.GlobalPosition.X - GlobalPosition.X) >
                1.5f)
        {
            if (_ai007DoorToClose.TryCloseDoor(main, false))
                Ai007DoorInteractions++;
            _ai007DoorToClose = null;
        }
        UpdateAi007ShimmerCharge();
    }

    private static bool Ai007IsTalkState(float ai0) =>
        ai0 is 6f or 7f or 18f or 19f;

    private bool Ai007IsOnFloorProbe() =>
        IsOnFloor() || TestMove(GlobalTransform, Vector3.Down * 0.05f);

    private bool Ai007HasLineOfSight(Main? main, Vector3 targetWorld)
    {
        if (main?.Terrain == null) return true;
        Vector3 origin = GlobalPosition;
        Vector3 delta = targetWorld - origin;
        float dist = delta.Length();
        if (dist < 0.001f) return true;
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return true;
        var hit = tool.Raycast(origin, delta / dist, dist);
        return hit == null || hit.Distance > 0.2f;
    }

    private Terraria3D.PlacedHouseItem? FindAi007DoorAhead(Main main,
        Vector3 worldPos, int direction)
    {
        var tree = GetTree();
        if (tree == null) return null;
        Terraria3D.PlacedHouseItem? best = null;
        float bestDist = 999f;
        foreach (Node node in tree.GetNodesInGroup("placed_doors"))
        {
            if (node is not Terraria3D.PlacedHouseItem door ||
                door.IsQueuedForDeletion() || door.GetParent() != main)
                continue;
            float dx = (door.GlobalPosition.X - worldPos.X) * direction;
            float dy = door.GlobalPosition.Y - worldPos.Y;
            float dz = Mathf.Abs(door.GlobalPosition.Z - worldPos.Z);
            if (dx < -0.15f || dx > 0.8f || Mathf.Abs(dy) > 1.6f ||
                dz > 1.2f) continue;
            float dist = Mathf.Abs(dx) + Mathf.Abs(dy);
            if (dist < bestDist)
            {
                bestDist = dist;
                best = door;
            }
        }
        return best;
    }

    private bool ComputeAi007AvoidFalling(Main? main, VoxelTool? tool,
        int centerTileX, int tileZ, int aheadTileX, int feetCellY,
        int direction, int homeFloorX, Ai007Town.Profile profile)
    {
        bool scanFoundSolid = false;
        bool scanFoundLava = false;
        int liquidTiles = 0;
        for (int j = -1; j <= 4; j++)
        {
            int cellY = feetCellY - j;
            if (Ai007IsLiquid(main, aheadTileX, cellY, tileZ))
            {
                liquidTiles++;
                if (Ai007IsLava(main, aheadTileX, cellY, tileZ))
                {
                    scanFoundLava = true;
                    break;
                }
            }
            if (Ai007IsSolid(main, tool, aheadTileX, cellY, tileZ))
            {
                scanFoundSolid = true;
                break;
            }
        }
        bool withinHome35 = Math.Abs(centerTileX - homeFloorX) <= 35;
        return Ai007Town.ShouldAvoidFalling(profile.IsTownCritter,
            withinHome35, direction, centerTileX, homeFloorX,
            scanFoundSolid, scanFoundLava, liquidTiles,
            (int)profile.HeightPx);
    }

    private static bool Ai007AttackTypeZero(int npcId) => npcId is
        38 or 17 or 107 or 124 or 18 or 369 or 453 or 208 or 142 or 588 or
        550 or 633;

    private void ApplyAi007SocialPartnerSignal(Npc partner, float ai0,
        float timer, int direction, float localAi2, float localAi3)
    {
        if (!partner._ai007Active || partner.IsDead) return;
        partner._ai007State.Ai0 = ai0;
        partner._ai007State.Ai1 = timer;
        partner._ai007State.Ai2 = 0f;
        partner._ai007State.Direction = direction == 0 ? 1 : direction;
        partner._ai007State.SpriteDirection = partner._ai007State.Direction;
        partner._ai007State.LocalAi2 = localAi2;
        partner._ai007State.LocalAi3 = localAi3;
    }

    private Npc? FindAi007SocialPartner(Main? main, bool requireNonPet,
        out bool isPet, out int direction)
    {
        isPet = false;
        direction = 1;
        var tree = GetTree();
        if (main == null || tree == null) return null;
        Npc? best = null;
        int bestOrder = int.MaxValue;
        float px = Ai007Town.Pixel;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc other || ReferenceEquals(other, this) ||
                !GodotObject.IsInstanceValid(other) || other.IsQueuedForDeletion() ||
                other.IsDead || !other._ai007Active) continue;
            if (requireNonPet && other._ai007Profile.IsTownPet) continue;
            if (other.Talking) continue;
            if (other._ai007State.Ai0 > 1.5f ||
                other._ai007State.Ai0 >= 0.5f &&
                    other._ai007State.Ai1 > 200f ||
                other._ai007State.Wet) continue;
            float distPx = other.GlobalPosition.DistanceTo(GlobalPosition) / px;
            if (distPx <= 20f || distPx >= 100f) continue;
            if (!Ai007HasLineOfSight(main, other.GlobalPosition)) continue;
            int order = other.GetIndex();
            if (order < bestOrder)
            {
                bestOrder = order;
                best = other;
            }
        }
        if (best != null)
        {
            isPet = best._ai007Profile.IsTownPet;
            direction = best.GlobalPosition.X > GlobalPosition.X ? 1 : -1;
        }
        return best;
    }

    private bool FindAi007InteractableAhead(Main? main, int direction)
    {
        var tree = GetTree();
        if (main == null || tree == null) return false;
        float floorWorldY = GlobalPosition.Y - _ai007HalfHeightWorld;
        foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
        {
            if (node is not Terraria3D.PlacedHouseItem item ||
                item.IsQueuedForDeletion() || item.GetParent() != main ||
                !IsAi007InteractableFurniture(item.FurnitureId)) continue;
            Vector3 delta = item.GlobalPosition - GlobalPosition;
            float ahead = delta.X * direction;
            if (ahead < 0.05f || ahead > 0.9f) continue;
            if (Mathf.Abs(delta.Z) > 0.85f) continue;
            if (Mathf.Abs(item.GlobalPosition.Y - floorWorldY) > 0.95f)
                continue;
            return true;
        }
        return false;
    }

    private static bool IsAi007InteractableFurniture(string id) =>
        Terraria3D.PlacedHouseItem.IsTableSurfaceFurniture(id) ||
        Terraria3D.PlacedHouseItem.IsChairFurniture(id) ||
        Terraria3D.PlacedHouseItem.IsLightSourceFurniture(id) ||
        Terraria3D.PlacedHouseItem.IsSignFurniture(id) ||
        id.Contains("Chest", StringComparison.Ordinal) ||
        id.Contains("Dresser", StringComparison.Ordinal) ||
        id.Contains("Bookcase", StringComparison.Ordinal) ||
        id.Contains("Workbench", StringComparison.OrdinalIgnoreCase) ||
        id.Contains("Furnace", StringComparison.Ordinal) ||
        id.Contains("Anvil", StringComparison.Ordinal) ||
        id.Contains("Sink", StringComparison.Ordinal) ||
        id.Contains("Bathtub", StringComparison.Ordinal) ||
        id.Contains("Toilet", StringComparison.Ordinal) ||
        id.Contains("Statue", StringComparison.Ordinal) ||
        id.Contains("Fountain", StringComparison.Ordinal) ||
        id is "Barrel" or "TrashCan" or "Book" or "Telescope" or
            "PicnicTable" or "PicnicBlanket" or "TrainingDummy" or
            "TargetDummy";

    /// <summary>
    /// Vanilla AI_007_TownEntities 44801-44948: every tick recompute max life,
    /// defense, damage multiplier and attack-chance multiplier from Combat
    /// Books, all downed bosses, Hardmode, Skyblock lowTiles, Cyborg 209,
    /// Tipsy and Dryad's Blessing (buff 165).
    /// </summary>
    private void ApplyAi007ProgressionStats(Main? main)
    {
        if (Health == null || !_ai007StatsBaseCaptured) return;
        int baseDefense = _ai007Profile.NpcId == 441 &&
            string.Equals(GivenName, "Andrew", StringComparison.Ordinal)
                ? 200
                : _ai007BaseDefense;
        var ctx = Ai007Town.BuildWorldProgressionContext(main,
            _ai007Profile.NpcId, _ai007BaseMaxHealth, baseDefense,
            DryadWardActive, TipsyActive);
        var stats = Ai007Town.ComputeProgressionStats(in ctx);
        int oldMax = Health.MaxHealth;
        bool wasFull = Health.CurrentHealth >= oldMax;
        Health.MaxHealth = stats.MaxHealth;
        Health.Defense = stats.Defense;
        if (stats.MaxHealth > oldMax && wasFull)
            Health.CurrentHealth = stats.MaxHealth;
        else if (Health.CurrentHealth > stats.MaxHealth)
            Health.CurrentHealth = stats.MaxHealth;
        if (_ai007Profile.NpcId == 20 && WorldPlan.InfectedSeed)
        {
            Immortal = true;
            Health.Defense = 99999;
            Health.CurrentHealth = Health.MaxHealth;
        }
        else if (Immortal && _ai007Profile.NpcId == 20)
        {
            Immortal = false;
        }
        _ai007AppliedCombatBooks =
            (main?.CombatBookUsed == true ? 1 : 0) +
            (main?.CombatBookVolumeTwoUsed == true ? 1 : 0);
        Ai007CombatDamageScale = stats.DamageScale;
        Ai007CombatChanceScale = stats.ChanceScale;
    }

    /// <summary>
    /// Vanilla NPC.CheckLifeRegen (77631-77654): town NPCs slowly heal while
    /// below max life; Dryad's Blessing adds +10 and Guide/Cyborg have
    /// type bonuses. Every 181 accumulated points heals 1 life.
    /// </summary>
    private void TickAi007FriendlyRegen()
    {
        if (Health == null || IsDead ||
            Health.CurrentHealth >= Health.MaxHealth) return;
        int num = 1;
        if (DryadWardActive) num += 10;
        if (_ai007Profile.NpcId == 22) num += 5;
        if (_ai007Profile.NpcId == 209) num += 9;
        _ai007FriendlyRegen += num;
        if (_ai007FriendlyRegen > 180)
        {
            _ai007FriendlyRegen = 0;
            Health.CurrentHealth = Math.Min(Health.MaxHealth,
                Health.CurrentHealth + 1);
            Ai007FriendlyRegenHeals++;
        }
    }

    private Terraria3D.PlacedHouseItem? FindAi007Chair(Main main,
        Vector3 anchor, out int direction)
    {
        direction = 1;
        var tree = GetTree();
        if (tree == null) return null;
        Terraria3D.PlacedHouseItem? best = null;
        float bestDist = float.MaxValue;
        foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
        {
            if (node is not Terraria3D.PlacedHouseItem item ||
                item.IsQueuedForDeletion() || item.GetParent() != main ||
                !Terraria3D.PlacedHouseItem.IsChairFurniture(item.FurnitureId))
                continue;
            Vector3 delta = item.GlobalPosition - anchor;
            if (Mathf.Abs(delta.Y) > 1.3f || Mathf.Abs(delta.Z) > 0.95f ||
                Mathf.Abs(delta.X) > 0.95f) continue;
            // Do not pick a seat occupied by another town NPC (vanilla scans
            // sittingManager/ai0==5 town NPCs at the same bottom tile).
            bool occupied = false;
            foreach (Node npcNode in tree.GetNodesInGroup("npc"))
            {
                if (npcNode is not Npc other || ReferenceEquals(other, this) ||
                    !GodotObject.IsInstanceValid(other) || other.IsDead)
                    continue;
                if (other._ai007Active && other._ai007State.Ai0 == 5f &&
                    other.GlobalPosition.DistanceTo(item.GlobalPosition) < 0.7f)
                {
                    occupied = true;
                    break;
                }
            }
            if (occupied) continue;
            float d = Mathf.Abs(delta.X) + Mathf.Abs(delta.Y) +
                Mathf.Abs(delta.Z);
            if (d < bestDist)
            {
                bestDist = d;
                best = item;
                direction = item.GlobalPosition.X >= anchor.X ? 1 : -1;
            }
        }
        return best;
    }

    private Npc? FindAi007InjuredTownNpc(Main? main, out int direction)
    {
        direction = 1;
        var tree = GetTree();
        if (main == null || tree == null) return null;
        Npc? best = null;
        int bestMissing = 0;
        float px = Ai007Town.Pixel;
        foreach (Node node in tree.GetNodesInGroup("npc"))
        {
            if (node is not Npc other ||
                !GodotObject.IsInstanceValid(other) || other.IsQueuedForDeletion() ||
                other.IsDead || !other._ai007Active || other.Health == null ||
                other.Health.MaxHealth <= 0) continue;
            int missing = other.Health.MaxHealth - other.Health.CurrentHealth;
            if (missing <= 0) continue;
            float distPx = other.GlobalPosition.DistanceTo(GlobalPosition) / px;
            if (distPx >= 500f) continue;
            if (!Ai007HasLineOfSight(main, other.GlobalPosition)) continue;
            if (missing > bestMissing)
            {
                bestMissing = missing;
                best = other;
            }
        }
        if (best != null)
            direction = best.GlobalPosition.X > GlobalPosition.X ? 1 : -1;
        return best;
    }

    private void SpawnAi007HealProjectile(Main? main, Npc target)
    {
        if (main == null || !GodotObject.IsInstanceValid(target)) return;
        float px = Ai007Town.Pixel;
        int dir = _ai007State.Direction == 0 ? 1 : _ai007State.Direction;
        float originX = GlobalPosition.X + dir * 16f * px;
        float originY = GlobalPosition.Y + 2f * px;
        Vector3 origin = new(originX, originY, _ai007ZLock);
        // Screen +Y is down, so target.Center + (0,-20 screen) maps to
        // world Y + 20px above the target center (GlobalPosition is center).
        float sx = originX / px;
        float sy = -originY / px;
        float tx = target.GlobalPosition.X / px;
        float ty = -target.GlobalPosition.Y / px - 20f;
        float dx = tx - sx;
        float dy = ty - sy;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float vx, vy;
        if (len > 0.00001f)
        {
            vx = dx / len;
            vy = dy / len;
        }
        else
        {
            vx = 0f;
            vy = 0f;
        }
        if (float.IsNaN(vx) || float.IsNaN(vy) ||
            MathF.Sign(vx) != dir || vx == 0f)
        {
            vx = dir;
            vy = -1f;
        }
        vx *= 8f;
        vy *= 8f;
        var projectile = TownHealProjectile.Spawn(main, target, origin,
            vx, vy);
        if (projectile != null)
            Ai007HealProjectilesFired++;
    }

    private Ai007Town.DangerScanResult ScanAi007Danger(Main? main,
        float selfCenterXPx, float selfCenterYPx, bool talking)
    {
        _ai007ThreatCandidates.Clear();
        _ai007StinkyPlayers.Clear();
        var tree = GetTree();
        float px = Ai007Town.Pixel;
        if (tree != null)
        {
            int slot = 1;
            foreach (Node node in tree.GetNodesInGroup("enemy"))
            {
                if (node is not Enemy enemy ||
                    !GodotObject.IsInstanceValid(enemy) ||
                    enemy.IsQueuedForDeletion() || enemy.IsDead) continue;
                float ex = enemy.GlobalPosition.X / px;
                float ey = -enemy.GlobalPosition.Y / px;
                float dx = ex - selfCenterXPx;
                float dy = ey - selfCenterYPx;
                float dist = MathF.Sqrt(dx * dx + dy * dy);
                bool canHitLine = Ai007HasLineOfSight(main,
                    enemy.GlobalPosition);
                Ai007TargetExtentsPx(enemy, out float targetW,
                    out float targetH);
                bool friendly = enemy.ContactDamage <= 0;
                bool chaseable = enemy.ContactDamage > 0 &&
                    enemy.Health != null && enemy.Health.MaxHealth > 5 &&
                    !enemy.DamageImmune && !enemy.Immortal;
                _ai007ThreatCandidates.Add(new Ai007Town.ThreatCandidate
                {
                    Slot = slot++,
                    CenterXPx = ex,
                    CenterYPx = ey,
                    Active = true,
                    IsCritterThatCanTurnOnPlayer = false,
                    IsType690 = false,
                    Friendly = friendly,
                    Stinky = enemy.HasDebuff("Stinky"),
                    DistancePx = dist,
                    NoTileCollide = enemy.IsFlying,
                    CanHitLine = canHitLine,
                    IsSkeleton = IsAi007SkeletonType(enemy.TypeId),
                    Chaseable = chaseable,
                    WidthPx = targetW,
                    HeightPx = targetH,
                });
            }
            int playerSlot = 1000;
            foreach (Node node in tree.GetNodesInGroup("player"))
            {
                if (node is not Player p || !GodotObject.IsInstanceValid(p))
                    continue;
                float pxX = p.GlobalPosition.X / px;
                float pxY = -p.GlobalPosition.Y / px;
                float dx = pxX - selfCenterXPx;
                float dy = pxY - selfCenterYPx;
                _ai007StinkyPlayers.Add(
                    new Ai007Town.StinkyPlayerCandidate
                    {
                        Slot = playerSlot++,
                        Active = !p.IsQueuedForDeletion(),
                        Dead = p.IsDead,
                        Stinky = p.HasBuff("Stinky"),
                        CenterXPx = pxX,
                        CenterYPx = pxY,
                        DistancePx = MathF.Sqrt(dx * dx + dy * dy),
                    });
            }
        }
        return Ai007Town.ScanDanger(_ai007Profile, selfCenterXPx,
            selfCenterYPx, talking,
            CollectionsMarshal.AsSpan(_ai007ThreatCandidates),
            CollectionsMarshal.AsSpan(_ai007StinkyPlayers));
    }

    private static bool IsAi007SkeletonType(string typeId) =>
        typeId.Contains("Skeleton", StringComparison.Ordinal) ||
        typeId is "AngryBones" or "DarkCaster" or "BoneSerpent" or
            "Skeletron" or "SkeletronHead" or "SkeletronHand" or
            "SkeletronPrime";

    private static void Ai007TargetExtentsPx(Node3D target,
        out float widthPx, out float heightPx)
    {
        float px = Ai007Town.Pixel;
        float halfW = 0.45f;
        float halfH = 0.95f;
        var collider = target.GetNodeOrNull<CollisionShape3D>("HitCollider");
        if (collider?.Shape is CapsuleShape3D capsule)
        {
            halfW = capsule.Radius;
            halfH = capsule.Height * 0.5f;
        }
        else if (collider?.Shape is BoxShape3D box)
        {
            halfW = box.Size.X * 0.5f;
            halfH = box.Size.Y * 0.5f;
        }
        else if (collider?.Shape is SphereShape3D sphere)
        {
            halfW = sphere.Radius;
            halfH = sphere.Radius;
        }
        widthPx = halfW * 2f / px;
        heightPx = halfH * 2f / px;
    }

    private void SpawnAi007RangedAttack(Main? main)
    {
        if (main == null || !GodotObject.IsInstanceValid(main)) return;
        float px = Ai007Town.Pixel;
        int count = Math.Max(1, _ai007State.AttackProjectileCount);
        Ai007LastSpawnedDamage = _ai007State.AttackProjectileDamage;
        float baseVx = _ai007State.AttackProjectileVelocityXPx;
        float baseVy = _ai007State.AttackProjectileVelocityYPx;
        float jitter = _ai007State.AttackProjectileRandomSpreadPx;
        float burstSpread = _ai007State.AttackProjectileSpreadPx;
        int timeLeft = _ai007State.AttackProjectileTimeLeftTicks;
        float extraAi1 = _ai007State.AttackProjectileExtraAi1;
        Vector3 origin;
        if (_ai007State.AttackProjectileSpawnAtTarget)
        {
            float cx = _ai007State.AttackTargetCenterXPx;
            float cy = _ai007State.AttackTargetCenterYPx;
            float w = Mathf.Max(1f, _ai007State.AttackTargetWidthPx);
            float h = Mathf.Max(1f, _ai007State.AttackTargetHeightPx);
            float scale = _ai007State.AttackTargetRandomScale;
            float left = cx - w * 0.5f;
            float top = cy - h * 0.5f;
            int retries = Math.Max(1, _ai007State.AttackTargetRetries);
            float sx = left;
            float sy = top;
            using var tool = main.Terrain?.GetVoxelTool();
            for (int i = 0; i < retries; i++)
            {
                float rx = (float)GD.RandRange(0f, 1f);
                float ry = (float)GD.RandRange(0f, 1f);
                if (scale > 1f)
                {
                    sx = left - w * 2f + w * rx * scale;
                    sy = top - h * 2f + h * ry * scale;
                }
                else
                {
                    sx = left + w * rx * scale;
                    sy = top + h * ry * scale;
                }
                Vector3 probe = new(sx * px, -sy * px, _ai007ZLock);
                Vector3 localProbe = main.Terrain != null
                    ? main.Terrain.ToLocal(probe) : Vector3.Zero;
                if (tool == null || main.Terrain == null ||
                    !Ai007IsSolid(main, tool,
                        Mathf.FloorToInt(localProbe.X),
                        Mathf.FloorToInt(localProbe.Y),
                        Mathf.FloorToInt(localProbe.Z)))
                    break;
            }
            origin = new Vector3(sx * px, -sy * px, _ai007ZLock);
            for (int i = 0; i < count; i++)
            {
                TownAttackProjectile.Spawn(main, this,
                    _ai007State.AttackProjectileId,
                    _ai007State.AttackProjectileDamage,
                    _ai007State.AttackProjectileKnockback,
                    origin, 0f, 0f, timeLeft, extraAi1);
                Ai007RangedShots++;
            }
            return;
        }
        origin = new Vector3(
            _ai007State.AttackTargetCenterXPx * px,
            -_ai007State.AttackTargetCenterYPx * px,
            _ai007ZLock);
        for (int i = 0; i < count; i++)
        {
            float vx = baseVx;
            float vy = baseVy;
            if (burstSpread > 0f)
            {
                vx += (float)GD.RandRange(-burstSpread, burstSpread);
                vy += (float)GD.RandRange(-burstSpread, burstSpread);
            }
            if (jitter > 0f)
            {
                vx += (float)GD.RandRange(-jitter, jitter);
                vy += (float)GD.RandRange(-jitter, jitter);
            }
            TownAttackProjectile.Spawn(main, this,
                _ai007State.AttackProjectileId,
                _ai007State.AttackProjectileDamage,
                _ai007State.AttackProjectileKnockback,
                origin, vx, vy, timeLeft, extraAi1);
            Ai007RangedShots++;
        }
    }

    private void ApplyAi007MeleeSwing(Main? main)
    {
        Ai007MeleeSwings++;
        int damage = _ai007State.AttackDamage;
        if (damage <= 0) return;
        var tree = GetTree();
        if (tree == null) return;
        float px = Ai007Town.Pixel;
        float rectX = _ai007State.AttackSwingRectXPx;
        float rectY = _ai007State.AttackSwingRectYPx;
        float rectW = _ai007State.AttackSwingRectWidthPx;
        float rectH = _ai007State.AttackSwingRectHeightPx;
        int dir = _ai007State.AttackDirection == 0
            ? 1 : _ai007State.AttackDirection;
        float immuneSeconds = (MathF.Max(0f, _ai007State.Ai1) + 2f) / 60f;
        foreach (Node node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not Enemy target ||
                !GodotObject.IsInstanceValid(target) ||
                target.IsQueuedForDeletion() || target.IsDead ||
                target.DamageImmune || target.ContactDamage <= 0 ||
                target.Health == null || target.Health.MaxHealth <= 5)
                continue;
            if (MathF.Abs(target.GlobalPosition.Z -
                GlobalPosition.Z) > 1.5f) continue;
            if (!target.IsFlying &&
                !Ai007HasLineOfSight(main, target.GlobalPosition)) continue;
            float halfW = 0.45f;
            float halfH = 0.95f;
            if (target.HitCollider?.Shape is CapsuleShape3D capsule)
            {
                halfW = capsule.Radius;
                halfH = capsule.Height * 0.5f;
            }
            else if (target.HitCollider?.Shape is BoxShape3D box)
            {
                halfW = box.Size.X * 0.5f;
                halfH = box.Size.Y * 0.5f;
            }
            else if (target.HitCollider?.Shape is SphereShape3D sphere)
            {
                halfW = sphere.Radius;
                halfH = sphere.Radius;
            }
            float halfWpx = halfW / px;
            float halfHpx = halfH / px;
            float cx = target.GlobalPosition.X / px;
            float cy = -target.GlobalPosition.Y / px;
            if (rectX >= cx + halfWpx || rectX + rectW <= cx - halfWpx ||
                rectY >= cy + halfHpx || rectY + rectH <= cy - halfHpx)
                continue;
            if (target.Health.IsInvincible) continue;
            int hpBefore = target.Health.CurrentHealth;
            target.ReceiveDamage(damage, new Vector3(dir, 0f, 0f),
                _ai007State.AttackKnockback, DamageType.Melee,
                playerAttack: false, respectInvincibility: true,
                crit: false, rollDamageVariance: false,
                armorPenetration: 0, attackerName: null,
                invincibilitySeconds: immuneSeconds);
            if (target.IsDead || target.Health.CurrentHealth < hpBefore)
                Ai007MeleeHits++;
        }
    }

    private void AdvanceAi007Runtime(float delta)
    {
        if (!_ai007Active || !_ai007Initialized) return;
        _ai007TickAccumulator += delta * 60f;
        int steps = Mathf.Min(4, (int)_ai007TickAccumulator);
        _ai007TickAccumulator -= steps;
        for (int i = 0; i < steps && !IsDead; i++)
            StepAi007RuntimeTick();
    }

    private void UpdateAi007ShimmerCharge()
    {
        if (!_ai007Active || _ai007State.Ai0 == 25f ||
            !ShimmerTownNpcIds.ContainsKey(TypeId))
            return;
        if (IsInShimmer())
        {
            _ai007State.ShimmerTransparency = Mathf.Min(1f,
                _ai007State.ShimmerTransparency + 0.01f);
            if (_ai007State.ShimmerTransparency > 0.9f)
            {
                _ai007State.Ai0 = 25f;
                _ai007State.Ai1 = 0f;
                _ai007State.Ai2 = 0f;
                _ai007State.Ai3 = 0f;
                _ai007State.ShimmerTransparency = 0.89f;
                _ai007State.VelocityXPx = 0f;
                _ai007ShimmerImmuneActive = true;
                DamageImmune = true;
            }
        }
        else if (_ai007State.ShimmerTransparency > 0f)
        {
            _ai007State.ShimmerTransparency = Mathf.Max(0f,
                _ai007State.ShimmerTransparency - 0.001f);
        }
    }

    private bool TryFindAi007ShimmerLandingSpot(Main? main, Vector3 anchor,
        out Vector3 target)
    {
        target = anchor;
        var terrain = main?.Terrain;
        var fluids = main?.FluidSystem;
        if (terrain == null || fluids == null) return false;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return false;
        float px = Ai007Town.Pixel;
        float widthPx = _ai007WidthWorld / px;
        float heightPx = _ai007HalfHeightWorld * 2f / px;
        float widthLocal = _ai007WidthWorld / Constants.BlockSize;
        float heightLocal = _ai007HalfHeightWorld * 2f / Constants.BlockSize;

        bool BoxHasSolid(Vector3 worldCenter, float worldHeight)
        {
            Vector3 local = terrain.ToLocal(worldCenter);
            float hw = widthLocal * 0.5f;
            float hh = worldHeight / Constants.BlockSize * 0.5f;
            int x0 = Mathf.FloorToInt(local.X - hw + 0.001f);
            int x1 = Mathf.FloorToInt(local.X + hw - 0.001f);
            int y0 = Mathf.FloorToInt(local.Y - hh + 0.001f);
            int y1 = Mathf.FloorToInt(local.Y + hh - 0.001f);
            int z0 = Mathf.FloorToInt(local.Z - hw + 0.001f);
            int z1 = Mathf.FloorToInt(local.Z + hw - 0.001f);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                        if (Blocks.IsSolidModel((int)tool.GetVoxel(
                            new Vector3I(x, y, z)))) return true;
            return false;
        }

        bool BoxHasShimmer(Vector3 worldCenter, float worldHeight)
        {
            Vector3 local = terrain.ToLocal(worldCenter);
            float hw = widthLocal * 0.5f;
            float hh = worldHeight / Constants.BlockSize * 0.5f;
            int x0 = Mathf.FloorToInt(local.X - hw);
            int x1 = Mathf.FloorToInt(local.X + hw);
            int y0 = Mathf.FloorToInt(local.Y - hh);
            int y1 = Mathf.FloorToInt(local.Y + hh);
            int z0 = Mathf.FloorToInt(local.Z);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z0; z++)
                    {
                        if (fluids.GetFluidAt(terrain.ToGlobal(
                            new Vector3(x + 0.5f, y + 0.5f, z + 0.5f))) ==
                            FluidType.Shimmer)
                            return true;
                    }
            return false;
        }

        bool SpotFree(int tileX, int tileY, out Vector3 world)
        {
            float topScreenX = tileX * 16f - widthPx * 0.5f;
            float topScreenY = tileY * 16f - heightPx;
            float centerScreenX = topScreenX + widthPx * 0.5f;
            float centerScreenY = topScreenY + heightPx * 0.5f;
            world = new Vector3(centerScreenX * px, -centerScreenY * px,
                _ai007ZLock);
            if (BoxHasSolid(world, _ai007HalfHeightWorld * 2f)) return false;
            // Landing spot must have solid support within 100px below feet.
            Vector3 supportCenter = world - Vector3.Up *
                (_ai007HalfHeightWorld * 0.5f + 50f * px);
            if (!BoxHasSolid(supportCenter, 100f * px)) return false;
            // Reject if any shimmer exists in the landing height + 100px below.
            float totalHeight = _ai007HalfHeightWorld * 2f + 100f * px;
            Vector3 wetCenter = world - Vector3.Up * (50f * px);
            if (BoxHasShimmer(wetCenter, totalHeight)) return false;
            return true;
        }

        bool FindSpotWithoutShimmer(int startX, int startY, int expand,
            out Vector3 found)
        {
            found = default;
            for (int i = 0; i < expand; i++)
            {
                if (SpotFree(startX - i, startY - expand, out found)) return true;
                if (SpotFree(startX + i, startY - expand, out found)) return true;
                if (SpotFree(startX - i, startY + expand, out found)) return true;
                if (SpotFree(startX + i, startY + expand, out found)) return true;
            }
            for (int j = 0; j < expand; j++)
            {
                if (SpotFree(startX - expand, startY - j, out found)) return true;
                if (SpotFree(startX + expand, startY - j, out found)) return true;
                if (SpotFree(startX - expand, startY + j, out found)) return true;
                if (SpotFree(startX + expand, startY + j, out found)) return true;
            }
            return false;
        }

        float centerScreenX = GlobalPosition.X / px;
        float bottomScreenY = (-GlobalPosition.Y / px) + heightPx * 0.5f;
        int curX = Mathf.FloorToInt(centerScreenX / 16f);
        int curY = Mathf.FloorToInt(bottomScreenY / 16f);
        bool bro = !HasMovedIn &&
            (!_ai007HasHomeFloor || _ai007HomeFloorX < 0);

        for (int i = 1; i < 30; i += 2)
            if (FindSpotWithoutShimmer(curX, curY, i, out target))
                return true;
        if (_ai007HasHomeFloor)
        {
            for (int j = 1; j < 30; j += 2)
                if (FindSpotWithoutShimmer(_ai007HomeFloorX,
                    _ai007HomeFloorY, j, out target))
                    return true;
        }
        int startExp = bro ? 30 : 0;
        for (int k = startExp; k < 60; k += 2)
            if (FindSpotWithoutShimmer(curX, curY, k, out target))
                return true;
        if (_ai007HasHomeFloor)
        {
            for (int l = 30; l < 60; l += 2)
                if (FindSpotWithoutShimmer(_ai007HomeFloorX,
                    _ai007HomeFloorY, l, out target))
                    return true;
        }
        return false;
    }

    private void StepAi007ShimmerTick(Main? main)
    {
        float px = Ai007Town.Pixel;
        DamageImmune = true;
        _ai007ShimmerImmuneActive = true;
        _ai007State.PositionXPx = GlobalPosition.X / px;
        _ai007State.PositionYPx = -GlobalPosition.Y / px;
        var ctx = new Ai007Town.ShimmerContext();
        if (_ai007State.Ai1 == 0f && _ai007State.Ai2 < 1f)
        {
            Vector3 oldPos = GlobalPosition;
            if (TryFindAi007ShimmerLandingSpot(main, oldPos,
                out Vector3 landing))
            {
                GlobalPosition = new Vector3(landing.X, landing.Y,
                    _ai007ZLock);
                ctx.LandingFound = true;
                ctx.LandingDistancePx = landing.DistanceTo(oldPos) / px;
            }
        }
        ctx.WetCollision = Ai007IsWet();
        Ai007Town.StepShimmerState(ref _ai007State, ctx,
            out bool teleported, out bool completed);
        if (teleported)
            Ai007ShimmerTeleports++;
        if (completed)
        {
            TransformWithShimmer();
            Ai007ShimmerTransforms++;
            DamageImmune = false;
            _ai007ShimmerImmuneActive = false;
        }
        Ai007TicksProcessed++;
        _ai007State.PositionXPx = GlobalPosition.X / px;
        _ai007State.PositionYPx = -GlobalPosition.Y / px;

        // Shimmer state 25 vertical motion (same capsule collision as normal).
        Vector3 motion = new(_ai007State.VelocityXPx * px,
            -_ai007State.VelocityYPx * px, 0f);
        if (motion.LengthSquared() > 0.0000000001f)
        {
            var collision = MoveAndCollide(motion);
            if (collision != null)
            {
                Vector3 normal = collision.GetNormal();
                if (normal.Y > 0.5f && _ai007State.VelocityYPx >= 0f)
                    _ai007State.VelocityYPx = 0f;
                else if (normal.Y < -0.5f && _ai007State.VelocityYPx <= 0f)
                    _ai007State.VelocityYPx = 0f;
            }
        }
        bool floorProbe = TestMove(GlobalTransform, Vector3.Down * 0.05f);
        if (floorProbe && _ai007State.VelocityYPx >= 0f)
        {
            _ai007State.OnFloor = true;
            _ai007State.VelocityYPx = 0f;
        }
        else
        {
            _ai007State.OnFloor = false;
        }
        GlobalPosition = new Vector3(GlobalPosition.X, GlobalPosition.Y,
            _ai007ZLock);
        _ai007State.PositionXPx = GlobalPosition.X / px;
        _ai007State.PositionYPx = -GlobalPosition.Y / px;
        Velocity = new Vector3(_ai007State.VelocityXPx * px * 60f,
            -_ai007State.VelocityYPx * px * 60f, 0f);
    }

    public void ResetAi007ForTest(int direction)
    {
        if (!_ai007Active) return;
        float px = Ai007Town.Pixel;
        _ai007State = Ai007Town.InitialState(direction,
            GlobalPosition.X / px, -GlobalPosition.Y / px);
        _ai007State.PositionXPx = GlobalPosition.X / px;
        _ai007State.PositionYPx = -GlobalPosition.Y / px;
        _ai007State.OnFloor = Ai007IsOnFloorProbe();
        _ai007HasPrevPosition = false;
        _ai007TickAccumulator = 0f;
        _ai007ShimmerImmuneActive = false;
        DamageImmune = false;
    }

    public void SetAi007StateForTest(float ai0, float ai1, float ai2,
        float localAi3, int direction, float vx, float vy)
    {
        _ai007State.Ai0 = ai0;
        _ai007State.Ai1 = ai1;
        _ai007State.Ai2 = ai2;
        _ai007State.LocalAi3 = localAi3;
        _ai007State.Direction = direction == 0 ? 1 : direction;
        _ai007State.SpriteDirection = _ai007State.Direction;
        _ai007State.VelocityXPx = vx;
        _ai007State.VelocityYPx = vy;
        _ai007State.CollideX = false;
        _ai007State.CollideY = false;
    }

    public void SetAi007HomeForTest(Vector3 worldPos)
    {
        HomePosition = worldPos;
        _ai007ZLock = worldPos.Z;
        ResolveAi007Home();
    }

    public void AdvanceAi007ForTest(int ticks)
    {
        for (int i = 0; i < ticks && !IsDead && _ai007Active; i++)
            StepAi007RuntimeTick();
    }

}
