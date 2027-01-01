using System;
using System.Collections.Generic;
using Godot;

namespace Terraria3D.world;

/// <summary>
/// Runtime streamer for <see cref="WorldSiteRegistry"/> sites in Infinite worlds.
/// Bounded worlds only have Region <c>(0, 0)</c> (materialized once during <see cref="Main._Ready"/>);
/// Infinite worlds stream outer-region chests, torches, stations, fluid volumes (Sky Lakes, Beehive
/// honey, Aether Shimmer, Underworld Lava), and per-dungeon <c>OldMan</c> guardians on demand as the
/// player explores outward.
/// </summary>
public sealed class WorldSiteStreamer
{
    public const int DefaultStreamRadiusVoxels = 220;
    private const double PollIntervalSeconds = 0.5;

    private readonly HashSet<string> _materializedSites = new(StringComparer.Ordinal);
    private double _elapsed;
    private int _lastRegionX = int.MinValue;
    private int _lastRegionZ = int.MinValue;

    public int MaterializedOuterSiteCount
    {
        get
        {
            int count = 0;
            foreach (string key in _materializedSites)
                if (!key.Contains(":0,0", StringComparison.Ordinal))
                    count++;
            return count;
        }
    }

    public bool IsSiteMaterialized(string siteKey) => _materializedSites.Contains(siteKey);

    public void Reset()
    {
        _materializedSites.Clear();
        _elapsed = 0;
        _lastRegionX = int.MinValue;
        _lastRegionZ = int.MinValue;
    }

    /// <summary>Mark Region (0, 0) sites as materialized after Main's primary core setup finishes.</summary>
    public void MarkCoreRegionMaterialized()
    {
        foreach (var site in WorldSiteRegistry.GetRegionSites(0, 0))
            _materializedSites.Add(site.SiteKey);
    }

    public void Tick(Main main, double delta)
    {
        if (WorldPlan.IsBounded || main.Terrain == null || main.Player == null || main.Network?.IsClient == true)
            return;
        _elapsed += delta;
        Vector3 local = main.Terrain.ToLocal(main.Player.GlobalPosition);
        int vx = Mathf.FloorToInt(local.X);
        int vz = Mathf.FloorToInt(local.Z);
        int rx = WorldSiteRegistry.ToRegionCoord(vx);
        int rz = WorldSiteRegistry.ToRegionCoord(vz);
        if (rx == _lastRegionX && rz == _lastRegionZ && _elapsed < PollIntervalSeconds)
            return;
        _elapsed = 0;
        _lastRegionX = rx;
        _lastRegionZ = rz;
        StreamAround(main, vx, vz, DefaultStreamRadiusVoxels);
    }

    /// <summary>Immediately materialize all outer-region sites within <paramref name="radiusVoxels"/> of <c>(vx, vz)</c>.</summary>
    public int StreamAround(Main main, int vx, int vz, int radiusVoxels = DefaultStreamRadiusVoxels)
    {
        if (WorldPlan.IsBounded || main.Terrain == null) return 0;
        var nearby = WorldSiteRegistry.GetSitesNear(vx, vz, radiusVoxels);
        HashSet<string>? existingChests = null;
        int newlyMaterialized = 0;
        for (int i = 0; i < nearby.Count; i++)
        {
            var site = nearby[i];
            if (site.IsPrimaryCore || _materializedSites.Contains(site.SiteKey))
                continue;
            existingChests ??= CollectExistingChestKeys(main);
            if (MaterializeOuterSite(main, site, existingChests))
                newlyMaterialized++;
        }
        return newlyMaterialized;
    }

    /// <summary>Materialize one specific outer-region site (idempotent; skips already-persisted chests).</summary>
    public bool MaterializeSite(Main main, WorldSite site)
    {
        if (site.IsPrimaryCore || _materializedSites.Contains(site.SiteKey) || main.Terrain == null)
            return false;
        var existingChests = CollectExistingChestKeys(main);
        return MaterializeOuterSite(main, site, existingChests);
    }

    private static HashSet<string> CollectExistingChestKeys(Main main)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (main.GetTree() == null) return keys;
        foreach (var node in main.GetTree().GetNodesInGroup("placed_chest"))
            if (node is PlacedChest c && GodotObject.IsInstanceValid(c))
                keys.Add(c.ChestKey);
        if (main.Persistence != null) keys.UnionWith(main.Persistence.HarvestedStructureChests);
        return keys;
    }

    private static string Pick(int seed, uint salt, params string[] pool) =>
        pool[(int)(WorldPlan.HashSeed(seed, salt) % (uint)pool.Length)];

    private bool MaterializeOuterSite(Main main, WorldSite site, HashSet<string> existingChests)
    {
        _materializedSites.Add(site.SiteKey);
        string prefix = site.SiteKey;
        int cx = site.X, cz = site.Z, surf = site.SurfaceY, anchor = site.AnchorY, seed = site.Seed;

        switch (site.Kind)
        {
            case WorldSiteKind.Dungeon:
                {
                    string k1 = $"{prefix}:Dungeon";
                    if (!existingChests.Contains(k1))
                    {
                        main.AddStructureChestInternal(k1, new Vector3I(cx + 3, anchor - 17, cz + 2),
                            (Pick(seed, 0x1001u, "Muramasa", "CobaltShield", "AquaScepter"), 1),
                            ("GoldenKey", 1), ("HealingPotion", 4), ("GoldCoin", 6));
                        existingChests.Add(k1);
                    }
                    string k2 = $"{prefix}:DungeonPink";
                    if (!existingChests.Contains(k2))
                    {
                        main.AddStructureChestInternal(k2, new Vector3I(cx - 8, anchor - 37, cz + 6),
                            (Pick(seed, 0x1002u, "BlueMoon", "Handgun", "Valor"), 1),
                            ("HealingPotion", 4), ("GoldCoin", 8));
                        existingChests.Add(k2);
                    }
                    string k3 = $"{prefix}:DungeonGreen";
                    if (!existingChests.Contains(k3))
                    {
                        main.AddStructureChestInternal(k3, new Vector3I(cx + 8, anchor - 59, cz - 6),
                            (Pick(seed, 0x1003u, "CobaltShield", "AquaScepter", "Muramasa", "MagicMissile"), 1),
                            ("HealingPotion", 5), ("GoldCoin", 10));
                        existingChests.Add(k3);
                    }
                    // Seed stained glass windows, wrought-iron fences, doors, braziers, lanterns & torches.
                    main.ApplyDungeonEntranceDetailsInternal(site);
                    // Vanilla DungeonGenerateBook: Blue vault floor Books tile 50 style 5
                    // (WaterBoltBook) breaks into WaterBolt instead of a chest stand-in.
                    main.AddStructureSmallDecorAtInternal(PlacedHouseItem.WaterBoltBookFurnitureId,
                        new Vector3I(cx + 2, anchor - 17, cz + 2));
                    // Each outer Dungeon has its own independent Old Man until THIS Dungeon's curse is lifted.
                    main.EnsureDungeonOldMan(site);
                    break;
                }
            case WorldSiteKind.JungleTemple:
                {
                    string k1 = $"{prefix}:JungleTemple";
                    if (!existingChests.Contains(k1))
                    {
                        main.AddStructureChestInternal(k1, new Vector3I(cx + 3, anchor - 10, cz + 2),
                            ("LihzahrdPowerCell", 1), ("SolarTabletFragment", 6), ("GreaterHealingPotion", 4), ("GoldCoin", 12));
                        existingChests.Add(k1);
                    }
                    string k2 = $"{prefix}:LihzahrdAltar";
                    if (!existingChests.Contains(k2))
                    {
                        main.AddStructureChestInternal(k2, new Vector3I(cx + 4, anchor - 30, cz + 3),
                            ("SolarTablet", 1), ("LihzahrdPowerCell", 2), ("GreaterHealingPotion", 4));
                        existingChests.Add(k2);
                    }
                    main.AddStructureStationIfMissingInternal("LihzahrdAltar", new Vector3I(cx, anchor - 29, cz));
                    main.AddStructureTorchInternal(new Vector3I(cx - 4, anchor - 26, cz - 4));
                    main.AddStructureTorchInternal(new Vector3I(cx + 4, anchor - 26, cz + 4));
                    break;
                }
            case WorldSiteKind.DesertPyramid:
                {
                    string k1 = $"{prefix}:Pyramid";
                    if (!existingChests.Contains(k1))
                    {
                        main.AddStructureChestInternal(k1, new Vector3I(cx - 2, surf - 11, cz),
                            (Pick(seed, 0x2001u, "SandstorminaBottle", "FlyingCarpet", "PharaohsMask"), 1),
                            ("GoldCoin", 10), ("Torch", 15));
                        existingChests.Add(k1);
                    }
                    string k2 = $"{prefix}:UndergroundDesert";
                    if (!existingChests.Contains(k2))
                    {
                        main.AddStructureChestInternal(k2, new Vector3I(cx, surf - 87, cz),
                            (Pick(seed, 0x2002u, "Extractinator", "MagicMirror", "SandstorminaBottle"), 1),
                            ("Sandstone", 30), ("GoldCoin", 8));
                        existingChests.Add(k2);
                    }
                    main.AddStructureTorchInternal(new Vector3I(cx - 4, surf - 10, cz - 2));
                    main.AddStructureTorchInternal(new Vector3I(cx + 4, surf - 10, cz + 2));
                    break;
                }
            case WorldSiteKind.LivingTree:
                {
                    string k = $"{prefix}:LivingTree";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx + 2, surf - 24, cz + 2),
                            ("LivingWoodWand", 1), ("LeafWand", 1), ("Wood", 50), ("GoldCoin", 3));
                        existingChests.Add(k);
                    }
                    main.AddStructureTorchInternal(new Vector3I(cx - 2, surf - 22, cz - 2));
                    break;
                }
            case WorldSiteKind.SwordShrine:
                {
                    string k = $"{prefix}:SwordShrine";
                    if (!existingChests.Contains(k))
                    {
                        string sword = (WorldPlan.HashSeed(seed, 0x3001u) % 10u) == 0 ? "Terragrim" : "EnchantedSword";
                        main.AddStructureChestInternal(k, new Vector3I(cx, surf - 35, cz),
                            (sword, 1), ("GoldCoin", 5));
                        existingChests.Add(k);
                    }
                    main.AddStructureTorchInternal(new Vector3I(cx - 2, surf - 34, cz));
                    break;
                }
            case WorldSiteKind.GlowingMushroom:
                {
                    string k = $"{prefix}:MushroomCave";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx, anchor - 4, cz),
                            (Pick(seed, 0x4001u, "CloudInABottle", "BandOfRegeneration", "ShoeSpikes"), 1),
                            ("GlowingMushroom", 25), ("GoldCoin", 5));
                        existingChests.Add(k);
                    }
                    main.AddStructureTorchInternal(new Vector3I(cx - 3, anchor - 3, cz));
                    break;
                }
            case WorldSiteKind.Beehive:
                {
                    string k = $"{prefix}:Beehive";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx + 4, anchor - 3, cz),
                            (Pick(seed, 0x5001u, "AnkletoftheWind", "FeralClaws", "Boomstick", "StaffofRegrowth", "FiberglassFishingPole"), 1),
                            ("HoneyBlock", 20), ("GoldCoin", 6));
                        existingChests.Add(k);
                    }
                    main.FluidSystem?.AddVolume($"{prefix}:Honey", FluidType.Honey,
                        main.Terrain.ToGlobal(new Vector3(cx + 0.5f, anchor - 5.2f, cz + 0.5f)),
                        new Vector3(11f * Constants.BlockSize - 0.12f, 2.6f * Constants.BlockSize - 0.06f, 11f * Constants.BlockSize - 0.12f));
                    break;
                }
            case WorldSiteKind.MarbleCave:
                {
                    string k = $"{prefix}:MarbleCave";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx, anchor - 3, cz),
                            (Pick(seed, 0x6001u, "MagicMirror", "BandOfRegeneration", "FlareGun"), 1),
                            ("Marble", 40), ("GoldCoin", 6));
                        existingChests.Add(k);
                    }
                    break;
                }
            case WorldSiteKind.GraniteCave:
                {
                    string k = $"{prefix}:GraniteCave";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx, anchor - 4, cz),
                            (Pick(seed, 0x7001u, "HermesBoots", "CloudInABottle", "ShoeSpikes"), 1),
                            ("Granite", 40), ("GoldCoin", 6));
                        existingChests.Add(k);
                    }
                    break;
                }
            case WorldSiteKind.SpiderCave:
                {
                    string k = $"{prefix}:SpiderCave";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx, anchor - 3, cz),
                            ("WebSlinger", 1), ("LesserHealingPotion", 5), ("GoldCoin", 6));
                        existingChests.Add(k);
                    }
                    break;
                }
            case WorldSiteKind.Aether:
                {
                    int floorY = anchor - WorldPlan.AetherRadiusY / 2;
                    int half = WorldFeatures.AetherPoolHalfXZ;
                    int depth = WorldFeatures.AetherPoolDepth;
                    Vector3 center = main.Terrain.ToGlobal(new Vector3(
                        cx + 0.5f, floorY + 1f - depth * 0.5f, cz + 0.5f));
                    float width = (half * 2 + 1) * Constants.BlockSize - 0.12f;
                    float height = depth * Constants.BlockSize - 0.06f;
                    main.FluidSystem?.AddVolume($"{prefix}:Shimmer", FluidType.Shimmer, center, new Vector3(width, height, width));
                    break;
                }
            case WorldSiteKind.SkyIsland:
                {
                    string k = $"{prefix}:Skyware";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx, anchor + 1, cz),
                            (Pick(seed, 0x8001u, "Starfury", "ShinyRedBalloon", "LuckyHorseshoe", "CelestialMagnet"), 1),
                            ("RecallPotion", 3), ("GoldCoin", 4));
                        existingChests.Add(k);
                    }
                    main.AddStructureTorchInternal(new Vector3I(cx - 2, anchor + 2, cz));
                    break;
                }
            case WorldSiteKind.SkyLake:
                {
                    main.FluidSystem?.AddVolume($"{prefix}:Water", Main.NotTheBeesWaterTypeInternal(cx),
                        main.Terrain.ToGlobal(new Vector3(cx + 0.5f, anchor - 1.5f, cz + 0.5f)),
                        new Vector3(13f * Constants.BlockSize - 0.12f, 3f * Constants.BlockSize - 0.06f, 9f * Constants.BlockSize - 0.12f));
                    break;
                }
            case WorldSiteKind.HellFort:
                {
                    string k = $"{prefix}:ShadowHell";
                    if (!existingChests.Contains(k))
                    {
                        main.AddStructureChestInternal(k, new Vector3I(cx, anchor + 1, cz),
                            (Pick(seed, 0x9001u, "Sunfury", "FlowerofFire", "Flamelash", "DarkLance", "HellwingBow"), 1),
                            ("Hellstone", 20), ("HealingPotion", 4), ("GoldCoin", 10));
                        existingChests.Add(k);
                    }
                    main.AddStructureStationIfMissingInternal("Hellforge", new Vector3I(cx + 3, anchor + 1, cz - 2));
                    main.FluidSystem?.AddVolume($"{prefix}:Lava", FluidType.Lava,
                        main.Terrain.ToGlobal(new Vector3(cx + 0.5f, anchor - 5.5f, cz + 0.5f)),
                        new Vector3(72f * Constants.BlockSize, 5f * Constants.BlockSize, 64f * Constants.BlockSize));
                    break;
                }
        }
        return true;
    }
}
