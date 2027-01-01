extends GdUnitTestSuite

const Helper = preload("res://tests/gdunit/world_test_helper.gd")

# Regression for AUDIO-AMBIENT-RAIN-WIND-LAYERS:
# Vanilla Music_28 (Rain Ambience) and Music_45 (Wind Ambience) independent
# ambient layers, attached by MainGameUI/IngameExtras, with Main.UpdateAudio
# case 28/45 weights, 0.005/tick fades, per-voice GameSettings.AmbientVolume.

func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player floor.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			if npc.has_node("Ai"):
				npc.get_node("Ai").set_physics_process(false)
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	for boss in get_tree().get_nodes_in_group("boss"):
		if is_instance_valid(boss):
			boss.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	var cycle = world.DayCycleNode
	var events = world.WorldEvents
	world.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.SetMinutes(600.0)
	cycle.BloodMoonActive = false
	cycle.RainActive = false
	cycle.BossActive = false
	cycle.CurrentDepth = 0
	cycle.set_process(false)
	events.AutoWeatherEnabled = false
	events.set_process(false)
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()
	if bool(events.IsSolarEclipse):
		events.StopEclipse()
	var ui = world.get_node("MainGameUI")
	var sm = world.SoundManagerNode
	var ambient = ui.AmbientAudioForTest
	assert_object(ambient).override_failure_message("SoundManager missing VanillaAmbientAudio").is_not_null()
	if ambient != null:
		assert_object(sm.AmbientAudioForTest).is_not_null()
		assert_str(str(ambient.get_parent().name)).is_equal("SoundManager")
		ambient.set_process(false)
		ambient.ResetStateForTest()
		ambient.SetAmbientVolumeForTest(1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, ui, ambient, cycle, events]

func test_rain_and_wind_ambient_layers_follow_vanilla_weights_and_fades() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var ui = holder[1]
	var ambient = holder[2]
	var cycle = holder[3]
	var events = holder[4]
	assert_object(ambient).is_not_null()
	if ambient == null:
		await Helper.dispose_world(self, world)
		return

	# Imported vanilla ambient streams are owned by SoundManager on the Ambient bus.
	assert_bool(bool(ui.AmbientLayerAvailableForTest)).is_true()
	assert_str(str(ui.AmbientLayerBusForTest)).is_equal("Ambient")
	var rain_voice = ambient.get_node_or_null("AmbientRainVoice") as AudioStreamPlayer
	var wind_voice = ambient.get_node_or_null("AmbientWindVoice") as AudioStreamPlayer
	assert_object(rain_voice).is_not_null()
	assert_object(wind_voice).is_not_null()
	assert_str(str(rain_voice.bus)).is_equal("Ambient")
	assert_str(str(wind_voice.bus)).is_equal("Ambient")
	assert_str(str(rain_voice.stream.resource_path)).is_equal("res://resources/music/Music_28.ogg")
	assert_str(str(wind_voice.stream.resource_path)).is_equal("res://resources/music/Music_45.ogg")
	assert_bool(bool(rain_voice.stream.loop)).is_true()
	assert_bool(bool(wind_voice.stream.loop)).is_true()

	# Dry calm weather keeps both layers silent.
	ambient.TickForTest(0.5)
	assert_bool(bool(ambient.RainAmbienceActive)).is_false()
	assert_bool(bool(ambient.WindAmbienceActive)).is_false()
	assert_float(float(ambient.RainOutputVolume)).is_zero()
	assert_float(float(ambient.WindOutputVolume)).is_zero()

	# Medium rain (SetRain -> CloudAlpha 0.5): weight = 0.5/9*10*0.5 + 0.5 = 0.7777778.
	events.SetRain(true)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.5, 0.0001)
	ambient.TickForTest(1.0)
	assert_bool(bool(ambient.RainAmbienceActive)).is_true()
	assert_float(float(ambient.RainTargetWeight)).is_equal_approx(0.7777778, 0.001)
	# UpdateAmbientCueState starts playback at fade 0 on the first active tick.
	assert_float(float(ambient.RainFade)).is_equal_approx(0.0, 0.001)
	for _i in range(4):
		ambient.TickForTest(1.0)
	assert_float(float(ambient.RainFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(ambient.RainOutputVolume)).is_equal_approx(0.7777778, 0.001)
	assert_float(float(ambient.RainLinearVolume)).is_equal_approx(0.7777778, 0.001)

	# Wind 0.8: weight = (0.8*0.7 + 0.3)*0.9 = 0.774, active at |wind|>=0.4.
	events.SetWindForTest(0.8, 0.8)
	ambient.TickForTest(1.0)
	assert_bool(bool(ambient.WindAmbienceActive)).is_true()
	assert_float(float(ambient.WindTargetWeight)).is_equal_approx(0.774, 0.001)
	assert_float(float(ambient.WindFade)).is_equal_approx(0.0, 0.001)
	for _i in range(4):
		ambient.TickForTest(1.0)
	assert_float(float(ambient.WindFade)).is_equal_approx(1.0, 0.001)
	assert_float(float(ambient.WindOutputVolume)).is_equal_approx(0.774, 0.001)

	# Vanilla Main.shimmerAlpha scales both rain/wind weights continuously.
	events.SetShimmerAlphaForTest(0.5)
	ambient.TickForTest(0.0)
	assert_float(float(ambient.RainTargetWeight)).is_equal_approx(0.7777778 * 0.5, 0.002)
	assert_float(float(ambient.WindTargetWeight)).is_equal_approx(0.774 * 0.5, 0.002)
	events.SetShimmerAlphaForTest(1.0)
	ambient.TickForTest(0.0)
	assert_float(float(ambient.RainTargetWeight)).is_zero()
	assert_float(float(ambient.WindTargetWeight)).is_zero()
	assert_float(float(ambient.RainOutputVolume)).is_zero()
	assert_float(float(ambient.WindOutputVolume)).is_zero()
	events.SetShimmerAlphaForTest(0.0)
	ambient.TickForTest(0.0)
	assert_float(float(ambient.RainTargetWeight)).is_equal_approx(0.7777778, 0.001)
	assert_float(float(ambient.WindTargetWeight)).is_equal_approx(0.774, 0.001)

	# AmbientVolume 0.25 is applied per voice (vanilla SceneState ambientVolume);
	# the Ambient bus is routing-only unity gain.
	ambient.SetAmbientVolumeForTest(0.25)
	var ambient_bus := AudioServer.get_bus_index("Ambient")
	assert_int(ambient_bus).is_greater_equal(0)
	assert_float(float(AudioServer.get_bus_volume_db(ambient_bus))).is_equal_approx(0.0, 0.1)
	ambient.TickForTest(0.1)
	assert_float(float(ambient.RainOutputVolume)).is_equal_approx(0.7777778 * 0.25, 0.002)
	assert_float(float(ambient.WindOutputVolume)).is_equal_approx(0.774 * 0.25, 0.002)
	assert_float(float(ambient.RainLinearVolume)).is_equal_approx(0.7777778 * 0.25, 0.002)
	assert_float(float(rain_voice.volume_linear)).is_equal_approx(0.7777778 * 0.25, 0.002)

	# Underground (SurfaceAtmospherics false) stops both layers at 0.005/tick.
	cycle.CurrentDepth = 1
	ambient.TickForTest(1.0)
	assert_bool(bool(ambient.RainAmbienceActive)).is_false()
	assert_bool(bool(ambient.WindAmbienceActive)).is_false()
	assert_float(float(ambient.RainFade)).is_equal_approx(0.7, 0.01)
	assert_float(float(ambient.WindFade)).is_equal_approx(0.7, 0.01)
	for _i in range(4):
		ambient.TickForTest(1.0)
	assert_float(float(ambient.RainFade)).is_zero()
	assert_float(float(ambient.WindFade)).is_zero()
	assert_float(float(ambient.RainLinearVolume)).is_zero()
	assert_float(float(ambient.WindLinearVolume)).is_zero()

	# Restore surface/volume and clear weather.
	cycle.CurrentDepth = 0
	ambient.SetAmbientVolumeForTest(1.0)
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	ambient.TickForTest(1.0)
	assert_bool(bool(ambient.RainAmbienceActive)).is_false()
	assert_bool(bool(ambient.WindAmbienceActive)).is_false()

	# Vanilla UpdateAtmosphereTransparencyToSkyColor row mapping uses the global
	# TerrainPass worldSurface row (shared with rain and background lightning):
	# atmo 1 at surface, drops one row above the global atmo==1 boundary, and
	# reaches 0 near sky top.
	var player: CharacterBody3D = world.get_node("Player")
	var terrain = world.Terrain
	var player_local: Vector3 = terrain.to_local(player.global_position)
	var sky_ceiling := float(events.SkyCeilingYForTest)
	var global_surface_row := maxf(1.0, float(events.GlobalWorldSurfaceRowForTest))
	ambient.ResetStateForTest()
	ambient.TickForTest(0.0)
	assert_float(float(ambient.LastAtmoForTest)).is_equal_approx(1.0, 0.001)
	var atmo_boundary_y := float(events.BackgroundLightningMaxLocalYForTest())
	player.global_position = terrain.to_global(Vector3(player_local.x, atmo_boundary_y + 1.0, player_local.z))
	ambient.ResetStateForTest()
	ambient.TickForTest(0.0)
	var tile_y := float(events.WorldRowAtLocalYForTest(atmo_boundary_y + 1.0))
	var expected_atmo := clampf(
		(tile_y - (65.0 + 10.0 * float(events.BackgroundLightningAtmoNumForTest()))) /
			(global_surface_row / 5.0), 0.0, 1.0)
	assert_float(float(ambient.LastAtmoForTest)).is_equal_approx(expected_atmo, 0.002)
	player.global_position = terrain.to_global(Vector3(player_local.x, sky_ceiling - 5.0, player_local.z))
	ambient.ResetStateForTest()
	ambient.TickForTest(0.0)
	assert_float(float(ambient.LastAtmoForTest)).is_zero()
	player.global_position = terrain.to_global(player_local)
	await Helper.dispose_world(self, world)
