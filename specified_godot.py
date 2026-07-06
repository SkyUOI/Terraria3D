#!/usr/bin/env python3
"""
Specified Godot Manager for Terraria3D.

Manages a project-specific Godot Engine build with:
- Godot from source (github.com/godotengine/godot)
- Voxel module (github.com/Zylann/godot_voxel)
- Mono/.NET support enabled

Cross-platform: auto-detects Linux, Windows, or macOS. Override with --platform.

Version pinning is done via a lock file (specified_godot.lock) that records the
source URL and exact Git commit hash for each repository. All checkout operations
use these pinned values -- no version guessing.

Usage:
    python specified_godot.py [OPTIONS] [COMMAND]

Commands:
    setup     Clone repos, checkout locked commits, compile (default)
    update    Fetch remote, checkout locked commits, recompile
    compile   Recompile only (no git operations)
    run       Launch the compiled Godot editor
    clean     Remove build artifacts (forces full recompile next time)
    lock      Write current HEAD hashes of both repos to the lock file

Options:
    --path PATH        Target directory (default: ./terraria3d-specified-version)
    --lock-file PATH   Path to the lock file (default: ./specified_godot.lock)
    --platform PLAT    Target platform: linuxbsd, windows, or macos (default: auto-detect)
    --jobs N           Parallel compile jobs (default: auto-detect)
    --help, -h         Show this help and exit
"""

import argparse
import json
import os
import shutil
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path
from typing import List, Optional

# ---------------------------------------------------------------------------
# Constants
# ---------------------------------------------------------------------------

DEFAULT_TARGET = "./specified_godot"
DEFAULT_LOCK_FILE = "./specified_godot.lock"

# Fallback sources used when generating a new lock file and no git remote is
# available (should match the lock file shipped in the repo).
DEFAULT_GODOT_SOURCE = "git@github.com:godotengine/godot.git"
DEFAULT_VOXEL_SOURCE = "git@github.com:Zylann/godot_voxel.git"

VOXEL_MODULE_PATH = "modules/voxel"
NUGET_SOURCE_NAME = "MyLocalNugetSource"
NUGET_SOURCE_PATH = os.path.expanduser("~/MyLocalNugetSource")

# Per-repo key names in the lock file.
KEY_GODOT = "godot"
KEY_VOXEL = "voxel"

# Valid platform identifiers accepted via --platform.
VALID_PLATFORMS = ("linuxbsd", "windows", "macos")


# ---------------------------------------------------------------------------
# Platform configuration
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class PlatformConfig:
    """Build parameters for a single target platform."""

    # scons platform= argument (e.g. "linuxbsd", "windows")
    scons_platform: str
    # Relative path to the compiled editor binary inside the source tree
    editor_binary: str

    @property
    def godot_platform_arg(self) -> str:
        """Argument passed to build_assemblies.py as --godot-platform."""
        return self.scons_platform


# Platform-specific configurations.
# - Linux: editor only (matching the original script).
# - Windows: editor + debug/release export templates (per official docs).
# - macOS: editor only (macOS export templates require additional tooling).
_PLATFORM_CONFIGS = {
    "linuxbsd": PlatformConfig(
        scons_platform="linuxbsd",
        editor_binary="bin/godot.linuxbsd.editor.x86_64.mono",
    ),
    "windows": PlatformConfig(
        scons_platform="windows",
        editor_binary="bin/godot.windows.editor.x86_64.mono",
    ),
    "macos": PlatformConfig(
        scons_platform="macos",
        editor_binary="bin/godot.macos.editor.x86_64.mono",
    ),
}


def detect_platform() -> str:
    """Auto-detect the host platform and return a scons platform string."""
    host = sys.platform
    if host == "linux":
        return "linuxbsd"
    elif host == "win32":
        return "windows"
    elif host == "darwin":
        return "macos"
    else:
        print(
            f"\033[1;31mError:\033[0m Unsupported host platform: {host}. "
            f"Use --platform to specify one of: {', '.join(VALID_PLATFORMS)}",
            file=sys.stderr,
        )
        sys.exit(1)


def get_platform_config(platform: str) -> PlatformConfig:
    """Return the PlatformConfig for the given scons platform identifier."""
    return _PLATFORM_CONFIGS[platform]


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------


def run(
    cmd: str | list[str],
    *,
    cwd: Optional[Path] = None,
    desc: str = "",
    check: bool = True,
    capture: bool = False,
) -> subprocess.CompletedProcess:
    """Run a command, print it, and optionally abort on failure.

    Set ``capture=True`` to capture stdout/stderr instead of streaming
    them to the terminal (used when the caller needs the output).
    """
    label = desc or (cmd if isinstance(cmd, str) else " ".join(cmd))
    print(f"\n  \033[1;36m>\033[0m {label}")
    if capture:
        result = subprocess.run(
            cmd,
            shell=isinstance(cmd, str),
            cwd=cwd,
            text=True,
            capture_output=True,
        )
    else:
        result = subprocess.run(
            cmd,
            shell=isinstance(cmd, str),
            cwd=cwd,
            text=True,
        )
    if check and result.returncode != 0:
        if capture:
            print(result.stderr, file=sys.stderr, end="")
        print(
            f"\n\033[1;31mError:\033[0m command failed (exit {result.returncode}): {label}",
            file=sys.stderr,
        )
        sys.exit(1)
    return result


def check_dependency(name: str, install_hint: str = "") -> None:
    """Ensure a CLI tool is on PATH; print an error and exit if not."""
    if shutil.which(name) is None:
        hint = f" ({install_hint})" if install_hint else ""
        print(f"\033[1;31mError:\033[0m '{name}' not found on PATH.{hint}", file=sys.stderr)
        sys.exit(1)


def is_git_repo(path: Path) -> bool:
    """Return True if `path` is the root of a git working tree."""
    return (path / ".git").exists()


def git_current_hash(path: Path) -> str:
    """Return the full commit hash of HEAD in the repo at `path`."""
    result = run(
        ["git", "rev-parse", "HEAD"],
        cwd=path,
        desc=f"Reading HEAD hash in {path.name}",
        capture=True,
    )
    return result.stdout.strip()


def git_remote_url(path: Path) -> str:
    """Return the fetch URL of the 'origin' remote in the repo at `path`."""
    result = run(
        ["git", "remote", "get-url", "origin"],
        cwd=path,
        desc=f"Reading origin URL in {path.name}",
        capture=True,
    )
    return result.stdout.strip()


# ---------------------------------------------------------------------------
# Lock file
# ---------------------------------------------------------------------------

# Lock file schema (per key):
#   {
#     "source": "<git-remote-url>",
#     "hash":   "<40-char-commit-hash>"
#   }


def load_lock(lock_path: Path) -> dict[str, dict[str, str]]:
    """Load and validate the lock file.  Exits on error.

    Returns a dict like:
        {"godot": {"source": "...", "hash": "..."},
         "voxel": {"source": "...", "hash": "..."}}
    """
    if not lock_path.exists():
        print(
            f"\n\033[1;31mError:\033[0m Lock file not found: {lock_path}\n"
            f"  Create one with: python specified_godot.py lock\n"
            f"  Or write it manually -- expected format:\n"
            f'  {{"godot": {{"source": "<url>", "hash": "<sha>"}}, '
            f'"voxel": {{"source": "<url>", "hash": "<sha>"}}}}',
            file=sys.stderr,
        )
        sys.exit(1)

    try:
        data = json.loads(lock_path.read_text())
    except json.JSONDecodeError as exc:
        print(f"\033[1;31mError:\033[0m Invalid JSON in {lock_path}: {exc}", file=sys.stderr)
        sys.exit(1)

    for key in (KEY_GODOT, KEY_VOXEL):
        if key not in data:
            print(
                f"\033[1;31mError:\033[0m Lock file missing key '{key}'.",
                file=sys.stderr,
            )
            sys.exit(1)
        entry = data[key]
        if not isinstance(entry, dict):
            print(
                f"\033[1;31mError:\033[0m Lock file key '{key}' must be an object "
                f'with "source" and "hash" fields.',
                file=sys.stderr,
            )
            sys.exit(1)
        if "source" not in entry or not isinstance(entry["source"], str):
            print(
                f"\033[1;31mError:\033[0m Lock file key '{key}' missing 'source' (git URL).",
                file=sys.stderr,
            )
            sys.exit(1)
        if "hash" not in entry or not isinstance(entry["hash"], str) or len(entry["hash"]) != 40:
            print(
                f"\033[1;31mError:\033[0m Lock file key '{key}' has invalid 'hash' "
                f"(expected 40-char commit SHA).",
                file=sys.stderr,
            )
            sys.exit(1)

    return data


def save_lock(
    lock_path: Path,
    godot_source: str,
    godot_hash: str,
    voxel_source: str,
    voxel_hash: str,
) -> None:
    """Write sources and hashes to the lock file."""
    data = {
        KEY_GODOT: {"source": godot_source, "hash": godot_hash},
        KEY_VOXEL: {"source": voxel_source, "hash": voxel_hash},
    }
    lock_path.write_text(json.dumps(data, indent=2) + "\n")
    print(f"  Lock file written: {lock_path}")


# ---------------------------------------------------------------------------
# .gitignore
# ---------------------------------------------------------------------------

def set_gitignore(target: Path) -> None:
    """Write a .gitignore that ignores everything in the target directory."""
    gitignore = target / ".gitignore"
    if gitignore.exists():
        os.remove(gitignore)
    gitignore.write_text("*\n")
    print(f"  Wrote .gitignore ({target})")


def create_ignore(target: Path) -> None:
    """Write a .gitignore that ignores everything in the target directory.

    The target directory is a Godot source tree used only for building — we
    never want its contents accidentally committed to the parent repo.
    """
    set_gitignore(target)
    gdignore = target / ".gdignore"
    open(gdignore, "w").close()
    print(f"  Wrote .gdignore ({target})")


# ---------------------------------------------------------------------------
# Git operations
# ---------------------------------------------------------------------------


def _shallow_clone(target: Path, source: str, hash_: str, label: str) -> None:
    """Initialize a shallow git repo at `target` with only the locked commit.

    Uses ``git init`` + ``git fetch <hash> --depth=1`` to download the minimum
    amount of data needed to build that exact commit.
    """
    target.mkdir(parents=True, exist_ok=True)
    run(f"git init {target}", desc=f"Initializing {label} repo")
    run(f"git remote add origin {source}", cwd=target, desc=f"Adding remote for {label}")
    run(
        f"git fetch origin {hash_} --depth=1",
        cwd=target,
        desc=f"Fetching {label} @ {hash_[:8]} (shallow)",
    )
    run(f"git checkout FETCH_HEAD", cwd=target, desc=f"Checking out {label} @ {hash_[:8]}")


def _shallow_fetch(target: Path, hash_: str, label: str) -> None:
    """Fetch a single commit into an existing shallow repo and check it out."""
    run(
        f"git fetch origin {hash_} --depth=1",
        cwd=target,
        desc=f"Fetching {label} @ {hash_[:8]} (shallow)",
    )
    run(f"git checkout FETCH_HEAD", cwd=target, desc=f"Checking out {label} @ {hash_[:8]}")


def clone_repos(target: Path, lock: dict[str, dict[str, str]]) -> None:
    """Clone Godot and the voxel module as shallow repos at locked commits."""
    # --- Godot ---
    godot_src = lock[KEY_GODOT]["source"]
    godot_hash = lock[KEY_GODOT]["hash"]
    if not is_git_repo(target):
        _shallow_clone(target, godot_src, godot_hash, "Godot")
    else:
        print(f"  Godot repo already exists at {target}, skipping clone.")

    create_ignore(target)

    # --- Voxel module ---
    voxel_src = lock[KEY_VOXEL]["source"]
    voxel_hash = lock[KEY_VOXEL]["hash"]
    voxel_path = target / VOXEL_MODULE_PATH
    if not is_git_repo(voxel_path):
        _shallow_clone(voxel_path, voxel_src, voxel_hash, "voxel")
    else:
        print(f"  Voxel module already exists at {voxel_path}, skipping clone.")


def checkout_locked(target: Path, lock: dict[str, dict[str, str]]) -> None:
    """Fetch remote and checkout the locked commits for both repos."""
    if not is_git_repo(target):
        print(
            f"\033[1;31mError:\033[0m {target} is not a git repo. Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    # --- Godot ---
    godot_hash = lock[KEY_GODOT]["hash"]
    _shallow_fetch(target, godot_hash, "Godot")

    # --- Voxel module ---
    voxel_src = lock[KEY_VOXEL]["source"]
    voxel_hash = lock[KEY_VOXEL]["hash"]
    voxel_path = target / VOXEL_MODULE_PATH
    if is_git_repo(voxel_path):
        _shallow_fetch(voxel_path, voxel_hash, "voxel")
    else:
        print("  Voxel module not found -- re-cloning...")
        _shallow_clone(voxel_path, voxel_src, voxel_hash, "voxel")
    set_gitignore(target)


def write_lock_from_repos(target: Path, lock_path: Path) -> None:
    """Read HEAD hashes and remote URLs from existing repos, persist to lock file."""
    if not is_git_repo(target):
        print(
            f"\033[1;31mError:\033[0m {target} is not a git repo. Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    voxel_path = target / VOXEL_MODULE_PATH
    if not is_git_repo(voxel_path):
        print(
            f"\033[1;31mError:\033[0m Voxel module not found at {voxel_path}.",
            file=sys.stderr,
        )
        sys.exit(1)

    # Prefer sources from existing lock file, fall back to git remote, then defaults
    if lock_path.exists():
        try:
            old = json.loads(lock_path.read_text())
            godot_source = old.get(KEY_GODOT, {}).get("source", "") or None
            voxel_source = old.get(KEY_VOXEL, {}).get("source", "") or None
        except (json.JSONDecodeError, KeyError, TypeError):
            godot_source = None
            voxel_source = None
    else:
        godot_source = None
        voxel_source = None

    if not godot_source:
        godot_source = _safe_git_remote_url(target) or DEFAULT_GODOT_SOURCE
    if not voxel_source:
        voxel_source = _safe_git_remote_url(voxel_path) or DEFAULT_VOXEL_SOURCE

    godot_hash = git_current_hash(target)
    voxel_hash = git_current_hash(voxel_path)

    save_lock(lock_path, godot_source, godot_hash, voxel_source, voxel_hash)
    print(f"  Godot:  {godot_source} @ {godot_hash}")
    print(f"  Voxel:  {voxel_source} @ {voxel_hash}")


def _safe_git_remote_url(path: Path) -> Optional[str]:
    """Return the origin URL, or None if it can't be determined."""
    try:
        return git_remote_url(path)
    except SystemExit:
        return None


# ---------------------------------------------------------------------------
# Build
# ---------------------------------------------------------------------------


def compile_godot(target: Path, platform: PlatformConfig, jobs: Optional[int]) -> None:
    """Compile Godot with Mono support from the source in `target`.

    Builds the editor binary and (on Windows) export templates, generates Mono
    glue, and builds .NET assemblies pushed to the local NuGet source.
    """
    os.chdir(str(target))  # scons must run from the source root

    # Check that we are in a Godot source tree
    if not (Path("SConstruct").exists() and Path("modules/mono").exists()):
        print(
            f"\033[1;31mError:\033[0m {target} does not look like a Godot source tree "
            f"(SConstruct not found). Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    # ---- scons: editor + templates ----
    scons_cmd = [
        "scons",
        f"platform={platform.scons_platform}",
        "module_mono_enabled=yes",
    ]
    if jobs is not None:
        scons_cmd.append(f"--jobs={jobs}")
    run(scons_cmd, desc=f"Compiling Godot ({platform.scons_platform})")

    # ---- Verify editor binary ----
    editor_bin = Path(platform.editor_binary)
    if not editor_bin.exists():
        print(
            f"\n\033[1;31mError:\033[0m editor binary not found at "
            f"{platform.editor_binary}",
            file=sys.stderr,
        )
        sys.exit(1)

    # ---- Generate Mono glue ----
    run(
        f"./{platform.editor_binary} --headless --generate-mono-glue modules/mono/glue",
        desc="Generating Mono glue",
    )

    # ---- Ensure local NuGet source exists ----
    result = subprocess.run(
        f"dotnet nuget add source {NUGET_SOURCE_PATH} --name {NUGET_SOURCE_NAME}",
        shell=True,
        text=True,
    )
    if result.returncode != 0:
        print(f"  Local NuGet source '{NUGET_SOURCE_NAME}' may already exist. Skipped.")

    # ---- Build .NET assemblies ----
    run(
        f"./modules/mono/build_scripts/build_assemblies.py "
        f"--godot-output-dir ./bin "
        f"--push-nupkgs-local {NUGET_SOURCE_PATH} "
        f"--godot-platform={platform.godot_platform_arg}",
        desc=f"Building Mono assemblies (--godot-platform={platform.godot_platform_arg})",
    )


def clean_build(target: Path) -> None:
    """Remove build artifacts to force a clean rebuild."""
    sconstruct = target / "SConstruct"
    if sconstruct.exists():
        run("scons --clean", cwd=target, desc="Cleaning scons artifacts", check=False)

    bin_dir = target / "bin"
    if bin_dir.exists():
        print(f"  Removing {bin_dir}")
        shutil.rmtree(bin_dir)
    print("  Clean complete.")


# ---------------------------------------------------------------------------
# Run
# ---------------------------------------------------------------------------


def run_editor(target: Path, platform: PlatformConfig, extra_args: Optional[List[str]] = None) -> None:
    """Launch the compiled Godot editor."""
    editor_bin = target / platform.editor_binary
    if not editor_bin.exists():
        print(
            f"\033[1;31mError:\033[0m editor binary not found at {editor_bin}. "
            f"Run 'setup' or 'compile' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    cmd = [str(editor_bin.absolute())] + (extra_args or ["--editor"])
    print(f"  Launching {' '.join(cmd)} ...")
    subprocess.Popen(
        cmd,
        start_new_session=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )


# ---------------------------------------------------------------------------
# CLI
# ---------------------------------------------------------------------------


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Manage a project-specific Godot build for Terraria3D.",
        formatter_class=argparse.RawDescriptionHelpFormatter,
    )
    parser.add_argument(
        "command",
        nargs="?",
        default="setup",
        choices=["setup", "update", "compile", "run", "clean", "lock"],
        help="Action to perform (default: setup)",
    )
    parser.add_argument(
        "--path",
        default=DEFAULT_TARGET,
        help=f"Target directory for the Godot source tree (default: {DEFAULT_TARGET})",
    )
    parser.add_argument(
        "--lock-file",
        default=DEFAULT_LOCK_FILE,
        help=f"Path to lock file with pinned source URLs and commit hashes "
        f"(default: {DEFAULT_LOCK_FILE})",
    )
    parser.add_argument(
        "--platform",
        default=None,
        choices=VALID_PLATFORMS,
        help=f"Target platform to build for: {', '.join(VALID_PLATFORMS)} "
        f"(default: auto-detect from host OS)",
    )
    parser.add_argument(
        "--jobs",
        type=int,
        default=None,
        help="Number of parallel compile jobs (default: auto-detect)",
    )
    parser.add_argument(
        "--editor",
        action="store_true",
        default=False,
        help="Pass --editor to the Godot binary (forces editor mode, useful with the run command)",
    )
    return parser


def main() -> None:
    args = build_parser().parse_args()

    target = Path(args.path).resolve()
    lock_path = Path(args.lock_file).resolve()
    platform_str = args.platform or detect_platform()
    platform = get_platform_config(platform_str)

    print(f"  Platform: \033[1;33m{platform_str}\033[0m ")

    check_dependency("git", "Install git: sudo pacman -S git")

    command = args.command

    if command == "lock":
        write_lock_from_repos(target, lock_path)
        print(f"\n\033[1;32mDone.\033[0m (lock)")
        return

    # Remaining commands need the full toolchain
    check_dependency("scons", "Install scons: pip install scons")
    check_dependency("dotnet", "Install .NET SDK: https://dotnet.microsoft.com/download")

    if command == "setup":
        lock = load_lock(lock_path)
        clone_repos(target, lock)
        compile_godot(target, platform, args.jobs)

    elif command == "update":
        lock = load_lock(lock_path)
        checkout_locked(target, lock)
        compile_godot(target, platform, args.jobs)

    elif command == "compile":
        if not target.exists():
            print(
                f"\033[1;31mError:\033[0m {target} does not exist. Run 'setup' first.",
                file=sys.stderr,
            )
            sys.exit(1)
        compile_godot(target, platform, args.jobs)

    elif command == "run":
        extra_args = ["--editor"] if args.editor else None
        run_editor(target, platform, extra_args)

    elif command == "clean":
        clean_build(target)

    print(f"\n\033[1;32mDone.\033[0m ({command})")


if __name__ == "__main__":
    main()
