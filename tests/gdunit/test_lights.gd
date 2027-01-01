extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func _light_at(cell: Vector3i) -> Node:
	for node in get_tree().get_nodes_in_group("placed_lights"):
		if is_instance_valid(node) and not node.is_queued_for_deletion() and node.VoxelPos == cell:
			return node
	return null

func test_independent_lights_and_wire_pulses():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var base := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var cell := base + Vector3i(0, 6, -4)
	var second_cell := cell + Vector3i.RIGHT * 5
	var tool = world.Terrain.get_voxel_tool()
	var stone := int(world.GetBlockModel("Stone"))
	for lamp_cell in [cell, second_cell]:
		tool.set_voxel(lamp_cell + Vector3i.DOWN, stone)
		tool.set_voxel(lamp_cell + Vector3i.DOWN * 2, stone)
		for y in range(0, 4):
			tool.set_voxel(lamp_cell + Vector3i.UP * y, 0)
	await get_tree().physics_frame
	await get_tree().process_frame
	player.ClearMainInventory()
	player.GiveItem("GoldenLamp",2)
	assert_bool(player.SelectItemById("GoldenLamp")).is_true()
	assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(
		"GoldenLamp should place on its support block").is_true()
	var first = _light_at(cell)
	assert_object(first).override_failure_message("First GoldenLamp missing").is_not_null()
	assert_bool(player.PlaceSelectedBlockAt(second_cell)).override_failure_message(
		"Second GoldenLamp should place on its support block").is_true()
	var second = _light_at(second_cell)
	assert_object(second).override_failure_message("Second GoldenLamp missing").is_not_null()
	if first == null or second == null:
		await Helper.dispose_world(self, world)
		return
	var switch_pos = cell+Vector3i.LEFT
	world.Wiring.AddDevice(switch_pos,"Switch")
	assert_int(world.Wiring.TriggerAt(switch_pos)).is_equal(0)
	world.Wiring.PlaceWire(cell)
	world.Wiring.PlaceWire(cell+Vector3i.UP)
	world.Wiring.PlaceWire(cell+Vector3i.UP*2)
	assert_int(world.Wiring.TriggerAt(switch_pos)).is_equal(1)
	assert_bool(first.LightOff).is_true()
	assert_bool(first.get_child(1).visible).is_false()
	assert_bool(second.LightOff).is_false()
	assert_bool(second.get_child(1).visible).is_true()
	assert_int(world.Wiring.TriggerAt(switch_pos)).is_equal(1)
	assert_bool(first.LightOff).is_false()
	first.SetLight(false)
	first.SetLight(false)
	assert_bool(first.LightOff).is_true()
	first.free()
	second.free()
	await Helper.dispose_world(self,world)
