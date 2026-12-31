using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Godot;
using Terraria3D.buffs;
using Terraria3D.entities;
using Terraria3D.entities.components;
using Terraria3D.items;

namespace Terraria3D.modding;

/// <summary>Summary and validation diagnostics from loading a data pack directory.</summary>
public sealed class DataPackLoadResult
{
    public int ItemsAdded { get; internal set; }
    public int ItemsModified { get; internal set; }
    public int MetadataEntries { get; internal set; }
    public int RecipesAdded { get; internal set; }
    public int RecipesRemoved { get; internal set; }
    public int ShimmerTransformsLoaded { get; internal set; }
    public int LootTablesLoaded { get; internal set; }
    public int BuffsLoaded { get; internal set; }
    public int EntitiesLoaded { get; internal set; }
    public List<string> Errors { get; } = [];
    public long ElapsedMilliseconds { get; internal set; }
}

/// <summary>
/// Unified schema-validated JSON data loader shared by BOTH built-in vanilla packs
/// (<c>res://resources/data/vanilla/*.json</c>) and external mods (<c>Data/*.json</c>).
/// Static data enters <see cref="ContentRegistry"/> through the same registration and
/// override APIs available to C# mods; dynamic behavior stays in C# + hooks + Harmony.
/// </summary>
public static class DataPackLoader
{
    public const int SupportedSchemaVersion = 1;
    public const string VanillaDataDir = "res://resources/data/vanilla";

    private static readonly JsonDocumentOptions DocOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly Lazy<ContentRegistry> VanillaFallback = new(LoadStandaloneVanillaFallback);

    /// <summary>
    /// Active registry for runtime static facades. Uses the merged vanilla + mod
    /// <see cref="ModLoader.Content"/> once initialized; lazily loads standalone vanilla
    /// JSON if queried before <see cref="ModLoader.Initialize"/> (e.g. unit tests).
    /// </summary>
    internal static ContentRegistry ActiveContent =>
        ModLoader.IsContentFrozen ? ModLoader.Content : VanillaFallback.Value;

    private static ContentRegistry LoadStandaloneVanillaFallback()
    {
        var registry = new ContentRegistry();
        var result = new DataPackLoadResult();
        LoadFileIfPresent(registry, VanillaDataDir, "items.json", isResPath: true, ownerMod: null,
            (doc, src) => LoadItemsDocument(registry, doc.RootElement, src, null, result), result);
        LoadFileIfPresent(registry, VanillaDataDir, "shimmer.json", isResPath: true, ownerMod: null,
            (doc, src) => LoadShimmerDocument(registry, doc.RootElement, src, result), result);
        registry.Freeze();
        return registry;
    }

    /// <summary>Load the built-in aggregated vanilla JSON pack into the built-in mod.</summary>
    public static DataPackLoadResult LoadVanillaPack(content.TerrariaMod mod)
    {
        var result = LoadDirectory(mod.Registry, VanillaDataDir, mod, isResPath: true);
        GD.Print($"[DataPackLoader] Vanilla pack loaded in {result.ElapsedMilliseconds} ms " +
                 $"(items={result.ItemsAdded}, meta={result.MetadataEntries}, recipes={result.RecipesAdded}, " +
                 $"shimmer={result.ShimmerTransformsLoaded}, loot={result.LootTablesLoaded}, " +
                 $"buffs={result.BuffsLoaded}, entities={result.EntitiesLoaded}, errors={result.Errors.Count}).");
        return result;
    }

    /// <summary>
    /// Load any present aggregated JSON files (<c>items.json</c>, <c>recipes.json</c>,
    /// <c>shimmer.json</c>, <c>loot_tables.json</c>, <c>buffs.json</c>, <c>entities.json</c>)
    /// from a directory into <paramref name="registry"/>.
    /// </summary>
    public static DataPackLoadResult LoadDirectory(
        ContentRegistry registry,
        string directoryPath,
        Mod? ownerMod = null,
        bool isResPath = false)
    {
        var sw = Stopwatch.StartNew();
        var result = new DataPackLoadResult();

        LoadFileIfPresent(registry, directoryPath, "buffs.json", isResPath, ownerMod,
            (doc, src) => LoadBuffsDocument(registry, doc.RootElement, src, result), result);
        LoadFileIfPresent(registry, directoryPath, "items.json", isResPath, ownerMod,
            (doc, src) => LoadItemsDocument(registry, doc.RootElement, src, ownerMod, result), result);
        LoadFileIfPresent(registry, directoryPath, "entities.json", isResPath, ownerMod,
            (doc, src) => LoadEntitiesDocument(registry, doc.RootElement, src, result), result);
        LoadFileIfPresent(registry, directoryPath, "loot_tables.json", isResPath, ownerMod,
            (doc, src) => LoadLootTablesDocument(registry, doc.RootElement, src, result), result);
        LoadFileIfPresent(registry, directoryPath, "recipes.json", isResPath, ownerMod,
            (doc, src) => LoadRecipesDocument(registry, doc.RootElement, src, result), result);
        LoadFileIfPresent(registry, directoryPath, "shimmer.json", isResPath, ownerMod,
            (doc, src) => LoadShimmerDocument(registry, doc.RootElement, src, result), result);

        sw.Stop();
        result.ElapsedMilliseconds = sw.ElapsedMilliseconds;
        return result;
    }

    // ── File I/O helpers ────────────────────────────────────────────────

    private static void LoadFileIfPresent(
        ContentRegistry registry,
        string directoryPath,
        string fileName,
        bool isResPath,
        Mod? ownerMod,
        Action<JsonDocument, string> parser,
        DataPackLoadResult result)
    {
        string fullPath = isResPath
            ? $"{directoryPath.TrimEnd('/')}/{fileName}"
            : Path.Combine(directoryPath, fileName);

        string? json = ReadTextIfExists(fullPath, isResPath);
        if (json == null)
            return;

        try
        {
            using var doc = JsonDocument.Parse(json, DocOptions);
            if (!ValidateSchemaVersion(doc.RootElement, fullPath, result))
                return;
            parser(doc, fullPath);
        }
        catch (JsonException ex)
        {
            ReportError(result, fullPath, $"Invalid JSON syntax: {ex.Message}");
        }
        catch (Exception ex)
        {
            ReportError(result, fullPath, $"Unexpected load error: {ex.Message}");
        }
    }

    private static string? ReadTextIfExists(string path, bool isResPath)
    {
        if (isResPath)
        {
            try
            {
                if (Godot.FileAccess.FileExists(path))
                    return Godot.FileAccess.GetFileAsString(path);
            }
            catch
            {
                // Outside Godot runtime (pure .NET test host): fall back to filesystem lookup.
            }

            string? resolved = ResolveResPathOnDisk(path);
            return resolved != null && File.Exists(resolved) ? File.ReadAllText(resolved) : null;
        }

        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    private static string? ResolveResPathOnDisk(string resPath)
    {
        if (!resPath.StartsWith("res://", StringComparison.Ordinal))
            return null;
        string relative = resPath["res://".Length..].Replace('/', Path.DirectorySeparatorChar);
        foreach (string start in new[] { System.Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            for (int depth = 0; depth < 8 && dir != null; depth++, dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "project.godot")))
                    return Path.Combine(dir.FullName, relative);
            }
        }
        return null;
    }

    private static bool ValidateSchemaVersion(JsonElement root, string source, DataPackLoadResult result)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            ReportError(result, source, "Root JSON value must be an object.");
            return false;
        }
        if (root.TryGetProperty("schemaVersion", out var verEl))
        {
            if (verEl.ValueKind != JsonValueKind.Number || !verEl.TryGetInt32(out int ver) || ver != SupportedSchemaVersion)
            {
                ReportError(result, source, $"Unsupported schemaVersion (expected {SupportedSchemaVersion}).");
                return false;
            }
        }
        return true;
    }

    private static void ReportError(DataPackLoadResult result, string source, string message)
    {
        string formatted = $"[DataPackLoader] {source}: {message}";
        result.Errors.Add(formatted);
        try { GD.PushError(formatted); }
        catch { /* Headless non-Godot unit test context */ }
    }

    private static int ParseItemSpriteNumber(string sprite) =>
        sprite.StartsWith("Item_", StringComparison.Ordinal) &&
        int.TryParse(sprite.AsSpan(5), out int num) ? num : 0;

    // ── items.json ──────────────────────────────────────────────────────

    private static void LoadItemsDocument(
        ContentRegistry registry,
        JsonElement root,
        string source,
        Mod? ownerMod,
        DataPackLoadResult result)
    {
        // Optional root-level vanilla numeric rarity arrays.
        if (root.TryGetProperty("rarityByNumericId", out var rareArr) && rareArr.ValueKind == JsonValueKind.Array)
        {
            var rarities = new sbyte[rareArr.GetArrayLength()];
            int i = 0;
            foreach (var el in rareArr.EnumerateArray())
            {
                if (el.TryGetInt32(out int v))
                    rarities[i] = (sbyte)Math.Clamp(v, sbyte.MinValue, sbyte.MaxValue);
                i++;
            }
            int[] experts = [];
            if (root.TryGetProperty("expertNumericIds", out var expArr) && expArr.ValueKind == JsonValueKind.Array)
            {
                experts = new int[expArr.GetArrayLength()];
                int j = 0;
                foreach (var el in expArr.EnumerateArray())
                {
                    if (el.TryGetInt32(out int id))
                        experts[j] = id;
                    j++;
                }
            }
            registry.SetVanillaNumericRarityTable(rarities, experts);
        }

        if (!root.TryGetProperty("items", out var itemsEl))
            return;
        if (itemsEl.ValueKind != JsonValueKind.Object)
        {
            ReportError(result, source, "'items' must be a JSON object keyed by item ID.");
            return;
        }

        foreach (var prop in itemsEl.EnumerateObject())
        {
            string id = prop.Name;
            if (string.IsNullOrWhiteSpace(id))
            {
                ReportError(result, source, "Item ID cannot be empty.");
                continue;
            }
            if (prop.Value.ValueKind != JsonValueKind.Object)
            {
                ReportError(result, source, $"Item '{id}' entry must be an object.");
                continue;
            }

            JsonElement el = prop.Value;
            bool metadataOnly = GetBool(el, "metadataOnly", false);
            bool isOverride = GetBool(el, "override", false);

            if (!metadataOnly)
            {
                if (isOverride)
                {
                    if (!registry.TryGetItemMutable(id, out var existing) || existing == null)
                    {
                        ReportError(result, source, $"Cannot override unknown item '{id}'.");
                        continue;
                    }
                    if (!TryPatchItem(existing, el, id, source, result, out var patched))
                        continue;
                    registry.ReplaceItem(id, patched!);
                    result.ItemsModified++;
                }
                else
                {
                    if (!TryParseNewItem(el, id, source, result, out var created))
                        continue;
                    try
                    {
                        registry.RegisterItem(id, created!);
                        result.ItemsAdded++;
                    }
                    catch (InvalidOperationException ex)
                    {
                        ReportError(result, source, ex.Message);
                        continue;
                    }
                }
            }

            if (ApplyItemMetadata(registry, id, el, ownerMod, source, result))
                result.MetadataEntries++;
        }
    }

    private static bool TryParseNewItem(
        JsonElement el,
        string id,
        string source,
        DataPackLoadResult result,
        out ItemType? item)
    {
        item = null;
        string? displayName = GetString(el, "displayName");
        if (string.IsNullOrWhiteSpace(displayName))
        {
            ReportError(result, source, $"Item '{id}' is missing required 'displayName'.");
            return false;
        }
        string? catStr = GetString(el, "category");
        if (string.IsNullOrWhiteSpace(catStr) ||
            !Enum.TryParse<ItemCategory>(catStr, ignoreCase: true, out var category))
        {
            ReportError(result, source, $"Item '{id}' has missing or invalid category '{catStr}'.");
            return false;
        }
        int maxStack = GetInt(el, "maxStack", 0);
        if (maxStack <= 0)
        {
            ReportError(result, source, $"Item '{id}' must specify 'maxStack' > 0.");
            return false;
        }

        var baseline = new ItemType(displayName, category, maxStack);
        return TryPatchItem(baseline, el, id, source, result, out item);
    }

    private static bool TryPatchItem(
        ItemType baseItem,
        JsonElement el,
        string id,
        string source,
        DataPackLoadResult result,
        out ItemType? patched)
    {
        patched = null;
        ItemCategory category = baseItem.Category;
        if (el.TryGetProperty("category", out var catEl))
        {
            string? catStr = catEl.ValueKind == JsonValueKind.String ? catEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(catStr) ||
                !Enum.TryParse(catStr, ignoreCase: true, out category))
            {
                ReportError(result, source, $"Item '{id}' has invalid category '{catStr}'.");
                return false;
            }
        }

        int maxStack = el.TryGetProperty("maxStack", out var msEl) && msEl.TryGetInt32(out int ms)
            ? ms : baseItem.MaxStack;
        if (maxStack <= 0)
        {
            ReportError(result, source, $"Item '{id}' has invalid maxStack {maxStack}.");
            return false;
        }

        string? buffOnUse = baseItem.BuffOnUse;
        if (el.TryGetProperty("buffOnUse", out var bouEl))
            buffOnUse = bouEl.ValueKind == JsonValueKind.Null ? null : bouEl.GetString();

        float? buffDuration = baseItem.BuffDuration;
        if (el.TryGetProperty("buffDuration", out var bdEl))
            buffDuration = bdEl.ValueKind == JsonValueKind.Null ? null : bdEl.GetSingle();

        patched = baseItem with
        {
            DisplayName = el.TryGetProperty("displayName", out var dnEl) ? dnEl.GetString() ?? baseItem.DisplayName : baseItem.DisplayName,
            Category = category,
            MaxStack = maxStack,
            IsConsumable = GetBool(el, "isConsumable", baseItem.IsConsumable),
            Tooltip = el.TryGetProperty("tooltip", out var ttEl) ? ttEl.GetString() ?? "" : baseItem.Tooltip,
            Damage = GetInt(el, "damage", baseItem.Damage),
            Defense = GetInt(el, "defense", baseItem.Defense),
            DamageBonus = GetFloat(el, "damageBonus", baseItem.DamageBonus),
            SpeedBonus = GetFloat(el, "speedBonus", baseItem.SpeedBonus),
            ManaBonus = GetInt(el, "manaBonus", baseItem.ManaBonus),
            HealthBonus = GetInt(el, "healthBonus", baseItem.HealthBonus),
            BuffOnUse = buffOnUse,
            BuffDuration = buffDuration,
            RangedDamageBonus = GetFloat(el, "rangedDamageBonus", baseItem.RangedDamageBonus),
            RangedCritBonus = GetInt(el, "rangedCritBonus", baseItem.RangedCritBonus),
            MagicDamageBonus = GetFloat(el, "magicDamageBonus", baseItem.MagicDamageBonus),
            MagicCritBonus = GetInt(el, "magicCritBonus", baseItem.MagicCritBonus),
            SummonDamageBonus = GetFloat(el, "summonDamageBonus", baseItem.SummonDamageBonus),
            MaxMinionsBonus = GetInt(el, "maxMinionsBonus", baseItem.MaxMinionsBonus),
            MaxTurretsBonus = GetInt(el, "maxTurretsBonus", baseItem.MaxTurretsBonus),
            WhipRangeBonus = GetFloat(el, "whipRangeBonus", baseItem.WhipRangeBonus),
            ManaCostReduction = GetFloat(el, "manaCostReduction", baseItem.ManaCostReduction),
            AmmoSaveChance = GetFloat(el, "ammoSaveChance", baseItem.AmmoSaveChance),
            CritBonus = GetInt(el, "critBonus", baseItem.CritBonus),
            MeleeDamageBonus = GetFloat(el, "meleeDamageBonus", baseItem.MeleeDamageBonus),
            MeleeCritBonus = GetInt(el, "meleeCritBonus", baseItem.MeleeCritBonus),
            MeleeSpeedBonus = GetFloat(el, "meleeSpeedBonus", baseItem.MeleeSpeedBonus),
            LifeRegenBonus = GetFloat(el, "lifeRegenBonus", baseItem.LifeRegenBonus),
            HealAmount = GetInt(el, "healAmount", baseItem.HealAmount),
            ManaAmount = GetInt(el, "manaAmount", baseItem.ManaAmount),
            TileBoost = GetInt(el, "tileBoost", baseItem.TileBoost),
            KnockBack = el.TryGetProperty("knockBack", out var kbEl) && kbEl.ValueKind == JsonValueKind.Number
                ? kbEl.GetSingle()
                : baseItem.KnockBack,
        };
        return true;
    }

    private static bool ApplyItemMetadata(
        ContentRegistry registry,
        string id,
        JsonElement el,
        Mod? ownerMod,
        string source,
        DataPackLoadResult result)
    {
        bool any = false;

        if (el.TryGetProperty("icon", out var iconEl) || el.TryGetProperty("numericId", out _) || el.TryGetProperty("iconFrames", out _))
        {
            registry.ItemIconsMutable.TryGetValue(id, out var existingIcon);
            string sprite = iconEl.ValueKind == JsonValueKind.String
                ? iconEl.GetString() ?? existingIcon.Sprite
                : existingIcon.Sprite ?? "";
            int frames = GetInt(el, "iconFrames", existingIcon.VerticalFrames > 0 ? existingIcon.VerticalFrames : 1);
            int numericId = el.TryGetProperty("numericId", out var numEl) && numEl.TryGetInt32(out int parsedNum)
                ? parsedNum
                : (iconEl.ValueKind == JsonValueKind.String ? ParseItemSpriteNumber(sprite) : existingIcon.NumericId);

            Texture2D? directTex = existingIcon.DirectTexture;
            if (ownerMod?.Resources != null && IsImageFileName(sprite))
            {
                string texPath = sprite.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase)
                    ? sprite["Textures/".Length..]
                    : sprite;
                if (File.Exists(Path.Combine(ownerMod.Resources.TexturesDir, texPath)))
                    directTex = ownerMod.Resources.LoadTexture(texPath);
            }

            registry.SetItemIcon(id, new ItemIconInfo(sprite, numericId, Math.Max(1, frames), directTex));
            any = true;
        }

        if (el.TryGetProperty("price", out var priceEl) && priceEl.TryGetInt32(out int price))
        {
            registry.SetItemPrice(id, price);
            any = true;
        }

        if (el.TryGetProperty("autoReuse", out var arEl) && arEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            registry.SetItemAutoReuse(id, arEl.GetBoolean());
            any = true;
        }

        if (el.TryGetProperty("channel", out var chEl) && chEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            registry.SetItemChannel(id, chEl.GetBoolean());
            any = true;
        }

        if (el.TryGetProperty("useSound", out var useSoundEl))
        {
            string sound = useSoundEl.ValueKind == JsonValueKind.String
                ? useSoundEl.GetString() ?? ""
                : "";
            int variants = GetInt(el, "useSoundVariants", 1);
            if (variants <= 0)
            {
                ReportError(result, source, $"Item '{id}' useSoundVariants must be > 0.");
                variants = 1;
            }
            float useVolume = GetFloat(el, "useSoundVolume", 1f);
            float usePitchVariance = GetFloat(el, "useSoundPitchVariance", 0f);
            if (useVolume < 0f || usePitchVariance < 0f)
            {
                ReportError(result, source, $"Item '{id}' useSound volume/pitch variance must be >= 0.");
                useVolume = Math.Max(0f, useVolume);
                usePitchVariance = Math.Max(0f, usePitchVariance);
            }
            registry.SetItemUseSound(id, new ItemUseSoundInfo(sound, variants, useVolume, usePitchVariance));
            any = true;
        }

        if (el.TryGetProperty("tool", out var toolEl))
        {
            if (toolEl.ValueKind == JsonValueKind.Null)
            {
                registry.SetItemToolStats(id, ToolStats.None);
                any = true;
            }
            else if (toolEl.ValueKind == JsonValueKind.Object)
            {
                int useTime = GetInt(toolEl, "useTime", 0);
                int useAnimation = GetInt(toolEl, "useAnimation", 0);
                if (useTime <= 0 || useAnimation <= 0)
                {
                    ReportError(result, source, $"Item '{id}' tool stats require useTime > 0 and useAnimation > 0.");
                }
                else
                {
                    registry.SetItemToolStats(id, new ToolStats(
                        Pick: GetInt(toolEl, "pick", 0),
                        Axe: GetInt(toolEl, "axe", 0),
                        Hammer: GetInt(toolEl, "hammer", 0),
                        UseTime: useTime,
                        UseAnimation: useAnimation,
                        TileBoost: GetInt(toolEl, "tileBoost", 0)));
                    any = true;
                }
            }
        }

        bool hasRarity = el.TryGetProperty("rarity", out var rarEl);
        bool hasExpert = el.TryGetProperty("isExpert", out var expEl);
        if (hasRarity || hasExpert)
        {
            int rarity = hasRarity && rarEl.TryGetInt32(out int rv)
                ? rv
                : (registry.ItemRaritiesMutable.TryGetValue(id, out int existingRare) ? existingRare : 0);
            bool? isExpert = hasExpert && expEl.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? expEl.GetBoolean()
                : null;
            registry.SetItemRarity(id, rarity, isExpert);
            any = true;
        }

        if (el.TryGetProperty("researchCount", out var rcEl) && rcEl.TryGetInt32(out int rc))
        {
            registry.SetItemResearchCount(id, rc);
            any = true;
        }

        return any;
    }

    private static bool IsImageFileName(string sprite)
    {
        if (string.IsNullOrEmpty(sprite) || sprite.StartsWith("res://", StringComparison.Ordinal))
            return false;
        string lower = sprite.ToLowerInvariant();
        return lower.EndsWith(".png", StringComparison.Ordinal) ||
               lower.EndsWith(".jpg", StringComparison.Ordinal) ||
               lower.EndsWith(".jpeg", StringComparison.Ordinal) ||
               lower.EndsWith(".webp", StringComparison.Ordinal) ||
               lower.EndsWith(".bmp", StringComparison.Ordinal) ||
               lower.EndsWith(".tga", StringComparison.Ordinal);
    }

    // ── recipes.json ────────────────────────────────────────────────────

    private static void LoadRecipesDocument(
        ContentRegistry registry,
        JsonElement root,
        string source,
        DataPackLoadResult result)
    {
        if (root.TryGetProperty("remove", out var removeEl) && removeEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var rem in removeEl.EnumerateArray())
            {
                if (rem.ValueKind != JsonValueKind.Object) continue;
                string? targetResult = GetString(rem, "result");
                if (string.IsNullOrWhiteSpace(targetResult))
                {
                    ReportError(result, source, "Recipe removal entry missing 'result'.");
                    continue;
                }
                bool filterStation = rem.TryGetProperty("station", out var stEl);
                string? targetStation = filterStation && stEl.ValueKind == JsonValueKind.String
                    ? stEl.GetString()
                    : null;
                result.RecipesRemoved += registry.RemoveRecipes(r =>
                    r.ResultItemId == targetResult &&
                    (!filterStation || r.RequiredStation == targetStation));
            }
        }

        if (!root.TryGetProperty("recipes", out var recipesEl))
            return;
        if (recipesEl.ValueKind != JsonValueKind.Array)
        {
            ReportError(result, source, "'recipes' must be a JSON array.");
            return;
        }

        foreach (var rEl in recipesEl.EnumerateArray())
        {
            if (rEl.ValueKind != JsonValueKind.Object)
            {
                ReportError(result, source, "Recipe entry must be an object.");
                continue;
            }
            string? resId = GetString(rEl, "result");
            int amount = GetInt(rEl, "amount", 1);
            if (string.IsNullOrWhiteSpace(resId) || amount <= 0)
            {
                ReportError(result, source, $"Invalid recipe result '{resId}' (amount={amount}).");
                continue;
            }
            if (!rEl.TryGetProperty("ingredients", out var ingArr) ||
                ingArr.ValueKind != JsonValueKind.Array ||
                ingArr.GetArrayLength() == 0)
            {
                ReportError(result, source, $"Recipe for '{resId}' must have a non-empty 'ingredients' array.");
                continue;
            }

            var ingredients = new List<(string ItemId, int Amount)>(ingArr.GetArrayLength());
            bool valid = true;
            foreach (var ing in ingArr.EnumerateArray())
            {
                string? ingId = GetString(ing, "id");
                int ingAmt = GetInt(ing, "amount", 1);
                if (string.IsNullOrWhiteSpace(ingId) || ingAmt <= 0)
                {
                    ReportError(result, source, $"Recipe for '{resId}' has invalid ingredient '{ingId}' (amount={ingAmt}).");
                    valid = false;
                    break;
                }
                ingredients.Add((ingId, ingAmt));
            }
            if (!valid) continue;

            string? station = rEl.TryGetProperty("station", out var sEl) && sEl.ValueKind == JsonValueKind.String
                ? sEl.GetString()
                : null;
            bool needEctoMist = GetBool(rEl, "needEctoMist", false);
            registry.RegisterRecipe(new Recipe(resId, amount, ingredients.ToArray(), station, needEctoMist));
            result.RecipesAdded++;
        }
    }

    // ── shimmer.json ────────────────────────────────────────────────────

    private static void LoadShimmerDocument(
        ContentRegistry registry,
        JsonElement root,
        string source,
        DataPackLoadResult result)
    {
        if (root.TryGetProperty("direct", out var directEl) && directEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in directEl.EnumerateObject())
            {
                string? target = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : null;
                registry.SetShimmerDirect(p.Name, target);
                result.ShimmerTransformsLoaded++;
            }
        }
        if (root.TryGetProperty("countsAsItem", out var caEl) && caEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in caEl.EnumerateObject())
            {
                string? target = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : null;
                registry.SetShimmerCountsAs(p.Name, target, forDecraft: false);
            }
        }
        if (root.TryGetProperty("countsAsItemForDecraft", out var cadEl) && cadEl.ValueKind == JsonValueKind.Object)
        {
            foreach (var p in cadEl.EnumerateObject())
            {
                string? target = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : null;
                registry.SetShimmerCountsAs(p.Name, target, forDecraft: true);
            }
        }
        if (root.TryGetProperty("postMoonlord", out var pmlEl) && pmlEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in pmlEl.EnumerateArray())
            {
                string? id = el.ValueKind == JsonValueKind.String ? el.GetString() : null;
                if (!string.IsNullOrWhiteSpace(id))
                    registry.ShimmerPostMoonlordMutable.Add(id);
            }
        }
        if (root.TryGetProperty("commonCoins", out var ccEl) && ccEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in ccEl.EnumerateArray())
            {
                string? id = el.ValueKind == JsonValueKind.String ? el.GetString() : null;
                if (!string.IsNullOrWhiteSpace(id))
                    registry.SetShimmerCommonCoin(id, true);
            }
        }
    }

    // ── loot_tables.json ────────────────────────────────────────────────

    private static void LoadLootTablesDocument(
        ContentRegistry registry,
        JsonElement root,
        string source,
        DataPackLoadResult result)
    {
        if (!root.TryGetProperty("tables", out var tablesEl))
            return;
        if (tablesEl.ValueKind != JsonValueKind.Object)
        {
            ReportError(result, source, "'tables' must be a JSON object keyed by entity ID.");
            return;
        }

        foreach (var prop in tablesEl.EnumerateObject())
        {
            string entityId = prop.Name;
            string mode = "replace";
            JsonElement entriesEl;
            if (prop.Value.ValueKind == JsonValueKind.Array)
            {
                entriesEl = prop.Value;
            }
            else if (prop.Value.ValueKind == JsonValueKind.Object &&
                     prop.Value.TryGetProperty("entries", out var innerEntries) &&
                     innerEntries.ValueKind == JsonValueKind.Array)
            {
                mode = GetString(prop.Value, "mode") ?? "replace";
                entriesEl = innerEntries;
            }
            else
            {
                ReportError(result, source, $"Loot table '{entityId}' must be an array or an object with 'entries'.");
                continue;
            }

            var list = new List<LootEntry>(entriesEl.GetArrayLength());
            bool valid = true;
            foreach (var eEl in entriesEl.EnumerateArray())
            {
                string? itemId = GetString(eEl, "itemId");
                float dropChance = GetFloat(eEl, "dropChance", -1f);
                int minAmount = GetInt(eEl, "minAmount", 1);
                int maxAmount = GetInt(eEl, "maxAmount", 1);
                if (string.IsNullOrWhiteSpace(itemId) || dropChance < 0f || minAmount < 1 || maxAmount < minAmount)
                {
                    ReportError(result, source, $"Loot table '{entityId}' has invalid entry for '{itemId}'.");
                    valid = false;
                    break;
                }
                float? expertChance = eEl.TryGetProperty("expertChance", out var ecEl) && ecEl.ValueKind == JsonValueKind.Number
                    ? ecEl.GetSingle()
                    : null;
                list.Add(new LootEntry(
                    ItemId: itemId,
                    DropChance: dropChance,
                    MinAmount: minAmount,
                    MaxAmount: maxAmount,
                    WorldEvil: GetString(eEl, "worldEvil"),
                    HardmodeOnly: GetBool(eEl, "hardmodeOnly", false),
                    NotHardmodeOnly: GetBool(eEl, "notHardmodeOnly", false),
                    NotExpertOnly: GetBool(eEl, "notExpertOnly", false),
                    BossDefeated: GetString(eEl, "bossDefeated"),
                    ExpertChance: expertChance,
                    WindyOnly: GetBool(eEl, "windyOnly", false)));
            }
            if (!valid) continue;

            if (string.Equals(mode, "append", StringComparison.OrdinalIgnoreCase))
                registry.AppendLootTable(entityId, list.ToArray());
            else
                registry.ReplaceLootTable(entityId, list.ToArray());
            result.LootTablesLoaded++;
        }
    }

    // ── buffs.json ──────────────────────────────────────────────────────

    private static void LoadBuffsDocument(
        ContentRegistry registry,
        JsonElement root,
        string source,
        DataPackLoadResult result)
    {
        if (!root.TryGetProperty("buffs", out var buffsEl))
            return;
        if (buffsEl.ValueKind != JsonValueKind.Object)
        {
            ReportError(result, source, "'buffs' must be a JSON object keyed by buff ID.");
            return;
        }

        foreach (var prop in buffsEl.EnumerateObject())
        {
            string id = prop.Name;
            JsonElement el = prop.Value;
            if (el.ValueKind != JsonValueKind.Object)
            {
                ReportError(result, source, $"Buff '{id}' entry must be an object.");
                continue;
            }
            bool isOverride = GetBool(el, "override", false);
            if (!isOverride)
            {
                string? name = GetString(el, "name");
                string? catStr = GetString(el, "category");
                float duration = GetFloat(el, "defaultDuration", -1f);
                if (string.IsNullOrWhiteSpace(name) ||
                    string.IsNullOrWhiteSpace(catStr) ||
                    !Enum.TryParse<BuffCategory>(catStr, ignoreCase: true, out var category) ||
                    duration < 0f)
                {
                    ReportError(result, source, $"Buff '{id}' is missing valid name/category/defaultDuration.");
                    continue;
                }
                BuffEffect? effects = el.TryGetProperty("effects", out var effEl) && effEl.ValueKind == JsonValueKind.Object
                    ? ParseBuffEffect(new BuffEffect(), effEl)
                    : null;
                try
                {
                    registry.RegisterBuff(id, new BuffData(
                        Name: name,
                        Category: category,
                        DefaultDuration: duration,
                        Effects: effects,
                        Group: GetString(el, "group") ?? "",
                        Cancelable: GetBool(el, "cancelable", true),
                        DowngradeTo: GetString(el, "downgradeTo")));
                    result.BuffsLoaded++;
                }
                catch (InvalidOperationException ex)
                {
                    ReportError(result, source, ex.Message);
                }
            }
            else
            {
                if (!registry.BuffsMutable.TryGetValue(id, out var existing))
                {
                    ReportError(result, source, $"Cannot override unknown buff '{id}'.");
                    continue;
                }
                BuffCategory category = existing.Category;
                if (el.TryGetProperty("category", out var cEl))
                {
                    if (!Enum.TryParse(cEl.GetString(), ignoreCase: true, out category))
                    {
                        ReportError(result, source, $"Buff '{id}' has invalid category.");
                        continue;
                    }
                }
                BuffEffect? effects = el.TryGetProperty("effects", out var effEl)
                    ? (effEl.ValueKind == JsonValueKind.Null ? null : ParseBuffEffect(existing.Effects ?? new BuffEffect(), effEl))
                    : existing.Effects;
                registry.ReplaceBuff(id, existing with
                {
                    Name = el.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? existing.Name : existing.Name,
                    Category = category,
                    DefaultDuration = GetFloat(el, "defaultDuration", existing.DefaultDuration),
                    Effects = effects,
                    Group = el.TryGetProperty("group", out var gEl) ? gEl.GetString() ?? "" : existing.Group,
                    Cancelable = GetBool(el, "cancelable", existing.Cancelable),
                    DowngradeTo = el.TryGetProperty("downgradeTo", out var dtEl)
                        ? (dtEl.ValueKind == JsonValueKind.Null ? null : dtEl.GetString())
                        : existing.DowngradeTo,
                });
                result.BuffsLoaded++;
            }
        }
    }

    private static BuffEffect ParseBuffEffect(BuffEffect baseEff, JsonElement el) => baseEff with
    {
        HealthRegenPerSec = GetFloat(el, "healthRegenPerSec", baseEff.HealthRegenPerSec),
        ManaRegenPerSec = GetFloat(el, "manaRegenPerSec", baseEff.ManaRegenPerSec),
        DefenseBonus = GetInt(el, "defenseBonus", baseEff.DefenseBonus),
        SpeedMultiplier = GetFloat(el, "speedMultiplier", baseEff.SpeedMultiplier),
        DamageMultiplier = GetFloat(el, "damageMultiplier", baseEff.DamageMultiplier),
        MaxHealthBonus = GetInt(el, "maxHealthBonus", baseEff.MaxHealthBonus),
        MaxManaBonus = GetInt(el, "maxManaBonus", baseEff.MaxManaBonus),
        DamagePerSec = GetFloat(el, "damagePerSec", baseEff.DamagePerSec),
        CritBonus = GetInt(el, "critBonus", baseEff.CritBonus),
        MeleeSpeedBonus = GetFloat(el, "meleeSpeedBonus", baseEff.MeleeSpeedBonus),
        MinionKnockbackBonus = GetFloat(el, "minionKnockbackBonus", baseEff.MinionKnockbackBonus),
        PickSpeedReduction = GetFloat(el, "pickSpeedReduction", baseEff.PickSpeedReduction),
        MeleeDamageBonus = GetFloat(el, "meleeDamageBonus", baseEff.MeleeDamageBonus),
        MeleeCritBonus = GetInt(el, "meleeCritBonus", baseEff.MeleeCritBonus),
        MagicDamageBonus = GetFloat(el, "magicDamageBonus", baseEff.MagicDamageBonus),
        MaxMinionsBonus = GetInt(el, "maxMinionsBonus", baseEff.MaxMinionsBonus),
        AmmoSaveChance = GetFloat(el, "ammoSaveChance", baseEff.AmmoSaveChance),
        MaxHealthPercentBonus = GetFloat(el, "maxHealthPercentBonus", baseEff.MaxHealthPercentBonus),
        DamageReduction = GetFloat(el, "damageReduction", baseEff.DamageReduction),
        ArrowDamageBonus = GetFloat(el, "arrowDamageBonus", baseEff.ArrowDamageBonus),
        FishingPowerBonus = GetInt(el, "fishingPowerBonus", baseEff.FishingPowerBonus),
        SummonDamageBonus = GetFloat(el, "summonDamageBonus", baseEff.SummonDamageBonus),
    };

    // ── entities.json ───────────────────────────────────────────────────

    private static void LoadEntitiesDocument(
        ContentRegistry registry,
        JsonElement root,
        string source,
        DataPackLoadResult result)
    {
        if (!root.TryGetProperty("entities", out var entitiesEl))
            return;
        if (entitiesEl.ValueKind != JsonValueKind.Object)
        {
            ReportError(result, source, "'entities' must be a JSON object keyed by entity ID.");
            return;
        }

        foreach (var prop in entitiesEl.EnumerateObject())
        {
            string id = prop.Name;
            JsonElement el = prop.Value;
            if (el.ValueKind != JsonValueKind.Object)
            {
                ReportError(result, source, $"Entity '{id}' entry must be an object.");
                continue;
            }
            bool isOverride = GetBool(el, "override", false);
            if (!isOverride)
            {
                string? displayName = GetString(el, "displayName");
                string? catStr = GetString(el, "category");
                int baseHealth = GetInt(el, "baseHealth", 0);
                if (string.IsNullOrWhiteSpace(displayName) ||
                    string.IsNullOrWhiteSpace(catStr) ||
                    !Enum.TryParse<EntityCategory>(catStr, ignoreCase: true, out var category) ||
                    baseHealth <= 0)
                {
                    ReportError(result, source, $"Entity '{id}' is missing valid displayName/category/baseHealth.");
                    continue;
                }
                string[] biomes = ParseStringArray(el, "spawnBiomes", []);
                try
                {
                    registry.RegisterEntity(id, new EntityType(
                        DisplayName: displayName,
                        Category: category,
                        BaseHealth: baseHealth,
                        Defense: GetInt(el, "defense", 0),
                        MoveSpeed: GetFloat(el, "moveSpeed", 0f),
                        KnockbackResistance: GetFloat(el, "knockbackResistance", 0f),
                        IsFlying: GetBool(el, "isFlying", false),
                        ContactDamage: GetInt(el, "contactDamage", 0),
                        AggroRange: GetFloat(el, "aggroRange", 0f),
                        SpawnBiomes: biomes,
                        MinSpawnDepth: GetInt(el, "minSpawnDepth", 0),
                        MaxSpawnDepth: GetInt(el, "maxSpawnDepth", 0),
                        MaxSpawnCount: GetInt(el, "maxSpawnCount", 0)));
                    result.EntitiesLoaded++;
                }
                catch (InvalidOperationException ex)
                {
                    ReportError(result, source, ex.Message);
                }
            }
            else
            {
                if (!registry.EntitiesMutable.TryGetValue(id, out var existing))
                {
                    ReportError(result, source, $"Cannot override unknown entity '{id}'.");
                    continue;
                }
                EntityCategory category = existing.Category;
                if (el.TryGetProperty("category", out var cEl))
                {
                    if (!Enum.TryParse(cEl.GetString(), ignoreCase: true, out category))
                    {
                        ReportError(result, source, $"Entity '{id}' has invalid category.");
                        continue;
                    }
                }
                registry.ReplaceEntity(id, existing with
                {
                    DisplayName = el.TryGetProperty("displayName", out var dnEl) ? dnEl.GetString() ?? existing.DisplayName : existing.DisplayName,
                    Category = category,
                    BaseHealth = GetInt(el, "baseHealth", existing.BaseHealth),
                    Defense = GetInt(el, "defense", existing.Defense),
                    MoveSpeed = GetFloat(el, "moveSpeed", existing.MoveSpeed),
                    KnockbackResistance = GetFloat(el, "knockbackResistance", existing.KnockbackResistance),
                    IsFlying = GetBool(el, "isFlying", existing.IsFlying),
                    ContactDamage = GetInt(el, "contactDamage", existing.ContactDamage),
                    AggroRange = GetFloat(el, "aggroRange", existing.AggroRange),
                    SpawnBiomes = ParseStringArray(el, "spawnBiomes", existing.SpawnBiomes),
                    MinSpawnDepth = GetInt(el, "minSpawnDepth", existing.MinSpawnDepth),
                    MaxSpawnDepth = GetInt(el, "maxSpawnDepth", existing.MaxSpawnDepth),
                    MaxSpawnCount = GetInt(el, "maxSpawnCount", existing.MaxSpawnCount),
                });
                result.EntitiesLoaded++;
            }
        }
    }

    // ── Primitive JSON helpers ──────────────────────────────────────────

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int GetInt(JsonElement el, string prop, int fallback) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : fallback;

    private static float GetFloat(JsonElement el, string prop, float fallback) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetSingle(out float f) ? f : fallback;

    private static bool GetBool(JsonElement el, string prop, bool fallback) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : fallback;

    private static string[] ParseStringArray(JsonElement el, string prop, string[] fallback)
    {
        if (!el.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array)
            return fallback;
        var list = new List<string>(arr.GetArrayLength());
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } s)
                list.Add(s);
        }
        return list.ToArray();
    }
}
