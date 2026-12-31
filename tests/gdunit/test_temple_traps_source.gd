extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-TEMPLE-TRAPS:
# Vanilla tile 135 style 6 (Lihzahrd Pressure Plate 1151) and tile 137 styles 1..4
# (SuperDartTrap 1146 / FlameTrap 1147 / SpikyBallTrap 1148 / SpearTrap 1149) are
# generated wired together in the Golem chamber. A real camera-ray pickaxe swing breaks
# each mechanism, drops its matching item, records natural sites as harvested, and the
# remaining wiring/devices persist across a reload without respawning mined sites.

var world: Node
var player: CharacterBody3D

func _state_path() -> String:
	return ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")

func _spawn_world(reset_state := true) -> void:
	if reset_state:
		var state_path := _state_path()
		if FileAccess.file_exists(state_path):
			DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.visible = false
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	player.SetSmartCursorWanted(false, false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	# Terrain chunks stream asynchronously; wait for the Golem chamber floor cells
	# before tests probe voxels or run camera-ray mining at the distant temple.
	for _i in range(600):
		var ready := true
		for raw in Array(world.GetTempleTrapPositionsForTest()):
			var parts := str(raw).split(",")
			var pos := Vector3i(int(parts[0]), int(parts[1]), int(parts[2]))
			if int(world.GetVoxelModel(pos + Vector3i.DOWN)) == 0:
				ready = false
				break
		if ready:
			break
		await get_tree().process_frame

func _cell_world(cell: Vector3i) -> Vector3:
	return world.Terrain.to_global(Vector3(cell) + Vector3.ONE * 0.5)

func _trap_positions() -> Array:
	var positions: Array = []
	for raw in Array(world.GetTempleTrapPositionsForTest()):
		var parts := str(raw).split(",")
		positions.append(Vector3i(int(parts[0]), int(parts[1]), int(parts[2])))
	return positions

func _trap_types() -> Array:
	return Array(world.GetTempleTrapTypesForTest())

func _give_picksaw() -> void:
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).override_failure_message(
		"Picksaw missing from inventory").is_true()

func _break_with_camera_ray(cell: Vector3i, expected_type: String, approach_from_north := true) -> bool:
	var camera := get_tree().root.get_camera_3d()
	if camera == null:
		return false
	var center := _cell_world(cell)
	var z_offset := -1.6 if approach_from_north else 1.6
	# Vanilla TileReachCheckSettings requires the player body itself within tile
	# range of the aimed mechanism; position the player beside the target before
	# casting the camera ray so remote teleports do not fail the reach check.
	player.global_position = center
	camera.global_position = center + Vector3(0.0, 0.45, z_offset)
	camera.look_at(center, Vector3.UP)
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame
	if str(world.Wiring.GetDeviceTypeAt(cell)) != "":
		return false
	player.CollectAllWorldDropsForTest()
	return int(player.CountInventoryItem(expected_type)) == 1 \
		and bool(world.IsTempleTrapHarvestedForTest(cell)) \
		and not bool(world.Wiring.HasAnyWire(cell))

func test_temple_traps_natural_wiring_persistence_and_camera_mining() -> void:
	await _spawn_world(true)
	var wiring = world.Wiring
	var positions := _trap_positions()
	var types := _trap_types()
	assert_int(positions.size()).is_equal(5)
	assert_int(types.size()).is_equal(5)
	var brick := int(world.GetBlockModel("LihzahrdBrick"))

	# Every natural site is an air cell above the Lihzahrd floor with its device and red wire.
	for i in range(5):
		var pos: Vector3i = positions[i]
		var type_id := str(types[i])
		assert_str(str(wiring.GetDeviceTypeAt(pos))).override_failure_message(
			"Natural temple device missing at %s" % str(pos)).is_equal(type_id)
		assert_int(int(world.GetVoxelModel(pos))).override_failure_message(
			"%s cell should be air" % type_id).is_equal(0)
		assert_int(int(world.GetVoxelModel(pos + Vector3i.DOWN))).override_failure_message(
			"%s should sit above LihzahrdBrick floor" % type_id).is_equal(brick)
		assert_bool(wiring.HasAnyWire(pos)).override_failure_message(
			"%s must have wire on its cell" % type_id).is_true()
	for i in range(1, 5):
		var up: Vector3i = positions[i] + Vector3i.UP
		assert_bool(wiring.HasAnyWire(up)).override_failure_message(
			"Wire bus missing above %s" % str(positions[i])).is_true()

	# Stepping on the Lihzahrd Pressure Plate pulses the red wire and fires all four traps.
	var plate: Vector3i = positions[0]
	var shots_before := int(wiring.TrapShotsFired)
	var fires_before: Array = []
	for i in range(1, 5):
		fires_before.append(int(wiring.GetDeviceFireCount(positions[i])))
	player.global_position = _cell_world(plate)
	wiring.AdvanceMechanismsForTest(0.05)
	assert_bool(wiring.GetDeviceStateAt(plate)).override_failure_message(
		"Pressure plate must press when player stands on it").is_true()
	assert_int(int(wiring.TrapShotsFired)).override_failure_message(
		"Plate should fire all four connected traps").is_equal(shots_before + 4)
	for i in range(1, 5):
		assert_int(int(wiring.GetDeviceFireCount(positions[i]))).override_failure_message(
			"Trap %s did not fire" % str(types[i])).is_equal(int(fires_before[i - 1]) + 1)
	player.global_position += Vector3(4.0, 0.0, 0.0)
	wiring.AdvanceMechanismsForTest(0.05)
	assert_bool(wiring.GetDeviceStateAt(plate)).is_false()

	# Non-pickaxe tools fail; tile 137 style 1..4 traps also require 210 pick power,
	# so CopperPickaxe (35) and GoldPickaxe (55) cannot break SuperDartTrap.
	_give_picksaw()
	assert_bool(player.HitVoxelWithTool(positions[1], "CopperAxe")).is_false()
	assert_bool(player.HitVoxelWithTool(positions[1], "CopperPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(positions[1], "GoldPickaxe")).is_false()
	assert_str(str(wiring.GetDeviceTypeAt(positions[1]))).is_equal("SuperDartTrap")

	# Break three traps by camera ray; leave plate + SpearTrap for reload verification.
	for i in [1, 2, 3]:
		assert_bool(await _break_with_camera_ray(positions[i], str(types[i]), i != 0)).override_failure_message(
			"Camera-ray Picksaw should break %s and drop its item" % str(types[i])).is_true()
	assert_str(str(wiring.GetDeviceTypeAt(plate))).is_equal("LihzahrdPressurePlate")
	assert_str(str(wiring.GetDeviceTypeAt(positions[4]))).is_equal("SpearTrap")

	# Save includes the seed-once flag and harvested site keys.
	world.SaveAllState()
	var state_path := _state_path()
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var json := FileAccess.get_file_as_string(state_path)
	assert_bool(json.contains("NaturalTempleWiringSeeded")).is_true()
	assert_bool(json.contains("HarvestedWiringDevices")).is_true()
	for i in [1, 2, 3]:
		var p: Vector3i = positions[i]
		assert_bool(json.contains("%d_%d_%d" % [p.x, p.y, p.z])).override_failure_message(
			"world_state.json missing harvested trap key").is_true()

	# Reload the saved world: vaulted devices/wires are restored, mined traps stay gone.
	await Helper.dispose_world(self, world)
	await _spawn_world(false)
	wiring = world.Wiring
	positions = _trap_positions()
	types = _trap_types()
	for i in [1, 2, 3]:
		assert_str(str(wiring.GetDeviceTypeAt(positions[i]))).override_failure_message(
			"Mined %s respawned after reload" % str(types[i])).is_equal("")
		assert_bool(bool(world.IsTempleTrapHarvestedForTest(positions[i]))).is_true()
	assert_str(str(wiring.GetDeviceTypeAt(positions[0]))).override_failure_message(
		"Intact LihzahrdPressurePlate must persist across reload").is_equal("LihzahrdPressurePlate")
	assert_str(str(wiring.GetDeviceTypeAt(positions[4]))).override_failure_message(
		"Intact SpearTrap must persist across reload").is_equal("SpearTrap")
	assert_bool(wiring.HasAnyWire(positions[4])).override_failure_message(
		"Persisted SpearTrap wire missing after reload").is_true()

	# The persisted plate still trips the surviving SpearTrap only.
	var reload_shots := int(wiring.TrapShotsFired)
	var spear_before := int(wiring.GetDeviceFireCount(positions[4]))
	player.global_position = _cell_world(positions[0])
	wiring.AdvanceMechanismsForTest(0.05)
	assert_int(int(wiring.TrapShotsFired)).override_failure_message(
		"Reloaded plate should fire only the surviving SpearTrap").is_equal(reload_shots + 1)
	assert_int(int(wiring.GetDeviceFireCount(positions[4]))).is_equal(spear_before + 1)
	player.global_position += Vector3(4.0, 0.0, 0.0)
	wiring.AdvanceMechanismsForTest(0.05)

	# Break the remaining plate and SpearTrap by camera ray and verify no respawn.
	_give_picksaw()
	for i in [0, 4]:
		assert_bool(await _break_with_camera_ray(positions[i], str(types[i]), i != 0)).override_failure_message(
			"Camera-ray Picksaw should break remaining %s" % str(types[i])).is_true()
	world.EnsureTempleTraps()
	for i in range(5):
		assert_str(str(wiring.GetDeviceTypeAt(positions[i]))).is_equal("")
	world.SaveAllState()
	json = FileAccess.get_file_as_string(state_path)
	for p in positions:
		assert_bool(json.contains("%d_%d_%d" % [p.x, p.y, p.z])).is_true()
	await Helper.dispose_world(self, world)
