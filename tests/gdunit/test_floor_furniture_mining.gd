extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-FLOOR-FURNITURE-DAMAGE runtime coverage:
# Placed floor furniture uses vanilla GetPickaxeDamage and 100-point damage
# accumulation (CopperPickaxe 35 -> 35/70/105 in 3 hits) and drops on the
# breaking hit; Picksaw 210 removes ordinary floor furniture in one hit.
# Special furniture keeps its vanilla gates (LihzahrdAltar 210 pick power)
# and display furniture drops stored content on the first KillTile invocation.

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
	return _furniture_at(world, cell, item_id)

func _furniture_at(world: Node, cell: Vector3i, item_id: String) -> Node:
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

func test_floor_furniture_pickaxe_damage_accumulation_and_drop() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var mining = world.MiningSystem
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-10, 18, 4)
	_clear_box(tool, origin, 14, -4, 7, 4)
	await _clear_drops()

	# 1. ObsidianVase (tile 105): CopperPickaxe 35 -> 35, 70, 105 breaks on hit 3.
	var vase_cell := origin
	_pad(world, tool, vase_cell, 2, 3)
	var vase := _place_furniture(world, player, vase_cell, "ObsidianVase")
	assert_object(vase).override_failure_message(
		"ObsidianVase floor model should place on 2x3 pad").is_not_null()
	if vase == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.HitVoxelWithTool(vase_cell, "CopperPickaxe")).override_failure_message(
		"first CopperPickaxe hit should be handled as partial damage").is_true()
	assert_int(int(mining.GetFurnitureDamage(vase_cell, "ObsidianVase"))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(vase_cell, "ObsidianVase"))).is_equal(59)
	assert_object(_furniture_at(world, vase_cell, "ObsidianVase")).is_not_null()
	assert_bool(player.HitVoxelWithTool(vase_cell, "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(vase_cell, "ObsidianVase"))).is_equal(70)
	assert_object(_furniture_at(world, vase_cell, "ObsidianVase")).is_not_null()
	assert_bool(player.HitVoxelWithTool(vase_cell, "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should break ObsidianVase").is_true()
	assert_object(_furniture_at(world, vase_cell, "ObsidianVase")).is_null()
	assert_int(int(mining.GetFurnitureDamage(vase_cell, "ObsidianVase"))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total("ObsidianVase")).override_failure_message(
		"broken ObsidianVase should drop ObsidianVase").is_equal(1)

	# 2. Picksaw 210 one-hit removes another ObsidianVase.
	await _clear_drops()
	var fast_cell := origin + Vector3i(5, 0, 0)
	_pad(world, tool, fast_cell, 2, 3)
	var fast_vase := _place_furniture(world, player, fast_cell, "ObsidianVase")
	assert_object(fast_vase).is_not_null()
	if fast_vase != null:
		assert_bool(player.HitVoxelWithTool(fast_cell, "Picksaw")).is_true()
		assert_object(_furniture_at(world, fast_cell, "ObsidianVase")).is_null()
		await get_tree().process_frame
		assert_int(_drop_total("ObsidianVase")).is_equal(1)

	# 3. Occupied single-slot display furniture: first CopperPickaxe hit triggers
	# KillTile(fail:true), dropping stored content with PrefixId while keeping the
	# frame and its 35 accumulated damage; 2 more hits remove the frame.
	await _clear_drops()
	var frame_cell := origin + Vector3i(-6, 0, 0)
	_pad(world, tool, frame_cell, 2, 2)
	var frame := _place_furniture(world, player, frame_cell, "ItemFrame")
	assert_object(frame).is_not_null()
	if frame != null:
		assert_bool(frame.SetDisplayContentForTest("WoodenSword", 5)).is_true()
		assert_bool(player.HitVoxelWithTool(frame_cell, "CopperPickaxe")).override_failure_message(
			"partial hit on occupied ItemFrame drops content and keeps the frame").is_false()
		assert_int(_drop_total("WoodenSword")).is_equal(1)
		assert_int(int(mining.GetFurnitureDamage(frame_cell, "ItemFrame"))).is_equal(35)
		assert_object(_furniture_at(world, frame_cell, "ItemFrame")).is_not_null()
		await _clear_drops()
		assert_bool(player.HitVoxelWithTool(frame_cell, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetFurnitureDamage(frame_cell, "ItemFrame"))).is_equal(70)
		assert_bool(player.HitVoxelWithTool(frame_cell, "CopperPickaxe")).is_true()
		assert_object(_furniture_at(world, frame_cell, "ItemFrame")).is_null()
		await get_tree().process_frame
		assert_int(_drop_total("ItemFrame")).is_equal(1)

	# 4. LihzahrdAltar (tile 237) 210 pick power gate: CopperPickaxe deals no damage,
	# Picksaw breaks it and drops LihzahrdAltar.
	await _clear_drops()
	var altar_cell := origin + Vector3i(10, 0, 0)
	_pad(world, tool, altar_cell, 3, 2)
	var altar := _place_furniture(world, player, altar_cell, "LihzahrdAltar")
	assert_object(altar).override_failure_message(
		"LihzahrdAltar floor model should place on 3x2 pad").is_not_null()
	if altar != null:
		assert_bool(player.HitVoxelWithTool(altar_cell, "CopperPickaxe")).override_failure_message(
			"LihzahrdAltar must reject weak pickaxes").is_false()
		assert_int(int(mining.GetFurnitureDamage(altar_cell, "LihzahrdAltar"))).is_equal(0)
		assert_object(_furniture_at(world, altar_cell, "LihzahrdAltar")).is_not_null()
		assert_bool(player.HitVoxelWithTool(altar_cell, "Picksaw")).override_failure_message(
			"Picksaw 210 should break LihzahrdAltar").is_true()
		assert_object(_furniture_at(world, altar_cell, "LihzahrdAltar")).is_null()
		await get_tree().process_frame
		assert_int(_drop_total("LihzahrdAltar")).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
