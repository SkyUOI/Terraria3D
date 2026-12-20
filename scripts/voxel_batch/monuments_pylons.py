"""Sculpt 46 iconic Terraria Pylons (with floating crystals), Monoliths, Hardmode Stations, Altars, Trophies & Crystal/Lava Plants."""

import json
import math
import sys

import lights
from mechanical import ROOT, audit, export_models
from PIL import Image
from statues import join_diagonals
from topology import bridge

import furniture

OUT = ROOT / ".godot/monuments-pylons-study"
FAMILIES = {
    "pylon": "传送晶塔 (3×4，含悬浮水晶)",
    "monolith": "天界与环境天塔柱 (2×3 / 3×3)",
    "station": "困难模式制作站与祭坛",
    "decor": "高尔夫奖杯、水晶/熔岩盆栽与野餐桌",
}

# (item_id, name, tile, style, w, h, family)
ITEMS = [
    # Teleportation Pylons (Tiles_597 + Extra_181 floating crystal)
    (4876, "TeleportationPylonPurity", 597, 0, 3, 4, "pylon"),
    (4875, "TeleportationPylonJungle", 597, 1, 3, 4, "pylon"),
    (4916, "TeleportationPylonHallow", 597, 2, 3, 4, "pylon"),
    (4917, "TeleportationPylonUnderground", 597, 3, 3, 4, "pylon"),
    (4918, "TeleportationPylonOcean", 597, 4, 3, 4, "pylon"),
    (4919, "TeleportationPylonDesert", 597, 5, 3, 4, "pylon"),
    (4920, "TeleportationPylonSnow", 597, 6, 3, 4, "pylon"),
    (4921, "TeleportationPylonMushroom", 597, 7, 3, 4, "pylon"),
    (4951, "TeleportationPylonVictory", 597, 8, 3, 4, "pylon"),
    (5652, "TeleportationPylonUnderworld", 597, 9, 3, 4, "pylon"),
    (5653, "TeleportationPylonShimmer", 597, 10, 3, 4, "pylon"),
    # Celestial & Biome Monoliths
    (3536, "VortexMonolith", 410, 0, 2, 3, "monolith"),
    (3537, "NebulaMonolith", 410, 1, 2, 3, "monolith"),
    (3538, "StardustMonolith", 410, 2, 2, 3, "monolith"),
    (3539, "SolarMonolith", 410, 3, 2, 3, "monolith"),
    (3747, "PartyMonolith", 455, 0, 3, 3, "monolith"),
    (4054, "BloodMoonMonolith", 480, 0, 2, 3, "monolith"),
    (4318, "VoidMonolith", 509, 0, 2, 3, "monolith"),
    (5345, "EchoMonolith", 657, 0, 2, 3, "monolith"),
    (5347, "ShimmerMonolith", 658, 0, 2, 3, "monolith"),
    (5598, "CRTMonolith", 720, 0, 2, 3, "monolith"),
    (5599, "RetroMonolith", 721, 0, 2, 3, "monolith"),
    (5655, "NoirMonolith", 725, 0, 2, 3, "monolith"),
    # Hardmode Stations & Altars
    (524, "AdamantiteForge", 133, 0, 3, 2, "station"),
    (1221, "TitaniumForge", 133, 1, 3, 2, "station"),
    (525, "MythrilAnvil", 134, 0, 2, 1, "station"),
    (1220, "OrichalcumAnvil", 134, 1, 2, 1, "station"),
    (3549, "LunarCraftingStation", 412, 0, 3, 3, "station"),
    (5532, "DemonAltar", 26, 0, 3, 2, "station"),
    (5533, "CrimsonAltar", 26, 1, 3, 2, "station"),
    (1292, "LihzahrdAltar", 237, 0, 3, 2, "station"),
    (5467, "DemonAltarReplica", 695, 0, 3, 2, "station"),
    (5468, "CrimsonAltarReplica", 695, 1, 3, 2, "station"),
    (5469, "ShadowOrbReplica", 696, 0, 2, 2, "station"),
    (5470, "CrimsonHeartReplica", 696, 1, 2, 2, "station"),
    # Trophies, Crystal/Lava Potted Plants & Picnic Tables
    (4599, "GolfTrophyBronze", 560, 0, 2, 3, "decor"),
    (4600, "GolfTrophySilver", 560, 1, 2, 3, "decor"),
    (4601, "GolfTrophyGold", 560, 2, 2, 3, "decor"),
    (4904, "PottedLavaPlantBramble", 613, 0, 3, 5, "decor"),
    (4905, "PottedLavaPlantBulb", 613, 1, 3, 5, "decor"),
    (5081, "PottedCrystalPlantFern", 623, 0, 2, 5, "decor"),
    (5082, "PottedCrystalPlantSpiral", 623, 1, 2, 5, "decor"),
    (5083, "PottedCrystalPlantTeardrop", 623, 2, 2, 5, "decor"),
    (5084, "PottedCrystalPlantTree", 623, 3, 2, 5, "decor"),
    (4064, "PicnicTable", 487, 0, 4, 2, "decor"),
    (4065, "PicnicTableWithCloth", 487, 1, 4, 2, "decor"),
]


def candidates():
    return list(ITEMS)


def frame(tile, style, w, h):
    sheet = lights.atlas(f"Tiles_{tile}")
    raw = Image.new("RGBA", (w * 16, h * 16))
    x_off = style * w * 18
    for tx in range(w):
        for ty in range(h):
            raw.paste(
                sheet.crop((x_off + tx * 18, ty * 18, x_off + tx * 18 + 16, ty * 18 + 16)),
                (tx * 16, ty * 16),
            )
    if tile == 597:
        # Composite vanilla Extra_181 floating crystal at TileDrawing.DrawTeleportationPylons offset (24, 24).
        ex = lights.atlas("Extra_181")
        cw, ch = 30, 46
        crys = ex.crop(((3 + style) * cw, 0, (4 + style) * cw, ch))
        raw.alpha_composite(crys, (24 - cw // 2, 24 - ch // 2))
    q = raw.resize((w * 8, h * 8), 0)
    bbox = q.getbbox()
    if bbox and bbox[1] > 0:
        q = q.crop((0, bbox[1], q.width, q.height))
    return q


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def sculpt(q, fam, name=""):
    """Sculpt rotational 3D pylons/monoliths/trophies/potted plants and architectural 3D stations/altars/picnic tables."""
    w, h = q.size
    vox = []
    round_style = fam in ("pylon", "monolith") or name.startswith(("GolfTrophy", "Potted", "ShadowOrb", "CrimsonHeart"))
    for y in range(h):
        row = [q.getpixel((x, y)) for x in range(w)]
        for x, c in enumerate(row):
            if not c[3]:
                continue
            a = b = x
            while a > 0 and row[a - 1][3]:
                a -= 1
            while b < w - 1 and row[b + 1][3]:
                b += 1
            span = b - a + 1
            dist_edge = min(x - a, b - x)
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))

            if round_style:
                max_d = 12 if fam == "pylon" else 10
                depth = min(span, max_d)
                half = max(1, round(rad * depth / 2.0))
            elif name.startswith("PicnicTable"):
                half = 6 if dist_edge >= 2 else (5 if dist_edge == 1 else 4)
            else:
                # Hardmode forges, anvils, Ancient Manipulator, and Altars: sturdy chamfered 3D mass.
                max_half = 5 if w >= 24 else 4
                half = max_half if dist_edge >= 2 else max(2, max_half - (2 - dist_edge))

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif not round_style and d == half - 1:
                    col = row[b - (x - a)] if row[b - (x - a)][3] else fill
                elif round_style:
                    sx = round(
                        (a + b) / 2.0
                        + 0.4
                        * (span - 1)
                        * math.cos(2 * math.atan2(d + 0.5, x - (a + b) / 2.0))
                    )
                    sx = max(a, min(b, sx))
                    col = row[sx] if row[sx][3] else fill
                else:
                    col = fill
                hex_col = bytes(col).hex() if 0 < col[3] < 255 else bytes(col[:3]).hex()
                vox.append([x, d, h - 1 - y, hex_col])
    # Preserve floating pylon crystals (do not bridge across vertical gap for pylons).
    if fam == "pylon":
        cells = lights._seal_nonmanifold(vox, q)
    else:
        cells = lights._seal_nonmanifold(bridge(vox)[0], q)
    for cell in cells:
        col = q.getpixel((cell[0], q.height - 1 - cell[2]))
        if 0 < col[3] < 255:
            cell[3] = bytes(col).hex()
    return cells


def build():
    OUT.mkdir(exist_ok=True, parents=True)
    for flag in ("mask", "furniture", "tall"):
        (OUT / f"{flag}.flag").touch()
    images, rows, vox, volumes, edges = {}, [], {}, {}, {}
    # Hallow/Desert/Snow pylons have a floating crystal above the pedestal; ShimmerMonolith has a floating orb.
    comps = {4916: 2, 4919: 2, 4920: 2, 5347: 2}
    for k, name, t, s, w, h, fam in candidates():
        q = images[k] = frame(t, s, w, h)
        cells = vox[k] = sculpt(q, fam, name)
        volume, levels = join_diagonals(cells, q.height)
        volumes[k] = volume if fam == "pylon" else bridge(volume)[0]
        if levels:
            edges[k] = levels
        rows.append(
            {
                "id": k,
                "name": name,
                "tile": t,
                "style": s,
                "family": fam,
                "stage": 1,
                "status": "built",
            }
        )
    (OUT / "slice_edges.json").write_text(json.dumps(edges))
    export_models(OUT, list(images), list(images.values()), volumes, "catalog.gd.txt")
    audit(rows, images, vox, OUT, spacing=48, components=comps)
    picks = [r["id"] for r in rows if r["status"] == "visual_review"]
    if picks:
        preferred = [4876, 4916, 5653, 3539, 4054, 3549, 5532, 4601]
        sample = [k for k in preferred if k in picks] or picks[:8]
        furniture.gallery(
            rows,
            images,
            OUT,
            FAMILIES,
            sample,
            zoom=True,
            title="传送晶塔、天塔柱、困难模式制作站与地标 · 46 款模型",
        )
    print("monuments_pylons", len(rows), "reviewed", len(picks), flush=True)
    return len(rows) - len(picks)


if __name__ == "__main__":
    errors = build()
    if errors:
        raise SystemExit(f"Unresolved: {errors}")
