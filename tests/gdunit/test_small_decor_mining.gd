extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-SMALL-DECOR-FIXTURES runtime coverage:
# Placed non-floor decor fixtures (TikiTorch/Candle and legacy WoodenTable) are
# targeted by the small-decor path and use vanilla 100-point pickaxe damage
# accumulation (CopperPickaxe 35 -> 35/70/105 in 3 hits; Picksaw 210 one-hit).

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

func _stage(world: Node, tool, cell: Vector3i) -> void:
	_clear_box(tool, cell, 3, 0, 4, 3)
	tool.set_voxel(cell + Vector3i.DOWN, int(world.GetBlockModel("Stone")))

func _place_fixture(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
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

func _clear_drops() -> void:
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			node.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

func test_small_decor_fixtures_pickaxe_accumulation_and_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, base, 10, -3, 6, 6)
	await _clear_drops()

	var idx := 0
	for item_id in ["TikiTorch", "Candle", "WoodenTable"]:
		var cell := base + Vector3i(idx * 4, 0, 0)
		_stage(world, tool, cell)
		var fixture := _place_fixture(world, player, cell, item_id)
		assert_object(fixture).override_failure_message(
			item_id + " should place as a non-floor fixture").is_not_null()
		if fixture == null:
			idx += 1
			continue
		assert_bool(fixture.is_in_group("floor_models")).override_failure_message(
			item_id + " must stay out of floor_models").is_false()
		assert_bool(player.HitVoxelWithTool(cell, "CopperPickaxe")).override_failure_message(
			item_id + " first CopperPickaxe hit should accumulate 35").is_true()
		assert_int(int(mining.GetFurnitureDamage(cell, item_id))).is_equal(35)
		assert_int(int(mining.GetFurnitureTimeToLive(cell, item_id))).is_equal(59)
		assert_bool(not fixture.is_queued_for_deletion()).is_true()
		assert_int(_drop_total(item_id)).is_equal(0)
		assert_bool(player.HitVoxelWithTool(cell, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetFurnitureDamage(cell, item_id))).is_equal(70)
		assert_bool(not fixture.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(cell, "CopperPickaxe")).override_failure_message(
			item_id + " third CopperPickaxe hit should break the fixture").is_true()
		assert_bool(fixture.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(cell, item_id))).is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total(item_id)).override_failure_message(
			item_id + " should drop its item").is_equal(1)
		await _clear_drops()
		idx += 1

	# Picksaw 210 removes a non-floor fixture in one hit.
	var fast_cell := base + Vector3i(8, 3, 2)
	_stage(world, tool, fast_cell)
	var fast := _place_fixture(world, player, fast_cell, "TikiTorch")
	assert_object(fast).override_failure_message("second TikiTorch should place").is_not_null()
	if fast != null:
		assert_bool(player.HitVoxelWithTool(fast_cell, "Picksaw")).is_true()
		assert_bool(fast.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("TikiTorch")).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
