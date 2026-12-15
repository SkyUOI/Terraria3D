# Terraria3D Task Board

Lightweight coordination board for multi-agent and contributor work. Keep this file concise (< 150 lines) and focused on active & upcoming work; prune completed entries periodically.

## Coordination Rules

1. **Read before starting:** Check `git status` and this board before editing any file.
2. **Claim & respect boundaries:** Move a `TODO` item to `IN_PROGRESS` with your agent/branch name and owned files. Do **not** modify files listed under another `IN_PROGRESS` task without coordinating (prefer `git worktree` for parallel agents).
3. **Reference vanilla 1.4.8.5:** Always check the listed `vanilla-source/` files before coding.
4. **Verify before marking `DONE`:** Only mark `DONE` after `dotnet build --nologo` (0 warnings, 0 errors), `bash scripts/test_project.sh`, and (for visual/UI/model changes) rendered Vulkan screenshot inspection pass.

---

## Active Work (`IN_PROGRESS`)

| ID | Task | Owner / Branch | Owned Files (Do Not Overlap) | Acceptance Gate |
| :--- | :--- | :--- | :--- | :--- |
| `UI-04` | Native sprite font metrics and text rendering | Codex / `main` | `src/ui/TerrariaUiKit.cs`, `src/ui/main_game_ui/InventoryHud.cs`, `resources/terraria.tres`, `scripts/BakeFonts.cs`, `scripts/bake_fonts.py`, `src/entities/FloatingDamageText.cs`, `tests/font_smoke.gd`, `MenuBackground.cs`, `scripts/FONTS.md` | Glyph metrics, Vulkan and UI tests |
| `MP-01` | ENet host-authoritative multiplayer (avatars, voxel edits, enemy/boss/drop mirrors, menu UI) | DeepSeek / `main` (uncommitted) | `src/net/*`, `src/ui/start_game/StubPanel.cs`, `tests/multiplayer_*.gd` | Two-process `multiplayer_host.gd` + `multiplayer_client.gd` + `multiplayer_ui_smoke.gd` |
| `NPC-01` | Goblin Tinkerer NPC, Goblin Army enemy, & Reforge HUD | DeepSeek / `main` (uncommitted) | `src/ui/main_game_ui/ReforgeHud.cs`, `src/entities/npcs/goblin_tinkerer.tscn`, `src/entities/enemies/goblin.tscn`, `tests/reforge_smoke.gd`, `tests/weather_event_smoke.gd` | `reforge_smoke.gd` + `weather_event_smoke.gd` + Vulkan UI screenshot |
| `WLD-01` | Background walls & housing enclosure (`WallSystem`) | DeepSeek / `main` (uncommitted) | `src/world/WallSystem.cs`, `tests/wall_smoke.gd` | `wall_smoke.gd` + housing enclosure check |
| `WLD-02` | Dynamic fluid flow & world persistence hardening | DeepSeek / `main` (uncommitted) | `src/world/FluidSystem.cs`, `src/WorldPersistence.cs`, `tests/fluid_flow_smoke.gd`, `tests/persistence_smoke.gd` | `fluid_flow_smoke.gd` + `persistence_smoke.gd` |
| `MP-02` | **Multiplayer Architecture Hardening:** terrain replication, late-join clock/weather/entities/drops/appearance, batched binary snapshots, host-authoritative pickup anti-dupe & remote equipment sync implemented; remaining: late-join world seed mismatch regeneration/world reset | DeepSeek / `main` (uncommitted) | `src/net/MultiplayerManager.cs`, `src/net/RemotePlayerAvatar.cs`, `src/net/NetworkDropProxy.cs`, `src/net/NetworkEntityProxy.cs`, `src/Main.cs`, `src/world/WorldEventManager.cs`, `src/items/DroppedItem.cs`, `src/entities/Entity.cs`, `tests/multiplayer_host.gd`, `tests/multiplayer_client.gd` | Two-process late-join state/drop/entity/appearance, anti-dupe pickup and snapshot assertions pass; seed-mismatch world reset still open |

---

## Prioritized Backlog (`TODO`)

| ID | Task | Vanilla 1.4.8.5 Reference (`vanilla-source/`) | Target Files | Acceptance Gate |
| :--- | :--- | :--- | :--- | :--- |
| `COM-01` | **Boss Progression & AI Parity:** Brain of Cthulhu, Queen Bee, Mechanical Bosses (Twins/Destroyer/Skeletron Prime), Plantera, Golem, Lunatic Cultist; Expert/Master Treasure Bags | `Terraria/NPC.cs` (`AI_*`), `Terraria/GameContent/ItemDropRules/` | `src/entities/bosses/*`, `src/content/TerrariaMod.cs` | Boss summon/phase/loot tests + rendered Vulkan captures |

---

## Verified Baseline on `main` (`DONE`)
- Voxel I/O and generation throughput (`PERF-01`): `Generator` uploads the full Z-X-Y type channel with one `SetChannelFromByteArray` call for both 16-bit and 8-bit buffers (with upload/fallback metrics; measured ~0.27 ms/chunk for 24 chunks in headless smoke), and `WorldSaver` now delegates to godot_voxel `VoxelStreamRegionFiles` (LZ4 region files under `Chunks/regions/lod0/*.vxr` + `meta.vxrm`, 4×4×4 chunks per region) with legacy GZip `.chunk` read fallback. Verified by `tests/voxel_world_smoke.gd` (8 chunks -> 1 region file, 0 loose `.chunk`), `tests/frameworks_smoke.gd` round-trip and full `scripts/test_project.sh`.
- Expanded town NPCs, happiness, Pylon network and chest mutex (`NPC-02`): server-authoritative `MultiplayerManager` chest lock RPCs with host checks, close/disconnect release, denial feed message and diagnostics; added Arms Dealer (`NPC_19`), Dryad (`NPC_20`), Demolitionist (`NPC_38`) and Dye Trader (`NPC_207`) with vanilla portraits/names/shops and functional Bomb/Dynamite/Purification Powder/Dye goods; vanilla `ShopHelper` mood/preference/relationship/crowding/space/homeless pricing (0.75–1.5) with buy/sell adjustment, localized mood report and `NPCHappiness` icon/rate; six 3D Teleportation Pylon families with persistence, placement limit, resident/biome validation, vanilla error keys and Pylon network panel. Verified by `tests/npc_town_smoke.gd`, double-process `multiplayer_host.gd`/`multiplayer_client.gd` lock RPC assertions, `tests/npc_showcase.gd` Vulkan captures at 1536×900/1280×720/1024×768 (`.godot/continuation/npc02_final_*`), full `scripts/test_project.sh` (`EXIT=0`), `dotnet build` (0 warnings/0 errors) and `typos` (0 errors).

- `UI-03` Item tooltip layout and price colors, 11 crafting filters, town dialogue and merchant coin display. Filter mapping uses registered item categories and recipes, coin counts show carried funds. Verified with `tests/item_visual_smoke.gd` headless, Vulkan zh-Hans at 1536×900, 1280×720 and 1024×768, en-US at 1280×720, and full `scripts/test_project.sh`. The older HUD test can intermittently pick a wandering NPC. The new fixture isolates merchant and guide clicks.
- `UI-02` Shared theme, typography, selection and hover states. `tests/theme_smoke.gd` and full suite passed on rerun. Earlier intermittent Overworld Day audio teardown warning in lighting_smoke remains worth monitoring.

- `VIS-01` Menu cliff and pine parallax, responsive logo, biome sky transitions and minimap color/portrait fixes. Verified via `scripts/test_project.sh`, standalone `tests/biome_visual_smoke.gd` with both world evils, and Vulkan menu/HUD at 1536×900, 1280×720 and 1024×768. Biome influence uses generated X/Z columns until distinct biome voxel IDs exist.

Already implemented and covered by `scripts/test_project.sh` (11 Godot suites + 5 Python unit tests):
- Core 3D voxel world (Forest/Desert/Snow/Jungle, caves, ores, Terraria trees, Underworld layer, underground cabins, sky island chest, GZip `WorldSaver`, Obsidian block + `MiningSystem` progressive cracks & pickaxe power gating).
- Blender-built 3D chest families, crafting stations & housing furniture (`scripts/build_chest_models.py`, `scripts/build_furniture_models.py`) replacing billboards, with vanilla item-icon front art, pixel-art side/top textures, structure chest loot, i18n keys, and rendered 1536×900/1024×768 showcase checks; multiplayer terrain edits replicated through godot_voxel `VoxelTerrainMultiplayerSynchronizer`.
- Host-authoritative multiplayer hardening: late-join world clock/weather + existing enemies/drops + remote HD-2D equipment/character-style appearance, batched binary entity/drop snapshots over Unreliable, distance-validated single-grant drop pickup, and proxy/NPC contact-damage isolation.
- Core HUD widgets (`StatusHud.cs`): vanilla `Bubble` underwater breath row, `Buff_*` buff/debuff icon bar with localized names/descriptions, remaining timers, hover tooltip and right-click cancel (non-cancelable debuffs protected), Quick-Mana `Q` / Quick-Buff `B` hotkeys, four buff potions with vanilla icons, and bottom-left world status/chat feed driven by weather/invasion/boss transitions; calibrated at 1536×900, 1280×720 and 1024×768.
- Macro world plan & progression biomes (`WLD-03`): deterministic `WorldPlan` anchors + seed-selected Aether/Shimmer cavern (Pearlstone/HallowedGrass/Pearlsand/CorruptGrass/CrimsonGrass/ShimmerBlock appended blocks), Hardmode V-strip conversion generated deterministically for new chunks and applied to loaded terrain by `WorldProgress` on Wall of Flesh unlock, plus deterministic local Hallow/Evil spread (protecting wood/non-convertible blocks). Verified by `world_plan_smoke.gd` and rendered Vulkan macro map, Hardmode V-strip cross-section, and Aether cavern captures at 1536×900, 1280×720 and 1024×768.
- Voxel RGB lighting (`LIT-01`): `LightingSystem` computes a 64×48×64 3D light grid around the player using vanilla `LightingEngine` air/solid decay (0.91 / 0.56) with per-channel RGB BFS for placed torches, held torch, simulated/static lava volumes and the Underworld lava sea plus sunlight exposure; uploaded as an `ImageTexture3D` sampled by `block_atlas.gdshader` / cutout plant shader, with per-torch `OmniLight3D` removed and daylight direction/color handled dynamically. Verified by underground torch/lava/occlusion `lighting_smoke.gd` and before/torch/torch+lava Vulkan captures at 1536×900, 1280×720 and 1024×768.
- Vanilla hammer construction set (`VOX-01`): append-only `VoxelBlockyModelMesh` half-block + 4 solid slopes and hammerable `WoodPlatform` flat/slope1/slope2/half states with vanilla pound/orientation cycles, true mesh collision + `VoxelTool` AABB raycasts, world-space terrain raycast fix, generated non-solid cutout grass/wildflower voxels cut by tools or replaced on placement, persistence and Vulkan showcase at 1536×900 / 1280×720 / 1024×768.
- Vanilla-aligned HUD & menus (hotbar, Esc 5×10 inventory, coins/ammo/trash, quick-stack/sort, hotbar lock, block swap, ruler, crafting strip/grid, Guide lookup, armor/vanity/accessories/loadouts, corner/overlay/fullscreen map, hearts/stars, boss bar, chests, settings, Bestiary, Emotes, Journey Powers `J`, 10-tab character creator, `.plr`/`.wld` persistence).
- Gameplay & combat baseline (Melee/Ranged/Magic/Summoner minions & whips, prefixes/reforging, Grappling Hook/Slime Mount/Shadow Orb, Guide/Merchant/Nurse + housing check, King Slime / Eye of Cthulhu / Eater of Worlds / Skeletron / Wall of Flesh → Hardmode / Moon Lord, Fluids, Rain/Blood Moon/Slime Rain/Invasions, Wiring, Fishing, pooled vanilla SFX, ModLoader).
