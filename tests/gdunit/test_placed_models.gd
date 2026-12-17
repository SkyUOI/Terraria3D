extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_placed_models() -> void:
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var base := Vector3i((player.global_position / 0.5).floor())
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with(".res"):
			continue
		var id := file.get_basename()
		var cell := base + Vector3i(4,4,4)
		while world.GetVoxelModel(cell) != 0 and cell.y < base.y+40:
			cell.y += 1
		player.ClearMainInventory()
		player.GiveItem(id,1)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(id).is_true()
		assert_int(player.CountInventoryItem(id)).is_equal(0)
		var node = get_tree().get_nodes_in_group("placed_furniture").back()
		assert_str(node.FurnitureId).is_equal(id)
		var model = node.get_child(0)
		assert_bool(model is MeshInstance3D and model.mesh is ArrayMesh).is_true()
		assert_str(model.mesh.resource_name).is_equal(id)
		assert_bool(model.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		assert_bool(is_zero_approx(model.mesh.get_aabb().position.y)).is_true()
		assert_bool(is_equal_approx(model.scale.x,0.0625)).is_true()
		if id.ends_with("Chair"):
			assert_bool(is_equal_approx(model.rotation.y,PI/2)).is_true()
		node.free()
		count += 1
	assert_int(count).is_equal(119)
	await Helper.dispose_world(self,world)
