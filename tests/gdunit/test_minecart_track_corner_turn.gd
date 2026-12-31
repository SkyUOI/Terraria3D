extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-CORNER-TURN:
# A 3D legacy-mask corner (X-connected + Z-connected same cell) must carry cart
# momentum through the 90-degree turn instead of continuing off the rail.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
			npc.collision_layer = 0
			npc.collision_mask = 0
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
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

func test_minecart_follows_legacy_corner_rail_with_momentum() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var feet_off: float = float(player.FeetOffsetY) / 0.5
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var feet_y := int(floor(world.Terrain.to_local(player.global_position).y - feet_off))
	var x0 := base.x + 8
	var z0 := base.z + 6
	var stone := int(world.GetBlockModel("Stone"))

	# Stage a 2x2 floor patch and clear air space for the corner tracks.
	for x in range(x0 - 1, x0 + 2):
		for z in range(z0 - 1, z0 + 2):
			tool.set_voxel(Vector3i(x, feet_y - 1, z), stone)
			for y in range(feet_y, feet_y + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)

	var left := Vector3i(x0 - 1, feet_y, z0)
	var corner := Vector3i(x0, feet_y, z0)
	var back := Vector3i(x0, feet_y, z0 + 1)
	for cell in [left, corner, back]:
		assert_bool(_select(player, "MinecartTrack")).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place track at %s" % str(cell)).is_true()
	# Corner has both X and Z connections -> legacy mask model.
	assert_int(spec.TrackFrameAtForTest(corner)).is_equal(-1)
	assert_str(str(world.GetVoxelBlockId(corner))).is_equal("MinecartTrack")

	assert_bool(_select(player, "Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()

	var start_local := Vector3(float(left.x) + 0.5, float(feet_y) + 0.145 + feet_off, float(left.z) + 0.5)
	player.global_position = world.Terrain.to_global(start_local)
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Cart should snap onto left approach track").is_true()
	assert_int(int(spec.CurrentTrackCell.x)).is_equal(left.x)

	var magnet_steps_before := int(spec.TrackMagnetStepCount)
	Input.action_press("move_right")
	var reached_back := false
	var saw_corner := false
	var corner_magnet_steps := magnet_steps_before
	for _i in range(180):
		await get_tree().physics_frame
		var cell: Vector3i = spec.CurrentTrackCell
		if bool(spec.IsOnMinecartTrack) and cell.x == corner.x and cell.z == corner.z:
			saw_corner = true
			corner_magnet_steps = int(spec.TrackMagnetStepCount)
		if bool(spec.IsOnMinecartTrack) and cell.x == back.x and cell.z == back.z:
			reached_back = true
			break
	Input.action_release("move_right")

	assert_bool(saw_corner).override_failure_message(
		"Cart should enter the corner cell").is_true()
	assert_bool(reached_back).override_failure_message(
		"Cart should follow the legacy corner rail onto +Z track cell (cell=%s, on=%s)" % [
			str(spec.CurrentTrackCell), str(spec.IsOnMinecartTrack)]).is_true()
	assert_int(corner_magnet_steps).override_failure_message(
		"Legacy dual-axis corner should run synthesized pure TrackCollision magnet stepping").is_greater(magnet_steps_before)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()
	var end_local: Vector3 = world.Terrain.to_local(player.global_position)
	assert_float(end_local.x).is_equal_approx(float(corner.x) + 0.5, 0.2)
	assert_float(end_local.z).is_greater(float(corner.z) + 0.65)

	await Helper.dispose_world(self, world)
