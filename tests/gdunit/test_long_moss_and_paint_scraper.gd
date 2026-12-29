extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0018 regression suite for vanilla 1.4.8.5 TileID 184 LongMoss parity:
# - 11 moss color styles x 6 3D support faces x 3 frame variants (198 model aliases)
#   from Tiles_184.png, all mapped back to block id LongMoss with TileID 184
# - vanilla WorldGen.PlaceTile/TileFrame support priority (below, above, left, right,
#   then 3D -Z/+Z), style from moss/moss-brick, and support-loss removal
# - vanilla 1/6 adjacent-air LongMoss growth from moss update
# - Paint Scraper / Spectre Paint Scraper 1/9 style-mapped moss drop and Smart Cursor
#   / direct-aim harvesting
# - Tile 184 style-mapped dust count/id

const FAMILIES := [
	{"item": "GreenMoss", "moss": "GreenMoss", "brick": "GreenMossBrick", "tile": 179, "brick_tile": 512},
	{"item": "BrownMoss", "moss": "BrownMoss", "brick": "BrownMossBrick", "tile": 180, "brick_tile": 513},
	{"item": "RedMoss", "moss": "RedMoss", "brick": "RedMossBrick", "tile": 181, "brick_tile": 514},
	{"item": "BlueMoss", "moss": "BlueMoss", "brick": "BlueMossBrick", "tile": 182, "brick_tile": 515},
	{"item": "PurpleMoss", "moss": "PurpleMoss", "brick": "PurpleMossBrick", "tile": 183, "brick_tile": 516},
	{"item": "LavaMoss", "moss": "LavaMoss", "brick": "LavaMossBrick", "tile": 381, "brick_tile": 517},
	{"item": "KryptonMoss", "moss": "KryptonMoss", "brick": "KryptonMossBrick", "tile": 534, "brick_tile": 535},
	{"item": "XenonMoss", "moss": "XenonMoss", "brick": "XenonMossBrick", "tile": 536, "brick_tile": 537},
	{"item": "ArgonMoss", "moss": "ArgonMoss", "brick": "ArgonMossBrick", "tile": 539, "brick_tile": 540},
	{"item": "VioletMoss", "moss": "VioletMoss", "brick": "VioletMossBrick", "tile": 625, "brick_tile": 626},
	{"item": "RainbowMoss", "moss": "RainbowMoss", "brick": "RainbowMossBrick", "tile": 627, "brick_tile": 628},
]

const DIRECTIONS := [
	Vector3i.RIGHT, Vector3i.LEFT, Vector3i.UP, Vector3i.DOWN, Vector3i.FORWARD, Vector3i.BACK,
]
# Direction from moss source to newly grown LongMoss cell -> support face at the new cell.
const EXPECTED_FACES := [2, 3, 0, 1, 5, 4]
const EXPECTED_DUST := [93, 94, 95, 96, 97, 258, 299, 300, 301, 305, 267]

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
			npc.velocity = Vector3.ZERO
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
	world.MossSystem.SimulationEnabled = false
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _base(world: Node, player: CharacterBody3D) -> Vector3i:
	return Vector3i(world.Terrain.to_local(player.global_position).floor())

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _place(world: Node, tool, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func _select(player: CharacterBody3D, item_id: String, count: int = 1) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, count)
	player.SelectHotbarSlot(0)

func _aim_local(player: CharacterBody3D, terrain: VoxelTerrain, origin_local: Vector3, target_local: Vector3) -> void:
	var origin: Vector3 = terrain.to_global(origin_local)
	var target: Vector3 = terrain.to_global(target_local)
	player.SetSmartCursorAimForTest(origin, (target - origin).normalized())

func _drop_nodes(item_id: String) -> Array:
	var result: Array = []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.get("ItemId")) == item_id:
			result.append(node)
	return result

func _drop_count(item_id: String) -> int:
	return _drop_nodes(item_id).size()

func test_long_moss_registration_variants_styles_and_dust() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ms = world.MossSystem

	var base_model := int(world.GetBlockModel("LongMoss"))
	assert_int(base_model).override_failure_message("LongMoss base voxel model must exist").is_greater(0)
	assert_int(int(ms.TileIdForBlockForTest("LongMoss"))).is_equal(184)
	assert_str(str(ms.BlockIdForModelForTest(base_model))).is_equal("LongMoss")
	assert_bool(ms.IsLongMossModelForTest(base_model)).is_true()
	assert_str(str(world.GetBlockDropItemId("LongMoss"))).override_failure_message(
		"Vanilla KillTile_GetItemDrops case 184 drops no item on pick/hammer kill").is_equal("")
	assert_int(int(ms.LongMossStyleForModelForTest(base_model))).is_equal(0)
	assert_int(int(ms.LongMossFaceForModelForTest(base_model))).is_equal(0)
	assert_int(int(ms.LongMossFrameVariantForModelForTest(base_model))).is_equal(0)

	# All 11 styles x 6 support faces x 3 frame variants = 198 unique model variants.
	var seen := {}
	for style in range(11):
		for face in range(6):
			for variant in range(3):
				var model := int(ms.LongMossModelForTest(style, face, variant))
				assert_int(model).override_failure_message(
					"Missing LongMoss model s%d f%d v%d" % [style, face, variant]).is_greater(0)
				assert_bool(seen.has(model)).override_failure_message(
					"LongMoss variants must be unique model aliases").is_false()
				seen[model] = true
				assert_bool(ms.IsLongMossModelForTest(model)).is_true()
				assert_str(str(ms.BlockIdForModelForTest(model))).is_equal("LongMoss")
				assert_int(int(ms.LongMossStyleForModelForTest(model))).is_equal(style)
				assert_int(int(ms.LongMossFaceForModelForTest(model))).is_equal(face)
				assert_int(int(ms.LongMossFrameVariantForModelForTest(model))).is_equal(variant)
	assert_int(seen.size()).override_failure_message(
		"Expected 11*6*3 = 198 LongMoss model variants").is_equal(198)

	# WorldGen.GetTileMossColor mapping for all 11 moss and 11 moss-brick tiles.
	for i in range(FAMILIES.size()):
		assert_int(int(ms.LongMossStyleForTileForTest(int(FAMILIES[i]["tile"])))).is_equal(i)
		assert_int(int(ms.LongMossStyleForTileForTest(int(FAMILIES[i]["brick_tile"])))).is_equal(i)
		assert_int(int(ms.LongMossStyleForTileForTest(1))).is_equal(-1)
		assert_int(int(ms.LongMossStyleForTileForTest(184))).is_equal(-1)

	# Vanilla KillTile_GetTileDustAmount / MakeTileDust style mapping for Tile 184.
	for style in range(11):
		var expected_breaks := 5 if style >= 5 else 10
		var expected_fail := 5 if style >= 5 else 3
		assert_int(int(ms.LongMossDustCountForTest(style, true))).override_failure_message(
			"LongMoss dust break count style %d" % style).is_equal(expected_breaks)
		assert_int(int(ms.LongMossDustCountForTest(style, false))).override_failure_message(
			"LongMoss dust fail count style %d" % style).is_equal(expected_fail)
		assert_int(int(ms.LongMossDustIdForTest(style))).override_failure_message(
			"LongMoss dust id style %d" % style).is_equal(int(EXPECTED_DUST[style]))

	await Helper.dispose_world(self, world)

func test_long_moss_six_way_growth_styles_and_priority_validation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(0, 18, 8)
	_clear_box(tool, origin, 6, -2, 5, 6)

	# 1/6 roll gate and all six 3D attachment faces/variants.
	var source := origin
	for dir_index in range(6):
		_clear_box(tool, source, 2, -2, 2, 2)
		_place(world, tool, source, "BrownMoss")
		var target: Vector3i = source + DIRECTIONS[dir_index]
		for roll in range(1, 6):
			assert_bool(ms.TryGrowLongMossFromCellForTest(source, roll, dir_index, 0)).override_failure_message(
				"LongMoss growth must fail for Next(6) roll %d" % roll).is_false()
			assert_str(_id_at(world, tool, target)).is_equal("Air")
		var variant := dir_index % 3
		assert_bool(ms.TryGrowLongMossFromCellForTest(source, 0, dir_index, variant)).override_failure_message(
			"LongMoss growth must succeed for roll 0 direction %d" % dir_index).is_true()
		var model := int(tool.get_voxel(target))
		assert_bool(ms.IsLongMossModelForTest(model)).is_true()
		assert_int(int(ms.LongMossStyleForModelForTest(model))).is_equal(1)
		assert_int(int(ms.LongMossFaceForModelForTest(model))).is_equal(int(EXPECTED_FACES[dir_index]))
		assert_int(int(ms.LongMossFrameVariantForModelForTest(model))).is_equal(variant)

	# 11 colors from both moss and moss brick; growth requires an adjacent solid moss source.
	for style in range(FAMILIES.size()):
		for is_brick in [false, true]:
			_clear_box(tool, source, 2, -2, 2, 2)
			var block_id: String = str(FAMILIES[style]["brick"] if is_brick else FAMILIES[style]["moss"])
			_place(world, tool, source, block_id)
			var target: Vector3i = source + Vector3i.RIGHT
			assert_bool(ms.TryGrowLongMossFromCellForTest(source, 0, 0, 0)).is_true()
			var model := int(tool.get_voxel(target))
			assert_bool(ms.IsLongMossModelForTest(model)).is_true()
			assert_int(int(ms.LongMossStyleForModelForTest(model))).override_failure_message(
				"style failed for %s" % block_id).is_equal(style)
			assert_int(int(ms.LongMossFaceForModelForTest(model))).is_equal(2)
	_clear_box(tool, source, 2, -2, 2, 2)
	_place(world, tool, source, "Stone")
	assert_bool(ms.TryGrowLongMossFromCellForTest(source, 0, 0, 0)).is_false()
	_place(world, tool, source, "GreenMoss")
	var occupied := source + Vector3i.RIGHT
	_place(world, tool, occupied, "Stone")
	assert_bool(ms.TryGrowLongMossFromCellForTest(source, 0, 0, 0)).is_false()

	# Vanilla TileFrame priority below -> above -> left -> right: BlueMoss below wins over
	# RedMoss above; removing below re-styles/orients to RedMoss above; removing all kills it.
	var priority_target := origin + Vector3i(4, 2, 0)
	_clear_box(tool, priority_target, 2, -2, 2, 2)
	var below: Vector3i = priority_target + Vector3i.DOWN
	var above: Vector3i = priority_target + Vector3i.UP
	_place(world, tool, below, "BlueMoss")
	_place(world, tool, above, "RedMoss")
	assert_bool(ms.TryGrowLongMossFromCellForTest(below, 0, 2, 1)).is_true()
	var priority_model := int(tool.get_voxel(priority_target))
	assert_int(int(ms.LongMossStyleForModelForTest(priority_model))).is_equal(3)
	assert_int(int(ms.LongMossFaceForModelForTest(priority_model))).is_equal(0)
	assert_int(int(ms.LongMossFrameVariantForModelForTest(priority_model))).is_equal(1)

	tool.set_voxel(below, 0)
	assert_bool(ms.ValidateLongMossCellForTest(priority_target, -1)).is_true()
	var rotated_model := int(tool.get_voxel(priority_target))
	assert_bool(ms.IsLongMossModelForTest(rotated_model)).is_true()
	assert_int(int(ms.LongMossStyleForModelForTest(rotated_model))).is_equal(2)
	assert_int(int(ms.LongMossFaceForModelForTest(rotated_model))).is_equal(1)
	assert_str(_id_at(world, tool, priority_target)).is_equal("LongMoss")

	tool.set_voxel(above, 0)
	assert_bool(ms.ValidateLongMossCellForTest(priority_target, -1)).is_true()
	assert_str(_id_at(world, tool, priority_target)).override_failure_message(
		"LongMoss without any solid moss/moss-brick support must be killed").is_equal("Air")

	# Diagonal-only moss or no support is invalid; forcing a LongMoss model there is killed.
	var unsupported := origin + Vector3i(-4, 3, -3)
	_clear_box(tool, unsupported, 2, -2, 2, 2)
	_place(world, tool, unsupported + Vector3i.RIGHT + Vector3i.DOWN, "GreenMoss")
	tool.set_voxel(unsupported, int(ms.LongMossModelForTest(0, 0, 0)))
	assert_bool(ms.ValidateLongMossCellForTest(unsupported, 0)).is_true()
	assert_str(_id_at(world, tool, unsupported)).is_equal("Air")

	# Same attachment group (2 = -X / 4 = -Z) preserves the current frame variant on support swap.
	var swap_target := origin + Vector3i(0, 4, 0)
	_clear_box(tool, swap_target, 2, -2, 2, 2)
	var support_left: Vector3i = swap_target + Vector3i.LEFT
	_place(world, tool, support_left, "GreenMoss")
	assert_bool(ms.SetLongMossVariantForTest(swap_target, 0, 2, 2)).is_true()
	var swap_model := int(tool.get_voxel(swap_target))
	assert_int(int(ms.LongMossFaceForModelForTest(swap_model))).is_equal(2)
	assert_int(int(ms.LongMossFrameVariantForModelForTest(swap_model))).is_equal(2)
	tool.set_voxel(support_left, 0)
	var support_forward: Vector3i = swap_target + Vector3i.FORWARD
	_place(world, tool, support_forward, "GreenMoss")
	assert_bool(ms.ValidateLongMossCellForTest(swap_target, -1)).is_true()
	var swap_rotated := int(tool.get_voxel(swap_target))
	assert_int(int(ms.LongMossFaceForModelForTest(swap_rotated))).is_equal(4)
	assert_int(int(ms.LongMossFrameVariantForModelForTest(swap_rotated))).is_equal(2)

	# Integrated moss world update: spread completion + 1/6 LongMoss growth; overground 50% gate.
	var integrated := origin + Vector3i(-4, 5, 4)
	_clear_box(tool, integrated, 2, -2, 2, 2)
	var spread_source := integrated
	var spread_stone := integrated + Vector3i.RIGHT
	var growth_target := integrated + Vector3i.UP
	_place(world, tool, spread_source, "GreenMoss")
	_place(world, tool, spread_stone, "Stone")
	assert_int(int(ms.SpreadMossFromCellWithLongMossForTest(spread_source, false, 0.9, 1, 2, 0))).is_equal(1)
	assert_str(_id_at(world, tool, spread_stone)).is_equal("GreenMoss")
	assert_str(_id_at(world, tool, growth_target)).is_equal("Air")
	assert_int(int(ms.SpreadMossFromCellWithLongMossForTest(spread_source, false, 0.9, 0, 2, 0))).is_equal(0)
	assert_str(_id_at(world, tool, growth_target)).is_equal("LongMoss")
	var grown := int(tool.get_voxel(growth_target))
	assert_int(int(ms.LongMossStyleForModelForTest(grown))).is_equal(0)
	assert_int(int(ms.LongMossFaceForModelForTest(grown))).is_equal(0)
	assert_int(int(ms.LongMossFrameVariantForModelForTest(grown))).is_equal(0)
	assert_int(int(ms.TotalLongMossGrows)).is_greater(0)

	# Overground 50% gate also gates LongMoss growth.
	var overground := origin + Vector3i(-5, 5, -4)
	_clear_box(tool, overground, 2, -2, 2, 2)
	_place(world, tool, overground, "GreenMoss")
	var over_target: Vector3i = overground + Vector3i.UP
	assert_int(int(ms.SpreadMossFromCellWithLongMossForTest(overground, true, 0.75, 0, 2, 0))).is_equal(0)
	assert_str(_id_at(world, tool, over_target)).is_equal("Air")
	assert_int(int(ms.SpreadMossFromCellWithLongMossForTest(overground, true, 0.25, 0, 2, 0))).is_equal(0)
	assert_str(_id_at(world, tool, over_target)).is_equal("LongMoss")

	await Helper.dispose_world(self, world)

func test_long_moss_support_cascade_and_pick_cut() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-4, 16, 6)
	_clear_box(tool, origin, 6, -2, 4, 5)

	# Removing/transforming a moss support kills adjacent LongMoss through square-frame rules.
	var support := origin
	var long_moss := origin + Vector3i.RIGHT
	_place(world, tool, support, "GreenMoss")
	assert_bool(ms.SetLongMossVariantForTest(long_moss, 0, 2, 1)).is_true()
	assert_str(_id_at(world, tool, long_moss)).is_equal("LongMoss")
	_select(player, "Picksaw")
	assert_bool(player.HitVoxelWithTool(support, "Picksaw")).is_false()
	assert_str(_id_at(world, tool, support)).is_equal("Stone")
	assert_str(_id_at(world, tool, long_moss)).override_failure_message(
		"GreenMoss -> Stone pick transform must remove adjacent unsupported LongMoss").is_equal("Air")

	# Pickaxe/hammer cutting LongMoss itself is cutout-plant cutting: removed, no item drop.
	var support2 := origin + Vector3i(0, 2, 2)
	var long_moss2 := support2 + Vector3i.UP
	_place(world, tool, support2, "BrownMoss")
	assert_bool(ms.SetLongMossVariantForTest(long_moss2, 1, 0, 2)).is_true()
	player.ClearMainInventory()
	_select(player, "Picksaw")
	assert_bool(player.HitVoxelWithTool(long_moss2, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, long_moss2)).is_equal("Air")
	assert_str(_id_at(world, tool, support2)).is_equal("BrownMoss")
	assert_int(int(player.CountInventoryItem("BrownMoss"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("StoneBlock"))).is_equal(0)

	await Helper.dispose_world(self, world)

func test_paint_scraper_smart_cursor_harvests_all_styles_and_1_in_9() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-3, 1, 1)
	_clear_box(tool, origin, 6, -1, 3, 6)

	# Smart Cursor Step_PaintScrapper finds unpainted LongMoss and scrapes every style.
	for style in range(FAMILIES.size()):
		var cell := origin + Vector3i((style % 4) * 2, (style / 4) * 2, 0)
		var support := cell + Vector3i.DOWN
		var support_block: String = str(FAMILIES[style]["brick"] if style % 2 == 1 else FAMILIES[style]["moss"])
		_place(world, tool, support, support_block)
		assert_bool(ms.SetLongMossVariantForTest(cell, style, 0, style % 3)).is_true()
		var drop_item: String = str(FAMILIES[style]["item"])
		var before := _drop_count(drop_item)
		_select(player, "PaintScraper")
		player.PaintScraperLongMossRollOverrideForTest = 0
		_aim_local(player, world.Terrain, Vector3(cell) + Vector3(0.5, 1.4, 2.2), Vector3(cell) + Vector3.ONE * 0.5)
		player.SetSmartCursorWanted(true, false)
		assert_bool(player.RefreshSmartCursorForTest(false)).override_failure_message(
			"Smart Cursor must target LongMoss style %d" % style).is_true()
		assert_str(str(player.SmartCursorStepName)).is_equal("Step_PaintScrapper")
		assert_bool(player.SmartCursorTargetVoxel == cell).override_failure_message(
			"Smart Cursor should focus the LongMoss cell for style %d" % style).is_true()
		player.UseSelectedItem()
		assert_str(_id_at(world, tool, cell)).override_failure_message(
			"Paint Scraper must remove LongMoss style %d" % style).is_equal("Air")
		assert_int(_drop_count(drop_item)).override_failure_message(
			"Paint Scraper 1/9 success must drop %s" % drop_item).is_equal(before + 1)
		var drops := _drop_nodes(drop_item)
		assert_int(int(drops[drops.size() - 1].get("Amount"))).is_equal(1)
	player.PaintScraperLongMossRollOverrideForTest = -1

	# Spectre Paint Scraper is also a Paint Scraper and uses the same style drop table.
	var spectre_cell := origin + Vector3i(-2, 3, 2)
	_place(world, tool, spectre_cell + Vector3i.DOWN, "LavaMoss")
	assert_bool(ms.SetLongMossVariantForTest(spectre_cell, 5, 0, 1)).is_true()
	var lava_before := _drop_count("LavaMoss")
	_select(player, "SpectrePaintScraper")
	player.PaintScraperLongMossRollOverrideForTest = 0
	_aim_local(player, world.Terrain, Vector3(spectre_cell) + Vector3(0.5, 1.4, 2.2),
		Vector3(spectre_cell) + Vector3.ONE * 0.5)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_PaintScrapper")
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, spectre_cell)).is_equal("Air")
	assert_int(_drop_count("LavaMoss")).is_equal(lava_before + 1)
	player.PaintScraperLongMossRollOverrideForTest = -1

	# Non-zero Next(9) rolls still consume the LongMoss but drop nothing.
	for roll in range(1, 9):
		var cell := origin + Vector3i(4, 1, 2)
		_clear_box(tool, cell, 0, 0, 0, 0)
		_place(world, tool, cell + Vector3i.DOWN, "GreenMoss")
		assert_bool(ms.SetLongMossVariantForTest(cell, 0, 0, 0)).is_true()
		var before := _drop_count("GreenMoss")
		_select(player, "PaintScraper")
		player.PaintScraperLongMossRollOverrideForTest = roll
		_aim_local(player, world.Terrain, Vector3(cell) + Vector3(0.5, 1.4, 2.2),
			Vector3(cell) + Vector3.ONE * 0.5)
		player.SetSmartCursorWanted(true, false)
		assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
		player.UseSelectedItem()
		assert_str(_id_at(world, tool, cell)).is_equal("Air")
		assert_int(_drop_count("GreenMoss")).override_failure_message(
			"Next(9) roll %d must not drop moss" % roll).is_equal(before)
	player.PaintScraperLongMossRollOverrideForTest = -1

	# Wrong tool/no Paint Scraper selection cannot scrape LongMoss.
	var guarded_cell := origin + Vector3i(4, 3, 2)
	_clear_box(tool, guarded_cell, 1, -1, 1, 1)
	_place(world, tool, guarded_cell + Vector3i.DOWN, "BlueMoss")
	assert_bool(ms.SetLongMossVariantForTest(guarded_cell, 3, 0, 0)).is_true()
	_select(player, "Picksaw")
	assert_bool(player.TryScrapeLongMossAt(guarded_cell)).is_false()
	assert_str(_id_at(world, tool, guarded_cell)).is_equal("LongMoss")
	_select(player, "PaintScraper")
	player.PaintScraperLongMossRollOverrideForTest = 1
	var blue_before := _drop_count("BlueMoss")
	assert_bool(player.TryScrapeLongMossAt(guarded_cell)).is_true()
	assert_str(_id_at(world, tool, guarded_cell)).is_equal("Air")
	assert_int(_drop_count("BlueMoss")).is_equal(blue_before)
	player.PaintScraperLongMossRollOverrideForTest = -1

	# Direct-aim (Smart Cursor off) UseSelectedItem also scrapes aimed LongMoss.
	var direct_cell := origin + Vector3i(-3, 2, -2)
	_clear_box(tool, direct_cell, 2, -2, 2, 6)
	_place(world, tool, direct_cell + Vector3i.DOWN, "XenonMoss")
	assert_bool(ms.SetLongMossVariantForTest(direct_cell, 7, 0, 2)).is_true()
	player.set_process(false)
	player.SetSmartCursorWanted(false, false)
	var cam: Camera3D = player.get_node("FollowPlayer")
	var target_center: Vector3 = world.Terrain.to_global(Vector3(direct_cell) + Vector3(0.5, 0.5, 0.5))
	cam.global_position = world.Terrain.to_global(Vector3(direct_cell) + Vector3(0.5, 0.5, 5.5))
	cam.look_at(target_center, Vector3.UP)
	_select(player, "PaintScraper")
	player.PaintScraperLongMossRollOverrideForTest = 0
	var xenon_before := _drop_count("XenonMoss")
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, direct_cell)).override_failure_message(
		"Direct-aim Paint Scraper must harvest LongMoss with Smart Cursor off").is_equal("Air")
	assert_int(_drop_count("XenonMoss")).is_equal(xenon_before + 1)
	player.PaintScraperLongMossRollOverrideForTest = -1

	await Helper.dispose_world(self, world)

func test_background_tick_grows_long_moss_from_tracked_moss() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(0, 16, 8)
	_clear_box(tool, origin, 3, -3, 3, 3)
	world.SetVoxelForTest(origin, "GreenMoss")
	assert_int(int(ms.TrackedMossCellCount)).is_equal(1)
	var grew := false
	for _i in range(600):
		ms.StepWorldTickForTest()
		if int(ms.TotalLongMossGrows) > 0:
			grew = true
			break
	assert_bool(grew).override_failure_message(
		"Background StepWorldTick should eventually grow a LongMoss from tracked moss").is_true()
	assert_int(int(ms.TotalLongMossGrows)).is_greater(0)
	assert_int(int(ms.TrackedLongMossCellCount)).is_greater(0)
	await Helper.dispose_world(self, world)
