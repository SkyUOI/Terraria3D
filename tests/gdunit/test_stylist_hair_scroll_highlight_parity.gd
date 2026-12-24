extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")
const GOLD := Color(255.0 / 255.0, 231.0 / 255.0, 69.0 / 255.0, 1.0)
const SCROLL_TINT := Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0)

# Regression for UI-STYLIST-HAIR-SCROLL-AND-BAR-HIGHLIGHT-PARITY:
# Main.DrawHairWindow draws 16x16 RecLeft/RecRight (Color(200,200,200,200)) at
# panel (216,92) and (512,92), highlights hovered/dragged Hue/ColorBar with
# Images/UI/Slider_Highlight in OurFavoriteColor, and places Buy/Cancel at y=156.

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
			npc.velocity = Vector3.ZERO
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

func _find_npc(type_id: String) -> Node:
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and str(npc.TypeId) == type_id:
			return npc
	return null

func _open_hair_window(ui: Control, player: CharacterBody3D) -> bool:
	var stylist := _find_npc("Stylist")
	if stylist == null:
		return false
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc) and npc != stylist:
			npc.global_position = player.global_position + Vector3(80.0, 0.0, 0.0)
	stylist.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	if stylist.has_node("Ai"):
		stylist.get_node("Ai").set_physics_process(false)
	stylist.set_physics_process(false)
	stylist.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(stylist.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	if not ui.TryTalkAt(get_tree().root.get_visible_rect().size * 0.5):
		return false
	await get_tree().process_frame
	var hair_btn := ui.find_child("HairStyle", true, false) as BaseButton
	if hair_btn == null:
		return false
	hair_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return bool(ui.HairWindowOpen)

func _bar(ui: Control, name: String) -> Control:
	return ui.find_child(name, true, false) as Control

func test_stylist_scroll_buttons_and_bar_highlight_match_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	assert_bool(await _open_hair_window(ui, player)).override_failure_message(
		"Failed to open stylist hair window").is_true()

	var panel := ui.find_child("HairStyleBack", true, false) as TextureRect
	assert_object(panel).override_failure_message("Missing HairStyleBack").is_not_null()
	if panel == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(panel.size.is_equal_approx(Vector2(534, 198))).is_true()
	var layout_root := panel.get_parent() as Control
	var expected_panel_pos := Vector2(
		floorf((layout_root.size.x - 534.0) * 0.5),
		floorf(layout_root.size.y * 0.5 + 60.0))
	assert_bool(panel.position.is_equal_approx(expected_panel_pos)).override_failure_message(
		"HairStyleBack position %s != %s" % [str(panel.position), str(expected_panel_pos)]).is_true()

	# Vanilla scroll arrow textures at (216,92)/(512,92), hidden when page cannot scroll.
	var prev := ui.find_child("HairPrev", true, false) as TextureButton
	var next := ui.find_child("HairNext", true, false) as TextureButton
	assert_object(prev).override_failure_message("Missing HairPrev TextureButton").is_not_null()
	assert_object(next).override_failure_message("Missing HairNext TextureButton").is_not_null()
	if prev != null and next != null:
		assert_str(str(prev.texture_normal.resource_path)).ends_with("RecLeft.png")
		assert_str(str(next.texture_normal.resource_path)).ends_with("RecRight.png")
		assert_bool(prev.position.is_equal_approx(Vector2(216, 92))).is_true()
		assert_bool(next.position.is_equal_approx(Vector2(512, 92))).is_true()
		assert_bool(prev.size.is_equal_approx(Vector2(16, 16))).is_true()
		assert_bool(next.size.is_equal_approx(Vector2(16, 16))).is_true()
		assert_bool(prev.self_modulate.is_equal_approx(SCROLL_TINT)).is_true()
		assert_bool(next.self_modulate.is_equal_approx(SCROLL_TINT)).is_true()
		assert_bool(prev.is_visible_in_tree()).override_failure_message(
			"Prev arrow must be hidden on first page").is_false()
		assert_bool(next.is_visible_in_tree()).is_true()
		next.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(ui.HairWindowStart)).is_equal(15)
		assert_bool(prev.is_visible_in_tree()).override_failure_message(
			"Prev arrow must show after scrolling").is_true()
		prev.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(ui.HairWindowStart)).is_equal(0)
		assert_bool(prev.is_visible_in_tree()).is_false()

	# Three bars carry vanilla Slider_Highlight overlay at (4,4) 178x16.
	for bar_name in ["HairHueBar", "HairSaturationBar", "HairLightnessBar"]:
		var bar := _bar(ui, bar_name)
		assert_object(bar).override_failure_message("Missing " + bar_name).is_not_null()
		if bar == null:
			continue
		assert_bool(bar.position.is_equal_approx(Vector2(18, 38 if bar_name == "HairHueBar" else (64 if bar_name == "HairSaturationBar" else 90)))).is_true()
		assert_bool(bar.size.is_equal_approx(Vector2(186, 24))).is_true()
		var highlight := bar.find_child("Highlight", true, false) as TextureRect
		assert_object(highlight).override_failure_message(bar_name + " missing Highlight").is_not_null()
		if highlight == null:
			continue
		assert_str(str(highlight.texture.resource_path)).ends_with("Slider_Highlight.png")
		assert_bool(highlight.position.is_equal_approx(Vector2(4, 4))).is_true()
		assert_bool(highlight.size.is_equal_approx(Vector2(178, 16))).is_true()
		assert_bool(highlight.self_modulate.is_equal_approx(GOLD)).is_true()
		assert_bool(highlight.visible).is_false()

		bar.emit_signal("mouse_entered")
		assert_bool(highlight.visible).override_failure_message(
			bar_name + " highlight must show on hover").is_true()
		bar.emit_signal("mouse_exited")
		assert_bool(highlight.visible).is_false()

		var down := InputEventMouseButton.new()
		down.button_index = MOUSE_BUTTON_LEFT
		down.pressed = true
		down.position = Vector2(60, 12)
		bar.emit_signal("gui_input", down)
		assert_bool(highlight.visible).override_failure_message(
			bar_name + " highlight must show while dragging").is_true()
		bar.emit_signal("mouse_exited")
		assert_bool(highlight.visible).override_failure_message(
			bar_name + " highlight must stay while dragging outside").is_true()
		var up := InputEventMouseButton.new()
		up.button_index = MOUSE_BUTTON_LEFT
		up.pressed = false
		up.position = Vector2(60, 12)
		bar.emit_signal("gui_input", up)
		assert_bool(highlight.visible).is_false()
		await get_tree().process_frame

	# Buy/Cancel labels moved to vanilla Main.DrawHairWindow y = panel + 156.
	var buy := ui.find_child("HairBuy", true, false) as Button
	var cancel := ui.find_child("HairCancel", true, false) as Button
	assert_object(buy).is_not_null()
	assert_object(cancel).is_not_null()
	if buy != null and cancel != null:
		assert_bool(buy.position.is_equal_approx(Vector2(18, 156))).override_failure_message(
			"HairBuy position %s" % str(buy.position)).is_true()
		assert_bool(cancel.position.is_equal_approx(Vector2(148, 156))).override_failure_message(
			"HairCancel position %s" % str(cancel.position)).is_true()

	await Helper.dispose_world(self, world)
