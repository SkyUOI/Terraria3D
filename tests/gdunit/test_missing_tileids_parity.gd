extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const STATE_PATH := "user://Worlds/Test/world_state.json"

# TASK-0029 runtime for vanilla mining/world TileIDs 477 GolfGrass, 492 GolfGrassHallowed,
# 661 CorruptJungleGrass, 662 CrimsonJungleGrass, 69 JungleThorns and 655 PlanteraThorns:
# - pick-kill transforms and support cascade into Dirt/Mud
# - cutout thorns cut with no item drop
# - exact Convert 0..7 runtime paths and shape preservation
# - Chlorophyte cleanup type-9 mapping (477/492/661/662 -> JungleGrass, thorns untouched)

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path(STATE_PATH)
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
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	world.MossSystem.SimulationEnabled = false
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))

func test_missing_tileids_runtime_support_cut_transforms_convert_and_cleanup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ms = world.MossSystem
	var progress = world.get_node("WorldProgress")
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-10, 14, 8)
	for x in range(origin.x - 6, origin.x + 7):
		for y in range(origin.y - 1, origin.y + 6):
			for z in range(origin.z - 3, origin.z + 4):
				tool.set_voxel(Vector3i(x, y, z), 0)

	# Registration and TileID mapping for the six new blocks.
	var expected_tiles := {
		"GolfGrass": 477, "GolfGrassHallowed": 492,
		"CorruptJungleGrass": 661, "CrimsonJungleGrass": 662,
		"JungleThorns": 69, "PlanteraThorns": 655,
	}
	for block_id in expected_tiles.keys():
		var model := int(world.GetBlockModel(str(block_id)))
		assert_int(model).override_failure_message("Missing model for " + str(block_id)).is_greater(0)
		assert_int(int(ms.TileIdForBlockForTest(str(block_id)))).override_failure_message(
			"Wrong TileID for " + str(block_id)).is_equal(int(expected_tiles[block_id]))
		assert_str(str(ms.BlockIdForModelForTest(model))).is_equal(str(block_id))
	assert_str(str(world.GetBlockDropItemId("GolfGrass"))).is_equal("DirtBlock")
	assert_str(str(world.GetBlockDropItemId("GolfGrassHallowed"))).is_equal("DirtBlock")
	assert_str(str(world.GetBlockDropItemId("CorruptJungleGrass"))).is_equal("MudBlock")
	assert_str(str(world.GetBlockDropItemId("CrimsonJungleGrass"))).is_equal("MudBlock")
	assert_str(str(world.GetBlockDropItemId("JungleThorns"))).is_equal("")
	assert_str(str(world.GetBlockDropItemId("PlanteraThorns"))).is_equal("")

	# Pick transform + support cascade: GolfGrass -> Dirt removes its TallGrass; evil jungle
	# grass -> Mud removes CorruptPlants.
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectHotbarSlot(0)
	var golf_ground := origin + Vector3i(0, 0, 0)
	world.SetVoxelForTest(golf_ground, "GolfGrass")
	world.SetVoxelForTest(golf_ground + Vector3i.UP, "TallGrass")
	assert_bool(player.HitVoxelWithTool(golf_ground, "Picksaw")).is_false()
	assert_str(_id_at(world, tool, golf_ground)).is_equal("Dirt")
	assert_str(_id_at(world, tool, golf_ground + Vector3i.UP)).is_equal("Air")

	var evil_ground := origin + Vector3i(2, 0, 0)
	world.SetVoxelForTest(evil_ground, "CorruptJungleGrass")
	world.SetVoxelForTest(evil_ground + Vector3i.UP, "CorruptPlants")
	assert_bool(player.HitVoxelWithTool(evil_ground, "Picksaw")).is_false()
	assert_str(_id_at(world, tool, evil_ground)).is_equal("Mud")
	assert_str(_id_at(world, tool, evil_ground + Vector3i.UP)).is_equal("Air")

	# Cutout thorns break in one cut with no item drop.
	for entry in [["JungleThorns", Vector3i(4, 0, 0)], ["PlanteraThorns", Vector3i(4, 0, 2)]]:
		var thorn_id := str(entry[0])
		var thorn_offset: Vector3i = entry[1]
		var thorn_cell := origin + thorn_offset
		world.SetVoxelForTest(thorn_cell, thorn_id)
		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		player.SelectHotbarSlot(0)
		assert_bool(player.HitVoxelWithTool(thorn_cell, "Picksaw")).override_failure_message(
			"Thorn cut failed for " + thorn_id).is_true()
		assert_str(_id_at(world, tool, thorn_cell)).is_equal("Air")
		assert_int(int(player.CountInventoryItem(thorn_id))).is_equal(0)
		assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)

	# Runtime ConvertArea paths for new tile IDs.
	var center := origin + Vector3i(0, 2, 2)
	world.SetVoxelForTest(center, "GolfGrassHallowed")
	assert_int(int(progress.ConvertArea(center, 0, "GreenSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("GolfGrass")
	# Shape-preserving mow/convert: sloped GolfGrass -> sloped GolfGrassHallowed.
	var sloped_golf := int(world.GetBlockModel("GolfGrass", 2))
	var sloped_hallow_golf := int(world.GetBlockModel("GolfGrassHallowed", 2))
	tool.set_voxel(center, sloped_golf)
	assert_int(int(progress.ConvertArea(center, 0, "BlueSolution", 1))).is_equal(1)
	assert_int(int(tool.get_voxel(center))).is_equal(sloped_hallow_golf)

	world.SetVoxelForTest(center, "CorruptJungleGrass")
	assert_int(int(progress.ConvertArea(center, 0, "BlueSolution", 1))).is_equal(0)
	assert_str(_id_at(world, tool, center)).is_equal("CorruptJungleGrass")
	assert_int(int(progress.ConvertArea(center, 0, "RedSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("CrimsonJungleGrass")

	world.SetVoxelForTest(center, "JungleThorns")
	assert_int(int(progress.ConvertArea(center, 0, "DirtSolution", 1))).is_equal(0)
	assert_str(_id_at(world, tool, center)).is_equal("JungleThorns")
	assert_int(int(progress.ConvertArea(center, 0, "BlueSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("Air")
	world.SetVoxelForTest(center, "PlanteraThorns")
	assert_int(int(progress.ConvertArea(center, 0, "DirtSolution", 1))).is_equal(1)
	assert_str(_id_at(world, tool, center)).is_equal("Air")

	# Convert type 9 Chlorophyte cleanup: 477/492/661/662 -> JungleGrass; 69/655 untouched.
	for block_id in ["GolfGrass", "GolfGrassHallowed", "CorruptJungleGrass", "CrimsonJungleGrass"]:
		var cleanup_cell := origin + Vector3i(2, 2, 0)
		world.SetVoxelForTest(cleanup_cell, str(block_id))
		assert_bool(ms.ApplyChlorophyteCleanupForTest(cleanup_cell)).override_failure_message(
			"Convert type 9 must convert " + str(block_id)).is_true()
		assert_str(_id_at(world, tool, cleanup_cell)).is_equal("JungleGrass")
	for block_id in ["JungleThorns", "PlanteraThorns"]:
		var cleanup_cell := origin + Vector3i(3, 2, 0)
		world.SetVoxelForTest(cleanup_cell, str(block_id))
		assert_bool(ms.ApplyChlorophyteCleanupForTest(cleanup_cell)).override_failure_message(
			"Convert type 9 must leave " + str(block_id) + " untouched").is_false()
		assert_str(_id_at(world, tool, cleanup_cell)).is_equal(str(block_id))

	await Helper.dispose_world(self, world)
