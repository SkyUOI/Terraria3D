extends GdUnitTestSuite

# Regression for UI-PLAYER-SELECT-RENAME-FAVORITE-DELETE:
# - Player cards expose Play / Favorite / Rename / Delete (including Rename icon
#   from baked vanilla UI/ButtonRename.png) with vanilla hover hint labels.
# - Favorite keeps the trash icon visible (alpha 0.8 vs 0.4) but delete is blocked
#   with UI.CannotDeleteFavorited; unfavorite allows delete.
# - Rename validates and persists the renamed save with data preserved; duplicate,
#   invalid names show localized errors; cancel/back closes the modal.
# - Delete uses vanilla UI.DeleteConfirmation Cancel/Delete flow.


func _write_player(name: String, difficulty: String = "Classic") -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	DirAccess.make_dir_recursive_absolute(dir)
	var path := dir.path_join(name + ".plr")
	var f := FileAccess.open(path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"Name": name,
		"Version": 1,
		"Difficulty": difficulty,
		"Health": 120,
		"HealthMax": 120,
		"Mana": 40,
		"ManaMax": 40,
		"IsFavorite": false,
		"MainInventory": [
			{"Id": "CopperShortsword", "Amount": 1},
			{"Id": "CopperPickaxe", "Amount": 1},
		],
	}))
	f.close()


func _player_path(name: String) -> String:
	return ProjectSettings.globalize_path("user://Players").path_join(name + ".plr")


func _clear_players() -> void:
	var dir := ProjectSettings.globalize_path("user://Players")
	if not DirAccess.dir_exists_absolute(dir):
		return
	for file in DirAccess.get_files_at(dir):
		if file.ends_with(".plr"):
			DirAccess.remove_absolute(dir.path_join(file))


func _find(node: Node, name: String) -> Node:
	return node.find_child(name, true, false)


func _card(choose: Node, player_name: String) -> Control:
	return _find(choose, "PlayerCard_" + player_name) as Control


func test_player_select_card_actions_rename_favorite_delete() -> void:
	_clear_players()
	_write_player("RenameMe", "Mediumcore")
	_write_player("TakenName")
	_write_player("FavTarget")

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
	var choose: Control = menu.get_node("PlayerChoose")
	assert_bool(choose.visible).is_true()

	# Vanilla action icon row present on cards.
	var card := _card(choose, "RenameMe")
	assert_object(card).override_failure_message("RenameMe card missing").is_not_null()
	if card == null:
		menu.queue_free()
		return
	var play_btn := _find(card, "CardPlay") as Button
	var fav_btn := _find(card, "CardFav") as Button
	var rename_btn := _find(card, "CardRename") as Button
	var delete_btn := _find(card, "CardDelete") as Button
	assert_object(play_btn).is_not_null()
	assert_object(fav_btn).is_not_null()
	assert_object(rename_btn).override_failure_message(
		"Vanilla Rename icon button missing from player card").is_not_null()
	assert_object(delete_btn).is_not_null()
	if rename_btn == null or fav_btn == null or delete_btn == null:
		menu.queue_free()
		return
	var rename_icon := rename_btn.find_child("Icon", true, false) as TextureRect
	assert_object(rename_icon).is_not_null()
	if rename_icon != null:
		assert_object(rename_icon.texture).override_failure_message(
			"Rename icon must use baked UI/ButtonRename texture").is_not_null()
	assert_float(fav_btn.modulate.a).is_equal_approx(0.4, 0.01)

	# Hover hint mirrors vanilla _buttonLabel.
	var hint := _find(card, "CardActionHint") as Label
	assert_object(hint).is_not_null()
	rename_btn.emit_signal("mouse_entered")
	await get_tree().process_frame
	if hint != null:
		assert_str(hint.text).is_equal(str(TranslationServer.translate("Main.UI.Rename")))
	rename_btn.emit_signal("mouse_exited")
	await get_tree().process_frame
	if hint != null:
		assert_str(hint.text).is_empty()

	# Rename dialog: invalid, duplicate, successful rename preserving data.
	rename_btn.emit_signal("pressed")
	await get_tree().process_frame
	var rename_view := _find(choose, "AuthenticRenameView") as Control
	var rename_input := _find(choose, "RenameInput") as LineEdit
	var rename_error := _find(choose, "RenameError") as Label
	var rename_submit := _find(choose, "RenameSubmit") as Button
	var rename_cancel := _find(choose, "RenameCancel") as Button
	assert_object(rename_view).override_failure_message("Rename dialog missing").is_not_null()
	assert_bool(rename_view.visible).is_true()
	assert_str(rename_input.text).is_equal("RenameMe")

	rename_input.text = "bad/name"
	rename_submit.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_true()
	assert_str(rename_error.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.PlayerCreate.RenameInvalid")))
	assert_bool(FileAccess.file_exists(_player_path("RenameMe"))).is_true()

	rename_input.text = "TakenName"
	rename_submit.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_true()
	assert_str(rename_error.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.PlayerCreate.RenameExists")))
	assert_bool(FileAccess.file_exists(_player_path("RenameMe"))).is_true()

	rename_input.text = "  RenamedHero  "
	rename_submit.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_player_path("RenameMe"))).override_failure_message(
		"Old save must be removed after rename").is_false()
	assert_bool(FileAccess.file_exists(_player_path("RenamedHero"))).override_failure_message(
		"Renamed save must exist").is_true()
	assert_object(_card(choose, "RenamedHero")).override_failure_message(
		"Renamed player card missing after refresh").is_not_null()
	var renamed_text := FileAccess.get_file_as_string(_player_path("RenamedHero"))
	assert_str(renamed_text).contains("\"RenamedHero\"")
	assert_str(renamed_text).contains("Mediumcore")
	assert_str(renamed_text).contains("CopperShortsword")
	assert_str(renamed_text).contains("120")

	# Cancel path and Back closing modal.
	var renamed_card := _card(choose, "RenamedHero")
	var renamed_rename := _find(renamed_card, "CardRename") as Button
	renamed_rename.emit_signal("pressed")
	await get_tree().process_frame
	rename_input.text = "ShouldNotPersist"
	rename_cancel.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_player_path("ShouldNotPersist"))).is_false()
	renamed_rename.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_true()
	choose.OnBackPressed()
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_false()
	assert_bool(choose.visible).override_failure_message(
		"Back should close the rename modal instead of leaving character select").is_true()

	# Favorite toggling: alpha 0.8, delete icon stays visible but blocked.
	var fav_card := _card(choose, "FavTarget")
	var fav_target_fav := _find(fav_card, "CardFav") as Button
	fav_target_fav.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	fav_card = _card(choose, "FavTarget")
	var fav_on := _find(fav_card, "CardFav") as Button
	assert_float(fav_on.modulate.a).is_equal_approx(0.8, 0.01)
	var fav_delete := _find(fav_card, "CardDelete") as Button
	assert_object(fav_delete).override_failure_message(
		"Favorite player must keep the Delete button visible").is_not_null()
	var fav_hint := _find(fav_card, "CardActionHint") as Label
	fav_delete.emit_signal("mouse_entered")
	await get_tree().process_frame
	assert_str(fav_hint.text).is_equal(
		str(TranslationServer.translate("Main.UI.CannotDeleteFavorited")))
	fav_delete.emit_signal("pressed")
	await get_tree().process_frame
	var delete_view := _find(choose, "AuthenticDeleteView") as Control
	assert_bool(delete_view.visible).override_failure_message(
		"Favorite trash click must not open delete confirmation").is_false()
	assert_bool(FileAccess.file_exists(_player_path("FavTarget"))).is_true()

	# Unfavorite -> delete confirmation Cancel then Confirm.
	fav_on.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	fav_card = _card(choose, "FavTarget")
	var unfav_delete := _find(fav_card, "CardDelete") as Button
	unfav_delete.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(delete_view.visible).override_failure_message(
		"Delete should open vanilla confirmation dialog").is_true()
	var delete_msg := _find(choose, "DeleteMessage") as Label
	assert_str(delete_msg.text).contains("FavTarget")
	var delete_cancel := _find(choose, "DeleteCancel") as Button
	delete_cancel.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(delete_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_player_path("FavTarget"))).is_true()
	unfav_delete.emit_signal("pressed")
	await get_tree().process_frame
	var delete_confirm := _find(choose, "DeleteConfirm") as Button
	delete_confirm.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(delete_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_player_path("FavTarget"))).is_false()
	assert_object(_card(choose, "FavTarget")).is_null()

	_clear_players()
	menu.queue_free()
	await get_tree().process_frame
