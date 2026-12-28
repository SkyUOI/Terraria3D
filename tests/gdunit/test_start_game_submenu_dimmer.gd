extends GdUnitTestSuite

# Regression for UI-SUBMENU-BACKDROP-DIM-PARITY:
# Reference resources/references/UI.png shows the Select Player submenu over a heavily
# darkened title backdrop (background around RGB 6,6,25 with logo/landscape faintly
# visible behind the panel). UIManager creates a black SubmenuDimmer ColorRect between
# the title visuals and PlayerChoose/WorldChoose panels, visible with alpha 0.86 whenever
# a submenu is active and hidden/transparent on Main.

func test_submenu_dimmer_sits_between_title_backdrop_and_panels() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame

	var dimmer := menu.find_child("SubmenuDimmer", true, false) as ColorRect
	assert_object(dimmer).override_failure_message("SubmenuDimmer ColorRect missing").is_not_null()
	if dimmer == null:
		menu.queue_free()
		return
	var player_choose := menu.get_node("PlayerChoose") as Control
	var world_choose := menu.find_child("WorldChoose", true, false) as Control
	var ui = menu.get_node("UIManager")
	var background := menu.find_child("Background", true, false) as Control
	var logo := menu.find_child("Logo", true, false) as Node
	assert_object(player_choose).is_not_null()
	assert_object(world_choose).is_not_null()
	assert_object(background).is_not_null()
	assert_object(logo).is_not_null()
	if player_choose == null or world_choose == null or background == null or logo == null:
		menu.queue_free()
		return

	# Dimmer starts hidden on title, drawn above background/logo and below submenu panels.
	assert_bool(dimmer.size.x >= 1500.0 and dimmer.size.y >= 890.0).override_failure_message(
		"SubmenuDimmer must fill the 1536x900 window, got %s" % str(dimmer.size)).is_true()
	assert_bool(dimmer.visible).override_failure_message(
		"Title screen must not show the submenu dimmer").is_false()
	assert_float(float(dimmer.color.a)).is_equal_approx(0.0, 0.001)
	assert_bool(dimmer.get_index() > background.get_index()).override_failure_message(
		"Dimmer must draw above the title background").is_true()
	assert_bool(dimmer.get_index() > logo.get_index()).override_failure_message(
		"Dimmer must draw above the title logo").is_true()
	assert_bool(dimmer.get_index() < player_choose.get_index()).override_failure_message(
		"Dimmer must draw below PlayerChoose panel").is_true()
	assert_bool(dimmer.get_index() < world_choose.get_index()).override_failure_message(
		"Dimmer must draw below WorldChoose panel").is_true()
	assert_int(int(dimmer.mouse_filter)).override_failure_message(
		"Dimmer must ignore mouse input").is_equal(Control.MOUSE_FILTER_IGNORE)

	# Opening Single Player shows the dimmer with the reference-matched dark scrim.
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	assert_object(single).is_not_null()
	if single == null:
		menu.queue_free()
		return
	single.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(player_choose.visible).is_true()
	assert_bool(bool(ui.IsSubmenuDimmerVisibleForTest)).is_true()
	assert_float(float(ui.SubmenuDimmerAlphaForTest)).is_equal_approx(0.86, 0.001)
	assert_bool(dimmer.visible).is_true()
	assert_float(float(dimmer.color.a)).is_equal_approx(0.86, 0.001)
	assert_bool(dimmer.color.r <= 0.001 and dimmer.color.g <= 0.001 and dimmer.color.b <= 0.001
		).override_failure_message("Dimmer must be black").is_true()

	# WorldChoose keeps the dimmer active and above it; back to PlayerChoose still dimmed.
	ui.NavigateToWorldChooseForTest()
	await get_tree().process_frame
	assert_bool(world_choose.visible).is_true()
	assert_bool(bool(ui.IsSubmenuDimmerVisibleForTest)).is_true()
	ui.GoBack()
	await get_tree().process_frame
	assert_bool(player_choose.visible).is_true()
	assert_bool(bool(ui.IsSubmenuDimmerVisibleForTest)).is_true()

	# Reset to main hides/clears the dimmer and restores title buttons.
	ui.ResetToMain()
	await get_tree().process_frame
	assert_bool(dimmer.visible).override_failure_message(
		"ResetToMain must hide the submenu dimmer").is_false()
	assert_float(float(dimmer.color.a)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(ui.IsSubmenuDimmerVisibleForTest)).is_false()
	assert_bool(menu.get_node("MainButtons").visible).is_true()

	menu.queue_free()
	await get_tree().process_frame
