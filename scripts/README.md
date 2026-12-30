# Scripts & Asset Pipeline

Offline authoring, baking, and maintenance scripts for Terraria3D.

> **Asset Policy:** Runtime assets (`resources/images/`, `resources/sounds/`, `resources/music/`, `resources/fonts/`, `resources/locales/`, and 3D `.glb` models) are committed directly in Git and managed by Godot. `vanilla-resource/` is a local, gitignored reference directory (extract it from your own Terraria 1.4.6.2 install with [TConvert](https://github.com/SkyUOI/TConvert)—see [CONTRIBUTING.md](../CONTRIBUTING.md)) and must only be read by offline scripts here—never at runtime.

## 3D Model Asset Layout & Scripts

Runtime scenes and C# scripts load `.glb` files. Corresponding `.blend` source files may remain alongside them for Godot import / Blender debugging.

| Directory | Contents | Authoring Scripts |
| :--- | :--- | :--- |
| `resources/model/` | Player, Bosses, and in-progress entity 3D models (`.blend` + `.glb`) | `build_models.py`, `build_boss_models.py`, `build_king_slime.py`, `build_moon_lord.py`, `build_skeletron.py`, `build_wof.py`, `build_vanilla_entities.py`, `build_vanilla_player.py`, `build_2d3d_prototypes.py`, `sculpt_avatar.py`, `sculpt_town.py` |
| `src/furniture/` | Chests, crafting stations, and housing furniture (`.blend` + `.glb`) | `build_chest_models.py`, `build_furniture_models.py` |
| `src/pylons/` | Biome pylons (`.glb`) | `build_pylons.py` |

After adding or regenerating assets, run:

```bash
python specified_godot.py import
```

## 2D Sprites, Audio, Fonts & Localization

- `bake_queen_slime.py`: Deterministically bakes Terraria's Queen Slime gel shader palette into `resources/images/NPC_657.png` (idempotent).
- `prepare_music.sh`: Optional helper to transcode unpacked vanilla `.wav` tracks into `resources/music/*.ogg` via `ffmpeg`.
- `bake_fonts.py` / `BakeFonts.cs`: Font baking utilities (see `FONTS.md`).
- `bake_locales.gd`: Merges unmodified vanilla 1.4.6.2 JSONs from `vanilla-source/` with `resources/locales/overrides/<locale>.json` and writes compressed `.translation` packs for all 12 locales under `resources/locales/`.
- `generate-atlas.py`: Block texture atlas generation helper.

## Development & Tooling

- `pre-commit.py`: Runs `dotnet format` and `ruff format`.
- `pack-mod.py`: Packages a Terraria3D mod archive.
- `project_mcp.py`: Local MCP helper utilities.
