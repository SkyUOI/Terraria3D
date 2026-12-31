"""Category-specialized 3D voxel sculptor for all remaining Terraria 1.4.6.2 items."""

import argparse
import json
import math
import shutil
import subprocess
import sys
from collections import deque
from pathlib import Path

from furniture_sets import INDEX, export_items
from mechanical import IMG, ROOT, export_models
from PIL import Image

import furniture
import ledger

# Vanilla Main.cs RegisterItemAnimation frame counts (vertical strips).
ANIMATED_FRAMES = {
    75: 8,  # FallenStar
    520: 4,  # SoulofLight
    521: 4,  # SoulofNight
    547: 4,  # SoulofFright
    548: 4,  # SoulofMight
    549: 4,  # SoulofSight
    575: 4,  # SoulofFlight
    3453: 4,  # FragmentVortex
    3454: 4,  # FragmentNebula
    3455: 4,  # FragmentSolar
    3580: 4,  # LivingFlameDye/etc
    3581: 4,
    4068: 4,
    4069: 4,
    4070: 4,
    5644: 9,  # ScryingOrb
}


def load_items():
    path = INDEX / "items.json"
    data = json.loads(path.read_text()) if path.exists() else export_items()
    return {r["type"]: r for r in data}


def classify_item(tid, name, info):
    """Assign each item to a specialized 3D sculpting archetype and batch."""
    ct = info.get("createTile", -1)
    cw = info.get("createWall", -1)
    nl = name.lower()

    if ct == 19:
        return "placeables", "platform"
    if ct >= 0:
        if any(
            k in nl
            for k in (
                "fountain",
                "potted",
                "pot",
                "vase",
                "bottle",
                "cup",
                "mug",
                "bowl",
                "chalice",
                "glass",
                "jar",
                "cage",
                "terrarium",
            )
        ):
            return "placeables", "vessel_bottle"
        return "placeables", "block_cube"
    if cw > 0:
        return "placeables", "wall_panel"

    # Weapons & Tools (ART-F34)
    if any(
        k in nl
        for k in (
            "sword",
            "blade",
            "saber",
            "katana",
            "claymore",
            "broadsword",
            "shortsword",
            "scimitar",
            "cutlass",
            "scythe",
            "breaker",
            "edge",
            "brand",
            "muramasa",
            "excalibur",
            "terragrim",
            "arkhalis",
            "zenith",
            "meowmere",
            "starwrath",
            "influx",
            "knife",
            "knives",
            "dagger",
            "machete",
            "gladius",
            "rapier",
        )
    ):
        return "weapons", "blade"
    if any(
        k in nl
        for k in (
            "pickaxe",
            "axe",
            "hammer",
            "hamaxe",
            "pick",
            "saw",
            "drill",
            "chainsaw",
            "jackhammer",
            "clentaminator",
            "wrench",
            "cutter",
            "hook",
        )
    ):
        return "weapons", "tool"
    if any(
        k in nl
        for k in (
            "bow",
            "repeater",
            "gun",
            "rifle",
            "pistol",
            "shotgun",
            "cannon",
            "blaster",
            "launcher",
            "minishark",
            "megashark",
            "musket",
            "revolver",
            "flamethrower",
            "blowpipe",
            "dart",
            "uzi",
            "sniper",
            "carbine",
        )
    ):
        return "weapons", "ranged"
    if any(
        k in nl
        for k in (
            "staff",
            "wand",
            "scepter",
            "rod",
            "spear",
            "lance",
            "pike",
            "trident",
            "halberd",
            "glaive",
            "javelin",
            "whip",
            "fishingpole",
            "fishingrod",
            "flail",
            "mace",
            "ballohurt",
            "sunfury",
        )
    ):
        return "weapons", "pole_staff"

    # Wearables & Wings (ART-F35)
    if any(
        k in nl
        for k in (
            "helmet",
            "hat",
            "mask",
            "hood",
            "cap",
            "crown",
            "visor",
            "headgear",
            "wig",
            "tiara",
            "ears",
            "goggles",
            "glasses",
            "sunglasses",
            "headband",
            "beanie",
            "beret",
            "sombrero",
            "fez",
            "bandana",
            "hairpin",
            "bow",
        )
    ):
        return "wearables", "wearable_head"
    if any(
        k in nl
        for k in (
            "breastplate",
            "shirt",
            "robe",
            "coat",
            "armor",
            "mail",
            "tunic",
            "vest",
            "jacket",
            "plate",
            "suit",
            "dress",
            "cloak",
            "cape",
            "wings",
            "poncho",
            "sweater",
            "parka",
            "corset",
            "cuirass",
            "scalemail",
            "chainmail",
        )
    ):
        return "wearables", "wearable_body_wings"
    if any(
        k in nl
        for k in (
            "greaves",
            "leggings",
            "pants",
            "boots",
            "shoes",
            "slippers",
            "treads",
            "socks",
            "skirt",
            "tail",
            "cuisses",
            "slacks",
            "shorts",
        )
    ):
        return "wearables", "wearable_legs_boots"

    # Potions, Books, Ammo, Critters (ART-F36)
    if any(
        k in nl
        for k in (
            "potion",
            "elixir",
            "flask",
            "bottle",
            "ale",
            "sake",
            "eggnog",
            "brew",
            "water",
            "tea",
            "juice",
            "milk",
            "soup",
            "stew",
            "soda",
            "drink",
            "coffee",
            "wine",
        )
    ):
        return "consumables", "vessel_bottle"
    if any(
        k in nl
        for k in (
            "book",
            "tome",
            "spell",
            "scroll",
            "grimoire",
            "manual",
            "guide",
            "codex",
            "encyclopedia",
        )
    ):
        return "consumables", "book_tome"
    if any(
        k in nl
        for k in (
            "arrow",
            "bullet",
            "rocket",
            "solution",
            "flare",
            "seed",
            "acorn",
            "bait",
            "bomb",
            "dynamite",
            "grenade",
            "shuriken",
            "boomerang",
            "chakram",
            "yoyo",
            "dart",
            "star",
            "gel",
            "ammo",
        )
    ):
        return "consumables", "organic_round"
    if any(
        k in nl
        for k in (
            "fish",
            "bass",
            "trout",
            "salmon",
            "cod",
            "tuna",
            "shrimp",
            "lobster",
            "crab",
            "jellyfish",
            "clam",
            "oyster",
            "koi",
            "eel",
            "shark",
            "whale",
            "bunny",
            "bird",
            "squirrel",
            "frog",
            "worm",
            "bug",
            "butterfly",
            "firefly",
            "dragonfly",
            "snail",
            "scorpion",
            "mouse",
            "rat",
            "duck",
            "owl",
            "turtle",
            "seahorse",
            "ladybug",
            "grasshopper",
            "maggot",
            "truffle",
            "penguin",
            "goldfish",
            "minnow",
        )
    ):
        return "consumables", "organic_round"

    # Accessories & Misc (ART-F37)
    if any(
        k in nl
        for k in (
            "shield",
            "emblem",
            "ring",
            "band",
            "necklace",
            "amulet",
            "charm",
            "balloon",
            "horseshoe",
            "glove",
            "gauntlet",
            "claws",
            "mount",
            "minecart",
            "pet",
            "bell",
            "whistle",
            "watch",
            "compass",
            "radar",
            "mirror",
            "gps",
            "pda",
            "phone",
            "shell",
        )
    ):
        return "accessories", "organic_round"
    return "accessories", "organic_round"


def load_sprite(tid):
    """Load Item_<id>.png, extract frame 0 if animated, crop and downsample to logical pixels."""
    path = IMG / f"Item_{tid}.png"
    if not path.exists():
        return None
    im = Image.open(path).convert("RGBA")
    if tid in ANIMATED_FRAMES:
        n = ANIMATED_FRAMES[tid]
        fh = max(2, im.height // n)
        im = im.crop((0, 0, im.width, fh))
    elif im.height >= im.width * 3 and im.width >= 16:
        # Food or undocumented vertical animation strip: take top frame.
        n = round(im.height / im.width)
        if n >= 3:
            im = im.crop((0, 0, im.width, im.height // n))

    bbox = im.getbbox()
    if not bbox:
        return None
    l, u, r, b = bbox
    bounds = (l // 2 * 2, u // 2 * 2, (r + 1) // 2 * 2, (b + 1) // 2 * 2)
    cropped = im.crop(bounds)
    w = max(1, cropped.width // 2)
    h = max(1, cropped.height // 2)
    # Cap very large sprites (e.g. giant boss weapons/wings > 36 logical px) to keep mesh light.
    while max(w, h) > 36:
        w = max(1, w // 2)
        h = max(1, h // 2)
    return cropped.resize((w, h), 0)


def _distance_field(q):
    """BFS Manhattan distance of each opaque pixel from the transparent exterior."""
    w, h = q.size
    dist = {}
    queue = deque()
    for y in range(h):
        for x in range(w):
            if not q.getpixel((x, y))[3]:
                continue
            edge = False
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if not (0 <= nx < w and 0 <= ny < h) or not q.getpixel((nx, ny))[3]:
                    edge = True
                    break
            if edge:
                dist[(x, y)] = 0
                queue.append((x, y))
    while queue:
        x, y = queue.popleft()
        d = dist[(x, y)] + 1
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = x + dx, y + dy
            if (
                0 <= nx < w
                and 0 <= ny < h
                and q.getpixel((nx, ny))[3]
                and (nx, ny) not in dist
            ):
                dist[(nx, ny)] = d
                queue.append((nx, ny))
    return dist


def _row_fill(row, a, b, x):
    inner = [row[i] for i in range(a + 1, b) if row[i][3]]
    if not inner:
        return row[x]
    t = (x - a) / max(1, b - a)
    return inner[min(len(inner) - 1, max(0, round(t * (len(inner) - 1))))]


def _hex(col):
    return bytes(col).hex() if 0 < col[3] < 255 else bytes(col[:3]).hex()


def sculpt_item(q, archetype):
    """Generate a tailored 3D voxel sculpt for logical sprite q and archetype."""
    w, h = q.size
    dist = _distance_field(q)
    vox = []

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
            d_edge = dist.get((x, y), 0)
            norm = (2 * x - a - b) / max(1, span)
            rad = math.sqrt(max(0.0, 1.0 - norm * norm))

            if archetype == "block_cube":
                # Chamfered 3D voxel block cube (depth ~ w-2, beveled outer rim).
                target = max(4, min(w, h, 10))
                half = max(1, target // 2 - (1 if d_edge == 0 else 0))
            elif archetype == "wall_panel":
                # Framed 3D wall swatch with beveled border.
                half = 2 if d_edge >= 1 else 1
            elif archetype == "platform":
                # Deep shelf deck on top, thinner brackets below.
                half = 4 if y <= max(1, h // 2) else 2
            elif archetype == "blade":
                # Sharp cutting edge (d=0 -> depth 2), raised fuller spine (d>=1 -> depth 4),
                # chunky crossguard near lower-left hilt.
                if d_edge == 0:
                    half = 1
                elif d_edge == 1:
                    half = 2
                else:
                    half = min(3, 1 + d_edge)
            elif archetype == "tool":
                # Cylindrical handle + beveled wedge tool head.
                half = 1 if d_edge == 0 else min(3, 1 + d_edge)
            elif archetype == "ranged":
                # Rounded barrel / curved bow stave; thin bowstring stays depth 2.
                if span <= 2:
                    half = 1
                else:
                    half = max(1, min(3, 1 + d_edge))
            elif archetype == "pole_staff":
                # Slender shaft, rounded 3D gem/finial head.
                if span <= 3:
                    half = 1
                else:
                    half = max(1, min(4, round(rad * min(span, 7) / 2.0)))
            elif archetype == "wearable_head":
                # Domed rounded 3D helmet/hat/mask.
                depth = min(span, 10)
                half = max(1, round(rad * depth / 2.0))
            elif archetype == "wearable_body_wings":
                # Rounded torso cuirass or layered tapered wings.
                depth = min(span, 8)
                half = max(1, min(4, round(rad * depth / 2.0)))
            elif archetype == "wearable_legs_boots":
                # Independent rounded cylinders for each leg/boot span.
                depth = min(span, 6)
                half = max(1, round(rad * depth / 2.0))
            elif archetype == "vessel_bottle":
                # True rotational 3D bottle/flask/pot/fountain.
                depth = min(span, 10)
                half = max(1, round(rad * depth / 2.0))
            elif archetype == "book_tome":
                # Thick bound spell tome with beveled covers.
                half = 3 if d_edge >= 1 else 2
            else:
                # organic_round: distance-field inflated pillow/ellipsoid.
                max_h = max(2, min(5, span // 2))
                half = max(1, min(max_h, 1 + round(1.25 * math.sqrt(d_edge))))

            fill = _row_fill(row, a, b, x)
            for d in range(-half, half):
                if d == -half:
                    col = c
                elif d == half - 1:
                    # Symmetric back shading for blades/shields/wearables/blocks.
                    col = (
                        row[b - (x - a)]
                        if archetype
                        in (
                            "blade",
                            "block_cube",
                            "wall_panel",
                            "book_tome",
                            "wearable_head",
                        )
                        else fill
                    )
                else:
                    if archetype in (
                        "vessel_bottle",
                        "wearable_head",
                        "wearable_legs_boots",
                        "pole_staff",
                    ):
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
                vox.append([x, d, h - 1 - y, _hex(col)])
    return vox


def missing_items_for_batch(batch_name):
    """Return list of (tid, name, archetype) for all still-unmodeled items in batch_name."""
    by_id = load_items()
    recs = list(ledger.records())
    result = []
    for r in recs:
        tid, name, st = int(r[0]), r[2], r[4]
        if st in ("放置模型", "掉落物模型", "项目GLB", "程序建模", "体素映射"):
            continue
        info = by_id.get(tid, {})
        b, arch = classify_item(tid, name, info)
        if batch_name == "all" or b == batch_name:
            result.append((tid, name, arch))
    return result


def run_batch(batch_name, install=False, showcase_limit=16):
    out = ROOT / ".godot" / f"batch-{batch_name}"
    out.mkdir(parents=True, exist_ok=True)
    targets = missing_items_for_batch(batch_name)
    print(f"[{batch_name}] Found {len(targets)} unmodeled items", flush=True)

    approved = {}
    sizes = {}
    voxels = {}
    images = {}
    skipped = []
    for tid, name, arch in targets:
        q = load_sprite(tid)
        if q is None:
            skipped.append((tid, name))
            continue
        cells = sculpt_item(q, arch)
        if not cells:
            skipped.append((tid, name))
            continue
        # Verify front pixel silhouette & 3D depth.
        depths = {c[1] for c in cells}
        if len(depths) < 2:
            raise ValueError(f"Flat model for {tid} {name}")
        approved[str(tid)] = name
        sizes[str(tid)] = [q.width, q.height]
        voxels[str(tid)] = cells
        images[tid] = q

    print(
        f"[{batch_name}] Sculpted {len(approved)} items (skipped {len(skipped)} without icons)",
        flush=True,
    )
    if not approved:
        return 0

    (out / "approved.json").write_text(json.dumps(approved))
    (out / "sizes.json").write_text(json.dumps(sizes))
    (out / "voxels.json").write_text(json.dumps(voxels))
    # Copy vanilla icons for crisp inventory thumbnails.
    for tid_str in approved:
        src_icon = IMG / f"Item_{tid_str}.png"
        if src_icon.exists() and int(tid_str) not in ANIMATED_FRAMES:
            shutil.copy(src_icon, out / f"icon_{tid_str}.png")

    shutil.copy(ROOT / "scripts/voxel_batch/pack_voxels.gd.txt", out / "pack_voxels.gd")
    subprocess.run(
        ["godot", "--headless", "--path", out, "--script", "pack_voxels.gd"],
        check=True,
        timeout=300,
    )

    if install:
        dest = ROOT / "src/items/models"
        dest.mkdir(exist_ok=True)
        for name in approved.values():
            shutil.copy(out / "packed" / f"{name}.res", dest / f"{name}.res")
        print(
            f"[{batch_name}] Installed {len(approved)} .res models to src/items/models/",
            flush=True,
        )

    # Render a representative multi-angle showcase in Blender + Godot for visual inspection!
    if showcase_limit > 0 and images:
        sample_dir = out / "showcase"
        sample_dir.mkdir(exist_ok=True)
        (sample_dir / "furniture.flag").touch()
        all_ids = sorted(images.keys())
        step = max(1, len(all_ids) // showcase_limit)
        sample_ids = all_ids[::step][:showcase_limit]
        sample_imgs = {k: images[k] for k in sample_ids}
        sample_vox = {k: voxels[str(k)] for k in sample_ids}
        export_models(
            sample_dir,
            sample_ids,
            list(sample_imgs.values()),
            sample_vox,
            "catalog.gd.txt",
        )
        rows = [
            {
                "id": k,
                "name": approved[str(k)],
                "family": batch_name,
                "stage": 1,
                "status": "visual_review",
            }
            for k in sample_ids
        ]
        furniture.gallery(
            rows,
            sample_imgs,
            sample_dir,
            {batch_name: batch_name},
            sample_ids[:8],
            zoom=True,
            title=f"批次样品 · {batch_name} ({len(approved)} 件)",
        )
        print(
            f"[{batch_name}] Showcase rendered at {sample_dir / 'sample.png'}",
            flush=True,
        )
    return len(approved)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "batch",
        choices=[
            "placeables",
            "weapons",
            "wearables",
            "consumables",
            "accessories",
            "all",
        ],
    )
    parser.add_argument("--install", action="store_true")
    parser.add_argument("--showcase", type=int, default=8)
    args = parser.parse_args()
    run_batch(args.batch, install=args.install, showcase_limit=args.showcase)
