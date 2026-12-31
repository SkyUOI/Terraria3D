extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-SMALL-DECOR-PLACEMENT-SUPPORT:
# Non-floor small decor placement must require a valid floor/crate/table support;
# unsupported or side-only placement fails without consuming the item.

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

func _select(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return bool(player.SelectItemById(item_id))

func test_small_decor_placement_requires_floor_or_table_support() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, base, 12, -3, 8, 6)
	var stone := int(world.GetBlockModel("Stone"))

	# Unsupported air: TikiTorch placement fails without consuming the item.
	var torch_cell := base
	assert_bool(_select(player, "TikiTorch")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(torch_cell)).override_failure_message(
		"Unsupported TikiTorch placement must fail").is_false()
	assert_object(_furniture_at(world, torch_cell, "TikiTorch")).is_null()
	assert_int(int(player.CountInventoryItem("TikiTorch"))).is_equal(1)

	# Side-only support is not a valid floor anchor; placement still fails.
	tool.set_voxel(torch_cell + Vector3i.LEFT, stone)
	assert_bool(player.PlaceSelectedBlockAt(torch_cell)).override_failure_message(
		"Side-only support must not satisfy small decor floor placement").is_false()
	assert_int(int(player.CountInventoryItem("TikiTorch"))).is_equal(1)
	tool.set_voxel(torch_cell + Vector3i.LEFT, 0)

	# Solid floor below: TikiTorch places and consumes one item.
	tool.set_voxel(torch_cell + Vector3i.DOWN, stone)
	assert_bool(player.PlaceSelectedBlockAt(torch_cell)).override_failure_message(
		"Floor-supported TikiTorch should place").is_true()
	assert_object(_furniture_at(world, torch_cell, "TikiTorch")).is_not_null()
	assert_int(int(player.CountInventoryItem("TikiTorch"))).is_equal(0)

	# Table-top support: Candle on BorealWoodTable top succeeds; unsupported air fails.
	var table_cell := base + Vector3i(5, 0, 0)
	for dx in range(-1, 2):
		tool.set_voxel(table_cell + Vector3i(dx, -1, 0), stone)
	assert_bool(_select(player, "BorealWoodTable")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(table_cell)).is_true()
	var candle_cell := table_cell + Vector3i(0, 2, 0)
	assert_bool(_select(player, "Candle")).is_true()
	_clear_box(tool, candle_cell + Vector3i(0, 3, 0), 1, 0, 1, 1)
	assert_bool(player.PlaceSelectedBlockAt(candle_cell)).override_failure_message(
		"Candle on table top should place").is_true()
	assert_object(_furniture_at(world, candle_cell, "Candle")).is_not_null()
	assert_int(int(player.CountInventoryItem("Candle"))).is_equal(0)

	# Unsupported Candle in air is rejected.
	var air_cell := base + Vector3i(9, 3, 0)
	assert_bool(_select(player, "Candle")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(air_cell)).override_failure_message(
		"Unsupported Candle in air must fail").is_false()
	assert_object(_furniture_at(world, air_cell, "Candle")).is_null()
	assert_int(int(player.CountInventoryItem("Candle"))).is_equal(1)

	await Helper.dispose_world(self, world)
