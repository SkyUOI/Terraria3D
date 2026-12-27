extends GdUnitTestSuite

# Regression for UI-PLAYER-SELECT-CARD-LAYOUT-PARITY:
# Reference resources/references/UI.png lays out each Select Player card with a compact
# square portrait at top-left beside name/divider/stats, and a full-width bottom action
# row (Play/Favorite/Rename left, Delete far right) starting beneath the portrait.


func _write_player(name: String, difficulty: String = "Classic", favorite: bool = false) -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	DirAccess.make_dir_recursive_absolute(dir)
	var path := dir.path_join(name + ".plr")
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"Name": name,
		"Version": 1,
		"Difficulty": difficulty,
		"Health": 400,
		"HealthMax": 400,
		"Mana": 200,
		"ManaMax": 200,
		"IsFavorite": favorite,
		"PlayTimeSeconds": 10020,
		"MainInventory": [{"Id": "CopperShortsword", "Amount": 1}],
	}))
	f.close()


func _clear_players() -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	if not DirAccess.dir_exists_absolute(dir):
		return
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(".plr"):
			DirAccess.remove_absolute(dir.path_join(file))


func _find(node: Node, name: String) -> Node:
	return node.find_child(name, true, false)


func test_player_select_card_two_row_reference_layout() -> void:
	_clear_players()
	_write_player("LayoutOne", "Classic", true)
	_write_player("LayoutTwo", "Hardcore")

	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	single.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	var choose: Control = menu.get_node("PlayerChoose")
	assert_bool(choose.visible).is_true()

	var card := _find(choose, "PlayerCard_LayoutOne") as Control
	assert_object(card).override_failure_message("LayoutOne card missing").is_not_null()
	if card == null:
		_clear_players()
		menu.queue_free()
		return

	var layout := _find(card, "CardLayout") as VBoxContainer
	var top_row := _find(card, "CardTopRow") as HBoxContainer
	var actions := _find(card, "CardActions") as HBoxContainer
	var portrait := _find(card, "CardPortrait") as Control
	var play_btn := _find(card, "CardPlay") as Button
	var fav_btn := _find(card, "CardFav") as Button
	var rename_btn := _find(card, "CardRename") as Button
	var delete_btn := _find(card, "CardDelete") as Button
	assert_object(layout).override_failure_message("CardLayout VBox missing").is_not_null()
	assert_object(top_row).override_failure_message("CardTopRow missing").is_not_null()
	assert_object(actions).override_failure_message("CardActions row missing").is_not_null()
	assert_object(portrait).override_failure_message("CardPortrait frame missing").is_not_null()
	assert_object(play_btn).is_not_null()
	assert_object(fav_btn).is_not_null()
	assert_object(rename_btn).is_not_null()
	assert_object(delete_btn).is_not_null()
	if layout == null or top_row == null or actions == null or portrait == null \
			or play_btn == null or fav_btn == null or rename_btn == null or delete_btn == null:
		_clear_players()
		menu.queue_free()
		return

	# Row structure: top row (portrait + info column) above full-width action row.
	assert_int(layout.get_child_count()).is_equal(2)
	assert_bool(top_row.get_parent() == layout).is_true()
	assert_bool(actions.get_parent() == layout).is_true()
	assert_bool(portrait.get_parent() == top_row).is_true()
	assert_bool(play_btn.get_parent() == actions).is_true()
	assert_bool(fav_btn.get_parent() == actions).is_true()
	assert_bool(rename_btn.get_parent() == actions).is_true()
	assert_bool(delete_btn.get_parent() == actions).is_true()
	assert_bool(_find(card, "CardCloud") == null).override_failure_message(
		"Cloud button stays omitted while no cloud service exists").is_true()

	# Compact square portrait portal (~54x54) instead of old tall 62x76 box.
	var p_size: Vector2 = portrait.size
	assert_bool(p_size.x >= 52.0 and p_size.x <= 60.0).override_failure_message(
		"Portrait width should be ~54px, got %s" % str(p_size)).is_true()
	assert_bool(p_size.y >= 50.0 and p_size.y <= 62.0).override_failure_message(
		"Portrait height should be ~54px, got %s" % str(p_size)).is_true()
	assert_bool(absf(p_size.x - p_size.y) <= 10.0).override_failure_message(
		"Portrait portal should read as square in reference layout, got %s" % str(p_size)).is_true()

	# Action row sits below the portrait and spans the card content width.
	assert_bool(actions.global_position.y >= portrait.global_position.y + portrait.size.y - 2.0) \
		.override_failure_message(
			"Action row must be below portrait: actions=%s portrait=%s" % [
				str(actions.global_position), str(portrait.global_position)]).is_true()
	assert_bool(absf(actions.global_position.x - portrait.global_position.x) <= 2.0) \
		.override_failure_message(
			"Action row must start at card content left under portrait: actions_x=%f portrait_x=%f" % [
				actions.global_position.x, portrait.global_position.x]).is_true()
	assert_bool(actions.size.x >= portrait.size.x * 4.0).override_failure_message(
		"Action row should span the full card width, got %f" % actions.size.x).is_true()

	# Reference order: Play, Favorite, Rename left; Delete far right.
	assert_bool(play_btn.global_position.x < fav_btn.global_position.x).is_true()
	assert_bool(fav_btn.global_position.x < rename_btn.global_position.x).is_true()
	assert_bool(rename_btn.global_position.x < delete_btn.global_position.x).is_true()
	var action_right: float = actions.global_position.x + actions.size.x
	var delete_right: float = delete_btn.global_position.x + delete_btn.size.x
	assert_bool(absf(action_right - delete_right) <= 4.0).override_failure_message(
		"Delete icon must sit at the far right of the action row").is_true()
	assert_bool(play_btn.size.x >= 24.0 and play_btn.size.y >= 24.0).is_true()

	# Card stays compact (~96px) like reference cards.
	assert_bool(card.size.y >= 90.0 and card.size.y <= 108.0).override_failure_message(
		"Card height should match compact reference card, got %f" % card.size.y).is_true()

	# Hover hint still lives in the action row between Rename and Delete.
	var hint := _find(card, "CardActionHint") as Label
	assert_object(hint).is_not_null()
	if hint != null:
		assert_bool(hint.get_parent() == actions).is_true()
		assert_bool(hint.global_position.x >= rename_btn.global_position.x + rename_btn.size.x - 1.0).is_true()

	_clear_players()
	menu.queue_free()
	await get_tree().process_frame
