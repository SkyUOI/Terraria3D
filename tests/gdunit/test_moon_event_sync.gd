class_name TestMoonEventSync
extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for COM-19C moon event persistence and multiplayer snapshot sync:
# - Host-authoritative snapshot updates Frost Moon -> Pumpkin Moon -> cleared state,
#   including wave requirements, HUD title/wave text and HUD hide on clear.
# - CaptureMoonEventSave / RestoreMoonEventSave persists active event, wave, kills,
#   total points and saved night time; an inactive event captures null and resumes cleanly.

func _spawn_world() -> Array:
	var world := Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var ui: Control = world.get_node("MainGameUI")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		npc.get_node("Ai").set_physics_process(false)
		npc.set_physics_process(false)
		npc.velocity = Vector3.ZERO
	player.Health = 100000
	player.HealthMax = 100000
	world.WorldEvents.set_process(false)
	return [world, player, ui]

func test_moon_event_network_snapshot_updates_state_and_hud() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Control = holder[2]
	var events = world.WorldEvents
	var frost_title := str(TranslationServer.translate("Game.Bestiary_Invasions.FrostMoon"))
	var pumpkin_title := str(TranslationServer.translate("Game.Bestiary_Invasions.PumpkinMoon"))

	# Host snapshot: night, frozen clock, Frost Moon wave 14 500/675 points.
	events.ApplyNetworkSnapshot(1200.0, true, false, false, false, 0, "", 0,
		"FrostMoon", 14, 500, 500)
	assert_bool(bool(events.FrostMoonActive)).is_true()
	assert_bool(bool(events.PumpkinMoonActive)).is_false()
	assert_str(str(events.ActiveMoonEvent)).is_equal("FrostMoon")
	assert_int(int(events.MoonEventWave)).is_equal(14)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(675)
	assert_int(int(events.MoonEventWaveKills)).is_equal(500)
	assert_int(int(events.MoonEventTotalPoints)).is_equal(500)
	assert_bool(bool(events.AutoWeatherEnabled)).is_false()
	assert_bool(world.DayCycleNode.IsNight).is_true()
	for _i in range(18):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Client snapshot should show moon progress HUD").is_true()
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(frost_title)
	assert_bool(str(ui.InvasionProgressWaveText).contains("14")).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("74%")).override_failure_message(
		"Frost Moon 500/675 should render 74%%, got '%s'" % str(ui.InvasionProgressWaveText)).is_true()

	# Host switches to Pumpkin Moon wave 10 (120/300 points).
	events.ApplyNetworkSnapshot(1200.0, true, false, false, false, 0, "", 0,
		"PumpkinMoon", 10, 120, 120)
	assert_bool(bool(events.PumpkinMoonActive)).is_true()
	assert_bool(bool(events.FrostMoonActive)).is_false()
	assert_str(str(events.ActiveMoonEvent)).is_equal("PumpkinMoon")
	assert_int(int(events.MoonEventWave)).is_equal(10)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(300)
	assert_int(int(events.MoonEventWaveKills)).is_equal(120)
	assert_int(int(events.MoonEventTotalPoints)).is_equal(120)
	for _i in range(8):
		await get_tree().process_frame
	assert_str(str(ui.InvasionProgressTitleText)).is_equal(pumpkin_title)
	assert_bool(str(ui.InvasionProgressWaveText).contains("10")).is_true()
	assert_bool(str(ui.InvasionProgressWaveText).contains("40%")).is_true()

	# Host clears the event; client state and HUD hide.
	events.ApplyNetworkSnapshot(900.0, true, false, false, false, 0, "", 0,
		"", 0, 0, 0)
	assert_bool(bool(events.MoonEventActive)).is_false()
	assert_str(str(events.ActiveMoonEvent)).is_equal("")
	assert_int(int(events.MoonEventWaveKills)).is_equal(0)
	assert_int(int(events.MoonEventTotalPoints)).is_equal(0)
	for _i in range(20):
		await get_tree().process_frame
	assert_bool(bool(ui.InvasionProgressHudVisible)).override_failure_message(
		"Moon progress HUD should hide after host clears event").is_false()
	await Helper.dispose_world(self, world)

func test_moon_event_capture_restore_roundtrip_and_dawn_cleanup() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	assert_bool(events.CaptureMoonEventSaveIsNullForTest()).override_failure_message(
		"Inactive moon event should capture null save data").is_true()

	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(1200.0)
	events.StartPumpkinMoon()
	events.SetMoonEventWaveForTest(12)
	events.AddMoonEventPointsForTest(200)
	# The helper captures at night, forces daytime, then restores: this proves the saved
	# night timestamp is restored along with wave progress.
	assert_bool(events.MoonEventSaveRoundTripForTest()).override_failure_message(
		"MoonEventSaveRoundTripForTest should restore the active event").is_true()
	assert_bool(bool(events.PumpkinMoonActive)).is_true()
	assert_bool(bool(events.FrostMoonActive)).is_false()
	assert_str(str(events.ActiveMoonEvent)).is_equal("PumpkinMoon")
	assert_int(int(events.MoonEventWave)).is_equal(12)
	assert_int(int(events.MoonEventWaveRequired)).is_equal(450)
	assert_int(int(events.MoonEventWaveKills)).is_equal(200)
	assert_int(int(events.MoonEventTotalPoints)).is_equal(200)
	assert_bool(world.DayCycleNode.IsNight).override_failure_message(
		"Restored moon event should resume at its saved night time").is_true()

	# Dawn ends the restored event and clears its state.
	events.ForceStopMoonEventForTest()
	assert_bool(events.CaptureMoonEventSaveIsNullForTest()).is_true()
	events.ApplyNetworkSnapshot(1200.0, true, false, false, false, 0, "", 0, "FrostMoon", 14, 500, 500)
	assert_bool(bool(events.FrostMoonActive)).is_true()
	world.DayCycleNode.SetMinutes(600.0)
	events.set_process(true)
	for _i in range(3):
		await get_tree().process_frame
	assert_bool(bool(events.MoonEventActive)).override_failure_message(
		"Dawn should stop the restored moon event").is_false()
	assert_int(int(events.MoonEventTotalPoints)).is_equal(0)
	await Helper.dispose_world(self, world)
