extends SceneTree

# Headless Godot packer: converts .godot/bosses-batch1/*.glb -> res://src/entities/bosses/models/*.scn
# Usage: specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/voxel_batch/pack_bosses.gd -- <src_dir>

const NAME_MAP := {
	"BrainofCthulhu": "BrainOfCthulhu",
	"BrainofCthulhu_P2": "BrainOfCthulhu_P2",
	"EaterofWorldsHead": "EaterOfWorldsHead",
	"EaterofWorldsBody": "EaterOfWorldsBody",
	"EaterofWorldsTail": "EaterOfWorldsTail",
}

func _initialize():
	var args := OS.get_cmdline_user_args()
	var src_dir := ".godot/bosses-batch1"
	if args.size() > 0:
		src_dir = args[0]
	var out_dir := "res://src/entities/bosses/models"
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(out_dir))

	var manifest_path := src_dir.path_join("manifest.json")
	if not FileAccess.file_exists(manifest_path):
		push_error("Missing manifest: " + manifest_path)
		quit(1)
		return

	var names = JSON.parse_string(FileAccess.get_file_as_string(manifest_path))
	var packed_count := 0
	for raw_name in names:
		var glb_path := src_dir.path_join("%s.glb" % raw_name)
		var doc := GLTFDocument.new()
		var state := GLTFState.new()
		var err := doc.append_from_file(glb_path, state)
		if err != OK:
			push_error("Failed to load GLB: %s (err %d)" % [glb_path, err])
			quit(1)
			return
		var root := doc.generate_scene(state)
		if root == null:
			push_error("Null scene for: " + glb_path)
			quit(1)
			return
		var out_name: String = NAME_MAP.get(raw_name, raw_name)
		root.name = out_name
		_prepare_tree(root, root)
		var ps := PackedScene.new()
		var pack_err := ps.pack(root)
		if pack_err != OK:
			push_error("Pack failed for %s: %d" % [out_name, pack_err])
			quit(1)
			return
		var dst := "%s/%s.scn" % [out_dir, out_name]
		var save_err := ResourceSaver.save(ps, dst)
		if save_err != OK:
			push_error("Save failed for %s: %d" % [dst, save_err])
			quit(1)
			return
		root.free()
		packed_count += 1
		print("Packed Boss 3D: ", dst)

	print("Total Boss 3D scenes packed: ", packed_count)
	quit(0)

func _prepare_tree(node: Node, owner_root: Node):
	if node != owner_root:
		node.owner = owner_root
	if node is MeshInstance3D and node.mesh != null:
		for s in node.mesh.get_surface_count():
			var mat: Material = node.mesh.surface_get_material(s)
			if mat is BaseMaterial3D:
				mat.specular_mode = BaseMaterial3D.SPECULAR_DISABLED
				if mat.transparency != BaseMaterial3D.TRANSPARENCY_DISABLED:
					node.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	for c in node.get_children():
		_prepare_tree(c, owner_root)
