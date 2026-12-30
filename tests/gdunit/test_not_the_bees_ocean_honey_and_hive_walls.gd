extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NOT-THE-BEES-OCEAN-HONEY-AND-HIVE-WALLS:
# Vanilla WorldGen.NotTheBees skips the Dungeon-side ocean/coast (project Dungeon is East at
# DungeonX>0), preserving normal sand/stone/dirt and water. The opposite (West) ocean outside
# the central water band converts to Honey and its Sand to HoneyBlock. Natural walls convert
# by WallID rule to HiveUnsafe(86), preserving MudUnsafe(15), JungleUnsafe(64/204..207),
# Lihzahrd(87), DiscWall(82), Cloud(73), Glass, dungeon walls. Not the Bees worlds seed
# natural HiveWall (108, Wall_86-identical sheet) interiors in the Underground Beehive.

func _write_world(not_the_bees: bool) -> void:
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
		"RemixWorld": false,
		"NotTheBeesWorld": not_the_bees,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(not_the_bees: bool, clear_state: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world(not_the_bees)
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

func _scan_counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var progress = world.get_node("WorldProgress")
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _scan_hive_walls(world: Node, cx: int, cy: int, cz: int) -> Dictionary:
	var counts := {}
	var entries: Array = []
	for y in range(cy - 9, cy + 10):
		for z in range(cz - 11, cz + 12):
			for x in range(cx - 11, cx + 12):
				var air := Vector3i(x, y, z)
				for dir in DIRS:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
					entries.append([solid, normal, wall_id])
	return {"counts": counts, "entries": entries}

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_not_the_bees_dungeon_ocean_preserved_west_honey_and_hive_walls() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var ds_sign: int = int(progress.PlanDungeonSide)
	var dungeon_ocean := "EastOcean" if ds_sign >= 0 else "WestOcean"
	var opposite_ocean := "WestOcean" if ds_sign >= 0 else "EastOcean"
	var fluids = world.FluidSystem
	assert_int(int(fluids.FluidVolumeType(opposite_ocean))).override_failure_message(
		"Not the Bees opposite (%s) ocean water must convert to Honey (type 3)" % opposite_ocean).is_equal(3)
	assert_int(int(fluids.FluidVolumeType(dungeon_ocean))).override_failure_message(
		"Not the Bees Dungeon-side (%s) ocean water must remain Water (type 1)" % dungeon_ocean).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("SkyLake"))).is_equal(3)
	assert_int(int(fluids.FluidVolumeType("SkyLake2"))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("ForestPond"))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("JungleHiveHoney"))).is_equal(3)
	assert_int(int(fluids.FluidVolumeType("UnderworldLava"))).is_equal(2)

	# Opposite ocean coast: Sand -> HoneyBlock; no raw Sand remains in the strip.
	var opp_origin_x: int = -164 if ds_sign >= 0 else 148
	var dung_origin_x: int = 148 if ds_sign >= 0 else -164
	var opp := _scan_counts(world, Vector3i(opp_origin_x, 14, -16), Vector3i(16, 36, 33))
	assert_int(int(opp.get("HoneyBlock", 0))).override_failure_message(
		"Opposite ocean sand must convert to HoneyBlock, got %s" % str(opp)).is_greater(40)
	assert_int(int(opp.get("Sand", 0))).is_equal(0)
	# Dungeon-side ocean coast is skipped entirely: normal Sand/Sandstone kept.
	var dung := _scan_counts(world, Vector3i(dung_origin_x, 14, -16), Vector3i(16, 36, 33))
	assert_int(int(dung.get("Sand", 0))).override_failure_message(
		"Dungeon-side ocean must keep normal Sand, got %s" % str(dung)).is_greater(40)
	assert_int(int(dung.get("HoneyBlock", 0))).is_equal(0)
	assert_int(int(dung.get("HiveBlock", 0))).override_failure_message(
		"Dungeon-side ocean must not convert terrain to HiveBlock, got %s" % str(dung)).is_equal(0)

	# Vanilla WallID conversion rule (MudUnsafe/Jungle/Lihzahrd/Disc/Cloud/Glass/Dungeon kept).
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(15))).override_failure_message(
		"MudUnsafe (15) must not convert to HiveUnsafe").is_equal(15)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(64))).is_equal(64)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(204))).is_equal(204)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(207))).is_equal(207)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(87))).is_equal(87)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(82))).is_equal(82)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(73))).is_equal(73)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(62))).is_equal(62)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(21))).is_equal(21)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(7))).is_equal(7)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(63))).is_equal(64)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(2))).is_equal(2)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(196))).is_equal(196)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(1))).override_failure_message(
		"StoneWall (1) must convert to HiveUnsafe (86)").is_equal(86)
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(108))).is_equal(86)
	assert_str(str(world.NotTheBeesWallIdForTest("StoneWall"))).is_equal("HiveWall")
	assert_str(str(world.NotTheBeesWallIdForTest("DiscWall"))).is_equal("DiscWall")
	assert_str(str(world.NotTheBeesWallIdForTest("HiveWall"))).is_equal("HiveWall")
	assert_int(int(world.NotTheBeesConvertWallTypeForTest(24))).is_equal(24)
	assert_str(str(world.NotTheBeesWallIdForTest("MudstoneBrickWall"))).is_equal("MudstoneBrickWall")

	# Natural HiveWall backgrounds inside the generated Beehive dome, seeded once.
	assert_bool(bool(world.NotTheBeesHiveWallsSeededForTest)).override_failure_message(
		"Not the Bees world must mark NotTheBeesHiveWallsSeeded").is_true()
	assert_bool(bool(world.NaturalSkyWallsSeededForTest)).is_true()
	var cy := int(world.HiveCenterY)
	var hive: Vector2i = progress.HiveSite
	var scan := _scan_hive_walls(world, hive.x, cy, hive.y)
	var counts: Dictionary = scan["counts"]
	var entries: Array = scan["entries"]
	assert_int(int(counts.get("HiveWall", 0))).override_failure_message(
		"Beehive interior must have natural HiveWall backgrounds, got %s" % str(counts)).is_greater(100)
	assert_int(counts.size()).override_failure_message(
		"Beehive natural walls must all be HiveWall, got %s" % str(counts)).is_equal(1)
	assert_bool(entries.size() > 0).is_true()
	if entries.size() > 0:
		var sample: Array = entries[0]
		var solid: Vector3i = sample[0]
		var normal: Vector3i = sample[1]
		assert_str(str(world.Walls.GetWallId(solid, normal))).is_equal("HiveWall")
		assert_str(str(world.Walls.GetWallTexturePathForTest(solid, normal))).ends_with("Wall_108.png")
		assert_bool(world.Walls.RemoveWall(solid, normal)).is_true()
		world.SaveAllState()
		var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
		assert_bool(state_text.contains("NotTheBeesHiveWallsSeeded")).override_failure_message(
			"world_state.json must persist NotTheBeesHiveWallsSeeded").is_true()
		await Helper.dispose_world(self, world)
		var reloaded: Array = await _spawn_world(true, false)
		var world2: Node = reloaded[0]
		assert_bool(bool(world2.NotTheBeesHiveWallsSeededForTest)).is_true()
		assert_bool(bool(world2.Walls.HasWall(solid, normal))).override_failure_message(
			"Removed natural hive wall must not respawn after reload").is_false()
		await Helper.dispose_world(self, world2)
	_cleanup_world_files()

func test_normal_world_keeps_both_oceans_water_and_skips_notbees_hive_walls() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var fluids = world.FluidSystem
	assert_int(int(fluids.FluidVolumeType("WestOcean"))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("EastOcean"))).is_equal(1)
	assert_int(int(fluids.FluidVolumeType("SkyLake"))).is_equal(1)
	assert_bool(bool(world.NotTheBeesHiveWallsSeededForTest)).is_false()
	var progress = world.get_node("WorldProgress")
	var hive: Vector2i = progress.HiveSite
	var scan := _scan_hive_walls(world, hive.x, int(world.HiveCenterY), hive.y)
	assert_int(int(scan["counts"].get("HiveWall", 0))).is_equal(0)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
