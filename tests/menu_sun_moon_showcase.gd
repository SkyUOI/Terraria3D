extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-SUN-MOON-VANILLA-PATH:
# 01: Daytime sun at the reference Menu.png phase (time=24535, x ~= 45% width).
# 02: Vanilla title initial state (dayTime=true, time=13500).
# 03: Night moon at midnight (time=16200, moonPhase 3, moonType 2).

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(4):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	var logo = menu.find_child("Logo", true, false)
	if logo != null:
		logo.SetAnimationPausedForTest(true)
		logo.ResetAnimationForTest()
		for _i in range(2400):
			logo.AdvanceTicksForTest(1)
			if float(logo.LogoScaleForTest) >= 1.24:
				break
	await process_frame
	await process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	menu.get_node("Background").SetBackgroundTransitionImmediateForTest(false)
	await process_frame
	var sun_moon := menu.find_child("SunMoon", true, false) as Sprite2D
	var ok_node: bool = sun_moon != null and not sun_moon.top_level
	if ok_node:
		menu.SetMenuCelestialForTest(24535.0, true, 0, 0)
		sun_moon.ApplyCelestialState()
		await process_frame
		var vp: Vector2 = Vector2(root.size)
		var bg_zoom: float = maxf(1.0, maxf(vp.x / 1920.0, vp.y / 1200.0))
		var logical_w: float = vp.x / bg_zoom
		var ref_frac: float = 24535.0 / 54000.0
		var ref_curve: float = absf(ref_frac * 2.0 - 1.0)
		var expected_sun_x: float = float(int(ref_frac * (logical_w + 228.0)) - 114) * bg_zoom
		var ref_curve_sq: int = int(ref_curve * ref_curve * 250.0)
		var expected_sun_y: float = float(ref_curve_sq + 180) * bg_zoom
		var sun_pos: Vector2 = sun_moon.global_position
		var ok_sun: bool = sun_moon.texture.resource_path.ends_with("Sun.png") \
			and absf(sun_pos.x - expected_sun_x) < 1.0 \
			and absf(sun_pos.y - expected_sun_y) < 1.0
		await shot("01_day_sun_reference_phase_24535")

		menu.SetMenuCelestialForTest(13500.0, true, 0, 0)
		menu.get_node("Background").SetBackgroundTransitionImmediateForTest(false)
		sun_moon.ApplyCelestialState()
		await process_frame
		await shot("02_day_sun_initial_vanilla_13500")

		menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
		menu.get_node("Background").SetBackgroundTransitionImmediateForTest(true)
		sun_moon.ApplyCelestialState()
		await process_frame
		var moon_pos: Vector2 = sun_moon.global_position
		var ok_moon: bool = sun_moon.texture.resource_path.ends_with("Moon_2.png") \
			and sun_moon.vframes == 8 and sun_moon.frame == 3 \
			and absf(moon_pos.x - float(root.size.x) * 0.5) < 1.0 \
			and absf(moon_pos.y - 180.0 * bg_zoom) < 1.0
		await shot("03_night_moon_midnight_phase3")

		# Explicit layering regression: at noon the sun sits behind the centered menu
		# buttons (1024x768 overlaps SinglePlayer text). Capture to inspect that the
		# button glyph outlines remain on top of the sun disc.
		menu.SetMenuCelestialForTest(27000.0, true, 0, 0)
		menu.get_node("Background").SetBackgroundTransitionImmediateForTest(false)
		sun_moon.ApplyCelestialState()
		await process_frame
		await process_frame
		var layered_ok: bool = not sun_moon.top_level \
			and sun_moon.get_parent().get_parent().get_index() \
				< menu.get_node("Background").get_index() \
			and menu.get_node("Background").get_index() \
				< menu.get_node("MainButtons").get_index()
		await shot("04_sun_behind_buttons")
		var ok: bool = ok_sun and ok_moon and layered_ok
		print("Menu sun/moon showcase complete: ok=%s sun=%s moon=%s size=%s moon_pos=%s moon_tex=%s moon_vf=%s moon_frame=%s" % [
			str(ok), str(ok_sun), str(ok_moon), str(root.size), str(moon_pos),
			str(sun_moon.texture.resource_path), str(sun_moon.vframes), str(sun_moon.frame)])
		menu.queue_free()
		await create_timer(0.3).timeout
		quit(0 if ok else 1)
		return
	print("Menu sun/moon showcase complete: ok=false")
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(1)
