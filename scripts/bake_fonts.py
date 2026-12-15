"""Bake Godot BMFonts from unpacked PNGs and local XNB layout maps."""

import json
import struct
import tempfile
import unicodedata
from pathlib import Path

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "resources"
SOURCE = ROOT / "vanilla-resource/Fonts"
SIZES = {
    "Mouse_Text": 18,
    "Death_Text": 45,
    "Item_Stack": 16,
    "Combat_Text": 30,
    "Combat_Crit": 38,
}


def bake(name, size, out):
    layout = json.loads((RESOURCES / f"font_maps/{name}.json").read_text())
    text = name in ("Mouse_Text", "Death_Text")
    side = 2048 if text else 256
    spread = 1 if name == "Item_Stack" else 2
    sheet = Image.new("L", (side, side))
    glyphs = {}
    pages = []

    def flush():
        # Gutters keep the four shifted masks from wrapping into adjacent glyphs.
        mask = Image.new("L", sheet.size)
        for dx, dy in ((-spread, 0), (spread, 0), (0, -spread), (0, spread)):
            mask = ImageChops.screen(mask, ImageChops.offset(sheet, dx, dy))
        filename = f"{name}_{len(pages)}.png"
        Image.merge(
            "RGBA",
            (sheet, mask, Image.new("L", sheet.size), Image.new("L", sheet.size, 255)),
        ).save(out / filename, compress_level=1)
        pages.append(filename)
        sheet.paste(0, (0, 0, side, side))

    x = y = 1
    row = 0

    def place(pixels, dx, dy, advance):
        nonlocal x, y, row
        w, h = pixels.width + 2 * spread, pixels.height + 2 * spread
        if x + w >= side:
            x, y, row = 1, y + row + 2, 0
        if y + h >= side:
            flush()
            x = y = 1
            row = 0
        sheet.paste(pixels, (x + spread, y + spread))
        metrics = (x, y, w, h, dx - spread, dy - spread, advance, len(pages), 15)
        x += w + 2
        row = max(row, h)
        return metrics

    for index, page in enumerate(layout["pages"]):
        path = SOURCE / f"{name}_{index}.png"
        with Image.open(path) as image:
            if (
                image.size != (page["width"], page["height"])
                or "A" not in image.getbands()
            ):
                raise ValueError(f"Unexpected font page {path}")
            if not text and all(g[0] > 126 for g in page["glyphs"]):
                continue
            alpha = image.getchannel("A")
        for code, sx, sy, width, height, dx, dy, advance in page["glyphs"]:
            if code < 32 or (not text and code > 126):
                continue
            if (
                sx < 0
                or sy < 0
                or sx + width > alpha.width
                or sy + height > alpha.height
            ):
                raise ValueError(f"Invalid U+{code:04X} bounds in {path}")
            pixels = alpha.crop((sx, sy, sx + width, sy + height))
            glyphs[code] = place(pixels, dx, dy, advance)
            if text and code == layout["missing"]:
                # XNA draws one default glyph per UTF-16 code unit.
                pair = Image.new("L", (width + advance, height))
                pair.paste(pixels)
                pair.paste(pixels, (advance, 0))
                double_default = place(pair, dx, dy, advance * 2)
    flush()
    # DynamicSpriteFont indexes UTF-16 chars. Share the actual default glyph's
    # rectangle AND metrics for missing BMP entries, without changing saved text.
    default = glyphs[layout["missing"]]
    count = len(glyphs)
    if text:
        for code in range(32, 0x10000):
            if not 0xD800 <= code <= 0xDFFF:
                glyphs.setdefault(code, default)
        # Avoid allocating a million aliases for unassigned/private ranges.
        for code in range(0x10000, 0xF0000):
            if unicodedata.category(chr(code)) != "Cn":
                glyphs[code] = double_default
    # BMFont v3 binary avoids parsing hundreds of thousands of text records.
    with (out / f"{name}.fnt").open("wb") as f:

        def block(kind, payload):
            f.write(struct.pack("<BI", kind, len(payload)))
            f.write(payload)

        f.write(b"BMF\x03")
        # Info and common blocks. Unicode, outline enabled, R glyphs, G outlines.
        block(
            1,
            struct.pack("<hBBHB6xB", size, 0x40, 0, 100, 1, 1) + name.encode() + b"\0",
        )
        block(
            2,
            struct.pack(
                "<5H5B", layout["line"], size, side, side, len(pages), 0, 4, 0, 1, 3
            ),
        )
        block(3, b"".join(filename.encode() + b"\0" for filename in pages))
        record = struct.Struct("<I4H3h2B")
        block(
            4,
            b"".join(
                record.pack(code, *metrics) for code, metrics in sorted(glyphs.items())
            ),
        )
    print(
        f"{name}: {count} glyphs, {len(glyphs) - count} aliases, {len(pages)} pages",
        flush=True,
    )


if __name__ == "__main__":
    target = RESOURCES / "fonts"
    target.mkdir(parents=True, exist_ok=True)
    if not (RESOURCES / "font_maps/Mouse_Text.json").exists():
        raise SystemExit("Extract layout maps first. See scripts/FONTS.md")
    with tempfile.TemporaryDirectory(dir=RESOURCES) as tmp:
        stage = Path(tmp)
        for face, native_size in SIZES.items():
            bake(face, native_size, stage)
        for extension in ("*.png", "*.fnt"):
            for file in stage.glob(extension):
                file.replace(target / file.name)
