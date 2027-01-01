extends GdUnitTestSuite

# Vanilla 1.4.6.2 weather state machine parity:
# - Main.StartRain/StopRain/ChangeRain (rainTime 8h..24h + bonuses, maxRaining ranges,
#   cloudAlpha +/-0.0005/tick easing and fade-out)
# - Main.UpdateTime natural rain chance (1/(86400*5.75), overcast 1/(86400*4.25),
#   statLifeMax>=120 gate, Slime Rain / Lantern Night block)
# - Main.UpdateWindyDayState hysteresis (0.34/0.4 wind, 0.4/0.5 rain, 7:30-16:30 window)
# - Main.UpdateWeather wind target simulation and <120 max life ±0.35 clamp
# - SceneState blizzard loops (cloudAlpha*2 weighted strong vs inside-building volume)
# - Main.DrawInfoAccs Weather Radio text levels, wind mph suffix, sandstorm suffix
# - DayCycle cloudAlpha sky/celestial darkening
# - ClientWeatherSnapshot weather fields application

const Helper = preload("res://tests/gdunit/world_test_helper.gd")


const WEATHER_PATH := "user://Worlds/Test/world_weather.json"


func _tr(key: String) -> String:
	return str(TranslationServer.translate(key))


func _spawn_world() -> Array:
	var state_path := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_path):
		DirAccess.remove_absolute(state_path)
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	world.WorldEvents.SandstormSeverityRollOverrideForTest = 1.0
	var player: CharacterBody3D = world.get_node("Player")
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.DayCycleNode.CurrentDepth = 0
	world.WorldEvents.AutoWeatherEnabled = false
	world.WorldEvents.SetRain(false)
	world.WorldEvents.SetWindForTest(0.0, 0.0)
	world.WorldEvents.StopSandstorm()
	world.WorldEvents.SetCloudBackgroundForTest(0.0, 0.0)
	world.WorldEvents.SetNumCloudsForTest(0, 0)
	world.WorldEvents.RainDurationOverrideForTest = -1
	world.WorldEvents.RainNaturalStartRollForTest = -1.0
	world.WorldEvents.RainChangeRollForTest = -1.0
	world.WorldEvents.RainStrengthOverrideForTest = -1.0
	world.WorldEvents.SandstormSeverityRollOverrideForTest = 1.0
	world.WorldEvents.RainAnyDangerOverrideForTest = -1
	world.WorldEvents.RainViewportWidthOverrideForTest = -1.0
	world.WorldEvents.DeerclopsSnowOverrideForTest = -1
	world.WorldEvents.SnowTileBlockingOverrideForTest = -1
	world.WorldEvents.SnowTileCountOverrideForTest = -1
	world.WorldEvents.SandstormDesertTileCountOverrideForTest = -1
	world.WorldEvents.SandstormTileBlockingOverrideForTest = -1
	world.WorldEvents.WaterStyleFountainOverrideForTest = -1
	world.WorldEvents.GfxQualityOverrideForTest = 1.0
	world.WorldEvents.SetAutoGfxQualityForTest(1.0, 0.01)
	world.WorldEvents.ClearForestTreeBackgroundOverridesForTest()
	world.WorldEvents.SetBackgroundStyleForTest(0, 0.0)
	world.WorldEvents.SetSandstormPaletteCountsForTest(0, 0, 0, 0)
	world.WorldEvents.SetSandstormZoneForTest(false)
	await get_tree().process_frame
	await get_tree().process_frame
	return [world, player]


func test_rain_state_machine_cloud_alpha_and_strength_ranges() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	assert_bool(bool(events.IsRaining)).is_false()
	assert_bool(bool(events.IsItRaining)).is_false()
	assert_float(float(events.MaxRaining)).is_equal(0.0)
	assert_float(float(events.CloudAlpha)).is_equal(0.0)
	assert_float(float(events.RainTime)).is_equal(0.0)

	# Vanilla StartRain: rainTime 8h..24h with geometric bonuses * 1.0..1.5.
	events.StartRain(false, 0.8)
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.8, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal(0.0)
	assert_bool(bool(events.IsItRaining)).override_failure_message(
		"cloudAlpha must fade in from 0 on non-instant StartRain").is_false()
	assert_bool(bool(cycle.RainActive)).is_false()
	var rain_time := float(events.RainTime)
	assert_bool(rain_time >= 28800.0 and rain_time <= 210000.0).override_failure_message(
		"rainTime should be vanilla 28800..~210000 ticks, got %.0f" % rain_time).is_true()

	# cloudAlpha eases +0.0005/tick toward maxRaining (60 ticks = 0.03).
	events.AdvanceWeatherAtmosphere(1.0)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.03, 0.0002)
	assert_bool(bool(events.IsItRaining)).is_true()
	assert_bool(bool(cycle.RainActive)).is_true()
	events.AdvanceWeatherAtmosphere(30.0)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.8, 0.0005)

	# StopRain: raining/maxRaining clear immediately, cloudAlpha fades -0.0005/tick.
	events.StopRain()
	assert_bool(bool(events.IsRaining)).is_false()
	assert_float(float(events.MaxRaining)).is_equal(0.0)
	assert_float(float(events.RainTime)).is_equal(0.0)
	assert_bool(bool(events.IsItRaining)).is_true()
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.8, 0.0005)
	events.AdvanceWeatherAtmosphere(2.0)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.74, 0.0005)
	events.AdvanceWeatherAtmosphere(40.0)
	assert_float(float(events.CloudAlpha)).is_equal(0.0)
	assert_bool(bool(events.IsItRaining)).is_false()
	assert_bool(bool(cycle.RainActive)).is_false()

	# Vanilla ChangeRain strength ranges by cloud cover / overcast state.
	events.SetCloudBackgroundForTest(0.0, 0.0)
	for _i in range(25):
		events.ChangeRain(true)
		var v := float(events.MaxRaining)
		assert_bool(v >= 0.05 - 0.0001 and v <= 0.41).override_failure_message(
			"clear/cloudy ChangeRain should be 0.05..0.40, got %.3f" % v).is_true()
	events.SetNumCloudsForTest(120, 120)
	for _i in range(25):
		events.ChangeRain(true)
		var v := float(events.MaxRaining)
		assert_bool(v >= 0.10 - 0.0001 and v <= 0.71).override_failure_message(
			"numClouds>100 ChangeRain should be 0.10..0.70, got %.3f" % v).is_true()
	events.SetNumCloudsForTest(160, 160)
	for _i in range(25):
		events.ChangeRain(true)
		var v := float(events.MaxRaining)
		assert_bool(v >= 0.20 - 0.0001 and v <= 0.91).override_failure_message(
			"numClouds>150 ChangeRain should be 0.20..0.90, got %.3f" % v).is_true()
	events.SetNumCloudsForTest(50, 50)
	events.SetCloudBackgroundForTest(100.0, 0.0)
	for _i in range(25):
		events.ChangeRain(true)
		var v := float(events.MaxRaining)
		assert_bool(v >= 0.20 - 0.0001 and v <= 0.91).override_failure_message(
			"overcast cloudBGActive ChangeRain should be 0.20..0.90, got %.3f" % v).is_true()
	events.SetCloudBackgroundForTest(0.0, 0.0)

	# rainTime expiry and ChangeRain during rain.
	events.StopRain(true)
	events.RainDurationOverrideForTest = 60
	events.RainChangeRollForTest = 1.0
	events.StartRain(true, 0.5)
	assert_float(float(events.RainTime)).is_equal(60.0)
	events.AdvanceWeatherClock(0.5)
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.RainTime)).is_equal(30.0)
	events.AdvanceWeatherClock(0.6)
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"RainTime <= 0 must StopRain").is_false()
	assert_float(float(events.MaxRaining)).is_equal(0.0)
	events.RainDurationOverrideForTest = -1
	events.RainChangeRollForTest = -1.0
	events.AdvanceWeatherAtmosphere(20.0)
	assert_bool(bool(events.IsItRaining)).is_false()

	# Vanilla Main.UpdateWeather wind current target uses maxRaining (float), not
	# a boolean raining flag: target = windSpeedTarget * (1 + 5/9 * maxRaining).
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = 1
	events.SetWindForTest(0.0, 0.4)
	events.StartRain(false, 0.5)
	events.AdvanceWeatherAtmosphere(10.0)
	assert_float(float(events.CloudAlpha)).override_failure_message(
		"Non-instant StartRain should still be ramping cloudAlpha at 10s").is_equal_approx(0.3, 0.001)
	assert_float(float(events.WindSpeedCurrent)).override_failure_message(
		"Wind current target must use maxRaining 0.5, not 1.0").is_equal_approx(
			0.4 * (1.0 + 5.0 / 9.0 * 0.5), 0.001)
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = -1
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_rains_for_a_year_seed_flag_and_initial_weather() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	assert_bool(bool(world.RainsForAYearWorldActiveForTest)).is_false()
	# Vanilla secret world seed phrase "bring a towel" (case/punctuation ignored).
	for phrase in ["bring a towel", "Bring A Towel!", "bringatowel"]:
		var info := str(world.CreateAndReadRainsForAYearSeedFlagForTest("RainsProbe", str(phrase)))
		assert_bool(info.begins_with("1:")).override_failure_message(
			"Secret seed phrase '%s' must persist RainsForAYearWorld, got %s" % [str(phrase), info]).is_true()
	var normal_info := str(world.CreateAndReadRainsForAYearSeedFlagForTest("RainsProbeNormal", "12345"))
	assert_bool(normal_info.begins_with("0:")).override_failure_message(
		"Normal seed must not enable RainsForAYearWorld, got %s" % normal_info).is_true()

	# Host world identity carries the flag and matches only worlds with the same flag.
	world.SetRainsForAYearWorldForTest(true)
	var rains_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var parsed = JSON.parse_string(rains_json)
	assert_bool(parsed is Dictionary).is_true()
	if parsed is Dictionary:
		assert_bool(bool(parsed.get("RainsForAYearWorld", false))).override_failure_message(
			"Host world identity JSON must include RainsForAYearWorld=true").is_true()
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(rains_json))).override_failure_message(
		"Host identity with RainsForAYearWorld=true must match").is_true()
	world.SetRainsForAYearWorldForTest(false)
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(rains_json))).override_failure_message(
		"Non-rain-forever local world must reject host RainsForAYearWorld=true identity").is_false()
	var normal_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var normal_parsed = JSON.parse_string(normal_json)
	assert_bool(normal_parsed is Dictionary).is_true()
	if normal_parsed is Dictionary:
		assert_bool(bool(normal_parsed.get("RainsForAYearWorld", true))).is_false()
	var legacy_json := normal_json.replace(",\"RainsForAYearWorld\":false", "")
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(legacy_json))).override_failure_message(
		"Old identity payloads without RainsForAYearWorld must default to false").is_true()
	await Helper.dispose_world(self, world)

	# Loading a world whose .wld carries RainsForAYearWorld applies vanilla
	# WorldGen.SecretSeed.DoRainsForAYear during weather atmosphere bootstrap.
	var wld_abs := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	var state_abs := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_abs):
		DirAccess.remove_absolute(state_abs)
	var wld := FileAccess.open(wld_abs, FileAccess.WRITE)
	assert_object(wld).is_not_null()
	if wld != null:
		wld.store_string('{"WorldName":"Test","Seed":2111255746,"RainsForAYearWorld":true}')
		wld.close()
	var rain_world: Node = Helper.spawn_world(self)
	get_tree().current_scene = rain_world
	rain_world.get_node("SpawnManager/SpawnTimer").stop()
	assert_bool(bool(rain_world.RainsForAYearWorldActiveForTest)).override_failure_message(
		"RainsForAYearWorld in Test.wld must activate WorldPlan.RainsForAYearWorld").is_true()
	var rain_events = rain_world.WorldEvents
	rain_events.AutoWeatherEnabled = false
	assert_bool(bool(rain_events.IsRainingForever)).override_failure_message(
		"DoRainsForAYear must start with rainTime >= 5184000").is_true()
	assert_float(float(rain_events.RainTime)).is_greater(1892160000.0 - 600.0)
	assert_bool(bool(rain_events.IsRaining)).is_true()
	assert_int(int(rain_events.NumClouds)).is_equal(200)
	assert_float(float(rain_events.MaxRaining)).is_between(0.05, 0.91)
	assert_float(float(rain_events.CloudAlpha)).is_equal_approx(float(rain_events.MaxRaining), 0.0001)
	assert_bool(bool(rain_world.DayCycleNode.RainActive)).is_true()
	rain_events.StopRain(true)
	assert_bool(bool(rain_events.IsRaining)).override_failure_message(
		"StopRain must no-op after RainsForAYear bootstrap").is_true()
	rain_world.SetRainsForAYearWorldForTest(false)
	await Helper.dispose_world(self, rain_world)
	# Restore the standard Test.wld fixture and clear any state written during cleanup.
	wld = FileAccess.open(wld_abs, FileAccess.WRITE)
	if wld != null:
		wld.store_string('{"WorldName":"Test","Seed":2111255746}')
		wld.close()
	if FileAccess.file_exists(state_abs):
		DirAccess.remove_absolute(state_abs)


func test_raining_forever_vanilla_guards() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	assert_bool(bool(events.IsRainingForever)).is_false()
	# WorldGen.SecretSeed.DoRainsForAYear sets rainTime = 1892160000 (>= 5184000).
	events.ApplyNetworkWeatherSnapshot(true, 0.35, 0.35, 1892160000.0,
		0.0, 0.0, false, 0, 0.0, 0.0, 0.0, 0.0, 0, 654321)
	assert_bool(bool(events.IsRainingForever)).is_true()
	assert_float(float(events.RainTime)).is_equal(1892160000.0)
	var rain_time_before := float(events.RainTime)

	# Main.StopRain returns before clearing any field while IsRainingForever.
	events.StopRain()
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.RainTime)).is_equal(rain_time_before)
	assert_float(float(events.MaxRaining)).is_equal_approx(0.35, 0.0001)
	assert_int(int(events.CoinRain)).is_equal(654321)
	events.StopRain(true)
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.RainTime)).is_equal(rain_time_before)
	assert_float(float(events.MaxRaining)).is_equal_approx(0.35, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.35, 0.0001)
	assert_int(int(events.CoinRain)).is_equal(654321)

	# Main.StartRain does not overwrite rainTime while IsRainingForever, and
	# Main.ChangeRain floors maxRaining at 0.1 even with a lower explicit override.
	events.RainDurationOverrideForTest = 60
	events.StartRain(true, 0.02)
	assert_float(float(events.RainTime)).is_equal(rain_time_before)
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.1, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.1, 0.0001)
	events.RainDurationOverrideForTest = -1

	# Random ChangeRain ranges can roll as low as 0.05; IsRainingForever clamps to 0.1.
	events.SetNumCloudsForTest(0, 0)
	events.SetCloudBackgroundForTest(0.0, 0.0)
	for _i in range(30):
		events.ChangeRain(true)
		assert_bool(float(events.MaxRaining) >= 0.1 - 0.0001).override_failure_message(
			"IsRainingForever must floor ChangeRain maxRaining at 0.1, got %.4f" % float(events.MaxRaining)).is_true()
		assert_bool(float(events.MaxRaining) <= 0.41 + 0.0001).is_true()

	# Just below the vanilla threshold StopRain behaves normally again.
	events.ApplyNetworkWeatherSnapshot(true, 0.35, 0.35, 5183999.0,
		0.0, 0.0, false, 0, 0.0, 0.0, 0.0, 0.0, 0, 0)
	assert_bool(bool(events.IsRainingForever)).is_false()
	events.StopRain(true)
	assert_bool(bool(events.IsRaining)).is_false()
	assert_float(float(events.RainTime)).is_equal(0.0)
	assert_float(float(events.MaxRaining)).is_equal(0.0)
	assert_int(int(events.CoinRain)).is_equal(0)
	await Helper.dispose_world(self, world)


func test_rains_for_a_year_with_more_lightning_seed_branch() -> void:
	var wld_abs := ProjectSettings.globalize_path("user://Worlds/Test.wld")
	var state_abs := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	if FileAccess.file_exists(state_abs):
		DirAccess.remove_absolute(state_abs)
	var wld := FileAccess.open(wld_abs, FileAccess.WRITE)
	assert_object(wld).is_not_null()
	if wld != null:
		wld.store_string('{"WorldName":"Test","Seed":2111255746,"RainsForAYearWorld":true,"MoreLightningWorld":true}')
		wld.close()
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	world.get_node("SpawnManager/SpawnTimer").stop()
	assert_bool(bool(world.RainsForAYearWorldActiveForTest)).is_true()
	assert_bool(bool(world.MoreLightningWorldActiveForTest)).is_true()
	var events = world.WorldEvents
	events.AutoWeatherEnabled = false
	assert_bool(bool(events.IsRainingForever)).is_true()
	assert_bool(bool(events.IsRaining)).is_true()
	assert_int(int(events.NumClouds)).is_equal(200)
	assert_float(float(events.MaxRaining)).is_equal_approx(1.0, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.9, 0.0001)
	assert_float(float(events.WindSpeedTarget)).is_equal_approx(0.8 * signf(float(events.WindSpeedTarget)), 0.0001)
	world.SetMoreLightningWorldForTest(false)
	world.SetRainsForAYearWorldForTest(false)
	await Helper.dispose_world(self, world)
	wld = FileAccess.open(wld_abs, FileAccess.WRITE)
	if wld != null:
		wld.store_string('{"WorldName":"Test","Seed":2111255746}')
		wld.close()
	if FileAccess.file_exists(state_abs):
		DirAccess.remove_absolute(state_abs)


func test_secret_seed_lightning_flags_and_storm_lightning() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")

	# Secret seed phrases and persistence flags.
	for phrase in ["electric boogaloo", "Electric-Boogaloo!", "electricboogaloo"]:
		var info := str(world.CreateAndReadLightningSeedFlagsForTest("LightningProbe", str(phrase)))
		assert_bool(info.begins_with("10:")).override_failure_message(
			"Secret seed phrase '%s' must persist MoreLightningWorld, got %s" % [str(phrase), info]).is_true()
	for phrase in ["calm before the storm", "CalmBeforeTheStorm", "calm-before-the-storm!"]:
		var info := str(world.CreateAndReadLightningSeedFlagsForTest("LightningProbe", str(phrase)))
		assert_bool(info.begins_with("01:")).override_failure_message(
			"Secret seed phrase '%s' must persist NoLightningWorld, got %s" % [str(phrase), info]).is_true()
	assert_bool(str(world.CreateAndReadLightningSeedFlagsForTest("LightningProbeNormal", "12345")).begins_with("00:")).is_true()
	# Vanilla | combined secret seed phrases (all segments parsed; final numeric part seeds world).
	assert_bool(str(world.CreateAndReadLightningSeedFlagsForTest("LightningProbePipe", "electric boogaloo|calm before the storm|")).begins_with("11:")).is_true()
	assert_str(str(world.CreateAndReadLightningSeedFlagsForTest("LightningProbePipeNum", "electric boogaloo|777"))).is_equal("10:777")
	assert_bool(str(world.CreateAndReadRainsForAYearSeedFlagForTest("RainsPipeProbe", "bring a towel|electric boogaloo|")).begins_with("1:")).is_true()
	assert_bool(bool(world.MoreLightningWorldActiveForTest)).is_false()
	assert_bool(bool(world.NoLightningWorldActiveForTest)).is_false()

	# Multiplayer identity transport + legacy default.
	world.SetMoreLightningWorldForTest(true)
	var more_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var more_parsed = JSON.parse_string(more_json)
	assert_bool(more_parsed is Dictionary).is_true()
	if more_parsed is Dictionary:
		assert_bool(bool(more_parsed.get("MoreLightningWorld", false))).is_true()
		assert_bool(bool(more_parsed.get("NoLightningWorld", true))).is_false()
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(more_json))).is_true()
	world.SetMoreLightningWorldForTest(false)
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(more_json))).is_false()
	world.SetNoLightningWorldForTest(true)
	var no_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var no_parsed = JSON.parse_string(no_json)
	assert_bool(no_parsed is Dictionary).is_true()
	if no_parsed is Dictionary:
		assert_bool(bool(no_parsed.get("NoLightningWorld", false))).is_true()
		assert_bool(bool(no_parsed.get("MoreLightningWorld", true))).is_false()
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(no_json))).is_true()
	world.SetNoLightningWorldForTest(false)
	var normal_json := str(world.Network.BuildWorldIdentityJsonForTest())
	var normal_parsed = JSON.parse_string(normal_json)
	assert_bool(normal_parsed is Dictionary).is_true()
	var legacy_json := normal_json.replace('"MoreLightningWorld":false,', "").replace(',"NoLightningWorld":false', "")
	assert_bool(not legacy_json.contains("MoreLightningWorld") and not legacy_json.contains("NoLightningWorld")).is_true()
	assert_bool(bool(world.Network.WorldIdentityMatchesForTest(legacy_json))).is_true()

	# Vanilla TileID sets (leaves + AttractsStormLightning) and roof/attractor helpers.
	assert_bool(events.IsStormLightningAttractorTileIdForTest(6)).is_true()
	assert_bool(events.IsStormLightningAttractorTileIdForTest(5)).is_true()
	assert_bool(events.IsStormLightningAttractorTileIdForTest(323)).is_true()
	assert_bool(events.IsStormLightningAttractorTileIdForTest(753)).is_true()
	assert_bool(events.IsStormLightningAttractorTileIdForTest(1)).is_false()
	assert_bool(events.IsStormLightningAttractorTileIdForTest(30)).is_false()
	assert_bool(events.IsStormLightningAttractorTileIdForTest(0)).is_false()

	var base := Vector3i((terrain.to_local(player.global_position)).floor())
	var target := base + Vector3i(30, 25, 0)
	events.StormLightningHasForcedTargetCellForTest = true
	events.StormLightningForcedTargetCellForTest = target
	events.StormLightningSeedOverrideForTest = 777
	events.StormLightningZoneRainOverrideForTest = 1
	events.StormLightningZoneSnowOverrideForTest = 0
	events.StormLightningAfkCounterOverrideForTest = 0
	events.StormLightningSleepingOverrideForTest = 0
	events.StormLightningFishingPoleOverrideForTest = 0
	events.StormLightningAnyDangerOverrideForTest = 0
	events.ClearStormLightningForTest()

	# Thunderstorm gating + deterministic forced spawn.
	events.StopRain(true)
	events.SetWindForTest(0.5, 0.5)
	events.StartRain(true, 0.5)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	assert_bool(events.TrySpawnStormLightningForTest()).is_true()
	assert_int(int(events.StormLightningStrikeCount)).is_equal(1)
	assert_int(int(events.ActiveStormLightningCount)).is_equal(1)
	assert_int(events.LastStormLightningCell.x).is_equal(target.x)
	assert_int(events.LastStormLightningCell.y).is_equal(target.y)
	assert_int(events.LastStormLightningCell.z).is_equal(target.z)
	assert_int(int(events.LastStormLightningPathPointCount)).is_greater(2)
	assert_bool(float(events.LastStormLightningPathStart.y) > float(events.LastStormLightningPathEnd.y)).is_true()
	assert_bool(events.LastStormLightningPathStart.distance_to(events.LastStormLightningPathEnd) > 10.0).is_true()
	# Existing strike within 800 px blocks further strikes for this player.
	assert_bool(events.TrySpawnStormLightningForTest()).is_false()
	assert_int(int(events.StormLightningStrikeCount)).is_equal(1)
	# AI_203 lifetime 240 ticks = 4s.
	events.AdvanceStormLightningStrikesForTest(4.1)
	assert_int(int(events.ActiveStormLightningCount)).is_equal(0)
	assert_bool(bool(events.LastStormLightningExpired)).is_true()
	assert_bool(events.TrySpawnStormLightningForTest()).is_true()
	assert_int(int(events.StormLightningStrikeCount)).is_equal(2)

	# Normal world: non-thunderstorm rain never spawns; moreLightning allows and
	# speeds it up; noLightning blocks even storms; both together behave like normal.
	events.ClearStormLightningForTest()
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	events.StartRain(true, 0.2)
	assert_bool(bool(events.IsThunderstorm)).is_false()
	assert_bool(events.TrySpawnStormLightningForTest()).is_false()
	world.SetMoreLightningWorldForTest(true)
	assert_int(int(events.StormLightningDenominatorForTest(false, false, false))).is_equal(375)
	assert_bool(events.TrySpawnStormLightningForTest()).is_true()
	world.SetMoreLightningWorldForTest(false)
	world.SetNoLightningWorldForTest(true)
	events.StopRain(true)
	events.SetWindForTest(0.5, 0.5)
	events.StartRain(true, 0.5)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	events.AdvanceStormLightningStrikesForTest(4.1)
	assert_bool(events.TrySpawnStormLightningForTest()).is_false()
	world.SetNoLightningWorldForTest(false)
	world.SetMoreLightningWorldForTest(true)
	world.SetNoLightningWorldForTest(true)
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	events.StartRain(true, 0.2)
	assert_bool(events.TrySpawnStormLightningForTest()).is_false()
	events.StopRain(true)
	events.SetWindForTest(0.5, 0.5)
	events.StartRain(true, 0.5)
	assert_bool(events.TrySpawnStormLightningForTest()).is_true()
	world.SetMoreLightningWorldForTest(false)
	world.SetNoLightningWorldForTest(false)

	# ZoneSnow / AFK gates and denominator multipliers (fishing pole/sleep/danger).
	events.ClearStormLightningForTest()
	events.StormLightningZoneSnowOverrideForTest = 1
	assert_bool(events.TrySpawnStormLightningForTest()).is_false()
	events.StormLightningZoneSnowOverrideForTest = 0
	events.StormLightningAfkCounterOverrideForTest = 10800
	assert_bool(events.TrySpawnStormLightningForTest()).is_false()
	events.StormLightningAfkCounterOverrideForTest = 0
	assert_int(int(events.StormLightningDenominatorForTest(false, false, false))).is_equal(150)
	assert_int(int(events.StormLightningDenominatorForTest(true, false, false))).is_equal(225)
	assert_int(int(events.StormLightningDenominatorForTest(false, true, false))).is_equal(300)
	assert_int(int(events.StormLightningDenominatorForTest(false, false, true))).is_equal(300)
	assert_int(int(events.StormLightningDenominatorForTest(true, true, true))).is_equal(900)

	# Roof safespot and deterministic lightning path collision.
	assert_bool(events.IsStormLightningSafeFromRainAtCellForTest(target.x, target.y, target.z)).is_false()
	var open_probe := str(events.ProbeStormLightningBoltForTest(12345, target.x, target.y, target.z))
	assert_bool(open_probe.begins_with("0:")).override_failure_message(
		"Open-sky storm bolt must not collide with terrain, got %s" % open_probe).is_true()
	# Vanilla IsSafeFromRain plots opposite Rain.GetRainFallVelocity(), so wind shifts cover.
	events.SetWindForTest(0.5, 0.5)
	for dx in range(-12, -7):
		world.SetVoxelForTest(target + Vector3i(dx, 16, 0), "Stone")
	assert_bool(events.IsStormLightningSafeFromRainAtCellForTest(target.x, target.y, target.z)).is_true()
	events.SetWindForTest(0.0, 0.0)
	assert_bool(events.IsStormLightningSafeFromRainAtCellForTest(target.x, target.y, target.z)).is_false()
	for dx in range(-40, 41):
		world.SetVoxelForTest(target + Vector3i(dx, 15, 0), "Stone")
	assert_bool(events.IsStormLightningSafeFromRainAtCellForTest(target.x, target.y, target.z)).is_true()
	var roof_probe := str(events.ProbeStormLightningBoltForTest(12345, target.x, target.y, target.z))
	assert_bool(roof_probe.begins_with("1:")).override_failure_message(
		"Storm bolt must collide with a solid roof, got %s" % roof_probe).is_true()

	# Cleanup hooks and weather state.
	events.ClearStormLightningForTest()
	events.StormLightningHasForcedTargetCellForTest = false
	events.StormLightningSeedOverrideForTest = -1
	events.StormLightningZoneRainOverrideForTest = -1
	events.StormLightningZoneSnowOverrideForTest = -1
	events.StormLightningAfkCounterOverrideForTest = -1
	events.StormLightningSleepingOverrideForTest = -1
	events.StormLightningFishingPoleOverrideForTest = -1
	events.StormLightningAnyDangerOverrideForTest = -1
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_storm_lightning_ai203_homing_damage_color_and_green_heal() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.ResetDamageInvincibilityForTest()
	world.SetMoreLightningWorldForTest(false)
	world.SetNoLightningWorldForTest(false)
	events.StormLightningSeedOverrideForTest = 12345
	events.ClearStormLightningForTest()

	# Vanilla Projectile.GetLightningColor(1091) and GameDifficultyData curves.
	var cyan: Color = events.StormLightningColorForTest
	assert_float(cyan.r).is_equal_approx(80.0 / 255.0, 0.002)
	assert_float(cyan.g).is_equal_approx(220.0 / 255.0, 0.002)
	assert_float(cyan.b).is_equal_approx(220.0 / 255.0, 0.002)
	assert_float(events.StormLightningPlayerDamageScalingForTest("Journey")).is_equal_approx(0.04, 0.0001)
	assert_float(events.StormLightningPlayerDamageScalingForTest("Classic")).is_equal_approx(0.08, 0.0001)
	assert_float(events.StormLightningPlayerDamageScalingForTest("Expert")).is_equal_approx(0.16, 0.0001)
	assert_float(events.StormLightningPlayerDamageScalingForTest("Master")).is_equal_approx(0.24, 0.0001)
	assert_float(events.StormLightningPlayerDamageScalingForTest("Legendary")).is_equal_approx(0.4, 0.0001)
	assert_int(events.StormLightningPlayerTargetRadiusForTest("Classic")).is_equal(14)
	assert_int(events.StormLightningPlayerTargetRadiusForTest("Legendary")).is_equal(32)
	assert_int(events.StormLightningPlayerTargetDelayForTest("Classic")).is_equal(5)
	assert_int(events.StormLightningPlayerTargetDelayForTest("Legendary")).is_equal(0)

	var base := Vector3i((terrain.to_local(player.global_position)).floor())
	var hp_start := int(player.Health)
	# Classic: 500 * 0.08 * 2 = 80 raw lightning damage (variance override 0).
	assert_bool(events.SpawnStormLightningStrikeAtForTest(base.x, base.y, base.z)).is_true()
	assert_float(float(events.LastStormLightningLightningColor.g)).is_equal_approx(220.0 / 255.0, 0.002)
	events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
	assert_int(int(events.LastStormLightningDamageToPlayer)).is_equal(80)
	assert_int(hp_start - int(player.Health)).is_equal(80)
	# Player target delay is 5 ticks (acquired on the 6th tick), then 600px too-far cap.
	events.AdvanceStormLightningStrikesForTest(5.0 / 60.0)
	assert_str(str(events.LastStormLightningTargetKind)).is_equal("Player")
	# Damage invincibility blocks repeats while active.
	events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
	assert_int(int(player.Health)).is_equal(hp_start - 80)

	# Master difficulty: 500 * 0.24 * 2 = 240 raw damage.
	player.ResetDamageInvincibilityForTest()
	world.SetWorldDifficulty("Master")
	events.ClearStormLightningForTest()
	assert_bool(events.SpawnStormLightningStrikeAtForTest(base.x, base.y, base.z)).is_true()
	events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
	assert_int(int(events.LastStormLightningDamageToPlayer)).is_equal(240)
	assert_int(hp_start - 80 - int(player.Health)).is_equal(240)
	world.SetWorldDifficulty("Classic")

	# Both moreLightning and noLightning: vanilla green lightning and heal-only mode.
	world.SetMoreLightningWorldForTest(true)
	world.SetNoLightningWorldForTest(true)
	var green: Color = events.StormLightningColorForTest
	assert_float(green.r).is_equal_approx(80.0 / 255.0, 0.002)
	assert_float(green.g).is_equal_approx(220.0 / 255.0, 0.002)
	assert_float(green.b).is_equal_approx(80.0 / 255.0, 0.002)
	player.ResetDamageInvincibilityForTest()
	player.Health = 90000
	events.ClearStormLightningForTest()
	assert_bool(events.SpawnStormLightningStrikeAtForTest(base.x, base.y, base.z)).is_true()
	assert_float(float(events.LastStormLightningLightningColor.g)).is_equal_approx(220.0 / 255.0, 0.002)
	assert_float(float(events.LastStormLightningLightningColor.b)).is_equal_approx(80.0 / 255.0, 0.002)
	events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
	assert_int(int(player.Health)).is_equal(90080)
	assert_int(int(events.LastStormLightningDamageToPlayer)).is_equal(0)
	assert_int(int(events.StormLightningHealEvents)).is_greater(0)
	world.SetMoreLightningWorldForTest(false)
	world.SetNoLightningWorldForTest(false)

	# AI_203 target acquisition and path damage against a hostile entity.
	var target := base + Vector3i(30, 25, 0)
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion("GreenSlime", terrain.to_global(
		Vector3(target.x + 0.5, target.y + 0.5, target.z + 0.5)))
	await get_tree().process_frame
	var slime: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			slime = node
			break
	assert_object(slime).is_not_null()
	if slime != null:
		if slime.has_node("Ai"):
			slime.get_node("Ai").set_physics_process(false)
		slime.set_physics_process(false)
		slime.Health.MaxHealth = 100000
		slime.Health.CurrentHealth = 100000
		events.ClearStormLightningForTest()
		assert_bool(events.SpawnStormLightningStrikeAtForTest(target.x, target.y, target.z)).is_true()
		events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
		assert_str(str(events.LastStormLightningTargetKind)).is_equal("Entity")
		assert_int(int(events.StormLightningDamageEvents)).is_greater(0)
		assert_bool(int(slime.Health.CurrentHealth) < 100000).is_true()
		assert_int(int(events.StormLightningNpcImmunityTicksForTest)).is_equal(10)
		assert_bool(bool(slime.Health.IsInvincible)).is_true()
		var hp_after_first := int(slime.Health.CurrentHealth)
		events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
		assert_int(int(slime.Health.CurrentHealth)).is_equal(hp_after_first)
		slime.queue_free()

	# Cleanup hooks, weather, entity and difficulty state.
	events.ClearStormLightningForTest()
	events.StormLightningSeedOverrideForTest = -1
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	world.SetWorldDifficulty("Classic")
	player.IncomingDamageVarianceRollOverrideForTest = -2147483648
	player.ResetDamageInvincibilityForTest()
	await Helper.dispose_world(self, world)


func test_storm_lightning_ai203_windup_lighting_leaves_and_network_visuals() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	world.SetMoreLightningWorldForTest(false)
	world.SetNoLightningWorldForTest(false)
	events.StormLightningSeedOverrideForTest = 12345
	events.StormLightningEffectRollOverrideForTest = -1
	events.ClearStormLightningForTest()

	var base := Vector3i((terrain.to_local(player.global_position)).floor())
	var target := base + Vector3i(30, 25, 0)
	assert_bool(events.SpawnStormLightningStrikeAtForTest(target.x, target.y, target.z)).is_true()
	# Tick 36 = (int)(240 * 0.15): NPCHit34 sound + 5 StormlightningWindup bursts.
	events.AdvanceStormLightningStrikesForTest(35.0 / 60.0)
	assert_int(int(events.StormLightningWindupSoundCount)).is_equal(0)
	events.StormLightningEffectRollOverrideForTest = 0.0
	events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
	events.StormLightningEffectRollOverrideForTest = -1
	assert_int(int(events.StormLightningWindupSoundCount)).is_equal(1)
	assert_float(float(events.LastStormLightningWindupVolumeScale)).is_between(0.4, 1.0)
	assert_int(int(events.StormLightningWindupParticlesSpawned)).is_greater_equal(10)
	assert_int(int(events.ActiveStormLightningWindupParticleCount)).is_greater(0)
	assert_int(int(events.StormLightningDust306Spawned)).is_greater_equal(5)
	assert_int(int(events.StormLightningDust226Spawned)).is_greater_equal(2)
	# Lighting.AddLight envelope: num9 <= 0.3 and light node tracks strike center.
	assert_int(int(events.StormLightningLightUpdates)).is_greater(0)
	assert_float(float(events.LastStormLightningLightEnergy)).is_greater(0.0)
	assert_bool(float(events.LastStormLightningLightEnergy) <= 0.3001).is_true()
	var lighting: Color = events.LastStormLightningLightingColor
	assert_float(lighting.r).is_greater(0.0)
	assert_bool(world.find_child("StormLightningLight_12345", true, false) != null).is_true()
	# Network visual snapshot round-trip + visual-only client does not deal damage.
	events.ClearStormLightningForTest()
	assert_bool(events.SpawnStormLightningStrikeAtForTest(target.x, target.y, target.z)).is_true()
	var snapshot: PackedByteArray = events.SerializeStormLightningVisuals()
	assert_bool(snapshot.size() > 8).is_true()
	events.ClearStormLightningForTest()
	events.ApplyStormLightningVisuals(snapshot)
	assert_int(int(events.ActiveStormLightningCount)).is_equal(1)
	assert_int(int(events.LastStormLightningSeed)).is_equal(12345)
	assert_int(int(events.LastStormLightningPathPointCount)).is_greater(2)
	var hp_before := int(player.Health)
	events.ClearStormLightningForTest()
	assert_bool(events.SpawnStormLightningStrikeAtForTest(base.x, base.y, base.z)).is_true()
	var player_snapshot: PackedByteArray = events.SerializeStormLightningVisuals()
	events.ClearStormLightningForTest()
	hp_before = int(player.Health)
	events.ApplyStormLightningVisuals(player_snapshot)
	events.AdvanceStormLightningStrikesForTest(10.0 / 60.0)
	assert_int(int(player.Health)).is_equal(hp_before)
	events.ApplyStormLightningVisuals(PackedByteArray())
	assert_int(int(events.ActiveStormLightningCount)).is_equal(0)

	# Leafy-tree-top storm strike spawns Projectile 400-402 leaf children.
	events.ClearStormLightningForTest()
	world.SetVoxelForTest(target, "Leaves")
	var top_probe := target + Vector3i(0, 0, 2)
	world.SetVoxelForTest(top_probe, "Leaves")
	world.SetVoxelForTest(top_probe + Vector3i(0, 1, 0), "Leaves")
	assert_bool(events.IsStormLightningLeafyTreeTopForTest(top_probe.x, top_probe.y + 1, top_probe.z)).is_true()
	assert_bool(events.IsStormLightningLeafyTreeTopForTest(top_probe.x, top_probe.y, top_probe.z)).is_false()
	assert_bool(events.IsStormLightningFoliageCellForTest(top_probe.x, top_probe.y, top_probe.z)).is_true()
	# First topmost evaluation lazily persists derived vanilla frame metadata.
	assert_bool(events.HasVoxelFrameForTest(top_probe.x, top_probe.y + 1, top_probe.z)).is_true()
	assert_int(events.VoxelFrameXForTest(top_probe.x, top_probe.y + 1, top_probe.z)).is_equal(22)
	assert_int(events.VoxelFrameYForTest(top_probe.x, top_probe.y + 1, top_probe.z)).is_equal(200)
	# Persisted vanilla leaf frameX 22 / frameY 198..242 overrides topmost fallback.
	events.SetVoxelFrameForTest(top_probe.x, top_probe.y, top_probe.z, 22, 200)
	assert_bool(events.IsStormLightningLeafyTreeTopForTest(top_probe.x, top_probe.y, top_probe.z)).is_true()
	events.SetVoxelFrameForTest(top_probe.x, top_probe.y + 1, top_probe.z, 22, 197)
	assert_bool(events.IsStormLightningLeafyTreeTopForTest(top_probe.x, top_probe.y + 1, top_probe.z)).is_false()
	events.SetVoxelFrameForTest(top_probe.x, top_probe.y + 1, top_probe.z, 22, 242)
	assert_bool(events.IsStormLightningLeafyTreeTopForTest(top_probe.x, top_probe.y + 1, top_probe.z)).is_true()
	# Sparse frame metadata persists directly in the chunk sidecar and reloads into store.
	var frames_path := str(events.SaveChunkFramesForTest(
		top_probe.x, top_probe.y, top_probe.z))
	assert_bool(FileAccess.file_exists(frames_path)).is_true()
	events.ClearAndLoadChunkFramesForTest(top_probe.x, top_probe.y, top_probe.z)
	assert_bool(events.HasVoxelFrameForTest(top_probe.x, top_probe.y, top_probe.z)).is_true()
	assert_int(events.VoxelFrameXForTest(top_probe.x, top_probe.y, top_probe.z)).is_equal(22)
	assert_int(events.VoxelFrameYForTest(top_probe.x, top_probe.y, top_probe.z)).is_equal(200)
	assert_float(events.StormLightningExplosionHalfSizePixelsForTest).is_equal_approx(32.0, 0.001)
	assert_float(events.StormLightningLiquidRangePixelsForTest).is_equal_approx(500.0, 0.001)
	assert_float(events.StormLightningHitInflatePixelsForTest).is_equal_approx(8.0, 0.001)
	# Explosion rect (64x64 px -> 32px half + body hitbox) maps to local XY pixels.
	assert_bool(events.SpawnStormLightningStrikeAtForTest(target.x, target.y, target.z)).is_true()
	var exp_center: Vector3 = terrain.to_global(Vector3(target.x + 0.5, target.y + 2.5, target.z + 0.5))
	var exp_outside: Vector3 = terrain.to_global(Vector3(target.x + 4.5, target.y + 0.5, target.z + 0.5))
	var exp_depth_in: Vector3 = terrain.to_global(Vector3(target.x + 0.5, target.y + 2.5, target.z + 2.5))
	var exp_depth_out: Vector3 = terrain.to_global(Vector3(target.x + 0.5, target.y + 2.5, target.z + 5.5))
	assert_bool(events.StormLightningTouchesWorldPointForTest(exp_center)).is_true()
	assert_bool(events.StormLightningTouchesWorldPointForTest(exp_outside)).is_false()
	assert_bool(events.StormLightningTouchesWorldPointForTest(exp_depth_in)).is_true()
	assert_bool(events.StormLightningTouchesWorldPointForTest(exp_depth_out)).is_false()
	events.ClearStormLightningForTest()
	assert_bool(events.SpawnStormLightningStrikeAtForTest(target.x, target.y, target.z)).is_true()
	events.AdvanceStormLightningStrikesForTest(1.0 / 60.0)
	assert_int(int(events.StormLightningLeafProjectilesSpawned)).is_greater_equal(2)
	assert_int(int(events.ActiveStormLightningLeafProjectileCount)).is_greater_equal(2)
	var leaves := get_tree().get_nodes_in_group("storm_lightning_leaf")
	assert_int(leaves.size()).is_greater_equal(2)
	if leaves.size() > 0:
		var leaf: Node = leaves[0]
		assert_int(int(leaf.Damage)).is_equal(10)
		assert_int(int(leaf.PierceRemaining)).is_equal(3)
		assert_float(float(leaf.LifeSeconds)).is_equal_approx(2.0, 0.001)
		assert_bool(str(leaf.SpriteName).begins_with("Projectile_40")).is_true()
	# Leaf Dust 6 trail + OnFire 3-6s on nearby hostile.
	events.set_process(false)
	world.SpawnManager.MaxSpawns = 50
	world.SpawnManager.SpawnMinion("GreenSlime", terrain.to_global(
		Vector3(target.x + 0.5, target.y + 0.5, target.z + 0.5)))
	await get_tree().process_frame
	var slime: Node = null
	for node in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(node) and str(node.TypeId) == "GreenSlime":
			slime = node
			break
	if slime != null:
		if slime.has_node("Ai"):
			slime.get_node("Ai").set_physics_process(false)
		slime.set_physics_process(false)
		slime.Health.MaxHealth = 100000
		slime.Health.CurrentHealth = 100000
	for _i in range(6):
		await get_tree().physics_frame
	var leaf_nodes := get_tree().get_nodes_in_group("storm_lightning_leaf")
	if slime != null and leaf_nodes.size() > 0 and is_instance_valid(leaf_nodes[0]):
		slime.global_position = leaf_nodes[0].global_position - Vector3.UP * 0.7
	await get_tree().physics_frame
	await get_tree().physics_frame
	var dust_trail := 0
	var onfire_hits := 0
	for leaf in get_tree().get_nodes_in_group("storm_lightning_leaf"):
		if is_instance_valid(leaf):
			dust_trail += int(leaf.Dust6TrailSpawned)
			onfire_hits += int(leaf.OnFireAppliedCount)
	assert_int(dust_trail).is_greater_equal(6)
	assert_int(onfire_hits).is_greater(0)
	if slime != null:
		assert_bool(bool(slime.HasDebuff("OnFire"))).is_true()
		slime.queue_free()
	events.ClearStormLightningForTest()
	events.set_process(true)

	# Remote player lightning RPC: host-authoritative hit applies on local client player.
	player.IncomingDamageVarianceRollOverrideForTest = 0
	player.ResetDamageInvincibilityForTest()
	var remote_hp := int(player.Health)
	world.Network.ClientStormLightningRemoteHit(80.0, Vector3.RIGHT, false)
	assert_int(remote_hp - int(player.Health)).is_equal(80)
	assert_int(int(world.Network.StormLightningRemoteHitsReceived)).is_equal(1)
	player.ResetDamageInvincibilityForTest()
	player.Health = 90000
	world.Network.ClientStormLightningRemoteHit(0.0, Vector3.ZERO, true)
	assert_int(int(player.Health)).is_equal(90080)
	assert_int(int(world.Network.StormLightningRemoteHitsReceived)).is_equal(2)
	events.ClearStormLightningForTest()
	assert_bool(events.SpawnStormLightningStrikeAtForTest(target.x, target.y, target.z)).is_true()
	var remote_pos: Vector3 = terrain.to_global(Vector3(target.x + 0.5, target.y + 0.5, target.z + 0.5))
	world.Network.RegisterRemoteAvatarPositionForTest(2, remote_pos)
	assert_int(int(world.Network.RemotePlayerCount)).is_greater_equal(1)
	assert_bool(world.Network.GetRemotePosition(2).distance_to(remote_pos) < 0.01).is_true()
	assert_bool(events.StormLightningTouchesWorldPointForTest(remote_pos)).is_true()
	events.ClearStormLightningForTest()
	# Real fluid voxels: 3D DDA liquid-chain probe hits water and misses dry line.
	world.FluidSystem.AddFluidBox("StormLiquidReg", 1,
		terrain.to_global(Vector3(base.x + 0.5, base.y + 12.5, base.z + 0.5)), Vector3(1, 1, 1))
	assert_bool(events.StormLightningLineHitsLiquid3DForTest(
		base.x, base.y, base.z, base.x, base.y + 12, base.z)).is_true()
	assert_bool(events.StormLightningLineHitsLiquid3DForTest(
		base.x + 30, base.y, base.z, base.x + 30, base.y + 12, base.z)).is_false()

	# Cleanup.
	events.StormLightningSeedOverrideForTest = -1
	events.StormLightningEffectRollOverrideForTest = -1
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	player.IncomingDamageVarianceRollOverrideForTest = -2147483648
	player.ResetDamageInvincibilityForTest()
	await Helper.dispose_world(self, world)


func test_scene_metrics_volume_mapping_and_thresholds() -> void:
	# Vanilla SceneMetrics.ZoneScanSize 169x124 is scanned exactly on the player's local Z slice.
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	var dims: Vector3i = events.SceneMetricsSampleDimensionsForTest
	var vanilla: Vector2i = events.VanillaZoneScanSizeForTest
	assert_int(dims.x).is_equal(169)
	assert_int(dims.y).is_equal(124)
	assert_int(dims.z).is_equal(3)
	assert_int(vanilla.x).is_equal(169)
	assert_int(vanilla.y).is_equal(124)
	# Vanilla AggregateTileCounts: DesertSandTileCount = max(0, SandTileCount -
	# OceanSandTileCount), where oceanDepths covers the outer beachDistance=380 edge
	# strips above GenVars.oceanLevel = (worldSurface + rockLayer)/2 + 40.
	# Map to the 3D ocean band: sand placed in an ocean-band column above the mapped
	# oceanLevel row counts as OceanSandTileCount and is subtracted from desert sand.
	var ocean_x := int(events.OceanBandStartXForTest) + 8
	var ocean_surface := int(events.SurfaceHeightAtColumnForTest(ocean_x, 0))
	var probe_y := ocean_surface + 14
	assert_bool(bool(events.IsOceanSandVoxelForTest(ocean_x, probe_y, 0))).override_failure_message(
		"Ocean-band sand above mapped oceanLevel must count as ocean depth").is_true()
	assert_bool(bool(events.IsOceanSandVoxelForTest(0, probe_y, 0))).override_failure_message(
		"Inland sand must not count as OceanSandTileCount").is_false()
	player.global_position = terrain.to_global(Vector3(ocean_x, probe_y, 0))
	for _i in range(60):
		await get_tree().physics_frame
	await get_tree().process_frame
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	var tool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE
	for dx in range(-3, 3):
		for dy in range(0, 6):
			tool.set_voxel(center + Vector3i(dx, dy, 0),
				int(world.GetBlockModel("Sand")))
	events.SetBlizzardForTest(false)
	var raw_sand := int(events.PlayerRawSandTileCount)
	var ocean_sand := int(events.PlayerOceanSandTileCount)
	var desert_sand := int(events.PlayerDesertSandTileCount)
	assert_int(ocean_sand).override_failure_message(
		"36 saltwater-band sand tiles must contribute to OceanSandTileCount").is_greater_equal(36)
	assert_int(ocean_sand).is_less_equal(raw_sand)
	assert_int(desert_sand).override_failure_message(
		"DesertSandTileCount must subtract OceanSandTileCount with clamp 0").is_equal(
			maxi(0, raw_sand - ocean_sand))
	assert_bool(bool(events.SceneZoneBeach)).override_failure_message(
		"Player above mapped oceanLevel inside ocean band must have ZoneBeach").is_true()
	# Vanilla AggregateTileCounts exact Jungle/Mushroom tile lists (60/61/62/74/225/226
	# and 70/71/72/528); Mud (59) is not a Jungle zone tile.
	var mix_base := center + Vector3i(30, 25, 0)
	var mix_cells := [mix_base, mix_base + Vector3i(1, 0, 0),
		mix_base + Vector3i(2, 0, 0), mix_base + Vector3i(3, 0, 0),
		mix_base + Vector3i(4, 0, 0), mix_base + Vector3i(5, 0, 0)]
	for mc in mix_cells:
		for dz in [-1, 0, 1]:
			tool.set_voxel(mc + Vector3i(0, 0, dz), 0)
	events.SetBlizzardForTest(false)
	var base_jungle := int(events.PlayerJungleTileCount)
	var base_mushroom := int(events.PlayerMushroomTileCount)
	tool.set_voxel(mix_cells[0], int(world.GetBlockModel("JungleGrass"))) # TileID 60
	tool.set_voxel(mix_cells[1], int(world.GetBlockModel("HiveBlock"))) # TileID 225
	tool.set_voxel(mix_cells[2], int(world.GetBlockModel("Mud"))) # TileID 59 (not jungle)
	tool.set_voxel(mix_cells[3], int(world.GetBlockModel("MushroomGrass"))) # TileID 70
	tool.set_voxel(mix_cells[4], int(world.GetBlockModel("GlowingMushroomBlock"))) # TileID 72
	tool.set_voxel(mix_cells[5], int(world.GetBlockModel("MushroomPlants"))) # TileID 71
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerJungleTileCount)).override_failure_message(
		"JungleTileCount must count TileID 60 and 225 but not Mud 59").is_equal(base_jungle + 2)
	assert_int(int(events.PlayerMushroomTileCount)).override_failure_message(
		"MushroomTileCount must count TileID 70/71/72").is_equal(base_mushroom + 3)
	# Vanilla ZoneBeach = oceanDepths(x,y): same ocean X band below oceanLevel is not beach.
	var deep_y := probe_y - 120
	assert_bool(bool(events.IsOceanSandVoxelForTest(ocean_x, deep_y, 0))).override_failure_message(
		"Deep ocean-band row below oceanLevel must not be oceanDepths").is_false()
	player.global_position = terrain.to_global(Vector3(ocean_x, deep_y, 0))
	for _i in range(60):
		await get_tree().physics_frame
	events.SetBlizzardForTest(false)
	assert_bool(bool(events.SceneZoneBeach)).override_failure_message(
		"Deep player below mapped oceanLevel must not have ZoneBeach").is_false()
	player.global_position = terrain.to_global(Vector3(ocean_x, probe_y, 0))
	for _i in range(30):
		await get_tree().physics_frame
	events.SetBlizzardForTest(false)
	# 3D slab nearest-slice sampling: center Z has priority, then -Z, then +Z.
	assert_int(int(events.ResolveNearestSliceModelForTest(3, 5, 7))).is_equal(3)
	assert_int(int(events.ResolveNearestSliceModelForTest(0, 5, 7))).is_equal(5)
	assert_int(int(events.ResolveNearestSliceModelForTest(0, 0, 7))).is_equal(7)
	var sampler_cell := center + Vector3i(10, 10, 0)
	for dz in [-1, 0, 1]:
		tool.set_voxel(sampler_cell + Vector3i(0, 0, dz), 0)
	events.SetBlizzardForTest(false)
	var baseline_snow := int(events.PlayerSnowTileCount)
	var snow_model := int(world.GetBlockModel("Snow"))
	var stone_model := int(world.GetBlockModel("Stone"))
	# Snow at +Z is sampled when center Z is air.
	tool.set_voxel(sampler_cell + Vector3i(0, 0, 1), snow_model)
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerSnowTileCount)).override_failure_message(
		"SceneMetrics 3D slab must sample adjacent +Z slice when center is air").is_equal(
			baseline_snow + 1)
	# -Z Stone is nearer than +Z Snow (center still air) -> Snow not counted.
	tool.set_voxel(sampler_cell + Vector3i(0, 0, -1), stone_model)
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerSnowTileCount)).override_failure_message(
		"SceneMetrics nearest-slice priority must prefer -Z over +Z").is_equal(
			baseline_snow)
	# Center Snow takes priority over both neighbors.
	tool.set_voxel(sampler_cell, snow_model)
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerSnowTileCount)).override_failure_message(
		"SceneMetrics nearest-slice priority must prefer center Z").is_equal(
			baseline_snow + 1)
	# Round 71: SceneMetrics liquid/shimmer + dungeon zone flags.
	events.ResetShimmerSceneStateForTest()
	events.ClearSceneMetricsTileCountsForTest()
	events.ClearSceneMetricsMixedTileCountsForTest()
	var shimmer_y := probe_y - 120
	var shimmer_local := Vector3(ocean_x, shimmer_y, 0)
	player.global_position = terrain.to_global(shimmer_local)
	for _i in range(30):
		await get_tree().physics_frame
	world.FluidSystem.AddFluidBox("R71Shimmer", 4, terrain.to_global(shimmer_local),
		Vector3(10.0, 2.0, 10.0))
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerShimmerTileCount)).override_failure_message(
		"3D shimmer fluid cells in the 169x124xZ scan box must count as ShimmerTileCount").is_greater_equal(300)
	assert_bool(bool(events.UndergroundForShimmering)).override_failure_message(
		"Shimmer player row must satisfy worldSurface+84 < row < maxTilesY-396").is_true()
	assert_bool(bool(events.SceneZoneShimmer)).override_failure_message(
		"ShimmerTileCount >= 300 underground outside dungeon must set ZoneShimmer").is_true()
	var shimmer_cell := Vector3i(terrain.to_local(player.global_position).floor())
	world.Walls.PlaceWall(shimmer_cell - Vector3i(1, 0, 0), Vector3i(1, 0, 0),
		"BlueBrickWallUnsafe")
	events.DungeonTileCountOverrideForTest = 250
	events.SetBlizzardForTest(false)
	assert_bool(bool(events.SceneZoneDungeon)).override_failure_message(
		"DungeonTileCount >= 250 below surface with dungeon wall must set ZoneDungeon").is_true()
	assert_bool(bool(events.SceneZoneShimmer)).override_failure_message(
		"ZoneDungeon must suppress ZoneShimmer").is_false()
	world.Walls.RemoveWall(shimmer_cell - Vector3i(1, 0, 0), Vector3i(1, 0, 0))
	events.DungeonTileCountOverrideForTest = -1
	events.SetBlizzardForTest(false)
	assert_bool(bool(events.SceneZoneShimmer)).is_true()
	# SceneState.UpdateShimmer exact easing/darken/brighten-delay and monolith state.
	events.ResetShimmerSceneStateForTest()
	events.ShimmerTileCountOverrideForTest = 300
	for _i in range(20):
		events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerAlpha)).override_failure_message(
		"20 ticks shimmerAlpha = 20*0.025 = 0.5").is_equal_approx(0.5, 0.001)
	assert_float(float(events.ShimmerDarken)).override_failure_message(
		"shimmerDarken starts only once shimmerAlpha >= 0.5").is_equal_approx(0.025, 0.001)
	assert_float(float(events.ShimmerBrightenDelayTicks)).is_equal_approx(4.0, 0.001)
	events.ShimmerTileCountOverrideForTest = 0
	events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerDarken)).is_equal_approx(0.0, 0.001)
	assert_float(float(events.ShimmerAlpha)).is_equal_approx(0.5, 0.001)
	for _i in range(2):
		events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerAlpha)).override_failure_message(
		"brightenDelay 4 ticks holds shimmerAlpha while darken decays").is_equal_approx(0.5, 0.001)
	events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerAlpha)).override_failure_message(
		"After darken==0 brightenDelay reaches 0, shimmerAlpha decays 0.05/tick").is_equal_approx(0.45, 0.001)
	events.ResetShimmerSceneStateForTest()
	events.ShimmerMonolithStateOverrideForTest = 1
	events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerAlpha)).override_failure_message(
		"Shader monolith state 1 enables shimmerAlpha").is_equal_approx(0.025, 0.001)
	events.SetShimmerAlphaForTest(0.0)
	events.ShimmerMonolithStateOverrideForTest = 2
	events.ShimmerTileCountOverrideForTest = 300
	events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerAlpha)).override_failure_message(
		"Shader monolith state 2 forces shimmer flag false even with ZoneShimmer").is_equal_approx(0.0, 0.001)
	events.ResetShimmerSceneStateForTest()
	# SceneMetrics.ActiveFountainColor all 10 vanilla fountain frames and scan bounds.
	player.global_position = terrain.to_global(Vector3(ocean_x, probe_y, 0))
	for _i in range(20):
		await get_tree().physics_frame
	var fountain_local: Vector3 = terrain.to_local(player.global_position)
	var fountain_pairs := [
		["PureWaterFountain", 0], ["DesertWaterFountain", 12],
		["JungleWaterFountain", 3], ["IcyWaterFountain", 5],
		["CorruptWaterFountain", 2], ["CrimsonWaterFountain", 10],
		["HallowedWaterFountain", 4], ["BloodWaterFountain", 9],
		["CavernFountain", 8], ["OasisFountain", 6],
	]
	for pair in fountain_pairs:
		var fixture = events.SpawnFountainForTest(str(pair[0]),
			fountain_local + Vector3(8.0, 0.0, 0.0), false)
		assert_object(fixture).override_failure_message(
			"Fountain fixture %s must spawn" % pair[0]).is_not_null()
		await get_tree().process_frame
		assert_int(events.FindActiveFountainColor()).override_failure_message(
			"%s must map to ActiveFountainColor %d" % [pair[0], pair[1]]).is_equal(int(pair[1]))
		assert_int(events.CalculateWaterStyle()).override_failure_message(
			"Active fountain must override CalculateWaterStyle to %d" % pair[1]).is_equal(int(pair[1]))
		fixture.queue_free()
		await get_tree().process_frame
	# Out-of-range fixture is not scanned; switched-off fountain has frameY < 72.
	var far_fixture = events.SpawnFountainForTest("DesertWaterFountain",
		fountain_local + Vector3(120.0, 0.0, 0.0), false)
	assert_object(far_fixture).is_not_null()
	await get_tree().process_frame
	assert_int(events.FindActiveFountainColor()).is_equal(-1)
	far_fixture.queue_free()
	await get_tree().process_frame
	var off_fixture = events.SpawnFountainForTest("JungleWaterFountain",
		fountain_local + Vector3(8.0, 0.0, 0.0), true)
	assert_object(off_fixture).is_not_null()
	await get_tree().process_frame
	assert_int(events.FindActiveFountainColor()).is_equal(-1)
	off_fixture.queue_free()
	await get_tree().process_frame
	# Multiple active fountains: vanilla x/y scan order makes the greatest X win.
	var left_fixture = events.SpawnFountainForTest("PureWaterFountain",
		fountain_local + Vector3(4.0, 0.0, 0.0), false)
	var right_fixture = events.SpawnFountainForTest("BloodWaterFountain",
		fountain_local + Vector3(16.0, 0.0, 0.0), false)
	assert_object(left_fixture).is_not_null()
	assert_object(right_fixture).is_not_null()
	await get_tree().process_frame
	assert_int(events.FindActiveFountainColor()).override_failure_message(
		"Last fountain in vanilla tile scan order (greatest local X) wins").is_equal(9)
	left_fixture.queue_free()
	right_fixture.queue_free()
	await get_tree().process_frame
	# Round 72: SceneMetrics monolith detection from real PlacedHouseItem fixtures.
	var near_monolith := fountain_local + Vector3(-8.0, 0.0, 0.0)
	var shim_fixture = events.SpawnMonolithForTest("ShimmerMonolith", near_monolith, false)
	assert_object(shim_fixture).is_not_null()
	await get_tree().process_frame
	events.SetBlizzardForTest(false)
	assert_int(events.EffectiveShimmerMonolithState).override_failure_message(
		"Inactive ShimmerMonolith fixture must report state 0").is_equal(0)
	assert_bool(shim_fixture.is_in_group("switchable_furniture")).override_failure_message(
		"Generic monolith fixtures must join switchable_furniture for interaction/wiring").is_true()
	shim_fixture.ToggleFixture()
	events.SetBlizzardForTest(false)
	assert_int(events.EffectiveShimmerMonolithState).override_failure_message(
		"Toggling ShimmerMonolith via ToggleFixture must report state 1").is_equal(1)
	assert_bool(bool(shim_fixture.MonolithActive)).is_true()
	assert_bool(bool(shim_fixture.LightOff)).is_false()
	# UpdateShimmer consumes real active ShimmerMonolith state (state 1 enables).
	events.ResetShimmerSceneStateForTest()
	events.AdvanceShimmerAlphaForTest(1.0 / 60.0)
	assert_float(float(events.ShimmerAlpha)).override_failure_message(
		"Active ShimmerMonolith must enable ShimmerAlpha +0.025/tick").is_equal_approx(0.025, 0.001)
	shim_fixture.ToggleFixture()
	events.SetBlizzardForTest(false)
	assert_int(events.EffectiveShimmerMonolithState).is_equal(0)
	assert_bool(bool(shim_fixture.LightOff)).is_true()
	# Fixture authoritative state path (network/persistence uses LightOff=inactive).
	shim_fixture.ApplyFixtureState(false, false)
	events.SetBlizzardForTest(false)
	assert_bool(bool(shim_fixture.MonolithActive)).is_true()
	assert_bool(bool(shim_fixture.LightOff)).is_false()
	assert_int(events.EffectiveShimmerMonolithState).is_equal(1)
	shim_fixture.ApplyFixtureState(true, false)
	events.SetBlizzardForTest(false)
	assert_bool(bool(shim_fixture.MonolithActive)).is_false()
	assert_int(events.EffectiveShimmerMonolithState).is_equal(0)
	shim_fixture.queue_free()
	await get_tree().process_frame
	var far_shimmer = events.SpawnMonolithForTest("ShimmerMonolith",
		fountain_local + Vector3(120.0, 0.0, 0.0), true)
	assert_object(far_shimmer).is_not_null()
	await get_tree().process_frame
	events.SetBlizzardForTest(false)
	assert_int(events.EffectiveShimmerMonolithState).override_failure_message(
		"Out-of-scan monolith must not affect SceneMetrics").is_equal(0)
	far_shimmer.queue_free()
	await get_tree().process_frame
	for pair in [["VortexMonolith", 0], ["NebulaMonolith", 1],
			["StardustMonolith", 2], ["SolarMonolith", 3], ["VoidMonolith", 4]]:
		var monolith = events.SpawnMonolithForTest(str(pair[0]), near_monolith, true)
		assert_object(monolith).is_not_null()
		await get_tree().process_frame
		events.SetBlizzardForTest(false)
		assert_int(events.ActiveMonolithType).override_failure_message(
			"%s must set ActiveMonolithType %d" % [pair[0], pair[1]]).is_equal(int(pair[1]))
		monolith.queue_free()
		await get_tree().process_frame
		events.SetBlizzardForTest(false)
		assert_int(events.ActiveMonolithType).is_equal(-1)
	for monolith_id in ["BloodMoonMonolith", "CRTMonolith", "RetroMonolith",
			"NoirMonolith", "PartyMonolith"]:
		var mono = events.SpawnMonolithForTest(str(monolith_id), near_monolith, true)
		assert_object(mono).is_not_null()
		await get_tree().process_frame
		events.SetBlizzardForTest(false)
		match str(monolith_id):
			"BloodMoonMonolith":
				assert_bool(bool(events.BloodMoonMonolithActive)).is_true()
			"CRTMonolith":
				assert_bool(bool(events.CRTMonolithActive)).is_true()
			"RetroMonolith":
				assert_bool(bool(events.RetroMonolithActive)).is_true()
			"NoirMonolith":
				assert_bool(bool(events.NoirMonolithActive)).is_true()
			"PartyMonolith":
				assert_int(int(events.PartyMonolithCount)).is_equal(1)
		mono.queue_free()
		await get_tree().process_frame
		events.SetBlizzardForTest(false)
	# Round 73: SceneState monolith filter flags and WaterDistortion formula parity.
	# (Monolith loops above covered CRT/Retro/Noir/BloodMoon/Party flags; verify the
	# celestial ActiveMonolithType mapping drives the corresponding filters.)
	for pair in [["VortexMonolith", "SceneStateVortexMonolithFilterActive"],
			["NebulaMonolith", "SceneStateNebulaMonolithFilterActive"],
			["StardustMonolith", "SceneStateStardustMonolithFilterActive"],
			["SolarMonolith", "SceneStateSolarMonolithFilterActive"],
			["VoidMonolith", "SceneStateMoonLordMonolithFilterActive"]]:
		var filter_mono = events.SpawnMonolithForTest(str(pair[0]), near_monolith, true)
		assert_object(filter_mono).is_not_null()
		await get_tree().process_frame
		events.SetBlizzardForTest(false)
		assert_bool(bool(events.get(str(pair[1])))).override_failure_message(
			"%s must activate %s" % [pair[0], pair[1]]).is_true()
		filter_mono.queue_free()
		await get_tree().process_frame
		events.SetBlizzardForTest(false)
	# Round 74: vanilla CloseEnoughTo*Tower (WithinRangeOfNPC(517/422/507/493, 4000px))
	# suppresses celestial monolith filters; 4000px = 125 world units.
	var tower_mono = events.SpawnMonolithForTest("VortexMonolith", near_monolith, true)
	assert_object(tower_mono).is_not_null()
	await get_tree().process_frame
	events.SetBlizzardForTest(false)
	assert_bool(bool(events.SceneStateVortexMonolithFilterActive)).is_true()
	var pillar = world.SpawnManager.SpawnBossAt("SolarPillar",
		player.global_position + Vector3(10.0, 0.0, 0.0))
	assert_object(pillar).is_not_null()
	assert_bool(bool(events.CloseEnoughToSolarTower)).override_failure_message(
		"SolarPillar within 4000px (125 world units) must set CloseEnoughToSolarTower").is_true()
	assert_bool(bool(events.CloseEnoughToVortexTower)).is_false()
	assert_bool(bool(events.SceneStateVortexMonolithFilterActive)).override_failure_message(
		"Any close celestial tower must suppress celestial monolith filters").is_false()
	pillar.global_position = player.global_position + Vector3(200.0, 0.0, 0.0)
	assert_bool(bool(events.CloseEnoughToSolarTower)).override_failure_message(
		"SolarPillar beyond 4000px must not suppress monolith filters").is_false()
	assert_bool(bool(events.SceneStateVortexMonolithFilterActive)).is_true()
	pillar.queue_free()
	await get_tree().process_frame
	await get_tree().process_frame
	tower_mono.queue_free()
	await get_tree().process_frame
	events.SetBlizzardForTest(false)
	# WaterDistortion active gate = GameSettings.WaveQuality > 0 and vanilla intensity formula.
	var old_wave_quality := int(events.WaveQualityForTest)
	events.SetWaveQualityForTest(0)
	assert_bool(bool(events.SceneStateWaterDistortionActive)).is_false()
	events.SetWaveQualityForTest(3)
	assert_bool(bool(events.SceneStateWaterDistortionActive)).is_true()
	events.SetWaveQualityForTest(old_wave_quality)
	var wd_local: Vector3 = terrain.to_local(player.global_position)
	var wd_max_x := float(events.VanillaMaxTilesXForTest)
	var wd_max_y := float(events.VanillaMaxTilesYForTest)
	var wd_tile_x := float(events.VanillaTileXAtLocalXForTest(wd_local.x))
	var wd_row := float(events.WorldRowAtLocalYForTest(wd_local.y))
	var wd_surface := float(events.GlobalWorldSurfaceRowForTest) - 25.0
	var wd_rock := float(events.GlobalWorldRockRowForTest)
	events.SetWindForTest(0.6, 0.6)
	events.ChangeRain(false, 0.4)
	var wd_num := wd_max_x * 0.5 - absf(wd_tile_x - wd_max_x * 0.5)
	var wd_num2 := (1.0 + absf(float(events.WindSpeedCurrent)) * 1.25 +
		clampf(float(events.MaxRaining), 0.0, 1.0) * 1.25)
	wd_num2 += -(clampf((wd_num - 380.0) / 100.0, 0.0, 1.0) * 0.5 - 0.25)
	var wd_num6 := 1.0 - clampf(3.0 * ((wd_row - wd_surface) / maxf(1.0, wd_rock - wd_surface)), 0.0, 1.0)
	wd_num2 *= wd_num6
	wd_num2 += 0.9 - clampf((wd_max_y - wd_row - 200.0) / 300.0, 0.0, 1.0) * 0.9
	wd_num2 += (1.0 - wd_num6) * 0.75
	wd_num2 = clampf(wd_num2, 0.0, 2.5)
	assert_float(float(events.SceneStateWaterDistortionIntensity)).override_failure_message(
		"WaterDistortion intensity must follow SceneState.Update formula").is_equal_approx(wd_num2, 0.001)
	events.SetWindForTest(0.0, 0.0)
	events.StopRain(true)
	events.ResetShimmerSceneStateForTest()
	await Helper.dispose_world(self, world)


func test_natural_rain_vanilla_rolls_and_gates() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents

	# statLifeMax >= 120 gate (Main.UpdateTime flag2).
	player.HealthMax = 119
	events.RainNaturalStartRollForTest = 0.0
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"Players below 120 max life must not trigger natural rain").is_false()
	player.HealthMax = 100000

	# Roll hit starts rain with vanilla duration.
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsRaining)).is_true()
	var t := float(events.RainTime)
	assert_bool(t >= 28800.0 and t <= 210000.0).override_failure_message(
		"Natural StartRain duration out of vanilla range: %.0f" % t).is_true()

	# Roll miss does not start rain.
	events.StopRain(true)
	events.RainNaturalStartRollForTest = 0.999
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsRaining)).is_false()

	# Slime Rain and Lantern Night block natural rain start (Main.UpdateTime).
	events.RainNaturalStartRollForTest = 0.0
	events.StartSlimeRain()
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"Slime Rain must block natural rain").is_false()
	events.StopSlimeRain()
	events.AdvanceWeatherClock(20000.0)  # clear vanilla StopSlimeRain cooldown
	events.StopRain(true)
	events.NotifyFirstBossDefeat()
	assert_bool(bool(events.NextNightIsLanternNight)).is_true()
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"NextNightIsLanternNight must block natural rain").is_false()
	events.RestoreLanternNightState(false, 0)
	events.AdvanceWeatherClock(1.0)
	assert_bool(bool(events.IsRaining)).is_true()
	events.RainNaturalStartRollForTest = -1.0
	events.StopRain(true)
	await Helper.dispose_world(self, world)


func test_windy_day_and_thunderstorm_hysteresis() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# Windy Day thresholds 0.34/0.4 and daytime window 7:30..16:30 (450..990 min).
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.0, 0.39)
	assert_bool(bool(events.IsWindyDay)).override_failure_message(
		"Wind below 0.4 cannot turn Windy Day on").is_false()
	events.SetWindForTest(0.0, 0.40)
	assert_bool(bool(events.IsWindyDay)).is_true()
	events.SetWindForTest(0.0, 0.37)
	assert_bool(bool(events.IsWindyDay)).override_failure_message(
		"Windy Day stays on down to 0.34 (hysteresis)").is_true()
	events.SetWindForTest(0.0, 0.33)
	assert_bool(bool(events.IsWindyDay)).is_false()
	assert_bool(bool(events.WindyEnoughForKiteDrops)).is_false()
	events.SetWindForTest(0.0, 0.4)
	assert_bool(bool(events.WindyEnoughForKiteDrops)).is_true()

	# 7:30 AM = 450 min, 4:30 PM = 990 min.
	cycle.SetMinutes(449.0)
	events.SetWindForTest(0.0, 0.0)
	events.SetWindForTest(0.0, 0.8)
	assert_bool(bool(events.IsWindyDay)).override_failure_message(
		"Before 7:30 AM must not be Windy Day").is_false()
	cycle.SetMinutes(450.0)
	events.SetWindForTest(0.0, 0.8)
	assert_bool(bool(events.IsWindyDay)).is_true()
	cycle.SetMinutes(991.0)
	await get_tree().process_frame
	assert_bool(bool(events.IsWindyDay)).override_failure_message(
		"After 4:30 PM must not be Windy Day").is_false()
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.0, 0.0)

	# Thunderstorm: cloudAlpha >= 0.5 and |wind target| >= 0.4 to turn on,
	# stays on while cloudAlpha >= 0.4 and |wind target| >= 0.34 (Main.UpdateWindyDayState).
	events.SetWindForTest(0.0, 0.6)
	events.StartRain(true, 0.3)
	assert_bool(bool(events.IsThunderstorm)).is_false()
	events.StartRain(true, 0.45)
	assert_bool(bool(events.IsThunderstorm)).is_false()
	events.StartRain(true, 0.5)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	events.StartRain(true, 0.45)
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Storm hysteresis holds at cloudAlpha 0.45").is_true()
	events.StartRain(true, 0.35)
	assert_bool(bool(events.IsThunderstorm)).is_false()
	events.StartRain(true, 0.45)
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Storm cannot turn back on under cloudAlpha 0.5").is_false()
	events.StartRain(true, 0.5)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	events.SetWindForTest(0.0, 0.37)
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Storm wind hysteresis holds at 0.37").is_true()
	events.SetWindForTest(0.0, 0.33)
	assert_bool(bool(events.IsThunderstorm)).is_false()
	events.SetWindForTest(0.0, 0.39)
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Storm cannot turn on under 0.4 wind").is_false()
	events.SetWindForTest(0.0, 0.4)
	assert_bool(bool(events.IsThunderstorm)).is_true()

	# Vanilla Main.IsItStorming (_shouldUseStormMusic) does not depend on Blizzard;
	# physical storm lightning is gated separately by player.ZoneSnow.
	events.SetBlizzardForTest(true)
	assert_bool(bool(events.IsThunderstorm)).override_failure_message(
		"Blizzard must not clear vanilla IsItStorming").is_true()
	events.SetBlizzardForTest(false)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	events.SetRain(false)
	assert_bool(bool(events.IsThunderstorm)).is_false()
	await Helper.dispose_world(self, world)


func test_wind_target_simulation_and_max_life_clamp() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents

	# Vanilla flag clamp: no player with statLifeMax >= 120 caps target at ±0.35.
	player.HealthMax = 119
	var max_abs := 0.0
	for _i in range(40):
		events.SetWindCountersForTest(0.0, 0.0)
		events.AdvanceAutomaticWeatherForTest(0.05)
		max_abs = maxf(max_abs, absf(float(events.WindSpeedTarget)))
	assert_bool(max_abs <= 0.351).override_failure_message(
		"Sub-120 max life wind target must be capped at 0.35, got %.3f" % max_abs).is_true()

	# With a >=120 max life player, extreme wind can exceed 0.4 up to 0.8.
	player.HealthMax = 100000
	max_abs = 0.0
	for _i in range(80):
		events.SetWindCountersForTest(0.0, 0.0)
		events.AdvanceAutomaticWeatherForTest(0.05)
		max_abs = maxf(max_abs, absf(float(events.WindSpeedTarget)))
	assert_bool(max_abs > 0.4).override_failure_message(
		"Full-life player should allow vanilla >0.4 wind targets, got %.3f" % max_abs).is_true()
	assert_bool(max_abs <= 0.8001).is_true()
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_lightning_schedule_uses_vanilla_max_raining() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	events.set_process(false)
	events.StopRain(true)
	events.SetWindForTest(0.5, 0.5)
	events.StartRain(true, 0.5)
	# Vanilla Main.UpdateWeather lightning interval/chance uses Main.maxRaining.
	# ChangeRain updates maxRaining while cloudAlpha stays at 0.5 (still IsItStorming).
	events.ChangeRain(false, 0.9)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.9, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.5, 0.0001)
	assert_int(int(events.ComputeLightningMinRollForTest())).override_failure_message(
		"maxRaining>0.8/0.7/0.6 thresholds must reduce 600 to int(201), not cloudAlpha 600").is_equal(201)
	assert_int(int(events.ComputeLightningMaxRollForTest())).override_failure_message(
		"maxRaining>0.8/0.7/0.6 thresholds must reduce 1600 to int(1094), not cloudAlpha 1600").is_equal(1094)
	assert_int(int(events.ComputeLightningChanceDenominatorForTest(1000.0))).override_failure_message(
		"num5 *= (1-maxRaining+1)/2 * (1-windTarget+1)/2 = 1000*0.55*0.75 = 412").is_equal(412)

	# At maxRaining 0.5 the vanilla thresholds do not apply.
	events.ChangeRain(false, 0.5)
	assert_int(int(events.ComputeLightningMinRollForTest())).is_equal(600)
	assert_int(int(events.ComputeLightningMaxRollForTest())).is_equal(1600)
	assert_int(int(events.ComputeLightningChanceDenominatorForTest(1000.0))).is_equal(562)

	# Vanilla background lightning gate: TileCenter.Y < rockLayer && atmo == 1f.
	# 3D mapping: above rock layer depth and below the sky atmo==1 altitude.
	var player: CharacterBody3D = world.get_node("Player")
	var terrain = world.get_node("Terrarin")
	var saved_pos := player.global_position
	var local_pos: Vector3 = terrain.to_local(saved_pos)
	player.global_position = saved_pos
	assert_bool(events.CanScheduleBackgroundLightningForTest()).override_failure_message(
		"Surface player satisfies TileCenter.Y < rockLayer && atmo == 1").is_true()
	player.global_position = terrain.to_global(local_pos + Vector3(0.0, 50.0, 0.0))
	assert_bool(events.CanScheduleBackgroundLightningForTest()).is_true()
	player.global_position = terrain.to_global(local_pos + Vector3(0.0, 210.0, 0.0))
	assert_bool(events.CanScheduleBackgroundLightningForTest()).override_failure_message(
		"High sky has atmo < 1 and must not schedule background lightning").is_false()
	player.global_position = terrain.to_global(local_pos + Vector3(0.0, -100.0, 0.0))
	assert_bool(events.CanScheduleBackgroundLightningForTest()).override_failure_message(
		"Below rockLayer must not schedule background lightning").is_false()
	# Unified global worldSurface row (TerrainPass max surface row + 25):
	# vanilla atmo==1 threshold is 65 + 10*num + worldSurface/5 for rain and
	# background lightning alike.
	var atmo_num := float(events.BackgroundLightningAtmoNumForTest())
	assert_bool(atmo_num > 0.0).is_true()
	var sky_ceiling := int(events.SkyCeilingYForTest)
	var world_surface_row := float(events.GlobalWorldSurfaceRowForTest)
	var threshold_row := float(events.BackgroundLightningThresholdRowForTest())
	assert_float(threshold_row).is_equal_approx(
		65.0 + 10.0 * atmo_num + world_surface_row / 5.0, 0.001)
	var global_max_y := float(events.BackgroundLightningMaxLocalYForTest())
	assert_float(global_max_y).override_failure_message(
		"Global atmo max localY must inverse-map threshold row through vanilla maxTilesY").is_equal_approx(
			float(events.LocalYAtWorldRow(threshold_row)), 0.001)
	player.global_position = terrain.to_global(Vector3(local_pos.x, global_max_y - 1.0, local_pos.z))
	assert_bool(events.CanScheduleBackgroundLightningForTest()).is_true()
	player.global_position = terrain.to_global(Vector3(local_pos.x, global_max_y + 1.0, local_pos.z))
	assert_bool(events.CanScheduleBackgroundLightningForTest()).override_failure_message(
		"One block above global atmo max localY must reject background lightning").is_false()
	# Regression: columns with different local terrain heights share the same
	# global worldSurface threshold (no per-column surface-row drift).
	var base_x := int(floor(local_pos.x))
	var base_z := int(floor(local_pos.z))
	var surface0 := int(events.SurfaceHeightAtColumnForTest(base_x, base_z))
	var found_varied_column := false
	for dx in range(1, 120):
		var surface1 := int(events.SurfaceHeightAtColumnForTest(base_x + dx, base_z))
		if surface1 == surface0:
			continue
		player.global_position = terrain.to_global(
			Vector3(local_pos.x + dx, local_pos.y, local_pos.z))
		assert_float(float(events.BackgroundLightningMaxLocalYForTest())).override_failure_message(
			"Background lightning atmo threshold must not drift per terrain column").is_equal_approx(
			global_max_y, 0.0001)
		assert_float(float(events.ComputeRainAtmoAtLocalForTest(
			base_x + dx, base_z, local_pos.y))).is_equal_approx(
			float(events.ComputeRainAtmoAtLocalForTest(base_x, base_z, local_pos.y)), 0.0001)
		found_varied_column = true
		break
	assert_bool(found_varied_column).override_failure_message(
		"Expected terrain surface variation within 120 columns").is_true()
	player.global_position = saved_pos
	assert_bool(events.CanScheduleBackgroundLightningForTest()).is_true()
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_weather_radio_texts_wind_suffix_and_sandstorm() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var ui: Control = world.get_node("MainGameUI")
	var events = world.WorldEvents
	player.GiveItem("CopperWatch", 1)
	player.GiveItem("WeatherRadio", 1)
	events.SetWindForTest(0.0, 0.0)
	events.SetRain(false)
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.SetNumCloudsForTest(10, 10)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Clear"))

	events.SetNumCloudsForTest(30, 30)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.PartlyCloudy"))
	events.SetNumCloudsForTest(70, 70)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Cloudy"))
	events.SetNumCloudsForTest(101, 101)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.MostlyCloudy"))

	events.SetCloudBackgroundForTest(100.0, 0.5)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Overcast"))
	events.SetCloudBackgroundForTest(0.0, 0.0)

	events.StartRain(true, 0.1)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.LightRain"))
	events.StartRain(true, 0.5)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.Rain"))
	events.StartRain(true, 0.7)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(_tr("Main.GameUI.HeavyRain"))

	# Wind suffix: (int)(windSpeedCurrent * 50) mph W/E (below storm wind threshold).
	events.StopRain(true)
	events.SetNumCloudsForTest(10, 10)
	events.SetWindForTest(0.3, 0.3)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(
		_tr("Main.GameUI.Clear") + _tr("Main.GameUI.WestWind").replace("{0}", "15"))
	events.SetWindForTest(-0.5, -0.5)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(
		_tr("Main.GameUI.Clear") + _tr("Main.GameUI.EastWind").replace("{0}", "25"))

	# Storm text when thunderstorm active.
	events.SetWindForTest(0.6, 0.6)
	events.StartRain(true, 0.5)
	ui.RefreshInfoHudForTest()
	assert_str(ui.InfoRowText(1)).is_equal(
		_tr("Main.GameUI.Storm") + _tr("Main.GameUI.WestWind").replace("{0}", "30"))

	# Sandstorm appends " +" (alternating GameUI.Sandstorm text).
	events.StartSandstorm()
	ui.RefreshInfoHudForTest()
	var sand_text := str(ui.InfoRowText(1))
	assert_bool(sand_text.ends_with(" +")).override_failure_message(
		"Sandstorm must append ' +', got '%s'" % sand_text).is_true()
	assert_bool(sand_text == _tr("Main.GameUI.Sandstorm") + " +" or
		sand_text == _tr("Main.GameUI.Storm") + _tr("Main.GameUI.WestWind").replace("{0}", "30") + " +").is_true()
	events.StopSandstorm()
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_blizzard_audio_lightning_and_cloud_alpha_sky_darkening() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# DayCycle cloudAlpha sky darkening: 1 - cloudAlpha*0.9 at full cloud alpha.
	cycle.SetMinutes(600.0)
	events.SetRain(false)
	events.SetWindForTest(0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	var clear_top: Color = cycle.SkyTopColorForTest
	events.StartRain(true, 1.0)
	await get_tree().process_frame
	await get_tree().process_frame
	var storm_top: Color = cycle.SkyTopColorForTest
	var clear_lum := clear_top.r + clear_top.g + clear_top.b
	var storm_lum := storm_top.r + storm_top.g + storm_top.b
	assert_bool(storm_lum < clear_lum * 0.35).override_failure_message(
		"Full cloudAlpha must darken sky by ~0.1x: %.3f -> %.3f" % [clear_lum, storm_lum]).is_true()

	# Lightning flash/thunder + visually gated flash overlay.
	var before_thunder := int(events.ThunderSoundCueCount)
	var before_triggers := int(events.LightningTriggerCount)
	events.TriggerLightningForTest(true)
	assert_int(int(events.LightningTriggerCount)).is_equal(before_triggers + 1)
	# Instant thunder delay is 1 tick; allow enough frames for sub-1-tick headless dt.
	await get_tree().create_timer(0.1).timeout
	assert_float(float(events.LightningFlash)).is_greater(0.02)
	assert_int(int(events.ThunderSoundCueCount)).is_equal(before_thunder + 1)
	events.SetLightningFlashForTest(0.0, false)
	# ShimmerAlpha > 0 gates Main.NewLightning (FlashyEffectsWorld && !shimmerAlpha>0).
	events.SetShimmerAlphaForTest(1.0)
	var shimmer_triggers := int(events.LightningTriggerCount)
	events.TriggerLightningForTest(true)
	assert_int(int(events.LightningTriggerCount)).override_failure_message(
		"ShimmerAlpha > 0 must suppress NewLightning").is_equal(shimmer_triggers)
	assert_float(float(events.LightningFlash)).is_equal(0.0)
	events.SetShimmerAlphaForTest(0.0)
	events.TriggerLightningForTest(true)
	assert_int(int(events.LightningTriggerCount)).is_equal(shimmer_triggers + 1)
	events.SetLightningFlashForTest(0.0, false)

	# SceneState blizzard loops: weighted = cloudAlpha*2 * outsideWeatherEffectIntensity;
	# strong = weighted * volume * 0.5 (SoundID.WithVolume), inside = (1 - weighted) * volume.
	events.SetWindForTest(0.6, 0.6)
	events.StartRain(true, 0.25)
	cycle.CurrentDepth = 0
	events.SetBlizzardForTest(true)
	for _i in range(40):
		cycle.CurrentDepth = 0
		events.AdvanceBlizzardAudioForTest(1.0 / 60.0)
	assert_bool(bool(events.BlizzardSoundActive)).override_failure_message(
		"Blizzard loops should be active during snow rain").is_true()
	assert_float(float(events.BlizzardStrongVolume)).is_greater(0.01)
	assert_float(float(events.BlizzardInsideVolume)).is_greater(0.01)
	# Full cloudAlpha*2 == 1 -> strong only.
	events.StartRain(true, 0.5)
	cycle.CurrentDepth = 0
	events.AdvanceBlizzardAudioForTest(1.0 / 60.0)
	assert_float(float(events.BlizzardInsideVolume)).is_equal_approx(0.0, 0.0001)
	assert_float(float(events.BlizzardStrongVolume)).is_greater(0.01)
	# Cavern depth outside intensity 0 -> inside loop only.
	cycle.CurrentDepth = 2
	events.AdvanceBlizzardAudioForTest(1.0 / 60.0)
	assert_float(float(events.BlizzardStrongVolume)).override_failure_message(
		"Underground/cavern has outsideWeatherEffectIntensity 0 -> inside loop only").is_equal(0.0)
	assert_float(float(events.BlizzardInsideVolume)).is_greater(0.01)
	cycle.CurrentDepth = 0
	events.SetBlizzardForTest(false)
	events.SetRain(false)
	for _i in range(80):
		cycle.CurrentDepth = 0
		events.AdvanceBlizzardAudioForTest(1.0 / 60.0)
	assert_bool(bool(events.BlizzardSoundActive)).override_failure_message(
		"Blizzard loops should fade out to silence").is_false()

	# SceneMetrics.ZoneSandstorm: outside the desert zone Sandstorm emits no dust/tint;
	# forcing the desert zone enables the vanilla Dust 268 particles.
	events.SetWindForTest(0.7, 0.0)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	await get_tree().create_timer(0.25).timeout
	assert_bool(bool(events.SandstormZoneVisible)).is_false()
	assert_int(int(events.WeatherParticleCount)).override_failure_message(
		"Sandstorm dust must be zone-limited outside the desert").is_equal(0)
	events.SandstormDesertTileCountOverrideForTest = 1500
	events.SetSandstormZoneForTest(true)
	await get_tree().create_timer(0.15).timeout
	assert_int(int(events.WeatherParticleCount)).override_failure_message(
		"Sandstorm in the desert zone should emit Dust 268").is_greater(0)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.SandstormDesertTileCountOverrideForTest = -1
	await Helper.dispose_world(self, world)


func _settle_world(world: Node, player: CharacterBody3D) -> void:
	world.WorldEvents.SandstormSeverityRollOverrideForTest = 1.0
	var settled := await Helper.wait_for_player_floor(self, player)
	assert_bool(settled).override_failure_message("Timed out waiting for player settle.").is_true()
	world.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_tree().get_nodes_in_group("npc"):
		if is_instance_valid(npc):
			npc.set_physics_process(false)
	for enemy in get_tree().get_nodes_in_group("enemy"):
		if is_instance_valid(enemy):
			enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	world.DayCycleNode.TimeFrozen = true
	world.DayCycleNode.SetMinutes(600.0)
	world.WorldEvents.SandstormSeverityRollOverrideForTest = 1.0
	await get_tree().process_frame
	await get_tree().process_frame


func test_weather_state_persists_and_restores_vanilla_fields() -> void:
	var state_abs := ProjectSettings.globalize_path("user://Worlds/Test/world_state.json")
	var weather_abs := ProjectSettings.globalize_path(WEATHER_PATH)
	for p in [state_abs, weather_abs]:
		if FileAccess.file_exists(p):
			DirAccess.remove_absolute(p)

	# Boot 1: configure a distinctive weather state, then persist it.
	var world: Node = Helper.spawn_world(self)
	get_tree().current_scene = world
	var player: CharacterBody3D = world.get_node("Player")
	await _settle_world(world, player)
	var events = world.WorldEvents
	events.AutoWeatherEnabled = false
	events.SetWindForTest(0.6, 0.7)
	events.CoinRainLuckRollOverrideForTest = 0
	events.StartRain(true, 0.7)
	events.CoinRainLuckRollOverrideForTest = -1
	events.SetNumCloudsForTest(140, 140)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(1.0)
	events.SetCloudBackgroundForTest(100.0, 0.6)
	var saved_rain_time := float(events.RainTime)
	var saved_coin_rain := int(events.CoinRain)
	var saved_sand_time := int(events.SandstormTimeLeft)
	var saved_sand_sev := float(events.SandstormSeverity)
	var saved_sand_intended := float(events.SandstormIntendedSeverity)
	assert_int(saved_coin_rain).is_greater(0)
	events.SaveWeatherState()
	world.SaveAllState()
	assert_bool(FileAccess.file_exists(state_abs)).override_failure_message(
		"world_state.json was not written").is_true()
	assert_bool(FileAccess.file_exists(weather_abs)).override_failure_message(
		"weather must be embedded in world_state.json rather than writing world_weather.json").is_false()
	assert_int(int(events.WeatherSaveWriteCount)).is_greater(0)
	var parsed_state = JSON.parse_string(FileAccess.get_file_as_string(state_abs))
	assert_object(parsed_state).is_not_null()
	if parsed_state is Dictionary:
		var weather = parsed_state.get("Weather")
		assert_object(weather).override_failure_message(
			"world_state.json must contain embedded Weather state").is_not_null()
		if weather is Dictionary:
			assert_bool(bool(weather.get("Raining", false))).is_true()
			assert_float(float(weather.get("MaxRaining", 0.0))).is_equal_approx(0.7, 0.0001)
			assert_int(int(weather.get("RainTime", 0))).is_equal(int(round(saved_rain_time)))
			assert_int(int(weather.get("NumClouds", 0))).is_equal(140)
			assert_int(int(weather.get("CoinRain", 0))).is_equal(saved_coin_rain)
	await Helper.dispose_world(self, world)

	# Boot 2 without cleaning state: vanilla WorldFile weather fields restore.
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	await _settle_world(world, player)
	events = world.WorldEvents
	events.AutoWeatherEnabled = false
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"raining should persist").is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.7, 0.01)
	assert_float(float(events.CloudAlpha)).override_failure_message(
		"WorldFile.SetOngoingToTemps sets cloudAlpha = maxRaining on load").is_equal_approx(
			0.7, 0.15)
	assert_float(float(events.CloudAlpha)).is_equal_approx(float(events.MaxRaining), 0.001)
	assert_float(float(events.RainTime)).override_failure_message(
		"rainTime should restore (minus a few simulated frames): %.0f vs %.0f" % [
			float(events.RainTime), saved_rain_time]).is_greater(saved_rain_time - 600.0)
	assert_int(int(events.CoinRain)).override_failure_message(
		"coinRain should not exceed the persisted value after reload").is_less_equal(saved_coin_rain)
	assert_float(float(events.WindSpeedTarget)).is_equal_approx(0.7, 0.001)
	assert_float(float(events.WindSpeedCurrent)).is_greater(0.5)
	assert_int(int(events.NumClouds)).is_between(130, 150)
	assert_float(float(events.CloudBackgroundAlpha)).override_failure_message(
		"Saved cloudBGActive >= 1 restores cloudBGAlpha = 1").is_greater(0.8)
	assert_float(float(events.CloudBackgroundActiveTicks)).is_less(0.0)
	assert_bool(bool(events.SandstormHappening)).is_true()
	assert_int(int(events.SandstormTimeLeft)).is_greater(saved_sand_time - 600)
	assert_float(float(events.SandstormSeverity)).is_greater(0.0)
	assert_float(float(events.SandstormIntendedSeverity)).is_equal_approx(saved_sand_intended, 0.001)
	assert_int(int(events.WeatherSaveLoadCount)).is_greater(0)
	await Helper.dispose_world(self, world)

	# Fresh world (no world_state.json) ignores stale legacy weather file and uses vanilla defaults.
	var stale_legacy := FileAccess.open(weather_abs, FileAccess.WRITE)
	if stale_legacy != null:
		stale_legacy.store_string(JSON.stringify({
			"Raining": true, "RainTime": 20000, "MaxRaining": 0.7, "NumClouds": 140,
			"WindSpeedTarget": 0.5, "CloudBgActiveTicks": 0.0, "SandstormHappening": false,
			"SandstormTimeLeft": 0, "SandstormSeverity": 0.0, "SandstormIntendedSeverity": 0.0,
			"CoinRain": 4321, "SlimeRainActive": false, "SlimeRainTimeLeft": 0.0,
			"SlimeRainCooldown": 0.0,
		}))
		stale_legacy.close()
	assert_bool(FileAccess.file_exists(weather_abs)).is_true()
	if FileAccess.file_exists(state_abs):
		DirAccess.remove_absolute(state_abs)
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	await _settle_world(world, player)
	events = world.WorldEvents
	events.AutoWeatherEnabled = false
	assert_bool(bool(events.IsRaining)).is_false()
	assert_float(float(events.MaxRaining)).is_equal(0.0)
	assert_bool(bool(events.SandstormHappening)).is_false()
	assert_int(int(events.NumClouds)).is_between(10, 199)
	var initial_wind := absf(float(events.WindSpeedTarget))
	assert_bool(initial_wind > 0.0 and initial_wind <= 0.351).override_failure_message(
		"RandomizeWeather initial wind should be non-zero within +-0.35, got %.4f" % initial_wind).is_true()
	assert_bool(FileAccess.file_exists(weather_abs)).override_failure_message(
		"Fresh world should discard stale legacy world_weather.json").is_false()
	await Helper.dispose_world(self, world)
	for p in [state_abs, weather_abs]:
		if FileAccess.file_exists(p):
			DirAccess.remove_absolute(p)

	# Legacy save compatibility: world_state.json without Weather + world_weather.json
	# restores weather, then SaveAllState migrates it into world_state.json.
	var state_file := FileAccess.open(state_abs, FileAccess.WRITE)
	if state_file != null:
		state_file.store_string('{"IsHardmode":false}')
		state_file.close()
	var legacy_file := FileAccess.open(weather_abs, FileAccess.WRITE)
	if legacy_file != null:
		legacy_file.store_string(JSON.stringify({
			"Raining": true, "RainTime": 20000, "MaxRaining": 0.6, "NumClouds": 140,
			"WindSpeedTarget": 0.2, "CloudBgActiveTicks": 0.0, "SandstormHappening": false,
			"SandstormTimeLeft": 0, "SandstormSeverity": 0.0, "SandstormIntendedSeverity": 0.0,
			"CoinRain": 1000000, "SlimeRainActive": false, "SlimeRainTimeLeft": 0.0,
			"SlimeRainCooldown": 0.0,
		}))
		legacy_file.close()
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	await _settle_world(world, player)
	events = world.WorldEvents
	events.AutoWeatherEnabled = false
	assert_bool(bool(events.IsRaining)).override_failure_message(
		"Legacy world_weather.json must still restore raining").is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.6, 0.001)
	assert_int(int(events.CoinRain)).override_failure_message(
		"Legacy save must restore coinRain").is_greater(0)
	assert_int(int(events.CoinRain)).is_less_equal(1000000)
	assert_int(int(events.WeatherSaveLoadCount)).is_greater(0)
	world.SaveAllState()
	assert_bool(FileAccess.file_exists(weather_abs)).override_failure_message(
		"Legacy world_weather.json should be removed after embedded save").is_false()
	var migrated = JSON.parse_string(FileAccess.get_file_as_string(state_abs))
	assert_object(migrated).is_not_null()
	if migrated is Dictionary:
		assert_object(migrated.get("Weather")).override_failure_message(
			"Migrated world_state.json must include Weather").is_not_null()
	await Helper.dispose_world(self, world)

	# Next boot restores from embedded world_state.json without any legacy file.
	world = Helper.spawn_world(self)
	get_tree().current_scene = world
	player = world.get_node("Player")
	await _settle_world(world, player)
	events = world.WorldEvents
	events.AutoWeatherEnabled = false
	assert_bool(bool(events.IsRaining)).is_true()
	assert_int(int(events.CoinRain)).override_failure_message(
		"Embedded Weather must restore coinRain").is_greater(0)
	assert_int(int(events.CoinRain)).is_less_equal(1000000)
	assert_int(int(events.WeatherSaveLoadCount)).is_greater(0)
	await Helper.dispose_world(self, world)
	for p in [state_abs, weather_abs]:
		if FileAccess.file_exists(p):
			DirAccess.remove_absolute(p)


func test_network_weather_snapshot_applies_full_state() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	cycle.SetMinutes(600.0)
	events.ApplyNetworkWeatherSnapshot(
		true, 0.7, 0.6, 12345.0, 0.65, 0.7,
		true, 4321, 0.75, 1.1, 120.0, 0.8, 140, 5000)
	assert_int(int(events.CoinRain)).is_equal(5000)
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.7, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.6, 0.0001)
	assert_float(float(events.RainTime)).is_equal(12345.0)
	assert_bool(bool(events.IsItRaining)).is_true()
	assert_bool(bool(cycle.RainActive)).is_true()
	assert_float(float(events.WindSpeedCurrent)).is_equal_approx(0.65, 0.0001)
	assert_float(float(events.WindSpeedTarget)).is_equal_approx(0.7, 0.0001)
	assert_bool(bool(events.SandstormHappening)).is_true()
	assert_int(int(events.SandstormTimeLeft)).is_equal(4321)
	assert_float(float(events.SandstormSeverity)).is_equal_approx(0.75, 0.0001)
	assert_float(float(events.SandstormIntendedSeverity)).is_equal_approx(1.1, 0.0001)
	assert_float(float(events.CloudBackgroundActiveTicks)).is_equal_approx(120.0, 0.0001)
	assert_float(float(events.CloudBackgroundAlpha)).is_equal_approx(0.8, 0.0001)
	assert_int(int(events.NumClouds)).is_equal(140)
	assert_bool(bool(events.IsWindyDay)).is_false()
	assert_bool(bool(events.IsThunderstorm)).is_true()
	# ClientWeatherSnapshot RPC entry point carries the full weather payload directly.
	var net = world.Network
	var before_packets := int(net.WorldWeatherSnapshotPacketsReceived)
	net.ClientWeatherSnapshot(true, 0.4, 0.45, 777.0, 0.5, 0.55, true, 321, 0.5, 0.9, 50.0, 0.4, 77, 4321)
	assert_int(int(net.WorldWeatherSnapshotPacketsReceived)).is_equal(before_packets + 1)
	assert_int(int(events.CoinRain)).is_equal(4321)
	assert_bool(bool(events.IsRaining)).is_true()
	assert_float(float(events.MaxRaining)).is_equal_approx(0.4, 0.0001)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.45, 0.0001)
	assert_int(int(events.NumClouds)).is_equal(77)
	assert_bool(bool(events.SandstormHappening)).is_true()

	events.ApplyNetworkWeatherSnapshot(
		false, 0.0, 0.0, 0.0, 0.0, 0.0,
		false, 0, 0.0, 0.0, 0.0, 0.0, 10, 0)
	assert_bool(bool(events.IsRaining)).is_false()
	assert_bool(bool(events.IsItRaining)).is_false()
	assert_bool(bool(cycle.RainActive)).is_false()
	await Helper.dispose_world(self, world)


func test_coin_rain_luck_roll_announcement_and_drops() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var ui: Control = world.get_node("MainGameUI")
	events.StopRain(true)
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.SetWindForTest(0.0, 0.0)

	# Luck roll != 0 without guarantee: no coin rain, no broadcast.
	events.CoinRainLuckRollOverrideForTest = 3
	var feed_before := int(ui.StatusFeedCount)
	events.StartRain(true, 0.5)
	assert_int(int(events.CoinRain)).is_equal(0)
	assert_int(int(ui.StatusFeedCount)).is_equal(feed_before)
	assert_bool(events.CoinRainDropsSpawned == 0).is_true()

	# guaranteeCoinRain ignores the roll and broadcasts Legacy.LegacyWorldGen.93 in (255,200,150).
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = 3
	events.StartRain(true, 0.5, true)
	var first_coin := int(events.CoinRain)
	assert_int(first_coin).override_failure_message(
		"guaranteeCoinRain must set coinRain 75..150 * 10000 * scale").is_greater(5000)
	assert_int(int(ui.StatusFeedCount)).is_greater(feed_before)
	var last_feed := str(ui.StatusFeedText(int(ui.StatusFeedCount) - 1))
	assert_bool(last_feed.contains(_tr("Legacy.LegacyWorldGen.93"))).override_failure_message(
		"Coin rain must broadcast Legacy.LegacyWorldGen.93, got '%s'" % last_feed).is_true()

	# Vanilla WorldGen.UpdateWorld rand.Next(30)==0 spawns coin drops and drains coinRain.
	events.CoinRainRollOverrideForTest = 0.0
	events.SetWindForTest(0.0, 0.0)
	var drops_before := 0
	var coins_before := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		drops_before += 1
		if str(node.ItemId) in ["CopperCoin", "SilverCoin", "GoldCoin"]:
			coins_before += 1
	events.AdvanceAutomaticWeatherForTest(1.0 / 60.0)
	assert_int(int(events.CoinRainDropsSpawned)).is_equal(1)
	assert_int(int(events.CoinRain)).is_less(first_coin)
	var coins_after := 0
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if str(node.ItemId) in ["CopperCoin", "SilverCoin", "GoldCoin"]:
			coins_after += 1
	assert_int(coins_after).override_failure_message(
		"Coin rain must spawn a Copper/Silver/Gold coin drop").is_greater(coins_before)
	events.CoinRainRollOverrideForTest = -1.0

	# RollLuck(25)==0 without guarantee still triggers coin rain.
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = 0
	events.StartRain(true, 0.5)
	assert_int(int(events.CoinRain)).is_greater(0)
	events.CoinRainLuckRollOverrideForTest = -1

	# Thunderstorm clears coinRain (WorldGen.UpdateWorld: !raining || IsItStorming).
	events.SetWindForTest(0.6, 0.6)
	events.StartRain(true, 0.5)
	assert_bool(bool(events.IsThunderstorm)).is_true()
	assert_int(int(events.CoinRain)).is_greater(0)
	events.AdvanceAutomaticWeatherForTest(1.0 / 60.0)
	assert_int(int(events.CoinRain)).is_equal(0)

	# StopRain clears coinRain.
	events.StopRain(true)
	events.SetWindForTest(0.0, 0.0)
	events.StartRain(true, 0.5, true)
	assert_int(int(events.CoinRain)).is_greater(0)
	events.StopRain(true)
	assert_int(int(events.CoinRain)).is_equal(0)
	await Helper.dispose_world(self, world)


func test_ladybug_bait_consumption_grants_1800_tick_rain_boost() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var fishing = world.Fishing
	player.LuckOverrideForTest = 0.0
	fishing.WaterTilesCountOverrideForTest = 300
	fishing.BiomeOverrideForTest = "Forest"
	fishing.HeightLevelOverrideForTest = 1
	fishing.Water1000OverrideForTest = 0
	fishing.DownedBoss3ForTest = 0
	fishing.DidNotUseCombatBookForTest = 1
	var base: Vector3 = player.global_position + Vector3(0.0, 0.2, -3.0)

	# Reel consumption of LadyBug bait calls NPC.LadyBugKilled -> +1800 ticks boost.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("LadyBug", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99, 0])
	fishing.ArmCastForTest(base)
	fishing.ForceBiteForTest(player)
	assert_str(str(fishing.PendingRewardForTest)).is_equal("Bass")
	fishing.SetRollQueueForTest([1])
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(player.CountInventoryItem("LadyBug"))).is_equal(0)
	assert_int(int(events.LadyBugRainBoost)).override_failure_message(
		"LadyBug bait consumption must add 1800 ticks").is_equal(1800)

	# GoldLadyBug bait also grants 1800 ticks.
	player.ClearMainInventory()
	player.GiveItem("GoldenFishingRod", 1)
	player.GiveItem("GoldLadyBug", 1)
	assert_bool(player.SelectItemById("GoldenFishingRod")).is_true()
	fishing.SetFloatRollQueueForTest([0.0, 0.0])
	fishing.SetRollQueueForTest([0, 1, 2, 3, 4, 5, 99, 0])
	fishing.ArmCastForTest(base)
	fishing.ForceBiteForTest(player)
	fishing.SetRollQueueForTest([1])
	assert_bool(bool(fishing.ReelIn(player))).is_true()
	assert_int(int(events.LadyBugRainBoost)).is_equal(3600)

	# Cap is 10 * 1800 = 18000 ticks and decays by 1/tick in UpdateTime.
	for _i in range(12):
		events.AddLadyBugRainBoost()
	assert_int(int(events.LadyBugRainBoost)).is_equal(18000)
	events.AdvanceWeatherClock(10.0)
	assert_int(int(events.LadyBugRainBoost)).is_equal(17400)
	events.AdvanceWeatherClock(400.0)
	assert_int(int(events.LadyBugRainBoost)).is_equal(0)
	await Helper.dispose_world(self, world)


func test_rain_ground_splashes_and_overcast_background_layers() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode

	# Vanilla Rain.Update collision splash: drops hit ground and emit water dust splashes.
	assert_int(int(events.RainSplashSpawnCount)).is_equal(0)
	events.SetRain(true)
	await get_tree().create_timer(1.6).timeout
	assert_int(int(events.RainSplashSpawnCount)).override_failure_message(
		"Rain drops must collide with the surface and spawn splashes").is_greater(0)
	events.SetRain(false)
	# Existing drops keep falling (vanilla Rain.Update) before the splash pool drains.
	await get_tree().create_timer(2.0).timeout
	assert_int(int(events.ActiveRainSplashCount)).is_equal(0)

	# cloudBG overcast layers Background_112/113 exist and drive sky backdrop parallax.
	assert_bool(ResourceLoader.exists("res://resources/images/world_style/overcast_far.png")).is_true()
	assert_bool(ResourceLoader.exists("res://resources/images/world_style/overcast_near.png")).is_true()
	cycle.SetMinutes(600.0)
	events.SetWindForTest(0.0, 0.0)
	events.SetCloudBackgroundForTest(100.0, 0.8)
	await get_tree().process_frame
	await get_tree().process_frame
	var backdrop = cycle.SkyBackdrop
	assert_object(backdrop).is_not_null()
	if backdrop != null:
		assert_float(float(backdrop.OvercastOpacity)).override_failure_message(
			"DayCycle must forward CloudBackgroundAlpha to the sky dome").is_equal_approx(0.8, 0.05)
		assert_float(float(backdrop.OvercastFarRepeats)).override_failure_message(
			"cloudBG[0] 2048px*1.65 vs 1920px/90deg reference density").is_equal_approx(
				4.0 * 1920.0 / (2048.0 * 1.65), 0.001)
		assert_float(float(backdrop.OvercastNearRepeats)).override_failure_message(
			"cloudBG[1] 1024px*1.85 vs 1920px/90deg reference density").is_equal_approx(
				4.0 * 1920.0 / (1024.0 * 1.85), 0.001)
		# DrawSurfaceBG screen-space mapping on the 1920x1200 reference canvas.
		assert_float(float(backdrop.OvercastFarScreenRepeats)).override_failure_message(
			"cloudBG[0] screen repeats = 1920/(2048*1.65)").is_equal_approx(
				1920.0 / (2048.0 * 1.65), 0.001)
		assert_float(float(backdrop.OvercastNearScreenRepeats)).override_failure_message(
			"cloudBG[1] screen repeats = 1920/(1024*1.85)").is_equal_approx(
				1920.0 / (1024.0 * 1.85), 0.001)
		assert_float(float(backdrop.OvercastFarHeightFraction)).override_failure_message(
			"cloudBG[0] height fraction = 434*1.65/1200").is_equal_approx(
				434.0 * 1.65 / 1200.0, 0.001)
		assert_float(float(backdrop.OvercastNearHeightFraction)).override_failure_message(
			"cloudBG[1] height fraction = 550*1.85/1200").is_equal_approx(
				550.0 * 1.85 / 1200.0, 0.001)
		var num3_c: float = float(backdrop.OvercastNum3)
		var surface_tiles_c: float = float(backdrop.OvercastSurfaceTiles)
		var max_tiles_y_c: float = float(backdrop.OvercastMaxTilesY)
		var surface_scale_c: float = float(backdrop.OvercastSurfaceScale)
		var nominal_c: float = float(backdrop.OvercastNominalSurface)
		var min_land_c: float = float(backdrop.OvercastMinLandSurface)
		var expected_surface_c := (max_tiles_y_c * 0.3 +
			(nominal_c - min_land_c) * surface_scale_c + 25.0)
		assert_float(surface_tiles_c).override_failure_message(
			"TerrainPass worldSurface = maxSurfaceTile + 25 mapped from lowest land column").is_equal_approx(
				expected_surface_c, 0.05)
		assert_bool(surface_tiles_c >= 120.0 and surface_tiles_c < max_tiles_y_c).override_failure_message(
			"dynamic worldSurface tiles must be derived from terrain, got %f" % surface_tiles_c).is_true()
		assert_float(max_tiles_y_c).override_failure_message(
			"Medium world maxTilesY reference = 1800").is_equal_approx(1800.0, 0.001)
		assert_float(num3_c).override_failure_message(
			"num3 must equal -(mapped screenPosition.Y - 300)/(worldSurface*16)").is_equal_approx(
				float(backdrop.ComputeNum3ForTest(surface_tiles_c, float(backdrop.OvercastCameraTileY))), 0.005)
		assert_bool(bool(backdrop.OvercastLayerVisible)).override_failure_message(
			"cloudBG overcast must be visible inside sky backdrop at surface").is_true()
		var surface_px := surface_tiles_c * 16.0
		var screen_y_c := float(backdrop.OvercastScreenPositionY)
		var sc_adj_expected := surface_px / (screen_y_c + 1200.0)
		var depth_term := maxf(0.0, max_tiles_y_c * 0.15 * 16.0 - screen_y_c) * 0.00025
		sc_adj_expected *= 0.45 - depth_term * depth_term
		sc_adj_expected *= -300.0
		assert_float(float(backdrop.OvercastScAdj)).override_failure_message(
			"vanilla ComputeScAdj at num3=%f/worldSurface=%f" % [num3_c, surface_tiles_c]
			).is_equal_approx(sc_adj_expected, 0.5)
		assert_int(int(backdrop.OvercastPushTopHack)).override_failure_message(
			"pushBGTopHack normal = 30").is_equal(30)
		assert_int(int(backdrop.ComputePushTopHackForTest(false, false, false, false, false))).is_equal(30)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, false, false, false, false))).override_failure_message(
			"Drunk World pushBGTopHack = -180").is_equal(-180)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, false, false, false, true))).override_failure_message(
			"Drunk + NotTheBees keeps normal 30").is_equal(30)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, false, false, true, false))).override_failure_message(
			"Drunk + Vampire seed pushBGTopHack = -100").is_equal(-100)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, true, false, false, false))).override_failure_message(
			"onlyShimmerOceanWorldsGeneration pushBGTopHack = -240").is_equal(-240)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, true, false, true, false))).override_failure_message(
			"onlyShimmerOceanWorlds overrides Vampire -100 with -240").is_equal(-240)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, true, true, false, false))).override_failure_message(
			"Drunk + Tenth + Remix is not shimmer-only -> -180").is_equal(-180)
		assert_int(int(backdrop.ComputePushTopHackForTest(true, true, false, false, true))).override_failure_message(
			"Drunk + Tenth + NotTheBees is not shimmer-only -> 30").is_equal(30)
		assert_float(float(backdrop.ComputeMaxTilesYForTest("Small"))).is_equal(1200.0)
		assert_float(float(backdrop.ComputeMaxTilesYForTest("Medium"))).is_equal(1800.0)
		assert_float(float(backdrop.ComputeMaxTilesYForTest("Large"))).is_equal(2400.0)
		assert_float(float(backdrop.ComputeMaxTilesYForTest("Infinite"))).override_failure_message(
			"Infinite maxTilesY fallback aligned to Medium 1800").is_equal(1800.0)
		assert_float(float(backdrop.OvercastFarTop)).override_failure_message(
			"cloudBG[0] top = (num3*900+600+scAdj+push)/1200").is_equal_approx(
				(num3_c * 900.0 + 600.0 + sc_adj_expected + 30.0) / 1200.0, 0.001)
		assert_float(float(backdrop.OvercastNearTop)).override_failure_message(
			"cloudBG[1] top = (num3*1100+750+scAdj+push)/1200").is_equal_approx(
				(num3_c * 1100.0 + 750.0 + sc_adj_expected + 30.0) / 1200.0, 0.001)
		var far_before := float(backdrop.OvercastScrollFar)
		var near_before := float(backdrop.OvercastScrollNear)
		events.SetWindForTest(0.8, 0.8)
		await get_tree().create_timer(0.15).timeout
		assert_bool(absf(float(backdrop.OvercastScrollFar) - far_before) > 0.00001).override_failure_message(
			"Overcast far layer must scroll with windSpeedCurrent").is_true()
		assert_bool(absf(float(backdrop.OvercastScrollNear) - near_before) > 0.00001).override_failure_message(
			"Overcast near layer must scroll with windSpeedCurrent").is_true()
		events.SetWindForTest(0.0, 0.0)
		events.SetCloudBackgroundForTest(0.0, 0.0)
		await get_tree().create_timer(0.1).timeout
		assert_float(float(backdrop.OvercastOpacity)).is_less(0.05)
		assert_bool(bool(backdrop.OvercastLayerVisible)).override_failure_message(
			"cloudBG overcast must hide again when cloudBGAlpha fades to 0").is_false()
	await Helper.dispose_world(self, world)


func test_cloud_background_uses_cloud_alpha_factor_and_coin_rain_spawns_in_sky_band() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.Terrain

	# Vanilla Main.updateCloudLayer: num3 = max(1, 1 + 4 * cloudAlpha). With cloudAlpha 0.5
	# the overcast counter advances 600 ticks / 3 = 200 (1000 -> 800), not / 5.
	events.CoinRainLuckRollOverrideForTest = 1
	events.StartRain(true, 0.5)
	assert_float(float(events.CloudAlpha)).is_equal_approx(0.5, 0.0001)
	events.SetCloudBackgroundForTest(1000.0, 0.0)
	events.AdvanceWeatherAtmosphere(10.0)
	assert_float(float(events.CloudBackgroundActiveTicks)).override_failure_message(
		"cloudBGActive must use the 1+4*cloudAlpha factor (1000-600/3=800)").is_equal_approx(800.0, 0.01)
	assert_float(float(events.CloudBackgroundAlpha)).is_equal_approx(0.3, 0.002)
	events.StopRain(true)
	events.SetCloudBackgroundForTest(0.0, 0.0)

	# Vanilla WorldGen.UpdateWorld coinRain spawn: top 5% sky band of the world, clamped
	# 50 tiles inside the world borders (Medium bounds +-212 / +-174 voxels).
	events.SetWindForTest(0.0, 0.0)
	events.CoinRainLuckRollOverrideForTest = 0
	events.StartRain(true, 0.5)
	assert_int(int(events.CoinRain)).is_greater(0)
	events.CoinRainRollOverrideForTest = 0.0
	events.AdvanceAutomaticWeatherForTest(1.0 / 60.0)
	events.CoinRainRollOverrideForTest = -1.0
	events.CoinRainLuckRollOverrideForTest = -1
	assert_int(int(events.CoinRainDropsSpawned)).is_equal(1)
	var coin_positions: Array = []
	for node in get_tree().get_nodes_in_group("dropped_item"):
		if is_instance_valid(node) and str(node.ItemId) in ["CopperCoin", "SilverCoin", "GoldCoin"]:
			coin_positions.append(node.global_position)
	assert_bool(coin_positions.size() > 0).override_failure_message(
		"Coin rain did not spawn a Copper/Silver/Gold coin drop").is_true()
	if coin_positions.size() > 0:
		var coin_pos: Vector3 = coin_positions[coin_positions.size() - 1]
		assert_bool(coin_pos.y > player.global_position.y + 50.0).override_failure_message(
			"Coin rain must spawn in the upper sky band, got y=%.2f vs player %.2f" % [
				coin_pos.y, player.global_position.y]).is_true()
		var voxel: Vector3 = terrain.to_local(coin_pos)
		assert_bool(absf(voxel.x) <= 212.0 and absf(voxel.z) <= 174.0).override_failure_message(
			"Coin rain must stay inside Medium world bounds, got voxel %s" % str(voxel)).is_true()
	await Helper.dispose_world(self, world)


func test_blizzard_hides_slanted_rain_streaks_while_snow_overlay_shows() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	events.SetBlizzardForTest(false)
	events.SetRain(true)
	await get_tree().create_timer(0.25).timeout
	assert_bool(bool(events.BlizzardActive)).is_false()
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Clear rain should show slanted rain drops").is_greater(0)

	# Vanilla Rain.NewRain scales new rain drops by (1 - snowCoverage^2) while the
	# blizzard overlay draws snow; existing drops keep falling until they finish.
	events.SetBlizzardForTest(true)
	await get_tree().create_timer(0.2).timeout
	assert_bool(bool(events.BlizzardActive)).override_failure_message(
		"Forced blizzard during rain should activate BlizzardActive").is_true()
	assert_int(int(events.LastRainMaxActiveForTest)).override_failure_message(
		"Full snow coverage must zero the NewRain spawn cap").is_equal(0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Existing rain drops must finish falling instead of vanishing on blizzard start").is_greater(0)
	await get_tree().create_timer(1.6).timeout
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Blizzard must have no slanted rain drops once the old drops finish falling").is_equal(0)

	events.SetBlizzardForTest(false)
	await get_tree().create_timer(0.25).timeout
	assert_bool(bool(events.BlizzardActive)).is_false()
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Rain streaks should return after blizzard ends").is_greater(0)
	events.SetRain(false)
	events.SetBlizzardForTest(false)
	await Helper.dispose_world(self, world)


func test_snow_coverage_scales_rain_drop_count_continuously() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	events.set_process(false)
	events.SetBlizzardForTest(false)
	events.CoinRainLuckRollOverrideForTest = 1
	events.SnowCoverageOverrideForTest = 0.0
	events.SetWindForTest(0.0, 0.0)
	events.RainAnyDangerOverrideForTest = 0
	events.RainViewportWidthOverrideForTest = 1920.0
	events.RainGroundCollisionDisabledForTest = true
	var viewport_width := get_viewport().get_visible_rect().size.x
	var base_attempts := 25.0 * (0.25 + 1.0)
	events.StartRain(true, 1.0)
	# Vanilla Rain.MakeRain spawns ceil(num) drops per tick; deterministic 24 ticks
	# fill the NewRain 750-drop cap (1920 viewport override for headless 64px viewport).
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_float(events.RainSpawnAttemptsPerTickForTest).override_failure_message(
		"MakeRain spawn attempts = (screenW/1920)*25*(0.25+cloudAlpha)").is_equal_approx(
			base_attempts, 0.001)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Snow coverage 0 must fill the full 750-drop rain pool").is_equal(750)
	# Vanilla Rain.NewRain cap: count *= (1 - coverage^2); 0.5 -> int(750 * 0.75) = 562.
	# Existing active drops are NOT trimmed when the cap lowers; they finish falling.
	events.SnowCoverageOverrideForTest = 0.5
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.LastRainMaxActiveForTest)).override_failure_message(
		"Snow coverage 0.5 must compute NewRain cap 562").is_equal(562)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Cap drop must retain existing drops until they finish falling").is_equal(750)
	# After clearing, new spawns are limited to the lowered 562 cap.
	events.ClearRainDropsForTest()
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Snow coverage 0.5 new spawns must cap at 562").is_equal(562)
	# Full snow coverage cap becomes 0: existing 562 survive the cap tick, then drain.
	events.SnowCoverageOverrideForTest = 1.0
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.LastRainMaxActiveForTest)).is_equal(0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Cap 0 must not immediately delete active drops").is_greater(0)
	for _i in range(120):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Existing drops must finish falling after MakeRain/cap stops spawns").is_equal(0)
	events.SnowCoverageOverrideForTest = 0.0
	events.ClearRainDropsForTest()
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).is_equal(750)

	# Vanilla Rain.MakeRain returns while shimmerAlpha > 0 or ZoneRain is false
	# (Main.raining && SurfaceAtmospherics); existing drops still finish falling.
	events.SetShimmerAlphaForTest(1.0)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"ShimmerAlpha > 0 must suppress new Rain.MakeRain spawns but retain existing drops").is_equal(750)
	for _i in range(120):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).is_equal(0)
	events.SetShimmerAlphaForTest(0.0)
	events.ClearRainDropsForTest()
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).is_equal(750)
	events.StopRain(false)
	assert_bool(bool(events.IsRaining)).is_false()
	assert_float(float(events.CloudAlpha)).is_equal_approx(1.0, 0.0001)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Rain.MakeRain must not spawn drops when Main.raining is false; active drops remain").is_equal(750)
	for _i in range(120):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).is_equal(0)
	# Vanilla Rain.GetRainFallVelocity() = (windSpeedCurrent * 18, 14) px/tick.
	events.CoinRainLuckRollOverrideForTest = 1
	events.SetRain(true)
	events.SetWindForTest(0.75, 0.75)
	assert_bool(bool(events.RainFallVelocityPxPerTick.is_equal_approx(Vector2(13.5, 14.0)))).is_true()
	assert_float(float(events.RainFallSpeedWorldPerSecond)).is_equal_approx(26.25, 0.0001)

	# Vanilla Rain.MakeRain NPC.AnyDanger 5% reduction applies to per-tick spawn
	# attempts (not the NewRain cap): floor 1 when original > 1 && scaled < 1.
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	events.SetShimmerAlphaForTest(0.0)
	events.SnowCoverageOverrideForTest = 0.0
	events.RainAnyDangerOverrideForTest = 1
	events.StartRain(true, 1.0)
	events.SetWindForTest(0.75, 0.75)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	var danger_attempts := base_attempts * 0.05
	if base_attempts > 1.0 and danger_attempts < 1.0:
		danger_attempts = 1.0
	var danger_per_tick := int(ceil(danger_attempts))
	assert_float(events.RainSpawnAttemptsPerTickForTest).override_failure_message(
		"NPC.AnyDanger must scale MakeRain spawn attempts by 5% (floor 1 if orig>1)").is_equal_approx(
			danger_attempts, 0.001)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"One danger tick must spawn ceil(scaled attempts) drops").is_equal(danger_per_tick)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).override_failure_message(
		"Danger spawn throttle must add only per-tick attempts, not jump to 5% of cap").is_equal(
			mini(750, danger_per_tick * 2))
	# Fill full pool without danger; verify per-drop scale/type and Rain.png frames.
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	events.RainAnyDangerOverrideForTest = 0
	events.StartRain(true, 1.0)
	events.SetWindForTest(0.75, 0.75)
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(int(events.ActiveVisibleRainDropCount)).is_equal(750)
	var min_scale := 2.0
	var max_scale := 0.0
	var type_seen := {}
	for i in range(750):
		var scale_i := float(events.RainDropScaleForTest(i))
		min_scale = minf(min_scale, scale_i)
		max_scale = maxf(max_scale, scale_i)
		assert_bool(scale_i >= 0.8 - 0.0001 and scale_i <= 1.2 + 0.0001).override_failure_message(
			"Rain drop scale must be vanilla 0.80..1.20, got %.3f" % scale_i).is_true()
		var type_i := int(events.RainDropTypeForTest(i))
		assert_bool(type_i >= 0 and type_i <= 2).override_failure_message(
			"Rain drop type must be 0..2 (waterStyle 0 * 3 + rand.Next(3)), got %d" % type_i).is_true()
		type_seen[type_i] = true
		assert_bool(str(events.RainDropTexturePathForTest(i)).ends_with("weather/Rain.png")).override_failure_message(
			"Rain drop material must sample vanilla Rain.png sprite sheet").is_true()
		assert_bool(events.RainDropUvScaleForTest(i).is_equal_approx(
			Vector2(2.0 / 168.0, 40.0 / 42.0))).override_failure_message(
			"DrawRain source rect is (type*4, 0, 2, 40) on 168x42 sheet").is_true()
		assert_float(float(events.RainDropUvOffsetForTest(i).x)).is_equal_approx(
			type_i * 4.0 / 168.0, 0.001)
		assert_float(float(events.RainDropUvOffsetForTest(i).y)).is_equal_approx(0.0, 0.001)
	assert_bool(min_scale < max_scale).override_failure_message(
		"Rain drop scales must vary per drop").is_true()
	assert_bool(type_seen.size() >= 1).is_true()
	# Main.CalculateWaterStyle: current bgStyle / active fountain mapping selects frames.
	for pair in [["Snow", 7, 5], ["Desert", 2, 6], ["Jungle", 3, 3], ["Corruption", 1, 2],
			["Crimson", 8, 10], ["Hallow", 6, 4], ["Ocean", 4, 13],
			["Forest", 10, 0], ["Forest", 11, 0], ["Forest", 12, 0]]:
		world.DayCycleNode.ForceVisualBiomeForTest(str(pair[0]))
		events.SetBackgroundStyleForTest(int(pair[1]), 0.0)
		assert_int(events.CalculateWaterStyleForTest()).override_failure_message(
			"bgStyle %s for %s must calculate waterStyle %d" % [pair[1], pair[0], pair[2]]).is_equal(
				int(pair[2]))
	events.WaterStyleFountainOverrideForTest = 12
	assert_int(events.CalculateWaterStyleForTest()).is_equal(12)
	events.WaterStyleFountainOverrideForTest = -1
	# Snow waterStyle 5 selects Rain.png frames 15..17 on newly spawned snow rain.
	world.DayCycleNode.ForceVisualBiomeForTest("Snow")
	events.SetBackgroundStyleForTest(7, 0.0)
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	events.StartRain(true, 1.0)
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.CurrentWaterStyleForTest).override_failure_message(
		"Snow bgStyle 7 waterStyle must be 5").is_equal(5)
	for i in range(750):
		var snow_type := int(events.RainDropTypeForTest(i))
		assert_bool(snow_type >= 15 and snow_type <= 17).override_failure_message(
			"Snow waterStyle 5 frames must be 15..17, got %d" % snow_type).is_true()
		assert_float(float(events.RainDropUvOffsetForTest(i).x)).is_equal_approx(
			snow_type * 4.0 / 168.0, 0.001)
	world.DayCycleNode.ForceVisualBiomeForTest("Forest")
	events.SetBackgroundStyleForTest(0, 0.0)
	events.RainAnyDangerOverrideForTest = -1
	events.RainViewportWidthOverrideForTest = -1.0
	events.CoinRainLuckRollOverrideForTest = -1
	events.StopRain(true)

	# Vanilla Main.snowing: SnowTileCount/SnowTileMax=6000 exponent 4-3*cloudAlpha;
	# cap ceil(num4*(gfxQuality*0.5+0.5)+num4*0.1) with num4 truncated.
	events.SetWindForTest(0.0, 0.0)
	events.SnowTileBlockingOverrideForTest = 0
	events.SnowTileCountOverrideForTest = 6000
	events.SnowSpawnHorizontalOverrideForTest = viewport_width * 0.5
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_bool(bool(events.SnowingActiveForTest)).override_failure_message(
		"Dry snow biome with SnowTileCount>0 and SurfaceAtmospherics must run Main.snowing").is_true()
	assert_float(float(events.SnowDustSpawnChanceForTest)).is_equal_approx(1.0, 0.0001)
	var num4_dry := int(floor(500.0 * viewport_width / 1920.0))
	assert_int(int(events.SnowDustTargetCountForTest)).override_failure_message(
		"SnowDust cap must be ceil(num4*1.1)").is_equal(int(ceil(num4_dry * 1.1)))
	for _i in range(5):
		events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(int(events.SnowDustCountForTest)).override_failure_message(
		"chance=1 with cloudAlpha=0 spawns 1 attempt/tick -> 6 particles").is_equal(6)
	events.SnowSpawnHorizontalOverrideForTest = -1.0
	var snow_scale_before := float(events.FirstSnowDustScaleForTest)
	var snow_pos_before: Vector2 = events.FirstSnowDustPositionForTest
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(float(events.FirstSnowDustScaleForTest)).override_failure_message(
		"Vanilla Dust 76 scale += 0.009 type branch and generic fadeIn0 -= 0.01 -> -0.001").is_equal_approx(
			snow_scale_before - 0.001, 0.0005)
	assert_bool(events.FirstSnowDustPositionForTest.distance_to(snow_pos_before) > 0.5).is_true()
	# cloudAlpha 0.5, 1500 snow tiles: chance = (1500/6000)^(4-1.5) = 0.25^2.5.
	events.StartRain(true, 0.5)
	events.SnowTileCountOverrideForTest = 1500
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	var expected_chance := pow(1500.0 / 6000.0, 4.0 - 3.0 * 0.5)
	assert_float(float(events.SnowDustSpawnChanceForTest)).is_equal_approx(expected_chance, 0.0001)
	var num4_rain := int(floor(500.0 * viewport_width / 1920.0))
	num4_rain = int(floor(num4_rain * (1.0 + 2.0 * 0.5)))
	assert_int(int(events.SnowDustTargetCountForTest)).override_failure_message(
		"SnowDust cap with cloudAlpha 0.5 must double num4 before *1.1").is_equal(
			int(ceil(num4_rain * 1.1)))
	events.SnowTileBlockingOverrideForTest = -1
	events.SnowTileCountOverrideForTest = -1
	events.RainGroundCollisionDisabledForTest = false
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_snowing_dust76_collision_wall_deerclops_and_player_fall() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.SnowTileCountOverrideForTest = 0
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	events.ClearWeatherParticlesForTest()

	# 1. Main.snowing wall/tile check mapped via camera projection to real 3D cells.
	assert_bool(bool(events.SnowScreenProjectionAvailableForTest)).override_failure_message(
		"Headless world must expose active camera + terrain for snowing projection").is_true()
	var viewport_size := get_viewport().get_visible_rect().size
	# Upper-screen probe: camera-projected weather plane cell is open sky.
	var probe := Vector2(viewport_size.x * 0.5, viewport_size.y * 0.25) + Vector2(0.5, 0.5)
	var cell: Vector3i = events.SnowScreenPointCellForTest(probe)
	assert_bool(cell.x != -2147483648).is_true()
	# Camera-projected 3D weather plane at fixed forward depth, not local-Z virtual grid.
	var cam := world.get_viewport().get_camera_3d()
	var projection_depth := float(events.WeatherProjectionDepthForTest)
	assert_float(projection_depth).is_equal_approx(4.0, 0.0001)
	var projected_world: Vector3 = events.SnowScreenPointWorldForTest(probe)
	var camera_forward: Vector3 = -cam.global_transform.basis.z
	assert_float((projected_world - cam.global_position).dot(camera_forward)).override_failure_message(
		"Snow screen projection must lie on camera-facing weather plane at depth 4").is_equal_approx(
			projection_depth, 0.001)
	var projected_local: Vector3 = terrain.to_local(projected_world)
	# Explicit vanilla 16px tile-grid reconciliation: the screen point resolves to
	# a vanilla world pixel -> tile index floor(worldPx/16) -> representative 3D voxel
	# cell at the tile centre on the same camera weather plane.
	var probe_tiles: Array = events.SnowScreenPointVanillaTileForTest(probe)
	assert_int(probe_tiles.size()).override_failure_message(
		"Snow screen point must resolve to one vanilla 16px tile").is_equal(1)
	var probe_tile: Vector2i = probe_tiles[0]
	var expected_tile_cell: Vector3i = events.SnowVanillaTileCellForTest(probe_tile)
	assert_bool(cell == expected_tile_cell).override_failure_message(
		"Snow spawn cell must be the explicit vanilla tile-centre voxel cell, got %s vs %s" % [
			str(cell), str(expected_tile_cell)]).is_true()
	var raw_cell := Vector3i(floor(projected_local.x), floor(projected_local.y), floor(projected_local.z))
	assert_bool(raw_cell != Vector3i(-2147483648, -2147483648, -2147483648)).is_true()
	var player_local: Vector3 = terrain.to_local(player.global_position)
	if absf(camera_forward.z) > 0.1:
		assert_bool(cell.z != int(floor(player_local.z))).override_failure_message(
			"Snow projection must not be fixed to the player's local-Z slice").is_true()
	var tool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE
	# Clear probe cell so it is known inactive (vanilla !tile.nactive()).
	tool.set_voxel(cell, 0)
	events.SnowTileBlockingOverrideForTest = -1
	assert_bool(events.IsSnowScreenPointBlockedForTest(probe)).override_failure_message(
		"Air cell with no wall must allow snow spawn").is_false()
	tool.set_voxel(cell, int(world.GetBlockModel("Stone")))
	assert_bool(events.IsSnowScreenPointBlockedForTest(probe)).override_failure_message(
		"Active tile at spawn cell must block Main.snowing spawn").is_true()
	tool.set_voxel(cell, 0)
	assert_bool(events.IsSnowScreenPointBlockedForTest(probe)).is_false()
	# tile.wall != 0 blocks spawn (3D maps a wall face on any side of the cell).
	assert_bool(world.Walls.PlaceWall(cell - Vector3i(1, 0, 0), Vector3i(1, 0, 0), "WoodWall")).is_true()
	assert_bool(events.IsSnowScreenPointBlockedForTest(probe)).override_failure_message(
		"Wall at spawn cell must block Main.snowing spawn").is_true()
	world.Walls.RemoveWall(cell - Vector3i(1, 0, 0), Vector3i(1, 0, 0))
	assert_bool(events.IsSnowScreenPointBlockedForTest(probe)).is_false()

	# Vanilla Collision.SolidCollision(position - (5,5), 10, 10): the collision box
	# samples a 10x10 px footprint, so a solid block covering only a corner sample cell
	# must trigger damping while the center cell remains air.
	var box_probe := Vector2.ZERO
	var box_center_cell := Vector3i.ZERO
	var box_corner_cell := Vector3i.ZERO
	for shift in range(16):
		# Half-pixel offset avoids landing exactly on tile boundaries so the
		# strict vanilla rect overlap `boxRight > tileLeft` can cross.
		var candidate := (Vector2(viewport_size.x * 0.5, viewport_size.y * 0.25) +
			Vector2(shift, shift) + Vector2(0.5, 0.5))
		var candidate_center: Vector3i = events.SnowRawScreenPointCellForTest(candidate)
		var candidate_corner: Vector3i = events.SnowRawScreenPointCellForTest(
			candidate + Vector2(5.0, 5.0))
		if candidate_center != candidate_corner:
			box_probe = candidate
			box_center_cell = candidate_center
			box_corner_cell = candidate_corner
			break
	assert_bool(box_corner_cell != box_center_cell).override_failure_message(
		"Must find a screen point whose 10x10 px box spans two voxel cells").is_true()
	tool.set_voxel(box_center_cell, 0)
	tool.set_voxel(box_corner_cell, 0)
	assert_bool(events.IsSnowSolidCollisionAtScreenForTest(box_probe)).is_false()
	tool.set_voxel(box_corner_cell, int(world.GetBlockModel("Stone")))
	assert_bool(events.IsSnowSolidCollisionAtScreenForTest(box_probe)).override_failure_message(
		"10x10 px collision box must hit a solid corner cell even when center is air").is_true()
	var snow_rect_cells: Array = events.SnowScreenRectCellsForTest(box_probe, 10.0, 10.0)
	assert_bool(snow_rect_cells.has(box_corner_cell)).override_failure_message(
		"Unified 2D weather rect mapping must list the overlapped corner voxel cell").is_true()
	assert_bool(snow_rect_cells.has(box_center_cell)).is_true()
	var snow_rect_tiles: Array = events.SnowScreenRectVanillaTilesForTest(box_probe, 10.0, 10.0)
	assert_bool(snow_rect_tiles.size() >= 1).override_failure_message(
		"10x10px snow collision rect must enumerate at least one 16px tile").is_true()
	var rect_tile_cells := {}
	for tile in snow_rect_tiles:
		for tc in events.SnowCellsForVanillaTileForTest(tile):
			rect_tile_cells[tc] = true
	for mapped_cell in snow_rect_cells:
		assert_bool(rect_tile_cells.has(mapped_cell)).override_failure_message(
			"Every tile-grid mapped voxel cell must belong to an overlapped 16px tile").is_true()
	for tile_cell in rect_tile_cells.keys():
		assert_bool(snow_rect_cells.has(tile_cell)).override_failure_message(
			"Union of overlapped 16px tile cell footprints must equal the rect cell set").is_true()
	tool.set_voxel(box_corner_cell, 0)
	assert_bool(events.IsSnowSolidCollisionAtScreenForTest(box_probe)).is_false()

	# Spawn override 1 blocks all attempts; override 0 allows deterministic spawns.
	events.SnowTileCountOverrideForTest = 6000
	events.SnowSpawnHorizontalOverrideForTest = viewport_size.x * 0.5
	events.SnowTileBlockingOverrideForTest = 1
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(int(events.SnowDustCountForTest)).override_failure_message(
		"Blocked tile check must reject snow spawn attempts").is_equal(0)
	events.SnowTileBlockingOverrideForTest = 0
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(int(events.SnowDustCountForTest)).is_equal(1)
	events.SnowSpawnHorizontalOverrideForTest = -1.0

	# 2. Dust 76 collision damping: scale += 0.009 then *0.9, velocity *= 0.25.
	# Dust.Update moves position += velocity first: 600px/s * 1/60 = +10px screen y.
	events.SnowTileBlockingOverrideForTest = -1
	var snow_collision_cell: Vector3i = events.SnowRawScreenPointCellForTest(
		probe + Vector2(0.0, 10.0))
	tool.set_voxel(snow_collision_cell, int(world.GetBlockModel("Stone")))
	events.ClearWeatherParticlesForTest()
	events.AddSnowParticleForTest(probe, 1.0, Vector2(0.0, 600.0))
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(float(events.FirstSnowDustScaleForTest)).override_failure_message(
		"Dust 76 collision: (1.0 + 0.009) * 0.9 - 0.01 = 0.8981").is_equal_approx(0.8981, 0.0005)
	assert_float(events.FirstSnowDustVelocityForTest.y).override_failure_message(
		"Dust 76 collision: velocity.y *= 0.25").is_equal_approx(150.0, 0.01)
	# Without solid collision only scale += 0.009 and velocity stays unchanged.
	tool.set_voxel(snow_collision_cell, 0)
	events.ClearWeatherParticlesForTest()
	events.AddSnowParticleForTest(probe, 1.0, Vector2(0.0, 600.0))
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(float(events.FirstSnowDustScaleForTest)).is_equal_approx(0.999, 0.0005)
	assert_float(events.FirstSnowDustVelocityForTest.y).is_equal_approx(600.0, 0.01)

	# 3. Player falling velocity: spawn y offset and Dust 76 velocity lerp/position shift.
	events.SnowTileCountOverrideForTest = -1
	events.ClearWeatherParticlesForTest()
	player.velocity = Vector3(0.0, -18.75, 0.0) # 10 px/tick downward
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(float(events.SnowPlayerVelocityYOffsetPixelsForTest)).override_failure_message(
		"Player world velocity -18.75/s must map to vanilla 10 px/tick fall").is_equal_approx(10.0, 0.001)
	events.SnowTileCountOverrideForTest = 6000
	events.SnowTileBlockingOverrideForTest = 0
	var vp_size := get_viewport().get_visible_rect().size
	events.SnowSpawnHorizontalOverrideForTest = vp_size.x * 0.5
	events.ClearWeatherParticlesForTest()
	assert_bool(events.SpawnSnowParticleForTest()).is_true()
	events.SnowSpawnHorizontalOverrideForTest = -1.0
	var snow_base: Vector2 = events.LastSnowSpawnBasePositionForTest
	var snow_dust_pos: Vector2 = events.LastSnowSpawnPositionForTest
	var snow_jitter := snow_dust_pos - snow_base
	assert_bool(snow_base.y <= -10.0).override_failure_message(
		"Falling player must offset on-screen Main.snowing spawn y by -(int)velocity.Y px, got base %s" %
		str(snow_base)).is_true()
	assert_bool(snow_jitter.x >= 4.0 and snow_jitter.x <= 9.0 and
		snow_jitter.y >= 4.0 and snow_jitter.y <= 9.0).override_failure_message(
		"Dust.NewDust(10x10) must add +4..9 px jitter on both axes, got %s" %
		str(snow_jitter)).is_true()
	assert_bool(snow_dust_pos.is_equal_approx(events.FirstSnowDustPositionForTest)).is_true()
	events.ClearWeatherParticlesForTest()
	events.AddSnowParticleForTest(probe, 1.0, Vector2(0.0, 0.0))
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	# velocity.Y = Lerp(0, 10 px/tick, 0.04) = 0.4 px/tick = 24 px/s.
	assert_float(events.FirstSnowDustVelocityForTest.y).override_failure_message(
		"Falling player must lerp Dust 76 velocity.Y toward player velocity by 0.04").is_equal_approx(
		24.0, 0.01)
	# Dust 76 fadeIn != 0 gates the falling-player velocity lerp but not position shift.
	events.ClearWeatherParticlesForTest()
	events.AddSnowParticleWithFadeInForTest(probe, 1.0, Vector2(0.0, 0.0), 0.5)
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(events.FirstSnowDustVelocityForTest.y).override_failure_message(
		"Dust 76 fadeIn must skip falling-player velocity lerp").is_equal_approx(0.0, 0.0001)
	player.velocity = Vector3.ZERO

	# 4. Deerclops modifier: chance /= 20, num4 /= 3, spawn scale -0.5.
	events.SnowTileCountOverrideForTest = 6000
	events.SnowTileBlockingOverrideForTest = 0
	events.StopRain(true)
	events.DeerclopsSnowOverrideForTest = 1
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	var vw := get_viewport().get_visible_rect().size.x
	var num4_deer := int(floor(500.0 * vw / 1920.0))
	num4_deer /= 3
	assert_float(float(events.SnowDustSpawnChanceForTest)).is_equal_approx(1.0 / 20.0, 0.0001)
	assert_int(int(events.SnowDustTargetCountForTest)).override_failure_message(
		"Deerclops num4 /= 3 then ceil(num4*1.1)").is_equal(int(ceil(num4_deer * 1.1)))
	events.ClearWeatherParticlesForTest()
	assert_bool(events.SpawnSnowParticleForTest()).is_true()
	var deer_scale := float(events.FirstSnowDustScaleForTest)
	assert_bool(deer_scale >= 0.3 - 0.001 and deer_scale <= 0.7 + 0.001).override_failure_message(
		"Deerclops Dust 76 spawn scale must be base 0.8..1.2 minus 0.5, got %.3f" % deer_scale).is_true()
	events.DeerclopsSnowOverrideForTest = 0
	events.ClearWeatherParticlesForTest()
	assert_bool(events.SpawnSnowParticleForTest()).is_true()
	var normal_scale := float(events.FirstSnowDustScaleForTest)
	assert_bool(normal_scale >= 0.8 - 0.001 and normal_scale <= 1.2 + 0.001).is_true()

	# 5. SceneState Deerclops smoothed blizzard effect halves intensity/opacity.
	events.DeerclopsSnowOverrideForTest = 0
	events.SnowTileCountOverrideForTest = 0
	events.StopRain(true)
	events.StartRain(true, 1.0)
	events.SetBlizzardForTest(true)
	events.AdvanceWeatherOverlayForTest(1.0)
	var base_intensity := float(events.StormNoiseFilterIntensity)
	var base_filter := float(events.StormNoiseFilterOpacity)
	assert_float(float(events.DeerclopsBlizzardEffectForTest)).is_equal_approx(0.0, 0.0001)
	events.DeerclopsSnowOverrideForTest = 1
	events.AdvanceWeatherOverlayForTest(5.0)
	assert_float(float(events.DeerclopsBlizzardEffectForTest)).override_failure_message(
		"Deerclops blizzard effect must MoveTowards 1 at 0.003333/tick (5s=300 ticks)").is_equal_approx(1.0, 0.001)
	assert_float(float(events.StormNoiseFilterIntensity)).is_equal_approx(base_intensity * 0.5, 0.002)
	assert_float(float(events.StormNoiseFilterOpacity)).is_equal_approx(base_filter * 0.5, 0.002)
	events.DeerclopsSnowOverrideForTest = 0
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	# 6. Dust 76 generic rotation += velocity.X*0.5/tick and screen-bottom removal.
	var overlay = events.get_node("WeatherOverlayLayer/WeatherOverlay")
	events.SnowTileCountOverrideForTest = 0
	events.SnowTileBlockingOverrideForTest = 0
	events.ClearWeatherParticlesForTest()
	events.AddSnowParticleForTest(probe, 1.0, Vector2(600.0, 0.0))
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(float(overlay.FirstSnowDustRotationForTest)).override_failure_message(
		"Dust 76 rotation += velocity.X px/tick * 0.5; 600 px/s = 10 px/tick -> 5 rad").is_equal_approx(
			5.0, 0.001)
	events.ClearWeatherParticlesForTest()
	var overlay_size: Vector2 = overlay.size
	events.AddSnowParticleForTest(Vector2(overlay_size.x * 0.5, overlay_size.y + 1.0),
		1.0, Vector2.ZERO)
	events.AddSnowParticleForTest(Vector2(overlay_size.x * 0.5, overlay_size.y - 20.0),
		1.0, Vector2.ZERO)
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(int(events.SnowDustCountForTest)).override_failure_message(
		"Dust 76 below the screen bottom must be removed; particle above stays").is_equal(1)
	events.SnowTileCountOverrideForTest = -1
	events.SnowTileBlockingOverrideForTest = -1
	events.ClearWeatherParticlesForTest()
	await Helper.dispose_world(self, world)


func test_cloud_background_surface_gate_and_blizzard_strength_scaling() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	events.CoinRainLuckRollOverrideForTest = 1
	events.StartRain(true, 0.5)
	events.SetCloudBackgroundForTest(1000.0, 0.0)
	cycle.CurrentDepth = 2 # Cavern
	events.AdvanceWeatherAtmosphere(10.0)
	assert_float(float(events.CloudBackgroundActiveTicks)).is_equal_approx(800.0, 0.01)
	assert_float(float(events.CloudBackgroundAlpha)).override_failure_message(
		"DrawSurfaceBG only eases cloudBGAlpha while surface background is visible").is_equal(0.0)
	cycle.CurrentDepth = 0 # Surface
	events.AdvanceWeatherAtmosphere(10.0)
	assert_float(float(events.CloudBackgroundActiveTicks)).is_equal_approx(600.0, 0.01)
	assert_float(float(events.CloudBackgroundAlpha)).is_equal_approx(0.3, 0.002)

	# SceneState blizzard visual strength: min(1, cloudAlpha*2)*outsideWeatherEffectIntensity.
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.StopRain(true)
	events.StartRain(true, 0.25)
	events.SetBlizzardForTest(true)
	await get_tree().create_timer(0.12).timeout
	assert_bool(bool(events.BlizzardActive)).is_true()
	assert_float(float(events.BlizzardOverlayStrength)).override_failure_message(
		"cloudAlpha 0.25 -> blizzard overlay strength 0.5").is_equal_approx(0.5, 0.02)
	events.StartRain(true, 0.7)
	await get_tree().create_timer(0.12).timeout
	assert_float(float(events.BlizzardOverlayStrength)).override_failure_message(
		"cloudAlpha >= 0.5 -> blizzard overlay strength clamps to 1").is_equal_approx(1.0, 0.02)
	events.SetBlizzardForTest(false)
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = -1
	await Helper.dispose_world(self, world)


func test_color_of_the_skies_and_storm_sky_opacity_fades() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	events.set_process(false)
	cycle.TimeFrozen = true
	cycle.ForceVisualBiomeForTest("Forest")
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetLightningFlashForTest(0.0, false)
	cycle.SolarEclipseLight = 0.0
	if bool(events.IsBloodMoon):
		events.EndBloodMoon()

	# Main.SetBackColor ColorOfTheSkies: noon/day is white (255,255,255).
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(600.0)
	assert_float(float(cycle.ColorOfTheSkies.r)).is_equal_approx(1.0, 0.001)
	assert_float(float(cycle.ColorOfTheSkies.g)).is_equal_approx(1.0, 0.001)
	assert_float(float(cycle.ColorOfTheSkies.b)).is_equal_approx(1.0, 0.001)
	# Midnight minimal light from GetMoonPhase: phase 0 Full=19, phase 4 Empty=11.
	cycle.SetMinutes(0.0)
	assert_float(float(cycle.ColorOfTheSkies.r)).override_failure_message(
		"Full moon minimalLight 19/255").is_equal_approx(19.0 / 255.0, 0.002)
	cycle.SetMoonPhaseForTest(4)
	cycle.SetMinutes(0.0)
	assert_float(float(cycle.ColorOfTheSkies.r)).override_failure_message(
		"Empty moon minimalLight 11/255").is_equal_approx(11.0 / 255.0, 0.002)
	# Cloud alpha darkening at surface: 1 - cloudAlpha*0.9*atmo.
	cycle.SetMoonPhaseForTest(0)
	events.CoinRainLuckRollOverrideForTest = 1
	events.StartRain(true, 0.5)
	cycle.SetMinutes(600.0)
	assert_float(float(cycle.ColorOfTheSkies.r)).override_failure_message(
		"cloudAlpha 0.5 must darken ColorOfTheSkies to 0.55").is_equal_approx(0.55, 0.01)
	# Eclipse: R/G/B * (1-0.925/0.96/1.0) with 20/255 and 10/255 floors.
	events.StopRain(true)
	cycle.SetMinutes(600.0)
	cycle.SolarEclipseLight = 1.0
	cycle.SetMinutes(600.0)
	assert_float(float(cycle.ColorOfTheSkies.r)).is_equal_approx(20.0 / 255.0, 0.005)
	assert_float(float(cycle.ColorOfTheSkies.g)).is_equal_approx(10.0 / 255.0, 0.005)
	assert_float(float(cycle.ColorOfTheSkies.b)).is_equal_approx(0.0, 0.005)
	cycle.SolarEclipseLight = 0.0
	cycle.SetMinutes(600.0)

	# BlizzardSky opacity fades at 1 per second; output strength is min(1, cloudAlpha*2).
	events.StartRain(true, 0.5)
	events.SetBlizzardForTest(true)
	events.AdvanceWeatherOverlayForTest(0.25)
	assert_float(float(events.BlizzardSkyOpacity)).override_failure_message(
		"BlizzardSky opacity must fade in at 1/s").is_equal_approx(0.25, 0.01)
	assert_float(float(events.BlizzardOverlayStrength)).is_equal_approx(1.0, 0.001)
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_float(float(events.BlizzardSkyOpacity)).is_equal_approx(1.0, 0.001)
	# SceneState Blizzard filter: opacity = min(1,cloudAlpha*2)*effectOpacity;
	# intensity = 0.4*min(1,cloudAlpha*2)*0.9 + 0.1. CloudAlpha=0.5 -> strength 1.
	assert_bool(bool(events.StormNoiseFilterVisible)).override_failure_message(
		"Blizzard noise filter must be visible during blizzard").is_true()
	assert_float(float(events.StormNoiseFilterOpacity)).override_failure_message(
		"Blizzard filter opacity must be strength*effectOpacity=1").is_equal_approx(1.0, 0.002)
	assert_float(float(events.StormNoiseFilterIntensity)).override_failure_message(
		"Blizzard filter intensity must be 0.4*1*0.9+0.1=0.46").is_equal_approx(0.46, 0.002)
	assert_bool(events.StormNoiseFilterPosition != Vector2.ZERO).is_true()
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.AdvanceWeatherOverlayForTest(0.4)
	assert_float(float(events.BlizzardSkyOpacity)).override_failure_message(
		"BlizzardSky opacity must fade out at 1/s").is_equal_approx(0.6, 0.01)
	# cloudAlpha is 0 after instant StopRain -> strength=0 hides blizzard filter.
	assert_bool(bool(events.StormNoiseFilterVisible)).is_false()
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_float(float(events.BlizzardSkyOpacity)).is_equal_approx(0.0, 0.001)

	# SandstormSky opacity fades at 1/s; SceneState filter opacity = min(1, severity*1.5).
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	events.AdvanceWeatherOverlayForTest(0.5)
	assert_float(float(events.SandstormSkyOpacity)).override_failure_message(
		"SandstormSky opacity must fade in at 1/s").is_equal_approx(0.5, 0.01)
	assert_float(float(events.SandstormOverlayStrength)).is_equal_approx(
		minf(1.0, float(events.SandstormSeverity) * 1.5), 0.001)
	# SceneState Sandstorm filter: opacity = min(1,severity*1.5)*effectOpacity;
	# intensity = 0.4*min(1,severity).
	var severity_f: float = float(events.SandstormSeverity)
	assert_bool(bool(events.StormNoiseFilterVisible)).override_failure_message(
		"Sandstorm noise filter must be visible in zone").is_true()
	assert_float(float(events.StormNoiseFilterOpacity)).override_failure_message(
		"Sandstorm filter opacity must be min(1,severity*1.5)*skyOpacity").is_equal_approx(
		0.5 * minf(1.0, severity_f * 1.5), 0.002)
	assert_float(float(events.StormNoiseFilterIntensity)).override_failure_message(
		"Sandstorm filter intensity must be 0.4*min(1,severity)").is_equal_approx(
		0.4 * minf(1.0, severity_f), 0.002)
	assert_bool(events.StormNoiseFilterPosition != Vector2.ZERO).is_true()
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.AdvanceWeatherOverlayForTest(0.25)
	assert_float(float(events.SandstormSkyOpacity)).override_failure_message(
		"SandstormSky opacity must fade out at 1/s").is_equal_approx(0.25, 0.01)
	events.AdvanceWeatherOverlayForTest(0.5)
	assert_float(float(events.SandstormSkyOpacity)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(events.StormNoiseFilterVisible)).is_false()
	events.CoinRainLuckRollOverrideForTest = -1
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_sandstorm_emit_dust_target_wind_gate_and_lifetime() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.AdvanceWeatherOverlayForTest(1.0)

	# Vanilla Sandstorm.UpdateTime severity trigger is random per tick
	# (rand.Next(18000)==0), not a fixed 18000-tick accumulator.
	events.SandstormSeverityRollOverrideForTest = 1.0
	var intent_changes := int(events.SandstormSeverityIntentChangeCount)
	events.AdvanceWeatherAtmosphere(400.0)
	assert_int(int(events.SandstormSeverityIntentChangeCount)).override_failure_message(
		"Failed severity roll must not change intentions after 24000 ticks").is_equal(intent_changes)
	assert_float(events.SandstormSeverityIntentChanceForTest(1.0)).is_equal_approx(
		1.0 - pow(1.0 - 1.0 / 18000.0, 60.0), 0.00001)
	assert_float(events.SandstormSeverityIntentChanceForTest(400.0)).is_equal_approx(
		1.0 - pow(1.0 - 1.0 / 18000.0, 24000.0), 0.0001)
	events.SandstormSeverityRollOverrideForTest = 0.0
	events.AdvanceWeatherAtmosphere(1.0 / 60.0)
	assert_int(int(events.SandstormSeverityIntentChangeCount)).override_failure_message(
		"Successful severity roll must call ChangeSeverityIntentions").is_equal(
			intent_changes + 1)
	events.SandstormSeverityRollOverrideForTest = 1.0

	events.SandstormDesertTileCountOverrideForTest = 1500
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	# Vanilla Sandstorm.EmitDust returns immediately when |windSpeedCurrent| < 0.01.
	events.SetWindForTest(0.0, 0.0)
	events.AdvanceWeatherOverlayForTest(0.1)
	assert_int(int(events.SandstormDustTargetCount)).override_failure_message(
		"Sandstorm dust must not emit below 0.01 wind").is_equal(0)
	assert_int(int(events.WeatherParticleCount)).is_equal(0)

	# Target ~= 1000*(screenWidth/1920)*(gfxQuality*0.5+0.5) + 100*(screenWidth/1920)
	# = 1100*screenWidth/1920 at gfxQuality=1.
	events.SetWindForTest(0.7, 0.7)
	events.AdvanceWeatherOverlayForTest(0.1)
	var expected_target := maxi(1, int(round(
		1100.0 * get_viewport().get_visible_rect().size.x / 1920.0)))
	assert_int(int(events.SandstormDustTargetCount)).override_failure_message(
		"Sandstorm dust target should be 1100*screenWidth/1920, got %d expected %d" % [
			int(events.SandstormDustTargetCount), expected_target]).is_equal(expected_target)
	assert_int(int(events.WeatherParticleCount)).is_greater(0)

	# When ShowSandstormVisuals turns off, Dust 268 scales down 0.05/tick (3/s) and dies.
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_int(int(events.SandstormDustTargetCount)).is_equal(0)
	assert_int(int(events.WeatherParticleCount)).is_equal(0)
	events.SandstormDesertTileCountOverrideForTest = -1
	await Helper.dispose_world(self, world)


func test_sandstorm_emit_dust_attempts_wall_and_dust268_collision() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.ClearWeatherParticlesForTest()

	# 1. EmitDust attempt counts and probability divisors from vanilla formulas.
	events.SandstormDesertTileCountOverrideForTest = 1500
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	var severity := float(events.SandstormSeverity)
	assert_float(severity).is_greater(0.0)
	events.SandstormTileBlockingOverrideForTest = 1
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(events.SandstormPassDivisorForTest).override_failure_message(
		"desert count 1500 -> int(2000/1500)=1 -> rand.Next(1) always 0").is_equal(0)
	assert_int(events.SandstormMaxExtraDustForTest).override_failure_message(
		"value=1 -> amount=1 -> maxValue2=10").is_equal(10)
	assert_int(events.SandstormEmitAttemptCountForTest).override_failure_message(
		"EmitDust attempts per tick = ceil(20*Severity)").is_equal(int(ceil(20.0 * severity)))
	assert_int(events.SandDustCountForTest).override_failure_message(
		"Blocking override must reject all dust spawns").is_equal(0)
	events.SandstormTileBlockingOverrideForTest = 0
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(events.SandDustCountForTest).override_failure_message(
		"Unblocked EmitDust must spawn Dust 268 within the num9 budget").is_greater(0)
	assert_float(events.FirstSandDustScaleForTest).override_failure_message(
		"EmitDust fadeIn > 0 first tick: 0.9 +0.01 type branch +0.03 fadeIn block = 0.94").is_equal_approx(
			0.94, 0.001)
	# desert count 200 -> int(2000/200)=10 -> divisor 10/4=2, value .77 -> maxValue2=1.
	events.ClearWeatherParticlesForTest()
	events.SandstormDesertTileCountOverrideForTest = 200
	events.SandstormTileBlockingOverrideForTest = 1
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(events.SandstormPassDivisorForTest).is_equal(2)
	assert_int(events.SandstormMaxExtraDustForTest).is_equal(1)

	# 2. Per-pixel tile lookup: InWorld margin, wall blocks, active block does not.
	events.SandstormTileBlockingOverrideForTest = -1
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	var viewport_size := get_viewport().get_visible_rect().size
	var probe := Vector2(viewport_size.x * 0.5, viewport_size.y * 0.25) + Vector2(0.5, 0.5)
	var cell: Vector3i = events.SnowScreenPointCellForTest(probe)
	var tool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE
	tool.set_voxel(cell, 0)
	assert_bool(events.IsSandstormSpawnBlockedForTest(probe)).is_false()
	tool.set_voxel(cell, int(world.GetBlockModel("Stone")))
	assert_bool(events.IsSandstormSpawnBlockedForTest(probe)).override_failure_message(
		"EmitDust only checks tile.wall; an active solid tile does not block").is_false()
	assert_bool(world.Walls.PlaceWall(cell - Vector3i(1, 0, 0), Vector3i(1, 0, 0), "WoodWall")).is_true()
	assert_bool(events.IsSandstormSpawnBlockedForTest(probe)).override_failure_message(
		"tile.wall != 0 must reject EmitDust spawn").is_true()
	world.Walls.RemoveWall(cell - Vector3i(1, 0, 0), Vector3i(1, 0, 0))
	assert_bool(events.IsSandstormSpawnBlockedForTest(probe + Vector2(100000.0, 100000.0))).override_failure_message(
		"WorldGen.InWorld(x,y,10) must reject far out-of-world spawn points").is_true()
	tool.set_voxel(cell, 0)

	# 3. Dust 268 update: solid collision scale*0.9 velocity*0.25, else sine Y.
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.SetWindForTest(0.0, 0.0)
	events.ClearWeatherParticlesForTest()
	# Vanilla Dust.Update moves position += velocity BEFORE the type branch, so
	# these 10 px/tick dust particles collide at probe + (0, 10), not at probe.
	var collision_cell: Vector3i = events.SnowRawScreenPointCellForTest(
		probe + Vector2(0.0, 10.0))
	tool.set_voxel(collision_cell, int(world.GetBlockModel("Stone")))
	events.AddSandParticleForTest(probe, 1.0, Vector2(0.0, 600.0))
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(events.FirstSandDustScaleForTest).override_failure_message(
		"Dust 268 collision at moved position: (1.0 + 0.01) * 0.9 - 0.01 = 0.899").is_equal_approx(0.899, 0.0005)
	assert_float(events.FirstSandDustVelocityForTest.y).override_failure_message(
		"Dust 268 collision: 600 * 1.0050251 * 0.25 = 150.75").is_equal_approx(150.7538, 0.05)
	tool.set_voxel(collision_cell, 0)
	events.ClearWeatherParticlesForTest()
	events.AddSandParticleForTest(probe, 1.0, Vector2(0.0, 600.0))
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_float(events.FirstSandDustScaleForTest).override_failure_message(
		"Open air Dust 268: +0.01 type branch and -0.01 generic tail = net 1.0").is_equal_approx(1.0, 0.0005)
	var expected_sine_y := (sin(probe.x * 0.004398) * 2.0 + 3.0) * 60.0
	assert_float(events.FirstSandDustVelocityForTest.y).override_failure_message(
		"Open air Dust 268 velocity.Y = (sin(X*0.004398)*2+3) px/tick").is_equal_approx(
			expected_sine_y, 0.1)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SandstormDesertTileCountOverrideForTest = -1
	events.SandstormTileBlockingOverrideForTest = -1
	events.ClearWeatherParticlesForTest()
	await Helper.dispose_world(self, world)


func test_background_style_desert_variants_transitions_and_gfx_quality() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var terrain = world.get_node("Terrarin")
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.ClearWeatherParticlesForTest()
	var saved_pos := player.global_position
	var local_pos: Vector3 = terrain.to_local(saved_pos)

	# 1. Preferred background style biome/forest band mapping.
	cycle.ForceVisualBiomeForTest("Forest")
	var half := float(events.ForestBackgroundHalfWidthForTest)
	# Seed-derived Medium treeX boundaries: WorldGen.RandomizeTreeStyle ranges
	# treeX[0]=0.134..0.534, treeX[1]=0.467..0.867, treeX[2]=maxTilesX.
	var b0 := float(events.ForestTreeBoundaryNormalizedForTest(0))
	var b1 := float(events.ForestTreeBoundaryNormalizedForTest(1))
	var b2 := float(events.ForestTreeBoundaryNormalizedForTest(2))
	assert_bool(b0 >= 0.134 - 0.0001 and b0 <= 0.534 + 0.0001).override_failure_message(
		"Medium treeX[0] normalized must be 0.134..0.534, got %.4f" % b0).is_true()
	assert_bool(b1 >= 0.467 - 0.0001 and b1 <= 0.867 + 0.0001).override_failure_message(
		"Medium treeX[1] normalized must be 0.467..0.867, got %.4f" % b1).is_true()
	assert_float(b2).is_equal_approx(1.0, 0.0001)
	events.SetForestTreeBoundariesForTest(0.3, 0.45, 0.7)
	for band in [[0.2, 0], [0.4, 10], [0.6, 11], [0.8, 12]]:
		var lx := -half + float(band[0]) * 2.0 * half
		player.global_position = terrain.to_global(Vector3(lx, local_pos.y, local_pos.z))
		assert_int(events.PreferredBackgroundStyleForTest()).override_failure_message(
			"Forest norm X %.2f must select forest bgStyle %d" % [band[0], band[1]]).is_equal(int(band[1]))
	events.ClearForestTreeBoundariesForTest()
	events.ClearSceneMetricsTileCountsForTest()
	for pair in [["Snow", 7], ["Desert", 2], ["Ocean", 4], ["Jungle", 3],
			["Corruption", 1], ["Crimson", 8], ["Hallow", 6], ["GlowingMushroom", 9]]:
		cycle.ForceVisualBiomeForTest(str(pair[0]))
		player.global_position = saved_pos
		assert_int(events.PreferredBackgroundStyleForTest()).override_failure_message(
			"Biome %s must prefer bgStyle %d" % [pair[0], pair[1]]).is_equal(int(pair[1]))
	# Mixed SceneMetrics biome priority overrides the visual biome label:
	# ZoneGlowshroom > ZoneDesert > ZoneHallow > ZoneCorrupt > ZoneCrimson >
	# ZoneJungle > ZoneSnow > forest treeX variants (vanilla branch order).
	cycle.ForceVisualBiomeForTest("Forest")
	events.ClearSceneMetricsTileCountsForTest()
	events.SetSceneMetricsMixedTileCountsForTest(140, 0, 0, 0)
	assert_bool(bool(events.SceneZoneJungle)).is_true()
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(3)
	events.SetSceneMetricsMixedTileCountsForTest(139, 0, 0, 0)
	assert_bool(bool(events.SceneZoneJungle)).is_false()
	assert_bool(events.PreferredBackgroundStyleForTest() != 3).is_true()
	events.SetSceneMetricsMixedTileCountsForTest(140, 100, 0, 0)
	assert_bool(bool(events.SceneZoneGlowshroom)).is_true()
	assert_int(events.PreferredBackgroundStyleForTest()).override_failure_message(
		"ZoneGlowshroom must outrank ZoneJungle/ZoneDesert/ZoneHallow").is_equal(9)
	events.SetSceneMetricsMixedTileCountsForTest(140, 99, 0, 0)
	assert_bool(events.PreferredBackgroundStyleForTest() != 9).is_true()
	events.SetSceneMetricsMixedTileCountsForTest(0, 0, 28, 12)
	assert_bool(bool(events.SceneZoneGraveyard)).is_true()
	assert_int(int(events.EffectiveSunflowerTileCount)).is_equal(12)
	events.ClearSceneMetricsMixedTileCountsForTest()
	assert_bool(bool(events.SceneZoneGraveyard)).is_false()

	# Vanilla AggregateTileCounts normalizes Evil/Blood/Holy overlap.
	var norm_counts: Vector3i = events.NormalizeSceneMetricCountsForTest(500, 400, 300)
	assert_int(norm_counts.x).is_equal(200)
	assert_int(norm_counts.y).is_equal(100)
	assert_int(norm_counts.z).is_equal(0)
	# ZoneBeach branches: Hallow 6; Corrupt 1 unless Blood>Evil => 8; Crimson 8;
	# otherwise HoneyBlockCount<=400 => Ocean 4 else Jungle 3.
	cycle.ForceVisualBiomeForTest("Ocean")
	events.SetSceneMetricsTileCountsForTest(0, 0, 0, 400)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(4)
	events.SetSceneMetricsTileCountsForTest(0, 0, 0, 401)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(3)
	events.SetSceneMetricsTileCountsForTest(400, 100, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(1)
	events.SetSceneMetricsTileCountsForTest(400, 500, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(8)
	events.SetSceneMetricsTileCountsForTest(0, 400, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(8)
	events.SetSceneMetricsTileCountsForTest(0, 0, 125, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(6)
	# Desert mixed tile groups use Zone*/normalized counts: corrupt 5, crimson 14,
	# hallow 13, normal 2.
	cycle.ForceVisualBiomeForTest("Desert")
	events.SetSceneMetricsTileCountsForTest(400, 100, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(5)
	events.SetSceneMetricsTileCountsForTest(0, 400, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(14)
	events.SetSceneMetricsTileCountsForTest(0, 0, 400, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(13)
	events.SetSceneMetricsTileCountsForTest(0, 0, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(2)
	cycle.ForceVisualBiomeForTest("Corruption")
	events.SetSceneMetricsTileCountsForTest(400, 500, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(8)
	events.SetSceneMetricsTileCountsForTest(400, 0, 0, 0)
	assert_int(events.PreferredBackgroundStyleForTest()).is_equal(1)
	events.ClearSceneMetricsTileCountsForTest()

	# 2. bgDelay transitions: non-forest limit 30, forest limit 60.
	cycle.ForceVisualBiomeForTest("Desert")
	player.global_position = saved_pos
	events.SetBackgroundStyleForTest(0, 0.0)
	events.AdvanceBackgroundStyleForTest(0.5) # 30 ticks, needs > 30
	assert_int(events.BackgroundStyle).is_equal(0)
	assert_float(events.BackgroundDelay).is_equal_approx(30.0, 0.1)
	events.AdvanceBackgroundStyleForTest(0.05)
	assert_int(events.BackgroundStyle).is_equal(2)
	assert_float(events.BackgroundDelay).is_equal_approx(-60.0, 0.1)
	cycle.ForceVisualBiomeForTest("Forest")
	events.SetForestTreeBoundariesForTest(0.2, 0.45, 0.9)
	player.global_position = terrain.to_global(Vector3(10.0, local_pos.y, local_pos.z))
	events.SetForestTreeBackgroundForTest(0, 0)
	events.SetForestTreeBackgroundForTest(11, 1)
	events.SetBackgroundStyleForTest(0, 0.0)
	events.AdvanceBackgroundStyleForTest(1.0) # 60 ticks, needs > 60
	assert_int(events.BackgroundStyle).is_equal(0)
	assert_float(events.BackgroundDelay).is_equal_approx(60.0, 0.1)
	events.AdvanceBackgroundStyleForTest(0.05)
	assert_int(events.BackgroundStyle).is_equal(11)
	assert_float(events.BackgroundDelay).is_equal_approx(0.0, 0.001)
	# Initial forest treeBG groups are four distinct values (RandomizeBackgrounds).
	events.ClearForestTreeBackgroundOverridesForTest()
	var distinct_groups := {}
	for forest_style in [0, 10, 11, 12]:
		distinct_groups[int(events.GetForestTreeBackgroundForStyle(forest_style))] = true
	assert_int(distinct_groups.size()).override_failure_message(
		"Forest styles 0/10/11/12 must start with four distinct treeBG groups").is_equal(4)
	# Same treeBG group: DrawBG switches bgStyle immediately in the same call.
	events.SetForestTreeBackgroundForTest(0, 4)
	events.SetForestTreeBackgroundForTest(11, 4)
	events.SetBackgroundStyleForTest(0, 0.0)
	events.AdvanceBackgroundStyleForTest(1.0 / 60.0)
	assert_int(events.BackgroundStyle).override_failure_message(
		"Same GetCurrentBackgroundOfStyle forest transition must switch immediately").is_equal(11)
	assert_float(events.BackgroundDelay).is_equal_approx(0.0, 0.001)
	events.ClearForestTreeBackgroundOverridesForTest()
	events.ClearForestTreeBoundariesForTest()

	# 3. ShowSandstormVisuals: bgStyle must be desert variant and bgDelay < 50.
	player.global_position = saved_pos
	events.SetBackgroundStyleForTest(0, 0.0)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	assert_bool(events.ShowSandstormVisualsForTest).is_true()
	events.SetBackgroundStyleForTest(0, 0.0)
	assert_bool(events.ShowSandstormVisualsForTest).override_failure_message(
		"Non-desert bgStyle must hide ShowSandstormVisuals").is_false()
	events.SetBackgroundStyleForTest(2, 50.0)
	assert_bool(events.ShowSandstormVisualsForTest).override_failure_message(
		"bgDelay >= 50 must hide ShowSandstormVisuals").is_false()
	events.SetBackgroundStyleForTest(2, 49.0)
	assert_bool(events.ShowSandstormVisualsForTest).is_true()
	events.SetBackgroundStyleForTest(2, 0.0)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetBackgroundStyleForTest(0, 0.0)

	# 4. gfxQuality affects snowing cap, Rain.NewRain cap and Sandstorm budget.
	events.GfxQualityOverrideForTest = 0.0
	var viewport_width := get_viewport().get_visible_rect().size.x
	var num4 := int(floor(500.0 * viewport_width / 1920.0))
	var snow_limit_gfx0 := num4 * 0.5 + num4 * 0.1
	events.SnowTileBlockingOverrideForTest = 0
	events.SnowTileCountOverrideForTest = 6000
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(events.SnowDustTargetCountForTest).override_failure_message(
		"Snow cap uses num4*(gfxQuality*0.5+0.5)+num4*0.1").is_equal(int(ceil(snow_limit_gfx0)))
	events.SnowTileBlockingOverrideForTest = -1
	events.SnowTileCountOverrideForTest = -1

	events.RainViewportWidthOverrideForTest = 1920.0
	events.RainAnyDangerOverrideForTest = 0
	events.RainGroundCollisionDisabledForTest = true
	events.SetBackgroundStyleForTest(0, 0.0)
	events.StartRain(true, 1.0)
	for _i in range(12):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.ActiveVisibleRainDropCount).override_failure_message(
		"gfxQuality 0 Rain.NewRain cap factor (1+0)/2=0.5 -> 375 drops").is_equal(375)
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	events.RainViewportWidthOverrideForTest = -1.0
	events.RainAnyDangerOverrideForTest = -1
	events.RainGroundCollisionDisabledForTest = false

	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.SetWindForTest(0.7, 0.7)
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	var sand_num7 := 1000.0 * viewport_width / 1920.0
	var sand_target_gfx0 := maxi(1, int(round(sand_num7 * 0.5 + sand_num7 * 0.1)))
	assert_int(events.SandstormDustTargetCount).override_failure_message(
		"gfxQuality 0 Sandstorm budget = num7*(0.5)+num7*0.1").is_equal(sand_target_gfx0)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.GfxQualityOverrideForTest = 1.0
	events.ClearWeatherParticlesForTest()
	await Helper.dispose_world(self, world)


func test_scene_state_aurora_heat_distortion_dust_density_and_auto_gfx() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var terrain = world.get_node("Terrarin")
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.ClearWeatherParticlesForTest()
	var saved_pos := player.global_position
	var local_pos: Vector3 = terrain.to_local(saved_pos)

	# 1. SceneState Aurora: snow biome && night && !(StormEffects && Blizzard) && graveyard<0.5.
	events.SetBlizzardForTest(false)
	events.SnowTileCountOverrideForTest = 6000
	events.SnowTileBlockingOverrideForTest = 1
	cycle.TimeFrozen = true
	cycle.SetMinutes(0.0)
	cycle.SetMoonPhaseForTest(0)
	assert_bool(events.AuroraActive).override_failure_message(
		"Snow biome night without blizzard/graveyard must show Aurora").is_true()
	# 1a. Vanilla AuroraSky.Update opacity fade (in 0.3/s to 1; out 0.5/s, clears < 0).
	events.ResetAuroraOverlayForTest()
	assert_bool(bool(events.AuroraOverlayActiveForTest)).is_false()
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_bool(bool(events.AuroraOverlayActiveForTest)).is_true()
	assert_bool(bool(events.AuroraOverlayLeavingForTest)).is_false()
	assert_float(float(events.AuroraOverlayOpacityForTest)).is_equal_approx(0.3, 0.001)
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_float(float(events.AuroraOverlayOpacityForTest)).is_equal_approx(0.6, 0.001)
	events.AdvanceWeatherOverlayForTest(3.0)
	assert_float(float(events.AuroraOverlayOpacityForTest)).is_equal_approx(1.0, 0.001)
	# 1b. Night-edge remap: fade in 0..180 ticks, fade out num-180..num; day returns 0.
	assert_float(float(events.AuroraVanillaNightTimeForTest(0.0))).is_equal_approx(16200.0, 0.001)
	assert_float(float(events.AuroraVanillaNightTimeForTest(1170.0))).is_equal_approx(0.0, 0.001)
	assert_float(float(events.AuroraVanillaNightTimeForTest(1440.0))).is_equal_approx(16200.0, 0.001)
	assert_float(float(events.AuroraVanillaNightTimeForTest(269.0))).is_equal_approx(32340.0, 0.001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(0.0, 1.0))).is_equal_approx(1.0, 0.0001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(1170.0, 1.0))).is_equal_approx(0.0, 0.0001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(1172.0, 1.0))).is_equal_approx(2.0 / 3.0, 0.001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(1173.0, 1.0))).is_equal_approx(1.0, 0.0001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(268.0, 1.0))).is_equal_approx(2.0 / 3.0, 0.001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(269.0, 1.0))).is_equal_approx(1.0 / 3.0, 0.001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(270.0, 1.0))).is_equal_approx(0.0, 0.0001)
	assert_float(float(events.ComputeAuroraDrawOpacityForTest(600.0, 1.0))).is_equal_approx(0.0, 0.0001)
	# 1c. MoonPhase gating/ribbon count/saturation/opacity scale from AuroraSky.DrawAuroraSky.
	var expected_ribbons := [3, 2, 3, 0, 3, 2, 0, 3]
	for phase in range(8):
		assert_int(int(events.AuroraRibbonCountForMoonPhaseForTest(phase))).override_failure_message(
			"Moon phase %d ribbon count" % phase).is_equal(int(expected_ribbons[phase]))
		assert_float(float(events.AuroraSaturationForMoonPhaseForTest(phase))).is_equal_approx(
			0.5 if phase == 5 or phase == 7 else 1.0, 0.0001)
		assert_float(float(events.AuroraOpacityScaleForMoonPhaseForTest(phase))).is_equal_approx(
			0.5 if phase == 2 or phase == 7 else 1.0, 0.0001)
	cycle.SetMoonPhaseForTest(3)
	assert_int(int(events.AuroraOverlayRibbonCountForTest)).is_equal(0)
	cycle.SetMoonPhaseForTest(7)
	assert_int(int(events.AuroraOverlayRibbonCountForTest)).is_equal(3)
	assert_float(float(events.AuroraOverlaySaturationForTest)).is_equal_approx(0.5, 0.0001)
	assert_float(float(events.AuroraOverlayOpacityScaleForTest)).is_equal_approx(0.5, 0.0001)
	cycle.SetMoonPhaseForTest(0)
	assert_int(int(events.AuroraOverlayRibbonCountForTest)).is_equal(3)
	assert_bool(bool(events.AuroraLayerReadyForTest)).is_true()
	assert_bool(bool(events.AuroraViewportReadyForTest)).is_true()
	assert_object(events.AuroraNoiseTextureForTest).is_not_null()
	assert_object(events.AuroraShapeTextureForTest).is_not_null()
	var aurora_shader_code := str(events.AuroraShaderCodeForTest)
	assert_bool(aurora_shader_code.contains("noise_tex")).is_true()
	assert_bool(aurora_shader_code.contains("shape_tex")).is_true()
	# Round 76: exact PixelShader.effect shader 5 (Aurora) + PRES block.
	assert_bool(bool(events.AuroraRibbonLayersReadyForTest)).is_true()
	assert_bool(aurora_shader_code.contains("uniform vec3 u_color")).is_true()
	assert_bool(aurora_shader_code.contains("uniform float u_opacity")).is_true()
	assert_bool(aurora_shader_code.contains("u_shader_specific_data")).is_true()
	for key in ["2.0 * u_time + u_shader_specific_data.y",
			"-0.01 * preshader_phase", "0.01 * preshader_phase",
			"-0.02 * preshader_phase", "0.02 * preshader_phase",
			"zdist * 20.0 + c2", "zdist * 6.0 + c0",
			"hi3 * -0.7 + 1.0", "1.0 - lo4", "pow(shape, 1.2)",
			"l1b * 0.9 + 0.1", "l2b * 0.7 + 0.3",
			"aurora_saturate(width_ratio * 3.0)",
			"clamp(vertex_rgb * u_shader_specific_data.x"]:
		assert_bool(aurora_shader_code.contains(key)).override_failure_message(
			"Aurora shader missing PixelShader.effect shader 5 / PRES formula: %s" % key).is_true()
	# Vanilla AuroraSky.DrawAuroraSky per-ribbon UseShaderSpecificData.
	var full_sd0: Vector4 = events.AuroraShaderSpecificDataForMoonPhaseForTest(0, 0)
	var full_sd1: Vector4 = events.AuroraShaderSpecificDataForMoonPhaseForTest(0, 1)
	var half_left_sd0: Vector4 = events.AuroraShaderSpecificDataForMoonPhaseForTest(2, 0)
	var half_left_sd1: Vector4 = events.AuroraShaderSpecificDataForMoonPhaseForTest(2, 1)
	var empty_sd2: Vector4 = events.AuroraShaderSpecificDataForMoonPhaseForTest(4, 2)
	assert_bool(full_sd0.is_equal_approx(Vector4(0.0, 0.5, 0.0, 0.0))).is_true()
	assert_bool(full_sd1.is_equal_approx(Vector4(0.0, 0.4, 0.0, 0.0))).is_true()
	assert_bool(half_left_sd0.is_equal_approx(Vector4(0.3, 0.7, 0.0, 0.0))).is_true()
	assert_bool(half_left_sd1.is_equal_approx(Vector4(0.3, 0.6, 0.0, 0.0))).is_true()
	assert_bool(empty_sd2.is_equal_approx(Vector4(0.0, 0.8, 0.2, 0.0))).is_true()
	# Every ribbon layer has its own material carrying the vanilla specific data.
	events.AdvanceWeatherOverlayForTest(0.016)
	assert_bool(events.AuroraShaderSpecificDataForRibbonForTest(1).is_equal_approx(
		Vector4(0.0, 0.4, 0.0, 0.0))).is_true()
	# Non-weather SceneState Graveyard: VisualIntensity >= 0.5 suppresses Aurora
	# (SceneState: !isNight ? ... && Main.GraveyardVisualIntensity < 0.5f).
	var graveyard = world.Graveyard
	assert_object(graveyard).is_not_null()
	graveyard.VisualIntensityOverrideForTest = 0.5
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(graveyard.VisualIntensity)).is_equal_approx(0.5, 0.001)
	assert_float(float(graveyard.FilterProgress)).is_equal_approx(0.375, 0.001)
	assert_bool(bool(events.AuroraActive)).override_failure_message(
		"GraveyardVisualIntensity >= 0.5 must suppress Aurora Active gate").is_false()
	graveyard.VisualIntensityOverrideForTest = 0.49
	await get_tree().process_frame
	await get_tree().process_frame
	assert_bool(bool(events.AuroraActive)).override_failure_message(
		"GraveyardVisualIntensity < 0.5 must permit Aurora").is_true()
	graveyard.VisualIntensityOverrideForTest = 0.0
	await get_tree().process_frame
	await get_tree().process_frame
	graveyard.VisualIntensityOverrideForTest = -1.0
	# 1c-2. Aurora ribbons render into an offscreen SubViewport sampled by the sky
	# dome behind 3D terrain (not a top-level overlay above the world).
	events.SetAuroraGlobalSecondsForTest(27.0)
	events.AdvanceWeatherOverlayForTest(0.016)
	assert_bool(bool(events.AuroraSkyBackdropDrawEnabledForTest)).is_true()
	assert_bool(bool(events.SkyBackdropAuroraTextureReadyForTest)).is_true()
	assert_float(float(events.SkyBackdropAuroraStrengthForTest)).is_equal_approx(1.0, 0.0001)
	assert_int(events.AuroraViewportSizeForTest.x).is_greater(0)
	assert_int(events.AuroraViewportSizeForTest.y).is_greater(0)
	var sky_shader := FileAccess.get_file_as_string("res://src/world/terraria_sky_dome.gdshader")
	assert_bool(sky_shader.contains("uniform sampler2D aurora_tex")).is_true()
	assert_bool(sky_shader.contains("texture(aurora_tex, SCREEN_UV)")).is_true()
	# QuarterAtLeft (phase 3) must not sample/draw the aurora backdrop.
	cycle.SetMoonPhaseForTest(3)
	events.AdvanceWeatherOverlayForTest(0.016)
	assert_bool(bool(events.AuroraSkyBackdropDrawEnabledForTest)).is_false()
	assert_float(float(events.SkyBackdropAuroraStrengthForTest)).is_equal_approx(0.0, 0.0001)
	cycle.SetMoonPhaseForTest(0)
	events.AdvanceWeatherOverlayForTest(0.016)
	assert_bool(bool(events.AuroraSkyBackdropDrawEnabledForTest)).is_true()
	assert_float(float(events.SkyBackdropAuroraStrengthForTest)).is_equal_approx(1.0, 0.0001)
	# 1c-3. AuroraSky.ModifyTileColor: Lerp(tileColor, _lastSkyColor, opacity*intensity)
	# except QuarterAtLeft; SetBackColor applies it to ColorOfTheSkies at 0.08.
	var last_sky_color: Color = events.AuroraOverlayLastSkyColorForTest
	var last_opaque := Color(last_sky_color.r, last_sky_color.g, last_sky_color.b, 1.0)
	var base_tile_color := Color(0.5, 0.4, 0.3, 1.0)
	var expected_mod_008 := base_tile_color.lerp(last_opaque, 0.08)
	var actual_mod_008: Color = events.ApplyAuroraTileColorForTest(base_tile_color, 0.08)
	assert_float(actual_mod_008.r).is_equal_approx(expected_mod_008.r, 0.0001)
	assert_float(actual_mod_008.g).is_equal_approx(expected_mod_008.g, 0.0001)
	assert_float(actual_mod_008.b).is_equal_approx(expected_mod_008.b, 0.0001)
	var expected_mod_1 := base_tile_color.lerp(last_opaque, 1.0)
	var actual_mod_1: Color = events.ApplyAuroraTileColorForTest(base_tile_color, 1.0)
	assert_bool(actual_mod_1.is_equal_approx(expected_mod_1)).is_true()
	cycle.SetMinutes(0.0)
	var base_skies: Color = cycle.UnmodifiedColorOfTheSkies
	var expected_tinted_skies: Color = events.ApplyAuroraTileColorForTest(base_skies, 0.08)
	assert_bool(cycle.ColorOfTheSkies.is_equal_approx(expected_tinted_skies)).override_failure_message(
		"ColorOfTheSkies must include AuroraSky.ModifyTileColor(0.08)").is_true()
	var base_tile_mapped: Color = events.ComputeTileColorFromSkiesForTest(base_skies)
	var tinted_tile_mapped: Color = events.ComputeTileColorFromSkiesForTest(cycle.ColorOfTheSkies)
	var tint_ratio: Color = events.BlockTileColorTintForTest
	assert_float(tint_ratio.r).is_equal_approx(
		tinted_tile_mapped.r / maxf(base_tile_mapped.r, 1.0 / 255.0), 0.01)
	assert_float(tint_ratio.g).is_equal_approx(
		tinted_tile_mapped.g / maxf(base_tile_mapped.g, 1.0 / 255.0), 0.01)
	assert_float(tint_ratio.b).is_equal_approx(
		tinted_tile_mapped.b / maxf(base_tile_mapped.b, 1.0 / 255.0), 0.01)
	assert_bool(absf(tint_ratio.r - 1.0) + absf(tint_ratio.g - 1.0) +
		absf(tint_ratio.b - 1.0) > 0.05).override_failure_message(
			"Active aurora must tint 3D block tile color away from neutral white").is_true()
	for block_shader_path in ["res://src/block_atlas.gdshader",
			"res://src/block_atlas_cutout.gdshader",
			"res://src/block_inactive.gdshader",
			"res://src/block_voxel_prop.gdshader"]:
		var block_shader := FileAccess.get_file_as_string(block_shader_path)
		assert_bool(block_shader.contains("uniform vec3 tile_color_tint")).is_true()
		assert_bool(block_shader.contains("shaded *= tile_color_tint")).is_true()
	cycle.SetMoonPhaseForTest(3)
	var quarter_mod: Color = events.ApplyAuroraTileColorForTest(base_tile_color, 0.08)
	assert_bool(quarter_mod.is_equal_approx(base_tile_color)).override_failure_message(
		"QuarterAtLeft must not apply AuroraSky.ModifyTileColor").is_true()
	cycle.SetMoonPhaseForTest(0)
	# 1c-4. Full-moon occlusion mask uses the actual projected celestial body
	# (sky-dome celestial direction projected through the active camera), not a path fake.
	cycle.SetMinutes(0.0)
	events.AdvanceWeatherOverlayForTest(0.016)
	var cam: Camera3D = world.get_viewport().get_camera_3d()
	assert_object(cam).is_not_null()
	var celestial_dir: Vector3 = world.DayCycleNode.SkyBackdrop.CelestialDirection
	assert_float(celestial_dir.length()).is_greater(0.5)
	var saved_cam_xform: Transform3D = cam.global_transform
	var up_ref := Vector3.UP if absf(celestial_dir.normalized().y) < 0.95 else Vector3.RIGHT
	cam.look_at(cam.global_position + celestial_dir.normalized() * 10.0, up_ref)
	events.AdvanceWeatherOverlayForTest(0.016)
	var moon_norm: Vector2 = events.AuroraMoonNormalizedPositionForTest
	var actual_vp: Vector2 = cam.get_viewport().get_visible_rect().size
	var aurora_vp: Vector2i = events.AuroraViewportSizeForTest
	var projected_px: Vector2 = cam.unproject_position(
		cam.global_position + celestial_dir.normalized() * 500.0)
	var scale_px: float = float(aurora_vp.x) / 1920.0
	var logical_px := Vector2(
		projected_px.x / maxf(actual_vp.x, 1.0) * float(aurora_vp.x),
		projected_px.y / maxf(actual_vp.y, 1.0) * float(aurora_vp.y))
	var expected_moon_norm := Vector2(
		logical_px.x / maxf(scale_px, 0.0001) / 1920.0,
		logical_px.y / maxf(scale_px, 0.0001) / 1080.0)
	assert_float(moon_norm.x).override_failure_message(
		"Full-moon mask position must use actual camera-projected celestial direction").is_equal_approx(
			expected_moon_norm.x, 0.001)
	assert_float(moon_norm.y).is_equal_approx(expected_moon_norm.y, 0.001)
	var moon_virtual := moon_norm * Vector2(1920.0, 1080.0)
	assert_float(events.AuroraFullMoonOcclusionForVirtualPointForTest(moon_virtual)).is_equal_approx(
		0.0, 0.001)
	assert_float(events.AuroraFullMoonOcclusionForVirtualPointForTest(
		moon_virtual + Vector2(45.0, 0.0))).is_equal_approx((45.0 - 29.0) / 31.0, 0.01)
	assert_float(events.AuroraFullMoonOcclusionForVirtualPointForTest(
		moon_virtual + Vector2(100.0, 0.0))).is_equal_approx(1.0, 0.001)
	# Looking away from the moon disables the mask at the previous position.
	cam.look_at(cam.global_position - celestial_dir.normalized() * 10.0, up_ref)
	events.AdvanceWeatherOverlayForTest(0.016)
	assert_bool(events.AuroraMoonNormalizedPositionForTest.is_equal_approx(
		Vector2(-10.0, -10.0))).is_true()
	assert_float(events.AuroraFullMoonOcclusionForVirtualPointForTest(moon_virtual)).is_equal_approx(
		1.0, 0.001)
	cam.global_transform = saved_cam_xform
	events.AdvanceWeatherOverlayForTest(0.016)
	# 1c-5. NextHorizonRenderer.CloudsEnd horizon cloud tint = celestial body color
	# modified by AuroraSky.ModifyTileColor(..., 1f), with vanilla visibility strength.
	assert_int(int(cycle.MoonType)).is_between(0, 8)
	cycle.SetMoonTypeForTest(0)
	assert_int(int(cycle.MoonType)).is_equal(0)
	assert_int(int(cycle.SkyBackdrop.ActiveMoonStyleForTest)).is_equal(0)
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(0.0)
	var moon_base_full := Color(230.0 / 255.0, 235.0 / 255.0, 255.0 / 255.0, 1.0)
	var expected_horizon_full: Color = events.ApplyAuroraTileColorForTest(moon_base_full, 1.0)
	assert_bool(cycle.HorizonCloudTint.is_equal_approx(expected_horizon_full)).override_failure_message(
		"Horizon cloud tint must be moonColor * Aurora ModifyTileColor(1.0); got %s vs %s" % [
			str(cycle.HorizonCloudTint), str(expected_horizon_full)]).is_true()
	assert_bool(not cycle.HorizonCloudTint.is_equal_approx(moon_base_full)).is_true()
	assert_bool(events.SkyBackdropHorizonCloudTintForTest.is_equal_approx(
		expected_horizon_full)).is_true()
	var expected_horizon_strength := 0.15 * (1.0 - clampf(
		float(events.CloudBackgroundAlpha), 0.0, 1.0))
	assert_float(cycle.HorizonCloudStrength).override_failure_message(
		"Midnight full-moon celestial visibility floor is 0.15*(1-cloudBGAlpha)").is_equal_approx(
			expected_horizon_strength, 0.001)
	assert_float(events.SkyBackdropHorizonCloudStrengthForTest).is_equal_approx(
		expected_horizon_strength, 0.001)
	var sky_shader_clouds := FileAccess.get_file_as_string("res://src/world/terraria_sky_dome.gdshader")
	assert_bool(sky_shader_clouds.contains("uniform vec3 horizon_cloud_color")).is_true()
	assert_bool(sky_shader_clouds.contains("uniform float horizon_cloud_strength")).is_true()
	# QuarterAtLeft moon strength = abs(4-3)/4 = 0.25 and ModifyTileColor skips phase 3.
	cycle.SetMoonPhaseForTest(3)
	cycle.SetMinutes(0.0)
	var quarter_moon_base := Color(moon_base_full.r * 0.25, moon_base_full.g * 0.25,
		moon_base_full.b * 0.25, 1.0)
	assert_bool(cycle.HorizonCloudTint.is_equal_approx(quarter_moon_base)).override_failure_message(
		"QuarterAtLeft horizon cloud tint must equal unmodified 0.25-strength moon color").is_true()
	# 1c-6. HorizonHelper.GetMoonColor MoonColors[moonType] palettes and sky Moon_i style.
	var moon_palettes := [
		Color(230.0 / 255.0, 235.0 / 255.0, 255.0 / 255.0, 1.0),
		Color(250.0 / 255.0, 235.0 / 255.0, 160.0 / 255.0, 1.0),
		Color(230.0 / 255.0, 255.0 / 255.0, 230.0 / 255.0, 1.0),
		Color(160.0 / 255.0, 240.0 / 255.0, 255.0 / 255.0, 1.0),
		Color(180.0 / 255.0, 255.0 / 255.0, 255.0 / 255.0, 1.0),
	]
	for moon_type in range(0, 5):
		cycle.SetMoonTypeForTest(moon_type)
		assert_bool(cycle.VanillaMoonColorForTest.is_equal_approx(moon_palettes[moon_type])).override_failure_message(
			"MoonColors[%d] palette must come from HorizonHelper.GetMoonColor" % moon_type).is_true()
		assert_int(int(cycle.SkyBackdrop.ActiveMoonStyleForTest)).is_equal(moon_type)
	cycle.SetMoonTypeForTest(10)
	assert_int(int(cycle.MoonType)).is_equal(1)
	assert_int(int(cycle.SkyBackdrop.ActiveMoonStyleForTest)).is_equal(1)
	cycle.SetMoonTypeForTest(0)
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMinutes(0.0)
	# 1d. Deactivate fades out 0.5/s and only clears active when opacity < 0.
	events.SetRain(true)
	events.SetBlizzardForTest(true)
	assert_bool(events.AuroraActive).is_false()
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_bool(events.AuroraOverlayActiveForTest).is_true()
	assert_bool(events.AuroraOverlayLeavingForTest).is_true()
	assert_float(events.AuroraOverlayOpacityForTest).is_equal_approx(0.5, 0.001)
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_bool(events.AuroraOverlayActiveForTest).override_failure_message(
		"AuroraSky clears _isActive only when opacity < 0, not at exactly 0").is_true()
	assert_float(events.AuroraOverlayOpacityForTest).is_equal_approx(0.0, 0.001)
	events.AdvanceWeatherOverlayForTest(0.05)
	assert_bool(events.AuroraOverlayActiveForTest).is_false()
	assert_float(events.AuroraOverlayOpacityForTest).is_equal_approx(0.0, 0.001)
	assert_bool(bool(events.AuroraSkyBackdropDrawEnabledForTest)).is_false()
	assert_float(float(events.SkyBackdropAuroraStrengthForTest)).is_equal_approx(0.0, 0.0001)
	cycle.SetMinutes(0.0)
	var reset_tint: Color = events.BlockTileColorTintForTest
	assert_float(reset_tint.r).is_equal_approx(1.0, 0.001)
	assert_float(reset_tint.g).is_equal_approx(1.0, 0.001)
	assert_float(reset_tint.b).is_equal_approx(1.0, 0.001)
	events.SetRain(false)
	events.SetBlizzardForTest(false)
	events.SetRain(true)
	events.SetBlizzardForTest(true)
	assert_bool(bool(events.BlizzardActive)).is_true()
	assert_bool(events.AuroraActive).override_failure_message(
		"Blizzard (UseStormEffects && ZoneRain&&ZoneSnow) must disable Aurora").is_false()
	events.SetRain(false)
	events.SetBlizzardForTest(false)
	assert_bool(events.AuroraActive).is_true()
	# ZoneSandstorm clears ZoneRain only inside the desert storm zone; a snow
	# blizzard elsewhere must survive an unrelated sandstorm.
	events.StartSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetRain(true)
	events.SetBlizzardForTest(true)
	assert_bool(events.BlizzardActive).override_failure_message(
		"Snow blizzard must stay active outside ZoneSandstorm").is_true()
	events.SetSandstormZoneForTest(true)
	events.SetBlizzardForTest(true)
	assert_bool(events.BlizzardActive).override_failure_message(
		"ZoneSandstorm clears ZoneRain so blizzard cannot overlap").is_false()
	events.SetSandstormZoneForTest(false)
	events.StopSandstorm()
	events.SetRain(false)
	events.SetBlizzardForTest(false)
	assert_bool(events.AuroraActive).is_true()
	cycle.SetMinutes(600.0)
	assert_bool(events.AuroraActive).override_failure_message(
		"Aurora must require night").is_false()
	events.SnowTileCountOverrideForTest = -1

	# 2. SceneState HeatDistortion: bottom band || surface desert no rain/sandstorm || sun scorch.
	cycle.ForceVisualBiomeForTest("Desert")
	player.global_position = saved_pos
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	assert_bool(events.HeatDistortionActive).override_failure_message(
		"Surface desert without rain/sandstorm must enable HeatDistortion").is_true()
	# SceneState HeatDistortion desert intensity = outside*4*max(0,.5-cloudAlpha)*avg(skies).
	var skies_at_desert: Color = cycle.ColorOfTheSkies
	var outside_at_desert := clampf(float(events.OutsideWeatherEffectIntensity), 0.0, 1.0)
	var expected_desert_intensity := (
		outside_at_desert * 4.0 * maxf(0.0, 0.5 - float(events.CloudAlpha)) *
		(float(skies_at_desert.r) + float(skies_at_desert.g) + float(skies_at_desert.b)) / 3.0)
	assert_float(events.HeatDistortionIntensity).override_failure_message(
		"Desert HeatDistortion intensity must follow outside*4*max(0,.5-cloudAlpha)*num9").is_equal_approx(
		expected_desert_intensity, 0.002)
	events.StartRain(true, 0.5)
	assert_bool(events.HeatDistortionActive).is_false()
	events.StopRain(true)
	assert_bool(events.HeatDistortionActive).is_true()
	# cloudAlpha >= 0.5 zeroes the desert intensity branch and hides the filter.
	events.StartRain(true, 0.6)
	events.StopRain(false)
	assert_float(events.CloudAlpha).is_equal_approx(0.6, 0.001)
	assert_float(events.HeatDistortionIntensity).override_failure_message(
		"cloudAlpha >= 0.5 must zero desert HeatDistortion intensity").is_equal_approx(0.0, 0.0001)
	assert_bool(events.HeatDistortionActive).is_false()
	events.StopRain(true)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	assert_bool(events.HeatDistortionActive).override_failure_message(
		"ZoneSandstorm must disable desert HeatDistortion").is_false()
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	assert_bool(events.HeatDistortionActive).is_true()
	cycle.ForceVisualBiomeForTest("Snow")
	assert_bool(events.HeatDistortionActive).is_false()
	cycle.ForceVisualBiomeForTest("Forest")
	# Sun scorch branch: GetLerpValue(0,300, counter, clamped)*4.
	assert_float(events.SunScorchHeatIntensityForTest(0.0)).is_equal_approx(0.0, 0.0001)
	assert_float(events.SunScorchHeatIntensityForTest(75.0)).is_equal_approx(1.0, 0.0001)
	assert_float(events.SunScorchHeatIntensityForTest(150.0)).is_equal_approx(2.0, 0.0001)
	assert_float(events.SunScorchHeatIntensityForTest(300.0)).is_equal_approx(4.0, 0.0001)
	assert_float(events.SunScorchHeatIntensityForTest(600.0)).is_equal_approx(4.0, 0.0001)
	var bottom_threshold := float(events.HeatDistortionBottomThresholdLocalYForTest)
	# Vanilla maxTilesY row mapping (Medium 1800 rows across the 3D vertical span).
	var sky_ceiling_y := float(events.SkyCeilingYForTest)
	var max_tiles_y := float(events.VanillaMaxTilesYForTest)
	assert_float(max_tiles_y).is_equal_approx(1800.0, 0.0001)
	var local_span := float(events.VerticalSpanVoxelsForTest)
	assert_float(local_span).is_equal_approx(
		sky_ceiling_y - float(events.MinWorldYForTest), 0.0001)
	assert_float(bottom_threshold).override_failure_message(
		"Bottom 320-row threshold must map vanilla row maxTilesY-320").is_equal_approx(
			float(events.LocalYAtWorldRow(max_tiles_y - 320.0)), 0.0001)
	var local_per_row := local_span / max_tiles_y
	player.global_position = terrain.to_global(Vector3(local_pos.x, bottom_threshold - 1.0, local_pos.z))
	assert_bool(events.HeatDistortionActive).override_failure_message(
		"Bottom 320-row band must enable HeatDistortion regardless of biome").is_true()
	player.global_position = terrain.to_global(Vector3(local_pos.x, bottom_threshold - 60.0 * local_per_row, local_pos.z))
	assert_float(events.HeatDistortionIntensity).override_failure_message(
		"60 rows into bottom band: min(1,60/120)*2 = 1").is_equal_approx(1.0, 0.01)
	# Vanilla FilterHeatDistortion gets raw num8 (0..4), not a normalized strength.
	var ui: Control = world.get_node("MainGameUI")
	ui.RefreshIngameEffectOverlaysForTest()
	assert_bool(bool(ui.HeatOverlayActiveForTest)).is_true()
	assert_float(float(ui.HeatOverlayStrengthForTest)).override_failure_message(
		"FilterHeatDistortion must receive raw intensity 1.0").is_equal_approx(1.0, 0.01)
	assert_object(ui.HeatOverlayNoiseForTest).is_not_null()
	var heat_shader_code := str(ui.HeatOverlayShaderCodeForTest)
	assert_bool(heat_shader_code.contains("noise_tex")).is_true()
	assert_bool(heat_shader_code.contains("texture(noise_tex")).is_true()
	# Round 76: exact ScreenShader.effect shader 10 (FilterHeatDistortion) + PRES.
	for uniform_name in ["u_time", "u_intensity", "u_screen_resolution", "u_screen_position",
			"u_image_size1", "u_opacity", "heat_strength"]:
		assert_bool(heat_shader_code.contains(uniform_name)).override_failure_message(
			"FilterHeatDistortion shader must mirror vanilla ScreenShaderData uniform %s" % uniform_name).is_true()
	for key in ["noise_uv.y * 0.5 - 0.04 * u_time",
			"noise_uv.y * 0.5 + 0.04 * u_time",
			"n_r1 - n_r0 - vec2(0.5)",
			"u_opacity * strength / max(u_screen_resolution, vec2(1.0))",
			"clamp(t0 + offset, vec2(0.0), vec2(1.0))"]:
		assert_bool(heat_shader_code.contains(key)).override_failure_message(
			"FilterHeatDistortion shader missing ScreenShader.effect shader 10 / PRES formula: %s" % key).is_true()
	var heat_noise_size: Vector2 = ui.HeatOverlayNoiseForTest.get_size()
	assert_bool(ui.HeatOverlayImageSize1ForTest.is_equal_approx(heat_noise_size)).override_failure_message(
		"uImageSize1 must be vanilla noise texture size %s, got %s" % [str(heat_noise_size),
			str(ui.HeatOverlayImageSize1ForTest)]).is_true()
	var heat_screen_pos: Vector2 = ui.HeatOverlayScreenPositionForTest
	var expected_screen_pos: Vector2 = events.ResolveVanillaScreenPositionForShader(
		ui.get_viewport_rect().size)
	assert_bool(heat_screen_pos.is_equal_approx(expected_screen_pos)).override_failure_message(
		"uScreenPosition must use the 3D camera->vanilla screen mapping").is_true()
	# Round 74: real screen-space WaterDistortion overlay gated by WaveQuality > 0
	# and driven by SceneStateWaterDistortionIntensity.
	var old_wave_quality := int(events.WaveQualityForTest)
	events.SetWaveQualityForTest(0)
	# Filter.Opacity fades out at 1/s, so run one full second before asserting hidden.
	ui.StepIngameEffectOverlaysForTest(1.0)
	assert_float(float(ui.WaterFilterOpacityForTest)).override_failure_message(
		"Filter.Opacity fade-out 1/s reaches 0 after 1s").is_equal_approx(0.0, 0.001)
	assert_bool(bool(ui.WaterOverlayActiveForTest)).override_failure_message(
		"WaterDistortion overlay hidden when WaveQuality == 0 and opacity 0").is_false()
	assert_bool(bool(ui.CombinedOverlayActiveForTest)).override_failure_message(
		"Combined Heat+Water overlay inactive when WaveQuality == 0").is_false()
	events.SetWaveQualityForTest(3)
	ui.StepIngameEffectOverlaysForTest(1.0)
	assert_float(float(ui.WaterFilterOpacityForTest)).override_failure_message(
		"Filter.Opacity fade-in 1/s reaches 1 after 1s").is_equal_approx(1.0, 0.001)
	assert_bool(bool(ui.WaterOverlayActiveForTest)).override_failure_message(
		"WaterDistortion overlay active when WaveQuality > 0").is_true()
	assert_bool(bool(ui.CombinedOverlayActiveForTest)).override_failure_message(
		"Simultaneous Heat+Water must use the single combined overlay pass").is_true()
	assert_bool(bool(ui.WaterFeedbackUsePrevForTest)).override_failure_message(
		"first active distortion step starts without previous feedback").is_false()
	assert_bool(ui.HeatOverlayNodeForTest.visible).override_failure_message(
		"Separate heat overlay hidden while combined pass active").is_false()
	assert_bool(ui.WaterOverlayNodeForTest.visible).override_failure_message(
		"Separate water overlay hidden while combined pass active").is_false()
	assert_bool(ui.CombinedOverlayNodeForTest != null and ui.CombinedOverlayNodeForTest.visible).is_true()
	# Round 77: exact WaterDistortion shader 9 + PRES + 3D-mapped render-target pipeline.
	var combined_code := str(ui.CombinedOverlayShaderCodeForTest)
	assert_bool(combined_code.contains("u_heat_enabled")).override_failure_message(
		"Combined shader must expose sequential Heat+Water composition switch").is_true()
	assert_bool(combined_code.contains("t0 += heat_offset_for(SCREEN_UV)")).override_failure_message(
		"Combined pass must evaluate Water(t0 + heatOffset(t0))").is_true()
	assert_float(float(ui.CombinedOverlayHeatEnabledForTest)).is_equal_approx(1.0, 0.0001)
	for uniform_name in ["u_intensity", "u_progress", "u_screen_resolution",
			"u_screen_position", "u_target_position", "u_image_offset",
			"u_image_size1", "u_image_size2", "u_image_size3", "u_opacity",
			"u_heat_enabled", "u_heat_intensity", "u_heat_opacity",
			"u_heat_screen_position", "u_heat_image_size1", "u_time"]:
		assert_bool(combined_code.contains(uniform_name)).override_failure_message(
			"Combined shader missing uniform %s" % uniform_name).is_true()
	assert_bool(combined_code.contains("n1 - n0 - vec2(0.5)")).override_failure_message(
		"Combined shader must use the exact FilterHeatDistortion offset").is_true()
	assert_bool(combined_code.contains("(dist_sample.r - 0.5) * (1.0 - 0.4 * dist_sample.b)")).is_true()
	assert_float(float(ui.WaterOverlayIntensityForTest)).override_failure_message(
		"WaterDistortion overlay must receive SceneStateWaterDistortionIntensity").is_equal_approx(
			float(events.SceneStateWaterDistortionIntensity), 0.001)
	var water_code := str(ui.WaterOverlayShaderCodeForTest)
	assert_bool(ui.WaterPipelineReadyForTest).override_failure_message(
		"WaterShaderData 3D render-target pipeline must be initialized").is_true()
	assert_bool(ui.WaterCoverageViewportSizeForTest.x > 0 and
		ui.WaterCoverageViewportSizeForTest.y > 0).is_true()
	var expected_quarter := Vector2i(
		max(1, int(ui.get_viewport_rect().size.x * 0.25)),
		max(1, int(ui.get_viewport_rect().size.y * 0.25)))
	assert_bool(ui.WaterDistortionViewportSizeForTest == expected_quarter).override_failure_message(
		"Water distortion target must be quarter resolution %s, got %s" % [
			str(expected_quarter), str(ui.WaterDistortionViewportSizeForTest)]).is_true()
	assert_bool(ui.WaterCoverageViewportSizeForTest == expected_quarter).is_true()
	assert_bool(ui.WaterProxyViewportSizeForTest == expected_quarter).is_true()
	assert_object(ui.WaterCoverageTextureForTest).is_not_null()
	assert_object(ui.WaterCoverageProxyTextureForTest).is_not_null()
	assert_object(ui.WaterDistortionTextureForTest).is_not_null()
	assert_object(ui.WaterRippleTextureForTest).is_not_null()
	assert_bool(ui.WaterRippleTextureForTest.get_size().is_equal_approx(
		Vector2(64, 128))).is_true()
	var depth_comp_code := str(ui.WaterCoveragePostShaderCodeForTest)
	for key in ["hint_depth_texture", "proxy_tex", "u_inv_depth_range",
			"u_occlusion_bias", "scene_depth", "proxy.b",
			"POSITION = vec4(VERTEX.xy, 1.0, 1.0)"]:
		assert_bool(depth_comp_code.contains(key)).override_failure_message(
			"Water coverage depth composite missing %s" % key).is_true()
	var feedback_code := str(ui.WaterFeedbackShaderCodeForTest)
	for key in ["prev_tex", "u_scroll", "u_use_feedback", "UV - u_scroll",
			"vec4(0.5, 0.5, 0.5, 1.0)"]:
		assert_bool(feedback_code.contains(key)).override_failure_message(
			"Water distortion feedback shader missing %s" % key).is_true()
	for key in ["u_progress", "u_target_position", "u_image_offset",
			"u_image_size1", "u_image_size2", "u_image_size3", "u_screen_position",
			"u_intensity", "u_opacity", "dist_sample.r", "dist_sample.b",
			"water_distorted.r", "water_original.r",
			"noise_uv_a", "noise_uv_b", "water_distorted_uv", "water_original_uv",
			"clamp(-dist_term, -0.3, 0.3)", "0.33333334", "one_minus_mask",
			"u_heat_enabled", "heat_offset_for"]:
		assert_bool(water_code.contains(key)).override_failure_message(
			"FilterWaterDistortion shader missing ScreenShader.effect shader 9 / PRES term: %s" % key).is_true()
	for uniform_name in ["u_progress", "u_screen_resolution", "u_screen_position",
			"u_target_position", "u_image_offset", "u_intensity", "u_opacity",
			"u_image_size1", "u_image_size2", "u_image_size3", "u_heat_enabled"]:
		assert_bool(water_code.contains(uniform_name)).override_failure_message(
			"FilterWaterDistortion shader must expose uniform %s" % uniform_name).is_true()
	var water_proc_code := str(ui.WaterProcessorShaderCodeForTest)
	for key in ["u_image_size0", "u_use_viscosity", "viscosity_tex",
			"vis.r > 0.01 ? vis.b : 0.0",
			"-0.055141553", "exp2(exp_arg)", "3.3333333", "512.0", "0.001953125"]:
		assert_bool(water_proc_code.contains(key)).override_failure_message(
			"WaterProcessor shader missing PixelShader shader 22 term: %s" % key).is_true()
	var water_obj_code := str(ui.WaterDistortionObjectShaderCodeForTest)
	for key in ["25.12", "0.15915494", "-0.0063711135", "COLOR.rgb"]:
		assert_bool(water_obj_code.contains(key)).override_failure_message(
			"WaterDistortionObject shader missing PixelShader shader 21 term: %s" % key).is_true()
	assert_bool(ui.WaterOverlayImageSize2ForTest.is_equal_approx(
		Vector2(expected_quarter.x, expected_quarter.y))).is_true()
	assert_bool(ui.WaterOverlayImageSize3ForTest.is_equal_approx(
		ui.get_viewport_rect().size)).is_true()
	assert_bool(ui.WaterOverlayTargetPositionForTest.is_equal_approx(Vector2.ZERO)).is_true()
	assert_bool(ui.WaterOverlayImageOffsetForTest.is_equal_approx(Vector2.ZERO)).is_true()
	assert_bool(ui.WaterOverlayScreenResolutionForTest.is_equal_approx(
		ui.get_viewport_rect().size)).is_true()
	assert_float(float(ui.WaterProcessorUseViscosityForTest)).override_failure_message(
		"WaveQuality >= 3 must enable the viscosity filter pass").is_equal_approx(1.0, 0.0001)
	# Vanilla LiquidRenderer.VISCOSITY_MASK mapped through FluidSystem.FluidType
	# (None=0, Water=1, Lava=2, Honey=3, Shimmer=4): water/shimmer 0, lava 200/255, honey 240/255.
	assert_float(float(events.FluidCoverageViscosityMaskForTest(0))).is_equal_approx(0.0, 0.0001)
	assert_float(float(events.FluidCoverageViscosityMaskForTest(1))).is_equal_approx(0.0, 0.0001)
	assert_float(float(events.FluidCoverageViscosityMaskForTest(2))).is_equal_approx(200.0 / 255.0, 0.0001)
	assert_float(float(events.FluidCoverageViscosityMaskForTest(3))).is_equal_approx(240.0 / 255.0, 0.0001)
	assert_float(float(events.FluidCoverageViscosityMaskForTest(4))).is_equal_approx(0.0, 0.0001)
	ui.ForceWaterProgressForTest(12.5)
	assert_float(float(ui.WaterProgressForTest)).is_equal_approx(12.5, 0.001)
	# Round 78: preserved feedback step + world-scroll offset + ripple texture queue.
	ui.StepIngameEffectOverlaysForTest(0.016)
	assert_bool(bool(ui.WaterFeedbackUsePrevForTest)).override_failure_message(
		"subsequent distortion step must sample previous processed target").is_true()
	var ripple_count_before := int(ui.WaterRippleInjectionCountForTest)
	ui.InjectWaterRippleForTest(Vector2(32, 32), 1.0)
	assert_int(int(ui.WaterRippleInjectionCountForTest)).is_equal(ripple_count_before + 1)
	assert_int(int(ui.WaterRippleQueueSizeForTest)).is_equal(1)
	ui.StepIngameEffectOverlaysForTest(0.016)
	assert_int(int(ui.WaterRippleQueueSizeForTest)).is_equal(0)
	assert_int(int(ui.WaterRippleDrawCountForTest)).override_failure_message(
		"queued ripple must be drawn into distortion source target").is_greater_equal(1)
	ui.ClearWaterRipplesForTest()
	# Filter.Opacity fade out 1/s, retaining last intensity while fading; then fade in.
	events.SetWaveQualityForTest(0)
	ui.StepIngameEffectOverlaysForTest(0.25)
	assert_float(float(ui.WaterFilterOpacityForTest)).is_equal_approx(0.75, 0.001)
	assert_float(float(ui.WaterOverlayOpacityUniformForTest)).is_equal_approx(0.75, 0.001)
	assert_bool(bool(ui.WaterOverlayActiveForTest)).override_failure_message(
		"fading filter remains visible while CombinedOpacity > 0").is_true()
	ui.StepIngameEffectOverlaysForTest(0.75)
	assert_float(float(ui.WaterFilterOpacityForTest)).is_equal_approx(0.0, 0.001)
	assert_bool(bool(ui.WaterOverlayActiveForTest)).override_failure_message(
		"WaterDistortion overlay hidden after Filter.Opacity reaches 0").is_false()
	events.SetWaveQualityForTest(2)
	ui.StepIngameEffectOverlaysForTest(1.0)
	assert_float(float(ui.WaterFilterOpacityForTest)).is_equal_approx(1.0, 0.001)
	assert_float(float(ui.WaterProcessorUseViscosityForTest)).override_failure_message(
		"WaveQuality < 3 must disable the viscosity filter pass").is_equal_approx(0.0, 0.0001)
	events.SetWaveQualityForTest(3)
	ui.StepIngameEffectOverlaysForTest(0.016)
	assert_float(float(ui.WaterProcessorUseViscosityForTest)).is_equal_approx(1.0, 0.0001)
	events.SetWaveQualityForTest(old_wave_quality)
	ui.StepIngameEffectOverlaysForTest(0.016)
	player.global_position = terrain.to_global(Vector3(local_pos.x, bottom_threshold - 240.0 * local_per_row, local_pos.z))
	assert_float(events.HeatDistortionIntensity).override_failure_message(
		">=120 rows into bottom band must clamp to intensity 2").is_equal_approx(2.0, 0.01)
	ui.RefreshIngameEffectOverlaysForTest()
	assert_float(float(ui.HeatOverlayStrengthForTest)).override_failure_message(
		"FilterHeatDistortion must receive raw intensity 2.0, not normalized 0.5").is_equal_approx(2.0, 0.01)
	player.global_position = terrain.to_global(Vector3(local_pos.x, bottom_threshold + 1.0, local_pos.z))
	assert_bool(events.HeatDistortionActive).is_false()
	ui.RefreshIngameEffectOverlaysForTest()
	assert_bool(bool(ui.HeatOverlayActiveForTest)).override_failure_message(
		"FilterHeatDistortion IsHidden when num8 <= 0").is_false()
	player.global_position = saved_pos

	# 3. maxDustToDraw and dCount density scaling.
	assert_int(events.ComputeMaxDustToDrawForTest(1.0)).is_equal(6000)
	# Vanilla float truncation: 6000*(0.5*0.7+0.3)=3899.9998 -> 3899 -> *0.5 = 1949.
	assert_int(events.ComputeMaxDustToDrawForTest(0.5)).is_equal(1949)
	assert_int(events.ComputeMaxDustToDrawForTest(0.0)).is_equal(1000)
	assert_float(events.ComputeDustDensityCountForTest(500, 1000)).is_equal(0.0)
	assert_float(events.ComputeDustDensityCountForTest(501, 1000)).is_equal(0.5)
	assert_float(events.ComputeDustDensityCountForTest(601, 1000)).is_equal_approx(0.6, 0.0001)
	assert_float(events.ComputeDustDensityCountForTest(701, 1000)).is_equal_approx(0.7, 0.0001)
	assert_float(events.ComputeDustDensityCountForTest(801, 1000)).is_equal_approx(0.8, 0.0001)
	assert_float(events.ComputeDustDensityCountForTest(901, 1000)).is_equal_approx(0.9, 0.0001)
	events.GfxQualityOverrideForTest = 0.0
	events.SnowTileBlockingOverrideForTest = 0
	events.SnowTileCountOverrideForTest = 0
	var probe := get_viewport().get_visible_rect().size * 0.5
	events.AddSnowParticleForTest(probe, 1.0, Vector2.ZERO)
	events.AddDustDensityProbeParticlesForTest(519)
	events.AdvanceWeatherOverlayForTest(1.0 / 60.0)
	assert_int(events.MaxDustToDrawForTest).is_equal(1000)
	assert_float(events.DustDensityCountForTest).override_failure_message(
		"520 active dust > maxDustToDraw 1000 *0.5 -> dCount 0.5").is_equal(0.5)
	assert_float(events.FirstSnowDustScaleForTest).override_failure_message(
		"Dust76 with dCount 0.5: 1 +0.009 -0.01 -0.001 = 0.998").is_equal_approx(0.998, 0.0005)
	events.GfxQualityOverrideForTest = 1.0
	events.SnowTileBlockingOverrideForTest = -1
	events.ClearWeatherParticlesForTest()

	# 4. Auto gfxQuality FPS adaptation (Main.gfxQuality/gfxRate).
	events.GfxQualityOverrideForTest = -1.0
	events.SetAutoGfxQualityForTest(0.5, 0.01)
	assert_float(events.GfxQualityForTest).is_equal_approx(0.5, 0.0001)
	events.ApplyAutoGfxQualitySampleForTest(45.0) # >= 30+30*0.5 -> +rate
	assert_float(events.GfxQualityForTest).is_equal_approx(0.51, 0.0001)
	assert_float(events.AutoGfxRateForTest).is_equal_approx(0.015, 0.0001)
	events.ApplyAutoGfxQualitySampleForTest(44.0) # < 29+30*0.51=44.3 -> -0.1, reset rate
	assert_float(events.GfxQualityForTest).is_equal_approx(0.41, 0.0001)
	assert_float(events.AutoGfxRateForTest).is_equal_approx(0.01, 0.0001)
	events.SetAutoGfxQualityForTest(0.05, 0.01)
	events.ApplyAutoGfxQualitySampleForTest(1.0)
	assert_float(events.GfxQualityForTest).is_equal_approx(0.0, 0.0001)
	events.SetAutoGfxQualityForTest(1.0, 0.01)
	events.ApplyAutoGfxQualitySampleForTest(100.0)
	assert_float(events.GfxQualityForTest).is_equal_approx(1.0, 0.0001)
	events.SetAutoGfxQualityForTest(1.0, 0.01)
	events.GfxQualityOverrideForTest = 1.0
	events.ClearWeatherParticlesForTest()
	await Helper.dispose_world(self, world)


func test_rain_splash_dust_water_gfx_gate_and_billboard_lifecycle() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.ClearWeatherParticlesForTest()
	events.RainViewportWidthOverrideForTest = 1920.0
	events.GfxQualityOverrideForTest = 1.0
	events.RainSplashRollOverrideForTest = -1

	# Dust.dustWater(): 0/1/11/13 -> 33, 2..9 -> 98..105, 10 -> 123, 12 -> 288.
	var expected := {
		0: 33, 1: 33, 2: 98, 3: 99, 4: 100, 5: 101, 6: 102, 7: 103,
		8: 104, 9: 105, 10: 123, 11: 33, 12: 288, 13: 33,
	}
	for style in range(14):
		assert_int(events.DustWaterTypeForStyleForTest(style)).override_failure_message(
			"Dust.dustWater waterStyle %d" % style).is_equal(int(expected[style]))

	# Rain.Update collision splash: rand.Next(100) < gfxQuality * 100.
	events.WaterStyleFountainOverrideForTest = 10
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.CurrentWaterStyleForTest).is_equal(10)
	events.GfxQualityOverrideForTest = 0.5
	events.RainSplashRollOverrideForTest = 50
	var spawn_before := int(events.RainSplashSpawnCount)
	var rejected_before := int(events.RainSplashGfxRejectedCount)
	events.SpawnRainSplashAtScreenForTest(Vector2(960.0, 540.0), Vector2(0.0, 14.0))
	assert_int(events.RainSplashSpawnCount).is_equal(spawn_before)
	assert_int(events.RainSplashGfxRejectedCount).is_equal(rejected_before + 1)

	events.RainSplashRollOverrideForTest = 49
	events.SpawnRainSplashAtScreenForTest(Vector2(960.0, 540.0), Vector2(0.0, 14.0))
	assert_int(events.RainSplashSpawnCount).override_failure_message(
		"gfxQuality 0.5 roll 49 < 50 must spawn splash").is_equal(spawn_before + 1)
	assert_int(events.LastRainSplashDustType).is_equal(123)
	assert_float(events.LastRainSplashInitialAlpha).is_equal(38.0)
	assert_float(events.LastRainSplashInitialScale).is_equal_approx(0.6, 0.0001)
	# velocity.Y after NewDust water branch + Rain.Update overrides:
	# ([-2..2]*0.5 + 1)*0.1 - 14*0.025 - 2 = -2.25 +- 0.1 px/tick.
	assert_float(events.LastRainSplashVelocityPx.y).override_failure_message(
		"Rain splash initial velocity.Y must follow Dust water + Rain.Update formula, got %.4f" %
		float(events.LastRainSplashVelocityPx.y)).is_equal_approx(-2.25, 0.11)
	# Splash logical anchor stays in screen-plane pixels and maps through the same
	# camera weather plane as rain drops.
	assert_bool(events.LastRainSplashScreenPosition.is_equal_approx(
		Vector2(960.0, 540.0))).is_true()
	var dust_world_expected: Vector3 = events.ProjectRainScreenPointWorldForTest(
		Vector2(960.0, 540.0))
	assert_bool(events.LastRainSplashWorldPosition.distance_to(dust_world_expected) < 0.001).override_failure_message(
		"Splash world position must match camera-plane projection of logical dust screen anchor").is_true()

	# gfxQuality 0 rejects every collision splash; gfxQuality 1 accepts roll 99.
	events.GfxQualityOverrideForTest = 0.0
	events.RainSplashRollOverrideForTest = 0
	spawn_before = int(events.RainSplashSpawnCount)
	events.SpawnRainSplashAtScreenForTest(Vector2(960.0, 540.0), Vector2(0.0, 14.0))
	assert_int(events.RainSplashSpawnCount).is_equal(spawn_before)
	events.GfxQualityOverrideForTest = 1.0
	events.RainSplashRollOverrideForTest = 99
	events.WaterStyleFountainOverrideForTest = 12
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.CurrentWaterStyleForTest).is_equal(12)
	events.SpawnRainSplashAtScreenForTest(Vector2(960.0, 540.0), Vector2(0.0, 14.0))
	assert_int(events.RainSplashSpawnCount).is_equal(spawn_before + 1)
	assert_int(events.LastRainSplashDustType).is_equal(288)
	assert_int(events.ActiveRainSplashCount).is_equal(2)

	# Water dust lifecycle: net scale -0.025/tick, alpha +2/tick, 24-tick life.
	# Motion must stay in screen-plane pixels: position += velocity (px/tick) and the
	# billboard world position must re-project from the updated screen point.
	var splash_screen_before: Vector2 = events.FirstActiveRainSplashScreenPositionForTest
	var splash_velocity_before: Vector2 = events.FirstActiveRainSplashVelocityForTest
	events.AdvanceRainSplashesForTest(1.0 / 60.0)
	assert_int(events.ActiveRainSplashCount).is_equal(2)
	var splash_screen_after: Vector2 = events.FirstActiveRainSplashScreenPositionForTest
	assert_bool(splash_screen_after.is_equal_approx(
		splash_screen_before + splash_velocity_before)).override_failure_message(
			"Splash must move by velocity in screen-plane pixels, got %s -> %s vel %s" % [
				str(splash_screen_before), str(splash_screen_after),
				str(splash_velocity_before)]).is_true()
	var splash_node_expected: Vector3 = events.ProjectRainScreenPointWorldForTest(
		splash_screen_after + Vector2(4.0, 4.0))
	assert_bool(events.FirstActiveRainSplashNodeWorldPositionForTest.distance_to(
		splash_node_expected) < 0.001).override_failure_message(
			"Splash billboard must be re-projected from its updated screen position").is_true()
	events.AdvanceRainSplashesForTest(0.5)
	assert_int(events.ActiveRainSplashCount).is_equal(0)

	events.WaterStyleFountainOverrideForTest = -1
	events.GfxQualityOverrideForTest = 1.0
	events.RainSplashRollOverrideForTest = -1
	events.RainViewportWidthOverrideForTest = -1.0
	await Helper.dispose_world(self, world)


func test_rain_multimesh_750_pool_and_continuous_atmo_world_rows() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var terrain = world.get_node("Terrarin")
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.SetShimmerAlphaForTest(0.0)
	events.SnowCoverageOverrideForTest = 0.0
	events.RainAnyDangerOverrideForTest = 0
	events.RainViewportWidthOverrideForTest = 1920.0
	events.RainGroundCollisionDisabledForTest = true
	events.GfxQualityOverrideForTest = 1.0
	cycle.CurrentDepth = 0
	cycle.ForceVisualBiomeForTest("Forest")
	events.SetBackgroundStyleForTest(0, 0.0)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)

	# Vanilla Main.maxRain = 750; one MultiMesh draw call holds the whole pool.
	assert_int(events.RainDropPoolCapacityForTest).is_equal(750)
	var rain_mm: MultiMeshInstance3D = events.RainDropMultiMeshForTest
	assert_object(rain_mm).is_not_null()
	assert_int(rain_mm.multimesh.instance_count).is_equal(750)
	assert_bool(rain_mm.multimesh.use_custom_data).is_true()
	assert_bool(rain_mm.material_override is ShaderMaterial).is_true()

	# Vanilla UpdateAtmosphereTransparencyToSkyColor row formula uses the global
	# TerrainPass worldSurface = max column surface row + 25:
	# atmo = clamp((tileRow - (65 + 10*num)) / (worldSurface/5), 0, 1).
	var sky_y := float(events.SkyCeilingYForTest)
	var base_row := 65.0 + 10.0 * pow(6400.0 / 4200.0, 2.0)
	var saved_pos := player.global_position
	var local_pos: Vector3 = terrain.to_local(saved_pos)
	var world_surface_row := float(events.GlobalWorldSurfaceRowForTest)
	var column_surface := int(events.SurfaceHeightAtColumnForTest(
		int(floor(local_pos.x)), int(floor(local_pos.z))))
	var column_surface_row := float(events.WorldRowAtLocalY(float(column_surface)))
	assert_bool(world_surface_row > column_surface_row + 24.999).override_failure_message(
		"Global worldSurface row must be max surface row mapped to vanilla maxTilesY + 25").is_true()
	var background_threshold := float(events.BackgroundLightningThresholdRowForTest())
	assert_float(background_threshold).is_equal_approx(
		65.0 + 10.0 * float(events.BackgroundLightningAtmoNumForTest()) +
		world_surface_row / 5.0, 0.0001)
	assert_float(events.ComputeAtmosphereTransparencyForRowsForTest(
		base_row, world_surface_row)).is_equal_approx(0.0, 0.0001)
	assert_float(events.ComputeAtmosphereTransparencyForRowsForTest(
		base_row + world_surface_row / 10.0, world_surface_row)).is_equal_approx(0.5, 0.0001)
	assert_float(events.ComputeAtmosphereTransparencyForRowsForTest(
		base_row + world_surface_row / 5.0, world_surface_row)).is_equal_approx(1.0, 0.0001)
	assert_float(events.ComputeAtmosphereTransparencyForRowsForTest(
		base_row + world_surface_row, world_surface_row)).is_equal_approx(1.0, 0.0001)
	# World row <-> local Y mapping uses vanilla maxTilesY across the 3D vertical span
	# (Medium 1800 rows), not 1:1 voxel rows.
	var max_tiles_y := float(events.VanillaMaxTilesYForTest)
	var vertical_span := float(events.VerticalSpanVoxelsForTest)
	assert_float(max_tiles_y).is_equal_approx(1800.0, 0.0001)
	assert_float(vertical_span).is_equal_approx(
		sky_y - float(events.MinWorldYForTest), 0.0001)
	var probe_local_y := 123.25
	var row_from_local := float(events.WorldRowAtLocalY(probe_local_y))
	assert_float(row_from_local).override_failure_message(
		"WorldRowAtLocalY must scale by maxTilesY/span").is_equal_approx(
			(sky_y - probe_local_y) * max_tiles_y / vertical_span, 0.0001)
	assert_float(float(events.LocalYAtWorldRow(row_from_local))).is_equal_approx(
		probe_local_y, 0.0001)
	assert_float(float(events.WorldRowAtLocalY(float(events.MinWorldYForTest)))).is_equal_approx(
		max_tiles_y, 0.0001)

	# atmo = 0.9 at a global world row scales NewRain cap by 0.9^9:
	# int(750 * 0.387420489) = 290.
	var row_at_09 := base_row + 0.9 * world_surface_row / 5.0
	var local_y_09 := float(events.LocalYAtWorldRow(row_at_09))
	player.global_position = terrain.to_global(
		Vector3(local_pos.x, local_y_09, local_pos.z))
	var expected_atmo := clampf(
		(row_at_09 - base_row) / (world_surface_row / 5.0), 0.0, 1.0)
	assert_float(events.ComputeRainAtmoAtLocalForTest(
		local_pos.x, local_pos.z, local_y_09)).is_equal_approx(expected_atmo, 0.0001)
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	events.StartRain(true, 1.0)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_float(events.CurrentRainAtmo).override_failure_message(
		"CurrentRainAtmo must follow continuous world-row formula").is_equal_approx(
		expected_atmo, 0.001)
	assert_int(events.LastRainMaxActiveForTest).override_failure_message(
		"atmo 0.9 cap = int(750 * 0.9^9) = 290").is_equal(290)
	for _i in range(12):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.ActiveVisibleRainDropCount).is_equal(290)
	assert_int(rain_mm.multimesh.visible_instance_count).is_equal(290)

	# atmo < 0.4 forces NewRain num2 = 0; existing drops remain active and fall out.
	var row_low := base_row + 0.39 * world_surface_row / 5.0
	var local_y_low := float(events.LocalYAtWorldRow(row_low))
	player.global_position = terrain.to_global(
		Vector3(local_pos.x, local_y_low, local_pos.z))
	events.AdvanceRainVisualsForTest(0.0)
	assert_float(events.CurrentRainAtmo).is_equal_approx(0.39, 0.001)
	assert_int(events.LastRainMaxActiveForTest).override_failure_message(
		"atmo < 0.4 must zero Rain.NewRain active cap").is_equal(0)
	assert_int(events.ActiveVisibleRainDropCount).override_failure_message(
		"atmo cutoff must retain existing drops until they finish falling").is_equal(290)
	for _i in range(120):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.ActiveVisibleRainDropCount).is_equal(0)

	# Back at the surface, atmo clamps to 1 and full 750 drops spawn into MultiMesh.
	player.global_position = saved_pos
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	events.StartRain(true, 1.0)
	for _i in range(24):
		events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_float(events.CurrentRainAtmo).is_equal_approx(1.0, 0.001)
	assert_int(events.LastRainMaxActiveForTest).is_equal(750)
	assert_int(events.ActiveVisibleRainDropCount).is_equal(750)
	assert_int(rain_mm.multimesh.visible_instance_count).is_equal(750)
	assert_bool(events.RainDropMultiMeshActiveForTest).is_true()
	# Regression: global worldSurface row makes both rain atmo and background
	# lightning threshold identical across columns with different local terrain.
	var base_x := int(floor(local_pos.x))
	var base_z := int(floor(local_pos.z))
	var surface0 := int(events.SurfaceHeightAtColumnForTest(base_x, base_z))
	var varied_dx := -1
	for dx in range(1, 120):
		if int(events.SurfaceHeightAtColumnForTest(base_x + dx, base_z)) != surface0:
			varied_dx = dx
			break
	assert_bool(varied_dx > 0).override_failure_message(
		"Expected terrain surface variation across columns").is_true()
	if varied_dx > 0:
		var probe_y := 150.0
		var atmo0 := float(events.ComputeRainAtmoAtLocalForTest(base_x, base_z, probe_y))
		var atmo1 := float(events.ComputeRainAtmoAtLocalForTest(
			base_x + varied_dx, base_z, probe_y))
		assert_float(atmo0).override_failure_message(
			"Rain atmo must use global worldSurface row, not per-column surface").is_equal_approx(
			atmo1, 0.0001)
		assert_float(float(events.BackgroundLightningMaxLocalYForTest())).is_equal_approx(
			float(events.LocalYAtWorldRow(background_threshold)), 0.0001)

	events.GfxQualityOverrideForTest = 1.0
	events.RainViewportWidthOverrideForTest = -1.0
	events.RainAnyDangerOverrideForTest = -1
	events.SnowCoverageOverrideForTest = -1.0
	events.RainGroundCollisionDisabledForTest = false
	events.StopRain(true)
	events.ClearRainDropsForTest()
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	await Helper.dispose_world(self, world)


func test_rain_update_solid_and_wet_screen_2x2px_rect_collision() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.ClearWeatherParticlesForTest()
	events.ClearRainDropsForTest()
	events.RainViewportWidthOverrideForTest = 1920.0
	events.RainGroundCollisionDisabledForTest = false
	events.RainSplashRollOverrideForTest = 0
	events.GfxQualityOverrideForTest = 1.0
	events.SetShimmerAlphaForTest(0.0)
	events.SnowCoverageOverrideForTest = -1.0
	events.WaterStyleFountainOverrideForTest = -1
	var tool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE
	var screen_size: Vector2 = events.RainScreenPlaneSizeForTest
	assert_float(screen_size.x).is_equal_approx(1920.0, 0.001)
	assert_float(screen_size.y).is_equal_approx(1080.0, 0.001)
	var fall_vel: Vector2 = events.RainFallVelocityPxPerTick
	assert_bool(fall_vel.is_equal_approx(Vector2(0.0, 14.0))).is_true()
	# Vanilla Collision.WetCollision(Position, 2, 2) inner probe geometry:
	# rectangle (Position.X, Position.Y + 1, 2, 1).
	var wet_rect: Rect2 = events.RainWetProbeRectForTest(Vector2(100.0, 200.0))
	assert_bool(wet_rect.position.is_equal_approx(Vector2(100.0, 201.0))).is_true()
	assert_bool(wet_rect.size.is_equal_approx(Vector2(2.0, 1.0))).is_true()
	# Explicit 16px vanilla tile-grid mapping for the camera weather plane.
	var tile_probe := Vector2(screen_size.x * 0.5, screen_size.y * 0.25)
	var tile_list: Array = events.RainScreenPointVanillaTileForTest(tile_probe)
	assert_int(tile_list.size()).override_failure_message(
		"Rain screen point must map to one vanilla 16px tile").is_equal(1)
	var mapped_tile_cell: Vector3i = events.RainVanillaTileCellForTest(tile_list[0])
	assert_bool(mapped_tile_cell.x != -2147483648).override_failure_message(
		"Vanilla tile index must map back to a 3D voxel cell").is_true()
	var rect_tile_list: Array = events.RainScreenRectVanillaTilesForTest(tile_probe, 2.0, 2.0)
	assert_bool(rect_tile_list.size() >= 1).is_true()
	var rain_rect_cells: Array = events.RainScreenRectVoxelCellsForTest(tile_probe, 2.0, 2.0)
	var rain_tile_cells := {}
	for tile in rect_tile_list:
		for tc in events.RainCellsForVanillaTileForTest(tile):
			rain_tile_cells[tc] = true
	for mapped_probe_cell in rain_rect_cells:
		assert_bool(rain_tile_cells.has(mapped_probe_cell)).is_true()
	# Vanilla Rain.MakeRain skips NewRain when the clamped tile is solid or has a wall.
	_clear_rain_screen_cells(tool, events, tile_probe, tile_probe, 4.0, 4.0)
	tool.set_voxel(mapped_tile_cell, 0)
	assert_bool(events.IsRainSpawnBlockedAtScreenForTest(tile_probe)).is_false()
	tool.set_voxel(mapped_tile_cell, int(world.GetBlockModel("Stone")))
	assert_bool(events.IsRainSpawnBlockedAtScreenForTest(tile_probe)).override_failure_message(
		"Rain.MakeRain must skip spawn when mapped tile has an active solid tile").is_true()
	tool.set_voxel(mapped_tile_cell, 0)
	assert_bool(events.IsRainSpawnBlockedAtScreenForTest(tile_probe)).is_false()

	# 1. Vanilla Collision.SolidCollision(position, 2, 2): the 2x2 px screen
	# rectangle is projected onto the camera weather plane and mapped to actual
	# world voxel cells. Find a screen point whose 2x2 rect lies in one voxel.
	var probe := Vector2.ZERO
	var target_cell := Vector3i.ZERO
	var found_probe := false
	var base_probe := Vector2(screen_size.x * 0.5, screen_size.y * 0.35)
	for shift in range(0, 600, 7):
		var cand := base_probe + Vector2(float(shift % 120), float((shift / 120) * 11))
		var c_center: Vector3i = events.ProjectRainScreenPointVoxelForTest(cand + Vector2(1.0, 1.0))
		if c_center.x == -2147483648:
			continue
		var same_cell := true
		for corner in [Vector2(0.0, 0.0), Vector2(2.0, 0.0), Vector2(0.0, 2.0), Vector2(2.0, 2.0)]:
			if events.ProjectRainScreenPointVoxelForTest(cand + corner) != c_center:
				same_cell = false
				break
		if same_cell:
			probe = cand
			target_cell = c_center
			found_probe = true
			break
	assert_bool(found_probe).override_failure_message(
		"Must find a screen point whose 2x2px rect maps into one actual voxel cell").is_true()
	_clear_rain_screen_cells(tool, events, probe - fall_vel * 2.0, probe + fall_vel * 6.0, 4.0, 4.0)
	assert_bool(events.IsRainSolidCollisionAtScreenForTest(probe)).override_failure_message(
		"Cleared screen-plane air cells must not report SolidCollision").is_false()
	tool.set_voxel(target_cell, int(world.GetBlockModel("Stone")))
	assert_bool(events.IsRainSolidCollisionAtScreenForTest(probe)).override_failure_message(
		"Solid voxel at the camera-projected 2x2px rect must trigger SolidCollision").is_true()
	var rect_cells: Array = events.RainScreenRectVoxelCellsForTest(probe, 2.0, 2.0)
	assert_bool(rect_cells.has(target_cell)).is_true()

	# 2x2px rectangle overlap across a cell boundary: find a nearby screen origin
	# whose 2x2 rect covers two cells, then place solid only in the far cell.
	var multi_origin := probe
	var multi_cells: Array = []
	for axis in [Vector2(1.0, 0.0), Vector2(0.0, 1.0), Vector2(1.0, 1.0)]:
		for step in range(1, 220):
			for sign in [-1.0, 1.0]:
				var cand2: Vector2 = probe + axis * sign * float(step)
				var cells2: Array = events.RainScreenRectVoxelCellsForTest(cand2, 2.0, 2.0)
				if cells2.size() >= 2:
					multi_origin = cand2
					multi_cells = cells2
					break
			if multi_cells.size() >= 2:
				break
		if multi_cells.size() >= 2:
			break
	assert_bool(multi_cells.size() >= 2).override_failure_message(
		"2x2px rect must cover two voxel cells when centered near a cell boundary").is_true()
	_clear_rain_screen_cells(tool, events, multi_origin - Vector2(6.0, 6.0),
		multi_origin + Vector2(8.0, 8.0), 4.0, 4.0)
	assert_bool(events.IsRainSolidCollisionAtScreenForTest(multi_origin)).is_false()
	var far_cell: Vector3i = multi_cells[multi_cells.size() - 1]
	tool.set_voxel(far_cell, int(world.GetBlockModel("Stone")))
	assert_bool(events.IsRainSolidCollisionAtScreenForTest(multi_origin)).override_failure_message(
		"2x2px SolidCollision rect must overlap the second mapped voxel cell").is_true()
	tool.set_voxel(far_cell, 0)

	# Restore only the target solid cell for drop/splash integration.
	_clear_rain_screen_cells(tool, events, probe - fall_vel * 2.0, probe + fall_vel * 6.0, 4.0, 4.0)
	tool.set_voxel(target_cell, int(world.GetBlockModel("Stone")))
	events.ClearRainDropsForTest()
	var splash_before := int(events.RainSplashSpawnCount)
	var solid_drop := int(events.SpawnRainDropAtScreenForTest(probe - fall_vel, 1.0, 0))
	assert_int(solid_drop).is_greater_equal(0)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.LastRainCollisionKindForTest).override_failure_message(
		"Rain.Update must detect mapped 2x2px SolidCollision").is_equal(1)
	assert_bool(events.RainDropVisibleForTest(solid_drop)).is_false()
	assert_int(events.RainSplashSpawnCount).is_equal(splash_before + 1)
	# Vanilla Rain.Update: Dust.NewDust(position - velocity, 2, 2) with width 2
	# resolves +4 jitter, then dust.position.X -= 2 and Y += 2 -> old position + (2,6).
	var expected_dust_screen: Vector2 = probe - fall_vel + Vector2(2.0, 6.0)
	assert_bool(events.LastRainSplashScreenPosition.is_equal_approx(expected_dust_screen)).override_failure_message(
		"Splash logical dust screen position must be hit - velocity + (2,6), got %s vs %s" % [
			str(events.LastRainSplashScreenPosition), str(expected_dust_screen)]).is_true()
	var expected_dust_world: Vector3 = events.ProjectRainScreenPointWorldForTest(expected_dust_screen)
	assert_bool(events.LastRainSplashWorldPosition.distance_to(expected_dust_world) < 0.001).override_failure_message(
		"Splash world position must be the camera-plane mapped dust position").is_true()

	# 3. Aggregated-dt traversal still catches the solid cell when the endpoint is
	# beyond the platform (sub-sampled <=0.5 voxel screen-plane trajectory).
	events.ClearRainDropsForTest()
	splash_before = int(events.RainSplashSpawnCount)
	var tunnel_drop := int(events.SpawnRainDropAtScreenForTest(probe - fall_vel * 6.0, 1.0, 0))
	assert_int(tunnel_drop).is_greater_equal(0)
	events.AdvanceRainVisualsForTest(0.2)
	assert_int(events.LastRainCollisionKindForTest).override_failure_message(
		"Rain.Update aggregated dt must not tunnel past the mapped 2x2px solid cell").is_equal(1)
	assert_bool(events.RainDropVisibleForTest(tunnel_drop)).is_false()
	assert_int(events.RainSplashSpawnCount).is_equal(splash_before + 1)
	tool.set_voxel(target_cell, 0)

	# 4. Vanilla WetCollision(position, 2, 2) uses the inner 2x1 px rect at y+1.
	# A fluid volume touching only the top 1px row must not collide; fluid on the
	# inner probe must collide and mark the splash as wet.
	var wet_probe := Vector2(screen_size.x * 0.25, screen_size.y * 0.35)
	_clear_rain_screen_cells(tool, events, wet_probe - fall_vel, wet_probe + Vector2(4.0, 4.0), 4.0, 4.0)
	assert_bool(events.IsRainSolidCollisionAtScreenForTest(wet_probe)).is_false()
	var top_row_world: Vector3 = events.ProjectRainScreenPointWorldForTest(
		wet_probe + Vector2(1.0, 0.5))
	world.FluidSystem.AddFluidBox("RainScreenTopRowOnly", 1, top_row_world,
		Vector3(0.002, 0.002, 0.002))
	assert_bool(events.IsRainWetCollisionAtScreenForTest(wet_probe)).override_failure_message(
		"WetCollision inner rect ignores the top 1px row of the 2x2px footprint").is_false()
	var inner_world: Vector3 = events.ProjectRainScreenPointWorldForTest(
		wet_probe + Vector2(1.0, 1.5))
	world.FluidSystem.AddFluidBox("RainScreenInnerProbe", 1, inner_world,
		Vector3(0.02, 0.02, 0.02))
	assert_bool(events.IsRainWetCollisionAtScreenForTest(wet_probe)).override_failure_message(
		"Fluid on the inner 2x1px wet probe must trigger WetCollision").is_true()
	events.ClearRainDropsForTest()
	splash_before = int(events.RainSplashSpawnCount)
	var wet_drop := int(events.SpawnRainDropAtScreenForTest(wet_probe - fall_vel, 1.0, 0))
	assert_int(wet_drop).is_greater_equal(0)
	events.AdvanceRainVisualsForTest(1.0 / 60.0)
	assert_int(events.LastRainCollisionKindForTest).override_failure_message(
		"Rain.Update must detect mapped 2x2px WetCollision").is_equal(2)
	assert_bool(events.RainDropVisibleForTest(wet_drop)).is_false()
	assert_int(events.RainSplashSpawnCount).is_equal(splash_before + 1)
	expected_dust_screen = wet_probe - fall_vel + Vector2(2.0, 6.0)
	assert_bool(events.LastRainSplashScreenPosition.is_equal_approx(expected_dust_screen)).is_true()

	# 5. Partial simulation cell: WetCollision still uses the liquid surface height
	# within the cell. Find a mapped screen point whose inner probe lies at 40..50%
	# of a cell; level 1 (~33% height) is dry while level 4 (~60% height) is wet.
	var sim_probe := Vector2.ZERO
	var sim_cell := Vector3i.ZERO
	var found_sim := false
	var sim_base := Vector2(screen_size.x * 0.75, screen_size.y * 0.35)
	for dy in range(-160, 161, 2):
		var cand_sim := sim_base + Vector2(0.0, float(dy))
		var sim_world: Vector3 = events.ProjectRainScreenPointWorldForTest(
			cand_sim + Vector2(1.0, 1.5))
		var sim_local: Vector3 = terrain.to_local(sim_world)
		var frac_y: float = sim_local.y - floorf(sim_local.y)
		if frac_y < 0.40 or frac_y > 0.50:
			continue
		var cell_candidate := Vector3i(int(floor(sim_local.x)), int(floor(sim_local.y)), int(floor(sim_local.z)))
		var same_cell := true
		for iy in range(2):
			for ix in range(3):
				var sp := cand_sim + Vector2(1.0, 0.0) + Vector2(
					(float(ix) + 0.5) * 2.0 / 3.0, (float(iy) + 0.5) * 1.0 / 2.0)
				if events.ProjectRainScreenPointVoxelForTest(sp) != cell_candidate:
					same_cell = false
					break
			if not same_cell:
				break
		if same_cell:
			sim_probe = cand_sim
			sim_cell = cell_candidate
			found_sim = true
			break
	assert_bool(found_sim).override_failure_message(
		"Must find a mapped 2x1px wet probe inside a single voxel cell at 40..50% height").is_true()
	_clear_rain_screen_cells(tool, events, sim_probe - fall_vel, sim_probe + Vector2(4.0, 4.0), 4.0, 4.0)
	world.FluidSystem.SetSimulationCell(sim_cell, 1, 1)
	assert_bool(events.IsRainWetCollisionAtScreenForTest(sim_probe)).override_failure_message(
		"Level 1 (~33% liquid surface) must be below the mapped 40..50% probe").is_false()
	world.FluidSystem.SetSimulationCell(sim_cell, 1, 4)
	assert_bool(events.IsRainWetCollisionAtScreenForTest(sim_probe)).override_failure_message(
		"Level 4 (~60% liquid surface) must wet the mapped 40..50% probe").is_true()

	events.ClearRainDropsForTest()
	events.StopRain(true)
	events.RainViewportWidthOverrideForTest = -1.0
	events.RainGroundCollisionDisabledForTest = false
	events.RainSplashRollOverrideForTest = -1
	events.GfxQualityOverrideForTest = 1.0
	events.SnowCoverageOverrideForTest = -1.0
	await Helper.dispose_world(self, world)


func _clear_rain_screen_cells(tool, events, from_screen: Vector2, to_screen: Vector2,
		half_w: float = 2.0, half_h: float = 2.0) -> void:
	var seen := {}
	for i in range(25):
		var p: Vector2 = from_screen.lerp(to_screen, float(i) / 24.0)
		for off in [Vector2.ZERO, Vector2(half_w, 0.0), Vector2(0.0, half_h),
				Vector2(half_w, half_h), Vector2(-half_w, -half_h),
				Vector2(half_w, -half_h), Vector2(-half_w, half_h)]:
			var c: Vector3i = events.ProjectRainScreenPointVoxelForTest(p + off)
			if c.x == -2147483648 or c.y == -2147483648 or c.z == -2147483648:
				continue
			if not seen.has(c):
				seen[c] = true
				tool.set_voxel(c, 0)


func _fill_palette_box(tool, origin: Vector3i, models: Array, sx: int, sy: int, sz: int) -> void:
	var i := 0
	for x in range(sx):
		for y in range(sy):
			for z in range(sz):
				var model := int(models[i % models.size()])
				tool.set_voxel(origin + Vector3i(x, y, z), model)
				i += 1


func test_sandstorm_dust_palette_weights_by_vanilla_tile_groups() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var terrain = world.get_node("Terrarin")
	var local: Vector3 = terrain.to_local(player.global_position)
	# Move the player into open sky so the 169x124 planar SceneMetrics scan contains only
	# the test's four sand tone groups (all four in the player's local Z slice).
	player.global_position = terrain.to_global(Vector3(local.x, local.y + 30.0, local.z))
	# Let the VoxelViewer stream the chunks around the teleported player before
	# editing them (VoxelTool rejects edits on not-yet-loaded chunks).
	for _i in range(60):
		await get_tree().physics_frame
	await get_tree().process_frame
	var center: Vector3i = Vector3i(terrain.to_local(player.global_position).floor())
	var tool = terrain.get_voxel_tool()
	tool.channel = VoxelBuffer.CHANNEL_TYPE
	# TileID groups from Sandstorm.EmitDust:
	# 53/396/397 normal, 112/400/398 corrupt, 234/401/399 crimson, 116/403/402 hallow.
	_fill_palette_box(tool, center + Vector3i(-60, 4, 0),
		["Sand", "Sandstone", "HardenedSand"].map(func(id): return world.GetBlockModel(id)), 20, 5, 1)
	_fill_palette_box(tool, center + Vector3i(-30, 4, 0),
		["EbonsandBlock", "CorruptSandstone", "CorruptHardenedSand"].map(
			func(id): return world.GetBlockModel(id)), 20, 5, 1)
	_fill_palette_box(tool, center + Vector3i(0, 4, 0),
		["CrimsandBlock", "CrimsonSandstone", "CrimsonHardenedSand"].map(
			func(id): return world.GetBlockModel(id)), 20, 5, 1)
	_fill_palette_box(tool, center + Vector3i(30, 4, 0),
		["Pearlsand", "HallowSandstone", "HallowHardenedSand"].map(
			func(id): return world.GetBlockModel(id)), 20, 5, 1)
	# SetBlizzardForTest(false) forces UpdateBlizzardState(0) -> SceneMetrics scan.
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerSandstormYellowTileCount)).override_failure_message(
		"Normal sand group 53/396/397 must count Sand/Sandstone/HardenedSand").is_equal(100)
	assert_int(int(events.PlayerSandstormPurpleTileCount)).override_failure_message(
		"Corrupt sand group 112/400/398 must count Ebonsand/corrupt sandstone/hardened sand").is_equal(100)
	assert_int(int(events.PlayerSandstormCrimsonTileCount)).override_failure_message(
		"Crimson sand group 234/401/399 must count Crimsand/crimson sandstone/hardened sand").is_equal(100)
	assert_int(int(events.PlayerSandstormHallowTileCount)).override_failure_message(
		"Hallow sand group 116/403/402 must count Pearlsand/hallow sandstone/hardened sand").is_equal(100)
	# WeightedRandom cumulative order: normal, corrupt, crimson, hallow (each weight 100).
	assert_int(int(events.PickSandstormPaletteIndexForTest(0))).is_equal(0)
	assert_int(int(events.PickSandstormPaletteIndexForTest(99))).is_equal(0)
	assert_int(int(events.PickSandstormPaletteIndexForTest(100))).is_equal(1)
	assert_int(int(events.PickSandstormPaletteIndexForTest(199))).is_equal(1)
	assert_int(int(events.PickSandstormPaletteIndexForTest(200))).is_equal(2)
	assert_int(int(events.PickSandstormPaletteIndexForTest(299))).is_equal(2)
	assert_int(int(events.PickSandstormPaletteIndexForTest(300))).is_equal(3)
	assert_int(int(events.PickSandstormPaletteIndexForTest(399))).is_equal(3)

	# Empty sky scan: all palette counts zero -> WeightedRandom default/first normal sand.
	player.global_position = terrain.to_global(Vector3(local.x, local.y + 140.0, local.z))
	for _i in range(60):
		await get_tree().physics_frame
	await get_tree().process_frame
	events.SetBlizzardForTest(false)
	assert_int(int(events.PlayerSandstormYellowTileCount)).is_equal(0)
	assert_int(int(events.PlayerSandstormPurpleTileCount)).is_equal(0)
	assert_int(int(events.PlayerSandstormCrimsonTileCount)).is_equal(0)
	assert_int(int(events.PlayerSandstormHallowTileCount)).is_equal(0)
	assert_int(int(events.PickSandstormPaletteIndexForTest(0))).override_failure_message(
		"All-zero palette weights must return the first (normal sand) entry").is_equal(0)
	await Helper.dispose_world(self, world)


func test_overcast_dynamic_num3_and_camera_parallax() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var cycle = world.DayCycleNode
	var terrain = world.get_node("Terrarin")
	cycle.TimeFrozen = true
	cycle.ForceVisualBiomeForTest("Forest")
	events.SetCloudBackgroundForTest(100.0, 0.8)
	cycle.SetMinutes(600.0)
	await get_tree().process_frame
	await get_tree().process_frame
	var backdrop = cycle.SkyBackdrop
	assert_object(backdrop).is_not_null()
	if backdrop == null:
		await Helper.dispose_world(self, world)
		return
	var cam: Camera3D = player.get_node("FollowPlayer")
	var cam_local: Vector3 = terrain.to_local(cam.global_position)
	var base_num3 := float(backdrop.OvercastNum3)
	var expected_base_tile := (float(backdrop.OvercastMaxTilesY) * 0.3 +
		(float(backdrop.OvercastNominalSurface) - cam_local.y) * float(backdrop.OvercastSurfaceScale))
	var expected_base_num3 := float(backdrop.ComputeNum3ForTest(
		float(backdrop.OvercastSurfaceTiles), expected_base_tile))
	assert_float(base_num3).override_failure_message(
		"Surface eye camera num3 must map camera local Y through worldSurface/scAdj grid, got %f expected %f" % [
			base_num3, expected_base_num3]
		).is_equal_approx(expected_base_num3, 0.005)
	assert_float(float(backdrop.OvercastFarTop)).is_equal_approx(
		(base_num3 * 900.0 + 600.0 + float(backdrop.OvercastScAdj) +
			float(backdrop.OvercastPushTopHack)) / 1200.0, 0.001)
	assert_float(float(backdrop.OvercastNearTop)).is_equal_approx(
		(base_num3 * 1100.0 + 750.0 + float(backdrop.OvercastScAdj) +
			float(backdrop.OvercastPushTopHack)) / 1200.0, 0.001)
	# 0.5 + IEEERemainder(cameraPixelX*parallax, scaledWidth)/scaledWidth.
	assert_float(float(backdrop.OvercastFarCameraOffset)).override_failure_message(
		"Far camera phase must be 0.5+IEEERemainder(cameraPixelX*0.09,2048*1.65)/width").is_equal_approx(
			0.5 + (cam_local.x * 16.0 * 0.09) / (2048.0 * 1.65), 0.001)
	assert_float(float(backdrop.OvercastNearCameraOffset)).override_failure_message(
		"Near camera phase must be 0.5+IEEERemainder(cameraPixelX*0.12,1024*1.85)/width").is_equal_approx(
			0.5 + (cam_local.x * 16.0 * 0.12) / (1024.0 * 1.85), 0.001)

	# Raising the camera by 10 world units = 20 voxels maps 20*surfaceScale reference
	# tiles, shifting num3 by that / worldSurface.
	player.global_position += Vector3(0.0, 10.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(float(backdrop.OvercastNum3) - base_num3).override_failure_message(
		"Camera altitude +20 voxels must shift num3 by +20*surfaceScale/worldSurface").is_equal_approx(
			20.0 * float(backdrop.OvercastSurfaceScale) / float(backdrop.OvercastSurfaceTiles), 0.015)
	assert_float(float(backdrop.OvercastFarTop)).is_equal_approx(
		(float(backdrop.OvercastNum3) * 900.0 + 600.0 + float(backdrop.OvercastScAdj) +
			float(backdrop.OvercastPushTopHack)) / 1200.0, 0.001)

	# Moving sideways +4 world units = +8 voxels shifts IEEERemainder phase in UV.
	var far_offset_before := float(backdrop.OvercastFarCameraOffset)
	player.global_position += Vector3(4.0, 0.0, 0.0)
	await get_tree().process_frame
	await get_tree().process_frame
	var far_offset_after := float(backdrop.OvercastFarCameraOffset)
	assert_float(far_offset_after - far_offset_before).override_failure_message(
		"Camera +8 voxels X must shift far IEEERemainder phase").is_equal_approx(
			(8.0 * 16.0 * 0.09) / (2048.0 * 1.65), 0.001)
	await Helper.dispose_world(self, world)


func test_storm_noise_shaders_match_vanilla_screen_shader_fx() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var events = world.WorldEvents
	var backdrop = world.DayCycleNode.SkyBackdrop
	assert_object(backdrop).is_not_null()
	if backdrop == null:
		await Helper.dispose_world(self, world)
		return
	events.set_process(false)
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = 1
	events.SetWindForTest(0.6, 0.6)

	# Blizzard FilterBlizzardForeground / FilterBlizzardBackground preshader + defs.
	events.StartRain(true, 0.5)
	events.SetBlizzardForTest(true)
	events.AdvanceWeatherOverlayForTest(0.5)
	assert_bool(bool(events.StormNoiseFilterVisible)).override_failure_message(
		"Blizzard foreground filter must be visible outside").is_true()
	assert_bool(bool(events.StormNoiseFilterImageSize.is_equal_approx(Vector2(768, 192)))).override_failure_message(
		"Blizzard uImageSize1 = noise(256x256) * imageScale(3,0.75), got %s" %
		str(events.StormNoiseFilterImageSize)).is_true()
	assert_float(float(events.StormNoiseFilterSwirlFrequency)).override_failure_message(
		"Blizzard preshader swirl frequency").is_equal_approx(0.814873338, 0.00001)
	assert_float(float(events.StormNoiseFilterDirectionScale)).override_failure_message(
		"Blizzard preshader direction scale 0.06").is_equal_approx(0.06, 0.00001)
	assert_float(float(events.StormNoiseFilterColorBoost)).override_failure_message(
		"Blizzard foreground color boost 1.2").is_equal_approx(1.2, 0.0001)
	assert_float(float(events.StormNoiseFilterFeather)).override_failure_message(
		"Blizzard foreground feather 0.6").is_equal_approx(0.6, 0.0001)
	assert_float(float(events.StormNoiseFilterVignetteOffset)).override_failure_message(
		"Blizzard dp2add c17.y bias is 0").is_equal_approx(0.0, 0.0001)
	var blizzard_dir: Vector2 = events.StormNoiseFilterDirection
	assert_bool(blizzard_dir.x < 0.0 and blizzard_dir.y < 0.0).override_failure_message(
		"Blizzard direction (-wind,-1) normalized*(0.8,0.6), got %s" % str(blizzard_dir)).is_true()
	var blizzard_pos: Vector2 = events.StormNoiseFilterPosition
	var blizzard_target: Vector2 = events.StormNoiseFilterTargetPosition
	assert_bool(blizzard_target.is_equal_approx(blizzard_pos - Vector2(192, 192))).override_failure_message(
		"uTargetPosition must subtract Main.offScreenRange 192").is_true()
	assert_bool(bool(backdrop.StormBackgroundOverlayImageSize.is_equal_approx(Vector2(768, 192)))).is_true()
	assert_float(float(backdrop.StormBackgroundOverlaySwirlFrequency)).is_equal_approx(0.814873338, 0.00001)
	assert_float(float(backdrop.StormBackgroundOverlayDirectionScale)).is_equal_approx(0.06, 0.00001)
	assert_float(float(backdrop.StormBackgroundOverlayColorBoost)).override_failure_message(
		"FilterBlizzardBackground c14.y = 1.2").is_equal_approx(1.2, 0.0001)
	assert_float(float(backdrop.StormBackgroundOverlayOpacityScale)).override_failure_message(
		"FilterBlizzardBackground c14.z = 0.6").is_equal_approx(0.6, 0.0001)
	assert_bool(bool(backdrop.StormBackgroundOverlayTargetPosition.is_equal_approx(blizzard_target))).is_true()
	assert_bool(bool(backdrop.StormBackgroundOverlayDirection.is_equal_approx(blizzard_dir))).is_true()

	# Sandstorm FilterSandstormForeground / FilterSandstormBackground preshader + defs.
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.AdvanceWeatherOverlayForTest(1.1)
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	events.SetWindForTest(0.7, 0.7)
	events.AdvanceWeatherOverlayForTest(0.5)
	assert_bool(bool(events.StormNoiseFilterVisible)).override_failure_message(
		"Sandstorm foreground filter must be visible outside").is_true()
	assert_bool(bool(events.StormNoiseFilterImageSize.is_equal_approx(Vector2(256, 256)))).override_failure_message(
		"Sandstorm uImageSize1 = noise size * 1, got %s" % str(events.StormNoiseFilterImageSize)).is_true()
	assert_float(float(events.StormNoiseFilterSwirlFrequency)).override_failure_message(
		"Sandstorm preshader swirl frequency").is_equal_approx(0.407436669, 0.00001)
	assert_float(float(events.StormNoiseFilterDirectionScale)).override_failure_message(
		"Sandstorm preshader direction scale 0.01").is_equal_approx(0.01, 0.00001)
	assert_float(float(events.StormNoiseFilterColorBoost)).override_failure_message(
		"Sandstorm foreground color boost 1.2").is_equal_approx(1.2, 0.0001)
	assert_float(float(events.StormNoiseFilterFeather)).override_failure_message(
		"Sandstorm foreground feather 0.4").is_equal_approx(0.4, 0.0001)
	assert_float(float(events.StormNoiseFilterVignetteOffset)).is_equal_approx(0.0, 0.0001)
	var sand_dir: Vector2 = events.StormNoiseFilterDirection
	assert_bool(sand_dir.x < 0.0 and sand_dir.y < 0.0).override_failure_message(
		"Sandstorm direction (-wind,-1)*(20,0.1) normalized*(2,0.2), got %s" % str(sand_dir)).is_true()
	assert_bool(bool(backdrop.StormBackgroundOverlayImageSize.is_equal_approx(Vector2(256, 256)))).is_true()
	assert_float(float(backdrop.StormBackgroundOverlaySwirlFrequency)).is_equal_approx(0.407436669, 0.00001)
	assert_float(float(backdrop.StormBackgroundOverlayDirectionScale)).is_equal_approx(0.01, 0.00001)
	assert_float(float(backdrop.StormBackgroundOverlayColorBoost)).override_failure_message(
		"FilterSandstormBackground c14.y = 1.4").is_equal_approx(1.4, 0.0001)
	assert_float(float(backdrop.StormBackgroundOverlayOpacityScale)).override_failure_message(
		"FilterSandstormBackground c14.z = 0.2").is_equal_approx(0.2, 0.0001)
	assert_bool(bool(backdrop.StormBackgroundOverlayTargetPosition.is_equal_approx(
		events.StormNoiseFilterTargetPosition))).is_true()
	assert_bool(bool(backdrop.StormBackgroundOverlayDirection.is_equal_approx(sand_dir))).is_true()

	# Exact ps_2_0 minimax cosine polynomial constants ported in both shaders.
	var filter_code := FileAccess.get_file_as_string("res://src/world/weather_noise_filter.gdshader")
	var dome_code := FileAccess.get_file_as_string("res://src/world/terraria_sky_dome.gdshader")
	var weather_code := (
		FileAccess.get_file_as_string("res://src/world/WorldEventManager.Weather.cs")
		+ "\n"
		+ FileAccess.get_file_as_string("res://src/world/WeatherOverlay.cs")
	)
	for key in ["-2.52398507e-7", "2.47609005e-5", "- 0.00138883968", "0.0416666418",
			"vignette_radius_offset", "feather"]:
		assert_bool(filter_code.contains(key)).override_failure_message(
			"Filter shader missing ScreenShader.fx definition %s" % key).is_true()
	# PRES c2.xy = 1.2*uTargetPosition, c3.xy = 1.4*uTargetPosition, c9.xy =
	# uTargetPosition; foreground t2 = lerp(uIntensity, 1, avg(screen.rgb)).
	for key in ["target_position * 1.2", "target_position * 1.4",
			"p + target_position", "mix(intensity, 1.0, screen_average)"]:
		assert_bool(filter_code.contains(key)).override_failure_message(
			"Filter shader missing exact ScreenShader.fx PRES/screen-average term %s" % key).is_true()
	for key in ["vec2(1.2) / size", "vec2(1.4) / size", "1.2 / size.x"]:
		assert_bool(filter_code.contains(key)).override_failure_message(
			"Filter shader must not use stale UV-texel offset/avg formula %s" % key).is_false()
	for key in ["-2.52398507e-7", "2.47609005e-5", "- 0.00138883968", "0.0416666418",
			"storm_overlay_opacity_scale", "storm_overlay_color_boost"]:
		assert_bool(dome_code.contains(key)).override_failure_message(
			"Dome shader missing Filter*Background definition %s" % key).is_true()
	for key in ["storm_overlay_target_position * 1.2",
			"storm_overlay_target_position * 1.4",
			"p + storm_overlay_target_position"]:
		assert_bool(dome_code.contains(key)).override_failure_message(
			"Dome shader missing exact Filter*Background PRES target-position term %s" % key).is_true()
	assert_bool(dome_code.contains("vec2(1.2) / image_size")).override_failure_message(
		"Dome shader must not use stale 1.2/image_size noise offset").is_false()
	for key in ["SandstormSwirlFrequency = 0.407436669f", "BlizzardSwirlFrequency = 0.814873338f",
			"SandstormDirectionScale = 0.01f", "BlizzardDirectionScale = 0.06f",
			"SandstormForegroundFeather = 0.4f", "BlizzardForegroundFeather = 0.6f",
			"SandstormBackgroundColorBoost = 1.4f", "BlizzardBackgroundColorBoost = 1.2f",
			"SandstormBackgroundOpacityScale = 0.2f", "BlizzardBackgroundOpacityScale = 0.6f"]:
		assert_bool(weather_code.contains(key)).override_failure_message(
			"Missing ScreenShader.fx preshader/def constant %s" % key).is_true()

	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = -1
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)


func test_outside_weather_effect_intensity_wall_and_filter_overlay_branch() -> void:
	var holder: Array = await _spawn_world()
	var world: Node = holder[0]
	var player: CharacterBody3D = holder[1]
	var events = world.WorldEvents
	var backdrop = world.DayCycleNode.SkyBackdrop
	assert_object(backdrop).is_not_null()
	events.set_process(false)
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetWindForTest(0.0, 0.0)
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_float(float(events.OutsideWeatherEffectIntensity)).is_equal_approx(1.0, 0.001)
	assert_bool(bool(events.PlayerBehindBackwall)).is_false()

	# Outside blizzard: full strength filter, zero background overlay.
	events.CoinRainLuckRollOverrideForTest = 1
	events.StartRain(true, 0.5)
	events.SetBlizzardForTest(true)
	events.AdvanceWeatherOverlayForTest(1.0)
	assert_float(float(events.BlizzardSkyOpacity)).is_equal_approx(1.0, 0.001)
	assert_float(float(events.StormNoiseFilterOpacity)).is_equal_approx(1.0, 0.002)
	assert_float(float(events.StormNoiseOverlayOpacity)).is_equal_approx(0.0, 0.002)
	assert_float(float(events.StormNoiseFilterIntensity)).is_equal_approx(0.46, 0.002)
	if backdrop != null:
		assert_float(float(backdrop.StormBackgroundOverlayOpacity)).is_equal_approx(0.0, 0.002)

	# Place a background wall face on the air cell containing the player.
	var terrain = world.get_node("Terrarin")
	var local: Vector3 = terrain.to_local(player.global_position)
	var cell := Vector3i(local.floor())
	var solid_cell := cell + Vector3i(-1, 0, 0)
	assert_bool(bool(world.Walls.PlaceWall(solid_cell, Vector3i(1, 0, 0), "WoodWall"))).override_failure_message(
		"Test wall must be placed adjacent to the player").is_true()
	events.SetBlizzardForTest(true)
	assert_bool(bool(events.PlayerBehindBackwall)).override_failure_message(
		"Adjacent background wall must set SceneMetrics.BehindBackwall").is_true()

	# SceneState MoveTowards(behind ? -0.1 : 1.1, 0.005/tick): 1.1 -> 0.5 in 2s -> intensity 0.5.
	events.AdvanceOutsideWeatherEffectIntensityForTest(2.0)
	assert_float(float(events.OutsideWeatherEffectIntensity)).override_failure_message(
		"2s behind wall must ease outsideWeatherEffectIntensity to 0.5").is_equal_approx(0.5, 0.02)
	events.AdvanceWeatherOverlayForTest(0.01)
	assert_float(float(events.StormNoiseFilterOpacity)).override_failure_message(
		"Blizzard filter opacity must be strength*0.5").is_equal_approx(0.5, 0.02)
	assert_float(float(events.StormNoiseOverlayOpacity)).override_failure_message(
		"Blizzard background overlay opacity must be 1-strength*0.5").is_equal_approx(0.5, 0.02)
	assert_float(float(events.StormNoiseFilterIntensity)).override_failure_message(
		"Blizzard filter intensity = 0.5*0.4*1*0.9+0.1").is_equal_approx(0.28, 0.02)
	assert_float(float(events.BlizzardOverlayStrength)).is_equal_approx(0.5, 0.02)
	if backdrop != null:
		assert_float(float(backdrop.StormBackgroundOverlayOpacity)).override_failure_message(
			"Sky backdrop must actually render the SimpleOverlay background branch").is_equal_approx(0.5, 0.02)
		assert_float(float(backdrop.StormBackgroundOverlayIntensity)).is_equal_approx(0.28, 0.02)

	# Behind wall long enough -> backing reaches -0.1 -> clamped outside intensity 0.
	events.AdvanceOutsideWeatherEffectIntensityForTest(4.0)
	assert_float(float(events.OutsideWeatherEffectIntensity)).is_equal_approx(0.0, 0.001)
	events.AdvanceWeatherOverlayForTest(0.01)
	assert_bool(bool(events.StormNoiseFilterVisible)).is_false()
	assert_float(float(events.StormNoiseFilterOpacity)).is_equal_approx(0.0, 0.002)
	assert_float(float(events.StormNoiseOverlayOpacity)).is_equal_approx(1.0, 0.002)
	assert_float(float(events.StormNoiseFilterIntensity)).is_equal_approx(0.1, 0.002)
	if backdrop != null:
		assert_float(float(backdrop.StormBackgroundOverlayOpacity)).is_equal_approx(1.0, 0.005)
		assert_float(float(backdrop.StormBackgroundOverlayIntensity)).is_equal_approx(0.1, 0.002)

	# Sandstorm inside the wall: filter opacity/intensity 0, background overlay active.
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.AdvanceWeatherOverlayForTest(1.1)
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	events.SetWindForTest(0.7, 0.7)
	events.AdvanceWeatherOverlayForTest(0.5)
	var severity := float(events.SandstormSeverity)
	var expected_strength := minf(1.0, severity * 1.5)
	assert_bool(bool(events.StormNoiseFilterVisible)).is_false()
	assert_float(float(events.StormNoiseFilterOpacity)).is_equal_approx(0.0, 0.002)
	assert_float(float(events.StormNoiseOverlayOpacity)).override_failure_message(
		"Sandstorm background overlay opacity = 0.5*min(1,severity*1.5)").is_equal_approx(
			0.5 * expected_strength, 0.01)
	assert_float(float(events.StormNoiseFilterIntensity)).is_equal_approx(0.0, 0.002)
	if backdrop != null:
		assert_float(float(backdrop.StormBackgroundOverlayOpacity)).is_equal_approx(
			0.5 * expected_strength, 0.01)
		assert_float(float(backdrop.StormBackgroundOverlayIntensity)).is_equal_approx(0.0, 0.002)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.StopRain(true)
	events.CoinRainLuckRollOverrideForTest = -1
	events.SetWindForTest(0.0, 0.0)
	await Helper.dispose_world(self, world)
