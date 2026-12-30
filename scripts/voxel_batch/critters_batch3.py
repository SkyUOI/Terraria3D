"""Batch C2 — Final 33 Critters (5 Alt/Walker Variants, 14 Gold Critters, 14 Gem Critters).

Completes 99 / 99 (100%) of all vanilla Terraria 1.4.5.8 Critter 3D models at
0.026m micro-voxel scale with baked corner AO, metallic gold luster ramps,
faceted gemstone crystal highlights, and distinct airborne/walking silhouettes.

Outputs ONLY to .godot/batch-c2-critters/ for visual approval before packing.
"""

from __future__ import annotations

import json
import math
import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from critters_batch1 import (
    CRITTER_VOXEL,
    _build_bunny,
    _build_butterfly,
    _build_duck,
    _build_frog,
    _build_goldfish,
    _build_grasshopper,
    _build_ladybug,
    _build_mouse,
    _build_owl,
    _build_seagull,
    _build_songbird,
    _build_squirrel,
    _build_worm,
)
from critters_batch2 import (
    _build_dragonfly,
    _build_seahorse,
    _build_water_strider,
)
from town_npc_rig import CharacterRig, Ramp, VoxelPart, hex_to_rgb

OUT = ROOT / ".godot/batch-c2-critters"

# (InternalName, vanilla_npc_id, vanilla_frame_count) — exact Terraria 1.4.5.8 order
CRITTERS_C2: list[tuple[str, int, int]] = [
    # 5 Alt Pose / Walker / Disguise Variants
    ("GoldfishWalker", 230, 6),
    ("Duck2", 363, 15),
    ("DuckWhite2", 365, 15),
    ("Seagull2", 603, 15),
    ("OwlMimic", 689, 13),
    # 14 Rare Metallic Gold Critters
    ("GoldBird", 442, 5),
    ("GoldBunny", 443, 7),
    ("GoldButterfly", 444, 3),
    ("GoldFrog", 445, 13),
    ("GoldGrasshopper", 446, 2),
    ("GoldMouse", 447, 6),
    ("GoldWorm", 448, 2),
    ("SquirrelGold", 539, 6),
    ("GoldGoldfish", 592, 6),
    ("GoldGoldfishWalker", 593, 6),
    ("GoldDragonfly", 601, 4),
    ("GoldLadyBug", 605, 8),
    ("GoldWaterStrider", 613, 5),
    ("GoldSeahorse", 627, 6),
    # 7 Faceted Gem Squirrels
    ("GemSquirrelAmethyst", 639, 6),
    ("GemSquirrelTopaz", 640, 6),
    ("GemSquirrelSapphire", 641, 6),
    ("GemSquirrelEmerald", 642, 6),
    ("GemSquirrelRuby", 643, 6),
    ("GemSquirrelDiamond", 644, 6),
    ("GemSquirrelAmber", 645, 6),
    # 7 Faceted Gem Bunnies
    ("GemBunnyAmethyst", 646, 7),
    ("GemBunnyTopaz", 647, 7),
    ("GemBunnySapphire", 648, 7),
    ("GemBunnyEmerald", 649, 7),
    ("GemBunnyRuby", 650, 7),
    ("GemBunnyDiamond", 651, 7),
    ("GemBunnyAmber", 652, 7),
]

# 5-stop jewel crystal palettes sampled directly from vanilla NPC_639..NPC_652
# (deep_rim, dark, mid, light_facet, white_sparkle)
GEM_PALETTES: dict[str, tuple[str, str, str, str, str]] = {
    "Amethyst": ("3a0866", "7818b8", "b83cf2", "e88cff", "ffe6ff"),
    "Topaz": ("5c2404", "a65808", "e09416", "ffc948", "fff4b8"),
    "Sapphire": ("061866", "0c44b0", "1e82f0", "6ec8ff", "dcf6ff"),
    "Emerald": ("02381e", "06703a", "14b060", "5ee89e", "d4ffe6"),
    "Ruby": ("4d0410", "9e0e22", "db243c", "ff6c7e", "ffdee4"),
    "Diamond": ("344075", "6070ad", "98ace3", "d2dfff", "ffffff"),
    "Amber": ("521402", "983804", "d6660c", "ffa02e", "ffebb0"),
}


def _rgb_lum(rgb: tuple[float, float, float]) -> float:
    return 0.299 * rgb[0] + 0.587 * rgb[1] + 0.114 * rgb[2]


def _apply_gold_finish(p: VoxelPart, *, preserve_pale_wings: bool = False) -> None:
    """Transform a sculpted critter into gleaming metallic Terraria Gold."""
    if not p.cells:
        return
    ys = [y for (_, y, _) in p.cells]
    zs = [z for (_, _, z) in p.cells]
    y_min, y_span = min(ys), max(1, max(ys) - min(ys))
    z_min, z_span = min(zs), max(1, max(zs) - min(zs))
    body_lums = [
        _rgb_lum(rgb) for (rgb, _) in p.cells.values() if _rgb_lum(rgb) >= 0.15
    ]
    l_min = min(body_lums) if body_lums else 0.2
    l_span = max(0.25, (max(body_lums) - l_min) if body_lums else 0.6)

    eye_dark = hex_to_rgb("261804")
    stops = [
        hex_to_rgb("5e3c06"),  # deep burnished bronze shadow
        hex_to_rgb("9e6b0c"),  # rich antique gold
        hex_to_rgb("d9a81e"),  # classic Terraria gold
        hex_to_rgb("fad44c"),  # bright metallic gold
        hex_to_rgb("fff7c2"),  # crisp specular glint
    ]
    wing_gold = hex_to_rgb("fff2ad")

    new_cells: dict[tuple[int, int, int], tuple[tuple[float, float, float], bool]] = {}
    for (x, y, z), (rgb, _bright) in p.cells.items():
        lum = _rgb_lum(rgb)
        if lum < 0.15:
            new_cells[(x, y, z)] = (eye_dark, False)
            continue
        if preserve_pale_wings and lum > 0.80 and abs(x) >= 4:
            new_cells[(x, y, z)] = (wing_gold, True)
            continue
        lum_n = max(0.0, min(1.0, (lum - l_min) / l_span))
        y_frac = (y - y_min) / y_span
        z_frac = (z - z_min) / z_span
        score = 0.34 * lum_n + 0.46 * y_frac + 0.20 * z_frac
        if score >= 0.90:
            col, is_bright = stops[4], True
        elif score >= 0.66:
            col, is_bright = stops[3], False
        elif score >= 0.40:
            col, is_bright = stops[2], False
        elif score >= 0.20:
            col, is_bright = stops[1], False
        else:
            col, is_bright = stops[0], False
        # Crisp symmetrical metallic specular glints on upper-front edges
        if (
            not is_bright
            and y_frac > 0.58
            and z_frac > 0.48
            and (abs(x) + y + z) % 7 == 0
        ):
            col, is_bright = stops[4], True
        new_cells[(x, y, z)] = (col, is_bright)
    p.cells = new_cells


def _apply_gem_finish(p: VoxelPart, gem_name: str) -> None:
    """Transform a sculpted bunny/squirrel into faceted translucent-look gemstone."""
    if not p.cells:
        return
    ys = [y for (_, y, _) in p.cells]
    zs = [z for (_, _, z) in p.cells]
    y_min, y_span = min(ys), max(1, max(ys) - min(ys))
    z_min, z_span = min(zs), max(1, max(zs) - min(zs))
    body_lums = [
        _rgb_lum(rgb) for (rgb, _) in p.cells.values() if _rgb_lum(rgb) >= 0.18
    ]
    l_min = min(body_lums) if body_lums else 0.2
    l_span = max(0.25, (max(body_lums) - l_min) if body_lums else 0.6)

    stops = [hex_to_rgb(h) for h in GEM_PALETTES[gem_name]]
    pure_white = hex_to_rgb("ffffff")

    new_cells: dict[tuple[int, int, int], tuple[tuple[float, float, float], bool]] = {}
    for (x, y, z), (rgb, _bright) in p.cells.items():
        lum = _rgb_lum(rgb)
        # Vanilla Gem Bunnies & Gem Squirrels have crisp glowing white pinpoint eyes (never feet!)
        if lum < 0.18 and y >= 8:
            new_cells[(x, y, z)] = (pure_white, True)
            continue
        lum_n = max(0.0, min(1.0, (lum - l_min) / l_span))
        y_frac = (y - y_min) / y_span
        z_frac = (z - z_min) / z_span
        score = 0.28 * lum_n + 0.50 * y_frac + 0.22 * z_frac
        facet = (abs(x) + y + z) % 6 == 0
        if y <= 2:
            # Grounded deep jewel shadow rim on paws/haunches (matches vanilla dark bottom edge)
            col, is_bright = stops[0], False
        elif score >= 0.92 or (facet and y_frac > 0.64 and z_frac > 0.35):
            col, is_bright = stops[4], True
        elif score >= 0.68 or (facet and y_frac > 0.36):
            col, is_bright = stops[3], False
        elif score >= 0.42:
            col, is_bright = stops[2], False
        elif score >= 0.22:
            col, is_bright = stops[1], False
        else:
            col, is_bright = stops[0], False
        new_cells[(x, y, z)] = (col, is_bright)
    p.cells = new_cells


def _build_goldfish_walker(p: VoxelPart) -> None:
    """Vanilla NPC 230 / 593: Upright rain-walking Goldfish standing on its tail fin!"""
    gold = Ramp.from_hex("f59e10", "9e4804", "ffcb2e", "fff088")
    # Wide spread tail-fin 'feet' firmly planted at y=0..3
    for y in range(4):
        rx = 4.6 - y * 0.75
        rz = 4.2 - y * 0.65
        p.rounded_layer(
            y,
            rx,
            rz,
            rz,
            lambda x, yy, z: (
                gold.dark
                if yy == 0 or abs(x) >= 4
                else gold.light
                if z >= 1
                else gold.mid
            ),
            power=2.2,
        )
    # Narrow tail stalk (waist y=4..6)
    p.tube([(0.0, 3.5, 0.0, 1.9), (0.0, 6.2, 0.2, 2.2)], gold.mid)
    # Plump upright goldfish torso & cheerful round head (y=7..16)
    p.ellipsoid(
        0,
        11.2,
        0.5,
        4.6,
        5.4,
        4.8,
        lambda x, y, z: (
            gold.hi
            if y >= 15
            else gold.light
            if z >= 3
            else gold.dark
            if y <= 7
            else gold.mid
        ),
    )
    # Cute puckered little fish lips sticking forward (+Z)
    p.box(-1, 1, 10, 11, 5, 6, gold.light)
    p.put(0, 11, 7, gold.hi)
    # Expressive wide eyes on head sides
    for s in (-1, 1):
        p.put(s * 3, 13, 4, "ffffff", bright=True)
        p.put(s * 3, 13, 5, "18120c")
        p.put(s * 3, 12, 5, "18120c")
        # Cute stubby pectoral side fins held out like little balancing arms!
        p.tube(
            [
                (s * 4.2, 9.8, 1.0, 1.1),
                (s * 6.4, 8.6, 1.8, 0.85),
                (s * 7.2, 7.6, 2.0, 0.6),
            ],
            gold.hi,
        )
    # Sweeping upright dorsal fin crest down the back (-Z)
    for y in range(7, 15):
        depth = 4 + int(3.2 * math.sin((y - 7) / 7.0 * math.pi))
        for z in range(-depth, -3):
            p.put(0, y, z, gold.hi if z <= -depth + 1 else gold.light)


def _build_flying_duck(p: VoxelPart, *, white: bool = False) -> None:
    """Vanilla NPC 363 / 365: Airborne Mallard / White Duck with outstretched swept wings."""
    _build_duck(p, white=white)
    wing = (
        Ramp.from_hex("dce2e8", "84909c", "f0f4f8", "ffffff")
        if white
        else Ramp.from_hex("7a5840", "382216", "a37b5e", "ccb094")
    )
    speculum = None if white else "245ec4"  # authentic Mallard blue wing stripe!
    for s in (-1, 1):
        p.tube(
            [
                (s * 5.0, 8.0, 0.5, 1.7),
                (s * 9.5, 10.8, -0.5, 1.6),
                (s * 13.8, 13.2, -1.8, 1.3),
                (s * 16.8, 14.5, -3.0, 0.85),
            ],
            lambda x, y, z, t: (
                speculum
                if (speculum and 0.35 <= t <= 0.62 and z <= -1)
                else wing.dark
                if t > 0.80
                else wing.hi
                if y >= 12
                else wing.mid
            ),
        )
        # Trailing flight-feather row along back edge of wing
        for wx in range(6, 15):
            wy = 8 + int((wx - 6) * 0.55)
            p.put(s * wx, wy, -3, wing.dark)
            p.put(s * wx, wy + 1, -2, wing.light)


def _build_flying_seagull(p: VoxelPart) -> None:
    """Vanilla NPC 603: Soaring Ocean Seagull with wide grey wings & crisp black wingtips."""
    _build_seagull(p)
    grey = Ramp.from_hex("969aa3", "4a4e57", "b8bcc7", "d6dae3")
    for s in (-1, 1):
        p.tube(
            [
                (s * 4.5, 8.2, 0.5, 1.6),
                (s * 9.5, 11.2, -0.4, 1.5),
                (s * 14.2, 13.0, -1.6, 1.2),
                (s * 17.5, 13.4, -2.8, 0.8),
            ],
            lambda x, y, z, t: (
                "1c1c22"
                if t >= 0.72
                else "ffffff"
                if 0.62 <= t < 0.72
                else grey.hi
                if y >= 11
                else grey.mid
            ),
        )
        for wx in range(5, 16):
            wy = 8 + int((wx - 5) * 0.45)
            p.put(s * wx, wy, -3, "1c1c22" if wx >= 12 else grey.dark)


def _build_owl_mimic(p: VoxelPart) -> None:
    """Vanilla NPC 689: Demon Eye disguised as a perched night Owl."""
    _build_owl(p)
    # Subtle eerie nocturnal crimson-amber eye glint & poised twilight ear-tuft tips
    # (keeps 100% vanilla Owl silhouette while rewarding close inspection!)
    for s in (-1, 1):
        p.put(s * 2, 16, 5, "380a0c")
        p.put(s * 1, 16, 5, "ff8c1c", bright=True)
        p.put(s * 3, 16, 5, "ff8c1c", bright=True)
        p.put(s * 2, 17, 5, "ffe048", bright=True)
        p.put(s * 6, 23, 0, "2e160c")


def build_critter_c2(name: str) -> CharacterRig:
    rig = CharacterRig(name)
    part = rig.add_part("Body", (0.0, 4.0, 0.0))

    # 5 Alt Pose / Walker / Disguise Variants
    if name == "GoldfishWalker":
        _build_goldfish_walker(part)
    elif name == "Duck2":
        _build_flying_duck(part, white=False)
    elif name == "DuckWhite2":
        _build_flying_duck(part, white=True)
    elif name == "Seagull2":
        _build_flying_seagull(part)
    elif name == "OwlMimic":
        _build_owl_mimic(part)
    # 14 Rare Metallic Gold Critters
    elif name == "GoldBird":
        _build_songbird(part, "plain")
        _apply_gold_finish(part)
    elif name == "GoldBunny":
        _build_bunny(part)
        _apply_gold_finish(part)
    elif name == "GoldButterfly":
        _build_butterfly(part)
        _apply_gold_finish(part)
    elif name == "GoldFrog":
        _build_frog(part)
        _apply_gold_finish(part)
    elif name == "GoldGrasshopper":
        _build_grasshopper(part)
        _apply_gold_finish(part)
    elif name == "GoldMouse":
        _build_mouse(part)
        _apply_gold_finish(part)
    elif name == "GoldWorm":
        _build_worm(part, "worm")
        _apply_gold_finish(part)
    elif name == "SquirrelGold":
        _build_squirrel(part, red=False)
        _apply_gold_finish(part)
    elif name == "GoldGoldfish":
        _build_goldfish(part)
        _apply_gold_finish(part)
    elif name == "GoldGoldfishWalker":
        _build_goldfish_walker(part)
        _apply_gold_finish(part)
    elif name == "GoldDragonfly":
        _build_dragonfly(part, "yellow")
        _apply_gold_finish(part, preserve_pale_wings=True)
    elif name == "GoldLadyBug":
        _build_ladybug(part)
        _apply_gold_finish(part)
    elif name == "GoldWaterStrider":
        _build_water_strider(part)
        _apply_gold_finish(part)
    elif name == "GoldSeahorse":
        _build_seahorse(part)
        _apply_gold_finish(part)
    # 7 Gem Squirrels & 7 Gem Bunnies
    elif name.startswith("GemSquirrel"):
        gem = name.removeprefix("GemSquirrel")
        _build_squirrel(part, red=False)
        _apply_gem_finish(part, gem)
    elif name.startswith("GemBunny"):
        gem = name.removeprefix("GemBunny")
        _build_bunny(part)
        _apply_gem_finish(part, gem)
    else:
        raise ValueError(f"Unknown Batch C2 critter: {name}")

    return rig


def render_previews(out_dir: Path) -> None:
    from PIL import Image, ImageDraw

    names = [c[0] for c in CRITTERS_C2]
    gd = """extends SceneTree
func _initialize():
\t_run.call_deferred()
func _run():
\tvar out_dir = OS.get_environment("CRITTER_C2_OUT")
\tvar names = JSON.parse_string(FileAccess.get_file_as_string(out_dir.path_join("manifest.json")))
\tvar shots = out_dir.path_join("shots")
\tDirAccess.make_dir_recursive_absolute(shots)
\tvar world = Node3D.new()
\troot.add_child(world)
\tvar env_node = WorldEnvironment.new()
\tvar env = Environment.new()
\tenv.background_mode = Environment.BG_COLOR
\tenv.background_color = Color(0.14, 0.19, 0.28, 1.0)
\tenv.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
\tenv.ambient_light_color = Color(0.95, 0.96, 1.0)
\tenv.ambient_light_energy = 0.95
\tenv_node.environment = env
\tworld.add_child(env_node)
\tvar sun = DirectionalLight3D.new()
\tsun.light_energy = 1.05
\tsun.rotation_degrees = Vector3(-40, 32, 0)
\tworld.add_child(sun)
\tvar rim = DirectionalLight3D.new()
\trim.light_energy = 0.35
\trim.rotation_degrees = Vector3(-25, -145, 0)
\tworld.add_child(rim)
\tvar cam = Camera3D.new()
\tcam.fov = 34.0
\tworld.add_child(cam)
\tcam.current = true
\tget_root().size = Vector2i(360, 360)
\tvar angles = {
\t\t"front": Vector3(0.0, 0.32, 1.0),
\t\t"iso": Vector3(0.68, 0.42, 0.74),
\t\t"side": Vector3(1.0, 0.25, 0.0),
\t\t"back": Vector3(0.0, 0.32, -1.0),
\t}
\tfor n in names:
\t\tvar doc = GLTFDocument.new()
\t\tvar st = GLTFState.new()
\t\tvar err = doc.append_from_file(out_dir.path_join(n + ".glb"), st)
\t\tif err != OK:
\t\t\tprinterr("GLB failed: ", n)
\t\t\tcontinue
\t\tvar inst = doc.generate_scene(st)
\t\tworld.add_child(inst)
\t\tvar aabb = _bounds(inst)
\t\tvar center = aabb.position + aabb.size * 0.5
\t\tvar radius = max(0.20, aabb.size.length() * 0.54)
\t\tvar dist = radius / sin(deg_to_rad(cam.fov * 0.5)) * 1.10
\t\tfor key in angles:
\t\t\tcam.look_at_from_position(center + angles[key].normalized() * dist, center, Vector3.UP)
\t\t\tawait process_frame
\t\t\tawait RenderingServer.frame_post_draw
\t\t\tget_root().get_texture().get_image().save_png(shots.path_join(n + "_" + key + ".png"))
\t\tinst.queue_free()
\t\tawait process_frame
\tquit(0)
func _bounds(node: Node) -> AABB:
\tvar has = false
\tvar box = AABB()
\tfor c in node.get_children():
\t\tvar sub = _bounds(c)
\t\tif sub.size.length() > 0.0001:
\t\t\tbox = sub if not has else box.merge(sub)
\t\t\thas = true
\tif node is MeshInstance3D and node.mesh != null:
\t\tvar mb = node.global_transform * node.mesh.get_aabb()
\t\tbox = mb if not has else box.merge(mb)
\t\thas = true
\treturn box if has else AABB(Vector3.ZERO, Vector3(0.2, 0.2, 0.2))
"""
    (out_dir / "render_c2.gd").write_text(gd)
    (out_dir / "project.godot").write_text(
        'config_version=5\n[application]\nconfig/name="CritterC2Preview"\n'
    )
    env = os.environ.copy()
    env["CRITTER_C2_OUT"] = str(out_dir)
    godot = ROOT / "specified_godot/bin/godot.linuxbsd.editor.x86_64.mono"
    subprocess.run(
        [
            sys.executable,
            str(ROOT / "scripts/godot_offscreen.py"),
            "--timeout",
            "180",
            "--",
            str(godot),
            "--path",
            str(out_dir),
            "--script",
            "render_c2.gd",
        ],
        env=env,
        check=True,
    )

    shots = out_dir / "shots"
    img_root = ROOT / "vanilla-resource/Images"
    sprite_map = {n: (nid, fr) for n, nid, fr in CRITTERS_C2}

    def load_vanilla(n: str, size: int = 200) -> Image.Image:
        card = Image.new("RGBA", (size, size), (36, 50, 72, 255))
        nid, frames = sprite_map[n]
        p = img_root / f"NPC_{nid}.png"
        if p.exists():
            im = Image.open(p).convert("RGBA")
            f0 = im.crop((0, 0, im.width, im.height // frames))
            bbox = f0.getbbox()
            if bbox:
                f0 = f0.crop(bbox)
            sc = max(
                1,
                min(
                    (size - 32) // max(1, f0.width), (size - 32) // max(1, f0.height), 6
                ),
            )
            s = f0.resize((f0.width * sc, f0.height * sc), Image.NEAREST)
            card.alpha_composite(s, ((size - s.width) // 2, (size - s.height) // 2))
        return card

    # 1. Hero 9x4 Grid (33 critters)
    cols, rows, tile = 9, 4, 210
    party = Image.new("RGBA", (cols * tile, rows * (tile + 26)), (28, 38, 56, 255))
    pd = ImageDraw.Draw(party)
    for idx, n in enumerate(names):
        r, c = divmod(idx, cols)
        x0, y0 = c * tile, r * (tile + 26)
        im = Image.open(shots / f"{n}_iso.png").resize(
            (tile - 6, tile - 6), Image.LANCZOS
        )
        party.paste(im, (x0 + 3, y0 + 3))
        pd.rectangle(
            (x0 + 3, y0 + 3, x0 + tile - 4, y0 + tile - 4), outline=(72, 92, 126, 255)
        )
        pd.text((x0 + 8, y0 + tile + 4), n[:20], fill=(235, 242, 252, 255))
    party.save(out_dir / "party_critters_c2.png")

    # 2. 5 comparison sheets (7 critters per sheet)
    headers = ["Vanilla 2D", "3D Front", "3D 3/4", "3D Side", "3D Back"]
    cell, label_w, header_h = 200, 195, 34
    sheet_files: list[str] = []
    for si in range(0, len(names), 7):
        chunk = names[si : si + 7]
        w = label_w + len(headers) * cell
        h = header_h + len(chunk) * cell
        sheet = Image.new("RGBA", (w, h), (26, 36, 52, 255))
        sd = ImageDraw.Draw(sheet)
        for hi, htxt in enumerate(headers):
            sd.text((label_w + hi * cell + 14, 10), htxt, fill=(210, 224, 245, 255))
        for ri, n in enumerate(chunk):
            y0 = header_h + ri * cell
            sd.line((0, y0, w, y0), fill=(62, 80, 110, 255))
            sd.text((12, y0 + cell // 2 - 8), n, fill=(240, 245, 255, 255))
            sheet.paste(load_vanilla(n, cell - 6), (label_w + 3, y0 + 3))
            for ki, key in enumerate(["front", "iso", "side", "back"]):
                im = Image.open(shots / f"{n}_{key}.png").resize(
                    (cell - 6, cell - 6), Image.LANCZOS
                )
                sheet.paste(im, (label_w + (1 + ki) * cell + 3, y0 + 3))
        fname = f"compare_part{si // 7 + 1}.png"
        sheet.save(out_dir / fname)
        sheet_files.append(fname)

    imgs_html = "\n".join(
        f'<h2>Sheet {i + 1}</h2><img src="{fn}" style="max-width:100%;border:1px solid #456;">'
        for i, fn in enumerate(sheet_files)
    )
    (out_dir / "review.html").write_text(
        f"""<!doctype html><html><head><meta charset="utf-8"><title>Batch C2: Final 33 Critters Review</title>
<style>body{{background:#182232;color:#e6eef8;font-family:sans-serif;padding:20px}}img{{display:block;margin:12px 0}}</style>
</head><body>
<h1>Batch C2 — Final 33 Critters (Gold, Gem &amp; Alt Variants -> 99/99 Complete)</h1>
<h2>Hero Lineup (33 Critters)</h2>
<img src="party_critters_c2.png" style="max-width:100%;border:1px solid #456;">
{imgs_html}
</body></html>"""
    )
    print(
        f"Rendered Batch C2 party + {len(sheet_files)} sheets in {out_dir}", flush=True
    )


def main() -> None:
    argv = sys.argv[1:]
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    OUT.mkdir(parents=True, exist_ok=True)
    if "--render-only" in argv:
        render_previews(OUT)
        return
    for name, _, _ in CRITTERS_C2:
        rig = build_critter_c2(name)
        rig.export_blender(OUT, voxel_size=CRITTER_VOXEL, save_blend=True)
        print(
            f"Exported Critter C2: {name} ({sum(len(p.cells) for p in rig.parts)} voxels)",
            flush=True,
        )
    (OUT / "manifest.json").write_text(
        json.dumps([c[0] for c in CRITTERS_C2], indent=2)
    )
    print(f"Built {len(CRITTERS_C2)} Batch C2 critters in {OUT}", flush=True)


if __name__ == "__main__":
    main()
