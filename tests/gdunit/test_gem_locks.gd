extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_seven_locks_and_wire_branches():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var center := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3,8,0)
	var tool = world.Terrain.get_voxel_tool()
	var wiring = world.Wiring
	var air := center + Vector3i.BACK
	var corner := air + Vector3i.UP + Vector3i.RIGHT
	var lamp := corner + Vector3i.RIGHT
	var second := air + Vector3i.DOWN + Vector3i.LEFT*2
	var outside := air + Vector3i.UP*2 + Vector3i.LEFT
	for x in range(-1,2):
		for y in range(-1,2):
			var cell := center + Vector3i(x,y,0)
			tool.set_voxel(cell,world.GetBlockModel("Stone"))
			tool.set_voxel(cell+Vector3i.BACK,0)
			world.Walls.PlaceWall(cell,Vector3i.BACK,"StoneWall")
	for pos in [lamp,second,outside]:
		wiring.AddDevice(pos,"Lamp")
	wiring.PlaceWire(second+Vector3i.RIGHT)
	wiring.PlaceWire(air+Vector3i.RIGHT)
	wiring.PlaceWire(lamp+Vector3i.DOWN)
	for color in ["Ruby","Sapphire","Emerald","Topaz","Amethyst","Diamond","Amber"]:
		var id := "GemLock"+str(color)
		var gem := "Large"+str(color)
		player.ClearMainInventory()
		player.GiveItem(id,1)
		player.SelectItemById(id)
		assert_bool(player.PlaceSelectedDecorationOnWall(center,Vector3i.BACK)).is_true()
		var socket = get_tree().get_nodes_in_group("placed_moon_boss_trophy").back()
		if color=="Ruby":
			player.GiveItem("Wire",2)
			player.SelectItemById("Wire")
			assert_bool(player.PlaceSelectedBlockAt(corner)).is_true()
			assert_bool(player.PlaceSelectedBlockAt(corner)).is_false()
			assert_int(player.CountInventoryItem("Wire")).is_equal(1)
		var wrong := "LargeRuby" if color!="Ruby" else "LargeAmber"
		player.GiveItem(wrong,1)
		player.SelectItemById(wrong)
		var before: int = wiring.TriggeredCount
		assert_bool(player.TryToggleGemLockAt(corner)).is_false()
		assert_int(wiring.TriggeredCount).is_equal(before)
		player.GiveItem(gem,2)
		assert_bool(player.TryToggleGemLockAt(corner)).is_true()
		assert_int(player.CountInventoryItem(wrong)).is_equal(1)
		assert_int(player.CountInventoryItem(gem)).is_equal(1)
		assert_str(socket.get_child(0).mesh.resource_name).is_equal(id+"_1")
		assert_int(wiring.TriggeredCount).is_equal(before+2)
		assert_bool(wiring.GetDeviceStateAt(lamp)).is_equal(wiring.GetDeviceStateAt(second))
		assert_bool(wiring.GetDeviceStateAt(outside)).is_false()
		# Leave no stack or slot for the gem. Ejection still makes a physical drop.
		player.ClearMainInventory()
		player.GiveItem("CopperPickaxe",50)
		player.GiveItem(gem,1)
		assert_int(player.CountInventoryItem(gem)).is_zero()
		var count := get_tree().get_nodes_in_group("dropped_item").size()
		assert_bool(player.TryToggleGemLockAt(air)).is_true()
		assert_str(socket.get_child(0).mesh.resource_name).is_equal(id)
		assert_int(wiring.TriggeredCount).is_equal(before+4)
		var drop = get_tree().get_nodes_in_group("dropped_item").back()
		assert_str(drop.ItemId).is_equal(gem)
		assert_int(drop.Amount).is_equal(1)
		var meshes := []
		for child in drop.get_children():
			if child is MeshInstance3D and child.mesh is ArrayMesh:
				meshes.append(child.mesh.resource_name)
		assert_array(meshes).is_equal([gem])
		player.ClearMainInventory()
		player.GiveItem(gem,1)
		assert_bool(player.TryToggleGemLockAt(air)).is_true()
		world.Walls.RemoveWall(center,Vector3i.BACK)
		assert_bool(player.TryToggleGemLockAt(air)).is_false()
		var drops := get_tree().get_nodes_in_group("dropped_item")
		assert_int(drops.size()).is_equal(count+3)
		assert_str(drops[-2].ItemId).is_equal(id)
		assert_str(drops[-1].ItemId).is_equal(gem)
		assert_int(wiring.TriggeredCount).is_equal(before+6)
		world.Walls.PlaceWall(center,Vector3i.BACK,"StoneWall")
	await Helper.dispose_world(self,world)
