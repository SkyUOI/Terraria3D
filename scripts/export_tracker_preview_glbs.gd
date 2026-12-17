extends SceneTree
## Batch-export baked Godot ArrayMesh .res files (drops & placed furniture)
## to lightweight browser-previewable .glb files under .godot/tracker/preview_glbs/.
##
## Usage:
##   specified_godot/bin/godot.linuxbsd.editor.x86_64.mono --headless --script scripts/export_tracker_preview_glbs.gd

const SOURCE_DIRS := [
	"res://src/items/models",
	"res://src/furniture/placed",
]
const OUTPUT_DIR := ".godot/tracker/preview_glbs"


func _initialize() -> void:
	var out_abs := ProjectSettings.globalize_path("res://" + OUTPUT_DIR)
	DirAccess.make_dir_recursive_absolute(out_abs)

	var exported := 0
	var skipped := 0
	var failed := 0

	for src_res_dir: String in SOURCE_DIRS:
		var dir := DirAccess.open(src_res_dir)
		if dir == null:
			continue
		dir.list_dir_begin()
		while true:
			var fname := dir.get_next()
			if fname == "":
				break
			if dir.current_is_dir() or not fname.ends_with(".res"):
				continue
			var res_path: String = src_res_dir + "/" + fname
			var stem: String = fname.substr(0, fname.length() - 4)
			var out_path: String = out_abs + "/" + stem + ".glb"
			var src_abs: String = ProjectSettings.globalize_path(res_path)

			if FileAccess.file_exists(out_path):
				if FileAccess.get_modified_time(out_path) >= FileAccess.get_modified_time(src_abs):
					skipped += 1
					continue

			if _export_one(res_path, out_path):
				exported += 1
			else:
				failed += 1
		dir.list_dir_end()

	print("TRACKER_GLB_EXPORT exported=%d skipped=%d failed=%d out=%s" % [exported, skipped, failed, out_abs])
	quit(0 if failed == 0 else 1)


func _export_one(res_path: String, out_path: String) -> bool:
	var mesh := ResourceLoader.load(res_path)
	if not (mesh is Mesh):
		return false

	var root := Node3D.new()
	root.name = "PreviewRoot"
	var mi := MeshInstance3D.new()
	mi.name = "Model"
	mi.mesh = mesh
	root.add_child(mi)
	mi.owner = root

	var doc := GLTFDocument.new()
	var state := GLTFState.new()
	var err := doc.append_from_scene(root, state)
	var ok := false
	if err == OK:
		ok = doc.write_to_filesystem(state, out_path) == OK

	root.free()
	return ok
