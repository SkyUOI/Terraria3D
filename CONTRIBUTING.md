# Contributing to Terraria3D

Thank you for helping bring **Terraria 1.4.8.5** into 3D! Every contribution is guided by one principle: faithful replication of vanilla Terraria's visuals, feel, mechanics, and controls in a 3D voxel world.

Please read [AGENTS.md](AGENTS.md) for the full set of engineering, UI, i18n, and visual standards before opening a pull request.

---

## 1. Local Development Setup

### Prerequisites
- `git`, `scons`, Python 3.12 (`uv` recommended), and the [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Blender](https://www.blender.org/) (if editing or generating 3D models)
- `typos` CLI and `ruff` (for CI spell-check and Python formatting)

### Build the Pinned Engine & Project
Terraria3D pins exact Godot 4.8 .NET and Voxel Tools commits in `specified_godot.lock`:

```bash
# 1. Clone and compile the pinned Godot + Voxel Tools editor (first time)
python specified_godot.py setup --jobs 4

# 2. Build the C# project (must compile with 0 warnings, 0 errors)
dotnet build --nologo

# 3. Re-import project assets when needed
python specified_godot.py import

# 4. Launch the Godot editor
python specified_godot.py run

# 5. (Optional) Compile and install custom export templates (debug + release)
python specified_godot.py templates --jobs 4
```

---

## 2. Obtaining `vanilla-source/` (Decompiled Terraria 1.4.8.5)

To faithfully replicate Terraria 1.4.8.5 mechanics, UI coordinates, formulas, AI, recipes, and ID tables, contributors should set up the local `vanilla-source/` directory containing the decompiled vanilla C# source code.

> **Copyright notice:** `vanilla-source/` is listed in `.gitignore` and is strictly for local reference. **Never** commit, redistribute, or upload decompiled Terraria source code or original game assets.

### How to Generate `vanilla-source/` via tModLoader

We use [tModLoader](https://github.com/tModLoader/tModLoader)'s official setup and decompilation toolchain:

1. Ensure you own and have **Terraria 1.4.8.5** installed locally (e.g., via Steam or GOG).
2. Follow the official tModLoader contributor setup instructions to clone and decompile Terraria:
   - Repository: **https://github.com/tModLoader/tModLoader**
   - Developer & Decompile Guide: **https://github.com/tModLoader/tModLoader/wiki/Developing-tModLoader**
3. Run tModLoader's setup/decompile workflow so it generates its `src/` tree (containing `decompiled/`, `Terraria/`, `TerrariaNetCore/`, and `tModLoader/`).
4. Link or copy that generated `src/` directory to `vanilla-source/` at the root of this repository:

```bash
# Linux / macOS (symlink recommended)
ln -s /path/to/tModLoader/src ./vanilla-source

# Windows (PowerShell, run as Administrator or with Developer Mode enabled)
New-Item -ItemType SymbolicLink -Path .\vanilla-source -Target C:\path\to\tModLoader\src
```

5. Verify that `vanilla-source/decompiled/Terraria/Main.cs` (or `vanilla-source/Terraria/Terraria/Main.cs`) is accessible locally, and verify `git status` does not show `vanilla-source/`.

---

## 3. Contribution Workflow

1. **Reference first, code second:** Before implementing a feature or fixing a bug, read the corresponding logic in `vanilla-source/` (`Main.cs`, `Player.cs`, `NPC.cs`, `UI/ItemSlot.cs`, `GameContent/UI/`, `ID/` tables). Pull stats, timings, recipes, and drop rates directly from 1.4.8.5—do not guess values.
2. **Document 2D→3D design choices:** When a 2D Terraria mechanic requires a 3D adaptation (e.g., housing enclosure, knockback vectors, fluid volumes, boss bounds), describe the vanilla rule, the 3D mapping, and any intentional difference in your PR description.
3. **Follow Godot & repo rules (`AGENTS.md`):**
   - Prefer native Godot systems (`Tr()`/`TranslationServer`, Jolt Physics, `InputMap`, `AudioServer`, shaders, Voxel Tools).
   - Use `[Export]` for static scene node wiring (no `GetNode*`/`FindChild*` fallbacks).
   - Configure static `Timer` settings and static signal connections in the editor, not in `_Ready()`.
   - Never hand-edit `.tscn` files—edit and save scenes inside the Godot editor (or via Godot AI MCP).
   - Zero hardcoded user-visible strings: add both `en-US` and `zh-Hans` keys through the localization pipeline, reusing vanilla keys first.
   - Keep existing item IDs, `BlockPalette` voxel indices (append-only), and `.plr` / `.wld` / chunk save formats backward-compatible.
4. **Add regression tests:** Add new C# `[TestSuite]` or GDScript `GdUnitTestSuite` tests under `tests/gdunit/` for every new mechanic or bug fix. The test runner automatically isolates user data per OS (`XDG_DATA_HOME` on Linux, `APPDATA` on Windows, `HOME` on macOS) and never touches real player saves.

---

## 4. Verification Before Opening a Pull Request

Run all checks locally before pushing:

```bash
# Code formatting (C# + Python)
python scripts/pre-commit.py

# Spell-check (CI gate)
typos

# Clean C# build (0 warnings, 0 errors)
dotnet build --nologo

# Full cross-platform regression suite (Python unit tests + C# build + gdUnit4 C#/GDScript suites)
python specified_godot.py test
```

### Running Targeted `gdUnit4` Tests

`python specified_godot.py test` works on Linux, Windows, and macOS using the pinned engine binary and generates XML/HTML reports under `reports/`:

```bash
# Run a single gdUnit4 suite (skipping Python tests and C# rebuild)
python specified_godot.py test --no-python --no-build --test-path tests/gdunit/test_wall.gd

# Run multiple specific suites
python specified_godot.py test --test-path tests/ChunkTest.cs --test-path tests/gdunit/test_i18n.gd

# Render gdUnit4 in a private virtual desktop on Linux
python specified_godot.py test --headed --test-path tests/gdunit/test_i18n.gd

# Stop on the first failure
python specified_godot.py test --fail-fast
```

### Linux rendered automation

Install the virtual desktop dependencies on Arch with `sudo pacman -S xorg-server-xvfb openbox xorg-xauth xorg-xprop xdotool`. Use headless mode for checks that do not need graphics. For screenshots run the following from the project root.

```bash
bash scripts/capture-game.sh monuments tests/placed_monuments.gd 1536x900
```

Find PNGs and `capture.log` in `.godot/continuation/monuments/`. Give concurrent captures distinct output names. Each run starts its own authenticated Xvfb and Openbox, uses temporary Godot data and dummy audio, and shuts down on exit. Check the log for the private display number and GPU renderer. Linux headed tests and voxel previews use the same launcher automatically.

For other rendered automation, prefix the engine command with `python scripts/godot_offscreen.py --timeout 70`. Resolve startup failures before retrying. Never fall back to a visible or minimized desktop window. Keep `python specified_godot.py run` for interactive editor sessions.

For any UI, rendering, shader, terrain, or 3D model change, also capture and inspect rendered screenshots (e.g., `bash scripts/capture-game.sh <out_dir> <test_script> <WxH>`) across reference, widescreen (`1536×900` / `1280×720`), and narrow (`1024×768`) viewports, and attach before/after screenshots to your PR.

### Pull Request Checklist
- [ ] References vanilla 1.4.8.5 behavior from `vanilla-source/` (or explicitly notes temporary approximations)
- [ ] Zero hardcoded user-visible text (`en-US` and `zh-Hans` localized)
- [ ] `dotnet build --nologo` passes with 0 warnings and 0 errors
- [ ] `python scripts/pre-commit.py`, `typos`, and `python specified_godot.py test` pass
- [ ] Before/after rendered screenshots included for visual/UI/model changes
- [ ] No files from `vanilla-source/`, original game assets, or personal saves staged in git
