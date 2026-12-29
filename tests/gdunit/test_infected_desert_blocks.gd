extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-INFECTED-DESERT-BLOCKS:
# Vanilla WorldGen.Convert:
#   Hallow (type 2): Sand->Pearlsand, HardenedSand->402 HallowHardenedSand, Sandstone->403 HallowSandstone
#   Corruption:     Sand->112 EbonsandBlock, HardenedSand->398 CorruptHardenedSand, Sandstone->400 CorruptSandstone
#   Crimson (4):    Sand->234 CrimsandBlock, HardenedSand->399 CrimsonHardenedSand, Sandstone->401 CrimsonSandstone
# Mining each converted block with a real pickaxe drops the matching item; Green Solution
# purifies all infected sand/hardened sand/sandstone back to Sand/HardenedSand/Sandstone.

var world: Node
var player: CharacterBody3D
var progress: Node

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	progress = world.get_node("WorldProgress")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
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

func _place_cell(tool, base: Vector3i, offset: Vector3i, block_id: String) -> Vector3i:
	var cell := base + offset
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))
	return cell

func _voxel(tool, cell: Vector3i) -> int:
	return int(tool.get_voxel(cell))

func _mine(cell: Vector3i, expected_model: int) -> bool:
	for _i in range(10):
		var tool = world.Terrain.get_voxel_tool()
		var current := int(tool.get_voxel(cell))
		tool = null
		if current == 0:
			return true
		if current != expected_model:
			return false
		if bool(player.HitVoxelWithTool(cell, "Picksaw")):
			var check = world.Terrain.get_voxel_tool()
			var after := int(check.get_voxel(cell))
			check = null
			if after == 0:
				return true
		await get_tree().physics_frame
	return false

func test_infected_desert_conversion_purification_and_mining_drops() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	assert_bool(player.SelectItemById("Picksaw")).is_true()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var tool = world.Terrain.get_voxel_tool()
	for _i in range(240):
		if tool.is_area_editable(AABB(Vector3i(base.x - 2, base.y - 1, base.z - 2), Vector3(5, 6, 5))):
			break
		await get_tree().physics_frame
	tool = null

	# Clear a clean air box in front of the player for the test cells.
	var clear = world.Terrain.get_voxel_tool()
	for x in range(base.x - 2, base.x + 3):
		for y in range(base.y, base.y + 5):
			for z in range(base.z - 2, base.z + 3):
				clear.set_voxel(Vector3i(x, y, z), 0)
	clear = null

	# 9 conversion cases: base block x mode -> expected infected block.
	var cases := [
		["Sand", "Hallow", "Pearlsand"],
		["HardenedSand", "Hallow", "HallowHardenedSand"],
		["Sandstone", "Hallow", "HallowSandstone"],
		["Sand", "Purple", "EbonsandBlock"],
		["HardenedSand", "Purple", "CorruptHardenedSand"],
		["Sandstone", "Purple", "CorruptSandstone"],
		["Sand", "Red", "CrimsandBlock"],
		["HardenedSand", "Red", "CrimsonHardenedSand"],
		["Sandstone", "Red", "CrimsonSandstone"],
	]
	var cells: Array = []
	var sorted_tool = world.Terrain.get_voxel_tool()
	for i in range(cases.size()):
		var entry: Array = cases[i]
		var offset := Vector3i(-2 + i % 3 * 2, 0 + (i / 3) * 2, -2)
		var cell := _place_cell(sorted_tool, base, offset, str(entry[0]))
		var converted: int = int(progress.ConvertArea(cell, 0, str(entry[1]), 1))
		var expected_model := int(world.GetBlockModel(str(entry[2])))
		assert_int(converted).override_failure_message(
			"%s %s should convert" % [entry[0], entry[1]]).is_equal(1)
		assert_int(_voxel(sorted_tool, cell)).override_failure_message(
			"%s %s expected %s" % [entry[0], entry[1], entry[2]]).is_equal(expected_model)
		cells.append([cell, expected_model, str(entry[2])])
	sorted_tool = null

	# Real Picksaw mining drops the exact infected desert items.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectItemById("Picksaw")
	for item in cells:
		var mined := await _mine(item[0], item[1])
		assert_bool(mined).override_failure_message("Picksaw failed to mine " + str(item[2])).is_true()
	player.CollectAllWorldDropsForTest()
	for item_name in ["PearlsandBlock", "HallowHardenedSand", "HallowSandstone",
			"EbonsandBlock", "CorruptHardenedSand", "CorruptSandstone",
			"CrimsandBlock", "CrimsonHardenedSand", "CrimsonSandstone"]:
		assert_int(int(player.CountInventoryItem(item_name))).override_failure_message(
			"Missing mined drop " + str(item_name)).is_equal(1)

	# Green Solution purifies all 8 infected blocks back to pure blocks.
	var purify_cases := [
		["EbonsandBlock", "Sand"], ["CrimsandBlock", "Sand"],
		["CorruptHardenedSand", "HardenedSand"], ["CrimsonHardenedSand", "HardenedSand"], ["HallowHardenedSand", "HardenedSand"],
		["CorruptSandstone", "Sandstone"], ["CrimsonSandstone", "Sandstone"], ["HallowSandstone", "Sandstone"],
	]
	var purify_tool = world.Terrain.get_voxel_tool()
	for i in range(purify_cases.size()):
		var entry: Array = purify_cases[i]
		var offset := Vector3i(-2 + i % 3 * 2, 4, -2 + 2 * (i / 3))
		var cell := _place_cell(purify_tool, base, offset, str(entry[0]))
		var purified: int = int(progress.ConvertArea(cell, 0, "Green", 1))
		var expected_model := int(world.GetBlockModel(str(entry[1])))
		assert_int(purified).override_failure_message(
			"Green should purify " + str(entry[0])).is_equal(1)
		assert_int(_voxel(purify_tool, cell)).override_failure_message(
			"%s should purify to %s" % [entry[0], entry[1]]).is_equal(expected_model)
	purify_tool = null

	await Helper.dispose_world(self, world)
