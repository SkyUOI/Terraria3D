extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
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
	world.HalloweenSeasonOverrideForTest = 0
	world.Trees.SimulationEnabled = false
	world.Trees.GrowthRollZeroForTest = true
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _clear_box(tool, min_cell: Vector3i, max_cell: Vector3i, model: int = 0) -> void:
	for x in range(min_cell.x, max_cell.x + 1):
		for y in range(min_cell.y, max_cell.y + 1):
			for z in range(min_cell.z, max_cell.z + 1):
				tool.set_voxel(Vector3i(x, y, z), model)


func _build_platform(world: Node, tool, center: Vector3i, block_id: String) -> Vector3i:
	# Target cell is directly above the center ground block; side ground satisfies
	# vanilla GrowTree/GrowTreeWithSettings adjacent-ground requirement.
	var model := int(world.GetBlockModel(block_id))
	tool.set_voxel(center, model)
	tool.set_voxel(center + Vector3i.RIGHT, model)
	tool.set_voxel(center + Vector3i.LEFT, model)
	return center + Vector3i.UP


func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).is_true()


func _count_model(tool, start: Vector3i, model: int) -> int:
	var count := 0
	for dy in range(0, 24):
		for dx in range(-3, 4):
			for dz in range(-3, 4):
				if int(tool.get_voxel(start + Vector3i(dx, dy, dz))) == model:
					count += 1
	return count


func _count_column(tool, start: Vector3i, model: int) -> int:
	var count := 0
	for dy in range(0, 24):
		if int(tool.get_voxel(start + Vector3i(0, dy, 0))) != model:
			break
		count += 1
	return count


func test_sapling_placement_styles_growth_regrowth_discovery_and_cut() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain = world.Terrain
	var tool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor())
	var min_cell := base + Vector3i(-18, -6, -10)
	var max_cell := base + Vector3i(18, 34, 10)
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3(min_cell), Vector3(max_cell - min_cell + Vector3i.ONE))):
			break
		await get_tree().physics_frame
	_clear_box(tool, min_cell, max_cell, 0)
	var ground_y := base.y
	var grass := int(world.GetBlockModel("Grass"))
	var stone := int(world.GetBlockModel("Stone"))
	var sand := int(world.GetBlockModel("Sand"))
	var snow := int(world.GetBlockModel("Snow"))
	var corrupt_grass := int(world.GetBlockModel("CorruptGrass"))
	var forest_sapling := int(world.GetBlockModel("ForestSapling"))
	var corrupt_sapling := int(world.GetBlockModel("CorruptSapling"))
	var snow_sapling := int(world.GetBlockModel("SnowSapling"))
	var palm_sapling := int(world.GetBlockModel("PalmSapling"))
	var trunk_model := int(world.GetBlockModel("Trunk"))
	var leaves_model := int(world.GetBlockModel("Leaves"))

	# 1. Smart Cursor Step_Acorns + PlantSapling special action on Grass.
	var sc_ground := base + Vector3i(4, ground_y - base.y, 0)
	var sc_cell := _build_platform(world, tool, sc_ground, "Grass")
	_select(player, "Acorn", 3)
	player.SetSmartCursorWanted(true, false)
	var aim_origin: Vector3 = terrain.to_global(Vector3(sc_cell) + Vector3(0.5, 1.4, 2.2))
	var aim_target: Vector3 = terrain.to_global(Vector3(sc_cell) + Vector3.ONE * 0.5)
	player.SetSmartCursorAimForTest(aim_origin, (aim_target - aim_origin).normalized())
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(str(player.SmartCursorStepName)).override_failure_message(
		"Acorn over grass should use vanilla Step_Acorns").is_equal("Step_Acorns")
	assert_bool(player.SmartCursorTargetVoxel == sc_cell).override_failure_message(
		"Smart Cursor target should be the sapling cell above grass").is_true()
	player.UseSelectedItem()
	assert_int(int(tool.get_voxel(sc_cell))).override_failure_message(
		"PlantSapling smart action must place ForestSapling (TileID 20)").is_equal(forest_sapling)
	assert_int(int(player.CountInventoryItem("Acorn"))).is_equal(2)
	assert_bool(world.Trees.IsTrackedSaplingForTest(sc_cell)).override_failure_message(
		"TreeGrowthSystem must track planted sapling").is_true()

	# Growth: deterministic roll-zero schedules tick 1; stamp Trunk + Leaves and persist.
	var trees_before := int(world.Trees.TotalTreesGrown)
	world.Trees.StepWorldTickForTest()
	assert_int(int(world.Trees.TotalTreesGrown)).is_equal(trees_before + 1)
	assert_int(int(tool.get_voxel(sc_cell))).override_failure_message(
		"Grown Acorn sapling must become Trunk").is_equal(trunk_model)
	var grown_height := int(world.Trees.LastGrownHeight)
	assert_int(grown_height).is_between(5, 16)
	assert_int(_count_column(tool, sc_cell, trunk_model)).is_equal(grown_height)
	assert_int(_count_model(tool, sc_cell + Vector3i(0, grown_height - 1, 0), leaves_model)).is_greater(0)
	assert_str(str(world.Trees.LastGrownTrunkId)).is_equal("Trunk")
	assert_bool(world.HasRecordedVoxelEditForTest(sc_cell)).override_failure_message(
		"Tree growth must persist trunk voxel edit").is_true()
	assert_bool(world.HasRecordedVoxelEditForTest(sc_cell + Vector3i(0, grown_height - 1, 0))).override_failure_message("Tree growth must persist top/foliage edits").is_true()
	assert_bool(world.Trees.IsTrackedSaplingForTest(sc_cell)).is_false()

	# 2. Acorn ground-style mapping + validation (spaced >= 7 cells for 3D canopies).
	var style_cells: Array[Vector3i] = []
	for spec in [
		["CorruptGrass", "CorruptSapling", -14, -8],
		["Snow", "SnowSapling", -7, -8],
		["Sand", "PalmSapling", 0, -8],
	]:
		var ground := Vector3i(base.x + int(spec[2]), ground_y, base.z + int(spec[3]))
		var ground_model := int(world.GetBlockModel(str(spec[0])))
		tool.set_voxel(ground, ground_model)
		tool.set_voxel(ground + Vector3i.RIGHT, ground_model)
		tool.set_voxel(ground + Vector3i.LEFT, ground_model)
		var cell := ground + Vector3i.UP
		_select(player, "Acorn", 2)
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Acorn placement on %s failed" % spec[0]).is_true()
		assert_int(int(tool.get_voxel(cell))).override_failure_message(
			"Acorn on %s must place %s" % [spec[0], spec[1]]).is_equal(
				int(world.GetBlockModel(str(spec[1]))))
		assert_int(int(player.CountInventoryItem("Acorn"))).is_equal(1)
		style_cells.append(cell)
	# Grow the three style saplings and verify their vanilla trunk families.
	world.Trees.StepWorldTickForTest()
	assert_int(int(tool.get_voxel(style_cells[0]))).is_equal(
		int(world.GetBlockModel("EbonwoodTrunk")))
	assert_int(int(tool.get_voxel(style_cells[1]))).is_equal(
		int(world.GetBlockModel("BorealTrunk")))
	var palm_upper := int(world.GetBlockFrameVariantModel("PalmTrunk", 1))
	assert_int(palm_upper).override_failure_message(
		"PalmTrunk upper frame alias missing").is_greater(0)
	assert_int(int(tool.get_voxel(style_cells[2]))).is_equal(
		int(world.GetBlockModel("PalmTrunk")))
	assert_int(int(tool.get_voxel(style_cells[2] + Vector3i.UP))).override_failure_message(
		"grown palm trunk upper cell must use non-blocking frame alias").is_equal(palm_upper)
	# Acorn on Stone is not a vanilla Check1x2 ground type.
	var invalid_ground := Vector3i(base.x - 16, ground_y, base.z + 4)
	tool.set_voxel(invalid_ground, stone)
	tool.set_voxel(invalid_ground + Vector3i.RIGHT, stone)
	var invalid_cell := invalid_ground + Vector3i.UP
	_select(player, "Acorn", 2)
	assert_bool(player.PlaceSelectedBlockAt(invalid_cell)).is_false()
	assert_int(int(tool.get_voxel(invalid_cell))).is_zero()
	assert_int(int(player.CountInventoryItem("Acorn"))).is_equal(2)

	# 3. GemCorn (TileID 590): requires Stone/Moss ground and underground growth.
	var above_ground := Vector3i(base.x - 10, ground_y, base.z + 6)
	var above_cell := _build_platform(world, tool, above_ground, "Stone")
	_select(player, "GemTreeAmethystSeed", 2)
	assert_bool(player.PlaceSelectedBlockAt(above_cell)).override_failure_message(
		"GemCorn should place on Stone above surface (vanilla generic 1x2)").is_true()
	assert_str(str(world.GetVoxelBlockId(above_cell))).is_equal("AmethystGemSapling")
	var grown_before_above := int(world.Trees.TotalTreesGrown)
	world.Trees.StepWorldTickForTest()
	assert_int(int(tool.get_voxel(above_cell))).override_failure_message(
		"Gem sapling above surface must not grow").is_equal(
			int(world.GetBlockModel("AmethystGemSapling")))
	assert_int(int(world.Trees.TotalTreesGrown)).is_equal(grown_before_above)

	var ug_x := base.x + 12
	var ug_z := base.z - 3
	var ug_ground_y := ground_y
	while (not world.Trees.IsUndergroundCellForTest(Vector3i(ug_x, ug_ground_y + 1, ug_z)) and ug_ground_y > min_cell.y + 2):
		ug_ground_y -= 1
	assert_bool(world.Trees.IsUndergroundCellForTest(Vector3i(ug_x, ug_ground_y + 1, ug_z))).override_failure_message("Could not locate underground arena cell").is_true()
	var ug_ground := Vector3i(ug_x, ug_ground_y, ug_z)
	var ug_cell := _build_platform(world, tool, ug_ground, "Stone")
	# Ensure enough vertical clearance inside the carved arena for a gem tree.
	for dy in range(1, 20):
		for dx in range(-3, 4):
			for dz in range(-3, 4):
				tool.set_voxel(ug_cell + Vector3i(dx, dy, dz), 0)
	_select(player, "GemTreeTopazSeed", 1)
	assert_bool(player.PlaceSelectedBlockAt(ug_cell)).override_failure_message(
		"GemCorn placement on Stone failed").is_true()
	assert_str(str(world.GetVoxelBlockId(ug_cell))).is_equal("TopazGemSapling")
	assert_int(int(player.CountInventoryItem("GemTreeTopazSeed"))).is_zero()
	world.Trees.StepWorldTickForTest()
	assert_int(int(tool.get_voxel(ug_cell))).override_failure_message(
		"Underground GemCorn must grow TopazGemTreeTrunk").is_equal(
			int(world.GetBlockModel("TopazGemTreeTrunk")))
	var gem_height := int(world.Trees.LastGrownHeight)
	assert_int(gem_height).is_between(7, 12)
	assert_int(_count_column(tool, ug_cell, int(world.GetBlockModel("TopazGemTreeTrunk")))).is_equal(gem_height)
	assert_int(_count_model(tool, ug_cell + Vector3i(0, gem_height - 1, 0), int(world.GetBlockModel("TopazGemTreeLeaves")))).is_greater(0)

	# 4. Sakura (TileID 595) and Willow (TileID 615) on surface Grass.
	var sakura_ground := Vector3i(base.x - 2, ground_y, base.z + 6)
	var sakura_cell := _build_platform(world, tool, sakura_ground, "Grass")
	_select(player, "VanityTreeSakuraSeed", 1)
	assert_bool(player.PlaceSelectedBlockAt(sakura_cell)).is_true()
	assert_str(str(world.GetVoxelBlockId(sakura_cell))).is_equal("SakuraSapling")
	world.Trees.StepWorldTickForTest()
	assert_int(int(tool.get_voxel(sakura_cell))).override_failure_message(
		"Sakura sapling must grow SakuraTrunk").is_equal(
			int(world.GetBlockModel("SakuraTrunk")))
	var sakura_height := int(world.Trees.LastGrownHeight)
	assert_int(sakura_height).is_between(7, 12)
	assert_int(_count_model(tool, sakura_cell + Vector3i(0, sakura_height - 1, 0), int(world.GetBlockModel("SakuraLeaves")))).is_greater(0)

	var willow_ground := Vector3i(base.x + 6, ground_y, base.z + 6)
	var willow_cell := _build_platform(world, tool, willow_ground, "Grass")
	_select(player, "VanityTreeYellowWillowSeed", 1)
	assert_bool(player.PlaceSelectedBlockAt(willow_cell)).is_true()
	assert_str(str(world.GetVoxelBlockId(willow_cell))).is_equal("WillowSapling")
	world.Trees.StepWorldTickForTest()
	assert_int(int(tool.get_voxel(willow_cell))).override_failure_message(
		"Willow sapling must grow WillowTrunk").is_equal(
			int(world.GetBlockModel("WillowTrunk")))
	var willow_height := int(world.Trees.LastGrownHeight)
	assert_int(willow_height).is_between(7, 12)
	assert_int(_count_model(tool, willow_cell + Vector3i(0, willow_height - 1, 0), int(world.GetBlockModel("WillowLeaves")))).is_greater(0)

	# 5. Post-chunk discovery: direct voxel sapling (as if re-applied from persistence)
	# discovered by the loaded-grid scan, then grown with persistence recorded.
	var disc_ground := Vector3i(base.x + 12, ground_y, base.z + 6)
	var disc_cell := _build_platform(world, tool, disc_ground, "Grass")
	tool.set_voxel(disc_cell, forest_sapling)
	assert_bool(world.Trees.IsTrackedSaplingForTest(disc_cell)).is_false()
	var discovered := int(world.Trees.DiscoverLoadedSaplingsForTest(disc_cell, 4, 4))
	assert_int(discovered).is_greater_equal(1)
	assert_bool(world.Trees.IsTrackedSaplingForTest(disc_cell)).override_failure_message(
		"Loaded-grid scan must track persisted sapling").is_true()
	assert_bool(world.Trees.GrowSaplingForTest(disc_cell)).override_failure_message(
		"Discovered sapling should grow deterministically").is_true()
	assert_int(int(tool.get_voxel(disc_cell))).is_equal(trunk_model)
	assert_bool(world.HasRecordedVoxelEditForTest(disc_cell)).is_true()

	# 6. Breaking a sapling with a pickaxe removes it and untracks it (no seed drop).
	var cut_ground := Vector3i(base.x - 12, ground_y, base.z + 1)
	var cut_cell := _build_platform(world, tool, cut_ground, "Grass")
	_select(player, "Acorn", 1)
	assert_bool(player.PlaceSelectedBlockAt(cut_cell)).is_true()
	assert_bool(world.Trees.IsTrackedSaplingForTest(cut_cell)).is_true()
	_select(player, "CopperPickaxe", 1)
	assert_bool(player.HitVoxelWithTool(cut_cell, "CopperPickaxe")).override_failure_message(
		"Pickaxe should cut sapling via CutSaplingAt").is_true()
	assert_int(int(tool.get_voxel(cut_cell))).is_zero()
	assert_bool(world.Trees.IsTrackedSaplingForTest(cut_cell)).is_false()

	tool = null
	await Helper.dispose_world(self, world)
