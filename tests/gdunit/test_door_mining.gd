extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-DOOR-DAMAGE runtime coverage:
# Panel doors use vanilla 100-point pickaxe damage accumulation
# (CopperPickaxe 35 -> 35/70/105 on three strikes; Picksaw 210 in one hit),
# reject locked temple doors, and clear stale HitTile furniture damage on
# support loss or break.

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

func _prepare_door_stage(tool, stone: int, anchor: Vector3i) -> void:
	for x in range(0, 2):
		for y in range(0, 3):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		tool.set_voxel(anchor + Vector3i(x, -1, 0), stone)
		tool.set_voxel(anchor + Vector3i(x, 3, 0), stone)

func _place_door(world: Node, player: CharacterBody3D, anchor: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(anchor):
		return null
	for node in get_tree().get_nodes_in_group("placed_doors"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.get_parent() == world \
				and str(node.FurnitureId) == item_id and node.VoxelPos == anchor:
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

func test_door_pickaxe_damage_accumulation_clears_state_and_respects_lock() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var stone: int = int(world.GetBlockModel("Stone"))
	var mining = world.MiningSystem
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(4, 12, 4)
	_clear_box(tool, anchor, 4, -3, 8, 4)
	_prepare_door_stage(tool, stone, anchor)
	await _clear_drops()

	# 1. EbonwoodDoor: CopperPickaxe 35 -> 35/70/105, break on third hit.
	var door := _place_door(world, player, anchor, "EbonwoodDoor")
	assert_object(door).override_failure_message("EbonwoodDoor should place").is_not_null()
	if door == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(player.HitVoxelWithTool(anchor + Vector3i(1, 0, 0), "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, "EbonwoodDoor"))).is_equal(35)
	assert_int(int(mining.GetFurnitureTimeToLive(anchor, "EbonwoodDoor"))).is_equal(59)
	assert_bool(not door.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("EbonwoodDoor")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(anchor + Vector3i(0, 1, 0), "CopperPickaxe")).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, "EbonwoodDoor"))).is_equal(70)
	assert_bool(not door.is_queued_for_deletion()).is_true()
	assert_int(_drop_total("EbonwoodDoor")).is_equal(0)
	assert_bool(player.HitVoxelWithTool(anchor + Vector3i(1, 2, 0), "CopperPickaxe")).override_failure_message(
		"third CopperPickaxe hit should break EbonwoodDoor").is_true()
	assert_bool(door.is_queued_for_deletion()).is_true()
	assert_int(int(mining.GetFurnitureDamage(anchor, "EbonwoodDoor"))).is_equal(0)
	await get_tree().process_frame
	assert_int(_drop_total("EbonwoodDoor")).is_equal(1)

	# 2. Picksaw 210 removes a door in one hit.
	await _clear_drops()
	var fast := _place_door(world, player, anchor, "EbonwoodDoor")
	assert_object(fast).is_not_null()
	if fast != null:
		assert_bool(player.HitVoxelWithTool(anchor, "Picksaw")).is_true()
		assert_bool(fast.is_queued_for_deletion()).is_true()
		await get_tree().process_frame
		assert_int(_drop_total("EbonwoodDoor")).is_equal(1)

	# 3. Locked LihzahrdDoor rejects pickaxe mining and accumulates no damage.
	await _clear_drops()
	await get_tree().process_frame
	var locked := _place_door(world, player, anchor, "LihzahrdDoor")
	assert_object(locked).override_failure_message("LihzahrdDoor should place").is_not_null()
	if locked != null:
		locked.ApplyDoorLocked(true)
		assert_bool(player.HitVoxelWithTool(anchor, "Picksaw")).override_failure_message(
			"locked door must reject pickaxe mining").is_false()
		assert_int(int(mining.GetFurnitureDamage(anchor, "LihzahrdDoor"))).is_equal(0)
		assert_bool(not locked.is_queued_for_deletion()).is_true()
		assert_int(_drop_total("LihzahrdDoor")).is_equal(0)
		locked.queue_free()
		await get_tree().process_frame
		await get_tree().process_frame

	# 4. Removing door support clears stale furniture damage before a new door is placed.
	await _clear_drops()
	var stale_door := _place_door(world, player, anchor, "EbonwoodDoor")
	assert_object(stale_door).is_not_null()
	if stale_door != null:
		assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "EbonwoodDoor"))).is_equal(35)
		assert_bool(player.HitVoxelWithTool(anchor + Vector3i(0, -1, 0), "Picksaw")).override_failure_message(
			"Picksaw should mine the door support block").is_true()
		assert_bool(stale_door.is_queued_for_deletion()).override_failure_message(
			"support loss should remove the door").is_true()
		assert_int(int(mining.GetFurnitureDamage(anchor, "EbonwoodDoor"))).override_failure_message(
			"support loss should clear stale door damage").is_equal(0)
		await get_tree().process_frame
		assert_int(_drop_total("EbonwoodDoor")).is_equal(1)
		await _clear_drops()
		tool.set_voxel(anchor + Vector3i(0, -1, 0), stone)
		var fresh := _place_door(world, player, anchor, "EbonwoodDoor")
		assert_object(fresh).override_failure_message("fresh door should place after restoring support").is_not_null()
		if fresh != null:
			assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_true()
			assert_int(int(mining.GetFurnitureDamage(anchor, "EbonwoodDoor"))).override_failure_message(
				"new door must start from 0 damage, not stale 35").is_equal(35)

	tool = null
	await Helper.dispose_world(self, world)
