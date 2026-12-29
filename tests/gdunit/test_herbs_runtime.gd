extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0026 regression for vanilla alchemy herbs TileIDs 82/83/84:
# - 7 styles x 3 growth stages registered with authentic Tiles_82..84 sprites
# - seed placement on exact PlaceAlch ground supports and PlanterBox/ClayPot
# - Smart Cursor Step_AlchemySeeds executes PlantHerb
# - GrowAlch runtime growth + CheckAlch support kill persistence
# - harvest drops: stage 82 none, 83 time/weather gated seeds, 84 always seeds,
#   Staff of Regrowth herb 1..2 + seeds 1..5

const STYLES := [
	{"herb": "Daybloom", "seed": "DaybloomSeeds", "ground": "Grass", "tiles": [82, 83, 84]},
	{"herb": "Moonglow", "seed": "MoonglowSeeds", "ground": "JungleGrass", "tiles": [82, 83, 84]},
	{"herb": "Blinkroot", "seed": "BlinkrootSeeds", "ground": "Dirt", "tiles": [82, 83, 84]},
	{"herb": "Deathweed", "seed": "DeathweedSeeds", "ground": "CorruptGrass", "tiles": [82, 83, 84]},
	{"herb": "Waterleaf", "seed": "WaterleafSeeds", "ground": "Sand", "tiles": [82, 83, 84]},
	{"herb": "Fireblossom", "seed": "FireblossomSeeds", "ground": "AshBlock", "tiles": [82, 83, 84]},
	{"herb": "Shiverthorn", "seed": "ShiverthornSeeds", "ground": "Ice", "tiles": [82, 83, 84]},
]
const SUFFIXES := ["Immature", "Mature", "Blooming"]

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
	if bool(world.WorldEvents.IsBloodMoon):
		world.WorldEvents.EndBloodMoon()
	world.MossSystem.SimulationEnabled = false
	world.Herbs.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _place(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Failed to select " + item_id).is_true()
	player.ResetUseCooldownForTest()

func _aim_local(player: CharacterBody3D, terrain: VoxelTerrain, origin_local: Vector3, target_local: Vector3) -> void:
	var origin: Vector3 = terrain.to_global(origin_local)
	var target: Vector3 = terrain.to_global(target_local)
	player.SetSmartCursorAimForTest(origin, (target - origin).normalized())

func test_herb_registration_placement_smart_cursor_and_support() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-12, 14, 8)
	for x in range(origin.x - 3, origin.x + 16):
		for y in range(origin.y - 2, origin.y + 5):
			for z in range(origin.z - 3, origin.z + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)

	# Registration: all 21 models, tile IDs 82/83/84, cutout + support metadata.
	for style in range(STYLES.size()):
		for stage in range(3):
			var block_id := str(STYLES[style]["herb"]) + str(SUFFIXES[stage])
			var model := int(world.GetBlockModel(block_id))
			assert_int(model).override_failure_message("Missing herb model " + block_id).is_greater(0)
			assert_int(int(world.MossSystem.TileIdForBlockForTest(block_id))).override_failure_message(
				"Wrong TileID for " + block_id).is_equal(82 + stage)

	# Placement on exact ground support for all 7 seed types.
	var plant_cells: Array = []
	for style in range(STYLES.size()):
		var entry: Dictionary = STYLES[style]
		var cell := origin + Vector3i(style * 2, 1, 0)
		var ground := cell + Vector3i.DOWN
		_place(world, tool, ground, str(entry["ground"]))
		_select(player, str(entry["seed"]), 2)
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Failed to plant %s on %s" % [entry["seed"], entry["ground"]]).is_true()
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"%s should place %sImmature" % [entry["seed"], entry["herb"]]).is_equal(
				str(entry["herb"]) + "Immature")
		assert_int(int(player.CountInventoryItem(str(entry["seed"])))).is_equal(1)
		plant_cells.append(cell)

	# Wrong ground support rejects placement.
	var wrong_cell := origin + Vector3i(1, 3, 0)
	_place(world, tool, wrong_cell + Vector3i.DOWN, "Stone")
	_select(player, "DaybloomSeeds", 2)
	assert_bool(player.PlaceSelectedBlockAt(wrong_cell)).is_false()
	assert_str(_id_at(world, tool, wrong_cell)).is_equal("Air")
	assert_int(int(player.CountInventoryItem("DaybloomSeeds"))).is_equal(2)

	# PlanterBox and ClayPot accept any herb style even when voxel ground has no soil.
	var box_cell := origin + Vector3i(0, 3, 2)
	_place(world, tool, box_cell + Vector3i.DOWN, "Stone")
	_select(player, "DayBloomPlanterBox", 1)
	assert_bool(player.PlaceSelectedBlockAt(box_cell)).override_failure_message(
		"PlanterBox placement failed").is_true()
	_select(player, "FireblossomSeeds", 1)
	var herb_above_box := box_cell + Vector3i.UP
	assert_bool(player.PlaceSelectedBlockAt(herb_above_box)).override_failure_message(
		"Fireblossom should plant on PlanterBox").is_true()
	assert_str(_id_at(world, tool, herb_above_box)).is_equal("FireblossomImmature")
	assert_bool(world.Herbs.IsSupportedAtForTest(herb_above_box)).is_true()

	var pot_cell := origin + Vector3i(3, 3, 2)
	_place(world, tool, pot_cell + Vector3i.DOWN, "Stone")
	_select(player, "ClayPot", 1)
	assert_bool(player.PlaceSelectedBlockAt(pot_cell)).override_failure_message(
		"ClayPot placement failed").is_true()
	_select(player, "ShiverthornSeeds", 1)
	var herb_above_pot := pot_cell + Vector3i.UP
	assert_bool(player.PlaceSelectedBlockAt(herb_above_pot)).override_failure_message(
		"Shiverthorn should plant on ClayPot").is_true()
	assert_str(_id_at(world, tool, herb_above_pot)).is_equal("ShiverthornImmature")

	# Smart Cursor Step_AlchemySeeds resolves the target and UseSelectedItem executes PlantHerb.
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	var smart_cell := base + Vector3i(4, 1, 0)
	for x in range(smart_cell.x - 4, smart_cell.x + 5):
		for y in range(smart_cell.y - 3, smart_cell.y + 6):
			for z in range(smart_cell.z - 4, smart_cell.z + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)
	_place(world, tool, smart_cell + Vector3i.DOWN, "Grass")
	_select(player, "DaybloomSeeds", 2)
	_aim_local(player, world.Terrain, Vector3(smart_cell) + Vector3(0.5, 2.4, 0.5),
		Vector3(smart_cell) + Vector3(0.5, 0.5, 0.5))
	player.SetSmartCursorWanted(true, false)
	var showing: bool = player.RefreshSmartCursorForTest(false)
	assert_bool(showing).is_true()
	assert_str(str(player.SmartCursorStepName)).override_failure_message(
		"Expected Step_AlchemySeeds, got %s" % str(player.SmartCursorStepName)).is_equal("Step_AlchemySeeds")
	assert_bool(player.SmartCursorTargetVoxel == smart_cell).override_failure_message(
		"Smart Cursor target %s expected %s" % [str(player.SmartCursorTargetVoxel), str(smart_cell)]).is_true()
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, smart_cell)).override_failure_message(
		"Smart Cursor PlantHerb did not place DaybloomImmature").is_equal("DaybloomImmature")
	assert_int(int(player.CountInventoryItem("DaybloomSeeds"))).is_equal(1)
	player.SetSmartCursorWanted(false, false)
	player.ClearSmartCursorAimForTest()

	await Helper.dispose_world(self, world)

func test_herb_growth_support_kill_and_harvest_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-12, 16, 8)
	for x in range(origin.x - 3, origin.x + 12):
		for y in range(origin.y - 2, origin.y + 5):
			for z in range(origin.z - 3, origin.z + 5):
				tool.set_voxel(Vector3i(x, y, z), 0)

	# GrowAlch: immature Daybloom advances to Mature and persists a voxel edit.
	var grow_cell := origin + Vector3i(0, 1, 0)
	_place(world, tool, grow_cell + Vector3i.DOWN, "Grass")
	world.SetVoxelForTest(grow_cell, "DaybloomImmature")
	world.Herbs.GrowthRollZeroForTest = true
	assert_int(world.Herbs.TrackedHerbCount).is_greater(0)
	assert_bool(world.Herbs.ProcessHerbAtForTest(grow_cell)).is_true()
	assert_str(_id_at(world, tool, grow_cell)).is_equal("DaybloomMature")
	assert_bool(world.HasRecordedVoxelEditForTest(grow_cell)).is_true()

	# CheckAlch: removing support kills the herb.
	tool.set_voxel(grow_cell + Vector3i.DOWN, 0)
	world.MossSystem.NotifyBlockChanged(grow_cell + Vector3i.DOWN, 0)
	world.Herbs.ProcessHerbAtForTest(grow_cell)
	assert_str(_id_at(world, tool, grow_cell)).is_equal("Air")
	world.Herbs.GrowthRollZeroForTest = false

	# Stage 82 immature yields no drops.
	var harvest_cell := origin + Vector3i(3, 1, 0)
	_place(world, tool, harvest_cell + Vector3i.DOWN, "Grass")
	world.SetVoxelForTest(harvest_cell, "DaybloomImmature")
	_select(player, "Picksaw", 1)
	assert_bool(player.HitVoxelWithTool(harvest_cell, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_str(_id_at(world, tool, harvest_cell)).is_equal("Air")
	assert_int(int(player.CountInventoryItem("Daybloom"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("DaybloomSeeds"))).is_equal(0)

	# Mature Daybloom in daytime harvests with seeds Next(1,4).
	world.DayCycleNode.SetMinutes(600.0)
	world.SetVoxelForTest(harvest_cell, "DaybloomMature")
	_select(player, "Picksaw", 1)
	player.HerbSeedCountRollOverrideForTest = 2
	assert_bool(player.HitVoxelWithTool(harvest_cell, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Daybloom"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("DaybloomSeeds"))).is_equal(3)
	player.HerbSeedCountRollOverrideForTest = -1

	# The same mature Daybloom at night gives no seeds without Staff bonus.
	world.DayCycleNode.SetMinutes(60.0)
	world.SetVoxelForTest(harvest_cell, "DaybloomMature")
	_select(player, "Picksaw", 1)
	assert_bool(player.HitVoxelWithTool(harvest_cell, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Daybloom"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("DaybloomSeeds"))).is_equal(0)

	# Blooming herb (84) is always harvestable with seeds even at night.
	world.SetVoxelForTest(harvest_cell, "DaybloomBlooming")
	_select(player, "Picksaw", 1)
	player.HerbSeedCountRollOverrideForTest = 1
	assert_bool(player.HitVoxelWithTool(harvest_cell, "Picksaw")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Daybloom"))).is_equal(1)
	assert_int(int(player.CountInventoryItem("DaybloomSeeds"))).is_equal(2)
	player.HerbSeedCountRollOverrideForTest = -1

	# Staff of Regrowth / Acorn Axe bonus: Shiverthorn Mature at night not normally
	# harvestable, but staff yields herb Next(1,3) and seeds Next(1,6).
	world.SetVoxelForTest(harvest_cell + Vector3i.DOWN, "Ice")
	world.SetVoxelForTest(harvest_cell, "ShiverthornMature")
	_select(player, "StaffofRegrowth", 1)
	player.HerbHarvestCountRollOverrideForTest = 1
	player.HerbSeedCountRollOverrideForTest = 4
	assert_bool(player.HitVoxelWithTool(harvest_cell, "StaffofRegrowth")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Shiverthorn"))).is_equal(2)
	assert_int(int(player.CountInventoryItem("ShiverthornSeeds"))).is_equal(5)
	assert_int(int(player.CountInventoryItem("ShiverthornImmature"))).is_equal(0)
	player.HerbHarvestCountRollOverrideForTest = -1
	player.HerbSeedCountRollOverrideForTest = -1

	await Helper.dispose_world(self, world)
