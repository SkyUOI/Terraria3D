using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using Terraria3D.buffs;
using Terraria3D.items;

namespace Terraria3D;

/// <summary>Lightweight serializable item representation for save files.</summary>
[Serializable]
public class PlrItemData
{
    public string Id { get; set; } = "";
    public int Amount { get; set; }
    public int PrefixId { get; set; }
    public bool IsFavorite { get; set; }
}

/// <summary>Lightweight serializable buff representation for save files.</summary>
[Serializable]
public class PlrBuffData
{
    public string Id { get; set; } = "";
    public float RemainingTime { get; set; }
}

[Serializable]
public class PlrLoadout
{
    public int Index { get; set; }
    public PlrItemData[] Armor { get; set; } = [];
    public PlrItemData[] Accessories { get; set; } = [];
    public PlrItemData[] VanityArmor { get; set; } = [];
    public PlrItemData[] VanityAccessories { get; set; } = [];
    public bool[] Hidden { get; set; } = [];
}

[Serializable]
public class PlrData(string name)
{
    public string Name { get; set; } = name;
    public int Version { get; set; }

    public static PlrItemData[] StarterItems() =>
    [
        new() { Id = "CopperShortsword", Amount = 1 },
        new() { Id = "CopperPickaxe", Amount = 1 },
        new() { Id = "CopperAxe", Amount = 1 }
    ];
    public int Health { get; set; } = 100;
    public int HealthMax { get; set; } = 100;
    public int Mana { get; set; } = 20;
    public int ManaMax { get; set; } = 20;
    public string Difficulty { get; set; } = "Classic";
    // Vanilla Player save fields unlockedBiomeTorches / UsingBiomeTorches (Torch God's Favor).
    public bool UnlockedBiomeTorches { get; set; }
    public bool UsingBiomeTorches { get; set; }
    // Vanilla Player save fields for permanent booster consumables.
    public bool UsedAegisCrystal { get; set; }
    public bool UsedAegisFruit { get; set; }
    public bool UsedArcaneCrystal { get; set; }
    public bool UsedGalaxyPearl { get; set; }
    public bool UsedGummyWorm { get; set; }
    public bool UsedAmbrosia { get; set; }
    public bool AteArtisanBread { get; set; }
    // Vanilla Player save field extraAccessory (Demon Heart 6th accessory slot).
    public bool ExtraAccessory { get; set; }
    // Vanilla Player.SpawnX/SpawnY bed spawn point (3D world-space coordinates).
    public bool HasBedSpawnPoint { get; set; }
    public float BedSpawnX { get; set; }
    public float BedSpawnY { get; set; }
    public float BedSpawnZ { get; set; }
    public string BedSpawnFurnitureId { get; set; } = string.Empty;
    public bool IsFavorite { get; set; }
    public long PlayTimeSeconds { get; set; } = 0;
    public string CreatedAt { get; set; } = DateTime.Now.ToString("o");

    // ── Inventory persistence ─────────────────────────────────────
    public PlrItemData[] MainInventory { get; set; } = [];
    public PlrItemData[] CoinSlots { get; set; } = [];
    public PlrItemData? Held { get; set; }
    public PlrItemData? Trash { get; set; }
    public PlrItemData[] AmmoSlots { get; set; } = [];
    public int SelectedIndex { get; set; }

    // ── Shared personal bank persistence (vanilla Player.bank/bank2/bank3/bank4) ──
    public PlrItemData[] PiggyBankItems { get; set; } = [];
    public PlrItemData[] SafeItems { get; set; } = [];
    public PlrItemData[] DefendersForgeItems { get; set; } = [];
    public PlrItemData[] VoidVaultItems { get; set; } = [];

    // ── Equipment persistence ─────────────────────────────────────
    public int ActiveLoadout { get; set; }
    public PlrLoadout[] OtherLoadouts { get; set; } = [];
    public bool[] HiddenAccessories { get; set; } = [];
    public bool[] HideInfo { get; set; } = [];
    public PlrItemData? HeadArmor { get; set; }
    public PlrItemData? BodyArmor { get; set; }
    public PlrItemData? LegsArmor { get; set; }
    public PlrItemData[] Accessories { get; set; } = [];
    public PlrItemData[] VanityArmor { get; set; } = [];
    public PlrItemData[] VanityAccessories { get; set; } = [];
    public PlrItemData? Pet { get; set; }
    public PlrItemData? LightPet { get; set; }
    public PlrItemData? Minecart { get; set; }
    public PlrItemData? Mount { get; set; }
    public PlrItemData? Hook { get; set; }
    public string AppliedDyeId { get; set; } = string.Empty;

    // ── Buff persistence ──────────────────────────────────────────
    public PlrBuffData[] ActiveBuffs { get; set; } = [];

    // ── Character Appearance Customization ────────────────────────
    public bool Male { get; set; } = true;
    public int Team { get; set; } = 0;
    /// <summary>Vanilla Player.numberOfDeathsPVE / numberOfDeathsPVP.</summary>
    public int DeathsPve { get; set; }
    public int DeathsPvp { get; set; }
    public bool PvpEnabled { get; set; }
    public int HairStyle { get; set; } = 1;
    public string HairColorHex { get; set; } = "8f4d29";
    public string HairDyeId { get; set; } = string.Empty;
    public string EyeColorHex { get; set; } = "2e5c9e";
    public string SkinColorHex { get; set; } = "fac79e";
    public string ShirtColorHex { get; set; } = "5ca88f";
    public string UndershirtColorHex { get; set; } = "806b57";
    public string PantsColorHex { get; set; } = "3d5ca3";
    public string ShoesColorHex { get; set; } = "5c3824";

    public CharacterStyle ToCharacterStyle() => new(
        HairStyle: HairStyle,
        HairColor: Color.FromHtml(string.IsNullOrEmpty(HairColorHex) ? "8f4d29" : HairColorHex),
        EyeColor: Color.FromHtml(string.IsNullOrEmpty(EyeColorHex) ? "2e5c9e" : EyeColorHex),
        SkinColor: Color.FromHtml(string.IsNullOrEmpty(SkinColorHex) ? "fac79e" : SkinColorHex),
        ShirtColor: Color.FromHtml(string.IsNullOrEmpty(ShirtColorHex) ? "5ca88f" : ShirtColorHex),
        UndershirtColor: Color.FromHtml(string.IsNullOrEmpty(UndershirtColorHex) ? "806b57" : UndershirtColorHex),
        PantsColor: Color.FromHtml(string.IsNullOrEmpty(PantsColorHex) ? "3d5ca3" : PantsColorHex),
        ShoesColor: Color.FromHtml(string.IsNullOrEmpty(ShoesColorHex) ? "5c3824" : ShoesColorHex));
}

public class PlrFile
{
    public const string PlrDir = "user://Players";

    /// <summary>Create a new player save file.</summary>
    public void CreatePlayer(string name, string difficulty = "Classic", CharacterStyle? style = null)
    {
        var data = new PlrData(name)
        {
            Version = 1,
            Difficulty = difficulty,
            MainInventory = PlrData.StarterItems(),
        };
        if (style != null)
        {
            data.HairStyle = style.HairStyle;
            data.HairColorHex = (style.HairColor ?? PlayerAppearance.DefaultHair).ToHtml(false);
            data.EyeColorHex = (style.EyeColor ?? PlayerAppearance.DefaultEyePupil).ToHtml(false);
            data.SkinColorHex = (style.SkinColor ?? PlayerAppearance.DefaultSkin).ToHtml(false);
            data.ShirtColorHex = (style.ShirtColor ?? PlayerAppearance.DefaultShirt).ToHtml(false);
            data.UndershirtColorHex = (style.UndershirtColor ?? PlayerAppearance.DefaultUndershirt).ToHtml(false);
            data.PantsColorHex = (style.PantsColor ?? PlayerAppearance.DefaultPants).ToHtml(false);
            data.ShoesColorHex = (style.ShoesColor ?? PlayerAppearance.DefaultShoes).ToHtml(false);
        }
        SaveFiles.Write(GetFilePath(name), data, overwrite: false);
    }

    /// <summary>Save the player's current state (including inventory + equipment).</summary>
    public void Save(string name, Player player)
    {
        var data = new PlrData(name)
        {
            Version = 1,
            CreatedAt = player.Profile.CreatedAt,
            Difficulty = player.Profile.Difficulty,
            UnlockedBiomeTorches = player.Profile.UnlockedBiomeTorches,
            UsingBiomeTorches = player.Profile.UsingBiomeTorches,
            UsedAegisCrystal = player.UsedAegisCrystal,
            UsedAegisFruit = player.UsedAegisFruit,
            UsedArcaneCrystal = player.UsedArcaneCrystal,
            UsedGalaxyPearl = player.UsedGalaxyPearl,
            UsedGummyWorm = player.UsedGummyWorm,
            UsedAmbrosia = player.UsedAmbrosia,
            AteArtisanBread = player.AteArtisanBread,
            ExtraAccessory = player.ExtraAccessory,
            HasBedSpawnPoint = player.HasBedSpawnPoint,
            BedSpawnX = player.BedSpawnPosition.X,
            BedSpawnY = player.BedSpawnPosition.Y,
            BedSpawnZ = player.BedSpawnPosition.Z,
            BedSpawnFurnitureId = player.BedSpawnFurnitureId,
            PlayTimeSeconds = player.Profile.PlayTimeSeconds + (long)player.SessionSeconds,
            Male = player.Profile.Male,
            Team = player.Profile.Team,
            DeathsPve = player.DeathsPve,
            DeathsPvp = player.DeathsPvp,
            PvpEnabled = player.PvpEnabled,
            HairStyle = player.Profile.HairStyle,
            HairColorHex = player.Profile.HairColorHex,
            HairDyeId = player.Profile.HairDyeId,
            EyeColorHex = player.Profile.EyeColorHex,
            SkinColorHex = player.Profile.SkinColorHex,
            ShirtColorHex = player.Profile.ShirtColorHex,
            UndershirtColorHex = player.Profile.UndershirtColorHex,
            PantsColorHex = player.Profile.PantsColorHex,
            ShoesColorHex = player.Profile.ShoesColorHex,
            Health = player.Health,
            HealthMax = player.HealthMax,
            Mana = player.Mana,
            ManaMax = player.ManaMax,
            SelectedIndex = player.Inventory.SelectedIndex,
            MainInventory = SerializeSlots(player.Inventory.Main),
            CoinSlots = SerializeSlots(player.Inventory.Coins),
            AmmoSlots = SerializeSlots(player.Inventory.Ammo),
            PiggyBankItems = SerializeSlots(player.PiggyBankItems),
            SafeItems = SerializeSlots(player.SafeItems),
            DefendersForgeItems = SerializeSlots(player.DefendersForgeItems),
            VoidVaultItems = SerializeSlots(player.VoidVaultItems),
            Held = SerializeSlot(player.Inventory.Held),
            Trash = SerializeSlot(player.Inventory.Trash),
            IsFavorite = player.Profile.IsFavorite,
            ActiveLoadout = player.ActiveLoadout,
            HiddenAccessories = player.Equipment.HiddenAccessories,
            HideInfo = (bool[])player.HideInfo.Clone(),
            OtherLoadouts = player.Loadouts.Select((eq, i) => new PlrLoadout
            {
                Index = i,
                Armor = SerializeSlots([eq.HeadArmor, eq.BodyArmor, eq.LegsArmor]),
                Accessories = SerializeSlots(eq.Accessories),
                VanityArmor = SerializeSlots(eq.VanityArmor),
                VanityAccessories = SerializeSlots(eq.VanityAccessories),
                Hidden = eq.HiddenAccessories,
            }).Where(loadout => loadout.Index != player.ActiveLoadout).ToArray(),
            HeadArmor = SerializeSlot(player.Equipment.HeadArmor),
            BodyArmor = SerializeSlot(player.Equipment.BodyArmor),
            LegsArmor = SerializeSlot(player.Equipment.LegsArmor),
            Accessories = SerializeSlots(player.Equipment.Accessories),
            VanityArmor = SerializeSlots(player.Equipment.VanityArmor),
            VanityAccessories = SerializeSlots(player.Equipment.VanityAccessories),
            Pet = SerializeSlot(player.Equipment.Pet),
            LightPet = SerializeSlot(player.Equipment.LightPet),
            Minecart = SerializeSlot(player.Equipment.Minecart),
            Mount = SerializeSlot(player.Equipment.Mount),
            Hook = SerializeSlot(player.Equipment.Hook),
            AppliedDyeId = player.AppliedDyeId,
            ActiveBuffs = SerializeBuffs(player.Buffs),
        };
        SaveFiles.Write(GetFilePath(name), data);
    }

    public void OpenPlayer(string name, Player player)
    {
        Load(name, player);
    }

    /// <summary>Load player data including inventory and equipment.</summary>
    public void Load(string name, Player player)
    {
        var filePath = GetFilePath(name);
        using var f = File.OpenRead(filePath);
        var data = JsonSerializer.Deserialize<PlrData>(f);
        if (data == null || data.Name != name) throw new InvalidDataException("Invalid character file.");
        Apply(player, data);
    }

    public static void NewGuest(Player player) =>
        Apply(player, new PlrData("guest") { Version = 1, MainInventory = PlrData.StarterItems() });

    private static void Apply(Player player, PlrData data)
    {
        player.Profile = data;
        player.PlayerName = data.Name;
        player.SetDeathCountersForLoad(data.DeathsPve, data.DeathsPvp);
        player.PvpEnabled = data.PvpEnabled;
        player.HealthMax = Math.Max(1, data.HealthMax);
        player.ManaMax = Math.Max(0, data.ManaMax);
        player.RestorePermanentBoosters(data.UsedAegisCrystal, data.UsedAegisFruit,
            data.UsedArcaneCrystal, data.UsedGalaxyPearl, data.UsedGummyWorm,
            data.UsedAmbrosia, data.AteArtisanBread);
        player.Health = Math.Clamp(data.Health, 1, player.HealthMax);
        player.Mana = Math.Clamp(data.Mana, 0, player.ManaMax);
        player.RestoreBedSpawnState(data.HasBedSpawnPoint,
            new Vector3(data.BedSpawnX, data.BedSpawnY, data.BedSpawnZ),
            data.BedSpawnFurnitureId ?? string.Empty);
        // Only migrate the old, uninitialized saves. A deliberately emptied
        // inventory must stay empty on the next launch.
        if (data.Version == 0 && data.MainInventory is not { Length: > 0 })
            data.MainInventory = PlrData.StarterItems();

        // Restore inventory
        DeserializeInto(data.MainInventory, player.Inventory.Main);
        DeserializeInto(data.CoinSlots, player.Inventory.Coins);
        DeserializeInto(data.AmmoSlots, player.Inventory.Ammo);
        DeserializeInto(data.PiggyBankItems, player.PiggyBankItems);
        DeserializeInto(data.SafeItems, player.SafeItems);
        DeserializeInto(data.DefendersForgeItems, player.DefendersForgeItems);
        DeserializeInto(data.VoidVaultItems, player.VoidVaultItems);
        DeserializeInto(data.Held, player.Inventory.Held);
        DeserializeInto(data.Trash, player.Inventory.Trash);
        player.Inventory.StowHeld();
        player.Inventory.SelectedIndex = Math.Clamp(data.SelectedIndex, 0, Inventory.HotbarSize - 1);

        // Keep the active set in the original save fields for backwards compatibility.
        player.ActiveLoadout = Math.Clamp(data.ActiveLoadout, 0, player.Loadouts.Length - 1);
        CopyVisibility(data.HiddenAccessories, player.Equipment.HiddenAccessories);
        player.CopyInfoHiddenFrom(data.HideInfo);
        foreach (var set in data.OtherLoadouts ?? [])
        {
            if (set == null || set.Index < 0 || set.Index >= player.Loadouts.Length || set.Index == player.ActiveLoadout) continue;
            var eq = player.Loadouts[set.Index];
            DeserializeInto(set.Armor, [eq.HeadArmor, eq.BodyArmor, eq.LegsArmor]);
            DeserializeInto(set.Accessories, eq.Accessories);
            DeserializeInto(set.VanityArmor, eq.VanityArmor);
            DeserializeInto(set.VanityAccessories, eq.VanityAccessories);
            CopyVisibility(set.Hidden, eq.HiddenAccessories);
        }
        DeserializeInto(data.HeadArmor, player.Equipment.HeadArmor);
        DeserializeInto(data.BodyArmor, player.Equipment.BodyArmor);
        DeserializeInto(data.LegsArmor, player.Equipment.LegsArmor);
        DeserializeInto(data.Accessories, player.Equipment.Accessories);
        DeserializeInto(data.VanityArmor, player.Equipment.VanityArmor);
        DeserializeInto(data.VanityAccessories, player.Equipment.VanityAccessories);
        DeserializeInto(data.Pet, player.Equipment.Pet);
        DeserializeInto(data.LightPet, player.Equipment.LightPet);
        DeserializeInto(data.Minecart, player.Equipment.Minecart);
        DeserializeInto(data.Mount, player.Equipment.Mount);
        DeserializeInto(data.Hook, player.Equipment.Hook);
        player.AppliedDyeId = data.AppliedDyeId ?? string.Empty;
        player.RestoreExtraAccessory(data.ExtraAccessory);

        // Restore buffs
        DeserializeBuffs(data.ActiveBuffs, player.Buffs);
    }

    /// <summary>List all player save files in user://Players/.</summary>
    public static List<PlrData> ListPlayers()
    {
        var result = new List<PlrData>();
        var dir = ProjectSettings.GlobalizePath(PlrDir);
        if (!Directory.Exists(dir))
            return result;

        foreach (var filePath in Directory.GetFiles(dir, "*.plr"))
        {
            try
            {
                var json = File.ReadAllText(filePath);
                var data = JsonSerializer.Deserialize<PlrData>(json);
                if (data != null && SaveFiles.ValidName(data.Name)
                    && Path.GetFileNameWithoutExtension(filePath) == data.Name)
                    result.Add(data);
            }
            catch
            {
                // Skip corrupt files
            }
        }
        return result;
    }

    /// <summary>Delete a player save file by name.</summary>
    public static void DeletePlayer(string name)
    {
        var filePath = GetFilePath(name);
        if (File.Exists(filePath))
            File.Delete(filePath);
    }

    /// <summary>Rename a player save file, preserving all character data and favorite state.</summary>
    public static bool RenamePlayer(string oldName, string newName)
    {
        if (!SaveFiles.ValidName(oldName) || !SaveFiles.ValidName(newName)) return false;
        if (oldName == newName) return PlayerExists(oldName);
        string oldPath = GetFilePath(oldName);
        if (!File.Exists(oldPath) || PlayerExists(newName)) return false;
        PlrData? data;
        try
        {
            data = JsonSerializer.Deserialize<PlrData>(File.ReadAllText(oldPath));
        }
        catch
        {
            return false;
        }
        if (data == null) return false;
        data.Name = newName;
        try
        {
            SaveFiles.Write(GetFilePath(newName), data, overwrite: false);
        }
        catch
        {
            return false;
        }
        try { File.Delete(oldPath); }
        catch { /* new save is already written and valid */ }
        return true;
    }

    /// <summary>Check if a player save file exists.</summary>
    public static bool PlayerExists(string name)
    {
        return File.Exists(GetFilePath(name));
    }

    // ── Serialization helpers ─────────────────────────────────────

    public static string GetFilePath(string name) => SaveFiles.PathFor(PlrDir, name, ".plr");

    private static void CopyVisibility(bool[]? source, bool[] target)
    {
        if (source != null) Array.Copy(source, target, Math.Min(source.Length, target.Length));
    }

    private static PlrItemData? SerializeSlot(ItemStack? stack)
    {
        if (stack == null || stack.IsEmpty) return null;
        return new PlrItemData { Id = stack.ItemId!, Amount = stack.Amount, PrefixId = stack.PrefixId, IsFavorite = stack.IsFavorite };
    }

    private static PlrItemData[] SerializeSlots(ItemStack[] slots)
    {
        // Retain holes in hotbar, equipment, ammo and coin arrays.
        return slots.Select(slot => SerializeSlot(slot) ?? new PlrItemData()).ToArray();
    }

    private static void DeserializeInto(PlrItemData[]? source, ItemStack[] target)
    {
        // Clear all target slots
        foreach (var slot in target) slot.Clear();

        if (source == null) return;

        for (int i = 0; i < Math.Min(source.Length, target.Length); i++)
        {
            if (source[i] != null && !string.IsNullOrEmpty(source[i].Id))
            {
                target[i].ItemId = source[i].Id;
                target[i].Amount = source[i].Amount;
                target[i].PrefixId = source[i].PrefixId;
                target[i].IsFavorite = source[i].IsFavorite;
            }
        }
    }

    private static void DeserializeInto(PlrItemData? source, ItemStack target)
    {
        target.Clear();
        if (source != null && !string.IsNullOrEmpty(source.Id))
        {
            target.ItemId = source.Id;
            target.Amount = source.Amount;
            target.PrefixId = source.PrefixId;
            target.IsFavorite = source.IsFavorite;
        }
    }

    private static PlrBuffData[] SerializeBuffs(BuffManager buffs)
    {
        var state = buffs.GetSerializableState();
        state.RemoveAll(b => b.Id == "MonsterBanner");
        var result = new PlrBuffData[state.Count];
        for (int i = 0; i < state.Count; i++)
        {
            result[i] = new PlrBuffData { Id = state[i].Id, RemainingTime = state[i].Time };
        }
        return result;
    }

    private static void DeserializeBuffs(PlrBuffData[]? source, BuffManager buffs)
    {
        buffs.ClearAll();
        if (source == null) return;

        var state = new List<(string, float)>();
        foreach (var b in source)
        {
            if (!string.IsNullOrEmpty(b.Id))
                state.Add((b.Id, b.RemainingTime));
        }
        buffs.RestoreFromState(state);
    }
}
