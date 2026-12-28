extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-LOADING-TREES-SUN-FIX:
# Reference Menu.png is vanilla forest background style 13 (WorldGen.SetForestBGSet):
#   mountainSet = 7, 8; treeSet = 343, 342, 341
# Main.DrawSurfaceBG/DrawSurfaceBG_Forest (gameMenu=true, global scale 2):
#   Mountain7   scale 2.00 parallax 0.15 topY 100+180=280 (style 13 mountainSet[1]=-1)
#   Forest343   scale 2.50 parallax 0.40 topY 320-300=20
#   Forest342   scale 2.62 parallax 0.43 topY 400-300=100, startX-80
#   Forest341   scale 2.68 parallax 0.49 topY 480-50=430, startX-120,
#               2x2 atlas animated with (GlobalTimeWrappedHourly*40/15)%4

func _drain_wrappers() -> void:
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()

func test_main_menu_vanilla_style13_three_scrolling_tree_layers() -> void:
	get_tree().root.size = Vector2i(1536, 900)
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await get_tree().process_frame
	var background: Node = menu.get_node("Background")
	assert_object(background).override_failure_message("Menu Background missing").is_not_null()
	if background == null:
		menu.queue_free()
		return

	assert_int(int(background.LayerCountForTest)).override_failure_message(
		"Vanilla style 13 has 4 surface layers (1 mountain + 3 forest layers)").is_equal(4)
	var expected := {
		"Mountain7": ["Background_7.png", 2.0, 0.15, 280.0],
		"Forest343": ["Background_343.png", 2.5, 0.40, 20.0],
		"Forest342": ["Background_342.png", 2.62, 0.43, 100.0],
		"Forest341": ["Background_341.png", 2.68, 0.49, 430.0],
	}
	for layer_name in expected.keys():
		var e: Array = expected[layer_name]
		assert_bool(bool(background.HasLayerForTest(layer_name))).override_failure_message(
			"Missing layer " + layer_name).is_true()
		assert_str(str(background.LayerTexturePathForTest(layer_name))).ends_with(e[0])
		assert_float(float(background.LayerLogicalScaleForTest(layer_name))).is_equal_approx(e[1], 0.001)
		assert_float(float(background.LayerParallaxForTest(layer_name))).is_equal_approx(e[2], 0.001)
		assert_float(float(background.LayerTopYForTest(layer_name))).is_equal_approx(e[3], 0.001)

	# Sky uses vanilla Background_0 gradient texture.
	assert_str(str(background.SkyTexturePathForTest())).ends_with("Background_0.png")
	assert_object(background.find_child("Parallax2D", true, false)).is_null()
	assert_object(background.find_child("Parallax2D2", true, false)).is_null()
	assert_object(background.find_child("Parallax2D3", true, false)).is_null()
	for unwanted in ["Cliffs", "Valley", "Pines", "HighClouds", "LowClouds"]:
		assert_object(background.find_child(unwanted, true, false)).is_null()

	# Scene exports are wired to the style 13 textures.
	assert_object(background.get("FirstDayLayers")).is_not_null()
	assert_str(str(background.get("FirstDayLayers")[0].resource_path)).ends_with("Background_341.png")
	assert_str(str(background.get("SecondDayLayers")[0].resource_path)).ends_with("Background_342.png")
	assert_str(str(background.get("ThirdDayLayers")[0].resource_path)).ends_with("Background_343.png")

	# Vanilla DrawMenu horizontal scroll: 4 logical px per 60Hz draw, times parallax.
	background.SetLayerClockForTest(0.0, 0.0)
	var x343_start := float(background.LayerLogicalStartXForTest("Forest343", 0.0))
	var x341_start := float(background.LayerLogicalStartXForTest("Forest341", 0.0))
	assert_float(x343_start).is_equal_approx(-1280.0, 0.01)
	assert_float(x341_start).is_equal_approx(-1372.0 - 120.0, 0.01)
	# After 1 second of title scrolling (240 logical px): x = -IEEERemainder(240*p, w) - w/2 + adjust.
	var x343_1s := float(background.LayerLogicalStartXForTest("Forest343", 240.0))
	var x341_1s := float(background.LayerLogicalStartXForTest("Forest341", 240.0))
	assert_float(x343_1s).is_equal_approx(-1280.0 - 96.0, 0.01)
	assert_float(x341_1s).is_equal_approx(-1372.0 - 120.0 - 117.6, 0.01)
	assert_bool(x343_1s != x343_start and x341_1s != x341_start).is_true()

	# Forest341 2x2 atlas timeline is (floor(elapsed*40) / 15) % 4.
	for sample in [[0.0, 0], [0.4, 1], [0.8, 2], [1.2, 3], [1.6, 0]]:
		background.SetLayerClockForTest(float(sample[0]), 0.0)
		assert_int(int(background.AnimatedForestFrameForTest)).override_failure_message(
			"Forest341 frame at t=%s" % str(sample[0])).is_equal(int(sample[1]))

	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()
