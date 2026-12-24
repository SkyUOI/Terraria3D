extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-CHEST-ACTION-BUTTONS-VANILLA-SCALE-HOVER:
# Vanilla ChestUI.DrawButton draws 19px MouseText actions at left edge x=506,
# center y = invBottom(258)+40+ID*26 with ButtonScale 0.75 easing to 1.0 on hover
# and normal white / hover gold OurFavoriteColor text.

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player, ui]

func _logical_rect(ui: Control, node: Control) -> Rect2:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var scale := hud.scale.x
	return Rect2(node.get_global_transform().origin / scale, node.get_combined_minimum_size())

func _open_chest(world: Node, player: CharacterBody3D, ui: Control) -> Node:
	var anchor := Vector3i(world.Terrain.to_local(player.global_position).floor()) + Vector3i(3, 3, 0)
	var tool = world.Terrain.get_voxel_tool()
	for x in 2:
		for z in 2:
			for y in range(-1, 2):
				tool.set_voxel(anchor + Vector3i(x, y, z), 0)
			tool.set_voxel(anchor + Vector3i(x, -1, z), world.GetBlockModel("Stone"))
	player.ClearMainInventory()
	player.GiveItem("IceChest", 1)
	player.SelectItemById("IceChest")
	if not player.PlaceSelectedBlockAt(anchor):
		return null
	var chest: Node = get_tree().get_nodes_in_group("storage_chests").back()
	ui.OpenChest(chest)
	await get_tree().process_frame
	await get_tree().process_frame
	return chest

func test_chest_actions_use_vanilla_075_to_1_scale_and_hover_gold() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	var chest := await _open_chest(world, player, ui)
	assert_object(chest).override_failure_message("Failed to open IceChest").is_not_null()
	if chest == null:
		await Helper.dispose_world(self, world)
		return
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_true()

	var buttons: Array[Button] = []
	for i in range(3):
		var btn := ui.find_child("ChestAction%d" % i, true, false) as Button
		assert_object(btn).override_failure_message("Missing ChestAction%d" % i).is_not_null()
		if btn == null:
			await Helper.dispose_world(self, world)
			return
		buttons.append(btn)
		assert_bool(btn.scale.is_equal_approx(Vector2(0.75, 0.75))).override_failure_message(
			"ChestAction%d default scale %s != 0.75" % [i, str(btn.scale)]).is_true()
		assert_int(btn.get_theme_font_size("font_size")).override_failure_message(
			"ChestAction%d font size must be 19" % i).is_equal(19)
		assert_bool(btn.get_theme_color("font_color").is_equal_approx(Color.WHITE)).is_true()
		assert_bool(btn.get_theme_color("font_hover_color").is_equal_approx(
			Color(1.0, 231.0 / 255.0, 69.0 / 255.0, 1.0))).is_true()
		assert_int(btn.get_theme_constant("outline_size")).is_equal(2)
		var rect := _logical_rect(ui, btn)
		assert_bool(absf(rect.position.x - 506.0) < 0.85).override_failure_message(
			"ChestAction%d x %s != 506" % [i, str(rect.position.x)]).is_true()
		var center_y := rect.position.y + rect.size.y * btn.scale.y * 0.5
		assert_bool(absf(center_y - (298.0 + 26.0 * i)) < 0.85).override_failure_message(
			"ChestAction%d center y %s != %s" % [i, str(center_y), str(298.0 + 26.0 * i)]).is_true()

	# Hover eases 0.75 -> 1.0; leaving eases back to 0.75.
	buttons[0].emit_signal("mouse_entered")
	for _i in range(24):
		await get_tree().process_frame
	var hovered_scale := float(ui.ChestActionScaleForTest(0))
	assert_float(hovered_scale).override_failure_message(
		"Hovered ChestAction0 scale %s should reach ~1.0" % str(hovered_scale)).is_between(0.95, 1.0)
	assert_bool(buttons[0].scale.is_equal_approx(Vector2(hovered_scale, hovered_scale))).is_true()
	assert_float(float(ui.ChestActionScaleForTest(1))).override_failure_message(
		"Unhovered sibling should stay 0.75").is_equal(0.75)
	buttons[0].emit_signal("mouse_exited")
	for _i in range(24):
		await get_tree().process_frame
	var rest_scale := float(ui.ChestActionScaleForTest(0))
	assert_float(rest_scale).override_failure_message(
		"Unhovered ChestAction0 should return to 0.75, got %s" % str(rest_scale)).is_between(0.75, 0.76)
	assert_bool(buttons[0].scale.is_equal_approx(Vector2(0.75, 0.75))).is_true()

	# Hover state resets and scale returns to 0.75 when chest closes.
	buttons[2].emit_signal("mouse_entered")
	for _i in range(8):
		await get_tree().process_frame
	assert_float(float(ui.ChestActionScaleForTest(2))).is_greater(0.8)
	ui.SetPlayerInventoryOpen(false)
	for _i in range(20):
		await get_tree().process_frame
	assert_float(float(ui.ChestActionScaleForTest(2))).override_failure_message(
		"Closing chest must reset action scale").is_between(0.75, 0.76)

	await Helper.dispose_world(self, world)
