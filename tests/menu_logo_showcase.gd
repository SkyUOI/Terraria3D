extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-LOGO-VANILLA-PULSE:
# 01: Main menu logo advanced to the reference Menu.png pulse scale (~1.24x).
# 02: Main menu logo at the vanilla maximum pulse scale (1.35x).

var output := OS.get_environment("SCREENSHOT_DIR")
var menu: Node
var logo: Node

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

func _advance_until(min_scale: float) -> void:
	for _i in range(2400):
		logo.AdvanceTicksForTest(1)
		if float(logo.LogoScaleForTest) >= min_scale:
			return

func run() -> void:
	menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	await process_frame
	await process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	menu.SetMenuCelestialForTest(20770.0, true, 0, 0)
	menu.get_node("Background").SetBackgroundTransitionImmediateForTest(false)
	await process_frame
	logo = menu.find_child("Logo", true, false)
	if logo == null:
		print("Menu logo showcase complete: ok=false")
		quit(1)
		return
	logo.SetAnimationPausedForTest(true)
	logo.ResetAnimationForTest()
	_advance_until(1.24)
	var ref_scale: float = float(logo.LogoScaleForTest)
	await process_frame
	await shot("01_logo_reference_scale_124")

	logo.ResetAnimationForTest()
	_advance_until(1.35)
	var max_scale: float = float(logo.LogoScaleForTest)
	await process_frame
	await shot("02_logo_vanilla_max_scale_135")

	var ok: bool = ref_scale >= 1.24 and ref_scale <= 1.251 \
		and max_scale >= 1.35 and max_scale <= 1.362
	print("Menu logo showcase complete: ok=%s ref_scale=%.4f max_scale=%.4f" % [
		str(ok), ref_scale, max_scale])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
