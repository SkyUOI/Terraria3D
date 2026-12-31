extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-CORNER-PAIRED:
# A paired Front/Back track converted into a 3D dual-axis corner must keep its
# paired state and stored axis in an appended corner model, survive echo coating,
# wire switch swaps and save/reload, then return to a paired single-axis model
# when the perpendicular branch is removed.

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _reset_state() -> void:
	var path := _state_path()
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)

func _spawn_world(clear_state: bool = true) -> Array:
	if clear_state:
		_reset_state()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _select(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return bool(player.SelectItemById(item_id))

func _clear_area(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place(player: CharacterBody3D, cell: Vector3i, item_id: String) -> bool:
	if not _select(player, item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func test_paired_track_survives_corner_conversion_switch_reload_and_unbranch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(6, 14, 6)
	_clear_area(tool, center, 8, -4, 6, 6)

	# Mask 23 junction: hammer creates paired (Front=1, Back=4) along X.
	for cell in [
		center,
		center + Vector3i(-1, 1, 0),
		center + Vector3i(-1, 0, 0),
		center + Vector3i(-1, -1, 0),
		center + Vector3i(1, 0, 0),
	]:
		assert_bool(_place(player, cell, "MinecartTrack")).override_failure_message(
			"Could not stage junction cell %s" % str(cell)).is_true()
	assert_bool(_select(player, "WoodenHammer")).is_true()
	assert_bool(player.HammerVoxelAt(center)).is_true()
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(4)

	# Adding a +Z branch turns the cell into a legacy X/Z corner mask 7.
	var branch := center + Vector3i(0, 0, 1)
	assert_bool(_place(player, branch, "MinecartTrack")).override_failure_message(
		"Could not add +Z corner branch").is_true()
	assert_bool(spec.HasTrackCornerPairedAtForTest(center)).override_failure_message(
		"Corner conversion must use a corner-paired model carrying Front/Back").is_true()
	assert_int(spec.TrackCornerMaskAtForTest(center)).is_equal(7)
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(4)
	assert_bool(spec.TrackAlongZAtForTest(center)).is_false()
	var corner_1_4: int = int(spec.TrackCornerPairedModelForTest("MinecartTrack", false, 7, 1, 4))
	assert_int(corner_1_4).override_failure_message(
		"Corner paired model (mask7 axis X front1 back4) must be registered").is_greater(0)
	assert_int(int(world.GetVoxelModel(center))).override_failure_message(
		"Corner cell should encode the corner-paired model").is_equal(corner_1_4)

	# Echo coating keeps the corner-paired state in its appended coated variant.
	player.SetBlockPaintColorForTest(center, 5, 2)
	var coated_corner := int(world.GetVoxelModel(center))
	assert_int(coated_corner).is_not_equal(corner_1_4)
	assert_bool(spec.HasTrackCornerPairedAtForTest(center)).is_true()
	assert_int(spec.TrackCornerMaskAtForTest(center)).is_equal(7)
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(4)

	# Wire pulse swaps the paired corner Front/Back (1,4) -> (4,1).
	assert_bool(spec.FlipTrackSwitchAtForTest(center)).override_failure_message(
		"Wire/switch pulse should flip a paired normal corner").is_true()
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(1)
	var corner_4_1: int = int(spec.TrackCornerPairedModelForTest("MinecartTrack", false, 7, 4, 1))
	assert_int(int(world.GetVoxelModel(center))).is_not_equal(corner_4_1)
	assert_bool(spec.HasTrackCornerPairedAtForTest(center)).is_true()
	var saved_model := int(world.GetVoxelModel(center))

	# Persistence stores the exact corner-paired coated model ID.
	world.SaveAllState()
	await get_tree().process_frame
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(_state_path()))
	var saved_models := {}
	if parsed is Dictionary:
		for edit in parsed.get("VoxelEdits", []):
			if edit is Dictionary:
				saved_models[Vector3i(int(edit.get("X", 0)), int(edit.get("Y", 0)), int(edit.get("Z", 0)))] = int(edit.get("ModelId", -1))
	assert_int(int(saved_models.get(center, -1))).is_equal(saved_model)
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	var spec2 = player2.SpecialEquip
	assert_int(int(world2.GetVoxelModel(center))).is_equal(saved_model)
	assert_bool(spec2.HasTrackCornerPairedAtForTest(center)).is_true()
	assert_int(spec2.TrackCornerMaskAtForTest(center)).is_equal(7)
	assert_int(spec2.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec2.TrackBackFrameAtForTest(center)).is_equal(1)
	assert_bool(spec2.TrackAlongZAtForTest(center)).is_false()

	# Removing the +Z branch converts the corner back to a paired X-axis model,
	# still retaining Front=4/Back=1 and its echo coating.
	var tool2 = world2.Terrain.get_voxel_tool()
	var branch2 := center + Vector3i(0, 0, 1)
	assert_bool(_select(player2, "IronPickaxe")).is_true()
	for _i in range(4):
		if int(tool2.get_voxel(branch2)) == 0:
			break
		player2.HitVoxelWithTool(branch2, "IronPickaxe")
	assert_int(int(tool2.get_voxel(branch2))).is_equal(0)
	assert_bool(spec2.HasTrackCornerPairedAtForTest(center)).override_failure_message(
		"Branch removal should leave a normal paired model, not corner-paired").is_false()
	assert_int(spec2.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec2.TrackBackFrameAtForTest(center)).is_equal(1)
	var paired_4_1: int = int(spec2.TrackFrameModelForTest("MinecartTrack", false, 4))
	var paired_model: int = int(spec2.TrackPairedFrameModelForTest("MinecartTrack", false, 4, 1))
	assert_int(int(world2.GetVoxelModel(center))).override_failure_message(
		"Unbranched paired track must keep echo coating").is_not_equal(paired_model)
	assert_int(int(world2.GetVoxelModel(center))).is_not_equal(paired_4_1)
	await Helper.dispose_world(self, world2)
	_reset_state()
