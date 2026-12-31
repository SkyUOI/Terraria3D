#!/usr/bin/env python3
"""Generate the vanilla 1.4.6.2 Minecart 36-frame track tables from Minecart.cs.

Reads the local (gitignored) ``vanilla-source`` decompilation as an offline
authoring input and writes ``src/world/VanillaTrackFrames.cs`` with the exact
left/right connection values, track types, booster directions and tile-height
profiles used by ``Minecart.Initialize``.

Usage:
    python3 scripts/gen_vanilla_track_frames.py
"""

from __future__ import annotations

import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MINECART_CS = ROOT / "vanilla-source" / "decompiled" / "Terraria" / "Minecart.cs"
OUT_CS = ROOT / "src" / "world" / "VanillaTrackFrames.cs"


def extract_initialize_source() -> list[str]:
    text = MINECART_CS.read_text(encoding="utf-8")
    start = text.index("public static void Initialize()")
    end = text.index("_texturePosition[36]", start)
    lines = text[start:end].splitlines()
    # Drop the method signature and its opening brace so the body starts at indent 0.
    body = [line.strip() for line in lines[2:] if line.strip()]
    return body


def eval_expression(expr: str) -> str:
    expr = expr.strip().rstrip(";")
    expr = re.sub(r"(\d+)f\b", r"\1.0", expr)
    expr = expr.replace("true", "True").replace("false", "False")
    return expr


def to_python(lines: list[str]) -> str:
    out: list[str] = []
    indent = 0
    for raw in lines:
        line = raw.strip()
        if not line or line.startswith("//"):
            continue
        if line in ("{",):
            indent += 1
            continue
        if line == "}":
            indent -= 1
            continue
        if line.startswith("public static void Initialize"):
            continue
        if "TextureAssets" in line or line.startswith("throw new Exception"):
            continue
        if line.startswith("_texturePosition[num] = new Vector2"):
            out.append(" " * indent + "_texturePosition[num] = (0, 0)")
            continue
        if line.startswith("_rightSideConnection = new int[36]"):
            out.append(" " * indent + "_rightSideConnection = [0] * 36")
            continue
        if line.startswith("_leftSideConnection = new int[36]"):
            out.append(" " * indent + "_leftSideConnection = [0] * 36")
            continue
        if line.startswith("_trackType = new int[36]"):
            out.append(" " * indent + "_trackType = [0] * 36")
            continue
        if line.startswith("_boostLeft = new bool[36]"):
            out.append(" " * indent + "_boostLeft = [False] * 36")
            continue
        if line.startswith("_tileHeight = new int[36][]"):
            out.append(" " * indent + "_tileHeight = [None] * 36")
            continue
        if line.startswith("_texturePosition = new Vector2[40]"):
            out.append(" " * indent + "_texturePosition = [(0, 0)] * 40")
            continue
        if line.startswith("int[] array = new int[8]"):
            out.append(" " * indent + "array = [0] * 8")
            continue
        if line.startswith("int num = 0"):
            out.append(" " * indent + "num = 0")
            continue
        # for (int i = 0; i < 36; i++) {
        m = re.match(r"for \(int (\w+) = (.+?); \1 < (.+?); \1\+\+\) \{?", line)
        if m:
            var, start, end = m.group(1), m.group(2), m.group(3)
            end = end.replace("array.Length", "len(array)")
            end = end.replace("_texturePosition.Length", "len(_texturePosition)")
            end = end.replace("_tileHeight.Length", "len(_tileHeight)")
            out.append(
                " " * indent
                + f"for {var} in range({eval_expression(start)}, {eval_expression(end)}):"
            )
            if not line.endswith("{"):
                raise SystemExit(f"Unsupported single-line for loop: {line}")
            indent += 1
            continue
        if line == "num++;":
            out.append(" " * indent + "num += 1")
            continue
        if re.match(r"num \+= \d+;", line):
            out.append(" " * indent + line.rstrip(";"))
            continue
        # Generic assignment (`foo[...] = expr;`)
        if " = " in line and line.endswith(";"):
            lhs, rhs = line[:-1].split(" = ", 1)
            out.append(" " * indent + f"{lhs.strip()} = {eval_expression(rhs)}")
            continue
        if line.startswith("_tileHeight[i] = array"):
            out.append(" " * indent + "_tileHeight[i] = list(array)")
            continue
        raise SystemExit(f"Unsupported statement in Minecart.Initialize: {line}")
    return "\n".join(out)


def main() -> None:
    source_lines = extract_initialize_source()
    py = to_python(source_lines)
    namespace: dict[str, object] = {}
    exec(py, {"range": range, "len": len}, namespace)
    left = namespace["_leftSideConnection"]
    right = namespace["_rightSideConnection"]
    track_type = namespace["_trackType"]
    boost_left = namespace["_boostLeft"]
    tile_height = namespace["_tileHeight"]
    # Mimic the post-initialization transform for positive tile heights:
    # _tileHeight[n][k] = (8 - value) * 2 for value >= 0.
    transformed: list[list[int]] = []
    for frame in tile_height:
        transformed.append([((8 - v) * 2 if v >= 0 else v) for v in frame])

    def int_array(values: list[int]) -> str:
        return ", ".join(str(v) for v in values)

    rows = []
    for i in range(36):
        rows.append("        [" + int_array(transformed[i]) + "], // frame " + str(i))
    boost = ", ".join("true" if b else "false" for b in boost_left)
    content = (
        "// <auto-generated>\n"
        "// Generated by scripts/gen_vanilla_track_frames.py from vanilla 1.4.6.2\n"
        "// Terraria/Minecart.cs Initialize(). Do not edit by hand.\n"
        "// </auto-generated>\n\n"
        "namespace Terraria3D.world;\n\n"
        "public static class VanillaTrackFrames\n"
        "{\n"
        "    public const int FrameCount = 36;\n"
        f"    public static readonly int[] LeftConnection = [{int_array(left)}];\n"
        f"    public static readonly int[] RightConnection = [{int_array(right)}];\n"
        f"    public static readonly int[] TrackType = [{int_array(track_type)}];\n"
        f"    public static readonly bool[] BoostLeft = [{boost}];\n"
        "    public static readonly int[][] TileHeight =\n"
        "    [\n" + "\n".join(rows) + "\n    ];\n"
        "}\n"
    )
    OUT_CS.write_text(content, encoding="utf-8")
    print(f"Wrote {OUT_CS.relative_to(ROOT)} ({len(content)} bytes, 36 frames)")


if __name__ == "__main__":
    main()
