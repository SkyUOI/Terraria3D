"""Offline shape families for vanilla 1.4.8.5 item studies."""

import csv
import json
import math
import re
import time
import zipfile

from PIL import Image, ImageDraw, ImageFont

if __package__:
    from .batch import ROOT, export_models
else:
    from batch import ROOT, export_models

SRC = ROOT / "vanilla-source/decompiled/Terraria"
IMG = ROOT / "vanilla-resource/Images"
OUT = ROOT / ".godot/auto-study"


def inventory():
    names = {
        int(k): n
        for n, k in re.findall(
            r"public const short (\w+) = (\d+);", (SRC / "ID/ItemID.cs").read_text()
        )
        if int(k) > 0
    }
    bars = {}
    for k, style in re.findall(
        r"case (\d+):[^:]*?createTile = 239;\s+placeStyle = (\d+);",
        (SRC / "Item.cs").read_text(),
    ):
        bars[int(k)] = int(style)
    if sorted(bars.values()) != list(range(23)):
        raise ValueError("Unexpected tile 239 mapping")
    for k, name in sorted(names.items()):
        if not (IMG / f"Item_{k}.png").exists():
            continue
        if k in bars:
            category = "ingot"
        elif name.endswith("Potion") or name in (
            "LuckPotionLesser",
            "LuckPotionGreater",
            "PotionOfReturn",
        ):
            category = "bottle"
        elif name.endswith(
            (
                "Chair",
                "Table",
                "Workbench",
                "WorkBench",
                "Bed",
                "Sofa",
                "Bookcase",
                "Dresser",
                "Chest",
                "Piano",
                "Bathtub",
            )
        ):
            category = "furniture"
        elif name.endswith(("Torch", "Candle", "Lantern", "Chandelier", "Lamp")):
            category = "lighting"
        elif name.endswith(("Brick", "Block", "Wall", "Platform")):
            category = "terrain"
        elif name.endswith(("Seed", "Seeds", "Sapling", "Flower")):
            category = "botanical"
        elif name.endswith(
            ("Helmet", "Mask", "Hat", "Boots", "Greaves", "Breastplate")
        ):
            category = "wearable"
        else:
            category = "unclassified"
        yield k, name, category, bars.get(k)


def sample(frame, *, max_width=32):
    p = frame.convert("RGBA")
    p = p.crop(p.getbbox())
    w, h = p.size
    if w > max_width or h > 40 or w % 2 or h % 2:
        raise ValueError("frame")
    q = p.resize((w // 2, h // 2), 0)
    if q.resize(p.size, 0).tobytes() != p.tobytes():
        raise ValueError("pixel grid")
    if set(q.getchannel("A").tobytes()) - {0, 255}:
        raise ValueError("alpha")
    return q


def model(q, family):
    w, h = q.size
    vox = []
    if family == "ingot" and (w, h) != (8, 8):
        raise ValueError("tile bounds")
    for r in range(h):
        row = [x for x in range(w) if q.getpixel((x, r))[3]]
        if not row or row != list(range(min(row), max(row) + 1)):
            raise ValueError("split row")
        if row[0] + row[-1] != w - 1:
            raise ValueError("asymmetric")
        n = len(row)
        for x in row:
            if family == "ingot":
                # upper long bar across two shorter bases
                d = [4, 6, 6, 6, 6, 8, 8, 8][r]
                if x in (0, 7) or (r >= 4 and x in (3, 4)):
                    d -= 2
            else:
                u = 2 * x + 1 - w
                d = sum(u * u + (2 * j + 1 - n) ** 2 <= n * n for j in range(n))
            for j in range(d):
                sx = x
                if j > 0 and family == "bottle":
                    # Continue the palette around the circumference without stamping the front onto the back.
                    theta = math.atan2(2 * j + 1 - d, 2 * x + 1 - w)
                    sx = row[round((n - 1) * (0.5 + 0.36 * math.cos(theta * 2 + 0.6)))]
                if family == "ingot" and j > 0:
                    sx = (j * 7 // max(d - 1, 1)) if x in (0, 7) else x
                rgb = q.getpixel((sx, r))[:3]
                vox.append([x, j - d / 2, h - r - 1, bytes(rgb).hex()])
    return vox


def table(name, rows, folder=OUT):
    with (folder / name).open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def main():
    start = time.monotonic()
    OUT.mkdir(exist_ok=True)
    sheet = Image.open(IMG / "Tiles_239.png")
    rows = []
    images = {}
    vox = {}
    for k, n, c, f in inventory():
        entry = {"id": k, "name": n, "family": c, "style": f, "status": "not modeled"}
        rows.append(entry)
        if c not in ("ingot", "bottle"):
            continue
        try:
            q = sample(
                sheet.crop((18 * f, 0, 18 * f + 16, 16))
                if f is not None
                else Image.open(IMG / f"Item_{k}.png")
            )
            vox[k] = model(q, c)
            images[k] = q
            entry["status"] = "built"
        except ValueError as error:
            entry["status"] = "hold: " + str(error)
    table("index.csv", rows)
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    representatives = audit(rows, images, vox)
    boards(images, rows, representatives)
    print("Rendered", len(images), time.monotonic() - start)


def audit(rows, images, vox, folder=OUT, *, spacing=24, half_pixels=None, components=1):
    checks = json.loads((folder / "checks.json").read_text())
    angle = 360 if (folder / "mask.flag").exists() else 0
    templates = {}
    rendered = {}
    details = []
    for i, (k, q) in enumerate(images.items()):
        geo = checks[str(k)]
        shape = tuple((x, y, z) for x, y, z, _ in vox[k])
        template = templates.setdefault(shape, k)
        projected = {}
        for x, y, z, color in sorted(vox[k], key=lambda a: -a[1]):
            projected[x, q.height - z - 1] = bytes.fromhex(color)
        expected = {
            (x, r): bytes(
                q.getpixel((x, r))[:3]
                if q.getpixel((x, r))[3] == 255
                else q.getpixel((x, r))
            )
            for r in range(q.height)
            for x in range(q.width)
            if q.getpixel((x, r))[3]
        }
        errors = 0
        for w, h in [(1280, 720), (1536, 900), (1024, 768)]:
            key = (w, i // 20)
            if key not in rendered:
                rendered[key] = Image.open(
                    folder / f"{w}-{i // 20}-{angle}.png"
                ).convert("RGB")
            im = rendered[key]
            bg = im.getpixel((0, 0))
            for x in range(-1, q.width + 1):
                for r in range(-1, q.height + 1):
                    # Half-height details need two samples straddling the centre.
                    samples = (half_pixels or {}).get(
                        (k, x, r), ((0.5, (x, r) in expected),)
                    )
                    for offset, opaque in samples:
                        p = im.getpixel(
                            (
                                int(
                                    w / 2
                                    + (spacing * (i % 5 - 2) + x + 0.5 - q.width / 2)
                                    * h
                                    / (4 * spacing)
                                ),
                                int(
                                    h / 8
                                    + h / 4 * ((i % 20) // 5)
                                    + (r + offset - q.height / 2) * h / (4 * spacing)
                                ),
                            )
                        )
                        foreground = max(abs(a - b) for a, b in zip(p, bg)) > 4
                        errors += int(foreground != opaque)
        ok = (
            not errors
            and projected == expected
            and geo["components"]
            == (components.get(k, 1) if isinstance(components, dict) else components)
            and not geo["bad_edges"]
            and not geo["bad_vertices"]
            and geo["volume"] == geo.get("expected_volume", geo["voxels"])
        )
        row = next(row for row in rows if row["id"] == k)
        row["status"] = "visual_review" if ok else "hold: geometry"
        details.append(
            {
                **row,
                "shape_id": template,
                "mask_errors": errors,
                "palette_ok": projected == expected,
                **geo,
            }
        )
    table("index.csv", rows, folder)
    table("checks.csv", details, folder)
    with zipfile.ZipFile(folder / "models.zip", "w", zipfile.ZIP_DEFLATED) as pack:
        for row in details:
            if row["status"] == "visual_review":
                pack.write(
                    folder / f"{row['id']}.glb", f"{row['id']}_{row['name']}.glb"
                )
    print(
        "Unique meshes",
        len(templates),
        "passed",
        sum(r["status"] == "visual_review" for r in details),
    )

    return list(templates.values())


def boards(images, rows, representatives):
    font = ImageFont.truetype("DejaVuSans.ttf", 16)
    keys = list(images)

    def view(k, a):
        i = keys.index(k)
        with Image.open(OUT / f"1536-{i // 20}-{a}.png") as shot:
            x = 768 + 225 * (i % 5 - 2)
            y = 112.5 + 225 * ((i % 20) // 5)
            return shot.crop(
                (round(x) - 108, round(y) - 108, round(x) + 108, round(y) + 108)
            )

    c = Image.new("RGB", (1350, math.ceil(len(representatives) / 3) * 145), "#26344a")
    for i, k in enumerate(representatives):
        x, y = i % 3 * 450, i // 3 * 145
        for j, a in enumerate([38, 90, 155]):
            c.paste(view(k, a).resize((142, 142), 0), (x + 12 + 142 * j, y))
        draw = ImageDraw.Draw(c)
        draw.text((x + 6, y + 5), str(k), font=font, fill="#bcd0ee")
        draw.line((x, y + 144, x + 448, y + 144), fill="#41536b")
    c.save(OUT / "shapes.png")
    for category in ["ingot", "bottle"]:
        picks = [r["id"] for r in rows if r["id"] in images and r["family"] == category]
        c = Image.new("RGB", (1100, math.ceil(len(picks) / 6) * 185), "#26344a")
        for j, k in enumerate(picks):
            x, y = 10 + j % 6 * 180, j // 6 * 185
            c.paste(view(k, 38).resize((168, 168), 0), (x, y))
            ImageDraw.Draw(c).text(
                (x + 55, y + 154), f"#{k}", font=font, fill="#bcd0ee"
            )
        c.save(OUT / f"{category}.png")
    picks = [20, 19, 3467, 28, 291, 2350, 3544, 5573]
    c = Image.new("RGB", (1050, 855), "#26344a")
    draw = ImageDraw.Draw(c)
    for i, k in enumerate(picks):
        x = 125 + i % 4 * 230
        y = i // 4 * 430
        q = images[k]
        draw.text((x + 66, y + 6), f"#{k}", font=font)
        q = q.resize((q.width * 6, q.height * 6), 0)
        c.paste(q, (x + 100 - q.width // 2, y + 90 - q.height // 2), q)
        for j, a in enumerate([38, 155]):
            c.paste(
                view(k, a).resize((180, 180), 0).crop((0, 23, 180, 157)),
                (x + 10, y + 154 + j * 134),
            )
    for top in [0, 430]:
        for label, y in [("2D", 83), ("38°", 215), ("155°", 352)]:
            draw.text((38, top + y), label, font=font, fill="#bed7fb")
    draw.line((28, 425, 1022, 425), fill="#516781")
    c.save(OUT / "sample.png")


if __name__ == "__main__":
    main()
