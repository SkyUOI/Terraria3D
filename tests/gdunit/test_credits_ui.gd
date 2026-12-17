extends GdUnitTestSuite


func _open_credits() -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	menu.get_node("Mask").hide()
	menu.get_node("MainButtons/Credits").emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	return [menu, menu.get_node("CreditsPanel")]


func test_credits_view_vanilla_layout_autoscroll_and_back() -> void:
	var holder: Array = await _open_credits()
	var menu: Node = holder[0]
	var panel: Control = holder[1]
	assert_bool(panel.visible).is_true()
	var view := panel.find_child("CreditsView", true, false) as Control
	assert_object(view).override_failure_message("Missing CreditsView").is_not_null()
	var title := view.find_child("CreditsTitle", true, false) as Label
	var thanks := view.find_child("CreditsThanks", true, false) as Label
	var hint := view.find_child("CreditsScrollHint", true, false) as Label
	var scroll := view.find_child("CreditsScroll", true, false) as ScrollContainer
	var content := view.find_child("CreditsContent", true, false) as VBoxContainer
	var back := view.find_child("CreditsBackButton", true, false) as Button
	assert_object(title).is_not_null()
	assert_object(thanks).is_not_null()
	assert_object(hint).is_not_null()
	assert_object(scroll).is_not_null()
	assert_object(content).is_not_null()
	assert_object(back).is_not_null()
	assert_str(title.text).is_equal(str(TranslationServer.translate("Main.Terraria3D.UI.CreditsTitle")))
	assert_str(thanks.text).is_equal(str(TranslationServer.translate("Main.Terraria3D.UI.CreditsThanks")))
	assert_str(hint.text).is_equal(str(TranslationServer.translate("Main.Terraria3D.UI.CreditsScrollHint")))
	assert_bool(str(title.text) != "Main.Terraria3D.UI.CreditsTitle").is_true()
	assert_int(content.get_child_count()).override_failure_message(
		"Credits content should be split into heading/body/spacer sections").is_greater(6)

	# Vanilla UIPanel-style background/border and title tab exist behind the scroll area.
	var panel_box := view.find_child("CreditsPanelBox", true, false) as Control
	assert_object(panel_box).is_not_null()
	var border_count := 0
	for nine in panel_box.find_children("*", "NinePatchRect", true, false):
		if str((nine as NinePatchRect).texture.resource_path.get_file()) == "PanelBorder.png":
			border_count += 1
	assert_int(border_count).is_equal(1)
	var viewport := get_tree().root.get_visible_rect()
	assert_bool(viewport.encloses(panel_box.get_global_rect())).override_failure_message(
		"Credits panel must fit viewport").is_true()
	assert_bool(viewport.encloses(back.get_global_rect())).override_failure_message(
		"Credits back button must fit viewport").is_true()
	assert_bool(viewport.encloses(view.find_child("CreditsTitlePanel", true, false).get_global_rect())).is_true()

	# Auto-scroll advances upward; manual offset clamps to [0, MaxScroll].
	view.AutoScroll = false
	view.ResetScroll()
	await get_tree().process_frame
	assert_bool(absf(float(view.ScrollOffset)) < 1.0).is_true()
	var max_scroll: int = int(view.MaxScroll)
	assert_int(max_scroll).is_greater(0)
	view.AutoScroll = true
	await get_tree().create_timer(0.4).timeout
	var moved: float = float(view.ScrollOffset)
	assert_bool(moved > 1.0).override_failure_message(
		"Credits should auto-scroll when visible").is_true()
	view.AutoScroll = false
	await get_tree().process_frame
	view.SetScrollOffsetForTest(max_scroll + 50)
	await get_tree().process_frame
	assert_int(int(view.ScrollOffset)).is_equal(max_scroll)
	view.SetScrollOffsetForTest(0)
	assert_bool(absf(float(view.ScrollOffset)) < 1.0).is_true()

	# Back returns to the main menu button list; reopening resets the scroll to top.
	back.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(panel.visible).is_false()
	assert_bool((menu.get_node("MainButtons") as Control).visible).is_true()
	view.AutoScroll = true
	menu.get_node("MainButtons/Credits").emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(panel.visible).is_true()
	assert_bool(float(view.ScrollOffset) < 12.0).override_failure_message(
		"Reopening credits should restart near the top").is_true()

	menu.queue_free()
	await get_tree().create_timer(0.15).timeout
	await get_tree().process_frame
