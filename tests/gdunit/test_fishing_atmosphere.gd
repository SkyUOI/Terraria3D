extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"
const WLD_PATH := "user://Worlds/Test.wld"


func _write_world(remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": remix,
		"NotTheBeesWorld": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _spawn_world(remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	_write_world(remix)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var terrain: VoxelTerrain = world.get_node("Terrarin")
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
	world.DayCycleNode.SetMoonPhaseForTest(2)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, terrain]


func _setup_fishing(player: CharacterBody3D, fishing) -> void:
	player.LuckOverrideForTest = 0.0
	fishing.WaterTilesCountOverrideForTest = 150
	fishing.Water1000OverrideForTest = 0
	fishing.HeightLevelOverrideForTest = 1
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	fishing.BiomeOverrideForTest = "Forest"


func _cast_reel(player: CharacterBody3D, fishing, bobber_world: Vector3, ints: Array) -> void:
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("MasterBait", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 1.0])
	var queue := ints.duplicate()
	queue.append_array([1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1])
	fishing.SetRollQueueForTest(queue)
	fishing.ArmCastForTest(bobber_world)
	assert_bool(bool(fishing.ReelIn(player))).is_true()


func test_fishing_world_surface_atmosphere_formula_and_normal_altitudes() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = holder[2]
	var fishing = world.Fishing
	_setup_fishing(player, fishing)

	# Pure vanilla formula with the project width 360 / worldSurface 360 mapping.
	assert_float(float(fishing.FishingAtmosphereForTest(50.0, 50.0, 360.0, 360.0))).override_failure_message(
		"Surface atmosphere must clamp to 1").is_equal_approx(1.0, 0.0001)
	assert_float(float(fishing.FishingAtmosphereForTest(-100.0, 50.0, 360.0, 360.0))).is_equal_approx(1.0, 0.0001)
	assert_float(float(fishing.FishingAtmosphereForTest(290.0, 50.0, 360.0, 360.0))).override_failure_message(
		"delta=240 starts atmosphere scaling").is_equal_approx(0.9987755, 0.0005)
	assert_float(float(fishing.FishingAtmosphereForTest(320.0, 50.0, 360.0, 360.0))).override_failure_message(
		"delta=270 -> atmo 0.4987755").is_equal_approx(0.4987755, 0.0005)
	assert_float(float(fishing.FishingAtmosphereForTest(350.0, 50.0, 360.0, 360.0))).override_failure_message(
		"delta=300 clamps atmo to 0.25").is_equal_approx(0.25, 0.0001)
	# Wider world / larger worldSurface parameters follow vanilla maxTilesX/worldSurface.
	assert_float(float(fishing.FishingAtmosphereForTest(450.0, 0.0, 4200.0, 600.0))).is_equal_approx(0.8, 0.0001)
	assert_float(float(fishing.FishingAtmosphereForTest(0.0, 0.0, 4200.0, 600.0))).is_equal_approx(1.0, 0.0001)
	assert_int(int(fishing.WaterNeededToFishForTest(1.0))).is_equal(300)
	assert_int(int(fishing.WaterNeededToFishForTest(0.5))).is_equal(150)
	assert_int(int(fishing.WaterNeededToFishForTest(0.25))).is_equal(75)
	assert_int(int(fishing.WaterNeededToFishForTest(0.1))).is_equal(75)
	assert_int(int(fishing.WaterNeededToFishForTest(2.0))).is_equal(300)
	assert_int(int(fishing.WaterNeededToFishForTest(0.4987755))).is_equal(149)

	# Integration: level 80 * 0.8 midday = 80 base; 150 water tiles at surface
	# needs 300 -> 0.5 quality -> 40 effective. At delta 270 needs 149 -> no reduction.
	var surface_pos: Vector3 = terrain.to_global(Vector3(0.5, 50.0, 0.5))
	_cast_reel(player, fishing, surface_pos, [0, 1, 2, 3, 4, 5, 99])
	assert_int(int(fishing.LastFishingLevel)).is_equal(80)
	assert_float(float(fishing.LastFishingAtmosphere)).is_equal_approx(1.0, 0.0005)
	assert_int(int(fishing.LastWaterNeededToFish)).is_equal(300)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"Surface 150/300 water quality must halve level 80 -> 40").is_equal(40)

	var sky_pos: Vector3 = terrain.to_global(Vector3(0.5, 320.0, 0.5))
	_cast_reel(player, fishing, sky_pos, [0, 1, 2, 3, 4, 5, 99])
	assert_float(float(fishing.LastFishingAtmosphere)).is_equal_approx(0.4987755, 0.0008)
	assert_int(int(fishing.LastWaterNeededToFish)).is_equal(149)
	assert_int(int(fishing.LastRollFishingLevel)).override_failure_message(
		"High sky atmo 0.5 lowers water requirement so 150 tiles is enough for full level").is_equal(80)

	var space_pos: Vector3 = terrain.to_global(Vector3(0.5, 350.0, 0.5))
	_cast_reel(player, fishing, space_pos, [0, 1, 2, 3, 4, 5, 99])
	assert_float(float(fishing.LastFishingAtmosphere)).is_equal_approx(0.25, 0.0005)
	assert_int(int(fishing.LastWaterNeededToFish)).is_equal(75)
	assert_int(int(fishing.LastRollFishingLevel)).is_equal(80)

	await Helper.dispose_world(self, world)


func test_fishing_atmosphere_uses_remix_playable_surface() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = holder[2]
	var fishing = world.Fishing
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	_setup_fishing(player, fishing)

	# Remix playable surface = normal surface 50 - RemixSurfaceGroundDepth 220 = -170.
	# At the playable surface atmosphere is 1; high above (local Y 240) it clamps to 0.25.
	var surface_pos: Vector3 = terrain.to_global(Vector3(0.5, -170.0, 0.5))
	_cast_reel(player, fishing, surface_pos, [0, 1, 2, 3, 4, 5, 99, 2])
	assert_float(float(fishing.LastFishingAtmosphere)).override_failure_message(
		"Remix playable surface must use atmo 1").is_equal_approx(1.0, 0.0005)
	assert_int(int(fishing.LastWaterNeededToFish)).is_equal(300)
	assert_int(int(fishing.LastRollFishingLevel)).is_equal(40)

	var sky_pos: Vector3 = terrain.to_global(Vector3(0.5, 240.0, 0.5))
	_cast_reel(player, fishing, sky_pos, [0, 1, 2, 3, 4, 5, 99, 2])
	assert_float(float(fishing.LastFishingAtmosphere)).override_failure_message(
		"Remix high-altitude bobber should map delta 410 above playable surface to atmo 0.25").is_equal_approx(0.25, 0.0005)
	assert_int(int(fishing.LastWaterNeededToFish)).is_equal(75)
	assert_int(int(fishing.LastRollFishingLevel)).is_equal(80)

	await Helper.dispose_world(self, world)
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var wld_path := ProjectSettings.globalize_path(WLD_PATH)
	if FileAccess.file_exists(wld_path):
		DirAccess.remove_absolute(wld_path)
