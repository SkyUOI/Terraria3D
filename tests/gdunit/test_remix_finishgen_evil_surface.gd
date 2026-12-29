extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-FINISHREMIX-EVIL-SURFACE-AND-OUTER-STRIPS:
# Vanilla WorldGen.FinishRemixWorld / SpreadingGrass remix pass converts active terrain
# above Main.worldSurface (global lowest surface + 25 tiles) and in the outer maxTilesX/7
# strips to the world evil (Convert type 1 Corruption / type 4 Crimson), with Drunk+Remix
# splitting by world X half. Compressed 3D mapping: horizontal worldSurface line Y=6
# (OceanSeabedFloorY 20 - 14-block buffer), outer strips |worldX| >= 129, exact vanilla
# conversion sets; sky island/lake grass & stone are covered by test_remix_finishgen_paint.gd.

func _write_world_file(evil: String, drunk: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": drunk,
		"GetGoodWorld": false,
		"RemixWorld": true,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool, evil: String, drunk: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(evil, drunk)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for Remix player settle.").is_true()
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

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _id(progress: Node, m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func _counts(world: Node, origin: Vector3i, size: Vector3i) -> Dictionary:
	var progress = world.get_node("WorldProgress")
	var buf := _gen(world, origin, size)
	var counts := {}
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id := _id(progress, int(buf.get_voxel(x, y, z, 0)))
				counts[id] = int(counts.get(id, 0)) + 1
	return counts

func _block_at(world: Node, cell: Vector3i) -> String:
	var buf := _gen(world, cell, Vector3i(1, 1, 1))
	return _id(world.get_node("WorldProgress"), int(buf.get_voxel(0, 0, 0, 0)))

func _assert_overlap_equal(world: Node, origin: Vector3i, size: Vector3i, label: String) -> void:
	var full := _gen(world, origin, size)
	var off := Vector3i(3, 3, 3)
	var sub_size := Vector3i(10, 10, 10)
	var sub := _gen(world, origin + off, sub_size)
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					assert_bool(false).override_failure_message(
						"%s chunk overlap mismatch at local (%d,%d,%d)" % [label, x, y, z]).is_true()
					return

func test_remix_corruption_finishgen_evil_surface_outer_strips_and_seams() -> void:
	var holder: Array = await _spawn_world(true, "Corruption", false)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	assert_int(int(world.RemixFinishPaintColorForXForTest(5))).is_equal(22)

	# 1. Top roof above worldSurface line Y=6 converts Stone -> Ebonstone; Dirt/Mud stay.
	var upper := _counts(world, Vector3i(-8, 20, -8), Vector3i(16, 24, 16))
	assert_int(int(upper.get("Ebonstone", 0))).override_failure_message(
		"Remix Corruption surface conversion must produce Ebonstone").is_greater(2500)
	# Vanilla FinalSeedCleanup runs after FinishRemixWorld and hardens any unsupported
	# Silt left in the relocated roof into Stone (TileID 1), so a few post-conversion
	# Stone cells are authentic; all bulk roof Stone must already be Ebonstone.
	assert_int(int(upper.get("Stone", 0))).override_failure_message(
		"Remix top roof may only retain FinalSeedCleanup Silt->Stone residue").is_between(0, 64)
	assert_int(int(upper.get("Grass", 0))).is_equal(0)
	assert_str(_block_at(world, Vector3i(0, 50, 0))).override_failure_message(
		"Remix top roof at worldSurface must be Ebonstone").is_equal("Ebonstone")

	# 2. Below the line and outside the outer strips, center stone stays normal.
	var center_band := _counts(world, Vector3i(-8, -270, -8), Vector3i(16, 32, 16))
	assert_int(int(center_band.get("Stone", 0))).override_failure_message(
		"Center underground below worldSurface line stays normal Stone").is_greater(100)
	assert_int(int(center_band.get("Ebonstone", 0))).is_equal(0)

	# 3. Outer 1/7 strip (|x| >= 129) converts every depth: underground Stone and the
	#    relocated ocean Sand/Sandstone become Ebonstone/EbonsandBlock/CorruptSandstone.
	var outer_band := _counts(world, Vector3i(130, -270, -8), Vector3i(16, 32, 16))
	assert_int(int(outer_band.get("Ebonstone", 0))).override_failure_message(
		"Outer strip underground Stone must convert to Ebonstone").is_greater(100)
	assert_int(int(outer_band.get("Stone", 0))).override_failure_message(
		"Outer strip underground must not retain normal Stone").is_equal(0)
	var ocean := _counts(world, Vector3i(-200, -208, -8), Vector3i(16, 40, 16))
	assert_int(int(ocean.get("EbonsandBlock", 0))).override_failure_message(
		"Outer strip ocean Sand must convert to EbonsandBlock").is_greater(200)
	assert_int(int(ocean.get("CorruptSandstone", 0))).override_failure_message(
		"Outer strip ocean Sandstone must convert to CorruptSandstone").is_greater(800)
	assert_int(int(ocean.get("Sand", 0))).is_equal(0)
	assert_int(int(ocean.get("Sandstone", 0))).is_equal(0)

	# 4. Relocated center surface remains normal Grass; chunk seams across the outer
	#    strip boundary x=-129 and the horizontal line Y=6 stay exact.
	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	assert_str(_block_at(world, Vector3i(0, playable, 0))).is_equal("Grass")
	_assert_overlap_equal(world, Vector3i(-136, -270, -8), Vector3i(16, 16, 16), "RemixOuterStripBoundary")
	_assert_overlap_equal(world, Vector3i(-8, 0, -8), Vector3i(16, 14, 16), "RemixWorldSurfaceLine")
	_assert_overlap_equal(world, Vector3i(-200, -208, -8), Vector3i(16, 16, 16), "RemixOuterOcean")
	print("Remix evil surface Corruption test: upper=%s upper_ebon=%d center_stone=%d outer_evil=%d ocean_ebonsand=%d ocean_corruptsandstone=%d" % [
		str(upper), int(upper.get("Ebonstone", 0)), int(center_band.get("Stone", 0)),
		int(outer_band.get("Ebonstone", 0)), int(ocean.get("EbonsandBlock", 0)),
		int(ocean.get("CorruptSandstone", 0))])
	await Helper.dispose_world(self, world)

func test_remix_crimson_and_drunk_split_finishgen_evil_conversion() -> void:
	var crimson_holder: Array = await _spawn_world(true, "Crimson", false)
	var crimson_world: Node = crimson_holder[0]
	var crimson_progress = crimson_world.get_node("WorldProgress")
	assert_bool(bool(crimson_world.RemixTerrainActiveForTest)).is_true()
	var c_upper := _counts(crimson_world, Vector3i(-8, 20, -8), Vector3i(16, 24, 16))
	assert_int(int(c_upper.get("Crimstone", 0))).override_failure_message(
		"Remix Crimson surface conversion must produce Crimstone").is_greater(2500)
	assert_int(int(c_upper.get("Stone", 0))).override_failure_message(
		"Remix Crimson roof may only retain FinalSeedCleanup Silt->Stone residue").is_between(0, 64)
	assert_str(_block_at(crimson_world, Vector3i(0, 50, 0))).is_equal("Crimstone")
	var c_outer := _counts(crimson_world, Vector3i(130, -270, -8), Vector3i(16, 32, 16))
	assert_int(int(c_outer.get("Crimstone", 0))).is_greater(100)
	assert_int(int(c_outer.get("Stone", 0))).is_equal(0)
	var c_ocean := _counts(crimson_world, Vector3i(185, -208, -8), Vector3i(16, 40, 16))
	assert_int(int(c_ocean.get("CrimsandBlock", 0))).override_failure_message(
		"Outer strip ocean Sand must convert to CrimsandBlock on Crimson worlds").is_greater(200)
	assert_int(int(c_ocean.get("CrimsonSandstone", 0))).is_greater(300)
	assert_int(int(c_ocean.get("Sand", 0))).is_equal(0)
	assert_int(int(c_ocean.get("Sandstone", 0))).is_equal(0)
	var c_center := _counts(crimson_world, Vector3i(-8, -270, -8), Vector3i(16, 32, 16))
	assert_int(int(c_center.get("Stone", 0))).is_greater(100)
	assert_int(int(c_center.get("Crimstone", 0))).is_equal(0)
	assert_str(_block_at(crimson_world, Vector3i(0, int(crimson_progress.GetPlayableSurfaceHeightAt(0, 0)), 0))).is_equal("Grass")
	print("Remix evil surface Crimson test: upper_crimstone=%d outer_crimstone=%d ocean_crimsand=%d ocean_crimsonsandstone=%d" % [
		int(c_upper.get("Crimstone", 0)), int(c_outer.get("Crimstone", 0)),
		int(c_ocean.get("CrimsandBlock", 0)), int(c_ocean.get("CrimsonSandstone", 0))])
	await Helper.dispose_world(self, crimson_world)

	# Drunk+Remix seed 2026 (crimsonLeft=false): left x<0 Corruption, right x>0 Crimson.
	var drunk_holder: Array = await _spawn_world(true, "Corruption", true)
	var drunk_world: Node = drunk_holder[0]
	var drunk_progress = drunk_world.get_node("WorldProgress")
	assert_bool(bool(drunk_world.DrunkWorldActiveForTest)).is_true()
	var d_upper := _counts(drunk_world, Vector3i(-8, 20, -8), Vector3i(16, 24, 16))
	assert_int(int(d_upper.get("Ebonstone", 0))).override_failure_message(
		"Drunk+Remix left half top roof must convert to Ebonstone").is_greater(500)
	assert_int(int(d_upper.get("Crimstone", 0))).override_failure_message(
		"Drunk+Remix right half top roof must convert to Crimstone").is_greater(500)
	assert_int(int(d_upper.get("Stone", 0))).override_failure_message(
		"Drunk+Remix top roof may only retain FinalSeedCleanup Silt->Stone residue").is_between(0, 64)
	assert_str(_block_at(drunk_world, Vector3i(0, 50, 0))).is_equal("Ebonstone")
	var d_left_ocean := _counts(drunk_world, Vector3i(-200, -208, -8), Vector3i(16, 40, 16))
	assert_int(int(d_left_ocean.get("EbonsandBlock", 0))).is_greater(200)
	assert_int(int(d_left_ocean.get("CorruptSandstone", 0))).is_greater(800)
	var d_right_ocean := _counts(drunk_world, Vector3i(185, -208, -8), Vector3i(16, 40, 16))
	assert_int(int(d_right_ocean.get("CrimsandBlock", 0))).is_greater(200)
	assert_int(int(d_right_ocean.get("CrimsonSandstone", 0))).is_greater(300)
	var d_left_band := _counts(drunk_world, Vector3i(-145, -270, -8), Vector3i(16, 32, 16))
	assert_int(int(d_left_band.get("Ebonstone", 0))).is_greater(100)
	assert_int(int(d_left_band.get("Stone", 0))).override_failure_message(
		"Drunk+Remix left outer band may only retain FinalSeedCleanup Silt->Stone residue").is_between(0, 64)
	var d_right_band := _counts(drunk_world, Vector3i(130, -270, -8), Vector3i(16, 32, 16))
	assert_int(int(d_right_band.get("Crimstone", 0))).is_greater(100)
	assert_int(int(d_right_band.get("Stone", 0))).override_failure_message(
		"Drunk+Remix right outer band may only retain FinalSeedCleanup Silt->Stone residue").is_between(0, 64)
	_assert_overlap_equal(drunk_world, Vector3i(-8, 0, -8), Vector3i(16, 14, 16), "RemixDrunkSurfaceSplit")
	print("Remix evil surface Drunk+Remix split test: left_top_ebon=%d right_top_crim=%d left_ocean_ebonsand=%d right_ocean_crimsand=%d" % [
		int(d_upper.get("Ebonstone", 0)), int(d_upper.get("Crimstone", 0)),
		int(d_left_ocean.get("EbonsandBlock", 0)), int(d_right_ocean.get("CrimsandBlock", 0))])
	await Helper.dispose_world(self, drunk_world)
