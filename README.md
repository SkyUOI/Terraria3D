# Terraria3D

<div align="center">
    <img src="Terraria.png" width="16%" alt="Terraria3D" />
</div>

> **Active Development:** Terraria3D is under active development. Core gameplay loops, UI, and world systems are playable, while visual polish, 3D adaptations, and deeper vanilla parity continue to evolve.

Terraria3D brings **Terraria 1.4.6.2** into a free-camera 3D voxel world using **Godot 4.8 (.NET 10 / C# 14)**, **[Voxel Tools](https://github.com/Zylann/godot_voxel)**, **Jolt Physics**, and **Blender**.

---

## Features

- **3D Voxel World & Persistence:** Procedural multi-biome terrain (Forest, Desert, Snow, Jungle), Terraria-style trees, caves, ores, Underworld layer, underground cabins, floating island chests, progressive pickaxe/axe/hammer mining with 3D crack feedback, and GZip-compressed binary chunk saving (`.wld` + `Chunks/`).
- **Vanilla-Inspired UI & Controls:** First-person & third-person camera (`V`), hotbar with selection scaling, `Esc`-expanded 5×10 inventory, coins/ammo/trash, quick-stack & sort, hotbar lock, block swap, ruler, crafting strip/grid, armor/vanity/accessories/loadouts, corner/overlay/fullscreen maps (`M` / `Tab`), hearts/mana, boss health bar, chests (`E`), character customization (`.plr`), and `en-US` / `zh-Hans` localization.
- **Combat, Classes & Boss Progression:** Melee, Ranged (bows/arrows), Magic (mana/projectiles), and Summoner (minions/whips); item prefixes & reforging; special equipment (Grappling Hook `G`, Slime Mount `R`, Shadow Orb light pet); progression through King Slime, Eye of Cthulhu, Eater of Worlds (multi-segment worm), Skeletron, Wall of Flesh (Hardmode), and Moon Lord.
- **Town NPCs & World Systems:** Guide (help, crafting lookup, housing check), Merchant (shop/buy/sell), Nurse (healing), housing furniture; Water/Lava/Honey fluids with buoyancy, drowning, burn, regen, and liquid mixing; Rain, Blood Moon, Slime Rain, and Invasions; 3D Wiring & Mechanisms (wire, switches, dart traps, teleporters); Fishing; Journey Mode Powers (`J`); pooled vanilla audio; and an `ENetMultiplayerPeer` networking foundation.
- **Modding:** Built-in `ModLoader`, content registries, and hook pipeline.

---

## Tech Stack

- **Engine:** Pinned Godot 4.8 (.NET / Mono) + Voxel Tools (`specified_godot.lock`)
- **Language:** C# 14 / .NET 10
- **Physics & Rendering:** Jolt Physics, Forward+ renderer with occlusion culling
- **Assets & Tooling:** Blender, Python 3.12 (`uv`), `gdUnit4`, `godot_ai` MCP plugin

---

## Quick Start

### Prerequisites
- `git`, `scons`, Python 3.12, and the [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Blender](https://www.blender.org/) (optional, for editing/regenerating 3D models)

### Build & Run

```bash
# 1. Clone, checkout locked commits, and compile Godot + Voxel Tools (first time)
python specified_godot.py setup --jobs 4

# 2. Build the C# project
dotnet build --nologo

# 3. Re-import project assets (after adding or changing assets)
python specified_godot.py import

# 4. Launch the compiled Godot editor
python specified_godot.py run
```

### Testing & Formatting

```bash
# Run full Linux regression suite (isolated temporary XDG_DATA_HOME)
python specified_godot.py test

# Format C# and Python files
python scripts/pre-commit.py

# Run spell-check (CI gate)
typos
```

---

## Specified Godot CLI

`specified_godot.py` manages the pinned Godot + Voxel Tools build lifecycle defined in `specified_godot.lock`.

| Command   | Description                                                                   |
| :-------- | :---------------------------------------------------------------------------- |
| `setup`   | Clone both repos, checkout the locked commits, and compile (default)          |
| `sync`    | Fetch remote, checkout locked commits, and recompile                          |
| `update`  | Fetch latest commits, update `specified_godot.lock`, and recompile            |
| `compile`   | Recompile editor only — skips all git operations                              |
| `templates` | Compile custom export templates (`debug`/`release`) and install them          |
| `import`    | Run Godot headless import for project assets                                  |
| `run`       | Launch the compiled Godot editor                                              |
| `clean`     | Remove build artifacts (`scons --clean` + delete `bin/`)                      |
| `lock`      | Write the current `HEAD` hashes of both repos into `specified_godot.lock`     |

| Option                                | Default                  | Description                                                      |
| :------------------------------------ | :----------------------- | :--------------------------------------------------------------- |
| `--path PATH`                         | `./specified_godot`      | Target directory for the Godot source tree                       |
| `--lock-file PATH`                    | `./specified_godot.lock` | Path to the JSON lock file                                       |
| `--platform {linuxbsd,windows,macos}` | auto-detect              | Target platform to build for                                     |
| `--arch ARCH`                         | `x86_64`                 | Target CPU architecture for `templates`                          |
| `--template-target {debug,release,all}` | `all`                  | Which export templates to build for `templates`                  |
| `--install-dir PATH`                  | Godot templates dir      | Override export template install directory                       |
| `--no-install`                        | `false`                  | Build templates into `bin/` without installing them              |
| `--scons-arg ARG`                     | `[]`                     | Extra argument passed through to `scons` (repeatable)            |
| `--jobs N`                            | auto-detect              | Parallel compile jobs                                            |
| `--godot-ref`, `--ref REF`            | `HEAD`                   | Godot tag, branch, or commit for `update`                        |
| `--voxel-ref REF`                     | `HEAD`                   | Voxel Tools tag, branch, or commit for `update`                  |

---

## Multiplayer & Dedicated Server Quick Start

- **Graphical flow:** Main Menu → **Multiplayer** → choose your character → **Multiplayer Lobby**. The **Join** tab lists history, favorites and LAN-discovered servers; **Direct Connect** opens the IP/port/password dialog. The **Host** tab lists local worlds and opens the host options dialog (port, max players, password, MOTD, secure chat, auto-shutdown, UPnP toggle).
- **Local saves are protected:** clients joining through the lobby or CLI use an isolated cache under `user://MultiplayerCache/` and never overwrite single-player `.wld` or chunk saves.
- **In-game multiplayer HUD:** bottom boss health bar works for network boss proxies; minimap/overlay/fullscreen map show team-colored teammate heads and boss icons; click a same-team teammate on the fullscreen map with a Wormhole Potion to teleport; the inventory sidebar shows the vanilla PvP toggle + six team icons (5 s cooldown); the **Online Players** button shows the live roster and disconnect/return controls.
- **In-game chat commands:** `/playing`, `/death`, `/pvpdeath`, `/alldeath`, `/allpvpdeath`, `/bossdamage` (plus the existing TShock-compatible commands, default friends hosting needs no login).

### Built-in headless server (Terraria 1.4.6.2 style CLI)

```bash
specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --path . -- \
  -server -worldname MyWorld -autocreate 2 -seed 12345 -port 7777 \
  -maxplayers 8 -pass secret -motd "Welcome!" -banlist banlist.txt -language en-US
```

Supported switches: `-config`, `-world`, `-worldname`, `-autocreate`, `-seed`, `-worldevil`, `-difficulty`, `-port`/`-p`, `-maxplayers`/`-players`, `-pass`/`-password`, `-motd`, `-banlist`, `-lang`/`-language`, `-worldrollbackstokeep`, `-autoshutdown`, `-secure`, `-noupnp`. When no world is supplied, the console launches the interactive world selection/creation wizard. Example `serverconfig.txt` keys: `worldname=`, `world=`, `autocreate=`, `seed=`, `worldevil=`, `difficulty=`, `port=`, `maxplayers=`, `password=`, `motd=`, `banlist=`, `language=`, `worldrollbackstokeep=`, `autoshutdown=`, `secure=`, `upnp=`. CLI flags override config values.

Console commands: `help`, `playing`, `clear`, `exit`, `exit-nosave`, `save`, `kick`, `ban`, `password`, `version`, `time`, `port`, `maxplayers`, `say`, `motd`, `dawn`, `noon`, `dusk`, `midnight`, `settle`, `seed`, `fps`; unknown commands bridge to the existing TShock-compatible command registry.

### Command-line client join

```bash
specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --path . -- \
  -j 127.0.0.1 -p 7777 -pass secret -language zh-Hans
```

`-join`/`-j` also accepts `host:port`. Client connections use the isolated world cache and show password/full/ban/kick/disconnect overlays with retry or return-to-lobby/menu actions.

---

## Contributing & Vanilla Reference

- See **[CONTRIBUTING.md](CONTRIBUTING.md)** for contributor guidelines, verification checklists, and how to generate the local `vanilla-source/` (Terraria 1.4.6.2 decompiled source via [terraria-decompile-tool](https://github.com/SkyUOI/terraria-decompile-tool)) and `vanilla-resource/` (extracted vanilla assets via [TConvert](https://github.com/SkyUOI/TConvert)) reference directories.
- See **[AGENTS.md](AGENTS.md)** for coding, scene, UI, i18n, and visual verification rules.

## Disclaimer

Terraria is a trademark and copyright of Re-Logic. This project is an independent fan-made 3D remake and does not distribute original Terraria game assets or decompiled source code; contributors and players must supply assets from their own legally owned copy of Terraria.
