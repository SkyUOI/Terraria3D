extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_pianos():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3,3,0)
	var tool = world.Terrain.get_voxel_tool()
	var rock = world.GetBlockModel("Stone")
	for x in range(-1, 4):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), rock if y < 0 else 0)
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with("Piano.res"): continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id, 2)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		tool.set_voxel(anchor + Vector3i(-1,-1,0), 0)
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		tool.set_voxel(anchor + Vector3i(-1,-1,0), rock)
		tool.set_voxel(anchor + Vector3i(1,1,0), rock)
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		tool.set_voxel(anchor + Vector3i(1,1,0), 0)
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor + Vector3i.RIGHT * 2)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var node = get_tree().get_nodes_in_group("floor_models").back()
		assert_str(node.FurnitureId).is_equal(id)
		assert_bool(node.IsTableSurfaceFurniture(id)).is_true()
		assert_bool(node.ModelCells == Vector2i(3,2)).is_true()
		var model = node.get_child(0)
		assert_str(model.mesh.resource_name).is_equal(id)
		assert_bool(model.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		# Tile 87, style 57 has two transparent logical rows below its clouds.
		var bottom := 2.0 if id == "CloudPiano" else 0.0
		assert_bool(is_equal_approx(model.mesh.get_aabb().position.y, bottom)).override_failure_message(id).is_true()
		assert_bool(is_equal_approx(model.scale.x,0.0625)).is_true()
		assert_bool(node.get_child(1).get_child(0).shape.size.is_equal_approx(Vector3(1.5,0.0625,0.5))).is_true()
		var drops_before := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == id:
				drops_before += 1
		if count == 0:
			assert_bool(player.MineVoxelAt(anchor + Vector3i(-1,-1,0), false)).is_true()
		else:
			assert_bool(player.HitVoxelWithTool(anchor + Vector3i(count % 3 - 1, count % 2, 0), "Picksaw")).is_true()
		assert_bool(node.is_queued_for_deletion()).is_true()
		var drops_after := 0
		for drop in get_tree().get_nodes_in_group("dropped_item"):
			if is_instance_valid(drop) and str(drop.ItemId) == id:
				drops_after += 1
		# Mining the support cell drops the support block after FloorSupportChanged drops the
		# piano, so the piano is not necessarily the last dropped_item in the group.
		assert_int(drops_after).override_failure_message("Expected a dropped " + id).is_equal(drops_before + 1)
		count += 1
	assert_int(count).is_equal(65)
	await Helper.dispose_world(self,world)
