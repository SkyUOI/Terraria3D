extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = load("res://src/main.tscn").instantiate()
	var viewer = world.get_node("Player/VoxelViewer")
	if DisplayServer.get_name() == "headless":
		viewer.requires_visuals = false
	get_tree().root.add_child(world)
	# Freeze simulation/probes first so placed cells are only discovered by the test action.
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
	world.DayCycleNode.SetMinutes(600.0)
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

func test_initial_loaded_grid_scan_discovers_chlorophyte_and_moss() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var center := _base(world, player)
	var ore_cell := center + Vector3i(4, 35, 4)
	var brick_cell := center + Vector3i(6, 35, 4)
	var moss_cell := center + Vector3i(8, 35, 4)
	var long_cell := moss_cell + Vector3i.UP
	for cell in [ore_cell, brick_cell, moss_cell, long_cell]:
		tool.set_voxel(cell, 0)
	tool.set_voxel(ore_cell, int(world.GetBlockModel("ChlorophyteOre")))
	tool.set_voxel(brick_cell, int(world.GetBlockModel("ChlorophyteBrick")))
	tool.set_voxel(moss_cell, int(world.GetBlockModel("GreenMoss")))
	tool.set_voxel(long_cell, int(ms.LongMossModelForTest(0, 0, 1)))
	# No NotifyBlockChanged and no persisted edit: tracking is empty before the scan.
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(0)
	assert_int(int(ms.TrackedChlorophyteSourceCount)).is_equal(0)
	assert_int(int(ms.TrackedMossCellCount)).is_equal(0)
	assert_int(int(ms.TrackedLongMossCellCount)).is_equal(0)
	assert_bool(ms.InitialLoadedScanDone).is_false()

	var discovered := int(ms.RunInitialLoadedGridScanForTest(center))
	assert_int(discovered).override_failure_message(
		"Initial loaded-grid scan should discover all 4 placed cells, got %d" % discovered).is_greater_equal(4)
	assert_bool(ms.InitialLoadedScanDone).is_true()
	assert_int(int(ms.InitialLoadedScanCellsDiscovered)).is_greater_equal(4)
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(1)
	assert_int(int(ms.TrackedChlorophyteSourceCount)).is_equal(2)
	assert_int(int(ms.TrackedMossCellCount)).is_equal(1)
	assert_int(int(ms.TrackedLongMossCellCount)).is_equal(1)
	await Helper.dispose_world(self, world)

func test_startup_auto_scan_runs_after_enabled_delay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var center := _base(world, player)
	# y+35 is outside the per-tick probe radius (+/-20 Y) but inside the startup scan (+/-48 Y).
	var ore_cell := center + Vector3i(0, 35, 0)
	var brick_cell := center + Vector3i(2, 35, 0)
	tool.set_voxel(ore_cell, int(world.GetBlockModel("ChlorophyteOre")))
	tool.set_voxel(brick_cell, int(world.GetBlockModel("ChlorophyteBrick")))
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(0)
	assert_bool(ms.InitialLoadedScanDone).is_false()

	ms.SimulationEnabled = true
	var deadline := Time.get_ticks_msec() + 3500
	while Time.get_ticks_msec() < deadline and not bool(ms.InitialLoadedScanDone):
		await get_tree().create_timer(0.05).timeout
	assert_bool(ms.InitialLoadedScanDone).override_failure_message(
		"Startup loaded-grid scan did not run after enabling simulation").is_true()
	assert_int(int(ms.InitialLoadedScanCellsDiscovered)).is_greater_equal(2)
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(1)
	assert_int(int(ms.TrackedChlorophyteSourceCount)).is_equal(2)
	await Helper.dispose_world(self, world)
