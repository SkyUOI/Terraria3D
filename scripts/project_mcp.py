"""Project-scoped stdio tools. Each call uses a fresh background process."""

import os
import subprocess
import sys
import tempfile
from pathlib import Path

from mcp.server.fastmcp import FastMCP

ROOT = Path(__file__).resolve().parents[1]
ENGINE = ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"
mode = sys.argv[1]
server = FastMCP("terraria_" + mode)


def run(*args, timeout=55, **env):
    result = subprocess.run(
        args,
        cwd=ROOT,
        check=False,
        env={**os.environ, **env},
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        timeout=timeout,
        text=True,
    )
    return f"exit={result.returncode}\n{result.stdout[-8000:]}"


if mode == "godot":

    @server.tool()
    def build() -> str:
        """Restore the local voxel SDK and compile the C# project."""
        return run("dotnet", "build", "--nologo", "-v:q", timeout=360)

    @server.tool()
    def smoke(scene: str = "src/main.tscn", frames: int = 60) -> str:
        """Run a project scene headlessly with disposable user data."""
        path = (ROOT / scene).resolve()
        if (
            not path.is_relative_to(ROOT)
            or path.suffix != ".tscn"
            or not path.is_file()
        ):
            raise ValueError("Expected a project-relative .tscn file")
        with tempfile.TemporaryDirectory() as data:
            return run(
                ENGINE,
                "--headless",
                "--path",
                ROOT,
                "--quit-after",
                str(max(1, min(frames, 600))),
                path,
                XDG_DATA_HOME=data,
            )
elif mode == "blender":

    @server.tool()
    def model(path: str = "resources/model/player.blend", export: bool = False) -> str:
        """Inspect objects and optionally export a new adjacent GLB without overwriting."""
        source = (ROOT / path).resolve()
        if (
            not source.is_relative_to(ROOT)
            or source.suffix != ".blend"
            or not source.is_file()
        ):
            raise ValueError("Expected a project-relative .blend file")
        target = source.with_suffix(".glb")
        if export and (target.exists() or target.is_symlink()):
            raise FileExistsError(target)
        code = """
import bpy, os
for obj in bpy.context.scene.objects:
    print(obj.type, obj.name, tuple(obj.dimensions))
if os.environ['GLB']:
    bpy.ops.export_scene.gltf(filepath=os.environ['GLB'], export_format='GLB')
"""
        return run(
            "blender",
            "--background",
            "--factory-startup",
            "--disable-autoexec",
            source,
            "--python-exit-code",
            "1",
            "--python-expr",
            code,
            GLB=str(target) if export else "",
        )
else:
    raise ValueError(mode)

server.run()
