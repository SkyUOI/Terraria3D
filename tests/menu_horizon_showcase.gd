extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-HORIZON-DYNAMIC-PARITY:
# 01: Reference Menu.png daytime (style 13 pinned, time 20770, logo pulse 1.067).
# 02: Vanilla footer tooltip hover (rare=8 yellow MouseText name + Inventory_Back13 box).
# 03: Sunrise horizon overlay + sun flare/lens flare (time 7200, style 13).
# 04: Sunset horizon overlay + sun flare/lens flare (time 48600, style 13).
# 05: Seeded WorldGen.RandomizeBackgrounds forest style (seed 424242).
# 06: Night corruption backdrop after UpdateMenu (seed 424242, 0.02/frame fade snapped).

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var background: Node

func _initialize() -> void:
	call_deferred("run")

func shot(file_name: String) -> void:
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	for _i in range(5):
		await process_frame
	await create_timer(0.35).timeout
	await RenderingServer.frame_post_draw
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output.path_join(file_name + ".png"))

func _aim_logo(logo: Node, min_scale: float) -> void:
	logo.SetAnimationPausedForTest(true)
	logo.ResetAnimationForTest()
	for _i in range(2400):
		logo.AdvanceTicksForTest(1)
		if float(logo.LogoScaleForTest) >= min_scale:
			break

func _find_clear_sun_view(time: float, is_day: bool) -> Array:
	# Pick a deterministic cloud seed + frozen scroll with the clearest sun sample
	# (HorizonHelper sun visibility over background layers + cloud passes).
	var best_seed := 2
	var best_scroll := 560.0
	var best_clear := -1.0
	for seed in [2, 1, 3, 4]:
		background.SetCloudSeedForTest(seed)
		for scroll in range(0, 2601, 200):
			menu.SetMenuCelestialForTest(time, is_day, 0, 0)
			background.SetLayerClockForTest(0.0, float(scroll))
			var clear: float = float(background.SampleSunVisibility(menu.CelestialLogicalPosition, 64.0))
			if clear > best_clear:
				best_clear = clear
				best_seed = seed
				best_scroll = float(scroll)
			if clear >= 0.98:
				return [seed, float(scroll), clear]
	return [best_seed, best_scroll, best_clear]

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	for _i in range(3):
		await process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await process_frame
	background = menu.get_node("Background")
	var logo = menu.find_child("Logo", true, false)
	var footer = menu.find_child("MenuFooter", true, false)
	background.SetBackgroundTransitionImmediateForTest(false)
	background.SetCloudSeedForTest(7)
	background.SetLayerClockForTest(0.0, 560.0)
	_aim_logo(logo, 1.067)
	root.warp_mouse(Vector2(root.size.x * 0.82, root.size.y * 0.55))
	menu.SetMenuCelestialForTest(20770.0, true, 0, 0)
	var horizon = background.HorizonForTest
	var horizon_assets_ok: bool = horizon != null \
		and str(horizon.SunriseTexturePathForTest(0)).ends_with("Sunrise_Blue.png") \
		and str(horizon.SunsetTexturePathForTest(0)).ends_with("Sunset_Blue.png") \
		and bool(horizon.GradientDitherLoadedForTest) \
		and bool(background.SunFlarePresentForTest) \
		and bool(background.LensFlarePresentForTest)
	await shot("01_day_reference_style13_20770")

	# Hover the Discord footer link to show TitleLinkButton.DrawTooltip.
	var ok_tooltip := false
	if footer != null:
		var center: Vector2 = footer.LinkCenterForTest(0)
		root.warp_mouse(center)
		for _i in range(6):
			await process_frame
		await create_timer(0.25).timeout
		var expected_tip := str(TranslationServer.translate("Main.TitleLinks.Discord"))
		ok_tooltip = bool(footer.TooltipVisibleForTest) \
			and str(footer.TooltipTextForTest) == expected_tip \
			and int(footer.HoveredLinkIndexForTest) == 0 \
			and str(footer.TooltipBackgroundTexturePathForTest).ends_with("Inventory_Back13.png")
		await shot("02_footer_tooltip_discord")
		root.warp_mouse(Vector2(root.size.x * 0.82, root.size.y * 0.55))
		await process_frame

	# Sunrise: NextHorizonRenderer visibility + Sunrise_Aluminum gradient overlay + flares.
	# Scroll/cloud seed are chosen so the sun sits in a clear sky gap (size-independent).
	background.SetScrollFrozenForTest(true)
	background.SetCloudsFrozenForTest(true)
	var sunrise_view: Array = _find_clear_sun_view(7000.0, true)
	var sunrise_seed := int(sunrise_view[0])
	var sunrise_scroll := float(sunrise_view[1])
	menu.SetMenuCelestialForTest(7000.0, true, 0, 0)
	background.SetLayerClockForTest(0.0, sunrise_scroll)
	background.SetCloudSeedForTest(sunrise_seed)
	await process_frame
	await process_frame
	var sun_vis_sunrise: float = float(background.HorizonSunriseVisibilityForTest(true, 7000.0, 1.0, 0.0))
	var lens_sunrise: float = float(background.HorizonLensIntensityForTest(true, true, 7000.0))
	var sun_cover_sunrise: float = float(background.SampleSunVisibility(menu.CelestialLogicalPosition, 64.0))
	await shot("03_sunrise_horizon_7000")

	# Sunset: Sunset_Blue gradient overlay + sunset lens flare.
	var sunset_view: Array = _find_clear_sun_view(48600.0, true)
	var sunset_seed := int(sunset_view[0])
	var sunset_scroll := float(sunset_view[1])
	menu.SetMenuCelestialForTest(48600.0, true, 0, 0)
	background.SetLayerClockForTest(0.0, sunset_scroll)
	background.SetCloudSeedForTest(sunset_seed)
	await process_frame
	await process_frame
	var sun_vis_sunset: float = float(background.HorizonSunsetVisibilityForTest(true, 48600.0, 1.0, 0.0))
	var lens_sunset: float = float(background.HorizonLensIntensityForTest(false, true, 48600.0))
	var sun_cover_sunset: float = float(background.SampleSunVisibility(menu.CelestialLogicalPosition, 64.0))
	await shot("04_sunset_horizon_48600")
	background.SetScrollFrozenForTest(false)
	background.SetCloudsFrozenForTest(false)

	# Seeded WorldGen.RandomizeBackgrounds day forest + night corruption switch.
	menu.RandomizeTitleBackgroundsWithSeedForTest(424242)
	await process_frame
	var random_forest := int(menu.TitleForestStyle)
	var random_corrupt := int(menu.TitleCorruptStyle)
	var valid_forests := [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 31, 51, 71, 72, 73]
	var valid_corrupts := [0, 1, 2, 3, 4, 51, 52]
	menu.SetMenuCelestialForTest(24535.0, true, 0, 0)
	background.SetBackgroundTransitionImmediateForTest(false)
	background.SetLayerClockForTest(0.0, 560.0)
	background.SetCloudSeedForTest(7)
	await process_frame
	await process_frame
	var random_day_layers_ok: bool = int(background.LayerCountForTest) == int(background.ForestLayerCountForTest)
	await shot("05_random_forest_day_424242")
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	background.SetBackgroundTransitionImmediateForTest(true)
	background.SetLayerClockForTest(0.0, 560.0)
	background.SetCloudSeedForTest(7)
	await process_frame
	await process_frame
	var night_layers_ok: bool = bool(background.HasLayerForTest("Mountain24")) \
		and bool(background.HasLayerForTest("Mountain25")) \
		and int(background.LayerCountForTest) == 5
	await shot("06_night_random_corruption_424242")

	var ok: bool = horizon_assets_ok and ok_tooltip \
		and valid_forests.has(random_forest) and valid_corrupts.has(random_corrupt) \
		and night_layers_ok and random_day_layers_ok \
		and absf(sun_vis_sunrise - 0.527778) < 0.01 \
		and absf(lens_sunrise - 0.147012) < 0.002 \
		and sun_cover_sunrise > 0.2 \
		and absf(sun_vis_sunset - 0.75) < 0.01 \
		and absf(lens_sunset - 0.421875) < 0.002 \
		and sun_cover_sunset > 0.1
	print("Menu horizon dynamic showcase complete: ok=%s assets=%s tooltip=%s forest=%d corrupt=%d night_layers=%s sunrise_vis=%.3f lens_sunrise=%.4f cover_sunrise=%.3f sunrise_view=%s sunset_vis=%.3f lens_sunset=%.4f cover_sunset=%.3f sunset_view=%s" % [
		str(ok), str(horizon_assets_ok), str(ok_tooltip), random_forest, random_corrupt,
		str(night_layers_ok), sun_vis_sunrise, lens_sunrise, sun_cover_sunrise, str(sunrise_view),
		sun_vis_sunset, lens_sunset, sun_cover_sunset, str(sunset_view)])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
