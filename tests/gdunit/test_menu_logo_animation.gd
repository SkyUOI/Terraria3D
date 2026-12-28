extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-LOGO-VANILLA-PULSE:
# Main.cs:42942-42987 logo animation uses a 60 Hz scale pulse between 1.0 and 1.35
# and rotation oscillation within ±0.08 rad. Reference Menu.png matches the pulse at
# ~1.24x (old project cosine only reached 1.06).

func _simulate(ticks: int) -> Dictionary:
	var rotation := 0.0
	var rotation_direction := -1.0
	var rotation_speed := 1.0
	var scale := 1.0
	var scale_direction := 1.0
	var scale_speed := 1.0
	for _i in range(ticks):
		rotation += rotation_speed * 0.000004
		if rotation > 0.08:
			rotation_direction = -1.0
		elif rotation < -0.08:
			rotation_direction = 1.0
		if rotation_speed < 20.0 and rotation_direction == 1.0:
			rotation_speed += 1.0
		elif rotation_speed > -20.0 and rotation_direction == -1.0:
			rotation_speed -= 1.0
		scale += scale_speed * 0.000009
		if scale > 1.35:
			scale_direction = -1.0
		elif scale < 1.0:
			scale_direction = 1.0
		if scale_speed < 50.0 and scale_direction == 1.0:
			scale_speed += 1.0
		elif scale_speed > -50.0 and scale_direction == -1.0:
			scale_speed -= 1.0
	return {"scale": scale, "rotation": rotation, "scale_speed": scale_speed, "rotation_speed": rotation_speed}

func test_menu_logo_matches_vanilla_pulse_physics_and_viewport_fit() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	var logo = menu.find_child("Logo", true, false)
	assert_object(logo).override_failure_message("Main menu Logo missing").is_not_null()
	if logo == null:
		menu.queue_free()
		return
	logo.SetAnimationPausedForTest(true)
	logo.ResetAnimationForTest()
	await get_tree().process_frame
	assert_float(float(logo.LogoScaleForTest)).is_equal_approx(1.0, 0.0001)
	assert_float(float(logo.LogoRotationForTest)).is_equal_approx(0.0, 0.0001)
	assert_float(float(logo.LogoScaleSpeedForTest)).is_equal_approx(1.0, 0.0001)
	assert_float(float(logo.LogoRotationSpeedForTest)).is_equal_approx(1.0, 0.0001)
	assert_float(float(logo.global_position.x)).is_equal_approx(768.0, 0.5)
	assert_float(float(logo.global_position.y)).is_equal_approx(100.0, 0.5)
	assert_float(float(logo.scale.x)).is_equal_approx(1.0, 0.0001)

	# Exact 600-tick port check against vanilla update code.
	var expected: Dictionary = _simulate(600)
	logo.AdvanceTicksForTest(600)
	assert_float(float(logo.LogoScaleForTest)).override_failure_message(
		"Scale after 600 ticks must match vanilla").is_equal_approx(float(expected["scale"]), 0.001)
	assert_float(float(logo.LogoRotationForTest)).is_equal_approx(float(expected["rotation"]), 0.001)
	assert_float(float(logo.LogoScaleSpeedForTest)).is_equal_approx(float(expected["scale_speed"]), 0.01)
	assert_float(float(logo.LogoRotationSpeedForTest)).is_equal_approx(float(expected["rotation_speed"]), 0.01)
	assert_float(float(logo.scale.x)).is_equal_approx(float(expected["scale"]), 0.001)

	# Reference Menu.png captured the logo near scale 1.24; the pulse must reach it.
	logo.ResetAnimationForTest()
	var reference_tick := -1
	for tick in range(1, 1200):
		logo.AdvanceTicksForTest(1)
		if reference_tick < 0 and float(logo.LogoScaleForTest) >= 1.24:
			reference_tick = tick
		if float(logo.LogoScaleForTest) > 1.25 and reference_tick < 0:
			break
	assert_bool(reference_tick > 400 and reference_tick < 800).override_failure_message(
		"Logo pulse should cross reference ~1.24 scale around mid-rise, got tick %d" % reference_tick).is_true()

	# Long run follows vanilla discrete 60 Hz physics (small step overshoot around
	# 1.35 / ±0.08 because speed integrates before the direction flip) and hits extrema.
	logo.ResetAnimationForTest()
	var min_scale := 99.0
	var max_scale := 0.0
	var min_rotation := 99.0
	var max_rotation := -99.0
	for _i in range(3600):
		logo.AdvanceTicksForTest(1)
		var s := float(logo.LogoScaleForTest)
		var r := float(logo.LogoRotationForTest)
		min_scale = minf(min_scale, s)
		max_scale = maxf(max_scale, s)
		min_rotation = minf(min_rotation, r)
		max_rotation = maxf(max_rotation, r)
	assert_float(min_scale).is_greater_equal(0.988)
	assert_float(max_scale).is_less_equal(1.362)
	assert_float(min_rotation).is_greater_equal(-0.081)
	assert_float(max_rotation).is_less_equal(0.081)
	assert_float(max_scale).override_failure_message("Pulse must reach vanilla 1.35 max").is_greater_equal(1.36)
	assert_float(min_scale).is_less_equal(0.989)
	assert_float(max_rotation).is_greater_equal(0.080)
	assert_float(min_rotation).is_less_equal(-0.080)

	# Small viewports: PreDrawMenu UIScale = max(1, H/900) = 1, logo logical position y=100 unchanged.
	get_tree().root.size = Vector2i(1024, 768)
	await get_tree().process_frame
	logo.SetAnimationPausedForTest(true)
	logo.ResetAnimationForTest()
	await get_tree().process_frame
	assert_float(float(logo.global_position.x)).is_equal_approx(512.0, 0.5)
	assert_float(float(logo.global_position.y)).is_equal_approx(100.0, 0.5)
	assert_float(float(logo.scale.x)).is_equal_approx(1.0, 0.001)
	logo.AdvanceTicksForTest(600)
	assert_float(float(logo.scale.x)).is_equal_approx(
		float(logo.LogoScaleForTest), 0.002)

	get_tree().root.size = Vector2i(1536, 900)
	menu.queue_free()
	await get_tree().process_frame
