using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using Terraria3D.items;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>
/// Persists player-made voxel edits, placed torches, crafting stations, chests (with items),
/// and world progression flags (defeated bosses) per world in <c>world_state.json</c>.
/// </summary>
public sealed class WorldPersistence
{
    private readonly Dictionary<Vector3I, int> _voxelEdits = new();

    private readonly Queue<(Vector3I Pos, int ModelId)> _pendingReapply = new();
    private readonly Dictionary<string, (string TypeId, string BoundSiteKey, bool MovedIn, bool ShimmerVariant, int TownPetVariation, Vector3 HomePosition, bool HasHome)> _pendingNpcStates = new();
    private readonly List<(Vector3I Cell, int Type, int Level)> _pendingFluidCells = new();
    public HashSet<string> DefeatedBosses { get; } = new();
    /// <summary>Dungeon site keys (<c>"Dungeon:0,0"</c>, <c>"Dungeon:1,-2"</c>, etc.) whose Skeletron curse has been lifted.</summary>
    public HashSet<string> ClearedDungeonSites { get; } = new(StringComparer.Ordinal);
    public HashSet<string> BrokenPlanteraBulbs { get; } = new();
    public HashSet<string> BrokenDemonAltars { get; } = new();
    public HashSet<string> HarvestedCoralSites { get; } = new(StringComparer.Ordinal);
    /// <summary>Natural Jungle Temple wiring mechanisms already mined by the player.</summary>
    public HashSet<string> HarvestedWiringDevices { get; } = new(StringComparer.Ordinal);
    /// <summary>World-generated structure chest keys already mined by the player (never respawn).</summary>
    public HashSet<string> HarvestedStructureChests { get; } = new(StringComparer.Ordinal);
    /// <summary>Natural underground Jungle/Mud wall chunks already streamed (prevents reseeding removals).</summary>
    public HashSet<string> NaturalJungleWallChunks { get; } = new(StringComparer.Ordinal);
    /// <summary>True after the natural temple wiring layout has been seeded once for this world.</summary>
    public bool NaturalTempleWiringSeeded { get; set; }
    /// <summary>True after the natural locked Lihzahrd temple entrance door has been seeded once.</summary>
    public bool NaturalTempleDoorSeeded { get; set; }
    /// <summary>True after deterministic natural surface Sunflowers were seeded once.</summary>
    public bool NaturalSunflowersSeeded { get; set; }
    /// <summary>True after vanilla pot sites (cabins + cave scatter, WorldGen.PlacePot) were seeded once.</summary>
    public bool PotSitesSeeded { get; set; }
    /// <summary>Pot site keys ("x,y,z") already shattered by players (never respawn, CheckPot loot rolls once).</summary>
    public HashSet<string> BrokenPots { get; } = new(StringComparer.Ordinal);
    /// <summary>True after the Drunk-world FinishDrunkGen dungeon brick paint was seeded once.</summary>
    public bool DrunkDungeonPaintSeeded { get; set; }
    /// <summary>True after the Drunk-world FinishDrunkGen Lihzahrd Temple paint was seeded once.</summary>
    public bool DrunkTemplePaintSeeded { get; set; }
    /// <summary>True after the For the Worthy FinishGetGoodWorld dungeon brick paint was seeded once.</summary>
    public bool GetGoodDungeonPaintSeeded { get; set; }
    /// <summary>True after the For the Worthy FinishGetGoodWorld Lihzahrd Temple paint was seeded once.</summary>
    public bool GetGoodTemplePaintSeeded { get; set; }
    /// <summary>True after the Remix FinishRemixWorld dungeon brick paint was seeded once.</summary>
    public bool RemixDungeonPaintSeeded { get; set; }
    /// <summary>True after the Remix FinishRemixWorld Lihzahrd Temple paint was seeded once.</summary>
    public bool RemixTemplePaintSeeded { get; set; }
    /// <summary>True after natural sky-island house background walls (DiscWall) were seeded once.</summary>
    public bool NaturalSkyWallsSeeded { get; set; }
    /// <summary>True after vanilla Dungeon entrance stained glass, fences, doors, and lighting were seeded once.</summary>
    public bool NaturalDungeonEntranceSeeded { get; set; }
    /// <summary>True after Not the Bees natural HiveWall backgrounds were seeded once.</summary>
    public bool NotTheBeesHiveWallsSeeded { get; set; }
    /// <summary>True after Not the Bees natural Glowing Mushroom wall layers were seeded once.</summary>
    public bool NotTheBeesMushroomWallsSeeded { get; set; }
    /// <summary>True after Not the Bees dungeon brick DeepOrange(14) paint was seeded once.</summary>
    public bool NotTheBeesDungeonPaintSeeded { get; set; }
    /// <summary>True after Not the Bees natural Dungeon/Temple wall panels were seeded once.</summary>
    public bool NotTheBeesStructureWallsSeeded { get; set; }
    /// <summary>True after Remix FinishRemixWorld Cloud/Disc wall conversion was applied once.</summary>
    public bool RemixWallConversionSeeded { get; set; }
    /// <summary>True after the For the Worthy FinishGetGoodWorld Ash lava pockets were seeded once.</summary>
    public bool GetGoodLavaPocketsSeeded { get; set; }
    /// <summary>True after the one-time loaded-terrain FinalSeedCleanup migration completed for old saves.</summary>
    public bool FinalSeedCleanupMigrated { get; set; }
    public int AltarSmashCount { get; set; }
    public string HardmodeOreTier { get; set; } = string.Empty;
    public string AltarCobaltTier { get; set; } = string.Empty;
    public string AltarAdamantiteTier { get; set; } = string.Empty;
    public bool IsHardmode { get; set; }
    /// <summary>Vanilla Main.moonPhase (0..7) persisted with world progression.</summary>
    public int MoonPhase { get; set; }
    public bool DownedInvasionT1 { get; set; }
    public bool DownedInvasionT2 { get; set; }
    public bool DownedInvasionT3 { get; set; }
    public bool DownedMartians { get; set; }
    public bool DownedPirates { get; set; }
    // Vanilla NPC.downedGoblins / downedFrost / savedGoblin / savedWizard / savedMech /
    // savedStylist / savedAngler / savedGolfer world progress flags.
    public bool DownedGoblins { get; set; }
    public bool DownedFrost { get; set; }
    public bool SavedGoblin { get; set; }
    public bool SavedWizard { get; set; }
    public bool SavedMech { get; set; }
    public bool SavedStylist { get; set; }
    public bool SavedAngler { get; set; }
    public bool SavedGolfer { get; set; }
    /// <summary>WorldGen.shadowOrbSmashed / shadowOrbCount and smashed orb site keys.</summary>
    public bool ShadowOrbSmashed { get; set; }
    public int ShadowOrbSmashCount { get; set; }
    public HashSet<string> SmashedShadowOrbs { get; } = new(StringComparer.Ordinal);
    public bool LanternNightNextNight { get; set; }
    public int LanternNightCooldown { get; set; }
    internal BannerProgress Banners { get; } = new();

    // Vanilla BestiaryUnlocksTracker data: per-world NPC kills, town chat flags
    // and sight flags (used for the Bestiary unlock states and progress bar).
    public Dictionary<string, int> BestiaryKills { get; } = new(StringComparer.Ordinal);
    public HashSet<string> BestiaryChats { get; } = new(StringComparer.Ordinal);
    public HashSet<string> BestiarySights { get; } = new(StringComparer.Ordinal);

    public void RecordBestiaryKill(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        BestiaryKills.TryGetValue(key, out int count);
        BestiaryKills[key] = Math.Min(world.BestiaryTracker.MaxKillCount, count + 1);
    }

    public int GetBestiaryKillCount(string key) =>
        !string.IsNullOrEmpty(key) && BestiaryKills.TryGetValue(key, out int count) ? count : 0;

    public void MarkBestiaryChat(string key)
    {
        if (!string.IsNullOrEmpty(key)) BestiaryChats.Add(key);
    }

    public bool HasBestiaryChat(string key) =>
        !string.IsNullOrEmpty(key) && BestiaryChats.Contains(key);

    public void MarkBestiarySighted(string key)
    {
        if (!string.IsNullOrEmpty(key)) BestiarySights.Add(key);
    }

    public bool HasBestiarySighted(string key) =>
        !string.IsNullOrEmpty(key) && BestiarySights.Contains(key);

    public void MarkDD2InvasionDefeated(int tier)
    {
        if (tier >= 1) DownedInvasionT1 = true;
        if (tier >= 2) DownedInvasionT2 = true;
        if (tier >= 3) DownedInvasionT3 = true;
    }

    public bool IsDD2InvasionDefeated(int tier) => tier switch
    {
        >= 3 => DownedInvasionT3,
        2 => DownedInvasionT2,
        _ => DownedInvasionT1,
    };

    public void MarkDemonAltarBroken(Vector3I pos) =>
        BrokenDemonAltars.Add($"{pos.X}_{pos.Y}_{pos.Z}");

    public bool IsDemonAltarBroken(Vector3I pos) =>
        BrokenDemonAltars.Contains($"{pos.X}_{pos.Y}_{pos.Z}");

    public void MarkCoralHarvested(Vector3I pos) =>
        HarvestedCoralSites.Add(OceanCoralSites.Key(pos));

    public bool IsCoralHarvested(Vector3I pos) =>
        HarvestedCoralSites.Contains(OceanCoralSites.Key(pos));

    private static string WiringKey(Vector3I pos) => $"{pos.X}_{pos.Y}_{pos.Z}";
    public void MarkWiringDeviceHarvested(Vector3I pos) => HarvestedWiringDevices.Add(WiringKey(pos));
    public bool IsWiringDeviceHarvested(Vector3I pos) => HarvestedWiringDevices.Contains(WiringKey(pos));

    public void MarkStructureChestRemoved(string chestKey)
    {
        if (!string.IsNullOrEmpty(chestKey)) HarvestedStructureChests.Add(chestKey);
    }

    public bool IsStructureChestRemoved(string chestKey) =>
        !string.IsNullOrEmpty(chestKey) && HarvestedStructureChests.Contains(chestKey);

    /// <summary>Vanilla WorldGen.CheckPot loot rolls run once per pot; broken sites never respawn.</summary>
    public void MarkPotBroken(string potKey)
    {
        if (!string.IsNullOrEmpty(potKey)) BrokenPots.Add(potKey);
    }

    public bool IsPotBroken(string potKey) =>
        !string.IsNullOrEmpty(potKey) && BrokenPots.Contains(potKey);

    public void MarkShadowOrbSmashed(string key)
    {
        ShadowOrbSmashed = true;
        if (!string.IsNullOrEmpty(key)) SmashedShadowOrbs.Add(key);
    }

    public bool IsShadowOrbSmashed(string key) =>
        !string.IsNullOrEmpty(key) && SmashedShadowOrbs.Contains(key);

    public void MarkPlanteraBulbBroken(string bulbId)
    {
        if (!string.IsNullOrEmpty(bulbId))
            BrokenPlanteraBulbs.Add(bulbId);
    }

    public bool IsPlanteraBulbBroken(string bulbId) =>
        !string.IsNullOrEmpty(bulbId) && BrokenPlanteraBulbs.Contains(bulbId);

    public string WorldName { get; private set; } = string.Empty;
    public int RecordedEditCount => _voxelEdits.Count;
    /// <summary>True while saved voxel edits are still being re-applied after load.</summary>
    public bool IsRestoringWorldState => _pendingReapply.Count > 0;

    public void RecordVoxelEdit(Vector3I pos, int modelId)
    {
        _voxelEdits[pos] = modelId;
        if (_pendingReapply.Count == 0) return;
        // A newer local edit supersedes any loaded pending reapply for the same cell
        // (e.g. reactivating an inactive block immediately after loading).
        int count = _pendingReapply.Count;
        for (int i = 0; i < count; i++)
        {
            var entry = _pendingReapply.Dequeue();
            if (entry.Pos != pos) _pendingReapply.Enqueue(entry);
        }
    }

    /// <summary>Whether a cell has a persisted player edit (old-save cleanup migration skips these).</summary>
    public bool HasRecordedVoxelEdit(Vector3I pos) => _voxelEdits.ContainsKey(pos);

    /// <summary>Persist sparse vanilla tile frameX/frameY metadata for a voxel (old saves omit it).</summary>
    public void SetVoxelFrame(Vector3I pos, int frameX, int frameY) =>
        VoxelFrameStore.Set(pos, frameX, frameY);

    public bool TryGetVoxelFrame(Vector3I pos, out int frameX, out int frameY) =>
        VoxelFrameStore.TryGet(pos, out frameX, out frameY);

    public void RemoveVoxelFrame(Vector3I pos) => VoxelFrameStore.Remove(pos);
    public int RecordedVoxelFrameCount => VoxelFrameStore.GetChunkCount();

    public void SetVoxelFrameForTest(int x, int y, int z, int frameX, int frameY) =>
        SetVoxelFrame(new Vector3I(x, y, z), frameX, frameY);

    public bool HasVoxelFrameForTest(int x, int y, int z) =>
        TryGetVoxelFrame(new Vector3I(x, y, z), out _, out _);

    public int VoxelFrameXForTest(int x, int y, int z) =>
        TryGetVoxelFrame(new Vector3I(x, y, z), out int fx, out _) ? fx : 0;

    public int VoxelFrameYForTest(int x, int y, int z) =>
        TryGetVoxelFrame(new Vector3I(x, y, z), out _, out int fy) ? fy : 0;

    public void MarkBossDefeated(string bossId)
    {
        if (!string.IsNullOrEmpty(bossId))
            DefeatedBosses.Add(bossId);
    }

    public static string GetStatePath(string worldName) =>
        WorldFile.GetWorldDataPath(worldName).PathJoin("world_state.json");

    public void Load(string worldName, Main main)
    {
        WorldName = worldName;
        _voxelEdits.Clear();
        VoxelFrameStore.Clear();
        _pendingReapply.Clear();
        _pendingNpcStates.Clear();
        _pendingFluidCells.Clear();
        DefeatedBosses.Clear();
        ClearedDungeonSites.Clear();
        BrokenPlanteraBulbs.Clear();
        BrokenDemonAltars.Clear();
        HarvestedCoralSites.Clear();
        HarvestedWiringDevices.Clear();
        HarvestedStructureChests.Clear();
        BrokenPots.Clear();
        PotSitesSeeded = false;
        NaturalJungleWallChunks.Clear();
        NaturalTempleWiringSeeded = false;
        NaturalTempleDoorSeeded = false;
        NaturalSunflowersSeeded = false;
        DrunkDungeonPaintSeeded = false;
        DrunkTemplePaintSeeded = false;
        GetGoodDungeonPaintSeeded = false;
        GetGoodTemplePaintSeeded = false;
        RemixDungeonPaintSeeded = false;
        RemixTemplePaintSeeded = false;
        NaturalSkyWallsSeeded = false;
        NaturalDungeonEntranceSeeded = false;
        NotTheBeesHiveWallsSeeded = false;
        NotTheBeesMushroomWallsSeeded = false;
        NotTheBeesDungeonPaintSeeded = false;
        NotTheBeesStructureWallsSeeded = false;
        RemixWallConversionSeeded = false;
        GetGoodLavaPocketsSeeded = false;
        FinalSeedCleanupMigrated = false;
        AltarSmashCount = 0;
        HardmodeOreTier = string.Empty;
        AltarCobaltTier = string.Empty;
        AltarAdamantiteTier = string.Empty;
        IsHardmode = false;
        MoonPhase = 0;
        main.DayCycleNode?.SetMoonPhase(0);
        DownedInvasionT1 = false;
        DownedInvasionT2 = false;
        DownedInvasionT3 = false;
        DownedMartians = false;
        DownedPirates = false;
        DownedGoblins = false;
        DownedFrost = false;
        SavedGoblin = false;
        SavedWizard = false;
        SavedMech = false;
        SavedStylist = false;
        SavedAngler = false;
        SavedGolfer = false;
        ShadowOrbSmashed = false;
        ShadowOrbSmashCount = 0;
        SmashedShadowOrbs.Clear();
        main.CombatBookUsed = false;
        main.CombatBookVolumeTwoUsed = false;
        main.PeddlersSatchelUsed = false;
        main.BoughtCat = false;
        main.BoughtDog = false;
        main.BoughtBunny = false;
        LanternNightNextNight = false;
        LanternNightCooldown = 0;
        Banners.Clear();
        BestiaryKills.Clear();
        BestiaryChats.Clear();
        BestiarySights.Clear();

        string path = GetStatePath(worldName);
        if (!File.Exists(path)) return;

        try
        {
            var state = JsonSerializer.Deserialize<WorldStateDto>(File.ReadAllText(path));
            if (state == null) return;
            IsHardmode = state.IsHardmode;
            MoonPhase = ((state.MoonPhase % 8) + 8) % 8;
            main.DayCycleNode?.SetMoonPhase(MoonPhase);
            DownedInvasionT1 = state.DownedInvasionT1;
            DownedInvasionT2 = state.DownedInvasionT2;
            DownedInvasionT3 = state.DownedInvasionT3;
            DownedMartians = state.DownedMartians;
            DownedPirates = state.DownedPirates;
            DownedGoblins = state.DownedGoblins;
            DownedFrost = state.DownedFrost;
            SavedGoblin = state.SavedGoblin;
            SavedWizard = state.SavedWizard;
            SavedMech = state.SavedMech;
            SavedStylist = state.SavedStylist;
            SavedAngler = state.SavedAngler;
            SavedGolfer = state.SavedGolfer;
            ShadowOrbSmashed = state.ShadowOrbSmashed;
            ShadowOrbSmashCount = Math.Max(0, state.ShadowOrbSmashCount);
            if (state.SmashedShadowOrbs != null)
                foreach (string key in state.SmashedShadowOrbs)
                    if (!string.IsNullOrEmpty(key)) SmashedShadowOrbs.Add(key);
            main.CombatBookUsed = state.CombatBookUsed;
            main.CombatBookVolumeTwoUsed = state.CombatBookVolumeTwoUsed;
            main.PeddlersSatchelUsed = state.PeddlersSatchelUsed;
            main.BoughtCat = state.BoughtCat;
            main.BoughtDog = state.BoughtDog;
            main.BoughtBunny = state.BoughtBunny;
            LanternNightNextNight = state.LanternNightNextNight;
            LanternNightCooldown = Math.Max(0, state.LanternNightCooldown);
            if (state.BannerClaims != null)
                foreach (var (item, count) in state.BannerClaims)
                    if (count > 0 && BannerCatalog.Representative.ContainsKey(item))
                        Banners.BannerClaims[item] = Math.Min(9999, count);
            if (state.BannerKills != null)
                foreach (var (item, count) in state.BannerKills)
                    if (count > 0) Banners.BannerKills[item] = count;
            if (state.BestiaryKills != null)
            {
                foreach (var (key, kills) in state.BestiaryKills)
                    if (!string.IsNullOrEmpty(key) && kills > 0)
                        BestiaryKills[key] = Math.Min(world.BestiaryTracker.MaxKillCount, kills);
            }
            if (state.BestiaryChats != null)
            {
                foreach (var key in state.BestiaryChats)
                    if (!string.IsNullOrEmpty(key)) BestiaryChats.Add(key);
            }
            if (state.BestiarySights != null)
            {
                foreach (var key in state.BestiarySights)
                    if (!string.IsNullOrEmpty(key)) BestiarySights.Add(key);
            }

            if (state.DefeatedBosses != null)
            {
                foreach (var b in state.DefeatedBosses)
                    if (!string.IsNullOrEmpty(b)) DefeatedBosses.Add(b);
            }
            if (state.ClearedDungeonSites != null)
            {
                foreach (var ds in state.ClearedDungeonSites)
                    if (!string.IsNullOrEmpty(ds)) ClearedDungeonSites.Add(ds);
            }
            if (state.BrokenPlanteraBulbs != null)
            {
                foreach (var b in state.BrokenPlanteraBulbs)
                    if (!string.IsNullOrEmpty(b)) BrokenPlanteraBulbs.Add(b);
            }
            if (state.BrokenDemonAltars != null)
            {
                foreach (var b in state.BrokenDemonAltars)
                    if (!string.IsNullOrEmpty(b)) BrokenDemonAltars.Add(b);
            }
            if (state.HarvestedCoralSites != null)
            {
                foreach (var c in state.HarvestedCoralSites)
                    if (!string.IsNullOrEmpty(c)) HarvestedCoralSites.Add(c);
            }
            if (state.HarvestedWiringDevices != null)
            {
                foreach (var d in state.HarvestedWiringDevices)
                    if (!string.IsNullOrEmpty(d)) HarvestedWiringDevices.Add(d);
            }
            if (state.HarvestedStructureChests != null)
            {
                foreach (var c in state.HarvestedStructureChests)
                    if (!string.IsNullOrEmpty(c)) HarvestedStructureChests.Add(c);
            }
            if (state.NaturalJungleWallChunks != null)
            {
                foreach (var c in state.NaturalJungleWallChunks)
                    if (!string.IsNullOrEmpty(c)) NaturalJungleWallChunks.Add(c);
            }
            NaturalTempleWiringSeeded = state.NaturalTempleWiringSeeded;
            NaturalTempleDoorSeeded = state.NaturalTempleDoorSeeded;
            NaturalSunflowersSeeded = state.NaturalSunflowersSeeded;
            PotSitesSeeded = state.PotSitesSeeded;
            if (state.BrokenPots != null)
            {
                foreach (var p in state.BrokenPots)
                    if (!string.IsNullOrEmpty(p)) BrokenPots.Add(p);
            }
            DrunkDungeonPaintSeeded = state.DrunkDungeonPaintSeeded;
            DrunkTemplePaintSeeded = state.DrunkTemplePaintSeeded;
            GetGoodDungeonPaintSeeded = state.GetGoodDungeonPaintSeeded;
            GetGoodTemplePaintSeeded = state.GetGoodTemplePaintSeeded;
            RemixDungeonPaintSeeded = state.RemixDungeonPaintSeeded;
            RemixTemplePaintSeeded = state.RemixTemplePaintSeeded;
            NaturalSkyWallsSeeded = state.NaturalSkyWallsSeeded;
            NaturalDungeonEntranceSeeded = state.NaturalDungeonEntranceSeeded;
            NotTheBeesHiveWallsSeeded = state.NotTheBeesHiveWallsSeeded;
            NotTheBeesMushroomWallsSeeded = state.NotTheBeesMushroomWallsSeeded;
            NotTheBeesDungeonPaintSeeded = state.NotTheBeesDungeonPaintSeeded;
            NotTheBeesStructureWallsSeeded = state.NotTheBeesStructureWallsSeeded;
            RemixWallConversionSeeded = state.RemixWallConversionSeeded;
            GetGoodLavaPocketsSeeded = state.GetGoodLavaPocketsSeeded;
            AltarSmashCount = Math.Max(0, state.AltarSmashCount);
            HardmodeOreTier = state.HardmodeOreTier ?? string.Empty;
            AltarCobaltTier = state.AltarCobaltTier ?? string.Empty;
            AltarAdamantiteTier = state.AltarAdamantiteTier ?? string.Empty;

            FinalSeedCleanupMigrated = state.FinalSeedCleanupMigrated;

            if (state.VoxelEdits != null)
            {
                foreach (var e in state.VoxelEdits)
                {
                    var pos = new Vector3I(e.X, e.Y, e.Z);
                    _voxelEdits[pos] = e.ModelId;
                    _pendingReapply.Enqueue((pos, e.ModelId));
                }
            }

            if (state.Torches != null)
            {
                foreach (var t in state.Torches)
                {
                    var torch = new PlacedTorch
                    {
                        Position = new Vector3(t.X, t.Y, t.Z),
                        TorchStyle = t.Style,
                        MountNormal = new Vector3I(t.Mx, t.My, t.Mz),
                    };
                    torch.AddToGroup("placed_torch");
                    main.AddChild(torch);
                    if (t.Lit == false)
                        torch.SetLit(false);
                }
            }

            if (state.Stations != null)
            {
                foreach (var st in state.Stations)
                {
                    var voxelPos = new Vector3I(st.Vx, st.Vy, st.Vz);
                    if (PlacedStation.IsAltarStation(st.StationId) && IsDemonAltarBroken(voxelPos))
                        continue;
                    var station = new PlacedStation
                    {
                        StationId = st.StationId,
                        Position = new Vector3(st.X, st.Y, st.Z),
                        VoxelPos = voxelPos,
                    };
                    main.AddChild(station);
                }
            }

            if (state.EterniaStands != null)
            {
                foreach (var st in state.EterniaStands)
                {
                    var stand = new PlacedEterniaCrystalStand
                    {
                        Position = new Vector3(st.X, st.Y, st.Z),
                        VoxelPos = new Vector3I(st.Vx, st.Vy, st.Vz),
                    };
                    main.AddChild(stand);
                }
            }

            if (state.MoonTrophies != null)
            {
                foreach (var tr in state.MoonTrophies)
                {
                    if (!MoonBossTrophyCatalog.TryGet(tr.ItemId, out _)) continue;
                    var trophy = new PlacedMoonBossTrophy
                    {
                        ItemId = tr.ItemId,
                        Variant = tr.Variant,
                        WallNormal = new Vector3I(tr.Nx, tr.Ny, tr.Nz),
                        Position = new Vector3(tr.X, tr.Y, tr.Z),
                        VoxelPos = new Vector3I(tr.Vx, tr.Vy, tr.Vz),
                    };
                    main.AddChild(trophy);
                }
            }

            if (state.Chests != null)
            {
                foreach (var ch in state.Chests)
                {
                    var chest = new PlacedChest
                    {
                        ChestName = ch.Name ?? string.Empty,
                        ChestKey = ch.ChestKey ?? string.Empty,
                        Position = new Vector3(ch.X, ch.Y, ch.Z),
                        VoxelPos = new Vector3I(ch.Vx, ch.Vy, ch.Vz),
                        Facing = PlacedChest.IsDresserItem(ch.ChestKey ?? string.Empty) || ch.ChestKey == "DefendersForge"
                            ? 0
                            : ch.Facing.HasValue
                                ? PlacedChest.NormalizeFacing(ch.Facing.Value)
                                : PlacedChest.DefaultStructureFacing(ch.ChestKey ?? string.Empty, new Vector3I(ch.Vx, ch.Vy, ch.Vz)),
                    };
                    chest.ApplyLockedKey(ch.LockedKey);
                    if (ch.Items != null)
                    {
                        foreach (var item in ch.Items)
                        {
                            if (item.Slot >= 0 && item.Slot < PlacedChest.SlotCount && !string.IsNullOrEmpty(item.ItemId) && item.Amount > 0)
                                chest.Slots[item.Slot] = new ItemStack(item.ItemId, item.Amount, item.PrefixId, item.IsFavorite);
                        }
                    }
                    main.AddChild(chest);
                }
            }

            if (state.Pylons != null)
            {
                foreach (var py in state.Pylons)
                {
                    if (string.IsNullOrEmpty(py.PylonType)) continue;
                    var pylon = new PlacedPylon
                    {
                        PylonType = py.PylonType,
                        Position = new Vector3(py.X, py.Y, py.Z),
                        VoxelPos = new Vector3I(py.Vx, py.Vy, py.Vz),
                    };
                    main.AddChild(pylon);
                }
            }

            if (state.Furniture != null)
            {
                foreach (var f in state.Furniture)
                {
                    // Earlier saves placed dressers as decorative furniture with no slots.
                    if (f.FurnitureId != null && PlacedChest.IsDresserItem(f.FurnitureId))
                    {
                        main.AddChild(new PlacedChest
                        {
                            ChestKey = f.FurnitureId,
                            Position = new Vector3(f.X, f.Y, f.Z),
                            VoxelPos = new Vector3I(f.Vx, f.Vy, f.Vz),
                        });
                        continue;
                    }
                    // Earlier saves placed fake chests as static furniture. Migrate them to
                    // trapped-chest nodes that support the opening trigger and wire pulse.
                    if (f.FurnitureId != null && PlacedChest.IsTrappedChestItem(f.FurnitureId))
                    {
                        main.AddChild(new PlacedChest
                        {
                            ChestKey = f.FurnitureId,
                            Position = new Vector3(f.X, f.Y, f.Z),
                            VoxelPos = new Vector3I(f.Vx, f.Vy, f.Vz),
                        });
                        continue;
                    }
                    var furn = new PlacedHouseItem
                    {
                        FurnitureId = string.IsNullOrEmpty(f.FurnitureId) ? "WoodenTable" : f.FurnitureId,
                        Position = new Vector3(f.X, f.Y, f.Z),
                        VoxelPos = new Vector3I(f.Vx, f.Vy, f.Vz),
                        EchoMonolithActive = f.EchoMonolithActive,
                        SignText = f.SignText ?? string.Empty,
                    };
                    main.AddChild(furn);
                    if (furn.IsDisplayFurniture)
                        furn.RestoreDisplayContent(f.DisplayItemId, f.DisplayItemPrefix);
                    else if (furn.IsMultiSlotDisplayFurniture && f.DisplaySlots != null)
                    {
                        foreach (var stored in f.DisplaySlots)
                            furn.RestoreMultiSlotItem(stored.Slot, stored.ItemId, stored.Amount, stored.Prefix);
                    }
                    if (furn.IsDisplayDollFurniture)
                        furn.RestoreDisplayDollPose(f.DisplayDollPose);
                    if (PlacedHouseItem.IsDoorFurniture(furn.FurnitureId))
                    {
                        furn.ApplyDoorState(f.IsOpen, f.DoorDir == 0 ? 1 : f.DoorDir, false);
                        furn.ApplyDoorLocked(f.IsDoorLocked);
                    }
                    else if (f.IsOpen) furn.ToggleDoor();
                    if (furn.IsMonolith) furn.SetMonolithActive(!f.LightOff);
                    else if (f.LightOff) furn.SetLight(false);
                    if (f.MusicPlaying) furn.SetMusicPlaying(true);
                    if (f.EchoMonolithActive) furn.SetEchoMonolithActive(true);
                }
            }

            if (state.Walls != null && main.Walls != null)
            {
                foreach (var w in state.Walls)
                    main.Walls.PlaceWallWithVariant(new Vector3I(w.X, w.Y, w.Z), new Vector3I(w.Nx, w.Ny, w.Nz), w.WallId, w.Variant);
            }

            WorldPaint.ClearAll(main);
            if (state.PaintBlocks != null)
            {
                foreach (var p in state.PaintBlocks)
                    WorldPaint.SetBlock(main, new Vector3I(p.X, p.Y, p.Z), new PaintCellData(p.Color, p.Coating));
            }
            if (state.PaintWalls != null)
            {
                foreach (var p in state.PaintWalls)
                    WorldPaint.SetWall(main, new Vector3I(p.X, p.Y, p.Z), new Vector3I(p.Nx, p.Ny, p.Nz),
                        new PaintCellData(p.Color, p.Coating));
            }

            if (state.Wires != null && main.Wiring != null)
            {
                foreach (var w in state.Wires)
                    main.Wiring.RestoreWireColor(new Vector3I(w.X, w.Y, w.Z), w.Color);
            }
            if (state.WiringDevices != null && main.Wiring != null)
            {
                foreach (var d in state.WiringDevices)
                    main.Wiring.RestoreDevice(new Vector3I(d.X, d.Y, d.Z), d.DeviceType, d.State,
                        d.FrameX, d.FrameY, d.MessageText);
            }
            if (state.InactiveBlocks != null && main.Wiring != null)
            {
                foreach (var b in state.InactiveBlocks)
                    if (b != null && b.Model > 0)
                        main.Wiring.RestoreInactiveBlock(new Vector3I(b.X, b.Y, b.Z), b.Model);
            }

            if (state.FluidCells != null && main.FluidSystem != null)
            {
                main.FluidSystem.ClearSimulation();
                foreach (var c in state.FluidCells)
                    _pendingFluidCells.Add((new Vector3I(c.X, c.Y, c.Z), c.Type, c.Level));
            }

            if (state.Portals != null && main.Terrain != null)
            {
                foreach (var p in state.Portals)
                {
                    if (p.Form is not (0 or 1)) continue;
                    var cell = new Vector3I(p.X, p.Y, p.Z);
                    var normal = new Vector3(p.Nx, p.Ny, p.Nz);
                    var localPoint = new Vector3(p.Lx, p.Ly, p.Lz);
                    PortalGate.Spawn(main, 1, p.Form, cell, normal, localPoint, false, p.Shape);
                }
            }

            if (state.OldOnesArmy != null && main.WorldEvents != null)
                main.WorldEvents.RestoreOldOnesArmySave(state.OldOnesArmy, main);
            if (state.MoonEvent != null && main.WorldEvents != null)
                main.WorldEvents.RestoreMoonEventSave(state.MoonEvent, main);
            if (state.MartianMadness != null && main.WorldEvents != null)
                main.WorldEvents.RestoreMartianMadnessSave(state.MartianMadness, main);
            if (state.PirateInvasion != null && main.WorldEvents != null)
                main.WorldEvents.RestorePirateInvasionSave(state.PirateInvasion, main);
            if (state.FrostLegion != null && main.WorldEvents != null)
                main.WorldEvents.RestoreFrostLegionSave(state.FrostLegion, main);
            if (state.Weather != null && main.WorldEvents != null)
            {
                main.WorldEvents.RestoreWeatherSave(state.Weather);
                main.WorldEvents.OnWeatherLoaded();
            }
            main.WorldEvents?.RestoreLanternNightState(LanternNightNextNight, LanternNightCooldown);

            if (state.NpcStates != null)
            {
                foreach (var n in state.NpcStates)
                {
                    if (string.IsNullOrEmpty(n.NpcId)) continue;
                    string typeId = !string.IsNullOrEmpty(n.TypeId)
                        ? n.TypeId
                        : entities.npcs.TownRosterPolicy.ExtractBaseTypeId(n.NpcId);
                    string boundSite = n.BoundSiteKey ?? string.Empty;
                    _pendingNpcStates[n.NpcId] = (
                        typeId, boundSite,
                        n.HasMovedIn, n.ShimmerVariant, n.TownPetVariationIndex,
                        new Vector3(n.HomeX, n.HomeY, n.HomeZ), n.HasHome);
                }
            }
            EchoVisibility.Refresh(main);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldPersistence] Failed to load '{path}': {ex.Message}");
        }
    }

    /// <summary>
    /// Incrementally re-applies saved voxel edits once the corresponding chunks are streamed in.
    /// </summary>
    public void PumpPendingVoxelEdits(VoxelTerrain? terrain, FluidSystem? fluids = null, int maxPerFrame = 64,
        MossConversionSystem? moss = null, TreeGrowthSystem? trees = null)
    {
        if (terrain == null) return;
        if (_pendingReapply.Count > 0)
        {
            using var tool = terrain.GetVoxelTool();
            if (tool == null) return;
            int tries = Math.Min(_pendingReapply.Count, maxPerFrame);
            for (int i = 0; i < tries; i++)
            {
                var entry = _pendingReapply.Dequeue();
                var area = new Aabb((Vector3)entry.Pos, Vector3.One);
                if (tool.IsAreaEditable(area))
                {
                    tool.SetVoxel(entry.Pos, (ulong)entry.ModelId);
                    // Restored saved Chlorophyte/moss/LongMoss edits must enter the runtime
                    // tracking sets immediately instead of waiting for random nearby probes.
                    moss?.NotifyBlockChanged(entry.Pos, entry.ModelId);
                    trees?.NotifyBlockChanged(entry.Pos, entry.ModelId);
                }
                else
                {
                    _pendingReapply.Enqueue(entry);
                }
            }
        }
        // Restore each liquid cell once its local chunk is editable and any pending
        // voxel edits around its support have been applied. Edits elsewhere in unloaded
        // chunks must not block a local liquid from coming back (it would otherwise fall
        // through terrain that has not been restored yet).
        if (_pendingFluidCells.Count > 0 && fluids != null)
        {
            using var fluidTool = terrain.GetVoxelTool();
            if (fluidTool != null)
            {
                for (int i = _pendingFluidCells.Count - 1; i >= 0; i--)
                {
                    var (cell, type, level) = _pendingFluidCells[i];
                    var local = new Aabb((Vector3)(cell + Vector3I.Down), new Vector3(1, 2, 1));
                    if (!fluidTool.IsAreaEditable(local)) continue;
                    bool supportPending = false;
                    foreach (var pending in _pendingReapply)
                    {
                        if (Math.Abs(pending.Pos.X - cell.X) <= 1 &&
                            Math.Abs(pending.Pos.Z - cell.Z) <= 1 &&
                            pending.Pos.Y >= cell.Y - 2 && pending.Pos.Y <= cell.Y + 1)
                        {
                            supportPending = true;
                            break;
                        }
                    }
                    if (supportPending) continue;
                    fluids.SetSimulationCell(cell, type, level);
                    _pendingFluidCells.RemoveAt(i);
                }
            }
        }
    }

    /// <summary>
    /// Restore saved NPC housing/shimmer flags after starter town NPCs have been spawned.
    /// Any previously moved-in or rescued town NPC recorded in <c>world_state.json</c>
    /// that is not already in the scene is respawned at its saved home (or near spawn).
    /// </summary>
    public void ApplyNpcStates(Main main)
    {
        if (_pendingNpcStates.Count == 0) return;
        var tree = main.GetTree();
        var present = new HashSet<string>(StringComparer.Ordinal);
        if (tree != null)
        {
            foreach (var node in tree.GetNodesInGroup("npc"))
            {
                if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc)) continue;
                string key = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
                present.Add(key);
                if (_pendingNpcStates.TryGetValue(key, out var state))
                {
                    npc.HasMovedIn = state.MovedIn;
                    if (state.HasHome) npc.HomePosition = state.HomePosition;
                    npc.ShimmerVariant = state.ShimmerVariant;
                    npc.TownPetVariationIndex = state.TownPetVariation;
                    npc.ApplyVisualForType();
                }
            }

            // Respawn previously present town NPCs saved in this world (including multiple
            // instances in Infinite worlds such as "Merchant#2" or outer-dungeon OldMan).
            int respawnIndex = 0;
            foreach (var (key, state) in _pendingNpcStates)
            {
                if (present.Contains(key) || string.IsNullOrEmpty(key)) continue;
                string typeId = string.IsNullOrEmpty(state.TypeId)
                    ? entities.npcs.TownRosterPolicy.ExtractBaseTypeId(key)
                    : state.TypeId;
                if (typeId == "OldMan")
                {
                    string siteKey = string.IsNullOrEmpty(state.BoundSiteKey)
                        ? WorldSiteRegistry.PrimaryDungeonSiteKey
                        : state.BoundSiteKey;
                    if (main.IsDungeonCleared(siteKey)) continue;
                }
                if (entities.npcs.BoundTownNpcSystem.IsBoundType(typeId)) continue;
                if (typeId is "UnconsciousMan" or "BartenderUnconscious" or "TravellingMerchant" or "SkeletonMerchant") continue;
                if (main.SpawnManager == null) continue;
                Vector3 spawnPos;
                if (state.HasHome)
                {
                    spawnPos = state.HomePosition;
                }
                else
                {
                    int ox = ((respawnIndex % 5) - 2) * 4 + 6;
                    int oz = ((respawnIndex / 5) - 1) * 4 - 4;
                    respawnIndex++;
                    int surf = WorldFeatures.GetPlayableSurfaceY(ox, oz);
                    spawnPos = main.Terrain != null
                        ? main.Terrain.ToGlobal(new Vector3(ox + 0.5f, surf + 1, oz + 0.5f)) + Vector3.Up * 1.1f
                        : Vector3.Zero;
                }
                var spawned = main.SpawnManager.SpawnTownNpcAtPosition(
                    typeId, spawnPos, explicitNpcId: key, boundSiteKey: state.BoundSiteKey);
                if (spawned != null)
                {
                    spawned.HasMovedIn = state.MovedIn;
                    if (state.HasHome) spawned.HomePosition = state.HomePosition;
                    spawned.ShimmerVariant = state.ShimmerVariant;
                    spawned.TownPetVariationIndex = state.TownPetVariation;
                    spawned.ApplyVisualForType();
                }
            }
        }
        _pendingNpcStates.Clear();
    }

    // ── Host-authoritative multiplayer world progress / town NPC snapshots ──

    public WorldProgressSnapshot BuildProgressSnapshot(Main main)
    {
        var snapshot = new WorldProgressSnapshot
        {
            IsHardmode = IsHardmode,
            DefeatedBosses = DefeatedBosses.OrderBy(x => x, StringComparer.Ordinal).ToList(),
            DownedInvasionT1 = DownedInvasionT1,
            DownedInvasionT2 = DownedInvasionT2,
            DownedInvasionT3 = DownedInvasionT3,
            DownedMartians = DownedMartians,
            DownedPirates = DownedPirates,
            DownedGoblins = DownedGoblins,
            DownedFrost = DownedFrost,
            SavedGoblin = SavedGoblin,
            SavedWizard = SavedWizard,
            SavedMech = SavedMech,
            SavedStylist = SavedStylist,
            SavedAngler = SavedAngler,
            SavedGolfer = SavedGolfer,
            MoonPhase = main.DayCycleNode?.MoonPhase ?? MoonPhase,
        };
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (var node in tree.GetNodesInGroup("npc"))
            {
                if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead) continue;
                snapshot.TownNpcs.Add(new TownNpcSnapshot
                {
                    NpcId = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId,
                    TypeId = npc.TypeId,
                    BoundSiteKey = npc.BoundSiteKey,
                    HasMovedIn = npc.HasMovedIn,
                    ShimmerVariant = npc.ShimmerVariant,
                    TownPetVariationIndex = npc.TownPetVariationIndex,
                    X = npc.GlobalPosition.X,
                    Y = npc.GlobalPosition.Y,
                    Z = npc.GlobalPosition.Z,
                    HomeX = npc.HomePosition.X,
                    HomeY = npc.HomePosition.Y,
                    HomeZ = npc.HomePosition.Z,
                    HasHome = npc.HomePosition != Vector3.Zero,
                });
            }
        }
        return snapshot;
    }

    public void ApplyProgressSnapshot(Main main, WorldProgressSnapshot snapshot)
    {
        if (snapshot == null) return;
        IsHardmode = snapshot.IsHardmode;
        DefeatedBosses.Clear();
        foreach (string boss in snapshot.DefeatedBosses ?? [])
            if (!string.IsNullOrEmpty(boss)) DefeatedBosses.Add(boss);
        DownedInvasionT1 = snapshot.DownedInvasionT1;
        DownedInvasionT2 = snapshot.DownedInvasionT2;
        DownedInvasionT3 = snapshot.DownedInvasionT3;
        DownedMartians = snapshot.DownedMartians;
        DownedPirates = snapshot.DownedPirates;
        DownedGoblins = snapshot.DownedGoblins;
        DownedFrost = snapshot.DownedFrost;
        SavedGoblin = snapshot.SavedGoblin;
        SavedWizard = snapshot.SavedWizard;
        SavedMech = snapshot.SavedMech;
        SavedStylist = snapshot.SavedStylist;
        SavedAngler = snapshot.SavedAngler;
        SavedGolfer = snapshot.SavedGolfer;
        MoonPhase = snapshot.MoonPhase;
        if (snapshot.TownNpcs == null || snapshot.TownNpcs.Count == 0) return;
        var tree = main.GetTree();
        if (tree == null) return;
        var existing = new Dictionary<string, entities.npcs.Npc>(StringComparer.Ordinal);
        foreach (var node in tree.GetNodesInGroup("npc"))
        {
            if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc) || npc.IsDead) continue;
            string key = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
            existing[key] = npc;
            if (string.IsNullOrEmpty(npc.NpcId)) existing[npc.TypeId] = npc;
        }
        foreach (var state in snapshot.TownNpcs)
        {
            if (state == null || string.IsNullOrEmpty(state.TypeId)) continue;
            if (!existing.TryGetValue(state.NpcId, out var npc) && !existing.TryGetValue(state.TypeId, out npc))
            {
                npc = main.SpawnManager?.SpawnTownNpcAtPosition(state.TypeId,
                    new Vector3(state.X, state.Y, state.Z), explicitNpcId: state.NpcId,
                    boundSiteKey: state.BoundSiteKey);
                if (npc != null) existing[state.NpcId] = npc;
            }
            if (npc == null || !GodotObject.IsInstanceValid(npc)) continue;
            npc.HasMovedIn = state.HasMovedIn;
            npc.ShimmerVariant = state.ShimmerVariant;
            npc.TownPetVariationIndex = state.TownPetVariationIndex;
            if (state.HasHome) npc.HomePosition = new Vector3(state.HomeX, state.HomeY, state.HomeZ);
            npc.ApplyVisualForType();
        }
    }

    public void Save(string worldName, Main main)
    {
        if (string.IsNullOrEmpty(worldName)) return;
        string dir = WorldFile.GetWorldDataPath(worldName);
        Directory.CreateDirectory(dir);

        int savedMoonPhase = main.DayCycleNode?.MoonPhase ?? MoonPhase;
        MoonPhase = ((savedMoonPhase % 8) + 8) % 8;
        var dto = new WorldStateDto
        {
            IsHardmode = IsHardmode,
            MoonPhase = MoonPhase,
            DefeatedBosses = [.. DefeatedBosses],
            ClearedDungeonSites = [.. ClearedDungeonSites],
            BrokenPlanteraBulbs = [.. BrokenPlanteraBulbs],
            BrokenDemonAltars = [.. BrokenDemonAltars],
            HarvestedCoralSites = [.. HarvestedCoralSites],
            HarvestedWiringDevices = [.. HarvestedWiringDevices],
            HarvestedStructureChests = [.. HarvestedStructureChests],
            NaturalJungleWallChunks = [.. NaturalJungleWallChunks],
            NaturalTempleWiringSeeded = NaturalTempleWiringSeeded,
            NaturalTempleDoorSeeded = NaturalTempleDoorSeeded,
            NaturalSunflowersSeeded = NaturalSunflowersSeeded,
            PotSitesSeeded = PotSitesSeeded,
            BrokenPots = [.. BrokenPots],
            DrunkDungeonPaintSeeded = DrunkDungeonPaintSeeded,
            DrunkTemplePaintSeeded = DrunkTemplePaintSeeded,
            GetGoodDungeonPaintSeeded = GetGoodDungeonPaintSeeded,
            GetGoodTemplePaintSeeded = GetGoodTemplePaintSeeded,
            RemixDungeonPaintSeeded = RemixDungeonPaintSeeded,
            RemixTemplePaintSeeded = RemixTemplePaintSeeded,
            NaturalSkyWallsSeeded = NaturalSkyWallsSeeded,
            NaturalDungeonEntranceSeeded = NaturalDungeonEntranceSeeded,
            NotTheBeesHiveWallsSeeded = NotTheBeesHiveWallsSeeded,
            NotTheBeesMushroomWallsSeeded = NotTheBeesMushroomWallsSeeded,
            NotTheBeesDungeonPaintSeeded = NotTheBeesDungeonPaintSeeded,
            NotTheBeesStructureWallsSeeded = NotTheBeesStructureWallsSeeded,
            RemixWallConversionSeeded = RemixWallConversionSeeded,
            GetGoodLavaPocketsSeeded = GetGoodLavaPocketsSeeded,
            FinalSeedCleanupMigrated = FinalSeedCleanupMigrated,
            AltarSmashCount = AltarSmashCount,
            HardmodeOreTier = HardmodeOreTier,
            AltarCobaltTier = AltarCobaltTier,
            AltarAdamantiteTier = AltarAdamantiteTier,
            DownedInvasionT1 = DownedInvasionT1,
            DownedInvasionT2 = DownedInvasionT2,
            DownedInvasionT3 = DownedInvasionT3,
            DownedMartians = DownedMartians,
            DownedPirates = DownedPirates,
            DownedGoblins = DownedGoblins,
            DownedFrost = DownedFrost,
            SavedGoblin = SavedGoblin,
            SavedWizard = SavedWizard,
            SavedMech = SavedMech,
            SavedStylist = SavedStylist,
            SavedAngler = SavedAngler,
            SavedGolfer = SavedGolfer,
            ShadowOrbSmashed = ShadowOrbSmashed,
            ShadowOrbSmashCount = ShadowOrbSmashCount,
            SmashedShadowOrbs = [.. SmashedShadowOrbs],
            CombatBookUsed = main.CombatBookUsed,
            CombatBookVolumeTwoUsed = main.CombatBookVolumeTwoUsed,
            PeddlersSatchelUsed = main.PeddlersSatchelUsed,
            BoughtCat = main.BoughtCat,
            BoughtDog = main.BoughtDog,
            BoughtBunny = main.BoughtBunny,
            LanternNightNextNight = main.WorldEvents?.NextNightIsLanternNight == true,
            LanternNightCooldown = main.WorldEvents?.LanternNightsOnCooldown ?? 0,
            BannerKills = new Dictionary<string, int>(Banners.BannerKills, StringComparer.Ordinal),
            BannerClaims = new Dictionary<string, int>(Banners.BannerClaims, StringComparer.Ordinal),
            BestiaryKills = new Dictionary<string, int>(BestiaryKills, StringComparer.Ordinal),
            BestiaryChats = [.. BestiaryChats],
            BestiarySights = [.. BestiarySights],
        };

        dto.OldOnesArmy = main.WorldEvents?.CaptureOldOnesArmySave();
        dto.MoonEvent = main.WorldEvents?.CaptureMoonEventSave();
        dto.MartianMadness = main.WorldEvents?.CaptureMartianMadnessSave();
        dto.PirateInvasion = main.WorldEvents?.CapturePirateInvasionSave();
        dto.FrostLegion = main.WorldEvents?.CaptureFrostLegionSave();
        dto.Weather = main.WorldEvents?.CaptureWeatherSave();
        main.WorldEvents?.OnWeatherPersisted();

        foreach (var (pos, modelId) in _voxelEdits)
            dto.VoxelEdits.Add(new VoxelEditDto { X = pos.X, Y = pos.Y, Z = pos.Z, ModelId = modelId });
        var tree = main.GetTree();
        if (tree != null)
        {
            foreach (var node in tree.GetNodesInGroup("placed_torch"))
            {
                if (node is PlacedTorch t && GodotObject.IsInstanceValid(t) && !t.IsQueuedForDeletion())
                    dto.Torches.Add(new Vec3Dto
                    {
                        X = t.Position.X,
                        Y = t.Position.Y,
                        Z = t.Position.Z,
                        Style = t.TorchStyle,
                        Lit = t.IsLit,
                        Mx = t.MountNormal.X,
                        My = t.MountNormal.Y,
                        Mz = t.MountNormal.Z,
                    });
            }

            foreach (var node in tree.GetNodesInGroup("placed_station"))
            {
                if (node is PlacedStation st && GodotObject.IsInstanceValid(st))
                    dto.Stations.Add(new StationDto
                    {
                        StationId = st.StationId,
                        X = st.Position.X,
                        Y = st.Position.Y,
                        Z = st.Position.Z,
                        Vx = st.VoxelPos.X,
                        Vy = st.VoxelPos.Y,
                        Vz = st.VoxelPos.Z,
                    });
            }

            foreach (var node in tree.GetNodesInGroup("placed_eternia_stand"))
            {
                if (node is PlacedEterniaCrystalStand stand && GodotObject.IsInstanceValid(stand))
                    dto.EterniaStands.Add(new EterniaStandDto
                    {
                        X = stand.Position.X,
                        Y = stand.Position.Y,
                        Z = stand.Position.Z,
                        Vx = stand.VoxelPos.X,
                        Vy = stand.VoxelPos.Y,
                        Vz = stand.VoxelPos.Z,
                    });
            }

            foreach (var node in tree.GetNodesInGroup("placed_moon_boss_trophy"))
            {
                if (node is PlacedMoonBossTrophy trophy && GodotObject.IsInstanceValid(trophy) && !trophy.IsQueuedForDeletion())
                    dto.MoonTrophies.Add(new MoonTrophyDto
                    {
                        ItemId = trophy.ItemId,
                        X = trophy.Position.X,
                        Y = trophy.Position.Y,
                        Z = trophy.Position.Z,
                        Vx = trophy.VoxelPos.X,
                        Vy = trophy.VoxelPos.Y,
                        Vz = trophy.VoxelPos.Z,
                        Variant = trophy.Variant,
                        Nx = trophy.WallNormal.X,
                        Ny = trophy.WallNormal.Y,
                        Nz = trophy.WallNormal.Z,
                    });
            }

            foreach (var node in tree.GetNodesInGroup("placed_chest"))
            {
                if (node is PlacedChest ch && GodotObject.IsInstanceValid(ch) && !ch.IsQueuedForDeletion() && ch.GetParent() == main)
                {
                    var cdto = new ChestDto
                    {
                        Name = ch.ChestName,
                        ChestKey = ch.ChestKey,
                        X = ch.Position.X,
                        Y = ch.Position.Y,
                        Z = ch.Position.Z,
                        Vx = ch.VoxelPos.X,
                        Vy = ch.VoxelPos.Y,
                        Vz = ch.VoxelPos.Z,
                        Facing = ch.Facing,
                        LockedKey = ch.IsLocked ? ch.LockedKeyItemId : null,
                    };
                    for (int i = 0; i < PlacedChest.SlotCount; i++)
                    {
                        var s = ch.Slots[i];
                        if (!s.IsEmpty && !string.IsNullOrEmpty(s.ItemId))
                            cdto.Items.Add(new ChestItemDto { Slot = i, ItemId = s.ItemId, Amount = s.Amount, PrefixId = s.PrefixId, IsFavorite = s.IsFavorite });
                    }
                    dto.Chests.Add(cdto);
                }
            }

            foreach (var node in tree.GetNodesInGroup("placed_pylon"))
            {
                if (node is not PlacedPylon pylon || !GodotObject.IsInstanceValid(pylon)) continue;
                dto.Pylons.Add(new PylonDto
                {
                    PylonType = pylon.PylonType,
                    X = pylon.Position.X,
                    Y = pylon.Position.Y,
                    Z = pylon.Position.Z,
                    Vx = pylon.VoxelPos.X,
                    Vy = pylon.VoxelPos.Y,
                    Vz = pylon.VoxelPos.Z,
                });
            }

            foreach (var node in tree.GetNodesInGroup("placed_furniture"))
            {
                if (node is not PlacedHouseItem f || !GodotObject.IsInstanceValid(f) || f.IsQueuedForDeletion()) continue;
                if (f.GetParent() is PlacedChest) continue; // Saved with its slots above.
                if (f.IsWorldShadowOrb) continue; // Recreated from SmashedShadowOrbs by EnsureWorldShadowOrbs.
                List<FurnitureStoredItemDto>? storedSlots = null;
                if (f.IsMultiSlotDisplayFurniture)
                {
                    for (int slot = 0; slot < f.MultiSlotCount; slot++)
                    {
                        string itemId = f.MultiSlotItemId(slot);
                        if (string.IsNullOrEmpty(itemId)) continue;
                        storedSlots ??= new List<FurnitureStoredItemDto>();
                        storedSlots.Add(new FurnitureStoredItemDto
                        {
                            Slot = slot,
                            ItemId = itemId,
                            Prefix = f.MultiSlotPrefixId(slot),
                            Amount = f.MultiSlotAmount(slot),
                        });
                    }
                }
                dto.Furniture.Add(new FurnitureDto
                {
                    FurnitureId = f.FurnitureId,
                    X = f.Position.X,
                    Y = f.Position.Y,
                    Z = f.Position.Z,
                    Vx = f.VoxelPos.X,
                    Vy = f.VoxelPos.Y,
                    Vz = f.VoxelPos.Z,
                    IsOpen = f.IsOpen,
                    DoorDir = PlacedHouseItem.IsDoorFurniture(f.FurnitureId) ? f.OpenDirection : 0,
                    IsDoorLocked = f.IsDoorLocked,
                    LightOff = f.LightOff,
                    MusicPlaying = f.MusicPlaying,
                    EchoMonolithActive = f.EchoMonolithActive,
                    DisplayItemId = f.DisplayContentItemId,
                    DisplayItemPrefix = f.DisplayContentPrefixId,
                    DisplayDollPose = f.IsDisplayDollFurniture ? f.DisplayDollPose : 0,
                    DisplaySlots = storedSlots,
                    SignText = string.IsNullOrEmpty(f.SignText) ? null : f.SignText,
                });
            }

            if (main.Walls != null)
            {
                foreach (var (cell, normal, wallId, variant) in main.Walls.ExportWallsWithVariant())
                    dto.Walls.Add(new WallDto
                    {
                        X = cell.X,
                        Y = cell.Y,
                        Z = cell.Z,
                        Nx = normal.X,
                        Ny = normal.Y,
                        Nz = normal.Z,
                        WallId = wallId,
                        Variant = variant,
                    });
            }

            foreach (var (cell, data) in WorldPaint.EnumerateBlocks(main))
            {
                dto.PaintBlocks.Add(new PaintBlockDto
                {
                    X = cell.X,
                    Y = cell.Y,
                    Z = cell.Z,
                    Color = data.Color,
                    Coating = data.Coating,
                });
            }
            foreach (var (solid, normal, data) in WorldPaint.EnumerateWalls(main))
            {
                dto.PaintWalls.Add(new PaintWallDto
                {
                    X = solid.X,
                    Y = solid.Y,
                    Z = solid.Z,
                    Nx = normal.X,
                    Ny = normal.Y,
                    Nz = normal.Z,
                    Color = data.Color,
                    Coating = data.Coating,
                });
            }

            if (main.Wiring != null)
            {
                foreach (var dev in main.Wiring.Devices)
                {
                    dto.WiringDevices.Add(new WiringDeviceDto
                    {
                        DeviceType = dev.DeviceType,
                        State = dev.State,
                        X = dev.VoxelPos.X,
                        Y = dev.VoxelPos.Y,
                        Z = dev.VoxelPos.Z,
                        FrameX = dev.FrameX,
                        FrameY = dev.FrameY,
                        MessageText = string.IsNullOrEmpty(dev.MessageText) ? null : dev.MessageText,
                    });
                }
                foreach (var (pos, color) in main.Wiring.ColoredWirePositions)
                {
                    dto.Wires.Add(new Vec3IDto { X = pos.X, Y = pos.Y, Z = pos.Z, Color = color });
                }
                foreach (var (pos, model) in main.Wiring.InactiveBlocks)
                {
                    if (model <= 0) continue;
                    dto.InactiveBlocks.Add(new WiringInactiveBlockDto
                    {
                        X = pos.X,
                        Y = pos.Y,
                        Z = pos.Z,
                        Model = model,
                    });
                }
            }

            if (main.FluidSystem != null)
            {
                foreach (var (cell, type, level) in main.FluidSystem.ExportSimulationCells())
                    dto.FluidCells.Add(new FluidCellDto { X = cell.X, Y = cell.Y, Z = cell.Z, Type = type, Level = level });
            }

            foreach (var node in tree.GetNodesInGroup("portal_gate"))
            {
                if (node is not PortalGate gate || !GodotObject.IsInstanceValid(gate) ||
                    gate.IsNetworkProxy || gate.OwnerPeerId != 1 || gate.IsQueuedForDeletion())
                    continue;
                dto.Portals.Add(new PortalDto
                {
                    X = gate.SupportCell.X,
                    Y = gate.SupportCell.Y,
                    Z = gate.SupportCell.Z,
                    Nx = gate.SurfaceNormal.X,
                    Ny = gate.SurfaceNormal.Y,
                    Nz = gate.SurfaceNormal.Z,
                    Lx = gate.LocalSurfacePoint.X,
                    Ly = gate.LocalSurfacePoint.Y,
                    Lz = gate.LocalSurfacePoint.Z,
                    Form = gate.Form,
                    Shape = gate.SupportShape,
                });
            }

            foreach (var node in tree.GetNodesInGroup("npc"))
            {
                if (node is not entities.npcs.Npc npc || !GodotObject.IsInstanceValid(npc)) continue;
                string key = string.IsNullOrEmpty(npc.NpcId) ? npc.TypeId : npc.NpcId;
                if (!string.IsNullOrEmpty(key))
                {
                    Vector3 home = npc.HomePosition;
                    dto.NpcStates.Add(new NpcStateDto
                    {
                        NpcId = key,
                        TypeId = npc.TypeId,
                        BoundSiteKey = npc.BoundSiteKey,
                        HasMovedIn = npc.HasMovedIn,
                        ShimmerVariant = npc.ShimmerVariant,
                        TownPetVariationIndex = npc.TownPetVariationIndex,
                        HasHome = home != Vector3.Zero,
                        HomeX = home.X,
                        HomeY = home.Y,
                        HomeZ = home.Z,
                    });
                }
            }
        }

        try
        {
            string path = GetStatePath(worldName);
            SaveFiles.Write(path, dto);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[WorldPersistence] Failed to save '{worldName}': {ex.Message}");
        }
    }

    private sealed class WorldStateDto
    {
        public bool IsHardmode { get; set; }
        public int MoonPhase { get; set; }
        public List<string> DefeatedBosses { get; set; } = new();
        public List<string> ClearedDungeonSites { get; set; } = new();
        public List<string> BrokenPlanteraBulbs { get; set; } = new();
        public List<string> BrokenDemonAltars { get; set; } = new();
        public List<string> HarvestedCoralSites { get; set; } = new();
        public List<string> HarvestedWiringDevices { get; set; } = new();
        public List<string> HarvestedStructureChests { get; set; } = new();
        public List<string>? NaturalJungleWallChunks { get; set; }
        public bool NaturalTempleWiringSeeded { get; set; }
        public bool NaturalTempleDoorSeeded { get; set; }
        public bool NaturalSunflowersSeeded { get; set; }
        public bool PotSitesSeeded { get; set; }
        public List<string>? BrokenPots { get; set; }
        public bool DrunkDungeonPaintSeeded { get; set; }
        public bool DrunkTemplePaintSeeded { get; set; }
        public bool GetGoodDungeonPaintSeeded { get; set; }
        public bool GetGoodTemplePaintSeeded { get; set; }
        public bool RemixDungeonPaintSeeded { get; set; }
        public bool RemixTemplePaintSeeded { get; set; }
        public bool NaturalSkyWallsSeeded { get; set; }
        public bool NaturalDungeonEntranceSeeded { get; set; }
        public bool NotTheBeesHiveWallsSeeded { get; set; }
        public bool NotTheBeesMushroomWallsSeeded { get; set; }
        public bool NotTheBeesDungeonPaintSeeded { get; set; }
        public bool NotTheBeesStructureWallsSeeded { get; set; }
        public bool RemixWallConversionSeeded { get; set; }
        public bool GetGoodLavaPocketsSeeded { get; set; }
        public int AltarSmashCount { get; set; }
        public string HardmodeOreTier { get; set; } = string.Empty;
        public string AltarCobaltTier { get; set; } = string.Empty;
        public string AltarAdamantiteTier { get; set; } = string.Empty;
        public bool DownedInvasionT1 { get; set; }
        public bool DownedInvasionT2 { get; set; }
        public bool DownedInvasionT3 { get; set; }
        public bool DownedMartians { get; set; }
        public bool DownedPirates { get; set; }
        public bool DownedGoblins { get; set; }
        public bool DownedFrost { get; set; }
        public bool SavedGoblin { get; set; }
        public bool SavedWizard { get; set; }
        public bool SavedMech { get; set; }
        public bool SavedStylist { get; set; }
        public bool SavedAngler { get; set; }
        public bool SavedGolfer { get; set; }
        public bool ShadowOrbSmashed { get; set; }
        public int ShadowOrbSmashCount { get; set; }
        public List<string>? SmashedShadowOrbs { get; set; }
        public bool CombatBookUsed { get; set; }
        public bool CombatBookVolumeTwoUsed { get; set; }
        public bool PeddlersSatchelUsed { get; set; }
        public bool BoughtCat { get; set; }
        public bool BoughtDog { get; set; }
        public bool BoughtBunny { get; set; }
        public bool FinalSeedCleanupMigrated { get; set; }
        public bool LanternNightNextNight { get; set; }
        public int LanternNightCooldown { get; set; }
        public Dictionary<string, int>? BannerKills { get; set; }
        public Dictionary<string, int>? BannerClaims { get; set; }
        public Dictionary<string, int>? BestiaryKills { get; set; }
        public List<string>? BestiaryChats { get; set; }
        public List<string>? BestiarySights { get; set; }
        public List<VoxelEditDto> VoxelEdits { get; set; } = new();
        public List<VoxelFrameDto> VoxelFrames { get; set; } = new();
        public List<Vec3Dto> Torches { get; set; } = new();
        public List<StationDto> Stations { get; set; } = new();
        public List<EterniaStandDto> EterniaStands { get; set; } = new();
        public List<MoonTrophyDto> MoonTrophies { get; set; } = new();
        public List<ChestDto> Chests { get; set; } = new();
        public List<PylonDto> Pylons { get; set; } = new();
        public List<FurnitureDto> Furniture { get; set; } = new();
        public List<WallDto> Walls { get; set; } = new();
        public List<PaintBlockDto> PaintBlocks { get; set; } = new();
        public List<PaintWallDto> PaintWalls { get; set; } = new();
        public List<Vec3IDto> Wires { get; set; } = new();
        public List<WiringDeviceDto> WiringDevices { get; set; } = new();
        public List<WiringInactiveBlockDto> InactiveBlocks { get; set; } = new();
        public List<FluidCellDto> FluidCells { get; set; } = new();
        public List<NpcStateDto> NpcStates { get; set; } = new();
        public List<PortalDto> Portals { get; set; } = new();
        public OldOnesArmySaveData? OldOnesArmy { get; set; }
        public MoonEventSaveData? MoonEvent { get; set; }
        public MartianMadnessSaveData? MartianMadness { get; set; }
        public PirateInvasionSaveData? PirateInvasion { get; set; }
        public FrostLegionSaveData? FrostLegion { get; set; }
        public WeatherSaveData? Weather { get; set; }
    }

    private sealed class PortalDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public float Nx { get; set; }
        public float Ny { get; set; } = 1f;
        public float Nz { get; set; }
        public float Lx { get; set; } = 0.5f;
        public float Ly { get; set; } = 1f;
        public float Lz { get; set; } = 0.5f;
        public int Form { get; set; }
        public int Shape { get; set; }
    }

    private sealed class EterniaStandDto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
    }

    private sealed class MoonTrophyDto
    {
        public int Variant { get; set; }
        public string ItemId { get; set; } = "MourningWoodTrophy";
        public int Nx { get; set; }
        public int Ny { get; set; }
        public int Nz { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
    }

    private sealed class PylonDto
    {
        public string PylonType { get; set; } = "Purity";
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
    }

    private sealed class FurnitureDto
    {
        public string FurnitureId { get; set; } = "WoodenTable";
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
        public bool IsOpen { get; set; }
        public int DoorDir { get; set; }
        public bool IsDoorLocked { get; set; }
        public bool LightOff { get; set; }
        public bool MusicPlaying { get; set; }
        public bool EchoMonolithActive { get; set; }
        // Vanilla single-slot display furniture stored item and modifier prefix.
        public string? DisplayItemId { get; set; }
        public int DisplayItemPrefix { get; set; }
        public int DisplayDollPose { get; set; }
        // Vanilla multi-slot display furniture (DisplayDoll 470 / HatRack 475).
        public List<FurnitureStoredItemDto>? DisplaySlots { get; set; }
        public string? SignText { get; set; }
    }

    private sealed class FurnitureStoredItemDto
    {
        public int Slot { get; set; }
        public string? ItemId { get; set; }
        public int Prefix { get; set; }
        public int Amount { get; set; } = 1;
    }

    private sealed class WallDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Nx { get; set; }
        public int Ny { get; set; }
        public int Nz { get; set; }
        public string WallId { get; set; } = "WoodWall";
        // Vanilla tile.wallFrameNumber; -1 in older saves falls back to a fresh random variant.
        public int Variant { get; set; } = -1;
    }

    private sealed class PaintBlockDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Color { get; set; }
        public int Coating { get; set; }
    }

    private sealed class PaintWallDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Nx { get; set; }
        public int Ny { get; set; }
        public int Nz { get; set; }
        public int Color { get; set; }
        public int Coating { get; set; }
    }

    private sealed class Vec3IDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        /// <summary>Wiring.System wire color 0..3 (Red/Blue/Green/Yellow); old saves default to Red.</summary>
        public int Color { get; set; }
    }

    private sealed class WiringDeviceDto
    {
        public string DeviceType { get; set; } = "Switch";
        public bool State { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        /// <summary>Vanilla frameX/frameY for tile 137/424/442 hammer rotation; null in old saves.</summary>
        public int? FrameX { get; set; }
        public int? FrameY { get; set; }
        /// <summary>Announcement Box (tile 425) sign text.</summary>
        public string? MessageText { get; set; }
    }

    private sealed class WiringInactiveBlockDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Model { get; set; }
    }

    private sealed class FluidCellDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int Type { get; set; }
        public int Level { get; set; }
    }

    private sealed class NpcStateDto
    {
        public string NpcId { get; set; } = "";
        public string TypeId { get; set; } = "";
        public string BoundSiteKey { get; set; } = "";
        public bool HasMovedIn { get; set; }
        public bool ShimmerVariant { get; set; }
        public int TownPetVariationIndex { get; set; }
        public bool HasHome { get; set; }
        public float HomeX { get; set; }
        public float HomeY { get; set; }
        public float HomeZ { get; set; }
    }

    private sealed class VoxelEditDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int ModelId { get; set; }
    }

    private sealed class VoxelFrameDto
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Z { get; set; }
        public int FrameX { get; set; }
        public int FrameY { get; set; }
    }

    private sealed class Vec3Dto
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Style { get; set; }
        public bool? Lit { get; set; }
        public int Mx { get; set; }
        public int My { get; set; }
        public int Mz { get; set; }
    }

    private sealed class StationDto
    {
        public string StationId { get; set; } = "WorkBench";
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
    }

    private sealed class ChestDto
    {
        public string Name { get; set; } = string.Empty;
        public string ChestKey { get; set; } = string.Empty;
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public int Vx { get; set; }
        public int Vy { get; set; }
        public int Vz { get; set; }
        public int? Facing { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LockedKey { get; set; }
        public List<ChestItemDto> Items { get; set; } = new();
    }

    private sealed class ChestItemDto
    {
        public int Slot { get; set; }
        public string ItemId { get; set; } = "";
        public int Amount { get; set; }
        public int PrefixId { get; set; }
        public bool IsFavorite { get; set; }
    }
}

/// <summary>Serializable host world-progress + core town NPC snapshot for multiplayer clients.</summary>
public sealed class WorldProgressSnapshot
{
    public bool IsHardmode { get; set; }
    public List<string> DefeatedBosses { get; set; } = [];
    public bool DownedInvasionT1 { get; set; }
    public bool DownedInvasionT2 { get; set; }
    public bool DownedInvasionT3 { get; set; }
    public bool DownedMartians { get; set; }
    public bool DownedPirates { get; set; }
    public bool DownedGoblins { get; set; }
    public bool DownedFrost { get; set; }
    public bool SavedGoblin { get; set; }
    public bool SavedWizard { get; set; }
    public bool SavedMech { get; set; }
    public bool SavedStylist { get; set; }
    public bool SavedAngler { get; set; }
    public bool SavedGolfer { get; set; }
    public int MoonPhase { get; set; }
    public List<TownNpcSnapshot> TownNpcs { get; set; } = [];
}

public sealed class TownNpcSnapshot
{
    public string NpcId { get; set; } = string.Empty;
    public string TypeId { get; set; } = string.Empty;
    public string BoundSiteKey { get; set; } = string.Empty;
    public bool HasMovedIn { get; set; }
    public bool ShimmerVariant { get; set; }
    public int TownPetVariationIndex { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public bool HasHome { get; set; }
    public float HomeX { get; set; }
    public float HomeY { get; set; }
    public float HomeZ { get; set; }
}
