# Terraria3D Architecture Reference

Read this file once at session start instead of scanning the repository. For rules and verification gates, see `AGENTS.md`.

---

## 1. Cold-Start Rules & High-Noise Zones

Repository total exceeds **270k files** because packed models, extracted assets, and build outputs live beside code. Never run broad recursive `list`/`glob`/`find` over the repo root or asset trees.

| Directory | Total Files | Code / Signal | Rule |
| :--- | ---: | :--- | :--- |
| `src/` | 9,566 | **582 `.cs`, 22 `.tscn`, 11 `.gdshader`** (~250k C# lines) | Always filter to `*.cs` / `*.tscn` / `*.gdshader` or a specific subdir |
| `src/items/models/` | 3,792 | `.res` packed item meshes | Never scan |
| `src/furniture/placed/` | 2,658 | `.res` packed furniture meshes | Never scan |
| `src/ui/start_game/background/` | 688 | Title background textures | Never scan |
| `src/entities/*/models/` | 695 | Enemy/critter/boss/NPC meshes | Never scan |
| `resources/` | 21,777 | Only `resources/data/vanilla/*.json` & `resources/locales/overrides/*.json` are hand-edited | Scope strictly to those subdirs |
| `tests/` | 2,954 | 878 `tests/gdunit/` suites, 596 root showcase `.gd` scripts | Glob by feature keyword, never list all |
| `addons/`, `tools/tracker/frontend/node_modules/` | ~6,800 | Vendored plugins & JS deps | Never scan |
| `.godot/`, `specified_godot/`, `vanilla-resource/`, `reports/` | 216k+ | Gitignored engine/cache/reference assets | Never scan |
| `vanilla-source/` | 1,830 | Decompiled Terraria 1.4.6.2 C# spec (gitignored) | Search by exact class/method/ID name only |

**Former monolithic files (split into cohesive `partial` files; grep symbol first and read targeted line ranges):**
- `src/Player.cs` (1,393 lines) + 7 core partials (`AttackDispatch`, `MiningAndCrates`, `TerrainAndTrees`, `PlacementAndInteractions`, `WeaponsAndProjectiles`, `BuffsAndSentries`, `EquipmentAndPotions`) + weapon/feature partials
- `src/entities/bosses/Boss.cs` (2,046 lines) + `Boss.{Betsy,Deerclops,QueenSlime,EmpressOfLight,PreHardmode,MidHardmode,Endgame,Drops,InvasionAudio,PlanteraThorns}.cs`
- `src/BlockPalette.cs` (1,907 lines, **append-only tables + `Install()`**) + `BlockPalette.{AtlasRows,Meshes}.cs`
- `src/net/MultiplayerManager.cs` (1,465 lines) + `MultiplayerManager.{WorldAndSync,MiningAndProxies,ChatAndAdmin,Entities,FurnitureAndDoors,LongMossScrape,StationsPylonsTorches,WiringAndPaint}.cs`
- `src/WorldFeatures.cs` (391 lines) + `WorldFeatures.{SeedsAndMoss,Structures,RemixBiomes,UndergroundAndTrees}.cs`
- `src/entities/enemies/Enemy.Ai003Fighter.cs` (969 lines) + `Enemy.Ai003Fighter.{StateMachine,Runtime}.cs`
- `src/entities/spawning/SpawnManager.cs` (1,429 lines) + `SpawnManager.{BossPartsAndLunar,Critters,KillTile,TileBait}.cs`
- `src/SmartCursorHelper.cs` (860 lines) + `SmartCursorHelper.{MiningAndBuilding,ToolsAndPlanting}.cs`
- `src/world/WorldEventManager.Weather.cs` (1,762 lines) + standalone `src/world/WeatherOverlay.cs`
- `src/world/WorldEventManager.cs` (1,329 lines) + `WorldEventManager.OldOnesArmy.cs`
- `src/world/WiringSystem.cs` (1,380 lines) + `WiringSystem.Execution.cs`
- `src/Main.cs` (1,721 lines), `src/WorldPersistence.cs` (1,647 lines)

**Giant vanilla JSON files — query/patch with `rg -n -C 5`, Python, or `jq` only (never read end-to-end):**
`resources/data/vanilla/items.json` (49,055 lines), `recipes.json` (40,761 lines), `entities.json` (8,499 lines), `loot_tables.json` (6,214 lines).

---

## 2. Runtime Boot & Scene Flow

1. **Entry scene (`project.godot`):** `src/ui/loading/loading.tscn` (`src/ui/loading/Loading.cs`)
   - Calls `ServerRuntime.InitializeOnce()` to parse CLI flags (`-server`, `-j`/`-join`, `-host`).
   - Headless server / CLI join skips the splash and transitions straight to gameplay; normal launch fades to `src/ui/start_game/start_game.tscn`.
2. **Title / Menu:** `src/ui/start_game/StartGame.cs`
   - Calls `GameSettings.ApplyLanguage()` and idempotent `ModLoader.Initialize()` in `_EnterTree()`.
   - Flows through `PlayerChoose.cs`, `WorldChoose.cs`, `UIMultiplayerLobby.cs`, `WorldGenLoadView.cs`, `WorldEnterLoadView.cs`.
3. **Content Bootstrap (`src/modding/ModLoader.cs` — idempotent, runs in `StartGame._EnterTree()` and `Main._EnterTree()`):**
   1. Loads built-in `TerrariaMod` (`src/content/TerrariaMod.cs`, priority `-9999`):
      - `DataPackLoader.LoadVanillaPack(this)` reads `resources/data/vanilla/*.json`.
      - `PlacedHouseItem.RegisterModels(this)` and `DropVisual.Register(this)` bind 3D assets/fallbacks.
      - `VanillaAmbientCritterEntities`, `VanillaAchievements`, `VanillaBlocks`, `VanillaBiomes`, `VanillaSpawnPools` register C# metadata.
   2. Discovers and loads user mods from `user://Mods`, runs `Load()` → `SetupContent()` → `PostSetupContent()`.
   3. Calls `ContentRegistry.Freeze()`, wires read-only views into `ItemRegistry`, `EntityRegistry`, `BuffRegistry`, `AchievementRegistry`, `BiomeRegistry`, `SpawnTables`, and `Blocks`, then binds `HookManager` global hooks.
4. **Main Gameplay Scene (`src/main.tscn`, `src/Main.cs`):**
   - **Static nodes:** `DirectionalLight3D`, `WorldEnvironment`, `Player` (`src/player.tscn`), `MainGameUI` (`src/ui/main_game_ui/main_game_ui.tscn`), `Terrarin` (`VoxelTerrain` using `src/generator.tres` / `src/Generator.cs` and `src/blocks_library.tres` / `src/BlockPalette.cs`), `Entities`, `SpawnManager` (`src/entities/spawning/SpawnManager.cs`).
   - **World load in `Main._EnterTree()`:** calls `WorldFile.LoadOrCreate(...)`, pins shared `Generator`, applies `WorldPlan` bounds and `Constants.BlockSize` (`0.5`).
   - **Dynamic systems created in `Main._Ready()`:** `DayCycle`, `WorldPaintOverlay`, `SoundManager`, `MiningSystem`, `FluidSystem`, `MossConversionSystem`, `HerbGrowthSystem`, `TreeGrowthSystem`, `ThornHazardSystem`, `WallSystem`, `PropLodSystem`, `LightingSystem`, `GraveyardSystem`, `WorldEventManager`, `DontStarveDarknessSystem`, `TorchGodEventManager`, `WiringSystem`, `FishingSystem`, `MultiplayerManager` (plus `WorldPersistence`, `WorldSiteStreamer`, `WorldSpatialIndex`).

---

## 3. Data vs. Code Architecture

- **Static vanilla data (`resources/data/vanilla/`, see `resources/data/README.md`):**
  Six `schemaVersion: 1` JSON files loaded by `src/modding/DataPackLoader.cs` into `src/modding/ContentRegistry.cs`:
  `items.json`, `recipes.json`, `shimmer.json`, `loot_tables.json`, `buffs.json`, `entities.json`.
- **Dynamic gameplay logic (`src/`):** Weapons/projectiles, entity & boss AI state machines, worldgen, voxel editing, fluid/wiring/housing simulation, conditional loot/shops (e.g. `FishingCrateLoot.cs`), UI, networking.
- **Localization (`resources/locales/`, see `resources/locales/README.md`):** Edit `resources/locales/overrides/en-US.json` and `zh-Hans.json` (identical keys), bake all 12 `.translation` packs with `scripts/bake_locales.gd`, call Godot `Tr()` / `TranslationServer` at runtime (`GameSettings.ApplyLanguage()`).
- **Assets:** `src/LocalAssets.cs` caches runtime textures/sounds/scenes from `res://resources/...`; object-exclusive `.res`/`.scn`/`.glb` live adjacent under `src/`. Never reference `vanilla-resource/` at runtime.

---

## 4. Module Map (`src/`)

| Path | Role & Key Entry Files |
| :--- | :--- |
| `src/` (root) | `Constants.cs`, `Main.cs` (+ partials), `Player.cs` (+ partials), `Inventory.cs`, `Blocks.cs`, `BlockPalette.cs`, `Generator.cs`, `WorldFeatures.cs`, `WorldPlan.cs`, `WorldFile.cs`, `WorldSaver.cs`, `WorldPersistence.cs`, `PlayerPersistence.cs`, `SaveFiles.cs`, `Biomes.cs`, `DayCycle.cs`, `GameSettings.cs`, `LocalAssets.cs`, `SmartCursorHelper.cs`, `PlacedFurniture.cs` & `Placed*.cs`, shaders (`block_atlas*.gdshader`, `torch_voxel.gdshader`) |
| `src/modding/` | `ModLoader.cs`, `ContentRegistry.cs`, `DataPackLoader.cs`, `Mod.cs`, `ModManifest.cs`, `assembly/`, `hooks/` (`HookManager.cs`, `GlobalItem.cs`, `GlobalEntity.cs`, `GlobalWorld.cs`, `ModHarmony.cs`) |
| `src/content/` | `TerrariaMod.cs`; `vanilla/entities/VanillaAmbientCritterEntities.cs`; `vanilla/world/` (`VanillaAchievements.cs`, `VanillaBiomes.cs`, `VanillaBlocks.cs`, `VanillaSpawnPools.cs`) |
| `src/world/` | `MiningSystem.cs`, `FluidSystem.cs`, `WallSystem.cs`, `WiringSystem.cs`, `LightingSystem.cs`, `HousingSystem.cs`, `WorldEventManager.cs`, `WorldGenRunner.cs`, `WorldSiteRegistry.cs`, `WorldSiteStreamer.cs`, `WorldSpatialIndex.cs`, `MinecartTrackSystem.cs`, `TreeGrowthSystem.cs`, `HerbGrowthSystem.cs`, `FallingBlockSystem.cs`, `GraveyardSystem.cs`, `BestiaryTracker.cs`, `WorldProgress.cs`, `WorldPaintOverlay.cs`, invasion managers (`FrostLegionManager.cs`, `MartianMadnessManager.cs`, `MoonEventManager.cs`, `PirateInvasionManager.cs`), drop/convert/banner rules |
| `src/items/` | `ItemData.cs`, `ItemStack.cs`, `ItemIcons.cs`, `ItemPrefix.cs`, `ItemRarity.cs`, `CraftingSystem.cs`, `Recipe.cs`, `Equipment.cs`, `SpecialEquipment.cs`, `ShimmerTransforms.cs`, `FishingSystem.cs`, `FishingLoot.cs`, `FishingCrateLoot.cs`, `ContainerLoot.cs`, `DroppedItem.cs`, `DropVisual.cs`, `Trade.cs`, weapon catalogs (`*Catalog.cs`), projectiles (`*Projectile.cs`, `SummonMinion.cs`, `PlayerSentry.cs`) |
| `src/entities/` | `Entity.cs`, `EntityData.cs`, `DamageSystem.cs` (`DamageCalculator`), `IDamageable.cs`, `Hd2dSprite.cs`, `AmbientCritter*.cs`; `components/` (`HealthComponent.cs`, `AiController.cs`, `LootComponent.cs`); `enemies/` (`Enemy*.cs`, `LunarEnemy*.cs`, `WormChain.cs`); `bosses/` (`Boss*.cs`, `BossCatalog.cs`, `WormBoss.cs`, parts/behaviors); `npcs/` (`Npc.cs`, `TownNpcSystem.cs`, `NpcHappiness.cs`, `TravelingMerchantShop.cs`, `NurseHealSystem.cs`, `StylistHairCatalog.cs`, `DryadWorldPuritySystem.cs`); `spawning/` (`SpawnManager*.cs`, `SpawnTables.cs`) |
| `src/ui/` | `TerrariaUiKit.cs`; `loading/` (`Loading.cs`); `start_game/` (`StartGame.cs`, `PlayerChoose.cs`, `WorldChoose.cs`, `UIMultiplayerLobby.cs`, `UIManager.cs`, `SettingsPanel.cs`, `WorldGenLoadView.cs`); `main_game_ui/` (`MainGameUi.cs` + 22 partials, `MinimapWidget.cs`, `BossHealthBar.cs`, `JourneyMenu.cs`, `MultiplayerHudOverlay.cs`, `PvpTeamIconsWidget.cs`, `hearts/Hearts.cs`, `stars/Stars.cs`, `invertory/InventoryUI.cs`) |
| `src/net/` | Host-authoritative `ENetMultiplayerPeer`: `MultiplayerManager*.cs`, `ServerRuntime.cs`, `ServerCommandLine.cs`, `ServerConsole.cs`, `MultiplayerServerStore.cs`, `NetworkEntityProxy.cs`, `NetworkDropProxy.cs`, `RemotePlayerAvatar.cs`, `UpnpIgdClient.cs`, `UpnpPortForwarding.cs` |
| `src/audio/` | `SoundManager.cs`, `VanillaItemUseSounds.cs`, `VanillaLegacySoundCatalog.cs`, `VanillaAmbientAudio.cs` |
| `src/buffs/` | `BuffData.cs`, `BuffManager.cs` |
| `src/achievements/` | `AchievementData.cs`, `AchievementManager.cs`, `VanillaAchievementTriggers.cs` |
| `src/commands/` | `CommandCore.cs`, `CommandPermissions.cs`, `VanillaChatCommands.cs`, `TShockAdminCommands.cs`, `TShockGameplayCommands.cs`, `TShockWorldNpcCommands.cs`, `TShockStateStore.cs` |
| `scripts/` & `tools/` | Offline generators (`scripts/gen_*.py`, `scripts/copy_*.py`, `scripts/bake_locales.gd`); 3D voxel batch pipeline (`scripts/voxel_batch/`, see `scripts/voxel_batch/README.md`); offscreen capture (`scripts/capture-game.sh`, `scripts/godot_offscreen.py`); tracker & MCP (`tools/tracker/`, see `tools/tracker/README.md`) |

---

## 5. Multi-File Partial-Class Index

Do not assume a partial class file starts with the class name:

- **`Player` (54 files):** `src/Player.cs`, `src/Player.*.cs` (including `AttackDispatch`, `MiningAndCrates`, `TerrainAndTrees`, `PlacementAndInteractions`, `WeaponsAndProjectiles`, `BuffsAndSentries`, `EquipmentAndPotions`), plus `src/world/CreatureBanners.cs` and `src/world/PlayerLuck.cs`.
- **`Enemy` (46+ files):** `src/entities/enemies/Enemy.cs` + `Enemy.*.cs` (including `Enemy.Ai003Fighter.{StateMachine,Runtime}.cs`). **`LunarEnemy` (6 files):** `LunarEnemy.cs` + `LunarEnemy.Ai*.cs`.
- **`MainGameUi` (23 files in `src/ui/main_game_ui/`):** filenames do *not* use a `MainGameUi.` prefix — `AchievementAdvisorHud.cs`, `AchievementPopups.cs`, `BannerClaiming.cs`, `ChatHud.cs`, `ChestActionsHud.cs`, `CraftingHud.cs`, `DresserWindow.cs`, `EquipmentHud.cs`, `InGameOptions.cs`, `InfoHud.cs`, `IngameEffectOverlays.cs`, `IngameExtras.cs`, `IngameOptionsRuntime.cs`, `InventoryHud.cs`, `InventoryTools.cs`, `MainGameUi.cs`, `MechanicalHud.cs`, `PylonHud.cs`, `ReforgeHud.cs`, `SettingsBridge.cs`, `StatusHud.cs`, `StylistHairWindow.cs`, `TownInteraction.cs`.
- **`WorldEventManager` (11 files in `src/world/`):** `WorldEventManager.cs`, `WorldEventManager.*.cs` (including `OldOnesArmy`, `Weather` — note `WeatherOverlay` now lives in `src/world/WeatherOverlay.cs`), plus `FrostLegionManager.cs`, `MartianMadnessManager.cs`, `MoonEventManager.cs`, `PirateInvasionManager.cs`.
- **`Main` (9 files):** `src/Main.cs` + `src/Main.*.cs`.
- **`Boss` (14 files in `src/entities/bosses/`):** `Boss.cs`, `Boss.*.cs` (including `Betsy`, `Deerclops`, `QueenSlime`, `EmpressOfLight`, `Drops`), plus `MartianSaucerBehaviors.cs`, `MoonBossBehaviors.cs`, `PirateShipBehaviors.cs`.
- **`PlacedHouseItem` (7 files in `src/`):** `PlacedFurniture.cs`, `PlacedBanner.cs`, `PlacedCrate.cs`, `PlacedDisplayDoll.cs`, `PlacedDisplayFurniture.cs`, `PlacedDoor.cs`, `PlacedModelFootprint.cs`.
- **`MultiplayerManager` (9 files):** `src/net/MultiplayerManager.cs` + `MultiplayerManager.*.cs` (including `WorldAndSync`, `MiningAndProxies`, `ChatAndAdmin`).
- **`SpecialEquipmentController` (6 files):** `src/items/SpecialEquipment.cs` + `SpecialEquipmentController.*.cs`.
- **`AmbientCritter` (5 files):** `src/entities/AmbientCritter.cs` + `AmbientCritter.Ai*.cs`.
- **`WorldFeatures` (5 files):** `src/WorldFeatures.cs` + `WorldFeatures.{SeedsAndMoss,Structures,RemixBiomes,UndergroundAndTrees}.cs`.
- **`SpawnManager` (5 files):** `src/entities/spawning/SpawnManager*.cs` (including `BossPartsAndLunar`, `Critters`).
- **`BlockPalette` (3 files):** `src/BlockPalette.cs` + `BlockPalette.{AtlasRows,Meshes}.cs`.
- **`SmartCursorHelper` (3 files):** `src/SmartCursorHelper.cs` + `SmartCursorHelper.{MiningAndBuilding,ToolsAndPlanting}.cs`.
- **`MiningSystem` (3 files):** `src/world/MiningSystem*.cs`. **`WiringSystem` (2 files):** `src/world/WiringSystem.cs`, `src/world/WiringSystem.Execution.cs`. **`FluidSystem` (2 files):** `src/world/FluidSystem*.cs`. **`PlacedStation` (2 files):** `src/PlacedFurniture.cs`, `src/PlacedFurniture.StationMining.cs`.

---

## 6. Task Routing Table

| Need to change… | Go straight to |
| :--- | :--- |
| Item definitions, price, rarity, tool stats, autoReuse | `resources/data/vanilla/items.json`, `src/items/ItemData.cs`, `scripts/gen_vanilla_*.py` |
| Weapon mechanics / projectiles | `src/Player.<Weapon>.cs`, `src/items/*Catalog.cs`, `src/items/*Projectile.cs` |
| Recipes, Shimmer transforms, entity loot tables | `resources/data/vanilla/{recipes,shimmer,loot_tables}.json`, `src/items/CraftingSystem.cs`, `src/items/ShimmerTransforms.cs` |
| Blocks, hammer slopes, voxel model palette | `src/BlockPalette.cs` (append-only!), `src/Blocks.cs`, `src/content/vanilla/world/VanillaBlocks.cs` |
| Terrain generation, biomes, structures, special seeds | `src/Generator.cs`, `src/WorldFeatures.cs`, `src/WorldPlan.cs`, `src/Biomes.cs`, `src/world/WorldGenRunner.cs` |
| Mining, walls, wiring, fluids, lighting | `src/world/{MiningSystem,WallSystem,WiringSystem,FluidSystem,LightingSystem}.cs` |
| Enemy / critter AI & spawning | `src/entities/enemies/Enemy*.cs`, `src/entities/AmbientCritter*.cs`, `src/entities/spawning/SpawnManager*.cs`, `SpawnTables.cs` |
| Boss AI, multi-part hitboxes, drops | `src/entities/bosses/Boss*.cs`, `BossCatalog.cs`, `*Behaviors.cs`, `*DropCatalog.cs` |
| Town NPCs, shops, happiness, housing | `src/entities/npcs/TownNpcSystem.cs`, `Npc*.cs`, `src/world/HousingSystem.cs`, `src/items/Trade.cs` |
| In-game HUD, inventory, crafting UI, minimap, chests | `src/ui/main_game_ui/MainGameUi.cs` & matching partial (Section 5), `MinimapWidget.cs`, `invertory/InventoryUI.cs` |
| Start menu, character/world select, worldgen screen | `src/ui/start_game/{StartGame,PlayerChoose,WorldChoose,WorldGenLoadView,UIMultiplayerLobby}.cs` |
| Saves (`.plr`, `.wld`, chunks, world state) | `src/PlayerPersistence.cs`, `src/WorldFile.cs`, `src/WorldSaver.cs`, `src/WorldPersistence.cs`, `src/SaveFiles.cs` |
| Multiplayer sync & dedicated server CLI | `src/net/MultiplayerManager*.cs`, `src/net/{ServerRuntime,ServerCommandLine,ServerConsole}.cs` |
| Sound effects & music routing | `src/audio/SoundManager.cs`, `VanillaItemUseSounds.cs`, `VanillaLegacySoundCatalog.cs`, `VanillaAmbientAudio.cs` |
| Localization (`en-US`, `zh-Hans`, 12 packs) | `resources/locales/overrides/{en-US,zh-Hans}.json`, `scripts/bake_locales.gd` |
| 3D voxel model batch pipeline | `scripts/voxel_batch/` (see `scripts/voxel_batch/README.md`) |
| gdUnit4 / visual showcase tests | `tests/gdunit/test_<topic>.{gd,cs}`, `tests/<topic>_showcase.gd` |
| Vanilla 1.4.6.2 authoritative spec | `vanilla-source/decompiled/Terraria/{Main,Player,NPC,Projectile}.cs`, `ID/*.cs` |

---

## 7. Persistence & Compatibility Invariants

- **Player saves (`.plr`):** `src/PlayerPersistence.cs` under `user://Players/`.
- **World metadata (`.wld`):** `src/WorldFile.cs` under `user://Worlds/`.
- **Voxel chunks:** GZip binary stream via `src/WorldSaver.cs` under `Chunks/`.
- **Dynamic world state (`world_state.json`):** `src/WorldPersistence.cs` (voxel edits, chests, defeated bosses, flags).
- **Multiplayer client isolation:** clients joining via lobby/CLI write under `user://MultiplayerCache/__mpcache_*` and must never touch single-player worlds.
- **Append-only rules:** never reorder existing `BlockPalette.cs` entries or rename existing vanilla IDs / save fields.

---

## 8. Fast Inner-Loop Verification

```bash
# Fast C# compile check (must be 0 warnings, 0 errors)
dotnet build --nologo

# Single gdUnit4 suite while iterating (skip Python + full 878-suite run)
python specified_godot.py test --no-python --test-path tests/gdunit/<suite_file>
# Add --no-build if C# didn't change; add --headed for rendered suites

# Visual screenshot capture (outputs to .godot/continuation/<out_name>/)
bash scripts/capture-game.sh <out_name> tests/<showcase>.gd 1536x900

# Final gates before completing a task
python scripts/pre-commit.py && typos && python specified_godot.py test
```
