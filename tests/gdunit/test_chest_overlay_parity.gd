extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CHEST-OVERLAY-VANILLA-PARITY:
# Vanilla ChestUI.DrawSlots/DrawName/DrawButtons layout:
# - layer origin (73, invBottom=258), pitch 56*0.755=42.28, slot size 52*0.755=39.26
# - chest name at (504, invBottom) white MouseText
# - action text left edge x=506, center y=invBottom+40+ID*26 (298/324/350)

func _logical_rect(ui: Control, node: Control) -> Rect2:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.size)

func _assert_rect(ui: Control, node: Control, expected_pos: Vector2, expected_size: Vector2, label: String) -> void:
	assert_object(node).override_failure_message("Missing control " + label).is_not_null()
	if node == null:
		return
	var rect := _logical_rect(ui, node)
	assert_bool(rect.position.distance_to(expected_pos) < 0.85).override_failure_message(
		"%s position %s != %s" % [label, str(rect.position), str(expected_pos)]).is_true()
	if expected_size != Vector2.ZERO:
		assert_bool(rect.size.distance_to(expected_size) < 0.85).override_failure_message(
			"%s size %s != %s" % [label, str(rect.size), str(expected_size)]).is_true()

func test_chest_overlay_layout_matches_vanilla() -> void:
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	assert_bool(await Helper.wait_for_player_floor(self, player)).override_failure_message(
		"Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	player.set_physics_process(false)

	# Place an IceChest near the player using the normal placement path.
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
	for x in 2:
		for z in 2:
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	assert_bool(player.PlaceSelectedBlockAt(anchor)).override_failure_message(
		"Could not place IceChest").is_true()
	var chest = get_tree().get_nodes_in_group("storage_chests").back()
	assert_object(chest).override_failure_message("Missing placed storage chest").is_not_null()
	ui.OpenChest(chest)
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).override_failure_message("Chest should open inventory").is_true()
	var layer := ui.find_child("VanillaChestLayer", true, false) as Control
	assert_bool(layer.visible).override_failure_message("VanillaChestLayer should be visible").is_true()

	# Grid: (73, 258) + floor(i*42.28), slot 39.26.
	_assert_rect(ui, ui.find_child("ChestSlot_0", true, false) as Control,
		Vector2(73, 258), Vector2(39.26, 39.26), "ChestSlot_0")
	_assert_rect(ui, ui.find_child("ChestSlot_9", true, false) as Control,
		Vector2(73 + floor(9 * 42.28), 258), Vector2(39.26, 39.26), "ChestSlot_9")
	_assert_rect(ui, ui.find_child("ChestSlot_39", true, false) as Control,
		Vector2(73 + floor(9 * 42.28), 258 + floor(3 * 42.28)), Vector2(39.26, 39.26), "ChestSlot_39")

	# Vanilla title at (504, invBottom) instead of above the left grid.
	var title := ui.find_child("ChestTitle", true, false) as Label
	assert_object(title).override_failure_message("Missing ChestTitle label").is_not_null()
	if title != null:
		var title_rect := _logical_rect(ui, title)
		assert_bool(absf(title_rect.position.x - 504.0) < 0.85).override_failure_message(
			"ChestTitle x %s != 504" % str(title_rect.position.x)).is_true()
		assert_bool(absf(title_rect.position.y - 256.0) < 0.85).override_failure_message(
			"ChestTitle y %s != 256" % str(title_rect.position.y)).is_true()
		var translated := str(title.text)
		assert_bool(not translated.is_empty() and not translated.begins_with("Main.Terraria3D.")).override_failure_message(
			"ChestTitle not localized: " + translated).is_true()

	# Actions: text left edge x=506, center y=298+ID*26.
	var actions := layer.find_child("ChestActions", true, false) as Control
	assert_object(actions).override_failure_message("Missing ChestActions container").is_not_null()
	if actions != null:
		assert_bool(actions.get_child_count() >= 3).override_failure_message(
			"ChestActions missing vanilla buttons").is_true()
		for i in range(3):
			var button := actions.get_child(i) as Button
			assert_object(button).override_failure_message("Missing chest action %d" % i).is_not_null()
			if button == null:
				continue
			var rect := _logical_rect(ui, button)
			assert_bool(absf(rect.position.x - 506.0) < 0.85).override_failure_message(
				"Action %d x %s != 506" % [i, str(rect.position.x)]).is_true()
			var center_y := rect.position.y + rect.size.y * button.scale.y * 0.5
			assert_bool(absf(center_y - (298.0 + 26.0 * i)) < 0.85).override_failure_message(
				"Action %d center y %s != %s" % [i, str(center_y), str(298.0 + 26.0 * i)]).is_true()

	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await Helper.dispose_world(self, world)
