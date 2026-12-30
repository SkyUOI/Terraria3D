class_name TestVanillaWorldDrops
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression coverage for vanilla 1.4.5.8 world drop parity:
# - Mining blocks, chopping trees, cutting plants/herbs, and BlockSwap spawn physical DroppedItems
#   at the broken tile's world center instead of inserting directly into Inventory.
# - Nearby identical stacks combine passively (WorldItem.TryCombiningIntoNearbyItems).
# - Magnetic pull moves items smoothly toward the player within EffectivePickupRadius and collects
#   on contact (CollectRadius), refusing to pull when inventory has no space.
# - Manual item throw (DropSelectedItem / DropCursorItem / T key) spawns a forward-thrown drop
#   with vanilla 100-tick (1.667s) grab delay.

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


func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node):
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame


func _drops(item_id: String) -> Array:
	var out := []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			out.append(node)
	return out


func _drop_total(item_id: String) -> int:
	var total := 0
	for node in _drops(item_id):
		total += int(node.Amount)
	return total


func test_mining_chopping_plants_and_blockswap_spawn_world_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(12, 10, 0)
	for x in range(-3, 12):
		for y in range(-2, 8):
			for z in range(-3, 4):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)
	await _clear_drops()

	# 1. Mining a Stone block spawns a StoneBlock DroppedItem at the voxel center, NOT directly in bag.
	var stone_cell := origin
	tool.set_voxel(stone_cell, int(world.GetBlockModel("Stone")))
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.SelectItemById("Picksaw")
	assert_bool(player.HitVoxelWithTool(stone_cell, "Picksaw")).is_true()
	assert_int(int(player.CountInventoryItem("StoneBlock"))).override_failure_message(
		"Mined block must drop in world, not teleport straight into inventory").is_equal(0)
	var stone_drops := _drops("StoneBlock")
	assert_int(stone_drops.size()).is_equal(1)
	var expected_stone: Vector3 = world.Terrain.to_global(Vector3(stone_cell) + Vector3.ONE * 0.5)
	assert_bool(stone_drops[0].global_position.distance_to(expected_stone) < 0.75).is_true()

	# 2. Chopping a 4-high tree spawns Wood drops along the trunk and nearby stacks merge.
	await _clear_drops()
	var tree_base := origin + Vector3i(4, 0, 0)
	var trunk_model := int(world.GetBlockModel("Trunk"))
	var leaf_model := int(world.GetBlockModel("Leaves"))
	for dy in range(4):
		tool.set_voxel(tree_base + Vector3i(0, dy, 0), trunk_model)
	tool.set_voxel(tree_base + Vector3i(1, 3, 0), leaf_model)
	player.ClearMainInventory()
	player.GiveItem("CopperAxe", 1)
	player.SelectItemById("CopperAxe")
	# Deterministic tree drop rolls: baseline 1 wood per trunk cell, no acorn/bonus.
	player.TreeBonusWoodRoll35ForTest = 34
	player.TreeBonusWoodRoll3ForTest = 1
	player.TreeAcornRollForTest = 1
	assert_bool(player.MineVoxelAt(tree_base, true)).is_true()
	assert_int(int(player.CountInventoryItem("Wood"))).override_failure_message(
		"Chopped tree wood must spawn as world drops, not directly in inventory").is_equal(0)
	assert_int(_drop_total("Wood")).is_equal(4)

	# Nearby identical drops combine passively via TryCombineNearby.
	var wood_nodes := _drops("Wood")
	assert_int(wood_nodes.size()).is_greater(1)
	for n in wood_nodes:
		n.freeze = true
		n.global_position = expected_stone
	for n in wood_nodes:
		if is_instance_valid(n) and not n.is_queued_for_deletion():
			n.TryCombineNearby()
	await get_tree().process_frame
	assert_int(_drops("Wood").size()).override_failure_message(
		"Co-located Wood drops should merge into a single stack").is_equal(1)
	assert_int(_drop_total("Wood")).is_equal(4)

	# 3. Cutting a blooming herb spawns world drops instead of adding straight to bag.
	await _clear_drops()
	var herb_cell := origin + Vector3i(7, 1, 0)
	tool.set_voxel(herb_cell + Vector3i.DOWN, int(world.GetBlockModel("Grass")))
	tool.set_voxel(herb_cell, int(world.GetBlockModel("DaybloomBlooming")))
	player.ClearMainInventory()
	player.GiveItem("CopperPickaxe", 1)
	player.SelectItemById("CopperPickaxe")
	assert_bool(player.HitVoxelWithTool(herb_cell, "CopperPickaxe")).is_true()
	assert_int(int(player.CountInventoryItem("Daybloom"))).is_equal(0)
	assert_int(_drop_total("Daybloom")).is_greater_equal(1)
	assert_int(_drop_total("DaybloomSeeds")).is_greater_equal(1)

	# 4. BlockSwap spawns the replaced tile as a world drop even when inventory is full.
	await _clear_drops()
	var swap_cell := origin + Vector3i(9, 0, 0)
	tool.set_voxel(swap_cell, int(world.GetBlockModel("Dirt")))
	player.ClearMainInventory()
	player.GiveItem("Picksaw", 1)
	player.GiveItem("StoneBlock", 2)
	for _i in range(48):
		player.GiveItem("WoodenSword", 1)
	player.SelectItemById("StoneBlock")
	assert_bool(player.ReplaceBlockAt(swap_cell)).override_failure_message(
		"BlockSwap should succeed even with a full inventory because old block drops in world").is_true()
	assert_str(str(world.GetVoxelBlockId(swap_cell))).is_equal("Stone")
	assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)
	assert_int(_drop_total("DirtBlock")).is_equal(1)

	await Helper.dispose_world(self, world)


func test_manual_throw_pickup_pull_and_full_inventory_guard() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	await _clear_drops()

	# 1. DropSelectedItem throws the active stack forward with vanilla 100-tick grab delay.
	player.ClearMainInventory()
	player.GiveItem("Torch", 12)
	player.SelectItemById("Torch")
	assert_bool(player.DropSelectedItem()).is_true()
	assert_int(int(player.CountInventoryItem("Torch"))).is_equal(0)
	var thrown := _drops("Torch")
	assert_int(thrown.size()).is_equal(1)
	var drop = thrown[0]
	assert_int(int(drop.Amount)).is_equal(12)
	assert_bool(absf(float(drop.PickupDelay) - (100.0 / 60.0)) < 0.01).override_failure_message(
		"Player-thrown item must use vanilla 100-tick grab delay").is_true()
	assert_bool(bool(drop.CanBePickedUp)).is_false()
	await get_tree().create_timer(0.3).timeout
	assert_bool(is_instance_valid(drop)).is_true()
	assert_bool(bool(drop.CanBePickedUp)).override_failure_message(
		"Thrown item must not be immediately re-picked before grab delay expires").is_false()

	# 2. DropCursorItem throws the cursor-held stack with grab delay.
	await _clear_drops()
	player.ClearMainInventory()
	player.SetCursorHeldForTest("DirtBlock", 7, 0)
	assert_bool(player.HasCursorHeldForTest()).is_true()
	var ui = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	assert_bool(ui.DropSelectedOrCursorItem()).is_true()
	assert_bool(player.HasCursorHeldForTest()).is_false()
	assert_int(_drop_total("DirtBlock")).is_equal(7)
	ui.SetPlayerInventoryOpen(false)

	# 3. Magnetic pull moves item smoothly into player within EffectivePickupRadius,
	#    but refuses to pull or collect when inventory is completely full.
	await _clear_drops()
	player.ClearMainInventory()
	var start_pos: Vector3 = player.global_position + Vector3(1.2, 0.5, 0.0)
	var magnet_drop = world.SpawnManager.SpawnDroppedItem("Gel", 5, start_pos)
	magnet_drop.freeze = true
	await get_tree().create_timer(0.6).timeout
	assert_bool(is_instance_valid(magnet_drop)).override_failure_message(
		"Item within EffectivePickupRadius should magnetically pull and be collected").is_false()
	assert_int(int(player.CountInventoryItem("Gel"))).is_equal(5)

	# Fill all 50 main slots with non-stackable WoodenSwords; new Gel drop must stay put.
	await _clear_drops()
	player.ClearMainInventory()
	for _i in range(50):
		player.GiveItem("WoodenSword", 1)
	var full_pos: Vector3 = player.global_position + Vector3(1.1, 0.5, 0.0)
	var blocked_drop = world.SpawnManager.SpawnDroppedItem("StoneBlock", 3, full_pos)
	blocked_drop.freeze = true
	await get_tree().create_timer(0.45).timeout
	assert_bool(is_instance_valid(blocked_drop)).override_failure_message(
		"Full inventory must not collect dropped items").is_true()
	assert_bool(blocked_drop.global_position.distance_to(full_pos) < 0.05).override_failure_message(
		"Full inventory must not magnetically pull dropped items").is_true()

	await Helper.dispose_world(self, world)
