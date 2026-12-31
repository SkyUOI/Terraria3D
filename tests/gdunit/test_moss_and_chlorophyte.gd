extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# TASK-0016 regression suite for vanilla 1.4.6.2 moss/Chlorophyte parity:
# - all 11 moss tiles (179..627), 11 moss-brick counterparts, 6 crafted moss blocks
#   (TileID 687..692) and Chlorophyte Ore (TileID 211) are registered with authentic
#   sprites, drops, pick-kill transforms and 200%-pickaxe gate
# - moss items only replace Stone/GrayBrick (including smart-cursor Step_Moss)
# - moss spread follows WorldGen.MossConversion / SpreadGrass exposure and lava rules
# - Chlorophyte growth requires Hardmode + depth, respects CanChlorophyteGrow density
#   caps, spreads from ore/brick into Mud/JungleGrass, and applies Convert type 9 cleanup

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

const CRAFTED_MOSS_BLOCKS := [
	{"item": "LavaMossBlock", "tile": 687},
	{"item": "ArgonMossBlock", "tile": 688},
	{"item": "KryptonMossBlock", "tile": 689},
	{"item": "XenonMossBlock", "tile": 690},
	{"item": "VioletMossBlock", "tile": 691},
	{"item": "RainbowMossBlock", "tile": 692},
]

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

func _find_deep_cell(world: Node, base: Vector3i) -> Vector3i:
	var cell := base + Vector3i(8, -20, 8)
	for _i in range(40):
		if bool(world.MossSystem.IsChlorophyteDepthAllowed(cell)):
			return cell
		cell += Vector3i(0, -4, 0)
	return cell

func test_registration_transforms_drops_and_chlorophyte_gate() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 16, 6)
	_clear_box(tool, origin, 14, -2, 4, 4)

	# All 11 moss tiles and moss bricks: registration, TileID, drop and transform map.
	for i in range(FAMILIES.size()):
		var fam: Dictionary = FAMILIES[i]
		var moss: String = fam["moss"]
		var brick: String = fam["brick"]
		assert_int(int(world.GetBlockModel(moss))).override_failure_message(
			"Missing moss block model: " + moss).is_greater(0)
		assert_int(int(world.GetBlockModel(brick))).override_failure_message(
			"Missing moss brick model: " + brick).is_greater(0)
		assert_int(int(ms.TileIdForBlockForTest(moss))).is_equal(int(fam["tile"]))
		assert_int(int(ms.TileIdForBlockForTest(brick))).is_equal(int(fam["brick_tile"]))
		assert_str(str(world.GetBlockDropItemId(moss))).is_equal("StoneBlock")
		assert_str(str(world.GetBlockDropItemId(brick))).is_equal("GrayBrick")
		assert_int(int(ms.MossConversionForTest(int(fam["tile"]), 1))).is_equal(int(fam["tile"]))
		assert_int(int(ms.MossConversionForTest(int(fam["tile"]), 38))).is_equal(int(fam["brick_tile"]))
		assert_int(int(ms.MossConversionForTest(int(fam["brick_tile"]), 38))).is_equal(int(fam["brick_tile"]))
		assert_int(int(ms.MossConversionForTest(int(fam["brick_tile"]), 1))).is_equal(int(fam["tile"]))
		assert_str(str(ms.MossPlacementBlockForTest(str(fam["item"]), "Stone"))).is_equal(moss)
		assert_str(str(ms.MossPlacementBlockForTest(str(fam["item"]), "GrayBrick"))).is_equal(brick)
		assert_str(str(ms.MossPlacementBlockForTest(str(fam["item"]), "Dirt"))).is_empty()

	# Pickaxe kill transforms: every moss -> Stone, every moss brick -> GrayBrick, no drop.
	var transformed_moss := origin + Vector3i(0, 0, 0)
	var transformed_brick := origin + Vector3i(2, 0, 0)
	for i in range(FAMILIES.size()):
		var fam: Dictionary = FAMILIES[i]
		var moss_cell := origin + Vector3i((i % 10) * 2, i / 10 * 2, 0)
		var brick_cell := moss_cell + Vector3i(0, 0, 2)
		_place(world, tool, moss_cell, str(fam["moss"]))
		_place(world, tool, brick_cell, str(fam["brick"]))
		_select(player, "Picksaw")
		assert_bool(player.HitVoxelWithTool(moss_cell, "Picksaw")).override_failure_message(
			"Moss should transform, not break, on a Picksaw hit: " + str(fam["moss"])).is_false()
		assert_str(_id_at(world, tool, moss_cell)).is_equal("Stone")
		assert_bool(player.HitVoxelWithTool(brick_cell, "Picksaw")).override_failure_message(
			"Moss brick should transform, not break: " + str(fam["brick"])).is_false()
		assert_str(_id_at(world, tool, brick_cell)).is_equal("GrayBrick")
		if i == 0:
			transformed_moss = moss_cell
			transformed_brick = brick_cell
	assert_int(int(player.CountInventoryItem("StoneBlock"))).is_equal(0)
	assert_int(int(player.CountInventoryItem("GrayBrick"))).is_equal(0)

	# Breaking transformed Stone / GrayBrick yields those vanilla drops.
	assert_bool(player.HitVoxelWithTool(transformed_moss, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, transformed_moss)).is_equal("Air")
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("StoneBlock"))).is_equal(1)
	assert_bool(player.HitVoxelWithTool(transformed_brick, "Picksaw")).is_true()
	assert_str(_id_at(world, tool, transformed_brick)).is_equal("Air")
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("GrayBrick"))).is_equal(1)

	# Weak pick (CopperPickaxe 35%) transforms moss immediately and preserves damage on Stone.
	# Stone has no soft-block bonus, so three 35-damage hits (35/70/105) are needed to break it.
	var weak_moss := origin + Vector3i(0, 3, 0)
	_place(world, tool, weak_moss, "GreenMoss")
	_select(player, "CopperPickaxe")
	assert_bool(player.HitVoxelWithTool(weak_moss, "CopperPickaxe")).is_false()
	assert_str(_id_at(world, tool, weak_moss)).is_equal("Stone")
	assert_int(int(world.MiningSystem.GetBlockDamage(weak_moss))).is_equal(35)
	assert_bool(player.HitVoxelWithTool(weak_moss, "CopperPickaxe")).is_false()
	assert_int(int(world.MiningSystem.GetBlockDamage(weak_moss))).is_equal(70)
	assert_bool(player.HitVoxelWithTool(weak_moss, "CopperPickaxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("StoneBlock"))).is_equal(1)

	# Crafted moss blocks 687..692: registered, tile-mapped, item placeable and self-dropping.
	for i in range(CRAFTED_MOSS_BLOCKS.size()):
		var entry: Dictionary = CRAFTED_MOSS_BLOCKS[i]
		var block_id: String = entry["item"]
		assert_int(int(world.GetBlockModel(block_id))).override_failure_message(
			"Missing crafted moss block model: " + block_id).is_greater(0)
		assert_int(int(ms.TileIdForBlockForTest(block_id))).is_equal(int(entry["tile"]))
		assert_str(str(world.GetBlockDropItemId(block_id))).is_equal(block_id)
		var cell := origin + Vector3i(2 + i * 2, 3, 2)
		_select(player, block_id)
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place " + block_id).is_true()
		assert_str(_id_at(world, tool, cell)).is_equal(block_id)
		_select(player, "Picksaw")
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).is_true()
		player.CollectAllWorldDropsForTest()
		assert_int(int(player.CountInventoryItem(block_id))).is_equal(1)

	# Chlorophyte Ore (TileID 211): pick-power 200 gate, 40 damage per 200% hit, drop item 947.
	var chlor := origin + Vector3i(-4, 3, 2)
	world.SetVoxelForTest(chlor, "ChlorophyteOre")
	assert_str(str(world.GetVoxelBlockId(chlor))).is_equal("ChlorophyteOre")
	assert_int(int(ms.TileIdForBlockForTest("ChlorophyteOre"))).is_equal(211)
	assert_str(str(world.GetBlockDropItemId("ChlorophyteOre"))).is_equal("ChlorophyteOre")
	assert_bool(world.MiningSystem.RequiresPickPowerGate("ChlorophyteOre", chlor)).is_true()
	assert_bool(world.MiningSystem.RequiresPickPowerGate("Stone", chlor)).is_false()
	_select(player, "AdamantitePickaxe")
	assert_bool(player.HitVoxelWithTool(chlor, "AdamantitePickaxe")).is_false()
	assert_str(_id_at(world, tool, chlor)).is_equal("ChlorophyteOre")
	assert_int(int(world.MiningSystem.GetBlockDamage(chlor))).is_equal(0)
	_select(player, "ChlorophytePickaxe")
	assert_bool(player.HitVoxelWithTool(chlor, "ChlorophytePickaxe")).is_false()
	assert_int(int(world.MiningSystem.GetBlockDamage(chlor))).is_equal(40)
	assert_bool(player.HitVoxelWithTool(chlor, "ChlorophytePickaxe")).is_false()
	assert_int(int(world.MiningSystem.GetBlockDamage(chlor))).is_equal(80)
	assert_bool(player.HitVoxelWithTool(chlor, "ChlorophytePickaxe")).is_true()
	assert_str(_id_at(world, tool, chlor)).is_equal("Air")
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("ChlorophyteOre"))).is_equal(1)

	await Helper.dispose_world(self, world)

func test_moss_item_placement_and_smart_cursor() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)

	# Smart cursor Step_Moss targets exposed Stone and GrayBrick, and UseSelectedItem
	# converts the targeted tile in place, consuming one moss item.
	_clear_box(tool, base + Vector3i(4, 1, 0), 4, -2, 5, 4)
	var spot := base + Vector3i(4, 1, 0)
	_place(world, tool, spot, "Stone")
	_select(player, "GreenMoss")
	_aim_local(player, world.Terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_Moss")
	assert_bool(player.SmartCursorTargetVoxel == spot).is_true()
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, spot)).is_equal("GreenMoss")
	assert_int(int(player.CountInventoryItem("GreenMoss"))).is_equal(0)

	tool.set_voxel(spot, int(world.GetBlockModel("GrayBrick")))
	_select(player, "BlueMoss")
	_aim_local(player, world.Terrain, Vector3(spot) + Vector3(0.5, 1.4, 2.2), Vector3(spot) + Vector3.ONE * 0.5)
	player.SetSmartCursorWanted(true, false)
	assert_bool(player.RefreshSmartCursorForTest(false)).is_true()
	assert_str(str(player.SmartCursorStepName)).is_equal("Step_Moss")
	player.UseSelectedItem()
	assert_str(_id_at(world, tool, spot)).is_equal("BlueMossBrick")
	assert_int(int(player.CountInventoryItem("BlueMoss"))).is_equal(0)

	# Hammered Stone shape resets to a full cube when moss is placed on it.
	tool.set_voxel(spot, int(world.GetBlockModel("Stone", 1)))
	_select(player, "BrownMoss")
	assert_bool(player.PlaceSelectedBlockAt(spot)).is_true()
	assert_str(_id_at(world, tool, spot)).is_equal("BrownMoss")
	assert_int(int(world.GetVoxelShape(spot))).is_equal(0)

	# All 11 moss items: Stone -> moss, GrayBrick -> moss brick, other targets rejected.
	var origin := base + Vector3i(-10, 18, 8)
	_clear_box(tool, origin, 12, -1, 2, 5)
	for i in range(FAMILIES.size()):
		var fam: Dictionary = FAMILIES[i]
		var stone_cell := origin + Vector3i((i % 6) * 2, 0, (i / 6) * 2)
		var brick_cell := stone_cell + Vector3i(0, 0, 2)
		_place(world, tool, stone_cell, "Stone")
		_place(world, tool, brick_cell, "GrayBrick")
		var item_id: String = fam["item"]
		player.ClearMainInventory()
		player.GiveItem(item_id, 2)
		assert_bool(player.SelectItemById(item_id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(stone_cell)).override_failure_message(
			item_id + " should convert Stone").is_true()
		assert_str(_id_at(world, tool, stone_cell)).is_equal(str(fam["moss"]))
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		assert_bool(player.PlaceSelectedBlockAt(brick_cell)).override_failure_message(
			item_id + " should convert GrayBrick").is_true()
		assert_str(_id_at(world, tool, brick_cell)).is_equal(str(fam["brick"]))
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(0)

	var invalid_cell := origin + Vector3i(0, 1, 4)
	_place(world, tool, invalid_cell, "Dirt")
	_select(player, "GreenMoss")
	assert_bool(player.PlaceSelectedBlockAt(invalid_cell)).is_false()
	assert_str(_id_at(world, tool, invalid_cell)).is_equal("Dirt")
	assert_int(int(player.CountInventoryItem("GreenMoss"))).is_equal(1)
	var air_cell := origin + Vector3i(2, 1, 4)
	assert_bool(player.PlaceSelectedBlockAt(air_cell)).is_false()
	assert_str(_id_at(world, tool, air_cell)).is_equal("Air")

	await Helper.dispose_world(self, world)

func test_moss_spread_conversion_env_and_colors() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(-12, 18, 8)
	_clear_box(tool, origin, 8, -2, 5, 8)

	# Source moss spreads to exposed 3x3x3 Stone/GrayBrick neighbors only; non-recursive.
	var source := origin
	_place(world, tool, source, "GreenMoss")
	_place(world, tool, source + Vector3i.RIGHT, "Stone")
	_place(world, tool, source + Vector3i.RIGHT * 2, "Stone")
	_place(world, tool, source + Vector3i.FORWARD, "GrayBrick")
	_place(world, tool, source + Vector3i.UP, "Dirt")
	_place(world, tool, source + Vector3i(1, 1, 1), "Stone")
	assert_int(int(ms.SpreadMossFromCellForTest(source, false, 0.0))).is_equal(3)
	assert_str(_id_at(world, tool, source + Vector3i.RIGHT)).is_equal("GreenMoss")
	assert_str(_id_at(world, tool, source + Vector3i.RIGHT * 2)).is_equal("Stone")
	assert_str(_id_at(world, tool, source + Vector3i.FORWARD)).is_equal("GreenMossBrick")
	assert_str(_id_at(world, tool, source + Vector3i.UP)).is_equal("Dirt")
	assert_str(_id_at(world, tool, source + Vector3i(1, 1, 1))).is_equal("GreenMoss")
	assert_int(int(ms.SpreadMossFromCellForTest(source + Vector3i.RIGHT, false, 0.0))).is_equal(1)

	# Overground 50% chance gate vs underground deterministic update.
	var c_source := origin + Vector3i(-4, 1, -2)
	_place(world, tool, c_source, "GreenMoss")
	_place(world, tool, c_source + Vector3i.RIGHT, "Stone")
	assert_int(int(ms.SpreadMossFromCellForTest(c_source, true, 0.75))).is_equal(0)
	assert_str(_id_at(world, tool, c_source + Vector3i.RIGHT)).is_equal("Stone")
	assert_int(int(ms.SpreadMossFromCellForTest(c_source, true, 0.25))).is_equal(1)
	assert_str(_id_at(world, tool, c_source + Vector3i.RIGHT)).is_equal("GreenMoss")
	var u_source := origin + Vector3i(-4, 1, 2)
	_place(world, tool, u_source, "BrownMoss")
	_place(world, tool, u_source + Vector3i.RIGHT, "Stone")
	assert_int(int(ms.SpreadMossFromCellForTest(u_source, false, 0.99))).is_equal(1)
	assert_str(_id_at(world, tool, u_source + Vector3i.RIGHT)).is_equal("BrownMoss")

	# Fully enclosed 5x5x5 Stone cube: every 3x3x3 neighborhood around the moss source
	# is solid, so SpreadGrass cannot convert anything. Opening one outer corner exposes
	# exactly the diagonal neighbor's neighborhood and allows conversion.
	var cube_center := origin + Vector3i(5, 1, 4)
	_clear_box(tool, cube_center, 3, -3, 3, 3)
	for dx in range(-2, 3):
		for dy in range(-2, 3):
			for dz in range(-2, 3):
				_place(world, tool, cube_center + Vector3i(dx, dy, dz), "Stone")
	var box_source := cube_center
	_place(world, tool, box_source, "GreenMoss")
	assert_int(int(ms.SpreadMossFromCellForTest(box_source, false, 0.0))).is_equal(0)
	assert_str(_id_at(world, tool, box_source + Vector3i(1, 1, 1))).is_equal("Stone")
	tool.set_voxel(cube_center + Vector3i(2, 2, 2), 0)
	assert_int(int(ms.SpreadMossFromCellForTest(box_source, false, 0.0))).is_equal(1)
	assert_str(_id_at(world, tool, box_source + Vector3i(1, 1, 1))).is_equal("GreenMoss")

	# Lava anywhere in the target 3x3x3 neighborhood blocks SpreadGrass; removing it allows.
	var lava_source := origin + Vector3i(-6, 3, 4)
	_place(world, tool, lava_source, "GreenMoss")
	_place(world, tool, lava_source + Vector3i.RIGHT, "Stone")
	var lava_cell := lava_source + Vector3i.RIGHT + Vector3i.UP
	world.FluidSystem.SetSimulationCell(lava_cell, 2, 8)
	assert_int(int(ms.SpreadMossFromCellForTest(lava_source, false, 0.0))).is_equal(0)
	assert_str(_id_at(world, tool, lava_source + Vector3i.RIGHT)).is_equal("Stone")
	world.FluidSystem.SetSimulationCell(lava_cell, 0, 0)
	assert_int(int(ms.SpreadMossFromCellForTest(lava_source, false, 0.0))).is_equal(1)
	assert_str(_id_at(world, tool, lava_source + Vector3i.RIGHT)).is_equal("GreenMoss")

	# All 11 colors: moss/brick source cross-converts Stone and GrayBrick targets.
	var color_source := origin + Vector3i(0, 4, -4)
	for i in range(FAMILIES.size()):
		var fam: Dictionary = FAMILIES[i]
		var combos := [
			{"src": fam["moss"], "target": "Stone", "expect": fam["moss"]},
			{"src": fam["moss"], "target": "GrayBrick", "expect": fam["brick"]},
			{"src": fam["brick"], "target": "Stone", "expect": fam["moss"]},
			{"src": fam["brick"], "target": "GrayBrick", "expect": fam["brick"]},
		]
		for combo in combos:
			_clear_box(tool, color_source, 2, 0, 2, 2)
			_place(world, tool, color_source, str(combo["src"]))
			var target_cell := color_source + Vector3i.RIGHT
			_place(world, tool, target_cell, str(combo["target"]))
			assert_int(int(ms.SpreadMossFromCellForTest(color_source, false, 0.0))).override_failure_message(
				"%s on %s should convert" % [str(combo["src"]), str(combo["target"])]).is_equal(1)
			assert_str(_id_at(world, tool, target_cell)).is_equal(str(combo["expect"]))

	await Helper.dispose_world(self, world)

func test_background_simulation_tick_spreads_tracked_moss() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var origin := _base(world, player) + Vector3i(-8, 16, 4)
	_clear_box(tool, origin, 2, -2, 2, 2)
	var source := origin
	var target := origin + Vector3i.RIGHT
	world.SetVoxelForTest(source, "GreenMoss")
	_place(world, tool, target, "Stone")
	var converted := false
	for _i in range(240):
		ms.StepWorldTickForTest()
		if _id_at(world, tool, target) == "GreenMoss":
			converted = true
			break
	assert_bool(converted).override_failure_message(
		"Background StepWorldTick should eventually spread tracked moss to exposed Stone").is_true()
	assert_int(int(ms.SimulationSteps)).is_greater(0)
	assert_int(int(ms.TotalMossSpreads)).is_greater(0)
	await Helper.dispose_world(self, world)

func test_chlorophyte_density_cap_and_notify() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var origin := base + Vector3i(0, 18, 12)
	_clear_box(tool, origin, 10, -1, 5, 4)
	var target := origin

	# Above rockLayer the small-radius cap is halved to 20 (vanilla CanChlorophyteGrow).
	assert_bool(ms.CanChlorophyteGrow(target)).is_true()
	var placed := 0
	for x in range(1, 8):
		for y in range(0, 3):
			var cell := origin + Vector3i(x, y + 1, 0)
			world.SetVoxelForTest(cell, "ChlorophyteOre")
			placed += 1
			if placed == 20:
				assert_bool(ms.CanChlorophyteGrow(target)).override_failure_message(
					"20 nearby Chlorophyte Ore must still satisfy the halved cap").is_true()
			if placed == 21:
				assert_bool(ms.CanChlorophyteGrow(target)).override_failure_message(
					"21st nearby Chlorophyte Ore must exceed the halved small-radius cap").is_false()
	assert_int(placed).is_equal(21)
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(21)
	# Untracking the removed 21st cell restores growth eligibility.
	var last_cell := origin + Vector3i(7, 3, 0)
	ms.NotifyBlockChanged(last_cell, 0)
	assert_bool(ms.CanChlorophyteGrow(target)).is_true()
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(20)

	# ChlorophyteBrick (TileID 346) is tracked as a growth source but not counted by tile 211 caps.
	world.SetVoxelForTest(origin + Vector3i(-2, 1, 0), "ChlorophyteBrick")
	assert_int(int(ms.TrackedChlorophyteSourceCount)).is_equal(21)
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(20)
	assert_bool(ms.CanChlorophyteGrow(target)).is_true()

	await Helper.dispose_world(self, world)

func test_chlorophyte_growth_cleanup_and_seeding() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var tool = world.Terrain.get_voxel_tool()
	var base := _base(world, player)
	var deep := _find_deep_cell(world, base)
	assert_bool(ms.IsChlorophyteDepthAllowed(deep)).is_true()
	_clear_box(tool, deep, 12, -1, 2, 5)

	world.SetHardmodeForTest(false)
	world.SetVoxelForTest(deep, "ChlorophyteOre")
	_place(world, tool, deep + Vector3i.RIGHT, "Mud")
	_place(world, tool, deep + Vector3i.UP, "JungleGrass")
	_place(world, tool, deep + Vector3i.DOWN, "Dirt")
	_place(world, tool, deep + Vector3i.LEFT, "Stone")
	assert_bool(ms.HardmodeWorldUpdatesActive).is_false()
	assert_bool(ms.RunChlorophyteUpdateForTest(deep, 0, 0)).override_failure_message(
		"Chlorophyte must not grow before Hardmode").is_false()
	assert_str(_id_at(world, tool, deep + Vector3i.RIGHT)).is_equal("Mud")

	# Shallow Chlorophyte fails the depth half-plane even in Hardmode.
	var shallow := base + Vector3i(-6, 20, 6)
	_clear_box(tool, shallow, 2, 0, 2, 2)
	world.SetHardmodeForTest(true)
	world.SetVoxelForTest(shallow, "ChlorophyteOre")
	_place(world, tool, shallow + Vector3i.RIGHT, "Mud")
	assert_bool(ms.IsChlorophyteDepthAllowed(shallow)).is_false()
	assert_bool(ms.RunChlorophyteUpdateForTest(shallow, 0, 0)).override_failure_message(
		"Chlorophyte must not grow above the depth half-plane").is_false()
	assert_str(_id_at(world, tool, shallow + Vector3i.RIGHT)).is_equal("Mud")

	# genRand.Next(3) != 0 skips growth; only Mud/JungleGrass are valid targets.
	assert_bool(ms.HardmodeWorldUpdatesActive).is_true()
	assert_bool(ms.RunChlorophyteUpdateForTest(deep, 1, 0)).is_false()
	assert_str(_id_at(world, tool, deep + Vector3i.RIGHT)).is_equal("Mud")
	assert_bool(ms.RunChlorophyteUpdateForTest(deep, 0, 1)).is_false()
	assert_str(_id_at(world, tool, deep + Vector3i.LEFT)).is_equal("Stone")
	assert_bool(ms.RunChlorophyteUpdateForTest(deep, 0, 3)).is_false()
	assert_str(_id_at(world, tool, deep + Vector3i.DOWN)).is_equal("Dirt")

	# Growth converts adjacent Mud and JungleGrass into Chlorophyte Ore (Convert type 8).
	assert_bool(ms.RunChlorophyteUpdateForTest(deep, 0, 0)).is_true()
	assert_str(_id_at(world, tool, deep + Vector3i.RIGHT)).is_equal("ChlorophyteOre")
	assert_bool(ms.RunChlorophyteUpdateForTest(deep, 0, 2)).is_true()
	assert_str(_id_at(world, tool, deep + Vector3i.UP)).is_equal("ChlorophyteOre")
	assert_int(int(ms.TotalChlorophyteSpreads)).is_equal(2)
	# Deep source + two converted instances + shallow source (tracked but failed depth gate).
	assert_int(int(ms.TrackedChlorophyteCellCount)).is_equal(4)

	# ChlorophyteBrick (TileID 346) also seeds adjacent Mud.
	var brick_source := deep + Vector3i(0, 0, 2)
	_place(world, tool, brick_source, "ChlorophyteBrick")
	_place(world, tool, brick_source + Vector3i.RIGHT, "Mud")
	assert_bool(ms.RunChlorophyteUpdateForTest(brick_source, 0, 0)).is_true()
	assert_str(_id_at(world, tool, brick_source + Vector3i.RIGHT)).is_equal("ChlorophyteOre")

	# Hardmode JungleGrass 1/300 roll converts Mud within +/-10 into Chlorophyte Ore.
	# In 3D the vanilla worldSurface/rockLayer depth half-plane varies by (x, z),
	# so pick a cleared JungleGrass cell that actually passes the depth gate.
	var jg_source := deep + Vector3i(-2, 0, -2)
	for _step in range(40):
		if bool(ms.IsChlorophyteDepthAllowed(jg_source)):
			break
		jg_source += Vector3i(0, -4, 0)
	var seed_target := jg_source + Vector3i(2, 0, 0)
	var far_target := jg_source + Vector3i(11, 0, 0)
	tool.set_voxel(jg_source, 0)
	tool.set_voxel(seed_target, 0)
	tool.set_voxel(far_target, 0)
	assert_bool(ms.IsChlorophyteDepthAllowed(jg_source)).is_true()
	_place(world, tool, jg_source, "JungleGrass")
	_place(world, tool, seed_target, "Mud")
	assert_bool(ms.SeedChlorophyteFromJungleGrassForTest(jg_source, seed_target, false)).is_false()
	assert_str(_id_at(world, tool, seed_target)).is_equal("Mud")
	assert_bool(ms.SeedChlorophyteFromJungleGrassForTest(jg_source, seed_target, true)).is_true()
	assert_str(_id_at(world, tool, seed_target)).is_equal("ChlorophyteOre")
	_place(world, tool, far_target, "Mud")
	assert_bool(ms.SeedChlorophyteFromJungleGrassForTest(jg_source, far_target, true)).is_false()
	assert_str(_id_at(world, tool, far_target)).is_equal("Mud")

	# WorldGen.Convert type 9 purity cleanup single-tile mappings.
	var cleanup_origin := base + Vector3i(8, 18, 8)
	_clear_box(tool, cleanup_origin, 3, 0, 1, 3)
	var cleanup_cases := [
		["Grass", "JungleGrass"],
		["CorruptGrass", "JungleGrass"],
		["Dirt", "Mud"],
		["Ebonstone", "Stone"],
		["CrimsonSandstone", "Sandstone"],
	]
	for i in range(cleanup_cases.size()):
		var cell := cleanup_origin + Vector3i(i * 1, 0, 0)
		_place(world, tool, cell, str(cleanup_cases[i][0]))
		assert_bool(ms.ApplyChlorophyteCleanupForTest(cell)).override_failure_message(
			"Convert type 9 should convert " + str(cleanup_cases[i][0])).is_true()
		assert_str(_id_at(world, tool, cell)).is_equal(str(cleanup_cases[i][1]))
	var stone_cell := cleanup_origin + Vector3i(0, 1, 0)
	_place(world, tool, stone_cell, "Stone")
	assert_bool(ms.ApplyChlorophyteCleanupForTest(stone_cell)).is_false()
	assert_str(_id_at(world, tool, stone_cell)).is_equal("Stone")

	await Helper.dispose_world(self, world)
