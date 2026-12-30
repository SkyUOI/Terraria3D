extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# LIVINGWOOD-PICKAXE-MINING regression coverage:
# Vanilla TileID 191 LivingWood is a solid pickaxe-mined block (drops ItemID 9 Wood),
# not a Main.tileAxe tree trunk. Living Trees and Drunk dungeon entrance trees use it.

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


func _cell(world: Node, player: CharacterBody3D, tool, index: int, block_id: String) -> Vector3i:
	var base := Vector3i((player.global_position / 0.5).floor())
	var cell := base + Vector3i((index % 8) * 2 - 8, 14 + (index / 8) * 2, 3)
	while int(tool.get_voxel(cell)) != 0:
		cell.y += 2
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))
	return cell


func _id_at(world: Node, tool, cell: Vector3i) -> String:
	if int(tool.get_voxel(cell)) == 0:
		return "Air"
	return str(world.GetVoxelBlockId(cell))


func test_livingwood_block_metadata_is_distinct_from_tree_trunks() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var living_model := int(world.GetBlockModel("LivingWood"))
	var trunk_model := int(world.GetBlockModel("Trunk"))
	var wood_model := int(world.GetBlockModel("Wood"))
	assert_int(living_model).override_failure_message("LivingWood block missing").is_greater(0)
	assert_int(living_model).is_not_equal(trunk_model)
	assert_int(living_model).is_not_equal(wood_model)
	assert_str(str(world.GetBlockDropItemId("LivingWood"))).override_failure_message(
		"Vanilla LivingWood tile 191 must drop Wood (ItemID 9)").is_equal("Wood")
	assert_str(str(world.GetBlockDropItemId("Trunk"))).is_equal("Wood")
	assert_int(int(world.GetBlockFrameVariantModel("LivingWood", 1))).override_failure_message(
		"LivingWood branch/root frame alias missing").is_greater(0)
	assert_int(int(world.GetBlockFrameKind(int(world.GetBlockFrameVariantModel("LivingWood", 1))))).is_equal(1)
	await Helper.dispose_world(self, world)


func test_livingwood_is_pickaxe_mined_while_tree_trunks_stay_axe_only() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	player.ClearMainInventory()

	# LivingWood (tile 191) is a normal solid block: CopperPickaxe 35 damage x3 breaks it.
	var living := _cell(world, player, tool, 0, "LivingWood")
	assert_bool(player.HitVoxelWithTool(living, "CopperPickaxe")).is_false()
	assert_int(int(world.MiningSystem.GetBlockDamage(living))).is_equal(35)
	assert_str(_id_at(world, tool, living)).is_equal("LivingWood")
	assert_bool(player.HitVoxelWithTool(living, "CopperPickaxe")).is_false()
	assert_bool(player.HitVoxelWithTool(living, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit must break LivingWood").is_true()
	assert_str(_id_at(world, tool, living)).is_equal("Air")
	player.CollectAllWorldDropsForTest()
	assert_int(player.CountInventoryItem("Wood")).override_failure_message(
		"mined LivingWood must drop Wood").is_equal(1)

	# Axe cannot mine LivingWood (it is not a Main.tileAxe tree trunk).
	var living_axe := _cell(world, player, tool, 1, "LivingWood")
	assert_bool(player.HitVoxelWithTool(living_axe, "CopperAxe")).is_false()
	assert_str(_id_at(world, tool, living_axe)).is_equal("LivingWood")

	# Normal tree Trunk remains axe-only: pickaxe cannot mine it.
	var trunk := _cell(world, player, tool, 2, "Trunk")
	assert_bool(player.HitVoxelWithTool(trunk, "CopperPickaxe")).is_false()
	assert_str(_id_at(world, tool, trunk)).is_equal("Trunk")

	tool = null
	await Helper.dispose_world(self, world)
