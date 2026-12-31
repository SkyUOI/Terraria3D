extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


func _spawn_world() -> Array:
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


func _feed_text(ui: Node) -> String:
	var count := int(ui.StatusFeedCount)
	return str(ui.StatusFeedText(count - 1)) if count > 0 else ""


func _recent_feed_contains(ui: Node, text: String) -> bool:
	var count := int(ui.StatusFeedCount)
	for i in range(0, count):
		if str(ui.StatusFeedText(i)).contains(text):
			return true
	return false


func test_sandstorm_wind_pushed_horizontal_movement() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	# Player at open spawn: no backwall; force ZoneSandstorm for deterministic movement.
	events.SetSandstormZoneForTest(true)
	events.SetWindForTest(0.7, 0.7)
	var pushed: Vector3 = player.ApplyHorizontalMovementForTest(Vector3.ZERO, Vector3.ZERO, 1.0 / 60.0)
	# 0.06 * 1.37 (|wind|>0.5) = 0.0822 px/tick; 1 tick -> 0.0822 * 1.875 world/s.
	assert_float(float(pushed.x)).is_equal_approx(0.0822 * 1.875, 0.001)
	assert_bool(bool(player.SandstormWindPushed)).is_true()
	# Steering applies *0.8 clamp; compare same movement with/without sandstorm push.
	events.SetSandstormZoneForTest(false)
	var baseline: Vector3 = player.ApplyHorizontalMovementForTest(Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)
	events.SetSandstormZoneForTest(true)
	var steered: Vector3 = player.ApplyHorizontalMovementForTest(Vector3.ZERO, Vector3.RIGHT, 1.0 / 60.0)
	assert_float(absf((float(steered.x) - float(baseline.x)) - 0.0822 * 0.8 * 1.875)).is_less(0.005)
	# Outside Sandstorm no push.
	events.SetSandstormZoneForTest(false)
	var idle: Vector3 = player.ApplyHorizontalMovementForTest(Vector3.ZERO, Vector3.ZERO, 1.0 / 60.0)
	assert_float(absf(float(idle.x))).is_less(0.0001)
	assert_bool(bool(player.SandstormWindPushed)).is_false()
	events.StopSandstorm()
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_weather_wind_thunder_and_sandstorm_parity() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui: Node = world.get_node("MainGameUI")
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	assert_bool(bool(events.WeatherOverlayVisible)).override_failure_message(
		"Weather overlay CanvasLayer(-1) child should be ready").is_true()
	assert_bool(bool(events.IsWindyDay)).is_false()

	# 1. Windy Day: target >= 0.4 in daytime without rain; vanilla smoothing moves current.
	events.SetWindForTest(0.0, 0.8)
	assert_bool(bool(events.IsWindyDay)).override_failure_message(
		"Daytime wind target >= 0.4 should activate Windy Day").is_true()
	events.AdvanceWeatherAtmosphere(1.0)
	var wind_after: float = float(events.WindSpeedCurrent)
	assert_bool(wind_after > 0.0 and wind_after < 0.8).override_failure_message(
		"Wind should ease toward target using vanilla per-tick smoothing, got %.4f" % wind_after).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	# Vanilla has no chat line for Windy Day (CHAT-VANILLA-PARITY); state + particles only.
	assert_int(int(events.WeatherParticleCount)).override_failure_message(
		"Windy Day should emit Dust.png 76 gust particles").is_greater(0)

	# Night disables windy day without rain.
	cycle.SetMinutes(100.0)
	await get_tree().process_frame
	assert_bool(bool(events.IsWindyDay)).is_false()
	cycle.SetMinutes(600.0)
	await get_tree().process_frame

	# 2. Rain + wind >= 0.4 becomes Thunderstorm; lightning flash/sound work.
	var sm = world.SoundManagerNode
	sm.set_process(false)
	sm.SetSoundVolumeForTest(1.0)
	sm.SetAmbientVolumeForTest(1.0)
	events.SetWindForTest(0.5, 0.6)
	events.SetRain(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Rain with wind >= 0.4 should be a thunderstorm").is_true()
	var sounds_before := int(events.ThunderSoundCueCount)
	events.TriggerLightningForTest(true)
	# Deterministic visual tick: thunderDelay=1 tick must expire regardless of
	# headless frame delta timing.
	events.AdvanceWeatherVisualsForTest(1.0 / 60.0)
	assert_bool(str(sm.LastSpatialSound).begins_with("Thunder_")).override_failure_message(
		"Background thunder should resolve legacy type43 Thunder_0..5, got " +
		str(sm.LastSpatialSound)).is_true()
	assert_float(float(sm.LastSpatialVolumeDb)).override_failure_message(
		"Background thunder must use vanilla unity volume (0 dB)").is_equal_approx(0.0, 0.0001)
	assert_float(float(sm.LastPlayedVolumeScale)).is_equal_approx(1.0, 0.0001)
	assert_float(float(sm.LastPlayedPitchJitter)).is_equal_approx(0.1, 0.0001)
	assert_bool(bool(sm.LastSpatialPosition.is_equal_approx(events.LastThunderCueWorldPosition))).is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(float(events.LightningFlash) > 0.02).override_failure_message(
		"Instant lightning should raise the flash overlay").is_true()
	assert_bool(bool(events.LightningBoltVisible)).is_true()
	assert_int(int(events.ThunderSoundCueCount)).override_failure_message(
		"Delayed thunder should play one vanilla Thunder_* cue").is_equal(sounds_before + 1)
	# Instant thunder has thunderDistance=0: X/Z follow the player, while vanilla
	# UpdateWeather clamps the cue Y to worldSurface*16 - 500 (31.25 tiles above surface).
	var player: CharacterBody3D = world.get_node("Player")
	var terrain_node: Node3D = world.get_node("Terrarin")
	var cue_local := terrain_node.to_local(events.LastThunderCueWorldPosition)
	var player_local := terrain_node.to_local(player.global_position)
	assert_float(absf(cue_local.x - player_local.x)).is_less(0.05)
	assert_float(absf(cue_local.z - player_local.z)).is_less(0.05)
	var sky_y := float(events.SkyCeilingYForTest)
	var global_world_surface_local_y := sky_y - float(events.GlobalWorldSurfaceRowForTest)
	var expected_cue_y := maxf(player_local.y, global_world_surface_local_y + 500.0 / 16.0)
	assert_float(cue_local.y).override_failure_message(
		"Thunder cue Y must clamp to global worldSurface*16-500; expected %.2f got %.2f" % [
			expected_cue_y, cue_local.y]).is_equal_approx(expected_cue_y, 0.05)
	# High in the sky above the clamp, the cue remains at the player position.
	var saved_player_position := player.global_position
	player.global_position = saved_player_position + Vector3.UP * 60.0
	events.TriggerLightningForTest(true)
	events.AdvanceWeatherVisualsForTest(1.0 / 60.0)
	assert_bool(events.LastThunderCueWorldPosition.distance_to(player.global_position) < 0.05).override_failure_message(
		"Sky thunder cue should not be clamped when already above worldSurface-31.25").is_true()
	player.global_position = saved_player_position
	events.SetLightningFlashForTest(0.05, false)
	await get_tree().create_timer(0.25).timeout
	assert_bool(float(events.LightningFlash) <= 0.001).is_true()
	assert_bool(bool(events.LightningBoltVisible)).is_false()
	events.SetRain(false)
	await get_tree().process_frame
	assert_bool(bool(events.IsThunderstorm)).is_false()

	# 2b. Snow biome rain becomes Blizzard (Dust 76 white snow + cold tint) and
	#     announces start/end. Vanilla IsItStorming (storm music flag) still follows
	#     cloudAlpha/wind; physical storm lightning is gated separately by ZoneSnow.
	events.SetWindForTest(0.55, 0.55)
	events.SnowTileCountOverrideForTest = 3000
	events.SetRain(true)
	events.SetBlizzardForTest(true)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.BlizzardActive)).override_failure_message(
		"Rain in snow biome should activate Blizzard").is_true()
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Vanilla IsItStorming is not cleared by Blizzard").is_true()
	# Blizzard requires ZoneRain SurfaceAtmospherics (tileCenter.Y <= worldSurface).
	cycle.CurrentDepth = 2
	events.SetBlizzardForTest(true)
	assert_bool(bool(events.BlizzardActive)).override_failure_message(
		"Blizzard must be inactive below surface atmosphere").is_false()
	cycle.CurrentDepth = 0
	events.SetBlizzardForTest(true)
	assert_bool(bool(events.BlizzardActive)).is_true()
	await get_tree().create_timer(0.3).timeout
	assert_int(int(events.WeatherParticleCount)).override_failure_message(
		"Blizzard should emit Dust.png 76 snow particles").is_greater(0)
	events.SetRain(false)
	await get_tree().process_frame
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.BlizzardActive)).override_failure_message(
		"Blizzard should end when rain stops").is_false()
	events.SetBlizzardForTest(false)
	events.SnowTileCountOverrideForTest = -1

	# 3. Sandstorm: vanilla 28800..86400 duration, intended severity 0.4..1.4,
	#    severity ramps 0.003/tick and no wind drains TimeLeft 15x faster.
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	assert_bool(bool(events.SandstormHappening)).is_true()
	var duration := int(events.SandstormTimeLeft)
	assert_bool(duration >= 28800 and duration <= 86400).override_failure_message(
		"Sandstorm duration should be in vanilla 28800..86400 ticks, got %d" % duration).is_true()
	var intended: float = float(events.SandstormIntendedSeverity)
	assert_bool(intended >= 0.399 and intended <= 1.401).override_failure_message(
		"Sandstorm intended severity should be 0.4..1.4, got %.3f" % intended).is_true()
	events.AdvanceWeatherAtmosphere(2.0)
	assert_bool(float(events.SandstormSeverity) > 0.3).override_failure_message(
		"Severity should climb 0.003/tick toward intended").is_true()
	await get_tree().process_frame
	await get_tree().process_frame
	assert_int(int(events.WeatherParticleCount)).override_failure_message(
		"Sandstorm should emit vanilla Dust.png 268 particles").is_greater(0)
	await get_tree().create_timer(0.3).timeout
	var before_drain := int(events.SandstormTimeLeft)
	events.SetWindForTest(0.0, 0.0)
	events.AdvanceWeatherAtmosphere(2.0)
	var after_drain := int(events.SandstormTimeLeft)
	assert_bool(after_drain < before_drain - 1000).override_failure_message(
		"Zero wind should drain sandstorm TimeLeft at 15x speed: %d -> %d" % [before_drain, after_drain]).is_true()
	events.AdvanceWeatherAtmosphere(60.0)
	assert_bool(bool(events.SandstormHappening)).override_failure_message(
		"Sandstorm should stop when TimeLeft expires").is_false()
	await Helper.dispose_world(self, world)
