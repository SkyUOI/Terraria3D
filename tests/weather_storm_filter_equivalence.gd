extends SceneTree
# Reproducible rendered equivalence for exact ScreenShader.fx passes
# FilterSandstormForeground/Background and FilterBlizzardForeground/Background.
# Run: bash scripts/capture-game.sh weather_r79_storm_equivalence tests/weather_storm_filter_equivalence.gd 1536x900
# Asserts on/off frames, target-position panning drift, and sky background overlay.

var output := OS.get_environment("SCREENSHOT_DIR")
var failed := false
var start_ms := 0
var scene: Node
var player: CharacterBody3D
var events
var ui
var cycle

func _initialize() -> void:
	start_ms = Time.get_ticks_msec()
	call_deferred("run")

func _fail(message: String) -> void:
	failed = true
	push_error("WEATHER_STORM_EQUIV FAIL: " + message)
	print("WEATHER_STORM_EQUIV FAIL: " + message)

func _wait_frames(count: int = 4) -> void:
	for _i in range(count):
		await process_frame

func _capture() -> Image:
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	image.convert(Image.FORMAT_RGBA8)
	return image

func _save(image: Image, file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	image.save_png(output.path_join(file_name + ".png"))

func _diff_stats(a: Image, b: Image) -> Dictionary:
	var pa := a.get_data()
	var pb := b.get_data()
	var n := mini(pa.size(), pb.size())
	var stride := 4 * 5
	var samples := 0
	var changed := 0
	var sum_abs := 0.0
	var sr := 0.0
	var sg := 0.0
	var sb := 0.0
	var i := 0
	while i + 3 < n:
		var dr := int(pb[i]) - int(pa[i])
		var dg := int(pb[i + 1]) - int(pa[i + 1])
		var db := int(pb[i + 2]) - int(pa[i + 2])
		var abs_list := absi(dr) + absi(dg) + absi(db)
		sum_abs += abs_list
		if abs_list > 12:
			changed += 1
			sr += dr
			sg += dg
			sb += db
		samples += 1
		i += stride
	return {
		"samples": samples,
		"changed": changed,
		"mean_abs": sum_abs / maxf(1.0, samples * 3.0),
		"changed_frac": changed / maxf(1.0, samples),
		"avg_r": sr / maxf(1.0, changed),
		"avg_g": sg / maxf(1.0, changed),
		"avg_b": sb / maxf(1.0, changed),
	}

func run() -> void:
	Engine.max_physics_steps_per_frame = 60
	scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	events = scene.WorldEvents
	ui = scene.get_node("MainGameUI")
	cycle = scene.DayCycleNode
	# PrepareSpawn already places the player on the spawn surface; wait only for
	# the spawn voxel chunks/floor collision stream (no need to wait for the player
	# to land, which stretches to the physics cap on a busy machine).
	var spawn_ready := false
	for _i in range(600):
		await physics_frame
		if scene.IsSpawnReadyForEntry():
			spawn_ready = true
			break
	if not spawn_ready or Time.get_ticks_msec() - start_ms > 60000:
		_fail("world settle timeout")
		quit(1)
		return
	scene.get_node("SpawnManager/SpawnTimer").stop()
	for npc in get_nodes_in_group("npc"):
		npc.visible = false
		npc.set_physics_process(false)
	for enemy in get_nodes_in_group("enemy"):
		enemy.queue_free()
	player.Health = 100000
	player.HealthMax = 100000
	player.set_physics_process(false)
	scene.SetWorldDifficulty("Classic")
	cycle.TimeFrozen = true
	cycle.CurrentDepth = 0
	events.set_process(false)
	ui.set_process(false)
	cycle.set_process(false)
	scene.set_process(false)
	ui.visible = false

	var cam := Camera3D.new()
	scene.add_child(cam)
	cam.global_position = player.global_position + Vector3(1.2, 2.0, 3.4)
	cam.look_at(player.global_position + Vector3(0.0, 4.5, 0.0), Vector3.UP)
	cam.fov = 70.0
	cam.current = true

	var overlay: Control = events.get_node("WeatherOverlayLayer/WeatherOverlay")
	overlay.set_process(false)
	var storm_rect: Control = overlay.get_node_or_null("StormNoiseFilter")
	if storm_rect == null:
		_fail("StormNoiseFilter ColorRect missing")
		quit(1)
		return
	events.AutoWeatherEnabled = false
	events.StopRain(true)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetBlizzardForTest(false)
	events.SetWindForTest(0.7, 0.7)
	events.GfxQualityOverrideForTest = 1.0
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.SetNumCloudsForTest(0, 0)
	events.SnowCoverageOverrideForTest = -1.0
	events.SetWaveQualityForTest(0)
	ui.RefreshIngameEffectOverlaysForTest()
	cycle.SetMinutes(600.0)
	cycle.ForceVisualBiomeForTest("Forest")
	events.AdvanceOutsideWeatherEffectIntensityForTest(10.0)
	await create_timer(1.0).timeout
	await _wait_frames(6)

	# ── Sandstorm foreground (outside filter) ───────────────────────────────
	cycle.CurrentDepth = 0
	events.SetWindForTest(0.7, 0.7)
	events.SetSandstormZoneForTest(true)
	events.StartSandstorm()
	events.AdvanceWeatherAtmosphere(2.0)
	events.AdvanceWeatherOverlayForTest(1.0)
	if not bool(events.StormNoiseFilterVisible):
		_fail("Sandstorm foreground filter must be visible outside")
	storm_rect.visible = false
	await _wait_frames(3)
	var sand_off := await _capture()
	_save(sand_off, "r79_sandstorm_foreground_off")
	storm_rect.visible = true
	await _wait_frames(3)
	var sand_on := await _capture()
	_save(sand_on, "r79_sandstorm_foreground_on")
	var sand_stats := _diff_stats(sand_off, sand_on)
	print("WEATHER_STORM_EQUIV SANDSTORM_FG opacity=%.3f intensity=%.3f target=%s avg_rgb=(%.2f,%.2f,%.2f) mean_abs=%.4f changed_frac=%.4f" % [
		float(events.StormNoiseFilterOpacity), float(events.StormNoiseFilterIntensity),
		str(events.StormNoiseFilterTargetPosition), float(sand_stats["avg_r"]),
		float(sand_stats["avg_g"]), float(sand_stats["avg_b"]),
		float(sand_stats["mean_abs"]), float(sand_stats["changed_frac"])])
	if float(sand_stats["mean_abs"]) <= 0.01:
		_fail("Sandstorm foreground filter must visibly change pixels")
	if float(sand_stats["changed_frac"]) <= 0.002:
		_fail("Sandstorm foreground filter changed fraction too small")
	# Panning target-position update must scroll the noise taps.
	var sand_target_before: Vector2 = events.StormNoiseFilterTargetPosition
	events.AdvanceWeatherOverlayForTest(0.5)
	await _wait_frames(3)
	var sand_shift := await _capture()
	_save(sand_shift, "r79_sandstorm_foreground_shift")
	var sand_shift_stats := _diff_stats(sand_on, sand_shift)
	print("WEATHER_STORM_EQUIV SANDSTORM_FG_SHIFT target=%s mean_abs=%.4f changed_frac=%.4f" % [
		str(events.StormNoiseFilterTargetPosition),
		float(sand_shift_stats["mean_abs"]), float(sand_shift_stats["changed_frac"])])
	if (events.StormNoiseFilterTargetPosition as Vector2).is_equal_approx(sand_target_before):
		_fail("Sandstorm visible target_position must pan over time")
	if float(sand_shift_stats["mean_abs"]) <= 0.002:
		_fail("Sandstorm panning must change rendered foreground")

	# ── Blizzard foreground (outside filter) ────────────────────────────────
	cycle.CurrentDepth = 0
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.AdvanceWeatherOverlayForTest(1.2)
	events.SetWindForTest(0.35, 0.35)
	events.StartRain(true, 0.5)
	events.SetBlizzardForTest(true)
	events.AdvanceWeatherOverlayForTest(1.0)
	if not bool(events.StormNoiseFilterVisible):
		_fail("Blizzard foreground filter must be visible outside")
	if not events.StormNoiseFilterImageSize.is_equal_approx(Vector2(768, 192)):
		_fail("Blizzard uImageSize1 must be noise(256x256)*(3,0.75)")
	storm_rect.visible = false
	await _wait_frames(3)
	var bliz_off := await _capture()
	_save(bliz_off, "r79_blizzard_foreground_off")
	storm_rect.visible = true
	await _wait_frames(3)
	var bliz_on := await _capture()
	_save(bliz_on, "r79_blizzard_foreground_on")
	var bliz_stats := _diff_stats(bliz_off, bliz_on)
	print("WEATHER_STORM_EQUIV BLIZZARD_FG opacity=%.3f intensity=%.3f avg_rgb=(%.2f,%.2f,%.2f) mean_abs=%.4f changed_frac=%.4f" % [
		float(events.StormNoiseFilterOpacity), float(events.StormNoiseFilterIntensity),
		float(bliz_stats["avg_r"]), float(bliz_stats["avg_g"]), float(bliz_stats["avg_b"]),
		float(bliz_stats["mean_abs"]), float(bliz_stats["changed_frac"])])
	if float(bliz_stats["mean_abs"]) <= 0.01:
		_fail("Blizzard foreground filter must visibly change pixels")
	if float(bliz_stats["changed_frac"]) <= 0.002:
		_fail("Blizzard foreground filter changed fraction too small")

	# ── SimpleOverlay Landscape background branches ─────────────────────────
	# Clear the foreground filter and drive the sky-dome background pass directly
	# with the same uniforms WeatherOverlay/SimpleOverlay passes in vanilla.
	storm_rect.visible = false
	events.StopRain(true)
	events.SetBlizzardForTest(false)
	events.AdvanceWeatherOverlayForTest(1.2)
	if bool(events.StormNoiseFilterVisible):
		_fail("Foreground filter must hide after clearing storm")
	var backdrop = cycle.SkyBackdrop
	if backdrop == null:
		_fail("SkyBackdrop missing")
		quit(1)
		return
	backdrop.SetStormBackgroundOverlay(0.0, 0.0, Color.WHITE, Color.WHITE,
		Vector2(256, 256), root.get_visible_rect().size, Vector2.ZERO, Vector2.ZERO,
		Vector2.ZERO, false, cycle.ColorOfTheSkies)
	await _wait_frames(3)
	var bg_off := await _capture()
	_save(bg_off, "r79_storm_background_off")
	var viewport: Vector2 = root.get_visible_rect().size
	var raw_screen: Vector2 = events.ResolveVanillaScreenPositionForShader(viewport)
	var screen_pos: Vector2 = raw_screen - Vector2(192, 192)
	var target_pos: Vector2 = Vector2(1.37, 2.71) - Vector2(192, 192)
	var sand_dir: Vector2 = Vector2(-1.99, -0.199).normalized() * Vector2(2.0, 0.2)
	backdrop.SetStormBackgroundOverlay(1.0, 0.4, Color(1.1, 1.0, 0.5), Color(0.7, 0.5, 0.3),
		Vector2(256, 256), viewport, screen_pos, target_pos, sand_dir, false,
		cycle.ColorOfTheSkies)
	await _wait_frames(3)
	var bg_sand := await _capture()
	_save(bg_sand, "r79_sandstorm_background_on")
	var bg_sand_stats := _diff_stats(bg_off, bg_sand)
	print("WEATHER_STORM_EQUIV SANDSTORM_BG opacity=%.3f scale=%.2f boost=%.2f mean_abs=%.4f changed_frac=%.4f" % [
		float(backdrop.StormBackgroundOverlayOpacity),
		float(backdrop.StormBackgroundOverlayOpacityScale),
		float(backdrop.StormBackgroundOverlayColorBoost),
		float(bg_sand_stats["mean_abs"]), float(bg_sand_stats["changed_frac"])])
	if float(bg_sand_stats["mean_abs"]) <= 0.01:
		_fail("Sandstorm background overlay must visibly change sky pixels")
	if float(bg_sand_stats["changed_frac"]) <= 0.002:
		_fail("Sandstorm background overlay changed fraction too small")
	var bliz_dir: Vector2 = Vector2(-0.35 * 10.0, -2.0).normalized() * Vector2(0.8, 0.6)
	backdrop.SetStormBackgroundOverlay(1.0, 0.46, Color(1.0, 1.0, 1.0), Color(0.7, 0.7, 1.0),
		Vector2(768, 192), viewport, screen_pos, target_pos, bliz_dir, true,
		cycle.ColorOfTheSkies)
	await _wait_frames(3)
	var bg_bliz := await _capture()
	_save(bg_bliz, "r79_blizzard_background_on")
	var bg_bliz_stats := _diff_stats(bg_off, bg_bliz)
	print("WEATHER_STORM_EQUIV BLIZZARD_BG opacity=%.3f scale=%.2f boost=%.2f mean_abs=%.4f changed_frac=%.4f" % [
		float(backdrop.StormBackgroundOverlayOpacity),
		float(backdrop.StormBackgroundOverlayOpacityScale),
		float(backdrop.StormBackgroundOverlayColorBoost),
		float(bg_bliz_stats["mean_abs"]), float(bg_bliz_stats["changed_frac"])])
	if float(bg_bliz_stats["mean_abs"]) <= 0.01:
		_fail("Blizzard background overlay must visibly change sky pixels")
	if float(bg_bliz_stats["changed_frac"]) <= 0.002:
		_fail("Blizzard background overlay changed fraction too small")
	backdrop.SetStormBackgroundOverlay(0.0, 0.0, Color.WHITE, Color.WHITE,
		Vector2(256, 256), viewport, Vector2.ZERO, Vector2.ZERO, Vector2.ZERO, false,
		cycle.ColorOfTheSkies)

	if failed:
		quit(1)
		return
	print("WEATHER_STORM_EQUIV PASS")
	scene.queue_free()
	quit(0)
