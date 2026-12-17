extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _seed_achievements(ids: Array) -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": ids}))


func _spawn_world(unlocked: Array) -> Array:
	_seed_achievements(unlocked)
	if DisplayServer.get_name() == "headless":
		get_tree().root.size = Vector2i(1536, 900)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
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
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	return [world, player]


func _open_inventory(ui: Node) -> void:
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame


func _hover_advisor(ui: Node, advisor: Control) -> void:
	advisor.emit_signal("mouse_entered")
	var motion := InputEventMouseMotion.new()
	motion.position = advisor.size * 0.5
	motion.global_position = advisor.get_global_rect().get_center()
	advisor.emit_signal("gui_input", motion)
	await get_tree().process_frame
	await get_tree().process_frame


func _click_advisor(advisor: Control) -> void:
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.pressed = true
	click.position = advisor.size * 0.5
	advisor.emit_signal("gui_input", click)
	await get_tree().process_frame
	await get_tree().process_frame


func test_advisor_layout_assets_hover_tooltip_and_click() -> void:
	var holder: Array = await _spawn_world([])
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	assert_bool(bool(ui.AchievementAdvisorVisible)).is_false()
	await _open_inventory(ui)
	assert_bool(bool(ui.AchievementAdvisorVisible)).override_failure_message(
		"Advisor should appear when the inventory is open").is_true()
	assert_str(str(ui.AchievementAdvisorId)).override_failure_message(
		"Vanilla advisor order should suggest TIMBER first").is_equal("TIMBER")
	var advisor := ui.find_child("AchievementAdvisor", true, false) as Control
	assert_object(advisor).is_not_null()
	if advisor == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(advisor.is_visible_in_tree()).is_true()
	var icon := advisor.find_child("AdvisorIcon", true, false) as TextureRect
	var border := advisor.find_child("AdvisorBorder", true, false) as TextureRect
	var hover_border := advisor.find_child("AdvisorHoverBorder", true, false) as TextureRect
	assert_object(icon).is_not_null()
	assert_object(border).is_not_null()
	assert_object(hover_border).is_not_null()
	var atlas := icon.texture as AtlasTexture
	assert_str(atlas.atlas.resource_path.get_file()).is_equal("Achievements.png")
	# TIMBER icon 0 in the locked strip (+528).
	assert_int(int(atlas.region.position.x)).is_equal(528)
	assert_int(int(atlas.region.position.y)).is_equal(0)
	assert_int(int(atlas.region.size.x)).is_equal(64)
	assert_int(int(atlas.region.size.y)).is_equal(64)
	assert_str(border.texture.resource_path.get_file()).is_equal("Achievement_Borders.png")
	assert_str(hover_border.texture.resource_path.get_file()).is_equal(
		"Achievement_Borders_MouseHoverThin.png")
	assert_bool(hover_border.visible).is_false()
	assert_bool(absf(float(icon.modulate.r) - 220.0 / 255.0) < 0.02).is_true()

	# Card sits to the right of the 10x5 grid and above the coins/ammo column.
	var viewport := get_tree().root.get_visible_rect()
	var advisor_rect := advisor.get_global_rect()
	assert_bool(viewport.encloses(advisor_rect)).override_failure_message(
		"Advisor clipped by viewport %s" % str(advisor_rect)).is_true()
	var inv_right := (ui.find_child("InvSlot_9", true, false) as Control).get_global_rect().end.x
	var coin_rect := (ui.find_child("CoinSlot_0", true, false) as Control).get_global_rect()
	assert_bool(advisor_rect.position.x >= inv_right - 1.0).override_failure_message(
		"Advisor should sit right of the inventory grid").is_true()
	assert_bool(not advisor_rect.intersects(coin_rect)).override_failure_message(
		"Advisor must not overlap the coins/ammo slots: %s vs %s" % [advisor_rect, coin_rect]).is_true()

	# Hover: gold MouseHoverThin border, brightened icon/border and vanilla-like tooltip.
	await _hover_advisor(ui, advisor)
	assert_bool(bool(ui.AchievementAdvisorHovered)).is_true()
	assert_bool(hover_border.visible).is_true()
	assert_bool(icon.modulate.is_equal_approx(Color(1, 1, 1, 1))).is_true()
	var expected_name := str(TranslationServer.translate("Main.Achievements.TIMBER_Name"))
	var expected_desc := str(TranslationServer.translate("Main.Achievements.TIMBER_Description"))
	var tooltip := ui.find_child("Tooltip", true, false) as Control
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	assert_object(tooltip).is_not_null()
	assert_object(tip_text).is_not_null()
	assert_bool(tooltip.is_visible_in_tree()).override_failure_message(
		"Advisor hover tooltip should be visible").is_true()
	assert_str(tip_text.text).is_equal(expected_name + "\n" + expected_desc)
	advisor.emit_signal("mouse_exited")
	await get_tree().process_frame
	assert_bool(bool(ui.AchievementAdvisorHovered)).is_false()
	assert_bool(hover_border.visible).is_false()

	# Closing inventory hides the advisor; reopening shows it again.
	ui.SetPlayerInventoryOpen(false)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(ui.AchievementAdvisorVisible)).is_false()
	await _open_inventory(ui)
	assert_bool(bool(ui.AchievementAdvisorVisible)).is_true()

	# Click opens the in-game Settings -> Achievements page.
	await _click_advisor(advisor)
	assert_bool((ui.find_child("InGameSettingsModal", true, false) as Control).visible).is_true()
	var achievements_view := ui.find_child("InGameAchievementsView", true, false)
	assert_object(achievements_view).is_not_null()
	assert_bool(achievements_view.is_visible_in_tree()).is_true()
	assert_bool(bool(ui.AchievementAdvisorVisible)).is_false()
	ui.HandleEscape()
	await get_tree().process_frame
	await Helper.dispose_world(self, world)


func test_advisor_skips_unlocked_tracks_order_and_hides_when_done() -> void:
	var holder: Array = await _spawn_world(["TIMBER", "BENCHED"])
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	await _open_inventory(ui)
	assert_bool(bool(ui.AchievementAdvisorVisible)).is_true()
	assert_str(str(ui.AchievementAdvisorId)).override_failure_message(
		"Advisor should skip unlocked TIMBER/BENCHED and pick YOU_CAN_DO_IT").is_equal(
			"YOU_CAN_DO_IT")
	var advisor := ui.find_child("AchievementAdvisor", true, false) as Control
	var icon := advisor.find_child("AdvisorIcon", true, false) as TextureRect
	var atlas := icon.texture as AtlasTexture
	# YOU_CAN_DO_IT icon index 85 => (85%8*66+528, 85/8*66) = (858, 660).
	assert_int(int(atlas.region.position.x)).is_equal(858)
	assert_int(int(atlas.region.position.y)).is_equal(660)
	var previous_locale := TranslationServer.get_locale()
	TranslationServer.set_locale("zh-Hans")
	await _hover_advisor(ui, advisor)
	var tip_text := ui.find_child("TooltipText", true, false) as Label
	assert_str(tip_text.text).is_equal(
		str(TranslationServer.translate("Main.Achievements.YOU_CAN_DO_IT_Name")) + "\n" +
		str(TranslationServer.translate("Main.Achievements.YOU_CAN_DO_IT_Description")))
	TranslationServer.set_locale(previous_locale)
	await Helper.dispose_world(self, world)

	var all_done := ["TIMBER", "BENCHED", "YOU_CAN_DO_IT", "EYE_ON_YOU", "STILL_HUNGRY",
		"CHAMPION_OF_TERRARIA"]
	var holder2: Array = await _spawn_world(all_done)
	var world2: Node = holder2[0]
	var ui2: Node = world2.get_node("MainGameUI")
	await _open_inventory(ui2)
	assert_bool(bool(ui2.AchievementAdvisorVisible)).override_failure_message(
		"Advisor must hide when every vanilla advisor candidate is completed").is_false()
	assert_str(str(ui2.AchievementAdvisorId)).is_equal("")
	await Helper.dispose_world(self, world2)
