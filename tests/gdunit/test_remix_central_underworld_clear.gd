extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-CENTRAL-UNDERWORLD-CLEAR:
# Vanilla WorldGen.FinishRemixWorld central clearing loop (WorldGen.cs:22043-22091):
# - in x 38%..62% width (+15 tile skirt -> voxel X -43..44) and the Underworld band
#   around spawn (depth >= 395 down to spawnFloorY-18):
#   * TileID 58 Hellstone -> Ash (57)
#   * Obsidian (56), CrispyHoneyBlock (230), ShimmerBlock (659) killed
#   * generated liquids drained until the spawn column y-10..y+15 window is dry
# - outside the central band and below the cleared depth the lava sea remains, and
#   player-placed simulation cells inside the band still work.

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

func _spawn_world(seed_value: int, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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

func _count_region(progress: Node, buf: VoxelBuffer, origin: Vector3i, size: Vector3i,
		target: String, predicate: Callable) -> int:
	var count := 0
	for z in size.z:
		for x in size.x:
			for y in size.y:
				var m := int(buf.get_voxel(x, y, z, 0))
				if m == 0:
					continue
				if _id(progress, m) != target:
					continue
				var cell := origin + Vector3i(x, y, z)
				if predicate.call(cell.x, cell.y, cell.z):
					count += 1
	return count

func test_remix_central_underworld_clear_blocks_liquids_and_seams() -> void:
	var holder: Array = await _spawn_world(2026, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	var terrain: Node = world.get_node("Terrarin")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var floor_y := int(world.RemixSpawnFloorY)
	assert_int(floor_y).is_equal(-406)
	var fort_floor := int(world.HellFortFloorY)

	# Central region: x -48..48, y floor-20..floor+63, z -3..3.
	var origin := Vector3i(-48, floor_y - 20, -3)
	var size := Vector3i(97, 84, 7)
	var buf := _gen(world, origin, size)
	var in_cleared := func(x: int, y: int, z: int) -> bool:
		if x < -43 or x > 44:
			return false
		if y < floor_y - 18:
			return false
		return int(progress.GetSurfaceHeightAt(x, z)) - y >= 395
	var hellstone_inside := _count_region(progress, buf, origin, size, "HellstoneOre", in_cleared)
	var obsidian_inside := _count_region(progress, buf, origin, size, "Obsidian", in_cleared)
	var crispy_inside := _count_region(progress, buf, origin, size, "CrispyHoneyBlock", in_cleared)
	var shimmer_inside := _count_region(progress, buf, origin, size, "ShimmerBlock", in_cleared)
	var ash_inside := _count_region(progress, buf, origin, size, "AshBlock", in_cleared)
	assert_int(hellstone_inside).override_failure_message(
		"FinishRemixWorld central clearing must convert Hellstone to Ash").is_equal(0)
	assert_int(obsidian_inside).override_failure_message(
		"Central clearing must kill Obsidian").is_equal(0)
	assert_int(crispy_inside).override_failure_message(
		"Central clearing must kill CrispyHoneyBlock").is_equal(0)
	assert_int(shimmer_inside).override_failure_message(
		"Central clearing must kill ShimmerBlock").is_equal(0)
	assert_int(ash_inside).override_failure_message(
		"Converted central Underworld must contain AshBlock").is_greater(1000)

	# Outside the central X band Remix keeps native Hellstone.
	var out_origin := Vector3i(45, floor_y - 20, -3)
	var out_size := Vector3i(33, 84, 7)
	var out_buf := _gen(world, out_origin, out_size)
	var all_true := func(_x: int, _y: int, _z: int) -> bool: return true
	var hellstone_outside := _count_region(progress, out_buf, out_origin, out_size, "HellstoneOre", all_true)
	assert_int(hellstone_outside).override_failure_message(
		"Outside central cleared X band Remix must keep native HellstoneOre").is_greater(20)

	# Seam overlap inside the cleared region.
	var off := Vector3i(10, 10, 1)
	var sub_size := Vector3i(16, 16, 4)
	var sub := _gen(world, origin + off, sub_size)
	var mismatches := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != buf.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					mismatches += 1
	assert_int(mismatches).override_failure_message(
		"Remix central clearing seam overlap mismatch").is_equal(0)

	# Generated central liquids drained; spawn column y-10..y+15 dry.
	var spawn_y := floor_y + 1
	var wet_spawn_cells := 0
	for dy in range(-10, 16):
		var pos: Vector3 = terrain.to_global(Vector3(0.5, spawn_y + dy + 0.5, 0.5))
		if int(world.FluidSystem.GetFluidTypeAt(pos)) != 0:
			wet_spawn_cells += 1
	assert_int(wet_spawn_cells).override_failure_message(
		"FinishRemixWorld clearing loop leaves every spawn-column cell dry").is_equal(0)
	var hf_site: Vector2i = progress.HellFortSite
	var central_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(float(hf_site.x) + 0.5, fort_floor - 5.5, float(hf_site.y) + 0.5))))
	assert_int(central_lava).override_failure_message(
		"Central Underworld lava sea must be drained").is_equal(0)
	var outside_x: float = (50.5 if hf_site.x >= 0 else -50.5)
	var east_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(outside_x, fort_floor - 5.5, float(hf_site.y) + 0.5))))
	assert_int(east_lava).override_failure_message(
		"UnderworldLava outside central cleared X band must remain Lava").is_equal(2)
	var deep_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(34.5, floor_y - 25.5, 0.5))))
	assert_int(deep_lava).override_failure_message(
		"Deep Underworld lava sea below cleared band must remain Lava").is_equal(2)
	var outside_lava := int(world.FluidSystem.GetFluidTypeAt(
		terrain.to_global(Vector3(-60.5, floor_y - 25.5, 0.5))))
	assert_int(outside_lava).override_failure_message(
		"Deep lava outside central X band must remain Lava").is_equal(2)

	# Player simulation cell placed later inside the cleared band is not masked.
	var sim_pos: Vector3 = terrain.to_global(Vector3(0.5, floor_y + 3.5, 0.5))
	assert_bool(world.FluidSystem.AddSimulationSource(sim_pos, 1, 8)).is_true()
	assert_int(int(world.FluidSystem.GetFluidTypeAt(sim_pos))).override_failure_message(
		"Simulation cells placed after worldgen must still show inside cleared band").is_equal(1)
	world.FluidSystem.ClearSimulation()
	print("Remix central clear: ash_inside=%d hellstone_inside=%d hellstone_outside=%d central_lava=%d east_lava=%d deep_lava=%d seam=%d" % [
		ash_inside, hellstone_inside, hellstone_outside, central_lava, east_lava, deep_lava, mismatches])
	await Helper.dispose_world(self, world)

	# Normal world keeps native Hellstone and the full UnderworldLava volume.
	var normal_holder: Array = await _spawn_world(2026, false)
	var normal_world: Node = normal_holder[0]
	var normal_progress = normal_world.get_node("WorldProgress")
	var normal_terrain: Node = normal_world.get_node("Terrarin")
	assert_bool(bool(normal_world.RemixTerrainActiveForTest)).is_false()
	var normal_buf := _gen(normal_world, origin, size)
	var normal_hellstone := _count_region(normal_progress, normal_buf, origin, size, "HellstoneOre", all_true)
	assert_int(normal_hellstone).override_failure_message(
		"Normal worlds must keep Underworld HellstoneOre").is_greater(20)
	var normal_hf: Vector2i = normal_progress.HellFortSite
	var normal_lava := int(normal_world.FluidSystem.GetFluidTypeAt(
		normal_terrain.to_global(Vector3(float(normal_hf.x) + 0.5, int(normal_world.HellFortFloorY) - 5.5, float(normal_hf.y) + 0.5))))
	assert_int(normal_lava).override_failure_message(
		"Normal worlds keep full UnderworldLava volume").is_equal(2)
	print("Remix central clear normal baseline: normal_hellstone=%d normal_lava=%d" % [
		normal_hellstone, normal_lava])
	await Helper.dispose_world(self, normal_world)
