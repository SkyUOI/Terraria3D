using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Terraria3D.entities;
using Terraria3D.world;

namespace Terraria3D;

/// <summary>One active informational accessory display (vanilla Main.DrawInfoAccs row).</summary>
public readonly record struct InfoDisplayLine(
    int HideIndex,
    int IconIndex,
    string LabelKey,
    string Value,
    Color ValueColor,
    bool Hidden);

/// <summary>
/// Vanilla 1.4.6.2 informational accessories: any info item carried in the
/// inventory (main/coins/ammo/cursor), accessory slots or vanity accessories
/// activates its display, matching Player.UpdateEquips calling
/// RefreshInfoAccsFromItemType on every inventory/equipment slot. Displays are
/// rendered in Main.DrawInfoAccs order and can be toggled via hideInfo.
/// </summary>
public partial class Player
{
    public const int InfoDisplaySlotCount = 12;
    public const int InfoHideSlotCount = 13;

    private static readonly Color InfoValueColor = new(1f, 1f, 1f, 1f);
    private static readonly Color InfoDimColor = new(100f / 255f, 100f / 255f, 100f / 255f, 1f);

    private struct InfoAccessFlags
    {
        public int Watch;
        public bool Compass;
        public bool DepthMeter;
        public bool WeatherRadio;
        public bool Calendar;
        public bool FishFinder;
        public bool OreFinder;
        public bool CritterGuide;
        public bool ThirdEye;
        public bool JarOfSouls;
        public bool DreamCatcher;
        public bool Stopwatch;
    }

    private readonly struct InfoOreEntry
    {
        public InfoOreEntry(string blockId, int priority)
        {
            BlockId = blockId;
            Priority = priority;
        }

        public string BlockId { get; }
        public int Priority { get; }
    }

    // PlayerSceneMetrics ranks valuable ore tiles; the project palette exposes
    // ore blocks by these IDs (BlockPalette). Order follows vanilla ore value.
    private static readonly InfoOreEntry[] InfoTreasureBlocks =
    [
        new("TitaniumOre", 16),
        new("AdamantiteOre", 15),
        new("OrichalcumOre", 14),
        new("MythrilOre", 13),
        new("PalladiumOre", 12),
        new("CobaltOre", 11),
        new("GoldOre", 10),
        new("SilverOre", 9),
        new("Meteorite", 8),
        new("IronOre", 7),
        new("CopperOre", 6),
    ];

    // Vanilla NPC.rarity > 0 catalog for entity types registered in this project
    // (Lifeform Analyzer). Higher values win like Main.DrawInfoAccs.
    private static readonly Dictionary<string, int> InfoRareCreatureRarity = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Nymph"] = 5,
        ["Tim"] = 4,
        ["GoldenSlime"] = 4,
        ["SandElemental"] = 4,
        ["IceGolem"] = 3,
        ["RuneWizard"] = 3,
        ["Clown"] = 2,
        ["ChaosElemental"] = 2,
        ["Paladin"] = 2,
        ["RockGolem"] = 2,
        ["Mothron"] = 2,
        ["RainbowSlime"] = 1,
        ["TheGroom"] = 1,
        ["TheBride"] = 1,
        ["DoctorBones"] = 1,
        ["Nailhead"] = 1,
        ["Gnome"] = 1,
    };

    private ulong _lastInfoFastScanMs;
    private ulong _lastInfoOreScanMs;
    private int _infoRadarCount;
    private string _infoRareTypeId = string.Empty;
    private string _infoTreasureBlockId = string.Empty;
    private readonly List<(double Time, int Amount)> _infoDamageLog = new();

    private readonly bool[] _infoHideValues = new bool[InfoHideSlotCount];
    private int _infoHideRevision;

    public bool[] HideInfo => _infoHideValues;
    public int InfoHideRevision => _infoHideRevision;
    public int InfoRadarCount => _infoRadarCount;
    public string InfoRareCreatureTypeId => _infoRareTypeId;
    public string InfoTreasureBlockId => _infoTreasureBlockId;
    public string InfoTreasureOverrideForTest { get; set; } = string.Empty;
    public string LastInfoCreatureHitTypeId { get; private set; } = string.Empty;

    public bool IsInfoHidden(int hideIndex) =>
        hideIndex >= 0 && hideIndex < HideInfo.Length && HideInfo[hideIndex];

    public void SetInfoHidden(int hideIndex, bool hidden)
    {
        if (hideIndex < 0 || hideIndex >= HideInfo.Length) return;
        if (HideInfo[hideIndex] == hidden) return;
        HideInfo[hideIndex] = hidden;
        _infoHideRevision++;
    }

    public void ToggleInfoHidden(int hideIndex) => SetInfoHidden(hideIndex, !IsInfoHidden(hideIndex));

    public void CopyInfoHiddenFrom(bool[]? source)
    {
        Array.Clear(HideInfo, 0, HideInfo.Length);
        if (source != null)
            Array.Copy(source, HideInfo, Math.Min(source.Length, HideInfo.Length));
        _infoHideRevision++;
    }

    private IEnumerable<string> InfoCarriedItemIds()
    {
        if (Inventory != null)
        {
            foreach (var stack in Inventory.Main)
                if (stack != null && !stack.IsEmpty && !string.IsNullOrEmpty(stack.ItemId))
                    yield return stack.ItemId!;
            foreach (var stack in Inventory.Coins)
                if (stack != null && !stack.IsEmpty && !string.IsNullOrEmpty(stack.ItemId))
                    yield return stack.ItemId!;
            foreach (var stack in Inventory.Ammo)
                if (stack != null && !stack.IsEmpty && !string.IsNullOrEmpty(stack.ItemId))
                    yield return stack.ItemId!;
            if (!Inventory.Held.IsEmpty && !string.IsNullOrEmpty(Inventory.Held.ItemId))
                yield return Inventory.Held.ItemId!;
        }
        foreach (var stack in Equipment.EnumerateActiveAccessories())
            if (stack != null && !stack.IsEmpty && !string.IsNullOrEmpty(stack.ItemId))
                yield return stack.ItemId!;
        for (int i = 0; i < Equipment.VanityAccessories.Length; i++)
        {
            if (!Equipment.IsAccessorySlotUsable(i)) continue;
            var stack = Equipment.VanityAccessories[i];
            if (stack != null && !stack.IsEmpty && !string.IsNullOrEmpty(stack.ItemId))
                yield return stack.ItemId!;
        }
    }

    private InfoAccessFlags ComputeInfoAccessFlags()
    {
        var flags = new InfoAccessFlags();
        foreach (string id in InfoCarriedItemIds())
        {
            switch (id)
            {
                case "CopperWatch":
                case "TinWatch":
                    flags.Watch = Math.Max(flags.Watch, 1);
                    break;
                case "SilverWatch":
                case "TungstenWatch":
                    flags.Watch = Math.Max(flags.Watch, 2);
                    break;
                case "GoldWatch":
                case "PlatinumWatch":
                    flags.Watch = Math.Max(flags.Watch, 3);
                    break;
                case "Compass":
                    flags.Compass = true;
                    break;
                case "DepthMeter":
                    flags.DepthMeter = true;
                    break;
                case "WeatherRadio":
                    flags.WeatherRadio = true;
                    break;
                case "Sextant":
                    flags.Calendar = true;
                    break;
                case "FishermansGuide":
                    flags.FishFinder = true;
                    break;
                case "Radar":
                    flags.ThirdEye = true;
                    break;
                case "TallyCounter":
                    flags.JarOfSouls = true;
                    break;
                case "Stopwatch":
                    flags.Stopwatch = true;
                    break;
                case "MetalDetector":
                    flags.OreFinder = true;
                    break;
                case "LifeformAnalyzer":
                    flags.CritterGuide = true;
                    break;
                case "DPSMeter":
                    flags.DreamCatcher = true;
                    break;
                // Player.RefreshInfoAccsFromItemType combinations.
                case "GPS":
                    flags.Watch = 3;
                    flags.Compass = true;
                    flags.DepthMeter = true;
                    break;
                case "FishFinder":
                    flags.FishFinder = true;
                    flags.WeatherRadio = true;
                    flags.Calendar = true;
                    break;
                case "GoblinTech":
                    MetalDetector(ref flags);
                    break;
                case "REK":
                    flags.ThirdEye = true;
                    flags.JarOfSouls = true;
                    flags.CritterGuide = true;
                    break;
                case "PDA":
                case "CellPhone":
                case "Shellphone":
                case "ShellphoneSpawn":
                case "ShellphoneOcean":
                case "ShellphoneHell":
                case "ShellphoneDummy":
                    flags.Watch = 3;
                    flags.Compass = true;
                    flags.DepthMeter = true;
                    flags.FishFinder = true;
                    flags.WeatherRadio = true;
                    flags.Calendar = true;
                    flags.ThirdEye = true;
                    flags.JarOfSouls = true;
                    flags.CritterGuide = true;
                    flags.Stopwatch = true;
                    flags.OreFinder = true;
                    flags.DreamCatcher = true;
                    break;
            }
        }
        return flags;
    }

    private static void MetalDetector(ref InfoAccessFlags flags)
    {
        flags.OreFinder = true;
        flags.Stopwatch = true;
        flags.DreamCatcher = true;
    }

    /// <summary>Throttled cache refresh for the periodic scans (radar/rare creatures/ore).</summary>
    public void UpdateInfoAccessoryScans(bool force = false)
    {
        var flags = ComputeInfoAccessFlags();
        ulong now = Godot.Time.GetTicksMsec();
        bool fastDue = force || _lastInfoFastScanMs == 0 || now - _lastInfoFastScanMs >= 250;
        if (fastDue)
        {
            _lastInfoFastScanMs = now;
            _infoRadarCount = flags.ThirdEye ? ScanInfoRadarCount() : 0;
            _infoRareTypeId = flags.CritterGuide ? ScanInfoRareCreature() : string.Empty;
        }
        bool oreDue = force || _lastInfoOreScanMs == 0 || now - _lastInfoOreScanMs >= 500;
        if (flags.OreFinder)
        {
            if (oreDue)
            {
                _lastInfoOreScanMs = now;
                _infoTreasureBlockId = ScanInfoTreasureAround();
            }
        }
        else
        {
            _infoTreasureBlockId = string.Empty;
            _lastInfoOreScanMs = 0;
        }
    }

    private int ScanInfoRadarCount()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (var node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                entity.IsQueuedForDeletion() || entity.IsDead) continue;
            if (entity.GlobalPosition.DistanceSquaredTo(GlobalPosition) <= 62.5f * 62.5f)
                count++;
        }
        return count;
    }

    private string ScanInfoRareCreature()
    {
        var tree = GetTree();
        if (tree == null) return string.Empty;
        string bestType = string.Empty;
        int bestRarity = 0;
        foreach (var node in tree.GetNodesInGroup("enemy"))
        {
            if (node is not Entity entity || !GodotObject.IsInstanceValid(entity) ||
                entity.IsQueuedForDeletion() || entity.IsDead) continue;
            if (entity.GlobalPosition.DistanceSquaredTo(GlobalPosition) > 40.625f * 40.625f) continue;
            string typeId = entity.TypeId ?? string.Empty;
            if (!InfoRareCreatureRarity.TryGetValue(typeId, out int rarity) || rarity <= bestRarity) continue;
            bestRarity = rarity;
            bestType = typeId;
        }
        return bestType;
    }

    private string ScanInfoTreasureAround() => ScanInfoTreasureBox(GlobalPosition, 16, 12);

    /// <summary>Scan nearby voxels for the highest-value ore tile (test/showcase entry).</summary>
    public string ScanInfoTreasureForTest(Vector3 worldCenter, int horizontalRadius, int verticalRadius) =>
        ScanInfoTreasureBox(worldCenter, horizontalRadius, verticalRadius);

    private string ScanInfoTreasureBox(Vector3 worldCenter, int horizontalRadius, int verticalRadius)
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        if (main?.Terrain == null) return string.Empty;
        var center = (Vector3I)main.Terrain.ToLocal(worldCenter).Floor();
        int sx = horizontalRadius * 2 + 1;
        int sy = verticalRadius * 2 + 1;
        int sz = horizontalRadius * 2 + 1;
        if (sx <= 0 || sy <= 0 || sz <= 0) return string.Empty;
        var origin = center - new Vector3I(horizontalRadius, verticalRadius, horizontalRadius);
        using var tool = main.Terrain.GetVoxelTool();
        if (tool == null) return string.Empty;
        using var buffer = new VoxelBuffer();
        buffer.Create(sx, sy, sz);
        tool.Copy(origin, buffer, 1 << (int)VoxelBuffer.ChannelId.ChannelType, false);
        uint channel = (uint)VoxelBuffer.ChannelId.ChannelType;
        string bestBlock = string.Empty;
        int bestPriority = 0;
        for (int z = 0; z < sz; z++)
        {
            for (int y = 0; y < sy; y++)
            {
                for (int x = 0; x < sx; x++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model == 0) continue;
                    string blockId = Blocks.Id(model);
                    foreach (var entry in InfoTreasureBlocks)
                    {
                        if (entry.BlockId != blockId || entry.Priority <= bestPriority) continue;
                        bestPriority = entry.Priority;
                        bestBlock = blockId;
                    }
                }
            }
        }
        return bestBlock;
    }

    public List<InfoDisplayLine> GetInfoDisplayLines()
    {
        UpdateInfoAccessoryScans(false);
        var flags = ComputeInfoAccessFlags();
        var lines = new List<InfoDisplayLine>(InfoDisplaySlotCount);

        void Add(int hideIndex, int iconIndex, int labelId, string value, Color color)
        {
            bool hidden = IsInfoHidden(hideIndex);
            lines.Add(new InfoDisplayLine(hideIndex, iconIndex, $"Legacy.LegacyInterface.{labelId}",
                value, color, hidden));
        }

        // Main.DrawInfoAccs order: watch, weather, moon phase, fishing, treasure,
        // rare creatures, creature count, kill count, DPS, movement speed,
        // position, depth.
        if (flags.Watch > 0)
            Add(0, 0, 95, FormatInfoWatchTime(flags.Watch), InfoValueColor);

        if (flags.WeatherRadio)
        {
            // Vanilla Main.DrawInfoAccs weather radio: IsItStorming / maxRaining /
            // cloudBGActive / numClouds text, wind mph suffix, then sandstorm "+" suffix.
            var events = _main?.WorldEvents;
            string weatherText;
            if (events?.IsThunderstorm == true)
                weatherText = TranslationServer.Translate("Main.GameUI.Storm").ToString();
            else if (events != null && events.MaxRaining > 0.6f)
                weatherText = TranslationServer.Translate("Main.GameUI.HeavyRain").ToString();
            else if (events != null && events.MaxRaining >= 0.2f)
                weatherText = TranslationServer.Translate("Main.GameUI.Rain").ToString();
            else if (events != null && events.MaxRaining > 0f)
                weatherText = TranslationServer.Translate("Main.GameUI.LightRain").ToString();
            else if (events != null && events.CloudBackgroundActiveTicks > 0f)
                weatherText = TranslationServer.Translate("Main.GameUI.Overcast").ToString();
            else
            {
                int clouds = events?.NumClouds ?? 0;
                weatherText = clouds > 90
                    ? TranslationServer.Translate("Main.GameUI.MostlyCloudy").ToString()
                    : clouds > 55
                        ? TranslationServer.Translate("Main.GameUI.Cloudy").ToString()
                        : clouds <= 15
                            ? TranslationServer.Translate("Main.GameUI.Clear").ToString()
                            : TranslationServer.Translate("Main.GameUI.PartlyCloudy").ToString();
            }
            int windMph = (int)((events?.WindSpeedCurrent ?? 0f) * 50f);
            if (windMph < 0)
                weatherText += string.Format(CultureInfo.InvariantCulture,
                    TranslationServer.Translate("Main.GameUI.EastWind").ToString(), Math.Abs(windMph));
            else if (windMph > 0)
                weatherText += string.Format(CultureInfo.InvariantCulture,
                    TranslationServer.Translate("Main.GameUI.WestWind").ToString(), windMph);
            if (events?.SandstormHappening == true)
            {
                if (Time.GetTicksMsec() / 1000.0 % 10.0 >= 5.0)
                    weatherText = TranslationServer.Translate("Main.GameUI.Sandstorm").ToString();
                weatherText += " +";
            }
            Add(1, 1, 96, weatherText, InfoValueColor);
        }

        if (flags.Calendar)
        {
            bool bloodMoon = _main?.WorldEvents?.IsBloodMoon == true;
            bool eclipse = _main?.WorldEvents?.IsSolarEclipse == true;
            bool night = _main?.IsNight == true;
            int icon = (bloodMoon && night) || (eclipse && !night) ? 8 : 7;
            Add(7, icon, 102,
                TranslationServer.Translate("Main.GameUI.FullMoon").ToString(),
                InfoValueColor);
        }

        if (flags.FishFinder)
        {
            // Vanilla Main.DrawInfoAccs: BaitItemType 2673 (TruffleWorm) shows
            // GameUI.FishingWarning even when no bobber is cast.
            string text;
            if (_main?.Fishing?.IsTruffleWormBait(this) == true)
            {
                text = TranslationServer.Translate("Main.GameUI.FishingWarning").ToString();
            }
            else
            {
                int level = _main?.Fishing?.CurrentFishingLevel(this) ?? 0;
                text = string.Format(CultureInfo.InvariantCulture,
                    TranslationServer.Translate("Main.GameUI.FishingPower").ToString(), level);
            }
            Add(2, 2, 97, text, InfoValueColor);
        }

        if (flags.OreFinder)
        {
            string ore = string.IsNullOrEmpty(InfoTreasureOverrideForTest)
                ? _infoTreasureBlockId
                : InfoTreasureOverrideForTest;
            if (string.IsNullOrEmpty(ore))
            {
                Add(10, 10, 104,
                    TranslationServer.Translate("Main.GameUI.NoTreasureNearby").ToString(),
                    InfoDimColor);
            }
            else
            {
                string key = $"Items.ItemName.{ore}";
                string oreName = TranslationServer.Translate(key).ToString();
                if (oreName == key) oreName = ore;
                Add(10, 10, 104,
                    string.Format(CultureInfo.InvariantCulture,
                        TranslationServer.Translate("Main.GameUI.OreDetected").ToString(), oreName),
                    InfoValueColor);
            }
        }

        if (flags.CritterGuide)
        {
            string typeId = _infoRareTypeId;
            if (string.IsNullOrEmpty(typeId))
            {
                Add(11, 11, 105,
                    TranslationServer.Translate("Main.GameUI.NoRareCreatures").ToString(),
                    InfoDimColor);
            }
            else
            {
                string key = $"NPCs.NPCName.{typeId}";
                string name = TranslationServer.Translate(key).ToString();
                if (name == key) name = EntityRegistry.Exists(typeId) ? EntityRegistry.Get(typeId).DisplayName : typeId;
                Add(11, 11, 105, name, InfoValueColor);
            }
        }

        if (flags.ThirdEye)
        {
            if (_infoRadarCount <= 0)
            {
                Add(5, 5, 100,
                    TranslationServer.Translate("Main.GameUI.NoEnemiesNearby").ToString(),
                    InfoDimColor);
            }
            else if (_infoRadarCount == 1)
            {
                Add(5, 5, 100,
                    TranslationServer.Translate("Main.GameUI.OneEnemyNearby").ToString(),
                    InfoValueColor);
            }
            else
            {
                Add(5, 5, 100,
                    string.Format(CultureInfo.InvariantCulture,
                        TranslationServer.Translate("Main.GameUI.EnemiesNearby").ToString(), _infoRadarCount),
                    InfoValueColor);
            }
        }

        if (flags.JarOfSouls)
        {
            string typeId = LastInfoCreatureHitTypeId;
            if (string.IsNullOrEmpty(typeId) || !BannerCatalog.ByNpc.TryGetValue(typeId, out var bannerEntry))
            {
                Add(6, 6, 101,
                    TranslationServer.Translate("Main.GameUI.NoKillCount").ToString(),
                    InfoDimColor);
            }
            else
            {
                string representative = BannerCatalog.Representative.GetValueOrDefault(bannerEntry.Item, typeId);
                string key = $"NPCs.NPCName.{representative}";
                string name = TranslationServer.Translate(key).ToString();
                if (name == key)
                    name = EntityRegistry.Exists(representative) ? EntityRegistry.Get(representative).DisplayName : representative;
                int kills = BannerKills(bannerEntry.Item);
                Add(6, 6, 101, $"{name}: {kills}", InfoValueColor);
            }
        }

        if (flags.DreamCatcher)
        {
            int dps = CurrentInfoDps();
            if (dps <= 0)
            {
                Add(12, 12, 106,
                    TranslationServer.Translate("Main.GameUI.NoDPS").ToString(),
                    InfoDimColor);
            }
            else
            {
                Add(12, 12, 106,
                    string.Format(CultureInfo.InvariantCulture,
                        TranslationServer.Translate("Main.GameUI.DPS").ToString(), dps),
                    InfoValueColor);
            }
        }

        if (flags.Stopwatch)
        {
            int mph = Mathf.RoundToInt(InfoMovementMph());
            Add(9, 9, 103,
                string.Format(CultureInfo.InvariantCulture,
                    TranslationServer.Translate("Main.GameUI.Speed").ToString(), mph),
                InfoValueColor);
        }

        if (flags.Compass)
        {
            var main = _main ?? GetTree()?.CurrentScene as Main;
            float localX = main?.Terrain != null ? main.Terrain.ToLocal(GlobalPosition).X : GlobalPosition.X / Constants.BlockSize;
            int offset = Mathf.RoundToInt(localX);
            string value;
            if (offset > 0)
                value = string.Format(CultureInfo.InvariantCulture,
                    TranslationServer.Translate("Main.GameUI.CompassEast").ToString(), offset);
            else if (offset < 0)
                value = string.Format(CultureInfo.InvariantCulture,
                    TranslationServer.Translate("Main.GameUI.CompassWest").ToString(), -offset);
            else
                value = TranslationServer.Translate("Main.GameUI.CompassCenter").ToString();
            Add(3, 3, 98, value, InfoValueColor);
        }

        if (flags.DepthMeter)
            Add(4, 4, 99, FormatInfoDepth(), InfoValueColor);

        return lines;
    }

    /// <summary>Watch precision matches vanilla accWatch 1 (hour), 2 (half hour), 3 (minute).</summary>
    public string FormatInfoWatchTime(int tier)
    {
        double minutes = _main?.DayCycleNode?.Minutes ?? 600.0;
        int total = ((int)Math.Floor(minutes) % 1440 + 1440) % 1440;
        int h24 = total / 60;
        int m = total % 60;
        if (tier <= 1) m = 0;
        else if (tier == 2) m = m < 30 ? 0 : 30;
        string suffix = TranslationServer.Translate(h24 >= 12 ? "Main.GameUI.TimePastMorning" : "Main.GameUI.TimeAtMorning").ToString();
        int h12 = h24 % 12;
        if (h12 == 0) h12 = 12;
        string minuteText = m.ToString("D2", CultureInfo.InvariantCulture);
        return h12.ToString(CultureInfo.InvariantCulture) + ":" + minuteText + " " + suffix;
    }

    public string FormatInfoDepth()
    {
        var main = _main ?? GetTree()?.CurrentScene as Main;
        var terrain = main?.Terrain;
        if (terrain == null)
            return TranslationServer.Translate("Main.GameUI.DepthLevel").ToString() + " " +
                TranslationServer.Translate("Main.GameUI.LayerSurface").ToString();
        var voxel = (Vector3I)terrain.ToLocal(GlobalPosition).Floor();
        int normalSurface = BiomeDetector.GetSurfaceHeight(voxel.X, voxel.Z);
        int surface = WorldPlan.RemixTerrainActive
            ? BiomeDetector.GetPlayableSurfaceHeight(voxel.X, voxel.Z) : normalSurface;
        int feet = Math.Abs(surface - voxel.Y) * 2;
        string depth = feet == 0
            ? TranslationServer.Translate("Main.GameUI.DepthLevel").ToString()
            : string.Format(CultureInfo.InvariantCulture,
                TranslationServer.Translate("Main.GameUI.Depth").ToString(), feet);
        string layerKey;
        if (voxel.Y >= normalSurface)
            layerKey = voxel.Y - normalSurface > 180 ? "Main.GameUI.LayerSpace" : "Main.GameUI.LayerSurface";
        else
        {
            layerKey = BiomeDetector.GetDepthLayerAt(voxel.X, voxel.Y, voxel.Z) switch
            {
                DepthLayer.Surface => "Main.GameUI.LayerSurface",
                DepthLayer.Underground => "Main.GameUI.LayerUnderground",
                DepthLayer.Cavern => "Main.GameUI.LayerCaverns",
                _ => "Main.GameUI.LayerUnderworld",
            };
        }
        return depth + " " + TranslationServer.Translate(layerKey).ToString();
    }

    public float InfoMovementMph()
    {
        // Vanilla in-game pixels/tick (1 block = 16 px, 1 world unit = 32 px,
        // 60 ticks/s) converted with 216000 / 42240.
        return Velocity.Length() * (32f / 60f) * (216000f / 42240f);
    }

    /// <summary>Entity.ReceiveDamage hook: the local player struck/participated in damaging this NPC.</summary>
    public void NoteInfoCreatureHit(string typeId)
    {
        if (string.IsNullOrEmpty(typeId)) return;
        LastInfoCreatureHitTypeId = typeId;
    }

    /// <summary>Entity.ReceiveDamage hook: record damage dealt to an NPC for the DPS Meter.</summary>
    public void RecordInfoDamage(int amount)
    {
        if (amount <= 0) return;
        double now = Godot.Time.GetTicksMsec() / 1000.0;
        _infoDamageLog.Add((now, amount));
        while (_infoDamageLog.Count > 0 && now - _infoDamageLog[0].Time > 3.0)
            _infoDamageLog.RemoveAt(0);
    }

    public void RecordInfoDamageForTest(int amount) => RecordInfoDamage(amount);

    public void NoteInfoCreatureHitForTest(string typeId) => NoteInfoCreatureHit(typeId);

    public void CreditInfoBannerKillForTest(string typeId) => CreditBannerKill(typeId);

    public int CurrentInfoDps()
    {
        double now = Godot.Time.GetTicksMsec() / 1000.0;
        while (_infoDamageLog.Count > 0 && now - _infoDamageLog[0].Time > 3.0)
            _infoDamageLog.RemoveAt(0);
        if (_infoDamageLog.Count == 0) return 0;
        int sum = 0;
        foreach (var entry in _infoDamageLog) sum += entry.Amount;
        double elapsed = Math.Clamp(now - _infoDamageLog[0].Time, 1.0, 3.0);
        return (int)(sum / elapsed);
    }
}
