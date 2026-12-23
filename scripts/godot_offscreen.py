"""Run rendered Godot automation on a disposable Linux X11 desktop."""

import argparse
import os
import secrets
import select
import shutil
import signal
import subprocess
import sys
import tempfile
import time
from contextlib import contextmanager
from pathlib import Path


@contextmanager
def process(cmd, **kwargs):
    child = subprocess.Popen(cmd, start_new_session=True, **kwargs)
    try:
        yield child
    finally:
        if child.poll() is None:
            os.killpg(child.pid, signal.SIGTERM)
            try:
                child.wait(timeout=3)
            except subprocess.TimeoutExpired:
                os.killpg(child.pid, signal.SIGKILL)
                child.wait()


@contextmanager
def desktop(data_home=None):
    missing = [
        tool for tool in ("Xvfb", "xauth", "openbox", "xprop") if not shutil.which(tool)
    ]
    if missing:
        raise RuntimeError(
            f"Missing {', '.join(missing)}. Refusing to use the desktop display."
        )
    with tempfile.TemporaryDirectory(prefix="terraria3d-display-") as tmp:
        env = os.environ.copy()
        for key in (
            "DISPLAY",
            "WAYLAND_DISPLAY",
            "WAYLAND_SOCKET",
            "DESKTOP_STARTUP_ID",
            "XDG_ACTIVATION_TOKEN",
            "SESSION_MANAGER",
            "DBUS_SESSION_BUS_ADDRESS",
        ):
            env.pop(key, None)
        auth = Path(tmp) / "Xauthority"
        auth.touch(mode=0o600)
        env.update(
            XAUTHORITY=str(auth),
            XDG_SESSION_TYPE="x11",
            XDG_RUNTIME_DIR=tmp,
            XDG_DATA_HOME=data_home or tmp,
            XMODIFIERS="@im=none",
            XDG_CONFIG_HOME=tmp,
            XDG_CACHE_HOME=tmp,
        )
        cookie = secrets.token_hex(16)

        def authorize(display):
            subprocess.run(
                ["xauth", "source", "-"],
                env=env,
                text=True,
                input=f"add {display} . {cookie}\n",
                check=True,
            )

        # The server reads the cookie before choosing a free display number.
        authorize(":0")
        with (
            tempfile.TemporaryFile() as log,
            process(
                [
                    "Xvfb",
                    "-displayfd",
                    "1",
                    "-auth",
                    str(auth),
                    "-nolisten",
                    "tcp",
                    "-screen",
                    "0",
                    "2560x1440x24",
                    "-crtcs",
                    "1@2560x1440",
                    "-noreset",
                ],
                env=env,
                stdout=subprocess.PIPE,
                stderr=log,
            ) as server,
            server.stdout as display_fd,
        ):
            if not select.select([display_fd], [], [], 10)[0]:
                raise RuntimeError("Xvfb startup timed out")
            number = display_fd.readline().strip()
            if not number.isdigit() or server.poll() is not None:
                log.seek(0)
                raise RuntimeError(
                    f"Xvfb failed to allocate a display. {log.read().decode(errors='replace')}"
                )
            env["DISPLAY"] = ":" + number.decode()
            authorize(env["DISPLAY"])
            with process(
                ["openbox", "--sm-disable"], env=env, stdout=subprocess.DEVNULL
            ) as wm:
                deadline = time.monotonic() + 8
                while wm.poll() is None and time.monotonic() < deadline:
                    check = subprocess.run(
                        ["xprop", "-root", "_NET_SUPPORTING_WM_CHECK"],
                        env=env,
                        capture_output=True,
                        check=False,
                        timeout=2,
                    )
                    if b"window id #" in check.stdout:
                        print(
                            f"Godot isolated display {env['DISPLAY']} (Xvfb + Openbox)",
                            flush=True,
                        )
                        yield env
                        return
                    time.sleep(0.05)
                raise RuntimeError("Openbox did not initialize")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--gdunit",
        action="store_true",
        help="Restore the minimized gdUnit runner inside Xvfb",
    )
    parser.add_argument("--timeout", type=float, default=900)
    parser.add_argument("--data-home", help="Existing isolated test user-data root")
    parser.add_argument("binary")
    parser.add_argument("args", nargs=argparse.REMAINDER)
    options = parser.parse_args()
    if any(
        a.startswith(("--display-driver", "--audio-driver", "--minimized"))
        for a in options.args
    ):
        parser.error(
            "The isolated launcher manages display, audio and window visibility"
        )
    if options.gdunit and not shutil.which("xdotool"):
        parser.error("Missing xdotool for headed gdUnit tests")
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))
    try:
        with (
            desktop(options.data_home) as env,
            process(
                [
                    options.binary,
                    "--display-driver",
                    "x11",
                    "--audio-driver",
                    "Dummy",
                    *options.args,
                ],
                env=env,
            ) as child,
        ):
            if not options.gdunit:
                return child.wait(timeout=options.timeout)
            # gdUnit minimizes its standalone runner on startup and after each
            # suite. An unmapped X11 window cannot capture the test pointer.
            deadline = time.monotonic() + options.timeout
            with (
                process(
                    ["xprop", "-spy", "-root", "_NET_ACTIVE_WINDOW"],
                    env=env,
                    stdout=subprocess.PIPE,
                    bufsize=0,
                ) as monitor,
                monitor.stdout as events,
            ):
                while child.poll() is None:
                    remaining = deadline - time.monotonic()
                    if remaining <= 0:
                        raise subprocess.TimeoutExpired(child.args, options.timeout)
                    if not select.select([events], [], [], min(remaining, 0.5))[0]:
                        continue
                    event = events.readline()
                    if not event:
                        raise RuntimeError("X11 focus monitor stopped")
                    if event.strip().endswith(b" 0x0"):
                        subprocess.run(
                            [
                                "xdotool",
                                "search",
                                "--name",
                                "^Terraria3D|^GdUnit4 Runner",
                                "windowactivate",
                            ],
                            env=env,
                            check=False,
                            timeout=2,
                        )
                return child.returncode
    except subprocess.TimeoutExpired:
        print("Offscreen Godot timed out", file=sys.stderr)
        return 124
    except (OSError, RuntimeError, subprocess.CalledProcessError) as exc:
        print(f"Offscreen launch failed: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
