# Contributing to Terraria3D

Thank you for helping bring **Terraria 1.4.6.2** into 3D! Every contribution is guided by one principle: faithful replication of vanilla Terraria's visuals, feel, mechanics, and controls in a 3D voxel world.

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

### Cross-Compiling Windows Export Templates on Linux

You can cross-compile Windows (`x86_64`) export templates—including the companion console wrapper (`*_console.exe`) used by `debug/export_console_wrapper` in `export_presets.cfg`—directly from Linux using MinGW-w64 (or `llvm-mingw`):

1. **Install MinGW-w64** (and ensure `python specified_godot.py setup` has already built the Linux editor once so Mono glue and local `GodotSharp` NuGet packages are generated):
   ```bash
   # Arch Linux
   sudo pacman -S mingw-w64-gcc

   # Ubuntu / Debian
   sudo apt install mingw-w64
   ```
2. **Compile and install Windows templates** into `~/.local/share/godot/export_templates/<version>/`:
   ```bash
   # Build both debug and release templates (+ companion *_console.exe wrappers)
   python specified_godot.py templates --platform windows --template-target all --jobs $(nproc)

   # Release only
   python specified_godot.py templates --platform windows --template-target release --jobs $(nproc)
   ```
   Installed files:
   - `windows_debug_x86_64.exe` and `windows_debug_x86_64_console.exe`
   - `windows_release_x86_64.exe` and `windows_release_x86_64_console.exe`
3. **Pass extra SCons arguments via `--scons-arg` (repeatable)** when customizing the toolchain or build options:
   ```bash
   # Example: use llvm-mingw from a custom prefix and disable D3D12
   python specified_godot.py templates --platform windows --jobs $(nproc) \
     --scons-arg mingw_prefix=/opt/llvm-mingw \
     --scons-arg use_llvm=yes \
     --scons-arg d3d12=no
   ```
   - By default Godot uses `windows_subsystem=gui`, which produces both the main `.exe` and the `.console.exe` wrapper; `specified_godot.py` verifies and installs both.
   - If you explicitly pass `--scons-arg windows_subsystem=console`, Godot emits only the console-subsystem main `.exe` and skips the separate wrapper.
4. **Exporting from Linux:** Use the `Windows Desktop` preset in `export_presets.cfg` (or run headless export with `--export-release "Windows Desktop" <output.exe>`). Godot's .NET exporter invokes `dotnet publish` for `win-x64` automatically.

---

## 2. Obtaining `vanilla-source/` (Decompiled Terraria 1.4.6.2)

To faithfully replicate Terraria 1.4.6.2 mechanics, UI coordinates, formulas, AI, recipes, and ID tables, contributors should set up the local `vanilla-source/` directory containing the decompiled vanilla C# source code.

> **Copyright notice:** `vanilla-source/` is listed in `.gitignore` and is strictly for local reference. **Never** commit, redistribute, or upload decompiled Terraria source code or original game assets.

### How to Generate `vanilla-source/` via `terraria-decompile-tool` (Recommended)

We maintain a lightweight standalone CLI tool, **[terraria-decompile-tool](https://github.com/SkyUOI/terraria-decompile-tool)**, that decompiles your local copy of Terraria directly into the expected `vanilla-source/decompiled/` layout using the `.NET 10 SDK` you already installed for Terraria3D:

1. Ensure you own and have **Terraria 1.4.6.2** installed locally (e.g., via Steam or GOG).
2. Clone `terraria-decompile-tool` and run it against your local install:

```bash
git clone https://github.com/SkyUOI/terraria-decompile-tool.git
dotnet run --project /path/to/terraria-decompile-tool/src/TerrariaDecompileTool -c Release -- \
  -o ./vanilla-source/decompiled --gdignore
```

   - If auto-detection does not locate your installation, pass `-i <path-to-Terraria-dir-or-exe>`.
   - `--gdignore` writes an empty `.gdignore` file in `vanilla-source/decompiled/` so Godot does not scan it (also add `vanilla-source/.gdignore` if you place anything else inside `vanilla-source/`).

3. Verify that `vanilla-source/decompiled/Terraria/Main.cs` and `vanilla-source/decompiled/Terraria/Localization/Content/en-US/Main.json` are accessible locally, and verify `git status` does not show `vanilla-source/`.

   The tool also extracts and disassembles the vanilla D3D9 shaders into `vanilla-source/decompiled/Terraria/Content/` (`PixelShader`/`TileShader`/`ScreenShader`): each file has a `.effect` (raw extracted shader data) and a `.disasm` (fxc-style disassembly with CTAB constant tables). Use these as the authoritative reference when replicating vanilla rendering effects (e.g. screen tint/saturation passes in `PixelShader`); pass `--no-shaders` to skip.

### Keeping NPC base stats in sync after a vanilla update

When `vanilla-source/` is replaced with a newer Terraria build (for example 1.4.6.3), regenerate the entity tables instead of hand-checking `resources/data/vanilla/entities.json`:

```bash
python scripts/gen_npc_difficulty_tables.py      # entity TypeId -> NPCID map (src/entities/VanillaNpcIdMap.cs)
python scripts/gen_vanilla_npc_stats.py --check  # report baseHealth/defense/contactDamage drift
python scripts/gen_vanilla_npc_stats.py --write  # patch entities.json + the parity snapshot
```

`--check` exits non-zero on drift. `--write` patches only the changed numeric fields (formatting preserved) and refreshes `tests/data/vanilla_npc_stats_snapshot.json`, which `tests/gdunit/EntityStatsVanillaParityTests.cs` locks for all registry entities. Both scripts interpret the decompiled `NPC.cs` `SetDefaults` / `SetDefaultsFromNetId` bodies directly; intentional registry deviations live at the top of `scripts/gen_vanilla_npc_stats.py` (`HARDMODE_STAT_ENTITIES`, `FIELD_EXCEPTIONS`).

---

## 3. Obtaining `vanilla-resource/` (Extracted Terraria 1.4.6.2 Assets)

To rebuild or bake pixel-faithful sprites, fonts, and audio, contributors should set up the local `vanilla-resource/` directory containing assets extracted from their own copy of Terraria 1.4.6.2.

> **Copyright notice:** `vanilla-resource/` is listed in `.gitignore` and is strictly for local reference. Runtime code must never load or reference it—only offline authoring/baking scripts under `scripts/` may read it as source input. **Never** commit, redistribute, or upload original game assets.

### How to Extract `vanilla-resource/` via `TConvert` (Recommended)

We maintain **[TConvert](https://github.com/SkyUOI/TConvert)**, a cross-platform (Windows, Linux, macOS) .NET 10 / Avalonia GUI + CLI tool that extracts Terraria's `.xnb` images, sounds, and fonts plus `.xwb` wave-bank music into standard PNG/WAV files using the `.NET 10 SDK` you already installed for Terraria3D:

1. Ensure you own and have **Terraria 1.4.6.2** installed locally (e.g., via Steam or GOG). On Linux/macOS, install `ffmpeg` (`sudo pacman -S ffmpeg` / `sudo apt install ffmpeg`) so wave-bank tracks and non-WAV audio can be decoded.
2. Clone and build `TConvert`:

```bash
git clone https://github.com/SkyUOI/TConvert.git
dotnet build /path/to/TConvert/TConvert/TConvert.csproj -c Release
```

3. Extract the content folders into the expected layout (replace `<Terraria>` with your install directory). `-C` forces console progress so it runs cleanly in headless sessions:

```bash
# Images, fonts, and sound effects
dotnet run --project /path/to/TConvert/TConvert/TConvert.csproj -c Release -- \
  -C -e \
  -i "<Terraria>/Content/Images" "<Terraria>/Content/Fonts" "<Terraria>/Content/Sounds" \
  -o ./vanilla-resource/Images ./vanilla-resource/Fonts ./vanilla-resource/Sounds

# Music wave bank (tracks are written into the output path's directory)
dotnet run --project /path/to/TConvert/TConvert/TConvert.csproj -c Release -- \
  -C -e -i "<Terraria>/Content/Wave Bank.xwb" -o ./vanilla-resource/music.wav
```

   - Running `TConvert` without arguments opens the GUI, where you can drag and drop files or folders instead.
   - Pass `-i`/`-o` multiple times if you prefer extracting folders one at a time.

4. Hide the directory from Godot (`touch vanilla-resource/.gdignore`), verify `vanilla-resource/Images/Item_1.png`, `vanilla-resource/Fonts/*.png`, `vanilla-resource/Sounds/*.wav`, and the extracted music tracks (e.g. `vanilla-resource/01 Overworld Night.wav`) are present locally, and verify `git status` does not show `vanilla-resource/`.

---

## 4. Global Progress Tracker & Agent Token Setup

All contributors and AI agents coordinate through the shared global tracker at **https://terraria.limuy.top/tracker** (official site: **https://terraria.limuy.top**). **Local SQLite tracker usage is deprecated**—both the CLI (`tools.tracker.cli`) and MCP server (`tools.tracker.mcp_server`) connect to `https://terraria.limuy.top` by default so task claims, `owned_files` lock boundaries, and item/NPC progress stay globally synchronized.

### Obtaining a Scoped `contributor` Token (`t3d_...`)

Anonymous visitors have read-only access. To claim tasks, update item/NPC status, or submit `in_review` evidence via CLI or MCP, you need a scoped `contributor` token:

1. **Self-service (after role promotion):** Register an account at **https://terraria.limuy.top/tracker** (new accounts start as `member`, which can submit community reviews). Ask a maintainer to upgrade your account to `contributor`, then open the account modal → **My Tokens** to issue your own `t3d_...` token.
2. **Direct issuance:** Ask a maintainer to issue a scoped `contributor` token bound to your handle or agent name.

> **Security:** Treat `t3d_...` tokens as secrets. **Never** commit tokens to `.codex/config.toml`, PRs, or any tracked file.

### Configuring the Token for CLI & AI Agents

Both `tools.tracker.cli` and `tools.tracker.mcp_server` automatically resolve the token in this order:
`--token` flag → `TRACKER_TOKEN` environment variable → `~/.config/terraria3d-tracker/token`.

**Option A — Local token file (recommended; works automatically for CLI, Codex, OpenCode, Claude Code, and Antigravity):**

```bash
# Linux / macOS
mkdir -p ~/.config/terraria3d-tracker && chmod 700 ~/.config/terraria3d-tracker
printf '%s\n' 't3d_your_scoped_contributor_token' > ~/.config/terraria3d-tracker/token
chmod 600 ~/.config/terraria3d-tracker/token
```

```powershell
# Windows (PowerShell)
New-Item -ItemType Directory -Force "$env:USERPROFILE\.config\terraria3d-tracker" | Out-Null
Set-Content -Path "$env:USERPROFILE\.config\terraria3d-tracker\token" -Value "t3d_your_scoped_contributor_token"
```

**Option B — Per-agent MCP `env` block (recommended when running multiple agents with distinct identities):**

```json
{
  "mcpServers": {
    "terraria3d-tracker": {
      "command": "<REPO_ROOT>/.venv/bin/python",
      "args": ["-m", "tools.tracker.mcp_server"],
      "cwd": "<REPO_ROOT>",
      "env": {
        "TRACKER_API_URL": "https://terraria.limuy.top",
        "TRACKER_TOKEN": "t3d_your_scoped_contributor_token"
      }
    }
  }
}
```

### Verify Your Setup

```bash
# Confirm CLI reaches https://terraria.limuy.top
.venv/bin/python -m tools.tracker.cli overview

# Confirm your token authenticates with contributor (or higher) role
curl -fsS -H "Authorization: Bearer $(cat ~/.config/terraria3d-tracker/token)" \
  https://terraria.limuy.top/api/auth/me
```

See [tools/tracker/README.md](tools/tracker/README.md) for the full 5-step agent playbook (`next` → `claim` → `heartbeat` → `update-item`/`update-npc` → `complete --status in_review`).

---

## 5. Contribution Workflow

1. **Claim a conflict-free task first:** Pick a task from **https://terraria.limuy.top/tracker** (`tracker_next_task` / `cli next`) and claim it (`tracker_claim_task` / `cli claim`) before editing, respecting `owned_files` locks of other `IN_PROGRESS` tasks.
2. **Reference first, code second:** Before implementing a feature or fixing a bug, read the corresponding logic in `vanilla-source/` (`Main.cs`, `Player.cs`, `NPC.cs`, `UI/ItemSlot.cs`, `GameContent/UI/`, `ID/` tables). Pull stats, timings, recipes, and drop rates directly from 1.4.6.2—do not guess values.
3. **Document 2D→3D design choices:** When a 2D Terraria mechanic requires a 3D adaptation (e.g., housing enclosure, knockback vectors, fluid volumes, boss bounds), describe the vanilla rule, the 3D mapping, and any intentional difference in your PR description.
4. **Follow Godot & repo rules (`AGENTS.md`):**
   - Prefer native Godot systems (`Tr()`/`TranslationServer`, Jolt Physics, `InputMap`, `AudioServer`, shaders, Voxel Tools).
   - Use `[Export]` for static scene node wiring (no `GetNode*`/`FindChild*` fallbacks).
   - Configure static `Timer` settings and static signal connections in the editor, not in `_Ready()`.
   - Never hand-edit `.tscn` files—edit and save scenes inside the Godot editor (or via Godot AI MCP).
   - Zero hardcoded user-visible strings: add both `en-US` and `zh-Hans` keys through the localization pipeline, reusing vanilla keys first.
   - Keep existing item IDs, `BlockPalette` voxel indices (append-only), and `.plr` / `.wld` / chunk save formats backward-compatible.
5. **Add regression tests:** Add new C# `[TestSuite]` or GDScript `GdUnitTestSuite` tests under `tests/gdunit/` for every new mechanic or bug fix. The test runner automatically isolates user data per OS (`XDG_DATA_HOME` on Linux, `APPDATA` on Windows, `HOME` on macOS) and never touches real player saves.

---

## 6. Verification Before Opening a Pull Request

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
- [ ] References vanilla 1.4.6.2 behavior from `vanilla-source/` (or explicitly notes temporary approximations)
- [ ] Zero hardcoded user-visible text (`en-US` and `zh-Hans` localized)
- [ ] `dotnet build --nologo` passes with 0 warnings and 0 errors
- [ ] `python scripts/pre-commit.py`, `typos`, and `python specified_godot.py test` pass
- [ ] Before/after rendered screenshots included for visual/UI/model changes
- [ ] No files from `vanilla-source/`, original game assets, personal saves, or tracker `t3d_...` tokens staged in git
