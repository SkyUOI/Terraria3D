"""Check the two independent source pins without fetching or compiling Godot."""

import io
import os
import stat
import subprocess
import tempfile
import unittest
import zipfile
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

    def _prepare_fake_source_tree(self) -> None:
        (self.target / "SConstruct").write_text("")
        (self.target / "modules/mono").mkdir(parents=True, exist_ok=True)
        (self.target / "modules/mono/SCsub").write_text("")
        (self.target / "modules/voxel").mkdir(parents=True, exist_ok=True)
        (self.target / "modules/voxel/SCsub").write_text("")
        (self.target / "version.py").write_text(
            'major = 4\nminor = 8\npatch = 0\nstatus = "stable"\nmodule_config = ""\n'
        )

    def test_read_godot_template_version(self):
        self._prepare_fake_source_tree()
        self.assertEqual(
            manager.read_godot_template_version(self.target), "4.8.stable.mono"
        )
        (self.target / "version.py").write_text(
            'major = 4\nminor = 8\npatch = 2\nstatus = "rc1"\nmodule_config = ""\n'
        )
        self.assertEqual(
            manager.read_godot_template_version(self.target), "4.8.2.rc1.mono"
        )

    def test_default_export_templates_dir(self):
        with patch.dict(os.environ, {"XDG_DATA_HOME": str(self.root / "xdg")}):
            self.assertEqual(
                manager.default_export_templates_dir(
                    "4.8.stable.mono", host_platform="linux"
                ),
                self.root / "xdg/godot/export_templates/4.8.stable.mono",
            )
        with patch.dict(os.environ, {"APPDATA": str(self.root / "appdata")}):
            self.assertEqual(
                manager.default_export_templates_dir(
                    "4.8.stable.mono", host_platform="win32"
                ),
                self.root / "appdata/Godot/export_templates/4.8.stable.mono",
            )

    def test_compile_templates_linux_and_install(self):
        self._prepare_fake_source_tree()
        platform = manager.get_platform_config("linuxbsd")
        install_dir = self.root / "templates"
        commands: list[list[str]] = []

        def fake_run(cmd, **_kwargs):
            commands.append(cmd)
            target_arg = next(a for a in cmd if a.startswith("target=")).split("=")[1]
            kind = target_arg.removeprefix("template_")
            out = self.target / platform.template_binary(kind)
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_bytes(f"binary-{kind}".encode())

        with patch.object(manager, "run", side_effect=fake_run):
            installed = manager.compile_templates(
                self.target,
                platform,
                jobs=4,
                template_target="all",
                install_dir=install_dir,
            )

        self.assertEqual(len(commands), 2)
        self.assertEqual(
            commands[0],
            [
                "scons",
                "platform=linuxbsd",
                "target=template_debug",
                "arch=x86_64",
                "module_mono_enabled=yes",
                "--jobs=4",
            ],
        )
        self.assertEqual(
            commands[1],
            [
                "scons",
                "platform=linuxbsd",
                "target=template_release",
                "arch=x86_64",
                "module_mono_enabled=yes",
                "--jobs=4",
            ],
        )
        self.assertEqual(
            installed,
            [
                install_dir / "linux_debug.x86_64",
                install_dir / "linux_release.x86_64",
            ],
        )
        for path in installed:
            self.assertTrue(path.is_file())
            self.assertTrue(path.stat().st_mode & stat.S_IXUSR)

    def test_compile_templates_windows_with_console_wrapper(self):
        self._prepare_fake_source_tree()
        platform = manager.get_platform_config("windows")
        install_dir = self.root / "win_templates"
        commands: list[list[str]] = []

        def fake_run(cmd, **_kwargs):
            commands.append(cmd)
            main_bin = self.target / platform.template_binary("release")
            console_bin = self.target / platform.template_binary(
                "release", console=True
            )
            main_bin.parent.mkdir(parents=True, exist_ok=True)
            main_bin.write_bytes(b"exe")
            console_bin.write_bytes(b"console")

        with patch.object(manager, "run", side_effect=fake_run):
            installed = manager.compile_templates(
                self.target,
                platform,
                jobs=None,
                template_target="release",
                install_dir=install_dir,
                scons_args=["use_llvm=yes", "d3d12=no"],
            )

        self.assertEqual(
            commands[0],
            [
                "scons",
                "platform=windows",
                "target=template_release",
                "arch=x86_64",
                "module_mono_enabled=yes",
                "use_llvm=yes",
                "d3d12=no",
            ],
        )
        self.assertEqual(
            installed,
            [
                install_dir / "windows_release_x86_64.exe",
                install_dir / "windows_release_x86_64_console.exe",
            ],
        )

    def test_compile_templates_windows_requires_console_wrapper_for_gui(self):
        self._prepare_fake_source_tree()
        platform = manager.get_platform_config("windows")

        def fake_run(_cmd, **_kwargs):
            main_bin = self.target / platform.template_binary("release")
            main_bin.parent.mkdir(parents=True, exist_ok=True)
            main_bin.write_bytes(b"exe")

        with (
            patch.object(manager, "run", side_effect=fake_run),
            patch("sys.stderr", io.StringIO()) as err,
            self.assertRaises(SystemExit),
        ):
            manager.compile_templates(
                self.target,
                platform,
                jobs=None,
                template_target="release",
                install=False,
            )
        self.assertIn("console wrapper binary not found", err.getvalue())

    def test_compile_templates_windows_subsystem_console_skips_wrapper(self):
        self._prepare_fake_source_tree()
        platform = manager.get_platform_config("windows")
        install_dir = self.root / "win_console_templates"

        def fake_run(_cmd, **_kwargs):
            main_bin = self.target / platform.template_binary("release")
            main_bin.parent.mkdir(parents=True, exist_ok=True)
            main_bin.write_bytes(b"exe-console")

        with patch.object(manager, "run", side_effect=fake_run):
            installed = manager.compile_templates(
                self.target,
                platform,
                jobs=None,
                template_target="release",
                install_dir=install_dir,
                scons_args=["windows_subsystem=console"],
            )

        self.assertEqual(installed, [install_dir / "windows_release_x86_64.exe"])

    def test_templates_cli_scons_arg_passthrough_and_console_no_install(self):
        self._prepare_fake_source_tree()
        platform = manager.get_platform_config("windows")
        argv = [
            "manager",
            "templates",
            "--path",
            str(self.target),
            "--platform",
            "windows",
            "--template-target",
            "debug",
            "--no-install",
            "--scons-arg",
            "mingw_prefix=/opt/llvm-mingw",
            "--scons-arg=use_llvm=yes",
        ]
        commands: list[list[str]] = []

        def fake_run(cmd, **_kwargs):
            commands.append(cmd)
            for console in (False, True):
                out = self.target / platform.template_binary("debug", console=console)
                out.parent.mkdir(parents=True, exist_ok=True)
                out.write_bytes(b"bin")

        with (
            patch("sys.argv", argv),
            patch.object(manager, "check_dependency"),
            patch.object(manager, "run", side_effect=fake_run),
            patch.object(manager, "install_export_templates") as install_fn,
        ):
            manager.main()

        self.assertEqual(
            commands[0][-2:],
            ["mingw_prefix=/opt/llvm-mingw", "use_llvm=yes"],
        )
        install_fn.assert_not_called()

    def test_compile_templates_macos_packages_zip(self):
        self._prepare_fake_source_tree()
        plist = self.target / "misc/dist/macos_template.app/Contents/Info.plist"
        plist.parent.mkdir(parents=True, exist_ok=True)
        plist.write_text("<plist/>")
        platform = manager.get_platform_config("macos")
        install_dir = self.root / "macos_templates"

        def fake_run(cmd, **_kwargs):
            target_arg = next(a for a in cmd if a.startswith("target=")).split("=")[1]
            kind = target_arg.removeprefix("template_")
            out = self.target / platform.template_binary(kind)
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_bytes(f"macho-{kind}".encode())

        with patch.object(manager, "run", side_effect=fake_run):
            installed = manager.compile_templates(
                self.target,
                platform,
                jobs=None,
                template_target="all",
                install_dir=install_dir,
            )

        self.assertEqual(installed, [install_dir / "macos.zip"])
        with zipfile.ZipFile(installed[0]) as zf:
            names = set(zf.namelist())
            self.assertIn("macos_template.app/Contents/Info.plist", names)
            self.assertIn(
                "macos_template.app/Contents/MacOS/godot_macos_debug.x86_64", names
            )
            self.assertIn(
                "macos_template.app/Contents/MacOS/godot_macos_release.x86_64", names
            )
            dbg_info = zf.getinfo(
                "macos_template.app/Contents/MacOS/godot_macos_debug.x86_64"
            )
            self.assertEqual((dbg_info.external_attr >> 16) & 0o777, 0o755)

    def test_templates_cli_no_install(self):
        self._prepare_fake_source_tree()
        platform = manager.get_platform_config("linuxbsd")
        argv = [
            "manager",
            "templates",
            "--path",
            str(self.target),
            "--platform",
            "linuxbsd",
            "--template-target",
            "release",
            "--no-install",
        ]

        def fake_run(_cmd, **_kwargs):
            out = self.target / platform.template_binary("release")
            out.parent.mkdir(parents=True, exist_ok=True)
            out.write_bytes(b"rel")

        with (
            patch("sys.argv", argv),
            patch.object(manager, "check_dependency"),
            patch.object(manager, "run", side_effect=fake_run) as run,
            patch.object(manager, "install_export_templates") as install_fn,
        ):
            manager.main()

        run.assert_called_once()
        install_fn.assert_not_called()

    def test_ensure_accesskit_skips_when_matching_version_installed(self):
        installer = self.target / "misc/scripts/install_accesskit.py"
        installer.parent.mkdir(parents=True, exist_ok=True)
        installer.write_text('ac_version = "0.23.1"\n')
        ver_file = self.target / "bin/build_deps/accesskit/version"
        ver_file.parent.mkdir(parents=True, exist_ok=True)
        ver_file.write_text("0.23.1")
        with (
            patch.dict(os.environ, {}, clear=True),
            patch.object(manager, "run") as run,
        ):
            self.assertTrue(manager.ensure_accesskit(self.target))
        run.assert_not_called()

    def test_ensure_accesskit_installs_when_missing_and_tolerates_offline_failure(self):
        installer = self.target / "misc/scripts/install_accesskit.py"
        installer.parent.mkdir(parents=True, exist_ok=True)
        installer.write_text('ac_version = "0.23.1"\n')
        ok_res = subprocess.CompletedProcess(args=[], returncode=0)
        fail_res = subprocess.CompletedProcess(args=[], returncode=1)

        with (
            patch.dict(os.environ, {}, clear=True),
            patch.object(manager, "run", return_value=ok_res) as run,
        ):
            self.assertTrue(manager.ensure_accesskit(self.target))
        run.assert_called_once()
        self.assertEqual(run.call_args.args[0][-1], str(installer))
        self.assertFalse(run.call_args.kwargs["check"])

        with (
            patch.dict(os.environ, {}, clear=True),
            patch.object(manager, "run", return_value=fail_res),
            patch("sys.stderr", io.StringIO()) as err,
        ):
            self.assertFalse(manager.ensure_accesskit(self.target))
        self.assertIn("AccessKit", err.getvalue())

    def test_build_isolated_user_env_is_cross_platform(self):
        fake_bin = self.target / "bin/godot.fake"
        fake_bin.parent.mkdir(parents=True, exist_ok=True)
        fake_bin.write_text("")

        for plat, env_key, expected_rel in (
            (
                "linuxbsd",
                "XDG_DATA_HOME",
                Path("godot/app_userdata/Terraria3D/Worlds/Test.wld"),
            ),
            (
                "windows",
                "APPDATA",
                Path("Godot/app_userdata/Terraria3D/Worlds/Test.wld"),
            ),
            (
                "macos",
                "HOME",
                Path(
                    "Library/Application Support/Godot/app_userdata/Terraria3D/Worlds/Test.wld"
                ),
            ),
        ):
            tmp = self.root / f"iso_{plat}"
            env, userdata = manager.build_isolated_user_env(
                tmp, plat, fake_bin, base_env={}
            )
            self.assertEqual(env[env_key], str(tmp))
            self.assertEqual(env["GODOT_BIN"], str(fake_bin.resolve()))
            self.assertTrue((tmp / expected_rel).exists())
            self.assertEqual(userdata / "Worlds/Test.wld", tmp / expected_rel)

    def test_build_gdunit_command_flags(self):
        fake_bin = self.target / "bin/godot.fake"
        cmd = manager.build_gdunit_command(
            fake_bin,
            ["tests/gdunit", "tests/ChunkTest.cs"],
            headless=True,
            fail_fast=False,
        )
        self.assertIn("--headless", cmd)
        self.assertIn("--ignoreHeadlessMode", cmd)
        self.assertIn("-c", cmd)
        self.assertIn("res://addons/gdUnit4/bin/GdUnitCmdTool.gd", cmd)
        self.assertEqual(cmd.count("-a"), 2)

        headed_cmd = manager.build_gdunit_command(
            fake_bin,
            ["tests/gdunit"],
            headless=False,
            fail_fast=True,
        )
        self.assertNotIn("--headless", headed_cmd)
        self.assertNotIn("--ignoreHeadlessMode", headed_cmd)
        self.assertNotIn("-c", headed_cmd)

    def test_native_shutdown_after_passing_summary(self):
        self.assertEqual(manager.gdunit_exit_code(0, "Exit code: 0"), 0)
        self.assertEqual(
            manager.gdunit_exit_code(
                0, "Exit code: 0\nhandle_crash: Program crashed with signal 4"
            ),
            1,
        )
        self.assertEqual(manager.gdunit_exit_code(2, ""), 2)

    def _write_gdunit_fixture_files(self) -> Path:
        gdunit_dir = self.root / "tests/gdunit"
        gdunit_dir.mkdir(parents=True)
        (gdunit_dir / "test_alpha.gd").write_text("extends GdUnitTestSuite\n")
        (gdunit_dir / "test_beta.gd").write_text("extends GdUnitTestSuite\n")
        (gdunit_dir / "test_gamma.gd").write_text("extends GdUnitTestSuite\n")
        (gdunit_dir / "world_test_helper.gd").write_text("extends Node\n")
        (gdunit_dir / "AlphaTests.cs").write_text(
            "[TestSuite]\npublic partial class AlphaTests {}\n"
        )
        (gdunit_dir / "MultiProcessTests.cs").write_text(
            "[TestSuite]\npublic class MultiProcessTests { ProcessTestHelper.RunChildScript(); }\n"
        )
        (gdunit_dir / "ProcessTestHelper.cs").write_text(
            "internal static class ProcessTestHelper {}\n"
        )
        chunk = self.root / "tests/ChunkTest.cs"
        chunk.write_text("[TestSuite]\npublic class ChunkTest {}\n")
        return gdunit_dir

    def test_discover_gdunit_test_files_filters_helpers(self):
        self._write_gdunit_fixture_files()
        discovered = manager.discover_gdunit_test_files(
            ["tests/gdunit", "tests/ChunkTest.cs"], project_root=self.root
        )
        self.assertEqual(
            discovered,
            [
                "tests/ChunkTest.cs",
                "tests/gdunit/AlphaTests.cs",
                "tests/gdunit/MultiProcessTests.cs",
                "tests/gdunit/test_alpha.gd",
                "tests/gdunit/test_beta.gd",
                "tests/gdunit/test_gamma.gd",
            ],
        )

    def test_plan_gdunit_batches_splits_and_disables(self):
        self._write_gdunit_fixture_files()
        expanded = manager.discover_gdunit_test_files(
            ["tests/gdunit", "tests/ChunkTest.cs"], project_root=self.root
        )
        batches = manager.plan_gdunit_batches(
            ["tests/gdunit", "tests/ChunkTest.cs"],
            batch_size=2,
            project_root=self.root,
        )
        # Lightweight C# suites may share a process; ProcessTestHelper and GDScript
        # suites are isolated alone.
        self.assertEqual(
            batches,
            [
                ["tests/ChunkTest.cs", "tests/gdunit/AlphaTests.cs"],
                ["tests/gdunit/MultiProcessTests.cs"],
                ["tests/gdunit/test_alpha.gd"],
                ["tests/gdunit/test_beta.gd"],
                ["tests/gdunit/test_gamma.gd"],
            ],
        )
        self.assertEqual(
            [path for batch in batches for path in batch],
            expanded,
        )
        self.assertEqual(
            manager.plan_gdunit_batches(
                ["tests/gdunit", "tests/ChunkTest.cs"],
                batch_size=0,
                project_root=self.root,
            ),
            [["tests/gdunit", "tests/ChunkTest.cs"]],
        )

    def test_run_gdunit_tests_runs_sequential_batches(self):
        platform = manager.get_platform_config("linuxbsd")
        fake_bin = self.target / platform.editor_binary
        fake_bin.parent.mkdir(parents=True, exist_ok=True)
        fake_bin.touch()

        def fake_run(cmd, **kwargs):
            return subprocess.CompletedProcess(
                cmd, 0, stdout=b"Exit code: 0\n", stderr=None
            )

        with patch.object(manager.subprocess, "run", side_effect=fake_run) as run:
            manager.run_gdunit_tests(
                self.target,
                platform,
                [
                    "tests/ChunkTest.cs",
                    "tests/gdunit/PlayerAppearanceTests.cs",
                    "tests/gdunit/TeamHairDyeAppearanceTests.cs",
                    "tests/gdunit/test_alpha.gd",
                    "tests/gdunit/test_beta.gd",
                ],
                headless=True,
                build=False,
                run_python=False,
                batch_size=2,
                timeout=30,
            )
        self.assertEqual(run.call_count, 4)
        batch_counts = [call.args[0].count("-a") for call in run.call_args_list]
        self.assertEqual(batch_counts, [2, 1, 1, 1])
        home_dirs = [call.kwargs["env"]["XDG_DATA_HOME"] for call in run.call_args_list]
        self.assertEqual(len(set(home_dirs)), 4)
        self.assertEqual(
            [Path(path).name for path in home_dirs],
            ["batch_001", "batch_002", "batch_003", "batch_004"],
        )

    def test_run_gdunit_tests_aggregates_batch_failures(self):
        platform = manager.get_platform_config("linuxbsd")
        fake_bin = self.target / platform.editor_binary
        fake_bin.parent.mkdir(parents=True, exist_ok=True)
        fake_bin.touch()

        def fake_run(cmd, **_kwargs):
            code = 1 if cmd.count("-a") == 1 else 0
            return subprocess.CompletedProcess(
                cmd, code, stdout=f"Exit code: {code}\n".encode(), stderr=None
            )

        with (
            patch.object(manager.subprocess, "run", side_effect=fake_run) as run,
            self.assertRaises(SystemExit) as raised,
        ):
            manager.run_gdunit_tests(
                self.target,
                platform,
                ["tests/gdunit/test_alpha.gd", "tests/gdunit/test_beta.gd"],
                headless=True,
                build=False,
                run_python=False,
                batch_size=1,
                timeout=30,
            )
        self.assertEqual(raised.exception.code, 1)
        self.assertEqual(run.call_count, 2)

    def test_plan_gdunit_batches_groups_interleaved_pascal_case_cs(self):
        gdunit_dir = self.root / "tests/gdunit"
        gdunit_dir.mkdir(parents=True)
        (gdunit_dir / "Ai002Smoke.gd").write_text("extends GdUnitTestSuite\n")
        (gdunit_dir / "Ai002Tests.cs").write_text(
            "[TestSuite]\npublic class Ai002Tests {}\n"
        )
        (gdunit_dir / "Ai003Smoke.gd").write_text("extends GdUnitTestSuite\n")
        (gdunit_dir / "Ai003Tests.cs").write_text(
            "[TestSuite]\npublic class Ai003Tests {}\n"
        )
        batches = manager.plan_gdunit_batches(
            ["tests/gdunit"],
            batch_size=8,
            project_root=self.root,
        )
        self.assertEqual(
            batches,
            [
                ["tests/gdunit/Ai002Tests.cs", "tests/gdunit/Ai003Tests.cs"],
                ["tests/gdunit/Ai002Smoke.gd"],
                ["tests/gdunit/Ai003Smoke.gd"],
            ],
        )
