"""Build real 3D Terraria crafting stations and housing furniture in Blender.

Replaces the old billboard quads for WorkBench, Furnace, IronAnvil, WoodenTable,
WoodenChair, WoodenDoor and WoodPlatform with beveled 3D models, pixel-art plank /
metal textures and authentic vanilla item-icon front artwork.

Run:
    blender --background --factory-startup --python scripts/build_furniture_models.py
"""

import os
import sys
import math
import bpy
import bmesh
from mathutils import Vector
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_chest_models import (  # noqa: E402
    OUT_DIR,
    IMG_DIR,
    mix,
    make_material,
    make_texture_material,
    add_box,
    add_front_decal,
    write_front_texture,
    write_side_texture,
    clear_scene,
)


def write_planks_texture(path, base, dark, light, vertical=True, seeded=1):
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 255))
    px = im.load()
    for y in range(32):
        for x in range(32):
            a, b = (x, y) if vertical else (y, x)
            plank = a // 8
            seam = (a % 8 == 0) or (a % 8 == 7 and plank != 0)
            grain = (x * 13 + y * 7 + plank * 5 + seeded * 3) % 11
            if seam:
                col = dark
            elif grain == 0:
                col = light
            elif grain in (1, 2, 3):
                col = mix(base, dark, 0.28 + 0.08 * grain)
            else:
                col = base
            if y in (0, 31) or x in (0, 31):
                col = mix(base, dark, 0.62)
            px[x, y] = (int(col[0] * 255), int(col[1] * 255), int(col[2] * 255), 255)
    im.save(path)


def write_metal_texture(path, base, dark, light, seeded=1):
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 255))
    px = im.load()
    for y in range(32):
        for x in range(32):
            n = ((x * 17 + y * 29 + seeded * 41) ^ (x * y)) % 23
            if n == 0:
                col = light
            elif n in (1, 2, 3, 4, 5):
                col = mix(base, dark, 0.35)
            else:
                col = base
            if x in (0, 31) or y in (0, 31):
                col = mix(base, dark, 0.55)
            elif x in (1, 30) or y in (1, 30):
                col = mix(base, light, 0.35)
            px[x, y] = (int(col[0] * 255), int(col[1] * 255), int(col[2] * 255), 255)
    im.save(path)


def export_model(key):
    blend_path = os.path.join(OUT_DIR, f"{key}.blend")
    glb_path = os.path.join(OUT_DIR, f"{key}.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(f"Exported {key}: {blend_path} + {glb_path}")


WOOD_BASE = (0.55, 0.36, 0.21)
WOOD_DARK = (0.31, 0.19, 0.11)
WOOD_LIGHT = (0.72, 0.51, 0.32)
IRON = (0.43, 0.44, 0.48)
IRON_DARK = (0.20, 0.21, 0.25)
IRON_LIGHT = (0.68, 0.69, 0.73)
STONE = (0.43, 0.42, 0.43)
STONE_DARK = (0.22, 0.21, 0.23)
STONE_LIGHT = (0.61, 0.60, 0.60)


def build_furnace():
    key = "station_furnace"
    clear_scene()
    root = bpy.data.objects.new("FurnaceRoot", None)
    bpy.context.collection.objects.link(root)

    front_path = os.path.join(OUT_DIR, f"{key}_Front.png")
    stone_path = os.path.join(OUT_DIR, f"{key}_Stone.png")
    iron_path = os.path.join(OUT_DIR, f"{key}_Iron.png")
    write_front_texture(front_path, 33, STONE_DARK)
    write_planks_texture(
        stone_path, STONE, STONE_DARK, STONE_LIGHT, vertical=False, seeded=7
    )
    write_metal_texture(iron_path, IRON, IRON_DARK, IRON_LIGHT, seeded=3)

    stone_mat = make_texture_material(f"{key}_StoneMat", stone_path, roughness=0.82)
    iron_mat = make_texture_material(f"{key}_IronMat", iron_path, roughness=0.45)
    front_mat = make_texture_material(f"{key}_FrontMat", front_path, roughness=0.70)
    fire_mat = make_material(f"{key}_Fire", (1.0, 0.45, 0.08), roughness=0.25)
    bsdf = fire_mat.node_tree.nodes.get("Principled BSDF")
    if "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (1.0, 0.36, 0.05, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 3.0

    # Stone plinth / body / top slab / chimney.
    add_box(
        "FurnacePlinth", (0.90, 0.72, 0.08), (0, 0, 0.04), iron_mat, root, bevel=0.02
    )
    add_box(
        "FurnaceBody", (0.84, 0.66, 0.66), (0, 0, 0.40), stone_mat, root, bevel=0.025
    )
    add_box(
        "FurnaceTopSlab",
        (0.92, 0.74, 0.09),
        (0, 0, 0.765),
        stone_mat,
        root,
        bevel=0.025,
    )
    add_box(
        "FurnaceChimney",
        (0.30, 0.32, 0.26),
        (0, 0.14, 0.91),
        stone_mat,
        root,
        bevel=0.02,
    )
    add_box(
        "FurnaceChimneyRim",
        (0.36, 0.38, 0.065),
        (0, 0.14, 1.045),
        iron_mat,
        root,
        bevel=0.015,
    )

    # Recessed firebox frame and glowing embers behind the front art.
    add_box(
        "FireboxBacking",
        (0.50, 0.06, 0.42),
        (0, -0.31, 0.41),
        make_material(f"{key}_Dark", (0.10, 0.05, 0.04), roughness=0.9),
        root,
        bevel=0.01,
    )
    add_box(
        "EmberBed", (0.34, 0.05, 0.13), (0, -0.345, 0.255), fire_mat, root, bevel=0.012
    )
    add_box(
        "EmberCore",
        (0.18, 0.05, 0.10),
        (0, -0.35, 0.275),
        make_material(f"{key}_BrightFire", (1.0, 0.80, 0.16), roughness=0.2),
        root,
        bevel=0.01,
    )

    # Authentic pixel-art furnace front (opaque decal), plus riveted iron corner strips.
    add_front_decal("FurnaceFrontArt", 0.80, 0.693, -0.340, 0.455, front_mat, root)
    for sx in (-1, 1):
        add_box(
            f"FurnacePost_{sx}",
            (0.075, 0.07, 0.68),
            (sx * 0.42, -0.30, 0.415),
            iron_mat,
            root,
            bevel=0.012,
        )

    export_model(key)


def build_anvil():
    key = "station_ironanvil"
    clear_scene()
    root = bpy.data.objects.new("AnvilRoot", None)
    bpy.context.collection.objects.link(root)

    metal_path = os.path.join(OUT_DIR, f"{key}_Metal.png")
    wood_path = os.path.join(OUT_DIR, f"{key}_Wood.png")
    write_metal_texture(metal_path, IRON, IRON_DARK, IRON_LIGHT, seeded=5)
    write_planks_texture(
        wood_path, WOOD_BASE, WOOD_DARK, WOOD_LIGHT, vertical=True, seeded=2
    )

    metal = make_texture_material(f"{key}_MetalMat", metal_path, roughness=0.38)
    metal_dark = make_texture_material(f"{key}_MetalDarkMat", metal_path, roughness=0.5)
    wood = make_texture_material(f"{key}_WoodMat", wood_path, roughness=0.78)

    # Stump base
    add_box("Stump", (0.46, 0.44, 0.24), (0, 0, 0.12), wood, root, bevel=0.035)
    add_box(
        "StumpBand", (0.49, 0.47, 0.055), (0, 0, 0.16), metal_dark, root, bevel=0.01
    )
    # Anvil silhouette
    add_box(
        "AnvilFoot", (0.56, 0.36, 0.09), (0, 0, 0.285), metal_dark, root, bevel=0.018
    )
    add_box("AnvilWaist", (0.28, 0.25, 0.20), (0, 0, 0.425), metal, root, bevel=0.02)
    add_box("AnvilTop", (0.82, 0.34, 0.15), (0, 0, 0.60), metal, root, bevel=0.022)
    add_box(
        "AnvilFace",
        (0.78, 0.30, 0.035),
        (0, 0, 0.69),
        make_material(f"{key}_Face", IRON_LIGHT, roughness=0.28, metallic=0.65),
        root,
        bevel=0.008,
    )
    # Horn (tapered box on the right side)
    mesh = bpy.data.meshes.new("AnvilHornMesh")
    horn = bpy.data.objects.new("AnvilHorn", mesh)
    bpy.context.collection.objects.link(horn)
    horn.parent = root
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        t = v.co.x + 0.5
        v.co.x *= 0.30
        v.co.y *= 0.24 * (1.0 - 0.65 * t)
        v.co.z *= 0.11 * (1.0 - 0.55 * t)
    bm.to_mesh(mesh)
    bm.free()
    horn.location = (0.54, 0, 0.60)
    horn.data.materials.append(metal)
    export_model(key)


def build_workbench():
    key = "station_workbench"
    clear_scene()
    root = bpy.data.objects.new("WorkBenchRoot", None)
    bpy.context.collection.objects.link(root)

    wood_path = os.path.join(OUT_DIR, f"{key}_Wood.png")
    top_path = os.path.join(OUT_DIR, f"{key}_Top.png")
    metal_path = os.path.join(OUT_DIR, f"{key}_Metal.png")
    write_planks_texture(
        wood_path, WOOD_BASE, WOOD_DARK, WOOD_LIGHT, vertical=True, seeded=3
    )
    write_planks_texture(
        top_path, WOOD_LIGHT, WOOD_DARK, (0.82, 0.62, 0.42), vertical=False, seeded=4
    )
    write_metal_texture(metal_path, IRON, IRON_DARK, IRON_LIGHT, seeded=9)

    wood = make_texture_material(f"{key}_WoodMat", wood_path, roughness=0.78)
    top = make_texture_material(f"{key}_TopMat", top_path, roughness=0.72)
    metal = make_texture_material(f"{key}_MetalMat", metal_path, roughness=0.42)
    dark = make_material(f"{key}_Dark", WOOD_DARK, roughness=0.82)

    # Thick tabletop + front apron
    add_box("BenchTop", (0.98, 0.56, 0.10), (0, 0, 0.66), top, root, bevel=0.018)
    add_box(
        "BenchApron", (0.86, 0.09, 0.12), (0, -0.225, 0.56), wood, root, bevel=0.012
    )
    # Four sturdy legs + lower shelf stretcher
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(
                f"BenchLeg_{sx}_{sy}",
                (0.11, 0.11, 0.58),
                (sx * 0.39, sy * 0.20, 0.32),
                wood,
                root,
                bevel=0.015,
            )
    add_box(
        "BenchStretcher", (0.82, 0.08, 0.07), (0, 0.20, 0.22), wood, root, bevel=0.01
    )
    add_box("BenchShelf", (0.80, 0.34, 0.045), (0, 0, 0.145), dark, root, bevel=0.008)
    # Tools / vise / plank on top for a readable 3D silhouette
    add_box(
        "ViseBase", (0.18, 0.20, 0.09), (0.30, -0.10, 0.755), metal, root, bevel=0.015
    )
    add_box(
        "ViseJaw", (0.07, 0.24, 0.16), (0.37, -0.10, 0.82), metal, root, bevel=0.012
    )
    add_box(
        "ViseScrew", (0.20, 0.055, 0.055), (0.46, -0.10, 0.775), dark, root, bevel=0.008
    )
    add_box(
        "PlankStack", (0.38, 0.24, 0.055), (-0.24, 0.06, 0.735), top, root, bevel=0.008
    )
    add_box(
        "SawBlade", (0.35, 0.045, 0.075), (-0.06, -0.11, 0.79), metal, root, bevel=0.006
    )
    add_box(
        "SawHandle", (0.14, 0.07, 0.12), (-0.27, -0.11, 0.80), dark, root, bevel=0.012
    )
    # Front pixel-art workbench emblem decal on the apron
    front_path = os.path.join(OUT_DIR, f"{key}_Front.png")
    write_front_texture(front_path, 36, WOOD_DARK)
    front = make_texture_material(f"{key}_FrontMat", front_path, roughness=0.76)
    add_front_decal("WorkBenchFrontArt", 0.50, 0.281, -0.276, 0.565, front, root)
    export_model(key)


def build_table():
    key = "furniture_woodentable"
    clear_scene()
    root = bpy.data.objects.new("TableRoot", None)
    bpy.context.collection.objects.link(root)
    wood_path = os.path.join(OUT_DIR, f"{key}_Wood.png")
    top_path = os.path.join(OUT_DIR, f"{key}_Top.png")
    write_planks_texture(
        wood_path, WOOD_BASE, WOOD_DARK, WOOD_LIGHT, vertical=True, seeded=1
    )
    write_planks_texture(
        top_path, WOOD_LIGHT, WOOD_DARK, (0.80, 0.59, 0.39), vertical=False, seeded=5
    )
    wood = make_texture_material(f"{key}_WoodMat", wood_path, roughness=0.78)
    top = make_texture_material(f"{key}_TopMat", top_path, roughness=0.72)
    add_box("TableTop", (0.94, 0.58, 0.10), (0, 0, 0.66), top, root, bevel=0.02)
    add_box("TableApron", (0.84, 0.48, 0.10), (0, 0, 0.565), wood, root, bevel=0.012)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(
                f"TableLeg_{sx}_{sy}",
                (0.11, 0.11, 0.54),
                (sx * 0.36, sy * 0.19, 0.27),
                wood,
                root,
                bevel=0.015,
            )
    add_box("TableBrace", (0.72, 0.06, 0.06), (0, 0.19, 0.20), wood, root, bevel=0.008)
    export_model(key)


def build_chair():
    key = "furniture_woodenchair"
    clear_scene()
    root = bpy.data.objects.new("ChairRoot", None)
    bpy.context.collection.objects.link(root)
    wood_path = os.path.join(OUT_DIR, f"{key}_Wood.png")
    seat_path = os.path.join(OUT_DIR, f"{key}_Seat.png")
    write_planks_texture(
        wood_path, WOOD_BASE, WOOD_DARK, WOOD_LIGHT, vertical=True, seeded=6
    )
    write_planks_texture(
        seat_path, WOOD_LIGHT, WOOD_DARK, (0.80, 0.59, 0.39), vertical=False, seeded=8
    )
    wood = make_texture_material(f"{key}_WoodMat", wood_path, roughness=0.78)
    seat = make_texture_material(f"{key}_SeatMat", seat_path, roughness=0.72)
    add_box("ChairSeat", (0.52, 0.50, 0.10), (0, 0, 0.46), seat, root, bevel=0.018)
    for sx in (-1, 1):
        for sy in (-1, 1):
            add_box(
                f"ChairLeg_{sx}_{sy}",
                (0.09, 0.09, 0.42),
                (sx * 0.20, sy * 0.18, 0.21),
                wood,
                root,
                bevel=0.012,
            )
    # Backrest posts + slats
    for sx in (-1, 1):
        add_box(
            f"ChairBackPost_{sx}",
            (0.09, 0.09, 0.48),
            (sx * 0.20, 0.20, 0.72),
            wood,
            root,
            bevel=0.012,
        )
    add_box(
        "ChairBackTop", (0.50, 0.09, 0.14), (0, 0.20, 0.90), wood, root, bevel=0.015
    )
    add_box("ChairBackMid", (0.40, 0.06, 0.13), (0, 0.20, 0.70), wood, root, bevel=0.01)
    export_model(key)


def build_door():
    key = "furniture_woodendoor"
    clear_scene()
    root = bpy.data.objects.new("DoorRoot", None)
    bpy.context.collection.objects.link(root)
    front_path = os.path.join(OUT_DIR, f"{key}_Front.png")
    side_path = os.path.join(OUT_DIR, f"{key}_Side.png")
    write_front_texture(front_path, 25, WOOD_DARK)
    write_planks_texture(
        side_path, WOOD_BASE, WOOD_DARK, WOOD_LIGHT, vertical=True, seeded=11
    )
    front = make_texture_material(f"{key}_FrontMat", front_path, roughness=0.75)
    side = make_texture_material(f"{key}_SideMat", side_path, roughness=0.78)
    metal = make_material(
        f"{key}_Metal", (0.58, 0.58, 0.62), roughness=0.35, metallic=0.65
    )
    # Slab body with wood sides; front/back carry the authentic vanilla door pixel art.
    add_box("DoorSlab", (0.68, 0.10, 1.46), (0, 0, 0.73), side, root, bevel=0.015)
    add_front_decal("DoorFrontArt", 0.66, 1.44, -0.055, 0.74, front, root)
    # Door handle on both faces
    add_box(
        "DoorHandleL", (0.07, 0.035, 0.15), (0.21, -0.07, 0.78), metal, root, bevel=0.01
    )
    add_box(
        "DoorHandleR", (0.07, 0.035, 0.15), (0.21, 0.07, 0.78), metal, root, bevel=0.01
    )
    export_model(key)


def build_platform():
    key = "furniture_woodplatform"
    clear_scene()
    root = bpy.data.objects.new("PlatformRoot", None)
    bpy.context.collection.objects.link(root)
    wood_path = os.path.join(OUT_DIR, f"{key}_Wood.png")
    top_path = os.path.join(OUT_DIR, f"{key}_Top.png")
    write_planks_texture(
        wood_path, WOOD_BASE, WOOD_DARK, WOOD_LIGHT, vertical=True, seeded=12
    )
    write_planks_texture(
        top_path, WOOD_LIGHT, WOOD_DARK, (0.80, 0.59, 0.39), vertical=False, seeded=3
    )
    wood = make_texture_material(f"{key}_WoodMat", wood_path, roughness=0.78)
    top = make_texture_material(f"{key}_TopMat", top_path, roughness=0.72)
    add_box("PlatformSlab", (0.88, 0.48, 0.075), (0, 0, 0.125), top, root, bevel=0.012)
    for sx in (-1, 1):
        add_box(
            f"PlatformBracket{sx}",
            (0.10, 0.42, 0.085),
            (sx * 0.35, 0, 0.055),
            wood,
            root,
            bevel=0.012,
        )
    add_box(
        "PlatformCenterBeam", (0.76, 0.08, 0.07), (0, 0, 0.06), wood, root, bevel=0.01
    )
    export_model(key)


def main():
    build_furnace()
    build_anvil()
    build_workbench()
    build_table()
    build_chair()
    build_door()
    build_platform()


if __name__ == "__main__":
    main()
