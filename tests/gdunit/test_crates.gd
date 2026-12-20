extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func test_placed_crates():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self,player)
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor())+Vector3i(4,12,0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1,4):
				tool.set_voxel(anchor+Vector3i(x,y,z),0)
	player.ClearMainInventory()
	player.GiveItem("WoodenCrate",1)
	player.SelectItemById("WoodenCrate")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem("WoodenCrate")).is_equal(1)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor+Vector3i(x,-1,z),world.GetBlockModel("Stone"))
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with(".res"): continue
		var mesh = load("res://src/furniture/placed/"+file)
		if not mesh.has_meta("fishing_crate"): continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id,2)
		assert_bool(player.SelectItemById(id)).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var box = get_tree().get_nodes_in_group("fishing_crates").back()
		assert_str(box.FurnitureId).is_equal(id)
		var model = box.get_child(0)
		assert_object(model.mesh).is_same(mesh)
		assert_bool(mesh.get_meta("inventory_icon") is Texture2D).is_true()
		assert_bool(model.to_global(Vector3.UP*17).is_equal_approx(world.Terrain.to_global(Vector3(anchor)+Vector3(1,2,1)))).is_true()
		assert_bool(box.get_child(1) is StaticBody3D).is_true()
		player.GiveItem("StoneBlock",1)
		player.SelectItemById("StoneBlock")
		var corner := anchor+Vector3i(count%2,(count>>1)%2,(count>>2)%2)
		assert_bool(player.PlaceSelectedBlockAt(corner)).is_false()
		assert_bool(player.HitVoxelWithTool(corner,"CopperPickaxe")).is_true()
		assert_bool(player.MineVoxelAt(corner,false)).is_false()
		assert_bool(box.is_queued_for_deletion()).is_true()
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		count+=1
	assert_int(count).is_equal(26)
	player.ClearMainInventory()
	player.GiveItem("IronCrate",2)
	player.SelectItemById("IronCrate")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_true()
	assert_bool(player.PlaceSelectedBlockAt(anchor+Vector3i.UP*2)).is_true()
	var start := get_tree().get_nodes_in_group("dropped_item").size()
	player.MineVoxelAt(anchor+Vector3i(1,-1,1),false)
	var drops := get_tree().get_nodes_in_group("dropped_item").slice(start)
	assert_int(drops.filter(func(d): return d.ItemId=="IronCrate").size()).is_equal(2)
	await Helper.dispose_world(self,world)

func test_existing_crate_rewards_use_inventory_right_click():
	var world = Helper.spawn_world(self)
	await Helper.wait_for_player_floor(self,world.Player)
	for id in ["WoodenCrate","GoldenCrate"]:
		world.Player.ClearMainInventory()
		world.Player.GiveItem(id,2)
		world.MainGameUi.SetPlayerInventoryOpen(true)
		var event := InputEventMouseButton.new()
		event.pressed = true
		event.button_index = MOUSE_BUTTON_RIGHT
		world.MainGameUi.find_child("InvSlot_0",true,false).gui_input.emit(event)
		assert_int(world.Player.CountInventoryItem(id)).is_equal(1)
		assert_int(world.Player.CountInventoryItem("LesserHealingPotion")).is_equal(3)
		assert_int(world.Player.CountInventoryItem("IronBar" if id=="WoodenCrate" else "GoldBar")).is_equal(4 if id=="WoodenCrate" else 6)
		world.MainGameUi.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self,world)
