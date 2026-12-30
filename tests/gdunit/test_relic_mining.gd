extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-MASTER-RELIC-DAMAGE runtime coverage:
# Floor Master Relics (tile 617) use vanilla 100-point pickaxe damage
# accumulation (CopperPickaxe 35 -> 35/70/105 in 3 hits; Picksaw 210 one-hit)
# and reject hammer-only tools.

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

func _place_relic(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("placed_moon_boss_trophy"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and bool(node.IsRelic) and str(node.ItemId) == item_id and node.VoxelPos == cell:
			return node
	return null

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

func test_master_relic_pickaxe_accumulation_and_hammer_rejection() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	for x in range(-2, 3):
		for y in range(-2, 4):
			for z in range(-2, 3):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	tool.set_voxel(anchor + Vector3i.DOWN, int(world.GetBlockModel("Stone")))
	await _clear_drops()

	var item_id := "EyeofCthulhuMasterTrophy"
	var relic := _place_relic(world, player, anchor, item_id)
	assert_object(relic).override_failure_message("Master Relic should place on solid floor").is_not_null()
	if relic == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, item_id))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(anchor, item_id))).is_equal(59)
	assert_bool(not relic.is_queued_for_deletion()).is_true()
	assert_int(_drop_total(item_id)).is_equal(0)
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, item_id))).is_equal(70)
	assert_bool(not relic.is_queued_for_deletion()).is_true()
	assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should reclaim the relic").is_true()
	assert_bool(relic.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, item_id))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total(item_id)).is_equal(1)

	# Picksaw 210 reclaims a relic in one hit.
	await _clear_drops()
	await get_tree().process_frame
	var fast := _place_relic(world, player, anchor, "KingSlimeMasterTrophy")
	assert_object(fast).is_not_null()
	if fast != null:
		assert_bool(player.HitVoxelWithTool(anchor, "Picksaw")).is_true()
		assert_bool(fast.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("KingSlimeMasterTrophy")).is_equal(1)

	# Hammer must not reclaim a relic tile (617 is not Main.tileHammer).
	await _clear_drops()
	await get_tree().process_frame
	var hammer_test := _place_relic(world, player, anchor, "QueenBeeMasterTrophy")
	assert_object(hammer_test).is_not_null()
	if hammer_test != null:
		assert_bool(player.HitVoxelWithTool(anchor, "WoodenHammer")).override_failure_message(
			"hammer must not reclaim a relic").is_false()
		assert_bool(not hammer_test.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "QueenBeeMasterTrophy"))).is_equal(0)

	tool = null
	await Helper.dispose_world(self, world)
