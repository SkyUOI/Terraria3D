extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func shift_click(ui, slot: String):
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_LEFT
	event.shift_pressed = true
	ui.find_child(slot, true, false).gui_input.emit(event)

func test_storage_chests():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var ui = world.MainGameUi
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem("IceChest")).is_equal(1)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with(".res"): continue
		var mesh = load("res://src/furniture/placed/" + file)
		if not mesh.has_meta("chest_open"): continue
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id, 2)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var box = get_tree().get_nodes_in_group("storage_chests").back()
		var chest_key = "Golden" if id == "GoldenChest" else id
		assert_str(box.ChestKey).is_equal(chest_key)
		assert_bool(box.IsNetworkProxy).is_false()
		assert_str(str(box.NetworkKey)).is_equal("%s:%d,%d,%d" % [chest_key, anchor.x, anchor.y, anchor.z])
		box.NotifyNetworkChanged()
		assert_str(box.DisplayName).is_not_equal("Items.ItemName." + id)
		var visual = box.get_child(0)
		assert_object(visual.mesh).is_same(mesh)
		assert_bool(visual.to_global(Vector3.UP * 17).is_equal_approx(world.Terrain.to_global(Vector3(anchor) + Vector3(1, 2, 1)))).is_true()
		assert_bool(player.MineVoxelAt(anchor + Vector3i.DOWN, false)).is_false()
		ui.OpenChest(box)
		assert_bool(box.IsOpen).is_true()
		assert_bool(player.MineVoxelAt(anchor, false)).is_false()
		box.set_physics_process(false)
		for tick in range(1, 11):
			box._physics_process(1.0 / 60.0)
			assert_object(visual.mesh).is_same(mesh.get_meta("chest_open" if tick == 10 else "chest_ajar"))
		shift_click(ui, "InvSlot_0")
		assert_int(box.CountItem(id)).is_equal(1)
		ui.SetPlayerInventoryOpen(false)
		assert_bool(player.HitVoxelWithTool(anchor, "CopperPickaxe")).is_false()
		box._physics_process(0.05)
		assert_int(box.LidFrame).is_equal(1)
		ui.OpenChest(box)
		box._physics_process(0.05)
		assert_int(box.LidFrame).is_equal(2)
		shift_click(ui, "ChestSlot_0")
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		assert_int(box.CountItem(id)).is_equal(0)
		ui.SetPlayerInventoryOpen(false)
		box._physics_process(10.0 / 60.0)
		assert_object(visual.mesh).is_same(mesh)
		if count == 0:
			player.ClearMainInventory()
			assert_int(box.AddItem("CopperPickaxe", 41, 1)).is_equal(1)
			assert_int(box.CountItem("CopperPickaxe")).is_equal(40)
			ui.OpenChest(box)
			var right := InputEventMouseButton.new()
			right.pressed = true
			right.button_index = MOUSE_BUTTON_RIGHT
			ui.find_child("ChestSlot_39", true, false).gui_input.emit(right)
			ui.SetPlayerInventoryOpen(false)
			assert_int(player.GetInventoryItemPrefix("CopperPickaxe")).is_equal(1)
			assert_int(box.CountItem("CopperPickaxe")).is_equal(39)
			ui.OpenChest(box)
			var panel = ui.find_child("VanillaChestLayer", true, false)
			var actions = panel.get_child(panel.get_child_count() - 1)
			actions.get_child(0).pressed.emit()
			assert_int(player.CountInventoryItem("CopperPickaxe")).is_equal(40)
			actions.get_child(1).pressed.emit()
			assert_int(box.CountItem("CopperPickaxe")).is_equal(30)
			player.GiveItem("CopperPickaxe", 1)
			actions.get_child(2).pressed.emit()
			assert_int(box.CountItem("CopperPickaxe")).is_equal(31)
			assert_int(player.CountInventoryItem("CopperPickaxe")).is_equal(10)
			actions.get_child(0).pressed.emit()
			assert_int(player.CountInventoryItem("CopperPickaxe")).is_equal(41)
			ui.SetPlayerInventoryOpen(false)
		# Vanilla chests need 100 pickaxe damage (CopperPickaxe 35 x 3 hits; a prior
		# failed hit on the occupied chest may already have contributed partial damage).
		var broke_chest := false
		for _i in range(3):
			broke_chest = player.HitVoxelWithTool(anchor + Vector3i.ONE, "CopperPickaxe")
			if broke_chest:
				break
		assert_bool(broke_chest).override_failure_message(
			"CopperPickaxe should break emptied " + id).is_true()
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		count += 1
	assert_int(count).is_equal(79)
	await Helper.dispose_world(self, world)
