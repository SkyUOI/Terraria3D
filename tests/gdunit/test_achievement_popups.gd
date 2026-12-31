extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _seed_achievements(ids: Array) -> void:
	var path := ProjectSettings.globalize_path("user://achievements.json")
	FileAccess.open(path, FileAccess.WRITE).store_string(JSON.stringify({"Unlocked": ids}))


func _spawn_fresh_world(unlocked: Array = []) -> Array:
	# Main._Ready calls AchievementManager.Load so seeding the empty list resets
	# the static unlock set for isolated popup checks.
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
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.set_process(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _kill_slime(world: Node) -> void:
	var player: CharacterBody3D = world.get_node("Player")
	world.SpawnManager.SpawnMinion("GreenSlime", player.global_position + Vector3(3.0, 1.0, 0.0))
	await get_tree().process_frame
	var slime: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			slime = node
			break
	assert_object(slime).is_not_null()
	if slime != null:
		slime.set_physics_process(false)
		slime.Health.Kill()


func _complete_pirate_invasion(events: Node) -> void:
	events.StartPirateInvasion()
	assert_bool(bool(events.PirateInvasionActive)).is_true()
	var guard := 0
	while bool(events.PirateInvasionActive) and guard < 600:
		events.NotifyPirateEnemyKilled(212)
		guard += 1
	assert_bool(bool(events.PirateInvasionActive)).is_false()


func _complete_martian_madness(events: Node) -> void:
	events.StartMartianMadness()
	assert_bool(bool(events.MartianMadnessActive)).is_true()
	var guard := 0
	while bool(events.MartianMadnessActive) and guard < 700:
		events.NotifyMartianEnemyKilled(385)
		guard += 1
	assert_bool(bool(events.MartianMadnessActive)).is_false()


func test_achievement_unlock_popup_animation_stack_and_sound() -> void:
	var holder: Array = await _spawn_fresh_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	var events = world.WorldEvents
	assert_int(int(ui.AchievementPopupCount)).is_equal(0)
	assert_int(int(ui.AchievementPopupSoundCount)).is_equal(0)

	await _kill_slime(world)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(world.get_node("Player").IsAchievementUnlocked("FIRST_KILL"))).is_true()
	assert_int(int(ui.AchievementPopupCount)).override_failure_message(
		"Unlocking FIRST_KILL should enqueue one vanilla achievement popup").is_equal(1)
	assert_int(int(ui.AchievementPopupSoundCount)).is_equal(1)
	assert_str(str(ui.LastAchievementPopupId)).is_equal("FIRST_KILL")
	var expected_title := str(TranslationServer.translate("Main.Terraria3D.Achievement.FIRST_KILL.Name"))
	if expected_title == "Main.Terraria3D.Achievement.FIRST_KILL.Name":
		expected_title = str(TranslationServer.translate("Main.Achievements.FIRST_KILL_Name"))
	var feed_count := int(ui.StatusFeedCount)
	assert_int(feed_count).is_greater_equal(1)
	var completed_template := str(TranslationServer.translate("Main.Achievements.Completed"))
	assert_str(str(ui.StatusFeedText(feed_count - 1))).override_failure_message(
		"Unlock should push the vanilla Achievements.Completed chat/status line").is_equal(
			completed_template.replace("{0}", expected_title))
	assert_bool((ui.ChatVisibleLineColor(feed_count - 1) as Color).is_equal_approx(Color.WHITE)).override_failure_message(
		"Vanilla Main.NewText achievement line uses default white, got %s" % str(ui.ChatVisibleLineColor(feed_count - 1))).is_true()

	# Wait for the vanilla 0.25s appear animation to finish.
	await get_tree().create_timer(0.35).timeout
	var popup := ui.find_child("AchievementPopup_FIRST_KILL", true, false) as Control
	assert_object(popup).is_not_null()
	if popup == null:
		await Helper.dispose_world(self, world)
		return
	assert_bool(popup.is_visible_in_tree()).is_true()
	assert_bool(float(popup.modulate.a) > 0.95).is_true()
	var title := popup.find_child("Title", true, false) as Label
	assert_object(title).is_not_null()
	assert_str(title.text).is_equal(expected_title)
	var icon := popup.find_child("Icon", true, false) as TextureRect
	assert_object(icon).is_not_null()
	var atlas := icon.texture as AtlasTexture
	assert_object(atlas).is_not_null()
	assert_str(atlas.atlas.resource_path.get_file()).is_equal("Achievements.png")
	# FIRST_KILL reuses vanilla BLOODBATH icon index 38 => (38%8*66, 38/8*66).
	assert_int(int(atlas.region.position.x)).is_equal(396)
	assert_int(int(atlas.region.position.y)).is_equal(264)
	assert_int(int(atlas.region.size.x)).is_equal(64)
	assert_int(int(atlas.region.size.y)).is_equal(64)
	var border := popup.find_child("IconBorder", true, false) as TextureRect
	assert_object(border).is_not_null()
	assert_str(border.texture.resource_path.get_file()).is_equal("Achievement_Borders.png")

	# Bottom-center anchor: bottom edge at viewport height - 40, horizontal center.
	var vp_size: Vector2 = get_tree().root.get_visible_rect().size
	var rect := popup.get_global_rect()
	assert_bool(absf(rect.get_center().x - vp_size.x * 0.5) <= 2.5).override_failure_message(
		"Popup should be horizontally centered, got " + str(rect)).is_true()
	assert_bool(absf(rect.end.y - (vp_size.y - 40.0)) <= 3.0).override_failure_message(
		"Popup bottom should sit at viewport height - 40, got " + str(rect)).is_true()
	assert_bool(get_tree().root.get_visible_rect().encloses(rect)).is_true()

	# Hover swaps backdrop alpha from 0.5 to 0.75 like vanilla DrawInvBG.
	var backdrop := popup.find_child("Backdrop", true, false) as NinePatchRect
	var normal_alpha := backdrop.modulate.a
	assert_bool(absf(normal_alpha - 0.5) < 0.02).is_true()
	popup.emit_signal("mouse_entered")
	await get_tree().process_frame
	assert_bool(absf(backdrop.modulate.a - 0.75) < 0.02).is_true()
	popup.emit_signal("mouse_exited")
	await get_tree().process_frame
	assert_bool(absf(backdrop.modulate.a - 0.5) < 0.02).is_true()

	# Second simultaneous unlock stacks above by 50*Opacity.
	_complete_pirate_invasion(events)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().create_timer(0.35).timeout
	assert_int(int(ui.AchievementPopupCount)).is_equal(2)
	assert_int(int(ui.AchievementPopupSoundCount)).is_equal(2)
	assert_str(str(ui.LastAchievementPopupId)).is_equal("WALK_THE_PLANK")
	var popup2 := ui.find_child("AchievementPopup_WALK_THE_PLANK", true, false) as Control
	assert_object(popup2).is_not_null()
	if popup2 != null:
		var rect1 := popup.get_global_rect()
		var rect2 := popup2.get_global_rect()
		assert_bool(absf(rect1.end.y - (vp_size.y - 40.0)) <= 3.0).is_true()
		assert_bool(absf(rect2.end.y - (rect1.end.y - 50.0)) <= 3.0).override_failure_message(
			"Second popup should stack 50px above the first, got %s vs %s" % [rect2, rect1]).is_true()
		# Clicking the popup opens the in-game Achievements page and dismisses it.
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.pressed = true
		click.position = rect2.get_center()
		popup2.emit_signal("gui_input", click)
		await get_tree().process_frame
		await get_tree().process_frame
		assert_int(int(ui.AchievementPopupCount)).is_equal(1)
		assert_bool((ui.find_child("InGameSettingsModal", true, false) as Control).visible).is_true()
		var in_game_view := ui.find_child("InGameAchievementsView", true, false)
		assert_object(in_game_view).is_not_null()
		assert_bool(in_game_view.is_visible_in_tree()).is_true()
		ui.HandleEscape()
		await get_tree().process_frame

	# Remaining popup removes itself after the 5s lifetime.
	await get_tree().create_timer(5.1).timeout
	await get_tree().process_frame
	assert_int(int(ui.AchievementPopupCount)).is_equal(0)
	await Helper.dispose_world(self, world)


func test_achievement_popup_localization_and_resubscribe_cleanup() -> void:
	var holder: Array = await _spawn_fresh_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	_complete_martian_madness(events)
	await get_tree().process_frame
	await get_tree().create_timer(0.35).timeout
	var ui: Node = world.get_node("MainGameUI")
	var popup := ui.find_child("AchievementPopup_TIN_FOIL_HATTER", true, false) as Control
	assert_object(popup).is_not_null()
	if popup != null:
		var title := popup.find_child("Title", true, false) as Label
		assert_str(title.text).is_equal(
			str(TranslationServer.translate("Main.Achievements.TIN_FOIL_HATTER_Name")))
	await Helper.dispose_world(self, world)

	# Re-entering a new world must resubscribe exactly once to the static event.
	var old_ui: Node = ui
	var holder2: Array = await _spawn_fresh_world([])
	var world2: Node = holder2[0]
	var ui2: Node = world2.get_node("MainGameUI")
	assert_object(old_ui).is_not_same(ui2)
	var previous_locale := TranslationServer.get_locale()
	TranslationServer.set_locale("zh-Hans")
	var events2 = world2.WorldEvents
	_complete_martian_madness(events2)
	await get_tree().process_frame
	await get_tree().create_timer(0.35).timeout
	assert_int(int(ui2.AchievementPopupCount)).override_failure_message(
		"New MainGameUi should receive exactly one unlock popup after the old world unsubscribed").is_equal(1)
	assert_int(int(ui2.AchievementPopupSoundCount)).is_equal(1)
	assert_str(str(ui2.LastAchievementPopupId)).is_equal("TIN_FOIL_HATTER")
	var popup2 := ui2.find_child("AchievementPopup_TIN_FOIL_HATTER", true, false) as Control
	assert_object(popup2).is_not_null()
	var expected_zh := str(TranslationServer.translate("Main.Achievements.TIN_FOIL_HATTER_Name"))
	assert_bool(expected_zh != "Main.Achievements.TIN_FOIL_HATTER_Name").is_true()
	if popup2 != null:
		var title2 := popup2.find_child("Title", true, false) as Label
		assert_str(title2.text).is_equal(expected_zh)
	var feed_count2 := int(ui2.StatusFeedCount)
	assert_bool(feed_count2 >= 1).is_true()
	var found_achievement_line := false
	for i in range(feed_count2):
		if str(ui2.StatusFeedText(i)).contains(expected_zh):
			found_achievement_line = true
			break
	assert_bool(found_achievement_line).override_failure_message(
		"Localized completed feed line should name the achievement").is_true()
	# Vanilla Main.UpdateInvasion completes TIN_FOIL_HATTER (achievement chat line)
	# before InvasionWarning() prints the invasion-defeated line.
	if feed_count2 >= 2:
		var defeat_line := str(ui2.StatusFeedText(feed_count2 - 1))
		assert_str(defeat_line).override_failure_message(
			"Martian defeat announcement should follow the achievement line, got " + defeat_line
		).is_equal(str(TranslationServer.translate("Legacy.LegacyMisc.42")))
	TranslationServer.set_locale(previous_locale)
	await Helper.dispose_world(self, world2)
