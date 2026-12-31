extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Full parity regression for vanilla 1.4.6.2 IngameOptions (IngameOptions.Draw,
# DrawLeftSide, DrawRightSide, DrawValueBar and all four categories).

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))

func _open_settings(ui: Control) -> void:
	var button := ui.find_child("VanillaSettingsButton", true, false) as BaseButton
	assert_object(button).override_failure_message("Missing VanillaSettingsButton").is_not_null()
	if button != null:
		button.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame

func _view(ui: Control) -> Control:
	return ui.find_child("IngameOptionsView", true, false) as Control

func _restore_by_clicks(view: Control, row: int, target_text: String) -> void:
	for _i in range(12):
		if str(view.RowTextForTest(row)) == target_text:
			return
		view.ClickRightRowForTest(row)

func _restore_bar(view: Control, row: int, target_percent: float) -> void:
	view.SetBarValueForTest(row, target_percent)

func _close(actual: float, expected: float, label: String, eps: float = 0.01) -> void:
	assert_bool(absf(actual - expected) <= eps).override_failure_message(
		"%s: expected %.4f got %.4f" % [label, expected, actual]).is_true()

func test_ingame_options_all_categories_rows_labels_and_flags() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	var view := _view(ui)
	assert_object(view).override_failure_message("Missing IngameOptionsView").is_not_null()
	if view == null:
		await Helper.dispose_world(self, world)
		return

	# ---- Category 0: General (18 slots, 0..17) ----
	assert_int(int(view.ActiveCategory)).is_equal(0)
	assert_int(int(view.CategorySlotCountForTest)).is_equal(17)
	var cat0_skips := [0, 4, 5, 8, 9, 17]
	for row in range(18):
		assert_int(int(view.RowIsSkipForTest(row))).is_equal(1 if row in cat0_skips else 0)
	for row in [0, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17]:
		assert_int(int(view.RowIsBarForTest(row))).is_equal(0)
	for row in [1, 2, 3, 6, 7]:
		assert_int(int(view.RowIsBarForTest(row))).is_equal(1)
	assert_str(str(view.RowTextForTest(0))).is_equal(_tr("Legacy.LegacyMenu.65"))
	assert_str(str(view.RowTextForTest(1))).contains(_tr("Legacy.LegacyMenu.99"))
	assert_str(str(view.RowTextForTest(1))).contains(str(roundi(ui.MusicVolumeForTest * 100.0)) + "%")
	assert_str(str(view.RowTextForTest(2))).contains(_tr("Legacy.LegacyMenu.98"))
	assert_str(str(view.RowTextForTest(3))).contains(_tr("Legacy.LegacyMenu.119"))
	assert_str(str(view.RowTextForTest(5))).is_equal(_tr("Main.GameUI.ZoomCategory"))
	assert_str(str(view.RowTextForTest(6))).contains(_tr("Main.GameUI.GameZoom").get_slice("{0}", 0))
	assert_str(str(view.RowTextForTest(7))).contains(_tr("Main.GameUI.UIScale").get_slice("{0}", 0))
	assert_str(str(view.RowTextForTest(9))).is_equal(_tr("Main.GameUI.Gameplay"))
	assert_str(str(view.RowTextForTest(10))).is_equal(_tr("Legacy.LegacyMenu.67" if ui.AutoSaveForTest else "Legacy.LegacyMenu.68"))
	assert_str(str(view.RowTextForTest(11))).is_equal(_tr("Legacy.LegacyMenu.69" if ui.AutoPauseForTest else "Legacy.LegacyMenu.70"))
	assert_str(str(view.RowTextForTest(12))).is_equal(_tr("Main.UI.PlayWhenUnfocusedOn" if ui.PlayWhenUnfocusedForTest else "Main.UI.PlayWhenUnfocusedOff"))
	assert_str(str(view.RowTextForTest(13))).is_equal(_tr("Legacy.LegacyMenu.220" if ui.ReversedUpDownArmorSetBonusesForTest else "Legacy.LegacyMenu.221"))
	var smart_door_key := "Main.UI.SmartDoorsDisabled"
	if int(ui.SmartDoorsPreferenceForTest) == 2:
		smart_door_key = "Main.UI.SmartDoorsEnabled"
	elif int(ui.SmartDoorsPreferenceForTest) == 1:
		smart_door_key = "Main.UI.SmartDoorsGamepad"
	assert_str(str(view.RowTextForTest(14))).is_equal(_tr(smart_door_key))
	assert_str(str(view.RowTextForTest(15))).is_equal(_tr("Main.UI.HoverControlSettingIsClick" if ui.HoverControlClickForTest else "Main.UI.HoverControlSettingIsHold"))
	assert_str(str(view.RowTextForTest(16))).is_equal(_tr("Main.UI.AutoReuseAllOn" if ui.AutoReuseAllItemsForTest else "Main.UI.AutoReuseAllOff"))

	# ---- Category 1: Interface (14 rows 0..13) ----
	view.TriggerLeft(1)
	await get_tree().process_frame
	assert_int(int(view.ActiveCategory)).is_equal(1)
	assert_int(int(view.CategorySlotCountForTest)).is_equal(14)
	assert_str(str(view.RowTextForTest(0))).is_equal(_tr("Legacy.LegacyMenu.71" if ui.ShowItemTextForTest else "Legacy.LegacyMenu.72"))
	var ip_key := "Legacy.LegacyMenu.%d" % (124 + int(ui.InvasionProgressModeForTest))
	assert_str(str(view.RowTextForTest(1))).is_equal(_tr("Legacy.LegacyMenu.123") + " " + _tr(ip_key))
	assert_str(str(view.RowTextForTest(2))).is_equal(_tr("Legacy.LegacyMenu.128" if ui.PlacementPreviewForTest else "Legacy.LegacyMenu.129"))
	assert_str(str(view.RowTextForTest(3))).is_equal(_tr("Legacy.LegacyInterface.117" if ui.HighlightNewItemsForTest else "Legacy.LegacyInterface.116"))
	assert_str(str(view.RowTextForTest(4))).is_equal(_tr("Legacy.LegacyMenu.229" if ui.MouseShowBuildingGridForTest else "Legacy.LegacyMenu.230"))
	assert_int(int(view.RowIsBarForTest(7))).is_equal(1)
	assert_str(str(view.RowTextForTest(6))).contains(_tr("Main.UI.MinimapFrame_" + str(ui.MinimapFrameKeyForTest)))
	assert_str(str(view.RowTextForTest(7))).contains(str(roundi(ui.MapScaleForTest * 100.0)) + "%")
	assert_str(str(view.RowTextForTest(8))).contains(_tr("Main.UI.HealthManaStyle_" + str(ui.ResourceSetForTest)))
	var portrait_keys: Array[String] = ["Main.UI.PortraitsDetailed", "Main.UI.PortraitsCloseUp", "Main.UI.PortraitsFullBody", "Main.UI.PortraitsDisabled"]
	var portrait_key: String = portrait_keys[int(ui.DialoguePortraitPreferenceForTest)]
	assert_str(str(view.RowTextForTest(9))).is_equal(_tr(portrait_key))
	assert_str(str(view.RowTextForTest(10))).is_equal(_tr("Main.UI.ShowBossLifeTextOn" if ui.BossNumbersForTest else "Main.UI.ShowBossLifeTextOff"))
	assert_str(str(view.RowTextForTest(11))).is_equal(_tr("Main.GameUI.HoverTextBoxesOn" if ui.HoverTextBoxesForTest else "Main.GameUI.HoverTextBoxesOff"))
	var quick_key := "Legacy.LegacyMenu.224"
	if ui.DisableQuickTrashForTest:
		quick_key = "Legacy.LegacyMenu.253"
	elif not ui.DisableLeftShiftTrashCanForTest:
		quick_key = "Legacy.LegacyMenu.223"
	assert_str(str(view.RowTextForTest(12))).is_equal(_tr(quick_key))
	assert_str(str(view.RowTextForTest(13))).is_equal(_tr("Main.UI.FlashyEffectsInterfaceOn" if ui.FlashyEffectsInterfaceForTest else "Main.UI.FlashyEffectsInterfaceOff"))

	# ---- Category 2: Video (15 rows 0..14) ----
	view.TriggerLeft(2)
	await get_tree().process_frame
	assert_int(int(view.ActiveCategory)).is_equal(2)
	assert_int(int(view.CategorySlotCountForTest)).is_equal(14)
	assert_str(str(view.RowTextForTest(0))).is_equal(_tr("Legacy.LegacyMenu.49" if ui.FullscreenForTest else "Legacy.LegacyMenu.50"))
	assert_str(str(view.RowTextForTest(1))).contains(_tr("Legacy.LegacyMenu.51") + ":")
	assert_int(int(view.RowIsBarForTest(2))).is_equal(1)
	assert_str(str(view.RowTextForTest(2))).contains(_tr("Legacy.LegacyMenu.52"))
	assert_str(str(view.RowTextForTest(3))).is_equal(_tr("Legacy.LegacyMenu.%d" % (247 + int(ui.FrameSkipModeForTest))))
	var light_menu := 55 if int(ui.LightingModeForTest) == 3 else 56 + int(ui.LightingModeForTest)
	assert_str(str(view.RowTextForTest(4))).is_equal(_tr("Legacy.LegacyMenu.%d" % light_menu))
	assert_bool(str(view.RowTextForTest(4)).contains("LegacyMenu")).is_false()
	assert_str(str(view.RowTextForTest(5))).is_equal(_tr("Legacy.LegacyMenu.%d" % (59 + int(ui.GraphicsQualityForTest))))
	assert_str(str(view.RowTextForTest(6))).is_equal(_tr("Legacy.LegacyMenu.100" if ui.BackgroundEnabledForTest else "Legacy.LegacyMenu.101"))
	assert_str(str(view.RowTextForTest(7))).is_equal(_tr("Legacy.LegacyMenu.132" if ui.GoreVisualsAllowedForTest else "Legacy.LegacyMenu.133"))
	assert_str(str(view.RowTextForTest(8))).contains(_tr("Main.GameUI.Enabled" if ui.ForegroundSunlightEffectsForTest else "Main.GameUI.Disabled"))
	assert_str(str(view.RowTextForTest(9))).contains(_tr("Main.GameUI.Enabled" if ui.HeatDistortionForTest else "Main.GameUI.Disabled"))
	assert_str(str(view.RowTextForTest(10))).contains(_tr("Main.GameUI.Enabled" if ui.StormEffectsForTest else "Main.GameUI.Disabled"))
	var wave_keys: Array[String] = ["Main.GameUI.QualityOff", "Main.GameUI.QualityLow", "Main.GameUI.QualityMedium", "Main.GameUI.QualityHigh"]
	var wave_key: String = wave_keys[int(ui.WaveQualityForTest)]
	assert_str(str(view.RowTextForTest(11))).contains(_tr(wave_key))
	assert_str(str(view.RowTextForTest(12))).is_equal(_tr("Main.UI.TilesSwayInWindOn" if ui.TilesSwayInWindForTest else "Main.UI.TilesSwayInWindOff"))
	assert_str(str(view.RowTextForTest(13))).contains(_tr("Main.GameUI.Enabled" if ui.ScreenShakeForTest else "Main.GameUI.Disabled"))
	assert_str(str(view.RowTextForTest(14))).is_equal(_tr("Main.UI.FlashyEffectsWorldOn" if ui.FlashyEffectsWorldForTest else "Main.UI.FlashyEffectsWorldOff"))

	# ---- Category 3: Cursor (15 rows 0..14) ----
	view.TriggerLeft(3)
	await get_tree().process_frame
	assert_int(int(view.ActiveCategory)).is_equal(3)
	assert_int(int(view.CategorySlotCountForTest)).is_equal(15)
	assert_int(int(view.RowIsSkipForTest(0))).is_equal(1)
	assert_str(str(view.RowTextForTest(0))).is_equal(_tr("Legacy.LegacyMenu.64"))
	assert_int(int(view.RowIsSkipForTest(5))).is_equal(1)
	assert_str(str(view.RowTextForTest(5))).is_equal(_tr("Legacy.LegacyMenu.217"))
	for row in [1, 2, 3, 6, 7, 8, 9]:
		assert_int(int(view.RowIsBarForTest(row))).is_equal(1)
		assert_int(int(view.RowIsSkipForTest(row))).is_equal(0)
	for row in [4, 10]:
		assert_int(int(view.RowIsSkipForTest(row))).is_equal(1)
	var lock_keys: Array[String] = ["Legacy.LegacyMenu.232", "Legacy.LegacyMenu.233", "Legacy.LegacyMenu.234"]
	var lock_key: String = lock_keys[int(ui.LockOnPriorityIndexForTest)]
	assert_str(str(view.RowTextForTest(11))).is_equal(_tr(lock_key))
	assert_str(str(view.RowTextForTest(12))).is_equal(_tr("Legacy.LegacyMenu.215" if ui.SmartBlocksEnabledForTest else "Legacy.LegacyMenu.216"))
	assert_str(str(view.RowTextForTest(13))).is_equal(_tr("Legacy.LegacyMenu.121" if ui.SmartCursorModeIsToggleForTest else "Legacy.LegacyMenu.122"))
	assert_str(str(view.RowTextForTest(14))).is_equal(_tr("Legacy.LegacyMenu.214" if ui.SmartAxeAfterPickaxeForTest else "Legacy.LegacyMenu.213"))

	# Left column labels all 8 entries.
	var expected_left := ["Legacy.LegacyMenu.114", "Legacy.LegacyMenu.210", "Legacy.LegacyMenu.63",
		"Legacy.LegacyMenu.218", "Legacy.LegacyMenu.66", "Legacy.LegacyMenu.131",
		"Legacy.LegacyMenu.118", "Legacy.LegacyInterface.35"]
	for i in 8:
		assert_str(str(view.LeftRowTextForTest(i))).is_equal(_tr(expected_left[i]))
	await Helper.dispose_world(self, world)

func test_ingame_options_interactions_animations_effects_and_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	var view := _view(ui)
	var outer := ui.find_child("Options", true, false) as NinePatchRect

	# ---- Sound feedback + left/right scale animations ----
	var sound_before := int(ui.IngameOptionSoundCountForTest)
	view.TriggerLeft(1)
	assert_str(str(ui.LastIngameOptionSoundForTest)).is_equal("Menu_Open")
	for _i in range(12):
		view.TickFrame()
	_close(float(view.LeftScaleForTest(1)), 0.8, "Selected left row reaches 0.8 scale", 0.011)
	_close(float(view.LeftScaleForTest(0)), 0.7, "Unselected left row returns to 0.7 scale", 0.011)
	assert_bool(int(ui.IngameOptionSoundCountForTest) > sound_before).is_true()
	view.TriggerLeft(0)
	await get_tree().process_frame

	# Hover row 15 grows rightScale 1.0 -> 1.001 and plays Menu_Tick.
	var r15: Rect2 = view.RowTextRectForTest(15)
	var hover_point: Vector2 = r15.position + r15.size * 0.5
	view.MoveMouseForTest(hover_point, 3)
	_close(float(view.RightScaleForTest(15)), 1.001, "Hovered right row scale max", 0.0005)
	assert_str(str(ui.LastIngameOptionSoundForTest)).is_equal("Menu_Tick")
	view.MoveMouseForTest(Vector2(-500, -500), 2)
	_close(float(view.RightScaleForTest(15)), 1.0, "Unhovered right row scale min", 0.0005)

	# ---- General category: slider values, toggles, timers ----
	view.TriggerLeft(0)
	await get_tree().process_frame
	var orig_music_pct := float(view.RowBarPercentForTest(1))
	var orig_sound_pct := float(view.RowBarPercentForTest(2))
	var orig_ambient_pct := float(view.RowBarPercentForTest(3))
	var orig_zoom_pct := float(view.RowBarPercentForTest(6))
	var orig_uiscale_pct := float(view.RowBarPercentForTest(7))
	var orig_autosave_text := str(view.RowTextForTest(10))
	var orig_autopause_text := str(view.RowTextForTest(11))
	var orig_play_focus_text := str(view.RowTextForTest(12))
	var orig_reverse_text := str(view.RowTextForTest(13))
	var orig_smartdoor_text := str(view.RowTextForTest(14))
	var orig_hover_text := str(view.RowTextForTest(15))
	var orig_autofire_text := str(view.RowTextForTest(16))

	view.SetBarValueForTest(1, 0.42)
	_close(float(ui.MusicVolumeForTest), 0.42, "Music volume", 0.001)
	assert_str(str(view.RowTextForTest(1))).contains("42%")
	var music_bus := AudioServer.get_bus_index("Music")
	assert_int(music_bus).is_greater_equal(0)
	_close(float(AudioServer.get_bus_volume_db(music_bus)), linear_to_db(0.42), "Music bus dB", 0.1)
	view.SetBarValueForTest(2, 0.5)
	_close(float(ui.SoundVolumeForTest), 0.5, "Sound volume", 0.001)
	var effects_bus := AudioServer.get_bus_index("Effects")
	assert_int(effects_bus).is_greater_equal(0)
	# Vanilla soundVolume scales each non-ambient play/resolution; Effects bus is unity.
	_close(float(AudioServer.get_bus_volume_db(effects_bus)), 0.0, "Effects routing bus unity dB", 0.1)
	view.SetBarValueForTest(3, 0.25)
	_close(float(ui.AmbientVolumeForTest), 0.25, "Ambient volume", 0.001)
	var ambient_bus := AudioServer.get_bus_index("Ambient")
	assert_int(ambient_bus).is_greater_equal(0)
	# Vanilla ambientVolume scales each ambient play/voice; the routing bus stays unity.
	_close(float(AudioServer.get_bus_volume_db(ambient_bus)), 0.0, "Ambient routing bus unity dB", 0.1)

	view.SetBarValueForTest(6, 0.5)
	_close(float(ui.CameraZoomForTest), 1.5, "Camera zoom 150%", 0.001)
	assert_str(str(view.RowTextForTest(6))).contains("150%")
	var base_outer_scale: float = float(outer.scale.x) # current base at UiScale=1
	view.SetBarValueForTest(7, 2.0 / 3.0)
	_close(float(ui.UiScaleForTest), 1.5, "UI scale 150%", 0.001)
	await get_tree().process_frame
	_close(float(outer.scale.x), base_outer_scale * 1.5, "Outer panel scale follows UI scale", 0.02)
	view.SetBarValueForTest(7, orig_uiscale_pct)
	await get_tree().process_frame

	view.ClickRightRowForTest(10)
	assert_bool(bool(ui.AutoSaveForTest)).is_false()
	_restore_by_clicks(view, 10, orig_autosave_text)
	view.ClickRightRowForTest(12)
	assert_bool(bool(ui.PlayWhenUnfocusedForTest)).is_true()
	assert_str(str(view.RowTextForTest(12))).is_equal(_tr("Main.UI.PlayWhenUnfocusedOn"))
	_restore_by_clicks(view, 12, orig_play_focus_text)
	view.ClickRightRowForTest(13)
	assert_bool(bool(ui.ReversedUpDownArmorSetBonusesForTest)).is_true()
	_restore_by_clicks(view, 13, orig_reverse_text)
	view.ClickRightRowForTest(14)
	assert_int(int(ui.SmartDoorsPreferenceForTest)).is_not_equal(2)
	assert_str(str(view.RowTextForTest(14))).is_not_equal(orig_smartdoor_text)
	_restore_by_clicks(view, 14, orig_smartdoor_text)
	assert_int(int(ui.SmartDoorsPreferenceForTest)).is_equal(2)
	view.ClickRightRowForTest(15)
	assert_bool(bool(ui.HoverControlClickForTest)).is_true()
	_restore_by_clicks(view, 15, orig_hover_text)
	view.ClickRightRowForTest(16)
	assert_bool(bool(ui.AutoReuseAllItemsForTest)).is_true()
	_restore_by_clicks(view, 16, orig_autofire_text)
	_restore_bar(view, 1, orig_music_pct)
	_restore_bar(view, 2, orig_sound_pct)
	_restore_bar(view, 3, orig_ambient_pct)
	_restore_bar(view, 6, orig_zoom_pct)
	_restore_bar(view, 7, orig_uiscale_pct)

	# ---- Interface category ----
	view.TriggerLeft(1)
	await get_tree().process_frame
	var orig_show_text := str(view.RowTextForTest(0))
	var orig_invasion_text := str(view.RowTextForTest(1))
	var orig_place_text := str(view.RowTextForTest(2))
	var orig_highlight_text := str(view.RowTextForTest(3))
	var orig_minimap_text := str(view.RowTextForTest(6))
	var orig_mapscale_pct := float(view.RowBarPercentForTest(7))
	var orig_resource_text := str(view.RowTextForTest(8))
	var orig_portrait_text := str(view.RowTextForTest(9))
	var orig_boss_text := str(view.RowTextForTest(10))
	var orig_hovertb_text := str(view.RowTextForTest(11))
	var orig_quicktrash_text := str(view.RowTextForTest(12))
	var orig_flashy_text := str(view.RowTextForTest(13))

	view.ClickRightRowForTest(0)
	assert_bool(bool(ui.ShowItemTextForTest)).is_false()
	_restore_by_clicks(view, 0, orig_show_text)
	view.ClickRightRowForTest(1)
	_restore_by_clicks(view, 1, orig_invasion_text)
	view.ClickRightRowForTest(2)
	assert_bool(bool(ui.PlacementPreviewForTest)).is_false()
	_restore_by_clicks(view, 2, orig_place_text)
	view.ClickRightRowForTest(3)
	assert_bool(bool(ui.HighlightNewItemsForTest)).is_false()
	_restore_by_clicks(view, 3, orig_highlight_text)

	var orig_minimap_key := str(ui.MinimapFrameKeyForTest)
	view.ClickRightRowForTest(6)
	assert_str(str(ui.MinimapFrameKeyForTest)).is_not_equal(orig_minimap_key)
	var map := ui.find_child("MinimapWidget", true, false)
	var frame := map.find_child("DefaultFrame", true, false) as TextureRect
	assert_object(frame).is_not_null()
	if frame != null:
		assert_str(str(frame.texture.resource_path)).contains("/Minimap/" + str(ui.MinimapFrameKeyForTest) + "/MinimapFrame.png")
	_restore_by_clicks(view, 6, orig_minimap_text)
	assert_str(str(ui.MinimapFrameKeyForTest)).is_equal(orig_minimap_key)

	view.SetBarValueForTest(7, 0.0)
	_close(float(ui.MapScaleForTest), 0.5, "Map scale 50%", 0.001)
	await get_tree().process_frame
	var corner := map.find_child("CornerMap", true, false) as Control
	assert_object(corner).is_not_null()
	if corner != null:
		_close(float(corner.scale.x), 0.5, "Minimap corner scale follows MapScale", 0.001)
	_close(float(map.CornerFrameLocalPosition.x), float(map.size.x) - 174.0, "Minimap anchor with MapScale", 0.01)
	_restore_bar(view, 7, orig_mapscale_pct)
	await get_tree().process_frame
	_close(float(ui.MapScaleForTest), 1.0, "Map scale restored", 0.001)

	view.ClickRightRowForTest(8)
	assert_str(str(ui.ResourceSetForTest)).is_equal("NewWithText")
	assert_str(str(view.RowTextForTest(8))).contains(_tr("Main.UI.HealthManaStyle_NewWithText"))
	view.ClickRightRowForTest(8)
	assert_str(str(ui.ResourceSetForTest)).is_equal("HorizontalBars")
	view.ClickRightRowForTest(8)
	assert_str(str(ui.ResourceSetForTest)).is_equal("HorizontalBarsWithText")
	assert_str(str(view.RowTextForTest(8))).contains(_tr("Main.UI.HealthManaStyle_HorizontalBarsWithText"))
	assert_str(str(ui.Hearts.PanelSpriteAtForTest(0))).is_equal("Panel_Left")
	assert_bool(int(ui.Hearts.PanelCommandCountForTest) >= 3).is_true()
	assert_bool(int(ui.Hearts.DrawnFillCountForTest) >= 1).is_true()
	assert_str(str(ui.Stars.PanelSpriteAtForTest(0))).is_equal("Panel_Left")
	view.ClickRightRowForTest(8)
	assert_str(str(ui.ResourceSetForTest)).is_equal("HorizontalBarsWithFullText")
	view.ClickRightRowForTest(8)
	assert_str(str(ui.ResourceSetForTest)).is_equal("Default")
	assert_str(str(view.RowTextForTest(8))).contains(_tr("Main.UI.HealthManaStyle_Default"))
	await get_tree().process_frame
	assert_bool(str(ui.Hearts.PanelSpriteAtForTest(0)).begins_with("Heart")).is_true()
	assert_str(str(ui.Stars.PanelSpriteAtForTest(0))).is_equal("Mana")
	assert_bool(ui.Hearts.HoverLabelVisibleForTest).is_true()
	assert_bool(str(ui.Hearts.HoverLabelTextForTest).contains(_tr("Legacy.LegacyInterface.0"))).is_true()
	assert_str(str(ui.Stars.HoverLabelTextForTest)).is_equal(_tr("Legacy.LegacyInterface.2"))
	_restore_by_clicks(view, 8, orig_resource_text)
	assert_str(str(ui.ResourceSetForTest)).is_equal("New")
	assert_bool(str(ui.Hearts.PanelSpriteAtForTest(0)).begins_with("Heart_")).is_true()
	view.ClickRightRowForTest(9)
	assert_int(int(ui.DialoguePortraitPreferenceForTest)).is_equal(1)
	_restore_by_clicks(view, 9, orig_portrait_text)
	assert_int(int(ui.DialoguePortraitPreferenceForTest)).is_equal(0)
	view.ClickRightRowForTest(10)
	assert_bool(bool(ui.BossNumbersForTest)).is_false()
	_restore_by_clicks(view, 10, orig_boss_text)
	view.ClickRightRowForTest(11)
	assert_bool(bool(ui.HoverTextBoxesForTest)).is_false()
	assert_bool(bool(ui.TooltipBackgroundVisibleForTest)).is_false()
	_restore_by_clicks(view, 11, orig_hovertb_text)
	assert_bool(bool(ui.HoverTextBoxesForTest)).is_true()
	view.ClickRightRowForTest(12)
	assert_bool(str(view.RowTextForTest(12)) != orig_quicktrash_text).is_true()
	view.ClickRightRowForTest(12)
	assert_bool(str(view.RowTextForTest(12)) != orig_quicktrash_text).is_true()
	_restore_by_clicks(view, 12, orig_quicktrash_text)
	assert_bool(bool(ui.DisableLeftShiftTrashCanForTest)).is_true()
	assert_bool(bool(ui.DisableQuickTrashForTest)).is_false()
	view.ClickRightRowForTest(13)
	assert_bool(bool(ui.FlashyEffectsInterfaceForTest)).is_false()
	ui.AdvanceInventoryPulseForTest(0.5)
	assert_int(int(ui.InventoryBackByteForTest)).is_equal(220)
	_restore_by_clicks(view, 13, orig_flashy_text)
	assert_bool(bool(ui.FlashyEffectsInterfaceForTest)).is_true()
	ui.AdvanceInventoryPulseForTest(0.2)
	assert_bool(int(ui.InventoryBackByteForTest) != 220 or int(ui.InventoryBackByteForTest) >= 180).is_true()

	# ---- Video category ----
	view.TriggerLeft(2)
	await get_tree().process_frame
	var orig_fullscreen_text := str(view.RowTextForTest(0))
	var orig_parallax_pct := float(view.RowBarPercentForTest(2))
	var orig_frameskip_text := str(view.RowTextForTest(3))
	var orig_lighting_text := str(view.RowTextForTest(4))
	var orig_quality_text := str(view.RowTextForTest(5))
	var orig_bg_text := str(view.RowTextForTest(6))
	var orig_gore_text := str(view.RowTextForTest(7))
	var orig_sun_text := str(view.RowTextForTest(8))
	var orig_heat_text := str(view.RowTextForTest(9))
	var orig_storm_text := str(view.RowTextForTest(10))
	var orig_wave_text := str(view.RowTextForTest(11))
	var orig_sway_text := str(view.RowTextForTest(12))
	var orig_shake_text := str(view.RowTextForTest(13))
	var orig_flashyw_text := str(view.RowTextForTest(14))

	var orig_fullscreen := bool(ui.FullscreenForTest)
	view.ClickRightRowForTest(0)
	assert_bool(bool(ui.FullscreenForTest)).is_equal(not orig_fullscreen)
	_restore_by_clicks(view, 0, orig_fullscreen_text)
	view.SetBarValueForTest(2, 0.5)
	assert_int(int(ui.ParallaxPercentForTest)).is_equal(50)
	assert_str(str(view.RowTextForTest(2))).contains("50%")
	_restore_bar(view, 2, orig_parallax_pct)
	view.ClickRightRowForTest(3)
	assert_str(str(view.RowTextForTest(3))).is_not_equal(orig_frameskip_text)
	_restore_by_clicks(view, 3, orig_frameskip_text)
	view.ClickRightRowForTest(4)
	assert_str(str(view.RowTextForTest(4))).is_not_equal(orig_lighting_text)
	assert_bool(str(view.RowTextForTest(4)).contains("LegacyMenu")).is_false()
	await get_tree().process_frame
	_restore_by_clicks(view, 4, orig_lighting_text)
	view.ClickRightRowForTest(5)
	assert_str(str(view.RowTextForTest(5))).is_not_equal(orig_quality_text)
	assert_int(int(ui.GraphicsQualityForTest)).is_equal(1)
	_restore_by_clicks(view, 5, orig_quality_text)
	assert_int(int(ui.GraphicsQualityForTest)).is_equal(0)
	var backdrop := world.find_child("TerrariaSkyBackdrop", true, false) as Node3D
	assert_object(backdrop).is_not_null()
	view.ClickRightRowForTest(6)
	assert_bool(bool(ui.BackgroundEnabledForTest)).is_false()
	if backdrop != null:
		assert_bool(backdrop.visible).is_false()
	_restore_by_clicks(view, 6, orig_bg_text)
	if backdrop != null:
		assert_bool(backdrop.visible).is_true()
	view.ClickRightRowForTest(7)
	assert_bool(bool(ui.GoreVisualsAllowedForTest)).is_false()
	_restore_by_clicks(view, 7, orig_gore_text)
	# Foreground sunlight overlay: active on daytime surface when enabled.
	await get_tree().process_frame
	assert_bool(bool(ui.ForegroundSunlightEffectsForTest)).is_true()
	assert_bool(bool(ui.SunlightOverlayActiveForTest)).is_true()
	view.ClickRightRowForTest(8)
	assert_bool(bool(ui.ForegroundSunlightEffectsForTest)).is_false()
	await get_tree().process_frame
	assert_bool(bool(ui.SunlightOverlayActiveForTest)).is_false()
	_restore_by_clicks(view, 8, orig_sun_text)
	await get_tree().process_frame
	assert_bool(bool(ui.SunlightOverlayActiveForTest)).is_true()
	view.ClickRightRowForTest(9)
	assert_bool(bool(ui.HeatDistortionForTest)).is_false()
	_restore_by_clicks(view, 9, orig_heat_text)
	view.ClickRightRowForTest(10)
	assert_bool(bool(ui.StormEffectsForTest)).is_false()
	_restore_by_clicks(view, 10, orig_storm_text)
	view.ClickRightRowForTest(11)
	assert_int(int(ui.WaveQualityForTest)).is_equal(0)
	assert_str(str(view.RowTextForTest(11))).contains(_tr("Main.GameUI.QualityOff"))
	_close(float(world.FluidSystem.AppliedWaveQualityScale), 0.0, "Wave quality Off scales water waves", 0.001)
	_restore_by_clicks(view, 11, orig_wave_text)
	assert_int(int(ui.WaveQualityForTest)).is_equal(3)
	view.ClickRightRowForTest(12)
	assert_bool(bool(ui.TilesSwayInWindForTest)).is_false()
	_restore_by_clicks(view, 12, orig_sway_text)
	view.ClickRightRowForTest(13)
	assert_bool(bool(ui.ScreenShakeForTest)).is_false()
	_restore_by_clicks(view, 13, orig_shake_text)
	view.ClickRightRowForTest(14)
	assert_bool(bool(ui.FlashyEffectsWorldForTest)).is_false()
	_restore_by_clicks(view, 14, orig_flashyw_text)

	# ---- Cursor category HSL bars & smart toggles ----
	view.TriggerLeft(3)
	await get_tree().process_frame
	var orig_bars := []
	for row in [1, 2, 3, 6, 7, 8, 9]:
		orig_bars.append(float(view.RowBarPercentForTest(row)))
	var orig_cursor_color: Color = ui.CursorColorForTest
	var orig_border_color: Color = ui.CursorBorderColorForTest
	# Cursor red (H=0, S=1, L=0.5 => L-bar percent (0.5-0.15)/0.85).
	view.SetBarValueForTest(1, 0.0)
	view.SetBarValueForTest(2, 1.0)
	view.SetBarValueForTest(3, (0.5 - 0.15) / 0.85)
	var red: Color = ui.CursorColorForTest
	assert_bool(absf(red.r - 1.0) <= 0.02 and red.g <= 0.02 and red.b <= 0.02).override_failure_message(
		"Cursor H/S/L bars should produce vanilla HSL red, got %s" % str(red)).is_true()
	# Border green (H=1/3, S=1, L=0.5, A=1).
	view.SetBarValueForTest(6, 1.0 / 3.0)
	view.SetBarValueForTest(7, 1.0)
	view.SetBarValueForTest(8, 0.5)
	view.SetBarValueForTest(9, 1.0)
	var green: Color = ui.CursorBorderColorForTest
	assert_bool(green.r <= 0.02 and absf(green.g - 1.0) <= 0.04 and green.b <= 0.02 and absf(green.a - 1.0) <= 0.01).override_failure_message(
		"Border H/S/L/A bars should produce vanilla green border, got %s" % str(green)).is_true()
	for i in orig_bars.size():
		view.SetBarValueForTest([1, 2, 3, 6, 7, 8, 9][i], orig_bars[i])
	_close(float(ui.CursorColorForTest.r), float(orig_cursor_color.r), "Cursor color restored R", 0.02)
	_close(float(ui.CursorColorForTest.a), 1.0, "Cursor alpha is opaque", 0.001)
	_close(float(ui.CursorBorderColorForTest.a), float(orig_border_color.a), "Border alpha restored", 0.02)

	for row in [11, 12, 13, 14]:
		var before := str(view.RowTextForTest(row))
		view.ClickRightRowForTest(row)
		assert_str(str(view.RowTextForTest(row))).is_not_equal(before)
	_restore_by_clicks(view, 11, _tr("Legacy.LegacyMenu.234"))
	_restore_by_clicks(view, 12, _tr("Legacy.LegacyMenu.216"))
	_restore_by_clicks(view, 13, _tr("Legacy.LegacyMenu.121"))
	_restore_by_clicks(view, 14, _tr("Legacy.LegacyMenu.213"))

	# ---- Persistence round-trip through settings.cfg ----
	view.TriggerLeft(0)
	await get_tree().process_frame
	view.ClickRightRowForTest(16)
	assert_bool(bool(ui.AutoReuseAllItemsForTest)).is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	var cfg := ConfigFile.new()
	assert_int(cfg.load("user://settings.cfg")).is_equal(OK)
	assert_bool(bool(cfg.get_value("controls", "auto_reuse_all_items", false))).is_true()
	await _open_settings(ui)
	view = _view(ui)
	assert_str(str(view.RowTextForTest(16))).is_equal(_tr("Main.UI.AutoReuseAllOn"))
	view.ClickRightRowForTest(16)
	assert_bool(bool(ui.AutoReuseAllItemsForTest)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	cfg = ConfigFile.new()
	assert_int(cfg.load("user://settings.cfg")).is_equal(OK)
	assert_bool(bool(cfg.get_value("controls", "auto_reuse_all_items", true))).is_false()

	# ---- Quick Trash real behavior (default Left Control) ----
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	player.ClearMainInventory()
	player.SetTrashForTest("", 0, 0)
	player.GiveItem("DirtBlock", 5)
	var slot0 := ui.find_child("InvSlot_0", true, false) as Control
	assert_object(slot0).is_not_null()
	if slot0 != null:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		click.ctrl_pressed = true
		slot0.emit_signal("gui_input", click)
		assert_str(str(player.GetTrashItemIdForTest())).is_equal("DirtBlock")
		assert_int(int(player.CountInventoryItem("DirtBlock"))).is_equal(0)
	player.SetTrashForTest("", 0, 0)
	# Coin slots use the same DisableQuickTrash/DisableLeftShiftTrashCan context behavior.
	player.ClearMainInventory()
	player.GiveItem("CopperCoin", 5)
	await get_tree().process_frame
	var coin0 := ui.find_child("CoinSlot_0", true, false) as Control
	assert_object(coin0).is_not_null()
	if coin0 != null:
		var coin_click := InputEventMouseButton.new()
		coin_click.button_index = MOUSE_BUTTON_LEFT
		coin_click.pressed = true
		coin_click.ctrl_pressed = true
		coin0.emit_signal("gui_input", coin_click)
		assert_str(str(player.GetTrashItemIdForTest())).is_equal("CopperCoin")
	player.SetTrashForTest("", 0, 0)
	await Helper.dispose_world(self, world)

func test_ingame_options_submenus_keybinds_achievements_minimaps_and_autopause() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	var view := _view(ui)
	var modal := ui.find_child("InGameSettingsModal", true, false) as Control
	var options := ui.find_child("Options", true, false) as Control
	assert_bool(modal.visible).is_true()

	# ---- Keybinds submenu (left row 4) ----
	view.TriggerLeft(4)
	await get_tree().process_frame
	await get_tree().process_frame
	var keybinds := ui.find_child("InGameKeybindsView", true, false) as Control
	assert_object(keybinds).override_failure_message("Keybinds submenu missing").is_not_null()
	assert_bool(bool(modal.visible)).is_true()
	assert_bool(bool(options.visible)).is_false()
	assert_bool(keybinds.is_visible_in_tree()).is_true()
	var jump_button := keybinds.find_child("KeyButton_jump", true, false) as Button
	assert_object(jump_button).is_not_null()
	var original_jump_events := InputMap.action_get_events("jump")
	if jump_button != null:
		jump_button.emit_signal("pressed")
		assert_bool(bool(keybinds.RebindingActive)).is_true()
		keybinds.ApplyRebinding("jump", KEY_K)
		assert_bool(bool(keybinds.RebindingActive)).is_false()
		var key_events := InputMap.action_get_events("jump")
		var found_k := false
		for ev in key_events:
			if ev is InputEventKey and (ev.physical_keycode == KEY_K or ev.keycode == KEY_K):
				found_k = true
		assert_bool(found_k).override_failure_message("Rebinding jump to K must update InputMap").is_true()
		assert_bool(FileAccess.file_exists("user://keybindings.cfg")).is_true()
		var reset_button := keybinds.find_child("ResetKeybindsButton", true, false) as Button
		assert_object(reset_button).is_not_null()
		if reset_button != null:
			reset_button.emit_signal("pressed")
		var restored_space := false
		for ev in InputMap.action_get_events("jump"):
			if ev is InputEventKey and (ev.physical_keycode == KEY_SPACE or ev.keycode == KEY_SPACE):
				restored_space = true
		assert_bool(restored_space).is_true()
		assert_bool(FileAccess.file_exists("user://keybindings.cfg")).is_false()
		InputMap.action_erase_events("jump")
		for ev in original_jump_events:
			InputMap.action_add_event("jump", ev)
	var keybinds_back := keybinds.find_child("KeybindsBackButton", true, false) as Button
	assert_object(keybinds_back).is_not_null()
	if keybinds_back != null:
		keybinds_back.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_object(ui.find_child("InGameKeybindsView", true, false)).is_null()
	assert_bool(bool(options.visible)).is_true()
	view = _view(ui)
	assert_int(int(view.ActiveCategory)).is_equal(0)

	# ---- Achievements submenu (left row 5) ----
	view.TriggerLeft(5)
	await get_tree().process_frame
	await get_tree().process_frame
	var achievements := ui.find_child("InGameAchievementsView", true, false) as Control
	assert_object(achievements).override_failure_message("Achievements submenu missing").is_not_null()
	assert_bool(achievements.is_visible_in_tree()).is_true()
	var ach_back := ui.find_child("AchievementsBackButton", true, false) as Button
	assert_object(ach_back).is_not_null()
	if ach_back != null:
		ach_back.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(options.visible)).is_true()
	view = _view(ui)

	# ---- Minimap frame skins + MapScale ----
	view.TriggerLeft(1)
	await get_tree().process_frame
	var map := ui.find_child("MinimapWidget", true, false) as Control
	var frame := map.find_child("DefaultFrame", true, false) as TextureRect
	var start_key := str(ui.MinimapFrameKeyForTest)
	for _i in range(9):
		view.ClickRightRowForTest(6)
	assert_str(str(ui.MinimapFrameKeyForTest)).is_equal(start_key)
	# One cycle step must use the previous skin entry (reverse cycle) and load its frame.
	view.ClickRightRowForTest(6)
	var skin_key := str(ui.MinimapFrameKeyForTest)
	assert_str(skin_key).is_equal("Valkyrie")
	if frame != null:
		assert_str(str(frame.texture.resource_path)).contains("/Minimap/Valkyrie/MinimapFrame.png")
	var expected_pos := Vector2(float(map.size.x) - 52.0 - 240.0 + (4.0 - 10.0), 90.0 + (4.0 - 10.0))
	_close(float(map.CornerFrameLocalPosition.x), float(expected_pos.x), "Valkyrie frame x", 0.01)
	_close(float(map.CornerFrameLocalPosition.y), float(expected_pos.y), "Valkyrie frame y", 0.01)
	for _i in range(8):
		view.ClickRightRowForTest(6)
	assert_str(str(ui.MinimapFrameKeyForTest)).is_equal(start_key)

	# ---- AutoPause pauses single-player while a blocking menu is open ----
	view.TriggerLeft(0)
	await get_tree().process_frame
	var auto_pause_text := str(view.RowTextForTest(11))
	view.ClickRightRowForTest(11)
	assert_bool(bool(ui.AutoPauseForTest)).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(get_tree().paused).override_failure_message("AutoPause On should pause with settings open").is_true()
	assert_bool(bool(ui.PausedByGameOptionsForTest)).is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(ui.PlayerInventoryOpen).is_true()
	assert_bool(get_tree().paused).override_failure_message("AutoPause keeps pausing while inventory is open").is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(get_tree().paused).override_failure_message("AutoPause resumes when inventory closes").is_false()
	assert_bool(bool(ui.PausedByGameOptionsForTest)).is_false()
	# Disable AutoPause again; keep the modal usable while paused.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(get_tree().paused).is_true()
	await _open_settings(ui)
	view = _view(ui)
	view.ClickRightRowForTest(11)
	assert_bool(bool(ui.AutoPauseForTest)).is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(get_tree().paused).is_false()
	assert_str(str(view.RowTextForTest(11))).is_equal(auto_pause_text)
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)

func test_ingame_options_extras_frameskip_pickup_highlight_placement_gamepad_ambient() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	# Default Frame Skip = Subtle (2) -> 60 FPS pacing applied on world start.
	assert_int(int(ui.FrameSkipAppliedModeForTest)).is_equal(2)
	assert_int(int(ui.FrameSkipMaxFpsForTest)).is_equal(60)
	assert_bool(bool(ui.AmbientLayerAvailableForTest)).is_true()
	assert_str(str(ui.AmbientLayerBusForTest)).is_equal("Ambient")
	assert_bool(AudioServer.get_bus_index("Ambient") >= 0).is_true()

	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	var view := _view(ui)
	view.TriggerLeft(2)
	await get_tree().process_frame
	var orig_frameskip := str(view.RowTextForTest(3))
	view.ClickRightRowForTest(3)
	assert_int(int(ui.FrameSkipAppliedModeForTest)).is_equal(0)
	assert_int(int(ui.FrameSkipMaxFpsForTest)).is_equal(0)
	view.ClickRightRowForTest(3)
	assert_int(int(ui.FrameSkipAppliedModeForTest)).is_equal(1)
	assert_int(int(ui.FrameSkipMaxFpsForTest)).is_equal(60)
	view.ClickRightRowForTest(3)
	assert_int(int(ui.FrameSkipAppliedModeForTest)).is_equal(2)
	assert_int(int(ui.FrameSkipMaxFpsForTest)).is_equal(60)
	assert_str(str(view.RowTextForTest(3))).is_equal(orig_frameskip)
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame

	# ---- Show Item Text pickup popups + Highlight New Items ----
	player.ClearMainInventory()
	player.SetTrashForTest("", 0, 0)
	var drop1 = world.SpawnManager.SpawnDroppedItem("Gel", 5, player.global_position + Vector3(0.6, 0.4, 0.0))
	assert_object(drop1).is_not_null()
	if drop1 != null:
		drop1.PickupForTest()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.PickupTextCountForTest)).is_equal(1)
	var gel_name := _tr("Items.ItemName.Gel")
	if gel_name == "Items.ItemName.Gel":
		gel_name = "Gel"
	assert_bool(str(ui.PickupTextSummaryForTest).contains(gel_name)).is_true()
	assert_bool(bool(player.SlotNewAndShinyForTest(0))).is_true()
	# Stacking the same item updates the existing popup instead of adding a second one.
	var drop2 = world.SpawnManager.SpawnDroppedItem("Gel", 3, player.global_position + Vector3(0.5, 0.4, 0.0))
	assert_object(drop2).is_not_null()
	if drop2 != null:
		drop2.PickupForTest()
	await get_tree().process_frame
	assert_int(int(ui.PickupTextCountForTest)).is_equal(1)
	assert_bool(str(ui.PickupTextSummaryForTest).contains("(8)")).is_true()
	# Open inventory: new item slot uses Inventory_Back15.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	var slot0 := ui.find_child("InvSlot_0", true, false) as Control
	var slot0_bg := slot0.find_child("Bg", true, false) as TextureRect if slot0 != null else null
	assert_object(slot0_bg).is_not_null()
	if slot0_bg != null:
		assert_str(str(slot0_bg.texture.resource_path)).ends_with("Inventory_Back15.png")
	# Highlight New Items Off removes Back15 while NewAndShiny remains set.
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	var hybrid_text := str(view.RowTextForTest(3))
	view.ClickRightRowForTest(3)
	assert_bool(bool(ui.HighlightNewItemsForTest)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	if slot0_bg != null:
		assert_bool(str(slot0_bg.texture.resource_path).ends_with("Inventory_Back15.png")).is_false()
		assert_str(str(slot0_bg.texture.resource_path)).ends_with("Inventory_Back9.png")
	# Restore Highlight New Items On -> Back15 returns.
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	view.ClickRightRowForTest(3)
	assert_bool(bool(ui.HighlightNewItemsForTest)).is_true()
	assert_str(str(view.RowTextForTest(3))).is_equal(hybrid_text)
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	if slot0_bg != null:
		assert_str(str(slot0_bg.texture.resource_path)).ends_with("Inventory_Back15.png")
	# Closing inventory clears newAndShiny flags (vanilla Player.OpenInventory).
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(player.SlotNewAndShinyForTest(0))).is_false()
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	slot0_bg = (ui.find_child("InvSlot_0", true, false) as Control).find_child("Bg", true, false) as TextureRect
	if slot0_bg != null:
		assert_str(str(slot0_bg.texture.resource_path)).ends_with("Inventory_Back9.png")
	ui.HandleEscape()
	await get_tree().process_frame

	# Popup lifetime (~60 ticks) expires automatically.
	await get_tree().create_timer(1.25).timeout
	assert_int(int(ui.PickupTextCountForTest)).is_equal(0)

	# Show Item Text Off suppresses new pickups.
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	var orig_show_text := str(view.RowTextForTest(0))
	view.ClickRightRowForTest(0)
	assert_bool(bool(ui.ShowItemTextForTest)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	player.ClearMainInventory()
	var drop3 = world.SpawnManager.SpawnDroppedItem("Gel", 2, player.global_position + Vector3(0.5, 0.4, 0.0))
	if drop3 != null:
		drop3.PickupForTest()
	await get_tree().process_frame
	assert_int(int(ui.PickupTextCountForTest)).is_equal(0)
	# Restore Show Item Text On.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	view.ClickRightRowForTest(0)
	assert_str(str(view.RowTextForTest(0))).is_equal(orig_show_text)
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame

	# ---- Placement Preview ghost (3D mapping) ----
	player.ClearMainInventory()
	player.GiveItem("DirtBlock", 10)
	assert_bool(player.SelectItemById("DirtBlock")).is_true()
	var voxel_tool = world.Terrain.get_voxel_tool()
	var base_voxel := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var target_cell := base_voxel + Vector3i(0, 3, -4)
	var stone := int(world.GetBlockModel("Stone"))
	for dx in range(-1, 2):
		for dy in range(0, 3):
			for dz in range(0, 5):
				voxel_tool.set_voxel(target_cell + Vector3i(dx, dy, dz), 0)
	voxel_tool.set_voxel(target_cell, stone)
	await get_tree().process_frame
	var camera := get_tree().root.get_camera_3d()
	assert_object(camera).is_not_null()
	if camera != null:
		var target_world: Vector3 = world.Terrain.to_global(Vector3(target_cell) + Vector3(0.5, 0.5, 0.5))
		camera.global_position = target_world + Vector3(0.0, 1.4, 3.2)
		camera.look_at(target_world, Vector3.UP)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.PlacementPreviewActiveForTest)).is_true()
	assert_bool(bool(player.PlacementPreviewTargetAvailableForTest)).is_true()
	var ghost := ui.PlacementPreviewGhostForTest as Node3D
	assert_object(ghost).is_not_null()
	if ghost != null:
		assert_bool(ghost.visible).is_true()
		var expected_cell: Vector3i = ui.PlacementPreviewCellForTest
		var expected_ghost_pos: Vector3 = world.Terrain.to_global(Vector3(expected_cell) + Vector3(0.5, 0.5, 0.5))
		assert_bool(ghost.global_position.is_equal_approx(expected_ghost_pos)).is_true()
	# Placement Preview Off hides ghost.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	view.ClickRightRowForTest(2)
	assert_bool(bool(ui.PlacementPreviewForTest)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.PlacementPreviewActiveForTest)).is_false()
	if ghost != null:
		assert_bool(ghost.visible).is_false()
	# Restore Placement Preview On.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	view.ClickRightRowForTest(2)
	assert_bool(bool(ui.PlacementPreviewForTest)).is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	player.ClearMainInventory()

	# ---- Gamepad instructions overlay ----
	ui.SetGamepadConnectedForTest(true)
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.GamepadInstructionsVisibleForTest)).is_true()
	assert_str(str(ui.GamepadInstructionsTextForTest)).is_equal(_tr("Main.Terraria3D.GamepadHints.Inventory"))
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	view.ClickRightRowForTest(5)
	assert_str(str(view.RowTextForTest(5))).is_equal(_tr("Legacy.LegacyMenu.241"))
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.GamepadInstructionsVisibleForTest)).is_false()
	# Restore Gamepad Instructions On and verify gameplay context text.
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(1)
	await get_tree().process_frame
	view.ClickRightRowForTest(5)
	assert_str(str(view.RowTextForTest(5))).is_equal(_tr("Legacy.LegacyMenu.242"))
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.GamepadInstructionsVisibleForTest)).is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.GamepadInstructionsVisibleForTest)).is_true()
	assert_str(str(ui.GamepadInstructionsTextForTest)).is_equal(_tr("Main.Terraria3D.GamepadHints.Gameplay"))
	ui.SetGamepadConnectedForTest(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.GamepadInstructionsVisibleForTest)).is_false()
	await Helper.dispose_world(self, world)

func _spawn_live_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	world.WorldEvents.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]

func test_ingame_options_hover_control_set_bonus_and_lock_on() -> void:
	var holder: Array = await _spawn_live_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	var camera := get_tree().root.get_camera_3d()
	# ---- Hover Controls: Hold (default) vs Click mode ----
	player.ClearMainInventory()
	player.GiveItem("CosmicCarKey", 1)
	assert_bool(player.SelectItemById("CosmicCarKey")).is_true()
	assert_bool(player.ToggleMount()).is_true()
	assert_bool(bool(player.SpecialEquip.IsHoverMount)).is_true()
	# Clear flight space and lift the player away from the floor.
	var pvoxel := Vector3i(world.Terrain.to_local(player.global_position).floor())
	var tool = world.Terrain.get_voxel_tool()
	for dx in range(-3, 4):
		for dy in range(0, 12):
			for dz in range(-3, 4):
				tool.set_voxel(pvoxel + Vector3i(dx, dy, dz), 0)
	player.global_position = world.Terrain.to_global(Vector3(pvoxel) + Vector3(0.5, 7.0, 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	await get_tree().physics_frame
	# Hold mode: releasing jump drops hover thrust.
	Input.action_press("jump")
	await get_tree().physics_frame
	Input.action_release("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.HoverKeepingUpForTest)).is_false()
	var hold_after_release: float = float(player.velocity.y)
	# Enable Hover Controls Click via General row 15.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	var view := _view(ui)
	view.ClickRightRowForTest(15)
	assert_bool(bool(ui.HoverControlClickForTest)).is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	player.global_position = world.Terrain.to_global(Vector3(pvoxel) + Vector3(0.5, 7.0, 0.5))
	player.velocity = Vector3.ZERO
	await get_tree().physics_frame
	Input.action_press("jump")
	await get_tree().physics_frame
	Input.action_release("jump")
	await get_tree().physics_frame
	await get_tree().physics_frame
	await get_tree().physics_frame
	assert_bool(bool(player.HoverKeepingUpForTest)).is_true()
	assert_bool(float(player.velocity.y) > hold_after_release).override_failure_message(
		"Click Hover Controls should keep hovering upward after releasing jump").is_true()
	# Tap Down cancels the latched upward thrust (vanilla tryKeepingHoveringUp = false).
	Input.action_press("move_back")
	await get_tree().physics_frame
	Input.action_release("move_back")
	await get_tree().physics_frame
	assert_bool(bool(player.HoverKeepingUpForTest)).is_false()
	assert_bool(bool(player.HoverKeepingDownForTest)).is_false()
	# A second Down tap latches downward hover.
	Input.action_press("move_back")
	await get_tree().physics_frame
	Input.action_release("move_back")
	await get_tree().physics_frame
	assert_bool(bool(player.HoverKeepingDownForTest)).is_true()
	# Tap Up cancels the downward latch.
	Input.action_press("jump")
	await get_tree().physics_frame
	Input.action_release("jump")
	await get_tree().physics_frame
	assert_bool(bool(player.HoverKeepingDownForTest)).is_false()
	# Restore Hover Controls Hold.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.ClickRightRowForTest(15)
	assert_bool(bool(ui.HoverControlClickForTest)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	player.ToggleMount()
	player.set_physics_process(false)

	# ---- Activate Set Bonuses: Down (default) vs Up (reversed) ----
	for piece in ["VortexHelmet", "VortexBreastplate", "VortexLeggings"]:
		player.GiveItem(piece, 1)
		assert_bool(player.EquipSelectedArmor(piece)).is_true()
	player.RefreshAppearance()
	await get_tree().process_frame
	await get_tree().create_timer(0.35).timeout
	# Default: double-tap Down (S) toggles Vortex stealth.
	player.HandleArmorSetBonusTapForTest(KEY_DOWN)
	await get_tree().process_frame
	player.HandleArmorSetBonusTapForTest(KEY_DOWN)
	assert_bool(bool(player.VortexStealthActive)).is_true()
	await get_tree().create_timer(0.35).timeout
	player.HandleArmorSetBonusTapForTest(KEY_DOWN)
	await get_tree().process_frame
	player.HandleArmorSetBonusTapForTest(KEY_DOWN)
	assert_bool(bool(player.VortexStealthActive)).is_false()
	# Reverse preference: Up (W) activates, Down (S) does nothing.
	await get_tree().create_timer(0.35).timeout
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.ClickRightRowForTest(13)
	assert_bool(bool(ui.ReversedUpDownArmorSetBonusesForTest)).is_true()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	player.HandleArmorSetBonusTapForTest(KEY_S)
	await get_tree().process_frame
	player.HandleArmorSetBonusTapForTest(KEY_S)
	assert_bool(bool(player.VortexStealthActive)).is_false()
	await get_tree().create_timer(0.35).timeout
	player.HandleArmorSetBonusTapForTest(KEY_W)
	await get_tree().process_frame
	player.HandleArmorSetBonusTapForTest(KEY_W)
	assert_bool(bool(player.VortexStealthActive)).is_true()
	# Restore Reverse preference off.
	await get_tree().create_timer(0.35).timeout
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.ClickRightRowForTest(13)
	assert_bool(bool(ui.ReversedUpDownArmorSetBonusesForTest)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame

	# ---- Lock On Priority selection ----
	assert_bool(InputMap.has_action("LockOn3D")).is_true()
	var cam: Camera3D = get_tree().root.get_camera_3d()
	assert_object(cam).is_not_null()
	if cam != null:
		cam.global_position = player.global_position + Vector3(0.0, 1.6, 0.0)
		cam.look_at(cam.global_position + Vector3(0.0, 0.0, -10.0), Vector3.UP)
	await get_tree().process_frame
	var cam_forward: Vector3 = -cam.global_basis.z.normalized()
	var cam_right: Vector3 = cam.global_basis.x.normalized()
	var close_pos: Vector3 = cam.global_position + cam_forward * 5.0 + cam_right * 6.0
	var far_pos: Vector3 = cam.global_position + cam_forward * 14.0
	# Clean any spawns left from earlier and spawn exactly two targets.
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	await get_tree().process_frame
	var before_ids := {}
	for enemy in get_tree().get_nodes_in_group("enemy"):
		before_ids[enemy.get_instance_id()] = true
	world.SpawnManager.SpawnMinion("Zombie", close_pos)
	await get_tree().process_frame
	await get_tree().process_frame
	var close_enemy: Node3D = null
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not before_ids.has(enemy.get_instance_id()):
			close_enemy = enemy
			break
	assert_object(close_enemy).is_not_null()
	if close_enemy != null:
		close_enemy.set_physics_process(false)
		close_enemy.global_position = close_pos
	before_ids.clear()
	for enemy in get_tree().get_nodes_in_group("enemy"):
		before_ids[enemy.get_instance_id()] = true
	world.SpawnManager.SpawnMinion("Zombie", far_pos)
	await get_tree().process_frame
	await get_tree().process_frame
	var far_enemy: Node3D = null
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy) and not before_ids.has(enemy.get_instance_id()):
			far_enemy = enemy
			break
	assert_object(far_enemy).is_not_null()
	if far_enemy != null:
		far_enemy.set_physics_process(false)
		far_enemy.global_position = far_pos
	await get_tree().process_frame
	assert_int(int(ui.LockOnCandidateCountForTest)).is_equal(2)
	# Default ThreeDS/Clearest-line prefers target near camera center (far straight ahead).
	ui.ClearLockOnTarget()
	ui.CycleLockOnTarget()
	assert_bool(bool(ui.LockOnActiveForTest)).is_true()
	assert_int(int(ui.LockOnTargetInstanceIdForTest)).is_equal(far_enemy.get_instance_id() if far_enemy != null else 0)
	ui.ClearLockOnTarget()
	assert_bool(bool(ui.LockOnActiveForTest)).is_false()
	# Switch Lock On Priority to Target Closest via Cursor row 11.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(3)
	await get_tree().process_frame
	view.ClickRightRowForTest(11)
	assert_int(int(ui.LockOnPriorityIndexForTest)).is_equal(1)
	assert_str(str(view.RowTextForTest(11))).is_equal(_tr("Legacy.LegacyMenu.233"))
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	# Camera may have been reset by UI? Keep our fixed test camera transform.
	if cam != null:
		cam.global_position = player.global_position + Vector3(0.0, 1.6, 0.0)
		cam.look_at(cam.global_position + cam_forward * 10.0, Vector3.UP)
	ui.CycleLockOnTarget()
	assert_int(int(ui.LockOnTargetInstanceIdForTest)).is_equal(close_enemy.get_instance_id() if close_enemy != null else -1)
	# Restore ThreeDS priority (2) and clear lock.
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await _open_settings(ui)
	view = _view(ui)
	view.TriggerLeft(3)
	await get_tree().process_frame
	view.ClickRightRowForTest(11)
	assert_int(int(ui.LockOnPriorityIndexForTest)).is_equal(2)
	assert_str(str(view.RowTextForTest(11))).is_equal(_tr("Legacy.LegacyMenu.234"))
	ui.HandleEscape()
	await get_tree().process_frame
	ui.HandleEscape()
	await get_tree().process_frame
	ui.ClearLockOnTarget()
	await Helper.dispose_world(self, world)
