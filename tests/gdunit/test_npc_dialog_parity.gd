extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-NPC-CHAT-PANEL-VANILLA-PARITY:
# Vanilla GameContent/UI/NPCChatPanel.cs:
# - ChatBack/portrait background color = Color(200,200,200,200) (multiplies RGB+A).
# - panel height = 30 + 30*textLines + 30*actionRows + max(0, 2*(actionRows-1)).
# - actions: 4 per line, x starts at 30, row step 22, row top = H -22*rows +
#   max(0,2*(rows-1)) -4, button visual text scale 0.9 (hover 1.2), yellow ~#ffe77f,
#   brown hover outline and text stays yellow.

func _spawn_world() -> Array:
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

func _close_ui(ui: Control) -> void:
	if ui.PlayerInventoryOpen or ui.IsTalking:
		ui.SetPlayerInventoryOpen(false)
	if ui.IsTalking:
		ui.HandleEscape()
	await get_tree().process_frame

func _talk_to(ui: Control, player: CharacterBody3D, type_id: String) -> Node:
	await _close_ui(ui)
	var far := player.global_position + Vector3(220.0, 0.0, 0.0)
	var target: Node = null
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if str(npc.TypeId) == type_id:
				target = npc
			else:
				npc.global_position = far
				npc.HomePosition = far
				npc.HasMovedIn = false
	if target == null:
		return null
	target.velocity = Vector3.ZERO
	if target.has_node("Ai"):
		target.get_node("Ai").set_physics_process(false)
	target.set_physics_process(false)
	target.global_position = player.global_position + Vector3(1.7, 0.0, -2.0)
	await get_tree().physics_frame
	await get_tree().physics_frame
	player.SetThirdPersonView(false)
	var camera := get_tree().root.get_camera_3d()
	camera.look_at(target.global_position + Vector3.UP * 0.35)
	await get_tree().process_frame
	await get_tree().process_frame
	var center := get_tree().root.get_visible_rect().size * 0.5
	if not ui.TryTalkAt(center):
		return null
	return target

func _hud_scale(ui: Control) -> float:
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	return hud.scale.x

func _visual_rect(ui: Control, node: Control) -> Rect2:
	var scale := _hud_scale(ui)
	var xform := node.get_global_transform()
	var a: Vector2 = (xform * Vector2.ZERO) / scale
	var b: Vector2 = (xform * node.size) / scale
	return Rect2(a.min(b), (b - a).abs())

func _logical_pos(ui: Control, node: Control) -> Vector2:
	return (node.get_global_transform().origin) / _hud_scale(ui)

func _assert_dialog_layout(ui: Control, label: String, expected_buttons: int) -> void:
	var dialog := ui.find_child("NpcChat", true, false) as Control
	var speech := ui.find_child("Speech", true, false) as Label
	var actions := ui.find_child("Actions", true, false) as Control
	var back := ui.find_child("ChatBack", true, false) as NinePatchRect
	var frame := ui.find_child("PortraitFrame", true, false) as TextureRect
	assert_object(dialog).override_failure_message(label + " missing NpcChat").is_not_null()
	assert_object(speech).override_failure_message(label + " missing Speech").is_not_null()
	assert_object(actions).override_failure_message(label + " missing Actions").is_not_null()
	assert_object(back).override_failure_message(label + " missing ChatBack").is_not_null()
	assert_object(frame).override_failure_message(label + " missing PortraitFrame").is_not_null()
	if dialog == null or speech == null or actions == null or back == null or frame == null:
		return

	var expected_color := Color(200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0, 200.0 / 255.0)
	assert_bool(back.self_modulate.is_equal_approx(expected_color)).override_failure_message(
		label + " ChatBack self_modulate " + str(back.self_modulate)).is_true()
	assert_bool(frame.self_modulate.is_equal_approx(expected_color)).override_failure_message(
		label + " PortraitFrame self_modulate " + str(frame.self_modulate)).is_true()

	var text_lines := maxi(1, speech.get_line_count())
	var rows := maxi(1, ceili(expected_buttons / 4.0))
	var expected_height := 30.0 + 30.0 * text_lines + 30.0 * rows + maxf(0.0, 2.0 * (rows - 1))
	var hud := ui.find_child("VanillaHudRoot", true, false) as Control
	var expected_x := floorf((hud.size.x - 500.0) * 0.5)
	assert_bool(dialog.size.distance_to(Vector2(500, expected_height)) < 0.6).override_failure_message(
		"%s dialog size %s != (500,%s) textLines=%d rows=%d" % [label, str(dialog.size), str(expected_height), text_lines, rows]).is_true()
	var dialog_pos := _logical_pos(ui, dialog)
	assert_bool(dialog_pos.distance_to(Vector2(expected_x, 100)) < 0.6).override_failure_message(
		label + " dialog pos " + str(dialog_pos)).is_true()

	var buttons: Array = actions.get_children().filter(func(n): return n is Button)
	assert_int(buttons.size()).override_failure_message(label + " action count").is_equal(expected_buttons)
	var row_start := expected_height - 22.0 * rows + maxf(0.0, 2.0 * (rows - 1)) - 4.0
	for i in buttons.size():
		var button: Button = buttons[i]
		# TextAction handles font 18px, yellow text; hover keeps yellow with brown outline.
		assert_int(button.get_theme_font_size("font_size")).override_failure_message(
			"%s button %d font size" % [label, i]).is_equal(18)
		var color := button.get_theme_color("font_color")
		assert_bool(color.is_equal_approx(Color("ffe77f"))).override_failure_message(
			"%s button %d color %s" % [label, i, str(color)]).is_true()
		var hover_color := button.get_theme_color("font_hover_color")
		assert_bool(hover_color.is_equal_approx(Color("ffe77f"))).override_failure_message(
			"%s button %d hover color %s" % [label, i, str(hover_color)]).is_true()
		var idle_scale := float(button.get_meta("dialog_scale", 0.9))
		assert_bool(button.scale.distance_to(Vector2.ONE * idle_scale) < 0.002).override_failure_message(
			"%s button %d idle scale %s != %s" % [label, i, str(button.scale), str(idle_scale)]).is_true()
		var rect := _visual_rect(ui, button)
		var row := i / 4
		var row_center_y := 100.0 + row_start + row * 22.0 + 11.0
		assert_bool(absf(rect.get_center().y - row_center_y) < 0.7).override_failure_message(
			"%s button %d center y %s != %s" % [label, i, str(rect.get_center().y), str(row_center_y)]).is_true()
		if i % 4 == 0:
			assert_bool(absf(rect.position.x - (expected_x + 30.0)) < 0.8).override_failure_message(
				"%s row %d first button left %s != %s" % [label, row, str(rect.position.x), str(expected_x + 30.0)]).is_true()
		else:
			var prev := _visual_rect(ui, buttons[i - 1])
			assert_bool(absf(rect.position.x - (prev.end.x + 30.0)) < 0.8).override_failure_message(
				"%s button %d left %s != prev right+30 %s" % [label, i, str(rect.position.x), str(prev.end.x + 30.0)]).is_true()

	# Hover: 1.2 scale and brown outline, text stays yellow.
	var first: Button = buttons[0]
	var fit := float(first.get_meta("dialog_hover_scale", 1.2)) / 1.2
	first.mouse_entered.emit()
	assert_bool(first.scale.distance_to(Vector2.ONE * 1.2 * fit) < 0.002).override_failure_message(
		label + " hover scale " + str(first.scale)).is_true()
	assert_bool(first.get_theme_color("font_outline_color").is_equal_approx(Color("a52a2a"))).override_failure_message(
		label + " hover outline should be Brown").is_true()
	assert_bool(first.get_theme_color("font_hover_color").is_equal_approx(Color("ffe77f"))).is_true()
	first.mouse_exited.emit()
	assert_bool(first.scale.distance_to(Vector2.ONE * float(first.get_meta("dialog_scale", 0.9))) < 0.002).override_failure_message(
		label + " exit scale " + str(first.scale)).is_true()

func test_npc_chat_panel_and_action_rows_match_vanilla() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]

	# Mechanic: Close/Shop/Housing/Mood = 4 actions -> 1 row.
	var mechanic := await _talk_to(ui, player, "Mechanic")
	assert_object(mechanic).override_failure_message("Could not talk to Mechanic").is_not_null()
	if mechanic == null:
		await Helper.dispose_world(self, world)
		return
	_assert_dialog_layout(ui, "Mechanic", 4)

	# DyeTrader hardmode: Close/Shop/StrangePlants/Housing/Mood = 5 actions -> 2 rows.
	await _close_ui(ui)
	world.SetHardmodeForTest(true)
	var trader := await _talk_to(ui, player, "DyeTrader")
	assert_object(trader).override_failure_message("Could not talk to DyeTrader hardmode").is_not_null()
	if trader == null:
		await Helper.dispose_world(self, world)
		return
	_assert_dialog_layout(ui, "DyeTraderHardmode", 5)

	await _close_ui(ui)
	await Helper.dispose_world(self, world)
