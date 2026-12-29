extends GdUnitTestSuite

# Regression suite for vanilla world creation (UIWorldLoad + UIGenProgressBar + GameTipsDisplay),
# world entry (Main.menuMode == 10), and the 4th "Infinite" world size option:
# - World creation dialog exposes Small / Medium / Large / Infinite with Infinite icon,
#   preview layer, localized label & description.
# - Clicking Create switches to WorldGenLoadView (un-dimmed live title backdrop), loads all
#   vanilla WorldGen bar textures, runs multi-pass WorldGenRunner, persists blueprint metadata
#   in .wld, and returns to WorldChoose with the new world card showing "<Size> World".
# - Pressing Esc during world creation switches header to Main.UI.Canceling, aborts cleanly,
#   and leaves no partial .wld behind.
# - Secret seed easter eggs (Not the Bees, For the Worthy, Celebrationmk10) transform header/tips.
# - Clicking Play switches to WorldEnterLoadView (vanilla menuMode == 10 centered Death_Text
#   at y=300 + sliding bottom GameTips, un-dimmed title backdrop), asynchronously loads main.tscn,
#   streams spawn chunks, and hands off CurrentScene to Main cleanly.

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _wld_path(name: String) -> String:
	return ProjectSettings.globalize_path("user://Worlds").path_join(name + ".wld")


func _cleanup_world(name: String) -> void:
	var dir := ProjectSettings.globalize_path("user://Worlds").path_join(name)
	if DirAccess.dir_exists_absolute(dir):
		for sub in ["Chunks", "Maps"]:
			var sd := dir.path_join(sub)
			if DirAccess.dir_exists_absolute(sd):
				DirAccess.remove_absolute(sd)
		var st := dir.path_join("world_state.json")
		if FileAccess.file_exists(st):
			DirAccess.remove_absolute(st)
		DirAccess.remove_absolute(dir)
	var wld := _wld_path(name)
	if FileAccess.file_exists(wld):
		DirAccess.remove_absolute(wld)


func _open_menu(view_size: Vector2i = Vector2i(1536, 900)) -> Node:
	get_tree().root.size = view_size
	await get_tree().process_frame
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await get_tree().process_frame
	await get_tree().process_frame
	return menu


func test_world_creation_progress_bar_and_infinite_option() -> void:
	var world_name := "GenInfiniteTest"
	_cleanup_world(world_name)

	var menu := await _open_menu(Vector2i(1536, 900))
	menu.WorldGenMinPassMsForTest = 0
	var ui = menu.get_node("UIManager")
	var worlds: Control = menu.get_node("WorldChoose")
	var gen_view: Control = menu.WorldGenLoadView
	var bar: Control = gen_view.ProgressBar
	assert_bool(bool(bar.HasAllTexturesLoaded)).override_failure_message(
		"All 4 vanilla UI/WorldGen bar textures must load from resources/images/").is_true()

	# Navigate properly via UIManager -> WorldChoose -> New World.
	worlds.LoadAndShow()
	ui.NavigateToWorldChooseForTest()
	worlds.OnNewWorldPressed()
	await get_tree().process_frame

	# Verify Infinite size button exists, selects properly, updates description and preview.
	var inf_btn := worlds.find_child("Size_Infinite", true, false) as Button
	assert_object(inf_btn).is_not_null()
	inf_btn.emit_signal("pressed")
	await get_tree().process_frame
	var desc := worlds.find_child("DescriptionLabel", true, false) as Label
	assert_str(desc.text).is_equal(str(TranslationServer.translate("Main.Terraria3D.WorldCreate.WorldDescriptionSizeInfinite")))

	# Fill world name and start creation -> must transition to vanilla UIWorldLoad screen.
	var name_input := worlds.find_child("NameInput", true, false) as LineEdit
	name_input.text = world_name
	var seed_input := worlds.find_child("SeedInput", true, false) as LineEdit
	seed_input.text = "20261229"
	worlds.OnCreateConfirm()
	await get_tree().process_frame

	# During generation (or preview), dimmer is hidden and bar matches vanilla 612x70 at y=370.
	assert_bool(gen_view.visible or FileAccess.file_exists(_wld_path(world_name))).is_true()
	if gen_view.visible:
		assert_bool(bool(ui.IsSubmenuDimmerVisibleForTest)).override_failure_message(
			"Vanilla UIWorldLoad must keep the live title backdrop un-dimmed").is_false()
		var rect := bar.get_global_rect()
		assert_float(rect.position.x).is_equal_approx((1536.0 - 612.0) * 0.5, 1.0)
		assert_float(rect.position.y).is_equal_approx(370.0, 1.0)
		assert_float(rect.size.x).is_equal_approx(612.0, 0.8)
		assert_float(rect.size.y).is_equal_approx(70.0, 0.8)

	# Wait for background multi-pass generation to complete cleanly.
	var finished := false
	for _i in range(600):
		await get_tree().process_frame
		if not gen_view.visible and FileAccess.file_exists(_wld_path(world_name)):
			finished = true
			break
	assert_bool(finished).override_failure_message("World generation did not complete in time").is_true()

	# Verify persisted .wld blueprint summary and WorldChoose card size pill.
	var json_text := FileAccess.get_file_as_string(_wld_path(world_name))
	var parsed = JSON.parse_string(json_text)
	assert_bool(parsed is Dictionary).is_true()
	assert_str(str(parsed.get("WorldSize", ""))).is_equal("Infinite")
	assert_bool(bool(parsed.get("BlueprintGenerated", false))).is_true()
	assert_int(int(parsed.get("PrewarmedChunkCount", 0))).is_greater(0)

	var card := worlds.find_child("WorldCard_" + world_name, true, false) as Control
	assert_object(card).override_failure_message("Created Infinite world card missing in WorldChoose").is_not_null()
	var expected_size_text := str(TranslationServer.translate("Main.UI.WorldSizeFormat")).replace("{0}", str(
		TranslationServer.translate("Main.Terraria3D.WorldCreate.WorldSizeInfinite")))
	var found_size_label := false
	for child in card.find_children("*", "Label", true, false):
		if (child as Label).text == expected_size_text:
			found_size_label = true
			break
	assert_bool(found_size_label).override_failure_message(
		"World card must display '%s'" % expected_size_text).is_true()

	menu.queue_free()
	await get_tree().process_frame
	_cleanup_world(world_name)


func test_world_creation_cancel_and_secret_seed_easter_eggs() -> void:
	var cancel_name := "CancelGenWorld"
	_cleanup_world(cancel_name)

	var menu := await _open_menu(Vector2i(1280, 720))
	menu.WorldGenMinPassMsForTest = 120
	var ui = menu.get_node("UIManager")
	var worlds: Control = menu.get_node("WorldChoose")
	var gen_view: Control = menu.WorldGenLoadView

	worlds.LoadAndShow()
	ui.NavigateToWorldChooseForTest()
	worlds.OnNewWorldPressed()
	await get_tree().process_frame
	(worlds.find_child("NameInput", true, false) as LineEdit).text = cancel_name
	worlds.OnCreateConfirm()
	await get_tree().process_frame
	assert_bool(gen_view.visible).is_true()

	# Cancel mid-generation: must abort and leave no .wld file on disk.
	gen_view.RequestCancel()
	var aborted := false
	for _i in range(240):
		await get_tree().process_frame
		if not gen_view.visible:
			aborted = true
			break
	assert_bool(aborted).override_failure_message("Cancelled world generation did not exit").is_true()
	assert_bool(FileAccess.file_exists(_wld_path(cancel_name))).override_failure_message(
		"Cancelled world generation must not leave a .wld file behind").is_false()

	# Secret seed UIWorldLoad header/tip easter eggs + responsive layout across viewports.
	gen_view.PreviewStateForTest("Legacy.LegacyWorldGen.0", 0.5, 0.75, "Crimson", false, false, true, false, "Game.LoadingTips_Default.1")
	await get_tree().process_frame
	assert_str(str(gen_view.HeaderTextForTest)).is_equal(
		str(TranslationServer.translate("Main.UI.WorldGenEasterEgg_GeneratingBees")))

	gen_view.PreviewStateForTest("Legacy.LegacyWorldGen.0", 0.5, 0.75, "Corruption", false, true, false, false, "Game.LoadingTips_Default.1")
	await get_tree().process_frame
	var orig := str(TranslationServer.translate("Legacy.LegacyWorldGen.0"))
	var reversed := ""
	for i in range(orig.length() - 1, -1, -1):
		reversed += orig.substr(i, 1)
	assert_str(str(gen_view.HeaderTextForTest)).is_equal(reversed)

	# Verify bar Top interpolation at 1024x768 -> 370px.
	get_tree().root.size = Vector2i(1024, 768)
	await get_tree().process_frame
	await get_tree().process_frame
	var gen_bar := gen_view.ProgressBar as Control
	var rect: Rect2 = gen_bar.get_global_rect()
	assert_float(rect.position.x).is_equal_approx((1024.0 - 612.0) * 0.5, 1.0)
	assert_float(rect.position.y).is_equal_approx(370.0, 1.0)

	menu.queue_free()
	await get_tree().process_frame
	get_tree().root.size = Vector2i(1536, 900)
	_cleanup_world(cancel_name)


func test_world_entry_vanilla_menu_mode_10_loads_and_hands_off_to_main() -> void:
	var world_name := "EntryLoadTestWorld"
	_cleanup_world(world_name)

	var wld_path := _wld_path(world_name)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var wf := FileAccess.open(wld_path, FileAccess.WRITE)
	wf.store_string(JSON.stringify({
		"WorldName": world_name,
		"Seed": 777123,
		"WorldSize": "Small",
		"Difficulty": "Classic",
		"WorldEvil": "Corruption",
	}))
	wf.close()

	var menu := await _open_menu(Vector2i(1536, 900))
	var ui = menu.get_node("UIManager")
	var worlds: Control = menu.get_node("WorldChoose")
	var enter_view: Control = menu.WorldEnterLoadView

	# Verify exact vanilla menuMode == 10 layout on preview first (y = 300, un-dimmed, tips at H-150).
	enter_view.PreviewStateForTest("Legacy.LegacyWorldGen.51", 42, "Game.LoadingTips_Default.5")
	await get_tree().process_frame
	var lbl := enter_view.StatusLabel as Label
	assert_float(lbl.get_global_rect().position.y).is_equal_approx(300.0, 1.0)
	assert_str(lbl.text).contains("42%")
	assert_str(str(enter_view.Tips.DisplayedText)).is_not_empty()
	enter_view.hide()

	# Now run real async world entry by triggering OnWorldSelected.
	worlds.LoadAndShow()
	ui.NavigateToWorldChooseForTest()
	menu.OnWorldSelected(world_name)
	await get_tree().process_frame
	assert_bool(enter_view.visible).override_failure_message(
		"WorldEnterLoadView must appear immediately when entering a world").is_true()
	assert_bool(bool(ui.IsSubmenuDimmerVisibleForTest)).override_failure_message(
		"Vanilla menuMode == 10 must keep live title backdrop un-dimmed").is_false()
	assert_bool(str(enter_view.StatusTextForTest).contains("%")).is_true()

	# Wait for threaded scene load + spawn streaming + clean handoff to Main.
	var entered_main: Node = null
	for _i in range(600):
		await get_tree().process_frame
		var cur := get_tree().current_scene
		if cur != null and cur != menu and cur.name == "Main":
			entered_main = cur
			break

	assert_object(entered_main).override_failure_message(
		"WorldEnterLoadView did not hand off CurrentScene to Main").is_not_null()
	if entered_main != null:
		assert_str(str(entered_main.WorldName)).is_equal(world_name)
		assert_str(str(entered_main.WorldSize)).is_equal("Small")
		assert_bool(entered_main.get_node("MainGameUI").visible).is_true()
		await Helper.dispose_world(self, entered_main)
	if is_instance_valid(menu):
		menu.queue_free()
		await get_tree().process_frame
	_cleanup_world(world_name)
