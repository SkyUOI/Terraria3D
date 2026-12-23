extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-BUFF-TOOLTIP-MOUSETEXT-PARITY:
# Vanilla MouseTextHackZoom / MouseText_DrawBuffTooltip draws only outlined text
# at mouse + (14,14) (no panel); clamps 24px right / 4px bottom margins; name then description.

var world: Node
var player: CharacterBody3D
var ui: Control

func _spawn_world() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	ui = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
			npc.velocity = Vector3.ZERO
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

func _push_motion(pos: Vector2) -> void:
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	get_tree().root.push_input(motion, true)

func test_buff_tooltip_uses_vanilla_mousetext_without_panel() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	player.RemoveBuff("Builder")
	player.ApplyBuff("Builder", 2700.0)
	await get_tree().process_frame
	await get_tree().process_frame
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon == null:
		await Helper.dispose_world(self, world)
		return
	var tooltip := ui.find_child("BuffTooltip", true, false) as Control
	var tip_text := ui.find_child("BuffTooltipText", true, false) as Label
	var hud_root := ui.find_child("VanillaHudRoot", true, false) as Control
	assert_object(tooltip).is_not_null()
	assert_object(tip_text).is_not_null()
	assert_object(hud_root).is_not_null()
	if tooltip == null or tip_text == null or hud_root == null:
		await Helper.dispose_world(self, world)
		return

	_push_motion(icon.get_global_rect().get_center())
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(tooltip.is_visible_in_tree()).override_failure_message(
		"Buff tooltip should be visible on hover").is_true()

	# No NinePatchRect/panel background, only the MouseText Label at (0, 0).
	assert_int(tooltip.get_child_count()).override_failure_message(
		"Vanilla buff tooltip must contain only the MouseText label, no background panel").is_equal(1)
	assert_object(tooltip.get_child(0)).is_same(tip_text)
	assert_bool(tip_text.position.is_equal_approx(Vector2.ZERO)).is_true()
	assert_bool(tooltip.size.is_equal_approx(tip_text.get_combined_minimum_size())).override_failure_message(
		"Vanilla tooltip size must equal bare text size with no panel padding").is_true()
	assert_str(str(tip_text.text)).contains(str(TranslationServer.translate("Game.BuffName.Builder")))
	assert_str(str(tip_text.text)).contains(str(TranslationServer.translate("Game.BuffDescription.Builder")))
	assert_bool(str(tip_text.text).contains("\n")).is_true()

	# Vanilla MouseTextInner placement: mouse + (14,14), clamped 24px right / 4px bottom.
	var cursor := get_viewport().get_mouse_position() / hud_root.scale
	var expected := cursor + Vector2(14.0, 14.0)
	var size := tooltip.size
	if expected.x + size.x + 24.0 > hud_root.size.x:
		expected.x = hud_root.size.x - size.x - 24.0
	if expected.y + size.y + 4.0 > hud_root.size.y:
		expected.y = hud_root.size.y - size.y - 4.0
	expected = expected.max(Vector2.ZERO).round()
	assert_bool(tooltip.position.is_equal_approx(expected)).override_failure_message(
		"Buff tooltip expected MouseText placement %s, got %s (cursor %s scale %s)" % [
			str(expected), str(tooltip.position), str(cursor), str(hud_root.scale)]).is_true()

	# Leaving the icon hides tooltip.
	_push_motion(Vector2(700, 500))
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(tooltip.is_visible_in_tree()).is_false()
	await Helper.dispose_world(self, world)
