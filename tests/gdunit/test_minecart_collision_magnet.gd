extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MINECART-TRACKCOLLISION-MAGNET-PORT:
# Connected 36-frame rails use the pure TrackCollision magnet grid: 2px column
# TileHeight quantization (column = (localX*16 mod 16) / 2) and per-tick magnet stepping.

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

func _clear_area(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _model_x(spec, frame: int) -> int:
	return int(spec.TrackFrameModelForTest("MinecartTrack", false, frame))

func _place_cart(world: Node, player: CharacterBody3D, cell: Vector3i,
		along_offset: float, feet_local_y: float, feet_off: float) -> void:
	player.global_position = world.Terrain.to_global(Vector3(
		float(cell.x) + along_offset, feet_local_y + feet_off, float(cell.z) + 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame

func test_connected_rails_use_magnet_column_height_and_stepping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 16, 4)
	_clear_area(tool, base, 10, -4, 7, 8)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(base.x - 10, base.x + 11):
		for z in range(base.z - 8, base.z + 9):
			tool.set_voxel(Vector3i(x, base.y - 3, z), stone)

	# Connected flat line left-mid-right (frame1): axis resolves to X and the pure
	# magnet path runs instead of the legacy fallback.
	var flat_z := base.z
	var mid := Vector3i(base.x, base.y, flat_z)
	tool.set_voxel(mid + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(mid, _model_x(spec, 1))
	tool.set_voxel(mid + Vector3i.RIGHT, _model_x(spec, 1))

	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	var feet_off: float = float(player.FeetOffsetY) / 0.5

	# Local column 1 (x offset 0.125 -> 2px -> (2/16)/2? 2px modulo 16 / 2 = 1).
	await _place_cart(world, player, mid, 0.125, base.y + 0.14, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Connected flat rail should attach").is_true()
	assert_int(int(spec.TrackMagnetStepCount)).override_failure_message(
		"Connected 36-frame track should run pure magnet TrackCollision").is_greater(0)
	assert_int(int(spec.TrackLastMagnetColumn)).override_failure_message(
		"x=0.125 tile (2px) should sample TileHeight column 1").is_equal(1)
	assert_int(int(spec.TrackLastMagnetTileX)).is_equal(mid.x)
	var feet_y: float = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(feet_y).is_equal_approx(base.y + 0.14, 0.02)

	# Local column 6 (x offset 0.75 -> 12px -> 12/2 = 6).
	await _place_cart(world, player, mid, 0.75, base.y + 0.14, feet_off)
	assert_int(int(spec.TrackLastMagnetColumn)).is_equal(6)
	feet_y = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(feet_y).is_equal_approx(base.y + 0.14, 0.02)

	# Frame 6 ramp connected to a flat left approach: TileHeight column samples are
	# quantized to 2px columns (col4/5 => P4 => +0.265, col6 => P2 => +0.39).
	var ramp_z := base.z + 4
	var ramp := Vector3i(base.x, base.y, ramp_z)
	tool.set_voxel(ramp + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(ramp, _model_x(spec, 6))
	await _place_cart(world, player, ramp, 0.5, base.y + 0.265, feet_off)
	assert_bool(bool(spec.IsOnMinecartTrack)).override_failure_message(
		"Connected frame6 ramp should attach").is_true()
	assert_int(int(spec.TrackLastMagnetColumn)).is_equal(4)
	assert_bool(absf(float(spec.TrackWheelRotationRadians)) > 0.03).override_failure_message(
		"Runtime ramp slope should come from pure GetWheelsPositions/TrackRotation probes (rotation=%.4f)" % float(spec.TrackWheelRotationRadians)).is_true()
	assert_float(float(spec.TrackSlopeRadians)).override_failure_message(
		"World-up slope should negate vanilla screen-down TrackRotation").is_equal_approx(
			-float(spec.TrackWheelRotationRadians), 0.001)
	feet_y = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(feet_y).override_failure_message(
		"Frame6 column4 TileHeight P4 should snap feet to cellY + 0.14 + 2/16 = +0.265, got %+0.4f" % feet_y).is_equal_approx(base.y + 0.265, 0.025)

	await _place_cart(world, player, ramp, 0.75, base.y + 0.39, feet_off)
	assert_int(int(spec.TrackLastMagnetColumn)).is_equal(6)
	feet_y = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(feet_y).override_failure_message(
		"Frame6 column6 TileHeight P2 should snap feet to cellY + 0.39, got %+0.4f" % feet_y).is_equal_approx(base.y + 0.39, 0.025)
	assert_bool(bool(spec.IsOnMinecartTrack)).is_true()

	tool = null
	await Helper.dispose_world(self, world)

func test_connected_paired_track_uses_pure_front_back_state_machine() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var spec = player.SpecialEquip
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 16, -4)
	_clear_area(tool, base, 8, -4, 7, 6)
	var stone := int(world.GetBlockModel("Stone"))
	for x in range(base.x - 8, base.x + 9):
		for z in range(base.z - 6, base.z + 7):
			tool.set_voxel(Vector3i(x, base.y - 3, z), stone)

	# Connected paired cell: left neighbor makes X the active axis; frame 7/1
	# shares TileHeight 6 at columns 4/5, then branches at column 3 (front P4/back P6).
	var paired := base
	tool.set_voxel(paired + Vector3i.LEFT, _model_x(spec, 1))
	tool.set_voxel(paired, int(spec.TrackPairedFrameModelForTest("MinecartTrack", false, 7, 1)))
	player.ClearMainInventory()
	player.GiveItem("Minecart", 1)
	assert_bool(player.SelectItemById("Minecart")).is_true()
	player.UseSelectedItem()
	await get_tree().physics_frame
	assert_bool(bool(spec.IsMounted)).is_true()
	var feet_off: float = float(player.FeetOffsetY) / 0.5

	await _place_cart(world, player, paired, 0.5, base.y + 0.14, feet_off)
	var steps_before := int(spec.TrackMagnetStepCount)
	Input.action_press("move_left")
	Input.action_press("move_back")
	var switched_back := false
	for _i in range(45):
		await get_tree().physics_frame
		if bool(spec.IsOnBackTrackLayer):
			switched_back = true
			break
	Input.action_release("move_back")
	Input.action_release("move_left")
	assert_bool(switched_back).override_failure_message(
		"Connected paired track should select Back layer via pure magnet column transition").is_true()
	assert_int(int(spec.TrackMagnetStepCount)).override_failure_message(
		"Paired runtime must use pure TrackCollision stepping").is_greater(steps_before)
	var back_feet: float = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(back_feet).override_failure_message(
		"Back layer frame 1 at column 3 should stay at +0.14, got %+0.4f" % back_feet).is_equal_approx(
			float(base.y) + 0.14, 0.035)

	await _place_cart(world, player, paired, 0.5, base.y + 0.14, feet_off)
	Input.action_press("move_left")
	Input.action_press("move_forward")
	var switched_front := false
	for _i in range(45):
		await get_tree().physics_frame
		if bool(spec.IsOnMinecartTrack) and not bool(spec.IsOnBackTrackLayer):
			var local: Vector3 = world.Terrain.to_local(player.global_position)
			if local.y - feet_off > float(base.y) + 0.2:
				switched_front = true
				break
	Input.action_release("move_forward")
	Input.action_release("move_left")
	assert_bool(switched_front).override_failure_message(
		"Holding Up should select Front layer at the branch column").is_true()
	var front_feet: float = world.Terrain.to_local(player.global_position).y - feet_off
	assert_float(front_feet).override_failure_message(
		"Front layer frame 7 at column 3 (P4) should rise to +0.265, got %+0.4f" % front_feet).is_equal_approx(
			float(base.y) + 0.265, 0.035)

	tool = null
	await Helper.dispose_world(self, world)
