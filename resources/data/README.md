# Aggregated JSON Data Packs & Modding Guide

Static game content in Terraria3D is loaded through a single unified pipeline (`DataPackLoader` → `ContentRegistry` → `Freeze()`), shared by both the built-in vanilla pack and third-party mods. Dynamic gameplay behavior (AI state machines, projectiles, conditional loot/shops such as `FishingCrateLoot`, `GlobalItem`/`GlobalEntity`/`GlobalWorld` hooks, and `ModHarmony` IL patches) remains in C#.

## Built-in Vanilla Pack (`res://resources/data/vanilla/`)

Six cohesive aggregated JSON files (`schemaVersion: 1`) replace ~28,000+ lines of static C# dictionaries while keeping startup fast:

| File | Contents |
| --- | --- |
| `items.json` | Item definitions (`ItemType`), unified metadata (`icon`, `iconFrames`, `numericId`, `price`, `autoReuse`, `channel`, `tool`, `rarity`, `isExpert`, `researchCount`), and root `rarityByNumericId` / `expertNumericIds` tables. |
| `recipes.json` | Ordered crafting recipes (`recipes` array) and optional recipe removal rules (`remove` array). |
| `shimmer.json` | Direct Shimmer transforms (`direct`), equivalence maps (`countsAsItem`, `countsAsItemForDecraft`), `postMoonlord`, and `commonCoins`. |
| `loot_tables.json` | Entity drop tables (`tables` object keyed by entity ID). |
| `buffs.json` | Buff and debuff definitions (`buffs` object keyed by buff ID), including finalized food buffs. |
| `entities.json` | Explicit entity definitions (`entities` object keyed by entity ID). |

Vanilla IDs remain **unprefixed** for full `.plr`/`.wld` save compatibility. Third-party mods are encouraged to prefix new IDs with `"ModName:ContentId"`.

## Third-Party Mod Layouts

Both pure-data mods and hybrid C# + Harmony mods use the same `user://Mods/<ModName>/manifest.json`:

1. **Pure-data JSON mod (no DLL required):**
   ```
   Mods/MyDataMod/
     manifest.json
     Data/
       items.json
       recipes.json
       shimmer.json
       loot_tables.json
       buffs.json
       entities.json
     Resources/Textures/
       MySword.png
   ```
2. **Hybrid C# + JSON + Harmony mod:**
   Include `<ModName>.dll` alongside an optional `Data/` directory. `Data/*.json` loads automatically **before** `Mod.Load()`, so C# code can build on, hook, or patch its own JSON definitions.

## Overriding Vanilla Entries

- **Items (`items.json`)**: set `"override": true` to patch only the specified fields of an existing item while keeping all unspecified vanilla fields intact. Use `"metadataOnly": true` to attach icon/price/tool/rarity/autoReuse/research metadata without registering a new `ItemType`.
- **Recipes (`recipes.json`)**: add a `"remove"` array with `{ "result": "Torch" }` (or include `"station": "WorkBench"` / `"station": null` to filter by station).
- **Loot tables (`loot_tables.json`)**: use an array to replace a table, or `{ "mode": "append", "entries": [...] }` to append drops without removing vanilla entries.
- **Buffs / Entities (`buffs.json`, `entities.json`)**: set `"override": true` to patch specified fields of an existing entry.
- **C# Mod API (`Mod.cs`)**: equivalent methods are available before `ContentRegistry.Freeze()`: `AddItem`, `ReplaceItem`, `ModifyItem`, `SetItemIcon`, `SetItemPrice`, `SetItemAutoReuse`, `SetItemChannel`, `SetItemToolStats`, `SetItemRarity`, `SetItemResearchCount`, `SetShimmerTransform`, `SetShimmerCountsAs`, `SetShimmerCommonCoin`, `RemoveRecipes`, `ReplaceEntity`, `ModifyEntity`, `ReplaceLootTable`, `AppendLootTable`, and `CreateHarmony`.

## Validation

Every JSON file is validated for `schemaVersion: 1`, required fields, valid enum values (`ItemCategory`, `BuffCategory`, `EntityCategory`), and numeric bounds. Invalid entries or malformed files emit clear `[DataPackLoader]` errors via `GD.PushError` without crashing unrelated files or mods.
