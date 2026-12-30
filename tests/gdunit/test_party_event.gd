extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world(include_party_girl: bool = true) -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	var town_ids := ["Guide", "Merchant", "Nurse", "Demolitionist", "ArmsDealer"]
	if include_party_girl:
		town_ids.append("PartyGirl")
	Helper.populate_town_npcs_for_test(world, town_ids)
	var marked := 0
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
			if marked < 6 and str(npc.TypeId) != "OldMan":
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
	var feed_at_start: int = int(ui.StatusFeedCount)
	assert_bool(events.StartParty()).is_true()
	assert_bool(bool(events.IsPartyActive)).is_true()
	assert_bool(events.StartParty()).override_failure_message(
		"StartParty should refuse while already active").is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Vanilla manual Party Center start has no chat line").is_equal(feed_at_start)
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(events.WeatherOverlayVisible)).is_true()
	assert_int(int(events.PartyBalloonCount)).override_failure_message(
		"Party should render Extra_69..71 sky balloons").is_greater(0)

	# Toggling the manual party off is silent in vanilla (BirthdayParty.ToggleManualParty).
	events.ToggleParty()
	assert_bool(bool(events.IsPartyActive)).is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Manual party toggle-off has no chat line").is_equal(feed_at_start)

	# Night automatically ends an active party with vanilla LegacyMisc.99.
	cycle.SetMinutes(600.0)
	assert_bool(events.StartParty()).is_true()
	var feed_before_night: int = int(ui.StatusFeedCount)
	cycle.SetMinutes(100.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.IsPartyActive)).override_failure_message(
		"Party should end at night").is_false()
	assert_int(int(ui.StatusFeedCount)).is_equal(feed_before_night + 1)
	assert_bool(_feed_contains(ui, str(TranslationServer.translate(
		"Legacy.LegacyMisc.99")))).is_true()
	var end_index := int(ui.StatusFeedCount) - 1
	assert_bool((ui.ChatVisibleLineColor(end_index) as Color).is_equal_approx(Color8(255, 0, 160))).override_failure_message(
		"Party end line must use vanilla (255, 0, 160), got %s" % str(ui.ChatVisibleLineColor(end_index))).is_true()

	await Helper.dispose_world(self, world)


func test_party_natural_dawn_roll_and_cooldown() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var ui = world.get_node("MainGameUI")

	# A high roll does not start the party.
	_next_dawn(events, cycle, 0.5)
	assert_bool(bool(events.IsPartyActive)).is_false()
	assert_int(int(events.PartyDaysOnCooldown)).is_equal(0)

	# Roll 0 at dawn starts a genuine party and sets 5..10 day cooldown.
	var feed_before: int = int(ui.StatusFeedCount)
	_next_dawn(events, cycle, 0.0)
	assert_bool(bool(events.IsPartyActive)).override_failure_message(
		"Dawn roll 0 with 5 moved-in town NPCs should start a party").is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	var party_prefix := str(TranslationServer.translate("Main.Game.BirthdayParty_1")).split("{")[0]
	var party_line := ""
	for i in range(feed_before, int(ui.StatusFeedCount)):
		var text := str(ui.StatusFeedText(i))
		if text.begins_with(party_prefix):
			party_line = text
	assert_bool(not party_line.is_empty()).override_failure_message(
		"Natural party must print BirthdayParty_1..3, got feed %s" % str(ui.StatusFeedCount)).is_true()
	if not party_line.is_empty():
		assert_bool((ui.ChatVisibleLineColor(int(ui.StatusFeedCount) - 1) as Color).is_equal_approx(Color8(255, 0, 160))).is_true()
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


func test_party_natural_requires_party_girl() -> void:
	var holder: Array = await _spawn_world(false)
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	assert_int(int(events.PartyTownNpcCount)).is_greater_equal(5)
	_next_dawn(events, cycle, 0.0)
	assert_bool(bool(events.IsPartyActive)).override_failure_message(
		"Natural party must not start without the Party Girl").is_false()
	assert_int(int(events.PartyDaysOnCooldown)).override_failure_message(
		"Party cooldown must not tick without the Party Girl").is_equal(0)
	events.PartyNaturalRollOverrideForTest = -1.0
	await Helper.dispose_world(self, world)
