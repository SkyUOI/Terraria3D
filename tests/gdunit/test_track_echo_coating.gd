extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-TRACK-ECHO-COATING-VARIANTS:
# EchoCoating swaps placed 36-frame tracks to their appended coated variants while
# keeping track identity/frame/axis, surviving reframe/hammer and save/reload.

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _reset_state() -> void:
	if FileAccess.file_exists(_state_path()):
		DirAccess.remove_absolute(_state_path())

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

func _clear_area(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _select(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return bool(player.SelectItemById(item_id))

func test_echo_coated_track_variants_survive_reframe_hammer_and_reload() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 14, 4)
	_clear_area(tool, base, 12, -3, 8, 6)

	var left := base
	var mid := base + Vector3i.RIGHT
	var right := base + Vector3i.RIGHT * 2
	for cell in [left, mid]:
		assert_bool(_select(player, "MinecartTrack")).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).is_true()
	assert_int(spec.TrackFrameAtForTest(left)).is_equal(2)
	assert_int(spec.TrackFrameAtForTest(mid)).is_equal(3)

	# Echo-coat the right end; model changes to the coated frame variant while
	# block identity/frame decode stay intact.
	var base_model_right: int = int(spec.TrackFrameModelForTest("MinecartTrack", false, 3))
	player.SetBlockPaintColorForTest(mid, 5, 2)
	var coated_right: int = int(world.GetVoxelModel(mid))
	assert_bool(coated_right != base_model_right).override_failure_message(
		"EchoCoating must swap track frame 3 to its coated variant").is_true()
	assert_str(str(world.GetVoxelBlockId(mid))).is_equal("MinecartTrack")
	assert_int(spec.TrackFrameAtForTest(mid)).is_equal(3)
	assert_bool(spec.TrackAlongZAtForTest(mid)).is_false()

	# Placing a neighbor re-frames the coated track (3 -> 1) and must retain coating.
	assert_bool(_select(player, "MinecartTrack")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(right)).is_true()
	assert_int(spec.TrackFrameAtForTest(mid)).is_equal(1)
	var expected_base_mid: int = int(spec.TrackFrameModelForTest("MinecartTrack", false, 1))
	assert_int(int(world.GetVoxelModel(mid))).override_failure_message(
		"Reframe must preserve echo coating on the new frame").is_not_equal(expected_base_mid)
	assert_str(str(world.GetVoxelBlockId(mid))).is_equal("MinecartTrack")

	# Coated left end hammer cycle 2 -> 14 retains coating on the hammered frame.
	player.SetBlockPaintColorForTest(left, 5, 2)
	var base_model_left2: int = int(spec.TrackFrameModelForTest("MinecartTrack", false, 2))
	assert_int(int(world.GetVoxelModel(left))).is_not_equal(base_model_left2)
	assert_bool(_select(player, "WoodenHammer")).is_true()
	assert_bool(player.HammerVoxelAt(left)).is_true()
	assert_int(spec.TrackFrameAtForTest(left)).is_equal(14)
	var base_model_left14: int = int(spec.TrackFrameModelForTest("MinecartTrack", false, 14))
	assert_int(int(world.GetVoxelModel(left))).override_failure_message(
		"Hammer frame cycle must preserve echo coating").is_not_equal(base_model_left14)

	# Save/reload keeps the exact coated model IDs.
	var saved_right: int = int(world.GetVoxelModel(mid))
	var saved_left: int = int(world.GetVoxelModel(left))
	world.SaveAllState()
	await get_tree().process_frame
	var saved_models := {}
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(_state_path()))
	if parsed is Dictionary:
		for edit in parsed.get("VoxelEdits", []):
			if edit is Dictionary:
				saved_models[Vector3i(int(edit.get("X", 0)), int(edit.get("Y", 0)), int(edit.get("Z", 0)))] = int(edit.get("ModelId", -1))
	assert_int(int(saved_models.get(mid, -1))).is_equal(saved_right)
	assert_int(int(saved_models.get(left, -1))).is_equal(saved_left)
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	var spec2 = player2.SpecialEquip
	assert_int(int(world2.GetVoxelModel(mid))).is_equal(saved_right)
	assert_int(int(world2.GetVoxelModel(left))).is_equal(saved_left)
	assert_int(spec2.TrackFrameAtForTest(mid)).is_equal(1)
	assert_int(spec2.TrackFrameAtForTest(left)).is_equal(14)
	assert_str(str(world2.GetVoxelBlockId(mid))).is_equal("MinecartTrack")
	assert_str(str(world2.GetVoxelBlockId(left))).is_equal("MinecartTrack")

	# Clearing EchoCoating restores the uncoated frame model.
	player2.SetBlockPaintColorForTest(mid, 0, 0)
	assert_int(int(world2.GetVoxelModel(mid))).is_equal(expected_base_mid)
	assert_int(spec2.TrackFrameAtForTest(mid)).is_equal(1)
	await Helper.dispose_world(self, world2)
	_reset_state()
