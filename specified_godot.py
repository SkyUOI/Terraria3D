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
    setup     Clone repos, checkout locked commits, compile editor (default)
    sync      Fetch remote, checkout locked commits, recompile editor
    update    Fetch independent Godot and voxel refs, compile editor, then lock
    compile   Recompile editor only (no git operations)
    templates Compile custom export templates (debug/release) and install them
    import    Import project assets in a headless editor
    run       Launch the compiled Godot editor
    test      Run gdUnit4 test suites in an isolated user-data environment
    clean     Remove build artifacts (forces full recompile next time)
    lock      Write current HEAD hashes of both repos to the lock file

Options:
    --path PATH              Target directory (default: ./specified_godot)
    --lock-file PATH         Path to the lock file (default: ./specified_godot.lock)
    --platform PLAT          Target platform: linuxbsd, windows, or macos (default: auto-detect)
    --arch ARCH              Target CPU architecture for templates (default: x86_64)
    --template-target KIND   Export template target: debug, release, or all (default: all)
    --install-dir PATH       Override export template install directory
    --no-install             Build templates into bin/ without installing to Godot's template dir
    --scons-arg ARG          Extra argument passed through to scons (repeatable, e.g. use_llvm=yes)
    --jobs N                 Parallel compile jobs (default: auto-detect)
    --godot-ref REF          Godot branch, tag or commit for update (default: HEAD)
    --voxel-ref REF          Voxel branch, tag or commit for update (default: HEAD)
    --help, -h               Show this help and exit
"""

from __future__ import annotations

import argparse
import ast
import json
import os
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import zipfile
from collections.abc import Sequence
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
DEFAULT_GODOT_SOURCE = "https://github.com/godotengine/godot.git"
DEFAULT_VOXEL_SOURCE = "https://github.com/Zylann/godot_voxel.git"

VOXEL_MODULE_PATH = "modules/voxel"
# Keep same-version GodotSharp builds with and without voxel bindings separate.
PROJECT_ROOT = Path(__file__).resolve().parent
NUGET_DIR = PROJECT_ROOT / ".nuget"

# Per-repo key names in the lock file.
KEY_GODOT = "godot"
KEY_VOXEL = "voxel"

# Valid platform identifiers accepted via --platform.
VALID_PLATFORMS: tuple[str, ...] = ("linuxbsd", "windows", "macos")
VALID_TEMPLATE_TARGETS: tuple[str, ...] = ("debug", "release", "all")
DEFAULT_ARCH = "x86_64"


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

    def template_binary(
        self, kind: str, arch: str = DEFAULT_ARCH, *, console: bool = False
    ) -> str:
        """Relative path to a compiled export template binary inside `target`."""
        scons_target = f"template_{kind}"
        base = f"bin/godot.{self.scons_platform}.{scons_target}.{arch}.mono"
        if self.scons_platform == "windows":
            return f"{base}.console.exe" if console else f"{base}.exe"
        return base

    def installed_template_name(
        self, kind: str, arch: str = DEFAULT_ARCH, *, console: bool = False
    ) -> str:
        """Filename expected by Godot's export system in export_templates/<ver>/."""
        if self.scons_platform == "linuxbsd":
            return f"linux_{kind}.{arch}"
        if self.scons_platform == "windows":
            suffix = "_console.exe" if console else ".exe"
            return f"windows_{kind}_{arch}{suffix}"
        if self.scons_platform == "macos":
            return "macos.zip"
        raise ValueError(f"Unsupported platform: {self.scons_platform}")


# Platform-specific configurations.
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
    env: dict[str, str] | None = None,
) -> subprocess.CompletedProcess[str]:
    """Run a command, print it, and optionally abort on failure.

    Set ``capture=True`` to capture stdout/stderr instead of streaming
    them to the terminal (used when the caller needs the output).
    """
    label = desc or (cmd if isinstance(cmd, str) else " ".join(cmd))
    print(f"\n  {Style.info('>')} {label}")
    result = subprocess.run(
        cmd,
        shell=isinstance(cmd, str),
        env=env,
        cwd=cwd,
        text=True,
        capture_output=capture,
        check=False,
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
            or not re.fullmatch(r"[0-9a-fA-F]{40}", entry["hash"])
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


def _prepare_repo(path: Path, source: str, label: str) -> None:
    if not is_git_repo(path):
        path.mkdir(parents=True, exist_ok=True)
        run(["git", "init"], cwd=path, desc=f"Initializing {label}")
        run(["git", "remote", "add", "origin", source], cwd=path)


def _fetch_commit(path: Path, source: str, ref: str) -> str:
    """Resolve tag, branch or full SHA to a commit, including annotated tags."""
    if not ref or ref.startswith("-") or source.startswith("-"):
        raise ValueError("Invalid Git source or ref")
    # Let setup work offline when the pinned commit is already present.
    if re.fullmatch(r"[0-9a-fA-F]{40}", ref):
        result = run(
            ["git", "rev-parse", "--verify", ref + "^{commit}"],
            cwd=path,
            capture=True,
            check=False,
        )
        if result.returncode == 0:
            return result.stdout.strip()
    run(["git", "fetch", "--depth=1", "--no-tags", source, ref], cwd=path)
    return run(
        ["git", "rev-parse", "FETCH_HEAD^{commit}"], cwd=path, capture=True
    ).stdout.strip()


def prepare_sources(
    target: Path,
    lock: dict[str, dict[str, str]],
    *,
    godot_ref: str | None = None,
    voxel_ref: str | None = None,
) -> None:
    """Fetch both revisions before switching. Never reset or clean user files."""
    voxel = target / VOXEL_MODULE_PATH
    repos = (
        (target, KEY_GODOT, godot_ref),
        (voxel, KEY_VOXEL, voxel_ref),
    )
    revisions = []
    for path, key, ref in repos:
        source = lock[key]["source"]
        _prepare_repo(path, source, key)
        if key == KEY_GODOT:
            create_ignore(target)
        commit = _fetch_commit(path, source, ref or lock[key]["hash"])
        current = run(
            ["git", "rev-parse", "--verify", "HEAD"],
            cwd=path,
            capture=True,
            check=False,
        ).stdout.strip()
        if current == commit:
            continue
        if current:
            diff = run(["git", "diff", "--quiet", "HEAD", "--"], cwd=path, check=False)
            if diff.returncode:
                sys.exit(
                    f"{path} has local changes. Save them before switching revisions."
                )
        revisions.append((path, commit))
    for path, commit in revisions:
        run(["git", "checkout", "--detach", commit], cwd=path)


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


def _ensure_godot_source_tree(target: Path) -> None:
    """Verify `target` contains Godot + Mono + Voxel sources, or exit."""
    if not all(
        (target / path).is_file()
        for path in ("SConstruct", "modules/mono/SCsub", "modules/voxel/SCsub")
    ):
        print(
            f"{Style.error('Error:')} {target} does not look like a Godot source tree "
            "(need SConstruct, Mono and voxel). Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)


def read_godot_template_version(target: Path) -> str:
    """Return the Godot export template version directory name (e.g. '4.8.stable.mono').

    Mirrors GODOT_VERSION_FULL_CONFIG in core/version.h with Mono enabled.
    """
    version_file = target / "version.py"
    if not version_file.is_file():
        print(
            f"{Style.error('Error:')} {version_file} not found. Run 'setup' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    values: dict[str, Any] = {}
    tree = ast.parse(
        version_file.read_text(encoding="utf-8"), filename=str(version_file)
    )
    for node in tree.body:
        if (
            isinstance(node, ast.Assign)
            and len(node.targets) == 1
            and isinstance(node.targets[0], ast.Name)
        ):
            try:
                values[node.targets[0].id] = ast.literal_eval(node.value)
            except ValueError:
                pass

    major = values.get("major")
    minor = values.get("minor")
    patch = values.get("patch", 0)
    status = values.get("status", "stable")
    module_config = values.get("module_config", "")
    if not isinstance(major, int) or not isinstance(minor, int):
        print(
            f"{Style.error('Error:')} Could not parse major/minor version from {version_file}.",
            file=sys.stderr,
        )
        sys.exit(1)

    version_number = f"{major}.{minor}.{patch}" if patch else f"{major}.{minor}"
    module_suffix = f".{module_config}" if module_config else ""
    if ".mono" not in module_suffix.split("."):
        module_suffix = f"{module_suffix}.mono"
    return f"{version_number}.{status}{module_suffix}"


def default_export_templates_dir(
    version: str, *, host_platform: str | None = None
) -> Path:
    """Return Godot's default user export_templates/<version> directory for the host OS."""
    host = host_platform or sys.platform
    if host == "linux":
        data_home = os.environ.get("XDG_DATA_HOME")
        base = Path(data_home) if data_home else Path.home() / ".local" / "share"
        return base / "godot" / "export_templates" / version
    if host == "win32":
        appdata = os.environ.get("APPDATA")
        base = Path(appdata) if appdata else Path.home() / "AppData" / "Roaming"
        return base / "Godot" / "export_templates" / version
    if host == "darwin":
        return (
            Path.home()
            / "Library"
            / "Application Support"
            / "Godot"
            / "export_templates"
            / version
        )
    print(
        f"{Style.error('Error:')} Unsupported host platform for export templates dir: {host}. "
        "Use --install-dir to specify a path.",
        file=sys.stderr,
    )
    sys.exit(1)


def _resolve_template_kinds(template_target: str) -> tuple[str, ...]:
    if template_target == "all":
        return ("debug", "release")
    if template_target in ("debug", "release"):
        return (template_target,)
    raise ValueError(f"Unsupported template target: {template_target}")


def _package_macos_template(
    target: Path,
    platform: PlatformConfig,
    kinds: tuple[str, ...],
    dest_zip: Path,
    *,
    arch: str = DEFAULT_ARCH,
) -> Path:
    """Bundle compiled macOS template binaries into Godot's macos.zip format."""
    template_app = target / "misc" / "dist" / "macos_template.app"
    if not template_app.is_dir():
        print(
            f"{Style.error('Error:')} macOS template skeleton not found at {template_app}",
            file=sys.stderr,
        )
        sys.exit(1)

    binaries: list[tuple[str, Path]] = []
    for kind in ("debug", "release"):
        candidate = target / platform.template_binary(kind, arch)
        if candidate.is_file():
            binaries.append((f"godot_macos_{kind}.{arch}", candidate))
        elif kind in kinds:
            print(
                f"{Style.error('Error:')} template binary not found at {candidate}",
                file=sys.stderr,
            )
            sys.exit(1)

    dest_zip.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(dest_zip, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for path in sorted(template_app.rglob("*")):
            if path.is_dir():
                continue
            rel = Path("macos_template.app") / path.relative_to(template_app)
            zf.write(path, arcname=rel.as_posix())

        for bin_name, bin_path in binaries:
            arcname = f"macos_template.app/Contents/MacOS/{bin_name}"
            info = zipfile.ZipInfo(arcname)
            info.external_attr = (stat.S_IFREG | 0o755) << 16
            zf.writestr(info, bin_path.read_bytes(), compress_type=zipfile.ZIP_DEFLATED)

    return dest_zip


def _expects_windows_console_wrapper(
    platform: PlatformConfig, scons_args: Sequence[str] = ()
) -> bool:
    """Return True when Godot's Windows build will emit a companion .console.exe wrapper.

    In Godot's platform/windows/SCsub, the console wrapper is built whenever
    ``windows_subsystem`` is ``gui`` (the default) and omitted when set to ``console``.
    """
    if platform.scons_platform != "windows":
        return False
    subsystem = "gui"
    for arg in scons_args:
        key, sep, value = arg.partition("=")
        if sep and key == "windows_subsystem":
            subsystem = value.strip().lower()
    return subsystem == "gui"


def install_export_templates(
    target: Path,
    platform: PlatformConfig,
    kinds: tuple[str, ...],
    dest_dir: Path,
    *,
    arch: str = DEFAULT_ARCH,
    require_console: bool = False,
) -> list[Path]:
    """Copy or package compiled export templates into `dest_dir`."""
    dest_dir.mkdir(parents=True, exist_ok=True)
    installed: list[Path] = []

    if platform.scons_platform == "macos":
        zip_path = _package_macos_template(
            target, platform, kinds, dest_dir / "macos.zip", arch=arch
        )
        print(f"  {Style.info('Installed:')} {zip_path}")
        return [zip_path]

    for kind in kinds:
        src = target / platform.template_binary(kind, arch)
        if not src.is_file():
            print(
                f"{Style.error('Error:')} template binary not found at {src}",
                file=sys.stderr,
            )
            sys.exit(1)

        dst = dest_dir / platform.installed_template_name(kind, arch)
        shutil.copy2(src, dst)
        if platform.scons_platform == "linuxbsd":
            dst.chmod(dst.stat().st_mode | 0o111)
        print(f"  {Style.info('Installed:')} {dst}")
        installed.append(dst)

        if platform.scons_platform == "windows":
            console_src = target / platform.template_binary(kind, arch, console=True)
            if console_src.is_file():
                console_dst = dest_dir / platform.installed_template_name(
                    kind, arch, console=True
                )
                shutil.copy2(console_src, console_dst)
                print(f"  {Style.info('Installed:')} {console_dst}")
                installed.append(console_dst)
            elif require_console:
                print(
                    f"{Style.error('Error:')} console wrapper binary not found at {console_src}",
                    file=sys.stderr,
                )
                sys.exit(1)

    return installed


def _accesskit_dir(target: Path) -> Path:
    """Return the AccessKit install directory matching misc/scripts/install_accesskit.py."""
    local_appdata = os.environ.get("LOCALAPPDATA")
    if local_appdata and not os.environ.get("MSYSTEM"):
        return Path(local_appdata) / "Godot" / "build_deps" / "accesskit"
    return target / "bin" / "build_deps" / "accesskit"


def _expected_accesskit_version(installer: Path) -> str | None:
    """Extract ac_version from misc/scripts/install_accesskit.py if present."""
    match = re.search(
        r"""^\s*ac_version\s*=\s*["']([^"']+)["']""",
        installer.read_text(encoding="utf-8"),
        re.MULTILINE,
    )
    return match.group(1) if match else None


def ensure_accesskit(target: Path) -> bool:
    """Install AccessKit build dependencies when missing or outdated.

    Returns True if AccessKit is ready, or False if unavailable/failed
    (non-fatal so offline builds can still succeed with Godot's fallback).
    """
    installer = target / "misc" / "scripts" / "install_accesskit.py"
    if not installer.is_file():
        return False

    version_file = _accesskit_dir(target) / "version"
    expected = _expected_accesskit_version(installer)
    if version_file.is_file():
        installed = version_file.read_text(encoding="utf-8").strip()
        if expected is None or installed == expected:
            return True

    result = run(
        [sys.executable, str(installer)],
        cwd=target,
        desc="Installing AccessKit build dependencies",
        check=False,
    )
    if result.returncode != 0:
        print(
            f"  {Style.warn('Warning:')} Failed to install AccessKit "
            f"(exit {result.returncode}); continuing without screen reader support.",
            file=sys.stderr,
        )
        return False
    return True


def compile_templates(
    target: Path,
    platform: PlatformConfig,
    jobs: int | None,
    *,
    template_target: str = "all",
    arch: str = DEFAULT_ARCH,
    install_dir: Path | None = None,
    install: bool = True,
    scons_args: Sequence[str] = (),
) -> list[Path]:
    """Compile Godot custom export templates with Mono + Voxel support."""
    _ensure_godot_source_tree(target)
    ensure_accesskit(target)
    kinds = _resolve_template_kinds(template_target)
    expect_console = _expects_windows_console_wrapper(platform, scons_args)
    produced: list[Path] = []

    for kind in kinds:
        scons_target = f"template_{kind}"
        scons_cmd: list[str] = [
            "scons",
            f"platform={platform.scons_platform}",
            f"target={scons_target}",
            f"arch={arch}",
            "module_mono_enabled=yes",
        ]
        if jobs is not None:
            scons_cmd.append(f"--jobs={jobs}")
        scons_cmd.extend(scons_args)
        run(
            scons_cmd,
            cwd=target,
            desc=f"Compiling Godot {scons_target} ({platform.scons_platform}/{arch})",
        )

        template_bin = target / platform.template_binary(kind, arch)
        if not template_bin.exists():
            print(
                f"\n{Style.error('Error:')} template binary not found at {template_bin}",
                file=sys.stderr,
            )
            sys.exit(1)
        produced.append(template_bin)

        if expect_console:
            console_bin = target / platform.template_binary(kind, arch, console=True)
            if not console_bin.exists():
                print(
                    f"\n{Style.error('Error:')} console wrapper binary not found at {console_bin}",
                    file=sys.stderr,
                )
                sys.exit(1)
            produced.append(console_bin)

    if not install:
        return produced

    dest_dir = install_dir or default_export_templates_dir(
        read_godot_template_version(target)
    )
    return install_export_templates(
        target,
        platform,
        kinds,
        dest_dir,
        arch=arch,
        require_console=expect_console,
    )


def compile_godot(
    target: Path,
    platform: PlatformConfig,
    jobs: int | None,
    *,
    scons_args: Sequence[str] = (),
) -> None:
    """Compile Godot with Mono support from the source in `target`.

    Build the editor, generate Mono glue, then publish the C# bindings.
    """
    _ensure_godot_source_tree(target)
    ensure_accesskit(target)

    # ---- scons: editor ----
    scons_cmd: list[str] = [
        "scons",
        f"platform={platform.scons_platform}",
        "module_mono_enabled=yes",
        "compiledb=yes",
    ]
    if jobs is not None:
        scons_cmd.append(f"--jobs={jobs}")
    scons_cmd.extend(scons_args)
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

    build_assemblies(target, platform)


def build_assemblies(target: Path, platform: PlatformConfig) -> None:
    """Publish the native editor's C# bindings to this checkout's NuGet feed."""
    feed = NUGET_DIR / "engine"
    feed.mkdir(parents=True, exist_ok=True)
    run(
        [
            sys.executable,
            "modules/mono/build_scripts/build_assemblies.py",
            "--godot-output-dir",
            "./bin",
            "--push-nupkgs-local",
            str(feed),
            f"--godot-platform={platform.godot_platform_arg}",
        ],
        cwd=target,
        # Upstream clears entries for package versions it replaces. Restrict that
        # operation to our project, even when --path points outside the repo.
        env={**os.environ, "NUGET_PACKAGES": str(NUGET_DIR / "packages")},
        desc="Building local GodotSharp assemblies with voxel bindings",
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


def run_editor(
    target: Path, platform: PlatformConfig, *, import_only: bool = False
) -> None:
    """Launch the GUI, or wait for a headless project import."""
    editor_bin = target / platform.editor_binary
    if not editor_bin.exists():
        print(
            f"{Style.error('Error:')} editor binary not found at {editor_bin}. "
            f"Run 'setup' or 'compile' first.",
            file=sys.stderr,
        )
        sys.exit(1)

    cmd = [str(editor_bin.absolute()), "--path", str(PROJECT_ROOT)]
    if import_only:
        # The Chinese editor title bar in Godot 4.8 can alternate between two
        # widths indefinitely with the headless display driver. Limit this
        # language override to the temporary import process only.
        run([*cmd, "--headless", "--language", "en", "--import"], cwd=PROJECT_ROOT)
        return
    cmd.append("--editor")
    print(f"  Launching {' '.join(cmd)} ...")
    subprocess.Popen(
        cmd,
        start_new_session=True,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )


# ---------------------------------------------------------------------------
# Test (gdUnit4)
# ---------------------------------------------------------------------------

DEFAULT_GDUNIT_PATHS = ("tests/gdunit", "tests/ChunkTest.cs")
DEFAULT_TEST_WORLD_JSON = '{"WorldName":"Test","Seed":2111255746}\n'
GDUNIT_CMD_TOOL = "res://addons/gdUnit4/bin/GdUnitCmdTool.gd"
# Loading all ~470 suites in one Godot process grows memory until the OS OOM-kills
# it. Default directory runs are split into sequential batches so each process exits
# and releases its heap before the next starts. GDScript suites spawn full 3D worlds
# and are always isolated one suite per process; C# suites that launch child Godot
# worlds through ProcessTestHelper are isolated too. Lightweight C# suites may share
# a process up to DEFAULT_GDUNIT_BATCH_SIZE.
DEFAULT_GDUNIT_BATCH_SIZE = 8


def _is_gdunit_test_file(path: Path) -> bool:
    """Return True for GDScript/C# gdUnit4 suites and False for helper scripts."""
    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return False
    if path.suffix == ".gd":
        return re.search(r"(?m)^\s*extends\s+GdUnitTestSuite\b", text) is not None
    if path.suffix == ".cs":
        return "[TestSuite]" in text
    return False


def discover_gdunit_test_files(
    test_paths: list[str] | tuple[str, ...],
    project_root: Path = PROJECT_ROOT,
) -> list[str]:
    """Expand directories to concrete gdUnit4 suite paths, skipping helper files."""
    discovered: list[str] = []
    seen: set[str] = set()
    root = Path(project_root).resolve()
    for raw in test_paths:
        raw_path = Path(raw)
        path = raw_path if raw_path.is_absolute() else Path(project_root) / raw_path
        if not path.is_dir():
            # Explicit files are passed through unchanged (preserves legacy behavior
            # and lets callers target a suite path that has not been generated yet).
            key = raw_path.as_posix()
            if key not in seen:
                seen.add(key)
                discovered.append(key)
            continue
        for candidate in sorted(path.rglob("*")):
            if not candidate.is_file() or candidate.suffix not in (".gd", ".cs"):
                continue
            if not _is_gdunit_test_file(candidate):
                continue
            try:
                key = candidate.resolve().relative_to(root).as_posix()
            except ValueError:
                key = candidate.as_posix()
            if key not in seen:
                seen.add(key)
                discovered.append(key)
    return sorted(discovered, key=lambda p: (not p.lower().endswith(".cs"), p))


def _cs_suite_spawns_child_processes(path: Path) -> bool:
    """True for C# suites that launch child Godot world processes (2-2.5GB each)."""
    if path.suffix.lower() != ".cs":
        return False
    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return False
    return "ProcessTestHelper" in text


def plan_gdunit_batches(
    test_paths: list[str] | tuple[str, ...],
    batch_size: int = DEFAULT_GDUNIT_BATCH_SIZE,
    project_root: Path = PROJECT_ROOT,
) -> list[list[str]]:
    """Split test paths into sequential gdUnit4 process batches.

    GDScript suites always get their own process because a single 3D world suite can
    retain a large heap; C# suites that spawn child Godot worlds via ProcessTestHelper
    (2-2.5GB each) are also isolated alone. Other lightweight C# suites are grouped up
    to ``batch_size`` per process. Batches are executed one at a time (concurrency 1),
    never concurrently. ``batch_size <= 0`` opts into the legacy single-process run.
    """
    paths = [str(path) for path in test_paths]
    if not paths:
        return []
    if batch_size <= 0:
        return [paths]
    expanded = discover_gdunit_test_files(paths, project_root=project_root)
    if not expanded:
        return [paths]
    batches: list[list[str]] = []
    cs_batch: list[str] = []

    def flush_cs_batch() -> None:
        if cs_batch:
            batches.append(list(cs_batch))
            cs_batch.clear()

    for path in expanded:
        if path.lower().endswith(".cs"):
            cs_path = Path(path)
            if not cs_path.is_absolute():
                cs_path = Path(project_root) / cs_path
            if _cs_suite_spawns_child_processes(cs_path):
                flush_cs_batch()
                batches.append([path])
                continue
            cs_batch.append(path)
            if len(cs_batch) >= batch_size:
                flush_cs_batch()
        else:
            flush_cs_batch()
            batches.append([path])
    flush_cs_batch()
    return batches


def build_isolated_user_env(
    temp_root: Path,
    platform_name: str,
    editor_bin: Path,
    base_env: dict[str, str] | None = None,
) -> tuple[dict[str, str], Path]:
    """Create a cross-platform isolated Godot user-data env and seeded Test.wld."""
    env = dict(os.environ if base_env is None else base_env)
    env["GODOT_BIN"] = str(editor_bin.resolve())
    env.setdefault("DOTNET_ROLL_FORWARD", "Major")

    if platform_name == "windows":
        env["APPDATA"] = str(temp_root)
        userdata = temp_root / "Godot" / "app_userdata" / "Terraria3D"
    elif platform_name == "macos":
        env["HOME"] = str(temp_root)
        userdata = (
            temp_root
            / "Library"
            / "Application Support"
            / "Godot"
            / "app_userdata"
            / "Terraria3D"
        )
    else:
        env["XDG_DATA_HOME"] = str(temp_root)
        userdata = temp_root / "godot" / "app_userdata" / "Terraria3D"

    worlds_dir = userdata / "Worlds"
    worlds_dir.mkdir(parents=True, exist_ok=True)
    (worlds_dir / "Test.wld").write_text(DEFAULT_TEST_WORLD_JSON, encoding="utf-8")
    return env, userdata


def build_gdunit_command(
    editor_bin: Path,
    test_paths: list[str],
    *,
    headless: bool = True,
    fail_fast: bool = False,
    project_root: Path = PROJECT_ROOT,
) -> list[str]:
    """Build the cross-platform gdUnit4 CLI command."""
    cmd = [str(editor_bin.resolve())]
    if headless:
        cmd.append("--headless")
    cmd.extend(["--max-fps", "60", "--path", str(project_root), "-s", GDUNIT_CMD_TOOL])
    for path in test_paths:
        cmd.extend(["-a", path])
    if not fail_fast:
        cmd.append("-c")
    if headless:
        cmd.append("--ignoreHeadlessMode")
    return cmd


def gdunit_exit_code(code: int, output: str) -> int:
    """A successful gdUnit summary can precede native teardown failures."""
    markers = (
        "handle_crash:",
        "Leaked unsafe reference",
        "ObjectDB instances were leaked",
        "Handle is not initialized.",
        "were leaked at exit",
    )
    return code or int(any(marker in output for marker in markers))


def run_gdunit_tests(
    target: Path,
    platform: PlatformConfig,
    test_paths: list[str] | None = None,
    *,
    headless: bool = True,
    build: bool = True,
    run_python: bool = True,
    fail_fast: bool = False,
    timeout: int = 900,
    batch_size: int = DEFAULT_GDUNIT_BATCH_SIZE,
) -> None:
    """Build C# (optional), run Python unit tests (optional), and run gdUnit4 suites."""
    env_bin = os.environ.get("GODOT_BIN")
    editor_bin = Path(env_bin) if env_bin else (target / platform.editor_binary)
    if not editor_bin.exists():
        print(
            f"{Style.error('Error:')} editor binary not found at {editor_bin}. "
            f"Run 'setup' or 'compile' first (or set GODOT_BIN).",
            file=sys.stderr,
        )
        sys.exit(1)

    if run_python:
        run(
            [
                sys.executable,
                "-m",
                "unittest",
                "discover",
                "-s",
                "tests",
                "-p",
                "test_*.py",
            ],
            cwd=PROJECT_ROOT,
        )

    if build:
        check_dependency(
            "dotnet", "Install .NET SDK: https://dotnet.microsoft.com/download"
        )
        run(["dotnet", "build", "--nologo"], cwd=PROJECT_ROOT)

    paths = test_paths if test_paths else list(DEFAULT_GDUNIT_PATHS)
    batches = plan_gdunit_batches(paths, batch_size=batch_size)

    with tempfile.TemporaryDirectory(prefix="terraria3d_gdunit_") as tmp:
        failures: list[int] = []
        for index, batch in enumerate(batches, start=1):
            batch_tmp = Path(tmp) / f"batch_{index:03d}"
            env, _ = build_isolated_user_env(
                batch_tmp, platform.scons_platform, editor_bin
            )
            cmd = build_gdunit_command(
                editor_bin,
                batch,
                headless=headless,
                fail_fast=fail_fast,
            )
            batch_timeout = timeout
            if not headless and sys.platform.startswith("linux"):
                cmd = [
                    sys.executable,
                    str(PROJECT_ROOT / "scripts/godot_offscreen.py"),
                    "--gdunit",
                    "--timeout",
                    str(timeout),
                    "--data-home",
                    str(batch_tmp),
                    *cmd,
                ]
                batch_timeout += 35  # Allow virtual display startup and teardown.
            if len(batches) > 1:
                print(
                    f"  Running gdUnit4 batch {index}/{len(batches)} "
                    f"({len(batch)} suites) ...",
                    flush=True,
                )
            else:
                print(f"  Running gdUnit4 ({', '.join(batch)}) ...", flush=True)
            try:
                proc = subprocess.run(
                    cmd,
                    cwd=PROJECT_ROOT,
                    env=env,
                    timeout=batch_timeout,
                    stdout=subprocess.PIPE,
                    stderr=subprocess.STDOUT,
                    check=False,
                )
            except subprocess.TimeoutExpired as exc:
                raw = exc.stdout or b""
                output = raw.decode(errors="replace") if isinstance(raw, bytes) else raw
                print(output, flush=True)
                print(
                    f"{Style.error('Error:')} gdUnit4 batch {index} timed out "
                    f"after {batch_timeout}s.",
                    file=sys.stderr,
                )
                failures.append(124)
                if fail_fast:
                    sys.exit(124)
                continue
            output = proc.stdout.decode(errors="replace")
            print(output, end="" if output.endswith("\n") else "\n", flush=True)
            code = gdunit_exit_code(proc.returncode, output)
            if code:
                failures.append(code)
                if fail_fast:
                    sys.exit(code)
        if failures:
            print(
                f"{Style.error('Error:')} {len(failures)} gdUnit4 batch(es) failed: "
                f"{failures}",
                file=sys.stderr,
            )
            sys.exit(failures[0] or 1)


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
        choices=[
            "setup",
            "sync",
            "update",
            "compile",
            "templates",
            "import",
            "run",
            "test",
            "clean",
            "lock",
        ],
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
        "--arch",
        default=DEFAULT_ARCH,
        help=f"Target CPU architecture for export templates (default: {DEFAULT_ARCH})",
    )
    parser.add_argument(
        "--template-target",
        default="all",
        choices=VALID_TEMPLATE_TARGETS,
        help="Which export templates to build: debug, release, or all (default: all)",
    )
    parser.add_argument(
        "--install-dir",
        default=None,
        help="Override destination directory when installing export templates",
    )
    parser.add_argument(
        "--no-install",
        action="store_true",
        default=False,
        help="Compile export templates into bin/ without installing them",
    )
    parser.add_argument(
        "--scons-arg",
        action="append",
        default=[],
        metavar="ARG",
        help=(
            "Extra argument passed through to scons (repeatable; e.g. "
            "--scons-arg use_llvm=yes --scons-arg d3d12=no)"
        ),
    )
    parser.add_argument(
        "--jobs",
        type=int,
        default=None,
        help="Number of parallel compile jobs (default: auto-detect)",
    )
    parser.add_argument(
        "--godot-ref",
        "--ref",
        default="HEAD",
        help="Godot tag, branch or commit for update (default: HEAD)",
    )
    parser.add_argument(
        "--voxel-ref",
        default="HEAD",
        help="Voxel tag, branch or commit for update (default: HEAD)",
    )
    parser.add_argument(
        "--test-path",
        action="append",
        default=None,
        help="gdUnit4 test file or directory to run (repeatable; default: tests/gdunit + tests/ChunkTest.cs)",
    )
    parser.add_argument(
        "--headed",
        action="store_true",
        default=False,
        help="Render gdUnit4 with a window (isolated Xvfb + Openbox on Linux)",
    )
    parser.add_argument(
        "--no-build",
        action="store_true",
        default=False,
        help="Skip 'dotnet build --nologo' before running gdUnit4 tests",
    )
    parser.add_argument(
        "--no-python",
        action="store_true",
        default=False,
        help="Skip Python unit tests before running gdUnit4 tests",
    )
    parser.add_argument(
        "--fail-fast",
        action="store_true",
        default=False,
        help="Stop gdUnit4 on the first test failure",
    )
    parser.add_argument(
        "--timeout",
        type=int,
        default=900,
        help="Timeout in seconds per gdUnit4 batch (default: 900)",
    )
    parser.add_argument(
        "--batch-size",
        type=int,
        default=DEFAULT_GDUNIT_BATCH_SIZE,
        help=(
            "Maximum lightweight C# suites per sequential Godot process; GDScript "
            "suites and C# suites using ProcessTestHelper always run one per process "
            f"(default: {DEFAULT_GDUNIT_BATCH_SIZE}; use 0 to disable batching/isolation)"
        ),
    )
    parser.add_argument(
        "--no-batch",
        action="store_true",
        default=False,
        help="Run all selected suites in one Godot process (legacy high-memory mode)",
    )
    return parser


def main() -> None:
    args = build_parser().parse_args()

    target = Path(args.path).resolve()
    lock_path = Path(args.lock_file).resolve()
    platform_str: str = args.platform or detect_platform()
    platform = get_platform_config(platform_str)

    print(f"  Platform: {Style.warn(platform_str)} ")

    command: str = args.command
    if command in ("run", "import"):
        run_editor(target, platform, import_only=command == "import")
        if command == "run":
            update_vscode_settings(str((target / platform.editor_binary).resolve()))
        return

    if command == "test":
        run_gdunit_tests(
            target,
            platform,
            args.test_path,
            headless=not args.headed,
            build=not args.no_build,
            run_python=not args.no_python,
            fail_fast=args.fail_fast,
            timeout=args.timeout,
            batch_size=0 if args.no_batch else args.batch_size,
        )
        print(f"\n{Style.success('Done.')} ({command})")
        return

    if command == "templates":
        check_dependency("scons", "Install scons: pip install scons")
        if not target.exists():
            print(
                f"{Style.error('Error:')} {target} does not exist. Run 'setup' first.",
                file=sys.stderr,
            )
            sys.exit(1)
        install_dir = Path(args.install_dir).resolve() if args.install_dir else None
        compile_templates(
            target,
            platform,
            args.jobs,
            template_target=args.template_target,
            arch=args.arch,
            install_dir=install_dir,
            install=not args.no_install,
            scons_args=args.scons_arg,
        )
        print(f"\n{Style.success('Done.')} ({command})")
        return

    check_dependency("git", "Install git: sudo pacman -S git")

    if command == "lock":
        write_lock_from_repos(target, lock_path)
        print(f"\n{Style.success('Done.')} (lock)")
        return

    # Remaining commands need the full toolchain
    check_dependency("scons", "Install scons: pip install scons")
    check_dependency(
        "dotnet", "Install .NET SDK: https://dotnet.microsoft.com/download"
    )

    if command in ("setup", "sync", "update"):
        lock = load_lock(lock_path)
        if command == "update":
            prepare_sources(
                target, lock, godot_ref=args.godot_ref, voxel_ref=args.voxel_ref
            )
        else:
            prepare_sources(target, lock)
        compile_godot(target, platform, args.jobs, scons_args=args.scons_arg)
        if command == "update":
            write_lock_from_repos(target, lock_path)

    elif command == "compile":
        if not target.exists():
            print(
                f"{Style.error('Error:')} {target} does not exist. Run 'setup' first.",
                file=sys.stderr,
            )
            sys.exit(1)
        compile_godot(target, platform, args.jobs, scons_args=args.scons_arg)

    elif command == "clean":
        clean_build(target)

    # Update VSCode settings after commands that produce/verify the binary
    if command in ("setup", "sync", "update", "compile"):
        editor_bin_abs = str((target / platform.editor_binary).resolve())
        update_vscode_settings(editor_bin_abs)

    print(f"\n{Style.success('Done.')} ({command})")


if __name__ == "__main__":
    main()
