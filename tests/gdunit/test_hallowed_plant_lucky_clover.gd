extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for ITEM-STUB-LUCKY-CLOVER-HALLOWED-PLANTS:
# - HallowedPlants (tile 73 frameX<108) cutout block: breaking drops LuckyClover 5574
#   at Next(1000)==0, Seed at Next(2)==0 with Blowpipe/Blowgun, and Sickle Hay 2..4.
# - LuckyClover shimmers to WiltedClover 5575 (covered by C# ShimmerTransforms test).
# - Hardmode Hallow spread converts Grass into HallowedGrass and can grow HallowedPlants.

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
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _place_plant(world: Node, cell: Vector3i) -> void:
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(cell, world.GetBlockModel("HallowedPlants"))
	tool = null

func test_hallowed_plants_drop_lucky_clover_seed_and_sickle_hay() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(8, 12, 8)

	# Lucky Clover: Next(1000)==0 drops 5574; other rolls drop nothing.
	player.ClearMainInventory()
	player.PlantSeedRollOverrideForTest = 1
	player.SickleHayRollOverrideForTest = -1
	player.LuckyCloverRollOverrideForTest = 0
	_place_plant(world, cell)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("LuckyClover")).override_failure_message(
		"HallowedPlants Next(1000)==0 should drop LuckyClover").is_equal(1)
	assert_int(player.CountInventoryItem("WiltedClover")).is_equal(0)
	assert_int(player.CountInventoryItem("Seed")).is_equal(0)

	player.ClearMainInventory()
	_place_plant(world, cell)
	player.LuckyCloverRollOverrideForTest = 1
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("LuckyClover")).override_failure_message(
		"HallowedPlants Next(1000)!=0 must not drop LuckyClover").is_equal(0)

	# Seed: Next(2)==0 with Blowpipe/Blowgun; no seed without either.
	player.ClearMainInventory()
	player.GiveItem("Blowpipe", 1)
	player.PlantSeedRollOverrideForTest = 0
	player.LuckyCloverRollOverrideForTest = 1
	_place_plant(world, cell)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Seed")).override_failure_message(
		"HallowedPlants with Blowpipe + Next(2)==0 should drop Seed").is_equal(1)

	player.ClearMainInventory()
	player.PlantSeedRollOverrideForTest = 0
	_place_plant(world, cell)
	assert_bool(player.HitVoxelWithTool(cell, "CopperAxe")).is_true()
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Seed")).override_failure_message(
		"HallowedPlants without Blowpipe/Blowgun must not drop Seed").is_equal(0)

	# Sickle: tile 73 yields Hay Next(2,5) = 2, 3 or 4 (not the 1..2 tile-3 branch).
	for roll in [0, 1, 2]:
		player.ClearMainInventory()
		player.GiveItem("Sickle", 1)
		assert_bool(player.SelectItemById("Sickle")).is_true()
		player.PlantSeedRollOverrideForTest = 1
		player.LuckyCloverRollOverrideForTest = 1
		player.SickleHayRollOverrideForTest = roll
		_place_plant(world, cell)
		assert_bool(player.HitVoxelWithTool(cell, "Sickle")).is_true()
		player.CollectAllWorldDropsForTest()
		assert_int(player.CountInventoryItem("Hay")).override_failure_message(
			"HallowedPlants Sickle roll %d should yield %d Hay" % [roll, 2 + roll]).is_equal(2 + roll)
	player.SickleHayRollOverrideForTest = -1
	player.PlantSeedRollOverrideForTest = -1
	player.LuckyCloverRollOverrideForTest = -1
	await Helper.dispose_world(self, world)

func test_hallow_spread_grows_hallowed_plants_on_converted_grass() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var progress: Node = world.get_node("WorldProgress")
	progress.ApplyHardmodeNow()
	progress.ProcessPendingVStrip(1000000)
	progress.HallowedPlantRollOverrideForTest = 0

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(0, 48, 0)
	var tool = world.Terrain.get_voxel_tool()
	for dx in range(-4, 5):
		for dy in range(-2, 4):
			for dz in range(-4, 5):
				tool.set_voxel(base + Vector3i(dx, dy, dz), 0)
	tool.set_voxel(base + Vector3i(-1, 0, 0), world.GetBlockModel("HallowedGrass"))
	tool.set_voxel(base + Vector3i(0, 0, 0), world.GetBlockModel("Grass"))
	tool.set_voxel(base + Vector3i(1, 0, 0), world.GetBlockModel("Grass"))
	tool.set_voxel(base + Vector3i(2, 0, 0), world.GetBlockModel("Grass"))
	tool = null
	await get_tree().physics_frame

	var converted: int = int(progress.SpreadAround(base + Vector3i(1, 0, 0), 2, 64, false))
	assert_int(converted).override_failure_message("Hallow spread should convert the seeded Grass row").is_greater(0)
	assert_str(world.GetVoxelBlockId(base + Vector3i(0, 0, 0))).is_equal("HallowedGrass")
	assert_str(world.GetVoxelBlockId(base + Vector3i(1, 0, 0))).is_equal("HallowedGrass")
	assert_str(world.GetVoxelBlockId(base + Vector3i(2, 0, 0))).is_equal("HallowedGrass")
	assert_str(world.GetVoxelBlockId(base + Vector3i(0, 1, 0))).override_failure_message(
		"Converted surface HallowedGrass should grow HallowedPlants").is_equal("HallowedPlants")
	progress.HallowedPlantRollOverrideForTest = -1
	await Helper.dispose_world(self, world)
