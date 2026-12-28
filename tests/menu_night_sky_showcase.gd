extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-NIGHT-SKY-AND-DAYLIGHT-TINT:
# 01: Reference daytime sky (time=24535, white ColorOfTheSkies, no stars).
# 02: Dusk tinted sky (time=50000, ColorOfTheSkies RGB(133,76,101), stars fading in).
# 03: Night quarter moon (time=8100, title night RGB(35,35,35), animated stars + moon).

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
	await process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await process_frame
	var background = menu.get_node("Background")
	background.SetBackgroundTransitionImmediateForTest(false)
	var starfield = background.get_parent().find_child("MenuStarfield", true, false)
	var ok_node: bool = starfield != null
	if ok_node:
		menu.SetMenuCelestialForTest(24535.0, true, 0, 0)
		await process_frame
		await process_frame
		var day_ok: bool = not bool(starfield.IsActiveForTest) \
			and not bool(starfield.StarsVisibleForTest) \
			and absf(float(background.CurrentSkyTintForTest.r) - 1.0) < 0.01
		await shot("01_day_reference_sky_24535")

		menu.SetMenuCelestialForTest(50000.0, true, 0, 0)
		await process_frame
		await process_frame
		var tint: Color = background.CurrentSkyTintForTest
		var dusk_ok: bool = bool(starfield.IsActiveForTest) and tint.r > tint.g and tint.r > tint.b
		await shot("02_dusk_tinted_sky_50000")

		menu.SetMenuCelestialForTest(8100.0, false, 3, 2)
		background.SetBackgroundTransitionImmediateForTest(true)
		await process_frame
		await process_frame
		var night_tint: Color = background.CurrentSkyTintForTest
		var count := int(starfield.StarCountForTest)
		var night_ok: bool = bool(starfield.IsActiveForTest) \
			and bool(starfield.StarsVisibleForTest) \
			and absf(night_tint.r - 35.0 / 255.0) < 0.01 \
			and count >= 200 and count <= 399
		await shot("03_night_stars_and_moon_8100")
		var ok: bool = day_ok and dusk_ok and night_ok
		print("Menu night sky showcase complete: ok=%s day=%s dusk=%s night=%s stars=%s size=%s" % [
			str(ok), str(day_ok), str(dusk_ok), str(night_ok), str(count), str(root.size)])
		menu.queue_free()
		await create_timer(0.3).timeout
		quit(0 if ok else 1)
		return
	print("Menu night sky showcase complete: ok=false")
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(1)
