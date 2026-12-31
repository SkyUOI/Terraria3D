extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-SMALL-DECOR-SUPPORT-LOSS:
# Vanilla tile framing for non-floor decor fixtures: losing the floor/table support
# below a small decor object destroys it and drops its item.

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

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func _furniture_at(world: Node, cell: Vector3i, item_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("placed_furniture"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == cell:
			return node
	return null

func _place(player: CharacterBody3D, cell: Vector3i, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return false
	return bool(player.PlaceSelectedBlockAt(cell))

func _gone(node) -> bool:
	return not is_instance_valid(node) or node.is_queued_for_deletion()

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

func test_small_decor_drops_when_floor_or_table_support_is_lost() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, base, 12, -3, 8, 6)
	await _clear_drops()
	var stone := int(world.GetBlockModel("Stone"))

	# Floor-supported TikiTorch is destroyed and drops when its floor block is mined.
	var torch_cell := base
	tool.set_voxel(torch_cell + Vector3i.DOWN, stone)
	assert_bool(_place(player, torch_cell, "TikiTorch")).is_true()
	var torch := _furniture_at(world, torch_cell, "TikiTorch")
	assert_object(torch).is_not_null()
	if torch != null:
		assert_bool(player.HitVoxelWithTool(torch_cell + Vector3i.DOWN, "Picksaw")).is_true()
		assert_int(int(world.GetVoxelModel(torch_cell + Vector3i.DOWN))).is_equal(0)
		await get_tree().process_frame
		assert_bool(_gone(torch)).override_failure_message(
			"TikiTorch must drop when floor support is removed").is_true()
		assert_int(_drop_total("TikiTorch")).override_failure_message(
			"TikiTorch support loss must drop one TikiTorch").is_equal(1)

	await _clear_drops()

	# Table-supported Candle drops when the supporting table floor model is mined.
	var table_cell := base + Vector3i(4, 0, 0)
	for dx in range(-1, 2):
		tool.set_voxel(table_cell + Vector3i(dx, -1, 0), stone)
	assert_bool(_place(player, table_cell, "BorealWoodTable")).is_true()
	var table := _furniture_at(world, table_cell, "BorealWoodTable")
	assert_object(table).override_failure_message(
		"BorealWoodTable floor model should place").is_not_null()
	var candle_cell := table_cell + Vector3i(0, 2, 0)
	assert_bool(_place(player, candle_cell, "Candle")).is_true()
	var candle := _furniture_at(world, candle_cell, "Candle")
	assert_object(candle).override_failure_message(
		"Candle should place on table top").is_not_null()
	if table != null and candle != null:
		assert_bool(player.HitVoxelWithTool(table_cell, "Picksaw")).is_true()
		await get_tree().process_frame
		assert_bool(_gone(table)).is_true()
		assert_bool(_gone(candle)).override_failure_message(
			"Candle must drop when its supporting table is removed").is_true()
		assert_int(_drop_total("Candle")).override_failure_message(
			"Candle support loss must drop one Candle").is_equal(1)

	await Helper.dispose_world(self, world)
