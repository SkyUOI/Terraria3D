extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-INFO-TOOLTIP-PLAIN-MOUSETEXT-PARITY:
# Vanilla DrawInfoAccs calls MouseTextNoOverride -> MouseTextInner; for non-item
# cursor text no opaque DrawInvBG panel is drawn. Text is plain outlined MouseText
# at mouse + (14,14) with size equal to measured text (no panel padding).

func _spawn_world() -> Array:
	get_tree().root.size = Vector2i(1536, 900)
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	if not settled:
		await get_tree().create_timer(8.0).timeout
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
	return [world, player, ui]

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func test_info_tooltip_is_plain_mousetext_without_dark_panel() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = holder[2]
	player.ClearMainInventory()
	player.GiveItem("CopperWatch", 1)
	ui.RefreshInfoHudForTest()
	ui.SetPlayerInventoryOpen(true)
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	var row0 := ui.find_child("InfoRow_0", true, false) as Control
	assert_object(row0).override_failure_message("Missing InfoRow_0").is_not_null()
	if row0 == null:
		await Helper.dispose_world(self, world)
		return
	_push_motion(row0.get_global_rect().get_center())
	await get_tree().process_frame
	await get_tree().process_frame
	ui.RefreshInfoHudForTest()
	assert_bool(ui.InfoTooltipVisible).override_failure_message(
		"info tooltip should appear on icon hover").is_true()
	assert_str(ui.InfoTooltipText).is_equal(str(TranslationServer.translate("Legacy.LegacyInterface.95")))

	var tooltip := ui.find_child("InfoTooltip", true, false) as Control
	assert_object(tooltip).override_failure_message("Missing InfoTooltip").is_not_null()
	if tooltip == null:
		await Helper.dispose_world(self, world)
		return
	assert_int(tooltip.find_children("*", "NinePatchRect", true, false).size()).override_failure_message(
		"InfoTooltip must not contain a PanelBackground/NinePatchRect").is_equal(0)
	assert_int(tooltip.get_child_count()).override_failure_message(
		"InfoTooltip should only contain the plain text label").is_equal(1)
	var label := tooltip.find_child("InfoTooltipText", true, false) as Label
	assert_object(label).override_failure_message("Missing InfoTooltipText").is_not_null()
	if label != null:
		assert_bool(label.position.is_equal_approx(Vector2.ZERO)).override_failure_message(
			"Info tooltip text position %s != (0,0)" % str(label.position)).is_true()
		assert_int(label.get_theme_constant("outline_size")).override_failure_message(
			"Info tooltip text outline should be 2px").is_equal(2)
		assert_bool(tooltip.size.is_equal_approx(label.get_combined_minimum_size())).override_failure_message(
			"tooltip size %s should equal measured text size %s" % [str(tooltip.size), str(label.get_combined_minimum_size())]).is_true()
		assert_bool(label.size.is_equal_approx(tooltip.size)).is_true()

	# Vanilla MouseTextInner positions non-item text at mouse/icon + (14,14)
	# (previous project layout used +14,+17 with 7px panel padding).
	var hud_root := ui.find_child("VanillaHudRoot", true, false) as Control
	assert_object(hud_root).is_not_null()
	if hud_root != null:
		var mouse := get_viewport().get_mouse_position()
		var icon_rect := row0.get_global_rect()
		var anchor := mouse if icon_rect.has_point(mouse) else icon_rect.get_center()
		var expected := (anchor / hud_root.scale + Vector2(14, 14)).round()
		if expected.x + tooltip.size.x + 40 > hud_root.size.x:
			expected.x = hud_root.size.x - tooltip.size.x - 40
		if expected.y + tooltip.size.y + 40 > hud_root.size.y:
			expected.y = hud_root.size.y - tooltip.size.y - 40
		expected = expected.max(Vector2.ZERO).round()
		assert_bool(tooltip.position.is_equal_approx(expected)).override_failure_message(
			"Info tooltip position %s != vanilla offset result %s" % [str(tooltip.position), str(expected)]).is_true()
	await Helper.dispose_world(self, world)
