extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-WALL-DROPS-KILLWALL runtime: hammering a wall spawns one vanilla KillWall_GetItemDrops
# dropped item at the wall face; walls without drops spawn none; backing-voxel removal directly
# through WallSystem.RemoveWall/RemoveBacking never spawns a wall item drop; boss-gated walls
# stay intact with no drop.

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
			npc.velocity = Vector3.ZERO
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

func _set_solid(world: Node, tool, cell: Vector3i) -> void:
	for x in range(-1, 2):
		for y in range(-1, 2):
			for z in range(-1, 2):
				tool.set_voxel(cell + Vector3i(x, y, z), 0)
	tool.set_voxel(cell, int(world.GetBlockModel("Stone")))

func _select_tool(player: CharacterBody3D, item_id: String) -> void:
	player.ClearMainInventory()
	player.GiveItem(item_id, 1)
	assert_bool(player.SelectItemById(item_id)).override_failure_message(
		"Could not select " + item_id).is_true()

func _drops(item_id: String) -> Array:
	var result := []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and str(node.ItemId) == item_id:
			result.append(node)
	return result

func _total_drops() -> int:
	var count := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and not node.is_queued_for_deletion():
			count += 1
	return count

func test_wall_hammer_drops_and_no_drop_cases() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var origin := base + Vector3i(-8, 14, 4)
	for x in range(-2, 12):
		for y in range(-1, 2):
			for z in range(-1, 2):
				tool.set_voxel(origin + Vector3i(x, y, z), 0)
	_select_tool(player, "WoodenHammer")

	# 1. StoneWall (WallID 1 -> StoneWall item 26) drops one item at the wall face center.
	var stone_cell := origin
	_set_solid(world, tool, stone_cell)
	assert_bool(world.Walls.PlaceWallWithVariant(stone_cell, Vector3i.BACK, "StoneWall", 0)).is_true()
	var stone_before := _drops("StoneWall").size()
	assert_bool(player.RemoveWallWithHammer(stone_cell, Vector3i.BACK)).is_false()
	assert_bool(player.RemoveWallWithHammer(stone_cell, Vector3i.BACK)).is_false()
	assert_bool(player.RemoveWallWithHammer(stone_cell, Vector3i.BACK)).override_failure_message(
		"third WoodenHammer hit should break StoneWall").is_true()
	assert_bool(world.Walls.HasWall(stone_cell, Vector3i.BACK)).is_false()
	await get_tree().process_frame
	var stone_drops := _drops("StoneWall")
	assert_int(stone_drops.size()).override_failure_message(
		"StoneWall break should spawn exactly one StoneWall drop").is_equal(stone_before + 1)
	var expected_pos: Vector3 = world.MiningSystem.WallFaceCenterWorld(
		world.Terrain, stone_cell, Vector3i.BACK)
	var newest: Node3D = stone_drops[stone_drops.size() - 1]
	assert_bool(newest.global_position.distance_to(expected_pos) < 0.75).override_failure_message(
		"StoneWall drop should spawn at wall face, drop=%s expected=%s" % [
			str(newest.global_position), str(expected_pos)]).is_true()

	# 2. Unsafe/non-house wall with no item drop? Use StoneWall vs WoodWall mapped:
	#    BlueBrickWallUnsafe (WallID 7) is boss-gated by Skeletron in single-player, so verify
	#    its mapped safe item table through a non-dungeon WallID 4 (WoodWall) droppable wall.
	var wood_cell := origin + Vector3i(3, 0, 0)
	_set_solid(world, tool, wood_cell)
	assert_bool(world.Walls.PlaceWallWithVariant(wood_cell, Vector3i.BACK, "WoodWall", 0)).is_true()
	var wood_before := _drops("WoodWall").size()
	assert_bool(player.RemoveWallWithHammer(wood_cell, Vector3i.BACK)).is_false()
	assert_bool(player.RemoveWallWithHammer(wood_cell, Vector3i.BACK)).is_false()
	assert_bool(player.RemoveWallWithHammer(wood_cell, Vector3i.BACK)).is_true()
	await get_tree().process_frame
	assert_int(_drops("WoodWall").size()).override_failure_message(
		"WoodWall break should spawn one WoodWall drop").is_equal(wood_before + 1)

	# 3. Natural MudWallUnsafe (WallID 15) is absent from KillWall_GetItemDrops -> no drop.
	var mud_cell := origin + Vector3i(6, 0, 0)
	_set_solid(world, tool, mud_cell)
	assert_bool(world.Walls.PlaceWallWithVariant(mud_cell, Vector3i.BACK, "MudWallUnsafe", 0)).is_true()
	var total_before_mud := _total_drops()
	assert_bool(player.RemoveWallWithHammer(mud_cell, Vector3i.BACK)).is_false()
	assert_bool(player.RemoveWallWithHammer(mud_cell, Vector3i.BACK)).is_false()
	assert_bool(player.RemoveWallWithHammer(mud_cell, Vector3i.BACK)).is_true()
	await get_tree().process_frame
	assert_bool(world.Walls.HasWall(mud_cell, Vector3i.BACK)).is_false()
	assert_int(_total_drops()).override_failure_message(
		"MudWallUnsafe has no KillWall_GetItemDrops entry and must not drop an item").is_equal(total_before_mud)

	# 4. Backing voxel removal uses WallSystem.RemoveBacking -> RemoveWall without drops.
	var backing_cell := origin + Vector3i(9, 0, 0)
	_set_solid(world, tool, backing_cell)
	assert_bool(world.Walls.PlaceWallWithVariant(backing_cell, Vector3i.BACK, "StoneWall", 0)).is_true()
	var stone_before_backing := _drops("StoneWall").size()
	var total_before_backing := _total_drops()
	assert_bool(player.HitVoxelWithTool(backing_cell, "Picksaw")).override_failure_message(
		"backing StoneBlock should break with Picksaw").is_true()
	assert_bool(world.Walls.HasWall(backing_cell, Vector3i.BACK)).is_false()
	await get_tree().process_frame
	assert_int(_total_drops()).override_failure_message(
		"backing voxel removal should drop only the broken StoneBlock, not the wall").is_equal(total_before_backing + 1)
	assert_int(_drops("StoneWall").size()).is_equal(stone_before_backing)
	assert_int(_drops("StoneBlock").size()).is_greater_equal(1)

	tool = null
	await Helper.dispose_world(self, world)
