"""Blender baker for fine-resolution dual-state 3D torches with per-3D-voxel Flame tagging."""

import json
from pathlib import Path

import bmesh
import bpy


def _lin(h):
    v = [int(h[k : k + 2], 16) / 255 for k in (0, 2, 4)]
    return tuple(
        c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in v
    ) + (int(h[6:], 16) / 255 if len(h) == 8 else 1.0,)


_FACES = (
    (1, 0, 0, ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1))),
    (-1, 0, 0, ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0))),
    (0, 1, 0, ((0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0))),
    (0, -1, 0, ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))),
    (0, 0, 1, ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1))),
    (0, 0, -1, ((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0))),
)


def _export_one(key, entries):
    """entries: list of [x, y, z, hex_color, is_flame] where (0,0) is exact center axis."""
    vox = {(x, y, z): (_lin(c), bool(fl)) for x, y, z, c, fl in entries}
    # Connected component audit
    todo = set(vox)
    components = []
    while todo:
        q = [todo.pop()]
        for x, y, z in q:
            for a, b, c, _ in _FACES:
                t = (x + a, y + b, z + c)
                if t in todo:
                    todo.remove(t)
                    q.append(t)
        components.append(len(q))

    verts = {}
    faces = []
    colors = []
    flame_faces = []
    for (x, y, z), (col, is_flame) in vox.items():
        for a, b, c, corners in _FACES:
            nb = (x + a, y + b, z + c)
            if nb in vox:
                continue
            if is_flame:
                flame_faces.append(len(faces))
            faces.append(
                [
                    verts.setdefault(
                        (x + u - 0.5, y + v - 0.5, float(z + t)), len(verts)
                    )
                    for u, v, t in corners
                ]
            )
            colors.extend([col] * 4)

    mesh = bpy.data.meshes.new("TorchVoxel")
    mesh.from_pydata(list(verts), [], faces)
    mesh.update()

    bm = bmesh.new()
    bm.from_mesh(mesh)
    bad_edges = sum(not e.is_manifold or not e.is_contiguous for e in bm.edges)
    bad_verts = sum(not v.is_manifold for v in bm.verts)
    vol = round(bm.calc_volume(signed=True), 3)
    bm.free()

    attr = mesh.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
    for slot, color in zip(attr.data, colors):
        slot.color = color

    mat_shaft = bpy.data.materials.new("Pixels")
    mat_shaft.use_nodes = True
    tree = mat_shaft.node_tree
    vc = tree.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Color"
    bsdf = tree.nodes.get("Principled BSDF")
    tree.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    if any(not fl and col[3] < 1.0 for col, fl in vox.values()):
        mat_shaft.surface_render_method = "BLENDED"
        tree.links.new(vc.outputs["Alpha"], bsdf.inputs["Alpha"])
    mesh.materials.append(mat_shaft)

    if flame_faces:
        mat_flame = bpy.data.materials.new("Flame")
        mat_flame.use_nodes = True
        ftree = mat_flame.node_tree
        fvc = ftree.nodes.new("ShaderNodeVertexColor")
        fvc.layer_name = "Color"
        fbsdf = ftree.nodes.get("Principled BSDF")
        ftree.links.new(fvc.outputs["Color"], fbsdf.inputs["Base Color"])
        if any(fl and col[3] < 1.0 for col, fl in vox.values()):
            mat_flame.surface_render_method = "BLENDED"
            ftree.links.new(fvc.outputs["Alpha"], fbsdf.inputs["Alpha"])
        fcols = [col for col, fl in vox.values() if fl]
        avg = [sum(c[j] for c in fcols) / max(1, len(fcols)) for j in range(3)]
        m = max(avg) or 1.0
        fbsdf.inputs["Emission Color"].default_value = (
            avg[0] / m,
            avg[1] / m,
            avg[2] / m,
            1.0,
        )
        fbsdf.inputs["Emission Strength"].default_value = 0.55
        mesh.materials.append(mat_flame)
        for fi in flame_faces:
            mesh.polygons[fi].material_index = 1

    ob = bpy.data.objects.new(f"Item_{key}", mesh)
    bpy.context.scene.collection.objects.link(ob)
    return {
        "components": len(components),
        "voxels": len(vox),
        "triangles": len(faces) * 2,
        "bad_edges": bad_edges,
        "bad_vertices": bad_verts,
        "volume": vol,
        "has_flame": bool(flame_faces),
    }


def main():
    data = json.loads(Path("voxels_fine.json").read_text())
    checks = {}
    for key, entries in data.items():
        bpy.ops.wm.read_factory_settings(use_empty=True)
        checks[key] = _export_one(key, entries)
        bpy.ops.export_scene.gltf(
            filepath=str(Path.cwd() / f"{key}.glb"),
            export_format="GLB",
        )
    Path("checks.json").write_text(json.dumps(checks, indent=2))


if __name__ == "__main__":
    main()
