# Terraria3D

> ⚠️ **WARNING: EARLY DEVELOPMENT STAGE** ⚠️
>
> This project is in very early development. Features are incomplete, the game is not playable in its current state, and there may be numerous bugs.

<div align="center">
    <img src="Terraria.png"/ width="16%">
</div>

A remake of Terraria, built with Godot Engine and C#. Explore, build, and survive in a fully 3D block world with infinite terrain generation.

## 🎮 Features

- **3D Voxel World**: Fully destructible and placeable 3D blocks
- **Infinite Terrain**: Procedural world generation with multiple biomes
- **Cross-platform**: Runs on Windows, macOS, and Linux

## 🔧 Development Setup

### Specified Godot

The project uses a pinned, self-compiled Godot Engine with the [voxel module](https://github.com/Zylann/godot_voxel). A helper script (`specified_godot.py`) manages the entire lifecycle — clone, checkout, compile, and launch.

**Prerequisites:** `git`, `scons`, and the [.NET SDK](https://dotnet.microsoft.com/download).

**Quick start:**

```bash
# Clone, checkout locked commits, and compile (first time)
python specified_godot.py setup

# Launch the compiled editor
python specified_godot.py run
```

**Commands:**

| Command   | Description                                                                          |
| :-------- | :----------------------------------------------------------------------------------- |
| `setup`   | Clone both repos, checkout the locked commits, compile (default)                     |
| `sync`    | Fetch remote, checkout locked commits, recompile                                     |
| `update`  | Fetch latest commits, write new lock file, recompile                                 |
| `compile` | Recompile only — skips all git operations                                            |
| `run`     | Launch the compiled Godot editor                                                     |
| `clean`   | Remove build artifacts (`scons --clean` + delete `bin/`)                             |
| `lock`    | Write the current HEAD hashes of both repos into the lock file                       |

**Options:**

| Option                                | Default                  | Description                                                   |
| ------------------------------------- | ------------------------ | ------------------------------------------------------------- |
| `--path PATH`                         | `./specified_godot`      | Target directory for the Godot source tree                    |
| `--lock-file PATH`                    | `./specified_godot.lock` | Path to the JSON lock file                                    |
| `--platform {linuxbsd,windows,macos}` | auto-detect              | Target platform to build for                                  |
| `--jobs N`                            | auto-detect              | Parallel compile jobs                                         |
| `--ref REF`                           | latest HEAD              | Git ref to update to (tag, branch, commit; `update` command)  |

**Lock file** (`specified_godot.lock`):

Pins the exact source URL and commit hash for both repos:

```json
{
    "godot": {
        "source": "git@github.com:godotengine/godot.git",
        "hash": "ebbf577a041d1ab8d7824b6f90e7d0575461ca45"
    },
    "voxel": {
        "source": "git@github.com:Zylann/godot_voxel.git",
        "hash": "889202e670db593d22b5f4a49cf8c69ba46bda8e"
    }
}
```

To upgrade to newer commits, use `python specified_godot.py update` to fetch the latest and recompile. To pin a specific version, use `--ref` (e.g. `--ref 4.4-stable`). For manual control, check out the desired commit in each repo, then run `python specified_godot.py lock` to record the new hashes.

Made with ❤️ by the Terraria3D development team
