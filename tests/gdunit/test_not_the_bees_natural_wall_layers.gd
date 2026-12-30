extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"
const DIRS := [
	Vector3i.LEFT, Vector3i.RIGHT, Vector3i.DOWN, Vector3i.UP, Vector3i.BACK, Vector3i.FORWARD,
]

# Regression for NOT-THE-BEES-NATURAL-MUSHROOM-MUD-WALLS:
# Not the Bees Glowing Mushroom biome cavity gets natural background wall panels:
# Mud shell faces keep MudWallUnsafe(15) (MudUnsafe excluded from Hive conversion),
# MushroomGrass/GlowingMushroomBlock faces convert MushroomUnsafe(80) -> HiveUnsafe(86)
# represented by project HiveWall(108, identical Wall_86 sheet). Persisted once.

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

func _scan_mushroom_walls(world: Node, cx: int, cy: int, cz: int) -> Dictionary:
	var counts := {}
	var samples := {}
	for y in range(cy - 8, cy + 9):
		for z in range(cz - 13, cz + 14):
			for x in range(cx - 15, cx + 16):
				var air := Vector3i(x, y, z)
				for dir in DIRS:
					var solid: Vector3i = air + dir
					var normal: Vector3i = -dir
					if not bool(world.Walls.HasWall(solid, normal)):
						continue
					var wall_id := str(world.Walls.GetWallId(solid, normal))
					counts[wall_id] = int(counts.get(wall_id, 0)) + 1
					if not samples.has(wall_id):
						samples[wall_id] = [solid, normal]
	return {"counts": counts, "samples": samples}

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_not_the_bees_mushroom_mud_and_hive_wall_layers() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	assert_bool(bool(world.NotTheBeesMushroomWallsSeededForTest)).override_failure_message(
		"Not the Bees must mark NotTheBeesMushroomWallsSeeded").is_true()
	var progress = world.get_node("WorldProgress")
	var mu: Vector2i = progress.MushroomSite
	var scan := _scan_mushroom_walls(world, mu.x, int(world.MushroomCenterY), mu.y)
	var counts: Dictionary = scan["counts"]
	var samples: Dictionary = scan["samples"]
	assert_int(int(counts.get("MudWallUnsafe", 0))).override_failure_message(
		"Mushroom biome Mud shell faces must seed MudWallUnsafe, got %s" % str(counts)).is_greater(50)
	assert_int(int(counts.get("HiveWall", 0))).override_failure_message(
		"MushroomUnsafe(80) faces must convert to HiveWall, got %s" % str(counts)).is_greater(50)
	assert_int(int(counts.get("MushroomWallUnsafe", 0))).override_failure_message(
		"MushroomUnsafe(80) must be converted to HiveWall in Not the Bees").is_equal(0)
	if samples.has("MudWallUnsafe"):
		var s: Array = samples["MudWallUnsafe"]
		assert_str(str(world.Walls.GetWallTexturePathForTest(s[0], s[1]))).ends_with("Wall_15.png")
	if samples.has("HiveWall"):
		var h: Array = samples["HiveWall"]
		assert_str(str(world.Walls.GetWallTexturePathForTest(h[0], h[1]))).ends_with("Wall_108.png")
	# Persist flag + remove a natural mud wall; reload must not reseed.
	if samples.has("MudWallUnsafe"):
		var m: Array = samples["MudWallUnsafe"]
		var solid: Vector3i = m[0]
		var normal: Vector3i = m[1]
		assert_bool(world.Walls.RemoveWall(solid, normal)).is_true()
		world.SaveAllState()
		var state_text := FileAccess.get_file_as_string(ProjectSettings.globalize_path(STATE_PATH))
		assert_bool(state_text.contains("NotTheBeesMushroomWallsSeeded")).override_failure_message(
			"world_state.json must persist NotTheBeesMushroomWallsSeeded").is_true()
		await Helper.dispose_world(self, world)
		var reloaded: Array = await _spawn_world(true, false)
		var world2: Node = reloaded[0]
		assert_bool(bool(world2.NotTheBeesMushroomWallsSeededForTest)).is_true()
		assert_bool(bool(world2.Walls.HasWall(solid, normal))).override_failure_message(
			"Removed natural mushroom wall must not respawn after reload").is_false()
		await Helper.dispose_world(self, world2)
	_cleanup_world_files()

func test_normal_world_skips_not_the_bees_mushroom_walls() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	assert_bool(bool(world.NotTheBeesMushroomWallsSeededForTest)).is_false()
	var progress = world.get_node("WorldProgress")
	var mu: Vector2i = progress.MushroomSite
	var scan := _scan_mushroom_walls(world, mu.x, int(world.MushroomCenterY), mu.y)
	assert_int(int(scan["counts"].size())).is_equal(0)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
