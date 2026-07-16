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
    sync      Fetch remote, checkout locked commits, recompile
    update    Fetch latest commits, write new lock file, recompile
    compile   Recompile only (no git operations)
    run       Launch the compiled Godot editor
    clean     Remove build artifacts (forces full recompile next time)
    lock      Write current HEAD hashes of both repos to the lock file

Options:
    --path PATH        Target directory (default: ./specified_godot)
    --lock-file PATH   Path to the lock file (default: ./specified_godot.lock)
    --platform PLAT    Target platform: linuxbsd, windows, or macos (default: auto-detect)
    --jobs N           Parallel compile jobs (default: auto-detect)
    --help, -h         Show this help and exit
"""

from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path
from typing import Any

# ---------------------------------------------------------------------------
# Terminal styling
# ---------------------------------------------------------------------------


class Style:
    """ANSI escape codes for terminal output styling."""

    RED = "\033[1;31m"
    GREEN = "\033[1;32m"
    YELLOW = "\033[1;33m"
    CYAN = "\033[1;36m"
    RESET = "\033[0m"

    @staticmethod
    def error(text: str) -> str:
        return f"{Style.RED}{text}{Style.RESET}"

    @staticmethod
    def success(text: str) -> str:
        return f"{Style.GREEN}{text}{Style.RESET}"

    @staticmethod
    def warn(text: str) -> str:
        return f"{Style.YELLOW}{text}{Style.RESET}"

    @staticmethod
    def info(text: str) -> str:
        return f"{Style.CYAN}{text}{Style.RESET}"


# ---------------------------------------------------------------------------
# Constants
# ---------------------------------------------------------------------------

DEFAULT_TARGET = "./specified_godot"
DEFAULT_LOCK_FILE = "./specified_godot.lock"
VSCODE_SETTINGS_PATH = "./.vscode/settings.json"
VSCODE_GODOT_PATH_KEY = "godotTools.editorPath.godot4"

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
VALID_PLATFORMS: tuple[str, ...] = ("linuxbsd", "windows", "macos")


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
_PLATFORM_CONFIGS: dict[str, PlatformConfig] = {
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
            f"{Style.error('Error:')} Unsupported host platform: {host}. "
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
    cwd: Path | None = None,
    desc: str = "",
    check: bool = True,
    capture: bool = False,
) -> subprocess.CompletedProcess[str]:
    """Run a command, print it, and optionally abort on failure.

    Set ``capture=True`` to capture stdout/stderr instead of streaming
    them to the terminal (used when the caller needs the output).
    """
    label = desc or (cmd if isinstance(cmd, str) else " ".join(cmd))
    print(f"\n  {Style.info('>')} {label}")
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
            f"\n{Style.error('Error:')} command failed (exit {result.returncode}): {label}",
            file=sys.stderr,
        )
        sys.exit(1)
    return result


def check_dependency(name: str, install_hint: str = "") -> None:
    """Ensure a CLI tool is on PATH; print an error and exit if not."""
    if shutil.which(name) is None:
        hint = f" ({install_hint})" if install_hint else ""
        print(
            f"{Style.error('Error:')} '{name}' not found on PATH.{hint}",
            file=sys.stderr,
        )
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
            f"\n{Style.error('Error:')} Lock file not found: {lock_path}\n"
            f"  Create one with: python specified_godot.py lock\n"
            f"  Or write it manually -- expected format:\n"
            f'  {{"godot": {{"source": "<url>", "hash": "<sha>"}}, '
            f'"voxel": {{"source": "<url>", "hash": "<sha>"}}}}',
            file=sys.stderr,
        )
        sys.exit(1)

    try:
        data: dict[str, Any] = json.loads(lock_path.read_text())
    except json.JSONDecodeError as exc:
        print(
            f"{Style.error('Error:')} Invalid JSON in {lock_path}: {exc}",
            file=sys.stderr,
        )
        sys.exit(1)

    for key in (KEY_GODOT, KEY_VOXEL):
        if key not in data:
            print(
                f"{Style.error('Error:')} Lock file missing key '{key}'.",
                file=sys.stderr,
            )
            sys.exit(1)
        entry = data[key]
        if not isinstance(entry, dict):
            print(
                f"{Style.error('Error:')} Lock file key '{key}' must be an object "
                f'with "source" and "hash" fields.',
                file=sys.stderr,
            )
            sys.exit(1)
        if "source" not in entry or not isinstance(entry["source"], str):
            print(
                f"{Style.error('Error:')} Lock file key '{key}' missing 'source' (git URL).",
                file=sys.stderr,
            )
            sys.exit(1)
        if (
            "hash" not in entry
            or not isinstance(entry["hash"], str)
            or len(entry["hash"]) != 40
        ):
            print(
                f"{Style.error('Error:')} Lock file key '{key}' has invalid 'hash' "
                f"(expected 40-char commit SHA).",
                file=sys.stderr,
            )
            sys.exit(1)

    # At this point we know the shape is correct; narrow the type
    return {
        k: {"source": data[k]["source"], "hash": data[k]["hash"]}
        for k in (KEY_GODOT, KEY_VOXEL)
    }  # type: ignore[return-value]


def save_lock(
    lock_path: Path,
    godot_source: str,
    godot_hash: str,
    voxel_source: str,
    voxel_hash: str,
) -> None:
    """Write sources and hashes to the lock file."""
    data: dict[str, dict[str, str]] = {
        KEY_GODOT: {"source": godot_source, "hash": godot_hash},
        KEY_VOXEL: {"source": voxel_source, "hash": voxel_hash},
    }
    lock_path.write_text(json.dumps(data, indent=2) + "\n")
    print(f"  Lock file written: {lock_path}")


def create_ignore(target: Path) -> None:
    """Write a .gdignore that ignores everything in the target directory.

    The target directory is a Godot source tree used only for building -- we
    never want its contents accidentally committed to the parent repo.
    """
    gdignore = target / ".gdignore"
    gdignore.touch()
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
    run(
        f"git remote add origin {source}", cwd=target, desc=f"Adding remote for {label}"
    )
    run(
        f"git fetch origin {hash_} --depth=1",
        cwd=target,
        desc=f"Fetching {label} @ {hash_[:8]} (shallow)",
    )
    run(
        "git checkout FETCH_HEAD",
        cwd=target,
        desc=f"Checking out {label} @ {hash_[:8]}",
    )


def _shallow_fetch(target: Path, hash_: str, label: str) -> None:
    """Fetch a single commit into an existing shallow repo and check it out."""
    run(
        f"git fetch origin {hash_} --depth=1",
        cwd=target,
        desc=f"Fetching {label} @ {hash_[:8]} (shallow)",
    )
    run(
        "git checkout FETCH_HEAD",
        cwd=target,
        desc=f"Checking out {label} @ {hash_[:8]}",
    )


def _discard_changes(target: Path, label: str) -> None:
    """Discard all local changes and untracked files in a git repo.

    Necessary before checkout operations because build artifacts and
    incidental modifications can block ``git fetch`` + ``git checkout``.
    """
    if not is_git_repo(target):
        return
    run("git reset --hard", cwd=target, desc=f"Resetting {label}", check=False)
    run("git clean -fd", cwd=target, desc=f"Cleaning {label}", check=False)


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
            f"{Style.error('Error:')} {target} is not a git repo. Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    # --- Godot ---
    godot_hash = lock[KEY_GODOT]["hash"]
    _discard_changes(target, "Godot")
    _shallow_fetch(target, godot_hash, "Godot")

    # --- Voxel module ---
    voxel_src = lock[KEY_VOXEL]["source"]
    voxel_hash = lock[KEY_VOXEL]["hash"]
    voxel_path = target / VOXEL_MODULE_PATH
    if is_git_repo(voxel_path):
        _discard_changes(voxel_path, "voxel")
        _shallow_fetch(voxel_path, voxel_hash, "voxel")
    else:
        print("  Voxel module not found -- re-cloning...")
        _shallow_clone(voxel_path, voxel_src, voxel_hash, "voxel")

    create_ignore(target)


def _resolve_target_hash(target: Path, ref: str | None, label: str) -> str:
    """Return the commit hash to update to.

    If ``ref`` is provided, use it directly (resolves tags/branches/hashes).
    Otherwise query the remote for its HEAD.
    """
    if ref:
        result = run(
            f"git ls-remote origin {ref}",
            cwd=target,
            capture=True,
            desc=f"Resolving {label} ref '{ref}'",
        )
    else:
        result = run(
            "git ls-remote origin HEAD",
            cwd=target,
            capture=True,
            desc=f"Finding latest {label} commit",
        )
    output = result.stdout.strip()
    if not output:
        print(
            f"{Style.error('Error:')} could not resolve {label} ref "
            f"'{ref or 'HEAD'}' — check network and remote URL.",
            file=sys.stderr,
        )
        sys.exit(1)
    return output.split()[0]


def _fast_forward_shallow(target: Path, hash_: str, label: str) -> None:
    """Fetch a single commit (depth 1) and force-checkout.

    Targeted shallow fetch avoids the full history download that makes
    ``git fetch origin`` impractical for large repos like Godot.
    The force checkout handles untracked files left by previous builds.
    """
    _discard_changes(target, label)
    run(
        f"git fetch origin {hash_} --depth=1",
        cwd=target,
        desc=f"Fetching {label} @ {hash_[:8]}",
    )
    run(
        "git checkout -f FETCH_HEAD",
        cwd=target,
        desc=f"Checking out {label} @ {hash_[:8]}",
    )


def update_repos(
    target: Path,
    lock_path: Path,
    ref: str | None = None,
) -> None:
    """Fetch the latest commit (or a specific ``ref``) for both repos,
    write the new hashes to the lock file, and leave the repos ready
    to build.

    Does NOT recompile — the caller is responsible for compiling afterwards.
    """
    if not is_git_repo(target):
        print(
            f"{Style.error('Error:')} {target} is not a git repo. Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    # --- Godot ---
    godot_hash = _resolve_target_hash(target, ref, "Godot")
    _fast_forward_shallow(target, godot_hash, "Godot")

    # --- Voxel module ---
    voxel_path = target / VOXEL_MODULE_PATH
    if is_git_repo(voxel_path):
        voxel_hash = _resolve_target_hash(voxel_path, ref, "voxel")
        _fast_forward_shallow(voxel_path, voxel_hash, "voxel")
    else:
        lock = load_lock(lock_path)
        voxel_src = lock[KEY_VOXEL]["source"]
        voxel_hash = lock[KEY_VOXEL]["hash"]
        if ref:
            _shallow_clone(voxel_path, voxel_src, ref, "voxel")
        else:
            _shallow_clone(voxel_path, voxel_src, voxel_hash, "voxel")

    write_lock_from_repos(target, lock_path)
    create_ignore(target)


def write_lock_from_repos(target: Path, lock_path: Path) -> None:
    """Read HEAD hashes and remote URLs from existing repos, persist to lock file."""
    if not is_git_repo(target):
        print(
            f"{Style.error('Error:')} {target} is not a git repo. Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    voxel_path = target / VOXEL_MODULE_PATH
    if not is_git_repo(voxel_path):
        print(
            f"{Style.error('Error:')} Voxel module not found at {voxel_path}.",
            file=sys.stderr,
        )
        sys.exit(1)

    # Prefer sources from existing lock file, fall back to git remote, then defaults
    godot_source: str | None = None
    voxel_source: str | None = None
    if lock_path.exists():
        try:
            old = json.loads(lock_path.read_text())
            godot_source = old.get(KEY_GODOT, {}).get("source", "") or None
            voxel_source = old.get(KEY_VOXEL, {}).get("source", "") or None
        except (json.JSONDecodeError, KeyError, TypeError):
            pass

    if not godot_source:
        godot_source = _safe_git_remote_url(target) or DEFAULT_GODOT_SOURCE
    if not voxel_source:
        voxel_source = _safe_git_remote_url(voxel_path) or DEFAULT_VOXEL_SOURCE

    godot_hash = git_current_hash(target)
    voxel_hash = git_current_hash(voxel_path)

    save_lock(lock_path, godot_source, godot_hash, voxel_source, voxel_hash)
    print(f"  Godot:  {godot_source} @ {godot_hash}")
    print(f"  Voxel:  {voxel_source} @ {voxel_hash}")


def _safe_git_remote_url(path: Path) -> str | None:
    """Return the origin URL, or None if it can't be determined."""
    try:
        return git_remote_url(path)
    except SystemExit:
        return None


# ---------------------------------------------------------------------------
# Build
# ---------------------------------------------------------------------------


def compile_godot(target: Path, platform: PlatformConfig, jobs: int | None) -> None:
    """Compile Godot with Mono support from the source in `target`.

    Builds the editor binary and (on Windows) export templates, generates Mono
    glue, and builds .NET assemblies pushed to the local NuGet source.
    """
    # Check that we are in a Godot source tree
    if not ((target / "SConstruct").exists() and (target / "modules/mono").exists()):
        print(
            f"{Style.error('Error:')} {target} does not look like a Godot source tree "
            f"(SConstruct not found). Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    # ---- scons: editor + templates ----
    scons_cmd: list[str] = [
        "scons",
        f"platform={platform.scons_platform}",
        "module_mono_enabled=yes",
        "compiledb=yes"
    ]
    if jobs is not None:
        scons_cmd.append(f"--jobs={jobs}")
    run(scons_cmd, cwd=target, desc=f"Compiling Godot ({platform.scons_platform})")

    # ---- Verify editor binary ----
    editor_bin = target / platform.editor_binary
    if not editor_bin.exists():
        print(
            f"\n{Style.error('Error:')} editor binary not found at {editor_bin}",
            file=sys.stderr,
        )
        sys.exit(1)

    # ---- Generate Mono glue ----
    run(
        [str(editor_bin), "--headless", "--generate-mono-glue", "modules/mono/glue"],
        cwd=target,
        desc="Generating Mono glue",
    )

    # ---- Ensure local NuGet source exists ----
    result = subprocess.run(
        f"dotnet nuget add source {NUGET_SOURCE_PATH} --name {NUGET_SOURCE_NAME}",
        shell=True,
        text=True,
        capture_output=True,
    )
    if result.returncode != 0:
        print(f"  Local NuGet source '{NUGET_SOURCE_NAME}' may already exist. Skipped.")

    # ---- Build .NET assemblies ----
    run(
        f"./modules/mono/build_scripts/build_assemblies.py "
        f"--godot-output-dir ./bin "
        f"--push-nupkgs-local {NUGET_SOURCE_PATH} "
        f"--godot-platform={platform.godot_platform_arg}",
        cwd=target,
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


def run_editor(target: Path, platform: PlatformConfig) -> None:
    """Launch the compiled Godot editor in the background."""
    editor_bin = target / platform.editor_binary
    if not editor_bin.exists():
        print(
            f"{Style.error('Error:')} editor binary not found at {editor_bin}. "
            f"Run 'setup' or 'compile' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    cmd: list[str] = [str(editor_bin.absolute()), "--editor"]
    print(f"  Launching {' '.join(cmd)} ...")
    subprocess.Popen(
        cmd,
        start_new_session=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )


# ---------------------------------------------------------------------------
# VSCode settings
# ---------------------------------------------------------------------------


def update_vscode_settings(editor_binary_abs: str) -> None:
    """Update VS Code settings to point ``godotTools.editorPath.godot4``
    at the compiled Godot editor binary.

    Preserves all other existing settings in ``.vscode/settings.json``.
    If the file does not exist, it is created.
    """
    settings_path = Path(VSCODE_SETTINGS_PATH)
    settings: dict[str, Any] = {}

    if settings_path.exists():
        try:
            settings = json.loads(settings_path.read_text())
            if not isinstance(settings, dict):
                print(
                    f"  {Style.warn('Warning:')} {settings_path} is not a JSON object; overwriting.",
                )
                settings = {}
        except json.JSONDecodeError as exc:
            print(
                f"  {Style.warn('Warning:')} {settings_path} contains invalid JSON ({exc}); overwriting.",
            )
            settings = {}

    old_value = settings.get(VSCODE_GODOT_PATH_KEY)
    settings[VSCODE_GODOT_PATH_KEY] = editor_binary_abs

    settings_path.parent.mkdir(parents=True, exist_ok=True)
    settings_path.write_text(json.dumps(settings, indent=4) + "\n")

    if old_value != editor_binary_abs:
        print(
            f"  {Style.info('VSCode:')} {VSCODE_GODOT_PATH_KEY} → {editor_binary_abs}",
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
        choices=["setup", "sync", "update", "compile", "run", "clean", "lock"],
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
        "--ref",
        default=None,
        help="Git ref (tag, branch, or commit) to update both repos to "
        "(used with the 'update' command; default: latest HEAD of default branch)",
    )
    return parser


def main() -> None:
    args = build_parser().parse_args()

    target = Path(args.path).resolve()
    lock_path = Path(args.lock_file).resolve()
    platform_str: str = args.platform or detect_platform()
    platform = get_platform_config(platform_str)

    print(f"  Platform: {Style.warn(platform_str)} ")

    check_dependency("git", "Install git: sudo pacman -S git")

    command: str = args.command

    if command == "lock":
        write_lock_from_repos(target, lock_path)
        print(f"\n{Style.success('Done.')} (lock)")
        return

    # Remaining commands need the full toolchain
    check_dependency("scons", "Install scons: pip install scons")
    check_dependency(
        "dotnet", "Install .NET SDK: https://dotnet.microsoft.com/download"
    )

    if command == "setup":
        lock = load_lock(lock_path)
        clone_repos(target, lock)
        compile_godot(target, platform, args.jobs)

    elif command == "sync":
        lock = load_lock(lock_path)
        checkout_locked(target, lock)
        compile_godot(target, platform, args.jobs)

    elif command == "update":
        lock = load_lock(lock_path)
        update_repos(target, lock_path, ref=args.ref)
        compile_godot(target, platform, args.jobs)

    elif command == "compile":
        if not target.exists():
            print(
                f"{Style.error('Error:')} {target} does not exist. Run 'setup' first.",
                file=sys.stderr,
            )
            sys.exit(1)
        compile_godot(target, platform, args.jobs)

    elif command == "run":
        run_editor(target, platform)

    elif command == "clean":
        clean_build(target)

    # Update VSCode settings after commands that produce/verify the binary
    if command in ("setup", "sync", "update", "compile", "run"):
        editor_bin_abs = str((target / platform.editor_binary).resolve())
        update_vscode_settings(editor_bin_abs)

    print(f"\n{Style.success('Done.')} ({command})")


if __name__ == "__main__":
    main()
