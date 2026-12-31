from __future__ import annotations

import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "scripts"))
import worktree  # noqa: E402


def _git(repo: Path, *args: str) -> None:
    subprocess.run(["git", *args], cwd=repo, check=True, capture_output=True, text=True)


def _make_fake_repo(base: Path) -> Path:
    repo = base / "Terraria3D"
    repo.mkdir()
    _git(repo, "init", "-b", "main")
    _git(repo, "config", "user.name", "Test")
    _git(repo, "config", "user.email", "test@example.com")
    (repo / ".gitignore").write_text(
        ".godot/\nspecified_godot\n/.nuget\n/.venv\n/vanilla-source\n/vanilla-resource\n",
        encoding="utf-8",
    )
    (repo / "README.md").write_text("hello\n", encoding="utf-8")
    _git(repo, "add", ".")
    _git(repo, "commit", "-m", "init")

    # Fake heavy local deps
    editor = repo / "specified_godot" / "bin" / "godot.linuxbsd.editor.x86_64.mono"
    editor.parent.mkdir(parents=True)
    editor.write_text("", encoding="utf-8")
    (repo / ".nuget" / "engine").mkdir(parents=True)
    (repo / ".nuget" / "packages").mkdir(parents=True)
    (repo / "vanilla-source").mkdir()
    (repo / "vanilla-resource").mkdir()
    (repo / ".venv").mkdir()
    (repo / ".godot" / "imported").mkdir(parents=True)
    return repo


class WorktreeScriptTests(unittest.TestCase):
    def test_create_doctor_list_and_remove_clean(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            repo = _make_fake_repo(base)
            wt_root = base / "Terraria3D-wt"
            old_cwd = Path.cwd()
            try:
                os.chdir(repo)
                rc = worktree.main(
                    [
                        "create",
                        "COM-21",
                        "--slug",
                        "harpy-charm",
                        "--root",
                        str(wt_root),
                    ]
                )
                self.assertEqual(rc, 0)
                wt = wt_root / "COM-21"
                self.assertTrue(wt.is_dir())
                self.assertTrue((wt / "specified_godot").is_symlink())
                self.assertTrue((wt / "vanilla-source").is_symlink())
                self.assertTrue((wt / "vanilla-resource").is_symlink())
                self.assertTrue((wt / ".venv").is_symlink())
                self.assertFalse((wt / ".godot").is_symlink())
                self.assertTrue((wt / ".godot").is_dir())
                self.assertFalse((wt / ".nuget").is_symlink())
                self.assertTrue((wt / ".nuget" / "engine").is_symlink())
                self.assertTrue((wt / ".nuget" / "packages").exists())

                self.assertEqual(worktree.main(["doctor", str(wt)]), 0)
                self.assertEqual(worktree.main(["list"]), 0)

                # Dirty refusal
                (wt / "dirty.txt").write_text("wip", encoding="utf-8")
                self.assertEqual(worktree.main(["remove", "COM-21"]), 1)
                (wt / "dirty.txt").unlink()

                # Clean removal with branch delete
                self.assertEqual(
                    worktree.main(["remove", "COM-21", "--delete-branch"]), 0
                )
                self.assertFalse(wt.exists())
                branches = subprocess.run(
                    ["git", "branch", "--list", "wt/com-21-harpy-charm"],
                    cwd=repo,
                    capture_output=True,
                    text=True,
                    check=True,
                ).stdout.strip()
                self.assertEqual(branches, "")
            finally:
                os.chdir(old_cwd)

    def test_refuses_nested_worktree_inside_repo(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            repo = _make_fake_repo(Path(tmp))
            old_cwd = Path.cwd()
            try:
                os.chdir(repo)
                rc = worktree.main(["create", "BAD-1", "--root", str(repo / "nested")])
                self.assertEqual(rc, 1)
                self.assertFalse((repo / "nested" / "BAD-1").exists())
            finally:
                os.chdir(old_cwd)

    def test_doctor_catches_symlinked_dot_godot(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp)
            repo = _make_fake_repo(base)
            wt_root = base / "Terraria3D-wt"
            old_cwd = Path.cwd()
            try:
                os.chdir(repo)
                self.assertEqual(
                    worktree.main(["create", "BAD-GD", "--root", str(wt_root)]), 0
                )
                wt = wt_root / "BAD-GD"
                # Replace isolated .godot dir with a forbidden symlink
                shutil.rmtree(wt / ".godot")
                os.symlink(repo / ".godot", wt / ".godot")
                self.assertEqual(worktree.main(["doctor", str(wt)]), 1)
                self.assertEqual(
                    worktree.main(["remove", "BAD-GD", "--force", "--delete-branch"]), 0
                )
            finally:
                os.chdir(old_cwd)


if __name__ == "__main__":
    unittest.main()
