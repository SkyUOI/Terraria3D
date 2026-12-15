"""Check the two independent source pins without fetching or compiling Godot."""

import io
import subprocess
import tempfile
import unittest
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import patch

import specified_godot as manager


def git(path, *args):
    return subprocess.run(
        [
            "git",
            "-c",
            "user.email=fixture@example.invalid",
            "-c",
            "user.name=Fixture",
            *args,
        ],
        cwd=path,
        text=True,
        capture_output=True,
        check=True,
    ).stdout.strip()


class EngineManagerTest(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory(prefix="engine test ")
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.target = self.root / "test engine"
        self.lock = {}
        for name in ("godot", "voxel"):
            repo = self.root / name
            repo.mkdir()
            git(repo, "init", "-b", "main")
            (repo / "source").write_text("initial")
            git(repo, "add", "source")
            git(repo, "commit", "-m", "fixture")
            self.lock[name] = {
                "source": str(repo),
                "hash": git(repo, "rev-parse", "HEAD"),
            }
            (repo / "source").write_text("updated")
            git(repo, "commit", "-am", "update")
        git(self.root / "godot", "tag", "-a", "4.8-stable", "-m", "fixture")
        self.voxel = self.target / manager.VOXEL_MODULE_PATH
        self.enterContext(redirect_stdout(io.StringIO()))
        manager.prepare_sources(self.target, self.lock)

    def test_independent_tag_and_sha_then_offline_sync(self):
        voxel_head = git(self.root / "voxel", "rev-parse", "HEAD")
        manager.prepare_sources(
            self.target, self.lock, godot_ref="4.8-stable", voxel_ref=voxel_head
        )
        self.assertEqual(
            git(self.target, "rev-parse", "HEAD"),
            git(self.root / "godot", "rev-parse", "HEAD"),
        )
        self.assertEqual(git(self.voxel, "rev-parse", "HEAD"), voxel_head)
        for key in self.lock:
            self.lock[key]["source"] = str(self.root / "offline")
        manager.prepare_sources(self.target, self.lock)
        self.assertEqual(
            git(self.target, "rev-parse", "HEAD"), self.lock["godot"]["hash"]
        )
        self.assertEqual(
            git(self.voxel, "rev-parse", "HEAD"), self.lock["voxel"]["hash"]
        )

    def test_dirty_voxel_does_not_switch_either_checkout(self):
        (self.voxel / "source").write_text("work in progress")
        (self.target / "scratch").touch()
        with self.assertRaisesRegex(SystemExit, "local changes"):
            manager.prepare_sources(
                self.target, self.lock, godot_ref="HEAD", voxel_ref="HEAD"
            )
        self.assertEqual(
            git(self.target, "rev-parse", "HEAD"), self.lock["godot"]["hash"]
        )
        self.assertEqual((self.voxel / "source").read_text(), "work in progress")
        self.assertTrue((self.target / "scratch").exists())

    def test_failed_build_keeps_last_lock(self):
        lockpath = self.root / "engine.lock"
        manager.write_lock_from_repos(self.target, lockpath)
        original = lockpath.read_bytes()
        argv = [
            "manager",
            "update",
            "--path",
            str(self.target),
            "--lock-file",
            str(lockpath),
        ]
        with (
            patch("sys.argv", argv),
            patch.object(manager, "check_dependency"),
            patch.object(manager, "compile_godot", side_effect=SystemExit(1)),
            self.assertRaises(SystemExit),
        ):
            manager.main()
        self.assertEqual(lockpath.read_bytes(), original)

    def test_import_changes_only_temporary_editor_language(self):
        platform = manager.get_platform_config("linuxbsd")
        binary = self.target / platform.editor_binary
        binary.parent.mkdir(parents=True)
        binary.touch()
        with patch.object(manager, "run") as run:
            manager.run_editor(self.target, platform, import_only=True)
        args = run.call_args.args[0]
        self.assertEqual(args[0], str(binary))
        self.assertEqual(args[-4:], ["--headless", "--language", "en", "--import"])
        with patch.object(manager.subprocess, "Popen") as launch:
            manager.run_editor(self.target, platform)
        self.assertNotIn("--language", launch.call_args.args[0])

    def test_package_build_targets_local_cache(self):
        platform = manager.get_platform_config("linuxbsd")
        with (
            patch.object(manager, "NUGET_DIR", self.root / ".nuget"),
            patch.object(manager, "run") as run,
        ):
            manager.build_assemblies(self.target, platform)
        args = run.call_args.args[0]
        self.assertEqual(
            args[args.index("--push-nupkgs-local") + 1],
            str(self.root / ".nuget/engine"),
        )
        self.assertEqual(
            run.call_args.kwargs["env"]["NUGET_PACKAGES"],
            str(self.root / ".nuget/packages"),
        )
