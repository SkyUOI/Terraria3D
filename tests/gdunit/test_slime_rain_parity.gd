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
	world.WorldEvents.SlimeRainNaturalRollOverrideForTest = -1.0
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func _king_slime(world: Node) -> Node:
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss) and str(boss.TypeId) == "KingSlime":
			return boss
	return null


func test_slime_rain_duration_threshold_rain_guard_and_boss_end() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	assert_bool(bool(events.IsSlimeRain)).is_false()

	# Start: random 540..900 s, zero kills, already active / rain guards.
	events.StartSlimeRain()
	assert_bool(bool(events.IsSlimeRain)).is_true()
	var duration: float = float(events.SlimeRainTimeLeft)
	assert_bool(duration >= 540.0 and duration <= 900.0).override_failure_message(
		"Slime Rain duration should be 540..900s, got %.2f" % duration).is_true()
	assert_int(int(events.SlimeRainKills)).is_equal(0)
	events.StartSlimeRain()
	assert_bool(absf(float(events.SlimeRainTimeLeft) - duration) < 0.01).override_failure_message(
		"Calling StartSlimeRain while already active must not reset duration").is_true()
	events.StopSlimeRain()
	assert_bool(bool(events.IsSlimeRain)).is_false()
	assert_bool(absf(float(events.SlimeRainTimeLeft)) < 0.01).is_true()
	var cooldown: float = float(events.SlimeRainCooldown)
	assert_bool(cooldown >= 5040.0 and cooldown <= 10080.0).override_failure_message(
		"Slime Rain cooldown should be 5040..10080s, got %.2f" % cooldown).is_true()
	events.AdvanceSlimeRainTime(cooldown + 1.0)
	assert_bool(absf(float(events.SlimeRainCooldown)) < 0.01).is_true()

	events.SetRain(true)
	events.StartSlimeRain()
	assert_bool(bool(events.IsSlimeRain)).override_failure_message(
		"Slime Rain must not start while raining").is_false()
	events.SetRain(false)

	# 150 kills (King Slime not defeated) summons King Slime and resets to -75.
	assert_int(int(events.SlimeRainKillThreshold)).is_equal(150)
	events.StartSlimeRain()
	for _i in range(149):
		events.RecordSlimeRainKill()
	assert_int(int(events.SlimeRainKills)).is_equal(149)
	assert_object(_king_slime(world)).is_null()
	events.RecordSlimeRainKill()
	assert_int(int(events.SlimeRainKills)).override_failure_message(
		"Spawn reset should set kill count to -threshold/2").is_equal(-75)
	var king := _king_slime(world)
	assert_object(king).override_failure_message("150th kill should spawn King Slime").is_not_null()
	assert_bool(bool(events.IsSlimeRain)).is_true()
	# Kills while King Slime is alive do not advance the counter.
	events.RecordSlimeRainKill()
	assert_int(int(events.SlimeRainKills)).is_equal(-75)
	# King Slime defeat stops the event.
	events.NotifyBossKilled("KingSlime")
	assert_bool(bool(events.IsSlimeRain)).override_failure_message(
		"Defeating King Slime should stop Slime Rain").is_false()
	assert_bool(float(events.SlimeRainCooldown) > 0.0).is_true()
	if king != null and is_instance_valid(king):
		king.queue_free()
	await get_tree().process_frame

	# Downed King Slime halves the threshold to 75 and resets to -37.
	world.MarkBossDefeated("KingSlime")
	assert_int(int(events.SlimeRainKillThreshold)).is_equal(75)
	events.StartSlimeRain()
	for _i in range(74):
		events.RecordSlimeRainKill()
	assert_object(_king_slime(world)).is_null()
	events.RecordSlimeRainKill()
	assert_int(int(events.SlimeRainKills)).is_equal(-37)
	assert_object(_king_slime(world)).is_not_null()
	events.NotifyBossKilled("KingSlime")
	var king2 := _king_slime(world)
	if king2 != null and is_instance_valid(king2):
		king2.queue_free()
	await get_tree().process_frame

	# Duration expiry ends the event and starts cooldown.
	events.StartSlimeRain()
	assert_bool(bool(events.IsSlimeRain)).is_true()
	events.AdvanceSlimeRainTime(float(events.SlimeRainTimeLeft) - 1.0)
	assert_bool(bool(events.IsSlimeRain)).is_true()
	events.AdvanceSlimeRainTime(2.0)
	assert_bool(bool(events.IsSlimeRain)).override_failure_message(
		"Slime Rain should end when duration expires").is_false()
	assert_bool(float(events.SlimeRainCooldown) >= 5040.0).is_true()

	await Helper.dispose_world(self, world)


func test_slime_rain_natural_day_window_and_sky_slimes() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	events.SlimeRainNaturalRollOverrideForTest = 0.0

	# Default Classic player (100 HP, low defense) is not ready and not expert.
	events.AdvanceWeatherClock(10.0)
	assert_bool(bool(events.IsSlimeRain)).override_failure_message(
		"Unready Classic player must not trigger natural Slime Rain").is_false()

	# Expert mode allows natural attempt, but only in the 4:30 AM..12:00 PM window, no rain.
	world.SetWorldDifficulty("Expert")
	cycle.SetMinutes(100.0)
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsSlimeRain)).is_false()
	cycle.SetMinutes(750.0)
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsSlimeRain)).is_false()
	cycle.SetMinutes(600.0)
	events.SetRain(true)
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsSlimeRain)).is_false()
	events.SetRain(false)
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsSlimeRain)).override_failure_message(
		"Expert daytime dry weather with forced roll should start Slime Rain").is_true()
	events.SlimeRainNaturalRollOverrideForTest = -1.0

	# Sky_Slime_1..4 particles spawn in the weather overlay while Slime Rain is active.
	for _i in range(12):
		await get_tree().process_frame
	assert_bool(bool(events.WeatherOverlayVisible)).is_true()
	assert_int(int(events.SlimeSkyCount)).override_failure_message(
		"Slime Rain should render Sky_Slime_1..4 sky sprites").is_greater(0)

	events.StopSlimeRain()
	assert_bool(bool(events.IsSlimeRain)).is_false()
	await Helper.dispose_world(self, world)
