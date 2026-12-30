extends GdUnitTestSuite

# Regression for BUGFIX-PLAYER-WORLD-CARD-DOUBLE-CLICK:
# Vanilla UserInterface.HandleClick fires OnLeftDoubleClick when the same element is
# pressed again within 500 ms (no pixel-distance limit). Godot's platform DoubleClick
# flag is stricter (X11: 400 ms / 5 px), so slower or slightly drifting double-clicks
# on character/world cards only reselected the card and looked unresponsive.
# - With no saved worlds, creating a character and double-clicking the card enters
#   world select using vanilla timing even when double_click is false on the events.
# - Two presses farther apart than 500 ms do not play.
# - Fast clicks on two different character cards only select the second card;
#   clicking the second card again within 500 ms plays it.
# - World cards share the same vanilla double-click play window.

const DOUBLE_CLICK_WAIT := 0.12
const SLOW_CLICK_WAIT := 0.6


func _write_player(name: String) -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	DirAccess.make_dir_recursive_absolute(dir)
	var path := dir.path_join(name + ".plr")
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"Name": name,
		"Version": 1,
		"Difficulty": "Classic",
		"Health": 100,
		"HealthMax": 100,
		"Mana": 20,
		"ManaMax": 20,
		"IsFavorite": false,
		"MainInventory": [{"Id": "CopperShortsword", "Amount": 1}],
	}))
	f.close()


func _write_world(name: String) -> void:
	var dir := ProjectSettings.globalize_path("user://Worlds")
	DirAccess.make_dir_recursive_absolute(dir)
	var path := dir.path_join(name + ".wld")
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()


func _clear_players() -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	if not DirAccess.dir_exists_absolute(dir):
		return
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(".plr"):
			DirAccess.remove_absolute(dir.path_join(file))


func _clear_worlds() -> void:
	var dir := ProjectSettings.globalize_path("user://Worlds")
	if not DirAccess.dir_exists_absolute(dir):
		return
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(".wld"):
			DirAccess.remove_absolute(dir.path_join(file))


func _remove_world(name: String) -> void:
	var path := ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)


func _find(node: Node, name: String) -> Node:
	return node.find_child(name, true, false)


func _click(point: Vector2, double_click := false) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = point
	motion.global_position = point
	get_tree().root.push_input(motion, true)
	await get_tree().process_frame
	for pressed in [true, false]:
		var ev := InputEventMouseButton.new()
		ev.position = point
		ev.global_position = point
		ev.button_index = MOUSE_BUTTON_LEFT
		ev.pressed = pressed
		ev.double_click = double_click if pressed else false
		get_tree().root.push_input(ev, true)
		await get_tree().process_frame


func _open_single_player(menu: Node) -> Control:
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await get_tree().process_frame
	await get_tree().process_frame
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	return menu.get_node("PlayerChoose") as Control


func test_character_card_double_click_plays_with_vanilla_window_when_no_worlds() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	_clear_players()
	_clear_worlds()

	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	var choose := await _open_single_player(menu)
	assert_bool(choose.visible).is_true()
	var world_choose := menu.find_child("WorldChoose", true, false) as Control
	assert_object(world_choose).is_not_null()
	if world_choose == null or not choose.visible:
		_clear_players()
		menu.queue_free()
		return
	assert_bool(world_choose.visible).is_false()

	# Create a brand-new character while no world exists yet.
	var new_btn := choose.get_node("SelectView/AuthenticActions/NewButton") as Button
	new_btn.emit_signal("pressed")
	await get_tree().process_frame
	choose.NameInput.text = "FreshHero"
	var create_btn := choose.get_node("AuthenticCreateView/Buttons/CreateButton") as Button
	create_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame

	var card := _find(choose, "PlayerCard_FreshHero") as Control
	assert_object(card).override_failure_message("FreshHero card missing").is_not_null()
	if card == null:
		_clear_players()
		menu.queue_free()
		return
	var point := card.get_global_rect().get_center()
	await _click(point)
	await get_tree().create_timer(DOUBLE_CLICK_WAIT).timeout
	await _click(point)
	await get_tree().process_frame
	await get_tree().process_frame

	assert_bool(world_choose.visible).override_failure_message(
		"A second card press within the vanilla 500 ms window must enter world select").is_true()
	assert_bool(choose.visible).override_failure_message(
		"Character select must hide after the card double-click plays").is_false()

	_clear_players()
	_clear_worlds()
	menu.queue_free()
	await get_tree().process_frame


func test_character_card_presses_beyond_vanilla_window_do_not_play() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	_clear_players()
	_clear_worlds()
	_write_player("SlowHero")

	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	var choose := await _open_single_player(menu)
	var world_choose := menu.find_child("WorldChoose", true, false) as Control
	var card := _find(choose, "PlayerCard_SlowHero") as Control
	assert_object(card).is_not_null()
	if card == null or world_choose == null:
		_clear_players()
		menu.queue_free()
		return
	var point := card.get_global_rect().get_center()
	await _click(point)
	await get_tree().create_timer(SLOW_CLICK_WAIT).timeout
	await _click(point)
	await get_tree().process_frame

	assert_bool(choose.visible).override_failure_message(
		"Presses more than 500 ms apart must stay on character select").is_true()
	assert_bool(world_choose.visible).override_failure_message(
		"Presses more than 500 ms apart must not start play").is_false()

	_clear_players()
	menu.queue_free()
	await get_tree().process_frame


func test_character_card_fast_clicks_on_different_cards_do_not_play() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	_clear_players()
	_clear_worlds()
	_write_player("FirstHero")
	_write_player("SecondHero")

	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	var choose := await _open_single_player(menu)
	var world_choose := menu.find_child("WorldChoose", true, false) as Control
	var first_card := _find(choose, "PlayerCard_FirstHero") as Control
	var second_card := _find(choose, "PlayerCard_SecondHero") as Control
	assert_object(first_card).is_not_null()
	assert_object(second_card).is_not_null()
	if first_card == null or second_card == null or world_choose == null:
		_clear_players()
		menu.queue_free()
		return
	var first_point := first_card.get_global_rect().get_center()
	var second_point := second_card.get_global_rect().get_center()

	await _click(first_point)
	await get_tree().create_timer(DOUBLE_CLICK_WAIT).timeout
	await _click(second_point)
	await get_tree().process_frame
	assert_bool(world_choose.visible).override_failure_message(
		"Clicking a different card must only select it, not play it").is_false()
	assert_bool(choose.visible).is_true()

	await get_tree().create_timer(DOUBLE_CLICK_WAIT).timeout
	await _click(second_point)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(world_choose.visible).override_failure_message(
		"Second press on the same card within 500 ms must play it").is_true()

	_clear_players()
	menu.queue_free()
	await get_tree().process_frame


func test_world_card_double_click_plays_with_vanilla_window() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	_clear_worlds()
	_write_world("ClickWorld")
	_write_world("SlowWorld")

	# Warm up the same font/language/mod registries StartGame._EnterTree initializes.
	var warmup = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(warmup)
	await get_tree().process_frame
	await get_tree().process_frame
	warmup.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame

	var worlds = load("res://src/ui/start_game/WorldChoose.cs").new() as Control
	add_child(worlds)
	await get_tree().process_frame
	await get_tree().process_frame
	var captured: Array[String] = []
	worlds.WorldSelected.connect(func(world_name: String) -> void: captured.append(world_name))
	worlds.LoadAndShow()
	await get_tree().process_frame
	await get_tree().process_frame

	var card := _find(worlds, "WorldCard_ClickWorld") as Control
	var slow_card := _find(worlds, "WorldCard_SlowWorld") as Control
	assert_object(card).is_not_null()
	assert_object(slow_card).is_not_null()
	if card == null or slow_card == null:
		_remove_world("ClickWorld")
		_remove_world("SlowWorld")
		worlds.queue_free()
		return

	var point := card.get_global_rect().get_center()
	await _click(point)
	await get_tree().create_timer(DOUBLE_CLICK_WAIT).timeout
	await _click(point)
	await get_tree().process_frame
	assert_array(captured).contains_exactly(["ClickWorld"])

	var slow_point := slow_card.get_global_rect().get_center()
	await _click(slow_point)
	await get_tree().create_timer(SLOW_CLICK_WAIT).timeout
	await _click(slow_point)
	await get_tree().process_frame
	assert_array(captured).contains_exactly(["ClickWorld"])

	_remove_world("ClickWorld")
	_remove_world("SlowWorld")
	worlds.queue_free()
	await get_tree().process_frame
