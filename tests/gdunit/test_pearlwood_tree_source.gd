extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-PEARLWOOD-HALLOW-TREE-SOURCE:
# PearlwoodTrunk is a real tree trunk block (drop Pearlwood 621). Hardmode Hallow spread
# converts a normal Trunk tree standing on converted HallowedGrass into PearlwoodTrunk;
# Blue Solution does the same and Purify restores Trunk. Chopping with an axe drops Pearlwood.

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
	player.TreeShakeRollOverrideForTest = 2147483647
	player.TreeShakeGoldCritterRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, world.get_node("WorldProgress")]

func _id_at(progress: Node, tool, cell: Vector3i) -> String:
	return str(progress.GetBlockIdForModel(int(tool.get_voxel(cell))))

func _find_air_column(world: Node, player: CharacterBody3D, dx: int, dz: int) -> Vector3i:
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(dx, 0, dz)
	for dy in range(4, 28):
		var c := base + Vector3i(0, dy, 0)
		if world.GetVoxelModel(c) == 0 and world.GetVoxelModel(c + Vector3i(0, 6, 0)) == 0:
			return c
	return base + Vector3i(0, 18, 0)

func _build_tree(world: Node, tool, ground: Vector3i, trunk_height := 4) -> void:
	tool.set_voxel(ground + Vector3i(0, -1, 0), world.GetBlockModel("Dirt"))
	tool.set_voxel(ground, world.GetBlockModel("Grass"))
	for i in range(1, trunk_height + 1):
		tool.set_voxel(ground + Vector3i(0, i, 0), world.GetBlockModel("Trunk"))
	if world.GetBlockModel("Leaves") > 0:
		tool.set_voxel(ground + Vector3i(0, trunk_height + 1, 0), world.GetBlockModel("Leaves"))

func test_hallow_spread_and_blue_solution_convert_tree_to_pearlwood() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress: Node = holder[2]
	var tool = world.Terrain.get_voxel_tool()

	var pearl_model: int = world.GetBlockModel("PearlwoodTrunk")
	assert_int(pearl_model).override_failure_message("PearlwoodTrunk block missing").is_greater(0)
	assert_str(str(world.GetBlockDropItemId("PearlwoodTrunk"))).override_failure_message(
		"PearlwoodTrunk must drop Pearlwood").is_equal("Pearlwood")

	# Enable hardmode so Hashmode spread routines can run, then freeze automatic ticks.
	progress.ApplyHardmodeNow()
	progress.set_process(false)
	assert_bool(bool(progress.PlanHardmodeActive)).is_true()

	# 1. Hardmode Hallow spread over a grass block under a normal Trunk tree.
	var spread_ground := _find_air_column(world, player, -7, 5)
	_build_tree(world, tool, spread_ground)
	# Clear around and place a HallowedGrass source adjacent to the tree's grass.
	for cx in range(-2, 3):
		for cy in range(-1, 8):
			for cz in range(-2, 3):
				if cx == 0 and cz == 0 and cy >= -1 and cy <= 4:
					continue
				tool.set_voxel(spread_ground + Vector3i(cx, cy, cz), 0)
	tool.set_voxel(spread_ground + Vector3i(1, 0, 0), world.GetBlockModel("HallowedGrass"))
	tool.set_voxel(spread_ground + Vector3i(1, -1, 0), world.GetBlockModel("Dirt"))
	await get_tree().process_frame

	assert_str(_id_at(progress, tool, spread_ground)).is_equal("Grass")
	assert_str(_id_at(progress, tool, spread_ground + Vector3i(0, 1, 0))).is_equal("Trunk")
	var converted: int = progress.SpreadAroundCells(spread_ground, 1, 64)
	assert_int(converted).override_failure_message(
		"HallowedGrass source should spread to adjacent Grass").is_greater(0)
	assert_str(_id_at(progress, tool, spread_ground)).override_failure_message(
		"Adjacent grass should become HallowedGrass").is_equal("HallowedGrass")
	for i in range(1, 5):
		assert_str(_id_at(progress, tool, spread_ground + Vector3i(0, i, 0))).override_failure_message(
			"Trunk block %d must convert to PearlwoodTrunk on Hallow spread" % i).is_equal("PearlwoodTrunk")

	# 2. Chopping the Pearlwood tree with an axe drops Pearlwood, not Wood.
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	player.SelectItemById("CopperAxe")
	# Copper Axe (axe 7) deals int(7 * 1.2) = 8 per hit; vanilla requires 13 hits (104 >= 100).
	var pearl_trunk := spread_ground + Vector3i(0, 1, 0)
	for _i in range(12):
		assert_bool(player.HitVoxelWithTool(pearl_trunk, "CopperAxe")).override_failure_message(
			"Copper Axe should crack PearlwoodTrunk before hit 13").is_false()
	var chopped: bool = player.HitVoxelWithTool(pearl_trunk, "CopperAxe")
	assert_bool(chopped).override_failure_message("13th Copper Axe hit should chop PearlwoodTrunk").is_true()
	player.CollectAllWorldDropsForTest()
	var dropped_pearl: int = int(player.CountInventoryItem("Pearlwood"))
	var dropped_wood: int = int(player.CountInventoryItem("Wood"))
	assert_int(dropped_pearl).override_failure_message(
		"Chopping PearlwoodTrunk must drop Pearlwood").is_greater(0)
	assert_int(dropped_wood).override_failure_message(
		"Pearlwood tree must not drop normal Wood").is_equal(0)

	# 3. Blue Solution ConvertArea maps a fresh normal tree to Pearlwood; Purify restores Trunk.
	var blue_ground := _find_air_column(world, player, 6, -5)
	_build_tree(world, tool, blue_ground)
	for cx in range(-2, 3):
		for cy in range(0, 6):
			for cz in range(-2, 3):
				if cx == 0 and cz == 0 and cy >= -1 and cy <= 4:
					continue
				tool.set_voxel(blue_ground + Vector3i(cx, cy, cz), 0)
	tool.set_voxel(blue_ground + Vector3i(0, -1, 0), world.GetBlockModel("Dirt"))
	await get_tree().process_frame
	var blue_area_center := blue_ground + Vector3i(0, 2, 0)
	var converted_area: int = progress.ConvertArea(blue_area_center, 2, "Blue", 128)
	assert_int(converted_area).override_failure_message(
		"Blue Solution should convert terrain and tree").is_greater(0)
	assert_str(_id_at(progress, tool, blue_ground)).is_equal("HallowedGrass")
	for i in range(1, 5):
		assert_str(_id_at(progress, tool, blue_ground + Vector3i(0, i, 0))).override_failure_message(
			"Blue Solution should turn trunk %d into PearlwoodTrunk" % i).is_equal("PearlwoodTrunk")

	progress.ConvertArea(blue_area_center, 2, "Purify", 128)
	assert_str(_id_at(progress, tool, blue_ground)).override_failure_message(
		"Green Solution should purify HallowedGrass back to Grass").is_equal("Grass")
	for i in range(1, 5):
		assert_str(_id_at(progress, tool, blue_ground + Vector3i(0, i, 0))).override_failure_message(
			"Purify should restore PearlwoodTrunk %d to Trunk" % i).is_equal("Trunk")

	await Helper.dispose_world(self, world)
