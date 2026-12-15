extends SceneTree

# Run this check with the actual project binary, not the system Godot installation.
func _initialize():
	var pins = JSON.parse_string(FileAccess.get_file_as_string("res://specified_godot.lock"))
	var godot = Engine.get_version_info()
	var voxel = Engine.get_singleton("VoxelEngine")
	if voxel == null or not ClassDB.class_exists("CSharpScript"):
		push_error("Godot must include both the voxel module and .NET.")
		quit(1)
		return
	print("Godot ", godot.string, " ", godot.hash)
	print("Voxel ", voxel.get_version_v(), " ", voxel.get_version_status(), " ", voxel.get_version_git_hash())
	if pins == null or godot.hash != pins.godot.hash or voxel.get_version_git_hash() != pins.voxel.hash:
		push_error("Engine and voxel revisions must match specified_godot.lock.")
		quit(1)
		return
	var buffer = ClassDB.instantiate("VoxelBuffer")
	buffer.create(16, 16, 16)
	buffer.fill_area(3, Vector3i.ZERO, Vector3i(16, 4, 16), 0)
	if buffer.get_voxel(15, 3, 15, 0) != 3 or buffer.get_voxel(0, 4, 0, 0) != 0:
		push_error("VoxelBuffer type channel failed its round trip.")
		quit(1)
		return
	print("Engine smoke passed")
	quit()
