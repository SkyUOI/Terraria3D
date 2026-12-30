extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-PYLON-DAMAGE runtime coverage:
# Placed Teleportation Pylons (tile 597) use vanilla 100-point pickaxe damage
# accumulation (CopperPickaxe 35 -> 35/70/105 in 3 hits; Picksaw 210 one-hit)
# and drop their pylon item when reclaimed.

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

func _place_pylon(world: Node, player: CharacterBody3D, cell: Vector3i,
		item_id: String, family: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("placed_pylon"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and node.VoxelPos == cell \
				and str(node.PylonType) == family:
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

func test_pylon_pickaxe_accumulation_and_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	for x in range(-3, 4):
		for y in range(-3, 5):
			for z in range(-3, 4):
				tool.set_voxel(base + Vector3i(x, y, z), 0)
	tool.set_voxel(base + Vector3i.DOWN, int(world.GetBlockModel("Stone")))
	await _clear_drops()

	var purity_item := "TeleportationPylonPurity"
	var pylon := _place_pylon(world, player, base, purity_item, "Purity")
	assert_object(pylon).override_failure_message("Purity pylon should place").is_not_null()
	if pylon == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.HitVoxelWithTool(base, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(base, purity_item))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(base, purity_item))).is_equal(59)
	assert_bool(not pylon.is_queued_for_deletion()).is_true()
	assert_int(_drop_total(purity_item)).is_equal(0)
	assert_bool(player.HitVoxelWithTool(base, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(base, purity_item))).is_equal(70)
	assert_bool(not pylon.is_queued_for_deletion()).is_true()
	assert_bool(player.HitVoxelWithTool(base, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should reclaim the pylon").is_true()
	assert_bool(pylon.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetFurnitureDamage(base, purity_item))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total(purity_item)).is_equal(1)

	# Picksaw 210 reclaims another pylon in one hit.
	await _clear_drops()
	await get_tree().process_frame
	var jungle_item := "TeleportationPylonJungle"
	var jungle := _place_pylon(world, player, base, jungle_item, "Jungle")
	assert_object(jungle).override_failure_message("Jungle pylon should place").is_not_null()
	if jungle != null:
		assert_bool(player.HitVoxelWithTool(base, "Picksaw")).is_true()
		assert_bool(jungle.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total(jungle_item)).is_equal(1)

	# Hammer must not reclaim a pylon (tile 597 is not Main.tileHammer).
	await _clear_drops()
	await get_tree().process_frame
	var hallow_item := "TeleportationPylonHallow"
	var hallow := _place_pylon(world, player, base, hallow_item, "Hallow")
	assert_object(hallow).override_failure_message("Hallow pylon should place").is_not_null()
	if hallow != null:
		assert_bool(player.HitVoxelWithTool(base, "WoodenHammer")).is_false()
		assert_bool(not hallow.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(base, hallow_item))).is_equal(0)

	tool = null
	await Helper.dispose_world(self, world)
