extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-TREE-WOOD-DROPS:
# Vanilla biome trunk chopping drops the matching biome wood while removing its foliage.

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


func _surface_cell(world: Node, x: int, z: int) -> Vector3i:
	var progress = world.get_node("WorldProgress")
	return Vector3i(x, int(progress.GetSurfaceHeightAt(x, z)), z)

func _ground_for_trunk(trunk_id: String) -> String:
	match trunk_id:
		"BorealTrunk":
			return "Snow"
		"MahoganyTrunk":
			return "JungleGrass"
		"PalmTrunk":
			return "Sand"
		"EbonwoodTrunk":
			return "CorruptGrass"
		"ShadewoodTrunk":
			return "CrimsonGrass"
		"AshTrunk":
			return "AshGrass"
		"PearlwoodTrunk":
			return "HallowedGrass"
		_:
			return "Grass"


func _place_test_tree(world: Node, base: Vector3i, trunk_id: String, leaf_id: String, height: int) -> Vector3i:
	var tool = world.Terrain.get_voxel_tool()
	var trunk_model := int(world.GetBlockModel(trunk_id))
	var leaf_model := int(world.GetBlockModel(leaf_id))
	assert_int(trunk_model).override_failure_message("Missing block model " + trunk_id).is_greater(0)
	assert_int(leaf_model).override_failure_message("Missing block model " + leaf_id).is_greater(0)
	var start := base + Vector3i(0, 1, 0)
	for dy in range(-1, height + 4):
		for dx in range(-2, 3):
			for dz in range(-2, 3):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)
	var ground_id := _ground_for_trunk(trunk_id)
	tool.set_voxel(base + Vector3i(0, -1, 0), int(world.GetBlockModel("Stone")))
	tool.set_voxel(base, int(world.GetBlockModel(ground_id)))
	for dy in range(0, height):
		tool.set_voxel(start + Vector3i(0, dy, 0), trunk_model)
	# Connect one canopy block to the top trunk cell.
	tool.set_voxel(start + Vector3i(0, height, 0), trunk_model)
	tool.set_voxel(start + Vector3i(1, height, 0), leaf_model)
	tool.set_voxel(start + Vector3i(-1, height, 0), leaf_model)
	return start


func test_biome_tree_trunks_drop_matching_wood_and_clear_foliage() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	player.SelectItemById("CopperAxe")
	# Deterministic KillTile_GetTreeDrops rolls: baseline 1 wood per cell, no bonus/acorn.
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 1
	player.TreeAcornRollForTest = 1

	var variants := [
		["Trunk", "Leaves", "Wood"],
		["BorealTrunk", "PineTreeBlock", "BorealWood"],
		["MahoganyTrunk", "Leaves", "RichMahogany"],
		["PalmTrunk", "Leaves", "PalmWood"],
		["EbonwoodTrunk", "Leaves", "Ebonwood"],
		["ShadewoodTrunk", "Leaves", "Shadewood"],
		["AshTrunk", "AshGrass", "AshWood"],
	]
	var index := 0
	for entry in variants:
		var trunk_id := str(entry[0])
		var leaf_id := str(entry[1])
		var wood_id := str(entry[2])
		var base := _surface_cell(world, 5 + index * 4, -5 - index * 3)
		var start := _place_test_tree(world, base, trunk_id, leaf_id, 4)
		var leaf_a := start + Vector3i(1, 4, 0)
		var leaf_b := start + Vector3i(-1, 4, 0)
		assert_int(int(tool.get_voxel(start))).override_failure_message(
			"Placed %s trunk missing" % trunk_id).is_equal(int(world.GetBlockModel(trunk_id)))
		assert_int(int(tool.get_voxel(leaf_a))).is_equal(int(world.GetBlockModel(leaf_id)))
		var before := int(player.CountInventoryItem(wood_id))
		# Non-axe interaction must not chop variant trunks.
		assert_bool(player.MineVoxelAt(start, false)).is_false()
		assert_int(int(tool.get_voxel(start))).is_equal(int(world.GetBlockModel(trunk_id)))
		assert_bool(player.MineVoxelAt(start, true)).override_failure_message(
			"Axe chop failed for %s" % trunk_id).is_true()
		player.CollectAllWorldDropsForTest()
		assert_int(int(player.CountInventoryItem(wood_id))).override_failure_message(
			"%s should drop %s x5" % [trunk_id, wood_id]).is_equal(before + 5)
		assert_int(int(tool.get_voxel(start))).override_failure_message(
			"%s trunk should be cleared" % trunk_id).is_equal(0)
		assert_int(int(tool.get_voxel(leaf_a))).override_failure_message(
			"%s foliage should be cleared" % leaf_id).is_equal(0)
		assert_int(int(tool.get_voxel(leaf_b))).is_equal(0)
		index += 1


func test_chopping_tree_removes_branch_frame_alias_cells() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var branch_model := int(world.GetBlockFrameVariantModel("Trunk", 1))
	assert_int(branch_model).override_failure_message(
		"TreeBranchOrRoot frame alias model missing").is_greater(0)
	var base := _surface_cell(world, 7, -9)
	var start := _place_test_tree(world, base, "Trunk", "Leaves", 4)
	var branch_cell := start + Vector3i(1, 2, 0)
	tool.set_voxel(branch_cell, branch_model)
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 1
	player.TreeAcornRollForTest = 1
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	assert_bool(player.SelectItemById("CopperAxe")).is_true()
	var before := int(player.CountInventoryItem("Wood"))
	assert_bool(player.MineVoxelAt(start, true)).override_failure_message(
		"chopping tree trunk with branch alias should succeed").is_true()
	assert_int(int(tool.get_voxel(branch_cell))).override_failure_message(
		"tree branch frame alias must be removed with its trunk instead of floating").is_equal(0)
	assert_int(int(tool.get_voxel(start))).is_equal(0)
	player.CollectAllWorldDropsForTest()
	assert_int(int(player.CountInventoryItem("Wood"))).override_failure_message(
		"5 trunk cells plus 1 branch cell should drop 6 Wood").is_equal(before + 6)
	await Helper.dispose_world(self, world)
