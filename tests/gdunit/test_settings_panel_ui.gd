extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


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
	return [menu, menu.get_node("SettingsPanel")]


func test_settings_panel_vanilla_theme_controls_and_responsive_layout() -> void:
	var holder: Array = await _open_settings()
	var menu: Node = holder[0]
	var panel_root: Control = holder[1]
	assert_bool(panel_root.is_visible_in_tree()).is_true()
	var panel_container := panel_root.find_child("PanelContainer", true, false) as PanelContainer
	var panel := panel_root.find_child("Panel", true, false) as Panel
	assert_object(panel_container).is_not_null()
	assert_object(panel).is_not_null()
	var outer_style := panel_container.get_theme_stylebox("panel") as StyleBoxTexture
	assert_object(outer_style).is_not_null()
	assert_str(outer_style.texture.resource_path.get_file()).is_equal("PanelBorder.png")
	var panel_style := panel.get_theme_stylebox("panel") as StyleBoxTexture
	assert_object(panel_style).is_not_null()
	assert_str(panel_style.texture.resource_path.get_file()).is_equal("PanelBackground.png")
	assert_bool(panel_container.scale.x > 0.7 and panel_container.scale.x <= 1.0).is_true()
	var viewport := get_tree().root.get_visible_rect()
	assert_bool(viewport.encloses(panel_container.get_global_rect())).override_failure_message(
		"Settings panel must fit inside viewport").is_true()

	var title := panel_root.find_child("TitleLabel", true, false) as Label
	assert_object(title).is_not_null()
	assert_int(title.get_theme_font_size("font_size")).is_equal(24)
	var tabs := panel_root.find_child("TabContainer", true, false) as TabContainer
	assert_object(tabs).is_not_null()
	var page_style := tabs.get_theme_stylebox("panel") as StyleBoxFlat
	assert_object(page_style).is_not_null()
	assert_bool(page_style.bg_color.is_equal_approx(Color("424599d9"))).is_true()
	var tab_bar := tabs.get_tab_bar()
	var tab_style := tab_bar.get_theme_stylebox("tab_selected") as StyleBoxFlat
	assert_object(tab_style).is_not_null()
	assert_bool(tab_style.bg_color.is_equal_approx(Color("495eab"))).is_true()
	assert_bool(tab_bar.get_theme_stylebox("tab_focus") is StyleBoxEmpty).is_true()
	for i in 4:
		var tab_title := tabs.get_tab_title(i)
		assert_bool(tab_title != "Legacy.LegacyMenu.%s" % ["63", "65", "66", "103"][i]).is_true()

	# FullscreenCheck stays as the state/signal bridge but is hidden behind the
	# vanilla FullscreenToggle button showing localized On/Off text.
	var check := panel_root.find_child("FullscreenCheck", true, false) as CheckButton
	var toggle := panel_root.find_child("FullscreenToggle", true, false) as Button
	assert_object(check).is_not_null()
	assert_object(toggle).is_not_null()
	assert_bool(check.visible).is_false()
	assert_bool(toggle.is_visible_in_tree()).is_true()
	var toggle_label := toggle.find_child("TextLabel", true, false) as Label
	assert_object(toggle_label).is_not_null()
	var original_fullscreen: bool = menu.GetFullscreen()
	assert_bool(toggle_label.text.contains(str(TranslationServer.translate(
		(("Legacy.LegacyMenu.126" if original_fullscreen else "Legacy.LegacyMenu.117")))))).is_true()
	toggle.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(menu.GetFullscreen()).is_equal(not original_fullscreen)
	assert_bool(toggle_label.text.contains(str(TranslationServer.translate(
		(("Legacy.LegacyMenu.126" if not original_fullscreen else "Legacy.LegacyMenu.117")))))).is_true()
	toggle.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(menu.GetFullscreen()).is_equal(original_fullscreen)

	# Sliders use the vanilla ColorSlider grabber and update their % labels.
	var music := panel_root.find_child("MusicSlider", true, false) as HSlider
	var music_label := panel_root.find_child("MusicLabel", true, false) as Label
	assert_object(music).is_not_null()
	assert_object(music_label).is_not_null()
	var grabber := music.get_theme_icon("grabber")
	assert_object(grabber).is_not_null()
	assert_str(grabber.resource_path.get_file()).is_equal("ColorSlider.png")
	assert_bool(music_label.text.contains("100%")).is_true()
	var original_music: float = menu.GetMusicVolume()
	music.value = 50.0
	await get_tree().process_frame
	assert_bool(music_label.text.contains("50%")).is_true()
	assert_bool(absf(float(menu.GetMusicVolume()) - 0.5) < 0.02).is_true()
	music.value = original_music * 100.0
	await get_tree().process_frame

	# OptionButton styling + LanguageOption compatibility for font_smoke.
	var res_option := panel_root.find_child("ResolutionOption", true, false) as OptionButton
	assert_object(res_option).is_not_null()
	var option_style := res_option.get_theme_stylebox("normal") as StyleBoxFlat
	assert_object(option_style).is_not_null()
	assert_bool(option_style.border_color.is_equal_approx(Color("5a74d5"))).is_true()
	var lang_option := panel_root.find_child("LanguageOption", true, false) as OptionButton
	assert_object(lang_option).is_not_null()
	assert_int(lang_option.item_count).is_equal(12)

	var controls_scroll := panel_root.find_child("ScrollContainer", true, false) as ScrollContainer
	assert_object(controls_scroll).is_not_null()
	assert_bool((controls_scroll.size_flags_vertical & Control.SIZE_EXPAND) != 0).is_true()

	var back := panel_root.find_child("BackButton", true, false) as Button
	assert_object(back).is_not_null()
	assert_bool(back.flat).is_false()
	var back_style := back.get_theme_stylebox("normal") as StyleBoxFlat
	assert_object(back_style).is_not_null()
	back.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(panel_root.visible).is_false()
	assert_bool((menu.get_node("MainButtons") as Control).visible).is_true()
	menu.queue_free()
	await get_tree().create_timer(0.15).timeout
	await get_tree().process_frame
