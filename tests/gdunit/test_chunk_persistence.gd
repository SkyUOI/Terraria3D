extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression: the live VoxelTerrain must use a persistent chunk stream.
# Without `Terrain.Stream`, unloading a chunk and coming back re-runs the generator
# and overwrites player-built blocks with natural terrain.
# These tests bypass WorldPersistence.RecordVoxelEdit on purpose so only the chunk
# stream can restore the edit.

const CHUNK_REGION_DIR := "user://Worlds/Test/Chunks/regions/lod0"
const STATE_PATH := "user://Worlds/Test/world_state.json"

func _remove_tree(path: String) -> void:
	var absolute := ProjectSettings.globalize_path(path)
	if not DirAccess.dir_exists_absolute(absolute):
		return
	var dir := DirAccess.open(absolute)
	if dir == null:
		return
	dir.list_dir_begin()
	var name := dir.get_next()
	while name != "":
		if name != "." and name != "..":
			var child := absolute.path_join(name)
			if dir.current_is_dir():
				_remove_tree(child)
			else:
				DirAccess.remove_absolute(child)
		name = dir.get_next()
	dir.list_dir_end()
	DirAccess.remove_absolute(absolute)

func _clean_test_world() -> void:
	_remove_tree("user://Worlds/Test/Chunks")
	var state := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state):
		DirAccess.remove_absolute(state)

func _region_files() -> Array:
	var files := []
	var absolute := ProjectSettings.globalize_path(CHUNK_REGION_DIR)
	if not DirAccess.dir_exists_absolute(absolute):
		return files
	var dir := DirAccess.open(absolute)
	if dir == null:
		return files
	dir.list_dir_begin()
	var name := dir.get_next()
	while name != "":
		if name.ends_with(".vxr"):
			files.append(name)
		name = dir.get_next()
	dir.list_dir_end()
	return files

func _raw_block_cell(world: Node, player: CharacterBody3D) -> Vector3i:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	return base + Vector3i(2, 6, 2)

func _wait_voxel(world: Node, cell: Vector3i, expected: int, timeout_sec: float = 20.0) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		var tool = world.Terrain.get_voxel_tool()
		if tool != null:
			if tool.is_area_editable(AABB(Vector3(cell.x, cell.y, cell.z), Vector3.ONE)) \
				and int(tool.get_voxel(cell)) == expected:
				return true
		await get_tree().create_timer(0.05).timeout
	return false

func test_terrain_stream_persists_raw_voxel_edit_across_world_reload() -> void:
	_clean_test_world()
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	assert_bool(holder.is_empty()).is_false()
	var world: Node = holder["world"]
	var player: CharacterBody3D = holder["player"]
	assert_object(world.Terrain.stream).override_failure_message(
		"VoxelTerrain.stream must be attached to the WorldSaver chunk stream.").is_not_null()

	var tool = world.Terrain.get_voxel_tool()
	var cell := _raw_block_cell(world, player)
	var model := int(world.GetBlockModel("GrayBrick"))
	assert_int(model).is_greater(0)
	tool.set_voxel(cell, model)
	# No RecordVoxelEdit: only the chunk stream can bring this block back.
	assert_bool(world.HasRecordedVoxelEditForTest(cell)).is_false()
	world.SaveAllState()
	await get_tree().process_frame
	assert_bool(_region_files().size() > 0).override_failure_message(
		"SaveAllState must write modified chunks into region files.").is_true()
	await Helper.dispose_world(self, world)

	# Re-enter the same world; the saved chunk should be loaded instead of regenerated.
	var holder2: Dictionary = await Helper.spawn_clean_world(self, true)
	assert_bool(holder2.is_empty()).is_false()
	var world2: Node = holder2["world"]
	assert_bool(await _wait_voxel(world2, cell, model)).override_failure_message(
		"Saved chunk block was overwritten after world reload.").is_true()
	assert_bool(world2.HasRecordedVoxelEditForTest(cell)).is_false()
	await Helper.dispose_world(self, world2)
	_clean_test_world()

func test_in_session_chunk_unload_and_reload_keeps_player_edit() -> void:
	_clean_test_world()
	var holder: Dictionary = await Helper.spawn_clean_world(self, true)
	assert_bool(holder.is_empty()).is_false()
	var world: Node = holder["world"]
	var player: CharacterBody3D = holder["player"]
	var viewer = world.get_node("Player/VoxelViewer")
	var tool = world.Terrain.get_voxel_tool()

	# Pick a cell far enough from the player to be unloaded when view distance shrinks,
	# while still loaded at the default view distance.
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := base + Vector3i(80, 16, 0)
	var model := int(world.GetBlockModel("GoldBrick"))
	assert_int(model).is_greater(0)
	var editable := false
	var deadline := Time.get_ticks_msec() + 20000
	while Time.get_ticks_msec() < deadline:
		if tool.is_area_editable(AABB(Vector3(cell.x, cell.y, cell.z), Vector3.ONE)):
			editable = true
			break
		await get_tree().create_timer(0.05).timeout
	assert_bool(editable).override_failure_message("Far test cell never became editable.").is_true()
	tool.set_voxel(cell, model)
	assert_int(int(tool.get_voxel(cell))).is_equal(model)
	assert_bool(world.HasRecordedVoxelEditForTest(cell)).is_false()

	var unloaded := [false]
	var block_pos := Vector3i(
		int(floor(float(cell.x) / 16.0)),
		int(floor(float(cell.y) / 16.0)),
		int(floor(float(cell.z) / 16.0)))
	world.Terrain.block_unloaded.connect(func(pos: Vector3i):
		if pos == block_pos:
			unloaded[0] = true)

	viewer.view_distance = 32
	var unload_deadline := Time.get_ticks_msec() + 15000
	while not unloaded[0] and Time.get_ticks_msec() < unload_deadline:
		await get_tree().process_frame
	assert_bool(unloaded[0]).override_failure_message(
		"Test chunk did not unload after shrinking VoxelViewer view distance.").is_true()

	viewer.view_distance = 128
	tool = world.Terrain.get_voxel_tool()
	assert_bool(await _wait_voxel(world, cell, model)).override_failure_message(
		"Chunk reload overwrote the player-edited block in the same session.").is_true()
	assert_bool(world.HasRecordedVoxelEditForTest(cell)).is_false()
	await Helper.dispose_world(self, world)
	_clean_test_world()
