extends SceneTree
# Reproducible rendered visual-equivalence test for Aurora and HeatDistortion.
# Run: bash scripts/capture-game.sh weather_r78_equivalence tests/weather_shader_equivalence.gd 1536x900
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
	# Callers already advance state and wait for frames; wait one post-draw so the
	# readback reflects the latest rendered frame without extra frame cost.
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
	# Keep the initial physics settle real-time even when rendering is throttled by a
	# busy machine (default cap 8 steps/frame stretches 900 physics frames past the
	# capture timeout at low FPS).
	Engine.max_physics_steps_per_frame = 60
	scene = load("res://src/main.tscn").instantiate()
	root.add_child(scene)
	current_scene = scene
	player = scene.get_node("Player")
	events = scene.WorldEvents
	ui = scene.get_node("MainGameUI")
	cycle = scene.DayCycleNode
	var spawn_ready := false
	for _i in range(1800):
		await physics_frame
		if scene.IsSpawnReadyForEntry() and player.is_on_floor():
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
	# Let voxel chunk meshes/props finish streaming around the new look direction
	# before taking baseline captures (otherwise late canopy meshes pollute diffs).
	await create_timer(1.0).timeout
	await _wait_frames(6)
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
	_save(aurora_off, "r78_aurora_off")
	_save(aurora_on, "r78_aurora_on")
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
	_save(aurora_shift, "r78_aurora_shift")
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
	_save(heat_off, "r78_heat_off")
	_save(heat_on, "r78_heat_on")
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
	_save(heat_shift, "r78_heat_shift")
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
		_save(heat_half, "r78_heat_half_intensity")
		var heat_half_stats := _diff_stats(heat_on, heat_half)
		print("WEATHER_SHADER_EQUIV HEAT_INTENSITY changed=%d mean_abs=%.4f changed_frac=%.4f" % [
			int(heat_half_stats["changed"]), float(heat_half_stats["mean_abs"]),
			float(heat_half_stats["changed_frac"])])
		if float(heat_half_stats["mean_abs"]) <= 0.02:
			_fail("HeatDistortion intensity scaling must change distortion amplitude")

	# ── Screen-space WaterDistortion off/on/time equivalence ────────────────
	cycle.ForceVisualBiomeForTest("Forest")
	# Exact shader 9 only distorts liquid-covered pixels (vanilla waterTarget mask);
	# place a water volume in view so the depth-occluded 3D-mapped coverage target is
	# non-empty.
	# Elevated clear view: a water volume directly in front of the camera with sky
	# behind so the depth-occluded coverage target is reliably populated at center.
	cam.global_position = player.global_position + Vector3(0.0, 30.0, 8.0)
	cam.look_at(player.global_position + Vector3(0.0, 30.0, 0.0), Vector3.UP)
	scene.FluidSystem.AddFluidBox("R78WaterCapture", 1,
		player.global_position + Vector3(0.0, 30.0, 4.0), Vector3(5.0, 4.0, 2.0))
	events.SetWaveQualityForTest(3)
	ui.StepIngameEffectOverlaysForTest(1.0)
	if not bool(events.SceneStateWaterDistortionActive):
		_fail("WaveQuality > 0 must activate SceneStateWaterDistortion")
	if not bool(ui.WaterOverlayActiveForTest):
		_fail("WaterDistortion overlay must be active after Filter.Opacity fade-in")
	if absf(float(ui.WaterFilterOpacityForTest) - 1.0) > 0.01:
		_fail("Filter.Opacity fade-in must reach 1.0 after 1s")
	var water_node: Control = ui.WaterOverlayNodeForTest
	if water_node == null:
		_fail("WaterDistortion overlay node missing")
		quit(1)
		return
	water_node.visible = false
	await _wait_frames(3)
	var water_off := await _capture()
	_save(water_off, "r78_water_off")
	water_node.visible = true
	await _wait_frames(3)
	var water_on := await _capture()
	_save(water_on, "r78_water_on")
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
		if cpx.r <= 0.5:
			_fail("water coverage target center must contain visible fluid coverage in R")
		if cpx.a < 0.99:
			_fail("coverage composite must replace the target with alpha 1")
		if cpx.b > 0.05:
			_fail("water coverage target center must carry water viscosity 0")
		if absf(dpx.r - 0.5) > 0.05 or absf(dpx.g - 0.5) > 0.05:
			_fail("WaterProcessor flat-source output must stay near (0.5,0.5)")
	# Terrain depth occlusion: an underground water volume behind the forest floor
	# must be rejected by the coverage depth composite.
	var saved_cam: Vector3 = cam.global_position
	cam.global_position = player.global_position + Vector3(2.0, 3.0, 6.0)
	cam.look_at(player.global_position + Vector3(0.0, 0.5, 0.0), Vector3.UP)
	var hidden_world: Vector3 = player.global_position + Vector3(0.0, -3.0, -1.0)
	scene.FluidSystem.AddFluidBox("R78OccludedWater", 1, hidden_world,
		Vector3(3.0, 2.0, 3.0))
	ui.StepIngameEffectOverlaysForTest(0.016)
	await _wait_frames(3)
	var occl_img: Image = ui.WaterCoverageTextureForTest.get_image()
	if occl_img == null:
		_fail("coverage image missing for depth occlusion check")
	else:
		occl_img.convert(Image.FORMAT_RGBA8)
		var hidden_px: Vector2 = cam.unproject_position(hidden_world)
		if cam.is_position_behind(hidden_world) or hidden_px.x < 0.0 or hidden_px.y < 0.0 or hidden_px.x >= root.get_visible_rect().size.x or hidden_px.y >= root.get_visible_rect().size.y:
			_fail("occluded test water point must project on screen")
		else:
			var hx := clampi(int(hidden_px.x / root.get_visible_rect().size.x * occl_img.get_width()), 0, occl_img.get_width() - 1)
			var hy := clampi(int(hidden_px.y / root.get_visible_rect().size.y * occl_img.get_height()), 0, occl_img.get_height() - 1)
			var occ_px: Color = occl_img.get_pixel(hx, hy)
			print("WEATHER_SHADER_EQUIV WATER_OCCLUSION px=(%d,%d) rgba=(%.3f,%.3f,%.3f,%.3f)" % [hx, hy, occ_px.r, occ_px.g, occ_px.b, occ_px.a])
			if occ_px.r > 0.1:
				_fail("underground water coverage must be occluded by terrain depth")
	cam.global_position = saved_cam
	cam.look_at(player.global_position + Vector3(0.0, 30.0, 0.0), Vector3.UP)
	ui.StepIngameEffectOverlaysForTest(0.016)
	await _wait_frames(3)
	var water_stats := _diff_stats(water_off, water_on)
	print("WEATHER_SHADER_EQUIV WATER intensity=%.3f active=%s changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		float(ui.WaterOverlayIntensityForTest), str(ui.WaterOverlayActiveForTest),
		int(water_stats["changed"]), float(water_stats["mean_abs"]),
		float(water_stats["changed_frac"])])
	if float(water_stats["mean_abs"]) <= 0.002:
		_fail("WaterDistortion on/off mean_abs difference too small")
	if float(water_stats["changed_frac"]) <= 0.0005:
		_fail("WaterDistortion must perturb a measurable pixel fraction")
	# Temporal drift + preserved feedback step.
	ui.StepIngameEffectOverlaysForTest(0.25)
	await _wait_frames(3)
	var water_shift := await _capture()
	_save(water_shift, "r78_water_shift")
	if not bool(ui.WaterFeedbackUsePrevForTest):
		_fail("preserved feedback must sample previous processed distortion target")
	var water_time_stats := _diff_stats(water_on, water_shift)
	print("WEATHER_SHADER_EQUIV WATER_TIME changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		int(water_time_stats["changed"]), float(water_time_stats["mean_abs"]),
		float(water_time_stats["changed_frac"])])
	if float(water_time_stats["mean_abs"]) <= 0.002:
		_fail("WaterDistortion temporal drift must change rendered pixels")
	# Ripple texture queue + WaterProcessor must perturb the distortion target.
	var wave_before := int(ui.WaterWaveCountForTest)
	var projectile = player.ThrowChumBucketForTest(
		player.global_position + Vector3(0.0, 30.0, 4.0), Vector3(0.2, 0.0, 0.0))
	ui.InjectWaterRippleForTest(root.get_visible_rect().size * 0.5, 1.0)
	if int(ui.WaterRippleQueueSizeForTest) != 1:
		_fail("test ripple injection must queue exactly one Ripples.png sprite")
	ui.StepIngameEffectOverlaysForTest(0.016)
	await _wait_frames(4)
	if int(ui.WaterRippleDrawCountForTest) <= 0:
		_fail("queued ripple must be consumed into the distortion source draw")
	print("WEATHER_SHADER_EQUIV WATER_SOURCES waves=%d->%d ripples=%d" % [
		wave_before, int(ui.WaterWaveCountForTest), int(ui.WaterRippleDrawCountForTest)])
	if projectile == null or int(ui.WaterWaveCountForTest) <= wave_before:
		_fail("wet ChumBucket projectile must add a WaterDistortionObject wave source")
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
			_fail("Ripples.png ripple must change WaterProcessor target")
	else:
		_fail("distortion target image missing for ripple check")
	var water_ripple := await _capture()
	_save(water_ripple, "r78_water_ripple")
	var water_ripple_stats := _diff_stats(water_shift, water_ripple)
	print("WEATHER_SHADER_EQUIV WATER_RIPPLE changed=%d mean_abs=%.4f changed_frac=%.4f" % [
		int(water_ripple_stats["changed"]), float(water_ripple_stats["mean_abs"]),
		float(water_ripple_stats["changed_frac"])])
	if int(ui.WaterRippleInjectionCountForTest) <= 0:
		_fail("Water ripple injection hook did not record a ripple")
	# Feedback persistence: with no new ripple, next step still processes the
	# previous processed target instead of resetting to flat (0.5,0.5,0).
	ui.ClearWaterRipplesForTest()
	ui.StepIngameEffectOverlaysForTest(0.016)
	await _wait_frames(3)
	var dis_next: Image = ui.WaterDistortionTextureForTest.get_image()
	if dis_after != null and dis_next != null:
		dis_next.convert(Image.FORMAT_RGBA8)
		var na := dis_before.get_data()
		var nb := dis_next.get_data()
		var persist_sum := 0.0
		for idx in range(mini(na.size(), nb.size())):
			persist_sum += absf(float(nb[idx]) - float(na[idx]))
		var persist_diff := persist_sum / maxf(1.0, float(mini(na.size(), nb.size())))
		print("WEATHER_SHADER_EQUIV WATER_FEEDBACK_PERSIST mean=%.5f" % [persist_diff])
		if persist_diff <= 0.0002:
			_fail("processed distortion feedback must persist to next step")
	# World-scroll feedback offset from camera movement.
	var saved_cam_pos: Vector3 = cam.global_position
	cam.global_position = saved_cam_pos + Vector3(0.4, 0.0, 0.0)
	ui.StepIngameEffectOverlaysForTest(0.016)
	await _wait_frames(3)
	var scroll: Vector2 = ui.WaterFeedbackScrollForTest
	print("WEATHER_SHADER_EQUIV WATER_FEEDBACK_SCROLL=(%.2f,%.2f)" % [scroll.x, scroll.y])
	if scroll.length() < 0.5:
		_fail("camera movement must shift preserved distortion feedback in quarter px")
	cam.global_position = saved_cam_pos
	ui.StepIngameEffectOverlaysForTest(0.016)
	await _wait_frames(3)

	# ── Combined Heat + Water single-pass composition equivalence ──────────
	cycle.SetMinutes(600.0)
	cycle.ForceVisualBiomeForTest("Desert")
	events.SetWaveQualityForTest(3)
	ui.StepIngameEffectOverlaysForTest(0.016)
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
	_save(combined_both, "r78_combined_both")
	# Same scene, isolate each component using the already-updated separate materials.
	combined_node.visible = false
	heat_node_c.visible = true
	water_node_c.visible = false
	await _wait_frames(3)
	var combined_heat_only := await _capture()
	_save(combined_heat_only, "r78_combined_heat_only")
	combined_node.visible = false
	heat_node_c.visible = false
	water_node_c.visible = true
	await _wait_frames(3)
	var combined_water_only := await _capture()
	_save(combined_water_only, "r78_combined_water_only")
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

	# ── Filter.Opacity 1/s fade out/in behavior ─────────────────────────────
	events.SetWaveQualityForTest(0)
	ui.StepIngameEffectOverlaysForTest(0.25)
	print("WEATHER_SHADER_EQUIV WATER_FADE opacity=%.3f active=%s" % [
		float(ui.WaterFilterOpacityForTest), str(ui.WaterOverlayActiveForTest)])
	if absf(float(ui.WaterFilterOpacityForTest) - 0.75) > 0.02:
		_fail("Filter.Opacity must fade out at 1/s")
	if not bool(ui.WaterOverlayActiveForTest):
		_fail("WaterDistortion filter stays visible while opacity is fading out")
	ui.StepIngameEffectOverlaysForTest(0.75)
	if float(ui.WaterFilterOpacityForTest) > 0.01:
		_fail("Filter.Opacity fade must reach 0 after 1s")
	if bool(ui.WaterOverlayActiveForTest):
		_fail("WaterDistortion overlay must hide when Filter.Opacity reaches 0")

	if failed:
		quit(1)
		return
	print("WEATHER_SHADER_EQUIV PASS")
	scene.queue_free()
	quit(0)
