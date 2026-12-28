extends GdUnitTestSuite

# Regression for UI-MAIN-MENU-HORIZON-DYNAMIC-PARITY:
#  - NextHorizonRenderer visibility/sunrise/sunset/HorizonPhase/ModifyHorizonLight formulas
#  - WorldGen.RandomizeBackgrounds + Main.UpdateMenu title background rotation
#  - UpdateBGVisibility_BackLayer/FrontLayer 0.02 fade alpha arrays
#  - Cloud.cs rare cloud pool gating and 1/150 roll branch
#  - early surface draw order: sky -> horizon -> stars -> sun -> sun flare -> BG -> lens flare -> UI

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

func _valid_forest_styles() -> Array:
	return [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 31, 51, 71, 72, 73]

func _valid_corrupt_styles() -> Array:
	return [0, 1, 2, 3, 4, 51, 52]

func test_horizon_visibilities_sky_modify_and_asset_order() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var background = menu.get_node("Background")
	var horizon = background.HorizonForTest
	assert_object(horizon).is_not_null()
	if horizon == null:
		menu.queue_free()
		return

	# NextHorizonRenderer.GetVisibilities / HorizonPhase / GetCelestialEffectPower.
	assert_float(float(background.HorizonCelestialPowerForTest(true, 0.0))).is_equal_approx(0.0, 0.001)
	assert_float(float(background.HorizonCelestialPowerForTest(true, 2700.0))).is_equal_approx(0.75, 0.001)
	assert_float(float(background.HorizonCelestialPowerForTest(true, 7200.0))).is_equal_approx(1.0, 0.001)
	assert_float(float(background.HorizonCelestialPowerForTest(true, 53000.0))).is_equal_approx(1000.0 / 1800.0, 0.002)
	assert_float(float(background.HorizonCelestialPowerForTest(false, 16200.0))).is_equal_approx(1.0, 0.001)
	assert_float(float(background.HorizonCelestialPowerForTest(false, 31500.0))).is_equal_approx(0.5, 0.002)

	# Sunrise: remap(0..2700,0..1) * remap(3600..10800,1..0); sunset analog with squared tail.
	assert_float(float(background.HorizonSunriseVisibilityForTest(true, 0.0, 1.0, 0.0))).is_equal_approx(0.0, 0.001)
	assert_float(float(background.HorizonSunriseVisibilityForTest(true, 2700.0, 1.0, 0.0))).is_equal_approx(1.0, 0.001)
	assert_float(float(background.HorizonSunriseVisibilityForTest(true, 7200.0, 1.0, 0.0))).is_equal_approx(0.5, 0.001)
	assert_float(float(background.HorizonSunriseVisibilityForTest(true, 10800.0, 1.0, 0.0))).is_equal_approx(0.0, 0.001)
	assert_float(float(background.HorizonSunsetVisibilityForTest(true, 43200.0, 1.0, 0.0))).is_equal_approx(0.0, 0.001)
	assert_float(float(background.HorizonSunsetVisibilityForTest(true, 46800.0, 1.0, 0.0))).is_equal_approx(0.5, 0.001)
	assert_float(float(background.HorizonSunsetVisibilityForTest(true, 50400.0, 1.0, 0.0))).is_equal_approx(1.0, 0.001)
	# At 52200: num10 = remap(50400..54000, 1..0) = 0.5, sunset = 1 * 0.5 * 0.5 = 0.25.
	assert_float(float(background.HorizonSunsetVisibilityForTest(true, 52200.0, 1.0, 0.0))).is_equal_approx(0.25, 0.001)
	# (1 - cloudAlpha)^2 attenuates both visibilities; atmo scales linearly.
	assert_float(float(background.HorizonSunriseVisibilityForTest(true, 2700.0, 0.5, 0.5))).is_equal_approx(
		0.5 * 0.25, 0.001)
	assert_float(float(background.HorizonSunriseVisibilityForTest(false, 0.0, 1.0, 0.0))).is_equal_approx(0.0, 0.001)
	assert_float(float(background.HorizonSunsetVisibilityForTest(false, 0.0, 1.0, 0.0))).is_equal_approx(0.0, 0.001)

	# Main.HorizonPhase: day before 27000 subtracts 1 (0 -> -1 + 8 = 7 -> 7%4 == 3).
	assert_int(int(background.HorizonPhaseForTest(true, 13500.0, 0))).is_equal(7)
	assert_int(int(background.HorizonPhaseForTest(true, 24535.0, 3))).is_equal(2)
	assert_int(int(background.HorizonPhaseForTest(true, 27000.0, 0))).is_equal(0)
	assert_int(int(background.HorizonPhaseForTest(false, 1000.0, 0))).is_equal(0)
	assert_int(int(background.HorizonPhaseForTest(false, 1000.0, 7))).is_equal(7)

	# NextHorizonRenderer.AdjustIntensity = (temporal * celestial)^3.
	assert_float(float(background.HorizonLensIntensityForTest(true, true, 7200.0))).is_equal_approx(
		pow(0.5 * 1.0, 3.0), 0.002)
	assert_float(float(background.HorizonLensIntensityForTest(false, true, 49500.0))).is_equal_approx(
		pow(0.875 * 1.0, 3.0), 0.002)
	assert_float(float(background.HorizonLensIntensityForTest(true, true, 24535.0))).is_equal_approx(0.0, 0.0001)
	assert_float(float(background.HorizonLensIntensityForTest(false, false, 16200.0))).is_equal_approx(0.0, 0.0001)

	# ModifyHorizonLight blends toward gradient[7] (SunGradients Sunrise/Sunset arrays).
	# t=2700, phase=7 -> 7%4=3: Sunrise_Aluminum[7] = (138,95,155), sunset 0.
	# Raw dawn sky is (71,79,79); componentwise max with target = (138,95,155).
	var dawn_expected := Color(138.0 / 255.0, 95.0 / 255.0, 155.0 / 255.0, 1.0)
	var dawn_tint: Color = background.MenuSkyColorWithHorizonForTest(true, 2700.0, 0)
	assert_float(dawn_tint.r).is_equal_approx(dawn_expected.r, 0.004)
	assert_float(dawn_tint.g).is_equal_approx(dawn_expected.g, 0.004)
	assert_float(dawn_tint.b).is_equal_approx(dawn_expected.b, 0.004)
	# Midday has zero horizon visibility: raw sky unchanged (white).
	var midday_base: Color = background.MenuSkyColorForTest(true, 24535.0)
	var midday_horizon: Color = background.MenuSkyColorWithHorizonForTest(true, 24535.0, 0)
	assert_float(midday_horizon.r).is_equal_approx(midday_base.r, 0.002)
	assert_float(midday_horizon.g).is_equal_approx(midday_base.g, 0.002)
	assert_float(midday_horizon.b).is_equal_approx(midday_base.b, 0.002)
	# At t=50400 sunsetVisibility=1, phase=0 -> Sunset_Blue[7]=(171,103,125).
	# Raw dusk sky is (123,72,95), all channels lower than target.
	var dusk_base: Color = background.MenuSkyColorForTest(true, 50400.0)
	var dusk_horizon: Color = background.MenuSkyColorWithHorizonForTest(true, 50400.0, 0)
	var sunset_target := Color(171.0 / 255.0, 103.0 / 255.0, 125.0 / 255.0, 1.0)
	assert_bool(dusk_horizon.r > dusk_base.r).is_true()
	assert_bool(dusk_horizon.g > dusk_base.g).is_true()
	assert_float(dusk_horizon.r).is_equal_approx(sunset_target.r, 0.004)
	assert_float(dusk_horizon.g).is_equal_approx(sunset_target.g, 0.004)
	assert_float(dusk_horizon.b).is_equal_approx(sunset_target.b, 0.004)

	# Actual title SkyTint picks up ModifyHorizonLight at sunrise.
	menu.SetMenuCelestialForTest(2700.0, true, 0, 0)
	await get_tree().process_frame
	await get_tree().process_frame
	assert_float(menu.SkyTint.r).is_equal_approx(dawn_expected.r, 0.004)
	assert_float(menu.SkyTint.g).is_equal_approx(dawn_expected.g, 0.004)
	assert_float(menu.SkyTint.b).is_equal_approx(dawn_expected.b, 0.004)
	assert_float(background.CurrentSkyTintForTest.r).is_equal_approx(dawn_expected.r, 0.004)

	# NextHorizonRenderer assets loaded (SunGradients textures + Sunflare + Lens).
	assert_str(str(horizon.SunriseTexturePathForTest(0))).ends_with("Sunrise_Blue.png")
	assert_str(str(horizon.SunriseTexturePathForTest(1))).ends_with("Sunrise_Violet.png")
	assert_str(str(horizon.SunriseTexturePathForTest(2))).ends_with("Sunrise_Yellow.png")
	assert_str(str(horizon.SunriseTexturePathForTest(3))).ends_with("Sunrise_Aluminum.png")
	assert_str(str(horizon.SunsetTexturePathForTest(0))).ends_with("Sunset_Blue.png")
	assert_str(str(horizon.SunsetTexturePathForTest(1))).ends_with("Sunset_Dark.png")
	assert_str(str(horizon.SunsetTexturePathForTest(2))).ends_with("Sunset_Pink.png")
	assert_str(str(horizon.SunsetTexturePathForTest(3))).ends_with("Sunset_Red.png")
	assert_bool(bool(horizon.GradientDitherLoadedForTest)).is_true()
	assert_int(int(horizon.BackgroundDrawerCountForTest)).is_equal(13)
	assert_bool(bool(background.SunFlarePresentForTest)).is_true()
	assert_bool(bool(background.LensFlarePresentForTest)).is_true()

	# Main.Draw early layer order.
	var root = menu
	var sky = root.find_child("TerrariaSkyGradient", true, false)
	var horizon_node = root.find_child("MenuHorizon", true, false)
	var stars = root.find_child("MenuStarfield", true, false)
	var sun_path = root.find_child("SunPath", true, false)
	var sun_flare = root.find_child("MenuSunFlare", true, false)
	var bg = root.get_node("Background")
	var lens_flare = root.find_child("MenuLensFlare", true, false)
	var buttons = root.get_node("MainButtons")
	var logo = root.get_node("LocateLogo")
	assert_bool(sky.get_index() < horizon_node.get_index()).is_true()
	assert_bool(horizon_node.get_index() < stars.get_index()).is_true()
	assert_bool(stars.get_index() < sun_path.get_index()).is_true()
	assert_bool(sun_path.get_index() < sun_flare.get_index()).is_true()
	assert_bool(sun_flare.get_index() < bg.get_index()).is_true()
	assert_bool(bg.get_index() < lens_flare.get_index()).is_true()
	assert_bool(lens_flare.get_index() < buttons.get_index()).is_true()
	assert_bool(bg.get_index() < logo.get_index()).is_true()

	# Background gradient drawers: SetForestBGSet trees never contain 176/179 in 1.4.8.5,
	# so no dither drawer is active during the midday reference phase.
	assert_bool(str(background.SkyTexturePathForTest()).ends_with("Background_0.png")).is_true()

	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func _collect_style_snapshot(menu: Node) -> Array:
	return [
		int(menu.TreeBG1), int(menu.TreeBG2), int(menu.TreeBG3), int(menu.TreeBG4),
		int(menu.CorruptBG), int(menu.JungleBG), int(menu.SnowBG), int(menu.HallowBG),
		int(menu.CrimsonBG), int(menu.DesertBG), int(menu.OceanBG), int(menu.MushroomBG),
		int(menu.UnderworldBG), int(menu.TitleForestStyle), int(menu.TitleCorruptStyle),
	]

func test_randomize_backgrounds_and_update_menu_thresholds() -> void:
	# Same seed must reproduce WorldGen.RandomizeBackgrounds selection exactly.
	var reference: Array = []
	for pass_index in range(2):
		get_tree().root.size = Vector2i(1536, 900)
		var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
		add_child(menu)
		await get_tree().process_frame
		await get_tree().process_frame
		menu.RandomizeTitleBackgroundsWithSeedForTest(424242)
		await get_tree().process_frame
		await get_tree().process_frame
		var snap := _collect_style_snapshot(menu)
		if pass_index == 0:
			reference = snap
			var forest_styles := _valid_forest_styles()
			var corrupt_styles := _valid_corrupt_styles()
			assert_bool(forest_styles.has(int(menu.TreeBG1))).is_true()
			assert_bool(forest_styles.has(int(menu.TreeBG2))).is_true()
			assert_bool(forest_styles.has(int(menu.TreeBG3))).is_true()
			assert_bool(forest_styles.has(int(menu.TreeBG4))).is_true()
			assert_bool(int(menu.TreeBG1) != int(menu.TreeBG2)
				and int(menu.TreeBG1) != int(menu.TreeBG3)
				and int(menu.TreeBG1) != int(menu.TreeBG4)
				and int(menu.TreeBG2) != int(menu.TreeBG3)
				and int(menu.TreeBG2) != int(menu.TreeBG4)
				and int(menu.TreeBG3) != int(menu.TreeBG4)).is_true()
			assert_bool(corrupt_styles.has(int(menu.CorruptBG))).is_true()
			assert_bool([2, 21, 22, 3, 31, 32, 4, 41, 42, 5, 6, 7, 8].has(int(menu.SnowBG))).is_true()
			assert_int(int(menu.TitleForestStyle)).is_equal(int(menu.TreeBG1))
			assert_int(int(menu.TitleCorruptStyle)).is_equal(int(menu.CorruptBG))
			assert_bool(int(menu.JungleBG) >= 0 and int(menu.JungleBG) <= 6).is_true()
			assert_bool(int(menu.HallowBG) >= 0 and int(menu.HallowBG) <= 5).is_true()
			assert_bool(int(menu.CrimsonBG) >= 0 and int(menu.CrimsonBG) <= 6).is_true()
			assert_bool(int(menu.DesertBG) >= 0 and int(menu.DesertBG) <= 53).is_true()
			assert_bool(int(menu.OceanBG) >= 0 and int(menu.OceanBG) <= 7).is_true()
			assert_bool(int(menu.MushroomBG) >= 0 and int(menu.MushroomBG) <= 4).is_true()
			assert_bool(int(menu.UnderworldBG) >= 0 and int(menu.UnderworldBG) <= 2).is_true()
		else:
			for i in range(snap.size()):
				assert_int(int(snap[i])).override_failure_message(
					"seed 424242 field %d reproducible" % i).is_equal(int(reference[i]))
		menu.queue_free()
		await get_tree().process_frame
		_drain_wrappers()

	# Fixed style 13 option for reference screenshots: disables randomization and UpdateMenu rotation.
	var pinned = await _ready_menu(Vector2i(1536, 900))
	var bg = pinned.get_node("Background")
	pinned.PinTitleBackgroundForTest(13, 0)
	assert_bool(bool(pinned.RandomizeTitleBackgrounds)).is_false()
	assert_int(int(pinned.TitleForestStyle)).is_equal(13)
	assert_int(int(pinned.TitleCorruptStyle)).is_equal(0)
	assert_int(int(pinned.TreeBGSetIdForTest(0))).is_equal(343)
	assert_int(int(pinned.TreeBGSetIdForTest(1))).is_equal(342)
	assert_int(int(pinned.TreeBGSetIdForTest(2))).is_equal(341)
	assert_bool(bool(bg.HasLayerForTest("Forest343"))).is_true()
	pinned.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

	# UpdateMenu thresholds: background randomization happens in Main.UpdateMenu BEFORE
	# the time step; day >= 27000 keeps treeBG1, rolls moonType, randomizes corrupt/others;
	# night >= 16200 keeps corruptBG, randomizes forest/others.
	get_tree().root.size = Vector2i(1536, 900)
	var menu2 = load("res://src/ui/start_game/start_game.tscn").instantiate()
	add_child(menu2)
	await get_tree().process_frame
	await get_tree().process_frame
	menu2.RandomizeTitleBackgroundsWithSeedForTest(98765)
	await get_tree().process_frame
	var saved_forest := int(menu2.TitleForestStyle)
	var saved_corrupt := int(menu2.TitleCorruptStyle)
	menu2.SetMenuCelestialForTest(26980.0, true, 0, 0)
	menu2.AdvanceMenuTicksForTest(1)
	assert_float(float(menu2.Time)).is_equal_approx(27013.882352941, 0.01)
	assert_int(int(menu2.MenuBGChangedNightForTest)).is_equal(0)
	assert_int(int(menu2.TitleForestStyle)).is_equal(saved_forest)
	assert_int(int(menu2.CorruptBG)).is_equal(saved_corrupt)
	menu2.AdvanceMenuTicksForTest(1)
	assert_int(int(menu2.MenuBGChangedNightForTest)).is_equal(1)
	assert_int(int(menu2.TitleForestStyle)).is_equal(saved_forest)
	assert_int(int(menu2.TitleCorruptStyle)).is_equal(int(menu2.CorruptBG))
	assert_bool(int(menu2.MoonType) >= 0 and int(menu2.MoonType) <= 8).is_true()

	var before_night_corrupt := int(menu2.TitleCorruptStyle)
	menu2.SetMenuCelestialForTest(16190.0, false, 0, 0)
	menu2.AdvanceMenuTicksForTest(1)
	# 16190 < 16200 on the check-before-step tick: time becomes 16220.857 without rotation.
	assert_float(float(menu2.Time)).is_equal_approx(16220.857142857, 0.02)
	assert_int(int(menu2.MenuBGChangedDayForTest)).is_equal(0)
	assert_int(int(menu2.TitleCorruptStyle)).is_equal(before_night_corrupt)
	menu2.AdvanceMenuTicksForTest(1)
	# Second tick sees time 16220.857 >= 16200: randomizes forest/others and restores corruptBG.
	assert_int(int(menu2.MenuBGChangedDayForTest)).is_equal(1)
	assert_int(int(menu2.TitleCorruptStyle)).is_equal(before_night_corrupt)
	assert_int(int(menu2.TitleForestStyle)).is_equal(int(menu2.TreeBG1))
	menu2.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_background_day_night_alpha_crossfade() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var bg = menu.get_node("Background")
	bg.set_process(false)
	bg.ResetBackgroundTransitionForTest(false)
	assert_float(float(bg.FrontAlphaForTest(0))).is_equal_approx(1.0, 0.001)
	assert_float(float(bg.FrontAlphaForTest(1))).is_equal_approx(0.0, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(0))).is_equal_approx(1.0, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(2))).is_equal_approx(0.0, 0.001)
	assert_bool(bool(bg.HasLayerForTest("Mountain24"))).is_true()
	assert_bool(bool(bg.HasLayerForTest("Mountain25"))).is_true()

	# Main.DrawBG gameMenu bgStyle=1 at night: front alpha 0->1,1->0; far alpha 0->2.
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	bg.AdvanceBackgroundFadeTicksForTest(25)
	assert_float(float(bg.FrontAlphaForTest(0))).is_equal_approx(0.5, 0.001)
	assert_float(float(bg.FrontAlphaForTest(1))).is_equal_approx(0.5, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(0))).is_equal_approx(0.5, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(2))).is_equal_approx(0.5, 0.001)
	bg.AdvanceBackgroundFadeTicksForTest(25)
	assert_float(float(bg.FrontAlphaForTest(0))).is_equal_approx(0.0, 0.001)
	assert_float(float(bg.FrontAlphaForTest(1))).is_equal_approx(1.0, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(0))).is_equal_approx(0.0, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(2))).is_equal_approx(1.0, 0.001)
	assert_int(int(bg.LayerCountForTest)).is_equal(5)

	# Dawn returns to forest layer 0/forest mountains 0 with the same 0.02/frame ramp.
	menu.SetMenuCelestialForTest(13500.0, true, 0, 0)
	bg.AdvanceBackgroundFadeTicksForTest(25)
	assert_float(float(bg.FrontAlphaForTest(0))).is_equal_approx(0.5, 0.001)
	assert_float(float(bg.FrontAlphaForTest(1))).is_equal_approx(0.5, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(0))).is_equal_approx(0.5, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(2))).is_equal_approx(0.5, 0.001)
	bg.AdvanceBackgroundFadeTicksForTest(25)
	assert_float(float(bg.FrontAlphaForTest(0))).is_equal_approx(1.0, 0.001)
	assert_float(float(bg.FrontAlphaForTest(1))).is_equal_approx(0.0, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(0))).is_equal_approx(1.0, 0.001)
	assert_float(float(bg.FarBackAlphaForTest(2))).is_equal_approx(0.0, 0.001)

	bg.set_process(true)
	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()

func test_rare_cloud_pool_gating_and_forced_rare_branch() -> void:
	var menu = await _ready_menu(Vector2i(1536, 900))
	var bg = menu.get_node("Background")
	assert_int(int(bg.CloudRarePoolCountForTest(false))).is_equal(20)
	assert_int(int(bg.CloudRarePoolCountForTest(true))).is_equal(16)

	# Normal fresh title: progression-gated rare clouds 25/26/30/31/35/36/41 cannot roll.
	bg.CloudSetProgressionFlagsForTest(false, false, false, false, false, false, false)
	var gated := [25, 26, 30, 31, 35, 36, 41]
	var seam_all := true
	for _i in range(200):
		var t := int(bg.RollRareCloudForTest())
		seam_all = seam_all and t >= 22 and t <= 41
		assert_bool(not gated.has(t)).override_failure_message(
			"Locked rare cloud id %d rolled on fresh profile" % t).is_true()
	assert_bool(seam_all).is_true()

	# All progression flags unlocked: every normal rare cloud id 22..41 can roll.
	bg.CloudSetProgressionFlagsForTest(true, true, true, true, true, false, false)
	var seen_gated := false
	for _i in range(300):
		var t := int(bg.RollRareCloudForTest())
		assert_bool(t >= 22 and t <= 41).is_true()
		if gated.has(t):
			seen_gated = true
	assert_bool(seen_gated).override_failure_message(
		"Unlocked rare cloud pool must include progression-gated ids").is_true()

	# Tenth anniversary celebration pool excludes 37..40 (RareClouds_Celebration).
	bg.CloudSetProgressionFlagsForTest(true, true, true, true, true, true, true)
	for _i in range(120):
		var t := int(bg.RollRareCloudForTest())
		assert_bool(t >= 22 and t <= 41).is_true()
		assert_bool(t < 37 or t == 41).override_failure_message(
			"Celebration rare pool had %d" % t).is_true()

	# Forced rare branch through AddCloud: first cloud gets RollRareCloud(), active at slot 0.
	bg.ForceNextRareCloudForTest()
	bg.SetCloudSeedForTest(424242)
	assert_bool(int(bg.CloudRareRollCountForTest) >= 1).is_true()
	var type0 := int(bg.CloudTypeAtForTest(0))
	assert_bool(type0 >= 22 and type0 <= 41).override_failure_message(
		"Forced rare cloud type %d not in 22..41" % type0).is_true()
	assert_bool(bool(bg.CloudIsRareTypeForTest(type0))).is_true()
	assert_bool(FileAccess.file_exists("res://src/ui/start_game/clouds/Cloud_%d.png" % type0)).is_true()
	assert_bool(bool(bg.CloudActiveAtForTest(0))).is_true()
	assert_bool(int(bg.CloudLastRareTypeForTest) >= 22 and int(bg.CloudLastRareTypeForTest) <= 41).is_true()

	# UpdateClouds still maintains live active counts in 0..200 and pass partition.
	bg.AdvanceCloudsForTest(120)
	var active := int(bg.CloudActiveCountForTest)
	assert_bool(active >= 0 and active <= 200).is_true()
	assert_int(int(bg.CloudCountInPassForTest(1)) + int(bg.CloudCountInPassForTest(2))
		+ int(bg.CloudCountInPassForTest(3))).is_equal(active)

	menu.queue_free()
	await get_tree().process_frame
	_drain_wrappers()
