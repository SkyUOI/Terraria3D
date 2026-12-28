extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-SUN-MOON-VANILLA-PATH:
# Vanilla Main starts the title screen at dayTime=true, time=13500 and
# Main.UpdateMenu advances 33.88235294117647 per 60Hz tick during day
# (0..54000) and 30.857142857142858 at night (0..32400).
# Main.DrawSunAndMoon maps normalized time to screen x/y curves, scale and
# rotation; the moon uses moonPhase as its vertical strip frame.

func _sun_expected(width: float, time: float) -> Dictionary:
	var fraction := time / 54000.0
	var curve := absf(fraction * 2.0 - 1.0)
	var sw := 114.0
	return {
		"position": Vector2(int(fraction * (width + sw * 2.0)) - int(sw),
			int(curve * curve * 250.0) + 180),
		"scale": (1.2 - curve * curve * 0.4) * 1.1,
		"rotation": fraction * 2.0 - 7.3,
	}

func _moon_expected(width: float, time: float) -> Dictionary:
	var fraction := time / 32400.0
	var curve := absf(fraction * 2.0 - 1.0)
	var mw := 50.0
	return {
		"position": Vector2(int(fraction * (width + mw * 2.0)) - int(mw),
			int(curve * curve * 250.0) + 180),
		"scale": 1.2 - curve * curve * 0.4,
		"rotation": fraction * 2.0 - 7.3,
	}

func test_title_sun_moon_matches_vanilla_timing_and_path() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	var sun_moon := menu.find_child("SunMoon", true, false) as Sprite2D
	assert_object(sun_moon).override_failure_message("SunMoon missing").is_not_null()
	if sun_moon == null:
		menu.queue_free()
		return
	# Vanilla draw order: stars -> sun/moon -> surface trees -> logo/buttons.
	# SunMoon must not be top_level (which rendered it above menu controls).
	assert_bool(sun_moon.top_level).override_failure_message(
		"SunMoon must stay in tree order behind the title layers/buttons, not top_level").is_false()
	var sun_parent: Node = sun_moon.get_parent().get_parent()
	var background_node: Node = menu.get_node("Background")
	var main_buttons: Node = menu.get_node("MainButtons")
	var logo_node: Node = menu.get_node("LocateLogo")
	assert_bool(sun_parent.get_index() < background_node.get_index()).override_failure_message(
		"Sun/moon must draw before the surface background layers").is_true()
	assert_bool(background_node.get_index() < main_buttons.get_index()).override_failure_message(
		"Surface layers must draw behind menu buttons").is_true()
	assert_bool(background_node.get_index() < logo_node.get_index()).override_failure_message(
		"Surface layers must draw behind the animated logo").is_true()
	menu.set_process(false)

	# Vanilla title defaults: dayTime=true, Main.time=13500.
	menu.SetMenuCelestialForTest(13500.0, true, 0, 0)
	assert_bool(bool(menu.IsDayTime)).is_true()
	assert_float(float(menu.Time)).is_equal_approx(13500.0, 0.01)

	# Vanilla UpdateMenu pace: one 60Hz tick advances day by 33.88235294117647.
	menu.SunManual = false
	menu._process(1.0 / 60.0)
	menu.set_process(false)
	assert_float(float(menu.Time)).is_equal_approx(13533.882352941, 0.001)

	# Daytime reference phase matching Menu.png sun x proportion (~762/1700).
	var ref_time := 24535.0
	menu.SetMenuCelestialForTest(ref_time, true, 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	var sun := _sun_expected(1536.0, ref_time)
	assert_bool(sun_moon.visible).is_true()
	assert_str(sun_moon.texture.resource_path).ends_with("Sun.png")
	assert_int(sun_moon.vframes).is_equal(1)
	assert_vector(sun_moon.global_position).is_equal_approx(sun["position"], Vector2(0.01, 0.01))
	assert_float(sun_moon.global_position.x / 1536.0).is_equal_approx(762.0 / 1700.0, 0.002)
	assert_float(sun_moon.global_scale.x).is_equal_approx(float(sun["scale"]), 0.001)
	assert_float(sun_moon.global_scale.y).is_equal_approx(float(sun["scale"]), 0.001)
	assert_float(absf(angle_difference(float(sun_moon.global_rotation), float(sun["rotation"])))).is_equal_approx(0.0, 0.001)

	# Day runs 0..54000 then wraps to time=0 nightTime=false.
	menu.SetMenuCelestialForTest(53980.0, true, 0, 0)
	menu.AdvanceMenuTicksForTest(1)
	assert_bool(bool(menu.IsDayTime)).is_false()
	assert_float(float(menu.Time)).is_equal_approx(0.0, 0.0001)

	# Vanilla menuBGChangedNight selects moonType 0..8 at time >= 27000.
	menu.SetMenuCelestialForTest(26980.0, true, 0, 0)
	menu.AdvanceMenuTicksForTest(1)
	assert_bool(int(menu.MoonType) >= 0 and int(menu.MoonType) <= 8).override_failure_message(
		"Vanilla menuBGChangedNight rolls moonType 0..8 at time >= 27000").is_true()

	# Night midnight: moon at horizontal center y=180, scale 1.2, rotation -6.3,
	# vertical strip frame = moonPhase (frame 3, texture Moon_2.png).
	var night_time := 16200.0
	menu.SetMenuCelestialForTest(night_time, false, 3, 2)
	await get_tree().process_frame
	await get_tree().process_frame
	var moon := _moon_expected(1536.0, night_time)
	assert_bool(sun_moon.visible).is_true()
	assert_str(sun_moon.texture.resource_path).ends_with("Moon_2.png")
	assert_int(sun_moon.vframes).is_equal(8)
	assert_int(sun_moon.frame).is_equal(3)
	assert_vector(sun_moon.global_position).is_equal_approx(moon["position"], Vector2(0.01, 0.01))
	assert_vector(sun_moon.global_position).is_equal_approx(Vector2(768, 180), Vector2(0.01, 0.01))
	assert_float(sun_moon.global_scale.x).is_equal_approx(float(moon["scale"]), 0.001)
	assert_float(sun_moon.global_scale.y).is_equal_approx(float(moon["scale"]), 0.001)
	assert_float(absf(angle_difference(float(sun_moon.global_rotation), float(moon["rotation"])))).is_equal_approx(0.0, 0.001)

	# Night runs 0..32400 then wraps to time=0 dayTime=true and increments moonPhase.
	menu.SetMenuCelestialForTest(32390.0, false, 3, 2)
	menu.AdvanceMenuTicksForTest(1)
	assert_bool(bool(menu.IsDayTime)).is_true()
	assert_float(float(menu.Time)).is_equal_approx(0.0, 0.0001)
	assert_int(int(menu.MoonPhase)).is_equal(4)

	# Sun at time=0 sits just offscreen left (x=-width) matching vanilla.
	await get_tree().process_frame
	await get_tree().process_frame
	assert_str(sun_moon.texture.resource_path).ends_with("Sun.png")
	assert_int(sun_moon.vframes).is_equal(1)
	assert_vector(sun_moon.global_position).is_equal_approx(Vector2(-114, 430), Vector2(0.01, 0.01))

	# Responsive 1024x768 path uses current viewport width.
	get_tree().root.size = Vector2i(1024, 768)
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	await get_tree().process_frame
	await get_tree().process_frame
	var moon_small := _moon_expected(1024.0, 16200.0)
	assert_vector(sun_moon.global_position).is_equal_approx(moon_small["position"], Vector2(0.01, 0.01))

	get_tree().root.size = Vector2i(1536, 900)
	menu.queue_free()
	await get_tree().process_frame
