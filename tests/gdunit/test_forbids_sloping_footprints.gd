extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-FORBIDS-SLOPING-FOOTPRINTS:
# Vanilla WorldGen.ForbidsSloping for tile 235 Teleporter (3x1) and tile 597 Pylon
# (3x4 bottom row) forbids hammer-sloping the block beneath EVERY footprint column,
# not only the anchor column.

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

func _select_hammer(player: CharacterBody3D) -> void:
	player.ClearMainInventory()
	player.GiveItem("WoodenHammer", 1)
	assert_bool(player.SelectItemById("WoodenHammer")).is_true()

func test_teleporter_and_pylon_footprint_blocks_hammer_sloping() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var tool = world.Terrain.get_voxel_tool()
	var origin := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(-10, 22, 4)
	_clear_box(tool, origin, 20, -4, 9, 6)
	var stone := int(world.GetBlockModel("Stone"))

	# 1. Teleporter anchor at origin; its left/right footprint columns forbid sloping
	# the stone floor directly beneath them.
	var tele := origin
	assert_bool(world.Wiring.AddDevice(tele, "Teleporter")).is_true()
	for dx in range(-1, 2):
		tool.set_voxel(tele + Vector3i(dx, -1, 0), stone)
	_select_hammer(player)
	for dx in [-1, 1]:
		var side_floor := tele + Vector3i(dx, -1, 0)
		assert_bool(player.HammerVoxelAt(side_floor)).override_failure_message(
			"Teleporter footprint floor at dx=%d must not be pounded" % dx).is_false()
		assert_int(int(world.GetVoxelShape(side_floor))).is_equal(0)
	# Control: an adjacent block outside the 3-wide footprint can be pounded.
	var tele_control := tele + Vector3i(2, -1, 0)
	tool.set_voxel(tele_control, stone)
	assert_bool(player.HammerVoxelAt(tele_control)).is_true()
	assert_int(int(world.GetVoxelShape(tele_control))).is_equal(1)
	world.Wiring.RemoveDeviceAt(tele)
	var tele_side := tele + Vector3i(1, -1, 0)
	assert_bool(player.HammerVoxelAt(tele_side)).override_failure_message(
		"Floor under removed teleporter should become poundable").is_true()
	assert_int(int(world.GetVoxelShape(tele_side))).is_equal(1)

	# 2. Pylon anchor at pylon_cell; floor cells at x-1..x+1 are all forbidden.
	var pylon_cell := origin + Vector3i(8, 0, 0)
	for dx in range(-1, 2):
		tool.set_voxel(pylon_cell + Vector3i(dx, -1, 0), stone)
	var pylon = load("res://src/PlacedPylon.cs").new()
	pylon.PylonType = "Purity"
	pylon.VoxelPos = pylon_cell
	pylon.position = world.Terrain.to_global(Vector3(pylon_cell) + Vector3(0.5, 0.0, 0.5))
	world.add_child(pylon)
	await get_tree().process_frame
	_select_hammer(player)
	for dx in [-1, 1]:
		var side_floor := pylon_cell + Vector3i(dx, -1, 0)
		assert_bool(player.HammerVoxelAt(side_floor)).override_failure_message(
			"Pylon footprint floor at dx=%d must not be pounded" % dx).is_false()
		assert_int(int(world.GetVoxelShape(side_floor))).is_equal(0)
	var pylon_control := pylon_cell + Vector3i(2, -1, 0)
	tool.set_voxel(pylon_control, stone)
	assert_bool(player.HammerVoxelAt(pylon_control)).is_true()
	assert_int(int(world.GetVoxelShape(pylon_control))).is_equal(1)
	pylon.queue_free()
	await get_tree().process_frame
	var pylon_side := pylon_cell + Vector3i(-1, -1, 0)
	assert_bool(player.HammerVoxelAt(pylon_side)).override_failure_message(
		"Floor under removed pylon should become poundable").is_true()
	assert_int(int(world.GetVoxelShape(pylon_side))).is_equal(1)

	await Helper.dispose_world(self, world)
