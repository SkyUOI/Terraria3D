extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-PAIRED-BACKTRACK:
# Vanilla tile 314 stores FrontTrack (frameX) and BackTrack (frameY). Hammering a
# multi-option junction creates paired states; both layers are encoded in appended
# voxel models, survive echo coating/persistence/reload, and can be swapped by switches.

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

func _stage_mask23_junction(world: Node, player: CharacterBody3D, center: Vector3i) -> void:
	var cells := [
		center,
		center + Vector3i(-1, 1, 0),
		center + Vector3i(-1, 0, 0),
		center + Vector3i(-1, -1, 0),
		center + Vector3i(1, 0, 0),
	]
	for cell in cells:
		assert_bool(_select(player, "MinecartTrack")).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place track at %s" % str(cell)).is_true()

func test_hammer_paired_backtrack_echo_coating_and_reload() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 14, 4)
	_clear_area(tool, center, 6, -4, 6, 4)

	# Junction mask 23 (left up/mid/down + right mid): placement yields frame 1.
	_stage_mask23_junction(world, player, center)
	assert_int(spec.TrackFrameAtForTest(center)).override_failure_message(
		"mask23 placement should choose normal straight frame 1").is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(-1)

	# First hammer creates vanilla paired state (Front=1, Back=4).
	assert_bool(_select(player, "WoodenHammer")).is_true()
	assert_bool(player.HammerVoxelAt(center)).is_true()
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(4)
	var paired_1_4: int = int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 1, 4))
	assert_int(paired_1_4).override_failure_message(
		"Paired BackTrack model (1,4) must be registered").is_greater(0)
	assert_int(int(world.GetVoxelModel(center))).override_failure_message(
		"Paired frame model ID should encode both FrontTrack and BackTrack").is_equal(paired_1_4)
	assert_str(str(world.GetVoxelBlockId(center))).is_equal("MinecartTrack")

	# Echo coating preserves both layers and uses the appended coated paired model.
	player.SetBlockPaintColorForTest(center, 5, 2)
	var coated_1_4 := int(world.GetVoxelModel(center))
	assert_int(coated_1_4).override_failure_message(
		"Echo coating should swap to a distinct coated paired model").is_not_equal(paired_1_4)
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(4)
	assert_str(str(world.GetVoxelBlockId(center))).is_equal("MinecartTrack")

	# Next hammer -> paired (1,7), then (4,-1), then (4,1); coating follows every model.
	assert_bool(player.HammerVoxelAt(center)).is_true()
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(7)
	var paired_1_7: int = int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 1, 7))
	assert_int(paired_1_7).is_greater(0)
	assert_int(int(world.GetVoxelModel(center))).override_failure_message(
		"Hammer-created paired state must retain echo coating").is_not_equal(paired_1_7)

	assert_bool(player.HammerVoxelAt(center)).is_true()
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(-1)
	var single_4: int = int(spec.TrackFrameModelForTest("MinecartTrack", false, 4))
	assert_int(int(world.GetVoxelModel(center))).override_failure_message(
		"Single-frame result after hammer must retain echo coating").is_not_equal(single_4)

	assert_bool(player.HammerVoxelAt(center)).is_true()
	assert_int(spec.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec.TrackBackFrameAtForTest(center)).is_equal(1)
	var paired_4_1: int = int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 4, 1))
	assert_int(paired_4_1).is_greater(0)
	var saved_model := int(world.GetVoxelModel(center))
	assert_int(saved_model).is_not_equal(paired_4_1)

	# Persistence records the exact paired coated model ID.
	world.SaveAllState()
	await get_tree().process_frame
	var parsed = JSON.parse_string(FileAccess.get_file_as_string(_state_path()))
	var saved_models := {}
	if parsed is Dictionary:
		for edit in parsed.get("VoxelEdits", []):
			if edit is Dictionary:
				saved_models[Vector3i(int(edit.get("X", 0)), int(edit.get("Y", 0)), int(edit.get("Z", 0)))] = int(edit.get("ModelId", -1))
	assert_int(int(saved_models.get(center, -1))).override_failure_message(
		"Saved VoxelEdits must store the paired frame model ID").is_equal(saved_model)
	await Helper.dispose_world(self, world)

	var reloaded: Array = await _spawn_world(false)
	var world2: Node = reloaded[0]
	var player2: CharacterBody3D = reloaded[1]
	var spec2 = player2.SpecialEquip
	assert_int(int(world2.GetVoxelModel(center))).is_equal(saved_model)
	assert_int(spec2.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec2.TrackBackFrameAtForTest(center)).is_equal(1)
	assert_str(str(world2.GetVoxelBlockId(center))).is_equal("MinecartTrack")

	# Wire/switch pulse swaps a normal paired track Front <-> Back and retains coating.
	assert_bool(spec2.FlipTrackSwitchAtForTest(center)).override_failure_message(
		"Paired normal track switch toggle should succeed").is_true()
	assert_int(spec2.TrackFrameAtForTest(center)).is_equal(1)
	assert_int(spec2.TrackBackFrameAtForTest(center)).is_equal(4)
	assert_int(int(world2.GetVoxelModel(center))).override_failure_message(
		"Switch swap should keep echo coating on the swapped paired model").is_equal(coated_1_4)
	assert_bool(spec2.FlipTrackSwitchAtForTest(center)).is_true()
	assert_int(spec2.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec2.TrackBackFrameAtForTest(center)).is_equal(1)
	assert_int(int(world2.GetVoxelModel(center))).is_equal(saved_model)

	# Clearing echo coating restores the uncoated paired model with both frames intact.
	player2.SetBlockPaintColorForTest(center, 0, 0)
	assert_int(int(world2.GetVoxelModel(center))).is_equal(paired_4_1)
	assert_int(spec2.TrackFrameAtForTest(center)).is_equal(4)
	assert_int(spec2.TrackBackFrameAtForTest(center)).is_equal(1)
	await Helper.dispose_world(self, world2)
	_reset_state()
