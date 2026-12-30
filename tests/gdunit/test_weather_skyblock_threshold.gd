extends GdUnitTestSuite

# WEATHER-VANILLA-PARITY-ROUND11: SceneMetrics.SnowTileThreshold/DesertTileThreshold
# return 300 in low-tile Skyblock worlds (WorldGen.Skyblock.lowTiles) and 1500 otherwise.
# The 33x19x33 SceneMetrics scan feeds ZoneSnow (blizzard), ZoneDesert (sandstorm) and
# Rain.NewRain's snow coverage clamp(SnowTileCount / SnowTileThreshold).

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"
const WLD_PATH := "user://Worlds/Test.wld"


func _write_world(skyblock: bool) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2111255746,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"NotTheBeesWorld": false,
		"SkyblockWorld": skyblock,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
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
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.CurrentDepth = 0
	var events = world.WorldEvents
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	events.StopSandstorm()
	events.SetBlizzardForTest(false)
	events.CoinRainLuckRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _fill_box(tool, origin: Vector3i, model: int, sx: int, sy: int, sz: int) -> void:
	for x in range(sx):
		for y in range(sy):
			for z in range(sz):
				tool.set_voxel(origin + Vector3i(x, y, z), model)


func test_skyblock_low_tiles_switches_scene_metrics_thresholds_to_300() -> void:
	_write_world(true)
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents

	# WorldFile.ApplyData -> WorldPlan.SkyblockWorld/SkyblockLowTiles: a .wld carrying
	# SkyblockWorld sets the SceneMetrics 300 thresholds immediately on world load.
	assert_int(int(events.SnowTileThreshold)).override_failure_message(
		"Skyblock .wld load must select SnowTileThreshold 300").is_equal(300)
	assert_int(int(events.DesertTileThreshold)).override_failure_message(
		"Skyblock .wld load must select DesertTileThreshold 300").is_equal(300)

	# Place exactly 300 Snow and 300 Sand voxels in the air inside the 33x19x33 scan
	# window centered on the player (radiusXZ 16, radiusY 9) in the Forest spawn area.
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var center := Vector3i(terrain.to_local(player.global_position).floor())
	var snow_origin := center + Vector3i(-15, 4, -15) # 5 x 4 x 15 = 300
	var sand_origin := center + Vector3i(10, 4, 0) # 5 x 4 x 15 = 300
	_fill_box(tool, snow_origin, int(world.GetBlockModel("Snow")), 5, 4, 15)
	_fill_box(tool, sand_origin, int(world.GetBlockModel("Sand")), 5, 4, 15)

	# Skyblock lowTiles: thresholds drop to 300; SetSkyblockForTest(true) forces a scan.
	events.SetSkyblockForTest(true, true)
	assert_int(int(events.SnowTileThreshold)).is_equal(300)
	assert_int(int(events.DesertTileThreshold)).is_equal(300)
	var snow_count := int(events.PlayerSnowTileCount)
	var sand_count := int(events.PlayerDesertSandTileCount)
	assert_int(snow_count).override_failure_message(
		"300 placed Snow voxels must be counted by the SceneMetrics scan").is_greater_equal(300)
	assert_int(sand_count).override_failure_message(
		"300 placed Sand voxels must be counted by the SceneMetrics scan").is_greater_equal(300)
	assert_int(snow_count).is_less(1500)
	assert_int(sand_count).is_less(1500)
	# Rain.NewRain: clamp(300 / 300) = 1.0 -> full snow coverage hides slanted rain.
	assert_float(float(events.RainSnowCoverage)).is_equal_approx(1.0, 0.001)
	# SceneMetrics.ZoneSnow = SnowTileCount >= SnowTileThreshold.
	events.StartRain(true, 0.5)
	events.SetSkyblockForTest(true, true)
	await get_tree().process_frame
	assert_bool(bool(events.BlizzardActive)).override_failure_message(
		"300 Snow tiles must satisfy ZoneSnow under Skyblock lowTiles").is_true()
	events.StopRain(true)
	# SceneMetrics.ZoneSandstorm = ZoneDesert && SurfaceAtmospherics && Happening.
	events.StartSandstorm()
	events.SetSkyblockForTest(true, true)
	assert_bool(bool(events.SandstormZoneVisible)).override_failure_message(
		"300 Sand tiles must satisfy ZoneDesert under Skyblock lowTiles").is_true()
	events.StopSandstorm()

	# lowTiles false (same Skyblock world / normal threshold 1500): 300 tiles are not
	# enough for ZoneSnow/ZoneDesert; coverage is SnowTileCount / 1500.
	events.SetSkyblockForTest(true, false)
	assert_int(int(events.SnowTileThreshold)).is_equal(1500)
	assert_int(int(events.DesertTileThreshold)).is_equal(1500)
	assert_int(int(events.PlayerSnowTileCount)).is_equal(snow_count)
	assert_int(int(events.PlayerDesertSandTileCount)).is_equal(sand_count)
	assert_float(float(events.RainSnowCoverage)).is_equal_approx(
		minf(1.0, snow_count / 1500.0), 0.001)
	events.StartRain(true, 0.5)
	events.SetSkyblockForTest(true, false)
	await get_tree().process_frame
	assert_bool(bool(events.BlizzardActive)).override_failure_message(
		"300 Snow tiles must not satisfy normal 1500-tile ZoneSnow").is_false()
	events.StopRain(true)
	events.StartSandstorm()
	events.SetSkyblockForTest(true, false)
	assert_bool(bool(events.SandstormZoneVisible)).override_failure_message(
		"300 Sand tiles must not satisfy normal 1500-tile ZoneDesert").is_false()
	events.StopSandstorm()

	events.SetSkyblockForTest(false, false)
	events.StopRain(true)
	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)


func test_normal_world_load_keeps_1500_thresholds() -> void:
	_write_world(false)
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	assert_int(int(events.SnowTileThreshold)).override_failure_message(
		"Non-Skyblock .wld must keep SnowTileThreshold 1500").is_equal(1500)
	assert_int(int(events.DesertTileThreshold)).override_failure_message(
		"Non-Skyblock .wld must keep DesertTileThreshold 1500").is_equal(1500)
	await Helper.dispose_world(self, world)
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)
