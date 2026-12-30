extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

func shift_click(ui, slot: String):
	var event := InputEventMouseButton.new()
	event.pressed = true
	event.button_index = MOUSE_BUTTON_LEFT
	event.shift_pressed = true
	ui.find_child(slot, true, false).gui_input.emit(event)

func test_dressers():
	var world = Helper.spawn_world(self)
	var player = world.Player
	await Helper.wait_for_player_floor(self, player)
	var ui = world.MainGameUi
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in range(-1, 2):
		for y in range(-1, 2):
			tool.set_voxel(anchor + Vector3i(x, y, 0), 0)
		if x < 1:
			tool.set_voxel(anchor + Vector3i(x, -1, 0), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("GoldenDresser", 1)
	player.SelectItemById("GoldenDresser")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
	assert_int(player.CountInventoryItem("GoldenDresser")).is_equal(1)
	tool.set_voxel(anchor + Vector3i(1, -1, 0), world.GetBlockModel("Stone"))
	var count := 0
	for file in ResourceLoader.list_directory("res://src/furniture/placed/"):
		if not file.ends_with("Dresser.res"): continue
		var mesh = load("res://src/furniture/placed/" + file)
		var id = file.get_basename()
		player.ClearMainInventory()
		player.GiveItem(id, 2)
		assert_bool(player.SelectItemById(id)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(id).is_true()
		assert_bool(player.PlaceSelectedBlockAt(anchor)).is_false()
		assert_int(player.CountInventoryItem(id)).is_equal(1)
		var box = get_tree().get_nodes_in_group("storage_chests").back()
		assert_str(box.ChestKey).is_equal(id)
		assert_str(box.DisplayName).is_not_equal("Items.ItemName." + id)
		assert_bool(box.IsDresser).is_true()
		assert_object(box.get_child(0).get_child(0).mesh).is_same(mesh)
		assert_bool(player.MineVoxelAt(anchor + Vector3i(-1,-1,0), false)).is_false()
		assert_int(box.AddItem("Wood", 5, 0)).is_equal(0)
		assert_bool(player.MineVoxelAt(anchor + Vector3i(-1,1,0), false)).is_false()
		ui.OpenChest(box)
		shift_click(ui, "ChestSlot_0")
		assert_int(player.CountInventoryItem("Wood")).is_equal(5)
		assert_bool(player.MineVoxelAt(anchor, false)).is_false()
		ui.SetPlayerInventoryOpen(false)
		# Vanilla dresser tile 88 needs 100 pickaxe damage: CopperPickaxe 35 x 3 hits.
		for _i in range(2):
			assert_bool(player.HitVoxelWithTool(anchor + Vector3i(1, 1, 0), "CopperPickaxe")).override_failure_message(
				id).is_false()
			assert_bool(box.is_queued_for_deletion()).is_false()
		assert_bool(player.HitVoxelWithTool(anchor + Vector3i(1, 1, 0), "CopperPickaxe")).override_failure_message(
			"third CopperPickaxe hit should break " + id).is_true()
		assert_str(get_tree().get_nodes_in_group("dropped_item").back().ItemId).is_equal(id)
		count += 1
	assert_int(count).is_equal(65)
	await Helper.dispose_world(self, world)
