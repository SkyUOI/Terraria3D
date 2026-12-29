extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# ITEM-STUB-ORE-GEM-SOURCES mining-path regression:
# real Player.HitVoxelWithTool against generated-equivalent voxel ore/gemstone cells
# drops the vanilla item for Tin/Lead/Tungsten/Platinum, Hellstone and all 7 gems.

const MINING_DROPS := {
	"TinOre": "TinOre",
	"LeadOre": "LeadOre",
	"TungstenOre": "TungstenOre",
	"PlatinumOre": "PlatinumOre",
	"Hellstone": "HellstoneOre",
	"Amethyst": "AmethystStoneBlock",
	"Topaz": "TopazStoneBlock",
	"Sapphire": "SapphireStoneBlock",
	"Emerald": "EmeraldStoneBlock",
	"Diamond": "DiamondStoneBlock",
	"Amber": "AmberStoneBlock",
}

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

func test_generated_ore_and_gem_blocks_mine_to_vanilla_items() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var terrain: VoxelTerrain = world.Terrain
	var tool: VoxelTool = terrain.get_voxel_tool()
	var base := Vector3i(terrain.to_local(player.global_position).floor()) + Vector3i(0, 12, -8)
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(-2, 20):
		for z in range(-3, 4):
			tool.set_voxel(Vector3i(base.x + x, base.y - 1, base.z + z), stone)
			tool.set_voxel(Vector3i(base.x + x, base.y, base.z + z), 0)
			tool.set_voxel(Vector3i(base.x + x, base.y + 1, base.z + z), 0)
	await get_tree().process_frame

	var idx := 0
	for item_id in MINING_DROPS:
		var block_id := str(MINING_DROPS[item_id])
		var cell := base + Vector3i(idx, 0, 0)
		idx += 1
		var model := int(world.GetBlockModel(block_id))
		assert_int(model).override_failure_message("Missing voxel model for " + block_id).is_greater(0)
		tool.set_voxel(cell, model)
		var block_before := str(world.GetVoxelBlockId(cell))
		assert_str(block_before).override_failure_message(
			"Expected %s voxel for item %s, got %s" % [block_id, item_id, block_before]).is_equal(block_id)
		var drop_before := str(world.GetBlockDropItemId(block_id))
		assert_str(drop_before).override_failure_message(
			"Drop mapping wrong for %s: got %s, expected %s" % [block_id, drop_before, item_id]).is_equal(item_id)

		player.ClearMainInventory()
		player.GiveItem("Picksaw", 1)
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).override_failure_message(
			"Picksaw should mine " + block_id).is_true()
		assert_int(int(world.GetVoxelModel(cell))).override_failure_message(
			block_id + " should be removed after mining").is_equal(0)
		player.CollectAllWorldDropsForTest()
		assert_int(int(player.CountInventoryItem(item_id))).override_failure_message(
			"Mining %s should yield 1 %s" % [block_id, item_id]).is_equal(1)

	# Gemstone block items still place their own block, then mine back to their gem.
	for block_id in ["AmethystStoneBlock", "TopazStoneBlock", "SapphireStoneBlock",
			"EmeraldStoneBlock", "RubyStoneBlock", "DiamondStoneBlock", "AmberStoneBlock"]:
		var cell := base + Vector3i(idx, 0, 0)
		idx += 1
		player.ClearMainInventory()
		player.GiveItem(block_id, 1)
		assert_bool(player.SelectItemById(block_id)).override_failure_message(
			"Could not select " + block_id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"Could not place " + block_id).is_true()
		assert_str(str(world.GetVoxelBlockId(cell))).is_equal(block_id)
		player.GiveItem("Picksaw", 1)
		assert_bool(player.HitVoxelWithTool(cell, "Picksaw")).is_true()
		player.CollectAllWorldDropsForTest()
		var expected_gem := str(block_id).replace("StoneBlock", "")
		assert_int(int(player.CountInventoryItem(expected_gem))).override_failure_message(
			"Mining placed %s should return %s" % [block_id, expected_gem]).is_equal(1)

	await Helper.dispose_world(self, world)
