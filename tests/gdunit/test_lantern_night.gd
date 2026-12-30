extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _reset_test_world_state() -> void:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)


func _spawn_world() -> Array:
	_reset_test_world_state()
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
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _recent_feed_contains(ui: Node, text: String) -> bool:
	var count := int(ui.StatusFeedCount)
	for i in range(maxi(0, count - 5), count):
		if str(ui.StatusFeedText(i)).contains(text):
			return true
	return false


func test_lantern_night_boss_trigger_visual_luck_rain_end_persistence() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Node = world.get_node("MainGameUI")
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var luck_before: float = float(player.Luck)
	assert_bool(bool(events.LanternNightActive)).is_false()
	assert_bool(bool(events.NextNightIsLanternNight)).is_false()
	assert_bool(bool(events.LanternOverlayVisible)).is_true()

	# First boss defeat schedules the next night (vanilla OnGameEventClearedForTheFirstTime).
	var boss = world.SpawnManager.SpawnBossAt("KingSlime",
		player.global_position + Vector3(3.0, 1.0, 0.0))
	assert_object(boss).is_not_null()
	if boss != null:
		boss.set_physics_process(false)
		boss.Health.Kill()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.NextNightIsLanternNight)).override_failure_message(
		"First boss defeat should schedule NextNightIsLanternNight").is_true()

	# Persisted into world_state.json alongside the existing world flags.
	world.SaveAllState()
	await get_tree().process_frame
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	assert_bool(FileAccess.file_exists(state_path)).is_true()
	if FileAccess.file_exists(state_path):
		var parsed = JSON.parse_string(FileAccess.get_file_as_string(state_path))
		if parsed is Dictionary:
			assert_bool(bool(parsed.get("LanternNightNextNight", false))).is_true()

	# Nightfall activates the lantern night and clears the scheduled flag. Vanilla
	# LanternNight has no chat announcement (start or end).
	var feed_before_lantern := int(ui.StatusFeedCount)
	cycle.SetMinutes(1260.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.LanternNightActive)).override_failure_message(
		"Scheduled lantern night should activate at nightfall").is_true()
	assert_bool(bool(events.NextNightIsLanternNight)).is_false()
	var cooldown := int(events.LanternNightsOnCooldown)
	assert_bool(cooldown >= 5 and cooldown <= 10).override_failure_message(
		"Lantern night cooldown should be vanilla 5..11 nights, got %d" % cooldown).is_true()
	await get_tree().create_timer(0.6).timeout
	assert_bool(float(events.LanternOverlayOpacity) > 0.2).override_failure_message(
		"Lantern sky opacity should fade in").is_true()
	assert_int(int(events.LanternOverlayCount)).override_failure_message(
		"Extra_134 lanterns should be drawing").is_greater(0)
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Lantern night must not add non-vanilla chat lines").is_equal(feed_before_lantern)
	var luck_after: float = float(player.Luck)
	assert_bool(luck_after > luck_before + 0.15).override_failure_message(
		"Lantern night should add +0.3 luck (before %.3f, after %.3f)" % [luck_before, luck_after]).is_true()

	# LanternsUp stops rain like vanilla UpdateTime.
	events.SetRain(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"Lantern night should stop rain").is_false()

	# Dawn ends the lantern night and fades the sky lanterns out.
	var feed_before_dawn := int(ui.StatusFeedCount)
	cycle.SetMinutes(360.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.LanternNightActive)).override_failure_message(
		"Lantern night must end at dawn").is_false()
	assert_int(int(ui.StatusFeedCount)).override_failure_message(
		"Lantern night end has no chat line").is_equal(feed_before_dawn)
	await get_tree().create_timer(2.0).timeout
	assert_bool(float(events.LanternOverlayOpacity) <= 0.01).override_failure_message(
		"Lantern overlay should fade out after dawn").is_true()

	# Blood moon/blood moon conditions block a newly scheduled lantern night.
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	events.NotifyFirstBossDefeat()
	events.StartBloodMoon()
	cycle.SetMinutes(1260.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.LanternNightActive)).override_failure_message(
		"Blood Moon should block lantern night activation").is_false()
	events.EndBloodMoon()
	await Helper.dispose_world(self, world)
