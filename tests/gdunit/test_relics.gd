extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_all_relics_and_six_halo_copies():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var cell := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3,6,0)
	var tool = world.Terrain.get_voxel_tool()
	tool.set_voxel(cell,0)
	tool.set_voxel(cell + Vector3i.DOWN,world.GetBlockModel("Stone"))
	var frames := {}
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with("MasterTrophy.res"):
			continue
		var id := file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id,1)
		assert_bool(player.SelectItemById(id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(cell)).override_failure_message(id).is_true()
		assert_int(player.CountInventoryItem(id)).is_equal(0)
		var relic = get_tree().get_nodes_in_group("placed_moon_boss_trophy").back()
		assert_str(relic.ItemId).is_equal(id)
		frames[relic.StyleIndex] = true
		var pedestal = relic.get_child(0)
		var body = relic.get_child(1)
		var halo = relic.get_child(2)
		assert_bool(pedestal.mesh is ArrayMesh and body.mesh is ArrayMesh).is_true()
		assert_str(pedestal.mesh.resource_name).is_equal(id)
		assert_bool(pedestal.mesh.get_meta("inventory_icon") is Texture2D).is_true()
		assert_int(pedestal.mesh.get_meta("dust43").get_height()).is_equal(24)
		assert_bool(is_equal_approx(body.scale.x,0.0625)).is_true()
		assert_int(halo.multimesh.instance_count).is_equal(6)
		assert_object(halo.multimesh.mesh).is_same(body.mesh)
		relic._process(1.25)
		assert_float(relic.LastBobOffset).is_equal_approx(-0.125,0.0001)
		assert_bool(pedestal.position.is_zero_approx()).is_true()
		assert_bool(body.mesh.get_aabb().position.y * body.scale.y + body.position.y > pedestal.mesh.get_aabb().end.y * pedestal.scale.y).is_true()
		relic._process(2.5)
		assert_float(relic.LastBobOffset).is_equal_approx(0.125,0.0001)
		relic.free()
	assert_int(frames.size()).is_equal(28)
	await Helper.dispose_world(self,world)
