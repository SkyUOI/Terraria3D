extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-HANGING-DECOR-SUPPORT:
# Hanging chandeliers/lanterns require a solid ceiling block above the anchor cell;
# unsupported placement fails and removing the ceiling support drops the item.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle").is_true()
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

func _drop_total(item_id: String) -> int:
	var total := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			total += int(node.Amount)
	return total

func _select(player: CharacterBody3D, item_id: String) -> bool:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	return bool(player.SelectItemById(item_id))

func test_hanging_decor_requires_ceiling_and_drops_when_ceiling_removed() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, base, 12, -3, 8, 6)
	var stone := int(world.GetBlockModel("Stone"))

	var index := 0
	for item_id in ["CopperChandelier", "GoldenLantern"]:
		var cell := base + Vector3i(index * 5, 0, 0)
		_clear_box(tool, cell, 2, -2, 3, 2)
		assert_bool(_select(player, item_id)).override_failure_message(item_id).is_true()
		# No ceiling support (including floor-only support below): placement fails.
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"%s without ceiling must fail" % item_id).is_false()
		assert_object(_furniture_at(world, cell, item_id)).is_null()
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		tool.set_voxel(cell + Vector3i.DOWN, stone)
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"%s with floor-only support must fail ceiling check" % item_id).is_false()
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(1)
		tool.set_voxel(cell + Vector3i.DOWN, 0)

		# Solid ceiling above: placement succeeds and consumes the item.
		tool.set_voxel(cell + Vector3i.UP, stone)
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
			"%s under solid ceiling should place" % item_id).is_true()
		var node := _furniture_at(world, cell, item_id)
		assert_object(node).override_failure_message(item_id).is_not_null()
		assert_int(int(player.CountInventoryItem(item_id))).is_equal(0)
		if node == null:
			index += 1
			continue

		# Removing the ceiling block drops the hanging fixture.
		var drops_before := _drop_total(item_id)
		assert_bool(player.HitVoxelWithTool(cell + Vector3i.UP, "Picksaw")).is_true()
		await get_tree().process_frame
		assert_bool(not is_instance_valid(node) or node.is_queued_for_deletion()).override_failure_message(
			"%s must drop when ceiling is removed" % item_id).is_true()
		assert_int(_drop_total(item_id)).override_failure_message(
			"%s should drop one item on ceiling loss" % item_id).is_equal(drops_before + 1)
		index += 1

	await Helper.dispose_world(self, world)
