extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-HALLOWED-FLOWER-FRAME runtime coverage:
# - independent hallowedplants_flower model maps to block ID HallowedPlants
# - HallowedGrass growth selects base (frameX<108) or flower (frameX>=108) model
# - cutting flower model skips Lucky Clover and applies FlowerBoots 10000x to DropBait
# - base HallowedPlants keeps 1/1000 Lucky Clover and no FlowerBoots boost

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
	world.get_node("SpawnManager").set_physics_process(false)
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
	player.PlantSeedRollOverrideForTest = 1
	player.LuckyCloverRollOverrideForTest = 0
	player.VineCordageRollOverrideForTest = 1
	player.BaitWormRollOverrideForTest = 1
	player.BaitGrasshopperRollOverrideForTest = 1
	player.BaitCrawlerRollOverrideForTest = 1
	player.BaitAshCritterRollOverrideForTest = 1
	player.BaitGoldRollOverrideForTest = 1
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func _cut_model(player: CharacterBody3D, tool, cell: Vector3i, model: int) -> void:
	tool.set_voxel(cell, model)
	assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).is_true()

func _grow_hallowed_plant(progress: Node, world: Node, origin: Vector3i, flower_roll: int, expected_model: int) -> void:
	progress.HallowedPlantRollOverrideForTest = 0
	progress.HallowedPlantFlowerRollOverrideForTest = flower_roll
	var tool = world.Terrain.get_voxel_tool()
	for dx in range(-4, 5):
		for dy in range(-2, 4):
			for dz in range(-4, 5):
				tool.set_voxel(origin + Vector3i(dx, dy, dz), 0)
	tool.set_voxel(origin + Vector3i(-1, 0, 0), int(world.GetBlockModel("HallowedGrass")))
	tool.set_voxel(origin + Vector3i(0, 0, 0), int(world.GetBlockModel("Grass")))
	tool.set_voxel(origin + Vector3i(1, 0, 0), int(world.GetBlockModel("Grass")))
	tool.set_voxel(origin + Vector3i(2, 0, 0), int(world.GetBlockModel("Grass")))
	tool = null
	await get_tree().physics_frame
	var converted: int = int(progress.SpreadAround(origin + Vector3i(1, 0, 0), 2, 64, false))
	assert_int(converted).override_failure_message(
		"Hallowed spread should convert seeded grass for flower_roll=%d" % flower_roll).is_greater(0)
	assert_str(world.GetVoxelBlockId(origin + Vector3i(0, 1, 0))).is_equal("HallowedPlants")
	assert_int(world.GetVoxelModel(origin + Vector3i(0, 1, 0))).override_failure_message(
		"HallowedPlants growth model mismatch for flower_roll=%d" % flower_roll).is_equal(expected_model)

func test_hallowed_flower_frame_growth_models_drops_and_flower_boots() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base_model := int(world.GetBlockModel("HallowedPlants"))
	var flower_model := int(world.GetBlockModel("hallowedplants_flower"))
	assert_int(base_model).is_greater(0)
	assert_int(flower_model).override_failure_message(
		"hallowedplants_flower alias should resolve via world.GetBlockModel").is_greater(0)
	assert_int(flower_model).is_not_equal(base_model)

	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var progress: Node = world.get_node("WorldProgress")
	progress.ApplyHardmodeNow()
	progress.ProcessPendingVStrip(1000000)

	# Growth/spread selection: override 0 -> tile 73 frameX<108 base model;
	# override 1 -> tile 73 frameX>=108 independent flower model.
	var growth_origin := base + Vector3i(0, 48, 0)
	var cut := growth_origin + Vector3i(0, 1, 0)
	await _grow_hallowed_plant(progress, world, growth_origin, 0, base_model)
	player.ClearMainInventory()
	await _clear_drops()
	await _cut_model(player, tool, cut, base_model)
	assert_int(int(player.LastBaitLuckyCloverDenominatorForTest)).is_equal(1000)
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(200)
	assert_int(int(player.LastBaitGrasshopperDenominatorForTest)).is_equal(50)
	assert_int(player.CollectAllWorldDropsForTest()).is_greater(0)
	assert_int(player.CountInventoryItem("LuckyClover")).override_failure_message(
		"base HallowedPlants must drop LuckyClover at Next(1000)==0").is_equal(1)

	await _grow_hallowed_plant(progress, world, growth_origin, 1, flower_model)
	progress.HallowedPlantRollOverrideForTest = -1
	progress.HallowedPlantFlowerRollOverrideForTest = -1

	# Cutting frameX>=108 flower model skips Lucky Clover; without FlowerBoots the
	# Worm/Grasshopper denominators stay 200/50.
	player.ClearMainInventory()
	await _clear_drops()
	await _cut_model(player, tool, cut, flower_model)
	assert_int(int(player.LastBaitLuckyCloverDenominatorForTest)).is_equal(0)
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(200)
	assert_int(int(player.LastBaitGrasshopperDenominatorForTest)).is_equal(50)
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("LuckyClover")).override_failure_message(
		"HallowedPlants flower frameX>=108 must not drop LuckyClover").is_equal(0)

	# FlowerBoots multiplies flower-frame DropBait Worm/Grasshopper probabilities 10000x.
	player.ClearMainInventory()
	player.GiveItem("FlowerBoots", 1)
	assert_bool(player.EquipAccessory("FlowerBoots")).is_true()
	await _clear_drops()
	await _cut_model(player, tool, cut, flower_model)
	assert_int(int(player.LastBaitLuckyCloverDenominatorForTest)).is_equal(0)
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(2_000_000)
	assert_int(int(player.LastBaitGrasshopperDenominatorForTest)).is_equal(500_000)
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("LuckyClover")).is_equal(0)

	# Base HallowedPlants keeps frameX<108 denominators even with FlowerBoots equipped.
	await _clear_drops()
	await _cut_model(player, tool, cut, base_model)
	assert_int(int(player.LastBaitLuckyCloverDenominatorForTest)).is_equal(1000)
	assert_int(int(player.LastBaitWormDenominatorForTest)).is_equal(200)
	assert_int(int(player.LastBaitGrasshopperDenominatorForTest)).is_equal(50)
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("LuckyClover")).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
