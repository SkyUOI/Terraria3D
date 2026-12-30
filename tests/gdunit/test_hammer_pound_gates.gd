extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-HAMMER-POUND-GATES:
# Vanilla WorldGen.CanPoundTile / ForbidsSloping and TryPoundingTile locked-door guard.
# Hammering a block directly below a placed container/altar/display piece/pylon/teleporter
# (or adjacent to a locked door) must not half-block/slope it; after the blocker is removed
# the same block can be pounded normally.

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

func _place(tool, world: Node, cell: Vector3i, block_id: String) -> void:
	tool.set_voxel(cell, int(world.GetBlockModel(block_id)))

func _select_hammer(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).override_failure_message(
		"Could not select WoodenHammer").is_true()

func _place_item(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String,
		group: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group(group):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and node.VoxelPos == cell:
			return node
	return null

func test_hammer_pound_blocked_by_placed_objects_and_locked_door() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 22, 4)
	_clear_box(tool, origin, 30, -4, 9, 6)

	# 1. Chest (tile 21) footprint above blocks pounding the floor beneath it.
	var chest_anchor := origin
	for dx in range(0, 2):
		for dz in range(0, 2):
			_place(tool, world, chest_anchor + Vector3i(dx, -1, dz), "Stone")
	await get_tree().process_frame
	var chest := _place_item(world, player, chest_anchor, "Chest", "storage_chests")
	assert_object(chest).override_failure_message("Chest should place on 2x2 stage").is_not_null()
	if chest != null:
		var chest_floor := chest_anchor + Vector3i(0, -1, 0)
		_select_hammer(player)
		assert_bool(player.HammerVoxelAt(chest_floor)).override_failure_message(
			"Block under Chest must not be pounded").is_false()
		assert_int(int(world.GetVoxelShape(chest_floor))).is_equal(0)
		chest.queue_free()
		await get_tree().process_frame
		assert_bool(player.HammerVoxelAt(chest_floor)).override_failure_message(
			"Block under removed Chest should be poundable").is_true()
		assert_int(int(world.GetVoxelShape(chest_floor))).is_equal(1)

	# 2. DemonAltar station footprint (tile 26) forbids sloping the block beneath it.
	var altar_cell := origin + Vector3i(6, 0, 0)
	var altar_floor := altar_cell + Vector3i(-1, -1, 0)
	_place(tool, world, altar_floor, "Stone")
	await get_tree().process_frame
	var altar = world.AddDemonAltarStation(altar_cell)
	await get_tree().process_frame
	assert_object(altar).override_failure_message("DemonAltar station should spawn").is_not_null()
	if altar != null:
		_select_hammer(player)
		assert_bool(player.HammerVoxelAt(altar_floor)).override_failure_message(
			"Block under DemonAltar station must not be pounded").is_false()
		assert_int(int(world.GetVoxelShape(altar_floor))).is_equal(0)
		altar.queue_free()
		await get_tree().process_frame
		assert_bool(player.HammerVoxelAt(altar_floor)).override_failure_message(
			"Block under removed DemonAltar should be poundable").is_true()
		assert_int(int(world.GetVoxelShape(altar_floor))).is_equal(1)

	# 3. DisplayDoll (tile 470 Mannequin) footprint blocks pounding its support floor.
	var doll_cell := origin + Vector3i(12, 0, 0)
	for dx in range(-1, 2):
		_place(tool, world, doll_cell + Vector3i(dx, -1, 0), "Stone")
	await get_tree().process_frame
	var doll := _place_item(world, player, doll_cell, "Mannequin", "placed_furniture")
	assert_object(doll).override_failure_message("Mannequin should place on 2x3 floor stage").is_not_null()
	if doll != null:
		var doll_floor := doll_cell + Vector3i(0, -1, 0)
		_select_hammer(player)
		assert_bool(player.HammerVoxelAt(doll_floor)).override_failure_message(
			"Block under Mannequin must not be pounded").is_false()
		assert_int(int(world.GetVoxelShape(doll_floor))).is_equal(0)
		doll.queue_free()
		await get_tree().process_frame
		assert_bool(player.HammerVoxelAt(doll_floor)).override_failure_message(
			"Block under removed Mannequin should be poundable").is_true()
		assert_int(int(world.GetVoxelShape(doll_floor))).is_equal(1)

	# 4. Teleportation pylon (tile 597) blocks pounding the support block below it.
	var pylon_cell := origin + Vector3i(18, 0, 0)
	var pylon_floor := pylon_cell + Vector3i(0, -1, 0)
	_place(tool, world, pylon_floor, "Stone")
	await get_tree().process_frame
	var pylon = load("res://src/PlacedPylon.cs").new()
	pylon.PylonType = "Purity"
	pylon.VoxelPos = pylon_cell
	pylon.position = world.Terrain.to_global(Vector3(pylon_cell) + Vector3(0.5, 0.0, 0.5))
	world.add_child(pylon)
	await get_tree().process_frame
	_select_hammer(player)
	assert_bool(player.HammerVoxelAt(pylon_floor)).override_failure_message(
		"Block under TeleportationPylon must not be pounded").is_false()
	assert_int(int(world.GetVoxelShape(pylon_floor))).is_equal(0)
	pylon.queue_free()
	await get_tree().process_frame
	assert_bool(player.HammerVoxelAt(pylon_floor)).override_failure_message(
		"Block under removed pylon should be poundable").is_true()
	assert_int(int(world.GetVoxelShape(pylon_floor))).is_equal(1)

	# 5. Locked LihzahrdDoor above/below blocks pounding the floor and ceiling blocks.
	var door_anchor := origin + Vector3i(24, 0, 0)
	for dx in range(0, 2):
		_place(tool, world, door_anchor + Vector3i(dx, -1, 0), "Stone")
		_place(tool, world, door_anchor + Vector3i(dx, 3, 0), "Stone")
	await get_tree().process_frame
	var door := _place_item(world, player, door_anchor, "LihzahrdDoor", "placed_doors")
	assert_object(door).override_failure_message("LihzahrdDoor should place on door stage").is_not_null()
	if door != null:
		door.ApplyDoorLocked(true)
		_select_hammer(player)
		var door_floor := door_anchor + Vector3i(0, -1, 0)
		var door_ceiling := door_anchor + Vector3i(0, 3, 0)
		assert_bool(player.HammerVoxelAt(door_floor)).override_failure_message(
			"Floor under locked LihzahrdDoor must not be pounded").is_false()
		assert_int(int(world.GetVoxelShape(door_floor))).is_equal(0)
		assert_bool(player.HammerVoxelAt(door_ceiling)).override_failure_message(
			"Ceiling above locked LihzahrdDoor must not be pounded").is_false()
		assert_int(int(world.GetVoxelShape(door_ceiling))).is_equal(0)
		door.ApplyDoorLocked(false)
		assert_bool(player.HammerVoxelAt(door_floor)).override_failure_message(
			"Unlocked door should allow pounding floor beneath it").is_true()
		assert_int(int(world.GetVoxelShape(door_floor))).is_equal(1)

	# 6. Control: an isolated Stone block with no blocking object above still pounds.
	var control_cell := origin + Vector3i(30, 0, 0)
	_place(tool, world, control_cell, "Stone")
	_select_hammer(player)
	assert_bool(player.HammerVoxelAt(control_cell)).is_true()
	assert_int(int(world.GetVoxelShape(control_cell))).is_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
