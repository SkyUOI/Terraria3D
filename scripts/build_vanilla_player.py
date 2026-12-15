"""
Build a pixel-faithful, modular 3D Terraria player directly from vanilla-resource/Images sprites
using Blender. Preserves the authentic 2D Terraria pixel silhouette, shading, and chibi proportions
while giving each layer sculpted 3D depth and composable armor slots.
"""

import os
import bpy
import bmesh
from mathutils import Vector

ROOT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
IMG_DIR = os.path.join(ROOT_DIR, "vanilla-resource", "Images")
OUT_DIR = os.path.join(ROOT_DIR, "resources", "model")
os.makedirs(OUT_DIR, exist_ok=True)

PIXEL_SIZE = (
    0.082  # 1 logical Terraria pixel (2x2 sprite pixels) = 8.2 cm -> ~1.95m tall
)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load_frame0_logical(filename):
    """Load frame 0 (top 40x56) and downsample 2x2 -> 20x28 logical Terraria pixel grid."""
    path = os.path.join(IMG_DIR, filename)
    img = bpy.data.images.load(path, check_existing=True)
    w, h = img.size[0], img.size[1]
    pixels = img.pixels[:]  # flat RGBA floats, bottom-up in Blender

    grid = {}  # (lx, ly) -> (r, g, b, a), ly=0 at top of frame0, ly=27 at bottom
    for ly in range(28):
        # Sprite y from top: py_top = ly * 2
        # In Blender bottom-up image: y = h - 1 - py_top
        py = h - 1 - (ly * 2)
        if py < 0 or py >= h:
            continue
        for lx in range(20):
            px = lx * 2
            if px >= w:
                continue
            idx = (py * w + px) * 4
            r, g, b, a = pixels[idx], pixels[idx + 1], pixels[idx + 2], pixels[idx + 3]
            if a > 0.5:
                grid[(lx, ly)] = (r, g, b, a)
    return grid


def tint_color(pixel_rgba, tint_rgb):
    return (
        min(1.0, pixel_rgba[0] * tint_rgb[0]),
        min(1.0, pixel_rgba[1] * tint_rgb[1]),
        min(1.0, pixel_rgba[2] * tint_rgb[2]),
        1.0,
    )


def make_vcol_material(name, roughness=0.68, metallic=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    links = mat.node_tree.links
    bsdf = nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic

    attr = nodes.new(type="ShaderNodeVertexColor")
    attr.layer_name = "Col"
    links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    return mat


def add_empty(name, location=(0, 0, 0), parent=None):
    empty = bpy.data.objects.new(name, None)
    empty.location = location
    bpy.context.collection.objects.link(empty)
    if parent is not None:
        empty.parent = parent
    return empty


def build_voxel_sculpture(
    name,
    grid,
    tint_rgb,
    depth_layers,
    y_offset=0.0,
    parent=None,
    mat=None,
    round_edges=True,
):
    """
    Convert a 20x28 logical pixel dict into a sculpted 3D voxel mesh with vertex colors.
    Center of sprite is lx=10, feet bottom is ly=27 -> Z = -1.0.
    """
    if not grid:
        return None

    mesh = bpy.data.meshes.new(name + "Mesh")
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if parent is not None:
        obj.parent = parent

    bm = bmesh.new()
    color_layer = bm.loops.layers.color.new("Col")

    # Compute 2D distance to edge for natural rounded 3D thickness (not a flat cardboard!)
    occupied = set(grid.keys())

    def is_interior(lx, ly):
        return (
            (lx - 1, ly) in occupied
            and (lx + 1, ly) in occupied
            and (lx, ly - 1) in occupied
            and (lx, ly + 1) in occupied
        )

    s = PIXEL_SIZE
    for (lx, ly), rgba in grid.items():
        col = tint_color(rgba, tint_rgb)
        # Convert sprite logical coords to Blender 3D coords:
        # X: centered at lx = 10
        # Z: feet at ly = 27 -> Z = -1.0 + (27 - ly) * s
        cx = (lx - 10.0 + 0.5) * s
        cz = -1.0 + (27.0 - ly + 0.5) * s

        # Sculpted thickness: interior pixels get full depth, silhouette pixels slightly tapered
        d = depth_layers * s
        if round_edges and not is_interior(lx, ly) and depth_layers > 2:
            d = max(1.5, depth_layers - 1.2) * s

        cy = y_offset * s
        ret = bmesh.ops.create_cube(bm, size=1.0)
        verts = ret["verts"]
        for v in verts:
            v.co = Vector(
                (
                    cx + v.co.x * s,
                    cy + v.co.y * d,
                    cz + v.co.z * s,
                )
            )

        # Assign vertex color to all loops of newly created faces
        vert_set = set(verts)
        for f in bm.faces:
            if f.verts[0] in vert_set:
                for loop in f.loops:
                    loop[color_layer] = col

    bm.to_mesh(mesh)
    bm.free()

    if mat is not None:
        obj.data.materials.append(mat)
    return obj


def build_vanilla_player():
    clear_scene()

    mat_matte = make_vcol_material("Mat_TerrariaPixel", roughness=0.72)
    mat_eye = make_vcol_material("Mat_TerrariaEye", roughness=0.25)

    # Classic Terraria default character colors (linear-friendly sRGB values)
    skin_tint = (0.98, 0.78, 0.62)
    hair_tint = (0.56, 0.28, 0.14)
    shirt_tint = (0.34, 0.66, 0.55)
    undershirt_tint = (0.50, 0.42, 0.34)
    pants_tint = (0.24, 0.36, 0.64)
    shoes_tint = (0.36, 0.22, 0.14)
    eye_white_tint = (0.98, 0.98, 1.0)
    eye_pupil_tint = (0.16, 0.34, 0.58)
    wood_armor_tint = (0.62, 0.40, 0.22)

    root = add_empty("RigRoot", (0, 0, 0))

    # ── Head Group (from vanilla Player_0_0, Player_0_1, Player_0_2, Player_Hair_1) ──
    head_grp = add_empty("HeadGroup", (0, 0, 0), parent=root)
    head_grid = load_frame0_logical("Player_0_0.png")
    eye_w_grid = load_frame0_logical("Player_0_1.png")
    eye_p_grid = load_frame0_logical("Player_0_2.png")
    hair_grid = load_frame0_logical("Player_Hair_1.png")

    build_voxel_sculpture(
        "Head",
        head_grid,
        skin_tint,
        depth_layers=5.0,
        y_offset=0.0,
        parent=head_grp,
        mat=mat_matte,
    )
    # Eyes protrude slightly on the front (-Y in Blender -> +Z in Godot)
    build_voxel_sculpture(
        "EyeWhite",
        eye_w_grid,
        eye_white_tint,
        depth_layers=0.6,
        y_offset=-2.55,
        parent=head_grp,
        mat=mat_eye,
        round_edges=False,
    )
    build_voxel_sculpture(
        "EyePupil",
        eye_p_grid,
        eye_pupil_tint,
        depth_layers=0.6,
        y_offset=-2.65,
        parent=head_grp,
        mat=mat_eye,
        round_edges=False,
    )

    hair_grp = add_empty("Hair_Default", (0, 0, 0), parent=head_grp)
    build_voxel_sculpture(
        "Hair_Mesh",
        hair_grid,
        hair_tint,
        depth_layers=5.8,
        y_offset=0.1,
        parent=hair_grp,
        mat=mat_matte,
    )

    # Modular Wood Helmet (from vanilla Armor_Head_5.png if present, else sculpted over head)
    wood_helm_grp = add_empty("Armor_WoodHelmet", (0, 0, 0), parent=head_grp)
    helm_grid = (
        load_frame0_logical("Armor_Head_5.png")
        if os.path.exists(os.path.join(IMG_DIR, "Armor_Head_5.png"))
        else hair_grid
    )
    build_voxel_sculpture(
        "WoodHelmet_Mesh",
        helm_grid,
        (1.0, 1.0, 1.0),
        depth_layers=6.0,
        y_offset=0.0,
        parent=wood_helm_grp,
        mat=mat_matte,
    )

    # ── Torso & Arms Group (from vanilla Player_0_3 & Player_0_6) ──
    torso_grp = add_empty("TorsoGroup", (0, 0, 0), parent=root)
    torso_base = load_frame0_logical("Player_0_3.png")
    shirt_grid = load_frame0_logical("Player_0_6.png")
    build_voxel_sculpture(
        "Torso_Base",
        torso_base,
        undershirt_tint,
        depth_layers=3.6,
        y_offset=0.0,
        parent=torso_grp,
        mat=mat_matte,
    )
    build_voxel_sculpture(
        "Torso_Shirt",
        shirt_grid,
        shirt_tint,
        depth_layers=4.0,
        y_offset=0.0,
        parent=torso_grp,
        mat=mat_matte,
    )

    wood_chest_grp = add_empty("Armor_WoodBreastplate", (0, 0, 0), parent=torso_grp)
    build_voxel_sculpture(
        "WoodBreastplate_Mesh",
        shirt_grid,
        wood_armor_tint,
        depth_layers=4.5,
        y_offset=0.0,
        parent=wood_chest_grp,
        mat=mat_matte,
    )

    # ── Legs & Shoes Group (from vanilla Player_0_10 & Player_0_11) ──
    legs_grp = add_empty("LegsGroup", (0, 0, 0), parent=root)
    pants_grid = load_frame0_logical("Player_0_10.png")
    shoes_grid = load_frame0_logical("Player_0_11.png")
    build_voxel_sculpture(
        "Legs_Pants",
        pants_grid,
        pants_tint,
        depth_layers=3.6,
        y_offset=0.0,
        parent=legs_grp,
        mat=mat_matte,
    )
    build_voxel_sculpture(
        "Legs_Shoes",
        shoes_grid,
        shoes_tint,
        depth_layers=4.0,
        y_offset=-0.1,
        parent=legs_grp,
        mat=mat_matte,
    )

    wood_greaves_grp = add_empty("Armor_WoodGreaves_Left", (0, 0, 0), parent=legs_grp)
    build_voxel_sculpture(
        "WoodGreaves_Mesh",
        pants_grid,
        wood_armor_tint,
        depth_layers=4.2,
        y_offset=0.0,
        parent=wood_greaves_grp,
        mat=mat_matte,
    )

    blend_path = os.path.join(OUT_DIR, "terraria_player.blend")
    glb_path = os.path.join(OUT_DIR, "terraria_player.glb")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.export_scene.gltf(
        filepath=glb_path, export_format="GLB", use_selection=False
    )
    print(
        f"Exported pixel-faithful vanilla Terraria player: {blend_path} and {glb_path}"
    )


if __name__ == "__main__":
    build_vanilla_player()
