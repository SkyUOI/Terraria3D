extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-LOADING-TREES-SUN-FIX:
# Loading splash background must cover the viewport (vanilla DrawSplash back scale=max)
# so high-resolution/widescreen windows never expose the engine's gray clear color,
# and the fade mask must start visible opaque black before fading out.

func test_loading_splash_background_covers_viewport_and_starts_black() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var loading = load("res://src/ui/loading/loading.tscn").instantiate()
	add_child(loading)
	await get_tree().process_frame

	var bg := loading.get_node("Background") as TextureRect
	assert_object(bg).override_failure_message("Loading Background missing").is_not_null()
	if bg == null:
		loading.queue_free()
		return
	assert_float(bg.anchor_left).is_equal_approx(0.0, 0.001)
	assert_float(bg.anchor_top).is_equal_approx(0.0, 0.001)
	assert_float(bg.anchor_right).is_equal_approx(1.0, 0.001)
	assert_float(bg.anchor_bottom).is_equal_approx(1.0, 0.001)
	assert_float(bg.offset_left).is_equal_approx(0.0, 0.001)
	assert_float(bg.offset_top).is_equal_approx(0.0, 0.001)
	assert_float(bg.offset_right).is_equal_approx(0.0, 0.001)
	assert_float(bg.offset_bottom).is_equal_approx(0.0, 0.001)
	assert_int(bg.stretch_mode).override_failure_message(
		"Loading splash background must KeepAspectCovered").is_equal(
			TextureRect.STRETCH_KEEP_ASPECT_COVERED)

	var title := loading.get_node("Title") as TextureRect
	var tree := loading.get_node("Tree") as TextureRect
	assert_object(title).override_failure_message("Loading Title missing").is_not_null()
	assert_object(tree).override_failure_message("Loading Tree missing").is_not_null()
	if title != null and tree != null:
		# Vanilla DrawSplash draws Tree before Front (the Re-Logic logo).
		assert_int(tree.get_index()).override_failure_message(
			"Loading Tree must be drawn behind the Re-Logic Title logo").is_less(
				title.get_index())
		# Vanilla fit scale: min(viewportW / 1920, viewportH / 1080).
		assert_float(title.scale.x).override_failure_message(
			"Loading Title must use vanilla fit scale").is_equal_approx(0.8, 0.001)
		assert_float(tree.scale.x).override_failure_message(
			"Loading Tree must use vanilla fit scale").is_equal_approx(0.8, 0.001)

	var mask := loading.get_node("Mask") as ColorRect
	assert_object(mask).override_failure_message("Loading Mask missing").is_not_null()
	if mask != null:
		assert_int(mask.get_index()).override_failure_message(
			"Loading Mask must stay on top of splash layers").is_greater(
				title.get_index())
		assert_bool(mask.visible).is_true()
		assert_float(mask.color.r).is_equal_approx(0.0, 0.001)
		assert_float(mask.color.g).is_equal_approx(0.0, 0.001)
		assert_float(mask.color.b).is_equal_approx(0.0, 0.001)
		assert_bool(mask.color.a > 0.0).override_failure_message(
			"Loading mask starts black while fading in").is_true()

	loading.queue_free()
	await get_tree().process_frame
