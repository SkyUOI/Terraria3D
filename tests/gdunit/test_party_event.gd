extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	var marked := 0
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if marked < 5:
				npc.HasMovedIn = true
				marked += 1
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.PartyNaturalRollOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _feed_contains(ui: Node, text: String) -> bool:
	var count := int(ui.StatusFeedCount)
	for i in range(0, count):
		if str(ui.StatusFeedText(i)).contains(text):
			return true
	return false


func _next_dawn(events, cycle, roll: float) -> void:
	events.PartyNaturalRollOverrideForTest = roll
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)


func test_party_toggle_balloons_status_and_night_end() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var ui = world.get_node("MainGameUI")

	assert_int(int(events.PartyTownNpcCount)).is_greater_equal(5)
	assert_bool(events.StartParty()).is_true()
	assert_bool(bool(events.IsPartyActive)).is_true()
	assert_bool(events.StartParty()).override_failure_message(
		"StartParty should refuse while already active").is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_feed_contains(ui, str(TranslationServer.translate(
		"Main.Terraria3D.Status.PartyStarted")))).override_failure_message(
		"Status feed should announce the party").is_true()
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(events.WeatherOverlayVisible)).is_true()
	assert_int(int(events.PartyBalloonCount)).override_failure_message(
		"Party should render Extra_69..71 sky balloons").is_greater(0)

	# Manual toggle ends the party with vanilla LegacyMisc.99 message.
	events.ToggleParty()
	assert_bool(bool(events.IsPartyActive)).is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_feed_contains(ui, str(TranslationServer.translate(
		"Legacy.LegacyMisc.99")))).is_true()

	# Night automatically ends an active party.
	cycle.SetMinutes(600.0)
	assert_bool(events.StartParty()).is_true()
	cycle.SetMinutes(100.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.IsPartyActive)).override_failure_message(
		"Party should end at night").is_false()

	await Helper.dispose_world(self, world)


func test_party_natural_dawn_roll_and_cooldown() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# A high roll does not start the party.
	_next_dawn(events, cycle, 0.5)
	assert_bool(bool(events.IsPartyActive)).is_false()
	assert_int(int(events.PartyDaysOnCooldown)).is_equal(0)

	# Roll 0 at dawn starts a genuine party and sets 5..10 day cooldown.
	_next_dawn(events, cycle, 0.0)
	assert_bool(bool(events.IsPartyActive)).override_failure_message(
		"Dawn roll 0 with 5 moved-in town NPCs should start a party").is_true()
	var cooldown: int = int(events.PartyDaysOnCooldown)
	assert_bool(cooldown >= 5 and cooldown <= 10).is_true()
	events.StopParty()
	assert_bool(bool(events.IsPartyActive)).is_false()

	# Cooldown decrements each morning and blocks a new natural party.
	_next_dawn(events, cycle, 0.0)
	assert_bool(bool(events.IsPartyActive)).override_failure_message(
		"Party cooldown should block natural start").is_false()
	assert_int(int(events.PartyDaysOnCooldown)).is_equal(cooldown - 1)

	events.PartyNaturalRollOverrideForTest = -1.0
	await Helper.dispose_world(self, world)
