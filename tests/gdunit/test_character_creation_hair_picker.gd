extends GdUnitTestSuite

# Regression for COM-CHARACTER-CREATION-HAIR-PICKER-BATCH:
# - Character creation Hair tab uses a ScrollContainer + 10-column grid of all
#   vanilla 213 base hairstyles (UICharacterCreation/UIHairStyleButton layout).
# - Unlockable hairstyles (Martians/Moon Lord/Plantera) stay absent from creation.
# - Selecting a style updates the title/preview/highlight without resetting scroll
#   and does not rebuild the 213 buttons.

func _find_button(node: Node, name: String) -> Button:
	return node.find_child(name, true, false) as Button

func test_character_creation_hair_grid_has_213_base_styles_and_scrolls() -> void:
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	assert_object(single).is_not_null()
	if single == null:
		menu.queue_free()
		return
	single.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var choose = menu.get_node("PlayerChoose")
	var new_btn := _find_button(choose, "NewButton")
	assert_object(new_btn).override_failure_message("Missing PlayerChoose NewButton").is_not_null()
	if new_btn == null:
		menu.queue_free()
		return
	new_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var hair_tab := _find_button(choose, "CharTab_2")
	assert_object(hair_tab).override_failure_message("Missing hair category tab CharTab_2").is_not_null()
	if hair_tab == null:
		menu.queue_free()
		return
	hair_tab.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(choose.HairButtonCountForTest)).is_equal(213)
	var scroll := choose.find_child("HairStyleScroll", true, false) as ScrollContainer
	var grid := choose.find_child("HairStyleGrid", true, false) as GridContainer
	assert_object(scroll).override_failure_message("Missing HairStyleScroll container").is_not_null()
	assert_object(grid).override_failure_message("Missing HairStyleGrid").is_not_null()
	if scroll == null or grid == null:
		menu.queue_free()
		return
	assert_int(grid.columns).is_equal(10)
	assert_int(grid.get_child_count()).is_equal(213)
	assert_object(choose.find_child("Hair_1", true, false)).is_not_null()
	assert_object(choose.find_child("Hair_228", true, false)).is_not_null()
	for locked_texture_id in [124, 125, 126, 127, 128, 129, 130, 131, 132, 133, 134, 146, 163, 164, 165]:
		assert_bool(choose.find_child("Hair_%d" % locked_texture_id, true, false) == null).override_failure_message(
			"Character creation must not expose unlockable hair_%d" % locked_texture_id).is_true()
	var preview_btn := choose.find_child("Hair_1", true, false) as Button
	assert_object(preview_btn).is_not_null()
	if preview_btn != null:
		assert_object(preview_btn.find_child("Preview", true, false)).is_not_null()
		assert_int(int(preview_btn.get_meta("hair_texture_id"))).is_equal(1)
	assert_int(int(choose.SelectedHairStyleForTest)).is_equal(1)
	scroll.scroll_vertical = 400
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(scroll.get_v_scroll_bar().max_value > scroll.size.y).override_failure_message(
		"213 hairstyle grid should exceed the scroll viewport").is_true()
	var scrolled := scroll.scroll_vertical
	assert_bool(scrolled > 0).override_failure_message("HairStyleScroll should scroll down").is_true()

	var far_btn := choose.find_child("Hair_228", true, false) as Button
	assert_object(far_btn).is_not_null()
	if far_btn != null:
		far_btn.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
	assert_int(int(choose.SelectedHairStyleForTest)).is_equal(228)
	assert_int(int(choose.HairButtonCountForTest)).is_equal(213)
	assert_int(scroll.scroll_vertical).override_failure_message(
		"Selecting a hairstyle must not reset the scroll list").is_equal(scrolled)

	var color_tab := _find_button(choose, "CharTab_3")
	if color_tab != null:
		color_tab.emit_signal("pressed")
		await get_tree().process_frame
	hair_tab = _find_button(choose, "CharTab_2")
	if hair_tab != null:
		hair_tab.emit_signal("pressed")
		await get_tree().process_frame
		await get_tree().process_frame
	assert_int(int(choose.HairButtonCountForTest)).is_equal(213)

	menu.queue_free()
	await get_tree().process_frame
