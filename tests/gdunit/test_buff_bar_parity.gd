extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for UI-BUFF-BAR-VANILLA-PARITY:
# Vanilla Main.DrawInterface_Resources_Buffs / DrawBuffIcon / Lang.LocalizedDuration:
# resting alpha 0.4, hover +0.1/frame to 1, leave -0.05/frame floor 0.4;
# timer label at icon-local (0, 32); floor-second duration with rounded unit suffix.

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

func test_buff_alpha_hover_timer_position_and_duration_format() -> void:
	await _spawn_world()
	player.ClearMainInventory()
	player.RemoveBuff("Builder")
	player.ApplyBuff("Builder", 89.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.VisibleBuffSlotCount)).is_equal(1)
	var icon := ui.find_child("BuffIcon_0", true, false) as Control
	assert_object(icon).is_not_null()
	if icon == null:
		await Helper.dispose_world(self, world)
		return
	var time := icon.find_child("Time", true, false) as Label
	assert_object(time).is_not_null()
	if time != null:
		assert_bool(time.position.is_equal_approx(Vector2(0, 32))).override_failure_message(
			"Vanilla buff timer must be drawn at icon-local (0, 32), got %s" % str(time.position)).is_true()
		var short_minutes := str(TranslationServer.translate("Main.Misc.ShortMinutes"))
		assert_str(str(time.text)).override_failure_message(
			"89s remaining must floor to 1m29s and round up to 2m per Lang.LocalizedDuration, got %s" % str(time.text)
		).is_equal("2 " + short_minutes)

	# Resting alpha must settle at vanilla 0.4.
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(absf(float(icon.modulate.a) - 0.4) < 0.001).override_failure_message(
		"Resting buff alpha expected 0.4, got %.3f" % float(icon.modulate.a)).is_true()

	# Hovering raises alpha by 0.1 per frame up to 1.
	icon.mouse_entered.emit()
	for _i in range(7):
		await get_tree().process_frame
	assert_bool(float(icon.modulate.a) >= 0.95).override_failure_message(
		"Hovered buff alpha should reach 1.0 (+0.1/frame), got %.3f" % float(icon.modulate.a)).is_true()

	# Leaving decays by 0.05 per frame back to 0.4 floor.
	icon.mouse_exited.emit()
	for _i in range(13):
		await get_tree().process_frame
	assert_bool(absf(float(icon.modulate.a) - 0.4) < 0.01).override_failure_message(
		"Unhovered buff alpha should decay to 0.4 (-0.05/frame), got %.3f" % float(icon.modulate.a)).is_true()

	# Under a minute uses floor seconds with vanilla ShortSeconds suffix.
	player.RemoveBuff("Builder")
	await get_tree().process_frame
	player.ApplyBuff("Swiftness", 30.0)
	await get_tree().process_frame
	await get_tree().process_frame
	icon = ui.find_child("BuffIcon_0", true, false) as Control
	if icon != null:
		time = icon.find_child("Time", true, false) as Label
		if time != null:
			var short_seconds := str(TranslationServer.translate("Main.Misc.ShortSeconds"))
			assert_bool(str(time.text).ends_with(" " + short_seconds)).override_failure_message(
				"30s buff timer should end with vanilla ShortSeconds suffix, got %s" % str(time.text)).is_true()
			var value := int(str(time.text).split(" ")[0])
			assert_bool(value >= 28 and value <= 30).override_failure_message(
				"Buff timer floor seconds out of range: %d" % value).is_true()
	await Helper.dispose_world(self, world)
