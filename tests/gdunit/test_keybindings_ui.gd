extends GdUnitTestSuite

const DEFAULTS := {
	"jump": KEY_SPACE,
	"move_forward": KEY_W,
	"move_back": KEY_S,
	"move_left": KEY_A,
	"move_right": KEY_D,
}


func _set_action_key(action: String, keycode: int) -> void:
	if not InputMap.has_action(action):
		return
	InputMap.action_erase_events(action)
	var ev := InputEventKey.new()
	ev.keycode = keycode
	ev.physical_keycode = keycode
	InputMap.action_add_event(action, ev)


func _reset_defaults_and_file() -> void:
	for action in DEFAULTS:
		_set_action_key(action, DEFAULTS[action])
	_delete_config_file()


func _delete_config_file() -> void:
	var path := ProjectSettings.globalize_path("user://keybindings.cfg")
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)


func _action_key(action: String) -> int:
	for ev in InputMap.action_get_events(action):
		if ev is InputEventKey:
			return int(ev.physical_keycode) if int(ev.physical_keycode) != 0 else int(ev.keycode)
	return 0


func _open_settings() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	menu.get_node("Mask").hide()
	menu.get_node("MainButtons/Settings").emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var panel: Control = menu.get_node("SettingsPanel")
	var tabs := panel.find_child("TabContainer", true, false) as TabContainer
	tabs.current_tab = 2
	await get_tree().process_frame
	return [menu, panel]


func _push_key(keycode: int, pressed: bool = true) -> void:
	var ev := InputEventKey.new()
	ev.keycode = keycode
	ev.physical_keycode = keycode
	ev.pressed = pressed
	get_tree().root.push_input(ev, true)


func _push_mouse_right() -> void:
	var ev := InputEventMouseButton.new()
	ev.button_index = MOUSE_BUTTON_RIGHT
	ev.pressed = true
	ev.position = Vector2(10, 10)
	ev.global_position = Vector2(10, 10)
	get_tree().root.push_input(ev, true)


func test_keybinding_rows_rebind_escape_cancel_conflict_and_persistence() -> void:
	_reset_defaults_and_file()
	var holder: Array = await _open_settings()
	var menu: Node = holder[0]
	var panel: Control = holder[1]

	var reset := panel.find_child("ResetKeybindingsButton", true, false) as Button
	assert_object(reset).override_failure_message("Missing ResetKeybindingsButton").is_not_null()
	for action in DEFAULTS:
		assert_object(panel.find_child("KeyRow_" + action, true, false)).override_failure_message(
			"Missing keybinding row for " + action).is_not_null()
		assert_object(panel.find_child("KeyButton_" + action, true, false)).override_failure_message(
			"Missing key button for " + action).is_not_null()

	var move_label := panel.find_child("KeyLabel_move_forward", true, false) as Label
	assert_str(move_label.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.Settings.KeyMoveForward")))
	assert_str(str(panel.KeyLabelFor("move_forward"))).is_equal(OS.get_keycode_string(KEY_W))

	# Click key slot -> prompt -> capture K.
	var forward_btn := panel.find_child("KeyButton_move_forward", true, false) as Button
	forward_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(panel.RebindingActive)).is_true()
	assert_str(str(panel.RebindingAction)).is_equal("move_forward")
	assert_str(str(panel.KeyLabelFor("move_forward"))).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.Settings.KeyPrompt")))
	_push_key(KEY_K)
	await get_tree().process_frame
	_push_key(KEY_K, false)
	await get_tree().process_frame
	assert_bool(bool(panel.RebindingActive)).is_false()
	assert_int(_action_key("move_forward")).is_equal(KEY_K)
	assert_str(str(panel.KeyLabelFor("move_forward"))).is_equal(OS.get_keycode_string(KEY_K))
	var cfg_path := ProjectSettings.globalize_path("user://keybindings.cfg")
	assert_bool(FileAccess.file_exists(cfg_path)).override_failure_message(
		"Rebinding should persist user://keybindings.cfg").is_true()

	# Conflict with Jump swaps the two action keys.
	var jump_btn := panel.find_child("KeyButton_jump", true, false) as Button
	jump_btn.emit_signal("pressed")
	await get_tree().process_frame
	_push_key(KEY_K)
	await get_tree().process_frame
	_push_key(KEY_K, false)
	await get_tree().process_frame
	assert_int(_action_key("jump")).is_equal(KEY_K)
	assert_int(_action_key("move_forward")).is_equal(KEY_SPACE)
	assert_str(str(panel.KeyLabelFor("jump"))).is_equal(OS.get_keycode_string(KEY_K))
	assert_str(str(panel.KeyLabelFor("move_forward"))).is_equal(OS.get_keycode_string(KEY_SPACE))

	# Escape cancels without changing the old binding.
	var left_btn := panel.find_child("KeyButton_move_left", true, false) as Button
	left_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(panel.RebindingActive)).is_true()
	_push_key(KEY_ESCAPE)
	await get_tree().process_frame
	_push_key(KEY_ESCAPE, false)
	await get_tree().process_frame
	assert_bool(bool(panel.RebindingActive)).is_false()
	assert_int(_action_key("move_left")).is_equal(KEY_A)

	# Right click also cancels.
	var right_btn := panel.find_child("KeyButton_move_right", true, false) as Button
	right_btn.emit_signal("pressed")
	await get_tree().process_frame
	_push_mouse_right()
	await get_tree().process_frame
	assert_bool(bool(panel.RebindingActive)).is_false()
	assert_int(_action_key("move_right")).is_equal(KEY_D)

	# Reload the menu: saved bindings apply again.
	menu.queue_free()
	await get_tree().create_timer(0.15).timeout
	await get_tree().process_frame
	_set_action_key("move_forward", KEY_W)
	_set_action_key("jump", KEY_SPACE)
	var holder2: Array = await _open_settings()
	var menu2: Node = holder2[0]
	var panel2: Control = holder2[1]
	assert_int(_action_key("jump")).is_equal(KEY_K)
	assert_int(_action_key("move_forward")).is_equal(KEY_SPACE)
	assert_str(str(panel2.KeyLabelFor("move_forward"))).is_equal(OS.get_keycode_string(KEY_SPACE))

	# Reset restores project.godot defaults and deletes the persisted file.
	var reset2 := panel2.find_child("ResetKeybindingsButton", true, false) as Button
	reset2.emit_signal("pressed")
	await get_tree().process_frame
	for action in DEFAULTS:
		assert_int(_action_key(action)).override_failure_message(
			"Reset did not restore default key for " + action).is_equal(DEFAULTS[action])
	assert_str(str(panel2.KeyLabelFor("move_forward"))).is_equal(OS.get_keycode_string(KEY_W))
	assert_bool(FileAccess.file_exists(cfg_path)).is_false()

	menu2.queue_free()
	await get_tree().create_timer(0.15).timeout
	await get_tree().process_frame
	_reset_defaults_and_file()


func test_controls_tab_layout_and_language_refresh() -> void:
	_reset_defaults_and_file()
	var holder: Array = await _open_settings()
	var menu: Node = holder[0]
	var panel: Control = holder[1]
	var viewport := get_tree().root.get_visible_rect()
	var panel_container := panel.find_child("PanelContainer", true, false) as Control
	assert_bool(viewport.encloses(panel_container.get_global_rect())).override_failure_message(
		"Settings panel must fit viewport with keybinding rows and reset button").is_true()
	var scroll := panel.find_child("ScrollContainer", true, false) as ScrollContainer
	var reset := panel.find_child("ResetKeybindingsButton", true, false) as Button
	assert_bool(reset.is_visible_in_tree()).is_true()
	assert_bool(viewport.encloses(scroll.get_global_rect())).is_true()
	assert_bool(viewport.encloses(reset.get_global_rect())).override_failure_message(
		"Reset keybinding button must remain inside viewport").is_true()
	var row := panel.find_child("KeyRow_move_forward", true, false) as Control
	assert_bool(row.is_visible_in_tree()).is_true()

	# Changing language refreshes tab titles, action names and key labels.
	var locale_before := TranslationServer.get_locale()
	var alternate := "en-US" if not locale_before.begins_with("zh") else "zh-Hans"
	var picker := panel.find_child("LanguageOption", true, false) as OptionButton
	var target_idx := -1
	for i in range(picker.item_count):
		if str(picker.get_item_metadata(i)) == alternate:
			target_idx = i
			break
	assert_int(target_idx).is_greater(-1)
	picker.select(target_idx)
	picker.emit_signal("item_selected", target_idx)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(TranslationServer.get_locale()).is_equal(TranslationServer.standardize_locale(alternate))
	var translated_label := TranslationServer.translate("Main.Terraria3D.Settings.KeyMoveForward")
	var move_label := panel.find_child("KeyLabel_move_forward", true, false) as Label
	assert_str(move_label.text).is_equal(str(translated_label))
	var tabs := panel.find_child("TabContainer", true, false) as TabContainer
	assert_str(tabs.get_tab_title(2)).is_equal(
		str(TranslationServer.translate("Legacy.LegacyMenu.66")))
	assert_bool(move_label.text != "Main.Terraria3D.Settings.KeyMoveForward").is_true()

	# Restore original locale and defaults.
	for i in range(picker.item_count):
		if str(picker.get_item_metadata(i)) == locale_before:
			picker.select(i)
			picker.emit_signal("item_selected", i)
			break
	await get_tree().process_frame
	_reset_defaults_and_file()
	menu.queue_free()
	await get_tree().create_timer(0.15).timeout
	await get_tree().process_frame
