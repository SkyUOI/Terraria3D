#!/usr/bin/env python3
"""Standardized git worktree manager for Terraria3D multi-agent development.

Shares heavy read-only dependencies (specified_godot, vanilla-source,
vanilla-resource, .venv, .nuget/engine) via symlinks while keeping .godot/
(especially .godot/mono/, .godot/editor/, .godot/continuation/), reports/, and
.agent/ strictly isolated per worktree.
"""

from __future__ import annotations

import argparse
import os
import re
import shutil
import subprocess
import sys
from pathlib import Path

READONLY_LINKS: tuple[str, ...] = (
    "specified_godot",
    "vanilla-source",
    "vanilla-resource",
    ".venv",
)

TASK_ID_RE = re.compile(r"^[A-Za-z0-9][A-Za-z0-9_-]*$")
SLUG_RE = re.compile(r"^[a-z0-9][a-z0-9-]*$")
EDITOR_CANDIDATES: tuple[str, ...] = (
    "bin/godot.linuxbsd.editor.x86_64.mono",
    "bin/godot.windows.editor.x86_64.mono.exe",
    "bin/godot.macos.editor.x86_64.mono",
)
UNTRACKED_DEP_NAMES: frozenset[str] = frozenset(
    {"specified_godot", ".nuget", ".venv", "vanilla-source", "vanilla-resource"}
)


class WorktreeError(RuntimeError):
    """Raised for invalid arguments or unsafe worktree operations."""


def _run_git(
    args: list[str], *, cwd: Path, check: bool = True
) -> subprocess.CompletedProcess[str]:
    result = subprocess.run(
        ["git", *args],
        cwd=cwd,
        text=True,
        capture_output=True,
        check=False,
    )
    if check and result.returncode != 0:
        detail = (result.stderr or result.stdout).strip()
        raise WorktreeError(f"git {' '.join(args)} failed: {detail}")
    return result


def resolve_main_repo(start: Path | None = None) -> Path:
    """Resolve the primary (non-linked) repository root."""
    probe = (start or Path.cwd()).resolve()
    res = _run_git(["rev-parse", "--git-common-dir"], cwd=probe)
    common_dir = Path(res.stdout.strip())
    if not common_dir.is_absolute():
        common_dir = (probe / common_dir).resolve()
    else:
        common_dir = common_dir.resolve()
    if common_dir.name == ".git":
        return common_dir.parent
    return probe


def parse_worktree_list(main_repo: Path) -> list[dict[str, str]]:
    """Parse `git worktree list --porcelain` into dicts."""
    res = _run_git(["worktree", "list", "--porcelain"], cwd=main_repo)
    entries: list[dict[str, str]] = []
    current: dict[str, str] = {}
    for raw in res.stdout.splitlines():
        line = raw.strip()
        if not line:
            if current:
                entries.append(current)
                current = {}
            continue
        if " " in line:
            key, value = line.split(" ", 1)
            current[key] = value
        else:
            current[line] = "true"
    if current:
        entries.append(current)
    return entries


def _try_reflink_copy(src: Path, dst: Path) -> bool:
    """Try zero-cost CoW copy via `cp -a --reflink=always`. Returns True on success."""
    if shutil.which("cp") is None:
        return False
    res = subprocess.run(
        ["cp", "-a", "--reflink=always", str(src), str(dst)],
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
        check=False,
    )
    if res.returncode == 0:
        return True
    if dst.exists():
        shutil.rmtree(dst, ignore_errors=True)
    return False


def _ensure_symlink(src: Path, dst: Path) -> None:
    if dst.is_symlink() or dst.exists():
        if dst.is_symlink() and dst.resolve() == src.resolve():
            return
        raise WorktreeError(f"Refusing to overwrite existing path: {dst}")
    os.symlink(src, dst)


def _branch_for_task(task_id: str, slug: str | None) -> str:
    base = f"wt/{task_id.lower()}"
    if not slug:
        return base
    norm = re.sub(r"[^a-z0-9-]+", "-", slug.lower()).strip("-")
    if not norm or not SLUG_RE.match(norm):
        raise WorktreeError(
            f"Invalid slug '{slug}'. Use lowercase letters, digits, hyphens."
        )
    return f"{base}-{norm}"


def _default_worktree_root(main_repo: Path) -> Path:
    return main_repo.parent / f"{main_repo.name}-wt"


def _is_inside(child: Path, parent: Path) -> bool:
    try:
        child.resolve().relative_to(parent.resolve())
        return True
    except ValueError:
        return False


def _find_editor_binary(specified_godot_dir: Path) -> Path | None:
    for rel in EDITOR_CANDIDATES:
        candidate = specified_godot_dir / rel
        if candidate.exists():
            return candidate
    return None


def inspect_worktree(wt_path: Path, main_repo: Path) -> tuple[list[str], list[str]]:
    """Inspect a worktree and return (errors, warnings)."""
    errors: list[str] = []
    warnings: list[str] = []
    wt = wt_path.resolve()
    main = main_repo.resolve()
    is_main = wt == main

    if not wt.exists():
        return ([f"Worktree path does not exist: {wt}"], warnings)

    if is_main:
        warnings.append(
            "This is the main integration repo; avoid doing feature edits directly here."
        )

    godot_dir = wt / ".godot"
    if godot_dir.is_symlink():
        errors.append(
            f"{godot_dir} is a symlink! Never symlink .godot/ — .godot/mono/ must be isolated per worktree."
        )
    elif not godot_dir.exists() and not is_main:
        warnings.append(
            f"{godot_dir} does not exist yet (created on first build/import)."
        )

    engine_dir = wt / "specified_godot"
    if (main / "specified_godot").exists():
        if not engine_dir.exists():
            errors.append(f"Missing specified_godot at {engine_dir}")
        elif _find_editor_binary(engine_dir) is None:
            errors.append(
                f"No compiled Godot editor binary found under {engine_dir / 'bin'}"
            )

    nuget_dir = wt / ".nuget"
    if (main / ".nuget").exists():
        if not is_main and nuget_dir.is_symlink():
            warnings.append(
                f"{nuget_dir} is a full symlink; prefer isolated .nuget/ with symlinked engine/ and packages/."
            )
        for sub in ("engine", "packages"):
            sub_path = nuget_dir / sub
            if (main / ".nuget" / sub).exists() and not sub_path.exists():
                errors.append(f"Missing .nuget/{sub} at {sub_path}")

    for name in ("vanilla-source", "vanilla-resource", ".venv"):
        if (main / name).exists():
            target = wt / name
            if target.is_symlink() and not target.exists():
                errors.append(f"Broken symlink: {target}")
            elif not target.exists():
                warnings.append(f"Missing optional shared directory/link: {target}")

    st = _run_git(["status", "--porcelain"], cwd=wt, check=False)
    if st.returncode == 0:
        for line in st.stdout.splitlines():
            if line.startswith("?? "):
                name = line[3:].strip().rstrip("/")
                if name in UNTRACKED_DEP_NAMES:
                    errors.append(
                        f"Untracked dependency symlink/dir '{name}' in git status (check .gitignore)."
                    )

    if not is_main and not (wt / ".godot" / "imported").exists():
        warnings.append(
            ".godot/imported is absent; run `python specified_godot.py import` before running asset/scene tests."
        )

    return errors, warnings


def cmd_create(args: argparse.Namespace) -> int:
    main_repo = resolve_main_repo()
    task_id = args.task_id.strip()
    if not TASK_ID_RE.match(task_id):
        raise WorktreeError(
            f"Invalid task_id '{task_id}'. Use letters, digits, hyphens, or underscores."
        )

    root = (
        Path(args.root).expanduser().resolve()
        if args.root
        else _default_worktree_root(main_repo)
    )
    wt_path = (root / task_id).resolve()
    if _is_inside(wt_path, main_repo):
        raise WorktreeError(
            f"Refusing to create worktree inside the main repository ({main_repo}): {wt_path}"
        )
    if wt_path.exists():
        raise WorktreeError(f"Target worktree path already exists: {wt_path}")

    branch = _branch_for_task(task_id, args.slug)
    root.mkdir(parents=True, exist_ok=True)
    _run_git(["worktree", "add", "-b", branch, str(wt_path), args.base], cwd=main_repo)
    print(f"Created worktree: {wt_path} (branch {branch}, base {args.base})")

    for name in READONLY_LINKS:
        src = main_repo / name
        if src.exists():
            _ensure_symlink(src, wt_path / name)
            print(f"  linked  {name} -> {src}")

    main_nuget = main_repo / ".nuget"
    if main_nuget.exists():
        wt_nuget = wt_path / ".nuget"
        wt_nuget.mkdir(parents=True, exist_ok=True)
        if (main_nuget / "engine").exists():
            _ensure_symlink(main_nuget / "engine", wt_nuget / "engine")
            print(f"  linked  .nuget/engine -> {main_nuget / 'engine'}")
        src_pkgs = main_nuget / "packages"
        dst_pkgs = wt_nuget / "packages"
        if src_pkgs.exists():
            mode = args.nuget_packages_mode
            if mode == "symlink":
                _ensure_symlink(src_pkgs, dst_pkgs)
                print(f"  linked  .nuget/packages -> {src_pkgs}")
            elif mode == "copy":
                shutil.copytree(src_pkgs, dst_pkgs, symlinks=True)
                print("  copied  .nuget/packages")
            else:  # auto
                if _try_reflink_copy(src_pkgs, dst_pkgs):
                    print("  reflink .nuget/packages (CoW isolated)")
                else:
                    _ensure_symlink(src_pkgs, dst_pkgs)
                    print(
                        f"  linked  .nuget/packages -> {src_pkgs} "
                        "(tip: pass --no-restore on dotnet build if running concurrently)"
                    )

    wt_godot = wt_path / ".godot"
    wt_godot.mkdir(parents=True, exist_ok=True)
    src_imp = main_repo / ".godot" / "imported"
    dst_imp = wt_godot / "imported"
    if src_imp.exists():
        imp_mode = args.imported_mode
        if imp_mode == "skip":
            print(
                "  skipped .godot/imported (run `python specified_godot.py import` if needed)"
            )
        elif imp_mode == "symlink":
            _ensure_symlink(src_imp, dst_imp)
            print(
                f"  WARN linked .godot/imported -> {src_imp} "
                "(remove link & run import before modifying any textures/audio/models!)"
            )
        elif imp_mode == "copy":
            shutil.copytree(src_imp, dst_imp, symlinks=True)
            print("  copied  .godot/imported")
        else:  # auto
            if _try_reflink_copy(src_imp, dst_imp):
                print("  reflink .godot/imported (CoW isolated)")
            else:
                print(
                    "  skipped .godot/imported (ext4/no reflink; run `python specified_godot.py import` if needed)"
                )

    errors, warnings = inspect_worktree(wt_path, main_repo)
    for w in warnings:
        print(f"  WARN: {w}")
    for e in errors:
        print(f"  ERROR: {e}", file=sys.stderr)

    print("\nNext steps:")
    print(f"  cd {wt_path}")
    print("  dotnet build --nologo")
    print(f"  # When done: python scripts/worktree.py remove {task_id} --delete-branch")
    return 1 if errors else 0


def cmd_list(_args: argparse.Namespace) -> int:
    main_repo = resolve_main_repo()
    entries = parse_worktree_list(main_repo)
    print(f"{'STATUS':<7} {'BRANCH':<34} {'DIRTY':<6} PATH")
    for entry in entries:
        wt = Path(entry["worktree"])
        branch = entry.get("branch", "(detached)").removeprefix("refs/heads/")
        st = _run_git(["status", "--porcelain"], cwd=wt, check=False)
        dirty = len(st.stdout.splitlines()) if st.returncode == 0 else -1
        errors, warnings = inspect_worktree(wt, main_repo)
        if errors:
            status = "ERROR"
        elif warnings:
            status = "WARN"
        else:
            status = "OK"
        print(f"{status:<7} {branch:<34} {dirty:<6} {wt}")
    return 0


def cmd_doctor(args: argparse.Namespace) -> int:
    main_repo = resolve_main_repo()
    target = (
        Path(args.path).expanduser().resolve() if args.path else Path.cwd().resolve()
    )
    errors, warnings = inspect_worktree(target, main_repo)
    print(f"Doctor report for: {target}")
    for e in errors:
        print(f"  ERROR: {e}", file=sys.stderr)
    for w in warnings:
        print(f"  WARN:  {w}")
    if not errors and not warnings:
        print("  OK: all checks passed.")
    elif not errors:
        print("  OK (with warnings).")
    return 1 if errors else 0


def _resolve_target_worktree(main_repo: Path, target: str) -> tuple[Path, str | None]:
    entries = parse_worktree_list(main_repo)
    candidate_path = Path(target).expanduser()
    resolved_direct = candidate_path.resolve() if candidate_path.exists() else None
    for entry in entries:
        wt = Path(entry["worktree"]).resolve()
        branch = entry.get("branch", "").removeprefix("refs/heads/") or None
        if resolved_direct is not None and wt == resolved_direct:
            return wt, branch
        if wt.name == target:
            return wt, branch
    raise WorktreeError(f"Worktree not found for '{target}'.")


def cmd_remove(args: argparse.Namespace) -> int:
    main_repo = resolve_main_repo()
    wt_path, branch = _resolve_target_worktree(main_repo, args.target)
    if wt_path.resolve() == main_repo.resolve():
        raise WorktreeError("Refusing to remove the main repository.")

    if not args.force:
        st = _run_git(["status", "--porcelain"], cwd=wt_path)
        if st.stdout.strip():
            raise WorktreeError(
                f"Worktree has uncommitted changes: {wt_path}\n"
                "Commit/stash them or re-run with --force."
            )

    rm_args = ["worktree", "remove"]
    if args.force:
        rm_args.append("--force")
    rm_args.append(str(wt_path))
    _run_git(rm_args, cwd=main_repo)
    _run_git(["worktree", "prune"], cwd=main_repo)
    print(f"Removed worktree: {wt_path}")

    if args.delete_branch and branch:
        del_flag = "-D" if args.force else "-d"
        _run_git(["branch", del_flag, branch], cwd=main_repo)
        print(f"Deleted branch: {branch}")
    return 0


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)

    p_create = sub.add_parser("create", help="Create a new isolated task worktree.")
    p_create.add_argument("task_id", help="Tracker task ID (e.g. COM-21).")
    p_create.add_argument(
        "--slug", help="Optional lowercase short slug for branch name."
    )
    p_create.add_argument(
        "--base", default="main", help="Git base ref (default: main)."
    )
    p_create.add_argument(
        "--root",
        help="Parent directory for worktrees (default: ../<repo>-wt).",
    )
    p_create.add_argument(
        "--nuget-packages-mode",
        choices=("auto", "symlink", "copy"),
        default="auto",
        help="How to provision .nuget/packages (default: auto).",
    )
    p_create.add_argument(
        "--imported-mode",
        choices=("auto", "copy", "symlink", "skip"),
        default="auto",
        help="How to provision .godot/imported (default: auto).",
    )
    p_create.set_defaults(func=cmd_create)

    p_list = sub.add_parser("list", help="List all worktrees with isolation health.")
    p_list.set_defaults(func=cmd_list)

    p_doctor = sub.add_parser("doctor", help="Validate worktree isolation and links.")
    p_doctor.add_argument("path", nargs="?", help="Worktree path (default: cwd).")
    p_doctor.set_defaults(func=cmd_doctor)

    p_rm = sub.add_parser(
        "remove", help="Remove a worktree and optionally delete its branch."
    )
    p_rm.add_argument("target", help="Task ID (worktree dir name) or path.")
    p_rm.add_argument(
        "--delete-branch", action="store_true", help="Also delete the branch."
    )
    p_rm.add_argument(
        "--force", action="store_true", help="Force remove dirty worktree."
    )
    p_rm.set_defaults(func=cmd_remove)

    return parser


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    try:
        return args.func(args)
    except WorktreeError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
