extends SceneTree

# Rendered Vulkan showcase for UI-MAIN-MENU-FOOTER-SOCIAL-LINKS:
# 01: Main menu footer matching reference Menu.png (version label + 8 TitleLinkButtons icons)
#     with the logo frozen at the reference pulse scale ~1.24.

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
	await process_frame
	await process_frame
	menu.PinTitleBackgroundForTest(13, 0)
	await process_frame
	var logo = menu.find_child("Logo", true, false)
	if logo != null:
		logo.SetAnimationPausedForTest(true)
		logo.ResetAnimationForTest()
		for _i in range(2400):
			logo.AdvanceTicksForTest(1)
			if float(logo.LogoScaleForTest) >= 1.24:
				break
	await process_frame
	var footer = menu.find_child("MenuFooter", true, false)
	var ok_count: bool = footer != null and int(footer.LinkButtonCountForTest) == 8
	var ok_geo := false
	if ok_count:
		ok_geo = absf(float(footer.LinkCenterForTest(0).x) - 18.0) < 0.6 \
			and absf(float(footer.LinkCenterForTest(7).x) - 228.0) < 0.6 \
			and absf(float(footer.LinkCenterForTest(0).y) - (float(root.size.y) - 26.0)) < 0.6 \
			and str(footer.VersionTextForTest) == "v1.4.6.2"
	await shot("01_main_menu_footer_social_links")
	var ok: bool = ok_count and ok_geo
	print("Menu footer showcase complete: ok=%s count=%s geo=%s" % [
		str(ok), str(ok_count), str(ok_geo)])
	menu.queue_free()
	await create_timer(0.3).timeout
	quit(0 if ok else 1)
