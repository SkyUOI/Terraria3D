extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-LOADING-TREES-SUN-FIX:
# Vanilla forest background style 13 (WorldGen.SetForestBGSet):
#   Mountain7 + three scrolling forest layers 343/342/341 + cloud system + footer.

var output := OS.get_environment("SCREENSHOT_DIR")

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
	var menu = load("res://src/ui/start_game/start_game.tscn").instantiate()
	root.add_child(menu)
	current_scene = menu
	var mask = menu.find_child("Mask", true, false)
	if mask != null:
		mask.visible = false
	for _i in range(3):
		await process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await process_frame
	var background: Node = menu.get_node("Background")
	background.SetBackgroundTransitionImmediateForTest(false)
	if background.has_method("SetLayerClockForTest"):
		background.SetLayerClockForTest(0.0, 560.0)
	menu.SetMenuCelestialForTest(20770.0, true, 0, 0)
	if background.has_method("SetCloudSeedForTest"):
		background.SetCloudSeedForTest(7)
	root.warp_mouse(Vector2(root.size.x * 0.82, root.size.y * 0.55))
	await shot("01_main_menu_style13_layers")
	var names := ["Mountain7", "Forest343", "Forest342", "Forest341"]
	var ok: bool = int(background.LayerCountForTest) == 4
	for n in names:
		ok = ok and bool(background.HasLayerForTest(n))
	ok = ok and str(background.LayerTexturePathForTest("Forest343")).ends_with("Background_343.png")
	ok = ok and str(background.LayerTexturePathForTest("Forest342")).ends_with("Background_342.png")
	ok = ok and str(background.LayerTexturePathForTest("Forest341")).ends_with("Background_341.png")
	ok = ok and str(background.SkyTexturePathForTest()).ends_with("Background_0.png")
	print("Menu background showcase complete: ok=%s layers=%s clouds=%s/%s passes=%s,%s,%s wind=%s" % [str(ok), str(background.LayerCountForTest), str(background.CloudActiveCountForTest), str(background.CloudTargetCountForTest), str(background.CloudCountInPassForTest(1)), str(background.CloudCountInPassForTest(2)), str(background.CloudCountInPassForTest(3)), str(background.CloudWindSpeedForTest)])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
