class_name TestBestiaryUi
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

const VANILLA_KEYS := [
	"Game.BestiaryInfo.Life", "Game.BestiaryInfo.Attack", "Game.BestiaryInfo.Defense",
	"Game.BestiaryInfo.Knockback", "Game.BestiaryInfo.KnockbackHigh", "Game.BestiaryInfo.KnockbackLow",
	"Game.BestiaryInfo.KnockbackMedium", "Game.BestiaryInfo.KnockbackNone",
	"Game.BestiaryInfo.PercentCollected", "Game.BestiaryInfo.IsBoss",
	"Game.BestiaryInfo.Sort_BestiaryID", "Game.BestiaryInfo.Sort_Alphabetical",
	"Game.BestiaryInfo.Sort_HitPoints", "Game.BestiaryInfo.Sort_Attack", "Game.BestiaryInfo.Sort_Defense",
]

const CUSTOM_KEYS := [
	"Main.Terraria3D.UI.BestiarySearch", "Main.Terraria3D.UI.BestiaryFilter",
	"Main.Terraria3D.UI.BestiarySort", "Main.Terraria3D.UI.BestiaryFilterAll",
	"Main.Terraria3D.UI.BestiaryFilterBoss", "Main.Terraria3D.UI.BestiaryFilterEnemy",
	"Main.Terraria3D.UI.BestiaryFilterTown", "Main.Terraria3D.UI.BestiaryEnemy",
	"Main.Terraria3D.UI.BestiaryTownNpc", "Main.Terraria3D.UI.BestiaryCritter",
	"Main.Terraria3D.UI.BestiaryNoMatches",
]

const BESTIARY_ASSETS := [
	"Stat_HP", "Stat_Attack", "Stat_Defense", "Stat_Knockback", "Portrait_Front",
	"Button_Back", "Button_Forward", "Button_Filtering", "Button_Sorting",
	"Button_Search", "Slot_Back", "Slot_Front", "Slot_Overlay", "Slot_Selection",
	"Icon_Tags_Shadow",
]


func _reset_test_world_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)


func _spawn_world() -> Array:
	_reset_test_world_state()
	var world := Helper.spawn_world(self)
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
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.set_process(false)
	return [world, player]


func _open_bestiary(ui: Node) -> void:
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	var book := ui.find_child("BestiaryButton", true, false)
	assert_object(book).is_not_null()
	if book != null:
		book.emit_signal("pressed")
	await get_tree().process_frame
	await get_tree().process_frame


func _visible_entries(ui: Node) -> Array:
	var out: Array = []
	for node in ui.find_children("Entry_*", "", true, false):
		if node.is_visible_in_tree():
			out.append(node)
	return out


func _set_search(ui: Node, text: String) -> void:
	var search := ui.find_child("BestiarySearch", true, false)
	assert_object(search).is_not_null()
	if search != null:
		search.text = text
		search.emit_signal("text_changed", text)
	await get_tree().process_frame


func _unlock_entry(world: Node, key: String, category: int, kills: int = 50) -> void:
	if category == 1:
		world.WorldEvents.RecordTownNpcChat(key)
		return
	if category == 3:
		world.WorldEvents.RecordBestiarySight(key)
		return
	for _i in range(kills):
		world.WorldEvents.RecordBestiaryKill(key)


func _unlock_all_entries(world: Node, ui: Node) -> void:
	for node in ui.find_children("Entry_*", "", true, false):
		var key := str(node.get_meta("bestiary_key", ""))
		if key.is_empty():
			continue
		var category := int(node.get_meta("bestiary_category", 0))
		_unlock_entry(world, key, category)


func test_bestiary_vanilla_layout_assets_and_pagination() -> void:
	for asset_name in BESTIARY_ASSETS:
		assert_bool(ResourceLoader.exists("res://resources/images/UI/Bestiary/%s.png" % str(asset_name))
			).override_failure_message("Missing vanilla Bestiary asset " + str(asset_name)).is_true()
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	_unlock_all_entries(world, ui)
	await _open_bestiary(ui)
	var panel := ui.find_child("Bestiary", true, false)
	assert_object(panel).is_not_null()
	assert_bool(bool(panel.visible)).is_true()
	for control_name in ["Title", "CloseBestiary", "BestiarySearch", "BestiaryFilterButton",
			"BestiarySortButton", "BestiaryPageBack", "BestiaryPageForward", "BestiaryRange",
			"BestiaryProgressBar", "BestiaryProgressLabel", "DetailsPortrait", "SelectedIcon",
			"SelectedEntry", "SelectedCategory", "BestiaryStatHP", "BestiaryStatAttack",
			"BestiaryStatDefense", "BestiaryStatKnockback", "BestiaryStatHPValue",
			"BestiaryStatAttackValue", "BestiaryStatDefenseValue", "BestiaryStatKnockbackValue"]:
		assert_object(ui.find_child(control_name, true, false)).override_failure_message(
			"Bestiary missing UI node " + control_name).is_not_null()
	var progress: ProgressBar = ui.find_child("BestiaryProgressBar", true, false)
	assert_int(int(progress.value)).is_equal(100)
	var progress_label: Label = ui.find_child("BestiaryProgressLabel", true, false)
	assert_bool(str(progress_label.text).contains("100%")).is_true()
	var portrait: TextureRect = ui.find_child("DetailsPortrait", true, false)
	assert_str(portrait.texture.resource_path.get_file()).is_equal("Portrait_Front.png")
	var stat_hp: TextureRect = ui.find_child("BestiaryStatHP", true, false)
	assert_str(stat_hp.texture.resource_path.get_file()).is_equal("Stat_HP.png")
	var all_entries: Array = ui.find_children("Entry_*", "", true, false)
	assert_int(all_entries.size()).is_greater_equal(90)
	for entry_node in all_entries:
		assert_str(entry_node.texture_normal.resource_path.get_file()).is_equal("Slot_Back.png")
		assert_object(entry_node.get_node_or_null("SlotOverlay")).is_not_null()
		assert_object(entry_node.get_node_or_null("SlotFront")).is_not_null()
		assert_object(entry_node.get_node_or_null("SlotSelection")).is_not_null()
	# Default sort lists Town NPCs first so Guide is on the first 30-entry page.
	var visible := _visible_entries(ui)
	assert_int(visible.size()).is_equal(30)
	var guide: TextureButton = ui.find_child("Entry_Guide", true, false)
	assert_object(guide).is_not_null()
	assert_bool(guide.is_visible_in_tree()).is_true()
	var range_label: Label = ui.find_child("BestiaryRange", true, false)
	assert_str(range_label.text).override_failure_message(
		"Vanilla-style range text should show 1-30 (total)").is_equal("1-30 (%d)" % all_entries.size())
	# Exactly one entry on the current page carries the selection frame (the first
	# entry of the active sort, which is data-order dependent among town NPCs).
	var selected_visible := 0
	for entry_node in all_entries:
		var selection := entry_node.get_node_or_null("SlotSelection") as TextureRect
		if entry_node.is_visible_in_tree() and selection != null and selection.visible:
			selected_visible += 1
	assert_int(selected_visible).is_equal(1)
	assert_str(str(guide.get_parent().get_node("Entry_Guide").name)).is_equal("Entry_Guide")
	# Next/previous pagination arrows.
	var next_page: TextureButton = ui.find_child("BestiaryPageForward", true, false)
	var prev_page: TextureButton = ui.find_child("BestiaryPageBack", true, false)
	assert_bool(prev_page.disabled).is_true()
	next_page.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(range_label.text).is_equal("31-%d (%d)" % [mini(60, all_entries.size()), all_entries.size()])
	assert_bool(guide.is_visible_in_tree()).is_false()
	assert_bool(prev_page.disabled).is_false()
	prev_page.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(range_label.text).is_equal("1-30 (%d)" % all_entries.size())
	assert_bool(guide.is_visible_in_tree()).is_true()
	# Close button closes the utility panel.
	var close_btn := ui.find_child("CloseBestiary", true, false)
	close_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(panel.visible).is_false()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)


func test_bestiary_search_details_and_vanilla_stats() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	_unlock_entry(world, "ForceBubble", 0, 10)
	_unlock_entry(world, "Guide", 1)
	await _open_bestiary(ui)
	await _set_search(ui, "ForceBubble")
	var visible := _visible_entries(ui)
	assert_int(visible.size()).is_equal(1)
	var bubble_entry: TextureButton = ui.find_child("Entry_ForceBubble", true, false)
	assert_object(bubble_entry).is_not_null()
	assert_bool(bubble_entry.is_visible_in_tree()).is_true()
	bubble_entry.emit_signal("pressed")
	await get_tree().process_frame
	var range_label: Label = ui.find_child("BestiaryRange", true, false)
	assert_str(range_label.text).is_equal("1-1 (1)")
	var details: Label = ui.find_child("SelectedEntry", true, false)
	var expected_name := str(TranslationServer.translate("NPCs.NPCName.ForceBubble"))
	assert_str(details.text).is_equal(expected_name)
	var category: Label = ui.find_child("SelectedCategory", true, false)
	assert_str(category.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.UI.BestiaryEnemy")))
	var icon: TextureRect = ui.find_child("SelectedIcon", true, false)
	assert_object(icon.texture).is_not_null()
	var bubble_tex: AtlasTexture = icon.texture
	assert_str(bubble_tex.atlas.resource_path.get_file()).is_equal("NPC_384.png")
	assert_str((ui.find_child("BestiaryStatHPValue", true, false) as Label).text).is_equal("1000")
	assert_str((ui.find_child("BestiaryStatAttackValue", true, false) as Label).text).is_equal("0")
	assert_str((ui.find_child("BestiaryStatDefenseValue", true, false) as Label).text).is_equal("20")
	assert_str((ui.find_child("BestiaryStatKnockbackValue", true, false) as Label).text).is_equal(
		str(TranslationServer.translate("Game.BestiaryInfo.KnockbackHigh")))

	await _set_search(ui, "Guide")
	var guide_entry: TextureButton = ui.find_child("Entry_Guide", true, false)
	assert_bool(guide_entry.is_visible_in_tree()).is_true()
	guide_entry.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(category.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.UI.BestiaryTownNpc")))
	assert_str(details.text).is_equal(str(TranslationServer.translate("NPCs.NPCName.Guide")))
	assert_str((ui.find_child("BestiaryStatHPValue", true, false) as Label).text).is_equal("250")

	await _set_search(ui, "__no_bestiary_match__")
	assert_int(_visible_entries(ui).size()).is_equal(0)
	assert_str(range_label.text).is_equal("0-0 (0)")
	assert_str(details.text).is_equal(
		str(TranslationServer.translate("Main.Terraria3D.UI.BestiaryNoMatches")))
	assert_object(icon.texture).is_null()
	assert_str((ui.find_child("BestiaryStatHPValue", true, false) as Label).text).is_equal("?")
	await _set_search(ui, "")
	assert_bool(guide_entry.is_visible_in_tree()).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)


func test_bestiary_filter_sort_and_localization() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	await _open_bestiary(ui)
	var filter_label: Label = ui.find_child("BestiaryFilterLabel", true, false)
	var sort_label: Label = ui.find_child("BestiarySortLabel", true, false)
	var filters_template := str(TranslationServer.translate("Game.BestiaryInfo.Filters"))
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "0"))
	assert_bool(sort_label.text.contains(
		str(TranslationServer.translate("Game.BestiaryInfo.Sort_BestiaryID")))).is_true()
	var filter_btn: TextureButton = ui.find_child("BestiaryFilterButton", true, false)
	var sort_btn: TextureButton = ui.find_child("BestiarySortButton", true, false)
	var range_label: Label = ui.find_child("BestiaryRange", true, false)
	var grid := ui.find_child("BestiaryFilterGrid", true, false) as Control
	assert_object(grid).override_failure_message("Missing vanilla Bestiary filter grid").is_not_null()
	assert_bool(grid.visible).is_false()
	filter_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(grid.visible).is_true()
	var unlocked_btn := ui.find_child("BestiaryFilter_unlocked", true, false) as Button
	var boss_btn := ui.find_child("BestiaryFilter_boss", true, false) as Button
	var enemy_btn := ui.find_child("BestiaryFilter_enemy", true, false) as Button
	var town_btn := ui.find_child("BestiaryFilter_town", true, false) as Button
	for btn in [unlocked_btn, boss_btn, enemy_btn, town_btn]:
		assert_object(btn).is_not_null()
		assert_object(btn.icon).override_failure_message("Filter icon should use Icon_Tags_Shadow").is_not_null()
		assert_str(btn.icon.atlas.resource_path.get_file()).is_equal("Icon_Tags_Shadow.png")
	assert_bool(unlocked_btn.disabled).override_failure_message(
		"Unlocked filter must be unavailable with zero progress").is_true()
	assert_bool(boss_btn.disabled).is_false()
	boss_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "1"))
	assert_bool((ui.find_child("Entry_Guide", true, false) as Control).is_visible_in_tree()).is_false()
	assert_bool((ui.find_child("Entry_KingSlime", true, false) as Control).is_visible_in_tree()).is_true()
	enemy_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "2"))
	await _set_search(ui, "Slime")
	assert_bool((ui.find_child("Entry_GreenSlime", true, false) as Control).is_visible_in_tree()).is_true()
	assert_bool((ui.find_child("Entry_KingSlime", true, false) as Control).is_visible_in_tree()).is_true()
	assert_bool((ui.find_child("Entry_Guide", true, false) as Control).is_visible_in_tree()).is_false()
	await _set_search(ui, "")
	boss_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "1"))
	# With only the Enemy filter active, GreenSlime is in the sorted enemy pages
	# (alphabetical entity order), so page forward until its slot is visible.
	var enemy_page_forward := ui.find_child("BestiaryPageForward", true, false) as TextureButton
	var enemy_page_guard := 0
	while not (ui.find_child("Entry_GreenSlime", true, false) as Control).is_visible_in_tree() \
			and not enemy_page_forward.disabled and enemy_page_guard < 30:
		enemy_page_forward.emit_signal("pressed")
		await get_tree().process_frame
		enemy_page_guard += 1
	assert_bool((ui.find_child("Entry_GreenSlime", true, false) as Control).is_visible_in_tree()).is_true()
	enemy_btn.emit_signal("pressed")
	town_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "1"))
	assert_bool((ui.find_child("Entry_Guide", true, false) as Control).is_visible_in_tree()).is_true()
	assert_bool((ui.find_child("Entry_KingSlime", true, false) as Control).is_visible_in_tree()).is_false()
	# Unlock one enemy, refresh via search, then combine Unlocked + Town (OR filter).
	_unlock_entry(world, "GreenSlime", 0)
	await _set_search(ui, "")
	assert_bool(unlocked_btn.disabled).override_failure_message(
		"Unlocked filter should become available after progress").is_false()
	unlocked_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "2"))
	assert_bool((ui.find_child("Entry_Guide", true, false) as Control).is_visible_in_tree()).is_true()
	# Town NPCs sort before enemies on page 1; with more than 30 town NPCs the unlocked
	# enemy entry is on a later page of the combined Town + Unlocked (OR) result.
	var forward_btn := ui.find_child("BestiaryPageForward", true, false) as TextureButton
	var page_guard := 0
	while not (ui.find_child("Entry_GreenSlime", true, false) as Control).is_visible_in_tree() and not forward_btn.disabled and page_guard < 20:
		forward_btn.emit_signal("pressed")
		await get_tree().process_frame
		page_guard += 1
	assert_bool((ui.find_child("Entry_GreenSlime", true, false) as Control).is_visible_in_tree()).override_failure_message(
		"GreenSlime should be visible on a page while Unlocked + Town filters are active").is_true()
	assert_bool((ui.find_child("Entry_KingSlime", true, false) as Control).is_visible_in_tree()).is_false()
	town_btn.emit_signal("pressed")
	unlocked_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_str(filter_label.text).is_equal(filters_template.replace("{Count}", "0"))
	var back_btn := ui.find_child("BestiaryPageBack", true, false) as TextureButton
	while not back_btn.disabled:
		back_btn.emit_signal("pressed")
		await get_tree().process_frame
	assert_bool((ui.find_child("Entry_Guide", true, false) as Control).is_visible_in_tree()).is_true()
	assert_int(_visible_entries(ui).size()).is_equal(30)
	filter_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(grid.visible).is_false()
	# Sort cycles Name -> HP -> Attack -> Defense -> Bestiary ID and returns to page 1.
	var next_page: TextureButton = ui.find_child("BestiaryPageForward", true, false)
	next_page.emit_signal("pressed")
	await get_tree().process_frame
	sort_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(sort_label.text.contains(
		str(TranslationServer.translate("Game.BestiaryInfo.Sort_Alphabetical")))).is_true()
	assert_bool(range_label.text.begins_with("1-30 ")).is_true()
	sort_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(sort_label.text.contains(
		str(TranslationServer.translate("Game.BestiaryInfo.Sort_HitPoints")))).is_true()
	sort_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(sort_label.text.contains(
		str(TranslationServer.translate("Game.BestiaryInfo.Sort_Attack")))).is_true()
	sort_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(sort_label.text.contains(
		str(TranslationServer.translate("Game.BestiaryInfo.Sort_Defense")))).is_true()
	sort_btn.emit_signal("pressed")
	await get_tree().process_frame
	assert_bool(sort_label.text.contains(
		str(TranslationServer.translate("Game.BestiaryInfo.Sort_BestiaryID")))).is_true()

	var previous_locale := TranslationServer.get_locale()
	for locale in ["en-US", "zh-Hans"]:
		TranslationServer.set_locale(locale)
		for key in VANILLA_KEYS + CUSTOM_KEYS:
			assert_bool(str(TranslationServer.translate(key)) != str(key)).override_failure_message(
				"Missing %s Bestiary localization for %s" % [locale, key]).is_true()
	TranslationServer.set_locale(previous_locale)
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)


func test_bestiary_unlock_tracking_progress_and_locked_details() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	var all_entries: Array = ui.find_children("Entry_*", "", true, false)
	var total := all_entries.size()
	assert_int(total).is_greater_equal(90)
	await _open_bestiary(ui)
	var progress_label := ui.find_child("BestiaryProgressLabel", true, false) as Label
	var progress_bar := ui.find_child("BestiaryProgressBar", true, false) as ProgressBar
	var details := ui.find_child("SelectedEntry", true, false) as Label
	var stat_hp := ui.find_child("BestiaryStatHPValue", true, false) as Label
	var kill_panel := ui.find_child("BestiaryKillPanel", true, false) as Control
	var kill_count := ui.find_child("BestiaryKillCount", true, false) as Label
	var drops_scroll := ui.find_child("BestiaryDrops", true, false) as ScrollContainer
	var drop_list := ui.find_child("BestiaryDropList", true, false) as VBoxContainer
	var flavor_panel := ui.find_child("BestiaryFlavorPanel", true, false) as Control
	var flavor_text := ui.find_child("BestiaryFlavorText", true, false) as Label
	assert_object(progress_label).is_not_null()
	assert_object(progress_bar).is_not_null()
	assert_object(drops_scroll).is_not_null()
	assert_object(drop_list).is_not_null()
	assert_object(flavor_panel).is_not_null()
	assert_object(flavor_text).is_not_null()
	assert_str(progress_label.text).override_failure_message(
		"Fresh world must start at 0% Bestiary progress").contains("0%")
	assert_int(int(round(progress_bar.value))).is_equal(0)

	# Default town-first page selection is the locked Guide entry.
	var guide_entry := ui.find_child("Entry_Guide", true, false) as TextureButton
	assert_object(guide_entry).is_not_null()
	if guide_entry != null:
		guide_entry.emit_signal("pressed")
		await get_tree().process_frame
		var guide_icon := guide_entry.find_child("Icon", true, false) as TextureRect
		assert_str(guide_icon.texture.resource_path.get_file()).is_equal("Icon_Locked.png")
		assert_str(details.text).override_failure_message(
			"Locked entry name must be ??? like vanilla NamePlateInfoElement").is_equal("???")
		assert_str(stat_hp.text).override_failure_message(
			"Locked entry stats must be ???").is_equal("???")
		assert_bool(bool(kill_panel.visible)).is_false()
		assert_bool(bool(drops_scroll.visible)).is_false()
		assert_bool(bool(flavor_panel.visible)).is_false()

	# Talking to Guide (TownNPCUICollectionInfoProvider) unlocks the entry fully.
	world.WorldEvents.RecordTownNpcChat("Guide")
	await _set_search(ui, "Guide")
	var guide_icon2 := guide_entry.find_child("Icon", true, false) as TextureRect
	assert_str(guide_icon2.texture.resource_path.get_file()).override_failure_message(
		"Chatted town NPC should show its real sprite").is_not_equal("Icon_Locked.png")
	assert_str(details.text).is_equal(str(TranslationServer.translate("NPCs.NPCName.Guide")))
	assert_str(stat_hp.text).is_equal("250")
	var expected_guide_flavor := str(TranslationServer.translate("Game.Bestiary_FlavorText.npc_Guide"))
	assert_bool(bool(flavor_panel.visible)).override_failure_message(
		"Stage 4 unlocked Guide should show vanilla flavor text").is_true()
	assert_bool(flavor_text.text.begins_with(expected_guide_flavor.substr(0, 12))).override_failure_message(
		"Guide flavor text mismatch: " + flavor_text.text).is_true()
	var expected_bar := int(round(100.0 / float(total)))
	assert_int(int(round(progress_bar.value))).override_failure_message(
		"Progress bar should reflect 1/%d discovered entries" % total).is_equal(expected_bar)
	var label_percent := progress_label.text.replace("%", "")
	# The label contains localized PercentCollected text; extract the leading numeric percent.
	var number := ""
	for ch in progress_label.text:
		if (ch >= "0" and ch <= "9") or ch == ".":
			number += ch
		elif number.length() > 0:
			break
	assert_bool(number.length() > 0).is_true()
	assert_bool(absf(float(number) - (100.0 / float(total))) < 0.02).override_failure_message(
		"Progress label should show vanilla percent formatting: " + progress_label.text).is_true()

	# Common enemy stages use vanilla kill-count thresholds (50 default banner kills:
	# 1 -> portrait only, 10 -> stats, 25 -> drops, 50 -> full).
	await _set_search(ui, "")
	world.WorldEvents.RecordBestiaryKill("GreenSlime")
	await _set_search(ui, "GreenSlime")
	var slime_entry := ui.find_child("Entry_GreenSlime", true, false) as TextureButton
	assert_object(slime_entry).is_not_null()
	if slime_entry != null:
		slime_entry.emit_signal("pressed")
		await get_tree().process_frame
		assert_str(details.text).is_equal(str(TranslationServer.translate("NPCs.NPCName.GreenSlime")))
		assert_str(stat_hp.text).override_failure_message(
			"Stage 1 (unlock portrait only) still hides stats as ???").is_equal("???")
		assert_bool(bool(kill_panel.visible)).is_true()
		assert_str(kill_count.text).is_equal("1")
		assert_bool(bool(drops_scroll.visible)).override_failure_message(
			"Stage 1 hides drops like ItemDropBestiaryInfoElement").is_false()
		assert_bool(bool(flavor_panel.visible)).override_failure_message(
			"Stage 1 hides flavor text like FlavorTextBestiaryInfoElement").is_false()
	for _i in range(9):
		world.WorldEvents.RecordBestiaryKill("GreenSlime")
	await _set_search(ui, "GreenSlime")
	assert_str(stat_hp.text).override_failure_message(
		"Stage 2 (10 kills = 10/5) should reveal vanilla GreenSlime stats (14 HP)").is_equal("14")
	assert_str(kill_count.text).is_equal("10")
	# Stage 2 reveals the drop lines with locked icons and no visible rates + flavor text.
	assert_bool(bool(flavor_panel.visible)).override_failure_message(
		"Stage 2 should show flavor text").is_true()
	var common_slime := str(TranslationServer.translate("Game.CommonBestiaryFlavor.Slime"))
	assert_bool(common_slime != "Game.CommonBestiaryFlavor.Slime").is_true()
	assert_bool(flavor_text.text.contains(common_slime.substr(0, mini(6, common_slime.length())))).override_failure_message(
		"Slime flavor reference {$CommonBestiaryFlavor.Slime} should expand: " + flavor_text.text).is_true()
	assert_bool(not flavor_text.text.contains("{$")).is_true()
	assert_bool(bool(drops_scroll.visible)).override_failure_message(
		"Stage 2 should show drop rows").is_true()
	assert_int(drop_list.get_child_count()).is_equal(2)
	var drop0 := drop_list.get_child(0) as Control
	var drop0_icon := drop0.find_child("Icon", true, false) as TextureRect
	assert_str(drop0_icon.texture.resource_path.get_file()).override_failure_message(
		"Stage 2 drop icon should be Icon_Locked").is_equal("Icon_Locked.png")
	assert_str(str(drop0.get_meta("item_id"))).is_equal("Gel")
	assert_object(drop0.find_child("Rate", true, false)).is_null()
	# Stage 3 (25 kills = 50/2) shows real item icons and ??? rates.
	for _i in range(15):
		world.WorldEvents.RecordBestiaryKill("GreenSlime")
	await _set_search(ui, "GreenSlime")
	var drop0_s3 := drop_list.get_child(0) as Control
	var drop0_icon3 := drop0_s3.find_child("Icon", true, false) as TextureRect
	assert_str(drop0_icon3.texture.resource_path.get_file()).override_failure_message(
		"Stage 3 drop icon should be the real item sprite").is_equal("Item_23.png")
	var drop0_rate3 := drop0_s3.find_child("Rate", true, false) as Label
	assert_object(drop0_rate3).is_not_null()
	assert_str(drop0_rate3.text).is_equal("???")
	# Stage 4 (50 kills) reveals stack range + drop rate percentage.
	for _i in range(25):
		world.WorldEvents.RecordBestiaryKill("GreenSlime")
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("GreenSlime"))).is_equal(50)
	await _set_search(ui, "GreenSlime")
	var drop0_s4 := drop_list.get_child(0) as Control
	var drop0_rate4 := drop0_s4.find_child("Rate", true, false) as Label
	assert_str(drop0_rate4.text).override_failure_message(
		"Stage 4 should show vanilla stack range + drop rate").is_equal(" (1-3) 100%")
	var drop1 := drop_list.get_child(1) as Control
	var drop1_rate := drop1.find_child("Rate", true, false) as Label
	assert_str(drop1_rate.text).is_equal(" (5-18) 100%")
	assert_str(str(drop1.get_meta("item_id"))).is_equal("CopperCoin")

	# Bosses use vanilla quickUnlock: a single kill unlocks the full entry.
	world.WorldEvents.RecordBestiaryKill("KingSlime")
	await _set_search(ui, "KingSlime")
	var boss_entry := ui.find_child("Entry_KingSlime", true, false) as TextureButton
	assert_object(boss_entry).is_not_null()
	if boss_entry != null:
		boss_entry.emit_signal("pressed")
		await get_tree().process_frame
		assert_str(stat_hp.text).is_equal("2000")
		assert_str(kill_count.text).is_equal("1")

	# Runtime special TypeIds resolve to their Bestiary registry keys.
	world.WorldEvents.RecordBestiaryKill("PirateEnemy_212")
	world.WorldEvents.RecordBestiaryKill("MartianEnemy_384")
	world.WorldEvents.RecordBestiaryKill("MartianEnemy_399")
	world.WorldEvents.RecordBestiaryKill("BloodMoonEnemy_586")
	world.WorldEvents.RecordEnemyKill("PirateEnemy_214")
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("PirateDeckhand"))).is_equal(1)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("ForceBubble"))).is_equal(1)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("MartianProbe"))).is_equal(1)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("ZombieMerman"))).is_equal(1)
	assert_int(int(world.WorldEvents.GetBestiaryKillCount("PirateDeadeye"))).is_equal(1)

	# Per-world persistence round-trip writes Bestiary kills/chats into world_state.json.
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	if FileAccess.file_exists(state_path):
		var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
		assert_object(parsed).is_not_null()
		if parsed is Dictionary:
			var kills = parsed.get("BestiaryKills", {})
			assert_object(kills).is_not_null()
			assert_int(int(kills.get("GreenSlime", 0))).is_equal(50)
			var chats = parsed.get("BestiaryChats", [])
			assert_bool(chats.has("Guide")).is_true()
	ui.SetPlayerInventoryOpen(false)
	await Helper.dispose_world(self, world)
