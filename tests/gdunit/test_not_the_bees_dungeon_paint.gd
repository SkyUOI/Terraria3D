extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NOT-THE-BEES-DUNGEON-DEEP-ORANGE-PAINT:
# Vanilla WorldGen.NotTheBees paints every active Dungeon brick (Blue/Green/Pink and
# Cracked variants) with PaintID.DeepOrangePaint 14. Project compressed mapping seeds
# WorldPaint color 14 once (persisted NotTheBeesDungeonPaintSeeded) before GetGood/Drunk/
# Remix passes; normal worlds remain unpainted.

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

func _spawn_world(not_the_bees: bool) -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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

func _scan_dungeon(world: Node) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var ds: Vector2i = progress.DungeonSite
	var origin := Vector3i(ds.x - 16, int(world.DungeonTopY) - 72, ds.y - 16)
	var size := Vector3i(33, 83, 33)
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var counts := {}
	var samples := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				if id in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
						"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick"]:
					counts[id] = int(counts.get(id, 0)) + 1
					if not samples.has(id):
						samples[id] = origin + Vector3i(x, y, z)
	return {"counts": counts, "samples": samples}

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_not_the_bees_dungeon_bricks_painted_deep_orange_14() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_int(int(world.NotTheBeesDungeonPaintColorForTest)).is_equal(14)
	assert_bool(bool(world.NotTheBeesDungeonPaintSeededForTest)).override_failure_message(
		"Not the Bees must mark NotTheBeesDungeonPaintSeeded").is_true()
	var scan := _scan_dungeon(world)
	var counts: Dictionary = scan["counts"]
	var samples: Dictionary = scan["samples"]
	var total := 0
	for k in counts:
		total += int(counts[k])
	assert_int(total).override_failure_message("Dungeon region should contain >1000 bricks, got %s" % str(counts)).is_greater(1000)
	for style in ["BlueDungeonBrick", "GreenDungeonBrick", "PinkDungeonBrick",
			"CrackedBlueBrick", "CrackedGreenBrick", "CrackedPinkBrick"]:
		assert_bool(samples.has(style)).override_failure_message("Missing " + style).is_true()
		if samples.has(style):
			var cell: Vector3i = samples[style]
			assert_int(int(player.BlockPaintColorForTest(cell))).override_failure_message(
				"%s must be painted DeepOrange 14" % style).is_equal(14)
	world.SaveAllState()
	var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
	assert_bool(state_text.contains("NotTheBeesDungeonPaintSeeded")).override_failure_message(
		"world_state.json must persist NotTheBeesDungeonPaintSeeded").is_true()
	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_normal_world_leaves_dungeon_bricks_unpainted() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	assert_bool(bool(world.NotTheBeesDungeonPaintSeededForTest)).is_false()
	var scan := _scan_dungeon(world)
	var samples: Dictionary = scan["samples"]
	assert_bool(samples.has("BlueDungeonBrick")).is_true()
	if samples.has("BlueDungeonBrick"):
		assert_int(int(player.BlockPaintColorForTest(samples["BlueDungeonBrick"]))).is_equal(0)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
