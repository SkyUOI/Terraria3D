extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-CHEST-DAMAGE runtime coverage:
# Placed chests/dressers/fake chests use vanilla 100-point pickaxe accumulation
# (CopperPickaxe 35 -> 35/70/105 in 3 hits; Picksaw 210 one-hit), occupied storage
# chests survive at 100 with damage cleared, and support loss clears stale state.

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
	return [world, player]

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _prepare_chest_stage(world: Node, tool, anchor: Vector3i) -> void:
	var stone: int = int(world.GetBlockModel("Stone"))
	for x in range(2):
		for z in range(2):
			for y in range(0, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), stone)

func _chest_at(world: Node, anchor: Vector3i, key: String) -> Node:
	for group in ["storage_chests", "trapped_chests"]:
		for node in get_tree().get_nodes_in_group(group):
			if is_instance_valid(node) and not node.is_queued_for_deletion() \
					and node.get_parent() == world and node.VoxelPos == anchor \
					and str(node.ChestKey) == key:
				return node
	return null

func _place_chest(world: Node, player: CharacterBody3D, anchor: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(anchor):
		return null
	return _chest_at(world, anchor, item_id)

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_chest_pickaxe_accumulation_occupied_survival_and_state_cleanup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var mining = world.MiningSystem
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, anchor, 4, -3, 6, 4)
	_prepare_chest_stage(world, tool, anchor)
	await _clear_drops()

	# 1. IceChest (tile 21): CopperPickaxe 35 -> 35/70/105, break on third hit.
	var chest := _place_chest(world, player, anchor, "IceChest")
	assert_object(chest).override_failure_message("IceChest should place").is_not_null()
	if chest == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(chest.CountItem("Wood")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetFurnitureDamage(anchor, "IceChest"))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(anchor, "IceChest"))).is_equal(59)
	assert_bool(not chest.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("IceChest")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
	assert_int(int(mining.GetFurnitureDamage(anchor, "IceChest"))).is_equal(70)
	assert_bool(not chest.is_queued_for_deletion()).is_true()
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should break IceChest").is_true()
	assert_bool(chest.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, "IceChest"))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total("IceChest")).is_equal(1)

	# 2. Picksaw 210 removes a chest in one hit.
	await _clear_drops()
	await get_tree().process_frame
	var fast := _place_chest(world, player, anchor, "IceChest")
	assert_object(fast).is_not_null()
	if fast != null:
		assert_bool(player.HitVoxelWithTool(anchor, "Picksaw")).is_true()
		assert_bool(fast.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("IceChest")).is_equal(1)

	# 3. Occupied storage chest survives at 100 damage (CheckTileBreakability2)
	# and the accumulated hit state is cleared on the breaking strike.
	await _clear_drops()
	await get_tree().process_frame
	var occupied := _place_chest(world, player, anchor, "IceChest")
	assert_object(occupied).is_not_null()
	if occupied != null:
		assert_int(int(occupied.AddItem("Wood", 1, 0))).is_equal(0)
		assert_bool(player.HitVoxelWithTool(anchor, "Picksaw")).override_failure_message(
			"occupied chest must survive an over-100 hit").is_false()
		assert_bool(not occupied.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "IceChest"))).is_equal(0)
		assert_int(_drop_total("IceChest")).is_equal(0)
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
			assert_bool(not occupied.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).override_failure_message(
			"occupied chest must survive accumulated 100 damage").is_false()
		assert_bool(not occupied.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "IceChest"))).is_equal(0)
		assert_int(_drop_total("IceChest")).is_equal(0)
		occupied.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# 4. Fake_Chest (trapped chest tile): CopperPickaxe 35 x 3 breaks and drops it.
	await _clear_drops()
	_prepare_chest_stage(world, tool, anchor)
	var fake := _place_chest(world, player, anchor, "Fake_Chest")
	assert_object(fake).override_failure_message("Fake_Chest should place").is_not_null()
	if fake != null:
		assert_bool(bool(fake.IsTrappedChest)).is_true()
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
			assert_bool(not fake.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).override_failure_message(
			"third CopperPickaxe hit should break Fake_Chest").is_true()
		assert_bool(fake.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("Fake_Chest")).is_equal(1)

	# 5. Support loss drops the fake chest and clears stale accumulated damage.
	await _clear_drops()
	await get_tree().process_frame
	_prepare_chest_stage(world, tool, anchor)
	var supported := _place_chest(world, player, anchor, "Fake_Chest")
	assert_object(supported).is_not_null()
	if supported != null:
		assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
		assert_int(int(mining.GetFurnitureDamage(anchor, "Fake_Chest"))).is_equal(35)
		assert_bool(player.HitVoxelWithTool(anchor + Vector3i(1, -1, 0), "Picksaw")).override_failure_message(
			"Picksaw should mine the fake chest support block").is_true()
		assert_bool(supported.is_queued_for_deletion()).override_failure_message(
			"support loss should remove the fake chest").is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "Fake_Chest"))).override_failure_message(
			"support loss should clear stale chest damage").is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total("Fake_Chest")).is_equal(1)
		await _clear_drops()
		tool.set_voxel(anchor + Vector3i(1, -1, 0), stone)
		var fresh := _place_chest(world, player, anchor, "Fake_Chest")
		assert_object(fresh).override_failure_message("fresh fake chest should place after restoring support").is_not_null()
		if fresh != null:
			assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
			assert_int(int(mining.GetFurnitureDamage(anchor, "Fake_Chest"))).override_failure_message(
				"new chest must start from 0 damage").is_equal(35)

	tool = null
	await Helper.dispose_world(self, world)
