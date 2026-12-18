import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from scripts import godot_offscreen


class OffscreenTests(unittest.TestCase):
    def test_missing_dependencies_never_use_host(self):
        with (
            patch.object(shutil, "which", return_value=None),
            self.assertRaisesRegex(RuntimeError, "Missing Xvfb"),
            godot_offscreen.desktop(),
        ):
            self.fail("Unexpected desktop fallback")


@unittest.skipUnless(
    sys.platform.startswith("linux")
    and all(shutil.which(tool) for tool in ("Xvfb", "openbox", "xauth", "xprop")),
    "Requires the Linux virtual desktop tools",
)
class VirtualDesktopTests(unittest.TestCase):
    def test_concurrent_displays_and_cleanup(self):
        with (
            patch.dict(
                os.environ, WAYLAND_DISPLAY="host", XDG_ACTIVATION_TOKEN="token"
            ),
            godot_offscreen.desktop() as first,
            godot_offscreen.desktop() as second,
        ):
            self.assertNotEqual(first["DISPLAY"], second["DISPLAY"])
            self.assertNotEqual(first["XAUTHORITY"], second["XAUTHORITY"])
            for env in (first, second):
                self.assertNotEqual(env["DISPLAY"], os.getenv("DISPLAY"))
                self.assertNotIn("WAYLAND_DISPLAY", env)
                self.assertNotIn("XDG_ACTIVATION_TOKEN", env)
                self.assertNotIn("DBUS_SESSION_BUS_ADDRESS", env)
                self.assertTrue(Path(env["XAUTHORITY"]).is_file())
                self.assertEqual(env["XDG_SESSION_TYPE"], "x11")
        for env in (first, second):
            self.assertFalse(Path(env["XDG_RUNTIME_DIR"]).exists())

    def test_timeout_terminates_engine(self):
        with tempfile.TemporaryDirectory() as tmp:
            binary = Path(tmp) / "fake-engine"
            binary.write_text('#!/bin/sh\necho "$$ $@" > "$0.args"\nexec sleep 20\n')
            binary.chmod(0o700)
            result = subprocess.run(
                [sys.executable, godot_offscreen.__file__, "--timeout", "0.2", binary],
                check=False,
                capture_output=True,
                timeout=30,
            )
            self.assertEqual(result.returncode, 124, result.stderr)
            pid, args = binary.with_suffix(".args").read_text().strip().split(" ", 1)
            self.assertEqual(args, "--display-driver x11 --audio-driver Dummy")
            with self.assertRaises(ProcessLookupError):
                os.kill(int(pid), 0)
