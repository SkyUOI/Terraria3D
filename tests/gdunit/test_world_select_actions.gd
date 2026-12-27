extends GdUnitTestSuite

# Regression for UI-WORLD-SELECT-RENAME-FAVORITE-DELETE:
# - World cards expose Play/Favorite/Seed/Rename/Delete with vanilla hover hints and
#   baked UI/ButtonRename texture.
# - Rename validates/duplicates and WorldFile.RenameWorld moves .wld + data folder,
#   updates WorldName, preserves seed/state and removes old files.
# - Favorite alpha 0.8/0.4; favorite trash stays visible but blocked with
#   UI.CannotDeleteFavorited; non-favorite delete uses Cancel/Delete confirmation.
# - RefreshWorldList keeps stable WorldCard_<name> node names.

const WORLDS := ["RenameWorld", "TakenWorld", "FavWorld"]


func _world_dir(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name)


func _wld_path(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")


func _cleanup_world(name: String) -> void:
	var dir := _world_dir(name)
	if DirAccess.dir_exists_absolute(dir):
		DirAccess.remove_absolute(dir)
	var wld := _wld_path(name)
	if FileAccess.file_exists(wld):
		DirAccess.remove_absolute(wld)
	var state := dir.path_join("world_state.json")
	if FileAccess.file_exists(state):
		DirAccess.remove_absolute(state)


func _write_world(name: String, evil: String = "Corruption") -> void:
	var wld := _wld_path(name)
	DirAccess.make_dir_recursive_absolute(wld.get_base_dir())
	var f := FileAccess.open(wld, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": evil,
		"DrunkWorld": false,
		"GetGoodWorld": false,
		"RemixWorld": false,
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()
	var dir := _world_dir(name)
	DirAccess.make_dir_recursive_absolute(dir.path_join("Chunks"))
	var sf := FileAccess.open(dir.path_join("world_state.json"), FileAccess.WRITE)
	sf.store_string("{\"IsHardmode\":true,\"Marker\":\"keepme\"}")
	sf.close()
	var cf := FileAccess.open(dir.path_join("Chunks").path_join("0_0_0.chunk"), FileAccess.WRITE)
	cf.store_string("chunkdata")
	cf.close()


func _find(node: Node, name: String) -> Node:
	return node.find_child(name, true, false)


func _card(worlds: Node, world_name: String) -> Control:
	return _find(worlds, "WorldCard_" + world_name) as Control


func test_world_select_card_actions_rename_favorite_delete() -> void:
	for w in WORLDS:
		_cleanup_world(w)
		_cleanup_world("RenamedWorld")
		_cleanup_world("ShouldNotPersist")
	for w in WORLDS:
		_write_world(w)

	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	menu.find_child("Mask", true, false).visible = false
	var worlds: Control = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await get_tree().process_frame
	await get_tree().process_frame

	var card := _card(worlds, "RenameWorld")
	assert_object(card).override_failure_message("RenameWorld card missing").is_not_null()
	if card == null:
		menu.queue_free()
		return
	assert_object(_find(card, "CardPlay")).is_not_null()
	var fav_btn := _find(card, "CardFav") as Button
	var rename_btn := _find(card, "CardRename") as Button
	var delete_btn := _find(card, "CardDelete") as Button
	assert_object(_find(card, "CardSeed")).is_not_null()
	assert_object(fav_btn).is_not_null()
	assert_object(rename_btn).override_failure_message(
		"World card Rename button missing").is_not_null()
	assert_object(delete_btn).is_not_null()
	if rename_btn == null or fav_btn == null or delete_btn == null:
		menu.queue_free()
		return
	var icon := rename_btn.find_child("Icon", true, false) as TextureRect
	assert_object(icon).is_not_null()
	if icon != null:
		assert_object(icon.texture).is_not_null()
	assert_float(fav_btn.modulate.a).is_equal_approx(0.4, 0.01)

	var hint := _find(card, "CardActionHint") as Label
	rename_btn.emit_signal("mouse_entered")
	await get_tree().process_frame
	assert_str(hint.text).is_equal(str(TranslationServer.translate("Main.UI.Rename")))
	rename_btn.emit_signal("mouse_exited")
	await get_tree().process_frame
	assert_str(hint.text).is_empty()

	rename_btn.emit_signal("pressed")
	await get_tree().process_frame
	var rename_view := _find(worlds, "AuthenticRenameView") as Control
	var rename_input := _find(worlds, "RenameInput") as LineEdit
	var rename_error := _find(worlds, "RenameError") as Label
	var rename_submit := _find(worlds, "RenameSubmit") as Button
	var rename_cancel := _find(worlds, "RenameCancel") as Button
	assert_bool(rename_view.visible).is_true()
	assert_str(rename_input.text).is_equal("RenameWorld")

	rename_input.text = "bad/name"
	rename_submit.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_true()
	assert_str(rename_error.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.WorldCreate.RenameInvalid")))
	assert_bool(FileAccess.file_exists(_wld_path("RenameWorld"))).is_true()

	rename_input.text = "TakenWorld"
	rename_submit.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_true()
	assert_str(rename_error.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.WorldCreate.RenameExists")))
	assert_bool(FileAccess.file_exists(_wld_path("RenameWorld"))).is_true()

	rename_input.text = "  RenamedWorld  "
	rename_submit.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_wld_path("RenameWorld"))).is_false()
	assert_bool(FileAccess.file_exists(_wld_path("RenamedWorld"))).is_true()
	assert_bool(DirAccess.dir_exists_absolute(_world_dir("RenameWorld"))).is_false()
	assert_bool(FileAccess.file_exists(_world_dir("RenamedWorld").path_join("world_state.json"))).is_true()
	assert_bool(FileAccess.file_exists(_world_dir("RenamedWorld").path_join("Chunks").path_join("0_0_0.chunk"))).is_true()
	var state_text := FileAccess.get_file_as_string(_world_dir("RenamedWorld").path_join("world_state.json"))
	assert_str(state_text).contains("keepme")
	var renamed_wld := FileAccess.get_file_as_string(_wld_path("RenamedWorld"))
	assert_str(renamed_wld).contains("\"WorldName\":\"RenamedWorld\"")
	assert_str(renamed_wld).contains("\"Seed\":2026")
	assert_object(_card(worlds, "RenamedWorld")).override_failure_message(
		"Renamed world card missing after refresh").is_not_null()
	assert_object(_card(worlds, "TakenWorld")).override_failure_message(
		"Other world cards must keep stable names after refresh").is_not_null()

	var renamed_card := _card(worlds, "RenamedWorld")
	var renamed_rename := _find(renamed_card, "CardRename") as Button
	renamed_rename.emit_signal("pressed")
	await get_tree().process_frame
	rename_input.text = "ShouldNotPersist"
	rename_cancel.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_wld_path("ShouldNotPersist"))).is_false()
	renamed_rename.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_true()
	worlds.OnBackPressed()
	await get_tree().process_frame
	assert_bool(rename_view.visible).is_false()

	var fav_card := _card(worlds, "FavWorld")
	var fav_btn2 := _find(fav_card, "CardFav") as Button
	fav_btn2.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	fav_card = _card(worlds, "FavWorld")
	var fav_on := _find(fav_card, "CardFav") as Button
	assert_float(fav_on.modulate.a).is_equal_approx(0.8, 0.01)
	var fav_del := _find(fav_card, "CardDelete") as Button
	assert_object(fav_del).override_failure_message(
		"Favorite world must keep Delete visible").is_not_null()
	var fav_hint := _find(fav_card, "CardActionHint") as Label
	fav_del.emit_signal("mouse_entered")
	await get_tree().process_frame
	assert_str(fav_hint.text).is_equal(
		str(TranslationServer.translate("Main.UI.CannotDeleteFavorited")))
	fav_del.emit_signal("pressed")
	await get_tree().process_frame
	var delete_view := _find(worlds, "AuthenticDeleteView") as Control
	assert_bool(delete_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_wld_path("FavWorld"))).is_true()

	fav_on.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	fav_card = _card(worlds, "FavWorld")
	var unfav_del := _find(fav_card, "CardDelete") as Button
	unfav_del.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(delete_view.visible).is_true()
	var msg := _find(worlds, "DeleteMessage") as Label
	assert_str(msg.text).contains("FavWorld")
	var cancel_btn := _find(worlds, "DeleteCancel") as Button
	cancel_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(delete_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_wld_path("FavWorld"))).is_true()
	unfav_del.emit_signal("pressed")
	await get_tree().process_frame
	var confirm_btn := _find(worlds, "DeleteConfirm") as Button
	confirm_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(delete_view.visible).is_false()
	assert_bool(FileAccess.file_exists(_wld_path("FavWorld"))).is_false()
	assert_bool(DirAccess.dir_exists_absolute(_world_dir("FavWorld"))).is_false()
	assert_object(_card(worlds, "FavWorld")).is_null()

	for w in WORLDS:
		_cleanup_world(w)
	_cleanup_world("RenamedWorld")
	menu.queue_free()
	await get_tree().process_frame
