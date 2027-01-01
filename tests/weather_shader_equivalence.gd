extends SceneTree
# Reproducible rendered visual-equivalence test for Aurora and HeatDistortion.
# Run: bash scripts/capture-game.sh weather_r77_equivalence tests/weather_shader_equivalence.gd 1536x900
# Captures deterministic off/on frames and asserts pixel-space effect direction/energy.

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
	push_error("WEATHER_SHADER_EQUIV FAIL: " + message)
	print("WEATHER_SHADER_EQUIV FAIL: " + message)

func _wait_frames(count: int = 4) -> void:
	for _i in range(count):
		await process_frame

func _capture() -> Image:
	await _wait_frames(3)
	await RenderingServer.frame_post_draw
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
		var abs_dr := absi(dr)
		var abs_dg := absi(dg)
		var abs_db := absi(db)
		var abs_sum := abs_dr + abs_dg + abs_db
		sum_abs += abs_sum
		if abs_sum > 12:
			changed += 1
			sr += dr
			sg += dg
			sb += db
		samples += 1
		i += stride
	var mean_abs := sum_abs / maxf(1.0, samples * 3.0)
	var changed_frac := changed / maxf(1.0, samples)
	var avg_r := sr / maxf(1.0, changed)
	var avg_g := sg / maxf(1.0, changed)
	var avg_b := sb / maxf(1.0, changed)
	return {
		"samples": samples, "changed": changed,
		"mean_abs": mean_abs, "changed_frac": changed_frac,
		"avg_r": avg_r, "avg_g": avg_g, "avg_b": avg_b,
	}

func run() -> void:
	scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	events = scene.WorldEvents
	ui = scene.get_node("MainGameUI")
	cycle = scene.DayCycleNode
	for _i in range(900):
		await physics_frame
		if player.is_on_floor():
			break
	if Time.get_ticks_msec() - start_ms > 60000:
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
	ui.visible = false

	# Fixed camera overlooking forest terrain and sky.
	var cam := Camera3D.new()
	scene.add_child(cam)
	cam.global_position = player.global_position + Vector3(1.2, 2.0, 3.4)
	cam.look_at(player.global_position + Vector3(0.0, 4.5, 0.0), Vector3.UP)
	cam.fov = 70.0
	cam.current = true
	events.AutoWeatherEnabled = false
	events.StopRain(true)
	events.StopSandstorm()
	events.SetSandstormZoneForTest(false)
	events.SetBlizzardForTest(false)
	events.SetWindForTest(0.35, 0.35)
	events.GfxQualityOverrideForTest = 1.0
	events.SetCloudBackgroundForTest(0.0, 0.0)
	events.SetNumCloudsForTest(0, 0)
	events.SnowCoverageOverrideForTest = -1.0
	# Isolate Aurora/Heat comparisons from screen-space WaterDistortion.
	events.SetWaveQualityForTest(0)
	ui.RefreshIngameEffectOverlaysForTest()
	await create_timer(0.4).timeout

	# ── Aurora off/on equivalence ────────────────────────────────────────────
	cycle.SetMinutes(0.0)
	cycle.SetMoonPhaseForTest(0)
	cycle.SetMoonTypeForTest(1)
	var celestial_dir: Vector3 = cycle.SkyBackdrop.CelestialDirection
	var look_up := Vector3.RIGHT if absf(celestial_dir.normalized().y) > 0.95 else Vector3.UP
	cam.look_at(cam.global_position + celestial_dir.normalized() * 10.0, look_up)
	await create_timer(0.3).timeout
	events.SnowTileCountOverrideForTest = 0
	events.ResetAuroraOverlayForTest()
	events.AdvanceWeatherOverlayForTest(0.016)
	await _wait_frames(4)
	var aurora_off := await _capture()
	events.SnowTileCountOverrideForTest = 6000
	events.SetAuroraGlobalSecondsForTest(27.0)
	events.ResetAuroraOverlayForTest()
	events.AdvanceWeatherOverlayForTest(0.016)
	events.AdvanceWeatherOverlayForTest(5.0)
	await _wait_frames(6)
	var aurora_on := await _capture()
	_save(aurora_off, "r77_aurora_off")
	_save(aurora_on, "r77_aurora_on")
	var aurora_stats := _diff_stats(aurora_off, aurora_on)
	print("WEATHER_SHADER_EQUIV AURORA active=%s draw=%s opacity=%.3f changed=%d mean_abs=%.4f changed_frac=%.4f avg_rgb=(%.2f,%.2f,%.2f)" % [
		str(events.AuroraActive), str(events.AuroraSkyBackdropDrawEnabledForTest),
		float(events.AuroraOverlayOpacityForTest), int(aurora_stats["changed"]),
		float(aurora_stats["mean_abs"]), float(aurora_stats["changed_frac"]),
		float(aurora_stats["avg_r"]), float(aurora_stats["avg_g"]), float(aurora_stats["avg_b"])])
	if not bool(events.AuroraSkyBackdropDrawEnabledForTest):
		_fail("Aurora viewport draw must be enabled in the on frame")
	if float(aurora_stats["mean_abs"]) <= 0.02:
		_fail("Aurora on/off mean_abs difference too small")
	if float(aurora_stats["changed_frac"]) <= 0.002:
		_fail("Aurora must change a measurable sky pixel fraction")
	if float(aurora_stats["changed"]) > 0 and float(aurora_stats["avg_g"]) + float(aurora_stats["avg_b"]) <= float(aurora_stats["avg_r"]) * 1.05:
		_fail("Aurora on-frame delta must lean cyan/blue (G+B > R)")
	# Temporal responsiveness: advancing Aurora u_time must animate the ribbons.
	events.SetAuroraGlobalSecondsForTest(29.0)
	events.AdvanceWeatherOverlayForTest(0.016)
	await _wait_frames(4)
	var aurora_shift := await _capture()
	_save(aurora_shift, "r77_aurora_shift")
	var aurora_time_stats := _diff_stats(aurora_on, aurora_shift)
	print("WEATHER_SHADER_EQUIV AURORA_TIME changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		int(aurora_time_stats["changed"]), float(aurora_time_stats["mean_abs"]),
		float(aurora_time_stats["changed_frac"])])
	if float(aurora_time_stats["mean_abs"]) <= 0.02:
		_fail("Aurora temporal animation must change rendered pixels")

	# ── HeatDistortion off/on equivalence ────────────────────────────────────
	events.SnowTileCountOverrideForTest = 0
	events.ResetAuroraOverlayForTest()
	events.AdvanceWeatherOverlayForTest(0.016)
	cycle.SetMinutes(600.0)
	cycle.ForceVisualBiomeForTest("Desert")
	cam.global_position = player.global_position + Vector3(1.2, 2.0, 3.4)
	cam.look_at(player.global_position + Vector3(0.0, 2.2, 0.0), Vector3.UP)
	await _wait_frames(4)
	ui.RefreshIngameEffectOverlaysForTest()
	if not bool(ui.HeatOverlayActiveForTest):
		_fail("HeatDistortion overlay must be active in desert surface scene")
	var heat_node: Control = ui.HeatOverlayNodeForTest
	if heat_node == null:
		_fail("HeatDistortion overlay node missing")
		quit(1)
		return
	heat_node.visible = false
	await _wait_frames(3)
	var heat_off := await _capture()
	heat_node.visible = true
	await _wait_frames(3)
	var heat_on := await _capture()
	_save(heat_off, "r77_heat_off")
	_save(heat_on, "r77_heat_on")
	var heat_stats := _diff_stats(heat_off, heat_on)
	print("WEATHER_SHADER_EQUIV HEAT intensity=%.3f active=%s changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		float(events.HeatDistortionIntensity), str(ui.HeatOverlayActiveForTest),
		int(heat_stats["changed"]), float(heat_stats["mean_abs"]),
		float(heat_stats["changed_frac"])])
	if float(heat_stats["mean_abs"]) <= 0.01:
		_fail("HeatDistortion on/off mean_abs difference too small")
	if float(heat_stats["changed_frac"]) <= 0.005:
		_fail("HeatDistortion must visibly perturb a measurable pixel fraction")
	# Temporal responsiveness: u_time advances between refreshes and scrolls noise.
	await create_timer(0.25).timeout
	ui.RefreshIngameEffectOverlaysForTest()
	heat_node.visible = true
	await _wait_frames(3)
	var heat_shift := await _capture()
	_save(heat_shift, "r77_heat_shift")
	var heat_time_stats := _diff_stats(heat_on, heat_shift)
	print("WEATHER_SHADER_EQUIV HEAT_TIME changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		int(heat_time_stats["changed"]), float(heat_time_stats["mean_abs"]),
		float(heat_time_stats["changed_frac"])])
	if float(heat_time_stats["mean_abs"]) <= 0.02:
		_fail("HeatDistortion temporal noise scroll must change rendered pixels")
	# Intensity scaling: reducing raw uIntensity/heat_strength 2 -> 1 must reduce distortion.
	var heat_material := heat_node.material as ShaderMaterial
	if heat_material == null:
		_fail("HeatDistortion material must be a ShaderMaterial")
	else:
		heat_material.set_shader_parameter("u_intensity", 1.0)
		heat_material.set_shader_parameter("heat_strength", 1.0)
		await _wait_frames(3)
		var heat_half := await _capture()
		_save(heat_half, "r77_heat_half_intensity")
		var heat_half_stats := _diff_stats(heat_on, heat_half)
		print("WEATHER_SHADER_EQUIV HEAT_INTENSITY changed=%d mean_abs=%.4f changed_frac=%.4f" % [
			int(heat_half_stats["changed"]), float(heat_half_stats["mean_abs"]),
			float(heat_half_stats["changed_frac"])])
		if float(heat_half_stats["mean_abs"]) <= 0.02:
			_fail("HeatDistortion intensity scaling must change distortion amplitude")

	# ── Screen-space WaterDistortion off/on/time equivalence ────────────────
	cycle.ForceVisualBiomeForTest("Forest")
	# Exact shader 9 only distorts liquid-covered pixels (vanilla waterTarget mask);
	# place a water volume in view so the 3D-mapped coverage target is non-empty.
	cam.global_position = player.global_position + Vector3(2.0, 3.0, 6.0)
	cam.look_at(player.global_position + Vector3(0.0, 0.5, 0.0), Vector3.UP)
	scene.FluidSystem.AddFluidBox("R77WaterCapture", 1,
		player.global_position + Vector3(0.0, 0.6, -2.0), Vector3(5.0, 3.0, 5.0))
	events.SetWaveQualityForTest(3)
	ui.RefreshIngameEffectOverlaysForTest()
	if not bool(events.SceneStateWaterDistortionActive):
		_fail("WaveQuality > 0 must activate SceneStateWaterDistortion")
	if not bool(ui.WaterOverlayActiveForTest):
		_fail("WaterDistortion overlay must be active when WaveQuality > 0")
	var water_node: Control = ui.WaterOverlayNodeForTest
	if water_node == null:
		_fail("WaterDistortion overlay node missing")
		quit(1)
		return
	water_node.visible = false
	await _wait_frames(3)
	var water_off := await _capture()
	_save(water_off, "r77_water_off")
	water_node.visible = true
	await _wait_frames(3)
	var water_on := await _capture()
	_save(water_on, "r77_water_on")
	var cov_img: Image = ui.WaterCoverageTextureForTest.get_image()
	var dis_before: Image = ui.WaterDistortionTextureForTest.get_image()
	if cov_img == null or dis_before == null:
		_fail("3D water coverage/distortion render targets must produce images")
	else:
		cov_img.convert(Image.FORMAT_RGBA8)
		dis_before.convert(Image.FORMAT_RGBA8)
		var cpx: Color = cov_img.get_pixel(cov_img.get_width() / 2, cov_img.get_height() / 2)
		var dpx: Color = dis_before.get_pixel(dis_before.get_width() / 2, dis_before.get_height() / 2)
		print("WEATHER_SHADER_EQUIV WATER_TARGETS cov=%dx%d center=(%.3f,%.3f,%.3f,%.3f) dist=%dx%d center=(%.3f,%.3f,%.3f,%.3f)" % [
			cov_img.get_width(), cov_img.get_height(), cpx.r, cpx.g, cpx.b, cpx.a,
			dis_before.get_width(), dis_before.get_height(), dpx.r, dpx.g, dpx.b, dpx.a])
		if cpx.a <= 0.5:
			_fail("water coverage target center must contain fluid alpha")
		if absf(dpx.r - 0.5) > 0.05 or absf(dpx.g - 0.5) > 0.05:
			_fail("WaterProcessor flat-source output must stay near (0.5,0.5)")
	var water_stats := _diff_stats(water_off, water_on)
	print("WEATHER_SHADER_EQUIV WATER intensity=%.3f active=%s changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		float(ui.WaterOverlayIntensityForTest), str(ui.WaterOverlayActiveForTest),
		int(water_stats["changed"]), float(water_stats["mean_abs"]),
		float(water_stats["changed_frac"])])
	if float(water_stats["mean_abs"]) <= 0.002:
		_fail("WaterDistortion on/off mean_abs difference too small")
	if float(water_stats["changed_frac"]) <= 0.0005:
		_fail("WaterDistortion must perturb a measurable pixel fraction")
	await create_timer(0.25).timeout
	ui.RefreshIngameEffectOverlaysForTest()
	water_node.visible = true
	await _wait_frames(3)
	var water_shift := await _capture()
	_save(water_shift, "r77_water_shift")
	var water_time_stats := _diff_stats(water_on, water_shift)
	print("WEATHER_SHADER_EQUIV WATER_TIME changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		int(water_time_stats["changed"]), float(water_time_stats["mean_abs"]),
		float(water_time_stats["changed_frac"])])
	if float(water_time_stats["mean_abs"]) <= 0.002:
		_fail("WaterDistortion temporal drift must change rendered pixels")
	# Ripple/wave injection into the quarter-res distortion source target then
	# WaterProcessor must perturb the rendered water pixels.
	ui.InjectWaterRippleForTest(root.get_visible_rect().size * 0.5, 1.0)
	ui.RefreshIngameEffectOverlaysForTest()
	await _wait_frames(4)
	var dis_after: Image = ui.WaterDistortionTextureForTest.get_image()
	if dis_before != null and dis_after != null:
		dis_after.convert(Image.FORMAT_RGBA8)
		var da := dis_before.get_data()
		var db := dis_after.get_data()
		var diff_sum := 0.0
		for idx in range(mini(da.size(), db.size())):
			diff_sum += absf(float(db[idx]) - float(da[idx]))
		var ripple_target_diff := diff_sum / maxf(1.0, float(mini(da.size(), db.size())))
		print("WEATHER_SHADER_EQUIV WATER_RIPPLE_TARGET_DIFF mean=%.5f" % [ripple_target_diff])
		if ripple_target_diff <= 0.0005:
			_fail("WaterDistortionObject ripple must change WaterProcessor target")
	else:
		_fail("distortion target image missing for ripple check")
	var water_ripple := await _capture()
	_save(water_ripple, "r77_water_ripple")
	var water_ripple_stats := _diff_stats(water_shift, water_ripple)
	print("WEATHER_SHADER_EQUIV WATER_RIPPLE changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		int(water_ripple_stats["changed"]), float(water_ripple_stats["mean_abs"]),
		float(water_ripple_stats["changed_frac"])])
	if int(ui.WaterRippleInjectionCountForTest) <= 0:
		_fail("Water ripple injection hook did not record a ripple")
	ui.ClearWaterRipplesForTest()

	# ── Combined Heat + Water single-pass composition equivalence ──────────
	cycle.SetMinutes(600.0)
	cycle.ForceVisualBiomeForTest("Desert")
	events.SetWaveQualityForTest(3)
	ui.RefreshIngameEffectOverlaysForTest()
	if not bool(ui.CombinedOverlayActiveForTest):
		_fail("Combined overlay must activate when Heat and Water are both active")
	var combined_was_active := bool(ui.CombinedOverlayActiveForTest)
	var combined_node: Control = ui.CombinedOverlayNodeForTest
	var heat_node_c: Control = ui.HeatOverlayNodeForTest
	var water_node_c: Control = ui.WaterOverlayNodeForTest
	if combined_node == null or heat_node_c == null or water_node_c == null:
		_fail("Combined/heat/water overlay nodes missing")
		quit(1)
		return
	combined_node.visible = true
	heat_node_c.visible = false
	water_node_c.visible = false
	await _wait_frames(3)
	var combined_both := await _capture()
	_save(combined_both, "r77_combined_both")
	# Same scene, isolate each component using the already-updated separate materials.
	combined_node.visible = false
	heat_node_c.visible = true
	water_node_c.visible = false
	await _wait_frames(3)
	var combined_heat_only := await _capture()
	_save(combined_heat_only, "r77_combined_heat_only")
	combined_node.visible = false
	heat_node_c.visible = false
	water_node_c.visible = true
	await _wait_frames(3)
	var combined_water_only := await _capture()
	_save(combined_water_only, "r77_combined_water_only")
	var vs_heat_stats := _diff_stats(combined_heat_only, combined_both)
	var vs_water_stats := _diff_stats(combined_water_only, combined_both)
	var heat_vs_water_stats := _diff_stats(combined_heat_only, combined_water_only)
	print("WEATHER_SHADER_EQUIV COMBINED active=%s vs_heat=%.4f vs_water=%.4f heat_vs_water=%.4f" % [
		str(combined_was_active), float(vs_heat_stats["mean_abs"]),
		float(vs_water_stats["mean_abs"]), float(heat_vs_water_stats["mean_abs"])])
	if float(vs_heat_stats["mean_abs"]) <= 0.02:
		_fail("Combined pass must visibly add WaterDistortion on top of heat-only")
	if float(vs_water_stats["mean_abs"]) <= 0.02:
		_fail("Combined pass must visibly add HeatDistortion on top of water-only")
	if float(heat_vs_water_stats["mean_abs"]) <= 0.02:
		_fail("Heat-only and water-only equivalence frames must differ")

	if failed:
		quit(1)
		return
	print("WEATHER_SHADER_EQUIV PASS")
	scene.queue_free()
	await create_timer(0.2).timeout
	quit(0)
