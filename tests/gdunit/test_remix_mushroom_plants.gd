extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-REMIX-MUSHROOM-PLANTS-TILE-71-AND-DROPS:
# - Tile 71 MushroomPlants cutout glow flora generates deterministically on exposed
#   MushroomGrass floors in Remix mushroom band patch caves and fixed Glowing Mushroom
#   biome floors (all worlds), seam-consistent across sub-buffers.
# - Cutting drops follow vanilla WorldGen.KillTile_GetItemDrops case 71/72:
#   Next(40)==0 -> MushroomGrassSeeds (194), else Next(2)==0 -> GlowingMushroom (183).

func _write_world_file(remix: bool) -> void:
	var wld_path := ProjectSettings.globalize_path("user://Worlds/Test.wld")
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
		"CreatedAt": "2026-01-01",
	}))
	f.close()

func _spawn_world(clear_state: bool, remix: bool) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if clear_state and FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	if clear_state:
		_write_world_file(remix)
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

func _find_cluster(world: Node) -> Vector3i:
	for gz in range(-4, 5):
		for gx in range(-4, 5):
			if world.RemixMushroomPatchClusterExistsForTest(gx, gz):
				return world.RemixMushroomPatchClusterCenterForTest(gx, gz)
	return Vector3i(999999, 999999, 999999)

func _count(world: Node, progress: Node, origin: Vector3i, size: Vector3i, target: String) -> int:
	var buf := _gen(world, origin, size)
	var count := 0
	for z in size.z:
		for x in size.x:
			for y in size.y:
				if _id(progress, int(buf.get_voxel(x, y, z, 0))) == target:
					count += 1
	return count

func test_mushroom_plants_generate_on_band_patches_biome_and_seams() -> void:
	var holder: Array = await _spawn_world(true, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	assert_int(int(world.GetBlockModel("MushroomPlants"))).is_greater(0)
	var center := _find_cluster(world)
	assert_int(center.x).is_not_equal(999999)
	var origin := Vector3i(center.x - 24, center.y - 10, center.z - 24)
	var size := Vector3i(48, 24, 48)
	var full := _gen(world, origin, size)
	var plants := 0
	var bad_floor := 0
	var bad_first := Vector3i.ZERO
	for z in size.z:
		for x in size.x:
			for y in range(1, size.y):
				if _id(progress, int(full.get_voxel(x, y, z, 0))) != "MushroomPlants":
					continue
				plants += 1
				if _id(progress, int(full.get_voxel(x, y - 1, z, 0))) != "MushroomGrass":
					bad_floor += 1
					if bad_first == Vector3i.ZERO:
						bad_first = origin + Vector3i(x, y, z)
	assert_int(plants).override_failure_message(
		"Remix mushroom patch caves must generate MushroomPlants cutouts").is_greater(5)
	assert_int(bad_floor).override_failure_message(
		"MushroomPlants must sit on MushroomGrass floors, first bad=%s" % str(bad_first)).is_equal(0)

	# Chunk/sub-buffer seam equality including generated plants.
	var off := Vector3i(8, 4, 8)
	var sub_size := Vector3i(16, 16, 16)
	var sub := _gen(world, origin + off, sub_size)
	var mismatches := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + off.x, y + off.y, z + off.z, 0):
					mismatches += 1
	assert_int(mismatches).override_failure_message(
		"MushroomPlants chunk seam overlap mismatch").is_equal(0)

	# Fixed Glowing Mushroom biome also grows MushroomPlants (Remix).
	var mucy := int(world.MushroomCenterY)
	var mu_site: Vector2i = progress.MushroomSite
	var biome_origin := Vector3i(mu_site.x - 14, mucy - 8, mu_site.y - 13)
	var biome_size := Vector3i(28, 16, 26)
	var biome_plants := _count(world, progress, biome_origin, biome_size, "MushroomPlants")
	assert_int(biome_plants).override_failure_message(
		"Fixed Remix Glowing Mushroom biome must generate MushroomPlants").is_greater(5)
	await Helper.dispose_world(self, world)

	# Normal worlds also grow MushroomPlants in the fixed Glowing Mushroom biome.
	var normal_holder: Array = await _spawn_world(true, false)
	var normal_world: Node = normal_holder[0]
	var normal_progress = normal_world.get_node("WorldProgress")
	mucy = int(normal_world.MushroomCenterY)
	var normal_mu: Vector2i = normal_progress.MushroomSite
	var normal_plants := _count(normal_world, normal_progress, Vector3i(normal_mu.x - 14, mucy - 8, normal_mu.y - 13), biome_size, "MushroomPlants")
	assert_int(normal_plants).override_failure_message(
		"Normal world fixed Glowing Mushroom biome must generate MushroomPlants").is_greater(5)
	print("MushroomPlants worldgen: patch_plants=%d biome_plants=%d normal_biome_plants=%d seam_mismatch=%d" % [
		plants, biome_plants, normal_plants, mismatches])
	await Helper.dispose_world(self, normal_world)

func test_mushroom_plants_cut_drops_follow_vanilla_case_71() -> void:
	var holder: Array = await _spawn_world(true, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(8, 12, 8)
	var plant_model := int(world.GetBlockModel("MushroomPlants"))
	var tool = world.Terrain.get_voxel_tool()

	# Seed roll 0 (Next(40)==0) -> MushroomGrassSeeds 1, no GlowingMushroom.
	player.ClearMainInventory()
	player.MushroomPlantSeedRollOverrideForTest = 0
	player.MushroomPlantMushroomRollOverrideForTest = 1
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("MushroomGrassSeeds")).override_failure_message(
		"MushroomPlants Next(40)==0 must drop MushroomGrassSeeds").is_equal(1)
	assert_int(player.CountInventoryItem("GlowingMushroom")).is_equal(0)

	# Seed roll 1, mushroom roll 0 (Next(2)==0) -> GlowingMushroom 1, no seeds.
	player.ClearMainInventory()
	player.MushroomPlantSeedRollOverrideForTest = 1
	player.MushroomPlantMushroomRollOverrideForTest = 0
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("GlowingMushroom")).override_failure_message(
		"MushroomPlants Next(2)==0 must drop GlowingMushroom").is_equal(1)
	assert_int(player.CountInventoryItem("MushroomGrassSeeds")).is_equal(0)

	# Both rolls fail -> no drop.
	player.ClearMainInventory()
	player.MushroomPlantSeedRollOverrideForTest = 1
	player.MushroomPlantMushroomRollOverrideForTest = 1
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("GlowingMushroom")).is_equal(0)
	assert_int(player.CountInventoryItem("MushroomGrassSeeds")).is_equal(0)
	assert_int(player.CountInventoryItem("Seed")).is_equal(0)

	# Sickle branch: tile 71 is in Hay group; Next(1,3) -> 1 Hay.
	player.ClearMainInventory()
	player.GiveItem("Sickle", 1)
	assert_bool(player.SelectItemById("Sickle")).is_true()
	player.MushroomPlantSeedRollOverrideForTest = 1
	player.MushroomPlantMushroomRollOverrideForTest = 1
	player.SickleHayRollOverrideForTest = 0
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "Sickle")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Hay")).override_failure_message(
		"Sickle cutting MushroomPlants must yield Hay").is_equal(1)
	player.MushroomPlantSeedRollOverrideForTest = -1
	player.MushroomPlantMushroomRollOverrideForTest = -1
	player.SickleHayRollOverrideForTest = -1
	tool = null
	await Helper.dispose_world(self, world)
