extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-NIGHT-SKY-AND-DAYLIGHT-TINT:
# Vanilla Main.SetBackColor computes ColorOfTheSkies from title time:
# dawn 0..13500, daylight white, sunset >37800 pink, >45900 dusk, and title menu
# night forced to RGB(35,35,35). Star field has 200..399 vanilla stars in the
# 1920x1200 arena, visible only when 255-bgR-25 > 0, brightness
# (255-bg-100)*twinkle*1.4.

func _drain_wrappers() -> void:
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()

func _expected_sky(day: bool, time: float) -> Color:
	var r := 255
	var g := 255
	var b := 255
	if day:
		if time < 13500.0:
			var t := time / 13500.0
			r = int(t * 230.0 + 25.0)
			g = int(t * 220.0 + 35.0)
			b = int(t * 220.0 + 35.0)
		elif time > 45900.0:
			var t := 1.0 - (time / 54000.0 - 0.85) * 6.666666666666667
			r = int(t * 200.0 + 35.0)
			g = int(t * 85.0 + 35.0)
			b = int(t * 135.0 + 35.0)
		elif time > 37800.0:
			var t := 1.0 - (time / 54000.0 - 0.7) * 6.666666666666667
			r = int(t * 20.0 + 235.0)
			g = int(t * 135.0 + 120.0)
			b = int(t * 85.0 + 170.0)
	else:
		r = 35
		g = 35
		b = 35
	return Color(clampf(r, 0, 255) / 255.0, clampf(g, 0, 255) / 255.0, clampf(b, 0, 255) / 255.0)

func _assert_color(actual: Color, expected: Color, label: String) -> void:
	assert_float(actual.r).override_failure_message(label + " R").is_equal_approx(expected.r, 0.002)
	assert_float(actual.g).override_failure_message(label + " G").is_equal_approx(expected.g, 0.002)
	assert_float(actual.b).override_failure_message(label + " B").is_equal_approx(expected.b, 0.002)

func test_menu_night_sky_color_formula_and_starfield() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await get_tree().process_frame
	var background = menu.get_node("Background")
	var starfield = background.get_parent().find_child("MenuStarfield", true, false)
	var sky := menu.find_child("TerrariaSkyGradient", true, false) as TextureRect
	assert_object(sky).override_failure_message("Sky gradient missing").is_not_null()
	assert_object(starfield).override_failure_message("MenuStarfield missing").is_not_null()
	assert_int(int(background.LayerCountForTest)).override_failure_message(
		"Vanilla style-13 surface layers missing").is_equal(4)
	if sky == null or starfield == null:
		menu.queue_free()
		return

	# Exact vanilla SetBackColor samples across the title day/night cycle.
	for sample in [
		[true, 0.0], [true, 6750.0], [true, 13500.0], [true, 24535.0],
		[true, 37800.0], [true, 42000.0], [true, 45900.0], [true, 50000.0],
		[true, 53990.0], [false, 0.0], [false, 16200.0], [false, 32400.0],
	]:
		var day: bool = bool(sample[0])
		var time: float = float(sample[1])
		var expected := _expected_sky(day, time)
		var actual: Color = background.MenuSkyColorForTest(day, time)
		_assert_color(actual, expected, "sky formula %s %s" % [str(day), str(time)])

	# Daytime reference phase: white tint preserves the reference Menu.png backdrop and hides stars.
	menu.SetMenuCelestialForTest(24535.0, true, 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	_assert_color(background.CurrentSkyTintForTest, Color(1, 1, 1), "day tint")
	_assert_color(sky.modulate, Color(1, 1, 1), "day sky gradient modulate")
	_assert_color(background.LayerTintForTest, Color(1, 1, 1), "day layers tint")
	assert_bool(bool(starfield.IsActiveForTest)).is_false()
	assert_bool(bool(starfield.StarsVisibleForTest)).is_false()
	var count := int(starfield.StarCountForTest)
	assert_bool(count >= 200 and count <= 399).override_failure_message(
		"Vanilla Star.SpawnStars count 200..399, got %d" % count).is_true()
	assert_int(int(starfield.StarBrightnessForTest(0))).is_equal(0)
	for i in range(count):
		var pos: Vector2 = starfield.StarNormalizedPositionForTest(i)
		assert_bool(pos.x >= 0.0 and pos.x <= 1.0 and pos.y >= 0.0 and pos.y <= 1.0).is_true()
		var scale: float = float(starfield.StarScaleForTest(i))
		assert_bool(scale >= 0.41 and scale <= 1.57).override_failure_message(
			"Star scale must be vanilla 0.42..0.78 or doubled").is_true()
		var star_type := int(starfield.StarTypeForTest(i))
		assert_bool(star_type >= 0 and star_type <= 3).is_true()
		var twinkle: float = float(starfield.StarTwinkleForTest(i))
		assert_bool(twinkle >= 0.599 and twinkle <= 1.001).is_true()
		var rot: float = float(starfield.StarRotationForTest(i))
		assert_bool(rot >= 0.0 and rot <= TAU + 0.01).is_true()

	# Night title overrides sky to RGB(35,35,35), tints sky/layers and reveals stars.
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	await get_tree().process_frame
	await get_tree().process_frame
	var night := Color(35.0 / 255.0, 35.0 / 255.0, 35.0 / 255.0)
	_assert_color(background.CurrentSkyTintForTest, night, "night tint")
	_assert_color(sky.modulate, night, "night sky gradient modulate")
	_assert_color(background.LayerTintForTest, night, "night layers tint")
	assert_bool(bool(starfield.IsActiveForTest)).is_true()
	assert_bool(bool(starfield.StarsVisibleForTest)).is_true()
	var brightness := int(starfield.StarBrightnessForTest(0))
	assert_bool(brightness > 0 and brightness <= 255).override_failure_message(
		"Night stars must be lit from ColorOfTheSkies, got %d" % brightness).is_true()

	# Dawn tint (25/35/35) also shows stars; star twinkle/rotation animate with ticks.
	menu.SetMenuCelestialForTest(0.0, true, 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	_assert_color(background.CurrentSkyTintForTest, _expected_sky(true, 0.0), "dawn tint")
	assert_bool(bool(starfield.IsActiveForTest)).is_true()
	starfield.RegenerateStarsForTest(12345)
	var rot0: float = float(starfield.StarRotationForTest(0))
	var tw0: float = float(starfield.StarTwinkleForTest(0))
	starfield.UpdateSky(1.0, Color(35.0 / 255.0, 35.0 / 255.0, 35.0 / 255.0))
	var rot1: float = float(starfield.StarRotationForTest(0))
	var tw1: float = float(starfield.StarTwinkleForTest(0))
	assert_bool(absf(rot1 - rot0) > 0.0001).override_failure_message(
		"Star rotation must advance with vanilla rotationSpeed").is_true()
	assert_bool(absf(tw1 - tw0) > 0.0001).override_failure_message(
		"Star twinkle must animate within 0.6..1").is_true()
	assert_bool(tw1 >= 0.6 and tw1 <= 1.0).is_true()

	# Dusk phase activates stars before full night while tinting sky pink/dusk.
	# Main.SetBackColor applies NextHorizonRenderer.ModifyHorizonLight on top of the raw sky.
	menu.SetMenuCelestialForTest(50000.0, true, 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	var dusk_expected: Color = background.MenuSkyColorWithHorizonForTest(true, 50000.0, 0)
	_assert_color(background.CurrentSkyTintForTest, dusk_expected, "dusk tint")
	assert_bool(dusk_expected.r > _expected_sky(true, 50000.0).r).override_failure_message(
		"ModifyHorizonLight must lift sky tint toward sunset gradient at dusk").is_true()
	assert_bool(bool(starfield.IsActiveForTest)).is_true()

	get_tree().root.size = Vector2i(1536, 900)
	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()
