extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_panel_doors():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 9, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 4):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	var stone = world.GetBlockModel("Stone")
	player.ClearMainInventory()
	player.GiveItem("EbonwoodDoor", 1)
	player.SelectItemById("EbonwoodDoor")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	tool.set_voxel(anchor + Vector3i.DOWN, stone)
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem("EbonwoodDoor")).is_equal(1)
	tool.set_voxel(anchor + 3 * Vector3i.UP, stone)
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with("Door.res"): continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id, 2)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var door = get_tree().get_nodes_in_group("placed_doors").back()
		var pivot = door.get_child(0)
		var mesh = pivot.get_child(0)
		var collider = pivot.get_child(1)
		assert_bool(pivot is StaticBody3D).is_true()
		assert_str(mesh.mesh.resource_name).is_equal(id)
		assert_float(collider.shape.size.y).is_equal(1.5)
		assert_bool(collider.global_position.is_equal_approx(mesh.to_global(mesh.mesh.get_aabb().get_center()))).is_true()
		var closed: Vector3 = mesh.global_position
		player.GiveItem("StoneBlock", 1)
		player.SelectItemById("StoneBlock")
		assert_bool(player.PlaceSelectedBlockAt(anchor + Vector3i(1, 2, 0))).is_false()
		door.ToggleDoor()
		assert_bool(door.IsOpen).is_true()
		assert_bool(mesh.global_position.is_equal_approx(door.global_position + Vector3.BACK * 0.25)).is_true()
		assert_bool(collider.global_position.is_equal_approx(mesh.to_global(mesh.mesh.get_aabb().get_center()))).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor + Vector3i(0, 1, 1))).is_false()
		door.ToggleDoor()
		assert_bool(mesh.global_position.is_equal_approx(closed)).is_true()
		assert_bool(player.HitVoxelWithTool(anchor + Vector3i(1, count % 3, 0), "CopperPickaxe")).is_true()
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		assert_bool(door.is_queued_for_deletion()).is_true()
		count += 1
	assert_int(count).is_equal(67)
	player.ClearMainInventory()
	player.GiveItem("GlassDoor", 1)
	player.SelectItemById("GlassDoor")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_true()
	var last = get_tree().get_nodes_in_group("placed_doors").back()
	assert_bool(player.MineVoxelAt(anchor + Vector3i.DOWN, false)).is_true()
	assert_bool(last.is_queued_for_deletion()).is_true()
	await Helper.dispose_world(self, world)
