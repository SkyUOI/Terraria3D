extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const IDS := [
	"FIRST_KILL", "TIMBER", "BENCHED", "YOU_CAN_DO_IT", "EYE_ON_YOU", "STILL_HUNGRY",
	"GAIN_TORCH_GODS_FAVOR", "CHAMPION_OF_TERRARIA", "WALK_THE_PLANK", "TIN_FOIL_HATTER",
	"DEFEAT_DREADNAUTILUS", "DEFEAT_OLD_ONES_ARMY_TIER3", "PET_THE_PET",
]

# Vanilla AchievementInitializer.RegisterIconIndex values for the 11 vanilla IDs;
# FIRST_KILL is a Terraria3D-only achievement mapped to BLOODBATH icon 38.
const ICON_INDICES := {
	"TIMBER": 0,
	"EYE_ON_YOU": 9,
	"STILL_HUNGRY": 19,
	"CHAMPION_OF_TERRARIA": 37,
	"FIRST_KILL": 38,
	"WALK_THE_PLANK": 41,
	"TIN_FOIL_HATTER": 43,
	"YOU_CAN_DO_IT": 85,
	"BENCHED": 88,
	"DEFEAT_DREADNAUTILUS": 93,
	"DEFEAT_OLD_ONES_ARMY_TIER3": 94,
	"PET_THE_PET": 100,
	"GAIN_TORCH_GODS_FAVOR": 109,
}

# Vanilla AchievementCategory values: Slayer=0, Collector=1, Explorer=2, Challenger=3.
const CATEGORY_INDICES := {
	"FIRST_KILL": 0, "TIMBER": 1, "BENCHED": 1, "YOU_CAN_DO_IT": 0,
	"EYE_ON_YOU": 3, "STILL_HUNGRY": 3, "GAIN_TORCH_GODS_FAVOR": 3,
	"CHAMPION_OF_TERRARIA": 3, "WALK_THE_PLANK": 0, "TIN_FOIL_HATTER": 0,
	"DEFEAT_DREADNAUTILUS": 0, "DEFEAT_OLD_ONES_ARMY_TIER3": 0, "PET_THE_PET": 3,
}

const ASSETS := {
	"Achievements": "Achievements.png",
	"Achievement_Borders": "Achievement_Borders.png",
	"Achievement_Borders_MouseHover": "Achievement_Borders_MouseHover.png",
	"Achievement_Categories": "Achievement_Categories.png",
	"Achievement_InnerPanelTop": "Achievement_InnerPanelTop.png",
	"Achievement_InnerPanelBottom": "Achievement_InnerPanelBottom.png",
	"Achievement_InnerPanelBottom_Large": "Achievement_InnerPanelBottom_Large.png",
}


func _seed_achievements(ids: Array) -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": ids}))


func _open_menu(unlocked: Array) -> Array:
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	_seed_achievements(unlocked)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	get_tree().root.add_child(menu)
	get_tree().current_scene = menu
	await get_tree().process_frame
	await get_tree().process_frame
	menu.get_node("Mask").hide()
	menu.get_node("MainButtons/Achievements").emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	return [menu, menu.find_child("AchievementsView", true, false)]


func _dispose_menu(menu: Node) -> void:
	if is_instance_valid(menu):
		menu.queue_free()
	await get_tree().create_timer(0.15).timeout
	await get_tree().process_frame


func _card_names(view: Node) -> Array:
	var list := view.find_child("AchievementsList", true, false)
	var names: Array = []
	if list == null:
		return names
	for child in list.get_children():
		if str(child.name).begins_with("Achievement_"):
			names.append(str(child.name).trim_prefix("Achievement_"))
	return names


func _visible_card_ids(view: Node) -> Array:
	var out: Array = []
	for id in IDS:
		var card := view.find_child("Achievement_" + str(id), true, false)
		if card != null and card.is_visible_in_tree():
			out.append(str(id))
	return out


func test_achievements_assets_layout_and_vanilla_categories() -> void:
	var expected_sizes := {
		"Achievements": Vector2i(1054, 1186),
		"Achievement_Borders": Vector2i(72, 72),
		"Achievement_Borders_MouseHover": Vector2i(80, 80),
		"Achievement_Categories": Vector2i(136, 68),
		"Achievement_InnerPanelTop": Vector2i(6, 22),
		"Achievement_InnerPanelBottom": Vector2i(19, 39),
		"Achievement_InnerPanelBottom_Large": Vector2i(19, 60),
	}
	for asset_name in ASSETS:
		var path := "res://resources/images/UI/" + str(ASSETS[asset_name])
		assert_bool(ResourceLoader.exists(path)).override_failure_message(
			"Missing vanilla achievement UI asset " + path).is_true()
		if ResourceLoader.exists(path):
			var texture: Texture2D = load(path)
			var expected: Vector2i = expected_sizes[asset_name]
			assert_int(texture.get_width()).is_equal(expected.x)
			assert_int(texture.get_height()).is_equal(expected.y)

	var holder: Array = await _open_menu(["TIMBER"])
	var menu: Node = holder[0]
	var view: Node = holder[1]
	assert_object(view).is_not_null()
	assert_bool(view.is_visible_in_tree()).is_true()
	var panel: Control = view.find_child("AchievementsPanelBox", true, false)
	assert_object(panel).is_not_null()
	var viewport_rect := get_tree().root.get_visible_rect()
	assert_bool(viewport_rect.encloses(panel.get_global_rect())).override_failure_message(
		"Achievements panel must fit inside the viewport").is_true()
	assert_str((view.find_child("AchievementTitle", true, false) as Label).text).is_equal(
		str(TranslationServer.translate("Main.UI.Achievements")))
	var back: Button = view.find_child("AchievementBackButton", true, false)
	assert_object(back).is_not_null()
	assert_bool(back.is_visible_in_tree()).is_true()
	assert_str((back.get_node("Visual/Content/TextLabel") as Label).text).is_equal(
		str(TranslationServer.translate("Main.UI.Back")))

	# All 13 registered achievements are present with vanilla icon strip frames.
	for id in IDS:
		var card := view.find_child("Achievement_" + str(id), true, false) as Control
		assert_object(card).override_failure_message("Missing achievement card " + str(id)).is_not_null()
		if card == null:
			continue
		var unlocked := str(id) == "TIMBER"
		assert_bool(bool(card.get_meta("unlocked"))).is_equal(unlocked)
		assert_int(int(card.get_meta("category_index"))).override_failure_message(
			"Vanilla AchievementCategory value mismatch for " + str(id)).is_equal(
				int(CATEGORY_INDICES[id]))
		var icon_index := int(ICON_INDICES[id])
		assert_int(int(card.get_meta("icon_index"))).is_equal(icon_index)
		var icon := card.find_child("Icon", true, false) as TextureRect
		assert_object(icon).is_not_null()
		var atlas := icon.texture as AtlasTexture
		assert_object(atlas).is_not_null()
		assert_str(atlas.atlas.resource_path.get_file()).is_equal("Achievements.png")
		var expected_x: int = (icon_index % 8) * 66 + (0 if unlocked else 528)
		var expected_y: int = int(icon_index / 8) * 66
		assert_int(int(atlas.region.position.x)).override_failure_message(
			"Icon frame mismatch for " + str(id)).is_equal(expected_x)
		assert_int(int(atlas.region.position.y)).is_equal(expected_y)
		assert_int(int(atlas.region.size.x)).is_equal(64)
		assert_int(int(atlas.region.size.y)).is_equal(64)
		var border := card.find_child("IconBorder", true, false) as TextureRect
		assert_object(border).is_not_null()
		assert_str(border.texture.resource_path.get_file()).is_equal("Achievement_Borders.png")
		var category_icon := card.find_child("CategoryIcon", true, false) as TextureRect
		var category_atlas := category_icon.texture as AtlasTexture
		assert_str(category_atlas.atlas.resource_path.get_file()).is_equal("Achievement_Categories.png")
		assert_int(int(category_atlas.region.position.x)).is_equal(int(CATEGORY_INDICES[id]) * 34)
		assert_int(int(category_atlas.region.position.y)).is_equal(0)
		assert_bool((card.find_child("NameLabel", true, false) as Label).text.contains(
			str(TranslationServer.translate("Main.Achievements.%s_Name" % str(id)))
			if str(id) != "FIRST_KILL"
			else str(TranslationServer.translate("Main.Terraria3D.Achievement.FIRST_KILL.Name")))).is_true()
		assert_int(int(round(card.size.y))).is_equal(82)
		assert_bool(card.size.x > 300.0).is_true()

	# Default sort: unlocked first, then alphabetical ID.
	var names := _card_names(view)
	var expected_order := [
		"TIMBER", "BENCHED", "CHAMPION_OF_TERRARIA", "DEFEAT_DREADNAUTILUS",
		"DEFEAT_OLD_ONES_ARMY_TIER3", "EYE_ON_YOU", "FIRST_KILL", "GAIN_TORCH_GODS_FAVOR",
		"PET_THE_PET", "STILL_HUNGRY", "TIN_FOIL_HATTER", "WALK_THE_PLANK", "YOU_CAN_DO_IT",
	]
	assert_array(names).override_failure_message(
		"Unexpected default achievement order: " + str(names)).is_equal(expected_order)

	# Category toggle frames come from Achievement_Categories 4x2 sheet.
	for i in 4:
		var toggle := view.find_child("CategoryToggle_%d" % i, true, false) as TextureButton
		assert_object(toggle).override_failure_message("Missing CategoryToggle_%d" % i).is_not_null()
		var on_atlas := toggle.texture_normal as AtlasTexture
		assert_str(on_atlas.atlas.resource_path.get_file()).is_equal("Achievement_Categories.png")
		assert_int(int(on_atlas.region.position.x)).is_equal(i * 34)
		assert_int(int(on_atlas.region.position.y)).is_equal(0)
		assert_int(int(on_atlas.region.size.x)).is_equal(32)
		assert_int(int(on_atlas.region.size.y)).is_equal(32)
	var collector_toggle := view.find_child("CategoryToggle_1", true, false) as TextureButton
	collector_toggle.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(bool(collector_toggle.get_meta("is_on"))).is_false()
	var off_atlas := collector_toggle.texture_normal as AtlasTexture
	assert_int(int(off_atlas.region.position.x)).is_equal(34)
	assert_int(int(off_atlas.region.position.y)).is_equal(34)
	assert_bool((view.find_child("Achievement_TIMBER", true, false) as Control).is_visible_in_tree()).is_false()
	assert_bool((view.find_child("Achievement_BENCHED", true, false) as Control).is_visible_in_tree()).is_false()
	assert_bool((view.find_child("Achievement_EYE_ON_YOU", true, false) as Control).is_visible_in_tree()).is_true()
	# Category tooltip follows hover.
	var challenger_toggle := view.find_child("CategoryToggle_3", true, false) as TextureButton
	challenger_toggle.emit_signal("mouse_entered")
	await get_tree().process_frame
	var tooltip := view.find_child("AchievementCategoryTooltip", true, false) as Label
	assert_bool(tooltip.is_visible_in_tree()).is_true()
	assert_str(tooltip.text).is_equal(str(TranslationServer.translate("Main.Achievements.ChallengerCategory")))
	challenger_toggle.emit_signal("mouse_exited")
	await get_tree().process_frame
	assert_bool(tooltip.is_visible_in_tree()).is_false()
	await _dispose_menu(menu)


func test_achievements_sort_filter_localization_and_back() -> void:
	var holder: Array = await _open_menu(
		["TIMBER", "EYE_ON_YOU", "WALK_THE_PLANK", "DEFEAT_DREADNAUTILUS"])
	var menu: Node = holder[0]
	var view: Node = holder[1]
	assert_object(view).is_not_null()
	var names := _card_names(view)
	assert_array(names.slice(0, 4)).override_failure_message(
		"Unlocked achievements must be sorted first by ID: " + str(names)).is_equal(
			["DEFEAT_DREADNAUTILUS", "EYE_ON_YOU", "TIMBER", "WALK_THE_PLANK"])
	assert_str(str(names[4])).is_equal("BENCHED")

	# Slayer off hides all six Slayer cards; Collector/Explorer/Challenger stay.
	var slayer_toggle := view.find_child("CategoryToggle_0", true, false) as TextureButton
	slayer_toggle.emit_signal("pressed")
	await get_tree().process_frame
	var visible_after_slayer := _visible_card_ids(view)
	visible_after_slayer.sort()
	assert_array(visible_after_slayer).override_failure_message(
		"Slayer filter should leave Collector/Challenger cards: " + str(visible_after_slayer)).is_equal(
			["BENCHED", "CHAMPION_OF_TERRARIA", "EYE_ON_YOU", "GAIN_TORCH_GODS_FAVOR",
				"PET_THE_PET", "STILL_HUNGRY", "TIMBER"])
	# Disabling all remaining categories leaves zero visible cards.
	(view.find_child("CategoryToggle_1", true, false) as TextureButton).emit_signal("pressed")
	(view.find_child("CategoryToggle_2", true, false) as TextureButton).emit_signal("pressed")
	(view.find_child("CategoryToggle_3", true, false) as TextureButton).emit_signal("pressed")
	await get_tree().process_frame
	assert_array(_visible_card_ids(view)).is_empty()
	for i in range(4):
		(view.find_child("CategoryToggle_%d" % i, true, false) as TextureButton).emit_signal("pressed")
	await get_tree().process_frame
	assert_int(_visible_card_ids(view).size()).is_equal(13)

	# Localization follows TranslationServer for both shipped base locales.
	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		var panel := menu.find_child("AchievementsPanel", true, false)
		panel.hide()
		panel.show()
		await get_tree().process_frame
		await get_tree().process_frame
		assert_str((view.find_child("AchievementTitle", true, false) as Label).text).is_equal(
			str(TranslationServer.translate("Main.UI.Achievements")))
		var back: Button = view.find_child("AchievementBackButton", true, false)
		assert_str((back.get_node("Visual/Content/TextLabel") as Label).text).is_equal(
			str(TranslationServer.translate("Main.UI.Back")))
		for id in IDS:
			var card := view.find_child("Achievement_" + str(id), true, false)
			assert_object(card).is_not_null()
			var name_key := "Main.Achievements.%s_Name" % str(id)
			if str(id) == "FIRST_KILL":
				name_key = "Main.Terraria3D.Achievement.FIRST_KILL.Name"
			var desc_key := "Main.Achievements.%s_Description" % str(id)
			if str(id) == "FIRST_KILL":
				desc_key = "Main.Terraria3D.Achievement.FIRST_KILL.Description"
			assert_bool(str(TranslationServer.translate(name_key)) != name_key).override_failure_message(
				"Missing %s localization for %s" % [locale, name_key]).is_true()
			assert_bool(str(TranslationServer.translate(desc_key)) != desc_key).override_failure_message(
				"Missing %s localization for %s" % [locale, desc_key]).is_true()
			assert_str((card.find_child("NameLabel", true, false) as Label).text).is_equal(
				str(TranslationServer.translate(name_key)))
			var desc_text := (card.find_child("DescriptionLabel", true, false) as Label).text
			assert_bool(desc_text.contains(str(TranslationServer.translate(desc_key)).substr(0, 8))).override_failure_message(
				"Description missing for %s (%s): %s" % [id, locale, desc_text]).is_true()
		for i in 4:
			var toggle := view.find_child("CategoryToggle_%d" % i, true, false) as TextureButton
			toggle.emit_signal("mouse_entered")
			await get_tree().process_frame
			var tooltip := view.find_child("AchievementCategoryTooltip", true, false) as Label
			var category_name: String = ["SlayerCategory", "CollectorCategory", "ExplorerCategory", "ChallengerCategory"][i]
			assert_str(tooltip.text).is_equal(
				str(TranslationServer.translate("Main.Achievements." + category_name)))
			toggle.emit_signal("mouse_exited")
	TranslationServer.set_locale(previous_locale)

	# Vanilla Back button restores main menu buttons.
	var back := view.find_child("AchievementBackButton", true, false) as Button
	back.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(menu.find_child("AchievementsPanel", true, false).visible).is_false()
	assert_bool((menu.get_node("MainButtons") as Control).visible).is_true()
	await _dispose_menu(menu)


func test_achievements_in_game_settings_compact_view() -> void:
	_seed_achievements(["TIMBER", "EYE_ON_YOU"])
	var world: Node = Helper.spawn_world(self)
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.WorldEvents.set_process(false)
	var ui: Node = world.get_node("MainGameUI")
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var settings_btn := ui.find_child("VanillaSettingsButton", true, false) as Control
	assert_object(settings_btn).is_not_null()
	settings_btn.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var category5 := ui.find_child("Category_5", true, false)
	assert_object(category5).is_not_null()
	category5.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame
	var view := ui.find_child("InGameAchievementsView", true, false)
	assert_object(view).override_failure_message(
		"In-game Settings Achievements category must host AchievementsPanelView").is_not_null()
	if view == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(view.is_visible_in_tree()).is_true()
	assert_object(view.find_child("AchievementTitle", true, false)).is_null()
	assert_object(view.find_child("AchievementBackButton", true, false)).is_null()
	var page_rect := (view.get_parent() as Control).get_global_rect()
	assert_bool(page_rect.encloses(view.get_global_rect())).override_failure_message(
		"Compact achievement view must fit inside OptionsPage").is_true()
	for i in 4:
		assert_object(view.find_child("CategoryToggle_%d" % i, true, false)).is_not_null()
	assert_int(_visible_card_ids(view).size()).is_equal(13)
	for id in IDS:
		var card := view.find_child("Achievement_" + str(id), true, false) as Control
		assert_object(card).is_not_null()
		assert_bool(card.size.x > 100.0 and card.size.x <= 658.0).is_true()
		assert_int(int(card.get_meta("category_index"))).is_equal(int(CATEGORY_INDICES[id]))
	var timber := view.find_child("Achievement_TIMBER", true, false) as Control
	assert_bool(bool(timber.get_meta("unlocked"))).is_true()
	var timber_icon := timber.find_child("Icon", true, false) as TextureRect
	var timber_atlas := timber_icon.texture as AtlasTexture
	assert_int(int(timber_atlas.region.position.x)).is_equal(0)
	var slayer := view.find_child("CategoryToggle_0", true, false) as TextureButton
	slayer.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool((view.find_child("Achievement_WALK_THE_PLANK", true, false) as Control).is_visible_in_tree()).is_false()
	assert_bool((view.find_child("Achievement_TIMBER", true, false) as Control).is_visible_in_tree()).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
