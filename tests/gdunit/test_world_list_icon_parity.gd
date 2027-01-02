extends GdUnitTestSuite

# Regression for UI-WORLD-LIST-VANILLA-SEED-ICON-PARITY:
# WorldChoose cards use vanilla AWorldListItem seed icons, Hallow hardmode
# variants, mixed-seed bottom-left overlay, Moon Lord completion overlay, and
# the 7x16 IconEverythingAnimated glitch sheet for For the Worthy + Remix.

const WORLDS := [
	{
		"name": "WorldIconTestDrunkFTW", "evil": "Crimson",
		"drunk": true, "ftw": true, "remix": false,
		"state": {"IsHardmode": true, "DefeatedBosses": ["MoonLord"]},
	},
	{
		"name": "WorldIconTestZenith", "evil": "Corruption",
		"drunk": false, "ftw": true, "remix": true,
		"state": null,
	},
	{
		"name": "WorldIconTestCrimsonRemix", "evil": "Crimson",
		"drunk": false, "ftw": false, "remix": true,
		"state": null,
	},
	{
		"name": "WorldIconTestPlain", "evil": "Corruption",
		"drunk": false, "ftw": false, "remix": false,
		"state": null,
	},
]

func _write_world(entry: Dictionary) -> void:
	var name := str(entry["name"])
	var wld_path := ProjectSettings.globalize_path("user://Worlds/%s.wld" % name)
	DirAccess.make_dir_recursive_absolute(wld_path.get_base_dir())
	var f := FileAccess.open(wld_path, FileAccess.WRITE)
	f.store_string(JSON.stringify({
		"WorldName": name,
		"Seed": 2026,
		"WorldSize": "Medium",
		"Difficulty": "Classic",
		"WorldEvil": str(entry["evil"]),
		"DrunkWorld": bool(entry["drunk"]),
		"GetGoodWorld": bool(entry["ftw"]),
		"RemixWorld": bool(entry["remix"]),
		"IsFavorite": false,
		"CreatedAt": "2026-01-01",
	}))
	f.close()
	var state = entry["state"]
	if state != null:
		var state_path := ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % name)
		DirAccess.make_dir_recursive_absolute(state_path.get_base_dir())
		var sf := FileAccess.open(state_path, FileAccess.WRITE)
		sf.store_string(JSON.stringify(state))
		sf.close()

func _cleanup_world(entry: Dictionary) -> void:
	var name := str(entry["name"])
	for path in [
		ProjectSettings.globalize_path("user://Worlds/%s.wld" % name),
		ProjectSettings.globalize_path("user://Worlds/%s/world_state.json" % name),
	]:
		if FileAccess.file_exists(path):
			DirAccess.remove_absolute(path)

func test_world_cards_render_vanilla_seed_icons_animation_and_overlays() -> void:
	for entry in WORLDS:
		_write_world(entry)
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	menu.get_node("Mask").hide()
	var worlds: Control = menu.get_node("WorldChoose")
	worlds.LoadAndShow()
	await get_tree().process_frame
	await get_tree().process_frame

	var drunk_ftw_card := worlds.find_child("WorldCard_WorldIconTestDrunkFTW", true, false)
	assert_object(drunk_ftw_card).override_failure_message("Missing Drunk+FTW card").is_not_null()
	if drunk_ftw_card != null:
		var view = drunk_ftw_card.find_child("WorldIcon", true, false)
		assert_object(view).override_failure_message("Missing Drunk+FTW icon view").is_not_null()
		if view != null:
			assert_str(str(view.FrameResourcesForTest())).is_equal(
				"UI/IconHallowCorruptionCrimson,UI/IconHallowCrimsonFTW")
			assert_bool(bool(view.IsAnimatedForTest())).is_false()
			assert_bool(bool(view.IsCyclingForTest())).is_true()
			assert_bool(bool(view.MixedSeedVisibleForTest())).is_true()
			assert_bool(bool(view.CompletionVisibleForTest())).is_true()
			assert_int(int(view.CurrentFrameIndexForTest())).is_equal(0)
			view.AdvanceForTest(0.80)
			assert_int(int(view.CurrentFrameIndexForTest())).is_equal(1)

	var zenith_card := worlds.find_child("WorldCard_WorldIconTestZenith", true, false)
	assert_object(zenith_card).override_failure_message("Missing Zenith card").is_not_null()
	if zenith_card != null:
		var view = zenith_card.find_child("WorldIcon", true, false)
		assert_object(view).override_failure_message("Missing Zenith icon view").is_not_null()
		if view != null:
			assert_str(str(view.FrameResourcesForTest())).is_equal("UI/IconEverythingAnimated")
			assert_bool(bool(view.IsAnimatedForTest())).is_true()
			assert_bool(bool(view.IsCyclingForTest())).is_false()
			assert_bool(bool(view.MixedSeedVisibleForTest())).is_false()
			assert_bool(bool(view.CompletionVisibleForTest())).is_false()
			assert_int(int(view.GlitchFrameForTest())).is_equal(0)
			# The glitch sheet cycles through 16 rows; sample incrementally so a wrap back
			# to row 0 does not look like no progress.
			var glitch_advanced := false
			for _step in range(40):
				view.AdvanceForTest(0.1)
				if int(view.GlitchFrameForTest()) != 0:
					glitch_advanced = true
					break
			assert_bool(glitch_advanced).override_failure_message(
				"Zenith glitch sheet did not advance").is_true()

	var remix_card := worlds.find_child("WorldCard_WorldIconTestCrimsonRemix", true, false)
	assert_object(remix_card).override_failure_message("Missing Crimson Remix card").is_not_null()
	if remix_card != null:
		var view = remix_card.find_child("WorldIcon", true, false)
		assert_object(view).override_failure_message("Missing Crimson Remix icon view").is_not_null()
		if view != null:
			assert_str(str(view.FrameResourcesForTest())).is_equal("UI/IconCrimsonRemix")
			assert_bool(bool(view.IsCyclingForTest())).is_false()
			assert_bool(bool(view.MixedSeedVisibleForTest())).is_false()
			assert_bool(bool(view.CompletionVisibleForTest())).is_false()

	var plain_card := worlds.find_child("WorldCard_WorldIconTestPlain", true, false)
	assert_object(plain_card).override_failure_message("Missing plain card").is_not_null()
	if plain_card != null:
		var view = plain_card.find_child("WorldIcon", true, false)
		assert_object(view).override_failure_message("Missing plain icon view").is_not_null()
		if view != null:
			assert_str(str(view.FrameResourcesForTest())).is_equal("UI/IconCorruption")
			assert_bool(bool(view.IsCyclingForTest())).is_false()

	menu.queue_free()
	await get_tree().process_frame
	for entry in WORLDS:
		_cleanup_world(entry)
