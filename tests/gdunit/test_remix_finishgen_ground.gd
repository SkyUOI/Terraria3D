extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-FINISHREMIX-DIRT-GRASS-AND-OBSIDIAN:
# Vanilla WorldGen.FinishRemixWorld (WorldGen.cs:21878):
# - converts active Dirt (TileID 0) inside the Relocated surface band
#   (rockLayer < y < maxTilesY - 350) into Grass (TileID 2) when any of its 8 neighbors
#   is inactive or non-solid;
# - kills active Underworld Obsidian (TileID 56).
# Compressed 3D mapping: LOD0 base-terrain post-pass on depth
# RemixSurfaceGroundDepth..RemixMushroomLowDepth-1 with a 3x3x3 neighborhood; Remix
# worlds skip native Underworld Obsidian generation (same final air voxel).

func _write_world_file(seed_value: int, remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": "Test",
		"Seed": seed_value,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": remix,
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool, seed_value: int, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(seed_value, remix)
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

func _gen(world: Node, origin: Vector3i, size: Vector3i) -> VoxelBuffer:
	var buf := VoxelBuffer.new()
	buf.create(size.x, size.y, size.z)
	world.Terrain.generator.generate_block(buf, origin, 0)
	return buf

func _id(progress: Node, m: int) -> String:
	return "Air" if m == 0 else str(progress.GetBlockIdForModel(m))

func test_remix_exposed_dirt_to_grass_and_chunk_seam_overlap() -> void:
	var holder: Array = await _spawn_world(true, 2026, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var playable := int(progress.GetPlayableSurfaceHeightAt(0, 0))
	# Relocated surface band: depthNormal 220..329 maps to worldY around
	# playable .. playable-109. This region sits inside the dirt/mud transition.
	var origin := Vector3i(-16, playable - 80, -16)
	var size := Vector3i(32, 32, 32)
	var buf := _gen(world, origin, size)

	var dirt_total := 0
	var grass_total := 0
	var exposed_dirt := 0
	var exposed_grass := 0
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var id := _id(progress, int(buf.get_voxel(x, y, z, 0)))
				if id == "Dirt":
					dirt_total += 1
				elif id == "Grass":
					grass_total += 1
				if id != "Dirt" and id != "Grass":
					continue
				if x == 0 or y == 0 or z == 0 or x == size.x - 1 or y == size.y - 1 or z == size.z - 1:
					continue
				var open := false
				for dz in range(-1, 2):
					for dx in range(-1, 2):
						for dy in range(-1, 2):
							if dx == 0 and dy == 0 and dz == 0:
								continue
							if int(buf.get_voxel(x + dx, y + dy, z + dz, 0)) == 0:
								open = true
								break
						if open:
							break
					if open:
						break
				if open:
					if id == "Dirt":
						exposed_dirt += 1
					else:
						exposed_grass += 1
	assert_int(dirt_total).override_failure_message(
		"Band region must still contain solid interior Dirt").is_greater(100)
	assert_int(grass_total).override_failure_message(
		"Band region must contain converted Grass patches").is_greater(0)
	assert_int(exposed_dirt).override_failure_message(
		"FinishRemixWorld must convert every exposed Dirt to Grass").is_equal(0)
	assert_int(exposed_grass).override_failure_message(
		"Converted Grass must exist on air-exposed faces").is_greater(0)

	# Generating a sub-buffer must equal the same cells from the larger buffer: boundary
	# neighbors outside the local buffer use RemixBaseBlock matching FillRemixTerrain.
	var off := Vector3i(3, 3, 3)
	var sub_size := Vector3i(10, 10, 10)
	var sub := _gen(world, origin + off, sub_size)
	var mismatches := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != buf.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					mismatches += 1
	assert_int(mismatches).override_failure_message(
		"Remix exposed-Dirt seam overlap mismatch across chunk boundary").is_equal(0)
	print("Remix ground test: playable=%d dirt=%d grass=%d exposed_grass=%d" % [
		playable, dirt_total, grass_total, exposed_grass])
	await Helper.dispose_world(self, world)

func test_remix_removes_native_underworld_obsidian_but_normal_keeps_it() -> void:
	var region_origin := Vector3i(40, -430, 40)
	var region_size := Vector3i(32, 32, 32)

	var remix_holder: Array = await _spawn_world(true, 2026, true)
	var remix_world: Node = remix_holder[0]
	var remix_progress = remix_world.get_node("WorldProgress")
	assert_bool(bool(remix_world.RemixTerrainActiveForTest)).is_true()
	var remix_buf := _gen(remix_world, region_origin, region_size)
	var remix_obsidian := 0
	var remix_ash := 0
	for z in region_size.z:
		for x in region_size.x:
			for y in region_size.y:
				var id := _id(remix_progress, int(remix_buf.get_voxel(x, y, z, 0)))
				if id == "Obsidian":
					remix_obsidian += 1
				elif id == "AshBlock":
					remix_ash += 1
	assert_int(remix_obsidian).override_failure_message(
		"Remix FinishRemixWorld must kill native Underworld Obsidian (TileID 56)").is_equal(0)
	assert_int(remix_ash).is_greater(500)
	await Helper.dispose_world(self, remix_world)

	var normal_holder: Array = await _spawn_world(true, 2026, false)
	var normal_world: Node = normal_holder[0]
	var normal_progress = normal_world.get_node("WorldProgress")
	assert_bool(bool(normal_world.RemixTerrainActiveForTest)).is_false()
	var normal_buf := _gen(normal_world, region_origin, region_size)
	var normal_obsidian := 0
	var not_air := 0
	for z in region_size.z:
		for x in region_size.x:
			for y in region_size.y:
				var nid := _id(normal_progress, int(normal_buf.get_voxel(x, y, z, 0)))
				if nid != "Obsidian":
					continue
				normal_obsidian += 1
				var remix_model := int(remix_buf.get_voxel(x, y, z, 0))
				# Vanilla AlchemyHerbs runs before FinalCleanup; Remix's relocated surface
				# can hold cutout herbs (Fireblossom above AshGrass) in cells that are solid
				# Obsidian in a normal world layout. Those are not Remix Obsidian blocks.
				if remix_model != 0 and not bool(normal_world.IsCuttableModelForTest(remix_model)):
					not_air += 1
	assert_int(normal_obsidian).override_failure_message(
		"Normal worlds must keep native Underworld Obsidian").is_greater(20)
	assert_int(not_air).override_failure_message(
		"Every normal-world Obsidian cell must be Air or a cutout plant in Remix").is_equal(0)
	print("Remix ground test: normal_obsidian=%d remix_obsidian=%d remix_ash=%d not_air=%d" % [
		normal_obsidian, remix_obsidian, remix_ash, not_air])
	await Helper.dispose_world(self, normal_world)
