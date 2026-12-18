"""Second deterministic batch: flasks, paint cans, gems and small currency."""

import math
import time

from PIL import Image, ImageDraw, ImageFont

if __package__:
    from .mechanical import IMG, ROOT, audit, export_models, inventory, model, sample
else:
    from mechanical import IMG, ROOT, audit, export_models, inventory, model, sample

OUT = ROOT / ".godot/simple-items"


def family(k, n):
    if n.endswith("Dye"):
        return "dye"
    if n.endswith("Paint"):
        return "paint"
    if k in (71, 72, 73, 74):
        return "coin"
    if k in (*range(177, 183), 999):
        return "gem"
    return None


def build(p, c):
    w, h = p.size
    if c == "dye":
        return model(p, "bottle")
    if c == "paint" and (w, h) != (11, 10):
        raise ValueError("special bucket")
    vox = []
    for r in range(h):
        row = [x for x in range(w) if p.getpixel((x, r))[3]]
        if not row:
            raise ValueError("empty row")
        for x in row:
            rgb = p.getpixel((x, r))[:3]
            if c == "paint":
                # Cylinder, rolled rim, handle and overhanging spill.
                rim = r < 2
                half = round(
                    math.sqrt(max(0, (5 if rim else 4.55) ** 2 - (x - 5) ** 2))
                )
                half = max(1, half)
                handle = x in (5 - r, 6 - r) and r <= 6
                spill = x == 10 or (r in (2, 3) and x >= 8)
                start = -half - int(handle) - int(spill)
                end = half
                if x == 0:
                    start, end = -4, -1
                if x == 10:
                    start, end = -3, 0
            elif c == "gem":
                edge = min(x - row[0], row[-1] - x, r, h - 1 - r)
                half = min(3, 1 + edge)
                start, end = -half, half
            elif c == "coin":
                start, end = -1, 1
            else:
                raise ValueError(c)
            for y in range(start, end):
                col = rgb
                if c == "paint" and y > start:
                    # Use the pail palette for the reverse, keeping the diagonal handle in front.
                    sx = 7 if r > 1 else 3
                    col = p.getpixel((sx, r))[:3]
                    if y in (end - 1, 0) and r > 1:
                        col = p.getpixel((4, r))[:3]
                if c == "gem" and y > start:
                    col = p.getpixel((row[-1] + row[0] - x, r))[:3]
                    if y == 0:
                        col = tuple(int(v * 0.78) for v in rgb)
                vox.append([x, y, h - 1 - r, bytes(col).hex()])
    return vox


def main():
    t = time.monotonic()
    OUT.mkdir(exist_ok=True, parents=True)
    rows = []
    images = {}
    vox = {}
    for k, n, *_ in inventory():
        c = family(k, n)
        if not c:
            continue
        entry = {"id": k, "name": n, "family": c, "status": "built"}
        rows.append(entry)
        try:
            q = sample(Image.open(IMG / f"Item_{k}.png"))
            vox[k] = build(q, c)
            images[k] = q
        except ValueError as exc:
            entry["status"] = f"hold: {exc}"
    export_models(OUT, list(images), list(images.values()), vox, "catalog.gd.txt")
    unique = audit(rows, images, vox, OUT)
    print(len(images), len(rows), time.monotonic() - t)

    boards(images, unique)


def boards(images, unique):
    font = ImageFont.truetype("DejaVuSans.ttf", 16)
    keys = list(images)

    def view(k, a):
        i = keys.index(k)
        with Image.open(OUT / f"1536-{i // 20}-{a}.png") as im:
            x = 768 + 225 * (i % 5 - 2)
            y = round(112.5 + 225 * ((i % 20) // 5))
            return im.crop((x - 95, y - 95, x + 95, y + 95))

    for mode, picks in [
        ("sample", [71, 178, 181, 182, 1007, 1977, 1073, 1085]),
        ("shapes", unique),
    ]:
        c = Image.new("RGB", (1060, math.ceil(len(picks) / 4) * 410), "#26344a")
        d = ImageDraw.Draw(c)
        for i, k in enumerate(picks):
            x = 120 + i % 4 * 230
            y = i // 4 * 410
            q = images[k]
            d.text((x + 65, y + 5), f"#{k}", font=font)
            q = q.resize((q.width * 7, q.height * 7), 0)
            c.paste(q, (x + 90 - q.width // 2, y + 86 - q.height // 2), q)
            for j, a in enumerate([38, 155]):
                c.paste(view(k, a).crop((0, 30, 190, 160)), (x, y + 145 + j * 130))
            if i % 4 == 0:
                for label, r in [("2D", 80), ("38°", 202), ("155°", 332)]:
                    d.text((34, y + r), label, font=font)
                d.line((20, y, 1040, y), fill="#435469")
        c.save(OUT / f"{mode}.png")
    c = Image.new("RGB", (1200, math.ceil(len(keys) / 10) * 120), "#26344a")
    for i, k in enumerate(keys):
        x = i % 10 * 120
        y = i // 10 * 120
        c.paste(view(k, 38).resize((108, 108), 0), (x + 6, y))
        ImageDraw.Draw(c).text((x + 35, y + 100), str(k), font=font)
    c.save(OUT / "all.png")


if __name__ == "__main__":
    main()
