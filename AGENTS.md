# Terraria3D Agent Guidelines

Terraria3D brings vanilla **Terraria 1.4.6.2** assets, UI, and gameplay into a free-camera 3D voxel world using **Godot 4.9-dev (.NET 10 / C# 14)**, **Voxel Tools**, **Jolt Physics**, and **Blender**.

Every change is judged by one standard: **can a vanilla Terraria player recognize what they see and complete the same task using familiar controls, timings, and feedback?**

---

## Codebase Navigation (Cold-Start Efficiency)

- **Read [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) first** instead of exploring the repo from scratch; it contains the boot flow, module map, non-obvious partial-class index, and task routing table.
- **Multi-agent parallelism uses isolated git worktrees:** read [docs/WORKTREE_GUIDE.md](docs/WORKTREE_GUIDE.md) and manage task worktrees exclusively with `python scripts/worktree.py create|list|doctor|remove`. Never symlink `.godot/` or run engine `setup`/`compile`/`clean` inside a linked worktree.
- **Never run broad recursive `list`/`glob`/`find`** over the repo root, `resources/`, `tests/`, `src/items/models/`, `src/furniture/placed/`, `src/entities/*/models/`, `addons/`, `specified_godot/`, `.godot/`, or `vanilla-resource/` (the repo has 270k+ files; `src/` alone has 9,566 files but only 582 `.cs`).
- **Scope every search:** filter code searches to `src/` with `*.cs`/`*.tscn`/`*.gdshader` (or a specific subdirectory), `resources/data/vanilla/`, `resources/locales/overrides/`, or `tests/gdunit/`. Search `vanilla-source/decompiled/Terraria/` only by exact class/method/ID name.
- **Never read monolithic files end-to-end** (`src/Player.cs`, `src/entities/bosses/Boss.cs`, `src/BlockPalette.cs`, `src/net/MultiplayerManager.cs`, `src/WorldFeatures.cs`, `src/entities/enemies/Enemy.Ai003Fighter.cs`): grep the target symbol first and read targeted line ranges.
- **Iterate with single-suite tests:** use `python specified_godot.py test --no-python --test-path tests/gdunit/<suite_file>` (add `--no-build` when C# is unchanged) while iterating, then run the full gate before handoff.

---

## Godot automation on Linux

All agents must keep automated Godot windows off the user's desktop. Use `--headless` for non-rendering jobs. For rendered screenshots use `bash scripts/capture-game.sh <name> <test_script> <WxH>`. Linux `python specified_godot.py test --headed` and voxel batch previews automatically use a private Xvfb display with Openbox. For any other rendered game, editor or smoke test, prefix the engine command with `python scripts/godot_offscreen.py --timeout 70`.

If isolation fails, stop that launch and report the missing dependency or error. Never retry on the host display, use `--minimized` as isolation, or focus an existing editor. Only launch a visible window when the user explicitly requests one. See [CONTRIBUTING.md](CONTRIBUTING.md) for setup.

## 1. Ground Truth & Faithful Replication

- **Inspect & coordinate before changing (Global Tracker + Worktree):** Check `git status`, `python scripts/worktree.py doctor`, and the global progress tracker at **https://terraria.limuy.top/tracker** ([tools/tracker/README.md](tools/tracker/README.md)), read the current implementation and tests first, and preserve existing uncommitted work. For parallel work, claim a task first, then develop in a dedicated worktree created via `python scripts/worktree.py create <TASK_ID> --slug <slug>` (see [docs/WORKTREE_GUIDE.md](docs/WORKTREE_GUIDE.md)). **Local SQLite tracker usage is deprecated and prohibited** — all agents must coordinate through `https://terraria.limuy.top` so task locks and progress stay globally synchronized. Prefer the `terraria3d-tracker` MCP tools (`tracker_next_task`, `tracker_claim_task`, `tracker_update_item`/`tracker_update_npc`, `tracker_complete_task`), or fall back to `.venv/bin/python -m tools.tracker.cli claim <TASK_ID> --agent <NAME> --branch <BRANCH>` (both default to `https://terraria.limuy.top` and load your scoped Bearer token from `TRACKER_TOKEN` or `~/.config/terraria3d-tracker/token`) before editing. Respect `owned_files` lock boundaries, never edit files locked by another `IN_PROGRESS` task, and submit verification evidence (`in_review`) only after verification passes.
- **Vanilla 1.4.6.2 decompiled source (`vanilla-source/`) as authoritative spec:**
  - `vanilla-source/` (gitignored, generated locally via [terraria-decompile-tool](https://github.com/SkyUOI/terraria-decompile-tool)—see `CONTRIBUTING.md`) contains the decompiled **Terraria 1.4.6.2** source code (`vanilla-source/decompiled/Terraria/`).
  - Always consult `vanilla-source/` (`Main.cs`, `Player.cs`, `NPC.cs`, `Projectile.cs`, `UI/ItemSlot.cs`, `GameContent/UI/`, `ID/` tables) **before** implementing or tuning mechanics, UI layout, formulas, AI, or state machines—replicate directly from the source instead of guessing.
  - Cross-check user screenshots and local vanilla runs; record viewport size, UI scale, language, sprite style, and game state. Ignore OS chrome (desktop, title bars, taskbars).
- **Extracted vanilla assets (`vanilla-resource/`):** Generated locally via [TConvert](https://github.com/SkyUOI/TConvert) (see `CONTRIBUTING.md`) from your own Terraria 1.4.6.2 install—`Images/`, `Fonts/`, `Sounds/`, and music `.wav` tracks are for offline reference only and never committed or loaded at runtime.
- **No invented numbers:** Source HP, defense, damage, use-time, knockback, i-frames, mana cost, pickaxe/axe/hammer power, buff duration, drop tables, recipes, prices, and spawn rules directly from `vanilla-source/` (1.4.6.2). Explicitly mark any temporary approximation or unimplemented feature.
- **Asset organization & no runtime `vanilla-resource/` dependency:**
  - `vanilla-resource/` is strictly a local reference directory (gitignored, `.gdignore`d, and excluded from exports). **Never** load, fall back to, or reference `vanilla-resource/` in runtime code, `.tscn`, or `.tres` files—only offline authoring/baking scripts under `scripts/` may read from it as source input.
  - Manage all runtime assets through Godot and this repository: place **object-exclusive** assets (3D models/textures dedicated to one entity or module) adjacent to their owner under `src/`, and place **shared** assets under `resources/` (`images/`, `sounds/`, `music/`, `fonts/`, `locales/`, `tiles/`).
  - Respect sprite sheet frame grids, transparent padding, pivots, and draw order. Store generated test artifacts/screenshots separately, and **never** commit `vanilla-source/`, `vanilla-resource/`, session logs, or user saves.
- **Explicit 2D→3D mapping:** Where 2D mechanics are ambiguous in 3D (e.g., housing enclosure/walls, knockback vectors, boss despawn bounds, fluid flow, wiring reach), document the vanilla rule, the 3D mapping, and observable differences. Discuss breaking control or save-format trade-offs with the user first.
- **No Minecraft-ification or cardboard cutouts:** Preserve Terraria's pixel density, dark outlines, color palettes, lighting contrast, and biome identity. Characters, NPCs, enemies, trees, and underground structures must read unmistakably as Terraria (composable gear/hair/vanity parts, discernible front/side/back silhouettes and motion)—never uniform cube silhouettes or flat unlit standees.

---

## 2. UI, Input & Localization Constraints

- **Pixel-calibrated UI across viewports:** Calibrate at the reference screenshot's exact aspect ratio first, then verify standard widescreen (`1536×900`, `1280×720`) and narrow (`1024×768`) windows. Match position, spacing, opacity, selection/hover scaling, native sprite bounds, stack count placement, font outline, and z-order across:
  - Hotbar & Esc-expanded inventory, coins/ammo, trash, quick-stack/sort, hotbar lock, block swap, ruler
  - Crafting strip/grid & Guide material lookup
  - Armor/vanity/accessories/dyes/loadouts/utility slots & defense badge
  - Corner minimap, overlay map, fullscreen map, hearts/stars, boss health bar, tooltips, and cursor-held items
- **Input integrity:** Verify left-click, right-click, scroll wheel, hotkeys, drag/drop, shift-click, Esc/close flow, and mouse capture together.
  - UI input must never leak through to world actions (mining/attacking/placing).
  - Cursor-held items must never vanish or duplicate when inventory is full, on close, on scene change, or across save/load.
  - Every visible button must execute real behavior—no silent dead stubs.
- **Strict i18n (zero hardcoded text):** All user-visible text must go through Godot `Tr()` / `TranslationServer` backed by the unified localization pipeline (see `resources/locales/README.md`): edit project additions/overrides in `resources/locales/overrides/<locale>.json` (keep both `zh-Hans` and `en-US` in sync) and bake all 12 compressed `.translation` packs under `resources/locales/` with `specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/bake_locales.gd`. Reuse vanilla Terraria translation keys first; replace legacy hardcoded strings in files you touch.

---

## 3. Godot Engineering & Scene Rules

- **Reuse Godot built-ins first:** Prefer native Godot systems (`Tr()`/`TranslationServer`, Jolt Physics, `InputMap`, `Resource`, `AudioServer` buses, `Animation`, shaders, `ENetMultiplayerPeer`, Voxel Tools) over custom wrappers. Only add minimal abstractions when the engine cannot satisfy a Terraria requirement, and state why in your handoff.
- **Static scene wiring via `[Export]` (no `GetNode`):**
  - Never use `GetNode*()`, `FindChild*()`, or `GetFirstNodeInGroup()` fallbacks for static scene nodes. Declare `[Export]` properties and bind them in the editor so miswired scenes fail fast.
  - Runtime-generated lists/controls are owned directly by their creator.
- **Static Timers & signals in the editor:** Configure `Timer` properties (`wait_time`, `one_shot`, `autostart`) and static signal connections in `.tscn` via the editor—not in `_Ready()`. Call `Start()`/`Stop()` or connect signals in code only for genuinely dynamic runtime control.
- **Never edit `.tscn` files by hand:** Do not modify `.tscn` with `Write`/`Edit`, `sed`, or Python scripts. Use **Godot AI MCP** (`mcp__godot-ai__*`: `node_create`, `node_manage`, `node_set_property`, `script_attach`, `signal_manage`, `ui_manage`, `scene_save`, `batch_execute`). If an operation is unsupported by MCP (such as assigning `[Export]` `NodePath` references), ask the user to wire it in the Inspector.
- **Backward compatibility & reproducible models:**
  - Preserve existing item IDs, append-only voxel indices in `BlockPalette`, and existing `.plr` / `.wld` / chunk save fields.
  - Keep Blender `.blend` files or reproducible Python build scripts for all 3D models; verify imported scale, pivot, materials, collisions, and animations in Godot.
- **Key world constants (`Constants.cs`):** 16×16×16 chunks, `0.5` world units per block, Y limit 8400, 9-chunk render distance, 5×10 main inventory, Forward+ renderer, Jolt Physics.

---

## 4. Build, Test & Visual Acceptance

### Toolchain & Commands

Engine and Voxel Tools versions are pinned in `specified_godot.lock` (local NuGet source + Blender).

```bash
python specified_godot.py setup --jobs 4   # First-time engine build
dotnet build --nologo                      # Build C# (must be 0 warnings, 0 errors)
python specified_godot.py import           # Re-import after adding/changing assets
python specified_godot.py run              # Interactive editor only on explicit request
python scripts/pre-commit.py               # dotnet format + ruff format
typos                                      # Spell-check (CI gate)
python specified_godot.py test             # Full cross-platform regression suite (Python + build + gdUnit4)
```

### Verification Gates

1. **Automated tests:** Run `python specified_godot.py test` (uses a cross-platform isolated disposable user-data directory—never write to real player saves). Add reproducible `gdUnit4` regression tests in `tests/gdunit/` for every new mechanic. Inspect logs for script, shader, or resource-load errors and exit ObjectDB/resource leaks.
2. **Rendered visual inspection:** Any UI, lighting, shader, terrain, or model change **must** be verified in a rendered Godot window (e.g., `bash scripts/capture-game.sh <out_dir> <test_script> <WxH>`), checking before/after screenshots, widget bounds, and real interactions across reference, widescreen, and narrow viewports. Passing `dotnet build` or headless tests alone does not validate visuals.
3. **Honest delivery:** List exact changes, verification commands/results, viewable screenshot paths, notable deviations from vanilla 1.4.6.2, and untested gaps. Claim completion only for what was actually executed and verified.
