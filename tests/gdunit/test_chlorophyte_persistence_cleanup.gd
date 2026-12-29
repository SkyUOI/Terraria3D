extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0021 regression suite for residual TASK-0016 world gaps:
# - saved ChlorophyteOre / ChlorophyteBrick / moss / LongMoss voxel edits re-enter
#   runtime tracking immediately when restoration applies (no probe delay)
# - WorldGen.Convert case 9 exact TileID mapping and Corrupt/Crimson flora kill tile list

const STATE_PATH := "user://Worlds/Test/world_state.json"

func _spawn_world(delete_state: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if delete_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	# Disable background probes before the first process frame so tracking counts
	# reflect only persisted-edit restoration, not random nearby probe discovery.
	world.MossSystem.SimulationEnabled = false
	world.HalloweenSeasonOverrideForTest = 0
	world.XMasSeasonOverrideForTest = 0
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.MossSystem.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _clear_box(tool, origin: Vector3i, radius: int) -> void:
	for x in range(origin.x - radius, origin.x + radius + 1):
		for y in range(origin.y - radius, origin.y + radius + 1):
			for z in range(origin.z - radius, origin.z + radius + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _place_recorded(world: Node, tool, cell: Vector3i, model: int) -> void:
	tool.set_voxel(cell, model)
	world.RecordVoxelEditForTest(cell, model)

func _wait_restored(world: Node, tool, expectations: Dictionary, timeout_sec: float = 15.0) -> bool:
	var deadline := Time.get_ticks_msec() + int(timeout_sec * 1000.0)
	while Time.get_ticks_msec() < deadline:
		var all_ready := true
		for cell in expectations:
			var expected: int = int(expectations[cell])
			if int(tool.get_voxel(cell)) != expected:
				all_ready = false
				break
		if all_ready:
			# Let any remaining pending edits/fluids finish this frame.
			await get_tree().process_frame
			return true
		await get_tree().create_timer(0.05).timeout
	return false

func test_convert_type_9_tile_id_rules_and_kill_list() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()

	for tile in [2, 23, 109, 199, 477, 492, 661, 662]:
		assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(int(tile)))).override_failure_message(
			"Convert case 9 tile %d must target JungleGrass 60" % int(tile)).is_equal(60)
		assert_bool(ms.IsChlorophyteCleanupKillTileForTest(int(tile))).is_false()
	assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(0))).is_equal(59)
	for tile in [25, 203]:
		assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(int(tile)))).is_equal(1)
	for tile in [112, 234]:
		assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(int(tile)))).is_equal(53)
	for tile in [398, 399]:
		assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(int(tile)))).is_equal(397)
	for tile in [400, 401]:
		assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(int(tile)))).is_equal(396)
	for tile in [1, 38, 53, 59, 60, 184, 533]:
		assert_int(int(ms.ChlorophyteCleanupTargetTileForTest(int(tile)))).is_equal(-1)
	for tile in [24, 32, 201, 205, 352, 636]:
		assert_bool(ms.IsChlorophyteCleanupKillTileForTest(int(tile))).override_failure_message(
			"Convert case 9 must kill flora tile %d" % int(tile)).is_true()
	for tile in [0, 2, 23, 38, 60, 184]:
		assert_bool(ms.IsChlorophyteCleanupKillTileForTest(int(tile))).is_false()

	# Apply registered block conversions through the live tool path.
	var origin := _base(world, player) + Vector3i(-10, 18, 6)
	_clear_box(tool, origin, 4)
	var cases := [
		["Grass", "JungleGrass"],
		["CorruptGrass", "JungleGrass"],
		["HallowedGrass", "JungleGrass"],
		["CrimsonGrass", "JungleGrass"],
		["Dirt", "Mud"],
		["Ebonstone", "Stone"],
		["Crimstone", "Stone"],
		["EbonsandBlock", "Sand"],
		["CrimsandBlock", "Sand"],
		["CorruptHardenedSand", "HardenedSand"],
		["CrimsonHardenedSand", "HardenedSand"],
		["CorruptSandstone", "Sandstone"],
		["CrimsonSandstone", "Sandstone"],
	]
	for i in range(cases.size()):
		var cell := origin + Vector3i((i % 5) * 2, i / 5, 0)
		var src: String = str(cases[i][0])
		var expect: String = str(cases[i][1])
		tool.set_voxel(cell, int(world.GetBlockModel(src)))
		assert_bool(ms.ApplyChlorophyteCleanupForTest(cell)).override_failure_message(
			"Convert type 9 should convert %s" % src).is_true()
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"Convert type 9 target mismatch for %s" % src).is_equal(expect)

	# Non-target blocks untouched; HoneyPlatform uses TileID 19, not case-9 kill TileID 24.
	var stone_cell := origin + Vector3i(0, 4, 2)
	tool.set_voxel(stone_cell, int(world.GetBlockModel("Stone")))
	assert_bool(ms.ApplyChlorophyteCleanupForTest(stone_cell)).is_false()
	assert_str(_id_at(world, tool, stone_cell)).is_equal("Stone")
	var platform_cell := origin + Vector3i(2, 4, 2)
	tool.set_voxel(platform_cell, int(world.GetBlockModel("HoneyPlatform")))
	assert_bool(ms.ApplyChlorophyteCleanupForTest(platform_cell)).is_false()
	assert_str(_id_at(world, tool, platform_cell)).is_equal("HoneyPlatform")

	await Helper.dispose_world(self, world)

func test_saved_chlorophyte_and_moss_edits_restore_runtime_tracking() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var ore_cell := base + Vector3i(4, 1, 2)
	var brick_cell := base + Vector3i(6, 1, 2)
	var moss_cell := base + Vector3i(2, 1, 2)
	var long_cell := moss_cell + Vector3i.UP
	_clear_box(tool, moss_cell + Vector3i(2, 1, 0), 5)

	var ore_model := int(world.GetBlockModel("ChlorophyteOre"))
	var brick_model := int(world.GetBlockModel("ChlorophyteBrick"))
	var moss_model := int(world.GetBlockModel("GreenMoss"))
	var long_model := int(ms.LongMossModelForTest(0, 0, 1))
	assert_bool(ms.IsLongMossModelForTest(long_model)).is_true()
	_place_recorded(world, tool, ore_cell, ore_model)
	_place_recorded(world, tool, brick_cell, brick_model)
	_place_recorded(world, tool, moss_cell, moss_model)
	_place_recorded(world, tool, long_cell, long_model)
	world.SaveAllState()
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	var state_text := FileAccess.get_file_as_string(state_path)
	assert_bool(state_text.contains("VoxelEdits")).is_true()
	await Helper.dispose_world(self, world)

	# Reload old state: restored saved edits must immediately enter tracked sets.
	holder = await _spawn_world(false)
	world = holder[0]
	player = holder[1]
	ms = world.MossSystem
	tool = world.Terrain.get_voxel_tool()
	assert_bool(ms.SimulationEnabled).is_false()
	var expectations := {
		ore_cell: ore_model,
		brick_cell: brick_model,
		moss_cell: moss_model,
		long_cell: long_model,
	}
	var restored := await _wait_restored(world, tool, expectations, 15.0)
	assert_bool(restored).override_failure_message(
		"Saved voxel edits did not finish restoring after world reload").is_true()
	assert_str(_id_at(world, tool, ore_cell)).is_equal("ChlorophyteOre")
	assert_str(_id_at(world, tool, brick_cell)).is_equal("ChlorophyteBrick")
	assert_str(_id_at(world, tool, moss_cell)).is_equal("GreenMoss")
	assert_str(_id_at(world, tool, long_cell)).is_equal("LongMoss")
	assert_int(int(ms.TrackedChlorophyteCellCount)).override_failure_message(
		"Restored saved ChlorophyteOre must be tracked immediately without probes").is_equal(1)
	assert_int(int(ms.TrackedChlorophyteSourceCount)).override_failure_message(
		"Restored saved ChlorophyteOre + ChlorophyteBrick must both be tracked as sources").is_equal(2)
	assert_int(int(ms.TrackedMossCellCount)).override_failure_message(
		"Restored saved moss must be tracked immediately").is_equal(1)
	assert_int(int(ms.TrackedLongMossCellCount)).override_failure_message(
		"Restored saved LongMoss must be tracked immediately").is_equal(1)
	assert_bool(ms.CanChlorophyteGrow(ore_cell + Vector3i.RIGHT)).is_true()
	# Removing the restored brick source via edit notification updates tracking.
	ms.NotifyBlockChanged(brick_cell, 0)
	assert_int(int(ms.TrackedChlorophyteSourceCount)).is_equal(1)
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(1)

	await Helper.dispose_world(self, world)
