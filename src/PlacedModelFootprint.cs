using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

public partial class PlacedHouseItem
{
    private const string FloorModels = "floor_models";

    // TileObjectData styles. X runs across the sprite, Z is one tile deep.
    // Preserve the existing FurnitureDto anchor; even widths extend one extra
    // tile on the right. The selected voxel is always on the lower row.
    internal static Vector2I FloorSize(string id)
    {
        if (!HasModel(id)) return Vector2I.Zero;
        if (IsSideSeat(id) || id.StartsWith("GolfCupFlag", System.StringComparison.Ordinal) ||
            id is "RedRocket" or "GreenRocket" or "BlueRocket" or "YellowRocket" or "LavaLamp" or "FireworkFountain") return new(1, 2);
        if (id == "LampPost") return new(1, 6);
        if (id == "TallGate") return new(1, 5);
        if (id == "ChristmasTree") return new(4, 8);
        if (id is "BunnyCannon" or "ConfettiCannon" or "PortalGunStation") return new(4, 3);
        if (IsWorkbench(id) || id is "Bowl" or "DynastyBowl" or "FancyDishes" or "GlassBowl" or "LeadAnvil" or
            "PiggyBank" or "DjinnLamp" or "FoodPlatter" or "GeyserTrap" or "Trapdoor") return new(2, 1);
        if (id.EndsWith("PlanterBox", System.StringComparison.Ordinal) ||
            id.EndsWith("Platform", System.StringComparison.Ordinal) ||
            id.EndsWith("Shelf", System.StringComparison.Ordinal) ||
            id.EndsWith("PressurePlate", System.StringComparison.Ordinal) ||
            id.StartsWith("WeightedPressurePlate", System.StringComparison.Ordinal) ||
            id.EndsWith("Trap", System.StringComparison.Ordinal) ||
            id.StartsWith("Timer", System.StringComparison.Ordinal) ||
            id.StartsWith("LogicGate_", System.StringComparison.Ordinal) ||
            id.StartsWith("LogicGateLamp_", System.StringComparison.Ordinal) ||
            id.StartsWith("LogicSensor_", System.StringComparison.Ordinal) ||
            id is "Bottle" or "PlaceableHealingPotion" or "PlaceableManaPotion" or "PinkVase" or "Mug" or
                "DynastyCup" or "WineGlass" or "HoneyCup" or "SteampunkCup" or
                "Seashell" or "Starfish" or "LightningWhelkShell" or "TulipShell" or "JunoniaShell" or
                "Present" or "ClayPot" or "PlatinumCandle" or "WaterCandle" or "BlueLight" or "RedLight" or "GreenLight" or
                "PeaceCandle" or "ShadowCandle" or "VolcanoSmall" or "WirePipe" or "WireBulb" or "ProjectilePressurePad" or
                "PixelBox" or "Explosives" or "LandMine" or "GolfCup" or "GolfTee" or
                "Coral" or "CrystalShard" or "Cannonball" or "StinkbugHousingBlocker" or "StinkbugHousingBlockerEcho") return new(1, 1);
        if (id.EndsWith("Clock", System.StringComparison.Ordinal) ||
            id.StartsWith("PottedCrystalPlant", System.StringComparison.Ordinal) ||
            id is "SkywareClock2" or "DungeonClockBlue" or "DungeonClockPink" or "DungeonClockGreen" or
                "PottedForestCedar" or "PottedJungleCedar" or "PottedHallowCedar" or
                "PottedForestTree" or "PottedJungleTree") return new(2, 5);
        if (id is "PottedLavaPlantBramble" or "PottedLavaPlantBulb") return new(3, 5);
        if (id is "PottedHallowTree" or "PottedForestPalm" or "PottedJunglePalm" or "PottedHallowPalm" or
            "PottedForestBamboo" or "PottedJungleBamboo" or "PottedHallowBamboo" or
            "PottedLavaPlantPalm" or "PottedLavaPlantBush" or "PottedLavaPlantTendrils" or "GiantTiki") return new(3, 6);
        if (id.EndsWith("Fountain", System.StringComparison.Ordinal) || id == "Sunflower") return new(2, 4);
        if (id is "Sawmill" or "ImbuingStation" or "DyeVat" or "HeavyWorkBench" or "AlchemyTable" or
            "BewitchingTable" or "Autohammer" or "Extractinator" or "ChlorophyteExtractinator" or
            "BoneWelder" or "GlassKiln" or "HoneyDispenser" or "IceMachine" or "LivingLoom" or
            "SkyMill" or "Solidifier" or "SteampunkBoiler" or "FleshCloningVaat" or
            "LihzahrdFurnace" or "LesionStation" or "PartyMonolith" or "SnowballLauncher" or
            "Chimney" or "VoidVault" or "PortableKiln" or "SillyBalloonMachine" or "WeaponRack") return new(3, 3);
        if (id.EndsWith("Monolith", System.StringComparison.Ordinal) ||
            id.StartsWith("GolfTrophy", System.StringComparison.Ordinal) ||
            id.StartsWith("SillyBalloonTied", System.StringComparison.Ordinal) ||
            id is "Sundial" or "Moondial" or "TargetDummy" or "CatBast" or "SeaweedPlanter" or
                "LawnFlamingo" or "PinWheel" or "WeatherVane" or "PartyBundleOfBalloonTile" or
                "MushroomStatue" or "BoulderStatue" or "DontStarveShaderItem" or "DeadCellsDisplayJar" or
                "Mannequin" or "Womannquin") return new(2, 3);
        if (id.EndsWith("Sink", System.StringComparison.Ordinal) ||
            id == "SpiderSinkSpiderSinkDoesWhateverASpiderSinkDoes" ||
            id.EndsWith("Jar", System.StringComparison.Ordinal) ||
            id is "Tombstone" or "GraveMarker" or "CrossGraveMarker" or "Headstone" or "Gravestone" or "Obelisk" or
                "RichGravestone1" or "RichGravestone2" or "RichGravestone3" or "RichGravestone4" or "RichGravestone5" or
                "Keg" or "CookingPot" or "Cauldron" or "CrystalBall" or "TeaKettle" or "AmmoBox" or "SliceOfCake" or
                "FishBowl" or "GoldGoldfishBowl" or "PupfishBowl" or "GoldButterflyCage" or
                "ShadowOrbReplica" or "CrimsonHeartReplica" or "Safe" or "Sign" or "JackOLantern" or
                "SkullLantern" or "PlatinumCandelabra" or "RepairedLifeCrystal" or "InletPump" or "OutletPump" or
                "ShipInABottle" or "LavaFishbowl" or "PlasmaLamp" or "GardenGnome" or "PartyPresent" or
                "FogMachine" or "VolcanoLarge" or "RepairedManaCrystal" or "TNTBarrel" or "FireworksBox" or
                "Detonator" or "AnnouncementBox" or "DeadCellsPotionStation" or "TatteredWoodSign" or
                "Boulder" or "BouncyBoulder" or "LifeCrystalBoulder" or "RainbowBoulder" or "Poulder" or
                "LavaBoulder" or "SpiderBoulder" or "Ghoulder" or "Lever" or "ArrowSign" or "PaintedArrowSign" or
                "BeeHive" or "RollingCactus" or "ItemFrame" or "RockGolemHead" or "AntlionEggs")
            return new(2, 2);
        if (id.EndsWith("Bookcase", System.StringComparison.OrdinalIgnoreCase) || id is "Throne" or "HatRack") return new(3, 4);
        if (id.EndsWith("Bed", System.StringComparison.Ordinal) || id.EndsWith("Bathtub", System.StringComparison.Ordinal) ||
            id.StartsWith("PicnicTable", System.StringComparison.Ordinal))
            return new(4, 2);
        if (IsBench(id) || id.EndsWith("Table", System.StringComparison.Ordinal) ||
            id.EndsWith("Piano", System.StringComparison.Ordinal) || id == "Bar" ||
            id.EndsWith("Campfire", System.StringComparison.Ordinal) ||
            id is "Loom" or "TinkerersWorkshop" or "BlendOMatic" or "MeatGrinder" or "Hellforge" or "SharpeningStation" or
                "SnailCage" or "GlowingSnailCage" or "FrogCage" or "MouseCage" or "WormCage" or "GrasshopperCage" or
                "GoldFrogCage" or "GoldGrasshopperCage" or "GoldMouseCage" or "GoldWormCage" or
                "CageEnchantedNightcrawler" or "CageBuggy" or "CageGrubby" or "CageSluggy" or "MaggotCage" or
                "RatCage" or "LadybugCage" or "GoldLadybugCage" or "WaterStriderCage" or "GoldWaterStriderCage" or
                "MagmaSnailCage" or "TruffleWormCage" or "StinkbugCage" or
                "CrimsonAltar" or "LihzahrdAltar" or "DemonAltarReplica" or "CrimsonAltarReplica" or
                "BubbleMachine" or "Fireplace" or "DrumSet")
            return new(3, 2);
        if (id.EndsWith("Cage", System.StringComparison.Ordinal)) return new(6, 3);
        // Vanilla tile 105 Statues use Style2xX (2x3, bottom-anchored).
        if (id.EndsWith("Statue", System.StringComparison.Ordinal)) return new(2, 3);
        // Dungeon/Underworld vases are 2x3 tiles (22px art = three 8px rows);
        // tile 100/173 Candelabras use Style2x2.
        if (id.EndsWith("Vase", System.StringComparison.Ordinal)) return new(2, 3);
        if (id.EndsWith("Candelabra", System.StringComparison.Ordinal)) return new(2, 2);
        // Tile 93 Lamps use Style1xX (1x3 floor lamp). DiablostLamp is a hanging
        // lantern variant and table lamps keep their own small-footprint path.
        if (id.EndsWith("Lamp", System.StringComparison.Ordinal) &&
            !id.EndsWith("TableLamp", System.StringComparison.Ordinal) && id != "DiablostLamp")
            return new(1, 3);
        return Vector2I.Zero;
    }

    public Vector2I ModelCells { get; private set; }
    internal Aabb ModelBounds => new(GlobalPosition - new Vector3(ModelCells.X, 0, 1) * (Constants.BlockSize / 2),
        new Vector3(ModelCells.X, ModelCells.Y, 1) * Constants.BlockSize);

    private static bool Inside(Vector3I delta, Vector2I size) =>
        delta.Z == 0 && (uint)(delta.X + (size.X - 1) / 2) < size.X && (uint)delta.Y < size.Y;

    internal static bool IsCellInFloorFootprint(Vector3I delta, Vector2I size) => Inside(delta, size);

    internal static PlacedHouseItem? FloorAt(Main main, Vector3I cell) =>
        main.SpatialIndex.FindFloorModelAt(cell);

    /// <summary>Vanilla tile 380 PlanterBox or tile 78 ClayPot supports every alchemy herb style.</summary>
    internal static bool IsHerbPlanterOrPotAt(Main? main, Vector3I cell)
    {
        if (main == null) return false;
        PlacedHouseItem? item = FloorAt(main, cell);
        return item != null &&
            (item.FurnitureId == "ClayPot" ||
             item.FurnitureId.EndsWith("PlanterBox", System.StringComparison.Ordinal));
    }

    internal static bool FloorFits(Main main, Vector3I origin, Vector2I size)
    {
        for (int x = 0; x < size.X; x++)
        {
            var bottom = origin + Vector3I.Right * (x - (size.X - 1) / 2);
            if (!SupportsFloorAnchor(main, bottom + Vector3I.Down)) return false;
            for (int y = 0; y < size.Y; y++)
            {
                var cell = bottom + Vector3I.Up * y;
                if (main.GetVoxelModel(cell) != 0 || main.SpatialIndex.HasAnyAnchorAt(cell) ||
                    PlacedChest.At(main, cell) != null ||
                    PlacedStation.OccupiesCell(main, cell) ||
                    main.SpatialIndex.FindCrateAt(cell) != null || DoorReservesCell(main, cell) ||
                    BannerAt(main, cell) != null ||
                    main.Walls.MountedAt(cell) != null || main.SpatialIndex.FindFloorModelAt(cell) != null) return false;
            }
        }
        return true;
    }

    private void SetupFloorModel(Vector2I size)
    {
        ModelCells = size;
        AddToGroup(FloorModels);
        if (GetParent() is Main floorMain)
            floorMain.SpatialIndex.RegisterFloorModel(this);
        // Vanilla Main.tileSolid[138/484/664/711/712/713/714/715/716] = true: placed
        // boulders are solid blocks (2x2x1 tiles), never walk-through decorations.
        if (MiningSystem.IsBoulderFurnitureId(FurnitureId))
        {
            float height = size.Y * Constants.BlockSize;
            var body = new StaticBody3D
            {
                Name = "BoulderBody",
                Position = Vector3.Up * (height / 2f),
            };
            body.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D
                {
                    Size = new Vector3(size.X * Constants.BlockSize, height, Constants.BlockSize),
                },
            });
            AddChild(body);
            return;
        }
        // Main.tileSolidTop: 14/469, 18, 19, 87, 101. Bathtubs count for
        // RoomNeeds, but their rim is not a standable platform.
        bool isPlatform = FurnitureId.EndsWith("Platform", System.StringComparison.Ordinal) ||
            FurnitureId.EndsWith("Shelf", System.StringComparison.Ordinal);
        if (!isPlatform && (!IsTableSurfaceFurniture(FurnitureId) || FurnitureId.EndsWith("Bathtub", System.StringComparison.Ordinal))) return;
        float thickness = Constants.BlockSize / 8;
        var top = new StaticBody3D
        {
            Name = "ModelTop",
            Position = Vector3.Up * (size.Y * Constants.BlockSize - thickness / 2),
        };
        top.AddChild(new CollisionShape3D
        {
            Shape = new BoxShape3D { Size = new Vector3(size.X * Constants.BlockSize, thickness, Constants.BlockSize) },
        });
        AddChild(top);
    }

    internal bool TakeFloorModel(Main main, bool supportLoss = false)
    {
        if (IsQueuedForDeletion()) return false;
        // Vanilla WorldGen.KillTile lines 53725: tiles 470 (DisplayDoll) and 475
        // (HatRack) return before breaking while CheckTileBreakability2_ShouldTileSurvive
        // reports the tile entity ContainsItems(). Support-loss framing kills the
        // entity directly without that guard (and without dropping stored items).
        if (!supportLoss && IsMultiSlotDisplayFurniture && HasMultiSlotDisplayContent)
            return false;
        // Vanilla WorldGen.KillTile tiles 395/471/520/698: an occupied display drops its
        // stored item and returns before removing the furniture tile itself.
        if (!supportLoss && HasDisplayContent)
        {
            HandleMiningDisplayContent(main);
            return false;
        }
        if (FurnitureId == "EchoMonolith")
        {
            var net = main.Network;
            if (net is { SessionActive: true, IsClient: true })
                return net.RequestEchoMonolithRemove(VoxelPos);
            if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, ModelBounds.GetCenter()) == null)
                return false;
            if (net is { SessionActive: true, IsHosting: true })
                net.NotifyHostEchoMonolithRemoved(VoxelPos);
            QueueFree();
            CrateSupportChangedForRemovedFloor(main, this);
            SmallDecorSupportChangedForRemovedTable(main, this);
            EchoVisibility.Refresh(main);
            return true;
        }
        if (MiningSystem.IsBoulderFurnitureId(FurnitureId))
            return TakeBoulder(main);
        if (IsSyncedFurniture(FurnitureId))
        {
            var net = main.Network;
            if (net is { SessionActive: true, IsClient: true })
                return net.RequestFurnitureRemove(VoxelPos, FurnitureId);
            if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, ModelBounds.GetCenter()) == null)
                return false;
            if (net is { SessionActive: true, IsHosting: true })
                net.NotifyHostFurnitureRemoved(VoxelPos, FurnitureId);
            QueueFree();
            CrateSupportChangedForRemovedFloor(main, this);
            SmallDecorSupportChangedForRemovedTable(main, this);
            return true;
        }
        if (main.SpawnManager.SpawnDroppedItem(FurnitureId, 1, ModelBounds.GetCenter()) == null)
            return false;
        QueueFree();
        CrateSupportChangedForRemovedFloor(main, this);
        SmallDecorSupportChangedForRemovedTable(main, this);
        return true;
    }

    /// <summary>
    /// Vanilla WorldGen.KillTile + Check2x2 for TileID.Sets.Boulders: a broken or
    /// unsupported 2x2 boulder never drops its item (KillTile_GetItemDrops returns 0 for
    /// 138/484/664/665/711-716) and turns into its rolling hazard projectile at the
    /// 2x2 footprint center (Check2x2 41424-41458).
    /// </summary>
    private bool TakeBoulder(Main main)
    {
        var net = main.Network;
        bool synced = IsSyncedFurniture(FurnitureId);
        if (synced && net is { SessionActive: true, IsClient: true })
            return net.RequestFurnitureRemove(VoxelPos, FurnitureId);
        if (BoulderProjectile.Spawn(main, FurnitureId, ModelBounds.GetCenter(),
                main.Player, VoxelPos) == null)
            return false;
        if (synced && net is { SessionActive: true, IsHosting: true })
            net.NotifyHostFurnitureRemoved(VoxelPos, FurnitureId);
        QueueFree();
        CrateSupportChangedForRemovedFloor(main, this);
        SmallDecorSupportChangedForRemovedTable(main, this);
        return true;
    }

    internal static void FloorSupportChanged(Main main, Vector3I cell)
    {
        // Vanilla WorldGen.CheckPot (47941-47951): pots standing on a mined-out floor
        // shatter with their full SpawnThingsFromPot loot roll, like a pickaxe break.
        if (PotAt(main, cell + Vector3I.Up) is { } potAbove && !PotSupported(main, potAbove.VoxelPos))
            potAbove.TakePot(main);
        if (FloorAt(main, cell + Vector3I.Up) is { } item && item.VoxelPos.Y == cell.Y + 1 &&
            !SupportsFloorAnchor(main, cell))
        {
            if (item.HasDisplayContent && main.Network is not { SessionActive: true, IsClient: true })
                item.DropDisplayContent(main);
            bool removed = item.TakeFloorModel(main, supportLoss: true);
            if (removed && item.IsMultiSlotDisplayFurniture)
                item.ClearMultiSlotContent();
        }
        PlacedStation.SupportChanged(main, cell);
        PlacedChest.SupportChanged(main, cell);
        PlacedPylon.SupportChanged(main, cell);
        SmallDecorSupportChanged(main, cell);
    }

    private static PlacedHouseItem? SmallDecorAtExactAnchor(Main main, Vector3I anchor)
    {
        foreach (Node node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || item.GetParent() != main ||
                item.IsQueuedForDeletion() || !IsSmallDecorModel(item)) continue;
            if (item.VoxelPos == anchor) return item;
        }
        return null;
    }

    /// <summary>
    /// Vanilla tile framing for non-floor decor fixtures (statues/vases/torches/golden
    /// furniture fallback): losing their supporting floor/crate/table cell destroys them
    /// and drops the furniture item.
    /// </summary>
    internal static void SmallDecorSupportChanged(Main main, Vector3I supportCell)
    {
        if (main?.Terrain == null) return;
        PlacedHouseItem? floorItem = SmallDecorAtExactAnchor(main, supportCell + Vector3I.Up);
        if (floorItem != null && !IsHangingFurniture(floorItem.FurnitureId) &&
            !PlacedHouseItem.Supported(main, supportCell))
        {
            main.MiningSystem?.ClearFurnitureDamage(floorItem.VoxelPos, floorItem.FurnitureId);
            floorItem.TakeSmallDecor(main);
        }
        PlacedHouseItem? hangingItem = SmallDecorAtExactAnchor(main, supportCell + Vector3I.Down);
        if (hangingItem != null && IsHangingFurniture(hangingItem.FurnitureId) &&
            !SupportsBanner(main.GetVoxelModel(supportCell)))
        {
            main.MiningSystem?.ClearFurnitureDamage(hangingItem.VoxelPos, hangingItem.FurnitureId);
            hangingItem.TakeSmallDecor(main);
        }
    }

    /// <summary>After a table floor model leaves the world, drop small decor on its top cells.</summary>
    internal static void SmallDecorSupportChangedForRemovedTable(Main main, PlacedHouseItem table)
    {
        if (table.ModelCells == Vector2I.Zero || !HasTableTopSurface(table.FurnitureId)) return;
        int baseX = table.VoxelPos.X - (table.ModelCells.X - 1) / 2;
        int topCellY = table.VoxelPos.Y + table.ModelCells.Y - 1;
        for (int dx = 0; dx < table.ModelCells.X; dx++)
            SmallDecorSupportChanged(main, new Vector3I(baseX + dx, topCellY, table.VoxelPos.Z));
    }

    internal static PlacedHouseItem? TargetFloorModel(Main main, Vector3 from, Vector3 end, float best)
    {
        PlacedHouseItem? nearest = null;
        foreach (var node in main.GetTree().GetNodesInGroup(FloorModels))
        {
            if (node is not PlacedHouseItem item || item.IsQueuedForDeletion() || item.GetParent() != main ||
                !item.ModelBounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(item.ModelBounds.GetCenter());
            if (distance >= best) continue;
            nearest = item;
            best = distance;
        }
        return nearest;
    }

    private static bool IsSmallDecorModel(PlacedHouseItem item) =>
        item.ModelCells == Vector2I.Zero &&
        item.GetParent() is Main &&
        !IsDoorFurniture(item.FurnitureId) &&
        !IsFishingCrate(item.FurnitureId) &&
        !IsPotFurniture(item.FurnitureId) &&
        !item.IsBanner &&
        !PlacedChest.IsStorage(item.FurnitureId) &&
        !PlacedChest.IsTrappedChestItem(item.FurnitureId);

    private static bool IsHangingFurniture(string? id) =>
        !string.IsNullOrEmpty(id) &&
        (id.EndsWith("Chandelier", System.StringComparison.Ordinal) ||
         id.EndsWith("Lantern", System.StringComparison.Ordinal) ||
         id is "DiablostLamp" or "OilRagSconse" or "StarinaBottle" or "Jackelier");

    internal static bool IsSmallDecorItemId(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId) || FloorSize(itemId) != Vector2I.Zero) return false;
        if (itemId is "WoodenDoor" or "GoldenDoor") return false;
        if (IsPanel(itemId) || IsDoorFurniture(itemId) || IsFishingCrate(itemId) ||
            IsPotFurniture(itemId)) return false;
        if (PlacedChest.IsStorage(itemId) || PlacedChest.IsTrappedChestItem(itemId)) return false;
        if (MeshFor(itemId)?.HasMeta("hanging_banner") == true) return false;
        if (IsHangingFurniture(itemId)) return false;
        return true;
    }

    /// <summary>
    /// Non-floor small decor placement requires the same valid floor/crate/table support
    /// used by support-loss framing; hanging fixtures require a solid ceiling above.
    /// </summary>
    internal static bool CanPlaceSmallDecor(Main main, Vector3I cell, string? itemId)
    {
        if (IsHangingFurniture(itemId))
            return SupportsBanner(main.GetVoxelModel(cell + Vector3I.Up));
        if (!IsSmallDecorItemId(itemId)) return true;
        return Supported(main, cell + Vector3I.Down);
    }

    // ── Player seating (vanilla PlayerSittingHelper mapping) ─────────────
    // All placed seats are authored front-on or side-profile rotated +90° so
    // their backrest is on -Z and the seated player faces +Z. Seat heights in
    // metres follow the 8-pixels-per-tile furniture models (seat ~1 tile).
    internal static bool IsSeatFurniture(PlacedHouseItem? item) =>
        item != null && IsChairFurniture(item.FurnitureId);

    internal static bool IsToiletSeat(string id) =>
        id == "GoldenToilet" || id.EndsWith("Toilet", System.StringComparison.Ordinal);

    internal static Vector3 SeatFacingDirection(PlacedHouseItem item) => Vector3.Back; // +Z

    internal static float SeatFacingYaw(PlacedHouseItem item)
    {
        Vector3 forward = SeatFacingDirection(item);
        return Mathf.Atan2(-forward.X, -forward.Z);
    }

    internal static float SeatHeight(string id)
    {
        if (id == "BarStool") return 0.38f;
        if (IsToiletSeat(id)) return 0.42f;
        if (IsBench(id) || id.EndsWith("Sofa", System.StringComparison.Ordinal) ||
            id.EndsWith("Bed", System.StringComparison.Ordinal) ||
            id.StartsWith("PicnicTable", System.StringComparison.Ordinal)) return 0.34f;
        return 0.5f;
    }

    internal static Vector3 SeatAnchorWorld(PlacedHouseItem item) =>
        new(item.GlobalPosition.X, item.GlobalPosition.Y + SeatHeight(item.FurnitureId), item.GlobalPosition.Z);

    internal static Aabb SeatBounds(PlacedHouseItem item)
    {
        if (item.ModelCells != Vector2I.Zero) return item.ModelBounds;
        // WoodenChair (glb) is not in FloorSize yet; vanilla footprint is 1x2.
        float half = Constants.BlockSize * 0.5f;
        return new Aabb(item.GlobalPosition - new Vector3(half, 0f, half),
            new Vector3(Constants.BlockSize, Constants.BlockSize * 2f, Constants.BlockSize));
    }

    internal static Vector3I[] SeatCells(PlacedHouseItem item)
    {
        var size = item.ModelCells;
        if (size == Vector2I.Zero)
            return [item.VoxelPos, item.VoxelPos + Vector3I.Up];
        var cells = new Vector3I[size.X * size.Y];
        int left = (size.X - 1) / 2;
        int index = 0;
        for (int x = -left; x < size.X - left; x++)
            for (int y = 0; y < size.Y; y++)
                cells[index++] = item.VoxelPos + new Vector3I(x, y, 0);
        return cells;
    }

    internal static PlacedHouseItem? SmallDecorAt(Main main, Vector3I cell)
    {
        foreach (var node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || item.GetParent() != main ||
                item.IsQueuedForDeletion() || !IsSmallDecorModel(item)) continue;
            if (cell.X == item.VoxelPos.X && cell.Z == item.VoxelPos.Z &&
                cell.Y >= item.VoxelPos.Y && cell.Y <= item.VoxelPos.Y + 2)
                return item;
        }
        return null;
    }

    internal static PlacedHouseItem? TargetSmallDecor(Main main, Vector3 from, Vector3 end, float best)
    {
        PlacedHouseItem? nearest = null;
        var size = new Vector3(Constants.BlockSize, Constants.BlockSize * 1.5f, Constants.BlockSize);
        foreach (var node in main.GetTree().GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || item.GetParent() != main ||
                item.IsQueuedForDeletion() || !IsSmallDecorModel(item)) continue;
            var bounds = new Aabb(item.GlobalPosition - new Vector3(size.X * 0.5f, 0f, size.Z * 0.5f), size);
            if (!bounds.IntersectsSegment(from, end)) continue;
            float distance = from.DistanceSquaredTo(bounds.GetCenter());
            if (distance >= best) continue;
            nearest = item;
            best = distance;
        }
        return nearest;
    }

    internal bool TakeSmallDecor(Main main)
    {
        if (IsQueuedForDeletion()) return false;
        string dropItemId = FurnitureId switch
        {
            WaterBoltBookFurnitureId => "WaterBolt",
            SwordShrinePedestalFurnitureId =>
                main.Player?.RollSwordShrinePedestalDrop() ?? "EnchantedSword",
            _ => FurnitureId,
        };
        Vector3 dropPosition = GlobalPosition + Vector3.Up * (Constants.BlockSize * 0.4f);
        var net = main.Network;
        if (IsSyncedFurniture(FurnitureId))
        {
            if (net is { SessionActive: true, IsClient: true })
                return net.RequestFurnitureRemove(VoxelPos, FurnitureId);
            if (main.SpawnManager.SpawnDroppedItem(dropItemId, 1, dropPosition) == null)
                return false;
            if (net is { SessionActive: true, IsHosting: true })
                net.NotifyHostFurnitureRemoved(VoxelPos, FurnitureId);
            QueueFree();
            return true;
        }
        if (main.SpawnManager.SpawnDroppedItem(dropItemId, 1, dropPosition) == null)
            return false;
        QueueFree();
        return true;
    }
}
