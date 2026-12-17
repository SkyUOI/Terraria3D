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
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	player.set_physics_process(false)
	world.SetWorldDifficulty("Classic")
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.StopMeteorShower()
	world.WorldEvents.MeteorShowerNaturalRollOverrideForTest = -1.0
	world.WorldEvents.MeteorShowerDropRollOverrideForTest = -1.0
	world.WorldEvents.MeteorDropBlockedForTest = false
	world.WorldEvents.MeteorNaturalRollOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _feed_contains(ui: Node, text: String) -> bool:
	var count := int(ui.StatusFeedCount)
	for i in range(0, count):
		if str(ui.StatusFeedText(i)).contains(text):
			return true
	return false


func test_meteor_shower_rules_star_impact_drop_natural_fallback_and_dawn() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var ui = world.get_node("MainGameUI")

	# Daytime refuses a shower; night starts with vanilla count 650..750 * 4 = 2600..3000.
	cycle.SetMinutes(600.0)
	assert_bool(events.StartMeteorShower()).override_failure_message(
		"Meteor Shower must require nighttime").is_false()
	cycle.SetMinutes(1200.0)
	assert_bool(events.StartMeteorShower()).override_failure_message(
		"StartMeteorShower should succeed at night").is_true()
	assert_bool(bool(events.IsMeteorShower)).is_true()
	var count := int(events.MeteorShowerCount)
	assert_bool(count >= 2600 and count <= 3000).override_failure_message(
		"Meteor shower count should be genRand.Next(650, 751)*4, got %d" % count).is_true()
	assert_bool(events.StartMeteorShower()).override_failure_message(
		"Active shower should refuse another start").is_false()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(_feed_contains(ui, str(TranslationServer.translate("Legacy.LegacyWorldGen.92")))).override_failure_message(
		"Status feed should announce the meteor shower").is_true()

	# Manual star spawn decrements the counter; forced drop roll verifies impact drop path.
	events.MeteorShowerDropRollOverrideForTest = 0.0
	var before_spawned := int(events.MeteorShowerStarsSpawned)
	var before_count := int(events.MeteorShowerCount)
	assert_bool(events.SpawnMeteorShowerStar()).override_failure_message(
		"SpawnMeteorShowerStar should spawn on an active night shower").is_true()
	assert_int(int(events.MeteorShowerStarsSpawned)).is_equal(before_spawned + 1)
	assert_int(int(events.MeteorShowerCount)).is_equal(before_count - 1)
	assert_bool(int(events.MeteorShowerActiveStars) > 0).is_true()

	var deadline := Time.get_ticks_msec() + 6000
	while Time.get_ticks_msec() < deadline and int(events.MeteorShowerImpacts) == 0:
		await get_tree().process_frame
	assert_bool(int(events.MeteorShowerImpacts) > 0).override_failure_message(
		"Falling shower star should impact the ground").is_true()
	assert_bool(int(events.MeteorShowerSoundCues) > 0).override_failure_message(
		"Impact should play meteor_shower sound cues").is_true()
	assert_bool(int(events.MeteorShowerDropsSpawned) > 0).override_failure_message(
		"Impact with drop roll 0 should drop Meteorite").is_true()

	# Failed natural meteor at midnight rolls 1/3 to start the shower.
	events.StopMeteorShower()
	events.MeteorShowerDropRollOverrideForTest = -1.0
	world.MarkBossDefeated("EaterOfWorlds")
	events.MeteorNaturalRollOverrideForTest = 0.0
	events.MeteorDropBlockedForTest = true
	events.MeteorShowerNaturalRollOverrideForTest = 0.5
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	cycle.SetMinutes(1430.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	assert_bool(bool(events.MeteorSpawnPending)).override_failure_message(
		"Dusk roll 0 should schedule a pending meteor").is_true()
	cycle.SetMinutes(5.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	assert_bool(bool(events.MeteorSpawnPending)).override_failure_message(
		"Pending meteor should clear at midnight even when drop fails").is_false()
	assert_bool(bool(events.IsMeteorShower)).override_failure_message(
		"Failed meteor drop with roll 0.5 must not start a shower").is_false()

	events.MeteorShowerNaturalRollOverrideForTest = 0.0
	cycle.SetMinutes(600.0)
	events.AdvanceWeatherClock(0.1)
	cycle.SetMinutes(1430.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	cycle.SetMinutes(5.0)
	events.AdvanceWeatherClock(0.1)
	events.EndBloodMoon()
	assert_bool(bool(events.IsMeteorShower)).override_failure_message(
		"Failed meteor drop with roll 0 should start a meteor shower").is_true()
	events.MeteorDropBlockedForTest = false

	# Dawn clears the shower and all remaining falling stars.
	events.SpawnMeteorShowerStar()
	assert_bool(int(events.MeteorShowerActiveStars) > 0).is_true()
	cycle.SetMinutes(600.0)
	await get_tree().create_timer(0.25).timeout
	assert_bool(bool(events.IsMeteorShower)).override_failure_message(
		"Dawn should end the meteor shower").is_false()
	assert_int(int(events.MeteorShowerCount)).is_equal(0)
	assert_int(int(events.MeteorShowerActiveStars)).is_equal(0)

	await Helper.dispose_world(self, world)
