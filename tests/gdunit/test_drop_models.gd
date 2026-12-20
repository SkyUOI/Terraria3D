class_name TestDropModels
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func test_world_drop_mesh_and_pickup() -> void:
	var world := Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var count := 0
	for file in ResourceLoader.list_directory("res://src/items/models/"):
		if not file.ends_with(".res"):
			continue
		var id := file.get_basename()
		var drop = world.SpawnManager.SpawnDroppedItem(id, 1, player.global_position)
		if id == "ColorOnlyDye":
			assert_object(drop).is_null()
			world.Network.ClientSpawnDrop(42, id, 1, player.global_position)
			var client_mesh = world.get_node("NetDrop_42/DropVisual").mesh
			assert_bool(client_mesh is ArrayMesh).is_true()
			assert_str(client_mesh.resource_name).is_equal(id)
			world.Network.ClientRemoveDrop(42)
			continue
		assert_object(drop).override_failure_message(id).is_not_null()
		if not drop:
			continue
		var visual = drop.get_node("DropVisual")
		assert_str(visual.mesh.resource_name).is_equal(id)
		assert_bool(visual.mesh is ArrayMesh).override_failure_message(id).is_true()
		assert_bool(visual.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		var size: Vector3 = visual.mesh.get_aabb().size * visual.scale
		assert_bool(size.length() > 0 and size[size.max_axis_index()] <= 0.451).is_true()
		drop.free()
		count += 1
	assert_int(count).is_greater_equal(3790)
	var other = world.SpawnManager.SpawnDroppedItem("WoodenSword", 1, player.global_position)
	assert_bool(other.get_node("DropVisual").mesh is ArrayMesh).is_true()
	other.free()
	var before := int(player.CountInventoryItem("Burger"))
	var stack = world.SpawnManager.SpawnDroppedItem("Burger", 3, player.global_position)
	stack.freeze = true
	assert_int(player.CountInventoryItem("Burger")).is_equal(before)
	await get_tree().create_timer(1.15).timeout
	assert_bool(is_instance_valid(stack)).is_false()
	assert_int(player.CountInventoryItem("Burger")).is_equal(before + 3)
	await Helper.dispose_world(self, world)
