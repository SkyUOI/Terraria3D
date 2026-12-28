extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-FULL-VANILLA-REPLICA.
# 01: Reference Menu.png phase (title time 20770 -> sun behind logo tree,
#     logo pulse ~1.067, style 13 forest + clouds + footer with 8 links).
# 02: Hovered SinglePlayer selection (menuItemScale 1.0, gold fill, opaque outline).
# 03: Night title: corruption backdrop (12/13/14), stars, night logo (Logo2),
#     wind-drifted clouds under ColorOfTheSkies.

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var background: Node
var logo: Node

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
	background.SetBackgroundTransitionImmediateForTest(false)
	logo = menu.find_child("Logo", true, false)

	# Move the pointer off the centered menu rows so no entry is hovered.
	root.warp_mouse(Vector2(root.size.x * 0.82, root.size.y * 0.55))
	menu.SetMenuCelestialForTest(20770.0, true, 0, 0)
	background.SetLayerClockForTest(0.0, 560.0)
	background.SetCloudSeedForTest(7)
	logo.SetAnimationPausedForTest(true)
	logo.ResetAnimationForTest()
	for _i in range(2400):
		logo.AdvanceTicksForTest(1)
		if float(logo.LogoScaleForTest) >= 1.067:
			break
	await shot("01_day_reference_phase_20770")

	# Hover SinglePlayer exactly like vanilla focus.
	var single := menu.get_node("MainButtons/SinglePlayer") as Button
	var single_center := single.get_global_rect().get_center()
	root.warp_mouse(single_center)
	for _i in range(12):
		await process_frame
	await shot("02_singleplayer_hover_gold")

	# Night title with corruption backdrop and crossfaded night logo.
	root.warp_mouse(Vector2(root.size.x * 0.82, root.size.y * 0.55))
	menu.SetMenuCelestialForTest(16200.0, false, 3, 2)
	background.SetBackgroundTransitionImmediateForTest(true)
	background.SetLayerClockForTest(0.0, 560.0)
	logo.ResetAnimationForTest()
	logo.AdvanceTicksForTest(260)
	await process_frame
	await process_frame
	await shot("03_night_corruption_stars_logo")

	var ok := int(background.LayerCountForTest) == 5 \
		and bool(background.HasLayerForTest("Mountain24")) \
		and bool(background.HasLayerForTest("Mountain25")) \
		and bool(background.HasLayerForTest("Forest12")) \
		and str(background.SkyTexturePathForTest()).ends_with("Background_0.png") \
		and bool(background.SunFlarePresentForTest) \
		and bool(background.LensFlarePresentForTest)
	print("Menu full vanilla showcase complete: ok=%s" % str(ok))
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
