extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# MINING-PRESSURE-PAD-PLACEMENT-VALIDATION:
# Vanilla WorldGen.CanPlaceProjectilePressurePad: default item placement (frameX 0,
# alternate 0) requires a valid floor support below; unsupported/side-only placement
# must not create a device or consume the item.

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

func _clear_area(tool, origin: Vector3i, rx: int, ry0: int, ry1: int, rz: int) -> void:
	for x in range(origin.x - rx, origin.x + rx + 1):
		for y in range(origin.y + ry0, origin.y + ry1 + 1):
			for z in range(origin.z - rz, origin.z + rz + 1):
				tool.set_voxel(Vector3i(x, y, z), 0)

func test_pressure_pad_placement_requires_valid_down_support() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var wiring = world.Wiring
	var tool = world.Terrain.get_voxel_tool()
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(5, 12, 5)
	_clear_area(tool, base, 10, -3, 8, 6)
	var stone := int(world.GetBlockModel("Stone"))

	var pad := base
	player.ClearMainInventory()
	player.GiveItem("ProjectilePressurePad", 1)
	assert_bool(player.SelectItemById("ProjectilePressurePad")).is_true()

	# No support at all: default down-facing placement fails without consuming the item.
	assert_bool(wiring.PlaceDeviceItem(pad + Vector3i(0, 4, 0), "ProjectilePressurePad")).is_false()
	assert_bool(player.PlaceSelectedBlockAt(pad)).override_failure_message(
		"Unsupported pad placement must fail").is_false()
	assert_str(str(wiring.GetDeviceTypeAt(pad))).is_equal("")
	assert_int(int(player.CountInventoryItem("ProjectilePressurePad"))).is_equal(1)

	# Side-only support is not valid for default alternate 0 placement.
	var side_only := pad + Vector3i(3, 0, 0)
	tool.set_voxel(side_only + Vector3i.LEFT, stone)
	assert_bool(player.PlaceSelectedBlockAt(side_only)).override_failure_message(
		"Left-supported only pad must fail default down-facing placement").is_false()
	assert_str(str(wiring.GetDeviceTypeAt(side_only))).is_equal("")
	assert_int(int(player.CountInventoryItem("ProjectilePressurePad"))).is_equal(1)

	# Invalid supports for down facing: half brick/top slope reject like vanilla shape gates.
	tool.set_voxel(pad + Vector3i.DOWN, int(world.GetBlockModel("Stone", 1)))
	assert_bool(player.PlaceSelectedBlockAt(pad)).override_failure_message(
		"Half-brick below must not support pad placement").is_false()
	assert_str(str(wiring.GetDeviceTypeAt(pad))).is_equal("")
	assert_int(int(player.CountInventoryItem("ProjectilePressurePad"))).is_equal(1)

	# Solid full floor below: placement succeeds, consumes one item and creates frame 0.
	tool.set_voxel(pad + Vector3i.DOWN, stone)
	assert_bool(player.PlaceSelectedBlockAt(pad)).override_failure_message(
		"Pad on solid down support should place").is_true()
	assert_str(str(wiring.GetDeviceTypeAt(pad))).is_equal("ProjectilePressurePad")
	assert_int(int(wiring.GetDeviceFrameXAt(pad))).is_equal(0)
	assert_int(int(player.CountInventoryItem("ProjectilePressurePad"))).is_equal(0)

	# Host/network device placement uses the same PlaceDeviceItem gate.
	assert_bool(wiring.PlaceDeviceItem(pad + Vector3i(0, 4, 1), "ProjectilePressurePad")).is_false()
	assert_str(str(wiring.GetDeviceTypeAt(pad + Vector3i(0, 4, 1)))).is_equal("")
	tool.set_voxel(pad + Vector3i(0, 4, 1) + Vector3i.DOWN, stone)
	assert_bool(wiring.PlaceDeviceItem(pad + Vector3i(0, 4, 1), "ProjectilePressurePad")).is_true()
	assert_str(str(wiring.GetDeviceTypeAt(pad + Vector3i(0, 4, 1)))).is_equal("ProjectilePressurePad")

	await Helper.dispose_world(self, world)
