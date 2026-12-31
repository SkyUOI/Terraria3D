extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-PRESSURE-PAD-PLACEMENT-SUPPORT:
# Vanilla WorldGen.CheckProjectilePressurePad neighbor framing for tile 442:
# support loss reorients the pad to another valid face or removes/drops it.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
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

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _clear_arena(tool, base: Vector3i) -> void:
	for x in range(-3, 4):
		for y in range(-3, 5):
			for z in range(-3, 4):
				tool.set_voxel(base + Vector3i(x, y, z), 0)

func test_pad_reorients_on_support_loss_and_drops_when_unsupported() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(5, 12, 5)
	_clear_arena(tool, base)
	var stone := int(world.GetBlockModel("Stone"))

	var pad := base
	assert_bool(wiring.AddDevice(pad, "ProjectilePressurePad")).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(0)
	# Support below (down frame0) and to the right (right frame66).
	tool.set_voxel(pad + Vector3i.DOWN, stone)
	tool.set_voxel(pad + Vector3i.RIGHT, stone)
	world.MossSystem.NotifyBlockChanged(pad + Vector3i.RIGHT, stone)
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(0)

	# Breaking the down support reorients the pad to the remaining right support.
	assert_bool(player.HitVoxelWithTool(pad + Vector3i.DOWN, "Picksaw")).is_true()
	assert_int(int(world.GetVoxelModel(pad + Vector3i.DOWN))).is_equal(0)
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).override_failure_message(
		"Pad should reorient from down to right when down support is removed").is_equal(66)
	assert_str(str(wiring.GetDeviceTypeAt(pad))).is_equal("ProjectilePressurePad")

	# Breaking the last support destroys the pad and drops its item.
	assert_bool(player.HitVoxelWithTool(pad + Vector3i.RIGHT, "Picksaw")).is_true()
	assert_int(int(world.GetVoxelModel(pad + Vector3i.RIGHT))).is_equal(0)
	assert_str(str(wiring.GetDeviceTypeAt(pad))).override_failure_message(
		"Unsupported pad should be removed like vanilla KillTile").is_equal("")
	await get_tree().process_frame
	assert_int(_drop_total("ProjectilePressurePad")).override_failure_message(
		"Unsupported pad removal should drop one ProjectilePressurePad").is_equal(1)

	# Adding support to an unsupported pad reorients it on the next neighbor edit.
	var pad2 := base + Vector3i(0, 3, 0)
	assert_bool(wiring.AddDevice(pad2, "ProjectilePressurePad")).is_true()
	assert_int(int(wiring.GetDeviceFrameXAt(pad2))).is_equal(0)
	tool.set_voxel(pad2 + Vector3i.LEFT, stone)
	world.MossSystem.NotifyBlockChanged(pad2 + Vector3i.LEFT, stone)
	assert_int(int(wiring.GetDeviceFrameXAt(pad2))).override_failure_message(
		"New left support should reorient an unsupported pad").is_equal(44)
	await Helper.dispose_world(self, world)
