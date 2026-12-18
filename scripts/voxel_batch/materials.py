"""Static item studies. Keep world blocks and placed furniture separate."""

import math
import re

from PIL import Image, ImageDraw, ImageFont

if __package__:
    from .mechanical import IMG, ROOT, SRC, audit, export_models, inventory, sample
    from .review import review
    from .topology import bridge
else:
    from mechanical import IMG, ROOT, SRC, audit, export_models, inventory, sample
    from review import review
    from topology import bridge

OUT = ROOT / ".godot/materials-study"
EXTRAS = {
    "Wood",
    "RichMahogany",
    "Ebonwood",
    "Shadewood",
    "BorealWood",
    "PalmWood",
    "Pearlwood",
    "DynastyWood",
    "SpookyWood",
    "AshWood",
    "BambooBlock",
    "Cobweb",
    "Silk",
    "Chain",
    "Gel",
    "PinkGel",
    "Lens",
    "BlackLens",
    "RottenChunk",
    "Vertebrae",
    "Stinger",
    "AntlionMandible",
    "BeeWax",
    "SharkFin",
    "Feather",
    "Bone",
    "Leather",
    "WormTooth",
    "Vine",
    "JungleSpores",
    "Obsidian",
    "Hellstone",
    "Meteorite",
    "StoneBlock",
    "DirtBlock",
    "MudBlock",
    "SandBlock",
    "ClayBlock",
    "SiltBlock",
    "SlushBlock",
    "SnowBlock",
    "IceBlock",
    "SandstoneBlock",
    "GraniteBlock",
    "MarbleBlock",
    "Coral",
    "Cactus",
    "GlowingMushroom",
    "Acorn",
    "JungleRose",
    "MushroomGrassSeeds",
    "Hay",
    "FallenLog",
    "Daybloom",
    "Blinkroot",
    "Moonglow",
    "Waterleaf",
    "Shiverthorn",
    "Deathweed",
    "Fireblossom",
}


def candidates():
    food = set(
        map(
            int,
            re.findall(
                r"\d+",
                re.search(
                    r"bool\[\] IsFood = [^;]+", (SRC / "ID/ItemID.cs").read_text()
                )[0],
            ),
        )
    )
    for k, n, *_ in inventory():
        if k in food:
            yield k, n, "food"
        elif n.endswith("Ore") or n in ("Hellstone", "Meteorite", "Obsidian"):
            yield k, n, "ore"
        elif n in EXTRAS:
            yield k, n, "material"


def frame(p, food):
    if food:
        if p.height % 3:
            raise ValueError("frame")
        p = p.crop((0, 0, p.width, p.height // 3 - 2))
    return sample(p, max_width=40)


def strategy(k, n, c):
    if c == "ore":
        return "nugget"
    if c == "material":
        if n.lower().endswith("wood") or n in ("RichMahogany", "BambooBlock"):
            return "bundle"
        if n.endswith("Block"):
            return "block"
        if n in ("Daybloom", "JungleRose"):
            return "flower"
        if k in (85, 150, 194, 210, 314, 315, 316, 317, 318, 331, 2358):
            return "detail"
        return "organic"
    if k in (353, 1912, 2266, 4018, 4027, 5009, 5042, 5275) or 4614 <= k <= 4624:
        return "cup"
    if k in (
        357,
        2267,
        2268,
        2425,
        2427,
        3195,
        4014,
        4019,
        4022,
        4028,
        4031,
        4033,
        4034,
        4036,
        4403,
        4625,
    ):
        return "dish"
    if k in (1919, 1920, 3532, 4010, 4017, 4020, 4029, 4037, 5645):
        return "flat"
    if k in (1787, 1911, 4011, 4015, 4026, 5092):
        return "layered"
    if k in (4009, 5278) or 4282 <= k <= 4297:
        return "fruit"
    return "organic"


def sculpt(p, kind):
    w, h = p.size
    vox = []
    for r in range(h):
        row = [p.getpixel((x, r)) for x in range(w)]
        for x, pixel in enumerate(row):
            if not pixel[3]:
                continue
            a = b = x
            while a and row[a - 1][3]:
                a -= 1
            while b + 1 < w and row[b + 1][3]:
                b += 1
            width = b - a + 1
            u = (2 * x - a - b) / width
            radius = math.sqrt(1 - u * u)
            edge = min(x - a, b - x, r, h - 1 - r)
            if kind == "block":
                half = 3 if edge else 2
            elif kind == "bundle":
                # Keep long diagonal timbers slim at the ends.
                half = 1 + min(2, edge)
            elif kind == "flat":
                half = 1 + int(edge >= 2)
            elif kind == "nugget":
                half = min(4, 1 + edge + int(edge == 1 and (x + r) % 3 == 0))
            else:
                depth = width
                if kind == "flower":
                    depth = min(width, 4 if r < h // 2 else 2)
                if kind == "dish" and r < h * 0.55:
                    depth = min(width, round(w * 0.55))
                if kind == "cup":
                    depth = min(width, round(h * 0.67))
                if kind == "organic":
                    depth = min(width, max(3, round(h * 0.76)))
                if kind == "fruit":
                    depth = min(width, h)
                half = max(1, round(radius * depth / 2))
            for y in range(-half, half):
                col = pixel[:3]
                if y != -half:
                    # Follow the local run of pixels around each lobe, avoid bleeding across gaps.
                    theta = math.atan2(y + 0.5, x - (a + b) / 2)
                    sx = round(
                        (a + b) / 2 + 0.41 * (width - 1) * math.cos(2 * theta + 0.45)
                    )
                    if kind == "nugget":
                        sx = a + ((x - a + abs(y) + r // 2) % width)
                    if kind == "block":
                        sx = a + ((x - a + y) % width)
                    if kind == "flat":
                        sx = a + b - x
                    col = row[sx][:3]
                vox.append([x, y, h - 1 - r, bytes(col).hex()])
    return bridge(vox)[0]


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    images = {}
    vox = {}
    rows = []
    for k, n, c in candidates():
        kind = strategy(k, n, c)
        item = {"id": k, "name": n, "family": c, "strategy": kind, "status": "built"}
        rows.append(item)
        try:
            if kind == "detail":
                raise ValueError("detail")
            q = frame(Image.open(IMG / f"Item_{k}.png"), c == "food")
            vox[k] = sculpt(q, kind)
            images[k] = q
        except ValueError as e:
            item["status"] = "hold: " + str(e)
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    audit(rows, images, vox, OUT)
    gallery(rows, images)
    from collections import Counter

    print(Counter((r["family"], r["status"]) for r in rows))


def gallery(rows, images):
    keys = list(images)
    keep = {r["id"] for r in rows if r["status"] == "visual_review"}
    font = ImageFont.truetype("DejaVuSans.ttf", 16)

    def shot(k, a):
        i = keys.index(k)
        x = 768 + 225 * (i % 5 - 2)
        y = round(112.5 + 225 * ((i % 20) // 5))
        with Image.open(OUT / f"1536-{i // 20}-{a}.png") as im:
            return im.crop((x - 110, y - 110, x + 110, y + 110))

    review(OUT, rows, images, shot)

    for name, types in [("materials", ("ore", "material")), ("food", ("food",))]:
        picks = [r["id"] for r in rows if r["family"] in types and r["id"] in keep]
        im = Image.new("RGB", (1260, math.ceil(len(picks) / 8) * 166), "#27344a")
        d = ImageDraw.Draw(im)
        for i, k in enumerate(picks):
            x = 157 * (i % 8)
            y = i // 8 * 166
            im.paste(shot(k, 38).resize((152, 152), 0), (x, y))
            d.text((x + 54, y + 142), "#" + str(k), font=font, fill="#afc7de")
        im.save(OUT / f"{name}.png")
    for name, picks in [
        ("sample", [12, 3460, 9, 183, 4009, 4015, 4294, 4616]),
        ("more", [56, 947, 225, 23, 4011, 4017, 4025, 5042]),
    ]:
        im = Image.new("RGB", (1100, 980), "#27344a")
        d = ImageDraw.Draw(im)
        for i, k in enumerate(picks):
            if k not in keep:
                continue
            x = 220 + i % 4 * 244
            y = i // 4 * 490
            q = images[k]
            q = q.resize((q.width * 7, q.height * 7), 0)
            im.paste(q, (x - q.width // 2, y + 90 - q.height // 2), q)
            d.text((x - 20, y + 6), "#" + str(k), font=font)
            for j, a in enumerate([38, 155]):
                im.paste(
                    shot(k, a).resize((186, 186), 0).crop((0, 10, 186, 176)),
                    (x - 93, y + 152 + 166 * j),
                )
            if i % 4 == 0:
                for label, r in [("2D", 82), ("38°", 228), ("155°", 392)]:
                    d.text((29, y + r), label, font=font, fill="#b5dafa")
                d.line((20, y, 1080, y), fill="#455874")
        im.save(OUT / f"{name}.png")


if __name__ == "__main__":
    main()
