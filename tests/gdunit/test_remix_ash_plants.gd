extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for WORLDGEN-ASHPLANTS-TILE-637-AND-DROPS:
# - Tile 637 AshPlants cutout flora grows on exposed AshGrass in the Underworld outer
#   Ash Forests (normal + Remix) and the Remix starting mound AshGrass rim/lip, matching
#   vanilla GrassPlantsEvilPlantsAndPumpkinsOnSurface, seam-consistent across sub-buffers.
# - Cutting drops follow vanilla WorldGen.KillTile_GetItemDrops case 637:
#   Next(100)==0 -> AshGrassSeeds (5214), else none; Sickle yields Hay 1..2.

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

func _count_target(progress: Node, buf: VoxelBuffer, target: String) -> int:
	var sz: Vector3i = buf.get_size()
	var count := 0
	for z in sz.z:
		for x in sz.x:
			for y in sz.y:
				if _id(progress, int(buf.get_voxel(x, y, z, 0))) == target:
					count += 1
	return count

func _assert_plants_on_grass(progress: Node, buf: VoxelBuffer, label: String) -> Dictionary:
	var sz: Vector3i = buf.get_size()
	var plants := 0
	var bad_floor := 0
	var first_bad := Vector3i(-999, -999, -999)
	var first_plant := Vector3i(-999, -999, -999)
	var models := {}
	for z in sz.z:
		for x in sz.x:
			for y in range(1, sz.y):
				var m := int(buf.get_voxel(x, y, z, 0))
				if _id(progress, m) != "AshPlants":
					continue
				plants += 1
				models[m] = int(models.get(m, 0)) + 1
				if first_plant == Vector3i(-999, -999, -999):
					first_plant = Vector3i(x, y, z)
				if _id(progress, int(buf.get_voxel(x, y - 1, z, 0))) != "AshGrass":
					bad_floor += 1
					if first_bad == Vector3i(-999, -999, -999):
						first_bad = Vector3i(x, y, z)
	assert_int(bad_floor).override_failure_message(
		"%s: AshPlants must sit on AshGrass, first bad=%s" % [label, str(first_bad)]).is_equal(0)
	return {"plants": plants, "first": first_plant, "models": models}

func _seam_mismatch(full: VoxelBuffer, full_size: Vector3i, sub: VoxelBuffer, sub_origin_local: Vector3i, sub_size: Vector3i) -> int:
	var mismatches := 0
	for z in sub_size.z:
		for x in sub_size.x:
			for y in sub_size.y:
				if sub.get_voxel(x, y, z, 0) != full.get_voxel(x + sub_origin_local.x, y + sub_origin_local.y, z + sub_origin_local.z, 0):
					mismatches += 1
	return mismatches

func test_ash_plants_generate_on_mound_and_ash_forest_with_seams() -> void:
	# 1. Remix world: starting mound AshGrass rim/lip + outer Underworld Ash Forest.
	var holder: Array = await _spawn_world(true, true)
	var world: Node = holder[0]
	var progress = world.get_node("WorldProgress")
	assert_bool(bool(world.RemixTerrainActiveForTest)).is_true()
	var plant_model := int(world.GetBlockModel("AshPlants"))
	assert_int(plant_model).is_greater(0)

	var floor_y := int(world.RemixSpawnFloorY)
	var mound_origin := Vector3i(-16, floor_y - 2, -14)
	var mound_size := Vector3i(32, 24, 28)
	var mound_buf := _gen(world, mound_origin, mound_size)
	var mound_info := _assert_plants_on_grass(progress, mound_buf, "Remix mound")
	var mound_plants := int(mound_info.get("plants", 0))
	assert_int(mound_plants).override_failure_message(
		"Remix starting mound AshGrass rim must grow AshPlants").is_greater(30)
	var mound_models: Dictionary = mound_info.get("models", {})
	assert_int(mound_models.size()).override_failure_message(
		"Remix mound FinishRemixWorld flower patch must use frames 6..10 (got models %s)" % str(mound_models)).is_greater_equal(4)
	for model_key in mound_models.keys():
		assert_int(int(model_key)).override_failure_message(
			"Remix mound AshPlants must use flower frame model %d..%d, got %d" % [
				plant_model + 6, plant_model + 10, int(model_key)]).is_between(plant_model + 6, plant_model + 10)

	# Sub-buffer whose bottom row has plants sitting on AshGrass outside the buffer.
	var sub_y := floor_y + 1
	var sub_origin_local := Vector3i(-12, sub_y, -10) - mound_origin
	var sub_size := Vector3i(24, 16, 22)
	var mound_sub := _gen(world, mound_origin + sub_origin_local, sub_size)
	var seam_mismatches := _seam_mismatch(mound_buf, mound_size, mound_sub, sub_origin_local, sub_size)
	assert_int(seam_mismatches).override_failure_message(
		"Remix mound AshPlants sub-buffer seam mismatch").is_equal(0)
	var bottom_plants := 0
	for z in sub_size.z:
		for x in sub_size.x:
			var bottom_model := int(mound_sub.get_voxel(x, 0, z, 0))
			if _id(progress, bottom_model) == "AshPlants":
				bottom_plants += 1
	assert_int(bottom_plants).override_failure_message(
		"Seam probe should cover AshPlants in sub-buffer bottom row").is_greater(0)

	# Remix outer Underworld Ash Forest floor (|x| > 118).
	var center_surf := int(progress.GetSurfaceHeightAt(-160, 20))
	var forest_origin := Vector3i(-176, center_surf - 485, 4)
	var forest_size := Vector3i(32, 60, 32)
	var forest_buf := _gen(world, forest_origin, forest_size)
	var forest_info := _assert_plants_on_grass(progress, forest_buf, "Remix Ash Forest")
	var forest_plants := int(forest_info.get("plants", 0))
	assert_int(forest_plants).override_failure_message(
		"Remix outer Underworld Ash Forest must grow AshPlants").is_greater(50)
	var forest_models: Dictionary = forest_info.get("models", {})
	assert_int(forest_models.size()).override_failure_message(
		"Outer Ash Forest AshPlants must use default frames 0..5 (got models %s)" % str(forest_models)).is_greater_equal(3)
	for model_key in forest_models.keys():
		assert_int(int(model_key)).override_failure_message(
			"Outer Ash Forest AshPlants must use grass frame model %d..%d, got %d" % [
				plant_model, plant_model + 5, int(model_key)]).is_between(plant_model, plant_model + 5)

	# Pick an interior AshPlants cell and regenerate a 16^3 sub-buffer with the plant in
	# its bottom row to exercise the pure world-coordinate floor probe.
	var interior_plant := Vector3i(-1, -1, -1)
	for z in range(9, 23):
		for x in range(9, 23):
			for y in range(1, 44):
				if _id(progress, int(forest_buf.get_voxel(x, y, z, 0))) == "AshPlants":
					interior_plant = Vector3i(x, y, z)
					break
			if interior_plant.x >= 0:
				break
		if interior_plant.x >= 0:
			break
	assert_int(interior_plant.x).override_failure_message(
		"Ash Forest probe region must contain an interior AshPlants").is_greater_equal(0)
	var interior_model := int(forest_buf.get_voxel(interior_plant.x, interior_plant.y, interior_plant.z, 0))
	var probe_origin_local := Vector3i(interior_plant.x - 8, interior_plant.y - 0, interior_plant.z - 8)
	var probe_size := Vector3i(16, 16, 16)
	var probe_world := forest_origin + probe_origin_local
	var probe_buf := _gen(world, probe_world, probe_size)
	assert_int(int(probe_buf.get_voxel(8, 0, 8, 0))).override_failure_message(
		"Sub-buffer bottom-row AshPlants probe must match full chunk").is_equal(interior_model)
	var forest_seam := _seam_mismatch(forest_buf, forest_size, probe_buf, probe_origin_local, probe_size)
	assert_int(forest_seam).override_failure_message(
		"Ash Forest AshPlants sub-buffer seam mismatch").is_equal(0)

	# Remix FinishRemixWorld central flower frames 6..10 are verified above; ensure the
	# starting mound core remains clear of plants.
	assert_str(_id(progress, int(mound_buf.get_voxel(16, 3, 14, 0)))).is_equal("Air")
	await Helper.dispose_world(self, world)

	# 2. Normal world: same vanilla outer Underworld Ash Forest generation.
	var normal_holder: Array = await _spawn_world(true, false)
	var normal_world: Node = normal_holder[0]
	var normal_progress = normal_world.get_node("WorldProgress")
	assert_bool(bool(normal_world.RemixTerrainActiveForTest)).is_false()
	var normal_surf := int(normal_progress.GetSurfaceHeightAt(-160, 20))
	var normal_buf := _gen(normal_world, Vector3i(-176, normal_surf - 485, 4), forest_size)
	var normal_info := _assert_plants_on_grass(normal_progress, normal_buf, "Normal Ash Forest")
	var normal_plants := int(normal_info.get("plants", 0))
	assert_int(normal_plants).override_failure_message(
		"Normal world outer Underworld Ash Forest must grow AshPlants").is_greater(50)
	var normal_models: Dictionary = normal_info.get("models", {})
	assert_int(normal_models.size()).override_failure_message(
		"Normal world AshPlants must use default frames 0..5 (got models %s)" % str(normal_models)).is_greater_equal(3)
	var normal_base := int(normal_world.GetBlockModel("AshPlants"))
	for model_key in normal_models.keys():
		assert_int(int(model_key)).is_between(normal_base, normal_base + 5)
	print("AshPlants worldgen: mound_plants=%d mound_models=%s bottom_plants=%d forest_plants=%d forest_models=%s normal_forest_plants=%d normal_models=%s seam_mismatch=%d" % [
		mound_plants, str(mound_models), bottom_plants, forest_plants, str(forest_models),
		normal_plants, str(normal_models), seam_mismatches + forest_seam])
	await Helper.dispose_world(self, normal_world)

func test_ash_plants_cut_drops_follow_vanilla_case_637() -> void:
	var holder: Array = await _spawn_world(true, true)
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(8, 12, 8)
	var plant_model := int(world.GetBlockModel("AshPlants"))
	var tool = world.Terrain.get_voxel_tool()

	# Seed roll 0 (Next(100)==0) -> AshGrassSeeds 1.
	player.ClearMainInventory()
	player.AshPlantsSeedRollOverrideForTest = 0
	player.SickleHayRollOverrideForTest = 0
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("AshGrassSeeds")).override_failure_message(
		"AshPlants Next(100)==0 must drop AshGrassSeeds").is_equal(1)
	assert_int(player.CountInventoryItem("MushroomGrassSeeds")).is_equal(0)
	assert_int(player.CountInventoryItem("Hay")).is_equal(0)

	# Seed roll 99 -> no drop at all for non-Sickle cutting.
	player.ClearMainInventory()
	player.AshPlantsSeedRollOverrideForTest = 99
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("AshGrassSeeds")).is_equal(0)
	assert_int(player.CountInventoryItem("Hay")).is_equal(0)
	assert_int(player.CountInventoryItem("Seed")).is_equal(0)

	# Sickle branch: tile 637 belongs to Hay group Next(1,3) -> 1 or 2 Hay, no plant item.
	player.ClearMainInventory()
	player.GiveItem("Sickle", 1)
	assert_bool(player.SelectItemById("Sickle")).is_true()
	player.AshPlantsSeedRollOverrideForTest = 99
	player.SickleHayRollOverrideForTest = 0
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "Sickle")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Hay")).override_failure_message(
		"Sickle cutting AshPlants roll 0 must yield 1 Hay").is_equal(1)
	assert_int(player.CountInventoryItem("AshGrassSeeds")).is_equal(0)

	player.ClearMainInventory()
	player.GiveItem("Sickle", 1)
	assert_bool(player.SelectItemById("Sickle")).is_true()
	player.AshPlantsSeedRollOverrideForTest = 99
	player.SickleHayRollOverrideForTest = 1
	tool.set_voxel(cell, plant_model)
	assert_bool(player.HitVoxelWithTool(cell, "Sickle")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Hay")).override_failure_message(
		"Sickle cutting AshPlants roll 1 must yield 2 Hay").is_equal(2)
	player.AshPlantsSeedRollOverrideForTest = -1
	player.SickleHayRollOverrideForTest = -1
	tool = null
	await Helper.dispose_world(self, world)
