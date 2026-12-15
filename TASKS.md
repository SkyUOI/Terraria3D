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
| `MP-01` | ENet host-authoritative multiplayer (avatars, voxel edits, enemy/boss/drop mirrors, menu UI) | DeepSeek / `main` (uncommitted) | `src/net/*`, `src/ui/start_game/StubPanel.cs`, `tests/multiplayer_*.gd` | Two-process `multiplayer_host.gd` + `multiplayer_client.gd` + `multiplayer_ui_smoke.gd` |
| `NPC-01` | Goblin Tinkerer NPC, Goblin Army enemy, & Reforge HUD | DeepSeek / `main` (uncommitted) | `src/ui/main_game_ui/ReforgeHud.cs`, `src/entities/npcs/goblin_tinkerer.tscn`, `src/entities/enemies/goblin.tscn`, `tests/reforge_smoke.gd`, `tests/weather_event_smoke.gd` | `reforge_smoke.gd` + `weather_event_smoke.gd` + Vulkan UI screenshot |
| `WLD-01` | Background walls & housing enclosure (`WallSystem`) | DeepSeek / `main` (uncommitted) | `src/world/WallSystem.cs`, `tests/wall_smoke.gd` | `wall_smoke.gd` + housing enclosure check |
| `WLD-02` | Dynamic fluid flow & world persistence hardening | DeepSeek / `main` (uncommitted) | `src/world/FluidSystem.cs`, `src/WorldPersistence.cs`, `tests/fluid_flow_smoke.gd`, `tests/persistence_smoke.gd` | `fluid_flow_smoke.gd` + `persistence_smoke.gd` |
| `ART-01` | Biome chest 3D models, structures & i18n zero-hardcode audit | DeepSeek / `main` (uncommitted) | `resources/model/chest_*`, `localization/*`, `tests/structure_showcase.gd`, `tests/furniture_model_showcase.gd`, `tests/i18n_smoke.gd` | `i18n_smoke.gd` + rendered showcase screenshots |

---

## Prioritized Backlog (`TODO`)

| ID | Task | Vanilla 1.4.8.5 Reference (`vanilla-source/`) | Target Files | Acceptance Gate |
| :--- | :--- | :--- | :--- | :--- |
| `MP-02` | **Multiplayer Architecture Hardening:** Late-Join world seed/time/weather/entity sync; split Spawn (Reliable) vs batched binary Snapshot (Unreliable); authoritative drop pickup anti-dupe; reuse `godot_voxel` `are_voxels_edited()` + `VoxelBlockSerializer` + `try_set_block_data` for terrain AOI; sync remote `CharacterStyle`/equipment | `Terraria/NetMessage.cs`, `Terraria/MessageBuffer.cs` | `src/net/*`, `src/Main.cs`, `tests/multiplayer_*.gd` | Late-Join & anti-dupe assertions pass in two-process test; no per-entity Reliable polling |
| `UI-01` | **Missing Core HUD Widgets:** Underwater breath bubbles, Buff/Debuff icon bar with remaining timers, Quick-Mana/Quick-Buff hotkeys, world status/chat feed | `Terraria/Main.cs` (`DrawInterface_Resources_Breath`, `DrawBuffIcon`) | `src/ui/main_game_ui/*`, `tests/hud_layout_smoke.gd` | Pixel-calibrated across `1536×900`, `1280×720`, `1024×768` + Vulkan screenshots |
| `VOX-01` | **Hammer Slopes, Half-Blocks & Platforms:** Use `VoxelBlockyModelMesh` + `VoxelBlockyTypeLibrary` for hammered slopes, half-tiles, platforms, and decorative plants | `Terraria/WorldGen.cs` (`SlopeTile`, `PoundTile`) | `src/BlockPalette.cs`, `src/Blocks.cs`, `src/world/MiningSystem.cs` | Regression test for hammer cycling + collision walkability + Vulkan screenshot |
| `LIT-01` | **Voxel RGB Light Propagation:** Chunk-level 3D sunlight + colored BFS light grid sampled in `block_atlas.gdshader` to replace per-torch `OmniLight3D` limits | `Terraria/Graphics/Light/LightingEngine.cs` | `src/world/LightingSystem.cs`, `src/block_atlas.gdshader`, `src/PlacedTorch.cs` | Underground torch/lava lighting test + Vulkan before/after screenshots |
| `WLD-03` | **Macro World Plan & Progression Biomes:** Pre-generated world plan for Corruption/Crimson chasms, Dungeon, Jungle Temple, Aether/Shimmer, and Hardmode V-strip + biome spread | `Terraria/WorldGen.cs` (`GenerateWorld`, `HardUpdateWorld`) | `src/Generator.cs`, `src/WorldFeatures.cs`, `src/Biomes.cs` | Deterministic structure placement test + minimap/world-map capture |
| `NPC-02` | **Chest Multiplayer Lock & Expanded Town NPCs:** Server-authoritative chest mutex lock; add Demolitionist, Arms Dealer, Dryad, Dye Trader; NPC happiness & Pylon network | `Terraria/GameContent/ShopHelper.cs`, `Terraria/GameContent/TeleportPylonsSystem.cs` | `src/entities/npcs/*`, `src/PlacedFurniture.cs`, `src/ui/main_game_ui/TownInteraction.cs` | Town NPC & Pylon regression test + Vulkan screenshots |
| `COM-01` | **Boss Progression & AI Parity:** Brain of Cthulhu, Queen Bee, Mechanical Bosses (Twins/Destroyer/Skeletron Prime), Plantera, Golem, Lunatic Cultist; Expert/Master Treasure Bags | `Terraria/NPC.cs` (`AI_*`), `Terraria/GameContent/ItemDropRules/` | `src/entities/bosses/*`, `src/content/TerrariaMod.cs` | Boss summon/phase/loot tests + rendered Vulkan captures |
| `PERF-01` | **Voxel I/O & Generation Throughput:** Batch `SetChannelFromByteArray` in `Generator.cs` and evaluate `VoxelStreamRegionFiles` for `WorldSaver.cs` to avoid loose `.chunk` file explosion | `specified_godot/modules/voxel/` | `src/Generator.cs`, `src/WorldSaver.cs` | Chunk round-trip & frame-time benchmark in `tests/voxel_world_smoke.gd` |

---

## Verified Baseline on `main` (`DONE`)

Already implemented and covered by `scripts/test_project.sh` (11 Godot suites + 5 Python unit tests):
- Core 3D voxel world (Forest/Desert/Snow/Jungle, caves, ores, Terraria trees, Underworld layer, underground cabins, sky island chest, GZip `WorldSaver`, Obsidian block + `MiningSystem` progressive cracks & pickaxe power gating).
- Vanilla-aligned HUD & menus (hotbar, Esc 5×10 inventory, coins/ammo/trash, quick-stack/sort, hotbar lock, block swap, ruler, crafting strip/grid, Guide lookup, armor/vanity/accessories/loadouts, corner/overlay/fullscreen map, hearts/stars, boss bar, chests, settings, Bestiary, Emotes, Journey Powers `J`, 10-tab character creator, `.plr`/`.wld` persistence).
- Gameplay & combat baseline (Melee/Ranged/Magic/Summoner minions & whips, prefixes/reforging, Grappling Hook/Slime Mount/Shadow Orb, Guide/Merchant/Nurse + housing check, King Slime / Eye of Cthulhu / Eater of Worlds / Skeletron / Wall of Flesh → Hardmode / Moon Lord, Fluids, Rain/Blood Moon/Slime Rain/Invasions, Wiring, Fishing, pooled vanilla SFX, ModLoader).
