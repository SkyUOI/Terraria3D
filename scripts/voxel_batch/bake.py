import bpy


def _lin(h):
    v = [int(h[k : k + 2], 16) / 255 for k in (0, 2, 4)]
    return tuple(
        c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in v
    ) + (int(h[6:], 16) / 255 if len(h) == 8 else 1.0,)


_F = (
    (1, 0, 0, ((1, 0, 0), (1, 1, 0), (1, 1, 1), (1, 0, 1))),
    (-1, 0, 0, ((0, 0, 0), (0, 0, 1), (0, 1, 1), (0, 1, 0))),
    (0, 1, 0, ((0, 1, 0), (0, 1, 1), (1, 1, 1), (1, 1, 0))),
    (0, -1, 0, ((0, 0, 0), (1, 0, 0), (1, 0, 1), (0, 0, 1))),
    (0, 0, 1, ((0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1))),
    (0, 0, -1, ((0, 0, 0), (0, 1, 0), (1, 1, 0), (1, 0, 0))),
)

import json
from pathlib import Path

import bmesh


def build(i, vox):
    w, _h = spec[str(i)]
    # Optional nonuniform Z cells at narrow diagonal joints.
    edges = slice_edges.get(str(i))
    todo = set(vox)
    components = []
    while todo:
        q = [todo.pop()]
        for x, y, z in q:
            for a, b, c, _ in _F:
                t = (x + a, y + b, z + c)
                if t in todo:
                    todo.remove(t)
                    q.append(t)
        components.append(len(q))
    verts, faces, colors = {}, [], []
    glowing = set(map(tuple, (panes or emission).get(str(i), [])))
    # The narrow edges of a door have their own palette in tile 10.
    profile = {(y, z): _lin(c) for y, z, c in edge_colors.get(str(i), [])}
    lit_faces = []
    for (x, y, z), col in vox.items():
        for a, b, c, corners in _F:
            if (x + a, y + b, z + c) in vox:
                continue
            if (x, z) in glowing:
                lit_faces.append(len(faces))
            faces.append(
                [
                    verts.setdefault(
                        (x + u - w / 2, y + v, edges[z + t] if edges else z + t),
                        len(verts),
                    )
                    for u, v, t in corners
                ]
            )
            face_color = col
            if a and profile:
                face_color = profile.get((y, int(edges[z]) if edges else z), col)
            colors.extend([face_color] * 4)
    m = bpy.data.meshes.new("Voxel")
    m.from_pydata(list(verts), [], faces)
    m.update()
    bm = bmesh.new()
    bm.from_mesh(m)
    print(
        "CHECK components",
        components,
        "bad edges",
        sum(not e.is_manifold or not e.is_contiguous for e in bm.edges),
        "bad verts",
        sum(not v.is_manifold for v in bm.verts),
        "volume",
        bm.calc_volume(signed=True),
    )
    checks[str(i)] = {
        "components": len(components),
        "voxels": len(vox),
        "triangles": len(faces) * 2,
        "bad_edges": sum(not e.is_manifold or not e.is_contiguous for e in bm.edges),
        "bad_vertices": sum(not v.is_manifold for v in bm.verts),
        "volume": round(bm.calc_volume(signed=True), 3),
    }
    if slice_edges:
        checks[str(i)]["expected_volume"] = (
            sum(edges[z + 1] - edges[z] for x, y, z in vox) if edges else len(vox)
        )
    bm.free()
    attr = m.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
    for slot, color in zip(attr.data, colors):
        slot.color = color
    mat = bpy.data.materials.new("Pixels")
    mat.use_nodes = True
    tree = mat.node_tree
    vc = tree.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Color"
    tree.links.new(
        vc.outputs["Color"], tree.nodes.get("Principled BSDF").inputs["Base Color"]
    )
    if any(color[3] < 1 for color in colors):
        mat.surface_render_method = "BLENDED"
        tree.links.new(
            vc.outputs["Alpha"], tree.nodes.get("Principled BSDF").inputs["Alpha"]
        )
    m.materials.append(mat)
    if lit_faces and panes:
        glass = mat.copy()
        glass.name = "GlassPane"
        m.materials.append(glass)
        for face in lit_faces:
            m.polygons[face].material_index = 1
    elif lit_faces:
        light = mat.copy()
        light.name = "Flame"
        shader = light.node_tree.nodes.get("Principled BSDF")
        tint = [
            sum(col[j] for (x, y, z), col in vox.items() if (x, z) in glowing)
            for j in range(3)
        ]
        shader.inputs["Emission Color"].default_value = (
            *[v / max(tint) for v in tint],
            1.0,
        )
        shader.inputs["Emission Strength"].default_value = 0.38
        m.materials.append(light)
        for face in lit_faces:
            m.polygons[face].material_index = 1
    ob = bpy.data.objects.new(f"Item_{i}", m)
    bpy.context.scene.collection.objects.link(ob)
    if glowing:
        # Local glTF coordinates after Blender Z-up to Godot Y-up conversion.
        ob["light_anchor"] = [
            sum(x + 0.5 - w / 2 for x, z in glowing) / len(glowing),
            sum(z + 0.5 for x, z in glowing) / len(glowing),
            0.0,
        ]
    return ob


spec = json.loads(Path("sizes.json").read_text())
panes = (
    json.loads(Path("panes.json").read_text()) if Path("panes.json").exists() else {}
)
emission = (
    json.loads(Path("emit.json").read_text()) if Path("emit.json").exists() else {}
)
slice_edges = (
    json.loads(Path("slice_edges.json").read_text())
    if Path("slice_edges.json").exists()
    else {}
)
edge_colors = (
    json.loads(Path("edge_colors.json").read_text())
    if Path("edge_colors.json").exists()
    else {}
)
checks = {}
for k, values in json.loads(Path("voxels.json").read_text()).items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    cells = {(x, y, z): _lin(c) for x, y, z, c in values}
    if Path("relic.flag").exists():
        import math

        edges = slice_edges.get(k, range(36))
        pedestal = {p: c for p, c in cells.items() if edges[p[2]] < 8}
        build(k, pedestal).name = "Pedestal"
        base_stats = checks[k]
        figure = build(k, {p: c for p, c in cells.items() if p not in pedestal})
        figure.name = "Relic"
        for key, value in base_stats.items():
            checks[k][key] += value
        # TileDrawing.DrawMasterTrophies, 4 source pixels, period 5 seconds.
        scene = bpy.context.scene
        scene.render.fps = 24
        scene.frame_start, scene.frame_end = 0, 120
        for frame in range(121):
            figure.location.z = 2 * math.sin(math.tau * frame / 120)
            figure.keyframe_insert(data_path="location", frame=frame)
        scene.frame_set(0)
    else:
        build(k, cells)
    bpy.ops.export_scene.gltf(
        filepath=str(Path.cwd() / f"{k}.glb"),
        export_format="GLB",
        export_extras=bool(emission),
    )
Path("checks.json").write_text(json.dumps(checks, indent=2))
