extends SceneTree

# Headless Godot packer: converts .godot/tile-props-3d/*.json -> res://resources/tiles/models/*.res
# Builds indexed, CW-wound ArrayMesh resources in VoxelBlockyModelMesh [0, 1]^3 space whose UVs
# index the shared resources/tiles/models/props_palette.png (RGB=baked-AO color, A=emissive glow)
# so Godot Voxel Tools VoxelMesherBlocky preserves exact 24-bit colors across chunk baking.
#
# Usage:
#   specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_tile_props.gd

func _initialize() -> void:
	var src_dir := ".godot/tile-props-3d"
	var out_dir := "res://resources/tiles/models"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(out_dir))

	var manifest_path := src_dir.path_join("manifest.json")
	if not FileAccess.file_exists(manifest_path):
		push_error("Missing manifest: " + manifest_path)
		quit(1)
		return

	var names = JSON.parse_string(FileAccess.get_file_as_string(manifest_path))
	var packed := 0
	for name_raw in names:
		var prop_name := str(name_raw)
		var jpath := src_dir.path_join("%s.json" % prop_name)
		var data = JSON.parse_string(FileAccess.get_file_as_string(jpath))
		if typeof(data) != TYPE_DICTIONARY or not data.has("quads"):
			push_error("Invalid prop JSON: " + jpath)
			quit(1)
			return

		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		for q in data["quads"]:
			var vs: Array = q["v"]
			var na: Array = q["n"]
			var uv := Vector2(float(q["u"]), float(q["w"]))
			var n := Vector3(float(na[0]), float(na[1]), float(na[2])).normalized()
			var p0 := Vector3(float(vs[0][0]), float(vs[0][1]), float(vs[0][2]))
			var p1 := Vector3(float(vs[1][0]), float(vs[1][1]), float(vs[1][2]))
			var p2 := Vector3(float(vs[2][0]), float(vs[2][1]), float(vs[2][2]))
			var p3 := Vector3(float(vs[3][0]), float(vs[3][1]), float(vs[3][2]))
			_add_tri(st, p0, p1, p2, n, uv)
			_add_tri(st, p0, p2, p3, n, uv)

		st.index()
		st.generate_tangents()
		var mesh: ArrayMesh = st.commit()
		var dst := "%s/%s.res" % [out_dir, prop_name]
		var err := ResourceSaver.save(mesh, dst)
		if err != OK:
			push_error("Failed to save %s: err %d" % [dst, err])
			quit(1)
			return
		packed += 1
		print("Packed 3D Tile Prop: %s (%d quads)" % [dst, data["quads"].size()])

	print("Total 3D Tile Props packed: %d" % packed)
	quit(0)

func _add_tri(st: SurfaceTool, a: Vector3, b: Vector3, c: Vector3,
		normal: Vector3, uv: Vector2) -> void:
	# Match VoxelBlockyModelMesh clockwise front-face convention (same as BlockPalette.AddTriangle)
	if (b - a).cross(c - a).dot(normal) > 0.0:
		var tmp := b
		b = c
		c = tmp
	st.set_normal(normal)
	st.set_uv(uv)
	st.add_vertex(a)
	st.set_normal(normal)
	st.set_uv(uv)
	st.add_vertex(b)
	st.set_normal(normal)
	st.set_uv(uv)
	st.add_vertex(c)
