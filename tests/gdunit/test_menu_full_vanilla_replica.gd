extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-FULL-VANILLA-REPLICA:
# Full title page port from vanilla 1.4.5.8 source:
#  - Background_0 sky gradient under ColorOfTheSkies
#  - Cloud.cs system (200 slots, WindSpeed [-0.8,0.8], scale 0.70..1.30, 3 passes)
#  - all SetForestBGSet styles + night corruption backdrop
#  - PreDrawMenu UIScale layout for logo/buttons/footer
#  - LogoA/LogoB day-night crossfade and Logo3/Logo4 while grabbing celestial
#  - button menuItemScale 0.8->1.0, alpha 0.6->1.0, gold hover

func _drain_wrappers() -> void:
	preload("res://tests/gdunit/WorldCleanup.cs").new().Drain()

func _ready_menu(menu_size: Vector2i) -> Node:
	get_tree().root.size = menu_size
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu)
	await get_tree().process_frame
	await get_tree().process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await get_tree().process_frame
	return menu

func test_sky_background0_and_ui_scale_layout() -> void:
	var menu = await _ready_menu(Vector2i(2560, 1440))
	var view: Vector2 = menu.get_viewport().get_visible_rect().size
	var ui: float = maxf(1.0, view.y / 900.0)
	var bg_zoom: float = maxf(1.0, maxf(view.x / 1920.0, view.y / 1200.0))
	var background = menu.get_node("Background")
	assert_str(str(background.SkyTexturePathForTest())).ends_with("Background_0.png")
	assert_float(float(menu.UiScale)).is_equal_approx(ui, 0.005)
	assert_float(float(background.BackgroundZoomForTest)).is_equal_approx(bg_zoom, 0.005)

	var main_buttons := menu.get_node("MainButtons") as Control
	assert_float(main_buttons.position.y).is_equal_approx(220.0 * ui, 0.5)
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	assert_float(single.custom_minimum_size.y).is_equal_approx(52.0 * ui, 0.5)

	var logo := menu.find_child("Logo", true, false)
	assert_float(float(logo.global_position.x)).is_equal_approx(view.x * 0.5, 1.0)
	assert_float(float(logo.global_position.y)).is_equal_approx(100.0 * ui, 0.5)
	assert_float(float(logo.scale.x)).is_greater_equal(ui * 0.99)

	var footer = menu.find_child("MenuFooter", true, false)
	var c0: Vector2 = footer.LinkCenterForTest(0)
	assert_float(c0.x).is_equal_approx(18.0 * ui, 0.6)
	assert_float(c0.y).is_equal_approx(view.y - 26.0 * ui, 0.6)
	var vrect: Rect2 = footer.VersionRectForTest
	assert_float(vrect.position.x).is_equal_approx(10.0 * ui, 0.6)
	assert_float(vrect.position.y).is_equal_approx(view.y - 76.0 * ui, 0.6)

	get_tree().root.size = Vector2i(1536, 900)
	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_button_hover_menu_item_scale_alpha_and_gold() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	assert_float(float(single.MenuScaleForTest)).is_equal_approx(0.8, 0.001)
	single.SetMenuHoverForTest(true)
	single.AdvanceMenuScaleTicksForTest(10)
	assert_float(float(single.MenuScaleForTest)).is_equal_approx(1.0, 0.001)
	var hover_color: Color = single.get_theme_color("font_color")
	assert_float(hover_color.a).is_equal_approx(1.0, 0.01)
	assert_float(hover_color.r).is_equal_approx(1.0, 0.02)
	assert_float(hover_color.g).is_equal_approx(215.0 / 255.0, 0.02)
	assert_float(hover_color.b).is_equal_approx(0.0, 0.02)

	single.SetMenuHoverForTest(false)
	single.AdvanceMenuScaleTicksForTest(10)
	assert_float(float(single.MenuScaleForTest)).is_equal_approx(0.8, 0.001)
	var rest_color: Color = single.get_theme_color("font_color")
	assert_float(rest_color.a).is_equal_approx(0.6, 0.02)
	assert_float(rest_color.r).is_equal_approx(1.0, 0.03)

	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_cloud_system_matches_vanilla_rules() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var background = menu.get_node("Background")
	background.SetCloudSeedForTest(12345)
	var target := int(background.CloudTargetCountForTest)
	assert_bool(target >= 0 and target <= 199).override_failure_message(
		"Vanilla numClouds = rand.Next(200), got %d" % target).is_true()
	var wind := float(background.CloudWindSpeedForTest)
	assert_bool(wind >= -0.8 and wind <= 0.8).override_failure_message(
		"Vanilla windSpeedCurrent in [-0.8, 0.8], got %f" % wind).is_true()
	var active := int(background.CloudActiveCountForTest)
	assert_bool(active >= 0 and active <= 200).is_true()
	var pass_total := int(background.CloudCountInPassForTest(1)) \
		+ int(background.CloudCountInPassForTest(2)) \
		+ int(background.CloudCountInPassForTest(3))
	assert_int(pass_total).is_equal(active)

	var idx := int(background.CloudFirstActiveIndexForTest())
	if idx >= 0:
		var scale := float(background.CloudScaleAtForTest(idx))
		assert_bool(scale >= 0.7 and scale <= 1.3).override_failure_message(
			"Cloud scale clamped to vanilla 0.70..1.30").is_true()
		var type_id := int(background.CloudTypeAtForTest(idx))
		assert_bool(type_id >= 0 and type_id <= 41).is_true()
		assert_bool(FileAccess.file_exists("res://src/ui/start_game/clouds/Cloud_%d.png" % type_id)).is_true()
		var p0: Vector2 = background.CloudPositionAtForTest(idx)
		background.CloudAdvanceSingleForTest(idx, 60)
		if bool(background.CloudActiveAtForTest(idx)):
			var p1: Vector2 = background.CloudPositionAtForTest(idx)
			# Cloud.Update: position.X += wind * 9 * GetParallax(scale) per 60Hz update.
			var num: float
			var num2: float
			if scale < 1.0:
				num = 0.07
				num2 = (scale + 0.15 + 1.0) / 2.0
			elif scale <= 1.15:
				num = 0.19
				num2 = scale - 0.075
			else:
				num = 0.23
				num2 = scale - 0.15 - 0.075
			num2 *= num2
			var expected_dx: float = wind * 9.0 * num * num2 * 60.0
			assert_float(p1.x - p0.x).is_equal_approx(expected_dx, 0.5)
	background.SetCloudSeedForTest(12345)

	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_forest_style_catalog_and_night_corruption_backdrop() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var background = menu.get_node("Background")
	# Style 2 -> forest 53/54/55 + mountains 7/8 = 5 layers.
	menu.TitleForestStyle = 2
	background.RebuildBackgroundStyleForTest()
	assert_int(int(background.LayerCountForTest)).is_equal(5)
	for layer_name in ["Mountain7", "Mountain8", "Forest53", "Forest54", "Forest55"]:
		assert_bool(bool(background.HasLayerForTest(layer_name))).override_failure_message(
			"Missing style-2 layer " + layer_name).is_true()
	assert_str(str(background.LayerTexturePathForTest("Forest54"))).ends_with("Background_54.png")
	# Style 4 -> mountains 93/94, no trees.
	menu.TitleForestStyle = 4
	background.RebuildBackgroundStyleForTest()
	assert_int(int(background.LayerCountForTest)).is_equal(2)
	assert_bool(bool(background.HasLayerForTest("Mountain93"))).is_true()
	assert_bool(bool(background.HasLayerForTest("Mountain94"))).is_true()
	# Style 13 default -> mountain 7 only + 343/342/341.
	menu.TitleForestStyle = 13
	background.RebuildBackgroundStyleForTest()
	assert_int(int(background.LayerCountForTest)).is_equal(4)
	# Night title backdrop uses DrawSurfaceBG bgStyle 1: far layers 24/25 + corrupt 12/13/14.
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	background.RebuildBackgroundStyleForTest()
	assert_bool(bool(background.HasLayerForTest("Forest12"))).override_failure_message(
		"Night title uses corruption backdrop layers 12/13/14").is_true()
	assert_bool(bool(background.HasLayerForTest("Forest13"))).is_true()
	assert_bool(bool(background.HasLayerForTest("Forest14"))).is_true()
	assert_bool(bool(background.HasLayerForTest("Mountain24"))).is_true()
	assert_bool(bool(background.HasLayerForTest("Mountain25"))).is_true()
	assert_int(int(background.LayerCountForTest)).is_equal(5)
	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func _layer_set_ok(background: Node, names: Array) -> bool:
	if int(background.LayerCountForTest) != names.size():
		return false
	for n in names:
		if not bool(background.HasLayerForTest(str(n))):
			return false
	return true

func test_every_vanilla_forest_and_corruption_background_style() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var background = menu.get_node("Background")
	var forests := {
		0: ["Mountain7", "Mountain8", "Forest9", "Forest10", "Forest11"],
		1: ["Mountain7", "Mountain8", "Forest50", "Forest51", "Forest52"],
		2: ["Mountain7", "Mountain8", "Forest53", "Forest54", "Forest55"],
		3: ["Mountain7", "Mountain90", "Forest91", "Forest92"],
		31: ["Mountain7", "Mountain90", "Forest91", "Forest11"],
		4: ["Mountain93", "Mountain94"],
		5: ["Mountain93", "Mountain94", "Forest55"],
		51: ["Mountain93", "Mountain94", "Forest11"],
		6: ["Mountain171", "Mountain172", "Forest173"],
		7: ["Mountain176", "Mountain177", "Forest178"],
		71: ["Mountain176", "Mountain177", "Forest178", "Forest11"],
		72: ["Mountain176", "Mountain177", "Forest178", "Forest52"],
		73: ["Mountain176", "Mountain177", "Forest178", "Forest55"],
		8: ["Mountain179", "Mountain180", "Forest184"],
		9: ["Mountain277", "Mountain278", "Forest279"],
		10: ["Mountain280", "Mountain281", "Forest282"],
		11: ["Mountain7", "Mountain331", "Forest330", "Forest329", "Forest328"],
		12: ["Mountain7", "Mountain336", "Forest335", "Forest334", "Forest333"],
		13: ["Mountain7", "Forest343", "Forest342", "Forest341"],
	}
	for style in forests.keys():
		menu.TitleForestStyle = int(style)
		background.RebuildBackgroundStyleForTest()
		assert_bool(_layer_set_ok(background, forests[style])).override_failure_message(
			"Forest style %d layers mismatch" % int(style)).is_true()

	var corrupts := {
		0: ["Mountain24", "Mountain25", "Forest12", "Forest13", "Forest14"],
		1: ["Mountain24", "Mountain25", "Forest56", "Forest57", "Forest58"],
		2: ["Mountain24", "Mountain25", "Forest211", "Forest212", "Forest213"],
		3: ["Mountain24", "Mountain25", "Forest225", "Forest226", "Forest227"],
		4: ["Mountain24", "Mountain25", "Forest240", "Forest241", "Forest242"],
		51: ["Mountain24", "Mountain25", "Forest324", "Forest323", "Forest322"],
		52: ["Mountain24", "Mountain25", "Forest324", "Forest226", "Forest322"],
	}
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	for cstyle in corrupts.keys():
		menu.TitleCorruptStyle = int(cstyle)
		background.RebuildBackgroundStyleForTest()
		assert_bool(_layer_set_ok(background, corrupts[cstyle])).override_failure_message(
			"Corruption style %d layers mismatch" % int(cstyle)).is_true()
	menu.TitleForestStyle = 13
	menu.TitleCorruptStyle = 0
	menu.SetMenuCelestialForTest(13500.0, true, 0, 0)
	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_logo_day_night_crossfade_and_old_logo_on_grab() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var logo = menu.find_child("Logo", true, false)
	logo.SetAnimationPausedForTest(true)
	logo.ResetAnimationForTest()
	assert_int(int(logo.LogoAForTest)).is_equal(255)
	assert_int(int(logo.LogoBForTest)).is_equal(0)
	assert_str(str(logo.DayTexturePathForTest)).ends_with("Logo.png")
	assert_str(str(logo.NightTexturePathForTest)).ends_with("Logo2.png")

	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	logo.ResetAnimationForTest()
	# Reset restores day defaults; first tick under night starts LogoA--, LogoB+=2.
	logo.AdvanceTicksForTest(130)
	assert_int(int(logo.LogoBForTest)).is_equal(255)
	assert_int(int(logo.LogoAForTest)).is_less_equal(128)
	menu.GrabbingCelestial = true
	logo.AdvanceTicksForTest(0)
	assert_str(str(logo.DayTexturePathForTest)).ends_with("Logo3.png")
	assert_str(str(logo.NightTexturePathForTest)).ends_with("Logo4.png")
	menu.GrabbingCelestial = false
	logo.AdvanceTicksForTest(0)
	assert_str(str(logo.DayTexturePathForTest)).ends_with("Logo.png")
	assert_str(str(logo.NightTexturePathForTest)).ends_with("Logo2.png")

	menu.SetMenuCelestialForTest(13500.0, true, 0, 0)
	logo.ResetAnimationForTest()
	logo.AdvanceTicksForTest(20)
	assert_int(int(logo.LogoAForTest)).is_equal(255)
	assert_int(int(logo.LogoBForTest)).is_equal(0)
	menu.queue_free()
	get_tree().root.size = Vector2i(1536, 900)
	await get_tree().process_frame
	_drain_wrappers()

func test_sun_moon_uses_background_logical_width_and_zoom() -> void:
	var menu = await _ready_menu(Vector2i(2560, 1440))
	var sun_moon := menu.find_child("SunMoon", true, false) as Sprite2D
	menu.SetMenuCelestialForTest(27000.0, true, 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	# Vanilla background zoom 2560x1440 -> max(1, W/1920, H/1200) = 1.3333;
	# logicalWidth = 1920; x = (0.5*(1920+228)-114)*1.3333 = 1280;
	# y = (0 + 180)*1.3333 = 240; scale = 1.32*1.3333 = 1.76.
	var view: Vector2 = menu.get_viewport().get_visible_rect().size
	var bg_zoom: float = maxf(1.0, maxf(view.x / 1920.0, view.y / 1200.0))
	var logical_w: float = view.x / bg_zoom
	var expected_x: float = float(int(0.5 * (logical_w + 228.0)) - 114) * bg_zoom
	var expected_y: float = 180.0 * bg_zoom
	assert_float(sun_moon.global_position.x).is_equal_approx(expected_x, 1.0)
	assert_float(sun_moon.global_position.y).is_equal_approx(expected_y, 1.0)
	assert_float(sun_moon.global_scale.x).is_equal_approx(1.32 * bg_zoom, 0.01)
	assert_float(sun_moon.global_scale.y).is_equal_approx(1.32 * bg_zoom, 0.01)
	menu.queue_free()
	get_tree().root.size = Vector2i(1536, 900)
	await get_tree().process_frame
	_drain_wrappers()
