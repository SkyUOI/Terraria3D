extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const WLD_PATH := "user://Worlds/Test.wld"
const STATE_PATH := "user://Worlds/Test/world_state.json"

# Regression for NOT-THE-BEES-JUNGLE-VINES-PARITY:
# Vanilla FinishNotTheBees converts Vines(52) whose supporting tile is JungleGrass(60)
# or JungleVines(62) into JungleVines(62). Not the Bees surface Grass is converted to
# JungleGrass, so generated Vines columns become JungleVines; normal worlds keep Vines.
# JungleVines is appended after all existing palette rows (legacy model IDs preserved),
# cutout-rendered from Tiles_62.png, and drops VineRope under CordageGuide like tile 62.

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

func _scan_surface_region(world: Node, x0: int, z0: int, extent: int) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var min_s := 100000
	var max_s := -100000
	for z in range(z0, z0 + extent):
		for x in range(x0, x0 + extent):
			var s := int(progress.GetSurfaceHeightAt(x, z))
			min_s = mini(min_s, s)
			max_s = maxi(max_s, s)
	var y0 := min_s - 3
	var sy := max_s - min_s + 8
	var buf := VoxelBuffer.new()
	buf.create(extent, sy, extent)
	world.Terrain.generator.generate_block(buf, Vector3i(x0, y0, z0), 0)
	var counts := {}
	var samples := {}
	var unsupported_vines := 0
	for z in extent:
		for x in extent:
			for y in sy:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				var id := str(progress.GetBlockIdForModel(m))
				counts[id] = int(counts.get(id, 0)) + 1
				if not samples.has(id):
					samples[id] = Vector3i(x0 + x, y0 + y, z0 + z)
				if id == "Vines" and y > 0:
					var below_id := str(progress.GetBlockIdForModel(int(buf.get_voxel(x, y - 1, z, 0))))
					if below_id == "JungleGrass" or below_id == "JungleVines":
						unsupported_vines += 1
	return {"counts": counts, "samples": samples, "unconverted_support_vines": unsupported_vines}

func _cleanup_world_files() -> void:
	for path in [ProjectSettings.globalize_path(WLD_PATH), ProjectSettings.globalize_path(STATE_PATH)]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_not_the_bees_surface_vines_convert_to_jungle_vines() -> void:
	var holder: Array = await _spawn_world(true)
	var world: Node = holder[0]
	var vine_model := int(world.GetBlockModel("JungleVines"))
	assert_int(vine_model).override_failure_message(
		"JungleVines model must be registered").is_greater(0)
	var scan := _scan_surface_region(world, -40, -40, 81)
	var counts: Dictionary = scan["counts"]
	assert_int(int(counts.get("JungleGrass", 0))).override_failure_message(
		"Not the Bees surface must be JungleGrass, got %s" % str(counts)).is_greater(100)
	assert_int(int(counts.get("JungleVines", 0))).override_failure_message(
		"Not the Bees surface Vines above JungleGrass must convert to JungleVines, got %s" % str(counts)).is_greater(0)
	assert_int(int(scan["unconverted_support_vines"])).override_failure_message(
		"Any Vines supported by JungleGrass/JungleVines must convert, got %s" % str(counts)).is_equal(0)
	var sample: Vector3i = scan["samples"].get("JungleVines", Vector3i.ZERO)
	if sample != Vector3i.ZERO:
		assert_str(str(world.GetVoxelBlockId(sample + Vector3i.DOWN))).is_equal("JungleGrass")
	await Helper.dispose_world(self, world)
	_cleanup_world_files()

func test_normal_world_keeps_vines_block() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	assert_int(int(world.GetBlockModel("JungleVines"))).is_greater(0)
	var scan := _scan_surface_region(world, -40, -40, 81)
	var counts: Dictionary = scan["counts"]
	assert_int(int(counts.get("Vines", 0))).override_failure_message(
		"Normal world should still generate Vines, got %s" % str(counts)).is_greater(0)
	assert_int(int(counts.get("JungleVines", 0))).override_failure_message(
		"Normal world must not convert Vines to JungleVines").is_equal(0)
	await Helper.dispose_world(self, world)
	_cleanup_world_files()
