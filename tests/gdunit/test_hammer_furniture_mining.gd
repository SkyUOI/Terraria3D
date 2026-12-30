extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-HAMMER-REPLICA-FURNITURE runtime coverage:
# Tile 695 altar replicas are Main.tileHammer: pickaxes deal no damage, while
# Pwnhammer (80 hammer power) takes two strikes and clears state/drops the item.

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

func _pad(world: Node, tool, cell: Vector3i, width: int, height: int) -> void:
	var left := -int((width - 1) / 2.0)
	for dx in range(left, left + width):
		tool.set_voxel(cell + Vector3i(dx, -2, 0), int(world.GetBlockModel("Stone")))
		tool.set_voxel(cell + Vector3i(dx, -1, 0), int(world.GetBlockModel("Stone")))
		for dy in range(0, height):
			tool.set_voxel(cell + Vector3i(dx, dy, 0), 0)

func _place_furniture(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("floor_models"):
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

func test_altar_replicas_reject_pickaxes_and_use_hammer_accumulation() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-10, 18, 4)
	_clear_box(tool, origin, 14, -4, 7, 4)
	await _clear_drops()

	var idx := 0
	for item_id in ["DemonAltarReplica", "CrimsonAltarReplica"]:
		var cell := origin + Vector3i(idx * 6, 0, 0)
		_pad(world, tool, cell, 3, 2)
		var node := _place_furniture(world, player, cell, item_id)
		assert_object(node).override_failure_message(item_id + " should place on 3x2 pad").is_not_null()
		if node == null:
			idx += 1
			continue
		assert_bool(player.HitVoxelWithTool(cell, "CopperPickaxe")).override_failure_message(
			item_id + " must reject pickaxes").is_false()
		assert_int(int(mining.GetFurnitureDamage(cell, item_id))).is_equal(0)
		assert_bool(not node.is_queued_for_deletion()).is_true()
		assert_bool(player.HitVoxelWithTool(cell, "Pwnhammer")).override_failure_message(
			item_id + " first Pwnhammer hit should accumulate 80").is_true()
		assert_int(int(mining.GetFurnitureDamage(cell, item_id))).is_equal(80)
		assert_int(int(mining.GetFurnitureTimeToLive(cell, item_id))).is_equal(59)
		assert_bool(not node.is_queued_for_deletion()).is_true()
		assert_int(_drop_total(item_id)).is_equal(0)
		assert_bool(player.HitVoxelWithTool(cell, "Pwnhammer")).override_failure_message(
			item_id + " second Pwnhammer hit should break").is_true()
		assert_bool(node.is_queued_for_deletion()).is_true()
		assert_int(int(mining.GetFurnitureDamage(cell, item_id))).is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total(item_id)).is_equal(1)
		await _clear_drops()
		idx += 1

	# Two hits with Picksaw are rejected too; hammer power 80 takes delta 60 to break.
	var cell2 := origin + Vector3i(0, 0, 0)
	_pad(world, tool, cell2, 3, 2)
	var first := _place_furniture(world, player, cell2, "CrimsonAltarReplica")
	if first != null:
		assert_bool(player.HitVoxelWithTool(cell2, "Picksaw")).override_failure_message(
			"Picksaw must not mine tile 695 replica").is_false()
		assert_bool(not first.is_queued_for_deletion()).is_true()

	tool = null
	await Helper.dispose_world(self, world)
