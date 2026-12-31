extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-RAY-OCCLUSION:
# Placed objects occupy the aimed tile. A pickaxe/hammer camera ray must be consumed
# by the nearest placed station/floor object even when the tool lacks pick power or
# the Hardmode altar hammer gate rejects the hit, so terrain behind is never mined or pounded.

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

func _prepare_lane(world: Node, tool, cell: Vector3i, wall_block: String) -> Vector3i:
	for x in range(cell.x - 4, cell.x + 5):
		for y in range(cell.y - 3, cell.y + 6):
			for z in range(cell.z - 4, cell.z + 10):
				tool.set_voxel(Vector3i(x, y, z), 0)
	var stone := int(world.GetBlockModel("Stone"))
	for dx in range(-2, 3):
		tool.set_voxel(cell + Vector3i(dx, -1, 0), stone)
	var wall_cell := cell + Vector3i(0, 0, -1)
	tool.set_voxel(wall_cell, int(world.GetBlockModel(wall_block)))
	return wall_cell

func _place_station(world: Node, player: CharacterBody3D, cell: Vector3i, station_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(station_id, 1)
	if not player.SelectItemById(station_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and str(node.StationId) == station_id \
				and node.VoxelPos == cell:
			return node
	return null

func _place_floor_model(world: Node, player: CharacterBody3D, cell: Vector3i, item_id: String) -> Node:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	if not player.SelectItemById(item_id):
		return null
	if not player.PlaceSelectedBlockAt(cell):
		return null
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and node.get_parent() == world and str(node.FurnitureId) == item_id:
			if node.VoxelPos == cell:
				return node
	return null

func _station_at(cell: Vector3i, station_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("placed_station"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.StationId) == station_id and node.VoxelPos == cell:
			return node
	return null

func _floor_model_at(cell: Vector3i, furniture_id: String) -> Node:
	for node in get_tree().get_nodes_in_group("floor_models"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() \
				and str(node.FurnitureId) == furniture_id and node.VoxelPos == cell:
			return node
	return null

func _aim_from_front(world: Node, cell: Vector3i) -> void:
	var camera: Camera3D = get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	if camera == null:
		return
	# Keep the player and camera inside the vanilla tile interaction box (5x3 + body).
	# The original 7.5-block camera offset relied on the removed 36-block ray baseline.
	var player: Node3D = world.get_node("Player")
	player.global_position = world.Terrain.to_global(
		Vector3(cell.x + 0.5, cell.y + 0.62, cell.z + 3.5))
	var aim: Vector3 = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.62, cell.z + 0.5))
	var cam_pos: Vector3 = world.Terrain.to_global(Vector3(cell.x + 0.5, cell.y + 0.62, cell.z + 4.5))
	camera.global_position = cam_pos
	camera.look_at(aim, Vector3.UP)

func _swing(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()
	player.ResetUseCooldownForTest()
	player.UseSelectedItem()
	await get_tree().process_frame

func test_placed_objects_consume_mining_ray_across_power_and_hammer_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-12, 18, 4)
	_clear_box(tool, base, 18, -4, 8, 8)

	# 0. Control: with no placed object in the lane, the same camera ray/held tool mines
	#    the Dirt block behind the lane, proving the occlusion checks are meaningful.
	var control_cell := base
	var control_wall := _prepare_lane(world, tool, control_cell, "Dirt")
	assert_str(world.GetVoxelBlockId(control_wall)).is_equal("Dirt")
	_aim_from_front(world, control_cell)
	await _swing(player, "Picksaw")
	assert_str(world.GetVoxelBlockId(control_wall)).override_failure_message(
		"Control lane should mine Dirt behind an empty lane").is_equal("Air")

	# 1. Tile 26 DemonAltar station blocks a pickaxe ray even though pickaxes can never
	#    mine it; the Dirt wall directly behind must stay intact.
	var altar_cell := base + Vector3i(8, 0, 0)
	_prepare_lane(world, tool, altar_cell, "Dirt")
	var demon := _place_station(world, player, altar_cell, "DemonAltar")
	assert_object(demon).override_failure_message("DemonAltar station should place").is_not_null()
	if demon != null:
		_aim_from_front(world, altar_cell)
		await _swing(player, "Picksaw")
		assert_str(world.GetVoxelBlockId(altar_cell + Vector3i(0, 0, -1))).override_failure_message(
			"Pickaxe ray must not mine Dirt behind DemonAltar station").is_equal("Dirt")
		assert_bool(is_instance_valid(demon) and not demon.is_queued_for_deletion()).is_true()
		assert_int(int(world.MiningSystem.GetStationDamage(altar_cell, "DemonAltar"))).is_equal(0)

	# 2. LihzahrdAltar station (tile 237) enforces 210 pick power. MythrilPickaxe (150)
	#    must be rejected AND must block the ray; Picksaw (210) then removes the station
	#    without touching the Dirt behind it.
	var lihzahrd_cell := base + Vector3i(16, 0, 0)
	_prepare_lane(world, tool, lihzahrd_cell, "Dirt")
	var lihzahrd_station: Node = player.AddLihzahrdAltarStationForTest(lihzahrd_cell)
	await get_tree().process_frame
	assert_object(lihzahrd_station).override_failure_message("LihzahrdAltar station should spawn").is_not_null()
	if lihzahrd_station != null:
		_aim_from_front(world, lihzahrd_cell)
		await _swing(player, "MythrilPickaxe")
		assert_str(world.GetVoxelBlockId(lihzahrd_cell + Vector3i(0, 0, -1))).override_failure_message(
			"Insufficient pickaxe power must not leak through LihzahrdAltar station").is_equal("Dirt")
		assert_bool(is_instance_valid(lihzahrd_station) and not lihzahrd_station.is_queued_for_deletion()).is_true()
		_aim_from_front(world, lihzahrd_cell)
		await _swing(player, "Picksaw")
		assert_object(_station_at(lihzahrd_cell, "LihzahrdAltar")).override_failure_message(
			"Picksaw 210 should remove LihzahrdAltar station").is_null()
		assert_str(world.GetVoxelBlockId(lihzahrd_cell + Vector3i(0, 0, -1))).override_failure_message(
			"Removing station must not mine Dirt behind it").is_equal("Dirt")

	# 3. Floor furniture with a pick-power gate (LihzahrdAltar floor model, tile 237
	#    210-power gate) must block the ray on insufficient power; Picksaw 210 then breaks it.
	var trap_cell := base + Vector3i(24, 0, 0)
	_prepare_lane(world, tool, trap_cell, "Dirt")
	var trap := _place_floor_model(world, player, trap_cell, "LihzahrdAltar")
	assert_object(trap).override_failure_message("LihzahrdAltar floor model should place").is_not_null()
	if trap != null:
		_aim_from_front(world, trap_cell)
		await _swing(player, "MythrilPickaxe")
		assert_str(world.GetVoxelBlockId(trap_cell + Vector3i(0, 0, -1))).override_failure_message(
			"Insufficient pickaxe power must not leak through LihzahrdAltar furniture").is_equal("Dirt")
		assert_object(_floor_model_at(trap_cell, "LihzahrdAltar")).is_not_null()
		_aim_from_front(world, trap_cell)
		await _swing(player, "Picksaw")
		assert_object(_floor_model_at(trap_cell, "LihzahrdAltar")).override_failure_message(
			"Picksaw 210 should remove LihzahrdAltar floor model").is_null()
		assert_str(world.GetVoxelBlockId(trap_cell + Vector3i(0, 0, -1))).override_failure_message(
			"Breaking LihzahrdAltar furniture must not mine Dirt behind it").is_equal("Dirt")

	# 4. Pre-Hardmode Pwnhammer swing at a targeted altar is rejected (and hurts), but
	#    must still consume the swing instead of pounding the Dirt block behind the altar.
	var hammer_cell := base + Vector3i(32, 0, 0)
	var hammer_wall := _prepare_lane(world, tool, hammer_cell, "Dirt")
	# Control: the same swing without an altar pounds Dirt into a half-block shape.
	var hammer_control_cell := base + Vector3i(40, 0, 0)
	var hammer_control_wall := _prepare_lane(world, tool, hammer_control_cell, "Dirt")
	_aim_from_front(world, hammer_control_cell)
	await _swing(player, "Pwnhammer")
	assert_int(world.GetVoxelShape(hammer_control_wall)).override_failure_message(
		"Control Pwnhammer swing should pound Dirt behind an empty lane").is_equal(1)

	var hammer_altar := _place_station(world, player, hammer_cell, "DemonAltar")
	assert_object(hammer_altar).override_failure_message("Altar for hammer occlusion should place").is_not_null()
	if hammer_altar != null:
		assert_bool(world.IsHardmode).is_false()
		_aim_from_front(world, hammer_cell)
		await _swing(player, "Pwnhammer")
		assert_int(world.GetVoxelShape(hammer_wall)).override_failure_message(
			"Rejected altar hammer swing must not pound Dirt behind altar").is_equal(0)
		assert_str(world.GetVoxelBlockId(hammer_wall)).is_equal("Dirt")
		assert_bool(is_instance_valid(hammer_altar) and not hammer_altar.is_queued_for_deletion()).is_true()

	tool = null
	await Helper.dispose_world(self, world)

func _clear_box(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)
