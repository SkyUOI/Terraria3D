extends GdUnitTestSuite

# Regression suite for bounded Small / Medium / Large worlds vs unbounded Infinite worlds:
# - Dimensions, Underworld depth, Ocean boundaries, and Sky Island / Sky Lake counts scale
#   strictly across Small (240x200 / depth 304 / 3 islands) -> Medium (360x300 / depth 456 /
#   5 islands) -> Large (480x400 / depth 608 / 7 islands, 3 lakes).
# - Bounded worlds enforce VoxelTerrain.Bounds, generate Air outside BoundHalfX/BoundHalfZ,
#   and clamp player movement inside the world edge.
# - Bounded non-Drunk worlds generate ONLY the selected evil biome (Corruption OR Crimson),
#   whereas Drunk bounded worlds and Infinite worlds allow both to coexist.
# - Infinite worlds stay unbounded (IsBounded == false) and continue generating terrain far
#   beyond the core macro footprint.

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _write_test_world(size: String, evil: String, drunk: bool = false) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 1234567,
		"WorldSize": size,
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": drunk,
	}))
	f.close()
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)


func _spawn_configured(size: String, evil: String, drunk: bool = false) -> Node:
	_write_test_world(size, evil, drunk)
	var world: Node = Helper.spawn_world(self, true)
	get_tree().current_scene = world
	world.get_node("SpawnManager/SpawnTimer").stop()
	await get_tree().process_frame
	await get_tree().process_frame
	return world


func _count_non_air(world: Node, origin: Vector3i, size: Vector3i) -> int:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	var solid := 0
	for z in size.z:
		for x in size.x:
			for y in size.y:
				if buf.get_voxel(x, y, z, 0) != 0:
					solid += 1
	return solid


func test_small_medium_large_and_infinite_scaling_and_bounds() -> void:
	# 1. Small bounded Crimson world
	var w_small := await _spawn_configured("Small", "Crimson", false)
	var p_small = w_small.get_node("WorldProgress")
	assert_str(str(p_small.PlanWorldSize)).is_equal("Small")
	assert_bool(bool(p_small.PlanIsBounded)).is_true()
	assert_int(int(p_small.PlanMacroHalfX)).is_equal(120)
	assert_int(int(p_small.PlanMacroHalfZ)).is_equal(100)
	assert_int(int(p_small.PlanBoundHalfX)).is_equal(148)
	assert_int(int(p_small.PlanUnderworldBaseDepth)).is_equal(304)
	assert_int(int(p_small.PlanSkyIslandCount)).is_equal(3)
	assert_bool(bool(p_small.PlanHasCrimson)).is_true()
	assert_bool(bool(p_small.PlanHasCorruption)).override_failure_message(
		"Bounded Crimson Small world must not generate Corruption").is_false()
	assert_int(_count_non_air(w_small, Vector3i(0, 40, 0), Vector3i(8, 16, 8))).is_greater(0)
	assert_int(_count_non_air(w_small, Vector3i(160, 20, 0), Vector3i(8, 40, 8))).override_failure_message(
		"Bounded Small world must generate only Air outside BoundHalfX=148").is_equal(0)
	var bounds_small: AABB = w_small.Terrain.bounds
	assert_float(bounds_small.size.x).is_less_equal(360.0)
	# Verify player boundary clamp prevents moving past BoundHalfX on bounded worlds.
	var player_small: CharacterBody3D = w_small.get_node("Player")
	player_small.Enable = true
	player_small.global_position = w_small.Terrain.to_global(Vector3(260.0, 60.0, 0.0))
	await get_tree().physics_frame
	await get_tree().physics_frame
	var clamped_local: Vector3 = w_small.Terrain.to_local(player_small.global_position)
	assert_float(clamped_local.x).override_failure_message(
		"Bounded Small world must clamp player inside BoundHalfX=148, got %.1f" % clamped_local.x).is_less_equal(146.5)
	await Helper.dispose_world(self, w_small)

	# 2. Medium bounded Corruption world
	var w_med := await _spawn_configured("Medium", "Corruption", false)
	var p_med = w_med.get_node("WorldProgress")
	assert_str(str(p_med.PlanWorldSize)).is_equal("Medium")
	assert_bool(bool(p_med.PlanIsBounded)).is_true()
	assert_int(int(p_med.PlanMacroHalfX)).is_equal(180)
	assert_int(int(p_med.PlanUnderworldBaseDepth)).is_equal(456)
	assert_int(int(p_med.PlanSkyIslandCount)).is_equal(5)
	assert_bool(bool(p_med.PlanHasCorruption)).is_true()
	assert_bool(bool(p_med.PlanHasCrimson)).is_false()
	assert_int(_count_non_air(w_med, Vector3i(240, 20, 0), Vector3i(8, 40, 8))).override_failure_message(
		"Bounded Medium world must generate only Air outside BoundHalfX=212").is_equal(0)
	await Helper.dispose_world(self, w_med)

	# 3. Large bounded Drunk world (scales to 480x400 / depth 608 / 7 islands / 3 lakes + dual evil)
	var w_large := await _spawn_configured("Large", "Corruption", true)
	var p_large = w_large.get_node("WorldProgress")
	assert_str(str(p_large.PlanWorldSize)).is_equal("Large")
	assert_bool(bool(p_large.PlanIsBounded)).is_true()
	assert_int(int(p_large.PlanMacroHalfX)).is_equal(240)
	assert_int(int(p_large.PlanMacroHalfZ)).is_equal(200)
	assert_int(int(p_large.PlanUnderworldBaseDepth)).is_equal(608)
	assert_int(int(p_large.PlanSkyIslandCount)).is_equal(7)
	assert_int(int(p_large.PlanSkyLakeCount)).is_equal(3)
	assert_bool(bool(p_large.PlanHasCorruption)).is_true()
	assert_bool(bool(p_large.PlanHasCrimson)).override_failure_message(
		"Drunk Large world must enable both Corruption and Crimson").is_true()
	assert_int(_count_non_air(w_large, Vector3i(230, 10, 0), Vector3i(8, 40, 8))).override_failure_message(
		"Large world must have terrain inside BoundHalfX=276").is_greater(0)
	assert_int(_count_non_air(w_large, Vector3i(300, 10, 0), Vector3i(8, 40, 8))).override_failure_message(
		"Bounded Large world must generate only Air outside BoundHalfX=276").is_equal(0)
	await Helper.dispose_world(self, w_large)

	# 4. Infinite world (unbounded, dual evil, generates terrain far past ±320)
	var w_inf := await _spawn_configured("Infinite", "Corruption", false)
	var p_inf = w_inf.get_node("WorldProgress")
	assert_str(str(p_inf.PlanWorldSize)).is_equal("Infinite")
	assert_bool(bool(p_inf.PlanIsBounded)).is_false()
	assert_bool(bool(p_inf.PlanHasCorruption)).is_true()
	assert_bool(bool(p_inf.PlanHasCrimson)).is_true()
	assert_int(_count_non_air(w_inf, Vector3i(340, 20, 0), Vector3i(8, 50, 8))).override_failure_message(
		"Infinite world must continue generating solid terrain far past bounded limits").is_greater(0)
	await Helper.dispose_world(self, w_inf)
